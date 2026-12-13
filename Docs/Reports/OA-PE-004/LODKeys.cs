using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Unity.Mathematics;
using System.Threading.Tasks;
using UnityEditor;

public static class LODKeys
{
    static async Task Wait()
    {
        int f=Time.frameCount;
        while(Time.frameCount<f+6) await Task.Yield();
    }

    public static async Task<object> Run()
    {
        EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
        var rig = Object.FindAnyObjectByType<ElyriaCamera>();
        var p=rig.planet;
        var k=InputSystem.AddDevice<Keyboard>();
        void Select() => k.MakeCurrent();
        InputSystem.onAfterUpdate += Select;
        async Task Press(Key key)
        {
            InputSystem.QueueStateEvent(k,new KeyboardState(key));
            await Wait();
            InputSystem.QueueStateEvent(k,new KeyboardState());
            await Wait();
        }
        try
        {
            await Press(Key.Digit7);
            int fixedCount=p.Chunks.Count;
            await Press(Key.Digit9);
            bool automatic=p.Chunks.Automatic;
            await Press(Key.F1);
            int low=p.Settings.maxLevel;
            await Press(Key.F3);
            int high=p.Settings.maxLevel;
            await Press(Key.F2);
            int balanced=p.Settings.maxLevel;
            await Press(Key.L);
            bool hold=p.Scheduler.Hold;
            await Press(Key.L);
            await Press(Key.F4);
            bool flight=rig.Preset=="LOD SURVEY";
            var a=rig.Eye.Global-rig.Body.Global;
            await Press(Key.F5);
            double opposite=math.dot(math.normalize(a),math.normalize(rig.Eye.Global-rig.Body.Global));
            await Press(Key.Digit1);
            return new {fixedCount,automatic,low,high,balanced,hold,flight,opposite,
                passed=fixedCount==96 && automatic && low==7 && balanced==11 && high==13 &&
                hold && !p.Scheduler.Hold && flight && opposite < -.999};
        }
        finally
        {
            InputSystem.onAfterUpdate -= Select;
            InputSystem.RemoveDevice(k);
            rig.FramePlanet();
        }
    }
}
