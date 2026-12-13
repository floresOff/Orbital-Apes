using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Threading.Tasks;
using OrbitalApes.Demo;

public static class FlightCheck
{
    static async Task Frames()
    {
        int f = Time.frameCount;
        while (Time.frameCount < f + 6) await Task.Yield();
    }

    public static async Task<object> Run()
    {
        var game = UnityEditor.EditorWindow.GetWindow(typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView"));
        game.Focus();
        await Frames();
        var focused=Application.isFocused;
        var rig = Camera.main.GetComponent<ElyriaCamera>();
        var t = rig.transform;
        Camera.main.GetComponent<SurfaceDiagnostics>().SetMode(0);
        await Frames();
        var startFrame = Time.frameCount;
        var start = t.position;
        var speed = rig.SpeedMetresPerSecond;
        var k = InputSystem.AddDevice<Keyboard>();
        var m = InputSystem.AddDevice<Mouse>();
        void SelectDevices() { m.MakeCurrent(); k.MakeCurrent(); }
        InputSystem.onAfterUpdate += SelectDevices;
        try
        {
            var kbEnabled=k.enabled;
            var mouseEnabled=m.enabled;
            InputSystem.QueueStateEvent(k, new KeyboardState(Key.W));
            await Frames();
            InputSystem.QueueStateEvent(k, new KeyboardState());
            await Frames();
            var travelled = Vector3.Distance(start,t.position);
            InputSystem.QueueStateEvent(m, new MouseState {scroll = new Vector2(0,120)});
            await Frames();
            var accelerated = rig.SpeedMetresPerSecond;
            InputSystem.QueueStateEvent(m, new MouseState {scroll = new Vector2(0,-120)});
            await Frames();
            float initialAltitude = (start - rig.planet.transform.position).magnitude - rig.planet.RadiusMetres;
            var near = rig.planet.transform.position + (start - rig.planet.transform.position).normalized * (rig.planet.RadiusMetres + 50f);
            t.position = near;
            InputSystem.QueueStateEvent(k, new KeyboardState(Key.W, Key.LeftShift));
            await Frames();
            InputSystem.QueueStateEvent(k, new KeyboardState());
            await Frames();
            var stoppedAt = rig.Altitude;
            rig.FramePlanet();
            var rot = t.rotation;
            InputSystem.QueueStateEvent(m, new MouseState {delta = new Vector2(90,20)}.WithButton(MouseButton.Right));
            await Frames();
            var look = Quaternion.Angle(rot,t.rotation);
            var position = t.position;
            var alt = rig.Altitude;
            InputSystem.QueueStateEvent(m, new MouseState {delta = new Vector2(90,20)}.WithButton(MouseButton.Left));
            await Frames();
            var orbit = Vector3.Distance(position,t.position);
            var heightError = Mathf.Abs(alt-rig.Altitude);
            InputSystem.QueueStateEvent(m, new MouseState());
            InputSystem.QueueStateEvent(k, new KeyboardState(Key.F, Key.G));
            await Frames();
            InputSystem.QueueStateEvent(k, new KeyboardState());
            await Frames();
            var block = new MaterialPropertyBlock();
            rig.planet.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            var mode = block.GetFloat("_View");
            var resetError = Vector3.Distance(start,t.position);
            return new {focused,kbEnabled,mouseEnabled,startFrame, endFrame=Time.frameCount, initialAltitude, stoppedAt, travelled, speed, accelerated, look, orbit, heightError, resetError, mode,
                passed=stoppedAt > 0 && stoppedAt < 50 && travelled>0 && travelled < initialAltitude * 0.5f && accelerated>speed && look>0 && orbit>0 && heightError<1 && resetError<1 && mode==1};
        }
        finally
        {
            InputSystem.onAfterUpdate -= SelectDevices;
            InputSystem.RemoveDevice(m);
            InputSystem.RemoveDevice(k);
            rig.FramePlanet();
        }
    }
}
