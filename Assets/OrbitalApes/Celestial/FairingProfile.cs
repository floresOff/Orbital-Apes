using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Celestial
{
    // Meridional section in the local frame of an N2. x = radius, y = height
    // above the payload deck. Manual drawings use integral centimetres.
    public sealed class FairingProfile
    {
        public const int Limit=12;
        public const float MaxHeight=60,MaxRadius=8,MinimumGap=.14f;
        public const double ArealDensity=3.9;
        public readonly VehiclePart Deck;
        public readonly IReadOnlyList<Vector2> Points;
        // A lower return to the N2 mounting collar is part of each released
        // panel. All editable heights stay relative to deck.Top.
        public Vector2 Seat=>new(1,-Mathf.Min(.36f,(Points[0].x-1)*1.48f));
        public int FirstRib=>Points[0].x>1.001f?-1:0;
        public Vector2 Rib(int i)=>i==-1?Seat:Points[i];
        public readonly IReadOnlyList<VehiclePart> Cargo;
        public readonly int Count;
        public readonly float Height,Radius,Centre,RadialCentre,MinClearance;
        public readonly double Area,Mass;
        public bool Automatic=>string.IsNullOrEmpty(Deck.contour);
        public bool Tight=>MinClearance<.025f;
        public readonly string Key;
        public readonly IReadOnlyList<VehiclePart> Leaves;
        public static bool IsBase(VehiclePart p)=>p!=null && p.kind==K.Fairing && p.Leaf==null;
        readonly HashSet<int> inside=new();
        public bool Covers(int id)=>inside.Contains(id);

        public static bool Valid(VehiclePart p)
        {
            if(!IsBase(p))return p.panels==0 && p.seam==0 && string.IsNullOrEmpty(p.contour);
            if(p.panels!=0 && (p.panels<2 || p.panels>4) || p.seam<0 || p.seam>=360)return false;
            return string.IsNullOrEmpty(p.contour) || Read(p.contour)!=null;
        }

        static Vector2[] Read(string value)
        {
            if(value.Length>Limit*10)return null;
            var rows=value.Split(';');
            if(rows.Length<3 || rows.Length>Limit)return null;
            var points=new Vector2[rows.Length];
            int last=-14;
            for(int i=0;i<rows.Length;i++)
            {
                var cell=rows[i].Split(',');
                if(cell.Length!=2 ||
                   !int.TryParse(cell[0],NumberStyles.None,CultureInfo.InvariantCulture,out int r) ||
                   !int.TryParse(cell[1],NumberStyles.None,CultureInfo.InvariantCulture,out int y) ||
                   (i==0 && (y!=0 || r<100)) || y>6000 || y-last<14 ||
                   r>800 || (i==rows.Length-1?r!=0:r<22))return null;
                points[i]=new Vector2(r*.01f,y*.01f);
                last=y;
            }
            return points;
        }

        public static string Write(IReadOnlyList<Vector2> points)
        {
            if(points==null || points.Count<3 || points.Count>Limit)throw new FormatException("От 3 до 12 точек");
            string Cm(float m)
            {
                if(!float.IsFinite(m) || m<0 || m>MaxHeight+.001f)throw new FormatException("Размер вне диапазона");
                return Mathf.RoundToInt(m*100).ToString(CultureInfo.InvariantCulture);
            }
            string text=string.Join(";",points.Select(p=>Cm(p.x)+","+Cm(p.y)));
            if(Read(text)==null)throw new FormatException("Проверь радиусы и высоту профиля");
            return text;
        }

        public readonly struct Envelope
        {
            public readonly float Bottom,Top,Radius;
            public readonly VehiclePart Part;
            public Envelope(VehiclePart deck,VehiclePart p)
            {
                Part=p;
                var inv=Quaternion.Inverse(deck.rotation);
                var local=inv*(p.position-deck.Top);
                var axis=inv*p.Axis;
                float normal=Mathf.Abs(axis.y),tilt=Mathf.Sqrt(axis.x*axis.x+axis.z*axis.z);
                float rise=p.Spec.Height*.5f*normal+p.Spec.Radius*tilt;
                // Remove sub-millimetre transform roundoff before rounding
                // the profile itself to centimetres (e.g. at a 7.945 m tip).
                static float Mm(float x)=>Mathf.Round(x*1000)*.001f;
                Bottom=Mm(local.y-rise);Top=Mm(local.y+rise);
                Radius=Mm(Mathf.Sqrt(local.x*local.x+local.z*local.z)+p.Spec.Height*.5f*tilt+p.Spec.Radius);
            }
        }

        // Traverse in either direction. A blueprint can be rooted at the
        // engine, the payload computer or a crew cabin. Ignore parked stacks.
        static List<Envelope> Payload(IReadOnlyList<VehiclePart> all,VehiclePart deck)
        {
            var result=new List<Envelope>();
            var seen=new HashSet<int>{deck.id};
            var queue=new Queue<VehiclePart>();
            queue.Enqueue(deck);
            while(queue.Count>0)
            {
                var link=queue.Dequeue();
                foreach(var p in all)
                {
                    if((p.parent!=link.id && link.parent!=p.id) || !seen.Add(p.id))continue;
                    var item=new Envelope(deck,p);
                    if(link==deck && item.Top<=.005f)continue;
                    queue.Enqueue(p);
                    if(item.Top>.005f)result.Add(item);
                }
            }
            return result;
        }

        static Vector2[] Fit(List<Envelope> cargo)
        {
            float width=1,roof=1.16f,foot=1;
            foreach(var p in cargo)
            {
                roof=Mathf.Max(roof,p.Top+.16f);
                width=Mathf.Max(width,p.Radius+.115f);
                if(p.Bottom<.24f)foot=Mathf.Max(foot,p.Radius+.115f);
            }
            width=Mathf.Min(MaxRadius,Mathf.Ceil(width*20)*.05f);
            float cap=Mathf.Min(width*1.7f,Mathf.Max(.55f,MaxHeight-roof));
            roof=Mathf.Min(roof,MaxHeight-cap);
            // Keep a narrow base even when a short separation ring at y=0
            // exceeds the nominal seat. Limit the length of the flare so
            // its slope clears every payload envelope from its lower end.
            foot=Mathf.Min(width,Mathf.Ceil(foot*20)*.05f);
            float flare=Mathf.Min(roof-.25f,(width-foot)*1.9f+.08f);
            foreach(var p in cargo)
                if(p.Radius+.115f>foot && p.Bottom>0)
                    flare=Mathf.Min(flare,(p.Bottom-.03f)*(width-foot)/(p.Radius+.115f-foot));
            var shape=new List<Vector2>{new(flare>=.15f?foot:width,0)};
            if(flare>=.15f)shape.Add(new Vector2(width,flare));
            shape.Add(new Vector2(width,roof));
            shape.Add(new Vector2(width*.89f,roof+cap*.38f));
            shape.Add(new Vector2(width*.49f,roof+cap*.73f));
            shape.Add(new Vector2(0,roof+cap));
            return Read(Write(shape));
        }

        public float RadiusAt(float y)
        {
            if(y<0 || y>Height)return 0;
            for(int i=1;i<Points.Count;i++)
            {
                var a=Points[i-1];var b=Points[i];
                if(y<=b.y)return Mathf.Lerp(a.x,b.x,(y-a.y)/(b.y-a.y));
            }
            return 0;
        }

        public FairingProfile(VehiclePart deck,IReadOnlyList<VehiclePart> all)
        {
            if(!IsBase(deck) || !Valid(deck))throw new FormatException("Проверь основание N2");
            Deck=deck;
            Count=deck.panels==0?2:deck.panels;
            var cargo=Payload(all,deck);
            Cargo=cargo.ConvertAll(p=>p.Part).AsReadOnly();
            var outline=Automatic?Fit(cargo):Read(deck.contour);
            Points=Array.AsReadOnly(outline);
            Key=Write(outline)+"/"+Count;
            Height=Points[^1].y;
            Radius=Points.Max(p=>p.x);
            float worst=float.PositiveInfinity;
            foreach(var p in cargo)
            {
                float r=Mathf.Min(RadiusAt(Mathf.Max(0,p.Bottom)),RadiusAt(p.Top));
                foreach(var q in Points)if(q.y>p.Bottom && q.y<p.Top)r=Mathf.Min(r,q.x);
                float margin=Mathf.Min(Height-p.Top,r-p.Radius);
                if(p.Bottom<-.01f)margin=Mathf.Min(margin,p.Bottom);
                if(margin>=.025f)inside.Add(p.Part.id);
                worst=Mathf.Min(worst,margin);
            }
            MinClearance=worst;
            // Integrate the actual frusta, including slant and taper. The
            // centroid of a sector includes the angular sinc factor.
            double moment=0,length=0;
            for(int i=FirstRib+1;i<Points.Count;i++)
            {
                var a=Rib(i-1);var b=Points[i];
                double sum=a.x+b.x;
                double surface=Math.PI*sum*(b-a).magnitude;
                Area+=surface;
                moment+=surface*(a.y+(b.y-a.y)*(a.x+2*b.x)/(3*sum));
                length+=surface*(2.0/3)*(a.x*a.x+a.x*b.x+b.x*b.x)/sum;
            }
            Mass=Area*ArealDensity;
            Centre=(float)(moment/Area);
            double angle=Math.PI/Count;
            RadialCentre=(float)(length/Area*Math.Sin(angle)/angle);
            int index=all.Count(p=>IsBase(p) && p.id<deck.id);
            var leaves=new VehiclePart[Count];
            for(int i=0;i<Count;i++)
            {
                var rotation=deck.rotation*Quaternion.AngleAxis(deck.seam+i*(360f/Count),V.up);
                var leaf=new FairingLeaf(this,i);
                leaves[i]=new VehiclePart{id=-(index*4+i+1),parent=deck.id,kind=K.Fairing,
                    rotation=rotation,position=deck.Top+rotation*leaf.Centre,Leaf=leaf};
            }
            Leaves=Array.AsReadOnly(leaves);
        }

        public static FairingProfile[] All(IReadOnlyList<VehiclePart> parts)=>
            parts.Where(IsBase).Select(p=>new FairingProfile(p,parts)).ToArray();
    }

    // Virtual parts belong to the flight assembly, never to the saved graph.
    public sealed class FairingLeaf
    {
        public readonly FairingProfile Skin;
        public readonly int Index;
        public readonly V Centre;
        public readonly PartSpec Spec;
        internal FairingLeaf(FairingProfile skin,int index)
        {
            Skin=skin;Index=index;
            Centre=new V(skin.RadialCentre,skin.Centre,0);
            Spec=new PartSpec(K.Fairing,"N2","Створка "+(index+1),skin.Height,skin.Radius,skin.Mass/skin.Count);
        }
    }

    public sealed partial class VehicleWorkshop
    {
        public bool ShapeFairing(int panels,int seam,IReadOnlyList<Vector2> points=null)
        {
            if(!FairingProfile.IsBase(Active))return false;
            string profile=points==null?"":FairingProfile.Write(points);
            var next=Drawing.Copy();
            var host=next.Find(Selected);
            host.panels=panels;
            host.seam=seam;
            host.contour=profile;
            if(!FairingProfile.Valid(host))return false;
            if(host.bank!=0)
                foreach(var p in next.parts)
                    if(p.bank==host.bank){p.panels=panels;p.seam=seam;p.contour=profile;}
            Replace(next,Selected);
            return true;
        }
    }
}
