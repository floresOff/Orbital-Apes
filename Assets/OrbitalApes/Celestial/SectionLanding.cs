using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public interface ISectionFloor
    {
        double SupportHeight(double3 direction,double surface);
    }

    public sealed partial class LooseSection
    {
        public SectionContact Breakup {get;internal set;}
        internal double3x3 AtRest=>RestAxes;
        internal double3 RestPoint=>Rest;

        // Evaluate the physical terrain field without moving the active
        // vehicle's small, cooked PhysX island to a distant booster.
        internal static double GapAt(IContactSurface ground,double radius,double3 p,out bool water)
        {
            double length=math.length(p);
            var n=p/length;
            water=ground is ISeaLevel sea && sea.Ocean(n);
            double surface=water?0:ground.SurfaceHeight(n);
            if(!water && ground is ISectionFloor floor)surface=floor.SupportHeight(n,surface);
            return length-radius-surface;
        }

        static double Clearance(IContactSurface ground,double radius,double3 p,double3x3 axes,
            System.Collections.Generic.IReadOnlyList<ModuleSpan> beams,out double3 contact,out bool water)
        {
            double gap=double.PositiveInfinity;
            bool ocean=false;
            double3 foot=default;
            void Point(double3 local,double r)
            {
                double3 hub=p+math.mul(axes,local);
                double height=GapAt(ground,radius,hub,out bool wet)-r;
                if(height>=gap)return;
                gap=height;
                foot=hub-math.normalize(hub)*r;
                ocean=wet;
            }
            // Test the lowest rim in the tangent plane as well as the
            // swept core. This covers thin, wide adapters and open D1 trusses
            // without treating the socket surrounding the nozzle as solid.
            var down=math.mul(math.transpose(axes),-math.normalize(p));
            for(int i=0;i<beams.Count;i++)
            {
                var beam=beams[i];
                Point(beam.A,beam.Radius);
                if(math.distancesq(beam.A,beam.B)>1e-10)Point(beam.B,beam.Radius);
                if(math.distancesq(beam.A,beam.B)>4)Point((beam.A+beam.B)*.5,beam.Radius);
                var axis=math.normalizesafe(beam.Rim-beam.Foot);
                var edge=math.normalizesafe(down-axis*math.dot(axis,down));
                Point(beam.Foot+edge*beam.FootRadius,0);
                Point(beam.Rim+edge*beam.RimRadius,0);
            }
            contact=foot;water=ocean;
            return gap;
        }

        internal static bool Touch(BodyDefinition primary,IContactSurface ground,
            SimulationInstant from,SimulationInstant to,in AirNode start,in AirNode finish,
            System.Collections.Generic.IReadOnlyList<ModuleSpan> beams,double extent,double centre,
            out SectionContact strike,double kg,double fuel,out double3 shift)
        {
            strike=default;
            shift=default;
            // Higher than the tallest relief and out of reach throughout this segment.
            double baseAltitude=math.length(start.Position)-primary.Radius;
            double travel=math.distance(start.Position,finish.Position);
            if(baseAltitude>30000+extent+travel)return false;
            var at=BodyRotation.At(primary,from);
            var end=BodyRotation.At(primary,to);
            var a=math.mul(math.transpose(at.Axes),start.Position);
            var b=math.mul(math.transpose(end.Axes),finish.Position);
            double clearance=GapAt(ground,primary.Radius,a,out _);
            double distance=math.distance(a,b);
            if(clearance>extent*2+30+distance*4)return false;
            var first=math.mul(math.transpose(at.Axes),start.Axes);
            var last=math.mul(math.transpose(end.Axes),finish.Axes);
            // Bound spatial spacing when we are actually inside the relief band.
            int steps=math.clamp((int)math.ceil(distance/1.5),1,256);
            double previous=0;
            double Height(double f,out double3 point,out bool wet)
            {
                var z=math.normalizesafe(math.lerp(first.c2,last.c2,f),last.c2);
                var y=math.normalizesafe(math.cross(z,math.lerp(first.c0,last.c0,f)),last.c1);
                var axes=new double3x3(math.cross(y,z),y,z);
                return Clearance(ground,primary.Radius,math.lerp(a,b,f)-z*centre,axes,beams,out point,out wet);
            }
            for(int i=0;i<=steps;i++)
            {
                double f=(double)i/steps;
                if(Height(f,out _,out _)>0){previous=f;continue;}
                for(int j=0;j<16 && f-previous>1e-7;j++)
                {
                    double m=.5*(f+previous);
                    if(Height(m,out _,out _)>0)previous=m;else f=m;
                }
                double gap=Height(f,out var point,out bool wet);
                var when=SimulationInstant.FromSeconds(from.Total+(to.Total-from.Total)*(decimal)f);
                var surface=BodyRotation.At(primary,when);
                var up=math.normalize(point);
                var n=wet?up:ground.SurfaceNormal(up);
                var normal=math.mul(surface.Axes,n);
                var touch=math.mul(surface.Axes,point-gap*up);
                var origin=math.lerp(start.Position,finish.Position,f);
                var approach=math.lerp(start.Velocity,finish.Velocity,f)+
                    math.cross(math.lerp(start.Spin,finish.Spin,f),touch-origin)-math.cross(surface.Spin,touch);
                double speed=math.max(0,-math.dot(approach,normal));
                if(f==0 && math.dot(approach,normal)>.001 && gap>-.02)continue;
                var kind=wet?ContactTarget.Sea:ContactTarget.Rock;
                strike=new SectionContact(kind,when,touch,normal,speed,kg,fuel);
                shift=origin+math.mul(surface.Axes,up)*(.002-gap);
                return true;
            }
            return false;
        }

        internal void Fly(BodyDefinition primary,IContactSurface ground,SimulationInstant end)
        {
            if(end.Total<=Instant.Total)return;
            double outer=primary.Radius+math.max(30000,AtmosphereProfile.For(primary.Id).Top);
            // Normal active calls cover a single .02 s accepted knot. On rails
            // jump vacuum arcs and leave bounded atmospheric work for the next call.
            int budget=4096;
            while(end.Total>Instant.Total && budget-->0)
            {
                if(Phase!=SectionState.Free){RestAt(primary,end);return;}
                if(Coast(primary,outer,end))continue;
                double left=(double)(end.Total-Instant.Total);
                double altitude=math.length(State.Position)-primary.Radius;
                double maxStep=altitude>50000?2:altitude>18000?.4:altitude>3000?.18:.08;
                double dt=math.min(left,maxStep);
                var until=dt>=left?end:SimulationInstant.FromSeconds(Instant.Total+(decimal)dt);
                CoastArc=null;
                var next=Fall(primary,SimulationInstant.FromSeconds(Instant.Total+(decimal)dt/2),dt);
                if(Touch(primary,ground,Instant,until,State,next,Hull,Extent,0,out var impact,Mass,Fuel,out var p))
                {
                    Strike=impact;
                    var groundPose=BodyRotation.At(primary,impact.Time);
                    var inverse=math.transpose(groundPose.Axes);
                    double fraction=math.saturate((double)(impact.Time.Total-Instant.Total)/dt);
                    var axes=DriftAxes(State.Axes,State.Spin,fraction*dt);
                    State=new AirNode(p,math.lerp(State.Velocity,next.Velocity,fraction),axes,State.Spin,next.Heat);
                    Instant=impact.Time;
                    if(CanSplit)return;
                    Phase=impact.Target==ContactTarget.Sea?SectionState.Afloat:SectionState.Grounded;
                    Rest=math.mul(inverse,p);
                    RestAxes=math.mul(inverse,axes);
                    double penetration=Clearance(ground,primary.Radius,Rest,RestAxes,Hull,out _,out _);
                    double immersion=Phase==SectionState.Afloat?math.min(Extent*.35,Hull[0].Radius*.65):0;
                    Rest+=math.normalize(Rest)*(.003-penetration-immersion);
                    if(Phase==SectionState.Afloat)BeginFloat(groundPose,ground);
                    RestAt(primary,end);
                    return;
                }
                State=next;
                Instant=until;
                if(!Charred && next.Heat.Surface>HeatLayer.For(Shape.Material).Limit)
                {
                    Strike=new SectionContact(ContactTarget.Thermal,Instant,next.Position,
                        math.normalize(next.Position),0,Mass,Fuel);
                    if(CanSplit)return;
                    Breakup=Strike;
                }
            }
        }
    }
}
