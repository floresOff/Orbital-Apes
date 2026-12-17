using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VenetsMesh
    {
        const uint Truss=0x45596b, Zinc=0xb6c4ca, Coal=0x182732, Ochre=0xe69827;

        // A separate interior cell. The 12 m radius lifting cylinder stays
        // clear. Rib spacing, catwalks and guardrails retain human scale.
        void HighBay()
        {
            const float span=120,roof=148;
            Box(0,-.43f,0,2*span,.84f,2*span,Pavement);
            Box(0,roof,0,2*span,.4f,2*span,Coal);
            for(int i=-14;i<=14;i++)
            {
                Box(i*8,.002f,0,.026f,.008f,238,Truss);
                Box(0,.003f,i*8,238,.008f,.026f,Truss);
            }
            // Transporter turntable, recessed joint and removable work plates.
            Ring(0,0,0,.23f,7.36f,7.29f,Coal,96);
            Ring(0,.22f,0,.13f,7.28f,7.17f,Gold,96);
            Ring(0,.35f,0,.13f,7.1f,7,Steel,96);
            Ring(0,.48f,0,.068f,6.53f,6.53f,Truss,96);
            for(int i=0;i<96;i++)
            {
                var outwards=Rad(i*Mathf.PI/48);
                var edge=V.Cross(outwards,V.up);
                Block(outwards*6.82f+V.up*.501f,edge*.125f,V.up*.025f,outwards*.22f,i%2==0?Coal:Gold);
                if(i%4==0)Block(outwards*5.9f+V.up*.552f,edge*.024f,V.up*.004f,outwards*.36f,White);
            }
            for(int i=-2;i<=2;i++)
            {
                Box(i*1.52f,.551f,0,.024f,.008f,10,Coal);
                Box(0,.552f,i*1.52f,10,.008f,.024f,Coal);
            }
            for(int s=-1;s<=1;s+=2)
            {
                Box(0,roof*.5f,span*s,240,roof,.6f,Navy);
                Box(span*s,roof*.5f,0,.6f,roof,240,Navy);
                for(int i=-10;i<=10;i++)
                {
                    float z=i*11;
                    Box(z,73,119*s,.8f,146,.92f,Steel);
                    Box(s*119,73,z,1.3f,146,.84f,Steel);
                    for(int j=0;j<6;j++)
                    {
                        Box(118.8f*s,14+j*24,z,1.28f,9,9,Glass);
                        Box(118*s,9+j*24,z,.24f,.45f,8.5f,Lamp);
                        Box(z,14+j*24,118*s,9,21,.54f,Truss);
                        Beam(new V(z-5,3+j*24,117*s),new V(z+5,25+j*24,117*s),.27f,Zinc);
                    }
                    Box(z,145,0,.66f,2,236,Steel);
                    Box(z,143,0,.48f,.17f,230,Lamp);
                }
                // Golden transit lanes, guide lights, crane tracks.
                for(int k=0;k<2;k++)
                {
                    Box(s*(7.94f+.29f*k),.025f,0,.114f,.02f,218,Gold);
                    Box(s*(10+.34f*k),.03f,0,.154f,.038f,218,Coal);
                }
                for(int i=-26;i<=26;i++)
                {
                    Box(9.15f*s,.037f,i*4,.26f,.04f,1.8f,White);
                    Box(10.73f*s,.034f,i*4,.21f,.046f,.55f,Lamp);
                }
                // Painted side berths, rail carts and wheel stops. Keep the
                // centre lane and the sightlines to all assembly sockets clear.
                for(int j=-2;j<=2;j++)
                {
                    float z=j*16;
                    Box(32*s,.012f,z,32,.012f,12,Truss);
                    Box(32*s,.024f,z,31.52f,.01f,11.52f,Road);
                    Box(16.2f*s,.033f,z,.3f,.02f,12,Gold);
                    for(int k=0;k<8;k++)
                        Box(17.2f*s,.035f,z+k*1.5f-5.3f,1.3f,.02f,.65f,Gold);
                    for(int k=0;k<2;k++)
                    {
                        Box(34*s,.038f,z-4+8*k,27,.02f,.11f,Zinc);
                        Box(47*s,.22f,z-3+6*k,.46f,.43f,3,Ochre);
                    }
                    if(j==0 || j==-1 && s==1)continue;
                    float cart=(30+4*j)*s;
                    Box(cart,.53f,z,12,1,6,Coal);
                    Box(cart,1.13f,z,12.4f,.24f,6.36f,Ochre);
                    for(int k=0;k<3;k++)
                    {
                        float cargoX=cart+(k-1)*3.94f;
                        Box(cargoX,2.4f,z,3.8f,2.28f,5.75f,k==0?Steel:Blue);
                        Box(cargoX,3.56f,z,3.86f,.11f,5.84f,Zinc);
                        Box(cargoX,2.88f,z-2.9f,2.9f,.22f,.07f,White);
                    }
                }
                for(int i=-3;i<=3;i++)
                {
                    float z=33*i;
                    Box(s*65,71,z,2.1f,142,3,Truss);
                    Box(s*62.8f,70,z,1.5f,140,1.3f,Zinc);
                    for(int j=0;j<10;j++)
                    {
                        float y=j*14;
                        Beam(new V(65*s,y,z-15),new V(65*s,y+14,z+15),.62f,Steel);
                        Beam(new V(65*s,y,z+15),new V(65*s,y+14,z-15),.62f,Steel);
                    }
                }
                Box(s*64,137,0,4,3.8f,227,Ochre);
                for(int j=1;j<=6;j++)
                {
                    Box(s*62,j*19,0,6,.45f,229,Truss);
                    Box(s*59,j*19,0,.38f,.51f,229,Gold);
                    for(int i=-9;i<=9;i++) Box(s*59,j*19-.35f,i*12,.3f,.21f,8,Lamp);
                }
                // Paired service towers with staggered elevator landings.
                float x=s*13.8f;
                Tower(x,14,24,3,Ochre);
                Box(x+s*2.35f,60,14,1.24f,120,2.8f,Truss);
                Box(x+s*2.32f,60,12.58f,.33f,120,.16f,Lamp);
                for(int i=1;i<=15;i++)
                {
                    float y=i*7.5f;
                    float length=i%3==0?17:7;
                    Box(x+s*(length*.5f-3),y,13,length,.38f,6.8f,Truss);
                    Box(x+s*(length*.5f-3),y,9.58f,length,.14f,.22f,Gold);
                    Box(x+s*(length*.5f-3),y+1.12f,9.58f,length,.08f,.1f,Gold);
                    for(int k=0;k<length;k+=2)Box(x+s*(k-2.95f),y+.58f,9.58f,.06f,1.1f,.07f,Gold);
                    Box(x,y-.27f,9.65f,3.8f,.17f,.52f,Lamp);
                    Beam(new V(x,y-2.6f,12),new V(x-2.9f*s,y-.18f,9.86f),.18f,Steel);
                }
                // Low support carts and cabinets give readable scale next to the rocket.
                for(int i=0;i<5;i++)
                {
                    float z=6+i*2.1f;
                    Box(12*s,.81f,z,1.18f,1.56f,1.9f,i%2==0?Zinc:Blue);
                    Box(12*s,1.67f,z,1.22f,.13f,1.97f,Steel);
                    Box(11.38f*s,1.2f,z,.09f,.28f,1.33f,Coal);
                    Box(11.32f*s,1.2f,z+.31f,.04f,.103f,.21f,Lamp);
                }
            }
            // Roller doors with folded panels and triangular stiffeners.
            for(int s=-1;s<=1;s+=2)
            {
                float z=43*s;
                for(int j=-4;j<=4;j++)
                {
                    float x=8*j;
                    Box(x,57,z,7.98f,114,.8f,Truss);
                    Box(x-3.98f,57,z-s*.54f,.34f,114,.42f,Coal);
                    for(int k=0;k<12;k++)
                    {
                        float y=9.5f*k;
                        Box(x,y+.22f,z-s*.52f,8,.28f,.22f,Navy);
                        Beam(new V(x-3.86f,y+.2f,z-s*.63f),new V(x+3.86f,y+9.36f,z-s*.63f),.16f,Navy);
                        Beam(new V(x+3.86f,y+.2f,z-s*.63f),new V(x-3.86f,y+9.36f,z-s*.63f),.16f,Navy);
                    }
                    Box(x,7,z-s*.73f,7.98f,2,.19f,Glass);
                    Box(x,8.06f,z-s*.9f,6,.16f,.48f,Lamp);
                }
            }
            Crane(24,22,-7,11);
            Crane(78,-31,17,22);
            Crane(133,5,27,42);
        }
        void Crane(float y,float z,float x,float travel)
        {
            for(int sign=-1;sign<=1;sign+=2)
            {
                var at=z+sign*2;
                Box(0,y,at,130,1.9f,1.04f,Ochre);
                Box(0,y-.92f,at,130,.22f,1.18f,Coal);
                Box(0,y+1.02f,at,130,.19f,1.14f,Gold);
                Box(0,y+2,at,130,.08f,.1f,Gold);
                for(int k=-20;k<=20;k++)
                {
                    Box(k*3,y,at,.16f,1.92f,1.16f,Gold);
                    Box(k*3,y+1.56f,at,.081f,1.06f,.08f,Gold);
                    if(k%2==0)Box(k*3,y-1.11f,at,2.3f,.15f,.63f,Lamp);
                }
                for(int i=-1;i<=1;i+=2)
                    Box(x+i*.61f,y-travel*.5f,at-sign*1.52f,.047f,travel,.047f,Coal);
            }
            Box(x,y+.63f,z,5,1.78f,5.46f,Blue);
            Box(x,y-.73f,z,3.6f,1.12f,2.8f,Steel);
            Box(x,y-travel,z,1.78f,1.16f,1.38f,Gold);
            for(int k=-2;k<=2;k++)
                Box(x+k*.31f,y-travel,z,.16f,1.19f,1.39f,Coal);
            Arch(x,y-travel-1.02f,z,.43f,.52f,.17f,.18f,NickelBeam);
            Box(x+.43f,y-travel-1.28f,z,.18f,.54f,.16f,NickelBeam);
            Box(x,y-travel-1.55f,z,.93f,.18f,.16f,NickelBeam);
        }
        const uint NickelBeam=0x586371;
    }
}
