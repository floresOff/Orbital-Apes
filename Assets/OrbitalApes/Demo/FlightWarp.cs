using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using Watch=System.Diagnostics.Stopwatch;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        SimulationInstant FlightTime(SimulationInstant requested)
        {
            if(!LabOpen) return requested;
            var before=Snapshot.Instant;
            int rate=Clock.Rate;
            decimal dt=requested.Total-before.Total;
            if(GroundTrial)
            {
                var sim=probes[0].Physics;
                if(LaunchLab)
                {
                    if(Outside && (dt<0 || dt>.32m || rate<0 || rate>1))
                    {
                        Clock.SetRate(rate<0 || dt<0?0:1);
                        Clock.Seek(before);
                        return before;
                    }
                    if(recoveryMission && rate>0 && dt>=0)
                    {
                        // Only schedule commands and clock boundaries. Nothing here sets a vehicle state.
                        decimal stop=sim.Elapsed<330?330:2010;
                        if(sim.Elapsed>=2010)
                        {
                            recoveryMission=false;
                            if(!sim.BeginReturn(Snapshot,returnPeri)) flightNote="Отмена • нет орбиты";
                            Clock.SetRate(1);Clock.Seek(before);
                            return before;
                        }
                        if(sim.Elapsed>=330 && !sim.CanDrift)
                        {
                            recoveryMission=false;Clock.SetRate(0);Clock.Seek(before);
                            flightNote="Проверь орбиту";
                            return before;
                        }
                        int nextRate=sim.Elapsed>=330?100:Math.Min(10,sim.LaunchLimit);
                        if(rate!=nextRate || requested.Total>stop)
                        {
                            Clock.SetRate(nextRate);
                            Clock.Seek(requested.Total>stop?SimulationInstant.FromSeconds(stop):before);
                            return requested.Total>stop?SimulationInstant.FromSeconds(stop):before;
                        }
                    }
                    bool coast=sim.CanDrift && (sim.Recovery.Detached || rate>=100 || (rate==0 && sim.Mode==PhysicsMode.Rails));
                    if(dt>=0) sim.Switch(coast?PhysicsMode.Rails:PhysicsMode.Active,Snapshot);
                    int max=sim.LaunchLimit;
                    if(rate<0 || dt<0 || rate>max || (sim.Mode==PhysicsMode.Active && dt>Math.Min(4m,max*.32m)))
                    {
                        Clock.SetRate(rate>max && rate<=max*10?max:0);
                        Clock.Seek(before);
                        flightNote="Предел "+max+"×   /   "+sim.Mode;
                        return before;
                    }
                    if(rate>0) flightNote=null;
                    return LimitToPass(ClampToContact(requested));
                }
                int limit=sim.ContactLimit;
                if(AirLab)
                {
                    limit=50;
                    foreach(var p in probes) limit=Math.Min(limit,p.Physics.AirLimit);
                }
                if(dt<0 || rate<0 || dt>5m || rate>limit || (AirLab && dt>Math.Min(1m,limit*.12m)))
                {
                    int safe=limit;
                    Clock.SetRate(dt<0 || rate<0 || dt>5m || rate>Math.Max(50,safe*10)?0:safe);
                    Clock.Seek(before);
                    flightNote=(AirLab?"Лимит воздуха  /  ":"Ограничение контакта  /  ")+safe+"×";
                    return before;
                }
                if(rate>0) flightNote=null;
                return requested;
            }
            string reason=null;
            int ceiling=1000000;
            double remaining=double.PositiveInfinity;
            Hazard next=Hazard.None;
            long stamp=Watch.GetTimestamp();
            foreach(var p in probes)
            {
                var sim=p.Physics;
                if(sim.State.Status!=FlightStatus.Flying)
                {
                    if(dt<0) reason="Контакт уже произошёл";
                    continue;
                }
                if((rate<0 || dt<0) && (sim.Mode!=PhysicsMode.Rails || requested.Total<sim.SegmentStart.Total))
                    reason="Назад можно только внутри текущей дуги On-Rails";
                if(sim.Field.Multiple)
                {
                    ceiling=Math.Min(ceiling,1000);
                    var path=p.Prediction;
                    if(!path.Ready && rate>100) ceiling=100;
                    if(path.Status==ForecastStatus.Failed) reason="Прогноз недостоверен";
                    if(path.Ready)
                    {
                        double age=(double)(before.Total-path.Epoch.Total);
                        double t=path.Duration-age;
                        var hazard=path.Contact?Hazard.Surface:Hazard.ForecastEnd;
                        if(path.Entry>=0 && age<path.Entry*path.Spacing)
                        {
                            t=path.Entry*path.Spacing-age;
                            hazard=Hazard.Encounter;
                        }
                        if(t<remaining){remaining=t;next=hazard;}
                    }
                }
                else if(sim.Remaining<remaining)
                {
                    remaining=sim.Remaining;
                    next=sim.Boundary.Kind;
                }
            }
            if(next!=Hazard.None && dt>=0)
            {
                if(next==Hazard.Encounter || next==Hazard.ForecastEnd)
                    ceiling=Math.Min(ceiling,remaining<120?100:1000);
                else ceiling=Math.Min(ceiling,WarpSafety.Ceiling(remaining));
                if(next==Hazard.MoonCorridor || next==Hazard.ModelBoundary)
                {
                    if(remaining<=.001) reason="Граница центральной модели · перезапусти опыт";
                    else if((double)dt>=remaining && rate<=ceiling)
                    {
                        requested=SimulationInstant.FromSeconds(before.Total+(decimal)remaining-.0001m);
                        Clock.Seek(requested);
                        Clock.SetRate(0);
                        rate=0;
                        dt=requested.Total-before.Total;
                    }
                }
            }
            HazardUs=(Watch.GetTimestamp()-stamp)*1e6/Watch.Frequency;
            if(reason!=null || rate>ceiling || ceiling==0)
            {
                // Refuse an unsafe jump before applying any part of it.
                bool reject=reason!=null || ceiling==0 || rate>10*ceiling;
                Clock.SetRate(reason==null && ceiling>0?ceiling:1);
                if(reject) Clock.SetRate(0);
                Clock.Seek(before);
                flightNote=reason??(ceiling==0?"Предел модели":$"Лимит {ceiling}× · "+EventTitle(next));
                return before;
            }
            if(rate!=0) flightNote=null;
            stamp=Watch.GetTimestamp();
            foreach(var p in probes)
            {
                var sim=p.Physics;
                if(sim.State.Status!=FlightStatus.Flying) continue;
                bool coast=!sim.Field.Multiple && (Math.Abs(rate)>=1000 || dt>128 || dt<0 ||
                    (rate==0 || rate<0) && sim.Mode==PhysicsMode.Rails);
                if(sim.Field.Multiple && dt>128)
                {
                    Clock.SetRate(0);Clock.Seek(before);flightNote="15 тел · превышен бюджет шага";
                    return before;
                }
                if(coast && sim.Mode==PhysicsMode.Rails && !sim.Arc.TryAt(requested,out _))
                {
                    Clock.SetRate(0);Clock.Seek(before);flightNote="Нет решения для этой даты";
                    return before;
                }
                sim.Switch(coast?PhysicsMode.Rails:PhysicsMode.Active,Snapshot);
            }
            TransitionUs=(Watch.GetTimestamp()-stamp)*1e6/Watch.Frequency;
            return requested;
        }

        static string EventTitle(Hazard kind)=>kind switch
        {
            Hazard.Surface=>"Сфера",
            Hazard.Encounter=>"Сближение с Селеной",
            Hazard.MoonCorridor=>"Коридор спутника",
            Hazard.ModelBoundary=>"Граница SOI",
            Hazard.ForecastEnd=>"Конец прогноза",
            _=>"Численный режим"
        };
    }
}
