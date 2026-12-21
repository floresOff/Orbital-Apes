using System;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;
using F=OrbitalApes.Celestial.FlightFeat;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        int selectedReport=-1,flightMetric,samplePick=-1;

        void FlightHistory()
        {
            ShowAgency(AgencyPage.Flights);
            SelectExpedition(Career.CommandIndex);
        }

        void SelectExpedition(int index)
        {
            selectedReport=index;
            samplePick=-1;
            plottedOrbit=null;
            flightMetric=CanChart(index)?3:index>=0 && Career.Profile(index)?.Count>0?0:2;
            uiDirty=true;
        }

        static string AirHeight(double h)=>Math.Abs(h)<1000?$"{h:N0} м":$"{h/1000:N2} км";
        static string FlightTitle(Expedition f)=>string.IsNullOrEmpty(f.name)?"Аппарат "+f.launch:f.name;

        static string ExpeditionPhase(Expedition f)=>
            f.Has(F.Lost)?"Авария":f.Has(F.Splash)?"Приводнение":f.Has(F.Recovered)?"Мягкая посадка":
            f.Has(F.Platform)?"Орбитальная станция":f.Has(F.Probe)?"Спутник":f.Has(F.Orbit)?"Орбита":
            f.Has(F.Space)?"За атмосферой":f.Has(F.High)?"Высотный полёт":
            f.Has(F.Ascent)?"Подъём":f.Has(F.Released)?"Отрыв":"Выкатка";

        void CopyFlight(AscentLog log,string title)
        {
            if(!AtCenter || string.IsNullOrEmpty(log.Blueprint))return;
            VehicleDrawing copy;
            try {copy=VehicleDrawing.Decode(log.Blueprint);}
            catch(Exception e) when(ProgramFileError(e))
            {
                programMessage="Исходный чертёж недоступен. Цех остался без изменений.";
                uiDirty=true;return;
            }
            PlayWorld();
            if(!InBay){SelectFacility(0);EnterFacility();CompleteTransition();}
            if(!InBay)return;
            CancelDrag();
            Workbench.Replace(copy,copy.LaunchRoot);
            StartDraft();
            draftName=FlightNumber(title);
            showFiles=library=false;nextMount=Mount.Bottom;copies=1;
            listOffset=partGroup=0;search="";sizeFilter=null;
            RefreshDrawing("Копия аппарата   ·   предыдущий чертёж можно вернуть отменой",true);
        }

        void DrawFlights(RectTransform p)
        {
            int count=Career.Flights;
            if(count==0)
            {
                var intro=ui.Panel(p,0,0,1120,607,Strip);
                ui.Photo(intro,"elyria",689,102,387);
                AgencyHeading(intro,"Rocket","ЖУРНАЛ ПОЛЁТОВ",48,88,585,OaTheme.Focus);
                ui.CaptionAt(intro,"Первый аппарат",48,179,618,35,null,700);
                Paragraph(intro,"После выкатки здесь появятся чертёж ракеты, графики подъёма, данные приборов и баланс рейса. Запускать можно без контракта.",48,247,551,154,21);
                if(AtCenter)ui.Button(intro,InBay?"К сборке":"В цех",48,435,270,57,()=>
                {
                    PlayWorld();if(!InBay)VisitBuilding(0);
                },true,"Warehouse");
                return;
            }

            const int perPage=5;
            if((uint)selectedReport>=count)SelectExpedition(Career.CommandIndex);
            int start=(count-1-selectedReport)/perPage*perPage;
            AgencyHeading(p,"BookOpen","АППАРАТЫ    /    "+count,0,26,287);
            for(int j=0;j<perPage && start+j<count;j++)
            {
                int index=count-1-start-j;
                var flight=Career.Flight(index);
                bool selected=selectedReport==index;
                var tile=ui.Hit(p,"Рейс "+flight.launch,0,61+94*j,301,84,()=>SelectExpedition(index),selected?Active:Strip).transform;
                Color mark=flight.Has(F.Lost)?Warning:selected?OaTheme.Focus:Secondary;
                ui.CaptionAt(tile,flight.launch.ToString("00"),15,26,42,16,mark,700);
                ui.CaptionAt(tile,FlightTitle(flight),60,26,229,18,null,700);
                bool asleep=Career.Berthed(flight.launch)!=null;
                ui.Icon(tile,asleep?"Satellite":flight.pilot>0?"UsersRound":"Cpu",27,57,19,asleep?Success:mark);
                ui.CaptionAt(tile,asleep?"В ожидании":ExpeditionPhase(flight),60,57,230,16,mark);
            }
            if(count>perPage)
            {
                ui.Button(p,"Новее",0,548,144,53,start==0?null:()=>SelectExpedition(count-1-start+perPage),false,"ChevronLeft");
                ui.Button(p,"Ранее",156,548,145,53,start+perPage>=count?null:()=>SelectExpedition(count-1-start-perPage),false,"ChevronRight");
            }
            DrawExpedition(OaControls.Node(p,"Итоги рейса",326,0,794,608));
        }

        void DrawExpedition(RectTransform p)
        {
            int i=selectedReport;
            var flight=Career.Flight(i);
            var statement=new FlightStatement(Career,i);
            var log=Career.Profile(i);
            bool measured=log?.Count>0;
            string name=FlightTitle(flight);
            ui.CaptionAt(p,name,0,25,448,27,null,700);
            string who=flight.pilot>0?Career.Crew.Member(flight.pilot).Name:flight.pilot==0?"Автомат":"Экипаж не указан";
            ui.CaptionAt(p,log==null?who:$"{who}   /   {log.Pieces} дет.     /     {log.Mass:N0} кг на старте",0,65,557,17,Secondary);
            ui.CaptionAt(p,CashChange(statement.Net),557,25,230,23,statement.Net<0?Warning:Success,700,TextAnchor.MiddleRight);
            ui.CaptionAt(p,statement.Tracked?"Итог по рейсу":"Сохранившиеся выплаты",518,65,270,16,Secondary,500,TextAnchor.MiddleRight);
            var card=ui.Panel(p,0,98,794,354,Strip);
            var standby=Career.Berthed(flight.launch);
            bool orbit=CanChart(i);
            if(flightMetric==3 && (!orbit || !LoadChart(standby)))flightMetric=measured?0:2;
            void Mode(int n,string label,string glyph)
            {
                bool on=flightMetric==n;
                int width=orbit?179:241;
                int x=22+(width+12)*n;
                string tooltip=n==3?"План пролёта на один оборот":n==2?"Что вошло в баланс рейса":
                    measured?"Нажми на график, чтобы прочитать отсчёт":"Нет записей подъёма";
                ui.Button(card,label,x,16,width,50,measured || n>=2?()=>{flightMetric=n;uiDirty=true;}:null,
                    false,glyph,on,tooltip);
                if(on)ui.Image(card,null,x+15,68,width-30,2,OaTheme.Focus);
            }
            Mode(0,"Высота","Mountain");
            Mode(1,"Напор","Gauge");
            Mode(2,"Выплаты","Gem");
            if(orbit)Mode(3,"Виток","Orbit");
            if(flightMetric==3)DrawTrack(card);
            else if(measured && flightMetric!=2)DrawAscent(card,log);
            else
            {
                void Entry(int y,string label,long amount,Color? tone=null)
                {
                    ui.CaptionAt(card,label,28,y,500,18);
                    ui.CaptionAt(card,CashChange(amount),529,y,235,18,tone??OaTheme.Text,700,TextAnchor.MiddleRight);
                }
                Entry(102,"Сборка, заправка и старт",-statement.Cost,Warning);
                Entry(145,"Первые достижения в полёте",statement.Firsts);
                Entry(188,"Лётные контракты и премии",statement.Orders);
                Entry(231,"Возврат оборудования",statement.Reuse);
                if(statement.Tracked)Entry(274,$"Приборы и выходы    /    {statement.Observations} записей",statement.Discoveries);
                ui.CaptionAt(card,statement.Tracked?"Общие научные гранты и расходы программы учитываются отдельно.":
                    "В ранних записях нет графика и привязки научных данных.",28,320,744,16,Secondary);
            }

            var text=standby!=null?StandbyNote(standby):flightMetric==3?
                "Выбери точку на линии. Стрелка показывает аппарат, жёлтый ромб — прогноз. Зелёный участок виден из Венца. Для передачи нужна антенна.":
                ReportNote(log,flight,statement);
            ui.Icon(p,flight.Has(F.Lost)?"CircleAlert":"CircleDot",14,492,20,flight.Has(F.Lost)?Warning:Lavender);
            Paragraph(p,text,38,461,747,65,17);
            if(flightMetric==3 && standby==null && Payload is { Broken:false } && Array.Exists(surveyChannels,ch=>Payload.Bus.First(ch.Sensor)!=null))
                ui.Button(p,"Съёмка",0,548,241,54,OpenOrbitalSurvey,false,"Globe",false,"Глобус, свободное сканирование и передача");
            else ui.Button(p,"Копия в цех",0,548,241,54,AtCenter && !string.IsNullOrEmpty(log?.Blueprint)?
                ()=>CopyFlight(log,name):null,false,"Copy",false,"Изменить копию без выкатки и списания денег");
            ui.Button(p,statement.Unstudied==0?"Исследования":"Изучить    "+statement.Unstudied,
                254,548,243,54,()=>ResearchFromFlight(log),false,"Microscope");
            if(standby!=null)ui.Button(p,"Подключиться",510,548,284,54,CanSwitchStation?
                ()=>SwitchStation(standby):null,true,"SatelliteDish",false,"Перейти к этому спутнику в текущий момент времени");
            else if(flightMetric==3)ui.Button(p,"До отметки",510,548,284,54,waypoint==0?null:StartPass,
                true,"Clock",false,"Ускорить полёт и автоматически остановить часы в выбранной точке");
            else ui.Button(p,"К разработкам",510,548,284,54,()=>ShowAgency(AgencyPage.Tree),false,"Network");
        }

        void ResearchFromFlight(AscentLog log)
        {
            ShowAgency(AgencyPage.Science);
            if(log==null)return;
            foreach(var item in Research.Items)
                if(!item.Studied && log.Source(item.Data.flight))
                {
                    SetTray(Tray.Inbox,item.Data.id);
                    return;
                }
        }

        static string ReportNote(AscentLog log,Expedition f,FlightStatement bill)
        {
            if(f.Has(F.Lost))return bill.Observations>0?
                "Аппарат потерян. Данные, принятые до аварии, остались в архиве.":
                "Аппарат потерян. Сравни скорость роста напора с моментом разделения. Можно изменить копию и попробовать снова.";
            if(log==null)return "События прошлой версии сохранены в истории программы.";
            if(f.Has(F.Recovered))return "Экипаж дома. За уцелевшее оборудование фонд возвращает часть стоимости. Сводка доступна во вкладке выплат.";
            if(log.Periapsis>0)return $"Перицентр   {AirHeight(log.Periapsis)}     /     Апоцентр   {AirHeight(log.Apoapsis)}     /     В архиве   {bill.Observations}";
            if(bill.Unstudied>0)return "В архиве есть новые показания этого аппарата. Изучи их, чтобы продолжить исследование.";
            if(log.Count==0)return "Аппарат подготовлен к старту. Первый отсчёт появится после отрыва.";
            return "Показаны отсчёты первых десяти минут. Отмеченные максимумы учитывают и промежуточные кадры.";
        }

        void DrawAscent(RectTransform card,AscentLog log)
        {
            bool q=flightMetric==1;
            int point=(uint)samplePick<log.Count?samplePick:log.Count-1;
            var chart=OaControls.Node(card,"Запись подъёма",28,134,732,151).gameObject.AddComponent<OaSciencePlot>();
            chart.Plot(log,q,point);
            string Scale(double v)=>q?$"{v/1000:N2} кПа":AirHeight(v);
            string peak=q?"Скоростной напор":"Высота от площадки";
            ui.CaptionAt(card,$"{peak}   /   максимум   "+Scale(q?log.Peak:log.Highest),28,105,542,18,OaTheme.Focus,700);
            ui.CaptionAt(card,"Нажми на точку",558,105,204,16,Secondary,500,TextAnchor.MiddleRight);
            var readout=ui.CaptionAt(card,"",28,314,730,18,null,600);
            void Mark(int index)
            {
                samplePick=index;
                var v=log[index];
                readout.text=$"Т + {v.seconds:N1} с     /     {AirHeight(v.metres)}     /     {v.pascals/1000:N2} кПа";
            }
            Mark(point);
            chart.InspectSample=Mark;
        }
    }
}
