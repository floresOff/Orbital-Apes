using System;
using Unity.Mathematics;
using UnityEngine;
using OrbitalApes.Celestial;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool probeSelected;
        static readonly Color Amber=new(1,.76f,.33f), Coral=new(1,.41f,.31f), Ice=new(.39f,.9f,1);
        static readonly string[] Titles={"Круговая орбита","Три начальные скорости","Эллиптическая орбита",
            "Поле Элирии","Элирия и Селена","Кеплер и численный расчёт","Пересечение сферы","Уход от Элирии",
            "Параболическая граница","Своя скорость","С учётом вращения","Три орбиты","Две орбиты","Пролёт у Селены"};
        static readonly string[] TrialButtons={"Круг","Три зонда","Эллипс","Поле","Селена","Кеплер","Падение","Уход","Парабола"};
        bool ProjectProbe(double3 point,out Vector2 pixel,bool hideBehind=true)
        {
            var d=point-Eye.Global;
            var q=Quaternion.Inverse(transform.rotation)*Float(d*RenderScale);
            pixel=default;
            if(q.z<=lens.nearClipPlane || q.z>=lens.farClipPlane) return false;
            pixel=new Vector2(width,uiHeight)*.5f+new Vector2(q.x,-q.y)*(uiHeight*.5f/Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f)/q.z);
            if(pixel.x<0 || pixel.x>width || pixel.y<0 || pixel.y>uiHeight) return false;
            return !hideBehind || !Hidden(-1,math.normalize(d),math.length(d));
        }

        void Dash(Vector2 a,Vector2 b,Color color,float thickness=2)
        {
            var d=b-a;
            var old=GUI.matrix;
            GUI.matrix=old*Matrix4x4.TRS(a,Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg),Vector3.one);
            Fill(new Rect(0,-thickness/2,d.magnitude,thickness),color);
            GUI.matrix=old;
        }
        void Arrow(Vector2 a,Vector2 b,Color color)
        {
            var d=(b-a).normalized;
            var tip=b-6*d;
            var s=new Vector2(-d.y,d.x)*3.2f;
            Dash(a,b,color);
            Dash(b,tip+s,color);Dash(b,tip-s,color);
        }
        void Dot(Vector2 p,Color color,float r=5)
        {
            Box(new Rect(p.x-r-2,p.y-r-2,r*2+4,r*2+4),Panel,r+2);
            Box(new Rect(p.x-r,p.y-r,r*2,r*2),color,r);
        }
        void Tag(Vector2 p,string title,Color color,bool left=false)
        {
            float w=title.Length*8+23;
            float x=math.clamp(p.x+(left?-w-14:14),6,width-w-6);
            Box(new Rect(x,p.y-14,w,28),Panel,5);
            Text(x,p.y-12,w,title,14,color,true,TextAnchor.MiddleCenter);
        }

        void FieldArrows()
        {
            var world=Snapshot[earth];
            for(int j=0;j<3;j++)
            for(int i=0;i<12;i++)
            {
                double theta=i*Math.PI/6;
                var dir=axisX*Math.Cos(theta)+axisY*Math.Sin(theta);
                double r=world.Body.Radius*(1.64+j*.92);
                var a=GravityField.Relative(world.Body,r*dir);
                var from=world.Position+dir*r;
                if(!ProjectProbe(from,out var pixel,false) || !ProjectProbe(from+a*175000,out var to,false)) continue;
                Arrow(pixel,to,j==0?Amber:j==1?Ice:Mint);
                if(i==0) Tag(pixel,$"{math.length(a):F2} м/с²",White);
            }
        }

        void ProbePins()
        {
            var e=Event.current;
            bool repaint=e.type==EventType.Repaint;
            if(Experiment==Trial.Field && repaint) FieldArrows();
            if((Experiment==Trial.Selena || Experiment==Trial.Flyby) && repaint && Chart.Range>30e6)
            {
                foreach(int id in new[]{earth,ActiveProbe.Primary})
                    if(ProjectProbe(Snapshot[id].Position,out var pt,false))
                        Tag(pt+Vector2.right*12,Catalogue[id].Name,White);
            }
            for(int i=0;i<probes.Length;i++)
            {
                var p=probes[i];
                var path=p.Prediction;
                var centre=Snapshot[path.Centre].Position;
                if(repaint && path.Ready && Chart.Shows(ChartLayers.Orbits))
                {
                    if(Experiment==Trial.Flyby && Chart.Range<30e6)
                    {
                        if(path.Entry>=0 && ProjectProbe(centre+path.Points[path.Entry].Position,out var enter))
                        { Dot(enter,Mint);Tag(enter+Vector2.up*22,"Вход SOI",Mint,true); }
                        if(path.Exit>=0 && ProjectProbe(centre+path.Points[path.Exit].Position,out var leave))
                        { Dot(leave,Amber);Tag(leave+Vector2.up*22,"Выход SOI",Amber); }
                    }
                    if(p.Physics.Boundary.Kind==Hazard.MoonCorridor && p.Physics.Remaining<=path.Duration &&
                       ProjectProbe(centre+path.Points[path.Count-1].Position,out var guard))
                    {Dot(guard,Amber);Tag(guard,"Предел",Amber);}
                    if(path.Contact && ProjectProbe(centre+path.Points[path.Count-1].Position,out var hit,false))
                    {
                        Dot(hit,Coral,6);
                        Tag(hit,"Сфера",Coral);
                    }
                    if(LaunchLab || Experiment==Trial.Ellipse || Experiment==Trial.Rotation ||
                       Experiment==Trial.Custom && path.Segment.Kind==PathKind.Closed && path.Eccentricity>1e-6)
                    {
                        bool slow=customSpeed<circular;
                        int peri=path.Peri,apo=path.Apo;
                        if((!LaunchLab || path.Segment.Kind==PathKind.Closed) && ProjectProbe(centre+path.Points[peri].Position,out var lo))
                        { Dot(lo,Mint,4);Tag(lo,$"ПЦ  {(path.Points[peri].Radius-Catalogue[earth].Radius)/1000:F0} км",Mint,slow); }
                        if(ProjectProbe(centre+path.Points[apo].Position,out var hi))
                        { Dot(hi,Amber,4);Tag(hi,$"АЦ  {(path.Points[apo].Radius-Catalogue[earth].Radius)/1000:F0} км",Amber,!slow); }
                    }
                    if(analytic!=null && ProjectProbe(centre+idealPoint,out var k))
                        {
                            Dot(k,Amber,8);
                            if(MultiCheck && ProjectProbe(p.Position,out var actual) && Vector2.Distance(k,actual)>7)
                            {
                                Dash(k,actual,White);
                                Tag(k+Vector2.down*24,"Кеплер",Amber);
                                Tag(actual+Vector2.up*24,"15 тел",Ice,true);
                            }
                        }
                }
                if(!ProjectProbe(p.Position,out var pin,p.Physics.State.Status==FlightStatus.Flying)) continue;
                if(e.type==EventType.MouseDown && e.button==0 && Vector2.Distance(pin,e.mousePosition)<16 && ChartArea(pin))
                {
                    ChooseProbe(i,e.clickCount>=2);
                    probeSelected=true;
                    e.Use();
                    return;
                }
                if(!repaint) continue;
                if(p.Physics.State.Status==FlightStatus.Flying)
                {
                    if((LaunchLab || probes.Length>1) && i==choice) Tag(pin+Vector2.up*17,p.Physics.State.Id,p.Tint);
                    if(ProjectProbe(p.Position+math.normalizesafe(p.Relative.Velocity)*Chart.Range*.035,out var end,false))
                        Arrow(pin,end,p.Tint);
                    Dot(pin,p.Tint,i==choice?6:4);
                }
            }
        }

        string Telemetry(Track p)
        {
            if(p.Physics.State.Status==FlightStatus.SphereContact) return $"Сфера  ·  +{p.Physics.Elapsed:F2} с";
            return $"{p.Speed:N1} м/с   ·   {p.Height/1000:N1} км";
        }

        void DrawFlightPanel()
        {
            long stamp=Watch.GetTimestamp();
            if(LaunchLab){RocketPanel();return;}
            if(AirLab){AirPanel();return;}
            if(GroundTrial){LandingPanel();return;}
            if(IsMap) ProbePins();
            var active=probes[choice];
            string title=Titles[(int)Experiment];
            string body=Catalogue[reference].Name;
            bool paint=Event.current.type==EventType.Repaint;
            if(!ProbeFilm)
            {
                float y=CloseProbe?20:78;
                Box(new Rect(17,y,282,475),Panel);
                if(Chip(26,y+421,262,"Контакт с рельефом    F10")){RunLanding(LandingTest.Drop);return;}
                Text(30,y+9,230,"ОРБИТАЛЬНАЯ ЛАБОРАТОРИЯ",15,Ice,true);
                if(Chip(262,y+5,28,"×")){EndTrial();return;}
                for(int i=0;i<TrialButtons.Length;i++)
                    if(Chip(26+89*(i%3),y+44+34*(i/3),85,TrialButtons[i],i==(int)Experiment))
                    {RunTrial((Trial)i);return;}
                Text(31,y+150,250,$"Старт   {customSpeed:F2} м/с",16,White,true);
                if(Chip(205,y+146,84,"Вращение",Experiment==Trial.Rotation))
                {RunTrial(Trial.Rotation);return;}
                if(Chip(26,y+182,62,"−100")) {RunTrial(Trial.Custom,Math.Max(0,customSpeed-100));return;}
                if(Chip(92,y+182,62,"−10")) {RunTrial(Trial.Custom,Math.Max(0,customSpeed-10));return;}
                if(Chip(158,y+182,62,"+10")) {RunTrial(Trial.Custom,customSpeed+10);return;}
                if(Chip(224,y+182,62,"+100")) {RunTrial(Trial.Custom,customSpeed+100);return;}
                if(Chip(26,y+222,85,"Карта")) CentreTrial();
                if(Chip(115,y+222,85,"Фокус",FollowingProbe)) ChooseProbe(choice,true);
                if(Chip(204,y+222,85,"Зонд",CloseProbe)) WatchProbe();
                if(Chip(26,y+260,129,"Репер · "+body))
                    DisplayRelativeTo(reference==earth?"selena":reference==0?"elyria":"aurelis");
                if(Chip(160,y+260,129,"Кеплер · 15 тел",MultiCheck))
                {RunTrial(Trial.Check,0,!MultiCheck);return;}
                if(Chip(26,y+299,128,"Сохранить")) SaveFlight();
                if(Chip(160,y+299,129,"Загрузить")) {LoadFlight();return;}
                if(Chip(26,y+342,84,Clock.Paused?"Пуск":"Пауза")) Clock.Toggle();
                if(Chip(115,y+342,82,"Заново")){RunTrial(Experiment,customSpeed,MultiCheck);return;}
                Text(207,y+343,90,$"{Clock.Rate}×",14,Mint,true);
                if(Chip(26,y+384,84,"Флот",Experiment==Trial.Fleet)){RunTrial(Trial.Fleet);return;}
                if(Chip(115,y+384,84,"Пара",Experiment==Trial.Pair)){RunTrial(Trial.Pair);return;}
                if(Chip(204,y+384,84,"Пролёт",Experiment==Trial.Flyby)){RunTrial(Trial.Flyby);return;}
            }
            if(paint)
            {
                if(ProbeFilm)
                {
                    Box(new Rect(24,22,430,72),Panel);
                    Text(41,28,396,"ORBITAL APES     /     "+(MultiCheck?"15 ТЕЛ":body.ToUpperInvariant())+"     /     "+Clock.Rate+"×",14,Ice,true);
                    Text(40,49,400,title,23,White,true);
                }
                var physics=active.Physics;
                float at=ProbeFilm || CloseProbe?22:76;
                var rails=physics.Mode==PhysicsMode.Rails;
                var rel=active.Relative;
                double energy=.5*math.lengthsq(rel.Velocity)-Catalogue[ActiveProbe.Primary].Mu/math.length(rel.Position);
                float right=width-344;
                Box(new Rect(right,at,320,85),Panel);
                Text(right+14,at+5,300,rails?"ON-RAILS   /   КЕПЛЕР":physics.Field.Multiple?"ACTIVE   /   15 ТЕЛ":"ACTIVE   /   RK4",16,rails?Mint:Ice,true);
                string status=physics.Field.Multiple?"a Селены   "+math.length(GravityField.Relative(Catalogue[ActiveProbe.Primary],rel.Position)).ToString("F5")+" м/с²":
                    $"Энергия   {energy/1e6:F5} МДж/кг";
                Text(right+14,at+29,300,status,15,White);
                string precision=physics.Revision>0?$"Переход   Δr {physics.PositionJump:G2} м   Δv {physics.VelocityJump:G2} м/с":
                    active.Prediction.Ready?"Прогноз   /   "+(physics.Field.Multiple?"численный":"коника"):"Подготовка прогноза";
                Text(right+14,at+52,300,precision,14,Dim);
                float x=(width-336*probes.Length)*.5f;
                for(int i=0;i<probes.Length;i++)
                {
                    var p=probes[i];
                    float top=uiHeight-87;
                    Box(new Rect(x,top,326,65),Panel);
                    Fill(new Rect(x+10,top+11,3,42),p.Tint);
                    Text(x+23,top+3,298,$"{p.Caption}    /    {body}    /    +{p.Physics.Elapsed:F0} с",14,p.Tint,true);
                    Text(x+23,top+25,299,Telemetry(p),19,White,true);
                    x+=336;
                }
                string note=flightNote??ReviewNote;
                if(physics.State.Status==FlightStatus.SphereContact) note="Пересечение сферы  ·  остановка";
                else if(physics.Boundary.Pending)
                    note=(flightNote==null?"":flightNote+"   ·   ")+EventTitle(physics.Boundary.Kind)+$" через {Math.Max(0,physics.Remaining):F1} с";
                if(note==null && Experiment==Trial.Flyby)
                {
                    var path=active.Prediction;
                    double age=(double)(Snapshot.Instant.Total-path.Epoch.Total);
                    int gate=age<path.Entry*path.Spacing?path.Entry:path.Exit;
                    note=gate>=0 && age<gate*path.Spacing?$"Пролёт   ·   граница SOI через ≈ {gate*path.Spacing-age:F0} с":"Свободный пролёт   ·   15 тел";
                }
                if(note==null && Experiment==Trial.Rotation)
                {
                    var home=Snapshot[earth];
                    double spin=math.length(home.FixedFrame.Spin)*radius;
                    note=$"Старт  +{spin:F1} м/с вращения   ·   центр {math.length(home.Velocity)/1000:F2} км/с";
                }
                if(note==null && Experiment==Trial.Check)
                    note=$"Кеплер  /  RK4     T = {ProbePeriod:F1} с      Δr = "+(ProbeError>1000?$"{ProbeError/1000:F2} км":$"{ProbeError:G4} м");
                if(note==null && Experiment==Trial.Selena)
                    note=$"15 тел   ·   Элирия {math.length(GravityField.Relative(Catalogue[earth],active.Position-Snapshot[earth].Position)):F5}   /   Селена {math.length(GravityField.Relative(Catalogue[active.Physics.Launch.Primary],active.Relative.Position)):F5} м/с²";
                if(note==null && (Experiment==Trial.Escape || Experiment==Trial.Parabola))
                    note=$"v старт {customSpeed:F2} м/с     v ухода {Math.Sqrt(2)*circular:F2} м/с   ·   два тела";
                if(note!=null)
                {
                    Box(new Rect(width/2-250,uiHeight-130,500,35),Panel);
                    Text(width/2-244,uiHeight-126,488,note,15,Amber,true,TextAnchor.MiddleCenter);
                }
                ProbeHudUs=(Watch.GetTimestamp()-stamp)*1e6/Watch.Frequency;
            }
        }
    }
}
