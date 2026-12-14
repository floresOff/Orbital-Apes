using System.Collections.Generic;
using UnityEngine;

namespace OrbitalApes.Demo
{
    // One static mesh in metres. The aperture faces local -Z.
    internal static class ProbeHull
    {
        public static Mesh Build()
        {
            var points=new List<Vector3>();
            var colors=new List<Color>();
            var tris=new List<int>();
            Color silver=new(.51f,.61f,.72f,.83f),dark=new(.032f,.05f,.09f,.64f),
                ceramic=new(.84f,.88f,.94f,.38f),gold=new(.98f,.48f,.076f,.9f),
                cell=new(.027f,.094f,.32f,.92f),glass=new(.015f,.22f,.33f,1);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color)
            {
                int i=points.Count;
                points.Add(a);points.Add(b);points.Add(c);points.Add(d);
                for(int j=0;j<4;j++) colors.Add(color);
                tris.Add(i);tris.Add(i+1);tris.Add(i+2);
                tris.Add(i+2);tris.Add(i+3);tris.Add(i);
            }
            void Box(Vector3 centre,float x,float y,float z,Color color)
            {
                Vector3 u=Vector3.right*(x/2),v=Vector3.up*(y/2),w=Vector3.forward*(z/2);
                for(int side=0;side<2;side++)
                {
                    var p=centre+w;
                    Quad(p-u-v,p+u-v,p+u+v,p-u+v,color);
                    p=centre+u;
                    Quad(p-v-w,p+v-w,p+v+w,p-v+w,color);
                    p=centre+v;
                    Quad(p-u-w,p+u-w,p+u+w,p-u+w,color);
                    u=-u;v=-v;w=-w;
                }
            }
            void Barrel(Vector3 a,Vector3 b,float ra,float rb,Color color,int count=24)
            {
                var n=(b-a).normalized;
                var x=Vector3.Cross(n,Mathf.Abs(n.y)<.8?Vector3.up:Vector3.forward).normalized;
                var y=Vector3.Cross(n,x);
                Vector3 Ray(int j)=>x*Mathf.Cos(j*2*Mathf.PI/count)+y*Mathf.Sin(j*2*Mathf.PI/count);
                for(int j=0;j<count;j++)
                {
                    var p=Ray(j);var q=Ray(j+1);
                    Quad(a+p*ra,a+q*ra,b+q*rb,b+p*rb,color);
                }
            }

            Box(default,1.56f,1.32f,1.48f,gold);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Box(new Vector3(0,0,.74f*sign),1.65f,1.38f,.085f,silver);
                Box(new Vector3(0,.64f*sign,0),1.64f,.09f,1.36f,dark);
                Box(new Vector3(.80f*sign,0,0),.09f,1.30f,1.26f,ceramic);
                Barrel(new Vector3(.83f*sign,0,0),new Vector3(1.6f*sign,0,0),.12f,.09f,dark);
                Box(new Vector3(1.2f*sign,0,0),.22f,.32f,.31f,gold);
                for(int panel=0;panel<2;panel++)
                {
                    float p=sign*(2.61f+panel*2.15f);
                    Box(new Vector3(p,0,0),2.1f,1.76f,.075f,silver);
                    Box(new Vector3(p,0,0),2.03f,1.69f,.081f,dark);
                    for(int i=0;i<8;i++)
                    for(int j=0;j<6;j++)
                    {
                        float x=p+(i-3.5f)*.25f,y=(j-2.5f)*.275f;
                        Box(new Vector3(x,y,0),.236f,.26f,.089f,cell);
                        Box(new Vector3(x,y,0),.009f,.26f,.091f,silver);
                    }
                }
                for(int j=0;j<4;j++)
                    Box(new Vector3(.60f*sign,.14f+j*.124f,-.80f),.25f,.066f,.045f,dark);
                Box(new Vector3(.60f*sign,-.35f,-.83f),.24f,.27f,.14f,ceramic);
                var a=new Vector3(.63f*sign,-.65f,.43f);
                Barrel(a,a+new Vector3(.46f*sign,-1.3f,0),.027f,.012f,silver,8);
            }
            void Lens(float z,float r,Color color)
            {
                var p=new Vector3(0,-.09f,z);
                Barrel(p+Vector3.forward*.14f,p,r,r,color);
                Barrel(p,p-Vector3.forward*.001f,r,0,color);
            }
            Lens(-.91f,.5f,dark);Lens(-1.04f,.42f,gold);Lens(-1.15f,.34f,silver);
            Lens(-1.22f,.30f,dark);Lens(-1.23f,.22f,glass);
            var basePoint=new Vector3(0,1.22f,0);
            var axis=new Vector3(.41f,.84f,-.48f).normalized;
            Barrel(Vector3.up*.65f,basePoint,.15f,.09f,silver);
            Barrel(basePoint,basePoint+axis*.15f,.13f,.51f,gold);
            Barrel(basePoint+axis*.15f,basePoint+axis*.33f,.51f,.83f,ceramic);
            Barrel(basePoint,basePoint+axis*.78f,.026f,.018f,silver);
            Barrel(basePoint+axis*.70f,basePoint+axis*.81f,.08f,.055f,dark);
            var mesh=new Mesh{name="OA • Scout"};
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(tris,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
