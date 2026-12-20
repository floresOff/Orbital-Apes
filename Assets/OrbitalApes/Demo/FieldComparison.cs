using System;
using OrbitalApes.Celestial;
using UnityEngine;
using Unity.Mathematics;
using static OrbitalApes.Demo.OaTheme;
using Spot=OrbitalApes.Celestial.RadarSurvey.Spot;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void FieldChart(RectTransform root,Spot a,Spot b)
        {
            var p=ui.Panel(root,484,141,808,883,CardArt);
            double radius=surveyRanges[radarZoom];
            ui.CaptionAt(p,$"От точки А    /    {a.Number:00}",31,44,260,21,null,700);
            ui.Button(p,"Вся серия",315,19,154,49,()=>FitRadar(true));
            Action<int> adjust=null;
            ui.Tool(p,"Minus",517,44,()=>adjust(1),"Отдалить");
            var range=ui.CaptionAt(p,LengthText(radius),548,44,155,17,null,600,Middle);
            ui.Tool(p,"Plus",745,44,()=>adjust(-1),"Приблизить");
            var plot=OaControls.Node(p,"Радарная схема",93,124,622,622).gameObject.AddComponent<RadarPlot>();
            plot.Survey=radar;
            plot.Extent=radius;
            plot.Selected=radarPick;
            plot.Pick=PickRadar;
            bool pole=Math.Abs(a.Data.latitude)==90;
            void Label(string t,float x,float y)=>ui.CaptionAt(p,t,x-40,y,80,17,Secondary,600,Middle);
            if(!pole){Label("С",404,108);Label("Ю",404,762);Label("З",77,435);Label("В",731,435);}
            ui.Image(p,null,33,795,12,12,OaTheme.Focus);
            ui.CaptionAt(p,$"Суша   {radar.Dry:N0}",57,801,160,17);
            ui.Image(p,null,236,795,12,12,Accent);
            ui.CaptionAt(p,$"Вода   {radar.Ocean+radar.Lakes:N0}",260,801,190,17);
            var stepLabel=ui.CaptionAt(p,"",477,801,299,17,Secondary,600,TextAnchor.MiddleRight);
            var fit=ui.Button(p,"Показать выбранный замер",157,823,494,44,()=>FitRadar(false),false,"LocateFixed");
            string help=!b.Leg.Projectable?"Противоположная точка вне проекции":
                pole?"На полюсе ориентацию задаёт меридиан опоры":"Колесо меняет масштаб. Белое кольцо отмечает выбор.";
            var legend=ui.CaptionAt(p,help,27,844,749,17,!b.Leg.Projectable?Warning:Secondary,600,Middle);
            void ShowScale()
            {
                range.text=LengthText(radius);
                stepLabel.text="Шаг колец    "+LengthText(radius/4);
                bool outside=b.Leg.Projectable && b.Leg.Metres>radius;
                fit.gameObject.SetActive(outside);
                legend.gameObject.SetActive(!outside);
            }
            ShowScale();
            plot.Zoom=adjust=step=>
            {
                if(!ZoomRadar(step))return;
                plot.Extent=radius=surveyRanges[radarZoom];
                plot.SetVerticesDirty();
                ShowScale();
            };
        }

        void FieldCard(RectTransform root,Spot a,Spot b)
        {
            var p=ui.Panel(root,1314,141,558,883,CardArt);
            var r=b.Data;
            bool same=radar.Origin==radarPick;
            bool marked=Journal.Waypoint?.id==r.id;
            ui.CaptionAt(p,same?$"Опора А    /    {a.Number:00}":$"А {a.Number:00}    →    Б {b.Number:00}",29,45,272,23,null,700);
            ui.Button(p,"Сделать опорой",307,19,226,51,same?null:()=>CentreRadar(r.id,a.Data.id),false,"LocateFixed");
            ui.CaptionAt(p,FieldNotes.Area(r),29,106,499,21,null,700);
            ui.CaptionAt(p,$"{Math.Abs(r.latitude):F5}° {(r.latitude<0?"ю. ш.":"с. ш.")}    долг. {r.longitude:+0.00000;-0.00000;0.00000}°",29,144,499,18,Secondary);
            ui.Rule(p,28,179,502);
            void Value(int y,string label,string value,Color? tone=null)
            {
                ui.CaptionAt(p,label,30,y,245,18,Secondary);
                ui.CaptionAt(p,value,255,y,273,19,tone,700,TextAnchor.MiddleRight);
            }
            Value(217,"Дуга от А",same?"Центр схемы":LengthText(b.Leg.Metres),OaTheme.Focus);
            Value(257,"Азимут от А",HeadingText(b.Leg));
            Value(297,"Отметка поверхности",LengthText(r.aux));
            Value(337,"Перепад от А",same?"—":$"{r.aux-a.Data.aux:+#,0.0;-#,0.0;0.0} м");
            if(r.water==1)Value(377,"Местный уклон",$"{r.third:F1}°");
            else Value(377,"Глубина воды",r.waterDepth>=0?LengthText(r.waterDepth):"Нет данных");
            ui.Rule(p,28,414,502);

            double reach=surveyCircles[radarCircle];
            var v=new RadarSurvey.Vicinity(radar,radarPick,reach);
            ui.CaptionAt(p,"Вокруг точки "+(same?"А":"Б"),29,460,299,20,null,700);
            ui.Button(p,LengthText(reach),327,435,205,49,()=>
            {
                radarCircle=(radarCircle+1)%surveyCircles.Length;
                uiDirty=true;
            },false,"Scale",false,"Изменить радиус сравнения");
            Value(518,"Замеры","Суша "+v.Dry+"    /    Вода "+v.Water);
            Value(558,"Перепад на суше",v.Dry>1?LengthText(v.Highest-v.Lowest):"—");
            Value(598,"Наибольший уклон",v.Dry>0?$"{v.Steepest:F1}°":"—");
            bool mixed=v.Water>0 && v.Dry>0;
            string description=v.Farthest<.5?"Пока известна только одна позиция. Повторные отсчёты над ней не описывают соседний склон.":
                mixed?"В этом радиусе есть и вода, и суша. Линия берега между замерами неизвестна.":
                v.Dry==0?"Все эти отражения получены от воды. По ним нельзя узнать форму дна.":
                $"До дальнего замера {LengthText(v.Farthest)}. Рельеф в промежутках и свободное место для опор не проверены.";
            var hint=Paragraph(p,Journal.Error??description,30,623,497,99,18);
            if(mixed || Journal.Error!=null)hint.color=Warning;
            ui.Button(p,marked?"Снять ориентир":"Ориентир в полёте",26,736,506,64,
                Journal.ReadOnly?null:()=>{Journal.Mark(marked?null:r.id);uiDirty=true;},
                !marked,"Target",false,"Показывать расстояние по поверхности и направление. Управление остаётся у пилота.");
            ui.CaptionAt(p,marked?"Эту точку видно на борту":"Можно выбрать любую точку для следующего полёта",
                24,838,510,17,marked?OaTheme.Focus:Secondary,600,Middle);
        }

        void FieldBearing()
        {
            if(Journal.Waypoint is not { } target)return;
            var p=ui.Panel(page,W*.5f-198,106,396,54,TileArt);
            ui.Icon(p,"Target",30,27,21,OaTheme.Focus);
            var label=ui.CaptionAt(p,"",55,27,320,17,null,600,Middle);
            ui.Hit(p,"Ориентир H2",0,0,396,54,()=>OpenRadar(target),null,"По поверхности от подаппаратной точки. Открыть разведку.");
            onTelemetry+=()=>
            {
                var sim=ContactFlight;
                if(sim==null || Snapshot[sim.State.Primary].Body.Id!=target.body || sim.Recovery.Hull.Failed || Payload?.Broken==true)
                {
                    if(p.gameObject.activeSelf)p.gameObject.SetActive(false);
                    return;
                }
                if(!p.gameObject.activeSelf)p.gameObject.SetActive(true);
                var centre=Snapshot[sim.State.Primary];
                var relative=sim.Field.Multiple?sim.State.RelativeTo(Snapshot,sim.State.Primary):sim.Working;
                var up=math.mul(math.transpose(centre.Rotation.Axes),math.normalizesafe(relative.Position));
                ScienceSite.Coordinates(up,out var lat,out var lon);
                var leg=new SurfaceLeg(lat,lon,target.latitude,target.longitude,centre.Body.Radius);
                label.text="До точки    "+LengthText(leg.Metres)+"    /    Аз. "+HeadingText(leg);
            };
        }
    }
}
