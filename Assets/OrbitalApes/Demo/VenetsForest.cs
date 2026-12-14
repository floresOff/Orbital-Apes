using System.Collections.Generic;
using OrbitalApes.Planets;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed class VenetsForest
    {
        sealed class Batch
        {
            public Mesh mesh;
            public readonly Matrix4x4[] transforms=new Matrix4x4[511];
            public int count;
        }
        sealed class Cluster
        {
            public V center;
            public readonly List<(int kind,Matrix4x4 transform)> members=new();
        }
        readonly Plane[] planes=new Plane[6];
        readonly Dictionary<Vector2Int,Cluster> cells=new();
        readonly Batch[] batches=new Batch[16];
        public int Count {get; private set;}
        readonly Camera lens;
        // The inscribed drum of the assembly hall is opaque from all headings.
        // Test a conservative sphere around the plant against its projected section.
        static bool Hidden(V eye,V ground,float scale)
        {
            V target=ground+V.up*(9*scale);
            V segment=target-eye;
            float t=V.Dot(V.up*31-eye,segment)/Mathf.Max(.001f,segment.sqrMagnitude);
            float margin=20-19*scale*t;
            if(t<=0 || t>=1 || margin<=0) return false;
            V p=eye+segment*t;
            return p.x*p.x+p.z*p.z<margin*margin && Mathf.Abs(p.y-31)<margin+9;
        }
        public VenetsForest(VenetsRoads roads,List<Object> owner,Camera camera)
        {
            lens=camera;
            var random=new System.Random(18451);
            float F()=>(float)random.NextDouble();
            for(int i=0;i<batches.Length;i++)
            {
                var b=new VenetsMesh(i>=8);
                b.Flora(i%8);
                var mesh=b.Finish("Canopy "+i);
                batches[i]=new Batch{mesh=mesh};
                owner.Add(mesh);
            }
            for(int i=0;i<86500;i++)
            {
                float extent=i<25000?300:i<59500?780:1950;
                float x=(F()*2-1)*extent,z=(F()*2-1)*extent;
                if(!roads.Clear(x,z)) continue;
                float gap=999;
                for(int j=0;j<Venets.Sites.Length;j++)
                {
                    var site=Venets.Sites[j];
                    var q=Quaternion.Euler(0,-Venets.Heading(j),0)*
                        new V(x-site.At.x,0,z-site.At.z);
                    gap=Mathf.Min(gap,Mathf.Max(Mathf.Abs(q.x)-site.Span.x*.5f,Mathf.Abs(q.z)-site.Span.z*.5f));
                }
                if(gap<4 || z< -130 && z> -212 && x> -99 && x< -23 || (x>194 && z>100 && z<320 && x<370 && F()<.85f)) continue;
                float h=(float)VenetsRelief.Bed(x,z);
                if(h<1.6f || h>99 || z>460 && (h<11 || z>810)) continue;
                float slope=(float)System.Math.Abs(VenetsRelief.Bed(x+1,z+1)-h);
                float humidity=Mathf.PerlinNoise(31+x*.011f,74+z*.011f);
                bool park=gap<26 || x*x+z*z<252*252;
                float v=F();
                bool small=extent<500 && v<.64f;
                if(!small && F()>(park?.31f:.97f)*(.27f+humidity*1.17f)) continue;
                if(extent>790 && h<55 && F()<.42f) continue;
                int kind=slope>1.3f || h<2.1f?5:small?(v<.23f?6:v<.26f?7:4):
                    (F()<(park?.73f:h<12?.45f:.12f)?random.Next(2):random.Next(2,4));
                float size=(.61f+.87f*F())*(park?.73f:extent>790?.95f:.87f);
                if(kind==5)
                {
                    if(slope>1.3f && (extent>790 || h>37)) continue;
                    size*=Mathf.Clamp(slope*2,1,3);
                }
                var p=new V(x,(float)VenetsRelief.Local(x,z)-.1f,z);
                var key=new Vector2Int(Mathf.FloorToInt(x/72),Mathf.FloorToInt(z/72));
                if(!cells.TryGetValue(key,out var cell))
                    cells[key]=cell=new Cluster{center=new V(key.x*72+36,p.y,key.y*72+36)};
                cell.members.Add((kind,Matrix4x4.TRS(p,Quaternion.Euler(0,F()*360,0),new V(size,size*(.85f+.35f*F()),size))));
                Count++;
            }
        }

        public void Draw(Transform root,Material mat,CommandBuffer shadows)
        {
            var basis=root.localToWorldMatrix;
            GeometryUtility.CalculateFrustumPlanes(lens,planes);
            V eye=root.InverseTransformPoint(lens.transform.position);
            void Submit(Batch b)
            {
                if(b.count==0) return;
                var rp=new RenderParams(mat){camera=lens,worldBounds=new Bounds(root.position,V.one*6000),shadowCastingMode=ShadowCastingMode.Off};
                Graphics.RenderMeshInstanced(rp,b.mesh,0,b.transforms,b.count);
                shadows?.DrawMeshInstanced(b.mesh,0,mat,1,b.transforms,b.count);
                b.count=0;
            }
            foreach(var cell in cells.Values)
            {
                float d=V.Distance(cell.center,eye);
                if(d>2470) continue;
                if(d>580 && !GeometryUtility.TestPlanesAABB(planes,new Bounds(basis.MultiplyPoint3x4(cell.center),new V(260,300,260))))continue;
                foreach(var entry in cell.members)
                {
                    if(d>415 && entry.kind>=4 && entry.kind!=5) continue;
                    if(d>760 && entry.kind<5 && Hidden(eye,entry.transform.GetColumn(3),entry.transform.m11*1.28f)) continue;
                    var batch=batches[entry.kind+(d<368?0:8)];
                    batch.transforms[batch.count++]=basis*entry.transform;
                    if(batch.count==511) Submit(batch);
                }
            }
            foreach(var b in batches) Submit(b);
        }
    }

    internal sealed partial class VenetsMesh
    {
        // Crossed leaf fans at distance, individual fronds and broken crowns nearby.
        internal void Flora(int species)
        {
            const uint bark=0x604735;
            uint leaf=species switch{0=>0x547528,1=>0x7d942e,2=>0x426526,3=>0x254d27,4=>0x66852e,_=>0x859638};
            if(species==5){Ring(0,-.8f,0,1.3f,1.5f,.82f,0x776e59,7);Dome(.41f,.15f,0,.92f,0x877b67);return;}
            if(species==7){Beam(new V(-1,.11f,0),new V(2,.22f,.3f),.27f,bark);Beam(V.up*.11f,new V(.36f,.42f,1),.1f,bark);return;}
            if(species==6)
            {
                for(int j=0;j<14;j++){
                    var a=Rad(j*2.4f);
                    var t=V.Cross(a,V.up)*.072f;
                    var p=a*R(.12f,.8f);
                    Quad(p-t,p+t,p*1.25f+V.up*R(.29f,.95f),p*1.35f+V.up*.32f,leaf,V.up+a);
                }
                return;
            }
            bool palm=species<2;
            float tall=species switch{0=>13,1=>9,2=>11,3=>14,_=>1.1f};
            V crown=new V(palm?1.65f:0,tall,0);
            if(palm){
                var bend=crown*.5f+V.left*.46f;
                Beam(V.down*.8f,bend,.39f,bark);
                Beam(bend,crown,.31f,0x917455);
            }
            else Ring(0,-1,0,tall+1,.48f,.23f,bark,6);
            if(!palm)
            {
                float size=species==4?.27f:1;
                int fans=low?10:species==4?7:26;
                for(int j=0;j<fans;j++)
                {
                    float t=(float)j/fans;
                    var axis=Rad(j*2.4f);
                    var center=crown+size*(axis*t*6f+V.up*(R(1.2f,3.8f)-4*t));
                    float r=size*(low?R(3.9f,5.28f):R(1.81f,3.35f));
                    if(!low && j%4==1) Beam(crown-V.up*size*4,center,.18f*size,bark);
                    var a=V.Cross(axis,V.up)*r;
                    var b=(V.up*.72f-axis*(.52f+t*.37f))*r;
                    Quad(center-a-b,center+a-b,center+a+b,center-a+b,j%4==0?0x658231:leaf,V.up-axis*.42f,true);
                }
                return;
            }
            int count=low?9:19;
            for(int i=0;i<count;i++)
            {
                V a=Rad(i*2.4f),tangent=V.Cross(a,V.up);
                float f=(float)i/count;
                uint tone=i%4==0?0x8c9f39:i%3==0?0x355d25:leaf;
                {
                    float len=R(3.2f,5.1f);
                    V Point(float u)=>crown+a*(u*len)+V.up*(u*(6-4*f)-u*u*4.8f);
                    int n=low?2:6;
                    for(int j=0;j<n;j++)
                    {
                        float u=(float)j/n,v=(float)(j+1)/n;
                        V p=Point(u),q=Point(v);
                        V blade=tangent*(.15f+.55f*Mathf.Sin(v*3.1f));
                        V edge=blade*.86f;
                        Quad(p-edge,p+edge,q+blade,q-blade,tone,V.up);
                        if(!low && j>0) for(int s=-1;s<=1;s+=2)
                            Quad(p,p+blade*(1.46f*s)+V.down*.39f,q+blade*s+V.down*.27f,q,tone,V.up);
                    }
                }
            }
        }
    }
}
