using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Planets
{
    // One centreline for grading, mesh construction, sampling and exclusion masks.
    public static class VenetsPlan
    {
        public enum Type { Main, Haul, Access, Runway }
        public sealed class Link
        {
            public readonly string Name;
            public readonly Type Use;
            public readonly float Width;
            public readonly V[] Nodes;
            public readonly float Length,MinRadius,Grade;
            public readonly float Crossfall;
            internal Link(string name,Type use,float width,V a,V b,V c,V d)
            {
                Name=name; Use=use; Width=width;
                Crossfall=use==Type.Haul?.009f:use==Type.Runway?.006f:.016f;
                int count=Mathf.CeilToInt((V.Distance(a,b)+V.Distance(b,c)+V.Distance(c,d))/1.18f);
                Nodes=new V[count+1];
                MinRadius=float.PositiveInfinity;
                for(int i=0;i<=count;i++)
                {
                    float t=(float)i/count,s=1-t;
                    V p=a*(s*s*s)+3*b*(t*s*s)+3*c*(s*t*t)+d*(t*t*t);
                    // A mild crest keeps the long transport deck clear of the headland.
                    if(use==Type.Haul)p.y+=1.38f*16*t*t*s*s;
                    V first=3*((b-a)*(s*s)+(c-b)*(2*s*t)+(d-c)*(t*t));
                    V second=6*((a-2*b+c)*s+(b-2*c+d)*t);
                    float speed=Mathf.Sqrt(first.x*first.x+first.z*first.z);
                    float turn=Mathf.Abs(first.x*second.z-first.z*second.x);
                    if(turn>.001f) MinRadius=Mathf.Min(MinRadius,speed*speed*speed/turn);
                    Nodes[i]=p;
                    if(i==0)continue;
                    V step=p-Nodes[i-1];
                    float run=Mathf.Sqrt(step.x*step.x+step.z*step.z);
                    Grade=Mathf.Max(Grade,Mathf.Abs(step.y)/run);
                    Length+=run;
                }
            }
        }
        static readonly List<Link> roads=new();
        public static IReadOnlyList<Link> Roads=>roads;
        // A 1 m lattice stores just the cut/fill correction target and its smooth edge.
        const int W=736,H=800;
        static readonly Vector2[] cut=new Vector2[W*H];
        static VenetsPlan()
        {
            void Curve(string id,Type role,float width,V a,V b,V c,V d)
                =>roads.Add(new Link(id,role,width,a,b,c,d));
            void Straight(string id,Type role,float width,V a,V d)
            {
                V b=V.Lerp(a,d,1f/3),c=V.Lerp(a,d,2f/3);
                b.y=a.y;c.y=d.y;
                Curve(id,role,width,a,b,c,d);
            }
            // Heights are relative to the 27 m datum. Terminal tangents are level.
            V west=new(-180,5,-52),admin=new(-122,5,-52),gate=new(-10,0,-52);
            V labs=new(121,-4,-52),bend=new(143,-4,-52),east=new(177,-4,-18);
            Straight("Administration",Type.Main,9,west,admin);
            Straight("Assembly",Type.Main,9,admin,gate);
            Straight("Science",Type.Main,9,gate,labs);
            Straight("East",Type.Main,9,labs,bend);
            Curve("Control bend",Type.Main,9,bend,new(161.78f,-4,-52),new(177,-4,-36.78f),east);
            Straight("Launch control",Type.Main,9,east,new(177,-3,56));
            Curve("Reserve B",Type.Access,6,west,new(-251,5,-52),new(-283,7,2),new(-283,7,82));
            Straight("Flight control",Type.Access,6,admin,new(-122,5,-8));
            Straight("Front gate",Type.Access,8,gate,new(-9,0,-25));
            Straight("Observatory",Type.Access,5,labs,new(121,-4,-68));
            V AtX(int index,float x)
            {
                var line=roads[index].Nodes;int i=0;
                while(i<line.Length-1 && line[i].x<x)i++;
                return line[i];
            }
            var hangar=AtX(1,-41);
            Curve("Hangar",Type.Access,6,hangar,new(hangar.x,hangar.y,-58),
                new(hangar.x,-3,-99),new(hangar.x,-3,-105));
            // Separate rear dispatch apron, a wide turn and a straight final approach.
            Curve("Transport A",Type.Haul,16,new(9,0,26),new(54,0,164),new(316,-8,173),new(316,-8,306));
            var spur=AtX(11,69);
            Straight("Service link",Type.Main,8,AtX(2,69),spur);
            V strip=new(-190,-3,-90.3f),end=new(190,-3,-329.7f);
            Straight("Strip",Type.Runway,22,strip,end);
            Straight("Apron",Type.Access,12,new(-64,-3,-149),AtX(13,-73));
            foreach(var road in roads)
            {
                for(int i=1;i<road.Nodes.Length;i++)
                {
                    var q=road.Nodes[i];
                    var a=road.Nodes[i-1];
                    var delta=q-a;
                    float inv=1/(delta.x*delta.x+delta.z*delta.z);
                    bool deck=road.Use==Type.Haul && q.z>123 && q.z<277;
                    float radius=road.Width*.5f+1;
                    int r=(int)radius+12;
                    for(int j=-r;j<=r;j++)for(int k=-r;k<=r;k++)
                    {
                        int x=Mathf.RoundToInt(q.x)+j,z=Mathf.RoundToInt(q.z)+k;
                        float f=Mathf.Clamp01(((x-a.x)*delta.x+(z-a.z)*delta.z)*inv);
                        float dx=x-(a.x+delta.x*f),dz=z-(a.z+delta.z*f);
                        float t=Mathf.Clamp01((Mathf.Sqrt(dx*dx+dz*dz)-radius)/10);
                        float weight=1-t*t*(3-2*t);
                        ref var sample=ref cut[(z+400)*W+x+368];
                        // Prefer the nearest station along the graded corridor.
                        float rank=weight*(1-.0001f*(dx*dx+dz*dz));
                        if(rank>Mathf.Abs(sample.x)){
                            // On the bridge cut projecting terrain only, never fill water.
                            float target=27+a.y+delta.y*f-(deck?1.7f:0);
                            sample=new Vector2(deck?-rank:rank,target*rank);
                        }
                    }
                }
            }
        }
        public static double GradeAt(double x,double z,double original)
        {
            if(x<=-367 || x>=366 || z<=-399 || z>=398)return original;
            x+=368;z+=400;
            int k=(int)z*W+(int)x;
            float u=(float)(x-(int)x),v=(float)(z-(int)z);
            double Height(Vector2 field){
                double h=original*(1-Mathf.Abs(field.x))+field.y;
                return field.x<0?System.Math.Min(original,h):h;
            }
            double a=Height(cut[k])*(1-u)+Height(cut[k+1])*u;
            double b=Height(cut[k+W])*(1-u)+Height(cut[k+W+1])*u;
            return a*(1-v)+b*v;
        }
    }
}
