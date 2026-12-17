using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VehicleTooling
    {
        const uint CellBlue=0x20357776, CellViolet=0x30478755, Cyan=0x54C7CC36;
        static readonly V X=V.right,Z=V.forward;

        void Equipment()
        {
            switch(part.Kind)
            {
                case K.Telescope:Optics();break;
                case K.Rack:case K.Truss:Frame();break;
                case K.PowerBank:case K.Sampler:Carousel();break;
                case K.SolarStrip:case K.SolarTile:case K.SolarWing:Panel();break;
                case K.Dish:case K.DeepDish:Reflector();break;
                default:Instrument();break;
            }
        }

        void Optics()
        {
            float r=part.Radius,h=part.Height;
            Foot(r,h);
            var p=Y*(h*.47f);
            Tube(p-X*.18f,p,.093f,.115f,Nickel);
            Tube(p-Y*.30f,p+Y*.29f,.177f,.177f,Pearl,32);
            Tube(p-Y*.31f,p-Y*.23f,.186f,.186f,Lapis,32);
            Tube(p+Y*.21f,p+Y*.34f,.204f,.211f,Graphite,32);
            Tube(p+Y*.32f,p+Y*.35f,.173f,.17f,CellViolet,32);
            Tube(p+Y*.35f,p+Y*.355f,.122f,.12f,CellBlue,32);
            for(int i=0;i<4;i++)Plate(X,.17f,.19f+.057f*i,.18f,.027f,.03f,Nickel);
            Plate(X,.17f,.43f,.077f,.036f,.026f,Amber);
        }

        void Frame()
        {
            float h=part.Height,r=part.Radius;
            bool open=part.Kind==K.Truss;
            Flange(0,r,.097f);Flange(h-.097f,r,.097f);
            Shell(.03f,h-.06f,.19f,.19f,Graphite,true);
            if(!open)Shell(.09f,h-.18f,r-.063f,r-.063f,Seal,true);
            for(int i=0;i<12;i++)
            {
                var n=Rad(30*i);
                var a=n*(r-.04f)+Y*.09f;
                var b=a+Y*(h-.18f);
                if(open)
                {
                    if(i%2==0)Tube(a,b,.042f,.042f,Enamel);
                    Tube(a,Rad(30*i+30)*(r-.041f)+Y*(h-.09f),.022f,.022f,Alloy);
                    Tube(b,Rad(30*i+30)*(r-.079f)+Y*.09f,.022f,.022f,Nickel);
                    if(i%3==0)Tube(n*.225f,n*.225f+Y*h,.032f,.032f,i%2==0?Amber:Copper);
                }
                else
                {
                    Plate(n,.95f,h*.5f,.476f,h-.22f,.066f,i%4==0?Lapis:Enamel);
                    Plate(n,.99f,.29f,.30f,.032f,.014f,Amber);
                    for(int j=0;j<4;j++)Plate(n,.986f,.72f+.061f*j,.35f,.028f,.018f,Graphite);
                }
            }
        }

        void Carousel()
        {
            float h=part.Height,r=part.Radius;
            bool kit=part.Kind==K.Sampler;
            Shell(0,h,r-.045f,r-.045f,Graphite,true);
            Flange(0,r,.057f,16);Flange(h-.057f,r,.057f,16);
            for(int i=0;i<16;i++)
            {
                var n=Rad(i*22.5f);
                float width=r*.33f;
                Plate(n,r-.03f,h/2,width,h-.13f,.069f,kit?Pearl:i%2==0?Lapis:Blue);
                Plate(n,r+.006f,h*.63f,width*.7f,h*.086f,.014f,kit?Amber:Cyan);
                if(kit && i%4==0)
                {
                    Tube(n*(r+.01f)+Y*.14f,n*(r+.043f)+Y*.14f,.076f,.068f,Seal,16);
                    Tube(n*(r+.04f)+Y*.14f,n*(r+.048f)+Y*.14f,.048f,.048f,Copper,12);
                }
            }
        }

        void Foot(float r,float h)
        {
            for(int i=-1;i<=1;i+=2)
            {
                float y=h*(.5f+i*.29f);
                Plate(X,-r*.78f,y,r*.54f,h*.12f,r*.54f,Nickel);
                Plate(X,-r*.48f,y,r,.026f,.044f,Amber);
            }
            Plate(X,-r*.4f,h/2,r*1.1f,h*.74f,r*.27f,Graphite);
        }

        void Array(V centre,V along,V across,V normal,float width,float height,int columns,int rows)
        {
            Box(centre,along*width,across*height,normal*.036f,Alloy);
            float w=width/columns,h=height/rows;
            for(int i=0;i<columns;i++)
            for(int j=0;j<rows;j++)
            {
                var p=centre+along*((i+.5f)*w-width*.5f)+across*((j+.5f)*h-height*.5f);
                Box(p+normal*.021f,along*(w-.009f),across*(h-.009f),normal*.009f,
                    (i+2*j)%5==0?CellViolet:CellBlue);
                Box(p+normal*.026f,along*(w*.033f),across*(h-.008f),normal*.002f,Alloy);
            }
        }

        void Panel()
        {
            float r=part.Radius,h=part.Height;
            Foot(r,h);
            var centre=Y*(h/2);
            if(part.Kind==K.SolarWing)
            {
                Tube(centre-X*.11f,centre+X*.05f,.112f,.112f,Nickel,24);
                for(int i=0;i<4;i++)Plate(X,.055f+i*.048f,h/2,.346f,h-.12f,.04f,Graphite);
                for(int i=0;i<2;i++)Plate(X,.202f,.18f+i*(h-.36f),.37f,.065f,.036f,Amber);
                Array(centre+X*.22f,Z,Y,X,.32f,h-.5f,3,7);
            }
            else
            {
                bool wide=part.Kind==K.SolarStrip;
                Array(centre,Z,Y,X,wide?.56f:.38f,wide?2.16f:.86f,wide?5:3,wide?16:6);
            }
        }

        // Separate moving surface on the flight model. Local X is the spar.
        public static Mesh Wing()
        {
            var tool=new VehicleTooling(OrbitalApes.Celestial.PartSpec.Get(K.SolarWing));
            var p=Y*(tool.part.Height/2);
            tool.Tube(p,p+X*4.38f,.046f,.028f,Nickel);
            for(int i=0;i<4;i++)
            {
                V q=p+X*(.80f+1.02f*i);
                tool.Array(q+Z*.057f,X,Y,Z,1,1.2f,6,8);
                tool.Tube(q-X*.5f-Y*.61f,q-X*.5f+Y*.61f,.016f,.016f,Amber,6);
            }
            return tool.Finish("Луч  /  фотоэлементы");
        }

        void Reflector()
        {
            float r=part.Radius;
            var centre=Y*r;
            Tube(centre-X*r,centre-X*(r*.54f),.31f*r,.42f*r,Graphite,18);
            Tube(centre-X*(r*.6f),centre-X*(r*.22f),.23f*r,.26f*r,Copper,18);
            V q=centre-X*(r*.27f);
            for(int i=0;i<8;i++)
            {
                float a=i/8f,b=(i+1)/8f;
                V from=q+X*(.36f*a*a*r),to=q+X*(.36f*b*b*r);
                Tube(from,to,r*.93f*a,r*.93f*b,Enamel,40,false,true);
                Tube(from-X*.01f,to-X*.01f,r*.93f*a,r*.93f*b,Graphite,40,false);
            }
            for(int i=0;i<8;i++)
            {
                V n=Quaternion.AngleAxis(45*i,X)*Y;
                Tube(q-X*.03f,q+n*(r*.93f)+X*(r*.34f),.011f,.008f,Alloy,6);
                if(i%2==0)Tube(q+n*(r*.83f)+X*(r*.25f),centre+X*(r*.74f),.009f,.01f,Alloy,8);
            }
            Tube(centre+X*(r*.49f),centre+X*(r*.78f),r*.12f,r*.07f,Amber,16);
        }

        void Instrument()
        {
            float r=part.Radius,h=part.Height;
            V p=Y*(h*.5f);
            Foot(r,h);
            uint paint=part.Kind switch
            {
                K.Battery=>Lapis,K.Recorder=>Graphite,K.Radar=>Alloy,K.Gravimeter=>Copper,
                K.Whip=>Amber,K.Densimeter=>Cyan,_=>Pearl
            };
            bool mast=part.Kind is K.Whip or K.Thermometer or K.ImpactProbe or K.Anemometer;
            if(mast)p*=.51f;
            Box(p,X*(r*.93f),Y*(mast?h*.36f:h*.81f),Z*(r*1.23f),paint);
            if(mast)
            {
                Tube(p,p+Y*(.7f*h),r*.16f,r*.058f,Nickel,12);
                var top=Y*(.927f*h);
                if(part.Kind==K.Anemometer)
                {
                    for(int i=0;i<3;i++)
                    {
                        var n=Rad(120*i);
                        V tip=top+n*(r*.78f),t=Tangent(n)*.03f;
                        Tube(top,tip,.01f,.009f,Seal,8);
                        Tube(tip-t,tip+t,.014f,.04f,Amber,12);
                    }
                }
                else if(part.Kind==K.Thermometer)
                    for(int i=0;i<5;i++)Tube(top-Y*(i*.033f),top-Y*(i*.033f-.018f),.082f,.081f,Enamel,16);
                else Tube(top,top+Y*(.07f*h),r*.11f,r*.085f,part.Kind==K.Whip?Amber:Copper);
            }
            else if(part.Kind==K.Magnetometer)
            {
                var tip=p+X*(r*.69f);
                Tube(p,tip,.042f,.032f,Nickel);
                Tube(tip-Y*.148f,tip+Y*.148f,.046f,.046f,Graphite);
                for(int i=-2;i<=2;i++)
                    Tube(tip+Y*(.05f*i-.013f),tip+Y*(.05f*i+.013f),.055f,.055f,i==0?Cyan:Copper,16);
            }
            else if(part.Kind==K.Pyrometer)
            {
                Tube(p,p+X*.069f,.073f,.082f,Graphite);
                Tube(p+X*.069f,p+X*.093f,.082f,.063f,Copper);
                Tube(p+X*.093f,p+X*.099f,.053f,.053f,Glass);
                for(int i=0;i<5;i++)
                    Plate(X,.062f,p.y+.091f+i*.009f,.119f,.005f,.017f,Nickel);
            }
            else if(part.Kind is K.Battery or K.Recorder)
            {
                for(int i=-2;i<=2;i++)
                    Plate(X,r*.49f,p.y+i*h*.136f,r*.99f,h*.085f,.027f,i==2?Cyan:Nickel);
            }
            else
            {
                var head=p+X*(r*.4f);
                Tube(head,head+X*(r*.22f),r*.54f,r*.52f,Nickel,20);
                Tube(head+X*(r*.21f),head+X*(r*.26f),r*.44f,r*.44f,Seal,20);
                Tube(head+X*(r*.265f),head+X*(r*.36f),r*.33f,r*.29f,
                    part.Kind==K.Radiometer?Glass:part.Kind==K.Radar?Pearl:Amber,20);
                if(part.Kind is K.VacuumGauge or K.Densimeter)
                    for(int i=0;i<4;i++)Tube(p+Y*(h*.31f)+Z*(.056f*i-.084f),p+Y*(h*.47f)+Z*(.056f*i-.084f),
                        .019f,.017f,Alloy);
            }
            Plate(X,r*.48f,p.y-h*(mast?.1f:.3f),r*.71f,.021f,.02f,Blue);
        }
    }
}
