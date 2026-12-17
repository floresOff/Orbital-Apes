#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using OrbitalApes.Celestial;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        internal void ReviewGround(int tier)
        {
            nearAtlas.SetFloat("_SurfaceTier",tier);
            farAtlas.SetFloat("_SurfaceTier",tier);
        }
    }

    // All images are read from the Player backbuffer. Camera and AE0 are
    // independent of material quality. No additional key lights or grading.
    public sealed partial class SurfaceReview : MonoBehaviour
    {
        static bool Arg(string s)=>Array.IndexOf(Environment.GetCommandLineArgs(),s)>=0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if(!Arg("-oaLiving") && !Arg("-oaOceanAudit") && !Arg("-oaOceanFilm") && !Arg("-oaOceanBench") && !Arg("-oaStrata") && !Arg("-oaStrataFilm") && !Arg("-oaStrataBench")) return;
            Application.logMessageReceived+=(msg,trace,type)=>{if(type==LogType.Exception) Application.Quit(2);};
            new GameObject("Surface review").AddComponent<SurfaceReview>();
        }
        readonly WaitForEndOfFrame end=new();
        AurelisView view;
        PlanetSurface planet;
        PlanetAtlas atlas;
        readonly string[] names={"Rock","Desert","Snow","Plain","Beach"};
        readonly double3[] sites=new double3[5],bearings=new double3[5];
        int site;
        double height,pitch,yaw,offset;
        const double R=1200000;
        double H(double3 n)=>atlas.Sample(n,R,out _);
        static Vector3 F(double3 n)=>(float3)n;
        static double3 Tangent(double3 n,double3 v)=>math.normalize(v-n*math.dot(n,v));

        // Locate the half-coverage contour used by the fragment shader.
        double Sea(double3 n)
        {
            double2 p=PlanetAtlas.UV(n)*new double2(4096,2048)-.5;
            double2 cell=math.floor(p);
            double At(int x,int y)=>atlas.At(PlanetAtlas.Direction(
                (cell.x+x+.5)*360/4096-180,90-(cell.y+y+.5)*180/2048)).Water==0?1:0;
            var t=math.frac(p);
            return math.lerp(math.lerp(At(0,0),At(1,0),t.x),math.lerp(At(0,1),At(1,1),t.x),t.y);
        }
        void Survey()
        {
            var w=view.Snapshot["elyria"];
            var light=math.mul(math.transpose(w.Rotation.Axes),math.normalize(view.Snapshot[0].Position-w.Position));
            var scores=new double[]{-100,-100,-100,-100,-100};
            for(int i=1;i<=130000;i++)
            {
                double lon=i*137.507764%360-180,lat=math.degrees(math.asin(i/65001d-1));
                var n=PlanetAtlas.Direction(lon,lat);
                double incidence=math.dot(light,n);
                if(incidence<.23 || incidence>.92) continue;
                var region=atlas.At(n);
                if(region.Landmass==0) continue;
                var h=atlas.Sample(n,R,out var normal);
                double slope=math.degrees(math.acos(math.clamp(math.dot(n,normal),-1,1)));
                double score=-math.abs(incidence-.54);
                void Offer(int k,double merit,double3 dir)
                {
                    if(merit<scores[k]) return;
                    scores[k]=merit;
                    sites[k]=n;
                    bearings[k]=dir;
                }
                var cross=math.normalize(math.cross(light,n));
                if(region.Biome!=9 && region.Biome!=5 && h>1250 && h<2850 && slope>16 && math.dot(normal,light)>.4)
                    Offer(0,score-math.abs(slope-29)*.05+h/3000,Tangent(n,normal));
                if(region.Biome==5 && h>150) Offer(1,score-math.abs(slope-5)*.05,cross);
                if(region.Biome==9 && h>70) Offer(2,score-math.abs(slope-10)*.03,cross);
                if((region.Biome==3 || region.Biome==4 || region.Biome==6) && h>120 && h<800)
                    Offer(3,score-math.abs(slope-6)*.05+(region.Biome==6?.3:0),cross);
                if(h<45 && math.abs(lat)<47 && region.Biome!=9)
                {
                    for(int j=0;j<8;j++)
                    {
                        var dir=cross*math.cos(j*math.PI/4)+math.cross(n,cross)*math.sin(j*math.PI/4);
                        var water=math.normalize(n*R+dir*2300);
                        if(Sea(water)<.65 || Sea(n)>.35) continue;
                        double a=0,b=2300;
                        for(int k=0;k<22;k++)
                        {
                            double m=(a+b)*.5;
                            if(Sea(math.normalize(n*R+dir*m))>.5) b=m;else a=m;
                        }
                        double3 shore=math.normalize(n*R+dir*(a-16));
                        double s=score-H(shore)*.3-math.abs(math.dot(light,dir))*.25;
                        if(s>scores[4]){Offer(4,s,dir);sites[4]=shore;}
                    }
                }
            }
            using var log=new StreamWriter("sites.csv");
            log.WriteLine("site,x,y,z,height,biome,landmass,light");
            for(int i=0;i<5;i++)
            {
                var n=sites[i];
                if(math.lengthsq(n)<.9) throw new InvalidOperationException("No site for "+names[i]);
                log.WriteLine($"{names[i]},{n.x:R},{n.y:R},{n.z:R},{H(n):R},{atlas.At(n).Biome},{atlas.At(n).Landmass},{math.dot(n,light)}");
            }
        }

        void Glacier()
        {
            // Fixed second high-latitude site from the shadow audit.
            sites[2]=math.normalize(new double3(.2619465019618657,.84675620375071148,-.46302047635026455));
            atlas.Sample(sites[2],R,out var normal);
            bearings[2]=Tangent(sites[2],normal);
        }
        void Pose(AurelisView v,Camera camera)
        {
            var w=v.Snapshot["elyria"];
            var n=sites[site];
            var right=math.normalize(math.cross(n,bearings[site]));
            n=math.normalize(n*R+right*offset);
            var along=Tangent(n,bearings[site]);
            var dir=along*math.cos(yaw)+math.cross(n,along)*math.sin(yaw);
            var up=math.mul(w.Rotation.Axes,n);
            var look=math.mul(w.Rotation.Axes,dir)*math.cos(pitch)-up*math.sin(pitch);
            v.Eye.Global=w.Position+up*(R+H(n)+height);
            camera.transform.rotation=Quaternion.LookRotation(F(look),F(up));
            camera.fieldOfView=55;
            camera.nearClipPlane=(float)math.clamp(height*.012,.065,40000);
        }
        void Frame(int where,double h,double down)
        {
            site=where; height=h; pitch=math.radians(down);yaw=offset=0;
        }
        static void Capture(string name)
        {
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(name+".jpg",image.EncodeToJPG(95));
            Destroy(image);
        }
        IEnumerator Still(string name,int frames)
        {
            for(int j=0;j<frames;j++) yield return null;
            // A fixed frame count alone can expire while the previous region
            // still owns the coarse cover, especially during a parallel run.
            double start=Time.realtimeSinceStartupAsDouble,quiet=start;
            int samples=0;
            while(view.Near && planet.Scheduler!=null)
            {
                yield return null;
                var q=planet.Scheduler;
                double now=Time.realtimeSinceStartupAsDouble;
                if(q.Pending!=0 || q.Staged!=0 || q.InProgress!=null || q.Uploads!=0)
                {
                    samples=0;
                    quiet=now;
                }
                else if(++samples>=16 && now-quiet>.25) break;
                if(now-start>20) throw new TimeoutException(name+" did not settle");
            }
            File.AppendAllText("settled.csv",$"{name},{planet.Chunks?.Count??0},{planet.Scheduler?.Pending??0},{Time.realtimeSinceStartupAsDouble-start:F4}\n");
            yield return end;
            Capture(name);
        }
        IEnumerator Start()
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            QualitySettings.vSyncCount=0;
            Application.runInBackground=true;
            yield return null;
            view=FindAnyObjectByType<AurelisView>();
            view.Clean(true);
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            view.Focus("elyria");
            for(int i=0;i<10;i++) yield return null;
            planet=FindAnyObjectByType<PlanetSurface>();
            atlas=planet.Atlas.WithDetail(DetailMode.Full);
            Survey();
            view.ShotPose=Pose;
            if(Arg("-oaLiving")) yield return LivingStudy();
            else if(Arg("-oaOceanFilm")) yield return OceanMovie();
            else if(Arg("-oaOceanBench")) yield return OceanStudy();
            else if(Arg("-oaOceanAudit")) yield return OceanAudit();
            else if(Arg("-oaStrataFilm")) yield return Movie();
            else if(Arg("-oaStrataBench")) yield return Bench();
            else yield return Gallery();
            view.ShotPose=null;
            Destroy(atlas);
            Application.Quit();
        }
        string legend;
        void OnGUI()
        {
            if(legend!=null) GUI.Box(new Rect(30,Screen.height-62,195,32),legend);
        }

        IEnumerator Movie()
        {
            const int fps=30;
            int frame=0;
            string[] compare={"OA-PH-003","Performance","High","Ultra"};
            int[] seconds={32,14,12,12,12,12,16,22,12};
            for(int part=0;part<seconds.Length;part++)
            {
                view.ReviewGround(2);
                legend=null;
                if(part==3) Glacier();
                if(part==8)
                {
                    view.ShotPose=null;
                    view.Clean(false);
                    view.ProbeFilm=true;
                    view.RunLanding(LandingTest.Mountain);
                    view.Clock.SetRate(0);
                    view.CameraPitch=.83f;
                }
                int count=seconds[part]*fps;
                for(int j=0;j<count;j++)
                {
                    double t=j/(count-1d), s=t*t*(3-2*t);
                    if(part==0)
                        Frame(0,2.1*math.pow(170000000/2.1,1-s),89-29*math.smoothstep(.57,1,s));
                    else if(part<6)
                    {
                        Frame(part-1,2.1+(part==1?13:3)*math.sin(t*math.PI),part==5?18:(part==1?55:29)+19*math.sin(2*t*math.PI));
                        offset=(2*s-1)*(part==1?23:6);
                        yaw=(s-.5)*(part==1?2.4:1);
                        if(part==5) yaw=1.38*s;
                        if(part==4) yaw+=.42;
                    }
                    else if(part==6)
                    {
                        Frame(0,2.1,60);
                        int tier=j/(4*fps);
                        view.ReviewGround(tier);
                        legend=compare[tier];
                    }
                    else if(part==7)
                    {
                        double u=.5+.5*math.cos(2*t*math.PI);
                        Frame(0,2.1*math.pow(3200,u),60+10*u);
                    }
                    if(j==0)
                    {
                        for(int k=0;k<210;k++) yield return null;
                        if(part==8) view.Clock.SetRate(1);
                    }
                    yield return null;
                    yield return end;
                    Capture("f"+frame.ToString("D5"));
                    ProbeReview.NextSurfaceFrame();
                    frame++;
                }
            }
            view.EndTrial();
        }
        IEnumerator Gallery()
        {
            File.WriteAllText("settled.csv","name,chunks,pending,extra_s\n");
            for(int i=0;i<names.Length;i++)
            {
                Frame(i,2.1,i==4?18:i==0?60:32);
                view.ReviewGround(2);
                yield return Still(names[i],240);
                foreach(int tier in new[]{0,1,3,2})
                {
                    view.ReviewGround(tier);
                    yield return Still(names[i]+tier,50);
                }
                if(i==0)
                {
                    view.TerrainShadows=false;
                    yield return Still("NoShadows",15);
                    view.TerrainShadows=true;
                    planet.Chunks.Diagnostics(2,false,false);
                    yield return Still("Normals",8);
                    planet.Chunks.Diagnostics(3,false,false);
                }
                if(i==4)
                {
                    Frame(i,6,25);
                    yaw=1.28;
                    yield return Still("Tideline",60);
                }
                Frame(i,380,43);
                yield return Still(names[i]+"Hill",140);
            }
            Glacier();
            Frame(2,2.1,32);
            yield return Still("Glacier",200);
            view.TerrainShadows=false;
            yield return Still("GlacierOpen",15);
            view.TerrainShadows=true;
            Frame(0,165000000,89);
            yield return Still("Far",100);
            Frame(0,3200000,89);
            yield return Still("Orbit",100);
        }
    }
}
#endif
