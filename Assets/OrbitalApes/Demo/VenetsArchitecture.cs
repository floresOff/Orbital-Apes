using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VenetsMesh
    {
        void ServiceDeck(float x,float z,float width,float depth,float y)
        {
            for(int s=-1;s<=1;s+=2)
            {
                Box(x,y+.51f,z+s*depth*.5f,width,.9f,.24f,White);
                Box(x+s*width*.5f,y+.51f,z,.24f,.9f,depth,White);
            }
            if(low) return;
            for(float i=2;i<width-1;i+=3.8f)
            {
                Box(x-width*.5f+i,y+.61f,z+depth*.36f,3.54f,.29f,depth*.13f,Navy);
                for(int j=-3;j<=3;j++) Box(x-width*.5f+i+j*.44f,y+.78f,z+depth*.36f,.063f,.056f,depth*.13f,Steel);
            }
            for(int i=1;i<4;i++) Box(x+width*.29f+i*.54f,y+.65f,z, .28f,.42f,depth*.71f,Steel);
        }
        void Steps(float x,float z,int steps)
        {
            for(int j=0;j<steps;j++)Box(x,.15f*(j+.5f),z+.34f*j,4.6f,.15f,.36f,Pavement);
            for(int s=-1;s<=1;s+=2)
            {
                float a=x+s*2.15f;
                Beam(new V(a,1,z),new V(a,1+steps*.15f,z+steps*.34f),.085f,Steel);
                for(int j=0;j<steps;j+=2)Box(a,.54f+.15f*j,z+.34f*j,.069f,1,.069f,Steel);
            }
        }
        void Yard(float x,float z,int count)
        {
            if(low)return;
            for(int i=0;i<count;i++){
                float a=x+3.45f*i;
                Box(a-1.6f,.116f,z,.096f,.03f,6,White);
                if(i%3==1)continue;
                uint body=i%2==0?White:Gold;
                Box(a,.83f,z,2.1f,1.05f,4.44f,body);
                Box(a,1.52f,z,1.96f,.59f,2.8f,Glass);
                Box(a,1.85f,z,2,.15f,2.88f,body);
                for(int s=-1;s<=1;s+=2){
                    for(int j=-1;j<=1;j+=2) Box(a+s,.45f,z+j*1.35f,.34f,.78f,.84f,Navy);
                    Box(a+.76f*s,.91f,z-2.25f,.31f,.15f,.09f,Lamp);
                }
            }
        }
        void FinishShell(int id)
        {
            if(id<5)
            {
                V s=Venets.Sites[id].Span;
                Box(0,-.96f,0,s.x+4,2.1f,s.z+5,Pavement);
                if(id!=3) Steps(0,-s.z*.5f-3,6);
            }
            switch(id)
            {
                case 0:
                    ServiceDeck(0,0,26,34,73);
                    Yard(25,-21,6);
                    if(low)return;
                    for(int s=-1;s<=1;s+=2)
                    {
                        for(int j=0;j<12;j++){
                            float y=j*4.3f+6;
                            Box(s*19,y,-23.69f,6,.095f,.46f,Steel);
                            Box(s*22.62f,y,0,.24f,.13f,47,Steel);
                            for(int k=0;k<4;k++) Box(s*(16.6f+k*1.65f),y+.24f,-23.84f,.14f,.14f,.25f,Navy);
                        }
                        for(int k=0;k<4;k++){
                            Box(s*(12.4f+k*.45f),29,-25.97f,.21f,57.5f,.69f,k%2==1?White:Steel);
                            Beam(new V(s*(12+k),11,-25),new V(s*(13+k),0,-31),.44f,Steel);
                        }
                        for(int j=0;j<18;j++){
                            float z=j*2.52f-21;
                            Box(s*23.22f,38,z,.43f,31,.27f,White);
                            Box(s*23.22f,59,z,.45f,.68f,1.5f,Navy);
                        }
                        for(int j=0;j<6;j++){
                            Box(s*23,28+j*5.1f,19,3,.3f,4,Steel);
                            Beam(new V(s*24,28+j*5.1f,17),new V(s*24,33+j*5.1f,21),.37f,Trim);
                        }
                    }
                    break;
                case 1:
                    Yard(-26,-22,5);
                    Box(-21,17,5,13,2,9,Navy);
                    ServiceDeck(-12,0,38,29,16);
                    for(int i=0;i<5;i++) Ring(-23+1.6f*i,18,4,6+i*1.3f,.11f,.07f,Steel,8);
                    break;
                case 2:
                    Yard(-24,-15,4);
                    Ring(0,0,-6,1.1f,15.8f,15.8f,Pavement,48);
                    Ring(0,8,-6,.62f,14.4f,14.4f,Trim,48);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Arch(0,16,-6+1.38f*s,13.07f,13.18f,.39f,.48f,Steel);
                        Ring(21*s,8,7,.6f,3,3,Navy);
                    }
                    break;
                case 3:
                    Yard(21,-26,4);
                    // Recessed maintenance bay and apron between the front trusses.
                    Box(0,.15f,-18,31,.1f,27,0x535756);
                    Box(0,5.1f,-4,33,10.2f,1,0x101a22);
                    Box(0,10.1f,-14,31,.3f,20,Navy);
                    for(int s=-1;s<=1;s+=2)
                    {
                        Box(15*s,5,-14,.28f,10,19,Steel);
                        Box(14.55f*s,4.92f,-24,.72f,10,.64f,White);
                        Box(14.55f*s,2.1f,-24.4f,.42f,2.9f,.19f,Gold);
                        Box(9*s,.218f,-22,.17f,.025f,19,Gold);
                        for(int j=0;j<5;j++)
                        {
                            Box(11*s,9.78f,-7-3.8f*j,4,.22f,.33f,Lamp);
                            Box(14.6f*s,4.8f,-7-3.8f*j,.56f,9.6f,.37f,Navy);
                            Box(11*s,1.4f,-7-j*2,3,2.4f,1.85f,j%2==0?Gold:Steel);
                        }
                        for(int j=0;j<16;j++) Box((18+.85f*j)*s,4.6f,-23.17f,.11f,8.5f,.64f,White);
                    }
                    // Low maintenance tug with a tow bar, parked under the canopy.
                    Box(-3,1,-18,3.4f,1.6f,5,Trim);
                    Box(-3,2.33f,-19,2.65f,1.11f,2.35f,Glass);
                    Box(-3,2.97f,-19,3,.18f,2.65f,White);
                    Beam(new V(-3,.5f,-20),new V(-3,.52f,-25),.27f,Steel);
                    for(int j=-1;j<2;j+=2)for(int k=-1;k<2;k+=2)
                        Box(-3+j*1.6f,.77f,-18+k*1.68f,.57f,1.12f,1.2f,Navy);
                    for(int j=-5;j<=5;j++){
                        float z=3.92f*j;
                        Arch(0,9,z,32,12.7f,.25f,.4f,Steel);
                        Box(0,21.88f,z,11,.42f,3.58f,Glass);
                        Box(0,22.15f,z,10,.1f,.22f,White);
                        if(!low) for(int s=-1;s<=1;s+=2){
                            Box(s*32,5,z,.69f,10,.54f,Steel);
                            Beam(new V(0,16,z),new V(s*28,12,z),.27f,Steel);
                            Box(s*18,16,z,2,.19f,.25f,Lamp);
                        }
                    }
                    Box(0,4,21,60,8,.6f,Navy);
                    break;
                case 4:
                    Yard(-16,-9,3);
                    ServiceDeck(0,0,34,19,8);
                    break;
                case 5:
                    Tower(-10,1,11,5.6f,Red);
                    for(int i=1;i<=8;i++){
                        Box(-6,i*5,1,7,.47f,2.7f,Trim);
                        Box(-6,i*5+1,-.28f,7,.095f,.12f,Steel);
                    }
                    Box(-10,53,1,21,.55f,.81f,Red);
                    for(int i=0;i<3;i++){
                        float x=47+i*6;
                        Ring(x,-1,12,8,2.85f,2.85f,White);
                        Dome(x,7,12,2.85f,White);
                        Ring(x,4,12,.49f,2.91f,2.91f,Trim);
                        Box(x,-.3f,12,6,1,9,Pavement);
                    }
                    for(int i=0;i<7;i++)Box(-32+i*4,1,-37,3.84f,2.1f,1.8f,Pavement);
                    break;
            }
        }
    }
}
