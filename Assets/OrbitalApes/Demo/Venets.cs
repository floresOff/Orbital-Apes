using System;
using System.Collections.Generic;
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
        public const double Lon=-95.924657536,Lat=3.800806;
        public static readonly double3 Up=PlanetAtlas.Direction(Lon,Lat);
        static readonly double3 West=math.normalize(math.cross(new double3(0,1,0),Up));
        public static readonly double3x3 Basis=new(West,Up,math.cross(West,Up));
        public readonly double3 Origin;
        public double3 Planet(V p)=>Origin+math.mul(Basis,(double3)(float3)p);
        public double3 Pad=>Planet(Sites[5].At+V.up*.56f);

        public readonly struct Building
        {
            public readonly string Name,Icon,Action;
            public readonly V At,Span;
            public Building(string name,string icon,string action,float x,float z,float w,float h,float d)
            {Name=name;Icon=icon;Action=action;At=new V(x,0,z);Span=new V(w,h,d);}
        }
        public static readonly Building[] Sites={
            new("Цех вертикальной сборки","Warehouse","Осмотр OA-R1",0,0,88,74,56),
            new("Центр управления","RadioTower","Миссии и карта",-131,6,68,31,50),
            new("Научный центр","FlaskConical","Лаборатория",141,-8,55,30,44),
            new("Ангар","Plane","Каталог аппаратов",-61,-116,70,23,48),
            new("Пусковое управление","RadioTower","Готовность и выбор",149,32,36,26,21),
            new("Стартовая А","Rocket","Подготовка OA-R1",228,193,82,46,82),
            new("Стартовая Б","Rocket","Резерв для будущих аппаратов",0,224,82,46,82)
        };
        public readonly Transform Root;
        readonly Transform grounds,dish,truck,pad,gateLeft,gateRight;
        readonly Transform[] buildings=new Transform[Sites.Length];
        readonly BoxCollider[] boxes=new BoxCollider[Sites.Length];
        readonly Material[] paint=new Material[Sites.Length];
        readonly List<UnityEngine.Object> owned=new();
        readonly List<UnityEngine.Object> transient=new();
        readonly Material exterior,interior,vehicle;
        readonly Texture2D texture;
        Transform room,model;
        TextMesh screen;
        public int RoomId {get;private set;}=-1;
        public int Hover {get;set;}=-1;
        public int Colliders=>boxes.Length;
        public float Gate {get;private set;}
        public double SunHeight {get;private set;}
        internal static float Delta=>Time.captureFramerate>0?1f/Time.captureFramerate:Time.unscaledDeltaTime;
        const float Height=1.6f;
        static Transform Group(Transform parent,string label,V p=default)
        {
            var t=new GameObject(label).transform;
            t.SetParent(parent,false);t.localPosition=p;
            return t;
        }
        static MeshRenderer Part(Transform parent,string name,Mesh mesh,Material mat,List<Object> owner,V at=default)
        {
            var t=Group(parent,name,at);
            owner.Add(mesh);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return renderer;
        }
        Material Finish(string shader)
        {
            var m=new Material(Resources.Load<Shader>(shader)){enableInstancing=true};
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
        byte[] skyline=new byte[768*768];
        void Batch(Transform root,Material mat,Action<VenetsMesh> draw)
        {
            var lod=root.gameObject.AddComponent<LODGroup>();
            Renderer Make(bool far)
            {
                var b=new VenetsMesh(far,far?null:skyline,root.localPosition);draw(b);
                var name=far?"Distant":"Detailed";
                return Part(root,name,b.Finish(name),mat,owned);
            }
            lod.SetLODs(new[]{new LOD(.084f,new[]{Make(false)}),new LOD(.002f,new[]{Make(true)})});
            lod.RecalculateBounds();
        }
        public Venets(Transform layer,PlanetAtlas atlas)
        {
            Origin=Up*(PlanetAtlas.ReferenceRadius+atlas.Sample(Up,PlanetAtlas.ReferenceRadius,out _)+Height);
            Root=Group(layer,"Венец");
            grounds=Group(Root,"Аравея · побережье");
            texture=new Texture2D(128,128,TextureFormat.RGBA32,true,true){name="Salt, grain and normal"};
            owned.Add(texture);
            var rng=new System.Random(661);
            var pixels=new Color32[128*128];
            for(int i=0;i<pixels.Length;i++)
                pixels[i]=new Color32((byte)rng.Next(255),(byte)rng.Next(255),
                    (byte)(rng.Next(122)+125*Mathf.PerlinNoise(i%128*.08f,i/128*.08f)),255);
            texture.SetPixels32(pixels);texture.Apply(true,true);
            exterior=Finish("Venets");interior=Finish("Venets");vehicle=Finish("ProbeHull");
            Batch(Group(grounds,"Службы, дороги и пальмы"),exterior,b=>b.Campus());
            // Each cluster is independently culled. Its anchors are shared by both LODs.
            for(int edge=0;edge<4;edge++)
            {
                var plants=new List<(V p,float size)>();
                for(int grove=0;grove<30;grove++)
                {
                    float x=edge<2?(edge==0?-1:1)*rng.Next(357,554):rng.Next(-460,460);
                    float z=edge<2?rng.Next(-347,399):edge==2?rng.Next(371,405):rng.Next(-480,-269);
                    for(int j=0;j<14;j++)
                    {
                        float a=x+rng.Next(-33,34),d=z+rng.Next(-24,25);
                        if(Mathf.Abs(a)<332 && d<356 && d> -238) continue;
                        var u=math.normalize(Planet(new V(a,0,d)));
                        if(atlas.At(u).Landmass!=2) continue;
                        double r=PlanetAtlas.ReferenceRadius+atlas.Sample(u,PlanetAtlas.ReferenceRadius,out _);
                        float ground=(float)math.dot(u*r-Origin,Up);
                        plants.Add((new V(a,ground,d),rng.Next(7,21)));
                    }
                }
                if(plants.Count>0) Batch(Group(grounds,"Прибрежная роща "+edge),exterior,
                    b=>{foreach(var tree in plants) b.Fringe(tree.p,tree.size);});
            }
            for(int i=0;i<Sites.Length;i++)
            {
                var site=Sites[i];
                buildings[i]=Group(grounds,site.Name,site.At);
                boxes[i]=buildings[i].gameObject.AddComponent<BoxCollider>();
                boxes[i].center=V.up*(site.Span.y*.5f);
                boxes[i].size=site.Span;boxes[i].isTrigger=true;
                paint[i]=Finish("Venets");
                Batch(buildings[i],paint[i],b=>b.Exterior(i));
            }
            var shadows=new Texture2D(768,768,TextureFormat.R8,false,true){name="Venets roof heights",wrapMode=TextureWrapMode.Clamp};
            shadows.SetPixelData(skyline,0);shadows.Apply(false,true);skyline=null;
            owned.Add(shadows);
            exterior.SetTexture("_Roofs",shadows);
            for(int i=0;i<Sites.Length;i++)
            {
                paint[i].SetTexture("_Roofs",shadows);
                paint[i].SetVector("_Offset",Sites[i].At);
            }
            var doors=new VenetsMesh();doors.Gate();
            var mesh=doors.Finish("Bi-parting gate");
            gateLeft=Part(buildings[0],"Левая",mesh,exterior,owned).transform;
            gateRight=Group(buildings[0],"Правая");
            gateRight.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            gateRight.gameObject.AddComponent<MeshRenderer>().sharedMaterial=exterior;
            Sign(buildings[3],"03    /    VENETS",new V(0,14,-23),.24f,Color.white);
            Sign(buildings[0],"ORBITAL APES",new V(0,61,-25),.34f,new Color(.03f,.11f,.2f));
            var antenna=new VenetsMesh();antenna.Dish();
            dish=Part(buildings[1],"Канал связи",antenna.Finish("Dish"),exterior,owned,new V(-7,17,1)).transform;
            var car=new VenetsMesh();car.Shuttle();
            truck=Part(grounds,"Транспорт",car.Finish("Van"),exterior,owned).transform;
            pad=Part(buildings[5],"Стол А",ProbeHull.Build(launch:2),vehicle,owned,V.up*.56f).transform;
            var slab=grounds.gameObject.AddComponent<BoxCollider>();
            slab.size=new V(650,3.8f,580);slab.center=new V(0,-2,60);
        }
        public Vector3 Label(int id)=>buildings[id].TransformPoint(V.up*Sites[id].Span.y);
        public int Pick(Ray ray)
        {
            var local=new Ray(Root.InverseTransformPoint(ray.origin),Root.InverseTransformDirection(ray.direction));
            float best=float.MaxValue;int key=-1;
            for(int i=0;i<Sites.Length;i++)
            {
                var bounds=new Bounds(Sites[i].At+boxes[i].center,boxes[i].size);
                if(bounds.IntersectRay(local,out float hit) && hit<best){key=i;best=hit;}
            }
            return key;
        }
        public static float ClearCamera(V p)
        {
            float floor=20;
            if(p.z>140 && p.x< -80 && p.x> -154) floor=49;
            if(p.z>=180 && p.x>90 && p.x<185) floor=26;
            foreach(var s in Sites)
                if(Mathf.Abs(p.x-s.At.x)<s.Span.x*.5f+6 && Mathf.Abs(p.z-s.At.z)<s.Span.z*.5f+6)
                    floor=Mathf.Max(floor,s.Span.y+7);
            return floor;
        }

        public void Enter(int id,bool capsule)
        {
            Exit();
            if(id<0 || id>4) return;
            RoomId=id;
            grounds.gameObject.SetActive(false);
            room=Group(Root,"Интерьер · "+Sites[id].Name,Sites[id].At);
            var b=new VenetsMesh();b.Room(id);
            Part(room,"Зал",b.Finish("Room"),interior,transient);
            if(id==0 || id==3)
            {
                model=Part(room,capsule?"OA-C1":"OA-R1",ProbeHull.Build(launch:capsule?3:1),vehicle,transient,
                    V.up*(capsule?1.69f:.53f)).transform;
            }
            else screen=Sign(room,"",new V(0,5,10.18f),.086f,Color.white);
        }
        public void Readout(string info){if(screen) screen.text=info;}
        public void Exit()
        {
            if(room){room.gameObject.SetActive(false);Object.Destroy(room.gameObject);}
            room=model=null;screen=null;
            foreach(var asset in transient) Object.Destroy(asset);
            transient.Clear();RoomId=-1;
            grounds.gameObject.SetActive(true);
        }
        public void Present(V star,float time,float wind,int selected,bool opening,bool activePad)
        {
            var local=Root.InverseTransformDirection(star);
            SunHeight=local.y;
            var day=new Vector4(star.x,star.y,star.z,local.y);
            void UpdateFinish(Material m,float emphasis,float indoors)
            {
                m.SetVector("_Day",day);
                m.SetVector("_Anim",new Vector4(time,emphasis,indoors,wind));
            }
            UpdateFinish(exterior,0,0);
            UpdateFinish(interior,0,1);
            for(int i=0;i<Sites.Length;i++) UpdateFinish(paint[i],selected==i?.61f:Hover==i?.36f:0,0);
            V l=model?new V(.45f,.8f,-.5f):local;
            vehicle.SetVector("_LightDir",new Vector4(l.x,l.y,l.z,model?1:Mathf.Clamp01(local.y*5)));
            pad.gameObject.SetActive(!activePad);
            Gate=Mathf.MoveTowards(Gate,opening?1:0,Venets.Delta*2.7f);
            gateLeft.localPosition=new V(-5.73f-Gate*10,28,-25.5f);
            gateRight.localPosition=new V(5.73f+Gate*10,28,-25.5f);
            dish.localRotation=Quaternion.Euler(0,time*9,39+wind*3);
            truck.localPosition=new V(-199,.13f,Mathf.PingPong(time*6,408)-154);
        }
        public void Dispose()
        {
            Exit();
            Root.gameObject.SetActive(false);Object.Destroy(Root.gameObject);
            foreach(var item in owned) Object.Destroy(item);
            owned.Clear();
        }
    }
}
