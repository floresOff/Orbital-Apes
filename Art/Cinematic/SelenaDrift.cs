using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

// Editor-only. Run from a fresh Aurelis Play session, Game View 1920 x 1080.
// Renders real body poses at one simulation instant from each sample of a closed
// camera rail. No UI, audio track, screen-space scrolling or duplicate end.
public static class SelenaDrift
{
    const int Width=1920,Height=1080,Fps=24,Seconds=16;
    static async Task Settle(int count)
    {
        for(int i=0;i<count;i++)await Awaitable.NextFrameAsync();
    }

    static void Check(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }

    // Sample all three channels every fourth pixel. This catches frame repeats,
    // a camera jump between the last and first samples, and lighting drift.
    static void Sample(Texture2D frame, Color32[] result)
    {
        var pixels=frame.GetRawTextureData<Color32>();
        int j=0;
        for(int y=0;y<Height;y+=4)
            for(int x=0;x<Width;x+=4)result[j++]=pixels[y*Width+x];
    }

    static double Difference(Color32[] a,Color32[] b)
    {
        long sum=0;
        for(int i=0;i<a.Length;i++)
            sum+=Math.Abs(a[i].r-b[i].r)+Math.Abs(a[i].g-b[i].g)+Math.Abs(a[i].b-b[i].b);
        return (double)sum/(3*a.Length);
    }

    static double Date(AurelisView view,double target,int order)
    {
        double Dot(double t)
        {
            var s=CelestialEphemeris.EvaluateAll(view.Catalogue,SimulationInstant.FromSeconds((decimal)t));
            var e=s["elyria"].Position;
            return math.dot(math.normalize(e-s["selena"].Position),math.normalize(s[0].Position-e));
        }
        double a=0,da=Dot(0)-target;
        for(int i=1;i<=360;i++)
        {
            double b=i*5000,db=Dot(b)-target;
            if(db*da<=0 && order--==0)
            {
                for(int j=0;j<20;j++)
                {
                    double m=(a+b)*.5;
                    if((Dot(m)-target)*da<0)b=m;else a=m;
                }
                return (a+b)*.5;
            }
            a=b;da=db;
        }
        throw new InvalidOperationException("No matching illumination");
    }

    // Compose three bearings on Selena's limb and a fourth at the centre of Elyria.
    // Width and height fractions correspond to the 16:9 gate, measured from the top left.
    static void Pose(AurelisView view,Camera camera,CelestialSnapshot sky,float phase,float slope,float scale,float pan,float shift)
    {
        var moon=sky["selena"];
        var home=sky["elyria"];
        var pair=home.Position-moon.Position;
        double range=math.length(pair);
        var toward=math.normalize(pair);
        var star=math.normalize(sky[0].Position-home.Position);
        var up=math.normalize(math.cross(toward,star));
        double f=math.tan(math.asin(home.Body.Radius/range))/scale;
        double3 Ray(double x,double y)=>math.normalize(new double3((2*x-1)*f*16/9,(1-2*y)*f,1));
        var top=Ray(.013+shift,0);
        var mid=Ray(.287+shift,.5);
        var bottom=Ray(.441+shift,1);
        var centre=math.normalize(math.cross(top-mid,bottom-mid));
        if(centre.z<0)centre=-centre;
        var subject=Ray(.672+pan,.505);
        double distance=moon.Body.Radius/math.length(math.cross(top,centre));
        var parallel=math.dot(centre,subject)*distance;
        double e=parallel+math.sqrt(range*range+parallel*parallel-distance*distance);
        var axis=math.normalize(subject*e-centre*distance);
        var north=math.normalize(math.cross(axis,new double3(1,slope,0)));
        var toWorld=new double3x3(math.cross(up,toward),up,toward);
        var toCamera=new double3x3(math.cross(north,axis),north,axis);
        var rot=math.mul(toWorld,math.transpose(toCamera));
        var offset=-math.mul(rot,centre)*distance;
        // A small elliptic camera track. Its instantaneous velocity is also periodic.
        double spin=phase*math.PI*2;
        var strafe=math.mul(rot,new double3(.0048*math.sin(spin),.0029*math.cos(spin),.0021*math.sin(spin+.6)));
        view.Eye.Global=moon.Position+offset+distance*strafe;
        var guide=math.mul(rot,new double3(.0026*math.sin(spin+.33),.0014*math.cos(spin),1));
        view.transform.rotation=Quaternion.LookRotation((Vector3)(float3)guide,(Vector3)(float3)rot.c1);
        camera.fieldOfView=(float)math.degrees(2*math.atan(f));
        camera.nearClipPlane=1000;
    }

    public static Task<string> Run()=>Shoot("SelenaDrift",Fps*Seconds);

    public static async Task<string> Shoot(string take,int count)
    {
        Check(take.Length>0 && take.All(char.IsLetterOrDigit) && count>0 && count<=Fps*60,"Invalid take");
        var view=Object.FindAnyObjectByType<AurelisView>();
        Check(Application.isPlaying && view && view.AtMenu && !view.LaunchLab,"Start in a fresh Play session");
        Check(Screen.width==Width && Screen.height==Height,"Use the 1920 × 1080 Game View");
        Check(Application.targetFrameRate==10 && AudioListener.pause && QualitySettings.vSyncCount==0,
              "Expected an isolated muted 10 fps review session");
        string stem=Path.GetFullPath("Build/SCUI/"+take);
        Directory.CreateDirectory(Path.GetDirectoryName(stem));
        Check(!File.Exists(stem+".mp4") && !File.Exists(stem+".jpg") && !Directory.Exists(stem),"This take already exists");
        var camera=view.GetComponent<Camera>();
        var art=Object.FindObjectsByType<Volume>().Single(v=>v.priority==100).sharedProfile;
        Check(art.TryGet<ColorAdjustments>(out var tone),"Missing camera grade");
        var tint=tone.colorFilter.value;
        float exposure=tone.postExposure.value,contrast=tone.contrast.value;
        bool filter=tone.colorFilter.overrideState,ev=tone.postExposure.overrideState;
        var weather=view.Weather;
        Check(!art.TryGet<Vignette>(out _),"Expected the standard camera profile");
        Vignette lens=null;
        var quality=view.Star.Quality;
        var start=view.Clock.Now;
        var sky=Object.FindObjectsByType<MeshRenderer>().Single(r=>r.name=="Survey sky");
        bool enabled=sky.enabled;
        var clear=camera.clearFlags;
        var background=camera.backgroundColor;
        float saturation=tone.saturation.value;
        bool saturate=tone.saturation.overrideState;
        var canvas=Object.FindObjectsByType<Canvas>().Where(c=>c.enabled && c.isRootCanvas).ToArray();
        var rgb=new Texture2D(Width,Height,TextureFormat.RGBA32,false);
        var first=new Color32[Width*Height/16];
        var prev=new Color32[first.Length];
        var curr=new Color32[first.Length];
        var stats=new List<string>();
        double peak=0,acc=0,seam=0,error=0;
        float gate=11;
        void SetGate(ScriptableRenderContext ctx,List<Camera> cams)
        {
            if(cams.Contains(camera)){camera.fieldOfView=gate;camera.nearClipPlane=1000;}
        }

        try
        {
            view.PlayWorld();
            view.Focus("selena",2.4);
            view.Free();
            view.Clock.SetRate(0);
            view.SetSpaceQuality(SpaceQuality.Ultra);
            view.Weather=WeatherLayers.All;
            lens=art.Add<Vignette>();
            lens.intensity.Override(.24f);
            lens.smoothness.Override(.58f);
            foreach(var c in canvas)c.enabled=false;
            RenderPipelineManager.beginContextRendering+=SetGate;
            // Shot-specific exposure and white balance on the runtime volume.
            // No change to the shared project settings or physical flux.
            tone.postExposure.Override(1.92f);
            tone.colorFilter.Override(new Color(0.751f,0.855f,1));
            tone.contrast.Override(20f);
            tone.saturation.Override(-7f);
            sky.enabled=false;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;
            double epoch=Date(view,0.64,1);
            view.Clock.Seek(SimulationInstant.FromSeconds((decimal)epoch));
            var state=CelestialEphemeris.EvaluateAll(view.Catalogue,view.Clock.Now);
            void Place(float phase)
            {
                Pose(view,camera,state,phase,0.23f,0.327f,0f,0f);
                gate=camera.fieldOfView;
            }
            // Preroll the same final samples to settle the exposure and
            // prime accumulation with the actual preceding camera poses.
            Place(1-32f/count);
            await Settle(12);
            for(int j=count-32;j<count;j++)
            {
                Place((float)j/count);
                await Awaitable.NextFrameAsync();
                await Awaitable.EndOfFrameAsync();
            }
            stats.Add(FormattableString.Invariant($"AE0_seconds={epoch:R} FOV_deg={gate:R} frames={count} fps={Fps}"));
            Directory.CreateDirectory(stem);
            for(int i=0;i<=count;i++)
            {
                Place((float)i/count);
                await Awaitable.NextFrameAsync();
                await Awaitable.EndOfFrameAsync();
                Check(Screen.width==Width && Screen.height==Height && Application.targetFrameRate==10 && AudioListener.pause,"Game View changed");
                Check(view.Clock.Now.Equals(state.Instant) && !canvas.Any(c=>c && c.enabled),"Scene changed");
                rgb.ReadPixels(new Rect(0,0,Width,Height),0,0,false);
                Sample(rgb,curr);
                if(i==0)
                {
                    curr.CopyTo(first,0);
                    File.WriteAllBytes(stem+".jpg",rgb.EncodeToJPG(95));
                }
                else
                {
                    double difference=Difference(curr,prev);
                    peak=Math.Max(peak,difference);
                    acc+=difference;
                    stats.Add(FormattableString.Invariant($"{i} {difference:F6}"));
                }
                if(i==count)
                {
                    error=Difference(curr,first);
                    seam=Difference(first,prev);
                    break; // t=1 is a test sample only.
                }
                File.WriteAllBytes(Path.Combine(stem,i.ToString("D4")+".png"),rgb.EncodeToPNG());
                (curr,prev)=(prev,curr);
            }
            string summary=FormattableString.Invariant($"mean={acc/count:F6} peak={peak:F6} seam={seam:F6} endpoint={error:F6}");
            stats.Add(summary);
            File.WriteAllLines(stem+".txt",stats);
            return summary;
        }
        finally
        {
            RenderPipelineManager.beginContextRendering-=SetGate;
            if(lens && art)
            {
                art.Remove<Vignette>();
                Object.Destroy(lens);
            }
            if(rgb)Object.Destroy(rgb);
            foreach(var c in canvas)if(c)c.enabled=true;
            if(sky)sky.enabled=enabled;
            if(camera)
            {
                camera.clearFlags=clear;
                camera.backgroundColor=background;
            }
            if(tone)
            {
                tone.postExposure.value=exposure;
                tone.postExposure.overrideState=ev;
                tone.contrast.value=contrast;
                tone.saturation.value=saturation;
                tone.saturation.overrideState=saturate;
                tone.colorFilter.value=tint;
                tone.colorFilter.overrideState=filter;
            }
            if(view && Application.isPlaying)
            {
                view.SetSpaceQuality(quality);
                view.Weather=weather;
                view.Clock.Seek(start);
                view.MainMenu();
            }
        }
    }
}
