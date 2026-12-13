using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;

public static class ChunkDemoCheck
{
    static async Task WaitFrames(int count = 5)
    {
        int f=Time.frameCount;
        while(Time.frameCount < f + count) await Task.Yield();
    }

    public static async Task<object> Run()
    {
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        await WaitFrames();
        var rig = Object.FindAnyObjectByType<ElyriaCamera>();
        var k=InputSystem.AddDevice<Keyboard>();
        var m=InputSystem.AddDevice<Mouse>();
        void Select() {k.MakeCurrent(); m.MakeCurrent();}
        InputSystem.onAfterUpdate += Select;
        async Task Press(Key key)
        {
            InputSystem.QueueStateEvent(k,new KeyboardState(key));
            await WaitFrames();
            InputSystem.QueueStateEvent(k,new KeyboardState());
            await WaitFrames();
        }
        try
        {
            var p = rig.planet;
            var hud = rig.GetComponent<SurfaceDiagnostics>();
            var rows = new List<object>();
            bool passed = true;
            await Press(Key.G);
            await Press(Key.B);
            await Press(Key.H);
            int level = 0;
            foreach (var key in new[] {Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8})
            {
                await Press(key);
                await Awaitable.EndOfFrameAsync();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                var pixels = shot.GetPixels32();
                int w = shot.width, h = shot.height;
                Object.Destroy(shot);
                int holes = 0, interior = 0, diameter = 0;
                var sky = pixels[0];
                bool Empty(int i) => pixels[i].r == sky.r && pixels[i].g == sky.g && pixels[i].b == sky.b;
                for (int y = 0; y < h; y++)
                {
                    int left = y*w, right = left+w-1;
                    while (left <= right && Empty(left)) left++;
                    while (right > left && Empty(right)) right--;
                    diameter = Mathf.Max(diameter, right-left+1);
                    for (int i = left+2; i < right-1; i++)
                    {
                        interior++;
                        if (Empty(i)) holes++;
                    }
                }
                int chunks = p.Chunks.Count, triangles = p.TriangleCount;
                rows.Add(new {level,w,h,chunks,triangles,diameter,interior,holes});
                passed &= chunks == (6 << (2*level)) && triangles == 49152 &&
                    diameter > h/2 && diameter < h && interior > h*h/4 && holes == 0;
                level++;
            }
            await Press(Key.H);
            await Press(Key.B);
            await Press(Key.C);
            await Press(Key.Digit7);
            await Press(Key.RightBracket);
            int increased = p.Chunks.Cells;
            await Press(Key.LeftBracket);
            int restored = p.Chunks.Cells;
            var start = p.Chunks.Selected;
            var keep = p.Chunks.Find(start).Mesh;
            await Press(Key.LeftArrow);
            var pick = p.Chunks.Selected;
            var old = p.Chunks.Find(pick).Mesh;
            int builds = p.Chunks.Generations;
            await Press(Key.Enter);
            int delta = p.Chunks.Generations - builds;
            bool isolated = old == null && keep != null && keep == p.Chunks.Find(start).Mesh;
            passed &= increased == 32 && restored == 16 && !pick.Equals(start) && isolated && delta == 1;
            return new {rows,increased,restored,from=start.ToString(),to=pick.ToString(),delta,isolated,passed};
        }
        finally
        {
            InputSystem.onAfterUpdate -= Select;
            InputSystem.RemoveDevice(m);
            InputSystem.RemoveDevice(k);
            rig.FramePlanet();
        }
    }
}
