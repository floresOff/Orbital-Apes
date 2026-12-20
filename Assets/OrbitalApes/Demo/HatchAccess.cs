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

        public HatchAccess(int layer,Material paint,float length,bool orbital)
        {
            mesh=new Mesh{name=orbital?"Леер":"Штурмтрап"};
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
            else Build(Mathf.Clamp(length,.18f,96));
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
            mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetColors(colors);
            mesh.SetTriangles(ids,0);mesh.UploadMeshData(true);
        }

        internal void Place(V origin,Quaternion facing,float extent)
        {
            node.SetPositionAndRotation(origin,facing);
            node.localScale=new V(1,Mathf.Max(.005f,extent),1);
            node.gameObject.SetActive(extent>.002f);
        }

        internal void Tether(V port,V backpack,V side,V down)
        {
            node.position=port;
            var span=backpack-port;
            var d=span.normalized;
            var a=V.Cross(d,down).normalized;
            if(a.sqrMagnitude<.1f)a=V.Cross(d,side).normalized;
            var b=V.Cross(d,a);
            float slack=Mathf.Clamp(.21f-span.magnitude*.0065f,0,.2f);
            for(int i=0;i<=Segments;i++)
            {
                float f=(float)i/Segments;
                var p=span*f+(down+.47f*side)*(slack*4*f*(1-f));
                int j=5*i;
                rope[j]=rope[j+4]=p+a*.008f;
                rope[j+1]=p+b*.008f;
                rope[j+2]=p-a*.008f;
                rope[j+3]=p-b*.008f;
            }
            mesh.vertices=rope;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            node.gameObject.SetActive(span.magnitude>.25f);
        }

        public void Dispose()
        {
            if(node){node.gameObject.SetActive(false);Object.Destroy(node.gameObject);}
            Object.Destroy(mesh);
        }
    }
}
