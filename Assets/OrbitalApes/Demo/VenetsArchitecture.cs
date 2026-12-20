using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VenetsMesh
    {
        // The large face of each building is an imported mesh. Only its graded
        // apron and the service equipment are built at the site's local origin.
        void Forecourt(int id)
        {
            V s=Venets.Sites[id].Span;
            float depth=s.z+(id==1?11:id==3?2:id==4?7:5);
            Box(0,-.96f,id==1?-2:id==4?-2:0,s.x+4,2.1f,depth,Pavement);
            if(low)return;
            switch(id)
            {
                case 0:
                    // Keep the 23 m door opening and the haul deck clear.
                    for(int i=-1;i<=1;i+=2)
                    {
                        Box(10.21f*i,.119f,-28.3f,.21f,.048f,4.59f,Gold);
                        Box(9.16f*i,.11f,27.16f,.16f,.044f,5.8f,White);
                        for(int j=0;j<4;j++)Bollard(i*(11.7f+j*1.93f),-29.61f);
                        Bank(20.27f*i,27.45f);
                        Box(i*45.67f,.176f,0,.24f,.204f,56,White);
                    }
                    VanPark(24.85f,-25.1f,6);
                    VanPark(-43.32f,-23.8f,2);
                    Box(-23.6f,.145f,-25.14f,3,.097f,10.22f,0xa0a196);
                    for(int i=0;i<6;i++)Box(-23.53f,.21f,-22.12f-1.22f*i,2.99f,.042f,.54f,White);
                    break;
                case 1:
                    VanPark(-29.5f,-20.4f,5);
                    VanPark(20.2f,-20.4f,4);
                    Bank(-1.72f,-29.89f);
                    Bank(21.22f,-29.89f);
                    break;
                case 2:
                    VanPark(-25.65f,-18.48f,3);
                    VanPark(19.46f,-18.48f,3);
                    Bank(-13.15f,-21.58f);
                    Bank(13.15f,-21.58f);
                    // A single walking route links the southern access road to all three doors.
                    Box(28.02f,.109f,-1,2.71f,.083f,46.6f,0x948f82);
                    Box(13.45f,.114f,21.14f,26.95f,.087f,2.63f,0x948f82);
                    Box(13.42f,.123f,-23.18f,26.99f,.104f,2.49f,0x9e9c92);
                    for(int i=-1;i<=1;i+=2)
                    {
                        Box(i*18.77f,.124f,-15.71f,2.34f,.098f,16.3f,0x9e9c92);
                        Bollard(i*4.62f,-23.07f);
                    }
                    for(int k=0;k<6;k++)Box(28.01f,.184f,6.51f-.86f*k,2.38f,.04f,.41f,White);
                    for(int j=0;j<5;j++)Bollard(29.28f,-20+9.9f*j);
                    break;
                case 3:
                    for(int i=-1;i<=1;i+=2)
                    {
                        Box(17.39f*i,.25f,-2,.23f,.053f,43,Gold);
                        for(int j=0;j<6;j++)Box(i*17.75f,.246f,-21.21f+j,.56f,.051f,.49f,White,28*i);
                        for(int j=0;j<3;j++)Bollard(i*(19.62f+j*5.2f),-23.35f,.2f);
                        Cart(i*26,-24.29f,.184f,i<0?Trim:White);
                        for(int j=0;j<3;j++)Box(22.18f*i,.49f+j*.79f,-23.86f,3.54f,.74f,1.66f,j==2?White:Blue);
                    }
                    break;
                case 4:
                    VanPark(-15.45f,-12.56f,3);
                    Bank(10.49f,-15.53f);
                    Bollard(-4.14f,-14.5f);
                    Bollard(4.14f,-14.5f);
                    break;
            }
        }

        void Bollard(float x,float z,float y=.1f)
        {
            Box(x,y+.43f,z,.18f,.96f,.18f,Gold);
            Box(x,y+.71f,z,.19f,.17f,.19f,Navy);
            Box(x,y+.952f,z,.19f,.09f,.19f,Lamp);
        }

        void Bank(float x,float z)
        {
            // Lighted wayfinding rail around the pedestrian entrance.
            for(int i=-1;i<=1;i+=2)
                Box(x+2.2f*i,.57f,z,.12f,1.07f,.13f,Steel);
            Box(x,1.08f,z,4.51f,.11f,.13f,Trim);
            Box(x,.63f,z,4.51f,.09f,.14f,Steel);
        }

        void Cart(float x,float z,float y,uint body)
        {
            Box(x,y+.67f,z,2.33f,.98f,4.59f,body);
            Box(x,y+1.41f,z-.43f,2.21f,.69f,2.94f,Glass);
            Box(x,y+1.778f,z-.39f,2.28f,.153f,3.1f,body);
            Box(x,y+1.894f,z-1.52f,.87f,.11f,.29f,Gold);
            Box(x,y+.3f,z-2.27f,2.18f,.335f,.13f,Navy);
            for(int i=-1;i<=1;i+=2)
            {
                Box(x+.86f*i,y+.752f,z-2.32f,.347f,.201f,.081f,Lamp);
                for(int j=-1;j<=1;j+=2)Box(x+1.08f*i,y+.33f,z+j*1.32f,.27f,.72f,.81f,Navy);
            }
        }

        void VanPark(float x,float z,int spaces)
        {
            float length=3.12f*spaces;
            Box(x+length*.5f-1.56f,.064f,z,length+.27f,.142f,6.17f,Road);
            for(int i=0;i<=spaces;i++)
            {
                float at=x+3.12f*i;
                Box(at-1.56f,.16f,z,.139f,.037f,6.05f,White);
                if(i==spaces || i%3==1)continue;
                Cart(at,z,.13f,i%4==0?White:Gold);
            }
        }

        // Keep the flame duct clear. The apron, service loops, utilities and the
        // four lightning masts are outside the occupied launch stand.
        void StartYard()
        {
            Box(0,-.52f,0,45,1.52f,60,Pavement);
            Box(0,-.474f,-34,17,1.42f,11.8f,Pavement);
            for(int s=-1;s<=1;s+=2)
            {
                Box(s*19,.27f,0,.24f,.033f,56,White);
                Box(s*9.84f,.272f,-18,.16f,.034f,23,Gold);
                Box(s*4.09f,.286f,-32,.17f,.04f,14,White);
                Box(s*13.47f,.263f,22,.15f,.031f,14,White);
                for(int j=0;j<12;j++)
                    Box(s*8,.266f,29-2.2f*j,2.4f,.039f,.374f,Gold,s*39);
                Ring(s*27.74f,-.5f,-31.61f,1.01f,4.2f,4.15f,Pavement);
                Ring(s*27.74f,-.5f,31.61f,1.01f,4.2f,4.15f,Pavement);
                // Bend each road round the tank pads. The two services
                // meet the haul deck on opposite shoulders of its entrance.
                Run(new V(s*7,.276f,-36),new V(s*19,.276f,-42),new V(s*36,.28f,-42),
                    new V(s*49,.28f,-37),new V(s*53,.28f,-29),new V(s*53,.28f,29),
                    new V(s*47,.28f,37),new V(s*32,.28f,42),new V(s*20,.28f,42),
                    new V(s*11,.28f,33),new V(s*11,.28f,27));
                Run(new V(s*53,.296f,-7),new V(s*42,.296f,-7),new V(s*34,.296f,-6),
                    new V(s*28,.296f,-3),new V(s*21,.296f,-3));
                Run(new V(s*53,.296f,20),new V(s*(s<0?48.2f:44.75f),.296f,20));
                for(int k=-1;k<=1;k+=2)
                {
                    if(low)
                    {
                        Beam(new V(s*27.74f,0,k*31.61f),new V(s*27.74f,34,k*31.61f),.59f,Red);
                        if(k>0 || s<0){
                            float x=s*39,y=k>0?19:-27;
                            Ring(x,.1f,y,5,4.85f,5.46f,White);
                            Dome(x,5,y,5.46f,White);
                        }
                    }
                    if(!low)
                    {
                        for(int i=0;i<8;i++){
                            float x=s*(25.9f+3.1f*i);
                            Box(x,1.21f,k>0?1.07f:-11.81f,1.28f,2.08f,.65f,Pavement);
                            Box(x,2.27f,k>0?1.07f:-11.81f,1.45f,.13f,.72f,Gold);
                        }
                    }
                }
            }
            Box(33,.077f,-27,22,.39f,13.1f,Pavement);
            if(low)return;
            Pipe(-1,20,-30.8f,-13.6f);
            Pipe(-1,-27,-31.47f,-17.2f);
            Pipe(1,18,31.91f,14.01f);
            Fence(-58,-45,-58,45,23);
            Fence(58,-45,58,45,23);
            Fence(-57,46,57,46,28);
            Fence(-57,-46,-11,-46,12);
            Fence(11,-46,57,-46,12);
            Run(new V(53,.292f,-17),new V(39,.292f,-17),new V(35,.292f,-19),new V(35,.292f,-22));
            for(int i=0;i<3;i++)
                Box(24.32f+2.9f*i,.298f,-24.24f,.22f,.066f,5.86f,White);
            void Pipe(int s,float z,float x,float end)
            {
                for(int j=0;j<2;j++)
                {
                    float h=1.19f+j*.52f;
                    var paint=j==0?Steel:White;
                    var p=new V(x,h,z);
                    Beam(new V(x+3*s,h,z),p,.31f,paint);
                    Beam(p,new V(x,h,z*.57f),.31f,paint);
                    Beam(new V(x,h,z*.57f),new V(end,h,z*.57f),.31f,paint);
                    for(int i=1;i<=5;i++)
                    {
                        float at=Mathf.Lerp(x,end,i*.17f);
                        Box(at,h,z*.57f,.196f,.477f,.477f,Blue);
                        if(j==0)Box(at,.46f,z*.57f,.46f,1.03f,.77f,Pavement);
                    }
                }
            }
        }

        // Continuous mitred lanes in flat service yards.
        void Run(params V[] p)
        {
            var edge=V.Cross(V.up,p[1]-p[0]).normalized;
            for(int i=1;i<p.Length;i++){
                var a=p[i-1];var b=p[i];
                var before=V.Cross(V.up,b-a).normalized;
                var after=i+1<p.Length?V.Cross(V.up,p[i+1]-b).normalized:before;
                var right=(before+after).normalized;
                right/=Mathf.Max(.45f,V.Dot(right,before));
                void Span(float l,float r,float h,uint paint)
                {
                    V d=V.up*h;
                    Quad(a+l*edge+d,b+l*right+d,b+r*right+d,a+r*edge+d,paint,V.up);
                }
                Span(-2.39f,2.39f,0,Road);
                for(int s=-1;s<=1;s+=2)
                {
                    Span(s*2.39f,s*2.66f,-.02f,Pavement);
                    if(!low)Span(s*2.11f,s*2.24f,.036f,White);
                    Quad(a+s*2.66f*edge,b+s*2.66f*right,b+s*2.97f*right-V.up*.84f,
                        a+s*2.97f*edge-V.up*.84f,Pavement,s*before);
                }
                edge=right;
            }
        }

        void Fence(float x,float z,float xx,float zz,int bays)
        {
            var a=new V(x,0,z);var b=new V(xx,0,zz);
            for(int i=0;i<=bays;i++){
                var p=V.Lerp(a,b,(float)i/bays);
                Box(p.x,.72f,p.z,.12f,2.68f,.12f,Steel);
                if(i%4==0)Box(p.x,2.22f,p.z,.27f,.32f,.27f,Lamp);
            }
            foreach(float h in new[]{.7f,1.4f,2.04f})Beam(a+V.up*h,b+V.up*h,.092f,Steel);
        }
    }
}
