using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        const int History=2048;
        readonly float[,,] airPlot=new float[3,5,History];
        readonly double[] plotTimes=new double[History];
        static readonly string[] Measures={"Скорость  ·  м/с","Высота  ·  км","Напор  ·  кПа","Нагрев  ·  кВт/м²","Обшивка  ·  К"};
        // Resolve shared palette after static initialization of all partial files.
        static Color PlotColour(int j)=>j switch {0=>Ice,1=>White,2=>Amber,3=>Coral,_=>Mint};
        int chartSize;

        void SampleCharts()
        {
            if(chartSize>0 && ProbeElapsed-plotTimes[(chartSize-1)%History]<.089) return;
            int k=chartSize++%History;
            plotTimes[k]=ProbeElapsed;
            for(int i=0;i<Math.Min(3,probes.Length);i++)
            {
                var sim=probes[i].Physics;
                var f=sim.Loads;
                airPlot[i,0,k]=(float)math.length(sim.Local.Velocity);
                airPlot[i,1,k]=(float)(f.Air.Altitude/1000);
                airPlot[i,2,k]=(float)(f.Dynamic/1000);
                airPlot[i,3,k]=(float)(f.Flux/1000);
                airPlot[i,4,k]=(float)sim.AirState.Heat.Surface;
            }
        }

        void Charts(float x,float y)
        {
            Fill(new Rect(x,y,270,489),Panel);
            int start=Math.Max(chartSize-History,0);
            Text(x+16,y+10,240,$"ИСТОРИЯ   /   {plotTimes[start%History]:F0} — {ProbeElapsed:F1} с",14,Mint,true);
            if(chartSize<2 || Event.current.type!=EventType.Repaint) return;
            double a=plotTimes[start%History],span=ProbeElapsed-a;
            for(int j=0;j<5;j++)
            {
                y+=j==0?44:87;
                float high=.001f;
                for(int n=start;n<chartSize;n++) high=Mathf.Max(high,airPlot[choice,j,n%History]);
                Text(x+16,y,180,Measures[j],14,Dim);
                Text(x+172,y,84,airPlot[choice,j,(chartSize-1)%History].ToString("F1"),15,PlotColour(j),true,TextAnchor.MiddleRight);
                Fill(new Rect(x+16,y+74,238,1),Edge);
                Vector2 last=default;
                var ink=PlotColour(j);
                int stride=Math.Max(1,(chartSize-start)/116);
                for(int n=start;;n=Math.Min(chartSize-1,n+stride))
                {
                    int k=n%History;
                    var pt=new Vector2(x+16+(float)((plotTimes[k]-a)/span)*238,y+73-43*airPlot[choice,j,k]/high);
                    if(n!=start)
                    {
                        Fill(new Rect(last.x,last.y,Mathf.Max(1,pt.x-last.x),Mathf.Max(1,y+74-last.y)),new Color(ink.r,ink.g,ink.b,.24f));
                        Dash(last,pt,ink,2.4f);
                    }
                    if(n==chartSize-1) break;
                    last=pt;
                }
            }
        }

        void AirPanel()
        {
            var sim=AirProbe(choice);
            var f=sim.Loads;
            var air=f.Air;
            float y=CloseProbe?24:92;
            float bottom=Screen.height/UiScale;
            int id=(int)AirCase;
            Fill(new Rect(22,y,307,393),Panel);
            Fill(new Rect(22,y,4,80),Mint);
            Text(40,y+11,280,$"ЭЛИРИЯ    /    ОПЫТ  {(char)('A'+id)}     +{ProbeElapsed:F1} с",14,Mint,true);
            Text(40,y+38,285,AirTitles[id],21,White,true);
            Text(40,y+76,275,probes[choice].Caption+"    /    "+(air.Vacuum?"вакуум":$"M {f.Mach:F2}"),16,Amber,true);
            float row=y+111;
            void Value(string label,string value)
            {
                Text(40,row,142,label,14,Dim);
                Text(165,row,146,value,15,White,false,TextAnchor.MiddleRight);
                row+=25;
            }
            Value("Высота",$"{air.Altitude:N0} м");
            Value("Воздушная",air.Vacuum?"—":$"{f.Speed:F1} м/с");
            Value("Вертикальная",$"{math.dot(math.normalize(sim.Local.Position),sim.Local.Velocity):F1} м/с");
            Value("Давление",$"{air.Pressure:N1} Па");
            Value("Плотность",$"{air.Density:G4} кг/м³");
            Value("Температура",air.Vacuum?"—":$"{air.Temperature:F1} К");
            Value("Напор",$"{f.Dynamic*.001:F2} кПа");
            Value("Сопротивление",$"{math.length(f.Drag):N0} Н");
            Value("Подъёмная",$"{math.length(f.Lift):N0} Н");
            Value("Аэроперегрузка",$"{math.length(f.Force)/sim.State.Kilograms/9.4:F2} gЭ");
            Value("Нагрев",$"{f.Flux*.001:F1} кВт/м²");
            if(ProfilePage)
            {
                float x=width-397;
                var body=Snapshot[earth].Body;
                Fill(new Rect(x,y,375,341),Panel);
                Text(x+15,y+10,348,"ВЫСОТА     К           Па             кг/м³         м/с",14,Mint,true);
                int n=0;
                foreach(int h in new[]{0,1,3,5,10,15,20,30,45,60,75,90})
                {
                    var r=PhysicalAir.Relative(body,new double3(body.Radius+h*1000,0,0),Snapshot.Instant,false);
                    float v=y+40+n++*24;
                    Text(x+15,v,70,h+" км",14,White);
                    Text(x+93,v,55,r.Temperature.ToString("F0"),14,Dim);
                    Text(x+145,v,85,r.Pressure.ToString("G4"),14,White);
                    Text(x+234,v,93,r.Density.ToString("G4"),14,Dim);
                    Text(x+326,v,45,r.Sound.ToString("F0"),14,White);
                }
            }
            else Charts(width-292,y);
            float b=bottom-(ProbeFilm?26:102)-40-31*probes.Length;
            Fill(new Rect(22,b,833,40+31*probes.Length),Panel);
            Text(39,b+5,803,AirComparison(),15,Mint,true);
            for(int i=0;i<probes.Length;i++)
            {
                var p=probes[i];
                var s=p.Physics;
                var g=s.Loads;
                var heat=s.AirState.Heat;
                var layer=HeatLayer.For(s.Aircraft.Material);
                double v=math.dot(s.Local.Velocity,math.normalize(s.Local.Position));
                string line=$"{g.Speed:F1} м/с    ·    {g.Air.Altitude:F0} м    ·    {heat.Surface:F0} К";
                switch(AirCase)
                {
                    case AirTrial.Fall:
                        double acc=math.dot(math.normalize(s.Working.Position),GravityField.Relative(Snapshot[earth].Body,s.Working.Position)+g.Force/s.State.Kilograms);
                        line=$"Vв {v:F1} м/с     a {acc:F2} м/с²     q {g.Dynamic:F0} Па     h {g.Air.Altitude:F1} м";
                        break;
                    case AirTrial.Shapes:
                        line=$"{g.Speed:F1} м/с      Cd {g.Cd:F3}      D {math.length(g.Drag):F0} Н      M {g.Mach:F2}      h {g.Air.Altitude:F0} м";break;
                    case AirTrial.Glider:
                        line=$"Угол атаки {math.degrees(g.Angle):F1}°      Cl {g.Cl:F2}      L {math.length(g.Lift):F0} Н      Vв {v:F1} м/с";break;
                    case AirTrial.Wind:
                        var w=math.mul(math.transpose(Snapshot[earth].Rotation.Axes),g.Air.Wind);
                        double course=(360+math.degrees(math.atan2(math.dot(w,forward),w.y)))%360;
                        line=$"Поток {math.length(w):F1} м/с    курс {course:F0}°    Vвозд {g.Speed:F1} м/с    h {g.Air.Altitude:F1} м";break;
                    case AirTrial.Shields:
                        double rad=heat.Radiation(layer,s.Aircraft.Area,math.max(3,g.Air.Temperature));
                        var rates=heat.Rates(layer,s.Aircraft.Area,g.Air.Temperature,g.Flux,s.State.Kilograms);
                        line=$"{heat.Surface:F0} К     {rates.Surface:F1} К/с     C {layer.Capacity*.001:F1} кДж/К     излучение {rad*.001:F1} кВт";break;
                    case AirTrial.Rotation:
                        line=$"Vотн земли {math.length(s.Local.Velocity):F1} м/с    Vвозд {g.Speed:F1} м/с    D {math.length(g.Drag):F1} Н";break;
                }
                float top=b+33+31*i;
                if(Button(33,top,152,p.Caption,i==choice,27)){choice=i;return;}
                Text(202,top,646,line,15,p.Tint);
            }
            if(ProbeFilm) return;
            for(int i=0;i<7;i++)
                if(Button(22+i*49,bottom-87,45,((char)('A'+i)).ToString(),id==i)){RunAir((AirTrial)i);return;}
            if(Button(369,bottom-87,117,Clock.Paused?"Пуск":"Пауза")) Clock.Toggle();
            if(Button(492,bottom-87,122,"Профиль",ProfilePage)) ProfilePage=!ProfilePage;
            if(Button(620,bottom-87,118,"Сохранить")) SaveFlight();
            if(Button(744,bottom-87,118,"Загрузить")){LoadFlight();return;}
            if(Button(868,bottom-87,97,"Выход")){EndTrial();return;}
            Text(24,bottom-49,1120,flightNote??$"F11   Следующий опыт      Tab   Аппарат      H   Панели      {Clock.Rate}×     /     предел {sim.AirLimit}×",15,White);
        }

        string AirComparison()
        {
            var s=AirProbe(choice);
            if(AirCase==AirTrial.Wind)
            {
                var delta=AirProbe(1).Local.Position-AirProbe(0).Local.Position-forward*4;
                return $"Снос от контрольной траектории   /   {math.length(delta-LandingSite*math.dot(delta,LandingSite)):F1} м";
            }
            if(AirCase==AirTrial.Rotation)
            {
                var a=AirProbe(0);
                var b=PhysicalAir.Relative(Snapshot[earth].Body,-a.Working.Position,Snapshot.Instant,false);
                return $"Та же барицентрическая скорость над антиподом   /   Vвозд {math.length(a.Working.Velocity-b.Velocity):F1} м/с";
            }
            if(AirCase==AirTrial.Glider) return math.abs(s.Loads.Angle)>.32?"Срыв потока":"Планирование";
            if(AirCase==AirTrial.Entry || AirCase==AirTrial.Shields)
                return $"Внутри {s.AirState.Heat.Core:F1} К    /    обшивка {s.AirState.Heat.Surface:F0} К    /    предел материала {HeatLayer.For(s.Aircraft.Material).Limit:F0} К";
            return $"Масса каждого тела {s.State.Kilograms:F0} кг    /    площадь {s.Aircraft.Area:F2} м²";
        }
    }
}
