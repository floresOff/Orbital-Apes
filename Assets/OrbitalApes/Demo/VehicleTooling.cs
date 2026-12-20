using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    // One mesh per catalog item, shared across every occurrence. The low byte
    // of the paint is metalness. Texcoords are authored at a constant metre scale.
    internal sealed partial class VehicleTooling
    {
        const uint Enamel=0xE2EAF21B, Pearl=0xF5F6F226, Alloy=0xA6B6CAE4,
            Nickel=0x6C8093D8, Graphite=0x293345B8, Seal=0x10182513,
            Lapis=0x23478B46, Blue=0x2868A94D, Amber=0xFF942D44, Copper=0xC67F51D7,
            Glass=0x143B59DE, Tile=0x322E3010, Red=0xC3443230;
        readonly List<V> positions=new(),normals=new();
        readonly List<Vector2> tex=new();
        readonly List<Color32> colors=new();
        readonly List<int> indices=new();
        readonly PartSpec part;
        static readonly V Y=V.up;
        static V Rad(float angle)=>Quaternion.AngleAxis(angle,Y)*V.back;
        static V Tangent(V n)=>V.Cross(Y,n);
        VehicleTooling(PartSpec p){part=p;}

        public static Mesh Create(PartSpec spec,PartSpec above=null)
        {
            if(spec.Kind==ModuleKind.Reflector)return TelescopeHardware.Stowed();
            if(spec.Kind==ModuleKind.SolarWing)return SolarHardware.Fixed(false,true);
            if(spec.Lamp || OpticalTrain.Fits(spec.Kind) || spec.Kind is ModuleKind.FlightComputer or ModuleKind.Fairing
                or ModuleKind.SolarTile or ModuleKind.SolarStrip or ModuleKind.Battery or ModuleKind.PowerBank
                or ModuleKind.Spectrograph or ModuleKind.Whip or ModuleKind.Dish
                or ModuleKind.DeepDish or ModuleKind.Recorder)
            {
                // Shared for every copy on this craft. VehicleAssets owns the
                // runtime mesh, not the underlying imported resource.
                var mesh=Resources.Load<Mesh>((OpticalTrain.Fits(spec.Kind)?"Optic":"Hardware")+spec.Code);
                if(!mesh || !mesh.isReadable)throw new System.InvalidOperationException("Missing vehicle mesh "+spec.Code);
                var instance=Object.Instantiate(mesh);
                instance.name="Венец · "+spec.Code;
                return instance;
            }
            var tool=new VehicleTooling(spec);
            switch(spec.Kind)
            {
                case ModuleKind.MotorS:case ModuleKind.MotorL: tool.Engine();break;
                case ModuleKind.TankS:case ModuleKind.TankL: tool.Tank();break;
                case ModuleKind.Cabin:tool.Cabin();break;
                case ModuleKind.Radial:tool.Pylon();break;
                case ModuleKind.Nose:tool.Fairing();break;
                case ModuleKind.Adapter:tool.Reducer();break;
                case ModuleKind.Shield:tool.Shield();break;
                case ModuleKind.Decoupler:
                    tool.Coupling();
                    if(above!=null && above.Motor)tool.Interstage(above);
                    break;
                case ModuleKind.Chute:tool.Chute();break;
                default:tool.Equipment();break;
            }
            return tool.Finish("Венец · "+spec.Code);
        }

        Mesh Finish(string label)
        {
            var m=new Mesh{name=label,indexFormat=positions.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(positions);
            m.SetColors(colors);m.SetNormals(normals);m.SetUVs(0,tex);
            m.SetTriangles(indices,0);
            m.RecalculateTangents();m.RecalculateBounds();
            return m;
        }

        public static Mesh Collar()
        {
            var tool=new VehicleTooling(PartSpec.Get(ModuleKind.Cabin));
            for(int j=0;j<96;j++)
            {
                float a=j*3.75f,b=a+3.75f;
                V Normal(float angle,float height)=>Rad(angle)*Mathf.Cos(height)+Y*Mathf.Sin(height);
                V Point(float angle,float height)
                {
                    float seam=(angle%30==0)?.162f:.19f;
                    return Y*(tool.part.Height*.5f)+Rad(angle)*1.188f+Normal(angle,height)*seam;
                }
                for(int k=0;k<14;k++)
                {
                    float h=k*Mathf.PI/7,l=(k+1)*Mathf.PI/7;
                    var paint=j%8==0?Graphite:k==1 && j%4!=3?Pearl:j%24<8?Red:Amber;
                    tool.Face(Point(a,h),Point(b,h),Point(b,l),Point(a,l),
                        Normal(a,(h+l)*.5f),Normal(b,(h+l)*.5f),paint);
                }
            }
            return tool.Finish("Спасательный поплавок");
        }

        void Face(V a,V b,V c,V d,V na,V nb,uint paint,float u=0,float v=0)
        {
            var colour=new Color32((byte)(paint>>24),(byte)(paint>>16),(byte)(paint>>8),(byte)paint);
            int k=positions.Count;
            float w=V.Distance(a,b),h=V.Distance(a,d);
            void Point(V p,V n,float x,float y)
            {
                positions.Add(p-Y*(part.Height*.5f));normals.Add(n);
                tex.Add(new Vector2(x,y));colors.Add(colour);
            }
            Point(a,na,u,v);Point(b,nb,u+w,v);Point(c,nb,u+w,v+h);Point(d,na,u,v+h);
            bool flip=V.Dot(V.Cross(b-a,d-a),na)<0;
            indices.Add(k);indices.Add(k+(flip?2:1));indices.Add(k+(flip?1:2));
            if(c==d)return;
            indices.Add(k);indices.Add(k+(flip?3:2));indices.Add(k+(flip?2:3));
        }
        void Box(V p,V x,V y,V z,uint paint)
        {
            x*=.5f;y*=.5f;z*=.5f;
            void Panel(V n,V r,V t)=>Face(p+n-r-t,p+n+r-t,p+n+r+t,p+n-r+t,n.normalized,n.normalized,paint);
            Panel(x,y,z);Panel(-x,y,z);Panel(y,x,z);Panel(-y,x,z);Panel(z,x,y);Panel(-z,x,y);
        }
        void Plate(V n,float radius,float at,float w,float h,float depth,uint paint)=>
            Box(n*radius+Y*at,Tangent(n)*w,Y*h,n*depth,paint);
        void Tube(V a,V b,float r,float end,uint paint,int sides=12,bool caps=true,bool inside=false)
        {
            var axis=(b-a).normalized;
            var x=V.Cross(axis,Mathf.Abs(axis.y)>.9f?V.right:Y).normalized;
            var z=V.Cross(x,axis);
            V Out(int j){float t=j*(2*Mathf.PI/sides);return x*Mathf.Cos(t)+z*Mathf.Sin(t);}
            float slope=(r-end)/V.Distance(a,b);
            for(int j=0;j<sides;j++)
            {
                var l=Out(j);var right=Out(j+1);
                V Normal(V n)=>(n+axis*slope).normalized*(inside?-1:1);
                Face(a+l*r,a+right*r,b+right*end,b+l*end,Normal(l),Normal(right),paint,j*r*2*Mathf.PI/sides,a.y);
                if(!caps)continue;
                Face(a+l*r,a+right*r,a,a,-axis,-axis,paint);
                Face(b+l*end,b+right*end,b,b,axis,axis,paint);
            }
        }
        void Shell(float y,float height,float a,float b,uint paint,bool close=false)=>
            Tube(Y*y,Y*(y+height),a,b,paint,56,close);
        void Band(float y,float h,float r,uint paint)=>Shell(y,h,r,r,paint);
        void Pipe(float radius,uint finish,params V[] route)
        {
            for(int i=1;i<route.Length;i++)
                Tube(route[i-1],route[i],radius,radius,finish,10,false);
        }
        void Flange(float y,float r,float thickness,int bolts=24)
        {
            Band(y,thickness,r,Nickel);
            Band(y+.011f,.023f,r+.004f,Alloy);
            Band(y+thickness-.018f,.012f,r+.004f,Seal);
            for(int i=0;i<bolts;i++)
            {
                var n=Rad(360f*i/bolts);
                var p=n*r+Y*(y+thickness*.52f);
                Tube(p,p+n*.018f,.019f,.017f,Alloy,6);
            }
        }
        void Tank()
        {
            float h=part.Height,r=part.Radius;
            bool longTank=part.Kind==ModuleKind.TankL;
            float barrel=r-.028f;
            Shell(0,.17f,r*.87f,barrel,Graphite,true);
            Band(.17f,h-.34f,barrel,Enamel);
            Shell(h-.17f,.17f,barrel,.84f*r,Graphite,true);
            Flange(.08f,r,.11f);Flange(h-.19f,r,.11f);
            int count=longTank?5:3;
            for(int j=0;j<count;j++)
            {
                float y=.18f+j*(h-.36f)/count;
                Band(y,.024f,barrel+.005f,Nickel);
                Band(y+.024f,.018f,barrel+.008f,Pearl);
            }
            Band(.21f,h*.083f,barrel+.009f,longTank?Lapis:Blue);
            Band(.21f+h*.083f,.052f,barrel+.012f,Amber);
            Band(h-.46f,.19f,barrel+.009f,Graphite);
            for(int j=0;j<32;j++)
            {
                var n=Rad(j*11.25f);
                Plate(n,barrel+.018f,h-.365f,.052f,.185f,.015f,j%4==0?Amber:Alloy);
            }
            for(int j=0;j<4;j++)
            {
                var n=Rad(j*90+45);
                Plate(n,r-.009f,h*.51f,.083f,h-.66f,.028f,Nickel);
                Tube(n*r+Y*.42f,n*r+Y*(h-.4f),.03f,.03f,Alloy);
                for(float y=.48f;y<h-.44f;y+=.74f) Plate(n,r+.019f,y,.115f,.047f,.05f,Graphite);
                Plate(n,r+.016f,h*.65f,.14f,.22f,.07f,Amber);
                var f=Rad(j*90);
                for(int i=0;i<3;i++)
                    Plate(Rad(j*90+7*(i-1)),barrel+.012f,h*.73f,.075f,i==1?.33f:.2f,.013f,i==1?Amber:Lapis);
                var port=f*barrel+Y*h*.33f;
                Tube(port,port+f*.038f,.105f,.103f,Nickel,20);
                Tube(port+f*.039f,port+f*.054f,.071f,.066f,Graphite,18);
                Tube(port+f*.054f,port+f*.058f,.044f,.044f,Copper,8);
            }
            // Stencilled vertical tank code on opposite faces.
            string[] glyphs={"1111100100010000100001000","0010001100001000010001110","0110010000111101001001100","1001010010111100001000010"};
            for(int side=0;side<2;side++)
            for(int j=0;j<(longTank?3:2);j++)
            {
                string mask=glyphs[j==0?0:longTank?j:3];
                float w=longTank?.092f:.055f;
                for(int k=0;k<25;k++)if(mask[k]=='1')
                    Plate(Rad(side*180+(k%5-2)*w/barrel*Mathf.Rad2Deg),barrel+.004f,
                        h*.63f-(j*6+k/5)*w,w*1.04f,w*1.03f,.008f,Lapis);
            }
        }
        void Engine()
        {
            float h=part.Height,r=part.Radius;
            bool large=part.Kind==ModuleKind.MotorL;
            float bell=large?.82f:.49f, throat=bell*.31f;
            float Radius(float t)=>throat+(bell-throat)*(1-Mathf.Pow(t,1.56f));
            // Hollow bell with a rolled lip, regenerative cooling jacket and bands.
            for(int j=0;j<14;j++)
            {
                float t=j/14f,u=(j+1)/14f;
                float y=h*.53f*t,len=h*.53f/14;
                float a=Radius(t),b=Radius(u);
                Shell(y,len,a,b,j<6?Graphite:Nickel);
                Tube(Y*y,Y*(y+len),a-.027f,b-.027f,j<6?Tile:Seal,56,false,true);
                Shell(y,len*.18f,a+.013f,Mathf.Lerp(a,b,.18f)+.013f,j%4==0?Copper:Alloy);
            }
            Band(0,.039f,bell+.021f,Nickel);
            Shell(.53f*h,.08f*h,throat,throat*1.41f,Copper,true);
            Shell(.61f*h,.24f*h,throat*1.41f,throat*1.41f,Nickel);
            for(int i=0;i<6;i++)Band(h*(.61f+.04f*i),h*.021f,throat*1.47f,i%2==0?Copper:Graphite);
            Shell(h*.83f,h*.09f,r*.42f,r*.89f,Graphite,true);
            Shell(h*.92f,h*.08f,r*.98f,r*.98f,Enamel,true);
            Flange(h-.09f,r,.086f);
            for(int j=0;j<(large?8:6);j++)
            {
                var n=Rad(360f*j/(large?8:6)+22.5f);
                var a=n*r*.87f+Y*h*.92f;
                var b=n*throat*1.62f+Y*h*.56f;
                Tube(a,b,.057f,.043f,Alloy,10);
                var p=n*r*.82f;
                Plate(n,r*.82f,.905f*h,.18f,.12f,.29f,Graphite);
                Tube(p+Y*h*.71f,p+Y*h*.86f,r*.11f,r*.11f,j%2==0?Nickel:Copper,14);
                Pipe(.034f,j%2==0?Copper:Alloy,p+Y*h*.91f,p+Y*h*.61f,
                    p*.92f+Y*h*.54f,n*Radius(.8f)+Y*h*.424f);
                Tube(p+Y*h*.7f,p+Y*h*.725f,r*.13f,r*.13f,Graphite);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                var x=V.right*sign;
                var pump=x*r*.51f+Y*h*.71f;
                Tube(pump-V.forward*.26f,pump+V.forward*.26f,.17f*r,.17f*r,Nickel,24);
                Tube(pump+V.back*.26f,pump+V.back*.3f,.14f*r,.12f*r,Amber,16);
                Tube(pump+V.back*.3f,pump+V.back*.31f,.071f*r,.065f*r,Seal,10);
                Pipe(.055f,Alloy,pump+V.forward*.26f,pump+V.forward*.39f,
                    x*.23f+Y*h*.63f+V.forward*.39f,Y*h*.52f+V.forward*throat);
            }
            if(large)
            {
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var p=V.forward*(sign*.65f);
                    Tube(p+Y*1.05f,p+Y*1.51f,.192f,.07f,Graphite,24,false);
                    Tube(p+Y*1.51f,p+Y*2.35f,.078f,.09f,Copper,12);
                    Tube(p+Y*1.13f,p+Y*1.17f,.18f,.172f,Alloy,24,false);
                }
            }
        }

        void Cabin()
        {
            Shell(0,.055f,.79f,.92f,Nickel,true);
            Shell(.055f,.15f,.92f,1,Graphite);
            Band(.205f,.2f,1,Graphite);
            Flange(.28f,1.008f,.104f,32);
            Shell(.4f,.12f,1,.977f,Lapis);
            Shell(.52f,1.46f,.977f,.628f,Pearl);
            Shell(1.98f,.29f,.628f,.56f,Graphite);
            Shell(2.27f,.23f,.56f,.54f,Enamel,true);
            Shell(2.28f,.047f,.566f,.562f,Amber);
            Flange(2.4f,.566f,.097f,16);
            for(int i=0;i<24;i++)
            {
                var n=Rad(i*15);
                Plate(n,.986f,.259f,.225f,.09f,.04f,Tile);
                if(i%3==0)
                {
                    Pipe(.012f,Nickel,n*.981f+Y*.52f,n*.629f+Y*1.98f);
                    Plate(n,.62f,2.1f,.106f,.135f,.04f,Alloy);
                }
            }
            for(int i=0;i<4;i++)
            {
                var n=Rad(90*i+22.5f);
                var up=(Y-n*.24f).normalized;
                var normal=(n+Y*.24f).normalized;
                var p=n*.76f+Y*1.46f;
                Tube(p-normal*.03f,p+normal*.065f,.287f,.268f,Lapis,36);
                Tube(p+normal*.065f,p+normal*.083f,.236f,.226f,Alloy,36);
                Tube(p+normal*.083f,p+normal*.1f,.195f,.19f,Seal,36);
                Tube(p+normal*.10f,p+normal*.108f,.174f,.17f,Glass,40);
                for(int j=0;j<12;j++)
                {
                    var anchor=p+Quaternion.AngleAxis(j*30,normal)*up*.249f;
                    Tube(anchor+normal*.066f,anchor+normal*.077f,.011f,.011f,Nickel,6);
                }
                var rail=Rad(i*90-22.5f);
                var cross=Tangent(rail);
                var point=rail*.9f+Y*.88f;
                Box(point,cross*.38f,(Y-rail*.24f)*.33f,(rail+Y*.24f)*.048f,Nickel);
                for(int j=-2;j<=2;j++)
                    Box(point+rail*(.034f-.012f*j)+Y*(j*.052f),cross*.29f,Y*.021f,rail*.03f,Graphite);
                Pipe(.018f,Amber,rail*.75f+Y*1.47f,rail*.81f+Y*1.46f,
                    rail*.88f+Y*1.19f,rail*.81f+Y*1.18f);
            }
        }

        void Fairing()
        {
            // Tangent ogive. No flat end cap at the tip.
            float h=part.Height-.17f,arc=(1+h*h)*.5f;
            float Profile(float y)=>Mathf.Sqrt(arc*arc-y*y)+1-arc;
            Shell(0,.15f,1,1,Enamel,true);
            Flange(0,.993f,.111f,28);
            for(int j=0;j<30;j++)
            {
                float a=j*h/30,b=(j+1)*h/30;
                float r=Profile(a),q=Profile(b);
                Shell(.15f+a,b-a,r,q,j==2?Lapis:j==4?Blue:j>26?Nickel:Pearl);
                for(int line=0;line<6;line++)
                {
                    var n=Rad(60*line);
                    Tube(n*r+Y*(.15f+a),n*q+Y*(.15f+b),.006f,.006f,Alloy,5,false);
                }
            }
            Shell(part.Height-.086f,.086f,.071f,.007f,Amber,true);
            for(int j=0;j<12;j++)Plate(Rad(j*30),.992f,.23f,.044f,.122f,.026f,Nickel);
        }

        void Reducer()
        {
            Shell(0,.114f,1,1,Graphite,true);
            Flange(.012f,1,.099f);
            Shell(.114f,.592f,.988f,.72f,Pearl);
            Shell(.114f,.071f,.99f,.958f,Lapis);
            Shell(.706f,.154f,.72f,.72f,Graphite,true);
            Flange(.75f,.723f,.108f,18);
            for(int i=0;i<24;i++)
            {
                var n=Rad(15*i);
                Tube(n*.986f+Y*.114f,n*.72f+Y*.706f,.012f,.008f,Alloy,8);
                if(i%4==0)
                {
                    Pipe(.029f,Amber,n+Y*.067f,n*1.019f+Y*.11f,n*.758f+Y*.718f,n*.737f+Y*.809f);
                    Plate(n,.754f,.711f,.094f,.052f,.085f,Nickel);
                }
            }
        }

        void Pylon()
        {
            // Local +X points away from the core on all radial members.
            var x=V.right;var z=V.forward;
            var middle=Y*(part.Height*.5f);
            for(int i=-1;i<=1;i+=2)
            {
                Box(middle+x*(i*.132f),x*.051f,Y*1.81f,z*.245f,Graphite);
                Box(middle+x*(i*.103f),x*.027f,Y*1.76f,z*.221f,Alloy);
                Box(middle+z*(i*.092f),x*.168f,Y*.79f,z*.023f,Amber);
                var p=middle+Y*(i*.655f);
                Tube(p-x*.105f,p+x*.105f,.122f,.122f,Nickel,20);
                Tube(p-x*.037f,p+x*.037f,.133f,.133f,Red,20);
                for(int j=-1;j<=1;j+=2)
                {
                    var q=p+z*(j*.12f);
                    Tube(q,q+z*(j*.036f),.055f,.049f,Seal,8);
                    Box(middle+Y*(i*.445f)+z*(j*.117f),x*.198f,Y*.036f,z*.034f,Copper);
                    for(int t=-2;t<=2;t++)
                        Box(middle+Y*(t*.147f)+z*(j*.108f),x*.166f,Y*.063f+x*.043f,z*.014f,Seal);
                }
            }
            Tube(Y*.14f,Y*1.68f,.077f,.077f,Graphite,18);
        }

        void Shield()
        {
            // Convex carbon insert. Tile gaps expose a continuous dark backing.
            const uint Char=0x251E2010;
            const int bands=7;
            float Dome(float r)=>.002f+.092f*r*r;
            V Point(float a,float r)=>Rad(a)*r+Y*Dome(r);
            V Out(float a,float r)=>(Rad(a)*(.184f*r)-Y).normalized;
            for(int j=0;j<bands;j++)
            {
                float a=j*.14f,b=a+.14f;
                Tube(Y*(Dome(a)+.004f),Y*(Dome(b)+.004f),a,b,Seal,72,false);
                int count=6+j*6;
                for(int k=0;k<count;k++)
                {
                    float from=(k+.5f*(j%2))*360/count,to=from+360f/count;
                    uint tint=((k+j*3)%7) switch{1=>0x58403913,4=>0x4637380B,5=>0x614E4512,_=>0x503E3710};
                    float inner=a+.002f,outer=b-.002f;
                    for(int i=0;i<3;i++)
                    {
                        float start=Mathf.Lerp(from+.13f,to-.13f,i/3f);
                        float end=Mathf.Lerp(from+.13f,to-.13f,(i+1)/3f);
                        Face(Point(start,inner),Point(end,inner),Point(end,outer),Point(start,outer),
                            Out(start,b),Out(end,b),tint);
                    }
                }
            }
            Shell(.089f,.036f,.979f,1,Char);
            Shell(.125f,.035f,1,.926f,Nickel,true);
            Band(.119f,.012f,1.001f,Copper);
            for(int i=0;i<36;i++)
            {
                var n=Rad(10*i);
                Plate(n,.995f,.112f,.158f,.031f,.012f,i%6==0?Amber:Tile);
                if(i%3==0)Plate(n,.949f,.144f,.087f,.028f,.068f,Alloy);
            }
        }

        // These braces belong to the ring. They stay with the discarded stage.
        void Interstage(PartSpec motor)
        {
            float y=part.Height;
            float end=y+.935f*motor.Height;
            float top=motor.Radius+.015f;
            Flange(end-.08f,top,.078f,16);
            Shell(y,.12f,.982f,.954f,Enamel);
            Tube(Y*y,Y*(y+.12f),.947f,.936f,Graphite,56,false,true);
            for(int i=0;i<12;i++)
            {
                float angle=i*30;
                var foot=Rad(angle)*.934f+Y*(y+.048f);
                var join=Rad(angle+15)*top+Y*(end-.044f);
                var next=Rad(angle+30)*.934f+Y*(y+.048f);
                Tube(foot,join,.042f,.032f,i%3==0?Amber:Alloy,8);
                Tube(join,next,.032f,.042f,Nickel,8);
                Plate(Rad(angle),.944f,y+.074f,.131f,.149f,.057f,Graphite);
                Plate(Rad(angle+15),top,end-.043f,.132f,.096f,.047f,Enamel);
            }
        }

        void Chute()
        {
            Shell(0,.13f,.54f,.54f,Graphite,true);
            Shell(.13f,.24f,.545f,.498f,Amber);
            Shell(.37f,.09f,.498f,.35f,Red);
            Shell(.46f,.02f,.35f,.28f,Pearl,true);
            Flange(0,.552f,.095f,12);
            Band(.13f,.04f,.55f,Enamel);
            for(int i=0;i<8;i++)
            {
                var n=Rad(i*45);
                Pipe(.025f,Graphite,n*.554f+Y*.1f,n*.511f+Y*.37f,n*.35f+Y*.461f);
                Plate(n,.541f,.23f,.116f,.065f,.04f,Alloy);
            }
        }

        void Coupling()
        {
            // Open interstage, two clamping rails and explosive bolt housings.
            Band(.015f,.39f,.94f,Graphite);
            Band(.14f,.14f,.957f,Amber);
            Flange(0,1,.1f);Flange(.32f,1,.1f);
            for(int j=0;j<32;j++)
            {
                var n=Rad(j*11.25f);
                if(j%4==0)
                {
                    Plate(n,.974f,.21f,.164f,.216f,.093f,Nickel);
                    Plate(n,1.019f,.21f,.084f,.12f,.019f,Red);
                }
                else Box(n*.963f+Y*.21f,Tangent(n)*.084f,Y*.14f+Tangent(n)*.069f,n*.016f,Seal);
            }
        }
    }
}
