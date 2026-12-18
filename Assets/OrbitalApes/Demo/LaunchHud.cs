using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static readonly string[] Missions={"РУЧНОЙ","ПОДЪЁМ","БЕЗ ТЯГИ","РАЗГОН","ОРБИТА","ПРЕРВАНО"};

        void Navball(ProbeFlight s,Vector2 c,double pitch,double bank)
        {
            if(Event.current.type!=EventType.Repaint) return;
            var old=GUI.matrix;
            GUI.matrix=old*Matrix4x4.TRS(c,Quaternion.Euler(0,0,(float)-bank),Vector3.one);
            const float size=66;
            var sky=new Color(.074f,.32f,.49f);
            var ground=new Color(.46f,.23f,.128f);
            for(int i=-32;i<33;i++)
            {
                float x=i*2;
                float r=Mathf.Sqrt(size*size-x*x);
                float y=r*(float)math.sin(math.radians(pitch));
                Fill(new Rect(x-1,-r,2.1f,r+y),sky);
                Fill(new Rect(x-1,y,2.1f,r-y),ground);
                Fill(new Rect(x-1,y,2.1f,1.5f),White);
            }
            GUI.matrix=old;
            var inv=math.transpose(s.State.Attitude);
            void Marker(double3 v,string title,Color colour)
            {
                if(math.lengthsq(v)<1e-5) return;
                var dir=math.mul(inv,math.normalize(v));
                var xy=new Vector2((float)dir.x,-(float)dir.y);
                if(dir.z<0) xy=xy.sqrMagnitude<.0001f?Vector2.down:xy.normalized;
                var p=c+xy*57;
                Dot(p,colour,5);
                Text(p.x+5,p.y-13,26,title,13,colour,true);
            }
            Marker(s.Working.Velocity,"+",Mint);
            Marker(-s.Working.Velocity,"−",Coral);
            Marker(math.mul(Snapshot[earth].Rotation.Axes,s.Local.Velocity),"S",Amber);
            Dash(c-Vector2.right*22,c-Vector2.right*6,White,3);
            Dash(c+Vector2.right*6,c+Vector2.right*22,White,3);
            Dash(c-Vector2.up*6,c+Vector2.up*6,White,2);
        }

        // Only film drivers supply an override. The editor can otherwise
        // deserialize a public string as "" and leave a hole in the clock.
        [System.NonSerialized] public string ReplayRate;
        string FlightRateText=>!string.IsNullOrWhiteSpace(ReplayRate)?ReplayRate:
            Clock.Paused?"Пауза":$"{Clock.Rate}×";

        void RocketPanel()
        {
            var s=ContactFlight;
            var m=s.Motor;
            var f=s.Loads;
            var orbit=s.CurrentOrbit;
            var up=math.normalize(s.Working.Position);
            var v=s.Working.Velocity;
            var climb=math.dot(up,v);
            var h=math.length(v-up*climb);
            var zenith=math.mul(math.transpose(s.State.Attitude),up);
            double pitch=math.degrees(math.asin(math.clamp(zenith.z,-1,1)));
            double bank=math.abs(zenith.z)>.99999999?0:math.degrees(math.atan2(zenith.x,zenith.y));
            float bottom=Screen.height/UiScale;
            float y=IsMap?82:22;
            double radius=Snapshot[earth].Body.Radius;
            if(IsMap && probes[0].Prediction!=null && probes[0].Prediction.Ready) ProbePins();
            Box(new Rect(20,y,284,255),Panel);
            Fill(new Rect(20,y,4,62),Mint);
            Text(37,y+8,253,s.Launch.Id+"    /    "+Missions[(int)m.Phase],17,Mint,true);
            Text(37,y+34,250,$"T + {s.Elapsed:F1} с     {s.Mode}    {FlightRateText}",15,White);
            void Row(float left,float top,string key,string value)
            {
                Text(left,top,140,key,14,Dim);
                Text(left+114,top,136,value,15,White,true,TextAnchor.MiddleRight);
            }
            Row(37,y+67,"Высота",$"{f.Air.Altitude/1000:F2} км");
            Row(37,y+92,"Орбитальная",$"{math.length(v):F1} м/с");
            Row(37,y+117,"По вертикали",$"{climb:F1} м/с");
            Row(37,y+142,"По горизонту",$"{h:F1} м/с");
            Row(37,y+167,"Напор",$"{f.Dynamic*.001:F2} кПа");
            Row(37,y+192,"Мах",f.Air.Vacuum?"—":f.Mach.ToString("F2"));
            Row(37,y+217,"Обшивка",$"{s.AirState.Heat.Surface:F0} К");
            float x=width-305;
            Box(new Rect(x,y,284,259),Panel);
            Text(x+17,y+8,250,$"ТЯГА   {m.Spool*100:F0}%   /   {s.Thrust*.001:F1} кН",15,Amber,true);
            Fill(new Rect(x+17,y+42,250,5),Edge);
            Fill(new Rect(x+17,y+42,250*(float)m.Spool,5),Amber);
            Row(x+17,y+55,"Топливо",$"{m.Fuel:N1} кг");
            Row(x+17,y+80,"Масса / сухая",$"{m.Mass.Mass*.001:F2} / 3 т");
            Row(x+17,y+105,"Расход",$"{m.Spool*s.Engine.Flow:F1} кг/с");
            Row(x+17,y+130,"TWR",$"{s.Thrust/s.Weight:F2}");
            Row(x+17,y+155,"Δv при P",$"{s.AvailableDeltaV(f.Air.Pressure):F0} м/с");
            Row(x+17,y+180,"До выработки",m.Spool<.001?"—":$"{m.Fuel/(m.Spool*s.Engine.Flow):F1} с");
            Row(x+17,y+205,"SAS",m.Phase==LaunchPhase.Hand?s.Orders.Assist.ToString():"AUTO");
            Row(x+17,y+230,"Режим",s.Orders.Clamp?"Стенд":s.CanDrift?"Можно Rails":m.Released?"Полёт":"На опоре");
            float floor=bottom-(ProbeFilm?26:97);
            Box(new Rect(20,floor-141,284,141),Panel);
            string Km(double r)=>double.IsFinite(r)?$"{(r-radius)*.001:F2} км":"—";
            Row(37,floor-134,"Апоцентр",Km(orbit.Apoapsis));
            Row(37,floor-109,"Перицентр",Km(orbit.Periapsis));
            Row(37,floor-84,"До АЦ",orbit.Alpha>0?$"{ProbeFlight.TimeToApo(orbit):F1} с":"—");
            Row(37,floor-59,"До ПЦ",orbit.Alpha>0?$"{(ProbeFlight.TimeToApo(orbit)+.5*orbit.Period)%orbit.Period:F1} с":"—");
            Text(37,floor-32,256,"Коника без будущей тяги и газа",13,Amber);
            Box(new Rect(x,floor-198,284,198),Panel);
            Navball(s,new Vector2(x+141,floor-119),pitch,bank);
            Text(x+8,floor-51,268,$"Тангаж {pitch:F1}°    Крен {bank:F1}°",14,White,true,TextAnchor.MiddleCenter);
            Text(x+8,floor-29,268,"+ курс   − против   S поверхность",13,Dim,false,TextAnchor.MiddleCenter);
            if(!string.IsNullOrEmpty(LaunchCaption))
            {
                Box(new Rect(width/2-234,floor-45,468,45),Panel);
                Text(width/2-225,floor-37,450,LaunchCaption,17,Mint,true,TextAnchor.MiddleCenter);
            }
            if(ProbeFilm) return;
            float b=bottom-85;
            if(Button(20,b,139,"Автостарт  ↵")){AutoLaunch();return;}
            if(Button(166,b,120,"Двигатель",m.Spool>0))
            {
                var o=s.Orders;o.Ignition=m.Spool<=0;s.Command(Snapshot,o);
                Clock.SetRate(1);return;
            }
            if(Button(292,b,128,IsMap?"Ракета  M":"Карта  M")){if(IsMap) WatchProbe();else CentreTrial();return;}
            if(Button(426,b,114,Clock.Paused?"Пуск":"Пауза")) Clock.Toggle();
            if(Button(546,b,127,"Записать")) SaveFlight();
            if(Button(679,b,130,"Загрузить")){LoadFlight();return;}
            if(Button(815,b,126,"Новый старт")){RunLaunch();return;}
            if(Button(947,b,110,"Выйти")){EndTrial();return;}
            Text(22,b+37,1110,flightNote??$"Z / X    Пуск и отсечка      ↑ ↓    РУД {s.Orders.Throttle*100:F0}%      Tab    SAS      WS / AD / QE    Оси      , .    Время      F    Следить      H    Панели",15,White);
        }
    }
}
