#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using OrbitalApes.Planets;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class RocketPlayTests
    {
        AurelisView view;
        [UnitySetUp] public IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            view=Object.FindAnyObjectByType<AurelisView>();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
        }

        [UnityTest] public IEnumerator PadThroughCoastAndBack()
        {
            view.RunLaunch();
            var s=view.ContactFlight;
            Assert.True(view.LaunchLab);
            Assert.Greater(view.Ground.FineCount,0);
            Assert.False(s.Motor.Released);
            Assert.Less(math.distance(s.Local.Position-s.Motor.Mass.Centre*s.Rack.c2,s.Stand),.001);
            view.AutoLaunch();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            decimal t=0;
            bool underPower=false,above=false;
            while(t<326)
            {
                t+=t<2?.25m:t<130?1:3;
                view.Clock.Seek(SimulationInstant.FromSeconds(t));
                yield return null;
                s=view.ContactFlight;
                Assert.AreEqual((double)t,s.Elapsed,.0001);
                Assert.False(s.SurfaceBlocked);
                Assert.True(math.all(math.isfinite(s.Working.Velocity)));
                if(t==4)
                {
                    Assert.True(s.Motor.Released);
                    view.Eye.Origin.ShiftTo(view.Eye.Global+new double3(100000,5000,-4000));
                    Assert.False(s.Switch(PhysicsMode.Rails,view.Snapshot));
                }
                if(t==17)
                {
                    string save=view.CaptureFlight();
                    Assert.False(view.RestoreFlight(save.Replace("\"rocketVersion\":1","\"rocketVersion\":22")));
                    Assert.True(view.RestoreFlight(save));
                    Assert.AreEqual(s.Motor.Fuel,view.ContactFlight.Motor.Fuel);
                    Assert.AreEqual(s.AirState.Axes.c2,view.ContactFlight.AirState.Axes.c2);
                    Assert.AreEqual(s.Working.Position,view.ContactFlight.Working.Position);
                }
                if(t==50) view.CentreTrial();
                if(t==55){Assert.True(view.IsMap);view.WatchProbe();}
                if(s.Loads.Dynamic>10000 && s.Thrust>0) underPower=true;
                if(s.Loads.Air.Vacuum) above=true;
            }
            Assert.True(underPower && above);
            Assert.True(s.CanDrift);
            Assert.Zero(s.Thrust);
            view.Clock.SetRate(1000);
            yield return null;
            Assert.AreEqual(PhysicsMode.Rails,s.Mode);
            view.Clock.SetRate(0);
            view.Clock.Seek(view.Snapshot.Instant);
            var saved=view.CaptureFlight();
            var p=s.Working.Position;
            var fuel=s.Motor.Fuel;
            view.Clock.Jump(2100);
            yield return null;
            Assert.True(view.RestoreFlight(saved));
            yield return null;
            Assert.AreEqual(p,view.ContactFlight.Working.Position);
            Assert.AreEqual(fuel,view.ContactFlight.Motor.Fuel);
            view.Clock.SetRate(1);
            yield return null;
            Assert.AreEqual(PhysicsMode.Active,view.ProbeMode);
            view.EndTrial();
            Assert.False(view.LaunchLab);
        }

        [UnityTest] public IEnumerator StandRestartAndManual()
        {
            view.RunLaunch();
            var sim=view.ContactFlight;
            var cmd=sim.Orders;
            cmd.Clamp=true;cmd.Ignition=true;
            sim.Command(view.Snapshot,cmd);
            for(int i=1;i<=12;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(i*.2m));
                yield return null;
            }
            Assert.Greater(sim.Thrust,sim.Weight);
            Assert.False(sim.Motor.Released);
            cmd.Ignition=false;
            sim.Command(view.Snapshot,cmd);
            view.Clock.Seek(SimulationInstant.FromSeconds(2.7m));
            yield return null;
            Assert.Zero(sim.Thrust);
            cmd.Clamp=false;cmd.Ignition=true;
            sim.Command(view.Snapshot,cmd);
            for(int i=1;i<=12;i++)
            {
                view.Clock.Seek(SimulationInstant.FromSeconds(2.7m+i*.2m));
                yield return null;
            }
            Assert.True(sim.Motor.Released);
            // Test the same input path as the live pilot. A neutral keyboard releases the stick.
            var settings=InputSystem.settings;
            var oldRoute=settings.editorInputBehaviorInPlayMode;
            var oldFocus=settings.backgroundBehavior;
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                // Editor event routing depends on Game View focus in batch tests.
                Assert.True(view.CloseProbe && view.LaunchLab);
                settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.EnableDevice(keys);
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W,Key.D,Key.E));
                InputSystem.Update();
                keys.MakeCurrent();
                Assert.True(Keyboard.current.wKey.isPressed,"virtual keyboard W");
                yield return null;
                yield return null;
                Assert.AreEqual(Sas.Manual,sim.Orders.Assist);
                Assert.AreEqual(new double3(1),sim.Orders.Stick);
                view.Clock.Seek(SimulationInstant.FromSeconds(5.3m));
                yield return null;
                Assert.AreEqual(5.3,sim.Elapsed,.0001);
                Assert.Greater(math.length(sim.State.AngularVelocity),.001);
                InputSystem.QueueStateEvent(keys,new KeyboardState());
                InputSystem.Update();
                yield return null;
                yield return null;
                Assert.AreEqual(default(double3),sim.Orders.Stick);
            }
            finally
            {
                InputSystem.RemoveDevice(keys);
                settings.backgroundBehavior=oldFocus;
                settings.editorInputBehaviorInPlayMode=oldRoute;
            }
            view.RunAir(AirTrial.Wind);
            view.Clock.SetRate(0);
            yield return null;
            Assert.True(view.AirLab);
            Assert.False(view.LaunchLab);
            view.EndTrial();
        }
    }
}
#endif
