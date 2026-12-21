#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OrbitalApes.PlayTests
{
    public sealed partial class VenetsTests
    {
        [UnityTest] public IEnumerator HeavyLaunchNeedsARealSiteAndKeepsTheDraft()
        {
            string root=Path.Combine(Path.GetTempPath(),"OA-pad-campaign-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            try
            {
                view.MainMenu();yield return null;
                Tap("Новая программа");yield return null;
                Tap("Мои программы");yield return null;
                Tap("Программа 1");yield return null;
                Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Центр";
                Tap(Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Открыть с ")).name);
                yield return null;
                var c=view.Career;
                Tap("Собрать аппарат");view.CompleteTransition();yield return null;
                Tap("FolderOpen");yield return null;
                Tap("Стрела");yield return null;
                var d=view.Workbench.Drawing;
                string blueprint=d.Encode();
                var bill=new LaunchQuote(d);
                Assert.AreEqual(GroundService.Pad,c.Needs(bill));
                Assert.False(view.RollOut());
                Assert.Zero(c.Launches);
                Assert.AreEqual(SpaceProgram.Seed,c.Balance);
                yield return null;
                string Price(string prefix)=>Object.FindObjectsByType<Button>()
                    .Single(b=>b.name.StartsWith(prefix)).name;
                Tap(Price("Модернизировать"));yield return null;
                Tap("Отмена");yield return null;
                Assert.AreEqual(SpaceProgram.Seed,c.Balance);
                Tap(Price("Модернизировать"));yield return null;
                Tap(Price("Вложить "));yield return null;
                Assert.True(c.Built(GroundService.Pad));
                Assert.AreEqual(AccountKind.Facility,c.Payment(1).kind);
                Assert.AreEqual(21200,c.Balance);
                Assert.AreEqual(blueprint,view.Workbench.Drawing.Encode());
                Tap("Проверить смету");yield return null;
                Tap("Готово");yield return null;
                Tap("На стартовую А");yield return null;yield return null;
                Assert.True(view.LaunchLab);
                Assert.AreEqual(21200-bill.Total,c.Balance);
                Assert.AreEqual(1,c.Launches);
                view.EndTrial();yield return null;yield return null;
                Assert.True(view.LoadCenter());yield return null;
                Assert.True(view.LaunchLab);
                Assert.AreEqual(1,view.Center.Root.GetComponentsInChildren<MeshFilter>(true)
                    .Count(item=>item.sharedMesh && item.sharedMesh.name.Contains("WorksPad")));
                var copy=SpaceProgram.Open(root,1,view.Catalogue.Revision);
                Assert.AreEqual(c.Balance,copy.Balance);
                Assert.True(copy.Built(GroundService.Pad));
            }
            finally
            {
                view.EndTrial();
                view.ReviewArchive(new ResearchArchive());
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }

        [UnityTest] public IEnumerator UpgradedCampusUsesEachMeshOnceAndKeepsTheExistingPickTargets()
        {
            var root=Path.Combine(Path.GetTempPath(),"OA-buildings-"+System.Guid.NewGuid().ToString("N"));
            view.ReviewProgramRoot=root;
            try
            {
                view.MainMenu();yield return null;
                Tap("Новая программа");yield return null;
                Tap("Мои программы");yield return null;
                Tap("Программа 1");yield return null;
                Object.FindObjectsByType<InputField>().Single(t=>t.name=="Название программы").text="Эфир";
                Tap(Object.FindObjectsByType<Button>().Single(t=>t.name.StartsWith("Открыть с ")).name);
                yield return null;
                foreach(var project in PortProject.All)
                {
                    var mesh=Resources.Load<Mesh>("Works"+project.Service);
                    Assert.IsNotNull(mesh,project.Id);
                    Assert.AreEqual(1,mesh.subMeshCount);
                    Assert.Greater(mesh.vertexCount,80);
                    Assert.IsTrue(mesh.bounds.size.sqrMagnitude>0);
                }
                int colliders=view.Center.Colliders;
                Tap("Бюджет");yield return null;
                Tap("Инфраструктура");yield return null;
                foreach(var service in new[]{GroundService.Tracking,GroundService.Science,GroundService.Control})
                {
                    var site=PortProject.Get(service);
                    Tap(site.Title);yield return null;
                    Tap(Object.FindObjectsByType<Button>().Single(b=>b.name.StartsWith("Модернизировать")).name);
                    yield return null;
                    Tap(Object.FindObjectsByType<Button>().Single(b=>b.name.StartsWith("Вложить ")).name);
                    yield return null;
                    Assert.AreEqual(colliders,view.Center.Colliders);
                    Assert.AreEqual(1,view.Center.Root.GetComponentsInChildren<MeshFilter>(true)
                        .Count(m=>m.sharedMesh==Resources.Load<Mesh>("Works"+service)));
                }
                Tap("Включить профиль");yield return null;
                Assert.True(view.Research.Profile);
                Tap("На карте");yield return null;
                Assert.AreEqual(4,view.PortState.selected);
                Assert.AreEqual(14700,view.Career.Balance);
                var other=SpaceProgram.Create(root,2,"Вектор",view.Catalogue.Revision);
                Assert.Zero(other.Installed);
                Assert.False(other.Fund.Archive.Profile);
            }
            finally
            {
                view.EndTrial();
                view.ReviewArchive(new ResearchArchive());
                if(Directory.Exists(root))Directory.Delete(root,true);
            }
        }
    }
}
#endif
