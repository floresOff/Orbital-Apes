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
        Transform deck,jet,proposed;
        double proposalTime,proposalHeight;
        bool recoveryMission;
        public void RunRecoveryMission()
        {
            Clock.SetRate(0);
            Clock.Seek(default);
            Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,default);
            RunLaunch();
            AutoLaunch();
            returnPeri=20000;
            recoveryMission=true;
        }
        internal bool NoJet;
        internal string LaunchCaption;
        public double DeckSetupMs {get;private set;}
        double forecastTime;

        void ReleaseLaunch()
        {
            programTicket=null;
            passStop=null;plottedOrbit=null;
            duties=default;crewWork=0;
            retryRefundAt=0;
            ReleaseSuit();
            ReleaseFlightActions();
            ReleaseFlightTools();
            ReleaseCabin();
            void Free(Transform item)
            {
                if(!item) return;
                Destroy(item.GetComponent<MeshRenderer>().sharedMaterial);
                Destroy(item.GetComponent<MeshFilter>().sharedMesh);
                Destroy(item.gameObject);
            }
            if(collar)
            {
                Destroy(collar.GetComponent<MeshFilter>().sharedMesh);
                collar=null; // Child of the C1, shares its material.
            }
            for(int i=0;i<rig.Length;i++){Free(rig[i]);rig[i]=null;}
            System.Array.Clear(returnMeshes,0,returnMeshes.Length);
            recoveryGlow=0;
            aimedVersion=0;
            ReleasePayload();
            ClearDiscard();
            flightKit?.Dispose();flightKit=null;
            recoveryMission=false;
            Free(proposed);proposed=null;
            extraJets.Clear();
            Free(deck);Free(jet);Free(wash);wash=null;
            deck=jet=null;
            LaunchCaption=null;
        }

        public void RunLaunch()
        {
            if(Center!=null)
            {
                ReleaseProbes();
                PortState.selected=5;
                PortLaunch();return;
            }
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

        void StartRocket(ProbeFlight sim,SciencePayload restored=null,string name=null,ActionDeck bindings=null,CrewSchedule saved=default)
        {
            flightActions=bindings??sim.Vehicle?.NewActions()??new ActionDeck();
            BeginCrew(sim,saved);
            flightName=string.IsNullOrWhiteSpace(name)?null:name.Trim().Replace('\n',' ').Replace('\r',' ');
            if(flightName?.Length>24)flightName=flightName.Substring(0,24);
            DefaultInstruments(!FocusInterface);
            steeringByMouse=false;
            // A loaded flight can have the same topology but a new simulator and telemetry.
            uiDirty=true;
            manualSpeedReference=false;
            flightToast=null;cameraLearned=false;cameraHintUntil=Time.unscaledTimeAsDouble+9;
            Experiment=Trial.Landing;
            stagingLocked=false;
            Payload=restored??CreatePayload(sim,Snapshot,Ground);
            flightNote=null;autoReference=MultiCheck=false;
            choice=0;reference=earth;
            LandingSite=sim.Rack.c2;
            forward=sim.Rack.c0;
            probes=new[]{new Track{Physics=sim,Position=sim.State.Barycentric.Position,Caption=sim.Launch.Id,
                Ink=TrackPaint(Mint,2.1f),Tint=Mint}};
            var shader=Resources.Load<Shader>("ProbeHull");
            if(sim.Vehicle==null)
            {
                hardware=ProbeHull.Build(launch:1);
                hull=new Material(shader);
            }
            else
            {
                displayedStage=sim.StageIndex;
                flightKit=new VehicleAssets(false);
                hardware=flightKit.Combine(sim.Stack.Installed,sim.Stack.AxisOrigin,flight:true,controls:Payload,mechanisms:sim.Stack);
                hull=new Material(flightKit.Paint);
            }
            satellite=Model(sim.Launch.Id,hardware,hull);
            PrepareCabin(sim);
            var stand=new Material(Resources.Load<Shader>("PadSteel"));
            var rigging=new LaunchGantry(hardware.bounds,flightKit,sim.Stack);
            deck=Model("East platform",rigging.Build(stand),stand);
            PrepareEffects();
            forecastTime=-1;
            heading=0;tilt=72;routeRange=4300000;
            WatchProbe();
            FrameFlight();
            probeSelected=true;
        }

        public void AutoLaunch()
        {
            var s=ContactFlight;
            if(Outside || !LaunchLab || s==null || s.Wrecked || s.Recovery.Phase!=ReturnPhase.None || s.Motor.Released)return;
            if(!AllowStageInput())return;
            var o=s.Orders;
            o.Ignition=o.Clamp=false;
            o.Throttle=1;
            if(s.Motor.Fuel<=0 || s.Engine.Thrust(s.Loads.Air.Pressure,1)<=s.Weight ||
                math.dot(s.AirState.Axes.c2,math.normalize(s.Working.Position))<.995)
            {flightNote="Проверь опору, запас топлива и тягу";return;}
            flightNote=null;
            s.Command(Snapshot,o,LaunchPhase.Climb);
            Clock.SetRate(1);
        }

        bool RocketInput(Keyboard k)
        {
            if(GroupKeys(k))return true;
            if(CloseProbe && SectionInput(k))return true;
            if(ContactFlight.Wrecked || CloseProbe && WatchingSection)return false;
            if(Payload!=null && k.nKey.wasPressedThisFrame){OpenScience(false);return true;}
            if(CloseProbe && k.cKey.wasPressedThisFrame){CycleShot();return true;}
            if(ContactFlight.Vehicle!=null)
            {
                if(k.ctrlKey.isPressed && k.spaceKey.wasPressedThisFrame){ToggleClockControl();return true;}
                if(k.altKey.isPressed && k.lKey.wasPressedThisFrame){ToggleStagingLock();return true;}
                if(k.tKey.wasPressedThisFrame && !IsMap){OpenStageDesk(true);return true;}
                if(k.jKey.wasPressedThisFrame && k.shiftKey.isPressed){TriggerStage(true);return true;}
                if(k.jKey.wasPressedThisFrame || !IsMap && CloseProbe && k.spaceKey.wasPressedThisFrame && !k.ctrlKey.isPressed)
                {
                    AdvanceSequence();
                    return true;
                }
                if(ContactFlight.Motor.Waiting && k.zKey.wasPressedThisFrame){AdvanceSequence();return true;}
            }
            if(k.bKey.wasPressedThisFrame){StartReturn();return true;}
            if(ContactFlight.Recovery.Phase!=ReturnPhase.None) return false;
            if(k.enterKey.wasPressedThisFrame){AutoLaunch();return true;}
            var s=ContactFlight;
            var o=s.Orders;
            if(k.xKey.wasPressedThisFrame) o.Ignition=false;
            else if(k.zKey.wasPressedThisFrame)
            {
                if(!s.Motor.Released && !AllowStageInput())return true;
                o.Ignition=true;
                if(!s.Motor.Released)Clock.SetRate(1);
            }
            else if(k.tabKey.wasPressedThisFrame && !IsMap)
            {
                CycleSteering();
                return true;
            }
            else if(k.upArrowKey.isPressed || k.downArrowKey.isPressed)
                o.Throttle=math.saturate(o.Throttle+(k.upArrowKey.isPressed?1:-1)*.52*Time.unscaledDeltaTime);
            else return PilotAxes(k);
            s.Command(Snapshot,o);
            return true;
        }

        bool PilotAxes(Keyboard k)
        {
            var s=ContactFlight;
            if(s.Wrecked || s.Recovery.Phase!=ReturnPhase.None)return false;
            var o=s.Orders;
            double Axis(Key a,Key b)=>(k[a].isPressed?1:0)-(k[b].isPressed?1:0);
            var stick=CloseProbe && k!=null?new double3(Axis(Key.W,Key.S),Axis(Key.D,Key.A),Axis(Key.E,Key.Q)):default;
            steeringByMouse=CloseProbe && flightStick && flightStick.isActiveAndEnabled &&
                flightStick.Enabled() && flightStick.Demand!=Vector3.zero && !hide;
            if(steeringByMouse)stick=(double3)(float3)flightStick.Demand;
            if(stick.Equals(o.Stick))return false;
            o.Stick=stick;
            if(!stick.Equals(default(double3)))o.Assist=Sas.Manual;
            s.Command(Snapshot,o);
            return true;
        }

        double returnPeri=20000;
        public void StartReturn()
        {
            if(!ContactFlight.CanRecover){flightNote="Возвращаемая кабина отсутствует";return;}
            if(ContactFlight.BeginReturn(Snapshot,returnPeri)){recoveryMission=false;Clock.SetRate(1);}
            else flightNote="Нужна замкнутая орбита и запас топлива";
        }

        void RocketPose()
        {
            var s=ContactFlight;
            if(Outside){WalkCamera();return;}
            if(SectionPose(s))return;
            var up=math.normalize(s.Local.Position);
            var east=math.normalizesafe(math.cross(new double3(0,1,0),up),forward);
            var side=east*math.cos(ArcTilt)+math.cross(up,east)*math.sin(ArcTilt);
            var axis=math.mul(math.transpose(Snapshot[earth].Rotation.Axes),s.State.Attitude.c2);
            var target=s.Local.Position+axis*((s.Stack?.Height*.5??8.4)-s.Motor.Mass.Centre);
            double range=(s.Stack!=null?math.max(10,s.Stack.Height*1.94):36)*Dolly;
            if(Payload?.Bus.ArraySpan>0)range=math.max(range,(10+12*Payload.Bus.ArraySpan)*Dolly);
            var state=s.Recovery;
            if(state.Detached)
            {
                double canopy=math.max(state.Main.Fill,state.Drogue.Fill*.21);
                if(state.ImpactImpulse>0) canopy*=1-math.smoothstep(0,1.2,state.Timer-state.ImpactTime);
                target=s.Local.Position+up*canopy*11*math.saturate((Dolly-.2)/.8);
                range=(7+(s.Vehicle!=null?54:45)*canopy)*Dolly;
                if(s.Vehicle!=null)
                {
                    // Frame the cabin above its low buoyancy centre after the lines collapse.
                    target+=axis*(.96*(1-canopy));
                    range+=1.35*(1-canopy)*Dolly;
                }
            }
            var offset=math.normalize(side+up*CameraPitch)*range;
            if(!baseline && !IsMap) FollowShot(s,axis,up,ref target,ref range,ref offset);
            bool focused=PartPose(s,ref target,ref offset,ref range,out var partUp);
            if(!focused && !baseline)FrameAboveGround(up,side,ref target,ref offset);
            offset+=up*math.max(0,1-Ground.SurfaceDistance(target+offset));
            SurveyPose(target+offset,-offset,focused?partUp:up,44,range);
        }

        void RocketTrack()
        {
            var p=probes[0];
            var s=p.Physics;
            bool visible=IsMap && Chart.Shows(ChartLayers.Orbits);
            if(p.Arc) p.Arc.gameObject.SetActive(visible);
            bool preview=visible && s.CanRecover && s.CanDrift && s.Recovery.Phase==ReturnPhase.None;
            if(proposed) proposed.gameObject.SetActive(preview);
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
            if(!preview) return;
            if(!proposed || math.abs(s.Elapsed-proposalTime)>2 || proposalHeight!=returnPeri)
            {
                var f=new ReturnForecast(s,Snapshot[earth].Body,returnPeri,ForecastLevel.Ballistic);
                if(!(f.EntryTime>0 && double.IsFinite(f.EntryTime))) return;
                var amber=new Color(1,.63f,.25f);
                var path=new ProbePrediction(s,Snapshot,amber,f.EntryTime,proposal:f.Arc);
                if(!path.Ready) return;
                if(!proposed) proposed=Model("Planned to gas boundary",path.Ribbon(),TrackPaint(amber,1.8f));
                else
                {
                    var filter=proposed.GetComponent<MeshFilter>();
                    Destroy(filter.sharedMesh);
                    filter.sharedMesh=path.Ribbon();
                }
                proposalTime=s.Elapsed;
                proposalHeight=returnPeri;
            }
            proposed.localPosition=p.Arc.localPosition;
            proposed.localRotation=p.Arc.localRotation;
            proposed.localScale=p.Arc.localScale;
        }

        void RenderRocket()
        {
            RocketTrack();
            UpdateHatch(ContactFlight);
            var s=ContactFlight;
            if(flightKit!=null)
            {
                AimFixtures(s);
                PresentStages(s);
                if(!s.Wrecked)RenderPanels(s.Stack);
            }
            satellite.gameObject.SetActive(CloseProbe && !s.Wrecked && !s.Recovery.Detached);
            foreach(var item in rig) if(item && (!CloseProbe || s.Wrecked || !s.Recovery.Detached)) item.gameObject.SetActive(false);
            deck.gameObject.SetActive(false);
            jet.gameObject.SetActive(false);
            if(wash) wash.gameObject.SetActive(false);
            if(!CloseProbe || s.Wrecked) return;
            if(s.Recovery.Detached){RenderC1(s);return;}
            var world=Snapshot[earth];
            var inv=Quaternion.Inverse(transform.rotation);
            var sun=new StellarLight(Snapshot,s.State.Barycentric.Position);
            var basePoint=s.Working.Position-s.State.Attitude.c2*s.Motor.Mass.Centre;
            var site=math.mul(world.Rotation.Axes,s.Stand);
            var nozzle=inv*Float(world.Position-Eye.Global+basePoint);
            var aligned=Quaternion.Euler(90,0,0);
            float fire=NoJet || s.Thrust<=0?0:(float)(s.Thrust/s.Engine.Thrust(0,1));
            void Place(Transform item,double3 pos,Quaternion rotation,bool pad)
            {
                item.localPosition=inv*Float(world.Position-Eye.Global+pos);
                item.localRotation=inv*rotation;
                var paint=item.GetComponent<MeshRenderer>().sharedMaterial;
                var l=Quaternion.Inverse(rotation)*Float(sun.Direction);
                paint.SetVector("_LightDir",new Vector4(l.x,l.y,l.z,(float)sun.Visibility));
                float offset=(float)math.distance(site,basePoint);
                paint.SetVector("_Motor",new Vector4(fire,pad?1:0,offset,(float)s.Elapsed));
                if(pad)paint.SetVector("_Arms",LaunchGantry.Arms((float)s.Motor.Spool,offset));
            }
            Place(satellite,basePoint,Orient(s.State.Attitude)*aligned,false);
            if(flightKit!=null)
            {
                var worldLight=Float(sun.Direction);
                hull.SetVector("_LightDir",new Vector4(worldLight.x,worldLight.y,worldLight.z,(float)sun.Visibility));
                flightKit.Light(worldLight,(float)sun.Visibility);
            }
            else stockKit.Light(Float(sun.Direction),(float)sun.Visibility);
            PlaceCabin(s,stockKit?.Paint??hull);
            if(math.distance(site,basePoint)<5000)
            {
                deck.gameObject.SetActive(true);
                Place(deck,site,Orient(math.mul(world.Rotation.Axes,s.Rack))*aligned,true);
            }
            if(!baseline) PadEffects(s,site,basePoint,fire);
            if(fire<=.001f) return;
            jet.gameObject.SetActive(true);
            jet.localPosition=nozzle;
            jet.localRotation=inv*Orient(s.State.Attitude)*Quaternion.Euler(0,180,0);
            if(s.Vehicle!=null)ProjectJets(s.Stack,s.Motor);
            if(baseline) jet.GetComponent<MeshRenderer>().sharedMaterial.SetVector("_Burn",
                new Vector4(fire,(float)s.Elapsed,(float)(s.Loads.Air.Pressure/101325),(float)math.distance(site,basePoint)));
        }
    }
}
