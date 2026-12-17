using System;
using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;
using Label=UnityEngine.UI.Text;
using Entry=OrbitalApes.Celestial.ExpeditionNotebook.Page;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        sealed class DraftPage
        {
            public string Title,Body,Id;
            public HashSet<K> Tools;
        }

        DraftPage writing;
        LabPage notesFrom;
        bool directNotes,confirmLoss,confirmRemove;
        string noteId,pendingRecord;
        int noteOffset,linkOffset;
        ExpeditionNotebook Journal=>Research.Notebook;

        void OpenNotebook(ScienceReading r=null,bool direct=false)
        {
            if(direct)OpenScience(true);
            if(!scienceOpen)return;
            directNotes=direct;
            notesFrom=labPage;
            labPage=LabPage.Notebook;
            pendingRecord=r?.id;
            var pick=Journal.Find(noteId)??Journal.Pinned??Journal.Pages.FirstOrDefault();
            BrowseNote(pick);
            if(pick==null && !Journal.ReadOnly)WriteNote(null);
        }

        void BrowseNote(Entry note)
        {
            writing=null;
            noteId=note?.Id;
            noteOffset=Math.Max(0,Research.Notebook.Pages.ToList().IndexOf(note))/8;
            linkOffset=0;
            confirmLoss=confirmRemove=false;
            uiDirty=true;
        }

        void WriteNote(Entry note)
        {
            writing=new DraftPage{Title=note?.Title??"",Body=note?.Body??"",Id=note?.Id,
                Tools=note==null?new HashSet<K>():new HashSet<K>(note.Sensors)};
            confirmLoss=confirmRemove=false;
            uiDirty=true;
        }

        void StoreNote()
        {
            var n=writing;
            var result=Journal.Save(n.Id,n.Title,n.Body,n.Tools.OrderBy(k=>k),pendingRecord);
            if(result!=null)
            {
                BrowseNote(result);
                pendingRecord=null;
                linkOffset=Math.Max(0,result.Links.Count-1)/5;
            }
            uiDirty=true;
        }

        void BackFromNotes()
        {
            if(writing!=null)
            {
                var old=Journal.Find(writing.Id);
                bool dirty=writing.Title!=(old?.Title??"") || writing.Body!=(old?.Body??"") ||
                    !writing.Tools.SetEquals(old?.Sensors??Array.Empty<K>());
                if(dirty && !confirmLoss){confirmLoss=true;uiDirty=true;return;}
                BrowseNote(Journal.Find(noteId));
                if(noteId!=null)return;
            }
            if(confirmRemove){confirmRemove=false;uiDirty=true;return;}
            if(directNotes)CloseScience();
            else {labPage=notesFrom;uiDirty=true;}
        }

        void NotebookKeys(Keyboard k)
        {
            if(k.escapeKey.wasPressedThisFrame)BackFromNotes();
            else if(writing!=null && k.ctrlKey.isPressed && k.enterKey.wasPressedThisFrame)StoreNote();
        }

        void NotebookScreen()
        {
            if(atLaboratory)SkyBackdrop();
            else ui.Image(page,null,0,0,W,H,new Color(Ink.r,Ink.g,Ink.b,.67f)).raycastTarget=true;
            var root=FitBoard(page,W,H);
            var active=Journal.Find(noteId);
            var header=ui.Panel(root,47,38,413,71,TileArt);
            ui.Tool(header,"ArrowLeft",37,35,BackFromNotes,"Назад    Esc");
            ui.CaptionAt(header,"Мои экспедиции",81,36,305,24,null,700);
            if(!atLaboratory)
            {
                var clock=ui.Button(root,"Пауза",1677,47,197,54,()=>{Clock.Toggle();uiDirty=true;},false,Clock.Paused?"Play-Bold":"Pause");
                var label=clock.GetComponentInChildren<Label>();
                onTelemetry+=()=>label.text=Clock.Paused?"Продолжить":Clock.Rate+"×    Пауза";
            }
            if(Journal.Error!=null)ui.CaptionAt(root,Journal.Error,508,76,1082,20,Warning);

            if(writing!=null){WritePage(root);return;}
            var list=ui.Panel(root,47,146,413,868,CardArt);
            ui.Button(list,"Новая запись",22,23,369,62,Journal.ReadOnly?null:()=>WriteNote(null),false,"Plus");
            var pages=Journal.Pages;
            for(int i=0;i<8;i++)
            {
                int at=i+noteOffset*8;
                if(at>=pages.Count)break;
                var entry=pages[at];
                var row=ui.Hit(list,"Запись "+entry.Id,16,112+i*84,381,77,()=>BrowseNote(entry),
                    entry==active?Active:null,entry.Title).transform;
                ui.CaptionAt(row,NoteLabel(entry.Title,26),18,24,318,19,null,600);
                ui.CaptionAt(row,$"Приборы   {entry.Sensors.Count}     /     Замеры   {entry.Links.Count}",18,53,333,16,Secondary);
                if(entry==Journal.Pinned)ui.Icon(row,"Target",354,35,20);
            }
            NotebookPager(list,413,821,noteOffset,8,pages.Count,i=>noteOffset=i);
            if(active!=null)ReadPage(root,active);
            else ui.CaptionAt(root,"Здесь будут твои заметки",547,511,1197,27,Secondary,600,Middle);
        }

        void NotebookPager(Transform p,int width,float y,int current,int span,int count,Action<int> go)
        {
            int pages=(count+span-1)/span;
            if(pages<2)return;
            if(current>0)ui.Tool(p,"ChevronLeft",47,y,()=>{go(current-1);uiDirty=true;},"Предыдущие");
            ui.CaptionAt(p,$"{current+1}     /     {pages}",84,y,width-168,17,Secondary,600,Middle);
            if(current<pages-1)ui.Tool(p,"ChevronRight",width-47,y,()=>{go(current+1);uiDirty=true;},"Следующие");
        }

        void WritePage(RectTransform root)
        {
            var draft=writing;
            var p=ui.Panel(root,47,146,1194,868,CardArt);
            ui.CaptionAt(p,draft.Id==null?"Новая запись":"Правка записи",44,62,1060,30,null,700);
            ui.CaptionAt(p,"Название",45,134,700,17,Secondary);
            var name=ui.Field(p,draft.Title,43,160,1105,false);
            name.name="Название экспедиции";
            name.characterLimit=ExpeditionNotebook.TitleLimit;
            name.textComponent.fontSize=21;
            ui.CaptionAt(p,"Замысел, маршрут или выводы",45,253,940,18,Secondary);
            var text=ui.Field(p,draft.Body,43,280,1105,false);
            text.name="Заметки экспедиции";
            text.lineType=InputField.LineType.MultiLineNewline;
            text.characterLimit=ExpeditionNotebook.TextLimit;
            text.GetComponent<RectTransform>().sizeDelta=new Vector2(1105,353);
            text.textComponent.alignment=TextAnchor.UpperLeft;
            text.textComponent.font=ui.Kit.Face(500);
            text.textComponent.fontSize=21;
            text.textComponent.lineSpacing=1.23f;
            text.textComponent.rectTransform.anchoredPosition=new Vector2(18,-16);
            text.textComponent.rectTransform.sizeDelta=new Vector2(1069,321);
            var length=ui.CaptionAt(p,"",938,665,207,16,Secondary,500,TextAnchor.MiddleRight);
            var edited=ui.CaptionAt(p,"",43,667,867,17,Secondary);
            if(pendingRecord!=null)edited.text="К записи будет прикреплён выбранный замер из архива.";
            void Counter()=>length.text=$"{draft.Body.Length} / {ExpeditionNotebook.TextLimit}";
            Counter();
            ui.Rule(p,44,713,1105);
            var cancel=ui.Button(p,confirmLoss?"Отменить правки?":"Отмена",42,758,268,63,BackFromNotes,false,"X");
            var save=ui.Button(p,"Сохранить запись",806,758,342,63,StoreNote,true,"Save",false,"Сохранить    Ctrl + Enter");
            var warning=ui.CaptionAt(p,confirmLoss?"Повторное нажатие отменит правки":"",334,789,451,18,Warning);
            void Edited()
            {
                save.interactable=!string.IsNullOrWhiteSpace(draft.Title) && !Journal.ReadOnly;
                if(!confirmLoss)return;
                cancel.GetComponentInChildren<Label>().text="Отмена";
                warning.text="";
                confirmLoss=false;
            }
            save.interactable=!string.IsNullOrWhiteSpace(draft.Title) && !Journal.ReadOnly;
            name.onValueChanged.AddListener(v=>{draft.Title=v;Edited();});
            text.onValueChanged.AddListener(v=>{draft.Body=v;Edited();Counter();});

            var kit=ui.Panel(root,1264,146,609,868,CardArt);
            ui.CaptionAt(kit,"Мой комплект",38,60,499,25,null,700);
            ui.CaptionAt(kit,"Необязательно. Состав аппарата меняешь ты.",38,105,542,18,Secondary);
            int i=0;
            foreach(var part in PartSpec.All.Where(s=>s.Instrument))
            {
                var kind=part.Kind;
                int y=149+i++*53;
                Image tick=null;
                var line=ui.Hit(kit,"В комплект "+part.Code,26,y,555,49,()=>
                {
                    if(!draft.Tools.Add(kind))draft.Tools.Remove(kind);
                    tick.enabled=draft.Tools.Contains(kind);
                    Edited();
                }).transform;
                tick=ui.Icon(line,"Check",525,24,24,OaTheme.Focus);
                tick.enabled=draft.Tools.Contains(kind);
                ui.CaptionAt(line,part.Code,19,25,76,18,Secondary);
                ui.CaptionAt(line,part.Name,95,25,388,20);
            }
        }
    }
}
