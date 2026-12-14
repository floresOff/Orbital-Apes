using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VenetsMesh
    {
        void Avenue(float x,float z,float length,bool across=false,float width=10)
        {
            void Stripe(float offset,float along,float y,float w,float h,float l,uint tint)
            {
                if(across) Box(x+along,y,z+offset,l,h,w,tint);
                else Box(x+offset,y,z+along,w,h,l,tint);
            }
            Stripe(0,-0,-.045f,width+4,.12f,length,Pavement);
            Stripe(0,0,across?.052f:.04f,width,.08f,length,Road);
            for(int i=-1;i<=1;i+=2) Stripe(i*(width/2-.4f),0,.1f,.19f,.03f,length,White);
            for(float i=3;i<length-2;i+=8)
                Stripe(0,i-length/2,.116f,.2f,.04f,4,Gold);
            if(low)return;
            for(float i=9;i<length;i+=34)
            {
                Stripe(width/2+1,i-length/2,3,.18f,6,.18f,Steel);
                Stripe(width/2+.34f,i-length/2,6,1.52f,.29f,.45f,Lamp);
            }
        }
        void Palm(float x,float z,float h)
        {
            Stamp(x,z,h*.56f,h*.56f,h,true);
            var crown=new V(x+.09f*h,h,z);
            Beam(new V(x,-.3f,z),crown,h*.044f,0x776044);
            for(int i=0;i<(low?5:10);i++)
            {
                var outwards=Rad(i*2.4f+x);
                var bend=crown+outwards*h*.25f+V.up*h*R(.06f,.18f);
                var tip=crown+outwards*h*R(.36f,.56f)-V.up*h*R(.02f,.24f);
                var rib=V.Cross(outwards,V.up)*h*.079f;
                uint green=i%3==0?0x7d9d36u:i%3==1?0x386533u:0x507c32u;
                Quad(crown,bend+rib,tip,bend-rib,green,V.up);
                if(!low) Quad(crown,bend+V.up*.47f,tip,bend-rib,0x659738,V.up);
            }
        }
        public void Fringe(V p,float size)
        {
            // Coastal palms beyond the wall sit on the sampled terrain.
            float h=size;
            V tip=p+new V(h*.09f,h,0);
            Beam(p-V.up*.45f,tip,h*.037f,0x684d34);
            int leaves=low?5:9;
            for(int j=0;j<leaves;j++)
            {
                V radial=Rad(j*2.39996f+p.x);
                V shoulder=tip+radial*h*.27f+V.up*h*R(.07f,.15f);
                V edge=tip+radial*h*R(.42f,.61f)-V.up*h*R(.03f,.25f);
                V rib=V.Cross(radial,V.up)*h*.104f;
                Quad(tip,shoulder+rib,edge,shoulder-rib,j%3==0?0x618f31u:0x295a2fu,V.up);
            }
            if(low)return;
            for(int i=0;i<4;i++){
                V a=Rad(i*1.57f+p.z)*size*.36f;
                V b=V.Cross(V.up,a);
                Quad(p+a,p+a*.8f+b*.6f+V.up*h*.14f,p+b,p+V.up*h*.25f,
                    i%2==0?0x44682cu:0x5b8432u,V.up);
            }
        }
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
        public void Campus()
        {
            // Reinforced fill below all modules. Local zero is top of the plinth.
            Box(0,-2,60,650,3.8f,580,Pavement);
            Box(0,-.1f,60,646,.12f,576,Grass);
            for(int s=-1;s<=1;s+=2){
                Box(s*322,0,60,3,.4f,580,Steel);
                Box(0,0,60+s*287,646,.4f,3,Steel);
                for(int i=-316;i<=316;i+=8)
                    Box(i,.76f,60+s*287,.13f,1.65f,.13f,Steel);
                Box(0,1.47f,60+s*287,638,.1f,.1f,Steel);
            }
            Avenue(0,-54,576,true,12);Avenue(0,65,568,true);
            Avenue(-68,-11,156);Avenue(69,-23,312);
            Avenue(228,-115,123);
            Avenue(285,6,118);Avenue(-285,5,118);
            Avenue(-101,86,202,true);
            Avenue(-155,248,99,true);
            Avenue(-201,278,70);
            Avenue(230,250,134);
            Avenue(199,314,63,true);
            Avenue(-170,-87,63);
            Avenue(-133,-124,73,true);
            Avenue(158,-38,30);
            Avenue(114,27,35,true,6);
            Avenue(97,46,38);
            Avenue(0,120,182,false,16);
            Avenue(0,-39,30,false,16);
            Avenue(228,47,218,false,14);
            Avenue(113,131,230,true,11);
            Avenue(-201,27,434);
            Avenue(-35,-179,515,true,27);
            Avenue(0,-116,126);
            for(int i=-4;i<=4;i++) Box(-252,.135f,-179+2.6f*i,13,.08f,1.3f,White);
            foreach(var site in Venets.Sites)
            {
                var p=site.At;
                Box(p.x,-.14f,p.z,site.Span.x+14,.4f,site.Span.z+14,Pavement);
                for(int i=-3;i<=3;i++)
                    Box(p.x+i*4,.09f,p.z-site.Span.z/2-4,.18f,.06f,4,White);
            }
            Box(-124,0,-31,10,.12f,40,Pavement);
            Box(141,0,-44,8,.12f,39,Pavement);
            Box(-70,0,-149,35,.12f,35,Pavement);
            Box(-144,0,-100,66,.14f,55,Pavement);
            for(int i=-4;i<=7;i++){
                Box(-144+i*4,.12f,-101,.17f,.07f,32,White);
                if(i%3==0) Box(-142+i*4,1,-110,2.3f,1.9f,5,Blue);
            }
            Office(-258,-10,62,20,3);
            Office(-263,32,42,18,1,Red);
            for(int i=-2;i<=2;i++) Box(-263+i*7,1.8f,22,6,3.6f,1,Red);
            for(int i=0;i<4;i++){
                Office(-146+i*29,122,23,36,2,Blue);
                for(int j=0;j<4;j++) Box(-146+i*29,4,j*7+111,24,1,1,Steel);
            }
            // Power yard, fuel farm and transfer lines.
            for(int i=0;i<5;i++)
            for(int j=0;j<6;j++){
                Box(-292+i*18,.86f,113+j*11,16,.47f,9,Glass);
                Box(-292+i*18,1.14f,113+j*11,.16f,.16f,9,Steel);
            }
            for(int i=0;i<6;i++){
                float x=108+28*(i%3),z=207+31*(i/3);
                Ring(x,0,z,12,10,10,White);Ring(x,8,z,1.2f,10.2f,10.2f,Trim);
                Dome(x,12,z,10,White);
                Box(x,.86f,z-12,1,1,10,Steel);
            }
            for(int j=0;j<3;j++) Box(152,1,189+j,130,.65f,.64f,Steel);
            Tower(-136,191,8,2,Red);Tower(-101,191,4,2,White);
            Ring(-101,20,191,2,.8f,.8f,Steel);Dome(-101,22,191,4,White);
            Office(-126,238,45,19,2);
            for(int j=0;j<3;j++){
                Office(259,-119+j*22,42,15,1);
                for(int i=-2;i<=2;i++) Box(259+i*7,2,-127+j*22,5,4,1,Navy);
            }
            for(int i=0;i<2;i++){
                float x=-210+i*380;
                Ring(x,0,314,8,4,3,White);Ring(x,8,314,1,7,7,Steel);
                Ring(x,9,314,3,4,4,Glass);Ring(x,12,314,.65f,6,6,White);
            }
            for(int i=-292;i<=292;i+=11)
            {
                if(Mathf.Abs(i)>17 && Mathf.Abs(i+202)>16 && Mathf.Abs(i-227)>12 && Mathf.Abs(Mathf.Abs(i)-69)>10) Palm(i,-67,R(6,12));
                if(Mathf.Abs(i)>18 && Mathf.Abs(i-227)>13 && Mathf.Abs(i+202)>13) Palm(i,78,R(8,15));
                Palm(i,-211,R(8,15));
            }
            // Rainwater collection basin and weather instruments.
            Box(102,.06f,102,40,.23f,26,Steel);
            Box(102,.19f,102,38,.06f,24,Glass);
            for(int j=0;j<4;j++) Box(82+j*3,.37f,103,1,.45f,18,White);
            Tower(186,-19,4,1.3f,Steel);
            Box(188,18,-19,4,1,1,Trim);
            for(int j=0;j<3;j++){
                Box(179+j*3,1,-17,1.8f,2,1.8f,White);
                Box(179+j*3,2,-17,2.1f,.3f,2.1f,Steel);
            }
            for(int i=0;i<23;i++){
                for(int s=-1;s<=1;s+=2){
                    Palm(s*55,-132+i*11,R(7,13));
                    Palm(s*82,-132+i*11,R(6,11));
                }
            }
            for(int i=0;i<220;i++)
            {
                float x=R(-309,309),z=R(271,337);
                if(Mathf.Abs(x)>48) Palm(x,z,R(6,15));
            }
            for(int i=0;i<65;i++)
            {
                float x=R(93,201),z=R(-146,-100);
                Palm(x,z,R(5,12));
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
