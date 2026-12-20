using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public enum Trial { Circle, Race, Ellipse, Field, Selena, Check, Impact, Escape, Parabola, Custom, Rotation, Fleet, Pair, Flyby, Landing }

    public sealed partial class AurelisView
    {
        public static int FleetSize(Trial trial)=>trial==Trial.Pair?2:trial==Trial.Fleet || trial==Trial.Race?3:1;
        public PhysicsMode ProbeMode=>probes[choice].Physics.Mode;
        public int ProbeReference=>reference;
        public double ForecastSliceUs {get;private set;}
        public double HazardUs {get;private set;}
        public double TransitionUs {get;private set;}
        public double3 FollowOffset {get;private set;}
        bool blending,autoReference;
        public bool ReadyPath=>LabOpen && !GroundTrial && probes[choice].Prediction.Ready;
        public string ReviewNote;
        sealed class Track
        {
            public ProbeFlight Physics;
            public ProbePrediction Prediction;
            public Color Tint;
            public Transform Arc;
            public Material Ink;
            public Mesh Ribbon;
            public Cartesian Relative;
            public CelestialSnapshot Impact;
            public double3 Position;
            public double Speed,Height;
            public string Caption;
        }
        Track[] probes;
        int choice,reference;
        public bool LabOpen=>probes!=null;
        public bool FollowingProbe {get;private set;}
        public bool CloseProbe {get;private set;}
        public Trial Experiment {get;private set;}
        public ProbeState ActiveProbe=>probes[choice].Physics.State;
        public int ProbeCount=>probes?.Length??0;
        public int SelectedProbe=>choice;
        public double IntegrationUs {get;private set;}
        public double ForecastMs {get;private set;}
        public double ProbeProjectionUs {get;private set;}
        public double ProbeHudUs {get;private set;}
        public double ProbeElapsed=>probes[choice].Physics.Elapsed;
        public double ProbePeriod=>probes[choice].Prediction.Period;
        public double ProbeError {get;private set;}
        public bool ProbeFilm {get;set;}
        public float Dolly=1;
        public float ArcTilt;
        float orbitAzimuth,orbitElevation;
        public bool MultiCheck {get;private set;}
        string flightNote;
        Transform satellite;
        Mesh hardware;
        Material hull;
        double3 axisX,axisY;
        double radius,circular,customSpeed;
        KeplerOrbit analytic;
        Transform ideal;
        Material idealInk;
        Mesh idealMesh;
        double3 idealPoint;
        double3x3 flightAxes;
        float heading,tilt;
        double routeRange;

        public void RunTrial(Trial trial,double metresPerSecond=0,bool perturbed=false)
        {
            if(trial==Trial.Landing){RunLanding(LandingTest.Drop);return;}
            if(!double.IsFinite(metresPerSecond)||metresPerSecond<0) throw new ArgumentOutOfRangeException();
            StopRoute();
            ClosePopups();
            ClearProbes();
            Clock.SetRate(0);
            Clock.Seek(Snapshot.Instant);
            Experiment=trial;
            flightNote=null;
            bool luna=trial==Trial.Flyby || trial==Trial.Selena || trial==Trial.Check && perturbed;
            MultiCheck=trial==Trial.Check && perturbed;
            int id=luna?Catalogue.Index("selena"):earth;
            autoReference=trial==Trial.Flyby;
            reference=autoReference?earth:id;
            var centre=Snapshot[id];
            radius=luna?(trial==Trial.Selena?950000:2200000):centre.Body.Radius+200000;
            circular=Math.Sqrt(centre.Body.Mu/radius);
            customSpeed=trial switch
            {
                Trial.Impact=>.70*circular,Trial.Ellipse=>1.15*circular,Trial.Escape=>1.52*circular,
                Trial.Parabola=>Math.Sqrt(2)*circular,Trial.Custom=>math.clamp(metresPerSecond,0,8000),
                _=>circular
            };
            var sun=math.normalize(Snapshot[0].Position-centre.Position);
            var east=math.normalizesafe(math.cross(new double3(0,1,0),sun),new double3(1,0,0));
            var face=math.normalize(-sun-east*.79);
            heading=(float)math.degrees(Math.Atan2(face.x,face.z));
            tilt=(float)-math.degrees(Math.Asin(face.y));
            var aim=Quaternion.Euler(tilt,heading,0);
            axisX=math.normalize((double3)(float3)(aim*Vector3.right));
            axisY=math.normalize(math.cross(face,axisX));
            if(trial==Trial.Rotation)
            {
                var north=math.normalize(centre.FixedFrame.Spin);
                axisY=math.normalize(math.cross(north,axisX));
                axisX=math.cross(axisY,north);
                heading=(float)math.degrees(Math.Atan2(north.x,north.z));
                tilt=(float)-math.degrees(Math.Asin(north.y));
            }
            flightAxes=new double3x3(axisX,axisY,math.cross(axisX,axisY));
            var front=math.normalize(axisX+.64*axisY);
            var attitude=new double3x3(flightAxes.c2,math.cross(-front,flightAxes.c2),-front);
            probes=new Track[FleetSize(trial)];
            long stamp=Watch.GetTimestamp();
            for(int i=0;i<probes.Length;i++)
            {
                double speed=trial==Trial.Race?(i==0?.70:i==1?1:1.15)*circular:customSpeed;
                if(trial==Trial.Fleet || trial==Trial.Pair) speed=circular*(1+.075*i);
                var start=new Cartesian(radius*axisX,speed*axisY).ToUniverse(centre.Inertial);
                if(trial==Trial.Flyby)
                {
                    // Inbound from outside Selena's Laplace sphere with nonzero impact parameter.
                    start=new Cartesian(-2800000*axisX+630000*axisY,360*axisX).ToUniverse(centre.Inertial);
                }
                if(trial==Trial.Rotation)
                {
                    var inv=math.transpose(centre.FixedFrame.Axes);
                    start=new Cartesian(math.mul(inv,radius*axisX),math.mul(inv,speed*axisY))
                        .ToUniverse(centre.FixedFrame);
                    speed=math.length(start.Velocity-centre.Velocity);
                }
                var state=new ProbeState("OA-"+(i+1).ToString("00"),260,Snapshot.Instant,start,attitude,id);
                var flight=new ProbeFlight(state,Snapshot,luna,luna?8:.5);
                var color=speed<circular*.94?new Color(1,.38f,.26f):
                    speed>circular*1.01?new Color(1,.77f,.29f):new Color(.31f,.88f,1);
                if(i==2 && trial==Trial.Fleet) color=new Color(.94f,.47f,.84f);
                var path=new ProbePrediction(flight,Snapshot,color,ForecastLimit,true);
                var track=new Track{Physics=flight,Prediction=path,Tint=color,Position=start.Position,
                    Caption=trial==Trial.Race ? (i==0?"Падение":i==1?"Круг":"Эллипс") : state.Id};
                probes[i]=track;
                track.Ink=TrackPaint(color,1.52f);
            }
            ForecastMs=(Watch.GetTimestamp()-stamp)*1000d/Watch.Frequency;
            if(trial==Trial.Check)
            {
                analytic=new KeplerOrbit(radius,0,0,0,0,0,centre.Body.Mu,flightAxes);
                idealInk=TrackPaint(new Color(1,.72f,.24f),3.6f);
                idealInk.SetFloat("_Progress",1);
                idealInk.renderQueue=3049;
                idealMesh=ProbePrediction.Strip(361,i=>
                    (analytic.Evaluate(SimulationInstant.FromSeconds((decimal)(analytic.Period*i/360))),i/360f));
                ideal=Model("Kepler reference",idealMesh,idealInk);
            }
            if(!satellite)
            {
                hardware=ProbeHull.Build();
                hull=new Material(Resources.Load<Shader>("ProbeHull"));
                satellite=Model("Scout • 260 kg",hardware,hull);
            }
            probeSelected=true;
            choice=trial==Trial.Race?1:0;
            routeRange=trial switch
            {
                Trial.Race or Trial.Ellipse or Trial.Fleet or Trial.Pair=>7900000,Trial.Flyby=>9750000,Trial.Field=>11000000,Trial.Escape or Trial.Parabola=>20100000,
                Trial.Selena=>4700000,Trial.Check when luna=>8000000,Trial.Rotation=>6200000,Trial.Custom=>9200000,_=>4850000
            };
            CentreTrial();
            Clock.SetRate(100);
        }

        double ForecastLimit=>Experiment==Trial.Flyby?16200:MultiCheck?54000:Experiment==Trial.Selena?27000:0;

        void PreparePaths()
        {
            long start=Watch.GetTimestamp();
            foreach(var p in probes)
            {
                var sim=p.Physics;
                if(sim.State.Status==FlightStatus.Flying && (!p.Prediction.Matches(sim) ||
                   p.Prediction.Ready && p.Prediction.Segment.Kind!=PathKind.Closed &&
                   Snapshot.Instant.Total>p.Prediction.Segment.End.Value.Total))
                {
                    p.Prediction.Cancel();
                    p.Prediction=new ProbePrediction(sim,Snapshot,p.Tint,ForecastLimit,true);
                    if(p.Arc) p.Arc.gameObject.SetActive(false);
                    if(p.Ribbon) Destroy(p.Ribbon);
                    p.Ribbon=null;
                }
                var path=p.Prediction;
                while(path.Status==ForecastStatus.Pending && (Watch.GetTimestamp()-start)*1000 < Watch.Frequency)
                    path.Work();
                if(path.Ready && !p.Ribbon)
                {
                    p.Ribbon=path.Ribbon();
                    if(!p.Arc) p.Arc=Model("Forecast "+sim.State.Id,p.Ribbon,p.Ink);
                    else p.Arc.GetComponent<MeshFilter>().sharedMesh=p.Ribbon;
                }
            }
            ForecastSliceUs=(Watch.GetTimestamp()-start)*1e6/Watch.Frequency;
        }

        static Material TrackPaint(Color color,float width)
        {
            var m=new Material(Resources.Load<Shader>("ProbeTrack"));
            m.SetColor("_Tint",color);
            m.SetFloat("_Width",width);
            return m;
        }

        public void CentreTrial()
        {
            CloseProbe=FollowingProbe=false;
            int id=ActiveProbe.Primary;
            Approach(id,false,false);
            Chart.Aim(heading,tilt);
            Chart.Fly(Snapshot,id,routeRange,false);
        }
        public void ChooseProbe(int index,bool follow)
        {
            if(!LabOpen || (uint)index>=probes.Length) throw new ArgumentOutOfRangeException();
            probeSelected=true;
            blending=FollowingProbe && follow && index!=choice;
            choice=index;
            FollowingProbe=follow;
            if(follow)
            {
                if(blending) return;
                CloseProbe=false;
                Approach(ActiveProbe.Primary,false,false);
                Chart.Fly(Snapshot,ActiveProbe.Primary,routeRange*.66,false);
                FollowingProbe=true;
            }
        }
        public void WatchProbe()
        {
            FollowingProbe=false;
            Focus(Catalogue[ActiveProbe.Primary].Id);
            CloseProbe=true;
            if(!LaunchLab){Dolly=1;ArcTilt=orbitAzimuth=orbitElevation=0;}
        }
        public void DisplayRelativeTo(string id){autoReference=false;reference=Catalogue.Index(id);}

        public void EndTrial()
        {
            ReleasePort();
            if(!LabOpen) return;
            if(CloseProbe || FollowingProbe) CentreTrial();
            ReleaseProbes();
            Clock.SetRate(1);
            ProbeFilm=false;
        }

        void ClearProbes()
        {
            ReleaseLaunch();
            ReleaseAir();
            ReleaseContact();
            if(probes!=null) foreach(var p in probes)
            {
                p.Prediction?.Cancel();
                if(p.Arc) Destroy(p.Arc.gameObject);
                if(p.Ink) Destroy(p.Ink);
                if(p.Ribbon) Destroy(p.Ribbon);
            }
            if(ideal) Destroy(ideal.gameObject);
            if(idealInk) Destroy(idealInk);
            if(idealMesh) Destroy(idealMesh);
            ideal=null;idealInk=null;idealMesh=null;analytic=null;
            if(satellite) satellite.gameObject.SetActive(false);
            probes=null;
            CloseProbe=FollowingProbe=false;
        }

        void ReleaseProbes()
        {
            ClearProbes();
            if(satellite) Destroy(satellite.gameObject);
            satellite=null;
            if(hardware) Destroy(hardware);
            if(hull) Destroy(hull);
        }

        void StepProbes()
        {
            long t=Watch.GetTimestamp();
            foreach(var p in probes)
            {
                var sim=p.Physics;
                if(!sim.Advance(Snapshot,258))
                {
                    if(sim.Terrain==null) throw new InvalidOperationException("Physical step budget");
                    bool entry=sim.Recovery.Detached && !sim.SurfaceBlocked && sim.Mode==PhysicsMode.Active && sim.Boundary.Kind==Hazard.Atmosphere;
                    Clock.SetRate(entry && Clock.Rate>0?1:0);
                    Clock.Seek(sim.State.Instant);
                    Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,sim.State.Instant);
                    flightNote=entry?"Вход в атмосферу    ·    скорость времени снижена": "Пауза  /  нет покрытия или исчерпан бюджет";
                }
                var state=sim.State;
                if(sim.Recovery.Detached) p.Caption="OA-C1";
                if(state.Status==FlightStatus.Flying)
                {
                    p.Relative=state.RelativeTo(Snapshot,state.Primary);
                    p.Position=state.Barycentric.Position;
                }
                else
                {
                    var last=p.Impact??=CelestialEphemeris.EvaluateAll(Catalogue,state.Instant);
                    p.Relative=state.RelativeTo(last,state.Primary);
                    int hit=sim.ContactBody>=0?sim.ContactBody:state.Primary;
                    p.Position=Snapshot[hit].Position+(state.Barycentric.Position-last[hit].Position);
                    if(probes.Length==1 && (!Clock.Paused || !Snapshot.Instant.Equals(state.Instant)))
                    {
                        Clock.SetRate(0);
                        Clock.Seek(state.Instant);
                        Snapshot=last;
                        FrameSeekVersion=Clock.SeekVersion;
                        FrameRateMultiplier=0;
                    }
                }
                if(autoReference) reference=WarpSafety.Context(Snapshot,state.Barycentric,earth,state.Primary,reference);
                var centre=Snapshot[reference];
                p.Speed=math.length(Snapshot[state.Primary].Velocity+p.Relative.Velocity-centre.Velocity);
                p.Height=math.distance(p.Position,centre.Position)-centre.Body.Radius;
            }
            SyncPayload();
            if(AirLab) SampleCharts();
            if(analytic!=null)
            {
                idealPoint=analytic.Evaluate(SimulationInstant.FromSeconds(
                    Snapshot.Instant.Total-ActiveProbeOrigin.Total)).Position;
                ProbeError=math.distance(probes[0].Relative.Position,idealPoint);
            }
            IntegrationUs=(Watch.GetTimestamp()-t)*1e6/Watch.Frequency;
        }

        SimulationInstant ActiveProbeOrigin=>probes[choice].Physics.Launch.Instant;

        void ClosePose()
        {
            if(LaunchLab){RocketPose();return;}
            if(AirLab){AirPose();return;}
            if(GroundTrial){LandingPose();return;}
            var p=probes[choice];
            var radial=math.normalize(p.Relative.Position);
            var tangent=math.normalize(math.cross(flightAxes.c2,radial));
            var eyeAtRest=math.normalize(radial+tangent*1.14+flightAxes.c2*ArcTilt);
            var tiltAxis=math.normalizesafe(math.cross(eyeAtRest,tangent),flightAxes.c2);
            var around=eyeAtRest*math.cos(orbitAzimuth)+tiltAxis*math.sin(orbitAzimuth);
            var sky=math.cross(tiltAxis,eyeAtRest);
            var cameraAxis=around*math.cos(orbitElevation)+sky*math.sin(orbitElevation);
            Eye.Global=p.Position+cameraAxis*Dolly*14;
            transform.rotation=Quaternion.LookRotation(Float(-cameraAxis),Float(sky))*Quaternion.Euler(0,0,-12);
            lens.nearClipPlane=4;
        }

        void RenderProbes()
        {
            if(!LabOpen) return;
            long t=Watch.GetTimestamp();
            if(LaunchLab){RenderRocket();return;}
            if(AirLab){RenderAir();return;}
            if(GroundTrial){RenderLanding();return;}
            PreparePaths();
            bool draw=IsMap && Chart.Shows(ChartLayers.Orbits) && !Chart.Moving &&
                math.distance(Eye.Global,Snapshot[ActiveProbe.Primary].Position)<2e9;
            foreach(var p in probes)
            {
                if(!p.Arc || !p.Ribbon || !p.Prediction.Ready) continue;
                if(p.Arc.gameObject.activeSelf!=draw) p.Arc.gameObject.SetActive(draw);
                if(!draw) continue;
                var centre=Snapshot[p.Physics.Launch.Primary].Position;
                p.Arc.localPosition=Quaternion.Inverse(transform.rotation)*Float((centre-Eye.Global)*RenderScale);
                p.Arc.localRotation=Quaternion.Inverse(transform.rotation);
                p.Arc.localScale=Vector3.one*(float)RenderScale;
                double age=(double)(Snapshot.Instant.Total-p.Prediction.Epoch.Total);
                if(p.Prediction.Segment.Kind==PathKind.Closed) age%=p.Prediction.Duration;
                p.Ink.SetFloat("_Progress",(float)(age/p.Prediction.Duration));
            }
            if(ideal)
            {
                draw=draw && probes[0].Ribbon && probes[0].Arc;
                ideal.gameObject.SetActive(draw);
                if(draw)
                {
                    ideal.localPosition=probes[0].Arc.localPosition;
                    ideal.localRotation=probes[0].Arc.localRotation;
                    ideal.localScale=probes[0].Arc.localScale;
                }
            }
            satellite.gameObject.SetActive(CloseProbe);
            if(CloseProbe)
            {
                var axis=ActiveProbe.Attitude;
                satellite.localPosition=Quaternion.Inverse(transform.rotation)*Float(probes[choice].Position-Eye.Global);
                satellite.localRotation=Quaternion.Inverse(transform.rotation)*Orient(axis);
                var sun=new StellarLight(Snapshot,probes[choice].Position);
                var light=Float(math.mul(math.transpose(axis),sun.Direction));
                hull.SetVector("_LightDir",new Vector4(light.x,light.y,light.z,(float)sun.Visibility));
            }
            ProbeProjectionUs=(Watch.GetTimestamp()-t)*1e6/Watch.Frequency;
        }
    }
}
