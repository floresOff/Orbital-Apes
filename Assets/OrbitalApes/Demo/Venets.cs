using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Object=UnityEngine.Object;

namespace OrbitalApes.Demo
{
    // Local right points west, forward is seaward (south). Origin is on the raised deck.
    public sealed class Venets : IDisposable
    {
        public const double Lon=VenetsRelief.Lon,Lat=VenetsRelief.Lat;
        public static readonly double3 Up=VenetsRelief.Up;
        public static readonly double3x3 Basis=VenetsRelief.Basis;
        public readonly double3 Origin;
        public double3 Planet(V p)=>Origin+math.mul(Basis,(double3)(float3)p);
        public double3 Pad=>Planet(Sites[5].At+V.up*2.45f);

        // Stand is a body-fixed displacement, not a unit vector. The deck's x/z
        // fingerprint survives the binary64 saves that predate a district flag.
        internal static bool IsPad(double3 stand)
        {
            var local=math.mul(math.transpose(Basis),stand);
            var expected=Sites[5].At;
            return math.distance(local.xz,new double2(expected.x,expected.z))<.001 &&
                math.abs(local.y-PlanetAtlas.ReferenceRadius)<150;
        }

        public readonly struct Building
        {
            public readonly string Name,Icon,Action;
            public readonly V At,Span;
            public Building(string name,string icon,string action,float x,float z,float w,float h,float d)
            {Name=name;Icon=icon;Action=action;At=new V(x,(float)VenetsRelief.Local(x,z),z);Span=new V(w,h,d);}
        }
        public static readonly Building[] Sites={
            new("Цех вертикальной сборки","Warehouse","Сборка аппарата",0,0,88,74,56),
            new("Центр управления","SatelliteDish","Миссии и карта",-132,14,68,31,50),
            new("Научный центр","Atom","Лаборатория",112,-93,55,30,44),
            new("Ангар","Hangar","Каталог аппаратов",-57,-126,70,23,48),
            new("Пусковое управление","RadioTower","Готовность и выбор",174,67,36,26,21),
            new("Стартовая А","LaunchPad","Подготовка OA-R1",316,344,82,46,82),
            new("Стартовая Б","LaunchPad","Резерв для будущих аппаратов",-283,121,82,46,82)
        };
        public readonly Transform Root;
        readonly Transform grounds,dish,truck,pad,gateLeft,gateRight;
        readonly Transform[] buildings=new Transform[Sites.Length];
        readonly BoxCollider[] boxes=new BoxCollider[Sites.Length];
        readonly Material[] paint=new Material[Sites.Length];
        readonly List<UnityEngine.Object> owned=new();
        readonly List<UnityEngine.Object> transient=new();
        readonly Material exterior,grove,interior,vehicle,launchSteel;

        Transform room,model;
        TextMesh screen;
        internal VehicleDisplay Workshop {get;private set;}
        // Add-ons share the site's survey transform, lighting and visibility.
        // Imported meshes are owned by Resources like the original structures.
        GroundService installed;
        GameObject padPlant;
        internal void Install(GroundService services)
        {
            foreach(var spec in PortProject.All)
            {
                var key=spec.Service;
                if((key&services)==0 || (key&installed)!=0)continue;
                int site=spec.Site;
                var mesh=Model("Works"+key);
                var part=Part(buildings[site],spec.Name,mesh,paint[site],null);
                var box=boxes[site];
                var bounds=new Bounds(box.center,box.size);
                bounds.Encapsulate(mesh.bounds);
                box.center=bounds.center;box.size=bounds.size;
                if(key==GroundService.Pad)padPlant=part.gameObject;
                installed|=key;
            }
        }

        public int RoomId {get;private set;}=-1;
        public int Hover {get;set;}=-1;
        public int Colliders=>boxes.Length;
        public float Gate {get;private set;}
        internal V StarLocal {get;private set;}
        public double SunHeight {get;private set;}
        internal static float Delta=>Time.captureFramerate>0?1f/Time.captureFramerate:Time.unscaledDeltaTime;
        readonly VenetsRoads roads=new();
        readonly VenetsForest forest;
        readonly VenetsLight light;
        public readonly VenetsCinematic Cinema;
        readonly Texture2DArray texture;
        internal int Lighting {get=>light.Mode;set=>light.Mode=value;}
        public float MinClearance=>forest.MinClearance;
        public int Population(int index)=>forest.Counts[index];
        internal V AuditCrown=>forest.AuditCrown;
        public int Plants=>forest.Count;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Explicit submissions to the camera. GPU clipping may discard some instances.
        public int SubmittedPlants=>forest.Sent;
        public int ForestSubmissions=>forest.Submissions;
        public int ShadowPlants=>forest.ShadowRoots;
#endif
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        internal string LayoutSignature()=>forest.LayoutSignature();
#endif
        internal static bool RoadDebug
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return Array.IndexOf(Environment.GetCommandLineArgs(),"-oaRoads")>=0;
#else
                return false;
#endif
            }
        }
        public int RoadCount=>roads.Routes.Count;
        public System.ReadOnlySpan<V> Road(int index,out bool viaduct)
        {
            var route=roads.Routes[index];
            viaduct=route.bridge;
            return route.path;
        }
        internal bool PlantsOn=true,ShadowsOn=true,MapsOn=true;
        static Transform Group(Transform parent,string label,V p=default)
        {
            var t=new GameObject(label).transform;
            t.SetParent(parent,false);t.localPosition=p;
            return t;
        }
        static MeshRenderer Part(Transform parent,string name,Mesh mesh,Material mat,List<Object> owner,V at=default)
        {
            var t=Group(parent,name,at);
            owner?.Add(mesh);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return renderer;
        }
        Material Finish(string shader)
        {
            var m=shader=="Venets"?new Material(Resources.Load<Material>("VenetsCanopy")):
                new Material(Resources.Load<Shader>(shader));
            m.enableInstancing=true;
            if(shader=="Venets") m.SetTexture("_Grain",texture);
            owned.Add(m);return m;
        }
        static TextMesh Sign(Transform p,string message,V at,float scale,Color color)
        {
            var text=Group(p,"Sign",at).gameObject.AddComponent<TextMesh>();
            text.font=OaKit.Shared.bold;
            text.fontSize=96;text.characterSize=scale;
            text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;
            text.GetComponent<MeshRenderer>().sharedMaterial=text.font.material;
            text.color=color;text.text=message;
            return text;
        }
        // Survey anchors are shared with the navigation and picking code. The imported meshes
        // live in Resources, so they never join the per-visit disposal list.
        static readonly string[] BuildingAssets={
            "PortHighBay","PortControl","PortScience","PortHangar","PortRange","PortService"
        };

        static Mesh Model(string key)
        {
            var mesh=Resources.Load<Mesh>(key);
            if(!mesh || mesh.vertexCount==0 || mesh.subMeshCount!=1)throw new InvalidOperationException(key);
            return mesh;
        }

        void Batch(Transform root,Material mat,Action<VenetsMesh> draw,Mesh structure=null)
        {
            var lod=root.gameObject.AddComponent<LODGroup>();
            Renderer Make(bool far)
            {
                var b=new VenetsMesh(far);draw(b);
                var name=far?"Distant":"Detailed";
                return Part(root,name,b.Finish(name),mat,owned);
            }
            var detail=structure==null?new Renderer[]{Make(false)}:
                new Renderer[]{Make(false),Part(root,structure.name,structure,mat,null)};
            lod.SetLODs(new[]{new LOD(structure==null?.084f:.028f,detail),new LOD(.002f,new[]{Make(true)})});
            lod.RecalculateBounds();
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public string ConstructionBreakdown {get;}
#endif
        public Venets(Transform layer,PlanetAtlas atlas,Camera lens)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var markers=new List<(string name,double ms)>();
            void Mark(string name){markers.Add((name,timer.Elapsed.TotalMilliseconds));timer.Restart();}
#endif
            Origin=Up*(PlanetAtlas.ReferenceRadius+atlas.Sample(Up,PlanetAtlas.ReferenceRadius,out _));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Mark("origin");
#endif
            Root=Group(layer,"Венец");
            grounds=Group(Root,"Аравея · побережье");
            texture=VenetsLight.Surfaces();
            owned.Add(texture);
            exterior=Finish("Venets");grove=Finish("Venets");grove.SetFloat("_Grove",1);interior=Finish("Venets");vehicle=Finish("ProbeHull");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Mark("surfaces");
#endif
            Batch(Group(grounds,"Береговая магистраль"),exterior,b=>b.Campus(roads,RoadDebug));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Mark("campus");
#endif
            forest=new VenetsForest(roads,owned,lens);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Mark("forest");
#endif
            for(int i=0;i<Sites.Length;i++)
            {
                var site=Sites[i];
                buildings[i]=Group(grounds,site.Name,site.At);
                buildings[i].localRotation=Quaternion.Euler(0,Heading(i),0);
                if(i==3) buildings[i].localScale=HangarScale;
                boxes[i]=buildings[i].gameObject.AddComponent<BoxCollider>();
                var layout=new Bounds(V.up*(site.Span.y*.5f),site.Span);
                var model=i<BuildingAssets.Length?Model(BuildingAssets[i]):null;
                if(model)layout.Encapsulate(model.bounds);
                boxes[i].center=layout.center;
                boxes[i].size=layout.size;boxes[i].isTrigger=true;
                paint[i]=Finish("Venets");
                Batch(buildings[i],paint[i],b=>b.Exterior(i),model);
            }
            var doors=new VenetsMesh();doors.Gate();
            var mesh=doors.Finish("Bi-parting gate");
            gateLeft=Part(buildings[0],"Левая",mesh,exterior,owned).transform;
            gateRight=Group(buildings[0],"Правая");
            gateRight.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            gateRight.gameObject.AddComponent<MeshRenderer>().sharedMaterial=exterior;
            Sign(buildings[3],"03    /    VENETS",new V(0,13.69f,-22.79f),.24f,Color.white);
            Sign(buildings[0],"ORBITAL APES",new V(0,58.4f,-24.99f),.34f,new Color(.03f,.11f,.2f));
            var antenna=new VenetsMesh();antenna.Dish();
            dish=Part(buildings[1],"Канал связи",antenna.Finish("Dish"),exterior,owned,new V(3,17,-10)).transform;
            truck=Part(grounds,"Транспорт",Model("PortTug"),exterior,null).transform;
            launchSteel=Finish("PadSteel");
            pad=Part(buildings[5],"Стол А",new LaunchGantry(null).Build(launchSteel),launchSteel,owned,V.up*2.45f).transform;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Mark("architecture");
#endif
            light=new VenetsLight(grounds,roads);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Mark("light");
#endif
            Cinema=new VenetsCinematic(Root,lens);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Mark("cinema");
            ConstructionBreakdown=string.Join(" · ",markers.ConvertAll(m=>$"{m.name} {m.ms:F1} ms"));
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-oaPort")>=0)
                foreach(var m in markers)Debug.Log($"Venets step {m.name} {m.ms:F4}");
#endif
        }
        internal static readonly V HangarScale=new(.86f,.94f,.94f);
        internal static float Heading(int id)=>id switch{0=>18,1=>-24,2=>-28,3=>21,4=>-16,_=>0};
        public Vector3 Label(int id)=>buildings[id].TransformPoint(V.up*(Sites[id].Span.y*.8f));
        public int Pick(Ray ray)
        {
            var local=new Ray(Root.InverseTransformPoint(ray.origin),Root.InverseTransformDirection(ray.direction));
            float best=float.MaxValue;int key=-1;
            for(int i=0;i<Sites.Length;i++)
            {
                var q=Quaternion.Euler(0,-Heading(i),0);
                var scale=buildings[i].localScale;
                var bounds=new Bounds(V.Scale(boxes[i].center,scale),V.Scale(boxes[i].size,scale));
                if(bounds.IntersectRay(new Ray(q*(local.origin-Sites[i].At),q*local.direction),out float hit) && hit<best){key=i;best=hit;}
            }
            return key;
        }
        // Match the eight groups in Campus.py. Project the ship, not the
        // origin of the apron, onto the depth of each obstacle. Whole groups
        // fade to avoid cutting away a lamp but leaving its stairs in midair.
        static readonly int YardNear=Shader.PropertyToID("_YardNear"),YardFar=Shader.PropertyToID("_YardFar");
        internal void ClearPadView(bool active,V eye,V foot,V tip)
        {
            Vector4 stores=default,poles=default;
            if(active)
            {
                V pad=Sites[5].At;
                eye-=pad;
                V centre=(foot+tip)*.5f-pad;
                V span=(tip-foot)*.5f;
                Vector2 eyeXZ=new(eye.x,eye.z);
                Vector2 delta=new(centre.x-eye.x,centre.z-eye.z);
                float spanXZ=new Vector2(span.x,span.z).magnitude+2.6f;
                float distance=Mathf.Max(.01f,delta.magnitude);
                float Cut(float x,float z,float radius,float height)
                {
                    Vector2 to=new Vector2(x,z)-eyeXZ;
                    float t=Mathf.Clamp01(Vector2.Dot(delta,to)/(distance*distance));
                    float side=(to-t*delta).magnitude-radius-spanXZ*t;
                    // Bound the near and far faces, even looking steeply down.
                    float depth=radius/distance;
                    float low=centre.y-Mathf.Abs(span.y);
                    float altitude=Mathf.Lerp(eye.y,low,low>eye.y?t-depth:t+depth);
                    float gap=Mathf.Max(side,altitude-height);
                    return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,3.8f,gap));
                }
                stores=new Vector4(Cut(-40,20,7.6f,15),Cut(-38,-27,6,12),Cut(39,18,6.6f,13),Cut(37,-27,7.8f,11));
                poles=new Vector4(Cut(-26.8f,-31.6f,3,36),Cut(-26.8f,31.6f,3,36),
                    Cut(26.8f,-31.6f,3,36),Cut(26.8f,31.6f,3,36));
            }
            paint[5].SetVector(YardNear,stores);
            paint[5].SetVector(YardFar,poles);
        }

        public static float ClearCamera(V p)
        {
            float floor=(float)VenetsRelief.Local(p.x,p.z)+20;
            for(int i=0;i<Sites.Length;i++)
            {
                var s=Sites[i];
                var q=Quaternion.Euler(0,-Heading(i),0)*(p-s.At);
                var half=(i==3?V.Scale(s.Span,HangarScale):s.Span)*.5f;
                // Include lean-tos and the short overhang above the doors.
                float gap=Mathf.Max(Mathf.Abs(q.x)-half.x,Mathf.Abs(q.z)-half.z);
                float rise=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,31,gap));
                floor=Mathf.Lerp(floor,Mathf.Max(floor,s.At.y+2*half.y+7),rise);
            }
            return floor;
        }

        // The large, instanced bay extends beyond the graded exterior lot.
        // Its slab must clear the highest adjacent terrace, including the
        // snapped near terrain. Keep the entrance, pad and planet untouched.
        internal static V InteriorOrigin(int id)=>Sites[id].At+(id==0?V.up*16:V.zero);

        VehicleAssets hallKit;
        public void Enter(int id,bool capsule)
        {
            Exit();
            if(id<0 || id>4) return;
            RoomId=id;
            grounds.gameObject.SetActive(false);
            room=Group(Root,"Интерьер · "+Sites[id].Name,InteriorOrigin(id));
            var b=new VenetsMesh();b.Room(id);
            Part(room,"Зал",b.Finish("Room"),interior,transient);
            if(id==0) Workshop=new VehicleDisplay(room,interior);
            else if(id==3)
            {
                hallKit=new VehicleAssets(true);
                if(!capsule)model=Part(room,"OA-R1",ProbeHull.Build(launch:1),vehicle,transient,V.up*.53f).transform;
                var pod=Part(room,"OA-C1",hallKit.MeshFor(ModuleKind.Cabin),hallKit.Paint,null,
                    V.up*(capsule?1.69f:.53f+ZaryaHardware.StackHeight)).transform;
                if(capsule)model=pod;
            }
            else screen=Sign(room,"",new V(0,5,10.18f),.086f,Color.white);
        }
        public void Readout(string info){if(screen) screen.text=info;}
        public void Exit()
        {
            if(room){room.gameObject.SetActive(false);Object.Destroy(room.gameObject);}
            Workshop?.Dispose();Workshop=null;
            hallKit?.Dispose();hallKit=null;
            room=model=null;screen=null;
            foreach(var asset in transient) Object.Destroy(asset);
            transient.Clear();RoomId=-1;
            grounds.gameObject.SetActive(true);
        }
        internal void SyncForest(ChunkScheduler scheduler)
        {
            if(forest.RefreshSupport(scheduler))light.InvalidateForest();
        }
        internal void Illuminate(V direction,Vector4 flux,float radius,SpaceQuality quality,bool atPort)
        {
            Cinema.Apply(Root,forest,Root.InverseTransformDirection(direction),flux,radius,RoomId,quality,atPort);
        }
        public void Present(V star,float time,float wind,int selected,bool opening,bool activePad)
        {
            var local=Root.InverseTransformDirection(star);
            StarLocal=local;SunHeight=local.y;
            var day=new Vector4(star.x,star.y,star.z,local.y);
            void UpdateFinish(Material m,float emphasis,float indoors)
            {
                m.SetVector("_Day",day);
                m.SetVector("_Anim",new Vector4(time,emphasis,indoors,wind));
            }
            UpdateFinish(exterior,0,0);UpdateFinish(grove,0,0);
            UpdateFinish(interior,0,1);
            for(int i=0;i<Sites.Length;i++) UpdateFinish(paint[i],selected==i?.61f:Hover==i?.36f:0,0);
            Workshop?.Kit.Light(Root.TransformDirection(new V(-.52f,.54f,-.67f)));
            V l=model?new V(.45f,.8f,-.5f):local;
            vehicle.SetVector("_LightDir",new Vector4(l.x,l.y,l.z,model?1:Mathf.Clamp01(local.y*5)));
            hallKit?.Light(l.normalized);
            launchSteel.SetVector("_LightDir",new Vector4(local.x,local.y,local.z,1));
            pad.gameObject.SetActive(!activePad);
            if(padPlant)padPlant.SetActive(!activePad);
            Gate=Mathf.MoveTowards(Gate,opening?1:0,Venets.Delta*2.7f);
            gateLeft.localPosition=new V(-5.73f-Gate*10,28,-25.5f);
            gateRight.localPosition=new V(5.73f+Gate*10,28,-25.5f);
            dish.localRotation=Quaternion.Euler(-28,Mathf.Sin(time*.04f)*30,39+wind*3);
            Pose pose=Tender(roads.Routes[1].path,time);
            truck.SetLocalPositionAndRotation(pose.position,pose.rotation);
            Shader.SetGlobalFloat("_PortMaps",MapsOn?1:0);
            bool outside=RoomId<0;
            light.Render(Root,local,PlantsOn && outside?forest:null,exterior,grove,ShadowsOn && outside,
                Cinema,room?room.GetComponentInChildren<MeshFilter>():null,interior);
        }
        // The cab points along -Z in the imported body. Drive in a closed loop
        // using the same clock phase as the dish. No jump at the 86400 s wrap.
        internal static Pose Tender(V[] path,float time)
        {
            const float lane=2.12f,arc=Mathf.PI*lane,seconds=86400;
            int last=path.Length-1;
            var east=path[last]-path[0];
            east.y=0;
            float length=east.magnitude,run=length-12;
            east/=length;
            var side=V.Cross(V.up,east);
            float leg=run+arc;
            int laps=Mathf.RoundToInt(seconds*5.1f/(2*leg));
            double cycles=time*(double)laps/seconds;
            float t=(float)((cycles-Math.Floor(cycles))*(2*leg));
            bool back=t>=leg;
            if(back)t-=leg;
            float fraction=Mathf.Min(t/run,1);
            float station=(6+run*(back?1-fraction:fraction))/length*last;
            int i0=Mathf.Min((int)station,last-1);
            var centre=V.Lerp(path[i0],path[i0+1],station-i0);
            float angle=Mathf.Clamp01((t-run)/arc)*Mathf.PI;
            float hand=back?-1:1;
            var along=(path[i0+1]-path[i0]).normalized;
            var target=centre+hand*lane*(Mathf.Cos(angle)*side+Mathf.Sin(angle)*along)-V.up*.026f;
            var orientation=Quaternion.LookRotation(hand*(Mathf.Sin(angle)*side-Mathf.Cos(angle)*along),V.Cross(along,side));
            return new Pose(target,orientation);
        }

        public void Dispose()
        {
            Exit();
            light.Dispose();Cinema.Dispose();
            Root.gameObject.SetActive(false);Object.Destroy(Root.gameObject);
            foreach(var item in owned) Object.Destroy(item);
            owned.Clear();
        }
    }
}
