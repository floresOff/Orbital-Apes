using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public sealed partial class ProbeFlight
    {
        int RecoveryLimit
        {
            get
            {
                var s=Recovery;
                if(!s.Detached) return 5;
                if(s.Hull.Damage>.1 || s.G>5 || s.Touching ||
                    s.Main.Active && s.Main.Fill<1 || s.Drogue.Active && s.Drogue.Fill<1) return 1;
                double down=math.max(1,-math.dot(Local.Velocity,math.normalize(Local.Position)));
                double threshold=s.Drogue.Stage==0?6500:s.Main.Stage==0?1700:0;
                if(Clearance-threshold<down*3 && threshold<=Clearance) return 1;
                return Math.Min(AirLimit,AirState.Heat.Surface>950?5:10);
            }
        }

        public static double3 Foot(int i,double travel=0)=>new((i<2?1:-1)*1.03,(i%2==0?1:-1)*1.03,-1.34+travel);

        // Four stations, sampled in quadrants. Immersion is measured at
        // their centres so the pointed end also displaces water after a roll.
        public const double WaterDensity=1000;
        static double3 FloatContact(double3x3 axes,double3 up,double3 w,Cartesian local,
            double radius,double gravity,ref RecoveryState state,out double3 moment)
        {
            double3 total=default;
            moment=default;
            for(int j=0;j<4;j++)
            {
                // Lateral offset, axial centre, half-height and area per probe.
                double4 section=j switch
                {
                    0=>new double4(.53,-.25,.37,.61), // service floor
                    1=>new double4(.84,-.18,.19,.42), // flotation collar
                    2=>new double4(.43,.51,.39,.57),  // pressurised cabin
                    _=>new double4(.31,1.39,.49,.35)  // sealed apex
                };
                for(int i=0;i<4;i++)
                {
                    double3 arm=math.mul(axes,new double3((i&1)==0?section.x:-section.x,
                        (i&2)==0?section.x:-section.x,section.y));
                    double depth=math.clamp(radius-math.length(local.Position+arm)+section.z,0,2*section.z);
                    if(depth<=0)continue;
                    if(j!=1)state.Depth+=depth*.25;
                    var velocity=local.Velocity+math.cross(w,arm);
                    double wet=math.saturate(depth/section.z);
                    var force=up*(WaterDensity*gravity*depth*section.w);
                    var vertical=up*math.dot(up,velocity);
                    var slip=velocity-vertical;
                    force-=wet*(vertical*(470+260*math.length(vertical))+slip*(185+85*math.length(slip)));
                    total+=force;
                    moment+=math.cross(arm,force)-wet*w*(360+150*math.length(w));
                }
            }
            return total;
        }

        // Two additional convex supports protect the cabin shoulder and
        // apex if the legs no longer point toward the ground.
        static double3 HullContact(double3x3 axes,double3 w,Cartesian local,
            double3 normal,double height,out double3 moment)
        {
            moment=default;
            double3 force=default;
            for(int i=0;i<2;i++)
            {
                var arm=axes.c2*(i==0?.4:1.55)-normal*(i==0?.98:.58);
                double depth=-height-math.dot(arm,normal);
                if(depth<=0)continue;
                var v=local.Velocity+math.cross(w,arm);
                double inward=math.dot(v,normal);
                var reaction=normal*math.max(0,200000*depth-19000*inward)-3000*(v-inward*normal);
                force+=reaction;
                moment+=math.cross(arm,reaction);
            }
            return force;
        }

        bool CapsuleStep(SimulationInstant time,double h,out Cartesian result,out ContactPhase phase,out GroundImpact impact)
        {
            ref var s=ref trialRecovery;
            s=recoveryKnot;
            trialMotor=motorKnot;
            var x=airKnot.WithMotion(cursor);
            trialNode=x;result=x.Motion;impact=default;
            phase=s.Success?ContactPhase.Resting:s.Touching?ContactPhase.Contact:ContactPhase.Free;
            if(h==0) return true;
            var frame=Rotating(time);
            var p=x.Motion.In(frame);
            var up=math.normalize(p.Position);
            bool water=Terrain is ISeaLevel sea && sea.Ocean(up);
            double clearance=water?math.length(p.Position)-primary.Radius:Terrain.SurfaceDistance(p.Position);
            bool near=clearance<9+math.length(p.Velocity)*h;
            bool modular=Stack!=null && !Stack.Landing.Legacy;
            if(!water && clearance<1200 && (near || Steps%25==0))
            {
                var next=p.Position+p.Velocity*(near?h:1);
                if(!Terrain.Prepare(near?p.Position:next,next,2,true) && near) return false;
            }
            int count=near?math.clamp((int)math.ceil(h*math.max(250,math.length(p.Velocity)/.04)),1,160):2;
            double dt=h/count;
            for(int j=0;j<count;j++)
            {
                var t=SimulationInstant.FromSeconds(time.Total+(decimal)(j*dt));
                var at=Rotating(t);
                var local=x.Motion.In(at);
                RecoveryMeter.Begin();
                var gas=PhysicalAir.Relative(primary,x.Position,t,Aircraft.Wind);
                var f=new AirLoads(gas,Aircraft,x.Velocity,x.Axes,x.Spin,t);
                RecoveryMeter.End(0);
                var z=x.Axes.c2;
                var radial=math.normalize(x.Position);
                var wake=-math.normalizesafe(f.Relative,-radial);
                double facing=math.clamp(math.dot(wake,z),-1,1);
                s.Attack=math.degrees(math.acos(facing));
                s.Timer+=dt;
                if(!gas.Vacuum && s.Phase==ReturnPhase.Coast){s.Phase=ReturnPhase.Entry;s.Cues|=RecoveryCue.Entry;}
                if(f.Flux>s.PeakFlux) s.PeakFlux=f.Flux;
                if(s.PeakFlux>5000 && f.Flux<s.PeakFlux*.98) s.Cues|=RecoveryCue.HeatingPeak;
                if(f.Dynamic>18000) s.Cues|=RecoveryCue.HighQ;
                RecoveryMeter.Begin();
                var thermal=s.Heat(x.Heat,f.Flux,gas.Temperature,facing,dt);
                RecoveryMeter.End(1);
                RecoveryMeter.Begin();
                bool down=math.dot(local.Position,local.Velocity)<0;
                bool deploy=s.Manual?s.Request:down && clearance<6500;
                double bay=thermal.Core+.32*(thermal.Surface-thermal.Core);
                bool cut=s.ImpactImpulse>0 || s.Hull.Failed;
                bool wasMain=s.Main.Active,wasSmall=s.Drogue.Active;
                bool main=s.Drogue.Active && s.Drogue.Age>3 || s.Drogue.Stage==Fabric.Lost;
                s.Drogue.Step(false,!s.PackMissing && deploy && Canopy.Safe(false,clearance,f,bay),
                    cut || s.Main.Fill>.08,f,dt,ref s.Cues);
                s.Main.Step(true,!s.PackMissing && !s.NoMain && main && (s.Manual?s.Request:down && clearance<1700) &&
                    Canopy.Safe(true,clearance,f,bay),cut,f,dt,ref s.Cues);
                if(s.Drogue.Active || s.Main.Active)s.Phase=ReturnPhase.Descent;
                if(!wasMain && s.Main.Active || !wasSmall && s.Drogue.Active) s.Request=false;
                RecoveryMeter.End(2);
                double3 silk=wake*(s.Drogue.Force+s.Main.Force);
                double3 aero=f.Force+silk;
                var gravity=GravityField.Relative(primary,x.Position);
                double3 torque=f.Torque+math.cross(z*.82,silk);
                // Bounded attitude authority. Under the canopy the harness supplies the restoring moment.
                if(!cut && !s.Manual)
                {
                    var aim=gas.Vacuum?-math.normalize(x.Velocity):math.normalizesafe(math.lerp(radial,wake,
                        math.smoothstep(12,65,f.Speed)),radial);
                    double demand=math.saturate(math.max(s.G/5,thermal.Surface/1100));
                    var ctrl=math.cross(z,aim)*(900+600*demand)-x.Spin*1150;
                    torque+=ctrl*math.min(1,850/math.max(1,math.length(ctrl)));
                }
                torque-=x.Spin*(s.Drogue.Active || s.Main.Active?2300:math.min(2300,1.5*f.Dynamic));
                double3 support=default;
                s.Feet=0;
                s.Skid=false;
                double elapsed=(double)(t.Total-Launch.Instant.Total);
                if(modular && !s.AutoLower && down && clearance<550 && f.Speed<85)
                    s.BeginLanding(GearCount,elapsed);
                s.Depth=0;
                s.Water=water;
                if(near)
                {
                    RecoveryMeter.Begin();
                    var axes=math.mul(math.transpose(at.Axes),x.Axes);
                    double3 w=math.mul(math.transpose(at.Axes),x.Spin-at.Spin);
                    double3 force=default,moment=default;
                    double3 normal=up;
                    if(water && Vehicle!=null)
                        force=FloatContact(axes,up,w,local,primary.Radius,math.length(gravity),ref s,out moment);
                    else
                    {
                        int legs=water?4:GearCount;
                        // Old flights keep the single skid and original four stations. G2 aircraft
                        // can rest on the real heat shield even when no supports are installed.
                        int pads=water?0:modular?4:1;
                        for(int i=0;i<legs+pads;i++)
                        {
                            var leg=i<legs?s.Support(i):default;
                            double3 probe;
                            if(water) probe=Foot(i)*new double3(.64,.64,.59);
                            else if(i<legs)
                            {
                                if(modular && (!leg.Out || leg.Extension(elapsed)<1 || leg.Condition.Failed))
                                {
                                    leg.Compression=leg.Load=0;
                                    s.Put(i,leg);
                                    continue;
                                }
                                probe=modular?Stack.Landing.Tip(i,1):Foot(i);
                            }
                            else
                            {
                                int pad=i-legs;
                                probe=modular?new double3((pad&1)==0?.53:-.53,(pad&2)==0?.53:-.53,
                                    Stack.Landing.Floor-(Vehicle.Ablator>0?.16:0)):new double3(0,0,-.7);
                            }
                            double3 arm=math.mul(axes,probe);
                            double3 v=local.Velocity+math.cross(w,arm);
                            double3 reaction;
                            if(water)
                            {
                                double depth=math.clamp(primary.Radius-math.length(local.Position+arm),0,1.1);
                                s.Depth+=depth*.25;
                                double wet=math.saturate(depth/.33);
                                reaction=up*(1000*math.length(gravity)*depth*.70)-
                                    v*(wet*(520*math.length(v)+420));
                            }
                            else
                            {
                                if(!Terrain.Raycast(local.Position+arm+up*6,-up,32,out var hit))return false;
                                double depth=(6-hit.Distance)*math.dot(up,hit.Normal);
                                if(i<legs)
                                {
                                    reaction=leg.Reaction(depth,hit.Normal,v,dt);
                                    s.Put(i,leg);
                                    if(leg.Load>0)s.Feet++;
                                }
                                else if(modular)
                                {
                                    double normalSpeed=math.dot(v,hit.Normal);
                                    double load=depth>0?math.max(0,105000*depth-8650*normalSpeed):0;
                                    var slide=v-hit.Normal*normalSpeed;
                                    reaction=hit.Normal*load-slide*math.min(10800,.78*load/math.max(.0001,math.length(slide)));
                                    s.Skid|=load>0;
                                }
                                else
                                {
                                    depth+=.28+.65*(1-math.dot(axes.c2,up));
                                    reaction=depth<=0?default:hit.Normal*math.max(0,420000*depth-31000*math.dot(v,hit.Normal))-3200*v;
                                }
                                if(math.lengthsq(reaction)>0)normal=hit.Normal;
                            }
                            force+=reaction;
                            moment+=water?math.cross(arm,up*math.dot(reaction,up))-.25*w*math.min(1,s.Depth*5)*2500:
                                math.cross(arm,reaction);
                        }
                    }
                    if(Vehicle!=null)
                    {
                        // Rendered water is at zero. Use the actual signed bed
                        // in the shallows instead of an infinitely deep pool.
                        double height=water?Terrain is ISeabed seaFloor
                            ?math.length(local.Position)-primary.Radius-seaFloor.BedHeight(up)
                            :double.PositiveInfinity:Terrain.SurfaceDistance(local.Position);
                        if(height<2.5)
                        {
                            var n=water?up:Terrain.SurfaceNormal(up);
                            force+=HullContact(axes,w,local,n,height*math.dot(up,n),out var extra);
                            moment+=extra;
                        }
                    }
                    if(s.Depth>0 && s.Hull.Damage>.5) s.Flood=math.min(2700,s.Flood+dt*110*s.Hull.Damage);
                    RecoveryMeter.End(water?4:3);
                    support=math.mul(at.Axes,force);
                    torque+=math.mul(at.Axes,moment);
                    if(math.lengthsq(force)>0 && s.ImpactImpulse==0)
                    {
                        s.Strike(local.Velocity,normal,water,s.Timer);
                        impact=new GroundImpact(t,local.Position-normal*clearance,normal,local.Velocity,force*dt);
                    }
                }
                double mass=s.Mass;
                var nonGravity=(aero+support)/mass;
                s.G=math.length(nonGravity)/RocketEngine.Standard;
                s.AirG=math.length(aero)/(mass*RocketEngine.Standard);
                s.ContactG=math.length(support)/(mass*RocketEngine.Standard);
                s.PeakG=math.max(s.G,s.PeakG);
                RecoveryMeter.Begin();
                if(s.G>5) s.Overload+=dt;
                s.Hull.Load(s.G,10,0,1,dt);
                s.Hull.Load(f.Dynamic,57000,0,1,dt);
                if(s.Touching)
                {
                    s.Phase=ReturnPhase.Contact;
                    phase=ContactPhase.Contact;
                    bool quiet=math.length(local.Velocity)<.18 && math.length(x.Spin)<.08 && math.dot(radial,z)>.78;
                    s.Stable=quiet && (s.Feet>=3 || s.Skid || s.Depth>.1)?s.Stable+dt:0;
                    if(s.Stable>3 && s.Hull.Damage<.5)
                    {
                        phase=ContactPhase.Resting;
                        s.Phase=water?ReturnPhase.Floating:ReturnPhase.Landed;
                    }
                }
                else if(s.Phase>=ReturnPhase.Contact){s.Phase=ReturnPhase.Descent;s.Stable=0;}
                if(s.Hull.Damage>=.5) s.Cues|=RecoveryCue.Critical;
                if(s.Hull.Failed){s.Cues|=RecoveryCue.Failure;s.Phase=ReturnPhase.Failed;}

                RecoveryMeter.End(5);

                // Axisymmetric rigid body. Semi-implicit rotation and velocity, trapezoidal drift.
                double side=620*mass/1250,roll=400*mass/1250;
                double3 a=torque-math.cross(x.Spin,z)*((roll-side)*math.dot(z,x.Spin));
                var omega=x.Spin+dt*(a/side+z*(math.dot(z,a)*(1/roll-1/side)));
                var nz=math.normalize(z+dt*math.cross(omega,z));
                var nx=x.Axes.c0+dt*math.cross(omega,x.Axes.c0);
                var ny=math.normalize(math.cross(nz,nx));
                var velocity=x.Velocity+(gravity+nonGravity)*dt;
                x=new AirNode(x.Position+(x.Velocity+velocity)*(.5*dt),velocity,
                    new double3x3(math.cross(ny,nz),ny,nz),omega,thermal);
            }
            result=x.Motion;
            trialNode=x;
            return true;
        }
    }
}
