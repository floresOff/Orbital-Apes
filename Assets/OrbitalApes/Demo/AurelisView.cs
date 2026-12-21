using System;
using OrbitalApes.Celestial;
using OrbitalApes.Coordinates;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using Watch = System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public enum ObservatoryMode { System, Inner, Satellites, Focus, Free, Surface, Exploration }

    [DefaultExecutionOrder(200)]
    public sealed partial class AurelisView : MonoBehaviour
    {
        public PlanetSurface elyria;
        public Shader preview;
        public CelestialSnapshot Snapshot { get; private set; }
        public CelestialSystem Catalogue { get; private set; }
        // A seek after Update belongs to the next snapshot, even if rendering is still pending.
        internal ulong FrameSeekVersion { get; private set; }
        internal int FrameRateMultiplier { get; private set; }
        public SimulationClock Clock { get; } =
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            ProbeReview.MakeClock();
#else
            new();
#endif
        public ObservatoryMode Mode { get; private set; }
        public UniversePosition Eye { get; private set; }
        public OrbitalMap Chart { get; } = new();
        public DisplayUnits Units { get; private set; }
        public int Selected { get=>Chart.Selected; private set=>Chart.Selected=value; }
        public int MapParent { get; private set; }
        public bool IsMap => Mode<=ObservatoryMode.Satellites;
        public bool Near => elyria.enabled;
        public int Visible { get; private set; }
        public double EphemerisMs { get; private set; }
        public double ProjectionMs { get; private set; }
        public double SwitchMs { get; private set; }
        public bool Switched { get; private set; }
        public bool Touring => tourStart>=0;
        public double DistanceRadii { get; private set; } = 3.65;
        public string SelectedId => Catalogue[Selected].Id;
        public bool FarVisible(int index) => models[index].gameObject.activeSelf;

        Camera lens;
        UniversePosition home;
        int earth, region, tier=1, display=3;
        float longitude, latitude;
        double speed=200000, tourStart=-1;
        int stage=-1;

        // Only the chart boundary scales. Orbit elements already contain SI distances.
        double InnerLimit => 2*DisplayUnits.Au*Catalogue.PlanetaryOrbitScale;

        void Start()
        {
            useGUILayout=false;
            Catalogue=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            Units=new DisplayUnits(Catalogue);
            lens=GetComponent<Camera>();
            Eye=GetComponent<UniversePosition>();
            home=elyria.GetComponent<UniversePosition>();
            earth=Catalogue.Index("elyria");
            Selected=earth;
            calendar=new SolarCalendar(Catalogue);
            if(elyria.RadiusMetres!=Catalogue[earth].Radius)
                throw new InvalidOperationException("Elyria mesh and ephemeris radii disagree");
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            EclipseReview.Configure(this);
#endif
            CreateVisuals();
            Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,Clock.Now);
            Map(ObservatoryMode.Satellites);
            Chart.Fly(Snapshot,earth,Catalogue[earth].Radius*4.65,false);
            Tick();
            InstallInterface();
        }

        public void Map(ObservatoryMode mode)
        {
            if (mode>ObservatoryMode.Satellites) throw new ArgumentOutOfRangeException();
            if (!IsMap)
            {
                returnMode=Mode;
                returnTarget=Selected;
                returnEye=Eye.Global;
                returnLook=transform.rotation;
            }
            int root=0;
            if (mode==ObservatoryMode.Satellites)
            {
                root=Catalogue[Selected].Parent>0 ? Catalogue[Selected].Parent : Selected;
                if (root==0 || !HasMoons(root)) root=Selected=earth;
            }
            Mode=mode;
            MapParent=root;
            Chart.Fly(Snapshot,root,Fit(root),false);
            ClosePopups();
        }

        ObservatoryMode returnMode=ObservatoryMode.Focus;
        int returnTarget=-1;
        double3 returnEye;
        Quaternion returnLook;
        public double CameraUs { get; private set; }
        public double FocusUs { get; private set; }
        public double ZoomUs { get; private set; }
        public double RenderScale { get; private set; }=1;

        double Fit(int parent)
        {
            double outer=0;
            for(int i=1;i<Catalogue.Count;i++)
                if (Catalogue[i].Parent==parent && (Mode!=ObservatoryMode.Inner || Catalogue[i].Orbit.A<InnerLimit))
                    outer=math.max(outer,Catalogue[i].Orbit.Apoapsis);
            return outer>0 ? outer*2.85 : Catalogue[parent].Radius*4.65;
        }

        public void ToggleMap()
        {
            StopRoute();
            if (IsMap)
            {
                ClosePopups();
                if (returnTarget<0) { Focus(SelectedId); return; }
                Mode=returnMode;
                Selected=returnTarget;
                if (Mode==ObservatoryMode.Free)
                {
                    Eye.Global=returnEye;
                    transform.rotation=returnLook;
                }
                return;
            }
            int body=Selected;
            Map(HasMoons(body) && body!=0 || Catalogue[body].Parent>0 ? ObservatoryMode.Satellites : ObservatoryMode.System);
            Chart.Fly(Snapshot,body,Catalogue[body].Radius*4.65,false);
        }

        public void Approach(int target,bool system=false,bool animate=true)
        {
            CloseProbe=FollowingProbe=false;
            long start=Watch.GetTimestamp();
            StopRoute();
            ClosePopups();
            Selected=target;
            Mode=ObservatoryMode.System;
            double distance=system ? Fit(target) : Catalogue[target].Radius*4.65;
            Chart.Fly(Snapshot,target,distance,animate);
            FocusUs=(Watch.GetTimestamp()-start)*1e6/Watch.Frequency;
        }
        public void InnerMap()
        {
            Approach(0);
            Mode=ObservatoryMode.Inner;
            Chart.Fly(Snapshot,0,Fit(0));
        }

        public void Up()
        {
            int parent=Catalogue[Selected].Parent;
            Approach(math.max(0,parent),true);
        }

        public void ScrollMap(double factor)
        {
            long start=Watch.GetTimestamp();
            Chart.Zoom(factor);
            ZoomUs=(Watch.GetTimestamp()-start)*1e6/Watch.Frequency;
        }

        void PoseMap()
        {
            long start=Watch.GetTimestamp();
            if(FollowingProbe && (!Chart.Following || Chart.Target!=ActiveProbe.Primary)) FollowingProbe=false;
            if(FollowingProbe)
            {
                var trackPoint=probes[choice].Relative.Position;
                FollowOffset=blending?math.lerp(FollowOffset,trackPoint,1-Math.Exp(-Time.unscaledDeltaTime*7)):trackPoint;
                if(math.distance(FollowOffset,trackPoint)<10) blending=false;
            }
            else {FollowOffset=default;blending=false;}
            Chart.TrackedOffset=FollowOffset;
            Chart.Advance(Snapshot,Time.unscaledDeltaTime);
            Eye.Global=Chart.Eye;
            var delta=Eye.Global-home.Global;
            if (math.lengthsq(delta)<math.pow(elyria.RadiusMetres+PlanetAtlas.MaxHeight+500,2))
            {
                var world=Snapshot[earth];
                var local=math.mul(math.transpose(world.Rotation.Axes),math.normalize(delta));
                double minimum=elyria.RadiusMetres+elyria.Atlas.Elevation(local)+400;
                if (math.length(delta)<minimum) Eye.Global=home.Global+minimum*math.normalize(delta);
            }
            transform.rotation=Chart.Attitude;
            int target=Chart.Target;
            int root=Catalogue[target].Parent>0 ? Catalogue[target].Parent : target;
            MapParent=root>0 && Chart.Range<Catalogue[root].Orbit.A*.2 ? root : 0;
            if (Mode!=ObservatoryMode.Inner)
                Mode=MapParent==0 ? ObservatoryMode.System : ObservatoryMode.Satellites;
            CameraUs=(Watch.GetTimestamp()-start)*1e6/Watch.Frequency;
        }

        bool HasMoons(int index)
        {
            for(int i=1;i<Catalogue.Count;i++) if (Catalogue[i].Parent==index) return true;
            return false;
        }

        public void Focus(string id,double radii=3.65)
        {
            CloseProbe=FollowingProbe=false;
            Selected=Catalogue.Index(id);
            Mode=ObservatoryMode.Focus;
            Mounted=false;
            longitude=Selected==earth ? -50 : 0;
            latitude=Selected==earth ? 12 : 0;
            DistanceRadii=Math.Clamp(radii,1.015,10000000);
        }

        public void Surface(int site=0,int height=1)
        {
            if(LabOpen) EndTrial();
            Selected=earth; region=site; tier=height;
            custom=false; SolarZoom=false; Mounted=false; Tracking=0; yaw=0; pitch=-12;
            Mode=ObservatoryMode.Surface;
        }

        public void Free()
        {
            if (IsMap)
            {
                Eye.Global=Snapshot[Selected].Position+new double3(0,0,-3.65*Catalogue[Selected].Radius);
                transform.rotation=Quaternion.identity;
            }
            Mode=ObservatoryMode.Free;
            speed=math.clamp(math.distance(Eye.Global,Snapshot[Selected].Position)*.1,10,1e11);
        }

        double mapDemo=-1;
        int leg;
        public void MapDemo()
        {
            StopRoute();
            ClosePopups();
            mapDemo=Time.realtimeSinceStartupAsDouble;
            leg=-1;
            Clock.Seek(default);
        }

        void AnimateMap()
        {
            int step=(int)((Time.realtimeSinceStartupAsDouble-mapDemo)/4);
            if (step==leg) return;
            leg=step;
            if (step>8) { mapDemo=-1; return; }
            double start=mapDemo;
            int id=step switch {1 or 3=>earth,2=>Catalogue.Index("selena"),4 or 8=>0,
                5=>Catalogue.Index("titanor"),6=>Catalogue.Index("kronos"),7=>earth,_=>0};
            Approach(id,step is not (1 or 2));
            mapDemo=start;
            Clock.SetRate(step switch {0=>1,1=>100,2=>0,3=>-10000,4=>1000000,8=>1,_=>10000});
        }

        public void StartTour()
        {
            sequence=-1;
            mapDemo=-1;
            tourStart=Time.realtimeSinceStartupAsDouble;
            stage=-1;
            Clock.Seek(default);
            Tour(0);
        }

        public void Tour(int step)
        {
            if (step==stage) return;
            stage=step;
            switch(step)
            {
                case 0: Selected=earth; Map(ObservatoryMode.System); Clock.SetRate(1); break;
                case 1: Clock.SetRate(1000000); Map(ObservatoryMode.Inner); break;
                case 2: Focus("elyria"); Clock.SetRate(100); break;
                case 3: Map(ObservatoryMode.Satellites); Clock.SetRate(10000); break;
                case 4: Clock.Reverse(); break;
                case 5: Focus("selena"); break;
                case 6: Focus("phobris"); break;
                case 7: Focus("titanor"); Clock.SetRate(10000); break;
                case 8: Map(ObservatoryMode.Satellites); break;
                case 9: Focus("kronos"); break;
                case 10: Map(ObservatoryMode.Satellites); break;
                default: Map(ObservatoryMode.System); Clock.SetRate(1); tourStart=-1; break;
            }
        }

        void Update()
        {
            PrepareArchive();
            if (mapDemo>=0)
            {
                AnimateMap();
                if (!Chart.Moving) Chart.Rotate(Time.unscaledDeltaTime*8,0);
            }
            if (Touring) Tour((int)((Time.realtimeSinceStartupAsDouble-tourStart)/4));
            AdvanceShow();
            InputControls();
            ReleaseHiddenStick();
            Tick();
        }

        public void ResetSurvey()
        {
            tourStart=-1;
            Clock.Seek(default);
            Clock.SetRate(1);
            Selected=earth;
            Map(ObservatoryMode.System);
        }

        partial void ReviewCamera();

        void Tick()
        {
            long start=Watch.GetTimestamp();
            var instant=FlightTime(Clock.Now);
            FrameSeekVersion=Clock.SeekVersion;
            FrameRateMultiplier=Clock.Rate;
            if (Snapshot==null || !Snapshot.Instant.Equals(instant))
                Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,instant);
            if(LabOpen) StepProbes();
            if(fieldKit!=null)StepSuit();
            if(duties.enabled!=0)StepCrew();
            CheckAchievements();
            CheckProgramReturn();
            AdvanceFeel();
            long projection=Watch.GetTimestamp();
            EphemerisMs=(projection-start)*1000d/Watch.Frequency;
            var world=Snapshot[earth];
            home.Global=world.Position;
            elyria.BodyAxes=world.Rotation.Axes;
            home.transform.rotation=Orient(world.Rotation.Axes);
            SolarUs=0;
            var target=Snapshot[Selected];
            lens.orthographic=false;
            CameraUs=0;
            lens.fieldOfView=48;
            lens.nearClipPlane=.15f;
            lens.farClipPlane=500000000;
            if (IsMap)
            {
                PoseMap();
            }
            else if (Mode==ObservatoryMode.Focus)
            {
                var ray=PlanetAtlas.Direction(longitude,latitude);
                if (Mounted) ray=math.mul(target.Rotation.Axes,ray);
                Eye.Global=target.Position+ray*(DistanceRadii*target.Body.Radius);
                transform.rotation=Quaternion.LookRotation(Float(-ray),Mounted ? Float(target.Rotation.Axes.c1) : Vector3.up);
                lens.nearClipPlane=(float)Math.Min(50000,(DistanceRadii-1)*target.Body.Radius*.015);
            }
            if (Mode!=ObservatoryMode.Surface)
            {
                if(Mode==ObservatoryMode.Exploration && !LabOpen)
                {
                    long stamp=Watch.GetTimestamp();
                    SurveyPose();
                    CameraUs=(Watch.GetTimestamp()-stamp)*1e6/Watch.Frequency;
                }
                if(CloseProbe) ClosePose();
                if(AtCenter) PortPose();
                ReviewCamera();
                Eye.Origin.Synchronize();
            }
            double d=math.distance(Eye.Global,home.Global)/elyria.RadiusMetres;
            bool detail=Mode==ObservatoryMode.Surface || (IsMap ? d<(Near?12:9) && Chart.Shows(ChartLayers.Bodies) : d<(Near?135:110));
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            if(EclipseReview.Control=="noTree") detail=false;
#endif
            RenderScale=IsMap && !detail ? 1000/Chart.Range : 1;
            if (IsMap)
            {
                float extent=(float)(Chart.Range*RenderScale);
                lens.nearClipPlane=(float)(RenderScale*math.min(Chart.Range*.0002,math.max(10,(Chart.Range-Catalogue[Chart.Target].Radius)*.05)));
                lens.farClipPlane=extent*4096;
            }
            // The campus meshes and their support must use exactly the same
            // visibility test, also after returning from the map fully zoomed out.
            bool localLaunch=Center!=null && LaunchLab && CloseProbe &&
                math.lengthsq(world.Position-Eye.Global+math.mul(world.Rotation.Axes,Center.Origin))<5000*5000;
            elyria.SetVenetsView(detail && (AtCenter || localLaunch));
            Switched=Near!=detail;
            SwitchMs=0;
            if (Switched)
            {
                long t=Watch.GetTimestamp();
                elyria.enabled=detail;
                if (detail) elyria.Chunks.Diagnostics(display,false,false);
                SwitchMs=(Watch.GetTimestamp()-t)*1000d/Watch.Frequency;
            }
            // An incoming surface view needs the full atlas view, created by OnEnable.
            if (Mode==ObservatoryMode.Surface)
            {
                long solar=Watch.GetTimestamp();
                ObserveSite(world);
                SolarUs=(Watch.GetTimestamp()-solar)*1e6/Watch.Frequency;
                PlaceObserver(world);
                ReviewCamera();
                Eye.Origin.Synchronize();
            }
            ProjectVisuals();
            RenderProbes();
            if(LaunchLab)PresentSuit();
            DrawPort(localLaunch);
            if (IsMap) ProjectPins(); else MarkerUs=0;
            ProjectionMs=(Watch.GetTimestamp()-projection)*1000d/Watch.Frequency;
        }

        void InputControls()
        {
            var k=Keyboard.current;
            if(Outside){PilotInput(k,Mouse.current);return;}
            if(groupPanel?.Writing==true)
            {
                if(k?.escapeKey.wasPressedThisFrame==true)groupPanel.Select(groupPanel.Number);
                return;
            }
            if(groupPanel!=null && BayTyping())return;
            if(FlightToolInput(k,Mouse.current) || BayWindowInput(k,Mouse.current))return;
            if(k==null)
            {
                if(!overlay && AtCenter && !stageDesk && !scienceOpen && !planningScience)
                    PortInput(null);
                else if(!overlay && !AtCenter && !stageDesk && !scienceOpen && !planningScience &&
                    CloseProbe && !ProbeFilm && Mouse.current!=null)
                {
                    PartInput(null,Mouse.current);
                    ProbeCameraInput(Mouse.current);
                    if(LaunchLab && !WatchingSection)PilotAxes(null);
                }
                return;
            }
            if(planningScience && !overlay)
            {
                if(k.escapeKey.wasPressedThisFrame)SciencePlan(false);
                return;
            }
            if(scienceOpen && !overlay){ScienceInput(k);return;}
            if(stageDesk && !overlay){DeskInput(k);return;}
            if (PartInput(k,Mouse.current))return;
            if (WindowInput(k)) return;
            if(AtCenter){PortInput(k);return;}
            if(LaunchLab && k.escapeKey.wasPressedThisFrame)
            {
                if(IsMap)WatchProbe();else FlightMenu();
                return;
            }
            if(Center!=null && k.escapeKey.wasPressedThisFrame){ReturnToPort();return;}
            if (k.escapeKey.wasPressedThisFrame) { StopRoute(); Chart.Interrupt(); GUIFocusReset=true; ClosePopups(); }
            if(k.escapeKey.wasPressedThisFrame) { Navigator?.Stop(); inputSurvey=false; }
            if (editing || inputSurvey) return;
            if(k.f12Key.wasPressedThisFrame){if(LaunchLab)RequestRestart();else RunLaunch();return;}
            if(LaunchLab && Center!=null && (k.f9Key.wasPressedThisFrame || k.f10Key.wasPressedThisFrame || k.f11Key.wasPressedThisFrame))
            {FlightMessage("Сначала выйди из полёта в космодром");return;}
            if(LaunchLab && CloseProbe && Mouse.current!=null && !ProbeFilm)ProbeCameraInput(Mouse.current);
            if(LaunchLab && RocketInput(k)) return;
            if(k.f11Key.wasPressedThisFrame)
            {
                RunAir(AirLab?(AirTrial)(((int)AirCase+1)%7):AirTrial.Fall);
                return;
            }
            if(AirLab && k.tabKey.wasPressedThisFrame){choice=(choice+1)%probes.Length;return;}
            if(k.f6Key.wasPressedThisFrame && !LabOpen)
            {
                if(Exploring) Focus("elyria"); else Explore();
                return;
            }
            if(k.f10Key.wasPressedThisFrame)
            {
                RunLanding(GroundTrial?(LandingTest)(((int)Landing+1)%7):LandingTest.Drop);
                return;
            }
            if(k.f9Key.wasPressedThisFrame)
            {
                if(LabOpen) EndTrial(); else RunTrial(Trial.Circle);
                return;
            }
            if(LabOpen)
            {
                if(k.escapeKey.wasPressedThisFrame){EndTrial();return;}
                if(k.mKey.wasPressedThisFrame){if(CloseProbe) CentreTrial();else WatchProbe();return;}
                if((LaunchLab || !GroundTrial) && k.fKey.wasPressedThisFrame){ChooseProbe(choice,true);return;}
                if(k.tKey.wasPressedThisFrame) return;
                if(k.tabKey.wasPressedThisFrame && ProbeCount>1)
                {ChooseProbe((choice+1)%ProbeCount,FollowingProbe);return;}
                if(!LaunchLab && CloseProbe && Mouse.current!=null && !ProbeFilm)ProbeCameraInput(Mouse.current);
            }
            if (k.f7Key.wasPressedThisFrame) NextRenderQuality(true);
            if (k.f8Key.wasPressedThisFrame) NextRenderQuality(false);
            if (k.bKey.wasPressedThisFrame && Mode==ObservatoryMode.Focus) Mounted=!Mounted;
            if (k.lKey.wasPressedThisFrame && Mode==ObservatoryMode.Surface) Tracking=(Tracking+1)%4;
            if ((!Exploring && k.spaceKey.wasPressedThisFrame) || (Exploring && k.pKey.wasPressedThisFrame)) ToggleClockControl();
            if (k.commaKey.wasPressedThisFrame) StepClockControl(-1);
            if (k.periodKey.wasPressedThisFrame) StepClockControl(1);
            if (!LaunchLab && k.rKey.wasPressedThisFrame) Clock.Reverse();
            if (k.digit1Key.wasPressedThisFrame) Clock.SetRate(1);
            if (k.tKey.wasPressedThisFrame) { if (IsMap) MapDemo(); else StartTour(); }
            if (k.mKey.wasPressedThisFrame) {ToggleMap();return;}
            if (IsMap && k.tabKey.wasPressedThisFrame)
                Approach((Selected+(k.shiftKey.isPressed?Catalogue.Count-1:1))%Catalogue.Count);
            if (IsMap && k.homeKey.wasPressedThisFrame) Approach(0,true);
            if (IsMap && k.backspaceKey.wasPressedThisFrame) Up();
            if (IsMap && k.cKey.wasPressedThisFrame) CentreOnSelected(false);
            if (IsMap && k.yKey.wasPressedThisFrame)
            {
                if (Selected!=Chart.Target) Approach(Selected,HasMoons(Selected));
                else CentreOnSelected(!Chart.Following);
            }
            if (k.fKey.wasPressedThisFrame) { if (IsMap) Approach(Selected); else Focus(SelectedId); }
            if (k.hKey.wasPressedThisFrame) hide=!hide;
            if(Exploring) {SurveyInput(k,Mouse.current);return;}
            if (Near && k.pKey.wasPressedThisFrame)
                elyria.SetDetail(elyria.Mode,1,1,(TerrainStyle)(((int)elyria.Style+1)%5));
            if (Mode==ObservatoryMode.Surface)
            {
                if (k.uKey.wasPressedThisFrame) Surface((region+1)%AtlasGuide.Regions.Length,tier);
                if (k.iKey.wasPressedThisFrame) tier=(tier+1)%4;
                if (k.gKey.wasPressedThisFrame) elyria.Chunks.Diagnostics(display=display==7 ? 3 : display+1,false,false);
                if (k.vKey.wasPressedThisFrame)
                {
                    elyria.SetDetail((DetailMode)(((int)elyria.Mode+1)%3),1,1,elyria.Style);
                    elyria.Chunks.Diagnostics(display,false,false);
                }
            }
            var m=Mouse.current;
            if (m==null) return;
            double wheel=m.scroll.y.ReadValue();
            var delta=m.rightButton.isPressed ? m.delta.ReadValue()*.18f : Vector2.zero;
            if (Mode==ObservatoryMode.Surface && delta!=Vector2.zero)
            {
                Tracking=0;
                yaw+=delta.x;
                pitch=Mathf.Clamp(pitch+delta.y,-89,89);
            }
            if (IsMap)
            {
                float unit=UiScale;
                var pointer=m.position.ReadValue();
                var ui=new Vector2(pointer.x,Screen.height-pointer.y)/unit;
                bool usePaintedPick=wheel!=0 && !hide && displayedFrame>=0 && Time.frameCount-displayedFrame<=1;
                if (hide || ChartArea(usePaintedPick ? displayedPointer : ui))
                {
                    if (wheel!=0 || delta!=Vector2.zero || m.middleButton.isPressed) StopRoute();
                    if (wheel!=0)
                    {
                        if (Mode==ObservatoryMode.Inner) Mode=ObservatoryMode.System;
                        bool native=InputSystem.settings.scrollDeltaBehavior==
                            InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                            Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer;
                        Chart.Wheel(Snapshot,OrbitalMap.Notches(wheel,native,k.shiftKey.isPressed,k.ctrlKey.isPressed),
                            usePaintedPick ? displayedHit : HitBody(pointer));
                    }
                    if (m.rightButton.isPressed) Chart.Rotate(delta.x,-delta.y);
                    if (m.middleButton.isPressed)
                        Chart.Pan((double2)(float2)m.delta.ReadValue()/Screen.height);
                }
                return;
            }
            double scale=Math.Exp(-.0016*math.clamp(wheel,-500,500));
            if(CloseProbe) return;
            if (Mode==ObservatoryMode.Focus)
            {
                DistanceRadii=math.clamp(DistanceRadii*scale,1.015,10000000);
                latitude=math.clamp(latitude+delta.y,-89,89);
                longitude-=delta.x;
            }
            if (Mode!=ObservatoryMode.Free) return;
            speed=math.clamp(speed/scale,1,1e12);
            transform.rotation=Quaternion.AngleAxis(delta.x,Vector3.up)*transform.rotation*
                Quaternion.AngleAxis(-delta.y,Vector3.right);
            int Axis(Key a,Key b) => (k[a].isPressed?1:0)-(k[b].isPressed?1:0);
            var offset=transform.rotation*new Vector3(Axis(Key.D,Key.A),Axis(Key.E,Key.Q),Axis(Key.W,Key.S));
            Eye.Global+=(double3)(float3)offset*(speed*Time.unscaledDeltaTime);
        }

        void OnDestroy()
        {
            ReleaseDevice();
            loading?.Dispose();
            ReleasePort();
            StopVoice();
            homeMovie.Stop();
            Parade.Stop();
            if(ui!=null && ui.Root) Destroy(ui.Root.gameObject);
            if (elyria && nearAtlas)
            {
                elyria.enabled=false;
                elyria.BodyAxes=null;
            }
            if(researchRelief)Destroy(researchRelief);
            if(surveyAtlas) Destroy(surveyAtlas);
            ReleaseProbes();
            ReleaseVisuals();
        }
    }
}
