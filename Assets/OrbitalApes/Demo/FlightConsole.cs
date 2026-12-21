using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.EventSystems;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    // The disk only accepts a drag after the pilot explicitly chooses
    // manual control. Pressing a flight instrument cannot cancel guidance.
    internal sealed class OaFlightStick : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        internal System.Func<bool> Enabled;
        internal System.Action Choose;
        internal Vector3 Demand {get;private set;}
        internal Vector2 Thumb {get;private set;}
        bool engaged;
        int finger;
        void OnDisable(){Release();}
        void OnApplicationFocus(bool focused){if(!focused)Release();}
        void Release(){engaged=false;Thumb=default;Demand=default;}

        public void OnPointerClick(PointerEventData e)
        {
            if(e.button==PointerEventData.InputButton.Left && e.eligibleForClick)Choose();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            e.eligibleForClick=false;
            if(engaged || e.button==PointerEventData.InputButton.Middle)return;
            if(!Enabled()) {Choose();return;}
            finger=e.pointerId;
            engaged=true;
        }

        public void OnDrag(PointerEventData e)
        {
            if(!engaged || finger!=e.pointerId)return;
            if(!Enabled()){Release();return;}
            var rect=(RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out var current);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.pressPosition,e.pressEventCamera,out var start);
            var delta=Vector2.ClampMagnitude((current-start)/64f,1);
            bool roll=e.button==PointerEventData.InputButton.Right;
            Thumb=roll?new Vector2(delta.x,0):delta;
            Demand=roll?new Vector3(0,0,delta.x):new Vector3(-delta.y,delta.x,0);
        }

        public void OnEndDrag(PointerEventData e){if(finger==e.pointerId)Release();}
    }

    public sealed partial class AurelisView
    {
        string flightName,flightToast;
        double toastUntil,cameraHintUntil;
        bool cameraLearned;
        OaFlightStick flightStick;
        bool steeringByMouse;

        void ReleaseHiddenStick()
        {
            if(!overlay && CloseProbe && !scienceOpen && !planningScience && !stageDesk &&
                !WatchingSection && !AtCenter && (!steeringByMouse ||
                flightStick && flightStick.isActiveAndEnabled && !hide))return;
            steeringByMouse=false;
            if(!LaunchLab || ContactFlight is not { } s || s.Motor.Phase!=LaunchPhase.Hand ||
                s.Recovery.Phase!=ReturnPhase.None || s.Wrecked || s.Orders.Assist!=Sas.Manual)return;
            var cmd=s.Orders;
            if(cmd.Stick.Equals(default(Unity.Mathematics.double3)))return;
            cmd.Stick=default;
            s.Command(Snapshot,cmd);
        }

        Sas? hintMode;
        void FlightMessage(string text,Sas? forMode=null)
        {
            hintMode=forMode;
            flightToast=text;
            toastUntil=Time.unscaledTimeAsDouble+3.5;
            refreshAt=0;
        }

        void FlightMenu()=>OpenWindow(Window.FlightMenu);

        void RequestRestart()
        {
            if(LaunchLab)OpenWindow(Window.Retry);
        }

        void SaveFromFlight()
        {
            if(Career==null)SaveFlight();
            else if(!CheckpointProgram()){FlightMessage(programMessage);return;}
            FlightMessage(Career==null?"Полёт сохранён":"Программа сохранена");
        }

        void FlightOverlay()
        {
            ui.Image(page,null,0,0,W,H,new Color(Ink.r,Ink.g,Ink.b,.56f)).raycastTarget=true;
            bool confirm=window==Window.Retry;
            float h=confirm?322:536;
            bool paid=Career!=null && Center!=null && ContactFlight.Vehicle!=null;
            var p=ui.Panel(page,(W-558)*.5f,(H-h)*.5f,558,h);
            ui.CaptionAt(p,confirm?(paid?"Подготовить новый аппарат?":"Вернуть аппарат на старт?"):"Полёт на паузе",28,46,452,25,null,700);
            ui.Tool(p,"X",514,46,PlayWorld,"Вернуться в полёт");
            ui.Rule(p,26,84,506);
            if(confirm)
            {
                ui.CaptionAt(p,paid?"Текущий аппарат сохранится. Новый старт":"Текущий полёт завершится. Несохранённые данные",30,123,498,17);
                ui.CaptionAt(p,paid?"оплачивается по смете при выкатке из цеха.":"с борта будут потеряны. Запись на диске останется.",30,153,498,17);
                ui.Button(p,"Продолжить полёт",28,192,502,52,PlayWorld,true,"Play-Bold");
                ui.Button(p,paid?"Перейти в цех":"Начать заново",28,252,502,48,()=>{
                    PlayWorld();
                    if(!paid){Relaunch();return;}
                    if(!CheckpointProgram()){FlightMessage(programMessage);return;}
                    OpenCenter();SelectFacility(0);EnterFacility();
                },false,paid?"Warehouse":"Undo2");
                return;
            }
            ui.Button(p,"Продолжить полёт",28,108,502,58,PlayWorld,true,"Play-Bold");
            ui.Button(p,"Сохранить полёт",28,182,247,52,()=>{PlayWorld();SaveFromFlight();},false,"Save");
            ui.Button(p,"Загрузить",283,182,247,52,()=>OpenWindow(Window.Load),false,"FolderOpen");
            ui.Button(p,"Настройки",28,244,247,52,SettingsMenu,false,"Settings");
            ui.Button(p,paid?"В цех":"Новый старт",283,244,247,52,RequestRestart,false,"RotateCcw");
            ui.Button(p,Center!=null?"В космодром":"Закончить опыт",28,306,247,52,()=>{
                PlayWorld();
                if(Center!=null)ReturnToPort();else EndTrial();
            },false,Center!=null?"LaunchPad":"LogOut");
            ui.Button(p,"Главное меню",283,306,247,52,MainMenu,false,"Menu");
            ui.Rule(p,26,385,506);
            ui.Icon(p,"Mouse",46,428,24);
            ui.CaptionAt(p,"Потяни мышью для обзора. Колесо меняет масштаб.",72,428,458,16,Secondary);
            ui.Icon(p,"MousePointer2",46,479,23);
            ui.CaptionAt(p,Outside?"Нажми F у люка, чтобы вернуться. P — пауза.":ContactFlight.Vehicle!=null?"Правый клик по детали открывает её управление.":
                "Нажми «Камера», чтобы выбрать удобный ракурс.",72,479,458,16,Secondary);
        }

        static string ShotName(FlightShot mode)=>mode switch
        {
            FlightShot.Follow=>"Весь аппарат",FlightShot.Close=>"Крупный план",
            FlightShot.Orbit=>"Дальний план",_=>"Нижний ракурс"
        };

        // Keep the actual vehicle at true size. When the hull becomes too
        // small to pick, put an offset reset button beside its projected COM.
        void FlightLocator(ProbeFlight s)
        {
            var group=OaControls.Node(page,"Ориентир аппарата",0,0,0,0);
            ui.Icon(group,"Crosshair",0,0,38,Ink);
            ui.Icon(group,"Crosshair",0,0,32,OaTheme.Focus);
            var button=ui.Button(group,"К аппарату",28,-22,162,44,()=>{
                FrameFlight();
                cameraTool.Dirty=true;
            },false,"LocateFixed",false,"Вернуться к аппарату");
            var distance=button.GetComponentInChildren<UnityEngine.UI.Text>();
            var box=(RectTransform)button.transform;
            double metres=0;
            group.gameObject.SetActive(false);
            onInstrument+=()=>{
                var relative=Snapshot[earth].Position-Eye.Global+s.Working.Position;
                metres=Unity.Mathematics.math.length(relative);
                double size=s.Recovery.Detached?3:System.Math.Max(2,s.Stack?.Height??17);
                bool show=!s.Wrecked && !inspectClose && metres>size*(group.gameObject.activeSelf?18:22);
                if(show)
                {
                    var screen=lens.WorldToScreenPoint(transform.position+Float(relative));
                    show=screen.z>0 && lens.pixelRect.Contains(screen);
                    if(show)
                    {
                        float x=screen.x/ui.Root.scaleFactor;
                        group.anchoredPosition=new Vector2(x,(screen.y-Screen.height)/ui.Root.scaleFactor);
                        box.anchoredPosition=new Vector2(x>W*.56f?-190:28,22);
                    }
                }
                if(show!=group.gameObject.activeSelf)group.gameObject.SetActive(show);
            };
            onTelemetry+=()=>{
                if(group.gameObject.activeSelf)distance.text=CameraDistance(metres);
            };
        }

        static string CameraDistance(double metres)=>metres switch
        {
            <1000=>$"{metres:N0} м",
            <100000=>$"{metres*.001:N1} км",
            _=>$"{metres*.001:N0} км"
        };

        void FlightCameraPanel(FlightTool tool)
        {
            var p=tool.Body;
            for(int i=0;i<4;i++)
            {
                var mode=(FlightShot)i;
                ui.Button(p,ShotName(mode),12+i%2*158,64+i/2*52,150,44,()=>{
                    FrameFlight();shot=mode;cameraLearned=true;tool.Dirty=true;
                },false,null,mode==shot);
            }
            ui.Button(p,"Дальше",12,174,150,44,()=>ZoomFlight(-1.5),false,"Minus");
            ui.Button(p,"Ближе",170,174,150,44,()=>ZoomFlight(1.5),false,"Plus");
            ui.Button(p,"В центр",12,226,308,46,()=>{FrameFlight();tool.Dirty=true;},false,"LocateFixed");
            ui.CaptionAt(p,"Тяни мышью, чтобы повернуть вид.",18,298,298,15,Secondary);
            ui.CaptionAt(p,"Зажми колесо для сдвига.",18,323,298,15,Secondary);
            ui.CaptionAt(p,"До аппарата",18,357,164,16);
            var distance=ui.CaptionAt(p,"",181,357,131,17,Lavender,700,TextAnchor.MiddleRight);
            tool.Window.SetHeight(386);
            tool.Update=()=>{
                distance.text=CameraDistance(Unity.Mathematics.math.length(
                    Snapshot[earth].Position-Eye.Global+ContactFlight.Working.Position));
                if(tool.Window.Folded)tool.Window.Summary("Камера   "+distance.text);
            };
        }

    }
}
