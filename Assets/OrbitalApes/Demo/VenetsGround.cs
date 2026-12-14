using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VenetsMesh
    {
        public void Shuttle()
        {
            Box(0,1,0,2.4f,1.4f,5,White);
            Box(0,1.93f,-1,2.2f,.93f,2.7f,Glass);
            Box(0,2.44f,-1,2.4f,.18f,2.8f,White);
            for(int i=-1;i<=1;i+=2){
                Box(i,1,-2.52f,.36f,.24f,.2f,Lamp);
                for(int j=-1;j<=1;j+=2) Box(1.15f*i,.49f,1.45f*j,.35f,.86f,.86f,Navy);
            }
        }
        public void Room(int type)
        {
            bool big=type==0 || type==3;
            float w=big?22:14,d=big?24:12,h=type==3?24:big?38:10;
            Box(0,-.32f,0,w*2,.64f,2*d,Steel);
            Box(0,h,0,w*2,.5f,2*d,Navy);
            for(int s=-1;s<=1;s+=2)
            {
                Box(s*w,h/2,0,.4f,h,2*d,Navy);
                Box(0,h/2,s*d,w*2,h,.44f,Navy);
                for(float i=1;i<2*w;i+=4){
                    Box(i-w,h/2,s*(d-.3f),.35f,h,.35f,Steel);
                    for(float j=1;j<h-3;j+=5)
                        Beam(new V(i-w,j,s*(d-.5f)),new V(i-w+3.8f,j+4.9f,s*(d-.5f)),.18f,Steel);
                }
                for(float i=-d+2;i<d;i+=4){
                    Box(s*(w-.24f),h*.65f,i,.28f,h*.43f,3.4f,Glass);
                    Box(s*(w-.4f),h*.87f,i,.42f,.38f,2.9f,Lamp);
                    Box(s*w*.65f,h-.44f,i,1.2f,.32f,3.2f,Lamp);
                }
                for(int j=-8;j<=8;j++) Box(s*4.8f,.04f,j*1.1f,.42f,.06f,.74f,Gold);
                Box(s*5.4f,.04f,0,.12f,.06f,2*d,White);
            }
            for(int i=-4;i<=4;i++) Box(0,.01f,i*4,w*2,.012f,.065f,Navy);
            if(type==3)
            {
                // Storage bay. Open centre, overhead trusses, inspection pit and cradles.
                Ring(0,0,0,.49f,4.7f,4.7f,Navy,64);
                Ring(0,.49f,0,.02f,4.45f,4.45f,Gold,64);
                Ring(0,.51f,0,.012f,4.23f,4.23f,Steel,64);
                for(int s=-1;s<=1;s+=2)
                {
                    Box(0,11,s*23,33,22,.55f,Blue);
                    for(int i=1;i<=27;i++) Box(0,i*.8f,s*22.65f,32,.056f,.32f,Steel);
                    for(int j=-4;j<=4;j++){
                        Arch(0,13,j*5,21,10,.65f,.58f,White);
                        Box(s*20,6.6f,j*5,.8f,13,.75f,Steel);
                        Box(s*15,12,j*5,1.3f,.24f,4,Lamp);
                        if(j>=0){
                            Box(s*12,2,j*4,5,4,3.8f,White);
                            Box(s*12,3,j*4,5.1f,.8f,3.9f,Trim);
                            for(int a=-2;a<=2;a++) Box(s*12+a,1.4f,j*4-1.94f,.065f,2.4f,.1f,Steel);
                        }
                    }
                    Box(s*6,0.12f,7,9,.16f,1.1f,Gold);
                    for(int j=0;j<3;j++){
                        float x=s*(9+j*2.6f);
                        Ring(x,0,13,7,1,1,Steel,24);Dome(x,7,13,1,White);
                        Ring(x,4,13,.6f,1.06f,1.06f,Trim);
                    }
                }
                return;
            }
            if(big){
                Box(0,.25f,0,7,.5f,7,Navy);
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*8;
                    Tower(x,1,7,3,Gold);
                    for(int j=1;j<=6;j++){
                        float y=j*5;
                        Box(x,y,0,5,.3f,6,Steel);
                        for(int k=-3;k<=3;k++) Box(x+k*.75f,y+.6f,-3,.075f,1.2f,.075f,Gold);
                        Box(x,y+1.18f,-3,5,.1f,.1f,Gold);
                        Box(x,y-.22f,-2.9f,2,.12f,.14f,Lamp);
                        Box(s*16,y,7,11,.4f,3,Steel);
                        Box(s*16,y+1,5.6f,11,.12f,.15f,Gold);
                        Beam(new V(x,y,0),new V(s*14,y+5,7),.33f,Gold);
                    }
                    Box(s*10,34,0,1.2f,1.4f,44,Trim);
                    Box(0,32,s*4,40,1.1f,1.3f,Gold);
                    Box(s*1.3f,27,4,.09f,10,.09f,Steel);
                    Box(s*8,1,9,5,2,3,Blue);
                    Box(s*7,15,23,13.8f,30,.4f,Steel);
                    for(int j=0;j<19;j++) Box(s*7,j*1.5f,22.64f,13.8f,.15f,.2f,Navy);
                }
                Box(0,22,4,3,1,.65f,Gold);
                return;
            }
            Box(0,5,11,21,7,.7f,Steel);Box(0,5,10.5f,20,6,.4f,Navy);
            for(int s=-1;s<=1;s+=2)
            {
                Box(10.24f*s,5,10.23f,.22f,6,.26f,type==4?Trim:Lamp);
                Box(s*12.7f,4.5f,0,1.1f,7,18,Steel);
                for(int k=-3;k<=3;k++)
                {
                    Box(s*12,5,k*2.4f,.43f,5,2.2f,Navy);
                    for(int j=0;j<12;j++) Box(s*11.74f,2.7f+j*.38f,k*2.4f,.15f,.08f,1.6f,j%5==1?Lamp:Steel);
                }
            }
            Box(0,8.48f,10.12f,20,.14f,.38f,type==4?Trim:Blue);
            if(type==4)
            {
                // Dispatch consoles face the two pad channels.
                for(int s=-1;s<=1;s+=2){
                    for(int i=0;i<5;i++){
                        float x=s*(4+i*1.6f);
                        Box(x,1,3,1.58f,2,2,Navy);
                        Box(x,2,3,1.58f,.12f,2,Trim);
                        Box(x,2.78f,3.48f,1.51f,1.44f,.13f,Glass);
                        for(int j=-2;j<=2;j++) Box(x+j*.22f,2.12f,2.6f,.14f,.16f,.18f,j<0?Lamp:Red);
                    }
                    Tower(s*9,8,1,1.5f,Trim);
                }
                Ring(0,0,1,1.2f,2.8f,2.8f,Steel,48);
                Ring(0,1.2f,1,.08f,2.85f,2.85f,Lamp,48);
                Ring(0,1.28f,1,.04f,2.74f,2.74f,Navy,48);
                for(int i=0;i<4;i++) Ring(0,1.32f+i*.006f,1,.007f,2.34f-i*.58f,2.34f-i*.58f,i%2==0?Blue:Navy,44);
                return;
            }
            for(int j=-2;j<3;j++)
            for(int i=0;i<3;i++){
                float x=j*4,z=i*4;
                Box(x,.67f,z,2.76f,1.14f,1.13f,type==2?White:Navy);
                Box(x,1.21f,z,3.74f,.12f,1.76f,Steel);
                Box(x,1.13f,z-.85f,3.75f,.15f,.09f,type==2?Blue:Trim);
                Box(x,1.31f,z-.55f,1.1f,.07f,.4f,Navy);
                Box(x,1.8f,z,2.45f,1.14f,.22f,Navy);
                Box(x,1.84f,z-.13f,2.23f,.94f,.08f,Blue);
                for(int m=0;m<4;m++) Box(x+.35f,1.67f+m*.13f,z-.2f,.81f,.043f,.022f,White);
                for(int k=0;k<5;k++) Box(x-1f+k*.19f,1.6f,z-.2f,.19f,R(.07f,.54f),.03f,k%2==0?Lamp:Blue);
                Ring(x,0,z-1.6f,.63f,.38f,.25f,Steel,8);
                Box(x,.64f,z-1.6f,.97f,.28f,.91f,Navy);
                Box(x,1,z-2,.94f,1,.25f,Blue);
                if(type==2){
                    Ring(x+1.2f,1.25f,z,1,.34f,.23f,Steel,12);
                    Dome(x+1.2f,2.25f,z,.3f,Lamp);
                }
            }
            if(type==2){
                for(int s=-1;s<=1;s+=2){
                    float x=s*5;
                    Ring(x,0,-4,1.3f,1.5f,1.5f,White);
                    Ring(x,1.3f,-4,2.5f,1.22f,1.22f,Glass);
                    Dome(x,3.8f,-4,1.22f,White);
                    for(int k=0;k<4;k++) Ring(x,1.3f+k*.81f,-4,.09f,1.3f,1.3f,k==0?Blue:Lamp);
                    Ring(x,4.95f,-4,4.8f,.22f,.22f,Steel);
                }
            }
        }
    }
}
