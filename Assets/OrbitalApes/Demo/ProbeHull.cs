using System.Collections.Generic;
using UnityEngine;

namespace OrbitalApes.Demo
{
    // One static mesh in metres. The aperture faces local -Z.
    internal static class ProbeHull
    {
        public static Mesh Build(LandingTest? land=null,bool glider=false,bool cone=false)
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

            if(glider)
            {
                var z=Vector3.forward;
                Barrel(-z*2.7f,z*1.1f,.075f,.28f,ceramic);
                Barrel(z*1.1f,z*1.82f,.28f,.05f,gold);
                Barrel(new Vector3(0,.14f,-.2f),new Vector3(0,.18f,.95f),.27f,.15f,glass);
                for(int s=-1;s<=1;s+=2)
                {
                    Box(new Vector3(s*1.66f,0,0),3.3f,.14f,1.22f,ceramic);
                    Box(new Vector3(s*3.96f,.07f,-.13f),1.3f,.11f,.88f,gold);
                    Box(new Vector3(s*4.68f,.18f,-.14f),.13f,.46f,.8f,dark);
                    Box(new Vector3(s*.7f,.17f,-2.36f),1.4f,.09f,.48f,ceramic);
                }
                Box(new Vector3(0,.38f,-2.32f),.09f,.8f,.55f,gold);
            }
            else if(cone)
            {
                Barrel(-Vector3.up,-Vector3.up*.83f,.01f,1,dark);
                Barrel(-Vector3.up*.83f,Vector3.up*.52f,1,.28f,silver);
                Barrel(Vector3.up*.52f,Vector3.up,.28f,.01f,gold);
            }
            else if(land.HasValue)
            {
                if(land==LandingTest.Bounce)
                {
                    for(int i=-16;i<16;i++)
                    {
                        float a=i*Mathf.PI/32,b=(i+1)*Mathf.PI/32;
                        Barrel(Vector3.up*Mathf.Sin(a),Vector3.up*Mathf.Sin(b),Mathf.Cos(a),Mathf.Cos(b),
                            i==-1 || i==0?gold:silver,48);
                    }
                }
                else if(land==LandingTest.Drop || land==LandingTest.Entry)
                {
                    void Ring(float lo,float hi,float a,float b,Color c)=>Barrel(Vector3.up*lo,Vector3.up*hi,a,b,c,48);
                    Ring(-1,-.82f,.01f,1,dark);
                    Ring(-.82f,-.68f,1,1,silver);
                    Ring(-.68f,-.48f,1,.97f,gold);
                    Ring(-.48f,.5f,.97f,.61f,ceramic);
                    Ring(.5f,.66f,.61f,.54f,glass);
                    Ring(.66f,.94f,.54f,.43f,ceramic);
                    Ring(.94f,.99f,.43f,0,gold);
                    for(int i=0;i<8;i++)
                    {
                        var dir=Quaternion.Euler(0,i*45,0)*Vector3.forward;
                        Barrel(dir*.94f-Vector3.up*.48f,dir*.61f+Vector3.up*.49f,.055f,.029f,silver,8);
                    }
                    if(land==LandingTest.Entry) Ring(.98f,1.95f,.25f,.01f,gold);
                }
                else
                {
                    Box(default,1.94f,1.94f,1.94f,ceramic);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Box(Vector3.up*(sign*.88f),2,.24f,2,dark);
                        Box(Vector3.up*(sign*.68f),1.98f,.15f,1.98f,gold);
                        Box(Vector3.forward*(sign*.98f),1.42f,1.04f,.04f,cell);
                        Box(Vector3.right*(sign*.98f),.04f,1.04f,1.42f,glass);
                        for(int i=-2;i<=2;i++)
                            Box(new Vector3(i*.25f,0,sign*1.005f),.018f,1.04f,.01f,silver);
                    }
                }
            }
            else
            {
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
            }
            var mesh=new Mesh{name=land.HasValue?"Contact test":"OA • Scout"};
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(tris,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
