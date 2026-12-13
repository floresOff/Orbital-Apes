using System.Collections.Generic;
using System.Threading.Tasks;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class Reversals
{
    static async Task Frame()
    {
        int f=Time.frameCount;
        while (Time.frameCount==f) await Task.Yield();
        await Awaitable.EndOfFrameAsync();
    }

    static int Count()
    {
        var shot=ScreenCapture.CaptureScreenshotAsTexture();
        int holes=0;
        foreach(var p in shot.GetPixels32())
            if (p.r>235 && p.b>235 && p.g<30) holes++;
        Object.Destroy(shot);
        return holes;
    }

    public static async Task<object> Run()
    {
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        var rig=Object.FindAnyObjectByType<ElyriaCamera>();
        var hud=rig.GetComponent<SurfaceDiagnostics>();
        var camera=rig.GetComponent<Camera>();
        var surface=rig.planet;
        var flags=camera.clearFlags;
        var bg=camera.backgroundColor;
        var q=surface.transform.rotation;
        var rows=new List<object>();
        int control=0;
        try
        {
            hud.enabled=false;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.magenta;
            var settings=LODSettings.Preset(LODPreset.Balanced);
            settings.maxUploads=1;
            surface.SetAutomatic(settings);
            var audit=new TreeAudit();
            surface.Chunks.Diagnostics(1,false,false);
            var lod=surface.Scheduler;
            var rays=new[]{new double3(0,.25,-1),new double3(1,.25,-1),new double3(1,1,-1)};
            for (int i=0;i<3;i++)
            {
                surface.transform.rotation=i==0 ? Quaternion.identity : Quaternion.Euler(23,-51,17);
                var dir=math.mul(ChunkManager.Rotation(surface.transform.rotation),math.normalize(rays[i]));
                int holes=0,frames=0;
                for(int j=0;j<40;j++)
                {
                    var eye=(j%2==0?dir:-dir);
                    rig.Eye.Global=rig.Body.Global+eye*(surface.RadiusMetres+10);
                    rig.transform.rotation=Quaternion.LookRotation((float3)(-eye),Vector3.up);
                    rig.Space.Synchronize();
                    rig.ForceShift();
                    await Frame();
                    audit.Check(surface.Chunks,lod,true);
                    holes+=Count();
                    frames++;
                }
                rows.Add(new {i,frames,holes,lod.Splits,lod.Merges,lod.Cancelled,lod.Visible});
            }
            lod.Hold=true;
            foreach(var c in surface.Chunks.Active) c.Renderer.forceRenderingOff=true;
            try {await Frame(); control=Count();}
            finally
            {
                foreach(var c in surface.Chunks.Active) c.Renderer.forceRenderingOff=false;
                lod.Hold=false;
            }
            return new {Screen.width,Screen.height,control,rows};
        }
        finally
        {
            camera.clearFlags=flags;
            camera.backgroundColor=bg;
            surface.transform.rotation=q;
            hud.enabled=true;
            hud.SetMode(0);
            rig.FramePlanet();
        }
    }
}
