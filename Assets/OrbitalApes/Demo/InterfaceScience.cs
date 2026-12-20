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
        void FlightServices(ProbeFlight s,RectTransform tools)
        {
            var lab=Payload;
            bool capsule=s.Recovery.Detached;
            bool passive=s.Stack?.Passive==true;
            bool two=lab!=null && (!passive || capsule);
            var p=ui.Panel(page,W-256,16,240,two?135:96,Sheet);
            p.name="Ресурсы";
            ui.Icon(p,"Layers",25,24,17,Lavender);
            ui.CaptionAt(p,"РЕСУРСЫ",43,24,108,14,Lavender,700);
            ui.Image(p,"Markers/Stripes_Track",185,16,36,14);
            if(!passive || capsule || lab==null)
            {
                float y=two?98:57;
                ui.Icon(p,capsule?OaSymbols.HeatShield:passive?"Scale":OaSymbols.Tank,213,y,21,Secondary);
                ui.CaptionAt(p,capsule?"ЩИТ":passive?"МАССА":"ТОПЛИВО",19,y,92,14,OaTheme.Text,700);
                var value=ui.CaptionAt(p,"",105,y,82,16,null,700,TextAnchor.MiddleRight);
                var gauge=passive && !capsule?null:ui.Segments(p,19,y+14,168,9);
                if(!passive && !capsule)
                {
                    var fuel=ui.Hit(p,"Запас топлива",7,y-14,226,39,()=>ToggleTool(propulsionTool),
                        null,"Топливо и расход текущей ступени. Открыть расчёт тяги.");
                    ToolIndicator(fuel.transform,propulsionTool);
                }
                onTelemetry+=()=>{
                    var r=s.Recovery;
                    if(passive && !capsule){value.text=$"{s.State.Kilograms:N0} кг";return;}
                    double total=capsule?(r.Bare?0:s.Vehicle?.Ablator??18):s.FuelCapacity;
                    double part=total>0?Unity.Mathematics.math.saturate((capsule?r.Shield:s.Motor.Fuel)/total):0;
                    gauge(part);
                    value.text=total>0?$"{part:P0}":"—";
                    value.color=total<=0?Secondary:part<.1?Warning:Success;
                };
            }
            if(lab==null)return;
            var bus=lab.Bus;
            var battery=ui.Icon(p,"Battery",213,55,22,Secondary);
            ui.CaptionAt(p,"ЗАРЯД",19,55,88,14,OaTheme.Text,700);
            var charge=ui.CaptionAt(p,"",101,55,86,16,null,700,TextAnchor.MiddleRight);
            var level=ui.Segments(p,19,69,168,9);
            var powerHit=ui.Hit(p,"Батарея",7,40,226,40,()=>ToggleTool(energyTool),
                null,"Заряд, выработка и расход энергии");
            ToolIndicator(powerHit.transform,energyTool);

            var linkHit=FlightKey(tools,"Сеанс связи","Signal",31,131,OpenContact,
                "Связь с Венцом и очередь передач");
            var aerial=linkHit.transform.GetChild(0).GetComponent<UnityEngine.UI.Image>();
            var dot=ui.Image(linkHit.transform,"Controls/Dot_Green",33,4,11,11);
            var science=FlightKey(tools,"Наука    N","Science",31,181,()=>OpenScience(false),
                "Наука   ·   Измерения и журнал   ·   N");
            var count=ui.CaptionAt(science.transform,"",29,12,23,14,Warning,700,Middle);
            var row=OaControls.Node(page,"Бортовые системы",W-454,160,438,48);
            var transmit=ui.Button(row,"Передать",0,0,180,48,()=>{
                if(lab.Broken)return;
                int queued=lab.QueueAll();
                FlightMessage(queued==0?"Все доступные записи уже в очереди":Clock.Paused?
                    "Записи в очереди. Сними паузу для передачи.":bus.Link.State==LinkState.Ready?
                    "Записи добавлены в очередь":"Записи будут переданы при появлении связи");
                refreshAt=0;
            },false,OaSymbols.Upload,false,"Отправить все новые записи. Образцы останутся на борту.");
            var packet=transmit.GetComponentInChildren<Label>();
            var uplink=transmit.transform.GetChild(0).GetComponent<UnityEngine.UI.Image>();

            if(bus.HasWing)
            {
                var actuator=FlightKey(tools,"Панели",OaSymbols.Solar,31,231,()=>{
                    if(lab.Broken)return;
                    bool moved=lab.Extend(!bus.Deployed);
                    FlightMessage(moved && Clock.Paused?"Привод начнёт движение после паузы":lab.Message);
                },"Раскрыть или сложить солнечные панели");
                var state=actuator.transform.GetChild(0).GetComponent<UnityEngine.UI.Image>();
                var folded=ui.Kit.Art("Icons/SolarFolded");
                var extended=ui.Kit.Art("Icons/"+OaSymbols.Solar);
                onTelemetry+=()=>{
                    actuator.interactable=bus.HasWing && !lab.Broken;
                    state.sprite=bus.Deployed?folded:extended;
                    state.color=bus.Deployed?Success:Secondary;
                };
            }
            LightKey(tools,lab);
            var connection=ui.Panel(row,195,0,243,48,Strip);
            var signal=ui.CaptionAt(connection,"",47,24,183,16,Secondary);
            ui.Icon(connection,"RadioTower",24,24,19,Lavender);
            var contactHit=ui.Hit(connection,"Станция Венец",0,0,243,48,OpenContact,null,"Связь с Венцом и очередь передач");
            onTelemetry+=()=>{
                bool hasCell=!lab.Broken && bus.Capacity>0;
                double amount=hasCell?bus.Charge/bus.Capacity:0;
                level(amount);
                charge.text=hasCell?$"{amount:P0}":"Нет АКБ";
                charge.color=battery.color=hasCell?amount<.1?Warning:Success:Secondary;
                bool connected=bus.Link.State==LinkState.Ready && !lab.Broken;
                aerial.color=connected?Success:Secondary;
                dot.enabled=connected;
                signal.text=lab.Broken?"Радио потеряно":connected?"Связь с Венцом":
                    bus.Link.State==LinkState.NoAntenna?"Без антенны":"Вне сети";
                powerHit.interactable=linkHit.interactable=contactHit.interactable=!lab.Broken;
                int n=lab.Records.Count;
                count.text=n==0?"":n>99?"99+":n.ToString();
                bool available=false;
                for(int i=0;i<n;i++)
                    if(!lab.Records[i].sent && !lab.Records[i].pending){available=true;break;}
                transmit.interactable=available && !lab.Broken;
                var tx=lab.Active;
                bool offer=!lab.Broken && (available || tx!=null);
                bool showContact=!connected || offer;
                if(connection.gameObject.activeSelf!=showContact)connection.gameObject.SetActive(showContact);
                if(transmit.gameObject.activeSelf!=offer)transmit.gameObject.SetActive(offer);
                packet.text=available || tx==null?"Передать":!connected?"В очереди":Clock.Paused?"На паузе":
                    !hasCell || amount<=0 && bus.Generation<=0?"Нет заряда":$"{tx.uploaded/tx.Size:P0}";
                packet.color=available?OaTheme.Text:tx!=null?Lavender:Secondary;
                if(uplink)uplink.color=available || tx!=null?Lavender:Disabled;
            };
        }

        void PowerDetails(FlightTool tool,SciencePayload lab)
        {
            var card=tool.Body;
            var storage=ui.Value(card,"Заряд",82,414);
            var generation=ui.Value(card,"Панели",115,414);
            var comms=ui.Value(card,"Передатчик",148,414);
            var motors=ui.Value(card,"Приводы",181,414);
            bool show=lab.Lamps.Count!=0;
            int extra=show?33:0;
            var lighting=show?ui.Value(card,"Освещение",214,414):null;
            ui.Rule(card,20,205+extra,374);
            var balance=ui.Value(card,"Баланс",229+extra,414);
            var note=ui.CaptionAt(card,"",20,264+extra,374,15,Secondary,500);
            if(show)
                ui.Button(card,"Авто по сумеркам",20,319,374,40,()=>{
                    if(Payload==lab && lab.SetLights(LampMode.Automatic))FlightMessage(lab.Message);
                },false,"Light",false,"Все фонари включатся при высоте звезды меньше 1°");
            tool.Window.SetHeight(show?374:292);
            tool.Update=()=>{
                var bus=lab.Bus;
                storage.text=bus.Capacity>0?$"{bus.Charge/3600:N1} / {bus.Capacity/3600:N1} Вт·ч":"Нет батареи";
                generation.text=$"{bus.Generation:N1} Вт";
                comms.text=$"{lab.RadioLoad:N1} Вт";
                motors.text=$"{lab.DriveLoad:N1} Вт";
                if(lighting)lighting.text=$"{lab.LightingWatts:N1} Вт";
                double net=bus.Generation-lab.RadioLoad-lab.DriveLoad-lab.LightingWatts;
                balance.text=$"{net:+0.0;-0.0;0} Вт";
                balance.color=net<-.05?Warning:net>.05?Success:OaTheme.Text;
                if(tool.Window.Folded)tool.Window.Summary(bus.Capacity<=0?"Нет АКБ":$"АКБ   {bus.Charge/bus.Capacity:P0}   ·   {balance.text}");
                note.text=lab.Broken?"Электрическая цепь потеряна":bus.Capacity<=0?"Установи батарею в сборочном цехе":
                    net<-.05 && bus.Charge>0?"С текущей нагрузкой ещё ≈ "+FlightDuration(bus.Charge/-net):
                    "Замеры и съёмка расходуют заряд сразу.";
            };
        }

        public void OpenScience(bool archive)
        {
            if(!archive && Payload==null || overlay || stageDesk)return;
            scienceOpen=true;atLaboratory=archive;
            extraScience=false;captureIssue=null;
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
            extraScience=false;scienceOpen=false;
            selectedReading=referenceReading=null;
            uiDirty=true;
        }

        void ScienceInput(Keyboard k)
        {
            if(extraScience)
            {
                if(k.escapeKey.wasPressedThisFrame)HideScienceTools();
                return;
            }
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
            if(k.ctrlKey.isPressed && k.spaceKey.wasPressedThisFrame){ToggleClockControl();return;}
            if(k.enterKey.wasPressedThisFrame && labPage==LabPage.Sensors)Acquire();
            if(k.jKey.wasPressedThisFrame)AdvanceSequence();
            if(k.tKey.wasPressedThisFrame){CloseScience();OpenStageDesk(true);}
            if(k.cKey.wasPressedThisFrame && CloseProbe)CycleShot();
        }

        void ChangeSciencePage(LabPage mode,ScienceReading data=null)
        {
            if(labPage==LabPage.Contact && mode!=LabPage.Contact)ReleaseRadioWindow();
            extraScience=false;captureIssue=null;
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
            if(atLaboratory && labPage==LabPage.Studio){DrawStudio();if(extraScience)MoreScience();return;}
            if(atLaboratory)SkyBackdrop();
            bool library=labPage is LabPage.Archive or LabPage.Projects or LabPage.Locations or LabPage.Programs or LabPage.Knowledge;
            if(library && !atLaboratory)ui.Image(page,null,0,0,W,H,new Color(Ink.r,Ink.g,Ink.b,.68f));
            var top=ui.Panel(page,32,24,W-64,82,CardArt);
            ui.Icon(top,"Atom",43,41,31);
            ui.CaptionAt(top,atLaboratory?"Научный центр":"Бортовая лаборатория",76,31,244,21,null,700);
            var context=ui.CaptionAt(top,"",76,56,245,15,Secondary);
            if(!atLaboratory)
            {
                FlightScienceLinks(top);
                var warp=ui.CaptionAt(top,"",W-579,41,129,16,Lavender,700,TextAnchor.MiddleRight);
                ui.Tool(top,"Minus",W-422,41,()=>StepClockControl(-1),"Замедлить");
                var clock=ui.Icon(top,"Pause",W-373,41);
                ui.Hit(top,"Пауза",W-395,17,45,48,ToggleClockControl,null,"Пауза    Ctrl + Пробел");
                ui.Tool(top,"Plus",W-324,41,()=>StepClockControl(1),"Ускорить");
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
                float x=(W-64-930)*.5f;
                GroundScienceLinks(top,x,17);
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
            if(extraScience)MoreScience();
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
            if(link.State==LinkState.NoAntenna)
            {
                var bus=Payload.Bus;
                bool covered=false;
                for(int i=0;i<bus.Parts.Count;i++)
                {
                    var p=bus.Parts[i];
                    if(!ScienceSpec.For(p.kind).Antenna)continue;
                    if(!bus.Enclosed(p.id))return "Антенна выключена";
                    covered=true;
                }
                return covered?"Антенна под N2":"Нет антенны";
            }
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
