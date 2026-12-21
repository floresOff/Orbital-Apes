using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using OrbitalApes.Celestial;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed partial class VehicleAssets : IDisposable
    {
        readonly Dictionary<ModuleKind,Mesh> meshes=new(),adapters=new();
        readonly Dictionary<ModuleKind,RenderTexture> icons=new();
        readonly Texture2D grain;
        Mesh legIcon;
        public readonly Material Paint;
        readonly MaterialPropertyBlock block=new();
        static readonly int Highlight=Shader.PropertyToID("_Selected");
        static readonly int Key=Shader.PropertyToID("_LightDir");

        public VehicleAssets(bool studio)
        {
            Paint=new Material(Resources.Load<Shader>("Vehicle")){name=studio?"Цех • покрытие":"Полёт • покрытие"};
            grain=Finish();
            Paint.SetTexture("_ToolFinish",grain);
            Paint.SetTexture("_Monogram",OaKit.Shared.Art("Brand/OrbitalApes").texture);
            Paint.SetFloat("_Studio",studio?1:0);
        }

        static Texture2D Finish()
        {
            const int size=128;
            var map=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name="Прокат • нормали",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear};
            var texels=new Color32[size*size];
            var rng=new System.Random(1406);
            var heights=new float[texels.Length];
            for(int y=0;y<size;y++)
            {
                float groove=(float)rng.NextDouble()*.24f;
                for(int x=0;x<size;x++)
                    heights[y*size+x]=.28f+groove+(float)rng.NextDouble()*.18f;
            }
            float H(int x,int y)=>heights[(y&127)*size+(x&127)];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                var n=new V(H(x-1,y)-H(x+1,y),H(x,y-1)-H(x,y+1),1).normalized;
                texels[y*size+x]=new Color(.5f+n.x*.5f,.5f+n.y*.5f,H(x,y),1);
            }
            map.SetPixels32(texels);map.Apply(true,true);
            return map;
        }

        public Mesh MeshFor(ModuleKind k)
        {
            if(!meshes.TryGetValue(k,out var mesh)) meshes[k]=mesh=VehicleTooling.Create(PartSpec.Get(k));
            return mesh;
        }

        Mesh Fitted(VehiclePart p,IEnumerable<VehiclePart> assembly)
        {
            if(p.Leaf!=null)return Skin(p.Leaf);
            var motor=p.ShroudedMotor(assembly);
            if(motor==null)return MeshFor(p.kind);
            if(!adapters.TryGetValue(motor.kind,out var fitted))
                adapters.Add(motor.kind,fitted=VehicleTooling.Create(p.Spec,motor.Spec));
            return fitted;
        }

        public Mesh ForDrawing(VehiclePart p,VehicleDrawing drawing)=>Fitted(p,drawing.parts);

        public RenderTexture Icon(PartSpec spec)
        {
            if(icons.TryGetValue(spec.Kind,out var output) && output.IsCreated())return output;
            if(!output)
                icons[spec.Kind]=output=new RenderTexture(144,144,24,RenderTextureFormat.ARGB32)
                    {name=spec.Name+" • каталог",useMipMap=true,autoGenerateMips=false};
            output.Create();
            var mesh=MeshFor(spec.Kind);
            if(spec.Kind==ModuleKind.LandingLeg)mesh=legIcon?legIcon:legIcon=ZaryaHardware.Folded(true);
            // A stable, almost frontal elevation makes the actual mating diameter
            // readable. Project the mesh bounds once, including offset rail hardware.
            bool cover=spec.Kind==ModuleKind.Fairing;
            bool small=spec.SkinMount;
            float pitch=spec.Kind==ModuleKind.Shield?-27:spec.Motor?6:small?15:spec.Height<spec.Radius?18:6;
            var angle=Quaternion.Euler(pitch,spec.Kind==ModuleKind.Cabin?63:small?29:7,0);
            var bounds=mesh.bounds;
            var inverse=Quaternion.Inverse(angle);
            float Project(V axis)
            {
                V q=inverse*axis;
                return V.Dot(bounds.extents,new V(Mathf.Abs(q.x),Mathf.Abs(q.y),Mathf.Abs(q.z)));
            }
            float scale=Mathf.Max(.01f,Mathf.Max(Project(V.right),Project(V.up))*1.035f);
            if(cover){scale=2.36f;angle=Quaternion.Euler(12,9,0);}
            var projection=GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-scale,scale,-scale,scale,.1f,38),true);
            using var cmd=new CommandBuffer{name="Образец • "+spec.Code};
            cmd.SetRenderTarget(output);
            cmd.ClearRenderTarget(true,true,Color.clear);
            block.Clear();
            block.SetVector(Key,new Vector4(-.44f,.56f,-.7f,1));
            block.SetFloat("_Preview",1);
            block.SetMatrix("_IconProjection",projection);
            if(cover)
            {
                // A bare ring reads as a separator at catalogue scale. Show
                // the default N2 body with both spring-loaded panels ajar.
                var deck=new VehiclePart{id=1,kind=spec.Kind,rotation=Quaternion.identity};
                var shell=new FairingProfile(deck,new[]{deck});
                V shift=V.down*(shell.Height*.5f);
                cmd.DrawMesh(mesh,Matrix4x4.TRS(angle*shift,angle,V.one),Paint,0,0,block);
                foreach(var leaf in shell.Leaves)
                {
                    var q=leaf.rotation*Quaternion.AngleAxis(-13,V.forward);
                    var t=shift+leaf.position+leaf.rotation*V.right*.36f;
                    cmd.DrawMesh(Skin(leaf.Leaf),Matrix4x4.TRS(angle*t,angle*q,V.one),Paint,0,0,block);
                }
            }
            else cmd.DrawMesh(mesh,Matrix4x4.TRS(angle*(-bounds.center),angle,V.one),Paint,0,0,block);
            cmd.GenerateMips(output);
            Graphics.ExecuteCommandBuffer(cmd);
            return output;
        }

        public Mesh InFlight(VehiclePart p,IEnumerable<VehiclePart> assembly)=>
            p.kind==ModuleKind.Reflector?TelescopeHardware.Source():
            p.kind==ModuleKind.SolarWing?SolarHardware.Source():Fitted(p,assembly);

        public Mesh Combine(IEnumerable<VehiclePart> parts,V origin,IEnumerable<VehiclePart> original=null,bool flight=false,SciencePayload controls=null,VehicleStage mechanisms=null)
        {
            int crew=mechanisms?.Parts.FirstOrDefault(v=>v.kind==ModuleKind.Cabin)?.id??0;
            var cabin=crew==0?null:ZaryaHardware.Source("C1");
            var shoe=mechanisms?.Landing.Parts.Count>0?ZaryaHardware.Source("G2"):null;
            var set=parts.Select(p=>new CombineInstance{mesh=p.id==crew && cabin?cabin:
                shoe && p.kind==ModuleKind.LandingLeg && mechanisms.Landing.Index(p.id)>=0?shoe:p.Spec.Lamp && controls?.Lamp(p.id) is { } lamp?
                AimLamp(p.kind,lamp.Pitch):flight?InFlight(p,original??parts):Fitted(p,original??parts),
                transform=Matrix4x4.TRS(p.position-origin,p.rotation,V.one)}).ToArray();
            var mesh=new Mesh{name="Венец • сборка",indexFormat=IndexFormat.UInt32};
            mesh.CombineMeshes(set);
            return mesh;
        }
        // Collapse the last accepted pose once when a stage is dropped. It
        // has no actuators or separate renderers on a powerless fragment.
        public Mesh Detached(LooseSection part,IEnumerable<VehiclePart> original,SciencePayload lab)
        {
            var set=new List<CombineInstance>(part.Parts.Count);
            void Add(Mesh source,Matrix4x4 at)=>set.Add(new CombineInstance{mesh=source,transform=at});
            foreach(var p in part.Parts)
            {
                var place=Matrix4x4.TRS(p.position-part.Origin,p.rotation,V.one);
                if(p.kind==ModuleKind.SolarWing && lab?.DetachedWing(p.id) is { } w)
                {
                    Add(SolarHardware.Source(),place);
                    var root=place*Matrix4x4.Rotate(Quaternion.AngleAxis((float)w.Roll*Mathf.Rad2Deg,V.right));
                    for(int i=0;i<SolarHardware.Pieces;i++)
                    {
                        SolarHardware.Offset(i,w.Pitch,w.HalfAngle,w.Slider,out var pos,out var q);
                        Add(SolarHardware.Component(i),root*Matrix4x4.TRS(pos,q,V.one));
                    }
                }
                else if(p.kind==ModuleKind.Reflector && lab?.DetachedBay(p.id) is { } b)
                {
                    Add(TelescopeHardware.Source(),place);
                    var aim=TelescopeHardware.Park(b);
                    for(int i=0;i<TelescopeHardware.Names.Length;i++)
                    {
                        TelescopeHardware.Offset(i,b,aim,out var pos,out var q);
                        Add(TelescopeHardware.Source(TelescopeHardware.Names[i]),place*Matrix4x4.TRS(pos,q,V.one));
                    }
                }
                else Add(Fitted(p,original),place);
            }
            var mesh=new Mesh{indexFormat=IndexFormat.UInt32};
            mesh.CombineMeshes(set.ToArray());
            return mesh;
        }

        public void Dispose()
        {
            RetainSkins(null);
            foreach(var mesh in aimed.Values)Object.Destroy(mesh);
            foreach(var mesh in adapters.Values)Object.Destroy(mesh);
            foreach(var mesh in meshes.Values)Object.Destroy(mesh);
            foreach(var img in icons.Values){img.Release();Object.Destroy(img);}
            if(legIcon)Object.Destroy(legIcon);
            Object.Destroy(grain);Object.Destroy(Paint);
        }

        public void Light(V direction,float visibility=1)=>Paint.SetVector(Key,new Vector4(direction.x,direction.y,direction.z,visibility));
        public void Select(MeshRenderer r,int state)
        {
            block.Clear();block.SetFloat(Highlight,state);
            r.SetPropertyBlock(block);
        }
    }

    // The bay owns only the meshes, materials and instances needed inside it.
    internal sealed partial class VehicleDisplay : IDisposable
    {
        public readonly VehicleAssets Kit=new(true);
        public readonly Transform Root;
        readonly Dictionary<int,MeshRenderer> objects=new();
        VehicleDrawing cached;
        int selected=-1;
        readonly Material hall;
        public VehicleDisplay(Transform room,Material finish)
        {
            hall=finish;
            Root=new GameObject("Сборка").transform;
            Root.SetParent(room,false);
        }
        public static readonly V Showcase=new V(0,16,0);
        MeshFilter preview;
        public void Inspect(PartSpec spec)
        {
            Root.gameObject.SetActive(spec==null);
            UpdateFootprint();
            if(spec==null)
            {
                if(preview)preview.gameObject.SetActive(false);
                return;
            }
            if(!preview)
            {
                var obj=new GameObject("Осмотр",typeof(MeshFilter),typeof(MeshRenderer));
                obj.transform.SetParent(Root.parent,false);
                obj.transform.localPosition=Showcase;
                preview=obj.GetComponent<MeshFilter>();
                obj.GetComponent<MeshRenderer>().sharedMaterial=Kit.Paint;
            }
            preview.sharedMesh=Kit.MeshFor(spec.Kind);
            preview.gameObject.SetActive(true);
        }
        bool discarding;
        public void Show(VehicleDrawing drawing,int id,ICollection<int> discard=null)
        {
            if(cached==drawing && id==selected && discarding==(discard!=null))return;
            discarding=discard!=null;
            markedInBay.Clear();
            if(cached!=drawing)
            {
                foreach(var item in objects.ToArray())
                    if(drawing.Find(item.Key)==null)
                    {
                        item.Value.gameObject.SetActive(false);
                        Object.Destroy(item.Value.gameObject);
                        objects.Remove(item.Key);
                    }
                foreach(var part in drawing.parts)
                {
                    if(!objects.TryGetValue(part.id,out var r))
                    {
                        var obj=new GameObject(part.Spec.Code,typeof(MeshFilter),typeof(MeshRenderer));
                        obj.transform.SetParent(Root,false);
                        objects[part.id]=r=obj.GetComponent<MeshRenderer>();
                        r.sharedMaterial=Kit.Paint;
                    }
                    r.GetComponent<MeshFilter>().sharedMesh=Kit.ForDrawing(part,drawing);
                    r.transform.SetLocalPositionAndRotation(part.position,part.rotation);
                }
                FitShells(drawing);
                var bounds=drawing.Bounds();
                FitLift(drawing,bounds);

            }
            foreach(var item in objects)Kit.Select(item.Value,discard?.Contains(item.Key)==true?3:item.Key==id?1:0);
            cached=drawing;selected=id;
            PlaceShells();
        }
        // Lowest contact follows the *visible* local mesh. The blueprint's
        // origin can move after Show() to maintain clearance under the engines.
        static readonly int Lift=Shader.PropertyToID("_BayLift");
        static readonly int Foot=Shader.PropertyToID("_BayFoot");
        Vector4 shoe,footprint;
        void UpdateFootprint()
        {
            // A negative shadow length selects the inspection backdrop.
            hall.SetVector(Foot,Root.gameObject.activeSelf?footprint:new Vector4(0,0,0,-1));
        }
        void FitLift(VehicleDrawing drawing,Bounds envelope)
        {
            float floor=envelope.min.y;
            float radius=0;
            var center=V.zero;
            V lo=V.positiveInfinity,hi=V.negativeInfinity;
            foreach(var part in drawing.parts)
            {
                if(part.Axis.y<.998f || Mathf.Abs(part.Bottom.y-floor)>.06f)continue;
                var mesh=objects[part.id].localBounds;
                var p=part.position+part.rotation*mesh.center;
                float r=part.Spec.Radius;
                lo=V.Min(lo,new V(p.x-r,p.y-mesh.extents.y,p.z-r));
                hi=V.Max(hi,new V(p.x+r,p.y-mesh.extents.y,p.z+r));
            }
            if(lo.y<float.PositiveInfinity)
            {
                center=(lo+hi)*.5f;
                center.y=Mathf.Min(lo.y,floor);
                radius=Mathf.Max(1.48f,(hi-lo).magnitude*.5f+.42f);
            }
            // Oversized, inverted and loose structures stay in free-edit space.
            bool fits=radius>0 && new Vector2(center.x,center.z).magnitude+radius*1.07f<7.12f;
            shoe=fits?new Vector4(center.x,center.z,radius,center.y):Vector4.zero;
            footprint=new Vector4(center.x,center.z,fits?radius:0,Mathf.Min(10,envelope.size.y*.32f));
            UpdateFootprint();
        }

        public void ClearSight(float eyeHeight,bool moving)
        {
            float top=shoe.w+Root.localPosition.y-.004f;
            bool visible=shoe.z>0 && !moving && Root.gameObject.activeSelf && !rehearsal &&
                eyeHeight>top+.13f && top>=1.55f && top<=32;
            var next=visible?new Vector4(shoe.x,shoe.y,shoe.z,top):Vector4.zero;
            if(hall.GetVector(Lift)!=next)hall.SetVector(Lift,next);
        }

        bool rehearsal;
        public void Demonstrate(HashSet<int> gone,HashSet<int> released,HashSet<int> engines)
        {
            markedInBay.Clear();
            rehearsal=gone!=null;
            PlaceShells(gone,released);
            foreach(var pair in objects)
            {
                pair.Value.enabled=gone==null || !gone.Contains(pair.Key);
                Kit.Select(pair.Value,rehearsal?
                    released.Contains(pair.Key)?3:engines.Contains(pair.Key)?2:0:pair.Key==selected?1:0);
            }
        }

        public void Hover(ICollection<int> ids)
        {
            if(rehearsal)return;
            MarkInBay(ids);
        }

        public void Preview(HashSet<int> moved,VehicleDrawing original,int host,bool invalid)
        {
            foreach(var part in cached.parts)
            {
                bool carried=moved.Contains(part.id) || original.Find(part.id)==null;
                if(carried || part.id==host)Kit.Select(objects[part.id],carried?(invalid?3:2):1);
            }
        }
        public void Dispose()
        {
            markedInBay.Clear();
            if(outline)Object.Destroy(outline);
            Kit.Dispose();objects.Clear();
        }
    }
}
