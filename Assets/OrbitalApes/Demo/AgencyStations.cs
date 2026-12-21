using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool CanLeaveInOrbit=>Career!=null && LaunchLab && !Outside &&
            Career.CanStandBy(programTicket,ContactFlight) && ContactFlight.State.Instant.Equals(Snapshot.Instant);

        bool CanSwitchStation=>AtCenter && LaunchLab && !Outside && Career!=null &&
            (Career.ReleasedCommand || CanLeaveInOrbit);

        string StandbyNote(OrbitBerth station)
        {
            if(!AtCenter)return "Спутник на орбите. Подключиться можно из журнала в Венце.";
            if(!CanSwitchStation)return "Заверши текущий рейс или выведи автомат на безопасную орбиту. Затем можно подключиться к этому спутнику.";
            var orbit=station.Orbit(Catalogue);
            if(!orbit.TryAt(Snapshot.Instant,out var state))return "Недоступен расчёт орбиты.";
            string height=AirHeight(math.length(state.Position)-Catalogue[earth].Radius);
            return $"Высота   {height}     /     Виток   {orbit.Period/60:N1} мин.  Во время ожидания приборы и связь спят. Заряд и данные сохраняются.";
        }

        void SwitchStation(OrbitBerth incoming)
        {
            if(!CanSwitchStation || Career.Berthed(incoming.Launch)!=incoming)return;
            var before=CaptureCentre(out var prior);
            var outgoing=CanLeaveInOrbit?Career.Park(programTicket,ContactFlight,prior):null;
            bool connected=false;
            try
            {
                var saved=JsonUtility.FromJson<Record>(incoming.Ship);
                if(saved==null || !RestoreRocket(saved,incoming))
                {
                    programMessage="Не удалось восстановить орбиту. Текущий полёт сохранён.";
                    uiDirty=true;
                    return;
                }
                connected=true;
                var after=CaptureCentre(out var flight);
                if(Career.TakeCommand(incoming,outgoing,after,flight))
                {
                    if(overlay){savedRate=0;PlayWorld();}
                    Clock.SetRate(0);
                    FlightMessage($"На связи   /   рейс {incoming.Launch:00}   ·   время на паузе");
                    uiDirty=true;
                    return;
                }
            }
            catch(Exception e) when(ProgramFileError(e))
            {
                if(!connected && programTicket!=incoming.Ticket && LaunchLab)
                {
                    programMessage="Запись аппарата недоступна. Текущий полёт сохранён.";
                    uiDirty=true;
                    return;
                }
            }
            // The invoice and active ticket stay unchanged on a failed write.
            ReleaseProbes();
            bool restored=RestoreCentre(before);
            saveMessage=restored?"Смена отменена. Сохранилась прежняя команда.":"Не удалось подключиться. Перезагрузи программу.";
            saveUntil=Time.unscaledTime+5;
            uiDirty=true;
        }
    }
}
