using System;
using System.Collections.Generic;
using Unity.Mathematics;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Celestial
{
    public enum SectionState { Free, Grounded, Afloat }

    // One rigid, independently moving group. Retain the actual part IDs,
    // tank contents at cutoff and mesh origin even after further staging.
    public sealed partial class LooseSection
    {
        public readonly int SourceStage;
        public readonly bool Fragment;
        public readonly SimulationInstant Released;
        public readonly IReadOnlyList<VehiclePart> Parts;
        public readonly V Origin;
        public readonly double Mass,Fuel,Extent;
        public readonly IReadOnlyList<ModuleSpan> Hull;
        public readonly IReadOnlyList<double> Inventory;
        public readonly Airframe Shape;
        public SimulationInstant Instant {get;internal set;}
        public AirNode State {get;internal set;}
        public SectionState Phase {get;internal set;}
        public SectionContact Strike {get;internal set;}
        public bool Charred=>Fragment || Strike.Ruptured;
        public bool Cleared {get;internal set;}
        public string Name {get;}
        internal double3 Rest;
        internal double3x3 RestAxes;
        internal double Front,Flank,Inertia;
        internal bool CanSplit=>!Fragment && Strike.Ruptured && Parts.Count>1;
        internal UniversalArc? CoastArc;

        internal LooseSection(int stage,SimulationInstant released,List<VehiclePart> parts,
            double[] fuel,IEnumerable<VehiclePart> assembly,bool fragment=false)
        {
            if(parts.Count==0 || parts.Count!=fuel.Length)throw new ArgumentException("Неверный состав блока");
            SourceStage=stage;Fragment=fragment;
            Instant=Released=released;
            Parts=parts.AsReadOnly();
            Inventory=Array.AsReadOnly(fuel);
            double3 centre=0;
            double pressureY=0;
            double radius=0;
            int heaviest=0;
            double largest=0;
            for(int i=0;i<parts.Count;i++)
            {
                var p=parts[i];var spec=p.Spec;
                double left=fuel[i];
                if(!(left>=0 && left<=p.Fuel+1e-6))throw new ArgumentException("Неверное количество топлива");
                double m=spec.Dry+left;
                if(m>largest){largest=m;heaviest=i;}
                Mass+=m;
                Fuel+=left;
                centre+=new double3(p.position.x,p.position.y,p.position.z)*m;
                centre.y+=spec.Dry*spec.CentreOffset;
                if(left>0)centre.y-=left*.5*spec.Height*(1-left/spec.Capacity);
                radius=math.max(radius,spec.Radius);
                double area=2*spec.Radius*spec.Height;
                Flank+=area;
                pressureY+=area*p.position.y;
            }
            centre/=Mass;
            Origin=new V((float)centre.x,(float)centre.y,(float)centre.z);
            Name=parts.Count==1?parts[0].Spec.Name:
                (parts[0].kind==ModuleKind.Radial?"Ускоритель":"Ступень "+(stage+1))+" · "+parts[heaviest].Spec.Code;
            var hull=new List<ModuleSpan>(parts.Count);
            for(int i=0;i<parts.Count;i++)
            {
                var p=parts[i];var spec=p.Spec;
                ModuleSpan.AddHull(hull,p,Origin,assembly);
                Inertia+=(spec.Dry+fuel[i])*((3*spec.Radius*spec.Radius+spec.Height*spec.Height)/12+
                    (p.position-Origin).sqrMagnitude);
            }
            foreach(var beam in hull)Extent=math.max(Extent,beam.SupportExtent);
            Hull=hull.AsReadOnly();
            Front=Math.PI*radius*radius;
            Shape=new Airframe(AirShape.Cylinder,Front,math.max(.04,radius*.65),math.max(.01,Inertia),
                pressureCentre:new double3(0,0,pressureY/Flank-centre.y));
        }

        internal static double[] Contents(IReadOnlyList<VehiclePart> group,in MotorState source)
        {
            var fuel=new double[group.Count];
            for(int i=0;i<group.Count;i++)
                if(group[i].Spec.Capacity>0)
                    fuel[i]=source.Feed?.Remaining(group[i].id,source.Fuel)??group[i].Fuel;
            return fuel;
        }

        // Physics publishes full 20 ms knots. Sample the fractional part for
        // rendering against a carrier which is already at the clock instant.
        // Never feed this sample back into a contact, save or coast epoch.
        public AirNode ForView(BodyDefinition primary,SimulationInstant date)
        {
            var elapsed=date.Total-Instant.Total;
            if(elapsed<=0 || elapsed>.02m)return State;
            if(Phase!=SectionState.Free)return RestPose(primary,date);
            if(CoastArc.HasValue && CoastArc.Value.TryAt(date,out var x))
            {
                double since=(double)(date.Total-CoastArc.Value.Epoch.Total);
                return new AirNode(x.Position,x.Velocity,DriftAxes(vacuumStart.Axes,vacuumStart.Spin,since),
                    vacuumStart.Spin,vacuumStart.Heat);
            }
            return Fall(primary,SimulationInstant.FromSeconds(Instant.Total+elapsed/2),(double)elapsed);
        }

        AirNode RestPose(BodyDefinition primary,SimulationInstant date)
        {
            var ground=BodyRotation.At(primary,date);
            if(Phase==SectionState.Afloat)return WaterPose(primary,ground,date);
            var position=math.mul(ground.Axes,Rest);
            return new AirNode(position,math.cross(ground.Spin,position),math.mul(ground.Axes,RestAxes),
                ground.Spin,State.Heat);
        }

        internal void RestAt(BodyDefinition primary,SimulationInstant date)
        {
            State=RestPose(primary,date);
            Instant=date;
        }

        static double3x3 DriftAxes(double3x3 axes,double3 spin,double dt)
        {
            double rate=math.length(spin);
            if(rate<1e-13)return axes;
            var n=spin/rate;
            double angle=math.fmod(dt,(2*Math.PI)/rate)*rate;
            double c=math.cos(angle),s=math.sin(angle);
            double3 Turn(double3 a)=>a*c+math.cross(n,a)*s+n*(math.dot(n,a)*(1-c));
            var z=math.normalize(Turn(axes.c2));
            var y=math.normalize(math.cross(z,Turn(axes.c0)));
            return new double3x3(math.cross(y,z),y,z);
        }

        // Every sample of one vacuum arc comes from the same epoch. Repeated
        // map zooms and huge time warp must not accumulate orbital phase error.
        AirNode vacuumStart;
        internal AirNode VacuumOrigin {get=>vacuumStart;set=>vacuumStart=value;}
        internal bool Coast(BodyDefinition primary,double outer,SimulationInstant end)
        {
            if(math.lengthsq(State.Position)<=outer*outer)return false;
            if(!CoastArc.HasValue)
            {
                CoastArc=new UniversalArc(State.Motion,primary.Mu,Instant);
                vacuumStart=State;
            }
            var arc=CoastArc.Value;
            double seconds=(double)(end.Total-arc.Epoch.Total);
            double entry=arc.Crossing(outer,false);
            var at=entry<seconds?SimulationInstant.FromSeconds(arc.Epoch.Total+(decimal)entry):end;
            if(at.Total<=Instant.Total || !arc.TryAt(at,out var x))return false;
            var axes=DriftAxes(vacuumStart.Axes,vacuumStart.Spin,(double)(at.Total-arc.Epoch.Total));
            State=new AirNode(x.Position,x.Velocity,axes,vacuumStart.Spin,vacuumStart.Heat);
            Instant=at;
            return true;
        }

        // Closed-form quadratic drag over a midpoint sample bounds the dissipative
        // term even for a very light, broad panel. Never reverse velocity by drag.
        internal AirNode Fall(BodyDefinition primary,SimulationInstant time,double h)
        {
            var x=State;
            var g=GravityField.Relative(primary,x.Position);
            var mid=x.Position+(x.Velocity+g*(.25*h))*(.5*h);
            var sample=PhysicalAir.Relative(primary,mid,time);
            var before=x.Velocity+g*(.5*h);
            var relative=before-sample.Velocity;
            double speed=math.length(relative);
            var after=before;
            var spin=x.Spin;
            var heat=x.Heat;
            if(!sample.Vacuum && speed>1e-7)
            {
                double mach=speed/sample.Sound;
                var travel=relative/speed;
                var local=math.mul(math.transpose(x.Axes),travel);
                double frontal=math.min(1,math.abs(local.z));
                double side=math.sqrt(1-frontal*frontal);
                double area=Front*frontal+Flank*side;
                double cd=AirLoads.DragCoefficient(Shape.Shape,local,side,mach,0);
                double drag=.5*sample.Density*area*cd*speed*h/Mass;
                after=sample.Velocity+relative/(1+drag);
                // Pressure acts at the geometric centre of the module envelope.
                var arm=math.mul(x.Axes,Shape.PressureCentre)*side;
                var impulse=(after-before)*Mass;
                double inertia=Shape.Inertia;
                var change=math.cross(arm,impulse)/inertia;
                double damping=.5*sample.Density*speed*area*h*Extent*Extent*.35/inertia;
                spin=(spin+change)/(1+damping);
                // Aerodynamic forces cannot drive a tip faster than the passing stream.
                double maxRate=math.max(math.length(x.Spin),speed/math.max(.1,Extent));
                spin*=math.min(1,maxRate/math.max(1e-12,math.length(spin)));
                double flux=AirLoads.HeatFlux(sample.Density,speed,mach,Shape.Nose,Shape.Shape,local.z);
                var layer=HeatLayer.For(Shape.Material);
                heat+=heat.Rates(layer,area,math.max(3,sample.Temperature),flux,Mass)*h;
                heat=new ThermalState(math.clamp(heat.Surface,3,4000),math.clamp(heat.Core,3,4000),heat.Absorbed);
            }
            var p=x.Position+(before+after)*(.5*h);
            var v=after+GravityField.Relative(primary,p)*(.5*h);
            return new AirNode(p,v,DriftAxes(x.Axes,(x.Spin+spin)*.5,h),spin,heat);
        }
    }
}
