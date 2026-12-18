#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        // Intersect the actual stitched triangles, independently of the height sampler.
        static double FoundationHeight(PlanetChunk patch,double3 radial,double radius,
            Vector3[] positions=null,int[] triangles=null)
        {
            var origin=patch.Centre-radial*radius;
            positions??=patch.Mesh.vertices;
            triangles??=patch.Mesh.triangles;
            double3 Vertex(int i)=>origin+(double3)(float3)positions[triangles[i]];
            for(int i=0;i<triangles.Length;i+=3)
            {
                double3 p=Vertex(i),u=Vertex(i+1)-p,v=Vertex(i+2)-p;
                var normal=math.cross(u,v);
                double denominator=math.dot(normal,radial);
                if(math.abs(denominator)<1e-10)continue;
                double height=math.dot(normal,p)/denominator;
                var hit=radial*height-p;
                double s=math.dot(math.cross(hit,v),normal)/math.lengthsq(normal);
                double t=math.dot(math.cross(u,hit),normal)/math.lengthsq(normal);
                if(s>=-1e-6 && t>=-1e-6 && s+t<=1.000001)return height;
            }
            Assert.Fail("No resident surface at "+patch.Key);
            return double.NaN;
        }

        void CheckFoundations()
        {
            var surface=view.elyria;
            var scheduler=surface.Scheduler;
            Assert.IsNotNull(scheduler);
            var tree=scheduler.Tree;
            Assert.AreEqual(tree.Leaves,surface.Chunks.Count);
            Assert.LessOrEqual(tree.Leaves,scheduler.Settings.maxActive);
            Assert.LessOrEqual(scheduler.GeometryMiB,scheduler.Settings.memoryMiB);
            foreach(var node in tree.Nodes)
            {
                if(!node.Leaf)continue;
                var chunk=surface.Chunks.Find(node.Key);
                Assert.IsNotNull(chunk);
                int seam=tree.StitchMask(node);
                for(int e=0;e<4;e++)
                {
                    if((seam&(1<<e))==0)continue;
                    var coarse=tree.Find(node.Key.Neighbour((ChunkEdge)e).Parent);
                    Assert.IsTrue(coarse!=null && coarse.Leaf,"Neighbour differs by more than one level");
                }
            }

            double worst=0;
            foreach(var site in Venets.Sites)
            {
                var ray=math.normalize(view.Center.Planet(site.At));
                var key=ChunkKey.Locate(ray,0,out _);
                for(int level=1;level<=scheduler.Settings.maxLevel;level++)
                {
                    var child=ChunkKey.Locate(ray,level,out _);
                    if(tree.Find(child)==null)break;
                    key=child;
                }
                Assert.GreaterOrEqual(key.Level,12,site.Name);
                double actual=FoundationHeight(surface.Chunks.Find(key),ray,surface.RadiusMetres);
                double target=surface.Atlas.Sample(ray,surface.RadiusMetres,out _);
                worst=math.max(worst,math.abs(actual-target));
                Assert.AreEqual(target,actual,.12,site.Name);
            }
            Debug.Log($"OA district: {scheduler.BootstrapLeaves} seed leaves, {scheduler.BootstrapMs:F1} ms, "+
                $"{tree.Leaves} live, {scheduler.GeometryMiB:F2} MiB geometry budget, max foundation error {worst:F5} m");
        }

        [UnityTest] public IEnumerator PortArrivalHasResidentTerrainThroughMapAndRooms()
        {
            CheckFoundations();
            yield return InterfaceReview("PortGround",1);
            view.PortOrbit(154,18,464,view.PortState.target);
            for(int i=0;i<12;i++)yield return null;
            CheckFoundations();
            view.Overview();
            view.SelectFacility(1);view.EnterFacility();view.CompleteTransition();yield return null;
            view.PortBack();view.CompleteTransition();yield return null;
            CheckFoundations();
            view.PortMap();yield return null;
            Assert.IsTrue(view.IsMap);
            view.ReturnToPort();yield return null;
            Assert.IsTrue(view.AtCenter);
            CheckFoundations();
            view.Overview();yield return null;
            yield return InterfaceReview("PortBack",10);
        }

        static void CheckPortButtons()
        {
            var buildings=Object.FindObjectsByType<Button>().Single(b=>b.name=="Здания");
            CheckPointerAccess(buildings.GetComponentInParent<Canvas>().transform);
        }

        [UnityTest] public IEnumerator PortArrivalOffersWorkshopAndScienceWithoutHotkeys()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.Overview();yield return null;
            yield return InterfaceReview("PortGuide",7);
            CheckPortButtons();
            foreach(int site in new[]{0,1,2,3,5})
                Assert.True(FlightLabel(Venets.Sites[site].Name),Venets.Sites[site].Name);
            Assert.True(FlightLabel("Пауза"));
            Tap("Время");yield return null;
            Assert.False(view.Clock.Paused);
            Tap("Время");yield return null;
            Assert.True(view.Clock.Paused);
            Tap("Скрыть метки");yield return null;
            Assert.False(FlightLabel("Ангар"));
            Tap("Показать метки");yield return null;
            Tap("Здания");yield return InterfaceReview("PortList",2);
            CheckPortButtons();
            Tap("Стартовая Б");yield return null;
            Assert.AreEqual(6,view.PortState.selected);
            Assert.False(Object.FindObjectsByType<Button>().Single(b=>b.name=="Закрыто").IsInteractable());
            CheckPortButtons();
            Tap("X");yield return null;
            yield return InterfaceReview("PortReturn",10);
            Tap("Цех вертикальной сборки");yield return null;
            yield return InterfaceReview("PortWarehouse",10);
            Assert.AreEqual(0,view.PortState.selected);
            CheckPortButtons();
            Tap("X");yield return null;
            Tap("Наука");yield return null;
            Assert.True(view.ScienceOpen);
            Tap("ArrowLeft");yield return null;
            Assert.IsFalse(view.ScienceOpen);
            Tap("Карта");yield return null;
            Assert.True(view.IsMap);
            Tap("Назад в «Венец»");yield return null;
            Assert.True(view.AtCenter);
            Tap("Собрать аппарат");view.CompleteTransition();yield return null;
            Assert.AreEqual(AurelisView.Place.Assembly,view.PortState.mode);
            Assert.NotNull(view.Workbench);
            Assert.IsFalse(view.LaunchLab);
        }

        [UnityTest] public IEnumerator PortArrivalKeepsBothTrafficLanesAboveTerrain()
        {
            view.Overview();
            var surface=view.elyria;
            var scheduler=surface.Scheduler;
            var tree=scheduler.Tree;
            var geometry=new System.Collections.Generic.Dictionary<ChunkKey,(Vector3[],int[])>();
            int samples=0,hidden=0;
            foreach(var route in VenetsPlan.Roads)
            {
                double worst=double.NegativeInfinity;
                var position=Vector3.zero;
                int low=99;
                // Match the road vertices, including crossfall on both lanes.
                for(int i=1;i<route.Nodes.Length;i+=6)
                for(int lane=-1;lane<=1;lane++)
                {
                    var p=route.Nodes[i];
                    var forward=route.Nodes[math.min(route.Nodes.Length-1,i+1)]-route.Nodes[i-1];
                    float offset=lane*route.Width*.28f;
                    p.y+=.36f-(p.x*p.x+p.z*p.z)/2400000-math.abs(offset)*route.Crossfall;
                    p+=Vector3.Cross(Vector3.up,forward).normalized*offset;
                    if(route.Use==VenetsPlan.Type.Access)p.y-=.045f;
                    if(route.Use==VenetsPlan.Type.Haul)p.y+=.025f;
                    var deck=view.Center.Planet(p);
                    var ray=math.normalize(deck);
                    var key=ChunkKey.Locate(ray,0,out _);
                    for(int level=1;level<=scheduler.Settings.maxLevel;level++)
                    {
                        var child=ChunkKey.Locate(ray,level,out _);
                        if(tree.Find(child)==null)break;
                        key=child;
                    }
                    low=math.min(low,key.Level);
                    var radius=surface.RadiusMetres;
                    var patch=surface.Chunks.Find(key);
                    if(!geometry.TryGetValue(key,out var data))
                        geometry.Add(key,data=(patch.Mesh.vertices,patch.Mesh.triangles));
                    double height=FoundationHeight(patch,ray,radius,data.Item1,data.Item2);
                    double rise=height-(math.length(deck)-radius);
                    if(rise>worst){worst=rise;position=p;}
                    if(rise>0)hidden++;
                    samples++;
                }
                Debug.Log($"OA street {route.Name} L{low} min gap {-worst:F3} m at {position.x:F1}/{position.z:F1}");
            }
            Debug.Log($"OA street total {samples} points, invisible {hidden}");
            Assert.Greater(samples,800);
            Assert.AreEqual(0,hidden,"Ground rose through a marked traffic lane");
            yield return null;
        }

        [UnityTest] public IEnumerator PortArrivalRetainsFlightWithLargeType()
        {
            yield return BoardSpectrum();
            var flight=view.ContactFlight;
            var payload=view.Payload;
            var at=view.Snapshot.Instant;
            var charge=payload.Bus.Charge;
            Assert.NotNull(flight);
            Assert.True(view.CloseProbe);
            view.ReturnToPort();
            view.Overview();
            void Set(string key,object value)=>typeof(AurelisView).GetField(key,
                System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(view,value);
            Set("uiScale",1.1f);Set("bigText",true);Set("compact",false);
            view.FocusInterface=false;
            yield return InterfaceReview("PortActive",10);
            Assert.True(Object.FindObjectsByType<Text>().Any(t=>t.text.Contains("Спектр-03")));
            CheckPortButtons();
            Tap("Здания");yield return null;
            Tap("Научный центр");yield return InterfaceReview("PortScience",9);
            CheckPortButtons();
            Tap("Камера");yield return null;
            CheckPortButtons();
            Tap("X");yield return null;
            Assert.AreEqual(2,view.PortState.selected);
            Tap("Здания");yield return null;
            Tap("X");yield return null;
            Assert.AreEqual(2,view.PortState.selected);
            Tap("Войти");view.CompleteTransition();yield return InterfaceReview("PortObservatory",5);
            Assert.IsTrue(view.InRoom);
            var active=Object.FindObjectsByType<Button>().Single(x=>x.name=="К аппарату");
            CheckPointerAccess(active.GetComponentInParent<Canvas>().transform);
            Tap("К аппарату");yield return null;
            Assert.True(view.CloseProbe);
            Assert.True(view.Clock.Paused);
            Assert.AreSame(flight,view.ContactFlight);
            Assert.AreSame(payload,view.Payload);
            Assert.AreEqual(charge,view.Payload.Bus.Charge,1e-8);
            Assert.AreEqual(at,view.Snapshot.Instant);
            Assert.False(view.AtCenter);
            Assert.True(FlightLabel("Спектр-03"));
        }

        [UnityTest] public IEnumerator PortArrivalSupportsZoomedFlightAfterSystemMap()
        {
            yield return BoardSpectrum();
            var active=view.ContactFlight;
            var at=view.Snapshot.Instant;
            double distance=math.distance(view.ActiveProbe.Barycentric.Position,view.Eye.Global);
            view.Dolly*=(float)(2600/distance);
            float saved=view.Dolly;
            yield return null;
            Assert.IsTrue(view.Center.Root.gameObject.activeSelf);
            Assert.That(Vector3.Distance(view.Center.Root.position,view.transform.position),Is.InRange(1500f,4800f));
            Tap("Map");yield return null;
            view.Map(ObservatoryMode.System);yield return null;
            Assert.True(view.IsMap);
            Assert.False(view.Near);
            Tap("К ракете    M");yield return null;
            Assert.IsTrue(view.Center.Root.gameObject.activeSelf);
            Assert.AreSame(active,view.ContactFlight);
            Assert.AreEqual(saved,view.Dolly);
            Assert.AreEqual(at,view.Snapshot.Instant);
            CheckFoundations();
            yield return InterfaceReview("PortHighFlight",2);
        }

        [UnityTest] public IEnumerator PortArrivalSeparatesCameraGesturesFromBuildingSelection()
        {
            view.FocusInterface=true;
            view.Overview();
            yield return null;
            var mouse=InputSystem.AddDevice<Mouse>();
            var lens=view.GetComponent<Camera>();
            bool native=InputSystem.settings.scrollDeltaBehavior==
                InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer;
            void Move(Vector2 at,ushort keys=0,Vector2 delta=default,float wheel=0)=>
                InputSystem.QueueStateEvent(mouse,new MouseState{position=at,delta=delta,buttons=keys,
                    scroll=new Vector2(0,native?120*wheel:wheel)});
            try
            {
                Vector2 a=lens.WorldToScreenPoint(view.Center.Root.TransformPoint(Vector3.up*35));
                var b=a+new Vector2(Screen.width*.16f,-Screen.height*.12f);
                var state=view.PortState;
                float zoom=state.distance,heading=state.heading,tilt=state.elevation;
                Move(a);yield return null;
                Move(a,wheel:-1);yield return null;yield return null;
                Assert.Greater(state.distance,zoom*1.14f);
                Move(a,wheel:1);yield return null;yield return null;
                Assert.AreEqual(zoom,state.distance,.01f);
                Move(a,1);yield return null;
                Move(b,1,b-a);yield return null;
                Move(a,1,a-b);yield return null;
                Move(a);yield return null;
                Assert.AreEqual(-1,state.selected);
                Move(a,2);yield return null;
                Move(b,2,b-a);yield return null;
                Move(b);yield return null;
                Assert.Greater(math.abs(Mathf.DeltaAngle(heading,state.heading)),18);
                Assert.Greater(state.elevation,tilt+8);
                var original=state.target;
                Move(a,4);yield return null;
                Move(b,4,b-a);yield return null;
                Move(b);yield return null;
                Assert.Greater(Vector3.Distance(original,state.target),15);
                Tap("LocateFixed");yield return null;
                Assert.AreEqual(zoom,state.distance,.01);
                Assert.AreEqual(heading,state.heading,.01);
                Tap("Камера");yield return InterfaceReview("PortCamera",6);
                CheckPortButtons();
                var rect=(RectTransform)GameObject.Find("Дальше").transform;
                Vector2 over=rect.TransformPoint(rect.rect.center);
                Move(over,wheel:1);yield return null;
                Move(over,2);yield return null;
                Move(b,2,b-over);yield return null;
                Move(b);yield return null;
                Assert.AreEqual(heading,state.heading,.01);
                Assert.AreEqual(zoom,state.distance,.01);
                Tap("Дальше");yield return null;
                Assert.Greater(state.distance,zoom);
                Tap("Сверху");
                // Pin visibility depends on the interpolated view, including
                // CI runs where the optional screenshot settling wait is off.
                double end=Time.realtimeSinceStartupAsDouble+3;
                do{yield return null;}while(lens.fieldOfView<47 && Time.realtimeSinceStartupAsDouble<end);
                Assert.Greater(lens.fieldOfView,46);
                yield return InterfaceReview("PortPlan",5);
                Assert.Greater(state.elevation,80);
                Assert.IsTrue(FlightLabel("Стартовая А"));
                Assert.IsTrue(FlightLabel("Ангар"));
                CheckPortButtons();
                Assert.IsTrue(view.Clock.Paused);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }
    }
}
#endif
