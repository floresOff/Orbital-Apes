using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    // One retained mesh under the seven real buttons. Their orientation and
    // names remain accessible even while the spacecraft itself is tumbling.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OaDirectionDial : MaskableGraphic
    {
        internal const int Count=7;
        internal const float Diameter=200;
        internal static Vector2 Point(int slot)
        {
            if(slot==6)return Vector2.zero;
            float a=(90-slot*60)*Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a),Mathf.Sin(a))*67;
        }

        int active=-2;
        internal void Select(int slot)
        {
            if(active==slot)return;
            active=slot;
            SetVerticesDirty();
        }
        public override bool Raycast(Vector2 screen,Camera cam)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,screen,cam,out var p) &&
                (p-rectTransform.rect.center).sqrMagnitude<=Diameter*Diameter*.25f;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 origin=rectTransform.rect.center;
            void Disk(Vector2 point,float radius,int steps,Color tint)
            {
                int start=mesh.currentVertCount;
                mesh.AddVert(origin+point,tint,Vector2.zero);
                for(int i=0;i<steps;i++)
                {
                    float a=2*Mathf.PI*i/steps;
                    var edge=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    mesh.AddVert(origin+point+edge*radius,tint,Vector2.zero);
                }
                for(int i=0;i<steps;i++)
                    mesh.AddTriangle(start,start+1+(i+1)%steps,start+1+i);
            }
            Disk(default,100,64,Color.Lerp(Line,Secondary,.25f));
            var shell=Color.Lerp(Ink,Color.black,.39f);
            shell.a=.95f;
            Disk(default,98.5f,64,shell);
            Disk(default,42,36,Line);
            Disk(default,40.5f,36,Ink);
            for(int i=0;i<Count;i++)
            {
                Vector2 p=Point(i);
                bool selected=i==active;
                Disk(p,26,32,selected?OaTheme.Focus:Color.Lerp(Line,Secondary,.14f));
                Disk(p,selected?23:24.6f,32,selected?Color.Lerp(Success,OaTheme.Focus,.62f):Color.Lerp(Ink,Line,.37f));
            }
        }
    }

    public sealed partial class AurelisView
    {
        // The reference switch only changes the available shortcuts. Never
        // change a held attitude or selected physical target just to display speed.
        static readonly Sas[] GroundKeys={Sas.Vertical,Sas.SurfacePrograde,Sas.South,Sas.Nadir,
            Sas.SurfaceRetrograde,Sas.North,Sas.Hold};
        static readonly Sas[] OrbitKeys={Sas.Normal,Sas.Prograde,Sas.RadialIn,Sas.AntiNormal,
            Sas.Retrograde,Sas.Radial,Sas.Hold};
        Sas DirectionKey(int index)=>(surfaceSpeed?GroundKeys:OrbitKeys)[index];
        static string AssistName(Sas mode)=>mode switch
        {
            Sas.Manual=>"Вручную",Sas.Hold=>"Удерживать",Sas.Vertical=>"Вертикаль",
            Sas.Nadir=>"Вниз",Sas.North=>"Север",Sas.South=>"Юг",
            Sas.Prograde=>"По орбите",Sas.Retrograde=>"Против орбиты",
            Sas.SurfacePrograde=>"По скорости",Sas.SurfaceRetrograde=>"Против скорости",
            Sas.Normal=>"Нормаль",Sas.AntiNormal=>"Антинормаль",
            Sas.Radial=>"Радиально",Sas.RadialIn=>"К планете",_=>"По цели"
        };

        static string DirectionHint(Sas mode)=>mode switch
        {
            Sas.Hold=>"Зафиксировать текущую ориентацию",
            Sas.Vertical=>"Вверх по местной вертикали",
            Sas.Nadir=>"Вниз к центру планеты",
            Sas.North=>"На север вдоль горизонта",Sas.South=>"На юг вдоль горизонта",
            Sas.SurfacePrograde=>"По скорости над поверхностью",
            Sas.SurfaceRetrograde=>"Против скорости над поверхностью",
            Sas.Prograde=>"По орбитальной скорости",Sas.Retrograde=>"Против орбитальной скорости",
            Sas.Normal=>"По нормали к орбите",Sas.AntiNormal=>"Против нормали к орбите",
            Sas.Radial=>"Поперёк скорости, от планеты",Sas.RadialIn=>"Поперёк скорости, к планете",
            _=>"Ручное управление"
        };

        static string DirectionIcon(Sas mode)=>mode switch
        {
            Sas.Vertical=>"Rise",Sas.Nadir=>"Descend",Sas.Normal=>"Normal",Sas.AntiNormal=>"AntiNormal",
            Sas.Prograde or Sas.SurfacePrograde=>"Prograde",
            Sas.Retrograde or Sas.SurfaceRetrograde=>"Retrograde",
            Sas.Radial=>"RadialOut",Sas.RadialIn=>"RadialIn",_=>"Lock"
        };

        // Keyboard and the command module step through the same targets as the dial.
        // Never cycle into optical tracking without a target and a fitted instrument.
        void CycleSteering()
        {
            if(!LaunchLab || IsMap)return;
            var mode=ContactFlight.Orders.Assist;
            Sas next=Sas.Hold;
            if(mode==Sas.Hold)next=DirectionKey(0);
            else for(int i=0;i<6;i++)
            {
                if(mode!=DirectionKey(i))continue;
                next=i==5?Sas.Manual:DirectionKey(i+1);
                break;
            }
            SetSteering(next);
        }

        void SetSteering(Sas mode)
        {
            if(!LaunchLab || IsMap || WatchingSection || ContactFlight is not { } s ||
                s.Wrecked || s.Recovery.Phase!=ReturnPhase.None)return;
            var cmd=s.Orders;
            if(s.Motor.Phase!=LaunchPhase.Hand)
            {
                cmd.Ignition=s.Motor.Spool>.001;
                cmd.Throttle=s.Motor.Spool;
            }
            if(s.Mode==PhysicsMode.Rails && !Clock.Paused)SetFlightWarp(1);
            cmd.Stick=default;
            cmd.Assist=mode;
            cmd.Hold=s.State.Attitude;
            s.Command(Snapshot,cmd);
            refreshAt=0;
            if(mode==Sas.Manual)FlightMessage(ManualHint,Sas.Manual);
        }

        void SteeringShortcuts(RectTransform nav,ProbeFlight s)
        {
            var parent=OaControls.Node(nav,"Направления SAS",484,187,OaDirectionDial.Diameter,OaDirectionDial.Diameter);
            var wheel=parent.gameObject.AddComponent<OaDirectionDial>();
            var labels=new Text[OaDirectionDial.Count];
            var symbols=new Image[labels.Length];
            var buttons=new Button[labels.Length];
            for(int i=0;i<labels.Length;i++)
            {
                int slot=i;
                var point=OaDirectionDial.Point(slot);
                float x=100+point.x,y=100-point.y;
                symbols[i]=ui.Icon(parent,"Icons/Flight/Lock",x,y,29);
                if(slot==2 || slot==5)
                    labels[i]=ui.CaptionAt(parent,slot==5?"С":"Ю",x-20,y,40,22,Warning,700,Middle);
                buttons[i]=ui.Hit(parent,AssistName(DirectionKey(i)),x-25,y-25,50,50,
                    ()=>SetSteering(DirectionKey(slot)),liveHelp:()=>DirectionHint(DirectionKey(slot))+
                        (s.Motor.Phase==LaunchPhase.Hand?"":"   ·   отключит автопилот"));
            }
            var control=ui.Button(nav,"SAS",125,329,218,45,()=>
                SetSteering(s.Motor.Phase==LaunchPhase.Hand && s.Orders.Assist==Sas.Manual?Sas.Hold:Sas.Manual),
                false,OaSymbols.Steering,false,"Включить удержание или перейти на ручное управление");
            var status=control.GetComponentInChildren<Text>();
            bool? lastReference=null;
            int last=-2;
            onTelemetry+=()=>{
                int active=-1;
                bool pilot=s.Motor.Phase==LaunchPhase.Hand;
                var mode=s.Orders.Assist;
                if(pilot)
                    for(int i=0;i<buttons.Length;i++)if(mode==DirectionKey(i))active=i;
                if(lastReference!=surfaceSpeed || last!=active)
                {
                    for(int i=0;i<buttons.Length;i++)
                    {
                        var target=DirectionKey(i);
                        bool letter=target==Sas.North || target==Sas.South;
                        var tint=i==active?Ink:i==1 || i==4?OaTheme.Focus:
                            i==6?OaTheme.Text:surfaceSpeed?Warning:i==0 || i==3?Lavender:Secondary;
                        if(labels[i]){labels[i].enabled=letter;labels[i].color=tint;}
                        symbols[i].enabled=!letter;
                        symbols[i].sprite=ui.Kit.Art("Icons/Flight/"+DirectionIcon(target));
                        symbols[i].color=tint;
                        buttons[i].name=AssistName(target);
                    }
                    lastReference=surfaceSpeed;
                    last=active;
                    wheel.Select(active);
                }
                status.color=!pilot?Warning:mode==Sas.Manual?Secondary:OaTheme.Focus;
                status.text=!pilot?"Автопилот":mode==Sas.Manual?"SAS   выкл":"SAS   "+AssistName(mode);
            };
        }
    }
}
