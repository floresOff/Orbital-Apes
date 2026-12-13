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
    public enum ObservatoryMode { System, Inner, Satellites, Focus, Free, Surface }

    [DefaultExecutionOrder(200)]
    public sealed partial class AurelisView : MonoBehaviour
    {
        public PlanetSurface elyria;
        public Shader preview;
        public CelestialSnapshot Snapshot { get; private set; }
        public CelestialSystem Catalogue { get; private set; }
        public SimulationClock Clock { get; } = new();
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
            CreateVisuals();
            Map(ObservatoryMode.System);
            Tick();
        }

        public void Map(ObservatoryMode mode)
        {
            if (mode>ObservatoryMode.Satellites) throw new ArgumentOutOfRangeException();
            MapParent=0;
            if (mode==ObservatoryMode.Satellites)
            {
                MapParent=Catalogue[Selected].Parent>0 ? Catalogue[Selected].Parent : Selected;
                if (MapParent==0 || !HasMoons(MapParent)) MapParent=Selected=earth;
            }
            Mode=mode;
            double range=0;
            for(int i=1;i<Catalogue.Count;i++)
                if (i!=MapParent && InChart(i)) range=Math.Max(range,Catalogue[i].Orbit.Apoapsis);
            Chart.Reset(Catalogue,MapParent,range*1.33);
            if (!InChart(Selected))
            {
                int parent=Catalogue[Selected].Parent;
                Selected=parent>0 && InChart(parent) ? parent : MapParent;
            }
            BuildPaths();
        }

        bool HasMoons(int index)
        {
            for(int i=1;i<Catalogue.Count;i++) if (Catalogue[i].Parent==index) return true;
            return false;
        }

        bool InChart(int i) => i==MapParent || (Catalogue[i].Parent==MapParent &&
            (Mode!=ObservatoryMode.Inner || Catalogue[i].Orbit.A<InnerLimit));

        public void Focus(string id,double radii=3.65)
        {
            Selected=Catalogue.Index(id);
            Mode=ObservatoryMode.Focus;
            Mounted=false;
            longitude=Selected==earth ? -50 : 0;
            latitude=Selected==earth ? 12 : 0;
            DistanceRadii=Math.Clamp(radii,1.015,10000000);
        }

        public void Surface(int site=0,int height=1)
        {
            Selected=earth; region=site; tier=height;
            custom=false; Mounted=false; Tracking=0; yaw=0; pitch=-12;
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

        public void StartTour()
        {
            sequence=-1;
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
            if (Touring) Tour((int)((Time.realtimeSinceStartupAsDouble-tourStart)/4));
            AdvanceShow();
            InputControls();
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

        void Tick()
        {
            long start=Watch.GetTimestamp();
            var instant=Clock.Now;
            if (Snapshot==null || !Snapshot.Instant.Equals(instant))
                Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,instant);
            long projection=Watch.GetTimestamp();
            EphemerisMs=(projection-start)*1000d/Watch.Frequency;
            var world=Snapshot[earth];
            home.Global=world.Position;
            elyria.BodyAxes=world.Rotation.Axes;
            home.transform.rotation=Orient(world.Rotation.Axes);
            SolarUs=0;
            var target=Snapshot[Selected];
            lens.orthographic=IsMap;
            lens.orthographicSize=500;
            lens.fieldOfView=48;
            lens.nearClipPlane=IsMap ? 1 : .15f;
            lens.farClipPlane=IsMap ? 2500 : 500000000;
            if (IsMap)
            {
                Eye.Global=Snapshot[MapParent].Position;
                transform.rotation=Quaternion.identity;
            }
            else if (Mode==ObservatoryMode.Focus)
            {
                var ray=PlanetAtlas.Direction(longitude,latitude);
                if (Mounted) ray=math.mul(target.Rotation.Axes,ray);
                Eye.Global=target.Position+ray*(DistanceRadii*target.Body.Radius);
                transform.rotation=Quaternion.LookRotation(Float(-ray),Mounted ? Float(target.Rotation.Axes.c1) : Vector3.up);
                lens.nearClipPlane=(float)Math.Min(50000,(DistanceRadii-1)*target.Body.Radius*.015);
            }
            if (Mode!=ObservatoryMode.Surface) Eye.Origin.Synchronize();
            double d=math.distance(Eye.Global,home.Global)/elyria.RadiusMetres;
            bool detail=Mode==ObservatoryMode.Surface || (!IsMap && d<(Near?135:110));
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
                Eye.Origin.Synchronize();
            }
            ProjectVisuals();
            ProjectionMs=(Watch.GetTimestamp()-projection)*1000d/Watch.Frequency;
        }

        void InputControls()
        {
            var k=Keyboard.current;
            if (k==null) return;
            if (k.escapeKey.wasPressedThisFrame) { sequence=-1; tourStart=-1; GUIFocusReset=true; }
            if (editing) return;
            if (k.bKey.wasPressedThisFrame && Mode==ObservatoryMode.Focus) Mounted=!Mounted;
            if (k.lKey.wasPressedThisFrame && Mode==ObservatoryMode.Surface) Tracking=(Tracking+1)%4;
            if (k.spaceKey.wasPressedThisFrame) Clock.Toggle();
            if (k.commaKey.wasPressedThisFrame) Clock.Step(-1);
            if (k.periodKey.wasPressedThisFrame) Clock.Step(1);
            if (k.rKey.wasPressedThisFrame) Clock.Reverse();
            if (k.digit1Key.wasPressedThisFrame) Clock.SetRate(1);
            if (k.tKey.wasPressedThisFrame) StartTour();
            if (k.mKey.wasPressedThisFrame) { StopRoute(); Map(ObservatoryMode.System); }
            if (IsMap && k.cKey.wasPressedThisFrame) CentreOnSelected(false);
            if (IsMap && k.yKey.wasPressedThisFrame) CentreOnSelected(!Chart.Following);
            if (k.fKey.wasPressedThisFrame) Focus(SelectedId);
            if (k.hKey.wasPressedThisFrame) hide=!hide;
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
            double scale=Math.Exp(-.0016*math.clamp(m.scroll.y.ReadValue(),-500,500));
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
                if (hide || ChartArea(ui))
                {
                    if (scale!=1) Chart.Zoom(scale,(double2)(float2)((pointer-new Vector2(Screen.width,Screen.height)*.5f)*1000/Screen.height));
                    if (m.rightButton.isPressed || m.middleButton.isPressed)
                        Chart.Pan((double2)(float2)m.delta.ReadValue()*(1000d/Screen.height));
                }
                return;
            }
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
            if (elyria && nearAtlas)
            {
                elyria.enabled=false;
                elyria.BodyAxes=null;
            }
            ReleaseVisuals();
        }
    }
}
