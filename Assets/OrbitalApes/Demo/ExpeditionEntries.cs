using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;
using Entry=OrbitalApes.Celestial.ExpeditionNotebook.Page;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static string NoteLabel(string title,int length)=>title.Length<=length?title:title.Substring(0,length-1)+"…";

        void FreeWorkshop()
        {
            if(!atLaboratory || !AtCenter || !InRoom || Center.RoomId!=2 || (PortState.available&1)==0)return;
            bool blank=Workbench==null;
            CloseScience();
            SelectFacility(0);
            EnterFacility();
            CompleteTransition();
            if(blank)ClearVehicle();
            firstSensor=null;
        }

        void ReadPage(RectTransform root,Entry entry)
        {
            bool pinned=Journal.Pinned==entry;
            var p=ui.Panel(root,484,146,810,868,CardArt);
            var title=Paragraph(p,entry.Title,34,32,735,96,28);
            title.color=OaTheme.Text;
            title.font=ui.Kit.Face(700);
            var area=ui.Scroll(p,29,133,752,372,360);
            var body=Paragraph(area,entry.Body.Length>0?entry.Body:"Здесь можно описать замысел и записать свои выводы.",
                18,16,707,350,21);
            body.resizeTextForBestFit=false;
            body.lineSpacing=1.2f;
            float size=Math.Max(313,body.preferredHeight+8);
            body.rectTransform.sizeDelta=new Vector2(707,size);
            area.sizeDelta=new Vector2(742,size+32);
            ui.CaptionAt(p,"Комплект",37,555,201,19,Secondary,600);
            ui.CaptionAt(p,pinned?"Закреплено":"",460,555,314,17,OaTheme.Focus,600,TextAnchor.MiddleRight);
            var tools=entry.Sensors;
            string summary=tools.Count==0?"Приборы не выбраны":
                string.Join("    ·    ",tools.Select(k=>PartSpec.Get(k).Code));
            Paragraph(p,summary,37,582,725,66,21).color=OaTheme.Text;
            bool canBuild=atLaboratory && InRoom && Center.RoomId==2 && (PortState.available&1)!=0;
            if(canBuild)ui.Button(p,Workbench==null?"Собрать с нуля":"Вернуться к чертежу",36,662,737,61,
                FreeWorkshop,true,"Rocket",false,"Откроется цех. Состав аппарата останется на твой выбор.");
            else ui.CaptionAt(p,pinned?"В списке приборов отмечен твой комплект":"Закрепи страницу, чтобы видеть комплект в цехе и на борту",
                38,684,729,17,Secondary);
            ui.Rule(p,36,750,737);
            ui.Button(p,"Изменить",34,775,222,55,Journal.ReadOnly?null:()=>WriteNote(entry),false,"Pencil");
            ui.Button(p,pinned?"Открепить":"Закрепить",265,775,270,55,Journal.ReadOnly?null:()=>
            {
                Journal.Pin(pinned?null:entry.Id);
                confirmRemove=false;
                uiDirty=true;
            },false,"Target",pinned,"Отметить комплект в цехе и в полёте");
            ui.Button(p,confirmRemove?"Точно удалить?":"Удалить",545,775,228,55,Journal.ReadOnly?null:()=>
            {
                if(!confirmRemove){confirmRemove=uiDirty=true;return;}
                if(Journal.Remove(entry.Id))BrowseNote(Journal.Pages.FirstOrDefault());
                uiDirty=true;
            },false,null,false,"Удалится только заметка, все замеры останутся в архиве");
            AttachedReadings(root,entry);
        }

        void AttachedReadings(RectTransform root,Entry entry)
        {
            var p=ui.Panel(root,1318,146,555,868,CardArt);
            var links=entry.Links;
            ui.CaptionAt(p,"Мои замеры",29,54,366,24,null,700);
            ui.CaptionAt(p,links.Count.ToString(),436,54,87,20,Secondary,600,TextAnchor.MiddleRight);
            var current=Research.Lookup(pendingRecord)?.Data;
            if(current!=null)
            {
                bool saved=links.Contains(current.id);
                ui.CaptionAt(p,PartSpec.Get(current.kind).Code+"     "+FieldNotes.Value(current),31,105,490,19,OaTheme.Focus);
                ui.Button(p,saved?"Уже на странице":"Прикрепить замер",27,135,500,58,
                    saved || Journal.ReadOnly?null:()=>
                    {
                        if(Journal.Link(entry.Id,current.id,true))
                        {
                            linkOffset=links.Count/5;
                            pendingRecord=null;
                        }
                        uiDirty=true;
                    },!saved,"Plus");
            }
            else
            {
                var point=links.Select(x=>Research.Lookup(x)?.Data).LastOrDefault(RadarSurvey.Accepts);
                ui.Button(p,"Архив измерений",27,114,point==null?500:249,58,()=>ChangeSciencePage(LabPage.Archive),false,OaSymbols.Archive);
                if(point!=null)ui.Button(p,"Сравнить H2",286,114,240,58,()=>OpenRadar(point,entry.Id),false,"LocateFixed",false,
                    "Только замеры с этой страницы");
            }
            ui.Rule(p,29,222,498);
            if(links.Count==0)
            {
                ui.Icon(p,"Link2",277,382,51,Secondary);
                Paragraph(p,"К любой записи из архива можно вернуться через блокнот. На странице замера нажми «В блокнот».",
                    58,457,439,180,21).alignment=Middle;
            }
            for(int i=0;i<5;i++)
            {
                int at=linkOffset*5+i;
                if(at>=links.Count)break;
                var id=links[at];
                var reading=Research.Lookup(id)?.Data;
                float y=242+110*i;
                if(reading!=null)
                {
                    var item=ui.Hit(p,"Замер "+id,23,y,437,97,()=>ChangeSciencePage(LabPage.Archive,reading),null,
                        FieldNotes.Area(reading)+"    /    "+FieldNotes.Coordinates(reading.latitude,reading.longitude)).transform;
                    ui.CaptionAt(item,PartSpec.Get(reading.kind).Code+"     "+FieldNotes.Value(reading),10,29,413,19,null,600);
                    ui.CaptionAt(item,reading.name+"    /    "+FieldNotes.Height(reading.altitude),10,66,412,17,Secondary);
                }
                else ui.CaptionAt(p,"Исходный замер недоступен",33,y+46,406,17,Warning);
                ui.Tool(p,"X",499,y+46,Journal.ReadOnly?null:()=>
                {
                    if(Journal.Link(entry.Id,id,false))linkOffset=Math.Min(linkOffset,Math.Max(0,links.Count-2)/5);
                    uiDirty=true;
                },"Убрать со страницы. Сам замер останется в архиве");
            }
            NotebookPager(p,555,820,linkOffset,5,links.Count,i=>linkOffset=i);
        }
    }
}
