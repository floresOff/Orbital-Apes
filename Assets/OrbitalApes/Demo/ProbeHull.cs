using System.Collections.Generic;
using UnityEngine;

namespace OrbitalApes.Demo
{
    // One static mesh in metres. The aperture faces local -Z.
    internal static class ProbeHull
    {
        public static Mesh Build(LandingTest? land=null,bool glider=false,bool cone=false,int launch=0,
            LaunchGantry? gantry=null)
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
                void Face(Vector3 d,Vector3 r,Vector3 t)
                {
                    Vector3 p=centre+d;
                    Quad(p-r-t,p+r-t,p+r+t,p-r+t,color);
                }
                // Right-handed tangents on both sides, including the upper
                // deck. Single-sided materials must show all exterior faces.
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Face(w*sign,u*sign,v);
                    Face(u*sign,v*sign,w);
                    Face(v*sign,w*sign,u);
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

            if(launch>0)
            {
                var y=Vector3.up;
                var red=new Color(.9f,.082f,.025f,1);
                var mint=new Color(.12f,.84f,.72f,1);
                void Ring(float lo,float hi,float r,float s,Color paint)=>Barrel(y*lo,y*hi,r,s,paint,48);
                if(launch==3)
                {
                    Ring(-.96f,-.89f,.002f,.76f,dark);
                    Ring(-.89f,-.73f,.76f,1,dark);
                    Ring(-.73f,-.62f,1,1,silver);
                    Ring(-.62f,-.57f,1,1.015f,red);
                    Ring(-.57f,-.3f,1,.98f,ceramic);
                    Ring(-.3f,-.22f,.98f,.95f,dark);
                    Ring(-.22f,.46f,.95f,.71f,ceramic);
                    Ring(.46f,.7f,.71f,.55f,silver);
                    Ring(.7f,.76f,.55f,.52f,red);
                    Ring(.76f,.9f,.52f,.42f,dark);
                    Ring(.9f,.96f,.42f,.005f,ceramic);
                    for(int i=0;i<12;i++)
                    {
                        var arm=Quaternion.Euler(0,i*30,0)*Vector3.forward;
                        Barrel(arm*.97f-y*.48f,arm*1.013f-y*.48f,.042f,.04f,silver,10);
                        if(i%3!=0) continue;
                        Barrel(arm*.78f+y*.19f,arm*.91f+y*.19f,.204f,.17f,dark);
                        Barrel(arm*.91f+y*.19f,arm*.926f+y*.19f,.151f,.002f,glass);
                        // Four small recessed lenses just above the pressure shell.
                        var joint=arm*.56f+y*.665f;
                        Barrel(joint-arm*.027f,joint+arm*.031f,.076f,.068f,dark,12);
                        Barrel(joint+arm*.031f,joint+arm*.044f,.054f,.052f,silver,12);
                        Barrel(joint+arm*.044f,joint+arm*.053f,.052f,.002f,new Color(.076f,.91f,.83f,.1f),12);
                    }
                    string[] label={"111101101101111","010101111101101","111100100100111","010110010010111"};
                    for(int sign=-1;sign<=1;sign+=2)
                    for(int letter=0;letter<4;letter++)
                    for(int j=0;j<15;j++) if(label[letter][j]=='1')
                    {
                        float a=(letter*4+j%3-7)*.039f;
                        Box(new Vector3(-sign*Mathf.Sin(a),-.355f-j/3*.038f,sign*Mathf.Cos(a)*.997f),
                            .038f,.04f,.04f,letter<2?dark:red);
                    }
                }
                else if(launch==4)
                {
                    Barrel(Vector3.zero,y*.8f,.065f,.051f,silver,12);
                    Barrel(y*.8f,y,.045f,.055f,red,12);
                    Barrel(y*.95f,y,.128f,.15f,dark,16);
                    Barrel(y,y*1.002f,.15f,.001f,silver,16);
                }
                else if(launch==5)
                {
                // The object has unit skirt radius and a unit suspension rise.
                // Inflation and the two real deployment scales live in RenderC1.
                const int cells=24,sectors=6,rows=16,steps=cells*sectors;
                var band=new Color(.025f,.039f,.069f,.35f);
                var binding=new Color(.54f,.56f,.59f,.61f);
                var rope=new Color(.62f,.72f,.81f,.82f);
                var ivory=new Color(.97f,.88f,.72f,.3f);
                var signal=new Color(.91f,.103f,.032f,.29f);
                Vector3 Bearing(int j)
                {
                    float a=2*Mathf.PI*(j%steps)/steps;
                    return new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                }
                Vector3 Gore(int j,int k)
                {
                    float b=k*(1.482f/rows);
                    float bulge=Mathf.Sin(Mathf.PI*(j%sectors)/sectors);
                    float r=Mathf.Cos(b)*(1+.035f*bulge);
                    // The scalloped hem carries load at the radial seams.
                    float yRise=.46f*Mathf.Sin(b)+bulge*(.006f+.015f*Mathf.Pow(1-k/(float)rows,4));
                    return Bearing(j)*r+y*(1+yRise);
                }
                for(int j=0;j<steps;j++)
                {
                    int panel=j/sectors;
                    for(int k=0;k<rows;k++)
                    {
                        bool white=panel%3==0;
                        Color tone=k==0 || k==rows-1?band:k==rows-2?ivory:white?ivory:signal;
                        Quad(Gore(j,k),Gore(j+1,k),Gore(j+1,k+1),Gore(j,k+1),tone);
                    }
                    // Reinforced lip around the working apex vent.
                    var a=Gore(j,rows);var b=Gore(j+1,rows);
                    Quad(a,b,b-y*.023f,a-y*.023f,binding);
                }
                for(int group=0;group<4;group++)
                {
                    var arm=Bearing((group*6+3)*sectors);
                    var riser=arm*.017f;
                    var junction=arm*.052f+y*.099f;
                    Barrel(riser,junction,.0046f,.0036f,band,7);
                    Barrel(junction-y*.009f,junction+y*.005f,.0062f,.005f,silver,8);
                    for(int i=0;i<6;i++)
                    {
                        int j=(group*6+i)*sectors;
                        var hem=Gore(j,0);
                        Barrel(junction,hem,.00155f,.00116f,rope,5);
                        var tab=Vector3.Cross(y,Bearing(j))*.012f;
                        var tie=Vector3.Lerp(junction,hem,.948f);
                        Quad(tie-tab*.23f,tie+tab*.23f,hem+tab,hem-tab,band);
                        for(int k=0;k<rows;k++)
                        {
                            var a=Gore(j,k);
                            var b=Gore(j,k+1);
                            var seam=tab*.32f;
                            // Fold tape along the actual seam, clear of the fabric.
                            var offset=.0023f*(Bearing(j)+y*.55f);
                            Quad(a-seam+offset,a+seam+offset,b+seam+offset,b-seam+offset,binding);
                        }
                    }
                }
                }
                else if(launch==1)
                {
                    Ring(0,1.08f,.75f,.31f,dark);
                    for(int i=0;i<9;i++)
                    {
                        float a=i*.107f,r=.75f-.407f*a;
                        Ring(a,a+.037f,r+.026f,r+.026f,i==0?silver:gold);
                    }
                    Ring(1,1.51f,.64f,1,silver);
                    Ring(1.51f,3,1,1,dark);
                    Ring(3,14.4f,1,1,ceramic);
                    Ring(14.4f,15.38f,1,.93f,dark);
                    Ring(15.38f,16.3f,.93f,.69f,ceramic);
                    Ring(16.3f,17.92f,.69f,.08f,silver);
                    Ring(17.92f,18,.08f,.006f,red);
                    foreach(float a in new[]{2.8f,3.4f,8.2f,9f,13.7f,14.35f})
                    {
                        Ring(a,a+.12f,1.03f,1.03f,dark);
                        Ring(a+.12f,a+.16f,1.023f,1.023f,silver);
                    }
                    Ring(8.35f,9,1.008f,1.008f,red);
                    Ring(13.89f,14.34f,1.012f,1.012f,glass);
                    for(int j=0;j<4;j++)
                    {
                        var arm=Quaternion.Euler(0,90*j,0)*Vector3.forward;
                        var edge=Vector3.Cross(arm,y)*.07f;
                        for(int sign=-1;sign<=1;sign+=2)
                            Quad(arm*.93f+y*1.6f+edge*sign,arm*1.89f+y*1.21f+edge*sign,
                                arm*1.89f+y*2.35f+edge*sign,arm*.93f+y*4.48f+edge*sign,dark);
                        Quad(arm*1.89f+y*1.21f+edge,arm*1.89f+y*2.35f+edge,
                            arm*1.89f+y*2.35f-edge,arm*1.89f+y*1.21f-edge,red);
                        Barrel(y*4+arm,y*13.7f+arm,.048f,.048f,silver,8);
                    }
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Box(new Vector3(1.004f*sign,11.4f,0),.052f,3.92f,.5f,ceramic);
                        // Stencilled OA / R1.
                        string[] marks={"111101101101111","010101111101101","111101110101101","010110010010111"};
                        for(int j=0;j<4;j++)
                        for(int k=0;k<15;k++) if(marks[j][k]=='1')
                            Box(new Vector3(sign*1.038f,13-j*.88f-k/3*.126f,sign*(1-k%3)*.125f),
                                .024f,.13f,.13f,j>=2?red:dark);
                    }
                }
                else
                {
                    // Launch zero is the nozzle plane. The recessed trench remains
                    // open through the front of the table, clear of the service arms.
                    Color concrete=new(.45f,.48f,.5f,.14f);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Box(new Vector3(s*12.1f,-2.16f,0),17.8f,.18f,42,concrete);
                        Box(new Vector3(s*3.22f,-1.47f,-6),.24f,1.3f,28,dark);
                        Box(new Vector3(s*3.22f,-.79f,-6),.32f,.11f,28,gold);
                        Box(new Vector3(s*4.74f,-1.13f,0),3.12f,1.89f,12,dark);
                        Box(new Vector3(s*4.74f,-.146f,0),3.16f,.18f,12,silver);
                        for(int j=-5;j<=5;j++)
                        {
                            Box(new Vector3(s*4.83f,-.044f,j),2.88f,.022f,.036f,dark);
                            Box(new Vector3(s*5.87f,-.022f,j),.54f,.03f,.62f,j%2==0?gold:dark);
                        }
                        for(int j=-1;j<=1;j+=2)
                        {
                            Box(new Vector3(s*1.95f,-.57f,j*1.97f),2.98f,.58f,.8f,dark);
                            Box(new Vector3(s*1.18f,-.22f,j*1.12f),.69f,.32f,.71f,silver);
                            Box(new Vector3(s*.87f,-.054f,j*.87f),.68f,.098f,.66f,gold);
                            Barrel(new Vector3(s*3.3f,-.5f,j*1.98f),new Vector3(s*1.04f,-.28f,j*1.06f),.21f,.18f,silver);
                            var post=new Vector3(s*18,-2,j*18);
                            Box(post+y*.95f,.16f,1.9f,.16f,dark);
                            Box(post+y*1.96f,.32f,.21f,.32f,mint);
                        }
                        Box(new Vector3(s*13,-2.03f,0),.18f,.05f,40,ceramic);
                        for(int j=-9;j<=9;j++)
                            Box(new Vector3(s*14,-2.02f,j*2),.34f,.06f,1.05f,gold);
                    }
                    Box(new Vector3(0,-2.15f,11.6f),6.4f,.18f,18.8f,concrete);
                    Box(new Vector3(0,-2.09f,-8.6f),6.4f,.14f,21.6f,dark);
                    for(int j=0;j<20;j++)
                        Box(new Vector3(0,-1.99f,-j),6.1f,.075f,.13f,silver);
                    Quad(new Vector3(-3,-2,-1),new Vector3(-3,-.48f,1.8f),new Vector3(3,-.48f,1.8f),new Vector3(3,-2,-1),silver);
                }
            }
            else if(glider)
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
            if(gantry.HasValue)gantry.Value.Complete(mesh,points,colors,tris);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
