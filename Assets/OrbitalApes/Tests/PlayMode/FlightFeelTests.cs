#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using OrbitalApes.Demo;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OrbitalApes.PlayTests
{
    public sealed class FlightFeelTests
    {
        static readonly double3 Side=new(1,0,0);
        readonly FeelSettings config=new();
        FlightFeelSystem Run(int fps,double power)
        {
            var feel=new FlightFeelSystem();
            for(int i=0;i<fps;i++) feel.Sample(new FlightSignals{Power=power,Spool=power},1d/fps,config);
            return feel;
        }

        [Test] public void ContinuousResponseAcrossRates()
        {
            var a=Run(30,.2);
            var b=Run(60,.5);
            var c=Run(144,1);
            Assert.Less(a.Motor,b.Motor);
            Assert.Less(b.Motor,c.Motor);
            Assert.Less(math.distance(c.Wave,Run(30,1).Wave),1e-10);
            Assert.AreEqual(c.Wave,Run(144,1).Wave);
            var before=c.Wave;
            c.Sample(default,0,config);
            Assert.AreEqual(before,c.Wave);
            c.Sample(default,.001,config);
            Assert.Greater(c.Motor,.99);
            for(int i=0;i<300;i++) c.Sample(default,1d/60,config);
            Assert.Less(math.length(c.Wave),1e-7);
        }

        [Test] public void QLoadContactAndAccessibility()
        {
            var feel=Run(60,0);
            var input=new FlightSignals{Rho=.5,Q=21000,Mach=2,G=5,Acceleration=Side*50};
            feel.Sample(input,.05,config);
            Assert.Greater(feel.Air,.1);
            Assert.Greater(feel.Load,.1);
            Assert.Less(feel.Drift.x,0);
            input.Cues=RecoveryCue.Hard|RecoveryCue.Foot;
            feel.Sample(input,.016,config);
            Assert.Greater(feel.Kick,1);
            feel.Sample(input,.016,config);
            Assert.Less(feel.Kick,1.1);
            var quiet=new FeelSettings{Reduced=true};
            foreach(FlightShot shot in System.Enum.GetValues(typeof(FlightShot)))
            {
                Assert.AreEqual(double3.zero,feel.Offset(quiet,Side,shot));
                var offset=feel.Offset(config,Side,shot);
                Assert.IsTrue(math.all(math.isfinite(offset)));
                Assert.Less(math.length(offset),.051);
            }
            Assert.AreEqual(double3.zero,Run(60,1).Offset(new FeelSettings{Shake=false},Side,FlightShot.Follow));
        }

        [Test] public void SilentVacuumAndStereoDistance()
        {
            var f=Run(60,1);
            var pair=new float[4800];
            float Energy(double rho,double range,bool cinema=false)
            {
                new FlightSynth().Render(pair,48000,FlightMix.At(f,new FeelSettings{Cinematic=cinema},rho,range,.7f));
                float a=0,b=0;
                for(int i=0;i<pair.Length;i+=2){a+=pair[i]*pair[i];b+=pair[i+1]*pair[i+1];}
                if(a>0) Assert.Greater(b,a);
                return a+b;
            }
            Assert.Zero(Energy(0,30));
            Assert.Greater(Energy(0,30,true),0);
            Assert.Greater(Energy(1,30),Energy(1,170));
        }

        [Test] public void PrimeDoesNotReplaySavedEvents()
        {
            var feel=new FlightFeelSystem();
            var x=new FlightSignals{Cues=RecoveryCue.Separation|RecoveryCue.Shock,Released=true,Power=.8,Contact=true};
            feel.Prime(x);
            feel.Sample(x,.02,config);
            Assert.Zero(feel.Kick);
            x.Cues|=RecoveryCue.Critical;
            feel.Sample(x,.02,config);
            Assert.Greater(feel.Kick,0);
        }

        [UnityTest] public IEnumerator SpentPropellantDoesNotContributeToImpact()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var view=Object.FindAnyObjectByType<AurelisView>();
            view.Clock.SetRate(0);
            view.Clock.Seek(default);
            yield return null;
            view.RunLaunch();
            var s=view.ContactFlight;
            var motor=s.Motor;
            motor.Released=true;
            motor.Fuel=14500;
            var orders=s.Orders;
            orders.Ignition=orders.Clamp=false;
            orders.Assist=Sas.Manual;
            s.ResumePowered(view.Snapshot,view.Snapshot.Instant,0,1,PhysicsMode.Active,s.AirState,motor,
                orders,ContactPhase.Free,default);
            Assert.True(s.Advance(CelestialEphemeris.EvaluateAll(view.Catalogue,SimulationInstant.FromSeconds(2)),200));
            var hit=s.LastImpact;
            Assert.Greater(hit.NormalSpeed,1);
            var expected=ContactLaw.Resolve(hit.RelativeVelocity,hit.Normal,s.Material,true);
            Assert.Less(math.distance((expected-hit.RelativeVelocity)*17500,hit.Impulse),1e-6);
            view.EndTrial();
        }

        [UnityTest] public IEnumerator CameraMapShiftAndSaveDoNotSteer()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Aurelis.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var view=Object.FindAnyObjectByType<AurelisView>();
            view.RunLaunch();
            view.AutoLaunch();
            view.Clock.SetRate(0);
            view.Clock.Seek(SimulationInstant.FromSeconds(view.Snapshot.Instant.Total+2));
            yield return null;
            var s=view.ContactFlight;
            var position=s.Working.Position;
            var velocity=s.Working.Velocity;
            var fuel=s.Motor.Fuel;
            for(int i=0;i<4;i++){view.CycleShot();yield return null;}
            view.CentreTrial();
            yield return null;
            Assert.True(view.IsMap);
            Assert.False(GameObject.Find("Wash"));
            view.WatchProbe();
            view.Eye.Origin.ShiftTo(view.Eye.Global+Side*50000);
            yield return null;
            Assert.AreEqual(position,s.Working.Position);
            Assert.AreEqual(velocity,s.Working.Velocity);
            Assert.AreEqual(fuel,s.Motor.Fuel);
            Assert.True(view.RestoreFlight(view.CaptureFlight()));
            yield return null;
            Assert.AreEqual(position,view.ContactFlight.Working.Position);
            view.EndTrial();
            yield return null;
            Assert.False(GameObject.Find("Nozzle light"));
        }
    }
}
#endif
