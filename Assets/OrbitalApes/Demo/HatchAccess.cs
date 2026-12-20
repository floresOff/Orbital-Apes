using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // One combined ladder in the hatch frame, or a dynamic braided safety line.
    // These meshes share the suit hardware material and live only for this EVA.
    internal sealed class HatchAccess : IDisposable
    {
        readonly Transform node;
        readonly Mesh mesh;
        const int Segments=28;
        static readonly Color32 Alloy=new(184,197,203,255),Rubber=new(44,59,73,255),
            Tape=new(249,157,31,255),Beacon=new(95,228,251,240);
        readonly V[] rope;

        internal enum Kind { Ladder, Rail, Cable }

        public HatchAccess(int layer,Material paint,Kind kind,float length=0)
        {
            bool orbital=kind==Kind.Cable;
            mesh=new Mesh{name=orbital?"Леер" : kind==Kind.Rail?"Поручни люка":"Штурмтрап"};
            var go=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer)){layer=layer};
            node=go.transform;
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=paint;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            if(orbital)
            {
                mesh.MarkDynamic();
                rope=new V[(Segments+1)*5];
                var colors=new Color32[rope.Length];
                var faces=new int[Segments*24];
                for(int i=0;i<rope.Length;i++)colors[i]=i%5==1?Alloy:i/5%8==0?Rubber:Tape;
                int t=0;
                for(int i=0;i<Segments;i++)
                    for(int j=0;j<4;j++)
                    {
                        int k=i*5+j;
                        faces[t++]=k;faces[t++]=k+5;faces[t++]=k+6;
                        faces[t++]=k;faces[t++]=k+6;faces[t++]=k+1;
                    }
                mesh.vertices=rope;mesh.colors32=colors;mesh.triangles=faces;
            }
            else Build(kind==Kind.Rail?0:Mathf.Clamp(length,.18f,96));
        }

        void Build(float length)
        {
            var points=new List<V>();
            var normals=new List<V>();
            var colors=new List<Color32>();
            var ids=new List<int>();
            void Rod(V begin,V end,float radius,Color32 paint)
            {
                var axis=(end-begin).normalized;
                var u=V.Cross(axis,Mathf.Abs(axis.z)>.92f?V.right:V.forward).normalized;
                var v=V.Cross(axis,u);
                int start=points.Count;
                const int sides=8;
                for(int i=0;i<=sides;i++)
                {
                    float angle=i*(2*Mathf.PI/sides);
                    var n=Mathf.Cos(angle)*u+Mathf.Sin(angle)*v;
                    points.Add(begin+n*radius);points.Add(end+n*radius);
                    normals.Add(n);normals.Add(n);
                    colors.Add(paint);colors.Add(paint);
                    int k=start+2*i;
                    if(i==sides)continue;
                    ids.Add(k);ids.Add(k+2);ids.Add(k+3);
                    ids.Add(k);ids.Add(k+3);ids.Add(k+1);
                }
            }
            // The folding supports use the grip centres of Chip's Grab pose.
            if(length==0)
            {
                foreach(int hand in new[]{-1,1})
                {
                    var elbow=new V(.341f*hand,.454f,.212f);
                    var foot=new V(.342f*hand,.402f,-.41f);
                    Rod(foot,elbow,.012f,Alloy);
                    Rod(foot+V.up*.11f,elbow,.010f,Rubber);
                    Rod(foot-V.up*.053f,foot+V.up*.13f,.019f,Alloy);
                    Rod(elbow,elbow+V.up*.081f,.012f,Tape);
                    Rod(elbow+V.up*.081f,new V(hand*.118f,.535f,.212f),.014f,Tape);
                    Rod(new V(hand*.258f,.535f,.212f),new V(hand*.124f,.535f,.212f),.018f,Rubber);
                    Rod(new V(hand*.120f,.535f,.212f),new V(hand*.109f,.535f,.212f),.019f,Beacon);
                }
            }
            else
            {
                foreach(int side in new[]{-1,1})
                {
                    var a=new V(.221f*side,0,0);
                    Rod(a-V.up*length,a+V.up*.39f,.016f,Alloy);
                    Rod(a+V.up*.39f,a+new V(0,.39f,-.64f),.018f,Tape);
                    Rod(a+V.up*.36f,a+V.up*.41f,.021f,Beacon);
                    Rod(a,a-V.forward*.54f,.024f,Rubber);
                    Rod(a-V.up*length,a-V.up*(length-.066f),.025f,Rubber);
                }
                int steps=Mathf.Max(1,Mathf.RoundToInt(length/.216f));
                for(int i=0;i<=steps;i++)
                {
                    var p=V.down*(i*length/steps);
                    Rod(p-V.right*.23f,p+V.right*.23f,.016f,i%4==0?Tape:Alloy);
                    Rod(p-V.right*.135f,p+V.right*.135f,.018f,Rubber);
                }
            }
            mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetColors(colors);
            mesh.SetTriangles(ids,0);mesh.UploadMeshData(true);
        }

        internal void Stow()=>node.gameObject.SetActive(false);

        internal void MountRail(V origin,Quaternion facing,float extent)
        {
            node.gameObject.SetActive(extent>.002f);
            node.SetPositionAndRotation(origin-facing*V.forward*(.41f*(1-extent)),facing);
            node.localScale=new V(1,1,Mathf.Max(.005f,extent));
        }

        internal void Place(V origin,Quaternion facing,float extent)
        {
            node.SetPositionAndRotation(origin,facing);
            node.localScale=new V(1,Mathf.Max(.005f,extent),1);
            node.gameObject.SetActive(extent>.002f);
        }

        // The winch limit is hatch-to-suit in the simulation. The short
        // visible lead is routed round the cabin before it reaches the pack.
        // Work in camera-relative metres, including during an origin shift.
        readonly V[] centreLine=new V[Segments+1];

        internal void Tether(V port,V backpack,V cabin,V side,V up,float hull)
        {
            node.position=port;
            var span=backpack-port;
            if(span.sqrMagnitude<=.0625f){node.gameObject.SetActive(false);return;}
            var r0=V.ProjectOnPlane(port-cabin,up);
            var r1=V.ProjectOnPlane(backpack-cabin,up);
            var start=r0.normalized;
            var around=V.Cross(up,start);
            float altitude=V.Dot(backpack-cabin,up),rise=V.Dot(span,up);
            const float radius=1.04f;
            float angle=Mathf.Atan2(V.Dot(r1,around),V.Dot(r1,start));
            float length=r1.magnitude;
            float tangent=Mathf.Acos(Mathf.Clamp01(radius/Mathf.Max(length,.001f)));
            float sweep=angle-Mathf.Sign(angle)*tangent;
            // Allocate segments to the bend itself even at full extension.
            bool inside=length<radius;
            if(Mathf.Abs(angle)>tangent || inside)
            {
                const int bends=14;
                float arc=radius*Mathf.Abs(sweep);
                float flat=inside?radius-length:Mathf.Sqrt(Mathf.Max(0,length*length-radius*radius));
                float rest=inside && (altitude>1.1f || altitude< -hull)?1:arc/Mathf.Max(.001f,arc+flat);
                for(int i=1;i<=bends;i++)
                {
                    float f=(float)i/bends;
                    var direction=start*Mathf.Cos(sweep*f)+around*Mathf.Sin(sweep*f);
                    centreLine[i]=direction*radius-r0+up*(rise*rest*f);
                }
                for(int i=bends+1;i<Segments;i++)
                    centreLine[i]=V.Lerp(centreLine[bends],span,(float)(i-bends)/(Segments-bends));
            }
            else
            {
                float slack=Mathf.Clamp(.21f-span.magnitude*.0065f,0,.2f);
                for(int i=1;i<Segments;i++)
                {
                    float f=(float)i/Segments;
                    centreLine[i]=span*f+(side*.47f-up)*(slack*4*f*(1-f));
                }
            }
            centreLine[0]=V.zero;
            centreLine[Segments]=span;
            var a=side;
            for(int i=0;i<=Segments;i++)
            {
                var p=centreLine[i];
                var d=(centreLine[Math.Min(i+1,Segments)]-centreLine[Math.Max(i-1,0)]).normalized;
                if(d.sqrMagnitude<.1f)d=span.normalized;
                a=V.ProjectOnPlane(a,d);
                if(a.sqrMagnitude<.0001f)a=V.Cross(d,Mathf.Abs(V.Dot(up,d))<.8f?up:side);
                a.Normalize();
                var b=V.Cross(d,a);
                int j=5*i;
                rope[j]=rope[j+4]=p+a*.008f;
                rope[j+1]=p+b*.008f;
                rope[j+2]=p-a*.008f;
                rope[j+3]=p-b*.008f;
            }
            mesh.vertices=rope;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            node.gameObject.SetActive(true);
        }

        public void Dispose()
        {
            if(node){node.gameObject.SetActive(false);Object.Destroy(node.gameObject);}
            Object.Destroy(mesh);
        }
    }
}
