using System.Collections.Generic;
using OrbitalApes.Planets;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Demo
{
    internal sealed class VenetsForest
    {
        // Dense clusters become a filtered ground canopy as their individual
        // silhouettes recede. Keep a single interval for culling and shading.
        internal const float FullDistance=1240,CanopyDistance=2220;
        internal static Vector4 CanopyLimits=>new(FullDistance*FullDistance,
            CanopyDistance*CanopyDistance,0,0);

        // Pages share a draw, not a visibility threshold. A single terminal
        // distance applies to each stem in its own frame in the vertex shader.
        internal static bool MayDrawPage(Bounds roots,V eye)=>
            roots.SqrDistance(eye)<CanopyDistance*CanopyDistance;

        // Keep one draw per packet. Strip the two invisible ends, never
        // discard an interior run just because a page straddles the horizon.
        static bool Outside(in Matrix4x4 m,V eye)
        {
            float x=m.m03-eye.x,y=m.m13-eye.y,z=m.m23-eye.z;
            return x*x+y*y+z*z>=CanopyDistance*CanopyDistance;
        }
        internal static (int start,int count) VisibleRun(Matrix4x4[] items,V eye)
        {
            int first=0,end=items.Length;
            while(first<end && Outside(in items[first],eye))first++;
            while(first<end && Outside(in items[end-1],eye))end--;
            return (first,end-first);
        }

        sealed class Batch
        {
            public Mesh mesh;
            public readonly Matrix4x4[] transforms=new Matrix4x4[511];
            public readonly Matrix4x4[] shadow=new Matrix4x4[511];
            public int count,shadowCount;
        }
        sealed class Cluster
        {
            public V center;
            public Support support;
            public readonly List<(int kind,Matrix4x4 transform)> members=new();
        }
        readonly Plane[] planes=new Plane[6];
        readonly Dictionary<Vector2Int,Cluster> cells=new();
        readonly Batch[] batches=new Batch[36];
        internal V AuditCrown;
        public int Count {get; private set;}
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal int Sent {get;private set;}
        internal int Submissions {get;private set;}
        internal int ShadowRoots {get;private set;}
#endif
        readonly Camera lens;
        // The inscribed drum of the assembly hall is opaque from all headings.
        // Test a conservative sphere around the plant against its projected section.
        static bool Hidden(V eye,V ground,float scale)
        {
            V target=ground+V.up*(9*scale);
            V segment=target-eye;
            float t=V.Dot(V.up*31-eye,segment)/Mathf.Max(.001f,segment.sqrMagnitude);
            float margin=20-19*scale*t;
            if(t<=0 || t>=1 || margin<=0) return false;
            V p=eye+segment*t;
            return p.x*p.x+p.z*p.z<margin*margin && Mathf.Abs(p.y-31)<margin+9;
        }
        // The procedural site knows the final island heights from frame zero.
        // On a cold arrival the visible terrain may still span the inlet with a
        // single triangle. Gate outlying stands by the actual resident ancestor.
        // Cells over the built campus keep their planted road and plaza trees.
        internal sealed class Support
        {
            public readonly ChunkKey key;
            public bool ready;
            public Support(ChunkKey required){key=required;}
        }
        readonly Dictionary<ChunkKey,Support> supports=new();
        Support SupportFor(V centre)
        {
            if((centre.z<=120 && centre.x>=-415) || centre.sqrMagnitude<225*225)return null;
            var direction=Venets.Up+(Venets.Basis.c0*centre.x+Venets.Basis.c2*centre.z)/PlanetAtlas.ReferenceRadius;
            int level=centre.z>320 && centre.sqrMagnitude<1200*1200?12:11;
            var key=ChunkKey.Locate(direction,level,out _);
            if(!supports.TryGetValue(key,out var support))
                supports.Add(key,support=new Support(key));
            return support;
        }
        internal bool RefreshSupport(ChunkScheduler scheduler)
        {
            bool changed=false;
            foreach(var support in supports.Values){
                var key=support.key;
                if(scheduler!=null)
                    while(key.Level>scheduler.Settings.maxLevel)key=key.Parent;
                bool ready=scheduler==null || scheduler.Tree.Find(key)!=null;
                if(ready==support.ready)continue;
                changed=true;
                support.ready=ready;
            }
            if(changed)used=0;
            return changed;
        }
        static readonly Quaternion LabRotation=Quaternion.Euler(0,-Venets.Heading(2),0);
        // Keep the landing strip, reserve perimeter and tank farm clear of
        // overhanging crowns as well as trunks. Check after both random draws
        // so adding a service lane never replants the rest of the coast.
        internal static bool ServiceZone(float x,float z,float radius)
        {
            V a=Venets.Sites[5].At,b=Venets.Sites[6].At;
            if(Mathf.Abs(x-a.x)<61+radius && Mathf.Abs(z-a.z)<50+radius)return true;
            if(Mathf.Abs(x-b.x)<44+radius && Mathf.Abs(z-b.z)<44+radius)return true;
            // The optical drum's steps and the pedestrian path extend past
            // the building bounds. Keep the view towards the gantry open.
            var lab=Venets.Sites[2].At;
            if(Mathf.Abs(x-lab.x)<46+radius && Mathf.Abs(z-lab.z)<46+radius)
            {
                var q=LabRotation*new V(x-lab.x,0,z-lab.z);
                if(Mathf.Abs(q.x)<33+radius && q.z> -34-radius && q.z<25+radius)return true;
            }
            var strip=VenetsPlan.Roads[13];
            var d=strip.Nodes[^1]-strip.Nodes[0];
            float dx=x-strip.Nodes[0].x,dz=z-strip.Nodes[0].z;
            float along=dx*d.x+dz*d.z;
            float across=dz*d.x-dx*d.z;
            return along>-(20+radius)*strip.Length && along<(strip.Length+20+radius)*strip.Length &&
                Mathf.Abs(across)<(strip.Width*.5f+4+radius)*strip.Length;
        }
        public VenetsForest(VenetsRoads roads,List<Object> owner,Camera camera)
        {
            lens=camera;
            var random=new System.Random(18451);
            float F()=>(float)random.NextDouble();
            for(int i=0;i<batches.Length;i++)
            {
                var b=new VenetsMesh(i>=12);
                b.Plant((Flora)(i%12),i/12);
                var mesh=b.Finish("Canopy "+i);
                batches[i]=new Batch{mesh=mesh};
                owner.Add(mesh);
            }
            var scatter=new System.Random(7371);
            float Unit()=>(float)scatter.NextDouble();
            var rotations=new Quaternion[Venets.Sites.Length];
            var vicinity=new float[rotations.Length];
            for(int j=0;j<rotations.Length;j++){
                rotations[j]=Quaternion.Euler(0,-Venets.Heading(j),0);
                // Only gaps below 23 m can affect the park flag or exclusions.
                // The diagonal of the 23 m expanded rectangle adds < 33 m.
                var size=Venets.Sites[j].Span;
                float reach=.5f*Mathf.Sqrt(size.x*size.x+size.z*size.z)+34;
                vicinity[j]=reach*reach;
            }
            for(int i=0;i<173000;i++)
            {
                bool under=i<59000;
                float extent=under?340:i<90000?360:i<137000?745:1920;
                float x=(F()*2-1)*extent,z=(F()*2-1)*extent;
                if(z>810 || z< -130 && z> -212 && x> -99 && x< -23)continue;
                float margin=roads.Margin(x,z);
                if(margin<2.6f)continue;
                float gap=999;
                for(int j=0;j<rotations.Length;j++){
                    var site=Venets.Sites[j];
                    float sx=x-site.At.x,sz=z-site.At.z;
                    if(sx*sx+sz*sz>vicinity[j])continue;
                    var q=rotations[j]*new V(sx,0,sz);
                    gap=Mathf.Min(gap,Mathf.Max(Mathf.Abs(q.x)-site.Span.x*.5f,Mathf.Abs(q.z)-site.Span.z*.5f));
                }
                if(gap<3 || x>194 && z>100 && z<320 && x<370 && F()<.94f)continue;
                double local=VenetsRelief.Local(x,z,out var signed);
                float h=(float)signed;
                if(h<1.6f || h>99 || z>460 && h<11)continue;
                bool park=gap<23 || x*x+z*z<185*185;
                // Keep the exact random stream. The park threshold is
                // independent of grade and soil, so reject before sampling.
                float roll=F();
                if(park && roll>.135f)continue;
                float dx=(float)VenetsRelief.Bed(x+1,z)-h,dz=(float)VenetsRelief.Bed(x,z+1)-h;
                float slope=Mathf.Sqrt(dx*dx+dz*dz);
                float soil=Mathf.PerlinNoise(31+x*.011f,74+z*.011f);
                float coast=Mathf.Clamp01(1-h/18);
                float moisture=.56f*soil+.32f*coast+.4f*Mathf.PerlinNoise(x*.047f,z*.047f);
                float light=Mathf.Clamp01(.4f-dx*.4f+.55f*(1-soil));
                if(!park && roll>Mathf.Clamp01(.27f+moisture*1.14f-.29f*slope))continue;
                float v=F();
                Flora species;
                if(slope>.56f || v<.038f)species=Flora.Stone;
                else if(under)
                    species=park || v<.26f?Flora.Grass:v<.4f?Flora.Litter:
                        v<.55f+moisture*.22f?Flora.Fern:v<.78f?Flora.Banana:Flora.Shrub;
                else if(v<.13f+coast*.55f+(park?.4f:0))species=F()<.48f?Flora.Coconut:Flora.RoyalPalm;
                else if(v<.34f)species=Flora.Sapling;
                else if(v<.47f+light*.22f)species=Flora.Fig;
                else species=F()<.18f+soil*.51f?Flora.Kapok:Flora.RainTree;
                int kind=(int)species;
                float size=(.71f+F()*.61f)*(under?1.27f:.98f);
                if(species==Flora.Stone) size*=Mathf.Clamp(slope*1.84f,.54f,3);
                float radius=(kind<2?7:kind<5?11:kind==5?4:2)*size;
                if(margin<radius+1 || gap<radius+2)continue;
                // The second planting pass overlaps the sparse regional stands.
                // Keep its roots, species and random stream. Break up the square
                // outline with younger crowns outside the maintained campus.
                if(extent==745 && kind<6 && x*x+z*z>380*380)
                {
                    float t=Mathf.Clamp01((Mathf.Sqrt(x*x+z*z)-380)/365);
                    float grove=.72f*Mathf.PerlinNoise(15+x/135,7+z/135)+.28f*soil;
                    t+=3.2f*(.5f-grove)*t*(1-t);
                    size*=Mathf.SmoothStep(1,.14f+.14f*soil,t);
                }
                var p=new V(x,(float)local-.07f,z);
                var key=new Vector2Int(Mathf.FloorToInt(x/48),Mathf.FloorToInt(z/48));
                if(!cells.TryGetValue(key,out var cell))
                    cells[key]=cell=new Cluster{center=new V(key.x*48+24,p.y,key.y*48+24)};
                var model=Matrix4x4.TRS(p,Quaternion.Euler(0,F()*360,0),new V(size,size*(.85f+.35f*F()),size));
                bool plaza=x> -35 && x<43 && z< -28 && z> -123;
                // Keep openings between copses along the old maintenance trail.
                float breakUp=Mathf.PerlinNoise(.063f*x,.056f*z);
                if(kind<6 && (plaza || breakUp<.33f || x< -190 && x> -225 && z< -32 && z> -46 && breakUp<.6f))continue;
                bool clear=ServiceZone(x,z,radius);
                if(!clear)cell.members.Add((kind,model));
                if(!clear && kind==2 && !park && p.sqrMagnitude<300*300 && AuditCrown==V.zero)
                    AuditCrown=model.MultiplyPoint3x4(V.up*15);
                if(kind<5 && !park && extent<780 && x*x+z*z<345*345 && slope<.34f && Unit()<.43f){
                    // Seed small colonies in the shade of established stems.
                    for(int j=0;j<6;j++){
                        float phi=6.28f*Unit(),r=1.5f+2.2f*Unit();
                        float px=x+r*Mathf.Cos(phi),pz=z+r*Mathf.Sin(phi);
                        if(gap<r+5 || roads.Margin(px,pz)<5)continue;
                        double baseHeight=VenetsRelief.Local(px,pz,out double bed);
                        if(bed<2)continue;
                        var at=new V(px,(float)baseHeight-.055f,pz);
                        var child=j==0?Flora.Fern:j==1?Flora.Banana:Flora.Grass;
                        var undergrowth=Matrix4x4.TRS(at,Quaternion.Euler(0,Unit()*360,0),V.one*(.47f+Unit()*.64f));
                        if(clear || ServiceZone(px,pz,2.4f))continue;
                        cell.members.Add(((int)child,undergrowth));
                        Counts[(int)child]++;
                        Count++;
                    }
                }
                if(clear)continue;
                Counts[kind]++;
                MinClearance=Mathf.Min(MinClearance,margin-radius);
                Count++;
            }
            foreach(var cell in cells.Values)cell.support=SupportFor(cell.center);
            PackAerial();
        }
        // Immutable aerial batches are packed once for elevated overview cameras.
        // Fine ground layers and high-detail meshes still use individual distance tests.
        readonly List<(int kind,Matrix4x4[] matrices,Bounds roots,Support support,float span)> aerial=new();
        void PackAerial()
        {
            var groups=new Dictionary<(int kind,int x,int z,Support support),List<Matrix4x4>>();
            // A 720 m group spans 15 x 15 planting cells. Interleave the
            // four bits of each local cell coordinate (Morton order) so a
            // packet of 511 stems covers a compact part of a dense group.
            // Sorting the small cell list once leaves planting order intact.
            static int Spread(int n)
            {
                n=(n%15+15)%15;
                n=(n|(n<<2))&0x33;
                return (n|(n<<1))&0x55;
            }
            var ordered=new List<(int rank,Cluster cell)>(cells.Count);
            foreach(var pair in cells)
                ordered.Add((Spread(pair.Key.x)|(Spread(pair.Key.y)<<1),pair.Value));
            ordered.Sort((a,b)=>a.rank.CompareTo(b.rank));
            foreach(var (_,cell) in ordered)
            {
                int x=Mathf.FloorToInt(cell.center.x/720),z=Mathf.FloorToInt(cell.center.z/720);
                foreach(var plant in cell.members)
                {
                    if(plant.kind>=6 && plant.kind!=10)continue;
                    var key=(plant.kind,x,z,cell.support);
                    if(!groups.TryGetValue(key,out var list))groups[key]=list=new List<Matrix4x4>();
                    list.Add(plant.transform);
                }
            }
            foreach(var kv in groups){
                // Use actual root bounds, not the coarse cell used for grouping.
                for(int start=0;start<kv.Value.Count;start+=511)
                {
                    var items=new Matrix4x4[Mathf.Min(511,kv.Value.Count-start)];
                    kv.Value.CopyTo(start,items,0,items.Length);
                    var roots=new Bounds(items[0].GetColumn(3),V.zero);
                    for(int i=1;i<items.Length;i++)roots.Encapsulate((V)items[i].GetColumn(3));
                    roots.Expand(.04f); // Float centre/extent roundoff at kilometre scale.
                    // Include room for tall crowns. The sphere enclosing the
                    // roots stays conservative when the local basis rotates.
                    float span=2*(roots.extents.magnitude+48);
                    aerial.Add((kv.Key.kind,items,roots,kv.Key.support,span));
                }
            }
        }

#if DEVELOPMENT_BUILD && !UNITY_EDITOR
        // Hash every instance in insertion order, including all matrix components.
        // This runs only after the load timer has stopped, never in the render loop.
        public string LayoutSignature()
        {
            using var sha=System.Security.Cryptography.SHA256.Create();
            using var output=new System.Security.Cryptography.CryptoStream(
                System.IO.Stream.Null,sha,System.Security.Cryptography.CryptoStreamMode.Write);
            using var bytes=new System.IO.BinaryWriter(output);
            foreach(var pair in cells){
                bytes.Write(pair.Key.x);
                bytes.Write(pair.Key.y);
                bytes.Write(pair.Value.members.Count);
                foreach(var item in pair.Value.members){
                    bytes.Write(item.kind);
                    for(int i=0;i<16;i++)bytes.Write(item.transform[i]);
                }
            }
            bytes.Flush();
            output.FlushFinalBlock();
            return System.BitConverter.ToString(sha.Hash).Replace("-","");
        }
#endif
        public readonly int[] Counts=new int[12];
        public float MinClearance { get; private set; }=40;
        sealed class Page
        {
            public Mesh mesh;
            public int count;
            public readonly Matrix4x4[] items=new Matrix4x4[511];
        }
        // Reuse visibility for stationary overview shots. Local matrices remain valid
        // through a floating-origin shift, even when the world-space basis changes.
        readonly List<Page> pages=new();
        int used,packedQuality=-1;
        V priorEye,priorForward;
        float priorFov,priorAspect;
        // Small CPU exposure meter, using the same planted stems as the renderer.
        // Query only on movement and never read HDR buffers back to the CPU.
        V meter=new(10000,0,0);
        float coverage;
        public float Cover(V eye)
        {
            if(eye.y>48)return 0;
            if((meter-eye).sqrMagnitude<1)return coverage;
            float sum=0;
            int x=Mathf.FloorToInt(eye.x/48),z=Mathf.FloorToInt(eye.z/48);
            for(int u=x-1;u<=x+1;u++)for(int v=z-1;v<=z+1;v++){
                if(!cells.TryGetValue(new Vector2Int(u,v),out var cell))continue;
                foreach(var e in cell.members){
                    if(e.kind>4)continue;
                    V d=(V)e.transform.GetColumn(3)-eye;
                    float h=e.kind==2?20:e.kind==4?9:13;
                    float r=e.kind<2?4:8;
                    sum+=Mathf.Clamp01(1-(d.x*d.x+d.z*d.z)/(r*r))*Mathf.Clamp01((d.y+h*e.transform.m11)/4);
                }
            }
            meter=eye;
            return coverage=Mathf.Clamp01(sum);
        }
        public V Eye(Transform root)=>root.InverseTransformPoint(lens.transform.position);
        public void Draw(Transform root,Material mat,CommandBuffer shadows,CommandBuffer fine=null,CommandBuffer field=null,int quality=1)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Sent=Submissions=0;
            if(shadows!=null)ShadowRoots=0;
#endif
            if(quality!=packedQuality){used=0;packedQuality=quality;}
            var basis=root.localToWorldMatrix;
            Shader.SetGlobalMatrix("_PortModel",basis);
            GeometryUtility.CalculateFrustumPlanes(lens,planes);
            V eye=Eye(root);
            var rp=new RenderParams(mat){camera=lens,worldBounds=new Bounds(root.position,V.one*6000),shadowCastingMode=ShadowCastingMode.Off};
            if(eye.y>218 && shadows==null && quality!=2)
            {
                foreach(var group in aerial){
                    if(group.support!=null && !group.support.ready)continue;
                    if(!MayDrawPage(group.roots,eye) ||
                       !GeometryUtility.TestPlanesAABB(planes,new Bounds(basis.MultiplyPoint3x4(group.roots.center),V.one*group.span)))continue;
                    var (first,count)=VisibleRun(group.matrices,eye);
                    if(count==0)continue;
                    Graphics.RenderMeshInstanced(rp,batches[24+group.kind].mesh,0,group.matrices,count,first);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    Sent+=count;
                    Submissions++;
#endif
                }
                return;
            }
            V forward=root.InverseTransformDirection(lens.transform.forward);
            bool staticView=eye.y>68 && (eye.y<=218 || quality==2);
            if(staticView && shadows==null && used>0 && (eye-priorEye).sqrMagnitude<.25f &&
                (forward-priorForward).sqrMagnitude<.00001f && priorFov==lens.fieldOfView && priorAspect==lens.aspect){
                for(int i=0;i<used;i++){
                    var page=pages[i];
                    Graphics.RenderMeshInstanced(rp,page.mesh,0,page.items,page.count);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    Sent+=page.count;
                    Submissions++;
#endif
                }
                return;
            }
            used=0;priorEye=eye;priorForward=forward;priorFov=lens.fieldOfView;priorAspect=lens.aspect;
            void Submit(Batch b)
            {
                if(b.count>0)Graphics.RenderMeshInstanced(rp,b.mesh,0,b.transforms,b.count);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if(b.count>0){Sent+=b.count;Submissions++;}
                ShadowRoots+=b.shadowCount;
#endif
                if(b.count>0 && staticView){
                    if(used==pages.Count) pages.Add(new Page());
                    var page=pages[used++];
                    page.mesh=b.mesh;page.count=b.count;
                    System.Array.Copy(b.transforms,page.items,b.count);
                }
                if(shadows!=null && b.shadowCount>0){
                    shadows.DrawMeshInstanced(b.mesh,0,mat,1,b.shadow,b.shadowCount);
                    fine?.DrawMeshInstanced(b.mesh,0,mat,1,b.shadow,b.shadowCount);
                    field?.DrawMeshInstanced(b.mesh,0,mat,2,b.shadow,b.shadowCount);
                }
                b.count=b.shadowCount=0;
            }
            foreach(var cell in cells.Values)
            {
                if(cell.support!=null && !cell.support.ready)continue;
                float d=V.Distance(cell.center,eye);
                // The solar field can outlive a close-up and a zoom-out. Populate it
                // independently from view culling, even on a cold start above the trees.
                bool cast=shadows!=null && cell.center.sqrMagnitude<640*640;
                bool visible=d<=CanopyDistance+164 &&
                    GeometryUtility.TestPlanesAABB(planes,new Bounds(basis.MultiplyPoint3x4(cell.center),V.one*164));
                if(!visible && !cast)continue;
                foreach(var entry in cell.members)
                {
                    int k=entry.kind;
                    if(d>280 && k>=6 && k!=10 || d>128 && (k==11 || k==9 || k==7))continue;
                    if(!cast && d>760 && Hidden(eye,entry.transform.GetColumn(3),entry.transform.m11*1.36f))continue;
                    float dist=d>310?d:(V.Distance(eye,entry.transform.GetColumn(3)));
                    float detail=quality==2?1.48f:quality==0?.74f:1;
                    int lod=dist<(k>=6?24:60)*detail?0:dist<210*detail?1:2;
                    var batch=batches[k+12*lod];
                    if(visible)batch.transforms[batch.count++]=entry.transform;
                    if(cast)batch.shadow[batch.shadowCount++]=entry.transform;
                    if(batch.count==batch.transforms.Length || batch.shadowCount==batch.shadow.Length) Submit(batch);
                }
            }
            foreach(var b in batches) Submit(b);
        }
    }
}
