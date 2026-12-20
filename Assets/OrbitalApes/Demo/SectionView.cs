using OrbitalApes.Celestial;
using Unity.Mathematics;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void BuildSectionView()
        {
            var sim=ContactFlight;
            var debris=sim.Debris;
            var panel=ui.Panel(page,32,28,350,312,CardArt);
            ui.Tool(panel,"ChevronLeft",33,33,debris.Count>1?()=>NextSection(-1):null,"Предыдущая часть    [");
            ui.CaptionAt(panel,$"Отделение    {sectionIndex+1} / {debris.Count}",61,33,228,16,Lavender,700,Middle);
            ui.Tool(panel,"ChevronRight",317,33,debris.Count>1?()=>NextSection(1):null,"Следующая часть    ]");
            ui.CaptionAt(panel,debris[sectionIndex].Name,22,82,306,20,null,700);
            var state=ui.CaptionAt(panel,"",22,111,308,16,Secondary,600);
            var clearance=ui.Value(panel,"Над поверхностью",154,350);
            var vertical=ui.Value(panel,"По вертикали",186,350);
            var inventory=ui.Value(panel,"Масса",218,350);
            var remaining=ui.Value(panel,"Остаток топлива",250,350);
            var impact=ui.CaptionAt(panel,"",22,286,306,15,Secondary);
            onTelemetry+=()=>
            {
                if(!WatchingSection)return;
                var bit=ContactFlight.Debris[sectionIndex];
                var frame=Snapshot[earth].Rotation;
                var sample=bit.ForView(Snapshot[earth].Body,Snapshot.Instant);
                var p=sample.Position;
                var height=Ground.SurfaceDistance(math.mul(math.transpose(frame.Axes),p));
                var speed=math.dot(sample.Velocity,math.normalize(p));
                var hit=bit.Breakup.Target==ContactTarget.None?bit.Strike:bit.Breakup;
                string status=bit.Phase switch
                {
                    SectionState.Afloat=>"Приводнение",
                    SectionState.Grounded=>"На грунте",
                    _=>math.abs(speed)<.05?"Свободный полёт":speed>0?"Набор высоты":"Снижение"
                };
                state.text=bit.Charred?"Обломок   ·   "+status:status;
                state.color=bit.Charred?Warning:OaTheme.Focus;
                clearance.text=$"{math.max(0,height):N1} м";
                vertical.text=$"{speed:+0.0;-0.0;0} м/с";
                inventory.text=$"{bit.Mass:N1} кг";
                remaining.text=$"{bit.Fuel:N1} кг";
                impact.text=hit.Target switch
                {
                    ContactTarget.None=>$"После сброса   {(double)(Snapshot.Instant.Total-bit.Released.Total):N1} с",
                    ContactTarget.Thermal=>"Разрушение от нагрева",
                    ContactTarget.Vehicle=>$"Удар об аппарат   {hit.Speed:N1} м/с",
                    ContactTarget.Sea=>$"Вход в воду   {hit.Speed:N1} м/с",
                    _=>$"{(hit.Ignited?"Вспышка топлива":"Удар о грунт")}   {hit.Speed:N1} м/с"
                };
            };
            if(!sim.Wrecked)
                ui.Button(page,"К аппарату    Home",32,353,350,52,()=>FollowDebris(-1),true,"LocateFixed");
            else
            {
                ui.CaptionAt(page,"Аппарат разрушен",40,378,314,19,Warning,700);
                ui.Button(page,"Новый старт",32,408,350,52,RequestRestart,true,"RotateCcw");
            }
            var right=ui.Panel(page,W-236,28,204,56,CardArt);
            ui.Tool(right,"Save",32,28,SaveFlight,"Записать полёт");
            ui.Tool(right,"Map",78,28,CentreTrial,"Карта аппарата    M");
            ui.Tool(right,"Settings",124,28,SettingsMenu,"Настройки");
            ui.Tool(right,"LogOut",170,28,Center!=null?ReturnToPort:EndTrial,Center!=null?"В космодром":"Закончить опыт");
            FlightClock();
        }
    }
}
