#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using OrbitalApes.Demo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        IEnumerator BoardSpectrum()
        {
            view.ReviewArchive(new ResearchArchive());
            view.FocusInterface=true;
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();yield return null;
            Tap("FolderOpen");yield return null;
            Tap("Спектр");yield return null;
            Tap("На стартовую А");yield return null;
            view.Clock.SetRate(0);
            yield return null;
        }

        [UnityTest] public IEnumerator FlightInstrumentAndPad()
        {
            yield return BoardSpectrum();
            yield return InterfaceReview("Instrument",3);
            var ball=GameObject.Find("Horizon").GetComponent<Graphic>();
            var display=ball.GetComponent<CanvasRenderer>();
            Assert.IsNotNull(display);
            var mesh=display.GetMesh();
            int faces=mesh?mesh.vertexCount:0;
            Assert.IsFalse(display.cull);
            Assert.AreEqual(1,display.materialCount);
            Assert.IsTrue(mesh.colors32.Any(t=>t.b>t.r+90 && t.a==255),"sky");
            Assert.IsTrue(mesh.colors32.Any(t=>t.r>225 && t.g>225),"grid");
            Assert.Greater(faces,100);
        }

        [UnityTest] public IEnumerator FlightMouseOrbitZoomAndReturn()
        {
            yield return BoardSpectrum();
            var mouse=InputSystem.AddDevice<Mouse>();
            var lens=view.GetComponent<Camera>();
            Vector2 a=new(Screen.width*.24f,Screen.height*.6f);
            Vector2 b=a+new Vector2(Screen.height*.64f,-Screen.height*.17f);
            bool raw=InputSystem.settings.scrollDeltaBehavior==
                InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer;
            void Move(Vector2 at,ushort buttons=0,Vector2 delta=default,float wheel=0)=>
                InputSystem.QueueStateEvent(mouse,new MouseState{position=at,buttons=buttons,delta=delta,
                    scroll=new Vector2(0,raw?wheel*120:wheel)});
            try
            {
                Move(a);yield return null;
                var flight=view.ContactFlight;
                var instant=flight.State.Instant;
                var orientation=lens.transform.rotation;
                float initial=view.Dolly;
                int layouts=view.PageBuilds;
                Move(a,wheel:-1);yield return null;yield return null;
                Assert.That(view.Dolly/initial,Is.InRange(1.13f,1.3f),"one wheel detent");
                Move(a,wheel:1);yield return null;yield return null;
                Assert.AreEqual(initial,view.Dolly,.001f);
                Move(a,2);yield return null;
                Move(b,2,b-a);yield return null;
                Move(b);yield return null;yield return null;
                Assert.Greater(view.CameraPitch,.45);
                Assert.Greater(Mathf.Abs(view.ArcTilt),1.65,"full orbit past the previous stop");
                Assert.Greater(Quaternion.Angle(orientation,lens.transform.rotation),45);
                Assert.Zero(view.InspectedId);
                yield return InterfaceReview("OrbitDrag",2);
                float from=view.ArcTilt;
                Move(a);yield return null;
                Move(a,1);yield return null;
                Move(b,1,b-a);yield return null;
                Move(b);yield return null;
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(from*Mathf.Rad2Deg,view.ArcTilt*Mathf.Rad2Deg)),Is.GreaterThan(45));
                Move(a,wheel:-3);yield return null;yield return null;
                Assert.Greater(view.Dolly,initial*1.5f);
                Assert.AreEqual(layouts,view.PageBuilds);
                var aim=new Vector3(view.ArcTilt,view.CameraPitch,view.Dolly);
                Tap("Map");yield return null;
                Assert.IsTrue(view.IsMap);
                Tap("К ракете    M");yield return null;yield return null;
                Assert.AreEqual(aim,new Vector3(view.ArcTilt,view.CameraPitch,view.Dolly));
                Assert.AreSame(flight,view.ContactFlight);
                Assert.AreEqual(instant,flight.State.Instant);
                Assert.IsTrue(view.Clock.Paused);
                yield return InterfaceReview("OrbitWide",2);
            }
            finally{InputSystem.RemoveDevice(mouse);}
        }
    }
}
#endif
