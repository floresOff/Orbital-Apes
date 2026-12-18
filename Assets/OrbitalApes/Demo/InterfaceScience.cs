using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using static OrbitalApes.Demo.OaTheme;
using Label=UnityEngine.UI.Text;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        enum LabPage { Sensors, Cargo, Archive, Projects, Locations, Programs, Knowledge, Studio, Notebook, Radar, Globe, Finder, Gallery, Contact }
        LabPage labPage;
        bool atLaboratory,plotTime=true,confirmErase;
        K instrument=K.Densimeter;
        int intervalChoice=1;
        static readonly int[] Cadence={2,5,10,30,60,300};
        ScienceReading selectedReading,referenceReading;
        public bool ScienceOpen=>scienceOpen;

        // Flight always exposes the actual bus. Opening the lab is optional.
        // Energy is stored in J and continuous loads are in W.
        void FlightServices()
        {
            var lab=Payload;
            var p=ui.Panel(page,W-446,28,414,68,CardArt);
            var battery=ui.Icon(p,"Icons/Flight/Battery",32,30,26,Secondary);
            var charge=ui.CaptionAt(p,"",55,27,83,19,null,700);
            var level=ui.Meter(p,20,50,106,5,Success,f=>f<.1?Warning:Success);
            var powerHit=ui.Hit(p,"Батарея",6,4,132,60,lab==null?null:()=>ShowFlightPanel(FlightPanel.Power),
                null,lab==null?"На этом аппарате нет научной батареи":"Заряд, выработка и расход энергии");
            ui.Image(p,null,140,14,1,40,Line);
            var aerial=ui.Icon(p,"Icons/Flight/Signal",167,33,23,Secondary);
            var signal=ui.CaptionAt(p,"",186,33,83,15,Secondary);
            var linkHit=ui.Hit(p,"Сеанс связи",144,4,124,60,lab!=null?OpenContact:null,
                null,lab!=null?"Видимость Венца и очередь передач":"Нет радиомодуля");
            ui.Image(p,null,270,14,1,40,Line);
            ui.Icon(p,"Icons/Flight/Map",296,34,21,OaTheme.Text);
            ui.CaptionAt(p,"Карта",314,34,45,15);
            ui.Hit(p,"Map",274,6,86,56,CentreTrial,null,"Орбита аппарата   ·   M");
            ui.Tool(p,"Menu",382,34,FlightMenu,"Пауза, сохранение, настройки и новый старт");

            if(lab==null)
            {
                charge.text="—";signal.text="—";
                level(0);
                return;
            }

            var bus=lab.Bus;
            bool panels=bus.HasWing;
            var row=OaControls.Node(page,"Бортовые системы",W-446,108,414,48);
            var science=ui.Button(row,"Наука",0,0,panels?134:190,48,()=>OpenScience(false),false,
                "Icons/Flight/Science",false,"Измерения и научный журнал   ·   N");
            science.name="Наука    N";
            var scienceTitle=science.GetComponentInChildren<Label>();
            var transmit=ui.Button(row,"Передать",panels?142:198,0,panels?136:216,48,()=>{
                if(lab.Broken)return;
                int queued=lab.QueueAll();
                FlightMessage(queued==0?"Все доступные записи уже в очереди":Clock.Paused?
                    "Задание принято. Продолжи полёт для передачи.":bus.Link.State==LinkState.Ready?
                    "Записи добавлены в очередь":"Записи будут переданы при появлении связи");
                refreshAt=0;
            },false,"ArrowUpFromDot",false,"Отправить все новые записи. Образцы останутся на борту.");
            var packet=transmit.GetComponentInChildren<Label>();
            var uplink=transmit.transform.GetChild(0).GetComponent<UnityEngine.UI.Image>();

            Label wing=null;
            if(panels)
            {
                var actuator=ui.Button(row,"Панели",286,0,128,48,()=>{
                    if(lab.Broken)return;
                    bool moved=lab.Extend(!bus.Deployed);
                    FlightMessage(moved && Clock.Paused?"Привод начнёт движение после паузы":lab.Message);
                },false,"Sun",false,"Раскрыть или сложить солнечные панели");
                wing=actuator.GetComponentInChildren<Label>();
                onTelemetry+=()=>actuator.interactable=bus.HasWing && !lab.Broken;
            }
            onTelemetry+=()=>
            {
                bool hasCell=!lab.Broken && bus.Capacity>0;
                double amount=hasCell?bus.Charge/bus.Capacity:0;
                level(amount);
                charge.text=hasCell?$"{amount:P0}":"Нет АКБ";
                charge.color=battery.color=hasCell?amount<.1?Warning:amount>.99?Success:OaTheme.Text:Secondary;
                bool connected=bus.Link.State==LinkState.Ready && !lab.Broken;
                aerial.color=connected?Success:Secondary;
                signal.text=lab.Broken?"Потеря":connected?"Венец":bus.Link.State==LinkState.NoAntenna?"Нет связи":"Вне сети";
                powerHit.interactable=linkHit.interactable=!lab.Broken;
                int n=lab.Records.Count;
                scienceTitle.text=n==0?"Наука":$"Наука  {n}";
                bool available=false;
                for(int i=0;i<n;i++)
                    if(!lab.Records[i].sent && !lab.Records[i].pending){available=true;break;}
                transmit.interactable=available && !lab.Broken;
                var tx=lab.Active;
                packet.text=available || tx==null?"Передать":!connected?"В очереди":Clock.Paused?"На паузе":
                    !hasCell || amount<=0 && bus.Generation<=0?"Нет заряда":$"{tx.uploaded/tx.Size:P0}";
                packet.color=available?OaTheme.Text:tx!=null?Lavender:Secondary;
                if(uplink)uplink.color=available || tx!=null?Lavender:Disabled;
                if(wing)wing.text=bus.Deployed?"Сложить":"Панели";
            };
            if(flightPanel==FlightPanel.Power && !lab.Broken)PowerDetails(lab);
        }

        void PowerDetails(SciencePayload lab)
        {
            var card=ui.Panel(page,W-446,168,414,292,CardArt);
            ui.Icon(card,"Icons/Flight/Battery",32,34,26);
            ui.CaptionAt(card,"Энергия борта",58,34,264,20,null,700);
            ui.Tool(card,"X",382,34,()=>ShowFlightPanel(FlightPanel.None),"Закрыть");
            var storage=ui.Value(card,"Заряд",82,414);
            var generation=ui.Value(card,"Панели",115,414);
            var comms=ui.Value(card,"Передатчик",148,414);
            var motors=ui.Value(card,"Приводы",181,414);
            ui.Rule(card,20,205,374);
            var balance=ui.Value(card,"Баланс",229,414);
            var note=ui.CaptionAt(card,"",20,264,374,15,Secondary,500);
            onTelemetry+=()=>{
                var bus=lab.Bus;
                storage.text=bus.Capacity>0?$"{bus.Charge/3600:N1} / {bus.Capacity/3600:N1} Вт·ч":"Нет батареи";
                generation.text=$"{bus.Generation:N1} Вт";
                comms.text=$"{lab.RadioLoad:N1} Вт";
                motors.text=$"{lab.DriveLoad:N1} Вт";
                double net=bus.Generation-lab.RadioLoad-lab.DriveLoad;
                balance.text=$"{net:+0.0;-0.0;0} Вт";
                balance.color=net<-.05?Warning:net>.05?Success:OaTheme.Text;
                note.text=lab.Broken?"Электрическая цепь потеряна":bus.Capacity<=0?"Установи батарею в сборочном цехе":
                    net<-.05 && bus.Charge>0?"С текущей нагрузкой ещё ≈ "+FlightDuration(bus.Charge/-net):
                    "Замеры и съёмка расходуют заряд сразу.";
            };
        }

        public void OpenScience(bool archive)
        {
            if(!archive && Payload==null || overlay || stageDesk)return;
            scienceOpen=true;atLaboratory=archive;
            if(!archive && Research.Graph.Active is {Resolved:false} plan && Payload.Bus.First(plan.Source.First.kind)!=null)
                instrument=plan.Source.First.kind;
            else if(!archive && FirstGoal is { } goal && Payload.Bus.First(goal)!=null)instrument=goal;
            labPage=archive?LabPage.Archive:Payload.Broken?LabPage.Cargo:LabPage.Sensors;
            selectedReading=referenceReading=null;
            ResetFilter();
            hide=false;uiDirty=true;
        }

        void CloseScience()
        {
            ReleaseRadioWindow();
            radar=null;
            globeTrial=null;
            scienceOpen=false;
            selectedReading=referenceReading=null;
            uiDirty=true;
        }

        void ScienceInput(Keyboard k)
        {
            if(labPage==LabPage.Contact){ContactKeys(k);return;}
            if(labPage==LabPage.Finder){FinderKeys(k);return;}
            if(labPage==LabPage.Gallery){GalleryKeys(k);return;}
            if(labPage==LabPage.Globe){GlobeKeys(k);return;}
            if(labPage==LabPage.Radar){RadarKeys(k);return;}
            if(labPage==LabPage.Notebook){NotebookKeys(k);return;}
            if(labPage==LabPage.Studio){StudioInput(k);return;}
            if(k.escapeKey.wasPressedThisFrame && labPage==LabPage.Programs){ChangeSciencePage(LabPage.Sensors);return;}
            if(k.escapeKey.wasPressedThisFrame && labPage==LabPage.Locations){Locations(false);return;}
            if(k.escapeKey.wasPressedThisFrame || k.nKey.wasPressedThisFrame){CloseScience();return;}
            if(atLaboratory)return;
            if(k.ctrlKey.isPressed && k.spaceKey.wasPressedThisFrame){Clock.Toggle();return;}
            if(k.enterKey.wasPressedThisFrame && labPage==LabPage.Sensors)Acquire();
            if(k.jKey.wasPressedThisFrame)AdvanceSequence();
            if(k.tKey.wasPressedThisFrame){CloseScience();OpenStageDesk(true);}
            if(k.cKey.wasPressedThisFrame && CloseProbe)CycleShot();
        }

        void ChangeSciencePage(LabPage mode,ScienceReading data=null)
        {
            if(labPage==LabPage.Contact && mode!=LabPage.Contact)ReleaseRadioWindow();
            labPage=mode;
            ResetFilter();
            selectedReading=data;
            referenceReading=null;
            uiDirty=true;
        }

        void ScienceDesk()
        {
            recordLayer=locationLayer=null;
            if(labPage==LabPage.Radar){FieldDesk();return;}
            if(!atLaboratory && Payload==null){CloseScience();return;}
            if(labPage==LabPage.Contact){ContactDesk();return;}
            if(labPage==LabPage.Finder){FinderDesk();return;}
            if(labPage==LabPage.Gallery){PictureDesk();return;}
            if(labPage==LabPage.Globe){PlanetDesk();return;}
            if(labPage==LabPage.Notebook){NotebookScreen();return;}
            if(atLaboratory && labPage==LabPage.Studio){DrawStudio();return;}
            if(atLaboratory)SkyBackdrop();
            bool library=labPage is LabPage.Archive or LabPage.Projects or LabPage.Locations or LabPage.Programs or LabPage.Knowledge;
            if(library && !atLaboratory)ui.Image(page,null,0,0,W,H,new Color(Ink.r,Ink.g,Ink.b,.68f));
            var top=ui.Panel(page,32,24,W-64,82,CardArt);
            ui.Icon(top,"FlaskConical",43,41,31);
            ui.CaptionAt(top,atLaboratory?"Научный центр":"Бортовая лаборатория",76,31,244,21,null,700);
            var context=ui.CaptionAt(top,"",76,56,335,15,Secondary);
            if(!atLaboratory)
            {
                void Tab(LabPage tab,string text,string icon,int x)=>ui.Button(top,text,x,17,137,48,
                    ()=>ChangeSciencePage(tab),false,icon,labPage==tab);
                Tab(LabPage.Sensors,"Приборы","Scan",330);
                Tab(LabPage.Cargo,"На борту","Layers",475);
                Tab(LabPage.Archive,"Архив","FolderOpen",620);
                Tab(LabPage.Projects,"Идеи","Target",765);
                Tab(LabPage.Knowledge,"Открытия","FlaskConical",910);
                ui.Tool(top,"Pencil",1082,41,()=>OpenNotebook(),"Мои экспедиции");
                ui.Tool(top,CameraGlyph,1133,41,()=>ShowPictures(),"Снимки");
                var warp=ui.CaptionAt(top,"",W-579,41,129,16,Lavender,700,TextAnchor.MiddleRight);
                ui.Tool(top,"Minus",W-422,41,()=>Clock.Step(-1),"Замедлить");
                var clock=ui.Icon(top,"Pause",W-373,41);
                ui.Hit(top,"Пауза",W-395,17,45,48,()=>Clock.Toggle(),null,"Пауза    Ctrl + Пробел");
                ui.Tool(top,"Plus",W-324,41,()=>Clock.Step(1),"Ускорить");
                onTelemetry+=()=>
                {
                    if(Payload==null)return;
                    warp.text=Clock.Paused?"Пауза":Clock.Rate+"×";
                    clock.sprite=ui.Kit.Art("Icons/Common/"+(Clock.Paused?"Play-Bold":"Pause"));
                    var site=Payload.Site;
                    context.text=site.Body.Name+"    /    "+FieldNotes.Height(site.Air.Altitude)+$"    /    T+{ContactFlight.Elapsed:F0}";
                };
            }
            else
            {
                context.text="Венец     /     Аравея";
                ui.Button(top,"Архив",400,15,203,52,()=>ChangeSciencePage(LabPage.Archive),false,"FolderOpen",labPage==LabPage.Archive);
                ui.Button(top,"Исследования",614,15,240,52,()=>ChangeSciencePage(LabPage.Projects),false,"Target",labPage==LabPage.Projects);
                ui.Button(top,"Открытия",865,15,228,52,()=>ChangeSciencePage(LabPage.Knowledge),false,"FlaskConical",labPage==LabPage.Knowledge);
                ui.Button(top,"Лаборатория",1104,15,237,52,()=>
                {
                    var d=labPage==LabPage.Knowledge?Research.Graph.Find(inspected):
                        selectedReading==null?null:Research.Graph.Relevant(selectedReading,studioId);
                    if(d!=null)StudioItem(d);else Studio(StudioTab.Lab);
                },false,"ListTree");
                ui.Button(top,"Съёмка",1409,15,168,52,OpenPlanetSurvey,false,"Globe");
                ui.Tool(top,"Pencil",1375,41,()=>OpenNotebook(),"Мои экспедиции");
            }
            var score=ui.CaptionAt(top,"",W-285,41,142,19,FocusInterface?Secondary:Success,600,Middle);
            onTelemetry+=()=>score.text=$"Наука    {Research.Points:N0}";
            ui.Tool(top,"X",W-105,41,CloseScience,"Закрыть    Esc");
            if(labPage==LabPage.Knowledge)KnowledgeDesk();
            else if(labPage is LabPage.Locations or LabPage.Archive)
            {
                recordLayer=OaControls.Node(page,"Журнал исследований",0,0,W,H);
                LogBook(true);
                if(labPage==LabPage.Locations)Locations(true);
            }
            else if(labPage==LabPage.Programs)ProgramsDesk();
            else if(labPage==LabPage.Sensors)SensorShelf();
            else if(labPage==LabPage.Projects)StudyQuestions();
            else LogBook(library);
            if(!library)PowerPanel();
        }

        Label Paragraph(Transform p,string text,float x,float y,float width,float height,int size=18)
        {
            var t=ui.CaptionAt(p,text,x,y+height/2,width,size,Secondary,500,TextAnchor.UpperLeft);
            t.rectTransform.anchoredPosition=new Vector2(x,-y);
            t.rectTransform.sizeDelta=new Vector2(width,height);
            return t;
        }

        string RadioStatus()
        {
            var link=Payload.Bus.Link;
            if(Payload.Broken)return "Груз утрачен";
            if(Research.Error!=null)return "Архив недоступен";
            if(link.State==LinkState.NoAntenna)return "Нет антенны";
            if(link.State==LinkState.Range)return "Вне дальности";
            if(link.State==LinkState.Occulted)return "Заслоняет "+link.Obstacle;
            if(Payload.Bus.Capacity<=0)return "Нет батареи";
            if(Payload.Bus.Charge<=0 && Payload.Bus.Generation<link.Watts)return "Нужна энергия";
            if(Payload.Active!=null && Clock.Paused)return "Время остановлено";
            return PartSpec.Get(link.Antenna).Code+$"   /   {link.Rate:F0} КиБ/с";
        }

        void PowerPanel()
        {
            var p=ui.Panel(page,32,H-230,440,202,CardArt);
            ui.Icon(p,"Icons/Flight/Battery",37,33,23,OaTheme.Focus);
            var level=ui.CaptionAt(p,"",63,32,349,19,null,700);
            var gauge=ui.Meter(p,25,60,388,6,OaTheme.Focus);
            var supply=ui.CaptionAt(p,"",25,90,387,16,Secondary);
            ui.Rule(p,24,112,390);
            ui.Icon(p,"RadioTower",37,143,23,Lavender);
            var status=ui.CaptionAt(p,"",63,143,246,17,null,700);
            if(!Payload.Broken)ui.Button(p,"Сеанс",314,122,105,40,OpenContact,false,null,false,
                "Связь с Венцом. Прогноз, очередь и приоритет записей");
            var transfer=ui.CaptionAt(p,"",25,176,386,16,Secondary);
            onTelemetry+=()=>
            {
                if(Payload==null)return;
                var bus=Payload.Bus;
                gauge(bus.Capacity>0?bus.Charge/bus.Capacity:0);
                level.text=$"{bus.Charge/3600:N2}   /   {bus.Capacity/3600:N0} Вт·ч";
                supply.text=$"Панели   +{bus.Generation:F1} Вт      /      Радио   {Payload.RadioLoad:F1} Вт";
                status.text="Венец    /    "+RadioStatus();
                status.color=bus.Link.State==LinkState.Ready?OaTheme.Text:Warning;
                var a=Payload.Active;
                transfer.text=a==null?$"Принято по радио   {Payload.Sent}     /     Потеряно   {Payload.Lost}":
                    $"{PartSpec.Get(a.data.kind).Code}     {a.uploaded:N0} из {a.Size} КиБ     /     {a.uploaded/a.Size:P0}";
            };
        }
    }
}
