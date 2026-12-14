using System;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        public bool LaunchLab=>GroundTrial && ContactFlight.Powered;
        Transform deck,jet;
        internal bool NoJet;
        internal string LaunchCaption;
        public double DeckSetupMs {get;private set;}
        double forecastTime;

        void ReleaseLaunch()
        {
            void Free(Transform item)
            {
                if(!item) return;
                Destroy(item.GetComponent<MeshRenderer>().sharedMaterial);
                Destroy(item.GetComponent<MeshFilter>().sharedMesh);
                Destroy(item.gameObject);
            }
            Free(deck);Free(jet);
            deck=jet=null;
            LaunchCaption=null;
        }

        public void RunLaunch()
        {
            StopRoute();
            ClosePopups();
            ReleaseProbes();
            Clock.SetRate(0);
            Clock.Seek(Snapshot.Instant);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            Ground=new TerrainColliders(elyria.Atlas);
            var up=FindLandingSite(LandingTest.Rotation);
            var east=math.normalize(math.cross(new double3(0,1,0),up));
            var north=math.cross(up,east);
            double radius=Snapshot[earth].Body.Radius;
            var centre=up*(radius+Ground.SurfaceHeight(up));
            double top=0;
            for(int i=-21;i<=21;i+=3)
            for(int j=-21;j<=21;j+=3)
                top=math.max(top,-Ground.SurfaceDistance(centre+i*east+j*north));
            var platform=centre+up*(top+1.4);
            var sim=ProbeFlight.OnPad(Snapshot,earth,Ground,platform);
            DeckSetupMs=timer.Elapsed.TotalMilliseconds;
            StartRocket(sim);
        }

        void StartRocket(ProbeFlight sim)
        {
            Experiment=Trial.Landing;
            flightNote=null;autoReference=MultiCheck=false;
            choice=0;reference=earth;
            LandingSite=sim.Rack.c2;
            forward=sim.Rack.c0;
            probes=new[]{new Track{Physics=sim,Position=sim.State.Barycentric.Position,Caption="OA-R1",
                Ink=TrackPaint(Mint,2.1f),Tint=Mint}};
            var shader=Resources.Load<Shader>("ProbeHull");
            hardware=ProbeHull.Build(launch:1);
            hull=new Material(shader);
            satellite=Model("OA-R1",hardware,hull);
            deck=Model("East platform",ProbeHull.Build(launch:2),new Material(shader));
            jet=Model("Exhaust",WakeMesh(),new Material(Resources.Load<Shader>("Exhaust")));
            forecastTime=-1;
            heading=0;tilt=72;routeRange=4300000;
            WatchProbe();
            ArcTilt=.89f;
            CameraPitch=.13f;
            probeSelected=true;
        }

        public void AutoLaunch()
        {
            var s=ContactFlight;
            var o=s.Orders;
            o.Ignition=o.Clamp=false;
            o.Throttle=1;
            if(s.Motor.Released || s.Motor.Fuel<=0 || s.Engine.Thrust(s.Loads.Air.Pressure,1)<=s.Weight)
            {flightNote="Проверь опору, запас топлива и тягу";return;}
            s.Command(Snapshot,o,LaunchPhase.Climb);
            Clock.SetRate(1);
        }

        bool RocketInput(Keyboard k)
        {
            if(k.enterKey.wasPressedThisFrame){AutoLaunch();return true;}
            var s=ContactFlight;
            var o=s.Orders;
            if(k.xKey.wasPressedThisFrame) o.Ignition=false;
            else if(k.zKey.wasPressedThisFrame) o.Ignition=true;
            else if(k.tabKey.wasPressedThisFrame)
            {
                o.Assist=(Sas)(((int)o.Assist+1)%7);
                o.Hold=s.State.Attitude;
            }
            else if(k.upArrowKey.isPressed || k.downArrowKey.isPressed)
                o.Throttle=math.saturate(o.Throttle+(k.upArrowKey.isPressed?1:-1)*.52*Time.unscaledDeltaTime);
            else
            {
                double Axis(Key a,Key b)=>(k[a].isPressed?1:0)-(k[b].isPressed?1:0);
                var stick=CloseProbe?new double3(Axis(Key.W,Key.S),Axis(Key.D,Key.A),Axis(Key.E,Key.Q)):default;
                if(stick.Equals(o.Stick)) return false;
                o.Stick=stick;o.Assist=Sas.Manual;
            }
            s.Command(Snapshot,o);
            return true;
        }

        void RocketPose()
        {
            var s=ContactFlight;
            var up=math.normalize(s.Local.Position);
            var east=math.normalizesafe(math.cross(new double3(0,1,0),up),forward);
            var side=east*math.cos(ArcTilt)+math.cross(up,east)*math.sin(ArcTilt);
            var axis=math.mul(math.transpose(Snapshot[earth].Rotation.Axes),s.State.Attitude.c2);
            var target=s.Local.Position+axis*(8.4-s.Motor.Mass.Centre);
            double range=36*Dolly;
            var offset=math.normalize(side+up*CameraPitch)*range;
            offset+=up*math.max(0,1-Ground.SurfaceDistance(target+offset));
            SurveyPose(target+offset,-offset,up,44,range);
        }

        void RocketTrack()
        {
            var p=probes[0];
            var s=p.Physics;
            bool visible=IsMap && Chart.Shows(ChartLayers.Orbits);
            if(p.Arc) p.Arc.gameObject.SetActive(visible);
            if(!visible) return;
            if(p.Prediction==null || !p.Prediction.Matches(s) ||
                math.abs(s.Elapsed-forecastTime)>(s.CanDrift?120:.4))
            {
                p.Prediction=new ProbePrediction(s,Snapshot,Mint);
                forecastTime=s.Elapsed;
                if(!p.Prediction.Ready){if(p.Arc) p.Arc.gameObject.SetActive(false);return;}
                if(p.Ribbon) Destroy(p.Ribbon);
                p.Ribbon=p.Prediction.Ribbon();
                if(!p.Arc) p.Arc=Model("Instantaneous conic",p.Ribbon,p.Ink);
                else p.Arc.GetComponent<MeshFilter>().sharedMesh=p.Ribbon;
            }
            if(!p.Arc) return;
            var inv=Quaternion.Inverse(transform.rotation);
            p.Arc.localPosition=inv*Float((Snapshot[earth].Position-Eye.Global)*RenderScale);
            p.Arc.localRotation=inv;
            p.Arc.localScale=Vector3.one*(float)RenderScale;
            p.Ink.SetFloat("_Progress",s.CanDrift?1:0);
        }

        void RenderRocket()
        {
            RocketTrack();
            var s=ContactFlight;
            satellite.gameObject.SetActive(CloseProbe);
            deck.gameObject.SetActive(false);
            jet.gameObject.SetActive(false);
            if(!CloseProbe) return;
            var world=Snapshot[earth];
            var inv=Quaternion.Inverse(transform.rotation);
            var sun=new StellarLight(Snapshot,s.State.Barycentric.Position);
            var basePoint=s.Working.Position-s.State.Attitude.c2*s.Motor.Mass.Centre;
            var site=math.mul(world.Rotation.Axes,s.Stand);
            var nozzle=inv*Float(world.Position-Eye.Global+basePoint);
            var aligned=Quaternion.Euler(90,0,0);
            float fire=NoJet?0:(float)(s.Thrust/s.Engine.Thrust(0,1));
            void Place(Transform item,double3 pos,Quaternion rotation,bool pad)
            {
                item.localPosition=inv*Float(world.Position-Eye.Global+pos);
                item.localRotation=inv*rotation;
                var paint=item.GetComponent<MeshRenderer>().sharedMaterial;
                var l=Quaternion.Inverse(rotation)*Float(sun.Direction);
                paint.SetVector("_LightDir",new Vector4(l.x,l.y,l.z,(float)sun.Visibility));
                paint.SetVector("_Motor",new Vector4(fire,pad?1:0,(float)math.distance(site,basePoint),(float)s.Elapsed));
            }
            Place(satellite,basePoint,Orient(s.State.Attitude)*aligned,false);
            if(math.distance(site,basePoint)<5000)
            {
                deck.gameObject.SetActive(true);
                Place(deck,site,Orient(math.mul(world.Rotation.Axes,s.Rack))*aligned,true);
            }
            if(fire<=.001f) return;
            jet.gameObject.SetActive(true);
            jet.localPosition=nozzle;
            jet.localRotation=inv*Orient(s.State.Attitude)*Quaternion.Euler(0,180,0);
            jet.GetComponent<MeshRenderer>().sharedMaterial.SetVector("_Burn",
                new Vector4(fire,(float)s.Elapsed,(float)(s.Loads.Air.Pressure/101325),(float)math.distance(site,basePoint)));
        }
    }
}
