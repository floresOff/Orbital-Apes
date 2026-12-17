using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VenetsMesh
    {
        // A shared tree skeleton for the global forest. Vary proportions per
        // seed in the vertex stage without changing the owner of the root.
        internal void WoodlandTree()
        {
            const uint bark=Wood;
            V fork=new(.31f,4.7f,-.41f);
            V[] spine={V.down*.68f,V.zero,new(.05f,.52f,.04f),new(.2f,1.5f,-.04f),
                       new(.12f,3.2f,-.17f),fork};
            float[] radius={.64f,.52f,.42f,.34f,.29f,.22f};
            const int sides=12;
            V Edge(int i,int row)
            {
                float a=i%sides*(2*Mathf.PI/sides);
                float rise=Mathf.Clamp01(1-spine[row].y/2);
                return Rad(a+.16f*row)*(radius[row]*(1+.08f*Mathf.Sin(3*a+row*.43f)
                    +rise*(i%2==0?.64f:.02f)));
            }
            for(int j=0;j<spine.Length-1;j++)
            for(int i=0;i<sides;i++){
                V a=Edge(i,j),b=Edge(i+1,j),c=Edge(i+1,j+1),d=Edge(i,j+1);
                int k=points.Count;
                Quad(spine[j]+a,spine[j]+b,spine[j+1]+c,spine[j+1]+d,bark,a+b);
                for(int s=0;s<4;s++){
                    int u=i+(s==1 || s==2?1:0),v=j+(s>1?1:0);
                    V tangent=Edge(u+1,v)-Edge((u+sides-1)%sides,v);
                    normals[k+s]=V.Cross(V.up,tangent).normalized;
                    uv[k+s]=new Vector2(2f*u/sides,spine[v].y);
                }
            }
            for(int i=0;i<6;i++){
                var a=Rad(i*Mathf.PI/3);
                V knee=a*R(.65f,1.08f)+V.up*R(.08f,.23f);
                Stem(V.up*R(.57f,1.34f),knee,.23f,.16f,Wood,5);
                Stem(knee,a*R(1.48f,2.52f)+Rad(i*2.7f)*.38f-V.up*.48f,.16f,.05f,Wood,4);
            }
            for(int i=0;i<9;i++){
                float level=i/8f;
                V d=Rad(i*2.39996f+R(-.26f,.26f)),side=V.Cross(d,V.up);
                float reach=R(4.7f,6.4f)*(1-.68f*level);
                V start=i==0?spine[4]:fork;
                V end=d*reach+V.up*(R(7.5f,9.3f)+4.65f*level);
                V elbow=V.Lerp(start,end,R(.36f,.61f))+side*R(-.74f,.74f)+d*R(-.56f,.6f);
                Stem(start,elbow,.174f,.106f,Wood,5);
                Stem(elbow,end,.11f,.038f,Wood,4);
                for(int j=-1;j<=1;j++){
                    V bud=end+side*(j*1.52f)+V.up*R(-.93f,.82f)+d*R(-1.25f,1.1f);
                    Stem(V.Lerp(elbow,end,.43f),bud,.064f,.022f,Wood,3);
                    uint green=((i+j+3)%4) switch
                    {
                        0=>0x547833u,1=>0x758d36u,2=>0x416732u,_=>0x63833du
                    };
                    Spray(bud,d,R(1.55f,2.63f),green,4);
                }
            }
        }

        // A branch points along +V in the cutout. The coarse opaque core
        // is deliberately absent so sky survives between the whorls.
        internal void Fir()
        {
            Stem(V.down*.62f,V.up*15,.37f,.03f,Wood,7);
            for(int i=0;i<55;i++){
                float level=i/55f;
                V d=Rad(i*2.39996f+R(-.12f,.12f)),s=V.Cross(d,V.up);
                float spread=(1-.86f*level)*R(2.44f,3.73f);
                V root=V.up*(2.33f+level*12.98f);
                V tip=root+d*spread+V.up*(level*1.86f-R(.63f,1.57f));
                V wing=(s+V.up*R(-.38f,.38f))*(spread*.45f);
                uint tone=i%3==0?0x30563au:i%3==1?0x496541u:0x355d42u;
                var middle=V.Lerp(root,tip,.49f)-V.up*(spread*.12f);
                int k=points.Count;
                Quad(root-wing,root+wing,middle+wing,middle-wing,tone,V.up+d,true);
                Quad(middle-wing,middle+wing,tip+wing,tip-wing,tone,V.up+d,true);
                for(int v=0;v<8;v++){
                    var t=uv[k+v];
                    uv[k+v]=new Vector2(t.x,t.y*.5f+(v<4?0:.5f));
                }
                // Side sprays diverge and droop instead of intersecting as a cross.
                if(i%3!=0){
                    float side=i%2==0?1:-1;
                    V lateral=tip+wing*side*.88f-V.up*.26f*spread;
                    V brush=(V.up+s*side*.5f)*spread*.22f;
                    var start=V.Lerp(root,middle,.58f);
                    Quad(start-brush,start+brush,lateral+brush,lateral-brush,tone,s,true);
                }
            }
        }

        // A sparse outer cell represents a small family of evergreens. Each
        // tapered skirt has its own pitch and a broken edge. Opaque cores
        // keep coverage when individual needles would fall below one pixel.
        internal void FirStand()
        {
            void Tree(V basePoint,float size,int turns)
            {
                Stem(basePoint-V.up*2,basePoint+V.up*(4.4f*size),.32f*size,.19f*size,Wood,4);
                for(int tier=0;tier<turns;tier++){
                    float t=(float)tier/turns;
                    float a=tier*2.39f+size*13;
                    var foot=basePoint+V.up*((1.5f+11*t)*size);
                    var head=foot+V.up*((6.1f-.9f*t)*size);
                    float radius=(4.65f-3.13f*t)*size;
                    const int sides=6;
                    V Edge(int s)
                    {
                        float angle=a+s%sides*(2*Mathf.PI/sides);
                        return Rad(angle)*(.9f+.16f*Mathf.Cos(3*angle+a))+V.up*(.14f*Mathf.Sin(2*angle));
                    }
                    for(int j=0;j<sides;j++){
                        V u=Edge(j),v=Edge(j+1);
                        V flank=foot+(u+v)*(.55f*radius)-V.up*(R(.14f,.68f)*size);
                        uint tint=(tier+j)%3==0?0x36563au:0x466948u;
                        Quad(foot+u*radius,flank,foot+v*radius,head,tint,u+v);
                        if((j+tier)%2==0){
                            V limb=(u+v).normalized;
                            V wing=V.Cross(limb,V.up)*(.49f*radius);
                            V root=V.Lerp(foot,head,.43f)+limb*(.24f*radius);
                            V tip=flank+limb*(.44f*radius)-V.up*(.21f*radius);
                            Quad(root-wing,root+wing,tip+wing,tip-wing,tint,limb+V.up,true);
                        }
                    }
                }
            }
            Tree(V.zero,1.15f,4);
            Tree(new V(5.3f,0,2.1f),.87f,3);
            Tree(new V(-3.2f,0,-4.8f),.71f,3);
        }

        internal static Texture2D Bough()
        {
            const int size=256;
            var t=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name="Elyria fir spray",wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[size*size];
            var rng=new System.Random(73617);
            float F()=>(float)rng.NextDouble();
            void Stroke(Vector2 a,Vector2 b,int radius,float light){
                int steps=Mathf.CeilToInt((b-a).magnitude);
                for(int k=0;k<=steps;k++){
                    var p=Vector2.Lerp(a,b,k/(float)Mathf.Max(1,steps));
                    int w=radius*(steps-k)/Mathf.Max(1,steps);
                    for(int i=-w;i<=w;i++)for(int j=-w;j<=w;j++){
                        int x=(int)p.x+i,y=(int)p.y+j;
                        if(x>0 && x<size-1 && y>0 && y<size-1)
                            pixels[y*size+x]=new Color(light,light,light,1);
                    }
                }
            }
            Stroke(new Vector2(128,0),new Vector2(128,254),5,.45f);
            for(int i=0;i<41;i++){
                float f=(i+.5f)/41;
                Vector2 start=new(128,224*f);
                var axis=new Vector2((i%2==0?1:-1)*(.98f-f*.86f)*(62+43*F()),(34+50*F())*(1-f*.63f));
                Stroke(start,start+axis,3,.65f);
                for(int k=0;k<22;k++){
                    var p=start+axis*(k/22f);
                    var twig=axis.normalized*(7+12*F())+Vector2.Perpendicular(axis).normalized*((k%2==0?1:-1)*(3+17*F()));
                    Stroke(p,p+twig,2,.34f+.65f*F());
                }
            }
            t.SetPixels32(pixels);t.Apply(true,true);
            return t;
        }
    }
}
