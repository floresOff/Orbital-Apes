using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Unity.Mathematics;
using System.Threading.Tasks;
using UnityEditor;

public static class InputCheck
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
            await Press(Key.Digit2);
            double low = rig.Altitude;
            await Press(Key.Digit3);
            double far = rig.Distance;
            await Press(Key.Digit4);
            var position = rig.Eye.Global;
            double near = rig.Altitude;
            int previous = rig.Space.ShiftCount;
            await Press(Key.R);
            double drift = math.distance(position,rig.Eye.Global);
            int shifts = rig.Space.ShiftCount - previous;
            await Press(Key.D);
            double movement = math.distance(position,rig.Eye.Global);
            await Press(Key.F);
            double home = rig.Altitude;
            double speed = rig.SpeedMetresPerSecond;
            InputSystem.QueueStateEvent(m,new MouseState{scroll=new Vector2(0,120)});
            await WaitFrames();
            double wheel = rig.SpeedMetresPerSecond/speed;
            var rotation=rig.transform.rotation;
            InputSystem.QueueStateEvent(m,new MouseState{delta=new Vector2(30,8)}.WithButton(MouseButton.Right));
            await WaitFrames();
            float angle=Quaternion.Angle(rotation,rig.transform.rotation);
            var start=rig.Eye.Global;
            InputSystem.QueueStateEvent(m,new MouseState{delta=new Vector2(38,10)}.WithButton(MouseButton.Left));
            await WaitFrames();
            double orbit=math.distance(start,rig.Eye.Global);
            double orbitError=math.abs(rig.Altitude-home);
            return new {low,far,near,drift,shifts,movement,home,wheel,angle,orbit,orbitError,
                passed=math.abs(low-100000)<.001 && math.abs(far-1e12)<.001 && math.abs(near-1)<.001 &&
                shifts==1 && drift<1e-6 && movement>0 && home>2e6 && wheel>1.4 && angle>0 && orbit>0 && orbitError<.001};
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
