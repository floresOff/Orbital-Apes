using System;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool planningScience;
        int scienceStep,linkTrial,previewSensor;
        static readonly string[] Destinations={"Орбита   ·   200 км","Фобрис","Селена","Дальний космос   ·   1 ЭЕ"};

        internal void SciencePlan(bool open)
        {
            if(open)
            {
                CancelDrag();
                detailStats=snapMenu=showFiles=showTree=false;
                buildTool=BuildTool.Select;
                scienceStep=linkTrial=0;previewSensor=-1;
                showMission=Research.Graph.Active!=null || FirstGoal!=null;
            }
            planningScience=open;
            uiDirty=true;
        }

        void DrawManifest()
        {
            if(!AtCenter || !InRoom || Center.RoomId!=0){SciencePlan(false);return;}
            var plan=BuildPlan;
            bool probe=plan!=null && plan.PodRow<0;
            int n=(plan?.Stages.Count??0)-(probe?1:0);
            scienceStep=Math.Min(n,scienceStep);
            double distance=linkTrial switch
            {
                1=>Snapshot["phobris"].Body.Orbit.A,
                2=>Snapshot["selena"].Body.Orbit.A,
                3=>Snapshot["elyria"].Body.Orbit.A,
                _=>200000
            };
            var light=new StellarLight(Snapshot,Snapshot["elyria"].Position,-1,false);
            var kit=new ScienceManifest(LaunchDrawing,plan,scienceStep,light.Flux,distance,Research.LinkEquipment);
            var mission=Research.Graph.Active;
            ui.Image(page,null,0,0,W,H,new Color(Ink.r,Ink.g,Ink.b,.68f));
            var root=ui.Panel(page,W*.5f-678,H*.5f-414,1356,828,CardArt);
            ui.Icon(root,"ClipboardCheck",47,48,29,Lavender);
            ui.CaptionAt(root,"План исследований",78,37,390,25,null,700);
            var own=Journal.Pinned;
            ui.CaptionAt(root,own==null?draftName+"     /     Комплектация":"Мой комплект    ·    "+NoteLabel(own.Title,29),79,66,407,16,Secondary);
            void Step(int side){scienceStep=(scienceStep+side+n+1)%(n+1);previewSensor=-1;uiDirty=true;}
            ui.Tool(root,"ChevronLeft",531,49,()=>Step(-1),"Назад на этап");
            string leg=plan==null?"Черновик":scienceStep==0?"Старт":scienceStep==n?probe?"На аппарате":"Возврат капсулы":$"После разделения {scienceStep}";
            ui.CaptionAt(root,leg,567,48,310,21,null,700,TextAnchor.MiddleCenter);
            ui.Tool(root,"ChevronRight",915,49,()=>Step(1),"Следующий этап");
            ui.Button(root,"К чертежу",1133,23,195,52,()=>SciencePlan(false),false,"ArrowLeft",false,"Вернуться     Esc");
            ui.Rule(root,25,97,1306);
            void Stat(int x,string label,string value,Color color)
            {
                ui.CaptionAt(root,label,x,134,247,16,Secondary);
                ui.CaptionAt(root,value,x,171,245,24,color,700);
            }
            Stat(36,"Оборудование",$"{kit.Mass:N1} кг",OaTheme.Text);
            Stat(284,"Батареи",$"{kit.BatteryWh:N0} Вт·ч",kit.BatteryWh>0?OaTheme.Text:Warning);
            Stat(537,"Панели   /   до",$"{kit.PeakWatts:F0} Вт",OaTheme.Text);
            Stat(792,"Память на борту",kit.Slots+" зап.",OaTheme.Text);
            if(probe)Stat(1054,"Доставка",kit.Connected?"По радио":"Нет связи",kit.Connected?Success:Warning);
            else Stat(1054,"Вернётся с C1",kit.ReturningSlots+" зап.   /   "+(kit.Canisters>0?"1 проба":"без проб"),Success);
            ui.Rule(root,25,207,1306);
            ui.CaptionAt(root,"Приборы",35,245,254,21,null,700);
            if(own!=null)ui.Tool(root,OaSymbols.Notebook,453,47,()=>{noteId=own.Id;SciencePlan(false);OpenNotebook(direct:true);},"Мой блокнот");
            ui.CaptionAt(root,"Монтаж",388,245,142,15,Secondary);
            ui.CaptionAt(root,"Энергия",548,245,108,15,Secondary);
            ui.CaptionAt(root,"Радио",672,245,93,15,Secondary);
            if(kit.Sensors.Length==0)
                Paragraph(root,"На этом этапе датчиков нет. Полёт возможен и без них. Для замеров нужны прибор и питание, для передачи данных — подходящая антенна.",36,309,642,200,20);
            int i=0;
            if(previewSensor<0)
                previewSensor=Math.Max(0,Array.IndexOf(kit.Sensors,mission?.Source.First.kind??FirstGoal??default));
            previewSensor=Math.Min(previewSensor,Math.Max(0,kit.Sensors.Length-1));
            foreach(var kind in kit.Sensors)
            {
                int row=i++;
                var part=PartSpec.Get(kind);
                var exp=OrbitalApes.Celestial.Experiment.For(kind);
                bool present=kit.Returns.Contains(kind);
                var b=ui.Hit(root,"Расчёт "+part.Code,24,267+row*39,746,37,
                    ()=>{previewSensor=row;uiDirty=true;},previewSensor==row?Active:SecondaryButton);
                if(own?.Sensors.Contains(kind)==true)ui.Image(b.transform,null,3,10,3,22,OaTheme.Focus);
                ui.Icon(b.transform,OaSymbols.Part(kind),23,21,21,Lavender);
                ui.CaptionAt(b.transform,part.Code,41,21,48,17,Lavender,700);
                ui.CaptionAt(b.transform,part.Name,92,21,258,17,null,600);
                ui.CaptionAt(b.transform,present?"На капсуле":"На ступени",364,21,140,16,present?Success:Secondary);
                ui.CaptionAt(b.transform,exp.Joules+" Дж",524,21,117,16);
                ui.CaptionAt(b.transform,kit.Connected?$"{exp.KiB/kit.Rate:F1} с":"—",648,21,94,16);
            }
            var p=ui.Panel(root,798,235,532,564,TileArt);
            if(mission!=null || FirstGoal!=null)
            {
                ui.Button(root,showMission?"Связь":"Цель",967,23,145,52,()=>{showMission=!showMission;uiDirty=true;},false,showMission?"RadioTower":"Target");
                if(showMission)
                {
                    if(mission!=null)MissionReport(p,mission,kit);
                    else if(FirstGoal is { } goal)
                    {
                        var spec=PartSpec.Get(goal);
                        bool installed=Array.IndexOf(kit.Sensors,goal)>=0;
                        ui.CaptionAt(p,"Первая экспедиция",25,43,481,24,null,700);
                        ui.CaptionAt(p,spec.Code+"    /    "+spec.Name,25,101,452,20,OaTheme.Focus,700);
                        Paragraph(p,StarterSteps(goal),25,143,482,103,19);
                        ui.Rule(p,25,255,482);
                        ui.CaptionAt(p,installed?"Прибор на борту":"Добавь прибор в чертёж",25,298,480,21,installed?Success:Warning,700);
                        Paragraph(p,"В полёте открой науку клавишей N. Для анализа в Венце отправь показания по радио или верни капсулу с записями.",25,342,482,143,19);
                        ui.Button(p,"Убрать подсказку",25,485,480,53,()=>{firstSensor=null;showMission=false;uiDirty=true;},false,"X");
                    }
                    ui.CaptionAt(root,"Оценка на один проход без подзарядки. Радиолиния при прямой видимости.",33,801,748,16,Secondary);
                    return;
                }
            }
            ui.CaptionAt(p,"Линия до Венца",23,36,352,21,null,700);
            ui.Button(p,Destinations[linkTrial],21,64,489,48,()=>
            {
                linkTrial=(linkTrial+1)%Destinations.Length;
                uiDirty=true;
            },false,OaSymbols.Radio,false,"Изменить расчётную дистанцию");
            ui.CaptionAt(p,$"Расстояние    {distance*.001:N0} км",24,144,465,17,Secondary);
            ui.CaptionAt(p,kit.Connected?$"{PartSpec.Get(kit.Radio).Code}     /     {kit.Rate:N1} КиБ/с     /     {kit.RadioWatts:F1} Вт":
                "Нет антенны нужной дальности",24,179,480,19,kit.Connected?Success:Warning,700);
            ui.Rule(p,22,209,486);
            if(kit.Sensors.Length>0)
            {
                var kind=kit.Sensors[previewSensor];
                var spec=PartSpec.Get(kind);
                var r=OrbitalApes.Celestial.Experiment.For(kind);
                ui.Icon(p,OaSymbols.Part(kind),34,245,21,Lavender);
                ui.CaptionAt(p,spec.Code+"    /    "+spec.Name,56,245,455,20,null,700);
                ui.CaptionAt(p,$"{r.KiB} КиБ    /    {kit.Cost(kind):N0} Дж "+(kit.Connected?"с передачей":"за замер"),24,283,486,17,Lavender);
                Paragraph(p,FieldNotes.Hint(kind),24,312,482,109,17);
                string caution=kit.BatteryWh*3600<r.Joules?"Нужна батарея. Даже на свету панелям необходимо хранилище энергии.":
                    kind==K.Sampler?"По радио уйдёт только паспорт. Для полного анализа верни K1 с пробой на Элирию.":
                    probe?"У спутника нет возвращаемой капсулы. Чтобы получить данные, подбери антенну и запас энергии для связи с Венцом.":
                    kit.ReturningSlots<kit.Slots?"До отделения проверь носитель каждой записи. Перенеси ценные данные в C1 или передай их по радио.":
                    kit.Connected?"Связь прервётся за горизонтом. Передача продолжится, когда снова будет виден Венец.":"Без связи сохраняй записи в памяти капсулы. Верни её на Элирию без повреждений.";
                Paragraph(p,caution,24,436,484,114,17);
            }
            string explanation="Расчёт при прямой видимости. Панели развёрнуты к Аурелису у Элирии.";
            if(own!=null && own.Sensors.Count>0)
            {
                string absent=string.Join("  ",own.Sensors.Where(s=>!kit.Sensors.Contains(s)).Select(s=>PartSpec.Get(s).Code));
                explanation=absent.Length==0?"Все приборы из блокнота есть на этом этапе.":"Из моего списка на этом этапе нет    "+absent;
            }
            ui.CaptionAt(root,explanation,33,801,748,16,Secondary);
        }
    }
}
