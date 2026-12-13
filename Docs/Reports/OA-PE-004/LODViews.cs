using System.Collections.Generic;
using System.Threading.Tasks;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class LODViews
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
            surface.SetAutomatic(LODSettings.Preset(LODPreset.Balanced));
            surface.Chunks.Diagnostics(1,false,false);
            var lod=surface.Scheduler;
            var rays=new[]{new double3(0,.25,-1),new double3(1,.25,-1),new double3(1,1,-1)};
            for (int i=0;i<3;i++)
            {
                surface.transform.rotation=i==0 ? Quaternion.identity : Quaternion.Euler(23,-51,17);
                var dir=math.mul(ChunkManager.Rotation(surface.transform.rotation),math.normalize(rays[i]));
                foreach(int h in new[]{100000,10,100000})
                {
                    rig.Eye.Global=rig.Body.Global+dir*(surface.RadiusMetres+h);
                    rig.transform.rotation=Quaternion.LookRotation((float3)(-dir),Vector3.up);
                    rig.Space.Synchronize();
                    int holes=0,frames=0,idle=0,changes=0,previous=lod.Splits+lod.Merges;
                    do
                    {
                        if (frames%7==3) rig.ForceShift();
                        await Frame();
                        holes+=Count();
                        if(lod.Splits+lod.Merges!=previous) changes++;
                        previous=lod.Splits+lod.Merges;
                        frames++;
                        idle=lod.Pending==0 && !lod.Busy ? idle+1 : 0;
                    } while (frames<180 && idle<4);
                    rows.Add(new {i,h,frames,holes,changes,settled=idle>=4,lod.MaxLevel,lod.Visible});
                    if (i==1 && h==10)
                    {
                        lod.Hold=true;
                        foreach(var c in surface.Chunks.Active) c.Renderer.forceRenderingOff=true;
                        try {await Frame(); control=Count();}
                        finally
                        {
                            foreach(var c in surface.Chunks.Active) c.Renderer.forceRenderingOff=false;
                            lod.Hold=false;
                        }
                    }
                }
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
