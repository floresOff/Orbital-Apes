using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VehicleTooling
    {
        public static Mesh Panel(FairingLeaf leaf)
        {
            var tool=new VehicleTooling(leaf.Spec);
            tool.Fold(leaf);
            return tool.Finish("Венец · N2 • створка");
        }

        // All panels for one meridian share the local mesh. The panel's local
        // origin is its own dry centre of mass, both on the carrier and in flight.
        void Fold(FairingLeaf leaf)
        {
            var skin=leaf.Skin;
            float half=180f/skin.Count;
            int sides=72/skin.Count;
            var zero=Y*(part.Height*.5f)-leaf.Centre;
            V Ray(float a)=>Quaternion.AngleAxis(a,Y)*V.right;
            V At(Vector2 q,V n,float offset=0)=>zero+Y*q.y+n*Mathf.Max(0,q.x+offset);
            var nodes=skin.Points;
            int longest=1;
            for(int i=1;i<nodes.Count;i++)
                if(nodes[i].y-nodes[i-1].y>nodes[longest].y-nodes[longest-1].y)longest=i;

            void Frustum(Vector2 low,Vector2 high,uint colour,bool lined)
            {
                float dy=high.y-low.y,dr=high.x-low.x;
                V Normal(V n)=>(n*dy-Y*dr).normalized;
                for(int j=0;j<sides;j++)
                {
                    float a=half*(2f*j/sides-1),b=half*(2f*(j+1)/sides-1);
                    var p=Ray(a);
                    var q=Ray(b);
                    uint white=colour==Enamel && j%9==0?0xDCE5EF1B:colour;
                    Face(At(low,p),At(low,q),At(high,q),At(high,p),Normal(p),Normal(q),white,
                        a*Mathf.Deg2Rad*low.x,low.y);
                    if(!lined)continue;
                    Face(At(low,p,-.025f),At(low,q,-.025f),At(high,q,-.025f),At(high,p,-.025f),
                        -Normal(p),-Normal(q),j%6==0?Nickel:Graphite);
                    if(low.y<=0)
                        Face(At(low,p,-.025f),At(low,q,-.025f),At(low,q),At(low,p),-Y,-Y,Alloy);
                }
                if(!lined)return;
                for(int end=-1;end<=1;end+=2)
                {
                    var p=Ray(end*half);
                    var q=Ray(end*(half-Mathf.Min(1.55f,.016f*Mathf.Rad2Deg/low.x)));
                    var n=end*Tangent(p);
                    Face(At(low,p),At(low,p,-.025f),At(high,p,-.025f),At(high,p),n,n,Nickel);
                    if(high.x==0)continue;
                    Face(At(low,p,.002f),At(low,q,.002f),At(high,q,.002f),At(high,p,.002f),Normal(p),Normal(q),Graphite);
                    var bottom=At(low,p,-.034f);
                    var top=At(high,p,-.034f);
                    Tube(bottom,top,.013f,.013f,Alloy,5);
                    float length=V.Distance(bottom,top);
                    int locks=Mathf.Clamp(Mathf.FloorToInt(length/1.3f),1,10);
                    for(int i=0;i<locks;i++)
                    {
                        var mount=V.Lerp(bottom,top,(i+.5f)/locks);
                        Box(mount-n*.032f,Tangent(p)*.088f,(top-bottom).normalized*.082f,Normal(p)*.044f,Copper);
                    }
                }
            }

            // A wide lower section returns to the machined seat below the
            // payload. Every joint is closed by two faces through the skin.
            if(skin.FirstRib<0)
            {
                Frustum(skin.Seat,nodes[0],Alloy,true);
                Vector2 Lip(float t)=>Vector2.Lerp(skin.Seat,nodes[0],t)+Vector2.right*.004f;
                Frustum(Lip(.12f),Lip(.48f),Graphite,false);
                Frustum(Lip(.7f),Lip(.82f),Nickel,false);
            }
            for(int k=1;k<nodes.Count;k++)
            {
                var a=nodes[k-1];
                var b=nodes[k];
                Frustum(a,b,Enamel,true);
                Vector2 BandEdge(float t)=>Vector2.Lerp(a,b,t)+Vector2.right*.0035f;
                float trim=Mathf.Min(.12f,.018f/(b-a).magnitude);
                Frustum(BandEdge(0),BandEdge(trim),k==1?Graphite:Nickel,false);
                if(k==1)
                {
                    float stop=Mathf.Min(.61f,.145f/(b.y-a.y));
                    Frustum(BandEdge(trim),BandEdge(stop),Lapis,false);
                    Frustum(BandEdge(stop),BandEdge(stop+trim),Amber,false);
                }
                if(b.x==0)
                {
                    Frustum(BandEdge(.82f),BandEdge(.89f),Lapis,false);
                    Frustum(BandEdge(.89f),b,Nickel,false);
                }
                if(k!=longest)continue;
                // Broken blue chevrons, three service marks and a latch port
                // are laid on the local tangent, following custom tapered skins.
                var mid=Vector2.Lerp(a,b,.56f);
                var along=(At(b,V.right)-At(a,V.right)).normalized;
                var normal=new V(along.y,-along.x,0);
                var front=At(mid,V.right)+normal*.003f;
                float size=Mathf.Min(.48f,mid.x*.36f,(b-a).magnitude*.22f);
                for(int j=-1;j<=1;j++)
                {
                    var p=front+V.forward*(size*.24f*j);
                    var sign=(along-V.forward*.26f).normalized;
                    Box(p+sign*(size*j*.12f),sign*size*(.84f+.23f*j),V.forward*size*.14f,normal*.006f,
                        j==1?Amber:j==0?Blue:Lapis);
                }
                if((b-a).magnitude<.92f)continue;
                var port=At(Vector2.Lerp(a,b,.19f),V.right);
                float r=Mathf.Min(.105f,mid.x*.13f);
                Tube(port-normal*.01f,port+normal*.01f,r,r,Nickel,18);
                Tube(port+normal*.01f,port+normal*.014f,r*.82f,r*.82f,Seal,18);
                Tube(port+normal*.014f,port+normal*.017f,r*.59f,r*.59f,Alloy,18);
            }
        }
    }

    internal sealed partial class VehicleAssets
    {
        // Repeated drag previews reuse meshes. A shape is stable in flight,
        // but the editor can see hundreds of different profiles in one visit.
        readonly Dictionary<string,Mesh> shells=new();
        public Mesh Skin(FairingLeaf leaf)
        {
            string key=leaf.Skin.Key;
            if(!shells.TryGetValue(key,out var mesh))
                shells[key]=mesh=VehicleTooling.Panel(leaf);
            return mesh;
        }

        public void RetainSkins(HashSet<string> required)
        {
            if(shells.Count==0)return;
            var stale=new List<string>();
            foreach(var pair in shells)
            {
                if(required!=null && required.Contains(pair.Key))continue;
                Object.Destroy(pair.Value);
                stale.Add(pair.Key);
            }
            foreach(string k in stale)shells.Remove(k);
        }
    }
}
