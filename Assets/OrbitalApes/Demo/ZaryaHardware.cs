using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // Common authored geometry for the hangar, catalogue, picking, the OA-R1 and custom vehicles.
    static class ZaryaHardware
    {
        public const float StackHeight=16.63f,ReleasedHeight=.63f;
        public static Mesh Source(string code)
        {
            var mesh=Resources.Load<Mesh>("Hardware"+code);
            if(!mesh || !mesh.isReadable)throw new System.InvalidOperationException("Missing hardware "+code);
            return mesh;
        }

        static Mesh Join(string name,params CombineInstance[] parts)
        {
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
            mesh.CombineMeshes(parts);
            return mesh;
        }

        static CombineInstance Place(string code,V pivot=default)=>new(){
            mesh=Source(code),transform=Matrix4x4.Translate(pivot)};

        public static Mesh Closed()=>Join("Венец · C1",Place("C1"),Place("DoorC1"));
        public static Mesh StockReturn()=>Join("OA-R1 · C1",Place("C1",V.up*ReleasedHeight));

        // The leg is authored as an extendible rod of unit length along +Y.
        // Each trailing brace has its own bearing. The shoe always faces the ground.
        public static void Link(int piece,V toe,out V at,out Quaternion q,out V scale)
        {
            scale=V.one;
            if(piece==3){at=toe;q=Quaternion.identity;return;}
            float side=piece==0?0:piece==1?.13f:-.13f;
            at=piece==0?V.up*.153f:new V(-.028f,-.078f,side);
            V axis=toe+new V(0,.074f,side)-at;
            q=Quaternion.AngleAxis(Mathf.Atan2(-axis.x,axis.y)*Mathf.Rad2Deg,V.forward);
            scale.y=axis.magnitude;
        }
        public static V Shoe(double open,double load)=>new((float)LandingKit.Reach(open),(float)LandingKit.Height(open,load),0);
        public static string Member(int k)=>k==0?"G2Jack":k==3?"G2Foot":"G2Brace";
        public static Mesh Folded(bool display)
        {
            var list=new CombineInstance[5];
            list[0]=Place("G2");
            var point=Shoe(display?1:0,0);
            for(int i=0;i<4;i++)
            {
                Link(i,point,out var at,out var turn,out var scale);
                list[i+1]=new CombineInstance{mesh=Source(Member(i)),transform=Matrix4x4.TRS(at,turn,scale)};
            }
            return Join("Венец · G2",list);
        }

        // Door bearing follows the tapered pressure shell. The hinge is fixed in C1 coordinates.
        public static void Hatch(float fraction,out V offset,out Quaternion turn)
        {
            var bearing=Quaternion.AngleAxis(32.4f,V.up)*V.right;
            var pivot=bearing*(.98f-.265f*.89f+.046f);
            turn=Quaternion.AngleAxis(111*Mathf.SmoothStep(0,1,fraction),(V.up-.265f*bearing).normalized);
            offset=pivot-turn*pivot;
        }
    }

    public sealed partial class AurelisView
    {
        sealed class CabinElement
        {
            internal Transform Node;
            internal Mesh Mesh;
            internal MeshRenderer Skin;
            internal int Id;
        }
        VehicleAssets stockKit;
        Transform stockCabin;
        readonly List<CabinElement> mechanism=new();
        Transform mechanismParent;
        VehicleStage mechanismStage;
        VehiclePart activeCabin;
        float hatchFraction;

        bool hatchOpen;
        float hatchStart;
        double hatchTime;
        public bool HatchOpen=>hatchOpen;
        public float HatchFraction=>hatchFraction;

        static bool CanUnseal(ProbeFlight s)=>s!=null && !s.Wrecked &&
            (!s.Motor.Released || s.Recovery.Success || s.CanDrift && !s.Recovery.Detached);

        public bool SetHatch(bool open)
        {
            var s=ContactFlight;
            if(!LaunchLab || s==null || s.Vehicle?.Crewed==false || open && !CanUnseal(s))return false;
            if(hatchOpen==open)return true;
            hatchOpen=open;
            hatchStart=hatchFraction;
            hatchTime=s.Elapsed;
            return true;
        }

        void UpdateHatch(ProbeFlight ship)
        {
            if(hatchOpen && !CanUnseal(ship))SetHatch(false);
            float progress=Mathf.Max(0,(float)(ship.Elapsed-hatchTime)/.72f);
            hatchFraction=Mathf.MoveTowards(hatchStart,hatchOpen?1:0,progress);
        }

        // The small isolated portrait and the full-size cabin use identical tracks.
        // No skinning work on the ship until the door actually uncovers the opening.
        ChipRig passenger;
        void PositionPilot(Transform parent,V at,Quaternion axis)
        {
            if(hatchFraction<.01f || !PilotOnBoard)
            {
                if(passenger!=null && passenger.Model.activeSelf)passenger.Model.SetActive(false);
                return;
            }
            if(passenger==null)
            {
                passenger=new ChipRig(parent.gameObject.layer,true);
                passenger.Model.name="Заря • пилот";
            }
            var body=passenger.Model.transform;
            if(body.parent!=parent)body.SetParent(parent,false);
            if(!body.gameObject.activeSelf)body.gameObject.SetActive(true);
            body.SetLocalPositionAndRotation(at+axis*new V(-.105f,-.486f,0),axis*Quaternion.Euler(0,90,0));
            passenger.Lighting(parent.rotation*axis*new V(.77f,.52f,.37f),.88f);
            cabin?.MatchSeat(passenger);
        }
        bool PilotOnBoard=>true;

        void ReleaseCabin()
        {
            // GameObjects are children of the two launch rigs. Their source meshes belong to Resources.
            passenger?.Dispose();passenger=null;
            mechanism.Clear();
            mechanismParent=stockCabin=null;mechanismStage=null;
            activeCabin=null;
            hatchFraction=hatchStart=0;hatchTime=0;hatchOpen=false;
            stockKit?.Dispose();stockKit=null;
        }

        void PrepareCabin(ProbeFlight ship)
        {
            if(ship.Vehicle==null)
            {
                stockKit=new VehicleAssets(false);
                stockCabin=Model("Заря • OA-R1",ZaryaHardware.Source("C1"),stockKit.Paint);
                stockCabin.SetParent(satellite,false);
                stockCabin.localPosition=V.up*ZaryaHardware.StackHeight;
            }
        }

        void PickCabin(PartRay hit)
        {
            foreach(var item in mechanism)
                if(item.Node && item.Node.gameObject.activeInHierarchy && item.Id!=0)
                    hit.Try(item.Id,item.Mesh,item.Node.worldToLocalMatrix);
        }

        void HideCabinParts()
        {
            foreach(var item in mechanism)if(item.Node)item.Node.gameObject.SetActive(false);
            mechanismParent=null;
            activeCabin=null;
        }

        void PlaceCabin(ProbeFlight ship,Material paint)
        {
            var stage=ship.Stack;
            bool detached=ship.Recovery.Detached;
            var parent=detached?rig[0]:satellite;
            var landing=stage?.Landing;
            if(mechanismParent!=parent || mechanismStage!=stage)
            {
                mechanismStage=stage;
                activeCabin=stage?.Parts.FirstOrDefault(p=>p.kind==K.Cabin);
                if(stage!=null && activeCabin==null){HideCabinParts();mechanismParent=parent;return;}
                mechanismParent=parent;
                int count=1+(landing?.Parts.Count??0)*4;
                for(int i=0;i<count;i++)
                {
                    bool door=i==0;
                    int slot=(i-1)/4;
                    if(mechanism.Count<=i)
                    {
                        var mesh=ZaryaHardware.Source(door?"DoorC1":ZaryaHardware.Member((i-1)%4));
                        var node=Model(door?"Заря • люк":"Шаг • "+i,mesh,paint);
                        mechanism.Add(new CabinElement{Node=node,Mesh=mesh,Skin=node.GetComponent<MeshRenderer>()});
                    }
                    var item=mechanism[i];
                    item.Node.SetParent(parent,false);
                    item.Node.gameObject.SetActive(true);
                    item.Id=door?activeCabin?.id??0:landing.Parts[slot].id;
                    item.Skin.sharedMaterial=paint;
                    if(detached)returnMeshes[8+i]=item.Skin;
                }
                for(int i=count;i<mechanism.Count;i++)mechanism[i].Node.gameObject.SetActive(false);
            }
            if(stage!=null && activeCabin==null)return;
            V origin=stage==null?default:stage.AxisOrigin+(detached?V.up*(float)stage.PodCentre:V.zero);
            V cabin=stage==null?V.up*(detached?ZaryaHardware.ReleasedHeight:ZaryaHardware.StackHeight):activeCabin.position-origin;
            var orientation=activeCabin?.rotation??Quaternion.identity;

            ZaryaHardware.Hatch(hatchFraction,out var offset,out var opening);
            mechanism[0].Node.SetLocalPositionAndRotation(cabin+orientation*offset,orientation*opening);
            PositionPilot(parent,cabin,orientation);

            if(landing==null)return;
            for(int i=0;i<landing.Parts.Count;i++)
            {
                var part=landing.Parts[i];
                var leg=ship.Recovery.Support(i);
                var toe=ZaryaHardware.Shoe(leg.Extension(ship.Elapsed),leg.Compression);
                for(int k=0;k<4;k++)
                {
                    ZaryaHardware.Link(k,toe,out var pos,out var turn,out var scale);
                    var node=mechanism[1+4*i+k].Node;
                    node.SetLocalPositionAndRotation(part.position-origin+part.rotation*pos,part.rotation*turn);
                    node.localScale=scale;
                }
            }
        }
    }
}
