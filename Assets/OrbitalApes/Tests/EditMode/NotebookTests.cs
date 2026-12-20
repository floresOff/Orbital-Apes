using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Tests
{
    public sealed class NotebookTests
    {
        string folder,file;
        ResearchArchive archive;
        ExpeditionNotebook pages=>archive.Notebook;

        [SetUp] public void SetUp()
        {
            folder=Path.Combine(Path.GetTempPath(),"OA-notes-"+Guid.NewGuid().ToString("N"));
            file=Path.Combine(folder,"science.log");
            archive=new ResearchArchive(file);
        }

        [TearDown] public void Close()
        {
            if(Directory.Exists(folder))Directory.Delete(folder,true);
        }

        [Test] public void NoGoalNoRewardNoSensorRequired()
        {
            var n=pages.Save(null,"  Найти бухту  ","Берег или лёд?\r\nСравнить тени");
            Assert.AreEqual("Найти бухту",n.Title);
            Assert.AreEqual(0,n.Sensors.Count);
            Assert.AreEqual("Берег или лёд?\nСравнить тени",n.Body);
            Assert.Null(pages.Pinned);
            Assert.True(pages.Pin(n.Id));
            Assert.AreEqual(n.Id,new ResearchArchive(file).Notebook.Pinned.Id);
            Assert.True(pages.Pin(null));
            Assert.Null(new ResearchArchive(file).Notebook.Pinned);
            Assert.False(File.Exists(file));
            Assert.Zero(archive.Points);
            Assert.Null(archive.Graph.Active);
            Assert.Zero(archive.Graph.Programs.Count);
        }

        [Test] public void EquipmentIsAdvisoryAndCannotModifyArchive()
        {
            var tools=new[]{K.Densimeter,K.Gravimeter,K.Densimeter};
            var p=pages.Save(null,"Проба","",tools);
            tools[0]=K.Telescope;
            CollectionAssert.AreEqual(new[]{K.Densimeter,K.Gravimeter},p.Sensors);
            Assert.True(pages.Pin(p.Id));
            var changed=pages.Save(p.Id,"Срез","Проверить за два полёта");
            Assert.AreEqual("Срез",pages.Pinned.Title);
            Assert.AreEqual(2,changed.Sensors.Count);
            Assert.AreEqual("Проба",p.Title);
            Assert.AreEqual("Срез",new ResearchArchive(file).Notebook.Pinned.Title);
            Assert.True(pages.Remove(p.Id));
            Assert.Null(pages.Pinned);
            Assert.Zero(new ResearchArchive(file).Notebook.Pages.Count);
        }

        [Test] public void OnlyDeliveredEvidenceCanBeAttachedAndNeverTwice()
        {
            var system=CelestialSystem.Aurelis(Resources.Load<TextAsset>("Aurelis").text);
            var frame=CelestialEphemeris.EvaluateAll(system,default);
            var site=new ScienceSite(frame,system.Index("elyria"),
                new Cartesian(new double3(frame["elyria"].Body.Radius+4000,0,0),double3.zero),double3x3.identity);
            var r=ScienceReading.Measure(K.Densimeter,site,default);
            r.id=Guid.NewGuid().ToString("N");r.flight=Guid.NewGuid().ToString("N");
            Assert.Null(pages.Save(null,"Неполученное","",firstReading:r.id));
            var entry=pages.Save(null,"Мои данные","");
            Assert.False(pages.Link(entry.Id,r.id,true));
            Assert.True(archive.Receive(r,false));
            int points=archive.Points;
            var bytes=File.ReadAllBytes(file);
            Assert.True(pages.Link(entry.Id,r.id,true));
            Assert.False(pages.Link(entry.Id,r.id,true));
            var second=pages.Save(null,"Другой вопрос","",firstReading:r.id);
            var copy=new ResearchArchive(file);
            Assert.AreEqual(1,copy.Notebook.Find(entry.Id).Links.Count);
            Assert.AreEqual(r.value,copy.Lookup(copy.Notebook.Find(second.Id).Links[0]).Data.value);
            Assert.True(pages.Link(entry.Id,r.id,false));
            Assert.True(pages.Remove(second.Id));
            Assert.AreEqual(points,archive.Points);
            Assert.False(archive.Lookup(r.id).Studied);
            CollectionAssert.AreEqual(bytes,File.ReadAllBytes(file));
        }

        [Test] public void DamagedOrNewerNotesDoNotOverwriteResearchOrTheBackup()
        {
            var p=pages.Save(null,"Тест","наблюдение");
            var good=File.ReadAllText(file+".notes");
            pages.Pin(p.Id);
            File.WriteAllText(file+".notes",good+"!");
            var copy=new ResearchArchive(file);
            Assert.True(copy.Notebook.ReadOnly);
            Assert.Null(copy.Notebook.Save(null,"Вторая",""));
            Assert.IsNull(copy.Error);
            Assert.AreEqual(good+"!",File.ReadAllText(file+".notes"));
            Assert.AreEqual(good,File.ReadAllText(file+".notes.bak"));
        }

        [Test] public void AStaleEditorCannotOverwriteChangesMadeSinceOpen()
        {
            var p=pages.Save(null,"Запись","");
            var second=new ResearchArchive(file).Notebook;
            pages.Save(p.Id,"Поправка","");
            Assert.False(second.Remove(p.Id));
            Assert.True(second.ReadOnly);
            Assert.AreEqual("Поправка",new ResearchArchive(file).Notebook.Pages.Single().Title);
        }

        [Test] public void BadInputDoesNotReplaceAnyPage()
        {
            var p=pages.Save(null,"Исходный","");
            Assert.Null(pages.Save(p.Id,"  ",""));
            Assert.Null(pages.Save(p.Id,"Слишком много",new string('я',ExpeditionNotebook.TextLimit+1)));
            Assert.Null(pages.Save(p.Id,"Мотор","",new[]{K.MotorS}));
            Assert.Null(pages.Save("missing","Изменить",""));
            Assert.False(pages.Pin("unknown"));
            Assert.AreEqual("Исходный",pages.Pages.Single().Title);
            var transient=new ResearchArchive();
            Assert.NotNull(transient.Notebook.Save(null,"Заметка",""));
            Assert.AreEqual("Исходный",new ResearchArchive(file).Notebook.Pages.Single().Title);
        }
    }
}
