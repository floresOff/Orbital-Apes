using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        enum FlightPanel { None, Camera, Power, Assist }
        FlightPanel flightPanel;
        string flightName,flightToast;
        double toastUntil;
        bool cameraLearned;

        void FlightMessage(string text)
        {
            flightToast=text;
            toastUntil=Time.unscaledTimeAsDouble+3.5;
            refreshAt=0;
        }

        void ShowFlightPanel(FlightPanel next)
        {
            flightPanel=flightPanel==next?FlightPanel.None:next;
            uiDirty=true;
        }

        void FlightMenu()
        {
            flightPanel=FlightPanel.None;
            OpenWindow(Window.FlightMenu);
        }

        void RequestRestart()
        {
            if(!LaunchLab)return;
            flightPanel=FlightPanel.None;
            OpenWindow(Window.Retry);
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
            var p=ui.Panel(page,(W-558)*.5f,(H-h)*.5f,558,h);
            ui.CaptionAt(p,confirm?"Вернуть аппарат на старт?":"Полёт на паузе",28,46,452,25,null,700);
            ui.Tool(p,"X",514,46,PlayWorld,"Вернуться в полёт");
            ui.Rule(p,26,84,506);
            if(confirm)
            {
                ui.CaptionAt(p,"Текущий полёт завершится. Несохранённые данные",30,123,498,17);
                ui.CaptionAt(p,"с борта будут потеряны. Запись на диске останется.",30,153,498,17);
                ui.Button(p,"Продолжить полёт",28,192,502,52,PlayWorld,true,"Play-Bold");
                ui.Button(p,"Начать заново",28,252,502,48,()=>{
                    PlayWorld();
                    Relaunch();
                },false,"Undo2");
                return;
            }
            ui.Button(p,"Продолжить полёт",28,108,502,58,PlayWorld,true,"Play-Bold");
            ui.Button(p,"Сохранить полёт",28,182,247,52,()=>{PlayWorld();SaveFromFlight();},false,"Save");
            ui.Button(p,"Загрузить",283,182,247,52,()=>OpenWindow(Window.Load),false,"FolderOpen");
            ui.Button(p,"Настройки",28,244,247,52,SettingsMenu,false,"Settings");
            ui.Button(p,"Новый старт",283,244,247,52,RequestRestart,false,"Undo2");
            ui.Button(p,Center!=null?"В космодром":"Закончить опыт",28,306,247,52,()=>{
                PlayWorld();
                if(Center!=null)ReturnToPort();else EndTrial();
            },false,Center!=null?"House":"LogOut");
            ui.Button(p,"Главное меню",283,306,247,52,MainMenu,false,"Menu");
            ui.Rule(p,26,385,506);
            ui.Icon(p,"Mouse",46,428,24);
            ui.CaptionAt(p,"Потяни мышью для обзора. Колесо меняет масштаб.",72,428,458,16,Secondary);
            ui.Icon(p,"MousePointer2",46,479,23);
            ui.CaptionAt(p,ContactFlight.Vehicle!=null?"Правый клик по детали открывает её управление.":
                "Нажми «Камера», чтобы выбрать удобный ракурс.",72,479,458,16,Secondary);
        }

        static string ShotName(FlightShot mode)=>mode switch
        {
            FlightShot.Follow=>"Весь аппарат",FlightShot.Close=>"Двигатели",
            FlightShot.Orbit=>"Дальний план",_=>"С площадки"
        };

        void FlightCameraPanel(float top)
        {
            var p=ui.Panel(page,32,top,332,334,CardArt);
            ui.CaptionAt(p,"Камера",20,32,210,20,null,700);
            ui.Tool(p,"X",300,32,()=>ShowFlightPanel(FlightPanel.None),"Закрыть");
            for(int i=0;i<4;i++)
            {
                var mode=(FlightShot)i;
                ui.Button(p,ShotName(mode),12+i%2*158,64+i/2*52,150,44,()=>{
                    FrameFlight();shot=mode;cameraLearned=true;uiDirty=true;
                },false,null,mode==shot);
            }
            ui.Button(p,"Дальше",12,174,150,44,()=>ZoomFlight(-1.5),false,"Minus");
            ui.Button(p,"Ближе",170,174,150,44,()=>ZoomFlight(1.5),false,"Plus");
            ui.Button(p,"В центр",12,226,308,46,()=>{FrameFlight();uiDirty=true;},false,"LocateFixed");
            ui.CaptionAt(p,"Зажми колесо и потяни для смещения.",16,301,300,15,Secondary,500,Middle);
        }

        static string AssistName(Sas mode)=>mode switch
        {
            Sas.Manual=>"Вручную", Sas.Hold=>"Удерживать", Sas.Vertical=>"Вертикаль",
            Sas.Prograde=>"По скорости", Sas.Retrograde=>"Против скорости",
            Sas.Normal=>"Нормаль", Sas.Radial=>"Радиально",_=>"По цели"
        };

        void AssistPanel()
        {
            var p=ui.Panel(page,454,H-448,362,270,CardArt);
            ui.CaptionAt(p,"Стабилизация",20,32,245,20,null,700);
            ui.Tool(p,"X",330,32,()=>ShowFlightPanel(FlightPanel.None),"Закрыть");
            void Choice(int i,Sas mode,string tooltip)
            {
                ui.Button(p,AssistName(mode),12+i%2*174,62+i/2*50,164,43,()=>{
                    var s=ContactFlight;
                    if(s.Recovery.Phase==ReturnPhase.None && !s.Wrecked)
                    {
                        var cmd=s.Orders;
                        cmd.Assist=mode;
                        cmd.Hold=s.State.Attitude;
                        s.Command(Snapshot,cmd);
                    }
                    ShowFlightPanel(FlightPanel.None);
                },false,null,ContactFlight.Motor.Phase==LaunchPhase.Hand && ContactFlight.Orders.Assist==mode,tooltip);
            }
            Choice(0,Sas.Manual,"Отключить стабилизацию");
            Choice(1,Sas.Hold,"Сохранить текущую ориентацию");
            Choice(2,Sas.Prograde,"Нос по направлению движения");
            Choice(3,Sas.Retrograde,"Нос против движения");
            Choice(4,Sas.Vertical,"Направить нос вверх");
            Choice(5,Sas.Radial,"Поперёк скорости, от планеты в плоскости орбиты");
            Choice(6,Sas.Normal,"Перпендикулярно плоскости орбиты");
            ui.CaptionAt(p,"Отключит автопилот",190,234,156,14,Warning,500,Middle).enabled=ContactFlight.Motor.Phase!=LaunchPhase.Hand;
        }
    }
}
