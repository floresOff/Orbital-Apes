using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Run from a fresh Play session in Elyria. Captures real frames, no scene edits.
public static class SeamViews
{
    const string Root = "Docs/Reports/OA-PE-003/R1/";
    const int W = 480, H = 270;

    static async Task Wait()
    {
        int f = Time.frameCount;
        while (Time.frameCount < f + 2) await Task.Yield();
    }

    static void Copy(Texture2D shot, Texture2D sheet, int x, int row)
    {
        var old = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(W,H,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
        Graphics.Blit(shot,rt);
        RenderTexture.active = rt;
        sheet.ReadPixels(new Rect(0,0,W,H), x*W, sheet.height - (row+1)*H, false);
        RenderTexture.active = old;
        RenderTexture.ReleaseTemporary(rt);
    }

    static void Save(Texture2D sheet, string name)
    {
        sheet.Apply();
        File.WriteAllBytes(Root + name + ".png", sheet.EncodeToPNG());
        Object.Destroy(sheet);
    }

    public static async Task<object> Run()
    {
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        var rig = Object.FindAnyObjectByType<ElyriaCamera>();
        var hud = rig.GetComponent<SurfaceDiagnostics>();
        var camera = rig.GetComponent<Camera>();
        var surface = rig.planet;
        var m = surface.Chunks;
        var material = surface.GetComponent<MeshRenderer>().sharedMaterial;
        var plain = new Material(Shader.Find("Orbital Apes/Surface Plain"));
        var flags = camera.clearFlags;
        var background = camera.backgroundColor;
        var original = surface.transform.rotation;
        var rows = new List<object>();
        int control = 0;
        var overview = new Texture2D(2*W,2*H,TextureFormat.RGB24,false);
        var heights = new[] {1000,100,10,1};
        var rays = new[] {new double3(0,.25,-1),new double3(1,.25,-1),new double3(1,1,-1)};
        try
        {
            hud.enabled = false;
            surface.SetChunks(2,16);
            m.Diagnostics(1,true,true);
            camera.clearFlags = CameraClearFlags.SolidColor;
            for (int rot=0;rot<2;rot++)
            for (int mat=0;mat<2;mat++)
            {
                var sheet = new Texture2D(3*W,4*H,TextureFormat.RGB24,false);
                var q = rot == 0 ? Quaternion.identity : Quaternion.Euler(23,-51,17);
                surface.transform.rotation = q;
                var axes = ChunkManager.Rotation(surface.transform.rotation);
                foreach(var c in m.Active) c.Renderer.sharedMaterial = mat==0 ? material : plain;
                for (int view=-1;view<12;view++)
                {
                    bool home = view < 0;
                    camera.backgroundColor = home ? background : Color.magenta;
                    int height = home ? 0 : heights[view/3];
                    if (home) rig.FramePlanet();
                    else
                    {
                        var dir = math.mul(axes, math.normalize(rays[view%3]));
                        rig.Eye.Global = rig.Body.Global + dir * (surface.RadiusMetres + height);
                        Vector3 normal = (float3)dir;
                        var up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
                        if (up.sqrMagnitude < .01f) up = Vector3.ProjectOnPlane(Vector3.right,normal).normalized;
                        rig.transform.rotation = Quaternion.LookRotation(-normal,up);
                    }
                    var origin = math.round(rig.Eye.Global);
                    for (int shift=0;shift<2;shift++)
                    {
                        rig.Space.ShiftTo(origin + shift * new double3(32,-17,7));
                        await Wait();
                        await Awaitable.EndOfFrameAsync();
                        var shot = ScreenCapture.CaptureScreenshotAsTexture();
                        var pixels = shot.GetPixels32();
                        int sky = 0, checkedPixels = 0;
                        int w = shot.width, h = shot.height;
                        int radius = (int)(h * .36);
                        var bg = pixels[0];
                        for(int y=0;y<h;y++)
                        for(int x=0;x<w;x++)
                        {
                            if (home && (x-w/2)*(x-w/2)+(y-h/2)*(y-h/2) > radius*radius) continue;
                            var p = pixels[y*w+x];
                            checkedPixels++;
                            if (home ? (p.r==bg.r && p.g==bg.g && p.b==bg.b)
                                     : (p.r > 235 && p.g < 30 && p.b > 235)) sky++;
                        }
                        rows.Add(new {rot,mat,view,height,shift,checkedPixels,sky});
                        if (shift == 1)
                        {
                            if (home) Copy(shot,overview,mat,rot);
                            else Copy(shot,sheet,view%3,view/3);
                        }
                        Object.Destroy(shot);
                        if (view == 9 && shift == 1 && mat == 1 && rot == 1)
                        {
                            var test = m.Find(m.Selected).Renderer;
                            test.enabled = false;
                            try
                            {
                                await Wait();
                                await Awaitable.EndOfFrameAsync();
                                var missing = ScreenCapture.CaptureScreenshotAsTexture();
                                foreach (var c in missing.GetPixels32())
                                    if (c.r > 235 && c.g < 30 && c.b > 235) control++;
                                Object.Destroy(missing);
                            }
                            finally { test.enabled = true; }
                        }
                    }
                }
                Save(sheet,(mat==0?"Check":"Plain") + (rot==0?"Identity":"Rotated"));
            }
            Save(overview,"Overview");
            return new {Screen.width,Screen.height,control,rows};
        }
        finally
        {
            foreach(var c in m.Active) c.Renderer.sharedMaterial = material;
            surface.transform.rotation = original;
            camera.backgroundColor = background;
            camera.clearFlags = flags;
            hud.enabled = true;
            hud.SetMode(0);
            rig.FramePlanet();
            Object.Destroy(plain);
        }
    }
}
