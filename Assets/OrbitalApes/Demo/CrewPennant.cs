using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace OrbitalApes.Demo
{
    // One light, two-sided standard. Local origin is the grip, +Y along the staff,
    // +X along the rigid top batten. A landed flag can stand on its ferrule.
    internal sealed class CrewPennant : IDisposable
    {
        public const float Width=1.09f,Height=.45f,Top=.57f,Bottom=-.45f;
        public static readonly Vector3 Inscription=new(.533f*Width,Top-.5f*Height,0);
        readonly Mesh mesh;
        readonly Material material;
        static readonly int Motion=Shader.PropertyToID("_Motion");
        public readonly Transform Staff;

        internal CrewPennant(int layer,Sprite mark)
        {
            mesh=Build();
            material=new Material(Resources.Load<Shader>("CrewPennant")) {name="OA • вышивка"};
            material.SetTexture("_Mark",mark.texture);
            var pole=new GameObject("Вымпел • Венец",typeof(MeshFilter),typeof(MeshRenderer)){layer=layer};
            pole.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=pole.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.sharedMaterial=material;
            Staff=pole.transform;
            Move(0,0,false);
        }

        internal void Move(float seconds,float impulse,bool inscription,float light=1)=>
            material.SetVector(Motion,new Vector4(seconds,impulse,inscription?1:0,light));

        static Mesh Build()
        {
            var v=new List<Vector3>(420);
            var n=new List<Vector3>(420);
            var uv=new List<Vector2>(420);
            var triangles=new List<int>(1700);
            void Quad(int a,int b,int c,int d)
            {
                triangles.Add(a);triangles.Add(c);triangles.Add(b);
                triangles.Add(b);triangles.Add(c);triangles.Add(d);
            }
            const int strips=28,rows=6;
            for(int j=0;j<=rows;j++)
            for(int i=0;i<=strips;i++)
            {
                float u=i/(float)strips,t=j/(float)rows;
                int a=v.Count;
                v.Add(new Vector3(.012f+u*Width,Top-(1-t)*Height,0));
                uv.Add(new Vector2(u,t));
                n.Add(Vector3.back);
                if(i<strips && j<rows)Quad(a,a+1,a+1+strips,a+2+strips);
            }

            void Tube(float from,float to,float radius,bool gold=false,bool horizontal=false)
            {
                const int sides=10;
                int start=v.Count;
                for(int i=0;i<=sides;i++)
                {
                    float angle=2*Mathf.PI*i/sides;
                    var dir=horizontal?new Vector3(0,Mathf.Cos(angle),Mathf.Sin(angle)):
                        new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    for(int k=0;k<2;k++)
                    {
                        float l=k==0?from:to;
                        v.Add(radius*dir+(horizontal?new Vector3(l,Top+.004f,0):Vector3.up*l));
                        uv.Add(new Vector2(gold?-2:-1,0));
                        n.Add(dir);
                    }
                    int id=start+i*2;
                    if(i<sides)Quad(id,id+1,id+2,id+3);
                }
            }
            Tube(Bottom,Top+.038f,.0095f);
            Tube(Bottom,Bottom+.035f,.014f,true);
            Tube(-.071f,.071f,.013f,true);
            Tube(Top+.009f,Top+.045f,.021f,true);
            Tube(Top-Height-.015f,Top-Height+.024f,.017f,true);
            Tube(0,Width+.014f,.006f,false,true);
            var mesh=new Mesh{name="OA • флаг и мачта"};
            mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            var bounds=mesh.bounds;
            bounds.Expand(.18f);mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Dispose()
        {
            if(Staff){Staff.gameObject.SetActive(false);Object.Destroy(Staff.gameObject);}
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
