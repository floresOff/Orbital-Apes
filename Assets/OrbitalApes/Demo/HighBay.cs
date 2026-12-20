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
            // Temporary lists are released after upload. Reserve one bay, not
            // the next power of two for every stream at each opening.
            points.Capacity=normals.Capacity=uv.Capacity=colour.Capacity=102400;
            tris.Capacity=153600;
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
            // The authored templates share one interior mesh and one material.
            // Read each once per entry, irrespective of how many levels repeat.
            var landing=new ShopModule("LiftLanding");
            var trolley=new ShopModule("LiftService");
            new ShopModule("LiftTable").Place(this,V.zero,1);
            for(int s=-1;s<=1;s+=2)
            {
                Box(0,roof*.5f,span*s,240,roof,.6f,Navy);
                Box(span*s,roof*.5f,0,.6f,roof,240,Navy);
                // Outside the service cell only the ceiling and far liners
                // enter a shot. Omit the banks hidden behind the service walls.
                for(int i=-7;i<=7;i++)
                {
                    float z=i*15;
                    Box(z,145,0,.66f,2,236,Truss);
                    Box(z,143,0,.34f,.17f,180,Lamp);
                }
                TransportLane(s);
                ServiceTower(s,landing,trolley);
                DaylightWall(s);
                HangarDoor(s);
            }
            Crane(38,23,-19,10);
            Crane(78,-31,17,22);
            Crane(133,5,27,42);
        }

        // FBX vertices are in metres, with per-loop normals, material index in
        // alpha and metric UVs. Mirrored decks must reverse triangle winding.
        readonly struct ShopModule
        {
            readonly V[] vertices,directions;
            readonly Vector2[] sheet;
            readonly Color32[] paint;
            readonly int[] indices;
            public ShopModule(string name)
            {
                var m=Resources.Load<Mesh>(name);
                if(!m || !m.isReadable)throw new System.InvalidOperationException("Missing workshop mesh "+name);
                vertices=m.vertices;directions=m.normals;sheet=m.uv;paint=m.colors32;indices=m.triangles;
                if(directions.Length!=vertices.Length || paint.Length!=vertices.Length || sheet.Length!=vertices.Length)
                    throw new System.InvalidOperationException("Incomplete workshop mesh "+name);
            }
            public void Place(VenetsMesh hall,V origin,int side)
            {
                int first=hall.points.Count;
                for(int i=0;i<vertices.Length;i++)
                {
                    V p=vertices[i],n=directions[i];p.x*=side;n.x*=side;
                    hall.points.Add(origin+p);hall.normals.Add(n);
                }
                hall.colour.AddRange(paint);hall.uv.AddRange(sheet);
                int second=side==1?1:2;
                for(int i=0;i<indices.Length;i+=3)
                {
                    hall.tris.Add(first+indices[i]);
                    hall.tris.Add(first+indices[i+second]);
                    hall.tris.Add(first+indices[i+3-second]);
                }
            }
        }

        void TransportLane(int s)
        {
            for(int k=0;k<2;k++)
            {
                Box(s*(7.94f+.29f*k),.025f,0,.09f,.02f,218,Ochre);
                Box(s*(10+.34f*k),.03f,0,.154f,.038f,218,Coal);
            }
            for(int i=-15;i<=15;i++)
            {
                Box(9.15f*s,.037f,i*4,.18f,.04f,1.8f,Zinc);
                Box(10.73f*s,.034f,i*4,.17f,.046f,.39f,Lamp);
            }
            // Recesses for handling equipment. Leave the 12 m transfer lane clear.
            for(int j=-2;j<=2;j++)
            {
                float z=j*16;
                if(j==1)continue;
                Box(22*s,.012f,z,12,.012f,11,Truss);
                Box(22*s,.024f,z,11.86f,.01f,10.82f,Road);
                for(int k=0;k<9;k++)
                    Box(16.33f*s,.035f,z+k*1.25f-5,.54f,.02f,.53f,Ochre,26*s);
                if(j==0 || j==-1 && s==1)continue;
                Box(23*s,.45f,z,9,.88f,5,Coal);
                Box(23*s,.96f,z,9.3f,.14f,5.08f,Tread);
                for(int k=-1;k<=1;k++)
                {
                    float x=23*s+k*2.9f;
                    Box(x,1.84f,z,2.77f,1.66f,4.7f,k==0?Truss:Navy);
                    Box(x,2.75f,z,2.84f,.16f,4.8f,Steel);
                    for(int corner=-1;corner<=1;corner+=2)
                        Box(x+corner*1.22f,1.85f,z,.09f,1.8f,4.78f,Coal);
                    Box(x-.61f,2.22f,z-2.37f,.66f,.29f,.07f,Zinc);
                }
            }
        }

        const uint Tread=0x9e6327, Painted=0x263346, Rib=0x1d2b3c;
        const float Post=10.95f,Rear=18.72f;
        void ServiceTower(int s,ShopModule level,ShopModule trolley)
        {
            int first=colour.Count;
            float x=s*Post;
            for(int i=0;i<5;i++)level.Place(this,new V(x,i*7.5f,Rear),s);
            // Upper maintenance levels keep their silhouette with fewer struts.
            for(int i=5;i<16;i++)
            {
                float y=i*7.5f;
                Box(x+2.18f*s,y+3.75f,Rear,1.46f,7.5f,3.04f,Tread);
                for(int k=-1;k<=1;k+=2)
                {
                    float px=x+k*1.13f;
                    Box(px,y+3.75f,Rear,.19f,7.5f,2.24f,Ochre);
                    Beam(new V(px,y,Rear-1.11f),new V(x-k*1.13f,y+7.5f,Rear-1.11f),.154f,Tread);
                }
                Box(x,y+7.2f,Rear-1.55f,5.14f,.22f,2.2f,Truss);
                Box(x,y+8.29f,Rear-2.62f,5.14f,.087f,.08f,Ochre);
                for(int k=-2;k<=2;k+=2)Box(x+k*1.22f,y+7.8f,Rear-2.62f,.074f,1,.072f,Tread);
                Box(x,y+6.97f,Rear-2.58f,.78f,.21f,.31f,Lamp);
            }
            // Service runs and handrails route outwards around the opening.
            const float length=15.82f;
            for(int i=1;i<=7;i++)
            {
                float y=15*i-.34f;
                Box(s*21.27f,y,Rear-1.48f,length,.38f,2,Truss);
                Box(s*21.27f,y+.08f,Rear-2.57f,length,.096f,.17f,Tread);
                Box(s*21.27f,y+1.24f,Rear-2.49f,length,.072f,.071f,Ochre);
                for(int k=0;k<9;k++)Box(s*(13.43f+1.96f*k),y+.69f,Rear-2.49f,.062f,1.1f,.07f,Ochre);
                Beam(new V(s*29.18f,y-7.5f,13.49f),new V(s*22,y-.19f,Rear-2),.24f,Truss);
                Box(s*29.09f,y-7.37f,13.49f,.95f,.73f,.78f,Tread);
                for(int k=0;k<3;k++)Box(s*(16.8f+4.8f*k),y-.28f,Rear-2.41f,.59f,.14f,.27f,Lamp);
            }
            for(int k=0;k<3;k++)
            {
                float dx=s*(13.25f+k*.146f);
                Box(dx,18.79f,Rear-1.62f,.034f,37.58f,.034f,Coal);
            }
            Cutaway(first,16);
            trolley.Place(this,new V(s*11.4f,0,14.1f),s);
            if(s==1)trolley.Place(this,new V(18.6f,0,9.6f),s);
        }

        // Bits 4 and 5 belong to whole cutaway groups in Venets.shader.
        // Leave the bottom four material bits and the lift's top bits intact.
        void Cutaway(int first,byte group)
        {
            for(int i=first;i<colour.Count;i++)
            {
                var c=colour[i];
                c.a|=group;
                colour[i]=c;
            }
        }

        void DaylightWall(int s)
        {
            // The middle pier behind the stack stays dark in side elevations.
            int first=colour.Count;
            const float r=30;
            for(int col=-4;col<=4;col++)
            {
                float z=col*9;
                Box(s*r,62,z,.81f,124,9.04f,Painted);
                Box(s*(r-.7f),62,z+4.49f,.85f,124,.46f,Rib);
                Box(s*(r-1.14f),62,z+4.49f,.074f,124,.64f,Tread);
                for(int row=0;row<8;row++)
                {
                    float y=9+row*15;
                    if(col==0)
                    {
                        Beam(new V(s*(r-.5f),y-6,z-4),new V(s*(r-.5f),y+5,z+4),.15f,Rib);
                        continue;
                    }
                    // A fixed bank of four-by-three lights, behind 3D reveals.
                    // Dense muntins are filtered by their pixel footprint.
                    var c=new V(s*(r-.52f),y,z);
                    var a=V.forward*4.175f;
                    var b=V.up*3.5f;
                    Quad(c-a-b,c+a-b,c+a+b,c-a+b,Glass,V.left*s);
                    Box(s*(r-.79f),y-3.59f,z,.69f,.18f,8.56f,Truss);
                    if(row<3)
                    {
                        Box(s*(r-1),y+4.15f,z,1.2f,.51f,8.68f,Truss);
                        Box(s*(r-1.6f),y+4.27f,z,.068f,.087f,8.84f,Tread);
                    }
                }
            }
            Box(s*29.31f,2.55f,0,.86f,5.09f,81,Truss);
            Box(s*29.3f,121,0,3.86f,2.6f,83,Tread);
            // The dark side bays form a portal at maximum camera distance.
            // Their end frames travel with the corresponding side wall.
            for(int end=-1;end<=1;end+=2)
            {
                float z=end*42.1f;
                Box(s*44.6f,62,z,28.6f,124,.51f,Painted);
                Box(s*30,62,z,1.34f,124,3.8f,Truss);
                Box(s*31.12f,62,z+end,.39f,124,.53f,Tread);
                for(int j=0;j<7;j++)
                    Box(s*44.6f,6+17*j,z+end*.47f,27.5f,.56f,.71f,Truss);
            }
            Cutaway(first,48);
            // Depth behind the cutaway is also the side elevation seen at
            // maximum zoom. Do not spend vertices on closed, invisible solids.
            for(int j=0;j<4;j++)Box(s*58.93f,16+j*32,0,.42f,31.9f,180,Navy);
        }

        void HangarDoor(int s)
        {
            float z=43*s;
            // Dust-blue folding doors. Only the side service runs are lit.
            for(int j=-5;j<=5;j++)
            {
                float x=5.6f*j;
                Box(x,60,z,5.63f,120,.72f,Painted);
                Box(x-2.75f,60,z-s*.43f,.134f,120,.34f,Rib);
                for(int k=0;k<12;k++)
                {
                    float y=10*k;
                    Box(x,y+.12f,z-s*.47f,5.54f,.16f,.22f,Rib);
                    for(int t=-1;t<=1;t+=2)
                    {
                        var a=new V(x-2.63f*t,y+.2f,z-s*.59f);
                        var b=new V(x+2.63f*t,y+9.92f,z-s*.59f);
                        var d=V.right*.088f;
                        Quad(a-d,a+d,b+d,b-d,Rib,V.back*s);
                    }
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                Box(side*20,60,z-s*.82f,.7f,120,.8f,Truss);
                Box(side*20,60,z-s*1.23f,.51f,120,.045f,Tread);
                for(int i=1;i<=5;i++)
                {
                    Box(side*24.5f,15*i,z-s*.87f,8.51f,.35f,1.61f,Truss);
                    Box(side*23,15*i-.28f,z-s*1.3f,.86f,.18f,.66f,Lamp);
                }
            }
        }
        void Crane(float y,float z,float x,float travel)
        {
            int first=colour.Count;
            for(int sign=-1;sign<=1;sign+=2)
            {
                var at=z+sign*2;
                Box(0,y,at,130,1.9f,1.04f,Ochre);
                Box(0,y-.92f,at,130,.22f,1.18f,Coal);
                Box(0,y+1.02f,at,130,.19f,1.14f,Gold);
                Box(0,y+2,at,130,.08f,.1f,Gold);
                for(int k=-10;k<=10;k++)
                {
                    Box(k*6,y,at,.16f,1.92f,1.16f,Tread);
                    Box(k*6,y+1.56f,at,.081f,1.06f,.08f,Tread);
                    if(k%2==0)Box(k*6,y-1.11f,at,1.06f,.15f,.63f,Lamp);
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
            Cutaway(first,32);
        }
        const uint NickelBeam=0x586371;
    }
}
