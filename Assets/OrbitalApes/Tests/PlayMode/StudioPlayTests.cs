#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator StudioFromVenetsToEvidenceToDraft()
        {
            var a=new ResearchArchive();
            view.ReviewArchive(a);
            view.SelectFacility(0);view.EnterFacility();view.CompleteTransition();
            yield return null;
            var draft=view.Workbench.Drawing.Encode();
            view.SelectFacility(2);view.EnterFacility();view.CompleteTransition();
            yield return null;
            Tap("Лаборатория");yield return null;
            bool Has(string label)=>Object.FindObjectsByType<Text>().Any(t=>t.text==label);
            Assert.True(Has("Свободная экспедиция"));
            Assert.False(Has("Доска"),"Empty research should not offer an empty board");
            Assert.IsNull(a.Graph.Active);
            Tap("Идеи для старта");yield return null;
            Assert.True(Has("Слои воздуха"));
            var frame=view.Snapshot;
            foreach(double altitude in new[]{100d,4000})
            {
                var place=new ScienceSite(frame,view.Catalogue.Index("elyria"),
                    new Cartesian(new double3(frame["elyria"].Body.Radius+altitude,0,0),double3.zero),double3x3.identity);
                var r=ScienceReading.Measure(ModuleKind.Densimeter,place,default);
                r.flight=System.Guid.NewGuid().ToString("N");
                r.id=System.Guid.NewGuid().ToString("N");
                Assert.True(a.Receive(r,false));
                Assert.True(a.Study(r.id));
            }
            // Injected measurements become visible when the index refreshes.
            for(int i=0;i<12 && !Has("Доска");i++)yield return null;
            Assert.True(Has("Доска"));
            Tap("Доска");yield return null;
            Assert.IsTrue(Has("Плотность, кг/м³"));
            Tap("Иллюстрация");yield return null;
            Assert.IsTrue(Has("Показания"));
            Tap("Проверить гипотезу");yield return null;
            Assert.True(Has("Научный журнал"));
            Assert.AreEqual(1,a.Graph.Reviewed);
            Tap("В лабораторию");yield return null;
            Canvas.ForceUpdateCanvases();
            var lines=Object.FindObjectsByType<CanvasRenderer>().Where(x=>x.name=="Связи").ToArray();
            Assert.GreaterOrEqual(lines.Length,2);
            Assert.True(lines.All(x=>x.GetMesh().vertexCount>0));
            Tap("SlidersHorizontal");yield return null;
            Tap("Фильтр Планетология");yield return null;
            Tap("Показать");yield return null;
            Tap("Search");yield return null;
            var field=Object.FindObjectsByType<InputField>().Single();
            field.text="м3 высота спада";
            Tap("Применить поиск");yield return null;
            Assert.True(Has("Высота спада"));
            Tap("Исходный замер");yield return null;
            Assert.True(Has("Архив открытий"));
            Tap("Лаборатория");yield return null;
            Tap("План");yield return null;
            Assert.IsNull(a.Graph.Active);
            var visit=Object.FindObjectsByType<Button>().Single(b=>b.name.StartsWith("В цех   /"));
            visit.onClick.Invoke();yield return null;
            Assert.AreEqual(Inquiry.Scale,a.Graph.Active.Kind);
            Assert.IsFalse(view.ScienceOpen);
            Assert.AreEqual(draft,view.Workbench.Drawing.Encode());
            Assert.True(Has("План исследований"));
            Tap("К чертежу");yield return null;
            Assert.AreEqual(0,view.Center.RoomId);
        }
    }
}
#endif
