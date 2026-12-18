using Unity.Mathematics;
using static Unity.Mathematics.math;

namespace OrbitalApes.Planets
{
    // Tangent-plane metres, positive west and south. No mutation of the global atlas.
    public static class VenetsRelief
    {
        public const double Lon=-95.924657536, Lat=3.800806, Limit=3800, Datum=27;
        public static readonly double3 Up=PlanetAtlas.Direction(Lon,Lat);
        static readonly double3 West=normalize(cross(new double3(0,1,0),Up));
        public static readonly double3x3 Basis=new(West,Up,cross(West,Up));
        public static double2 Project(double3 n)=>new double2(dot(n,West),dot(n,Basis.c2))*PlanetAtlas.ReferenceRadius;
        public static double Fade(double d)=>1-smoothstep(2750,Limit,d);
        static double Sq(double x)=>x*x;
        static double Bell(double x,double z)=>Sq(saturate(1-x*x-z*z));
        static double Bench(double h,double x,double z,double w,double d,double y)
        {
            // Outside the 39 m verge the weight is exactly one. Keep the
            // original lerp at its endpoint, including its rounding in double.
            double dx=abs(x)-w,dz=abs(z)-d;
            if(dx>=39 || dz>=39)return lerp(y,h,1);
            if(dx<=0 && dz<=0)return y;
            double q=length(max(double2(dx,dz),0));
            return lerp(y,h,smoothstep(0,39,q));
        }
        // Bed is signed for the shore material. The engine intersects liquid at zero.
        public static double Bed(double x,double z)
        {
            double ripple=sin(x*.024+sin(z*.034))*cos(z*.018)+.39*sin(z*.081+x*.064)*cos(x*.051);
            double c=218+70*sin(x*.016)+46*sin(x*.006+1.9)+16*ripple;
            double h=clamp((c-z)*.128,-55,28)+4*ripple+5*sin(x*.011-z*.006);
            double bay=Bell((x-316)/228,(z-335)/232);
            h=max(h,-20+46*bay+4*ripple);
            if(x< -250 || z>400)
            {
                double rim=Bell((x+974-.123*z)/830,(z-985)/1260)*smoothstep(295,560,-x);
                double isles=max(Bell((x+89)/155,(z-652)/102),Bell((x-227)/228,(z-1081)/148));
                isles=max(isles,max(Bell((x-645)/252,(z-1740)/229),Bell((x+296)/120,(z-505)/94)));
                double ridge=0;
                if(rim>0 || isles>0)ridge=sin(x*.016+z*.007)+.53*cos(z*.023-x*.012)+.23*ripple;
                if(rim>0)
                {
                    double folds=1-.31*abs(ridge)+.09*ripple;
                    h+=rim*(232*folds+29*sin(x*.033-z*.013));
                }
                h=max(h,-36+isles*(71+13*ridge)+ripple*6);
            }
            if(abs(x)<400 && z<214 && z> -425)
            {
                double city=smoothstep(0,1,saturate(min((400-abs(x))/105,(214-z)/88)));
                h=lerp(h,25+.006*z-.009*x+.85*sin(.022*x+.019*z),city*(1-smoothstep(310,425,-z)));
            }
            if(abs(x)<540 && z<560 && z> -400)
            {
                h=Bench(h,x,z,57,38,27);
                h=Bench(h,x+132,z-14,42,34,32);
                h=Bench(h,x-112,z+93,42,33,23);
                h=Bench(h,x+57,z+126,47,38,24);
                h=Bench(h,x-174,z-67,26,21,24);
                h=Bench(h,x-316,z-344,63,59,19);
                h=Bench(h,x+283,z-121,57,57,34);
                // Coastal runway and its graded verge.
                double crossRunway=z+210+.63*x;
                h=lerp(24,h,smoothstep(14,47,abs(crossRunway)))*
                    (1-smoothstep(190,253,abs(x)))+h*smoothstep(190,253,abs(x));
            }
            return VenetsPlan.GradeAt(x,z,h);
        }
        public static double Local(double x,double z)=>Local(x,z,out _);
        // Return the unrounded signed bed alongside the curved local height.
        // Consumers of both values can reuse the same terrain evaluation.
        public static double Local(double x,double z,out double bed)
        {
            bed=Bed(x,z);
            return max(0,bed)-Datum-(x*x+z*z)/(2*PlanetAtlas.ReferenceRadius);
        }

        public static void Apply(double3 n,ref double height,ref double3 slope)
        {
            if(distancesq(n,Up)>Sq((Limit+1)/PlanetAtlas.ReferenceRadius)) return;
            var p=Project(n);
            double x=p.x,z=p.y,d=length(p),w=Fade(d);
            if(w<=0) return;
            const double e=.25;
            double b=max(0,Bed(x,z));
            double dx=(max(0,Bed(x+e,z))-max(0,Bed(x-e,z)))/(2*e);
            double dz=(max(0,Bed(x,z+e))-max(0,Bed(x,z-e)))/(2*e);
            var grad=(West*dx+Basis.c2*dz)*w;
            if(d>2750) grad+=(West*x+Basis.c2*z)*((b-height)*(Fade(d+e)-Fade(d-e))/(2*e*d));
            slope=slope*(1-w)+PlanetAtlas.ReferenceRadius*(grad-n*dot(n,grad));
            height=lerp(height,b,w);
        }
    }
}
