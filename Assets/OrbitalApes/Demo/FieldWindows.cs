using System;
using UnityEngine;
using OrbitalApes.Celestial;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        OaWindowDesk fieldDesk;
        OaToolWindow samples,controls;
        int fieldLayout=-1;
        double fieldTick;
        Action readSuitDesk;
        int selectedSample=-1;

        void CloseFieldWindows()
        {
            fieldDesk?.Dispose();
            controls=samples=null;
            fieldDesk=null;
            fieldLayout=-1;
            fieldFold=suitFold=false;
            selectedSample=-1;
            readSuitDesk=null;
        }

        void ShowBag(bool suit)
        {
            if(suit)suitFold=false;else fieldFold=false;
            var w=suit?controls:samples;
            if(w==null){fieldLayout=-1;return;}
            if(w.Folded)w.ToggleFold();
            else w.Focus();
        }

        void FoldPapers()
        {
            bool collapse=samples is {Folded:false,Pinned:false} || controls is {Folded:false,Pinned:false};
            if(samples is {Pinned:false} && samples.Folded!=collapse)samples.ToggleFold();
            if(controls is {Pinned:false} && controls.Folded!=collapse)controls.ToggleFold();
        }

        void UpdateFieldWindows()
        {
            if(!Outside || overlay || hide || namingFlag)
            {
                fieldDesk?.Display(false,page);
                return;
            }
            if(fieldDesk==null)fieldDesk=new OaWindowDesk(ui,"Окна скафандра");
            fieldDesk.Display(true,page);
            int layout=HashCode.Combine(PageBuilds,fieldFold,suitFold,selectedSample,Excursion.HandsFree,
                fieldKit.sending,flagRange<=1.3,fieldKit.data.Count);
            if(fieldLayout!=layout)
            {
                fieldLayout=layout;
                readSuitDesk=null;
                if(!fieldFold)
                {
                    if(samples==null)
                    {
                        samples=new OaToolWindow(fieldDesk,"Полевые приборы","Данные скафандра","Полевые данные",374,new(92,92));
                        samples.Closed=()=>{samples=null;fieldFold=true;};
                    }
                    BuildSampleSheet(samples);
                }
                if(!suitFold)
                {
                    if(controls==null)
                    {
                        controls=new OaToolWindow(fieldDesk,"Личный ранец","Скафандр","Скафандр",360,new(W-380,92));
                        controls.Closed=()=>{controls=null;suitFold=true;};
                    }
                    BuildPilotSheet(controls);
                }
                fieldDesk.Display(true,page);
                fieldTick=0;
            }
            if(Time.unscaledTimeAsDouble<fieldTick)return;
            fieldTick=Time.unscaledTimeAsDouble+.1;
            readSuitDesk?.Invoke();
        }

        void BuildPilotSheet(OaToolWindow window)
        {
            var p=window.Rebuild();
            var c=Excursion;
            ui.Icon(p,"Battery",30,82,21,Success);
            ui.CaptionAt(p,"ЗАРЯД",54,82,98,15,Secondary);
            var charge=ui.CaptionAt(p,"",150,82,187,16,null,700,TextAnchor.MiddleRight);
            var reserve=ui.Segments(p,21,104,318,12);
            ui.Icon(p,c.space?"FuelTank":"MapPin",30,150,22,OaTheme.Focus);
            var place=ui.CaptionAt(p,"",53,150,284,16);
            ui.Icon(p,"Radio",30,185,20,Lavender);
            var link=ui.CaptionAt(p,"",53,185,284,16);
            ui.Rule(p,18,211,324);
            ui.Button(p,c.lamp?"Фонарь вкл.":"Фонарь",17,229,157,48,HelmetLight,false,"Light",c.lamp,
                "Фонарь на шлеме   ·   L");
            if(c.Floating)
                ui.Button(p,"Вид на люк",183,229,160,48,FacePort,false,"Compass",false,
                    "Посмотреть в сторону капсулы без включения двигателя");
            else if(c.space)
                ui.Button(p,"Оттолкнуться",183,229,160,48,()=>PackJump(),false,null,false,
                    "Отпустить поручень   ·   Пробел").interactable=c.AtHatch && c.HandsFree;
            else if(c.mode==SuitMode.Swim)
                ui.Button(p,"Крупный план",183,229,160,48,FramePilot,false,"LocateFixed",false,
                    "Вернуть вид на скафандр   ·   C");
            else if(NearestFlag!=null && flagRange<=1.3)
                ui.Button(p,"Снять флаг",183,229,160,48,()=>WorkOutside(FieldTask.Stow),false,"Flag",false,
                    "Оставить запись в журнале").interactable=c.CanWalk && c.mode==SuitMode.Walk;
            else ui.Button(p,"Флаг",183,229,160,48,AskFlag,false,"Flag",false,
                "Дать месту имя и сохранить координаты в журнале").interactable=c.CanWalk && c.mode==SuitMode.Walk;
            bool boarding=c.CanBoard(SuitWorld);
            var primary=ui.Button(p,boarding?"В кабину":c.space?"Вернуть тросом":"Курс к кораблю",
                17,291,326,52,PilotPrimary,true,boarding?"Capsule":c.space?"RotateCcw":"Compass",false,
                boarding?"Подняться и закрыть люк   ·   F":c.space?"Подтянуться к поручню   ·   F":"Посмотреть в сторону люка   ·   F");
            primary.interactable=c.HandsFree;
            var tip=ui.CaptionAt(p,"",19,373,322,15,Secondary,600,Middle);
            window.SetHeight(399);
            readSuitDesk+=()=>{
                var l=SuitLink;
                double e=c.energy;
                reserve(e/CrewExcursion.Charge);
                charge.text=$"{e:0.0} Вт·ч    {e/CrewExcursion.Charge:0%}";
                place.text=c.space?$"Запас манёвра   {c.propellant:0.0} м/с":
                    $"{SuitSite.Latitude:F4}°     {SuitSite.Longitude:F4}°";
                link.text=l.State==LinkState.Ready?$"Венец    ·    {l.Rate:0.#} КиБ/с":
                    l.State==LinkState.Occulted?"Венец за горизонтом":"Вне зоны связи";
                link.color=l.State==LinkState.Ready?Success:Warning;
                tip.text=!c.HandsFree?SuitStatus():boarding?"Люк рядом   ·   F":c.space?"Страховка работает без топлива":"Подойди к лестнице   ·   F";
                window.Summary($"{CallSign}    ·    {e/CrewExcursion.Charge:0%}");
            };
        }

        void BuildSampleSheet(OaToolWindow window)
        {
            var p=window.Rebuild();
            var bag=fieldKit;
            var c=Excursion;
            void Tool(K k,string name,int col,int row)
            {
                string issue=SuitSite.Blocked(k,true);
                var b=ui.Button(p,name,16+col*175,68+row*52,167,45,()=>UseMeter(k),
                    false,OaSymbols.Part(k),false,issue??ScienceSpec.For(k).Brief);
                b.interactable=c.HandsFree && issue==null;
            }
            Tool(K.Gravimeter,"Гравитация",0,0);
            Tool(c.space?K.VacuumGauge:K.Barometer,c.space?"Вакуум":"Давление",1,0);
            int y=124;
            if(!c.space)
            {
                Tool(K.Thermometer,"Температура",0,1);
                string reason=SuitSite.Blocked(K.Sampler,true);
                ui.Button(p,c.mode==SuitMode.Swim?"Проба воды":"Грунт",191,120,167,45,()=>WorkOutside(FieldTask.Sample),
                    false,OaSymbols.Part(K.Sampler),false,reason??"Взять физический образец   ·   1 Вт·ч").interactable=
                    c.CanWalk && reason==null;
                y+=52;
                bool geo=(FlightSkills&Specialty.Geologist)!=0,bio=(FlightSkills&Specialty.Biologist)!=0;
                void Pair(FieldTask task,string title,int x,int width,K first)
                {
                    var role=CrewExcursion.Required(task);
                    var charge=CrewExcursion.Cost(task);
                    string problem=!c.OnDeck?"Спустись на поверхность":bag.data.Count+2>FieldBag.Limit?
                        "Нужно два места в ранце":c.energy<charge?"Не хватает заряда":SuitSite.Blocked(first,true);
                    ui.Button(p,title,x,y-4,width,45,()=>WorkOutside(task),false,Occupation(role),false,
                        problem??Practice(role)+$"   ·   {charge:0.##} Вт·ч").interactable=c.CanWalk && problem==null;
                }
                if(geo)Pair(FieldTask.Strata,bio?"Проба + g":"Проба и гравитация",16,bio?167:342,K.Sampler);
                if(bio)Pair(FieldTask.Habitat,geo?"T и давление":"Температура и давление",geo?191:16,geo?167:342,K.Barometer);
                if(geo || bio)y+=52;
            }
            ui.Rule(p,16,y+5,342);
            ui.CaptionAt(p,bag.stowed>0?"ЗАПИСИ":"В РАНЦЕ",21,y+34,128,15,Secondary);
            ui.CaptionAt(p,$"{bag.data.Count} из {FieldBag.Limit}",164,y+34,190,16,null,700,TextAnchor.MiddleRight);
            y+=60;
            int count=bag.data.Count;
            if(count==0)
            {
                ui.CaptionAt(p,c.space?"Измерь поле или остаточное":"Сними показания прибора",22,y+17,331,15,null,600,Middle);
                ui.CaptionAt(p,c.space?"давление на орбите":c.mode==SuitMode.Swim?"или возьми пробу воды":"или возьми пробу грунта",22,y+42,331,15,Secondary,500,Middle);
                y+=75;
            }
            else
            {
                if(selectedSample>=count)selectedSample=-1;
                int index=selectedSample<0?count-1:selectedSample;
                var r=bag.data[index];
                var peer=bag.Companion(index);
                bool paired=peer!=null;
                var line=ui.Panel(p,16,y,342,paired?112:83,Cell);
                ui.Icon(line,OaSymbols.Part(r.kind),28,26,21,Warning);
                ui.CaptionAt(line,ReadingLine(r),49,26,282,17,OaTheme.Text,700);
                if(paired)
                {
                    ui.Icon(line,OaSymbols.Part(peer.kind),28,56,19,OaTheme.Focus);
                    ui.CaptionAt(line,ReadingLine(peer),49,56,282,16,OaTheme.Focus,600);
                }
                var detail=r.Physical?$"Уклон {r.third:0.0}°   ·   "+(paired?$"{r.altitude:0.#} м":$"g {r.value:0.000} м/с²"):
                    $"{r.latitude:F4}°   {r.longitude:F4}°   ·   {r.altitude:0.#} м";
                ui.CaptionAt(line,detail,14,paired?86:57,315,14,Secondary);
                y+=paired?118:89;
                var prev=ui.Button(p,"",16,y,49,39,()=>selectedSample=(index+count-1)%count,false,"ArrowLeft");
                var next=ui.Button(p,"",309,y,49,39,()=>selectedSample=(index+1)%count,false,"ArrowRight");
                prev.gameObject.name="Предыдущая запись";
                next.gameObject.name="Следующая запись";
                prev.interactable=next.interactable=count>1;
                var status=ui.CaptionAt(p,"",70,y+20,234,15,OaTheme.Focus,600,Middle);
                readSuitDesk+=()=>status.text=$"{index+1} / {count}    ·    "+
                    (Research.Lookup(r.id)!=null?r.Physical?"Отправлен отчёт":"В архиве":index<bag.stowed?"В кабине":r.Physical?"Везти домой":"В ранце");
                y+=52;
            }
            var send=ui.Button(p,bag.sending?"Приостановить":"Передать в ЦУП",16,y,342,49,
                ()=>WorkOutside(FieldTask.Link),false,OaSymbols.Upload,bag.sending,"Грунт и вода остаются в ранце до возвращения");
            var link=ui.CaptionAt(p,"",18,y+75,338,15,Secondary,600,Middle);
            window.SetHeight(y+99);
            bool material=false;
            for(int i=bag.stowed;i<count;i++)material|=bag.data[i].Physical;
            readSuitDesk+=()=>{
                int n=bag.Pending(Research);
                send.interactable=c.HandsFree && n>0;
                link.color=material && !bag.sending?Warning:Secondary;
                link.text=bag.sending?(SuitLink.State==LinkState.Ready?$"Передаю   ·   {bag.uploaded:0.#} КиБ":"Жду связи с Венцом"):
                    material?n>0?"Для пробы нужен возврат в кабину":"Отчёт в ЦУП  ·  верни пробу в кабину":
                    n>0?"Можно передать или принести в кабину":count>0?"Все отчёты в ЦУП":"Показания сохранятся в ранце";
                window.Summary("Записей   "+count+"   /   "+FieldBag.Limit);
            };
        }
    }
}
