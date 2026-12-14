using OrbitalApes.Planets;
using UnityEngine;
using Unity.Mathematics;
using UnityEngine.InputSystem;

namespace OrbitalApes.Demo
{
    [DefaultExecutionOrder(100)]
    public sealed class AtlasGuide : MonoBehaviour
    {
        public static readonly string[] Stops = { "Overview", "EL-A02", "EL-A04", "EL-A03", "EL-A01", "EL-L12", "EL-S02" };
        static readonly double[] Clearance = { 2000000, 1150000, 1200000, 1070000, 1350000, 1070000, 160000 };
        ElyriaCamera rig;
        SurfaceDiagnostics hud;
        Camera view;
        PlanetAtlas Atlas => rig.planet.Atlas;
        int stop, selected;
        public static readonly string[] Regions={"Elun","Eyra","Urai","Anara","Northern Suture","Nivar","Volcanic arc","Venets coast"};
        static readonly double2[] Points={
            new(-148.51,9.42),new(-122.56,-5.64),new(76,-12),new(112.53,-23),
            new(66.55,63.8),new(.42,-71.1),new(-15.27,-5.24),new(-96,4.14)
        };
        public static readonly int[] Clearances={18000,1000,100,10};
        int region=-1, height;
        float survey=-1;
        public static double3 Ray(int index) => PlanetAtlas.Direction(Points[index].x,Points[index].y);
        public void Local(int index,int tier,double? clearance=null)
        {
            elapsed=-1;
            region=index;
            height=tier;
            double alt=clearance??Clearances[tier];
            float tilt=(float)math.lerp(10,38,math.saturate(math.log10(alt/100)/2.25));
            rig.Visit(Ray(index),alt,Regions[index],tilt);
            float azimuth=index switch { 7=>180, 3=>90, 1=>100, 0=>-55, 6=>125, _=>0 };
            rig.transform.rotation=Quaternion.AngleAxis(azimuth,
                (Vector3)(float3)math.normalize(rig.Eye.Global-rig.Body.Global))*rig.transform.rotation;
        }

        // Hold each target so the scheduler can refine before descending.
        void Survey(float time)
        {
            int index=(int)(time/24);
            if (index>=Regions.Length) { survey=-1; return; }
            double phase=time%24/6;
            int tier=(int)phase;
            double t=math.smoothstep(.62,1.0,phase-tier);
            Local(index,tier,math.exp(math.lerp(math.log(Clearances[tier]),
                math.log(Clearances[math.min(3,tier+1)]),t)));
        }
        bool open;
        float elapsed = -1;
        public bool Flying => elapsed>=0;
        Vector2 scroll;
        void Awake()
        {
            rig = GetComponent<ElyriaCamera>();
            view = GetComponent<Camera>();
            hud = GetComponent<SurfaceDiagnostics>();
        }

        public int Find(string id)
        {
            for (int i=0;i<Atlas.sites.Length;i++) if (Atlas.sites[i].id==id) return i;
            throw new System.ArgumentException(id);
        }

        double3 Direction(int index) => index==0 ? PlanetAtlas.Direction(-85,12) : Atlas.sites[Find(Stops[index])].Direction;
        public void Show(int index)
        {
            elapsed = -1;
            stop = index;
            if (stop==0) rig.FramePlanet();
            else
            {
                selected = Find(Stops[index]);
                rig.Visit(Direction(index),Clearance[index],Atlas.sites[selected].name);
            }
        }

        public void Go(int index)
        {
            selected=index;
            elapsed=-1;
            var place=Atlas.sites[index];
            rig.Visit(place.Direction,place.kind=="continent" ? 1200000 : 65000,place.name);
        }

        public void Tour(float seconds)
        {
            int from=(int)(seconds/8);
            if (from>=Stops.Length) { Show(0); return; }
            int next=(from+1)%Stops.Length;
            stop=from;
            double f=math.smoothstep(0d,1d,math.saturate((seconds-8*from-1)/7d));
            var a=Direction(from);
            var b=Direction(next);
            double angle=math.acos(math.clamp(math.dot(a,b),-1,1));
            var ray=math.normalize(math.sin(angle*(1-f))*a+math.sin(angle*f)*b);
            double altitude=math.exp(math.lerp(math.log(Clearance[from]),math.log(Clearance[next]),f));
            rig.Visit(ray,altitude+math.sin(f*math.PI)*500000,"ATLAS TOUR");
        }

        void Update()
        {
            if (!Atlas) return;
            var k=Keyboard.current;
            if (k!=null)
            {
                if (k.yKey.wasPressedThisFrame) survey=survey<0?0:-1;
                if (k.uKey.wasPressedThisFrame) { survey=-1; Local((region+1)%Regions.Length,height); }
                if (k.iKey.wasPressedThisFrame) { survey=-1; Local(math.max(0,region),(height+1)%4); }
                if (k.tKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame || k.pageUpKey.wasPressedThisFrame ||
                    k.pageDownKey.wasPressedThisFrame || k.mKey.wasPressedThisFrame ||
                    k.digit1Key.wasPressedThisFrame || k.digit2Key.wasPressedThisFrame ||
                    k.digit3Key.wasPressedThisFrame || k.digit4Key.wasPressedThisFrame) survey=-1;
                if (k.mKey.wasPressedThisFrame) open=!open;
                if (k.pageDownKey.wasPressedThisFrame) Show((stop+1)%Stops.Length);
                if (k.pageUpKey.wasPressedThisFrame) Show((stop+Stops.Length-1)%Stops.Length);
                if (k.tKey.wasPressedThisFrame) elapsed=Flying?-1:0;
                if (k.escapeKey.wasPressedThisFrame || k.f4Key.wasPressedThisFrame ||
                    k.digit1Key.wasPressedThisFrame || k.digit2Key.wasPressedThisFrame ||
                    k.digit3Key.wasPressedThisFrame || k.digit4Key.wasPressedThisFrame)
                    elapsed=-1;
            }
            if (survey>=0) Survey(survey+=Time.unscaledDeltaTime);
            else if (Flying) Tour(elapsed+=Time.unscaledDeltaTime);
        }

        void OnGUI()
        {
            if (!Atlas || hud.Hidden || (!open && (Flying || stop==0 || rig.Preset!=Atlas.sites[selected].name))) return;
            if (open) DrawList();
            DrawMarker(Atlas.sites[selected]);
        }

        GUIStyle siteLabel,siteButton;
        void DrawList()
        {
            float w=Screen.width-303;
            if(siteLabel==null)
            {
                siteLabel=new GUIStyle(GUI.skin.label){font=OaKit.Shared.medium,normal={textColor=OaTheme.Text}};
                siteButton=new GUIStyle(GUI.skin.button){font=OaKit.Shared.regular,alignment=TextAnchor.MiddleLeft};
                siteButton.normal.textColor=OaTheme.Secondary;
                siteButton.hover.textColor=OaTheme.Focus;
            }
            var panel=new Rect(w,15,288,Screen.height-30);
            GUI.DrawTexture(panel,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,OaTheme.Surface,0,15);
            GUILayout.BeginArea(new Rect(w+9,24,270,Screen.height-48));
            GUILayout.Label("ЭЛИРИЯ    /    M   Закрыть",siteLabel);
            var point=Atlas.sites[selected];
            GUILayout.Label($"{point.name}    {point.latitude:F3}°    {point.longitude:F3}°",siteLabel);
            scroll=GUILayout.BeginScrollView(scroll);
            for (int i=0;i<Atlas.sites.Length;i++)
            {
                var place=Atlas.sites[i];
                if (GUILayout.Button(place.name+"   ·   "+place.kind,siteButton)) Go(i);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawMarker(Landmark point)
        {
            var n=point.Direction;
            var pos=math.mul(ChunkManager.Rotation(rig.planet.transform.rotation),n)*
                (rig.planet.RadiusMetres+Atlas.Elevation(n));
            if (math.dot(pos,rig.Eye.Global-rig.Body.Global-pos)<0) return;
            var pixel=view.WorldToScreenPoint(OrbitalApes.Coordinates.RenderSpace.Local(rig.Body.Global+pos,rig.Space.Origin));
            if (pixel.z>0) GUI.Box(new Rect(pixel.x-85,Screen.height-pixel.y-14,170,28),"◆  "+point.name);
        }
    }
}
