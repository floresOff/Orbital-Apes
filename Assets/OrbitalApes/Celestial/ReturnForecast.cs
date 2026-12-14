using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public enum ForecastLevel { Ballistic, Drag, Recovery }

    public readonly struct ReturnForecast
    {
        public readonly UniversalArc Arc;
        public readonly double Delta,EntryTime,EntrySpeed,TouchTime,TouchSpeed;
        public readonly double3 Entry,Site;
        public readonly bool Valid;
        public ReturnForecast(ProbeFlight sim,BodyDefinition body,double peri,ForecastLevel level)
        {
            this=default;
            var x=sim.Working;
            var t=sim.State.Instant;
            SimulationInstant At(double sec)=>SimulationInstant.FromSeconds(t.Total+(decimal)sec);
            double3 Fixed(double3 p,double sec)=>math.mul(math.transpose(BodyRotation.At(body,At(sec)).Axes),math.normalize(p));
            Delta=sim.Recovery.Detached?0:sim.BrakeDelta(peri);
            if(!double.IsFinite(Delta)) return;
            Arc=new UniversalArc(new Cartesian(x.Position,x.Velocity-Delta*math.normalize(x.Velocity)),body.Mu,t);
            double rim=body.Radius+AtmosphereProfile.For(body.Id).Top;
            EntryTime=math.length(x.Position)>rim?Arc.Crossing(rim,false):0;
            if(!(EntryTime>=0 && EntryTime<10000) || !Arc.TryAt(At(EntryTime),out var node)) return;
            Entry=Fixed(node.Position,EntryTime);
            EntrySpeed=math.length(node.Velocity);
            if(level==ForecastLevel.Ballistic) return;
            double seconds=EntryTime;
            var model=ProbeFlight.C1();
            var state=sim.Recovery;
            for(int i=0;i<6000;i++)
            {
                var date=At(seconds);
                var p=node.Position;
                var gas=PhysicalAir.Relative(body,p,date,true);
                var v=node.Velocity-gas.Velocity;
                double speed=math.length(v);
                double h=math.length(p)-body.Radius;
                if(h<9000) h-=sim.Terrain.SurfaceHeight(Fixed(p,seconds));
                if(h<1.34)
                {
                    Site=Fixed(p,seconds);TouchTime=seconds;TouchSpeed=speed;Valid=true;return;
                }
                double dt=math.clamp(h/15000,.15,1);
                var f=new AirLoads(gas,model,node.Velocity,new double3x3(default,default,-math.normalizesafe(v)),default);
                double cdA=f.Cd*Math.PI;
                if(level==ForecastLevel.Recovery)
                {
                    state.Drogue.Step(false,h<6500 && Canopy.Safe(false,h,f,300),state.Main.Fill>.08,f,dt,ref state.Cues);
                    state.Main.Step(true,!state.NoMain && h<1700 && state.Drogue.Age>3 &&
                        Canopy.Safe(true,h,f,300),false,f,dt,ref state.Cues);
                    cdA+=(state.Main.Force+state.Drogue.Force)/math.max(.001,f.Dynamic);
                }
                var inertial=node.Velocity+GravityField.Relative(body,p)*dt;
                var rel=inertial-gas.Velocity;
                // Solve the implicit quadratic drag update along the slip direction.
                var next=gas.Velocity+rel*(2/(1+math.sqrt(1+2*gas.Density*cdA*dt*math.length(rel)/state.Mass)));
                node=new Cartesian(p+.5*dt*(node.Velocity+next),next);
                seconds+=dt;
            }
        }
    }
}
