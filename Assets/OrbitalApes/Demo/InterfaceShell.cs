using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using Label=UnityEngine.UI.Text;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        enum Window { Play, Menu, Settings, Programs, Exit, Load, Time, Launcher, Replace, Notices, Careers, Budget, FlightMenu, Retry, Workshop }
        OaControls ui;
        readonly OaMenuMovie homeMovie=new();
        internal readonly OaMenuParade Parade=new();
        bool GuestsEnabled=>window==Window.Menu && ui.Motion && !options.Reduced && !Application.isBatchMode;
        bool HomeBackground=>window==Window.Menu || backWindow==Window.Menu &&
            window is not (Window.Play or Window.Launcher or Window.Time or Window.Workshop or Window.FlightMenu or Window.Retry);
        Window window,backWindow;
        RectTransform page;
        CanvasGroup pageFade;
        float uiScale=1,fadeAge;
        bool legacyFlight;
        const string FocusPreference="OA.UI.focus";
        bool focusInterface=true;
        public bool FocusInterface
        {
            get=>focusInterface;
            set
            {
                if(value==focusInterface)return;
                focusInterface=value;
                if(LaunchLab)DefaultInstruments(!value);
                if(Exploring)folded=value;
                collapsedEvents=null;
                briefExpanded=false;
                uiDirty=true;
            }
        }

        // A temporary look at the other layout never overwrites the player's default.
        void ToggleDetail()=>FocusInterface=!FocusInterface;
        bool compact,bigText,uiDirty=true,resumeSession,exitPending;
        bool overlay=>window!=Window.Play;
        int previousState,settingsTab,savedRate;
        float W=>ui.Width;
        float H=>ui.Height;
        Action onTelemetry;
        Action onInstrument;
        double refreshAt;
        public double RetainedUs {get;private set;}
        public double LayoutUs {get;private set;}
        public int PageBuilds {get;private set;}
        public bool AtMenu=>window==Window.Menu;
        public void MainMenu()=>OpenWindow(Window.Menu);
        public void SettingsMenu()=>OpenWindow(Window.Settings);
        public void PlayWorld()=>OpenWindow(Window.Play);
        public void StartProgram()
        {
            ReleasePort();
            if(LabOpen) EndTrial();
            StopRoute();
            resumeSession=true;
            OpenWindow(Window.Play);
            Clock.SetRate(1);
            Approach(earth,false,false);
            ShowInfo();
        }

        void InstallInterface()
        {
            options.Read();
            FocusInterface=PlayerPrefs.GetInt(FocusPreference,1)!=0;
            StartVoice();
            ui=new OaControls{Feedback=ClickFeedback};
            uiScale=PlayerPrefs.GetFloat("OA.UI.size",1);
            compact=PlayerPrefs.GetInt("OA.UI.dense",0)!=0;
            bigText=PlayerPrefs.GetInt("OA.UI.large",0)!=0;
            ui.Motion=PlayerPrefs.GetInt("OA.UI.motion",1)!=0;
            ui.Tips=PlayerPrefs.GetInt("OA.UI.tips",1)!=0;
            // Programmatic review routes and test fixtures use the existing scene API.
            bool route=Array.Exists(Environment.GetCommandLineArgs(),a=>a.StartsWith("-oa",StringComparison.Ordinal));
            InstallDevice(!route && !Application.isBatchMode);
            savedRate=Clock.Rate;
            if(!route && !Application.isBatchMode){window=Window.Menu;Clock.SetRate(0);}
            ApplyPacing();
            RefreshInterface();
        }

        void OpenWindow(Window next)
        {
            if(next==Window.Settings || next==Window.Load || next==Window.Programs || next==Window.Exit || next==Window.Notices)
                backWindow=window;
            if(next!=Window.Play && !overlay)
            {
                savedRate=Clock.Rate;
                Clock.SetRate(0);
                Clock.Seek(Snapshot.Instant);
                resumeSession=true;
                StopRoute();
            }
            if(next==Window.Play && overlay)
            {
                Clock.SetRate(savedRate);
                resumeSession=true;
            }
            if(window==Window.Settings && next!=Window.Settings){PlayerPrefs.Save();displayAdvanced=limitsOpen=resolutions=false;}
            window=next;
            ApplyPacing();
            uiDirty=true;
            hide=false;
            ClosePopups();
        }

        void Back()
        {
            if(window==Window.Menu)
            {
                if(resumeSession) PlayWorld();
                else OpenWindow(Window.Exit);
            }
            else if(window==Window.Replace) OpenWindow(Window.Menu);
            else if(window is Window.Launcher or Window.Time or Window.FlightMenu or Window.Retry or Window.Workshop)PlayWorld();
            else
            {
                var old=backWindow;
                OpenWindow(old);
                backWindow=Window.Menu;
            }
        }

        bool WindowInput(Keyboard k)
        {
            if(ui==null) return false;
            if(k.f1Key.wasPressedThisFrame && !overlay){MainMenu();return true;}
            if(!overlay && !hide && k.backquoteKey.wasPressedThisFrame && !BayTyping() &&
                !InHand && !draggingEvent && !planningScience && !inputSurvey && !editing && (LaunchLab || AtCenter || IsMap || Observation))
            {
                ToggleDetail();
                return true;
            }
            if(!overlay) return false;
            if(k.escapeKey.wasPressedThisFrame || window==Window.Workshop && k.tabKey.wasPressedThisFrame){Back();return true;}
            if(window is Window.FlightMenu or Window.Retry)return true;
            if(window==Window.Menu && EventSystem.current && !EventSystem.current.currentSelectedGameObject &&
                (k.tabKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame))
                EventSystem.current.SetSelectedGameObject(page.GetComponentInChildren<UnityEngine.UI.Button>().gameObject);
            if(k.f12Key.wasPressedThisFrame || k.f6Key.wasPressedThisFrame ||
                k.f9Key.wasPressedThisFrame || k.f10Key.wasPressedThisFrame || k.f11Key.wasPressedThisFrame)
            {PlayWorld();return false;}
            return true;
        }

        void LateUpdate()
        {
            if(ui==null || Snapshot==null) return;
            if(overlay && window==Window.Menu && !resumeSession && (LabOpen || !IsMap)){window=Window.Play;resumeSession=true;}
            SyncPlacement();
            RefreshInterface();
            RefreshFlightTools();
            RefreshCrew();
            UpdateFieldWindows();
            RefreshBayPapers();
            RefreshActions();
            if(InRoom && Center.RoomId==0 && !overlay && !hide && !scienceOpen && !planningScience)
                Center.Workshop?.TraceCommand(lens,groupPanel?.Pointed is >0?groupPanel.Pointed:PointedModule);
            RefreshFilm();
            ui.RefreshTip();
        }

        // Suspend at most one flight HUD while its onboard lab is open.
        // Never reuse a page for another flight, camera mode, stage or UI layout.
        RectTransform parkedHud;
        Action hudTelemetry,hudInstrument;
        bool flightPage;
        ProbeFlight hudFlight;
        int hudKey;

        bool SwapLabHud(int state)
        {
            bool eligible=LaunchLab && !Outside && Payload!=null && !IsMap && !overlay && !hide &&
                !AtCenter && !stageDesk && !legacyFlight && !planningScience;
            int key=HashCode.Combine(state,shot,uiScale,compact,bigText,FocusInterface,
                eligible?Journal.Waypoint?.id:null);
            if(!eligible || key!=hudKey || hudFlight!=ContactFlight)
            {
                if(parkedHud)Destroy(parkedHud.gameObject);
                parkedHud=null;
                hudTelemetry=hudInstrument=null;
                flightPage=false;
                hudFlight=null;
            }
            if(flightPage && scienceOpen && page)
            {
                parkedHud=page;
                parkedHud.gameObject.SetActive(false);
                hudTelemetry=onTelemetry;
                hudInstrument=onInstrument;
                page=null;
            }
            flightPage=eligible && !scienceOpen;
            if(!flightPage)return false;
            hudKey=key;
            hudFlight=ContactFlight;
            if(!parkedHud)return false;
            if(page){page.gameObject.SetActive(false);Destroy(page.gameObject);}
            page=parkedHud;
            parkedHud=null;
            onTelemetry=hudTelemetry;
            onInstrument=hudInstrument;
            hudTelemetry=hudInstrument=null;
            pageFade=page.GetComponent<CanvasGroup>();
            pageFade.alpha=fadeAge=1;
            page.gameObject.SetActive(true);
            refreshAt=0;
            return true;
        }

        void RefreshInterface()
        {
            long t=Watch.GetTimestamp();
            if(!ui.Root || Screen.height==0) return;
            if(LaunchLab) FollowFlightReference(ContactFlight);
            int state=HashCode.Combine(Screen.width,Screen.height,window,hide,IsMap,LaunchLab,LabOpen,
                IsMap?HashCode.Combine(popup,Selected,Chart.Layers,MapParent,Units.Kilograms,Chart.Following,probeSelected):0);
            if(Observation)state=HashCode.Combine(state,Mode,Selected,Mounted,folded,FocusInterface);
            if(Outside)state=HashCode.Combine(state,Outside,namingFlag);
            if(LaunchLab) state=HashCode.Combine(state,ContactFlight.NextEvent,ContactFlight.StageIndex,ContactFlight.Recovery.Detached,ContactFlight.Recovery.Phase!=ReturnPhase.None,ContactFlight.CanDrift,ContactFlight.Motor.Released);
            if(LaunchLab)state=HashCode.Combine(state,ContactFlight.Motor.Waiting,ContactFlight.Recovery.Success,
                ContactFlight.Recovery.Phase==ReturnPhase.Failed,ContactFlight.Debris.Count!=0,Payload?.Broken,ContactFlight.Mode,ContactFlight.Wrecked);
            if(uiDirty || previousState!=state)
            {
                if(!HomeBackground)homeMovie.Stop();
                if(!GuestsEnabled)Parade.Stop();
                previousState=state;
                uiDirty=false;
                ui.HideTip();
                if(InRoom && Center.RoomId==0)Center.Workshop?.EndCommandHover();
                if(!SwapLabHud(state))
                {
                    PageBuilds++;
                    if(page){page.gameObject.SetActive(false);Destroy(page.gameObject);}
                    onTelemetry=onInstrument=null;
                    onPartSelection=null;
                    shelved=null;
                    cancelEventDrag=null;
                    draggingEvent=false;
                    refreshAt=0;
                    ui.Resize(uiScale*(compact && !overlay?.91f:1));
                    ui.TextBoost=bigText?3:0;
                    ui.Quiet=FocusInterface;
                    page=ui.Layer(window.ToString());
                    pageFade=page.GetComponent<CanvasGroup>();
                    fadeAge=(scienceOpen || stageDesk || AtCenter && InRoom && Center.RoomId==0) && !overlay?1:0;
                    if(fadeAge==1)pageFade.alpha=1;
                    if(ui.Events) ui.Events.GetComponent<EventSystem>().sendNavigationEvents=overlay || namingFlag ||
                        scienceOpen && (labPage==LabPage.Studio && studioPopup==StudioPopup.Search ||
                            labPage==LabPage.Notebook && writing!=null);
                    if(overlay) DrawWindow();
                    else if(planningScience)DrawManifest();
                    else if(scienceOpen)ScienceDesk();
                    else if(stageDesk)StageDesk();
                    else if(AtCenter){if(!hide) BuildPort();}
                    else if(!hide)
                    {
                        if(IsMap && (!LabOpen || LaunchLab)) BuildChart();
                        else if(Observation)BuildObservation();
                        if(LaunchLab && !legacyFlight) BuildFlight();
                        if(Center!=null && IsMap) ui.Button(page,"Назад в «Венец»",W/2-110,H-(FocusInterface?88:157),220,48,ReturnToPort,false,"LaunchPad");
                    }
                }
                LayoutUs=(Watch.GetTimestamp()-t)*1e6/Watch.Frequency;
            }
            else LayoutUs=0;
            if(fadeAge<1)
            {
                fadeAge=ui.Motion?Mathf.Min(1,fadeAge+Time.unscaledDeltaTime/Fade):1;
                pageFade.alpha=Mathf.SmoothStep(overlay?.48f:.85f,1,fadeAge);
            }
            if(HomeBackground)homeMovie.Tick();
            if(GuestsEnabled)Parade.Tick(Mathf.Min(Time.unscaledDeltaTime,.16f));
            onInstrument?.Invoke();
            if(Time.unscaledTimeAsDouble>=refreshAt)
            {
                refreshAt=Time.unscaledTimeAsDouble+.1;
                onTelemetry?.Invoke();
            }
            RetainedUs=(Watch.GetTimestamp()-t)*1e6/Watch.Frequency;
        }

        void DrawWindow()
        {
            if(window is Window.FlightMenu or Window.Retry){FlightOverlay();return;}
            if(HomeBackground)
            {
                float w=Math.Max(W,H*16/9),h=w*9/16;
                var photo=OaControls.Node(page,"Аурелис",(W-w)/2,(H-h)/2,w,h).gameObject.AddComponent<RawImage>();
                homeMovie.Present(photo,ui.Motion && !options.Reduced,ui.Kit.background);
            }
            if(window==Window.Menu)
            {
                if(GuestsEnabled)Parade.Present(lens,ui,page);
                BuildHome();return;
            }
            ui.Image(page,null,0,0,W,H,new Color(Ink.r,Ink.g,Ink.b,.68f)).raycastTarget=true;
            if(window==Window.Workshop){WorkshopMenu();return;}
            var sheet=ui.Panel(page,(W-690)/2,(H-712)/2,690,712);
            string title=window switch {
                Window.Careers=>"Космические программы",Window.Budget=>InRoom && Center.RoomId==0?"Смета аппарата":"Счёт программы",
                Window.Settings=>"Настройки",Window.Programs=>"Новая программа",Window.Exit=>"Выйти из игры?",
                Window.Time=>"Время системы",Window.Launcher=>"Навигация",Window.Notices=>"Лицензии",
                Window.Replace=>"Завершить текущий сеанс?",_=>"Загрузить полёт"};
            ui.CaptionAt(sheet,title,28,47,565,26,null,700);
            ui.Tool(sheet,"X",638,46,Back,"Назад   Esc");
            ui.Rule(sheet,26,87,638);
            if(window==Window.Careers){CareerPicker(sheet);return;}
            if(window==Window.Budget){BuildBudget(sheet);return;}
            if(window==Window.Settings){BuildSettings(sheet);return;}
            if(window==Window.Notices)
            {
                string notices=string.Join("\n\n",Array.ConvertAll(ui.Kit.notices,n=>n.text));
                var scroll=ui.Scroll(sheet,20,110,650,564,12000);
                var t=ui.CaptionAt(scroll,notices,16,0,606,15,Secondary);
                t.resizeTextForBestFit=false;t.alignment=TextAnchor.UpperLeft;
                float height=t.preferredHeight+50;
                t.rectTransform.sizeDelta=new Vector2(606,height);
                t.rectTransform.anchoredPosition=new Vector2(16,-12);
                scroll.sizeDelta=new Vector2(640,height);
                return;
            }
            if(window==Window.Time){BuildDate(sheet);return;}
            if(window==Window.Launcher){BuildNavigation(sheet);return;}
            bool canLoad=HasFlightSave;
            if(window==Window.Load || window==Window.Programs)ProgramEntry(sheet);
            if(window==Window.Load && Career!=null)
            {
                ui.CaptionAt(sheet,Career.Name,30,143,610,23,null,700);
                Paragraph(sheet,"Возврат к последней записи заменит текущий сеанс. Полученные данные и расходы программы сохраняются.",30,198,620,104,17);
                ui.Button(sheet,"Восстановить программу",30,320,630,58,RestoreCheckpoint,true,"FolderOpen");
                if(programMessage!=null)ui.CaptionAt(sheet,programMessage,30,421,628,15,Secondary);
                return;
            }
            if(window==Window.Programs)
            {
                ui.CaptionAt(sheet,Career?.Name??"Свободная программа",30,146,606,22,Lavender);
                ui.CaptionAt(sheet,"Собери аппарат или исследуй систему с карты.",30,190,618);
                ui.Button(sheet,"Космодром «Венец»",30,244,630,58,LabOpen&&!LaunchLab?null:OpenCenter,true,"LaunchPad");
                ui.Button(sheet,"Открыть карту",30,322,290,58,()=>{
                    if(LabOpen)OpenWindow(Window.Replace);
                    else if(Center!=null){PlayWorld();PortMap();}
                    else StartProgram();
                },false,"Orbit");
                ui.Button(sheet,"Загрузить центр",332,322,328,58,HasCenterSave&&!LabOpen?()=>LoadCenter():null,false,"Save");
                return;
            }
            string description=window==Window.Exit?(Career!=null?"Игра сохранит текущую программу перед выходом.":"Несохранённый полёт будет потерян."):window==Window.Replace?
                "Будет остановлен текущий полёт. Запись на диске сохранится.":
                canLoad?"Последняя запись полётной лаборатории. Текущий полёт заменится.":"Нет сохранённых полётов. Используй «Записать» во время полёта.";
            ui.CaptionAt(sheet,description,30,166,630,16,Secondary);
            var note=ui.CaptionAt(sheet,"",30,235,628,16,Warning);
            if(window==Window.Load) ui.Button(sheet,"Загрузить",30,320,630,58,canLoad?()=>{
                if(LoadFlight()){ResumeFlightView();}
                else note.text="Версия записи несовместима или данные повреждены.";
            }:null,true,"FolderOpen");
            else ui.Button(sheet,window==Window.Exit?"Выйти":"Начать",30,320,630,58,()=>{
                if(window==Window.Replace){StartProgram();return;}
                if(Career!=null && !CheckpointProgram()){note.text=programMessage;uiDirty=false;return;}
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            },true);
            ui.Button(sheet,"Назад",30,395,630,54,Back);
        }

        void ResumeFlightView()
        {
            if(!LaunchLab || !Venets.IsPad(ContactFlight.Stand))ReleasePort();
            savedRate=0;
            PlayWorld();
        }

        void BuildHome()
        {
            float left=Mathf.Max(0,(W-1920)/2),top=(H-1080)/2;
            var rail=OaControls.Node(page,"Программа",left,top,650,1080);
            ui.Image(rail,"Brand/OrbitalApes",464,224,164,164).preserveAspect=true;
            ui.CaptionAt(rail,"ORBITAL",130,194,510,85,null,900);
            ui.CaptionAt(rail,"APES",124,300,357,95,Accent,900);
            bool slot=HasFlightSave;
            var first=ui.Hit(rail,"Continue",130,450,500,104,()=>{
                if(resumeSession) PlayWorld();
                else if(slot){if(LoadFlight()){ResumeFlightView();}else OpenWindow(Window.Load);}
                else OpenCenter();
            },Primary);
            ui.Icon(first.transform,"Play-Bold",45,52,31,Ink);
            ui.CaptionAt(first.transform,resumeSession||slot?"Продолжить":"Начать",82,35,342,28,Ink,700);
            ui.CaptionAt(first.transform,resumeSession?(Career?.Name??"Текущий сеанс"):slot?"Последний полёт":"Аурелис   ·   Песочница",82,72,346,17,Ink);
            ui.Icon(first.transform,"ChevronRight-Bold",460,52,27,Ink);
            ui.Panel(rail,130,572,500,274);
            void Item(int index,string name,string icon,Window target)
            {
                int y=608+index*67;
                ui.Icon(rail,icon,174,y,24);
                ui.CaptionAt(rail,name,210,y,340,21);
                ui.Icon(rail,"ChevronRight",592,y,20,Secondary);
                ui.Hit(rail,name,134,y-31,490,62,()=>OpenWindow(target));
                if(index<3) ui.Rule(rail,158,y+34,444);
            }
            Item(0,"Новая программа","Plus",Window.Programs);
            Item(1,"Загрузить игру","FolderOpen",Window.Load);
            Item(2,"Настройки","Settings",Window.Settings);
            Item(3,"Выйти из игры","LogOut",Window.Exit);
            if(Career!=null)ui.Button(rail,"Счёт и сохранение",130,860,500,58,OpenBudget,false,"Save");
            else ui.Button(rail,"Космодром «Венец»",130,860,500,58,LabOpen&&!LaunchLab?null:OpenCenter,false,"LaunchPad");
            var footer=OaControls.Node(rail,"Footer",0,FooterOffset(H),650,1080);
            ui.Panel(footer,130,946,228,55,Strip);
            ui.Icon(footer,"Globe",160,973);
            ui.CaptionAt(footer,"Русский",184,973,94,17);
            ui.Hit(footer,"Language",130,946,167,55,null,null,"Доступен русский язык");
            ui.Image(footer,null,299,961,1,24,Line);
            ui.Icon(footer,deviceProfile.muted?"VolumeX":"Volume2",328,973,22,deviceProfile.muted?Disabled:OaTheme.Text);
            ui.Hit(footer,"Audio",301,946,55,55,ToggleMute,null,"Включить или отключить звук");
            ui.Hit(footer,"Licenses",130,1014,240,40,()=>OpenWindow(Window.Notices));
            ui.CaptionAt(footer,"v"+Application.version+"    /    Лицензии",136,1034,350,14,Secondary);
            if(EventSystem.current && Mouse.current==null)
                EventSystem.current.SetSelectedGameObject(first.gameObject);
        }
    }
}
