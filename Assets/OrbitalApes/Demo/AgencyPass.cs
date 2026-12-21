using System;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        FlightPass plottedOrbit;
        int waypoint;
        SimulationInstant? passStop;
        int passRate;

        bool CanChart(int index)
        {
            if(Career==null || index<0 || index>=Career.Flights)return false;
            if(index!=Career.CommandIndex)return Career.Berthed(Career.Flight(index).launch)!=null;
            return LaunchLab && !Outside && !recoveryMission && !waitingForContact &&
                Career.OwnsFlight(programTicket) && ContactFlight.State.Instant.Equals(Snapshot.Instant) &&
                OrbitBerth.Safe(ContactFlight);
        }

        bool LoadChart(OrbitBerth saved)
        {
            if(plottedOrbit!=null && plottedOrbit.Start.Equals(Snapshot.Instant))return true;
            try
            {
                var arc=saved==null?ContactFlight.CurrentOrbit:saved.Orbit(Catalogue);
                plottedOrbit=new FlightPass(Catalogue,earth,arc,Snapshot.Instant,Venets.Up);
                waypoint=FlightPass.Steps/2;
                return true;
            }
            catch(Exception e) when(e is ArgumentException or OverflowException)
            {
                programMessage="На эту дату нет безопасного прогноза.";
                plottedOrbit=null;flightMetric=2;
                return false;
            }
        }

        void DrawTrack(RectTransform card)
        {
            var forecast=plottedOrbit;
            const int width=478;
            if(!researchRelief)researchRelief=ScienceMap.Relief(elyria.Atlas);
            var map=OaControls.Node(card,"След над Элирией",22,91,width,width/2);
            var relief=map.gameObject.AddComponent<RawImage>();
            relief.raycastTarget=false;relief.texture=researchRelief;
            var trace=OaControls.Node(map,"Путь за виток",0,0,width,width/2).gameObject.AddComponent<PassPlot>();
            trace.Track=forecast;trace.Head=waypoint;
            void Move(int i)
            {
                if(forecast!=plottedOrbit)return;
                waypoint=i;
                uiDirty=true;
            }
            trace.Select=Move;
            var mark=forecast[waypoint];
            ui.Icon(card,"MapPin",533,107,21,Warning);
            ui.CaptionAt(card,waypoint==0?"Сейчас":"Через   "+AirTime(forecast.Offset(waypoint)),555,106,210,21,Warning,700);
            string coordinates=$"{Math.Abs(mark.Latitude):N1}° {(mark.Latitude<0?"ю":"с")}    {Math.Abs(mark.Longitude):N1}° {(mark.Longitude<0?"з":"в")}";
            ui.CaptionAt(card,coordinates,522,148,247,18,OaTheme.Text,600);
            ui.CaptionAt(card,$"{AirHeight(mark.Altitude)}   /   {mark.Flux:N0} Вт/м²",522,181,255,16,Secondary);
            ui.CaptionAt(card,mark.Sight?"Венец в поле зрения":"Венец за горизонтом",522,212,252,16,mark.Sight?Success:Secondary,600);
            ui.Button(card,"Венец",521,238,120,43,forecast.Closest<0?null:()=>Move(forecast.Closest),false,"Radio",
                false,forecast.Closest<0?"На этом витке Венец за горизонтом":"Ближайшая к Венцу видимая точка на графике");
            ui.Button(card,forecast[0].Sunlit?"Тень":"Свет",650,238,122,43,forecast.LightChange<0?null:()=>Move(forecast.LightChange),
                false,forecast[0].Sunlit?OaSymbols.Eclipse:"Sun",false,"Первая смена освещения на этом витке");
            ui.Button(card,"Полный виток",521,288,251,43,()=>Move(FlightPass.Steps),false,"Orbit",false,
                "Период   "+AirTime(forecast.Arc.Period)+"   ·   Элирия продолжает вращаться");
        }

        void StartPass()
        {
            if(selectedReport!=Career.CommandIndex || !CanChart(selectedReport) || plottedOrbit==null ||
               !plottedOrbit.Start.Equals(Snapshot.Instant) || waypoint==0)return;
            var forecast=plottedOrbit;
            var stop=forecast[waypoint].Date;
            savedRate=0;
            PlayWorld();
            if(AtCenter)PortLaunch();
            BeginWatch(stop);
        }

        void OpenOrbitalSurvey()
        {
            if(selectedReport!=Career.CommandIndex || !CanChart(selectedReport) || Payload==null || Payload.Broken)return;
            savedRate=0;
            PlayWorld();
            if(AtCenter)PortLaunch();
            OpenScience(false);
            if(!scienceOpen)return;
            OpenPlanetSurvey();
            globeDirect=true;
            globeFollow=true;
        }

        // This shortcut only advances the accepted flight. Recorder, radio and
        // instrument controls remain the same as for an untimed survey.
        void SurveyPassControls(RectTransform root)
        {
            if(Career==null || !CanChart(Career.CommandIndex))return;
            var radio=ui.Button(root,"Связь с Венцом",1570,827,300,53,()=>
            {
                if(passStop.HasValue)StopAt(Snapshot.Instant);
                OpenContact();
            },false,"RadioTower",false,"Прогноз следующего сеанса и очередь на отправку. Остановить ускоренный виток.");
            var summary=radio.GetComponentInChildren<Text>();
            int last=-1;
            var skip=ui.Button(root,"Один виток",1570,894,300,53,()=>
            {
                if(passStop.HasValue)
                {
                    StopAt(Snapshot.Instant);
                    return;
                }
                if(!CanChart(Career.CommandIndex))return;
                var arc=ContactFlight.CurrentOrbit;
                if(arc.Epoch.Total+(decimal)arc.Period>=long.MaxValue)return;
                BeginWatch(SimulationInstant.FromSeconds(arc.Epoch.Total+(decimal)arc.Period));
            },false,"Orbit",false,"Ускорить время на один оборот и поставить на паузу. Включай съёмку и автосвязь отдельно.");
            var label=skip.GetComponentInChildren<Text>();
            onTelemetry+=()=>
            {
                var lab=Payload;
                if(lab!=null && last!=lab.Revision)
                {
                    last=lab.Revision;
                    int count=0;
                    for(int i=0;i<lab.Records.Count;i++)if(lab.Records[i].pending)count++;
                    summary.text=count==0?"Связь с Венцом":$"К отправке   {count:N0}";
                }
                label.text=passStop is { } stop?"Остановить   "+AirTime((double)(stop.Total-Snapshot.Instant.Total)):
                    "Один виток";
            };
        }

        void StopAt(SimulationInstant instant)
        {
            passStop=null;
            Clock.SetRate(1);Clock.SetRate(0);
            Clock.Seek(instant);
        }

        void BeginWatch(SimulationInstant target)
        {
            double remaining=(double)(target.Total-Snapshot.Instant.Total);
            if(remaining<=0)return;
            Clock.Seek(Snapshot.Instant);
            passStop=target;
            passRate=remaining<420 || scienceOpen && labPage==LabPage.Globe?100:1000;
            Clock.SetRate(passRate);
            FlightMessage("До отметки   "+AirTime(remaining)+"   ·   Пауза отменит ожидание");
        }

        // Ordinary flight time still handles every rail, atmosphere and thermal
        // restriction. The marker may only shorten the requested interval.
        SimulationInstant LimitToPass(SimulationInstant requested)
        {
            if(!passStop.HasValue)return requested;
            if(overlay && Clock.Paused)return requested;
            if(Clock.Rate!=passRate || waitingForContact || !ContactFlight.CanDrift || Outside)
            {
                if(Clock.Paused && !waitingForContact)StopAt(requested);
                else passStop=null;
                return requested;
            }
            var stop=passStop.Value;
            if(requested.Total<stop.Total)return requested;
            StopAt(stop);
            FlightMessage("В точке наблюдения   ·   Пауза");
            return stop;
        }
    }
}
