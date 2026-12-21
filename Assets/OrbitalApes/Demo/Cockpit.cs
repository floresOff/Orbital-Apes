using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        // A button keeps its stable action name even if the pictogram or
        // live text changes. No controls are created for absent hardware.
        Button FlightKey(Transform parent,string name,string glyph,float x,float y,
            Action action,string help,FlightTool tool=null)
        {
            var button=ui.Hit(parent,name,x-24,y-23,48,46,action,null,help);
            ui.Icon(button.transform,glyph,24,23,24,OaTheme.Text);
            if(tool!=null)ToolIndicator(button.transform,tool);
            return button;
        }

        void Cockpit(ProbeFlight s,string vessel)
        {
            bool separated=s.Debris.Count!=0;
            bool bus=Payload!=null;
            bool pilot=s.Vehicle?.Crewed!=false;
            ui.Breadcrumb(page,Snapshot[s.State.Primary].Body.Name+"   /   Полёт","Rocket",
                FlightMenu,"Пауза, сохранение, настройки и новый старт   ·   Esc",505,"Menu");

            var summary=ui.Panel(page,92,81,314,102,"Panels/Panel_Navy");
            ui.Icon(summary,pilot?"Capsule":"Cpu",31,26,19,Warning);
            ui.CaptionAt(summary,vessel,50,26,238,16,Warning,700);
            bool log=Career?.Flights>0 && Career.OwnsFlight(programTicket);
            var phase=ui.CaptionAt(summary,"",21,64,log?239:273,23,OaTheme.Text,700);
            if(log)
            {
                ui.Icon(summary,"BookOpen",284,67,20,Lavender);
                ui.Hit(summary,"Бортжурнал",8,47,298,48,FlightHistory,null,
                    "График подъёма, данные и выплаты. На орбите спутника можно выбрать точку автопаузы.");
            }
            onTelemetry+=()=>phase.text=FlightPhase(s);
            FlightTips(s,summary);
            var tools=ui.Panel(page,16,81,62,12+50*(2+(separated?1:0)+(bus?2:0)+(Payload?.Bus.HasWing==true?1:0)+(Payload?.Lamps.Count>0?1:0)),Strip);
            tools.name="Действия полёта";
            FlightKey(tools,"Приборы","Gauge",31,31,()=>ToggleTool(instruments),
                "Приборы   ·   Орбита, запас по ступеням и воздух",instruments);
            FlightKey(tools,"Камера","Camera",31,81,()=>ToggleTool(cameraTool),
                "Камера   ·   Ракурс, масштаб и центрирование   ·   C",cameraTool);
            if(separated)
                FlightKey(tools,"Unplug",OaSymbols.Separation,31,tools.rect.height-31,
                    ()=>NextSection(1),"Проследить за отделёнными частями");

            PilotTile(s,pilot);
            FlightServices(s,tools);
            var optics=ui.Panel(page,496,H-76,206,62,Strip);
            optics.name="Обзор";
            FlightKey(optics,"Отдалить аппарат","Minus",28,31,()=>ZoomFlight(-1.5),"Отдалить камеру");
            FlightKey(optics,"Центр аппарата","LocateFixed",78,31,()=>{FrameFlight();cameraTool.Dirty=true;},"Вернуть ракету в центр");
            FlightKey(optics,"Приблизить аппарат","Plus",128,31,()=>ZoomFlight(1.5),"Приблизить камеру");
            FlightKey(optics,"Ракурс","Rotate3D",178,31,()=>{
                CycleShot();cameraLearned=true;cameraTool.Dirty=true;
                FlightMessage("Камера   ·   "+ShotName(shot));
            },"Следующий ракурс   ·   C");

            var nav=ui.Panel(page,W-601,H-76,210,62,Strip);
            nav.name="Связь с центром";
            ui.Icon(nav,"Map",32,31,23,OaTheme.Focus);
            ui.CaptionAt(nav,"Карта",51,31,59,16,OaTheme.Text,700);
            ui.Hit(nav,"Map",5,6,104,50,CentreTrial,null,"Орбита аппарата   ·   M");
            ui.Image(nav,null,111,14,1,34,Line);
            FlightKey(nav,"Записать полёт","Save",136,31,SaveFromFlight,"Сохранить полёт");
            FlightKey(nav,"К центру",Center!=null?"LaunchPad":"Settings",183,31,
                Center!=null?ReturnToPort:SettingsMenu,Center!=null?"Космодром «Венец»":"Настройки");
        }

        // Standard g matches the recovery instruments. At rest the clamps
        // supply the acceleration needed to stay on the rotating ground.
        double IndicatedG(ProbeFlight s)
        {
            if(s.Wrecked || s.Recovery.ImpactImpulse>0)return double.NaN;
            if(s.Recovery.Detached)return s.Recovery.G;
            if(s.Motor.Released)
                return math.length(FlightSignals.Read(s,double3x3.identity).Acceleration)/RocketEngine.Standard;
            var world=Snapshot[s.State.Primary];
            var r=s.Working.Position;
            var spin=world.Rotation.Spin;
            var support=math.cross(spin,math.cross(spin,r))+math.normalizesafe(r)*(world.Body.Mu/math.lengthsq(r));
            return math.length(support)/RocketEngine.Standard;
        }

        void PilotTile(ProbeFlight s,bool crew)
        {
            var tile=ui.Panel(page,W-454,16,188,135,Sheet);
            tile.name="Управление аппаратом";
            if(crew)CockpitPortrait(tile);
            else ui.Icon(tile,"Cpu",118,60,67,Lavender);
            ui.CaptionAt(tile,crew?CallSign.ToUpperInvariant():"АВТОМАТ",61,121,114,15,OaTheme.Text,700,Middle);
            ui.CaptionAt(tile,"G",10,21,41,15,Secondary,700,Middle);
            var load=ui.CaptionAt(tile,"",5,118,51,16,Success,700,Middle);
            var level=ui.Segments(tile,21,101,64,18,"Green",true);
            ui.Hit(tile,"Перегрузка",5,4,crew?51:178,127,()=>ToggleTool(instruments),liveHelp:()=>
                "Оценка перегрузки от 0 до 10 g   ·   1 g = 9,80665 м/с²"+
                (s.Recovery.Detached?$"   ·   Пик на спуске {s.Recovery.PeakG:F1} g":"")+". Открыть приборы.");
            onTelemetry+=()=>{
                double current=IndicatedG(s);
                bool valid=double.IsFinite(current);
                level(valid?current/10:0);
                load.color=!valid?Secondary:current>=7?Danger:current>=4?Warning:Success;
                load.text=valid?current.ToString("F1"):"—";
            };
        }
    }
}
