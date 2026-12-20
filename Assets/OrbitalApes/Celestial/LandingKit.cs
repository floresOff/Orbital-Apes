using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // One G2 is one shoe. Local X points away from C1, local Y along the vehicle.
    public sealed class LandingKit
    {
        public const int Limit=12;
        public const float Band=-.926f;
        public const double Travel=1.35;
        public readonly bool Legacy;
        public readonly IReadOnlyList<VehiclePart> Parts;
        public readonly double Floor;
        public int Count=>Legacy?4:Parts.Count;
        readonly double3[] pivot,radial;

        internal LandingKit(VehiclePart cabin,IEnumerable<VehiclePart> parts,Vector3 centre)
        {
            var attached=parts.Where(p=>p.kind==ModuleKind.LandingLeg && p.parent==cabin.id &&
                cabin.kind==ModuleKind.Cabin).OrderBy(p=>p.id).Take(Limit).ToArray();
            Parts=Array.AsReadOnly(attached);
            Legacy=cabin.kind==ModuleKind.Cabin && !cabin.modularGear && attached.Length==0;
            Floor=cabin.Bottom.y-centre.y;
            pivot=new double3[attached.Length];
            radial=new double3[attached.Length];
            for(int i=0;i<attached.Length;i++)
            {
                pivot[i]=Body(attached[i].position-centre);
                radial[i]=Body(attached[i].rotation*Vector3.right);
            }
        }

        static double3 Body(Vector3 v)=>new(v.x,-v.z,v.y);
        public int Index(int id)
        {
            for(int i=0;i<Parts.Count;i++)if(Parts[i].id==id)return i;
            return -1;
        }

        // Common linkage for the contact query, animation and pointer hit test.
        public static double Reach(double open)=>.65*open;
        public static double Height(double open,double compression)=>-.292-.952*open+compression;
        public double3 Tip(int i,double open,double compression=0)
        {
            if(Legacy)return ProbeFlight.Foot(i,compression);
            return pivot[i]+radial[i]*Reach(open)+new double3(0,0,Height(open,compression));
        }
    }

    public enum GearMode { Automatic, Lower, Raise }

    public partial struct Strut
    {
        public GearMode Mode;
        public double Started,Initial;
        public bool Out;
        public double Extension(double elapsed)
        {
            double progress=math.saturate((elapsed-Started)/LandingKit.Travel);
            return math.clamp(Initial+(Out?progress:-progress),0,1);
        }
        public void Set(GearMode mode,bool automatic,double elapsed)
        {
            bool target=mode==GearMode.Automatic?automatic:mode==GearMode.Lower;
            Mode=mode;
            if(Out==target)return;
            Initial=Extension(elapsed);
            Started=elapsed;
            Out=target;
        }

        internal bool Valid(double elapsed)=>(uint)Mode<=2 && Initial>=0 && Initial<=1 &&
            Started>=0 && Started<=elapsed+.0001 && Compression>=0 && Compression<=.46 &&
            Load>=0 && math.isfinite(Load) && Condition.Damage>=0 && Condition.Damage<=1 &&
            (Mode==GearMode.Automatic || Out==(Mode==GearMode.Lower));
    }

    public partial struct RecoveryState
    {
        // Preserve the original four field names for saved flights. No arrays
        // shared between accepted and speculative substeps.
        public Strut E,F,Gear7,H,I,J,K,L;
        public bool AutoLower,Skid;
        public bool Touching=>Feet>0 || Skid || Depth>0;

        public Strut Support(int index)=>index switch
        {
            0=>A,1=>B,2=>C,3=>D,4=>E,5=>F,6=>Gear7,7=>H,8=>I,9=>J,10=>K,11=>L,
            _=>throw new ArgumentOutOfRangeException(nameof(index))
        };

        internal void Put(int index,in Strut value)
        {
            switch(index)
            {
                case 0:A=value;break;
                case 1:B=value;break;
                case 2:C=value;break;
                case 3:D=value;break;
                case 4:E=value;break;
                case 5:F=value;break;
                case 6:Gear7=value;break;
                case 7:H=value;break;
                case 8:I=value;break;
                case 9:J=value;break;
                case 10:K=value;break;
                case 11:L=value;break;
                default:throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        internal void BeginLanding(int count,double elapsed)
        {
            AutoLower=true;
            for(int i=0;i<count;i++)
            {
                var leg=Support(i);
                if(leg.Mode!=GearMode.Automatic)continue;
                leg.Set(GearMode.Automatic,true,elapsed);
                Put(i,leg);
            }
        }

        internal void TakeGear(in RecoveryState state,int count)
        {
            for(int i=0;i<count;i++)Put(i,state.Support(i));
        }
    }

    public sealed partial class ProbeFlight
    {
        public int GearCount=>Stack?.Landing.Count??4;
        public bool GearLocked=>Wrecked || Recovery.Success || Recovery.ImpactImpulse>0 ||
            Recovery.Phase==ReturnPhase.Failed;

        public bool SetGear(int id,GearMode mode)
        {
            int index=Stack?.Landing.Index(id)??-1;
            if(index<0 || GearLocked || (uint)mode>2)return false;
            var s=Recovery;
            var leg=s.Support(index);
            if(leg.Condition.Failed)return false;
            leg.Set(mode,s.AutoLower,Elapsed);
            s.Put(index,leg);
            Recovery=s;
            // Do not commit the speculative load or spring depth on a partial tick.
            var accepted=recoveryKnot.Support(index);
            accepted.Set(mode,recoveryKnot.AutoLower,Elapsed);
            recoveryKnot.Put(index,accepted);
            return true;
        }

        public int SetGear(GearMode mode)
        {
            if(Stack==null)return 0;
            int changed=0;
            for(int i=0;i<Stack.Landing.Parts.Count;i++)
                if(SetGear(Stack.Landing.Parts[i].id,mode))changed++;
            return changed;
        }
    }
}
