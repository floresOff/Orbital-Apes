using Unity.Mathematics;
using System.Runtime.CompilerServices;

namespace OrbitalApes.Planets
{
    public enum DetailMode { Canonical, Regional, Full }

    // A scalar with its spatial derivative in planet metres. The final normal
    // uses only the tangent component. No finite differences across chart seams.
    internal readonly struct Field
    {
        public readonly double H;
        public readonly double3 D;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Field(double value, double3 gradient) { H=value; D=gradient; }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator Field(double value) => new(value,default);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field operator +(Field a,Field b) => new(a.H+b.H,a.D+b.D);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field operator -(Field a,Field b) => new(a.H-b.H,a.D-b.D);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field operator *(Field a,Field b) => new(a.H*b.H,a.D*b.H+b.D*a.H);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field operator *(Field a,double b) => new(a.H*b,a.D*b);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field operator +(Field a,double b) => new(a.H+b,a.D);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field operator -(Field a,double b) => new(a.H-b,a.D);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field operator +(double a,Field b) => new(a+b.H,b.D);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field operator -(double a,Field b) => new(a-b.H,-b.D);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field Ease(Field a)
        {
            double t=math.saturate(a.H);
            return new Field(t*t*(3-2*t),a.D*(6*t*(1-t)));
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Field Fold(Field a)
        {
            double d=math.sqrt(.0064+a.H*a.H);
            return new Field(.45-d,a.D*(-a.H/d));
        }
    }

    public enum Landform : byte
    {
        Water, Plain, Hills, Fluvial, Alpine, Old, Plateau, Canyon,
        Badlands, Glacial, Volcanic, Coast, Tundra
    }

    internal static partial class TerrainDetail
    {
        // Cubic value noise on an unbounded 3D lattice. Integer overflow is
        // intentional. Every band uses a different salt, no permutation tile.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static double Hash(uint h)
        {
            unchecked
            {
                h=(h^(h>>16))*0x7feb352d;
                h=(h^(h>>15))*0x846ca68b;
                return (int)(h^(h>>16))*(1.0/2147483648);
            }
        }

        static Field Noise(double3 p,double scale,uint band,bool original=false)
        {
            const uint X=0x9e3779b1,Y=0x85ebca77,Z=0xc2b2ae3d;
            // Salt-dependent, aperiodic shear. Its transpose maps the gradient back.
            double k=.27+.06*(band%5);
            double px=p.x/scale,py=p.y/scale,pz=p.z/scale;
            double gx=px+(original ? .39 : k)*py,gy=py+(original ? .39 : k)*pz,gz=pz+(original ? .39 : k)*px;
            if (original)
            {
                gx+=.22*math.sin(1.41*py+band);
                gy+=.22*math.sin(1.41*pz+band);
                gz+=.22*math.sin(1.41*px+band);
            }
            int cx=(int)math.floor(gx),cy=(int)math.floor(gy),cz=(int)math.floor(gz);
            double x=gx-cx,y=gy-cy,z=gz-cz;
            double tx=x*x*(3-2*x),ty=y*y*(3-2*y),tz=z*z*(3-2*z);
            unchecked
            {
                uint h=PlanetAtlas.DetailSeed+band*0x27d4eb2d+(uint)cx*X+
                    (uint)cy*Y+(uint)cz*Z;
                double a=Hash(h),b=Hash(h+X),c=Hash(h+Y),d=Hash(h+Y+X);
                double e=Hash(h+Z),g=Hash(h+Z+X),i=Hash(h+Z+Y),j=Hash(h+Z+Y+X);
                double ab=math.lerp(a,b,tx),cd=math.lerp(c,d,tx);
                double eg=math.lerp(e,g,tx),ij=math.lerp(i,j,tx);
                double front=math.lerp(ab,cd,ty),back=math.lerp(eg,ij,ty);
                double dx=math.lerp(math.lerp(b-a,d-c,ty),math.lerp(g-e,j-i,ty),tz)*(6*x*(1-x)/scale);
                double dy=math.lerp(cd-ab,ij-eg,tz)*(6*y*(1-y)/scale);
                double dz=(back-front)*(6*z*(1-z)/scale);
                var slope=original
                    ? new double3(dx+dz*(.39+.22*1.41*math.cos(1.41*px+band)),
                        dy+dx*(.39+.22*1.41*math.cos(1.41*py+band)),
                        dz+dy*(.39+.22*1.41*math.cos(1.41*pz+band)))
                    : new double3(dx+k*dz,dy+k*dx,dz+k*dy);
                return new Field(math.lerp(front,back,tz),slope);
            }
        }

        public const double Limit=480;
        static readonly double3 NorthBelt=math.normalize(new double3(.55,.21,.92));
        static readonly double3 Elun=math.normalize(new double3(-.25,1,.14));

        static Field Belt(double3 p,double scale,uint band,double3 axis)
        {
            var v=Noise(p-.74*math.dot(p,axis)*axis,scale,band);
            return new Field(v.H,v.D-.74*math.dot(v.D,axis)*axis);
        }

        // A small catalogue of proposed positive/negative relief, not atlas sites.
        // Coordinates in a tangent frame, clockwise from north. Zero derivative at rim.
        enum Shape { Table, Trough, Spur, Caldera }
        readonly struct Feature
        {
            public readonly string Id;
            readonly Shape shape;
            readonly double3 centre, across, along;
            readonly double amplitude, radius2;
            public Feature(string id,Shape kind,double lon,double lat,double width,double length,
                double bearing,double metres)
            {
                Id=id;
                shape=kind;
                var n=PlanetAtlas.Direction(lon,lat);
                centre=n*PlanetAtlas.ReferenceRadius;
                var east=math.normalize(new double3(-n.z,0,n.x));
                var north=math.cross(east,n);
                double t=math.radians(bearing);
                across=(east*math.cos(t)-north*math.sin(t))/width;
                along=(north*math.cos(t)+east*math.sin(t))/length;
                amplitude=metres;
                radius2=2.1*math.max(length*length,width*width);
            }

            public Field Sample(double3 p)
            {
                var d=p-centre;
                if (math.lengthsq(d)>radius2) return 0;
                Field x=new(math.dot(d,across),across), y=new(math.dot(d,along),along);
                if (shape==Shape.Spur) x+=y*y*.45;
                Field r=x*x+y*y;
                if (shape==Shape.Table) return Field.Ease((1-r)*2.8)*amplitude;
                if (shape==Shape.Caldera)
                    return (Field.Ease(1-r)*Field.Ease(1-r)-Field.Ease(1-r*16)*.72)*amplitude;
                return Field.Ease(1-y*y)*Field.Ease(1-x*x*(shape==Shape.Trough?1:2))*amplitude;
            }
        }

        static readonly Feature Wall=new("Anar-W",Shape.Spur,112.57,-23,3750,20000,22,300);
        static readonly Feature Fork=new("Anar-NW",Shape.Spur,112.42,-22.73,2600,12800,-53,-205);
        static readonly Feature East=new("Anar-E",Shape.Spur,113.43,-23.11,4800,16800,14,230);
        static readonly Feature Mesa=new("Urai",Shape.Table,76.21,-11.72,2600,4700,39,158);
        static readonly Feature Ice=new("Veloria",Shape.Trough,71,62,6700,24000,75,-211);
        static readonly Feature Vent=new("Arc-15",Shape.Caldera,-15,-5,11900,11900,0,410);

        static Field Profile(Landform kind,double3 p,double control,out double rough)
        {
            rough=0;
            switch(kind)
            {
                case Landform.Plain:
                    rough=.08*control;
                    return Noise(p,32400,11)*15+Noise(p,5400,12)*4;
                case Landform.Hills:
                    rough=.28*control;
                    return Noise(p,15800,21)*57+Noise(p,2160,22)*39;
                case Landform.Fluvial:
                    rough=.22*control;
                    var bench=Noise(p,6100,31);
                    return bench*19+Field.Ease((bench+.21)*6)*14-13;
                case Landform.Alpine:
                    rough=control;
                    var axis=math.normalize(math.lerp(Elun,NorthBelt,math.smoothstep(-350000,350000,p.x)));
                    var ridge=Belt(p,5130,41,axis);
                    return Belt(p,17100,42,axis)*152+Field.Fold(ridge)*(155+217*rough)
                        +Field.Fold(Belt(p,941,43,axis))*rough*89;
                case Landform.Old:
                    rough=.45*control;
                    return Noise(p,12000,51)*159+Noise(p,3420,52)*85;
                case Landform.Plateau:
                    rough=.27*control;
                    return Noise(p,27100,61)*38+Field.Ease((Noise(p,7650,62)-.45)*7)*107+Mesa.Sample(p);
                case Landform.Canyon:
                    rough=.92*control;
                    var walls=Wall.Sample(p)+East.Sample(p);
                    var strata=Noise(p,840,72);
                    return Noise(p,5900,71)*41+(walls*(.94+.23*strata)+Fork.Sample(p))*(.44+.56*rough);
                case Landform.Badlands:
                    rough=.83*control;
                    var cap=Noise(p,1280,81);
                    return Noise(p,10900,82)*57+Field.Ease((cap-.34)*5)*(43+rough*115);
                case Landform.Glacial:
                    rough=.18*control;
                    var lobe=Belt(p,6800,91,NorthBelt);
                    return lobe*lobe*125+Noise(p,42100,92)*47+Ice.Sample(p);
                case Landform.Volcanic:
                    rough=.76*control;
                    return Vent.Sample(p)+Noise(p,5700,101)*81+Noise(p,1530,102)*36;
                case Landform.Coast:
                    var headland=Noise(p,18200,111);
                    rough=.32*control;
                    return headland*34+Field.Ease((headland-.26)*7)*105*control;
                case Landform.Tundra:
                    rough=.43*control;
                    return Noise(p,14600,121)*49+Field.Ease((Noise(p,970,122)-.21)*3)*41;
                default: return 0;
            }
        }

        static Field Local(Landform kind,double3 p,double r)
        {
            if (r==0) return 0;
            uint salt=140+(uint)kind*5;
            Field hill=Noise(p,350+((uint)kind%4)*120,salt);
            Field result=hill*(46*r);
            if (kind==Landform.Plateau)
                result+=Field.Ease((Noise(p,245,209)-.16)*3)*(35*r);
            if (kind==Landform.Glacial)
                result+=Belt(p,280,210,NorthBelt)*(52*r);
            if (kind==Landform.Alpine)
                result+=Field.Fold(Belt(p,460,211,NorthBelt))*(65*r);
            if (r>.15) result+=Noise(p,112,salt+1)*((r-.15)*14);
            if (r>.38)
            {
                Field rock=Noise(p,36,salt+2);
                // A narrow threshold on 36 m rocks aliases into isolated dark facets.
                // Keep the smooth component here, build outcrops on wider bands.
                result+=rock*((r-.38)*3.2);
            }
            if (r>.55) result+=Noise(p,6.7,salt+3)*((r-.55)*.76);
            return result;
        }

        // Monotone smooth limiter. Its derivative never exceeds one.
        static Field Headroom(Field h)
        {
            double q=1/math.sqrt(h.H*h.H+Limit*Limit);
            return new Field(h.H*q,h.D*(Limit*Limit*q*q*q));
        }

        public static Field Evaluate(double3 p,Field height,Field mask,Field u,Field v,
            int a,int b,int c,int d,DetailMode mode,double control,bool reference,TerrainStyle style,out Field local,out double rough)
        {
            bool full=mode==DetailMode.Full;
            Field regional=0, fine=0;
            double rugged=0;
            void Add(int code,Field weight)
            {
                if (weight.H==0) return;
                var kind=(Landform)code;
                if (style==TerrainStyle.R1Smooth)
                {
                    regional+=Profile(kind,p,control,out double r)*weight;
                    if (full) fine+=Local(kind,p,r)*weight;
                    rugged+=r*weight.H;
                }
                else
                {
                    Character(kind,p,style,control,full,out Field hills,out Field grain,out double relief);
                    regional+=hills*weight;
                    fine+=grain*weight;
                    rugged+=relief*weight.H;
                }
            }

            if (!reference && a==b && b==c && c==d) Add(a,1);
            else
            {
                Add(a,(1-u)*(1-v));
                Add(b,u*(1-v));
                Add(c,(1-u)*v);
                Add(d,u*v);
            }
            rough=rugged*mask.H;
            if (style!=TerrainStyle.R1Smooth)
            {
                Field mid=Constrain(regional,height);
                Field result=full ? Constrain(regional+fine,height) : mid;
                local=mask*(result-mid);
                return mask*result;
            }
            Field strength=mask*Headroom(height)*Headroom(PlanetAtlas.MaxHeight-height)*Limit;
            Field broad=Headroom(regional);
            Field total=full ? Headroom(regional+fine) : broad;
            local=strength*(total-broad);
            return strength*total;
        }

        // Reference selector. Original bfa80e5 uses region weights, not province codes.
        // Anisotropic stretch to avoid aligning the folds with cube axes.
        static readonly double3 Axis=math.normalize(new double3(.67,-.23,.51));
        static Field Belt(double3 p,double scale,uint band)
        {
            double3 q=p-.66*math.dot(p,Axis)*Axis;
            var v=Noise(q,scale,band,true);
            return new Field(v.H,v.D-.66*math.dot(v.D,Axis)*Axis);
        }

        public static Field Original(double3 p,Field height,Field mask,Field ice,Field alpine,
            Field dry,Field volcanic,DetailMode mode,out Field local)
        {
            local=0;
            if (mask.H<=0 || height.H<=0) return 0;
            Field mountain=Field.Ease((height-350)*.00065);
            Field fold=Belt(p,28700,1), ridge=Belt(p,3870,2);
            Field channel=Noise(p,1730,3,true);
            Field crest=Field.Fold(ridge), incision=Field.Ease((Field.Fold(channel)-.22)*6);
            Field green=1-ice-alpine-dry-volcanic;
            // Wet foothills, glaciated troughs, long crests, mesas and incised lava.
            Field regional=green*(fold*110+ridge*63+mountain*crest*184-incision*32)
                +ice*(fold*76+crest*81-incision*46)
                +alpine*(fold*128+crest*286-incision*65)
                +dry*(fold*70+Field.Ease((ridge+.16)*3)*112-incision*207)
                +volcanic*(fold*76+crest*190+channel*93);
            Field strength=mask*(.32+mountain*.68);
            // Both factors smoothly limit displacement near the water datum and cap.
            strength=strength*Headroom(height)*Headroom(PlanetAtlas.MaxHeight-height);
            Field delta=strength*regional;
            if (mode==DetailMode.Full)
            {
                Field hill=Noise(p,539,4,true), gully=Belt(p,142,5);
                Field rock=Noise(p,37,6,true), micro=Noise(p,6.7,7,true);
                Field rough=green*(.46+mountain*.54)+ice*.48+alpine+dry+volcanic;
                Field fine=hill*41+gully*11+rock*2.35+micro*.31
                    +(dry+volcanic+alpine)*(Field.Fold(gully)*17+Field.Fold(rock)*3.1)
                    +ice*Field.Fold(hill)*23;
                Field contribution=strength*rough*fine;
                local=contribution;
                delta+=contribution;
            }
            return delta;
        }

        // Projected error ranking. The independent worst case is twice Limit.
        public static double Estimate(double spacing,DetailMode mode)
        {
            double Band(double metres,double scale) => metres*math.min(1,(spacing/scale)*(spacing/scale));
            double regional=Band(86,12500)+Band(100,1850)+Band(38,420);
            return mode==DetailMode.Full ? regional+Band(30,330)+Band(9,85)+Band(2,22)+Band(.3,4) : regional;
        }
    }
}
