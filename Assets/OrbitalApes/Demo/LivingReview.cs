#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;
using Unity.Mathematics;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;

namespace OrbitalApes.Demo
{
    public sealed partial class SurfaceReview
    {
        readonly string[] sceneNames={"Tropics","Meadow","Alpine","Desert","Tundra","Savanna","Glacier","Island","Forest","Coast","Taiga","Monsoon","Summit","Steppe"};
        readonly double3[] places=new double3[14],heading=new double3[14];
        // Opt-in frame pacing for short, low-load Development Player reviews.
        // Leave the editor, normal gameplay and performance baselines alone.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReviewPacing()
        {
            if(!Arg("-oaLiving") && !Arg("-oaPort"))return;
            string[] args=Environment.GetCommandLineArgs();
            int key=Array.IndexOf(args,"-oaFps");
            if(key<0)return;
            int fps=24;
            if(key+1<args.Length && int.TryParse(args[key+1],out int requested))
                fps=Mathf.Clamp(requested,10,60);
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=fps;
            Debug.Log($"Graphics review cap {fps} FPS, {Screen.width}x{Screen.height}");
        }
        static bool ReviewSite(int k)
        {
            var args=Environment.GetCommandLineArgs();
            int key=Array.IndexOf(args,"-oaSite");
            return key<0 || (key+1<args.Length && int.TryParse(args[key+1],out int selected) && k==selected);
        }
        void Habitats()
        {
            var w=view.Snapshot["elyria"];
            var light=math.mul(math.transpose(w.Rotation.Axes),math.normalize(view.Snapshot[0].Position-w.Position));
            var scores=new double[14];Array.Fill(scores,-10000d);
            for(int i=1;i<=360000;i++){
                double lon=i*137.507764%360-180,lat=math.degrees(math.asin(i/180001d-1));
                var n=PlanetAtlas.Direction(lon,lat);
                double incidence=math.dot(light,n);
                if(incidence<.15)continue;
                var cell=atlas.At(n);
                int land=cell.Landmass,b=cell.Biome;
                if(land==0)continue;
                double h=atlas.Sample(n,R,out var normal);
                if(h<1)continue;
                double slope=math.degrees(math.acos(math.clamp(math.dot(n,normal),-1,1)));
                double score=-math.abs(incidence-.59)-math.abs(slope-4)*.03;
                void Offer(int k,double merit){
                    if(merit<scores[k])return;
                    scores[k]=merit;places[k]=n;heading[k]=math.normalize(math.cross(light,n));
                }
                if(b==4)Offer(13,score);
                if(b==1)Offer(0,score+(land==2?10:0));
                if(b==4 || b==3)Offer(1,score+(land==3?10:0)+(b==4?2:0));
                if(h>1500 && h<3600 && slope>24 && math.dot(normal,light)>.48){
                    double3 dir=Tangent(n,normal);
                    double rise=h-H(math.normalize(n*R+dir*3500));
                    if(rise>scores[12]){
                        Offer(12,rise);heading[12]=dir;
                    }
                }
                if(b==10 && h<3100)Offer(2,score+h*.0003);
                if(b==5)Offer(3,score+(land==4?10:0));
                if(b==8)Offer(4,score+(land==1?10:0));
                if(b==3)Offer(5,score);
                if(b==9)Offer(6,score+(land==1?10:0)+math.abs(lat)*.15);
                if(land==5)Offer(7,score);
                if(b==6)Offer(8,score);
                if(b==7)Offer(10,score);
                if(b==2)Offer(11,score);
            }
            places[9]=sites[4];heading[9]=bearings[4];
            for(int step=1;step<1600 && H(places[9])<2;step++)
                places[9]=math.normalize(sites[4]*R-bearings[4]*(step*3));

            using var log=new StreamWriter("habitats.csv");
            log.WriteLine("scene,x,y,z,height,biome,landmass,light");
            for(int i=0;i<places.Length;i++){
                var n=places[i];
                if(math.lengthsq(n)<.9){Debug.LogError("No "+sceneNames[i]);continue;}
                log.WriteLine($"{sceneNames[i]},{n.x:R},{n.y:R},{n.z:R},{H(n):R},{atlas.At(n).Biome},{atlas.At(n).Landmass},{math.dot(n,light)}");
            }
        }
        void Visit(int k,double metres=1.65,double angle=12)
        {
            sites[0]=places[k];bearings[0]=heading[k];Frame(0,metres,angle);
        }
        void Ridge(double t)
        {
            double d=math.lerp(15500,320,t);
            var peak=places[12];
            var n=math.normalize(peak*R+heading[12]*d);
            sites[0]=n;bearings[0]=Tangent(n,peak);
            double clearance=math.max(155,H(peak)+180-d*.128-H(n));
            Frame(0,clearance,math.lerp(-2,32,math.smoothstep(.75,1,t)));
        }
        IEnumerator LivingStudy()
        {
            int tier=Arg("-ultra")?2:Arg("-performance")?0:1;
            view.SetGroundQuality((SpaceQuality)tier);
            view.SetSpaceQuality((SpaceQuality)tier);
            Habitats();
            if(Arg("-sunstudy"))yield return SunStudy();
            else if(Arg("-residency"))yield return Residency();
            else if(Arg("-transect"))yield return Transect();
            else if(Arg("-explore"))yield return Explore();
            else if(Arg("-lookout"))yield return Lookout();
            else if(Arg("-reel") || Arg("-approach"))yield return Travel();
            else if(Arg("-bench"))yield return Budget(tier);
            else{
                Visit(1,.73,15);
                yield return Still("Grass",120);
                yield return Census("Grass");
                view.Clock.SetRate(1);yield return end;
                yield return Drift();
                view.Clock.SetRate(0);view.Clock.Seek(default);
                for(int k=0;k<14;k++){
                    if(k==12)continue;
                    if(math.lengthsq(places[k])<.9)continue;
                    Visit(k,k==9?61:1.75,k==9?12:14);
                    yield return Still(sceneNames[k],80);
                    yield return Census(sceneNames[k]);
                    if(k==0){
                        Visit(k,83,31);
                        yield return Still("Canopy",55);
                    }
                    if(tier!=1)break;
                }
                foreach(bool old in new[]{true,false}){
                    view.OriginalTerrain=old;
                    Ridge(.25);
                    yield return Still(old?"Before":"Ridge",134);
                    Ridge(.81);
                    yield return Still(old?"OldSlope":"Slope",102);
                }
            }
            Debug.Log("Living complete");
        }
        // Same generator and daylight. Separate cloud occlusion from silhouette error.
        IEnumerator Lookout()
        {
            Visit(9,125,24);
            yield return Still("Estuary",155);
            Visit(9,380,29);
            yield return Still("Shore",95);
            view.Weather=WeatherLayers.Air;
            foreach(bool old in new[]{true,false}){
                view.OriginalTerrain=old;
                Ridge(.33);
                yield return Still(old?"ClearBefore":"ClearRidge",160);
                Ridge(.68);
                yield return Still(old?"NearBefore":"NearRidge",120);
            }
            view.Weather=WeatherLayers.All;
            Visit(0,42,19);
            yield return Still("BreezeA",165);
            view.Clock.SetRate(1);
            for(int i=0;i<80;i++)yield return null;
            yield return end;
            Capture("BreezeB");
            view.Clock.SetRate(0);
        }

        // Fixed AE0 and the same geographic search as the first gallery.
        IEnumerator Transect()
        {
            foreach(int k in new[]{0,9,10,8,1,5,11,13})
            {
                if(!ReviewSite(k) || (!Arg("-oaSite") && k!=0 && k!=9 && k!=10 && k!=8))continue;
                int[] heights=Arg("-brief")?new[]{2,25,235,580,1050}:new[]{25,115,235,380,580,760,1050,1430,1840,2200};
                foreach(int metres in heights)
                {
                    Visit(k,metres,metres==2?13:k==9?29:34);
                    string key=sceneNames[k]+metres;
                    yield return Still(key,Arg("-brief")?20:48);
                    if(metres<PlanetaryVegetationSystem.WoodlandReach((int)view.GroundQuality))
                        yield return Census(key);
                }
            }
        }

        // Separate resource lifetime from recording and traffic in the render loop.
        // Capture at a fixed point with a fully settled tree, then repeat after release.
        IEnumerator Residency()
        {
            using var log=new StreamWriter("residency.csv");
            log.WriteLine("pass,state,elapsed,allocated,reserved,gfx,managed,meshes,materials,rt,fields,visible,pending");
            double begin=Time.realtimeSinceStartupAsDouble;
            bool photos=Arg("-photos");
            int steps=Arg("-brief")?120:600;
            int passes=Arg("-brief")?2:12;
            for(int pass=0;pass<passes;pass++)
            {
                for(int j=0;j<steps;j++)
                {
                    double t=j/(steps-1d);
                    Ridge(t*t*(3-2*t));
                    yield return null;
                    if(photos && j%20==0){
                        yield return end;
                        Capture("sample");
                    }
                }
                Visit(0,115,34);
                int quiet=0;
                for(int i=0;i<1400 && quiet<36;i++){
                    yield return null;
                    var q=planet.Scheduler;
                    quiet=q.Pending==0 && q.Staged==0 && q.InProgress==null && q.Uploads==0?quiet+1:0;
                }
                if(quiet<36)throw new TimeoutException("Residence did not settle");
                for(int state=0;state<2;state++)
                {
                    if(state==1){
                        view.OriginalTerrain=true;
                        yield return null;
                        view.living.Dispose();
                        view.living=null;
                        for(int wait=0;wait<90;wait++)yield return null;
                    }
                    GC.Collect();
                    yield return end;
                    long used=Profiler.GetTotalAllocatedMemoryLong(),reserved=Profiler.GetTotalReservedMemoryLong();
                    long gfx=Profiler.GetAllocatedMemoryForGraphicsDriver(),managed=Profiler.GetMonoUsedSizeLong();
                    var textures=Resources.FindObjectsOfTypeAll<RenderTexture>();
                    int fields=0;
                    foreach(var tex in textures)
                        if(tex.name=="Vegetation field" || tex.name=="Elyria vegetation")fields++;
                    int meshes=Resources.FindObjectsOfTypeAll<Mesh>().Length;
                    int materials=Resources.FindObjectsOfTypeAll<Material>().Length;
                    var q=planet.Scheduler;
                    double seconds=Time.realtimeSinceStartupAsDouble-begin;
                    log.WriteLine($"{pass},{state},{seconds:F4},{used},{reserved},{gfx},{managed},{meshes},{materials},{textures.Length},{fields},{q.Visible},{q.Pending}");
                    log.Flush();
                    if(state==1 && fields!=0)throw new InvalidOperationException("Vegetation field survived disposal");
                }
                view.OriginalTerrain=false;
            }
        }

        IEnumerator Drift(){
            for(int i=0;i<40;i++)yield return null;
            yield return end;Capture("Wind");
        }
        IEnumerator Census(string label)
        {
            yield return end;
            var a=view.living.ReadCounts();
            File.AppendAllText("counts.csv",label+","+string.Join(",",a)+"\n");
        }
        struct Sample{
            public double ms,cpu,gpu,prep,tree,gen;
            public int visible,queue;
            public long gc,mem,gfx;
        }
        IEnumerator Budget(int tier)
        {
            using var gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
            using var log=new StreamWriter("frames.csv");
            log.WriteLine("tier,site,cut,index,ms,cpu,gpu,prepUs,select,gen,visible,pending,gc,used,driver");
            var timing=new FrameTiming[1];
            var rows=new Sample[180];
            bool dryCost=Arg("-dryCost");
            foreach(int k in (dryCost?new[]{5}:Arg("-canopy")?new[]{0,8,9,10}:new[]{1,0,2,12})){
                if(!ReviewSite(k))continue;
                if(k==12)Ridge(.51);
                else if(dryCost)Visit(k,1050,34);
                else if(Arg("-canopy"))Visit(k,235,34);
                else Visit(k);
                foreach(int cut in (dryCost?new[]{0,5}:new[]{0,1,2,3,4})){
                    if(!dryCost && Arg("-brief") && cut!=0 && !(Arg("-shadowCost") && cut==3))continue;
                    if(k==12 && cut>0 && cut<4)continue;
                    view.OriginalTerrain=cut==4;
                    if(Arg("-steady")){
                        int quiet=0;
                        for(int i=0;i<1200 && quiet<20;i++){
                            yield return null;
                            var q=planet.Scheduler;
                            quiet=q.Pending==0 && q.Staged==0 && q.InProgress==null && q.Uploads==0?quiet+1:0;
                        }
                        if(quiet<20)throw new TimeoutException("Quadtree not stationary at "+sceneNames[k]);
                    }else for(int i=0;i<150;i++)yield return null;
                    if(dryCost)Shader.SetGlobalFloat("_SurveyCuts",cut==5?1024:0);
                    else view.living.DebugOmit=cut;
                    for(int i=0;i<24;i++)yield return null;
                    double last=Time.realtimeSinceStartupAsDouble;
                    for(int j=0;j<rows.Length;j++){
                        FrameTimingManager.CaptureFrameTimings();
                        yield return null;
                        double now=Time.realtimeSinceStartupAsDouble;
                        bool ok=FrameTimingManager.GetLatestTimings(1,timing)>0;
                        var s=planet.Scheduler;
                        rows[j]=new Sample{ms=(now-last)*1000,cpu=ok?timing[0].cpuFrameTime:-1,
                            gpu=ok?timing[0].gpuFrameTime:-1,prep=cut==4 || k==12?0:view.living.PrepareUs,
                            tree=s.SelectionMs,gen=s.GenerationMs,visible=s.Visible,queue=s.Pending,
                            gc=gc.Valid?gc.LastValue:-1,mem=Profiler.GetTotalAllocatedMemoryLong(),
                            gfx=Profiler.GetAllocatedMemoryForGraphicsDriver()};
                        last=now;
                    }
                    for(int j=0;j<rows.Length;j++){
                        var r=rows[j];
                        log.WriteLine($"{tier},{sceneNames[k]},{cut},{j},{r.ms:R},{r.cpu:R},{r.gpu:R},{r.prep:R},{r.tree:R},{r.gen:R},{r.visible},{r.queue},{r.gc},{r.mem},{r.gfx}");
                    }
                    log.Flush();
                    if(cut==0 && k!=12)yield return Census(sceneNames[k]);
                    view.living.DebugOmit=0;
                    if(dryCost)Shader.SetGlobalFloat("_SurveyCuts",0);
                }
            }
        }
        // Track the same habitat and camera at six instants.
        IEnumerator SunStudy()
        {
            // Fixed site and pose. Step the actual clock, never a shader light.
            using var log=new StreamWriter("sun.csv");
            log.WriteLine("key,seconds,elevation");
            foreach(int k in new[]{0,5,8,9,10}){
                if(!ReviewSite(k))continue;
                Visit(k,36,23);
                foreach(int seconds in new[]{0,3600,-3600,10800,-10800,21600}){
                    view.Clock.Seek(SimulationInstant.FromSeconds(seconds));
                    string key=sceneNames[k]+"Sun"+seconds;
                    yield return Still(key,28);
                    var world=view.Snapshot["elyria"];
                    double3 light=math.normalize(view.Snapshot[0].Position-world.Position);
                    double sin=math.dot(light,math.mul(world.Rotation.Axes,places[k]));
                    log.WriteLine($"{key},{seconds},{math.degrees(math.asin(math.clamp(sin,-1,1))):F4}");
                }
            }
        }

        IEnumerator Explore()
        {
            Time.captureFramerate=24;
            int frame=0;
            using var log=new StreamWriter("flight.csv");
            log.WriteLine("frame,site,height,visible,pending,generationMs");
            foreach(int k in new[]{12,9,0,8,10,1,5,3,4,2,6,7,-1,-2}){
                if(!ReviewSite(k))continue;
                if(k>=0 && math.lengthsq(places[k])<.9)throw new InvalidOperationException(sceneNames[k]);
                string shot=k==-1?"Tide":k==-2?"Ascent":sceneNames[k];
                view.Weather=k==12?WeatherLayers.Air:WeatherLayers.All;
                for(int j=0;j<288;j++){
                    double t=j/287d,s=t*t*(3-2*t);
                    if(k==-1){
                        Frame(4,4,25);
                        yaw=(s-.5)*1.12;
                    }
                    else if(k==-2)Visit(1,2*math.pow(2800000,s),18+71*math.smoothstep(.03,.54,s));
                    else if(k==12)Ridge(.05+.9*s);
                    else{
                        double eye=k switch{
                            9=>250-197*s,0=>103-76*s,1=>.81+.4*s,
                            2=>1.35+4*s,7=>37+122*s,5=>10-7*s,_=>1.94};
                        Visit(k,eye,k==0 || k==7?31:k==9?21:k==1?7:k==10?3:12);
                        yaw=(s-.5)*(eye>25?.84:1.55);
                        offset=(s-.5)*(eye>25?66:2.1);
                    }
                    if(Arg("-lift") && k>=0){
                        Visit(k,25*math.pow(43,s),math.lerp(28,48,s));
                        yaw=.47*(s-.5);
                    }
                    view.Clock.Seek(SimulationInstant.FromSeconds((decimal)(j/24d)));
                    if(j==0)yield return Still("start-"+shot,Arg("-brief")?28:145);
                    yield return null;
                    yield return end;
                    Capture(frame.ToString("D5"));
                    var q=planet.Scheduler;
                    log.WriteLine($"{frame},{shot},{height},{q?.Visible??0},{q?.Pending??0},{q?.GenerationMs??0}");
                    frame++;
                }
            }
        }

        IEnumerator Travel()
        {
            bool continuous=Arg("-approach");
            Time.captureFramerate=continuous?24:15;
            int frame=continuous?0:450;
            using var stats=new StreamWriter("travel.csv");
            stats.WriteLine("frame,site,height,visible,pending,generationMs");
            int[] route=continuous?new[]{12}:new[]{12,0,1,2,9,3,4,8,1,1};
            for(int i=0;i<route.Length;i++){
                int k=route[i],count=continuous?1152:414;
                for(int j=0;j<count;j++){
                    double t=j/(count-1d),s=t*t*(3-2*t);
                    if(k==12)Ridge(s);
                    else if(i==9){
                        double u=math.sin(t*math.PI);
                        Visit(1,2*math.pow(2800000,u*u),18+71*math.smoothstep(.03,.54,u));
                    }else if(i==8){
                        Visit(1,4,8);
                        view.Clock.Seek(SimulationInstant.FromSeconds((decimal)(43200*s)));
                    }else{
                        Visit(k,k==0?1.8+194*(1-s)*(1-s):k==1?.68:k==9?71+44*s:2,
                            k==0?13+24*(1-s):k==1?13:k==9?14:10);
                        offset=(s-.5)*(k==0?240:k==1?2:13);
                        yaw=(s-.5)*(k==9?1.1:1.8);
                        view.Clock.Seek(SimulationInstant.FromSeconds((decimal)(j/(double)Time.captureFramerate)));
                    }
                    if(j==0)for(int m=0;m<205;m++)yield return null;
                    yield return null;yield return end;
                    Capture(frame.ToString("D5"));
                    var q=planet.Scheduler;
                    stats.WriteLine($"{frame},{k},{height},{q?.Visible??0},{q?.Pending??0},{q?.GenerationMs??0}");
                    frame++;
                }
            }
        }
    }
}
#endif
