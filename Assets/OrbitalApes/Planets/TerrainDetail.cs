using Unity.Mathematics;

namespace OrbitalApes.Planets
{
    public enum DetailMode { Canonical, Regional, Full }

    // A scalar with its spatial derivative in planet metres. The final normal
    // uses only the tangent component. No finite differences across chart seams.
    internal readonly struct Field
    {
        public readonly double H;
        public readonly double3 D;
        public Field(double value, double3 gradient) { H=value; D=gradient; }
        public static implicit operator Field(double value) => new(value,default);
        public static Field operator +(Field a,Field b) => new(a.H+b.H,a.D+b.D);
        public static Field operator -(Field a,Field b) => new(a.H-b.H,a.D-b.D);
        public static Field operator *(Field a,Field b) => new(a.H*b.H,a.D*b.H+b.D*a.H);
        public static Field operator *(Field a,double b) => new(a.H*b,a.D*b);
        public static Field Ease(Field a)
        {
            double t=math.saturate(a.H);
            return new Field(t*t*(3-2*t),a.D*(6*t*(1-t)));
        }
        public static Field Fold(Field a)
        {
            double d=math.sqrt(.0064+a.H*a.H);
            return new Field(.45-d,a.D*(-a.H/d));
        }
    }

    internal static class TerrainDetail
    {
        // Cubic value noise on an unbounded 3D lattice. Integer overflow is
        // intentional. Every band uses a different salt, no permutation tile.
        static double Hash(uint h)
        {
            unchecked
            {
                h=(h^(h>>16))*0x7feb352d;
                h=(h^(h>>15))*0x846ca68b;
                return (int)(h^(h>>16))*(1.0/2147483648);
            }
        }

        static Field Noise(double3 p,double scale,uint band)
        {
            const uint X=0x9e3779b1,Y=0x85ebca77,Z=0xc2b2ae3d;
            // Shear and bend grid axes smoothly. Carry the transpose Jacobian
            // below so the same deformation reaches the lighting normal.
            double3 source=p/scale;
            double3 phase=source.yzx*1.41+band;
            double3 grid=source+.39*source.yzx+.22*math.sin(phase);
            var cell=math.floor(grid);
            double3 f=grid-cell, t=f*f*(3-2*f);
            unchecked
            {
                uint h=PlanetAtlas.DetailSeed+band*0x27d4eb2d+(uint)(int)cell.x*X+
                    (uint)(int)cell.y*Y+(uint)(int)cell.z*Z;
                double a=Hash(h),b=Hash(h+X),c=Hash(h+Y),d=Hash(h+Y+X);
                double e=Hash(h+Z),g=Hash(h+Z+X),i=Hash(h+Z+Y),j=Hash(h+Z+Y+X);
                double ab=math.lerp(a,b,t.x),cd=math.lerp(c,d,t.x);
                double eg=math.lerp(e,g,t.x),ij=math.lerp(i,j,t.x);
                double front=math.lerp(ab,cd,t.y),back=math.lerp(eg,ij,t.y);
                var derivative=new double3(
                    math.lerp(math.lerp(b-a,d-c,t.y),math.lerp(g-e,j-i,t.y),t.z),
                    math.lerp(cd-ab,ij-eg,t.z),back-front);
                double3 slope=derivative*(6*f*(1-f)/scale);
                slope+=(slope*(.39+.22*1.41*math.cos(phase))).zxy;
                return new Field(math.lerp(front,back,t.z),slope);
            }
        }

        // Anisotropic stretch to avoid aligning the folds with cube axes.
        static readonly double3 Axis=math.normalize(new double3(.67,-.23,.51));
        static Field Belt(double3 p,double scale,uint band)
        {
            double3 q=p-.66*math.dot(p,Axis)*Axis;
            var v=Noise(q,scale,band);
            return new Field(v.H,v.D-.66*math.dot(v.D,Axis)*Axis);
        }

        // h / sqrt(h² + Limit²) guarantees |delta| <= h even on low plains.
        static Field Headroom(Field h)
        {
            double q=1/math.sqrt(h.H*h.H+Limit*Limit);
            return new Field(h.H*q,h.D*(Limit*Limit*q*q*q));
        }

        // All expressions stay inside +/- 480 m, including the fine bands.
        public const double Limit=480;
        public static Field Evaluate(double3 p,Field height,Field mask,Field ice,Field alpine,
            Field dry,Field volcanic,DetailMode mode,out Field local)
        {
            local=0;
            if (mask.H<=0 || height.H<=0) return 0;
            Field mountain=Field.Ease((height-350)*.00065);
            Field fold=Belt(p,28700,1), ridge=Belt(p,3870,2);
            Field channel=Noise(p,1730,3);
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
                Field hill=Noise(p,539,4), gully=Belt(p,142,5);
                Field rock=Noise(p,37,6), micro=Noise(p,6.7,7);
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
