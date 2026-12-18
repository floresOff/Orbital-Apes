using System;
using Unity.Mathematics;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Celestial
{
    // A conservative moving-segment test for the short, accepted physics step.
    // Endpoints are metres relative to the primary. Do not query float PhysX
    // thousands of kilometres from the floating origin.
    public readonly struct ModuleSpan
    {
        public readonly double3 A,B;
        public readonly double Radius;

        // A thin sleeve around the upper motor cannot be treated as a solid
        // capsule in ship/ship sweeps. Ground contact uses the actual end rings.
        internal readonly double3 Foot,Rim;
        internal readonly double FootRadius,RimRadius;
        public ModuleSpan(double3 a,double3 b,double radius)
        {A=a;B=b;Radius=radius;Foot=a;Rim=b;FootRadius=RimRadius=0;}
        public double Extent=>Radius+math.sqrt(math.max(math.lengthsq(A),math.lengthsq(B)));
        internal double SupportExtent=>math.max(Extent,math.max(math.length(Foot)+FootRadius,math.length(Rim)+RimRadius));

        internal static double3 VehicleAxes(V v)=>new(v.x,-v.z,v.y);
        internal ModuleSpan(VehiclePart p,V origin,System.Collections.Generic.IEnumerable<VehiclePart> assembly)
        {
            var spec=p.Spec;
            var middle=VehicleAxes(p.position-origin);
            var axis=math.normalizesafe(VehicleAxes(p.Axis),new double3(0,0,1));
            // Rounded ends stay inside the stack. Thin rings do not extend
            // axially into the next stage before separation.
            Radius=math.min(spec.Height*.5,spec.Radius);
            var half=axis*math.max(0,spec.Height*.5-Radius);
            A=middle-half;
            B=middle+half;
            var motor=p.ShroudedMotor(assembly);
            Foot=VehicleAxes(p.Bottom-origin);
            Rim=VehicleAxes(p.Top-origin)+axis*(motor==null?0:.935*motor.Spec.Height);
            FootRadius=spec.Radius+(p.kind==ModuleKind.Decoupler?.03:0);
            RimRadius=motor==null?FootRadius:motor.Spec.Radius+.065;
        }
        // Follow the meridians of each hollow panel. A solid capsule through
        // the fairing would hit its own payload the instant the latches open.
        internal static void AddHull(System.Collections.Generic.List<ModuleSpan> hull,VehiclePart p,
            V origin,System.Collections.Generic.IEnumerable<VehiclePart> assembly)
        {
            if(p.Leaf==null){hull.Add(new ModuleSpan(p,origin,assembly));return;}
            var skin=p.Leaf.Skin;
            int ribs=skin.Count==2?6:4;
            for(int j=0;j<=ribs;j++)
            {
                double theta=math.PI/skin.Count*(2.0*j/ribs-1);
                var outboard=new V((float)math.cos(theta),0,(float)-math.sin(theta));
                double3 previous=default;
                for(int k=skin.FirstRib;k<skin.Points.Count;k++)
                {
                    var q=skin.Rib(k);
                    var n=q.x*outboard+q.y*V.up-p.Leaf.Centre;
                    var point=VehicleAxes(p.position-origin+p.rotation*n);
                    if(k>skin.FirstRib)hull.Add(new ModuleSpan(previous,point,.024));
                    previous=point;
                }
            }
        }

        internal ModuleSpan World(in AirNode pose,double centre=0)
        {
            var basePoint=pose.Position-pose.Axes.c2*centre;
            return new ModuleSpan(basePoint+math.mul(pose.Axes,A),basePoint+math.mul(pose.Axes,B),Radius);
        }

        // Closest points on two finite segments, including point-point,
        // parallel and anti-parallel cases.
        static double Gap(double3 a,double3 b,double3 c,double3 d,out double3 x,out double3 y)
        {
            var u=b-a;
            var v=d-c;
            var w=a-c;
            double uu=math.dot(u,u),vv=math.dot(v,v),uv=math.dot(u,v);
            double uw=math.dot(u,w),vw=math.dot(v,w);
            double s=0,t=0;
            if(vv<1e-18)s=uu<1e-18?0:math.saturate(-uw/uu);
            else
            {
                double determinant=uu*vv-uv*uv;
                if(determinant>1e-14*uu*vv)s=math.saturate((uv*vw-uw*vv)/determinant);
                t=(uv*s+vw)/vv;
                if(t<0){t=0;if(uu>1e-18)s=math.saturate(-uw/uu);}
                if(t>1){t=1;if(uu>1e-18)s=math.saturate((uv-uw)/uu);}
            }
            x=a+s*u;
            y=c+t*v;
            return math.distance(x,y);
        }

        public double Clearance(in ModuleSpan other)=>Gap(A,B,other.A,other.B,out _,out _)-Radius-other.Radius;

        public bool Sweep(in ModuleSpan end,in ModuleSpan other,in ModuleSpan otherEnd,
            out double t,out double3 normal,out double3 point)
        {
            // Remove the shared translation so the bound remains tight at orbital speed.
            var travel=otherEnd.A-other.A;
            var da=end.A-A-travel;
            var db=end.B-B-travel;
            var dd=otherEnd.B-other.B-travel;
            double bound=math.max(math.length(da),math.length(db))+math.length(dd);
            double radius=Radius+other.Radius;
            t=0;normal=point=default;
            for(int i=0;i<36 && t<=1;i++)
            {
                double gap=Gap(A+t*da,B+t*db,other.A,other.B+t*dd,out var x,out var y)-radius;
                if(gap<=1e-6)
                {
                    normal=math.normalizesafe(x-y,math.normalizesafe(dd-da-db,new double3(0,0,1)));
                    point=y+normal*other.Radius+travel*t;
                    return true;
                }
                if(gap>bound*(1-t) || bound<1e-12)return false;
                t+=gap/bound;
            }
            return false;
        }
    }

    // Impact energy is in joules. The fuelling / breakup thresholds below are
    // tunable gameplay limits for lightweight aluminium hardware, not blast yields.
    public enum ContactTarget { None, Rock, Sea, Vehicle, Thermal }
    public readonly struct SectionContact
    {
        public readonly ContactTarget Target;
        public readonly SimulationInstant Time;
        public readonly double3 Position,Normal;
        public readonly double Speed,Energy,Fuel;
        public readonly bool Ruptured,Ignited;
        public SectionContact(ContactTarget target,SimulationInstant time,double3 point,double3 normal,
            double speed,double reducedMass,double fuel)
        {
            Target=target;Time=time;Position=point;Normal=normal;
            Speed=speed;Fuel=fuel;
            Energy=.5*speed*speed*reducedMass;
            Ruptured=target==ContactTarget.Thermal || speed>=(target==ContactTarget.Sea?19:11);
            Ignited=Ruptured && fuel>.25 && target!=ContactTarget.Sea;
        }
    }
}
