using System;
using System.Linq;
using UnityEngine;
using OrbitalApes.Celestial;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using Rule=OrbitalApes.Celestial.Experiment;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void ModuleContent(VehiclePart p)
        {
            var s=ContactFlight;
            var lab=Payload;
            if(FairingProfile.IsBase(p))
            {
                var cover=s.Stack.Shroud(p.id);
                if(cover==null){ReadingRow("Створки",()=>"Сброшены");return;}
                ReadingRow("Оболочка",()=>$"{cover.Count} шт.   ·   {cover.Mass:N1} кг");
                ReadingRow("Габариты",()=>$"Ø {cover.Radius*2:F2} × {cover.Height:F2} м");
                ReadingRow("Скоростной напор",()=>$"{s.Loads.Dynamic:N0} Па");
                if(stagingLocked)ReadingRow("Сброс",()=>"Защита включена");
                DeviceButton("Сбросить створки",stagingLocked?null:()=>
                {
                    if(stagingLocked || !s.EjectFairing(Snapshot,p.id,out cardNotice))return;
                    // Reprogramming may replace the compiled part objects, never their IDs.
                    inspectedPart=Attached(p.id);
                    SyncPayload();
                    uiDirty=true;
                },true,"Unplug","Отделить только эту оболочку. Остальные команды сохранят порядок.");
                DeviceButton("Очередь ступеней",()=>OpenStageDesk(true),false,"ListTree");
                return;
            }
            if(s.Stack.Enclosed(p.id) && !s.Recovery.Detached)ReadingRow("Обтекатель",()=>"Под защитой N2");
            if(p.Spec.Motor){EngineButtons(p);return;}
            if(p.Spec.Capacity>0)
            {
                double Fuel()=>s.Motor.Feed?.Remaining(p.id,s.Motor.Fuel)??p.Fuel;
                ReadingRow("Остаток",()=>$"{Fuel():N1} кг");
                ReadingRow("Вместимость",()=>$"{p.Spec.Capacity:N0} кг");
                DeviceMeter(()=>Fuel()/p.Spec.Capacity);
                ReadingRow("Подача",()=>p.isolated?"Изолирован":s.Motor.Feed?.FeedingAcross==true?"С перетоком":"Своя ступень");
                DeviceButton("Очередь ступеней",()=>OpenStageDesk(true),false,"ListTree");
                return;
            }
            if(p.kind is K.Decoupler or K.Radial or K.Chute)
            {
                if(p.kind==K.Chute && s.Recovery.Detached && s.NextEvent<0)
                {
                    ReadingRow("Основной купол",()=>Silk[(int)s.Recovery.Main.Stage]);
                    DeviceButton("Запросить раскрытие",()=>s.ChuteCommand(true,true),true,"Umbrella");
                    DeviceButton("Вернуть автоматику",()=>s.ChuteCommand(false,false));
                }
                else StageButtons(p);
                return;
            }
            if(p.kind==K.Shield)
            {
                ReadingRow("Аблятор",()=>$"{(s.Recovery.Detached?s.Recovery.Shield:18):N2} кг");
                ReadingRow("Нагрев корпуса",()=>$"{s.AirState.Heat.Surface:N0} K");
                return;
            }
            if(p.Spec.Control)
            {
                ReadingRow("Управление",()=>p.kind==K.Cabin?$"{p.Spec.Seats} мест":"Автономное");
                ReadingRow("Стабилизация",()=>AssistName(s.Orders.Assist));
                if(s.Recovery.Phase==ReturnPhase.None)
                    DeviceButton("Сменить режим",()=>
                    {
                        var cmd=s.Orders;
                        cmd.Assist=(Sas)(((int)cmd.Assist+1)%7);
                        cmd.Hold=s.State.Attitude;
                        s.Command(Snapshot,cmd);
                    },false,"Orbit");
            }
            if(lab==null || lab.Broken || lab.Bus.Find(p.id)==null)
            {
                if(!p.Spec.Control)
                {
                    ReadingRow("Размер",()=>$"Ø {p.Spec.Radius*2:F2} × {p.Spec.Height:F2} м");
                    ReadingRow("На креплении",()=>$"{s.Stack.Parts.Count(other=>other.parent==p.id)} дет.");
                }
                return;
            }
            var spec=ScienceSpec.For(p.kind);
            if(p.kind==K.Spectrograph)
            {
                var lens=lab.Bus.Parts.FirstOrDefault(q=>lab.Spectrometer(q.id)?.id==p.id);
                ReadingRow("Окно",()=>"0,28 – 28 мкм");
                ReadingRow("Канал",()=>lens?.Spec.Code??"Нужен O4 или O5 сверху");
                ReadingRow("Расход",()=>$"+{SpectralTrace.Joules} Дж за кадр");
                if(lens!=null)DeviceButton("Открыть спектрометр",()=>
                {
                    if(!OpenOptics(lens.id,true))
                        cardNotice=lab.SpectrumBlock(lens.id)??"Открой видоискатель";
                },true,"Scan");
                return;
            }
            if(spec.Area>0)
            {
                ReadingRow("Фотоэлементы",()=>$"{spec.Area:N2} м²    ·    {spec.Efficiency:P0}");
                ReadingRow("Выработка",()=>$"{lab.Bus.Output(lab.Site,p):N1} Вт",OaTheme.Focus);
                ReadingRow("Поток света",()=>$"{lab.Site.Light.DirectFlux:N0} Вт/м²");
                ReadingRow("Все панели",()=>$"{lab.Bus.Generation:N1} Вт");
                if(p.kind==K.SolarWing)
                {
                    bool deployed=lab.Bus.Extended(p.id);
                    string State()
                    {
                        var drive=lab.Bus.Wing(p.id);
                        if(drive==null)return "—";
                        if(!drive.Moving)return drive.Ready?"Слежение":"В замках";
                        if(drive.Spring)return "Защита от напора";
                        if(lab.Bus.Charge<=1e-9 && lab.Bus.Generation<=0)return "Ждёт заряд";
                        if(!drive.Opening)return "Складывание";
                        return drive.Spread<1?"Раскрытие":"Разворот к звезде";
                    }
                    ReadingRow("Привод",State);
                    DeviceMeter(()=>lab.Bus.Wing(p.id)?.Progress??0);
                    DeviceButton(deployed?"Сложить панель":"Раскрыть панель",
                        ()=>DeviceOrder(lab.Extend(p.id,!deployed)),true,"Sun","Привод 26 Вт, ход 4,8 с. Можно развернуть обратно. Защита при напоре выше 240 Па");
                }
            }
            if(spec.Antenna)
            {
                bool on=lab.Bus.Connected(p.id);
                bool Sending()=>lab.Bus.Link.Transmitter==p.id && lab.Bus.Link.State==LinkState.Ready;
                ReadingRow("Дальность",()=>$"{spec.Range/1000:N0} км");
                ReadingRow("Канал",()=>!on?"Выключен":lab.Bus.Enclosed(p.id)?"Под обтекателем":
                    lab.Bus.Link.Distance>spec.Range?"Вне дальности":
                    lab.Bus.Link.State==LinkState.Occulted?"Нет видимости":Sending()?$"{lab.Bus.Link.Rate:N1} КиБ/с":"Резерв");
                ReadingRow("Потребление",()=>$"{(Sending()?lab.RadioLoad:0):N1} Вт");
                DeviceButton(on?"Отключить антенну":"Включить антенну",()=>DeviceOrder(lab.ConnectRadio(p.id,!on)),!on,"RadioTower");
                DeviceButton("Связь с Венцом",OpenContact,true,"RadioTower","Прогноз и очередь всего аппарата");
                DeviceButton("Передать все записи",()=>lab.QueueAll(),false,null,"Выбор канала автоматический. Образцы остаются на борту");
            }
            if(spec.BatteryJ>0)
            {
                ReadingRow("Заряд",()=>$"{lab.Bus.Stored(p.id)/3600:N1} / {spec.BatteryJ/3600:N0} Вт·ч");
                DeviceMeter(()=>lab.Bus.Stored(p.id)/spec.BatteryJ);
                ReadingRow("Баланс борта",()=>$"{lab.Bus.Generation-lab.RadioLoad-lab.DriveLoad:+0.0;-0.0;0} Вт");
            }
            if(spec.Slots>0 && !p.Spec.Instrument)
            {
                ReadingRow("Записи",()=>$"{lab.Used(p.id)} из {spec.Slots}");
                DeviceButton("Память аппарата",()=>{OpenScience(false);ChangeSciencePage(LabPage.Cargo);},false,"FolderOpen");
                if(p.kind==K.Recorder)DeviceButton("Связь с Венцом",OpenContact,false,"RadioTower");
                if(p.kind==K.Recorder)DeviceButton(lab.PreferRecorder?"Писать в компьютер":"Сначала на рекордер",
                    ()=>lab.PreferRecorder=!lab.PreferRecorder);
            }
            if(p.kind==K.Reflector && lab.Bus.Bay(p.id) is { } bay)
            {
                ReadingRow("Створки",()=>$"{bay.Shutter:P0}");
                ReadingRow("Выдвижение",()=>$"{bay.Rail*OpticalBay.Stroke:F2} м");
                ReadingRow("Привод",()=>bay.Moving?Clock.Rate==0?"Пауза":
                    lab.Bus.Charge<=1e-8 && lab.Bus.Generation<=0?"Нет энергии":"В движении":bay.Working?"Готов":bay.Stowed?"Уложен":"Открыто",OaTheme.Focus);
                DeviceMeter(()=>bay.Progress);
                if(bay.Target==BayStop.Stowed)
                    DeviceButton("Открыть створки",()=>DeviceOrder(lab.MoveBay(p.id,BayStop.Open)),true,"ChevronRight");
                if(bay.Target!=BayStop.Working)
                    DeviceButton(bay.Target==BayStop.Stowed?"Развернуть за один шаг":"Выдвинуть телескоп",
                        ()=>DeviceOrder(lab.MoveBay(p.id,BayStop.Working)),bay.Target!=BayStop.Stowed,"Scan");
                if(bay.Working && !bay.Moving)CameraCommand(p);
                if(bay.Target==BayStop.Working)
                    DeviceButton("Убрать телескоп",()=>DeviceOrder(lab.MoveBay(p.id,BayStop.Open)));
                if(bay.Target!=BayStop.Stowed)
                    DeviceButton("Закрыть створки",()=>DeviceOrder(lab.MoveBay(p.id,BayStop.Stowed)),false,null,
                        "Привод сначала уберёт телескоп внутрь отсека");
            }
            else if(p.Spec.Instrument)InstrumentButtons(p);
        }

        void DeviceOrder(bool accepted)
        {
            if(!accepted)cardNotice=Payload?.Message??"Команда недоступна";
        }

        void CameraCommand(VehiclePart p)
        {
            DeviceButton("Видоискатель",()=>OpenOptics(p.id),true,"Scan");
        }

        void InstrumentButtons(VehiclePart p)
        {
            var lab=Payload;
            var k=p.kind;
            var test=Rule.For(k);
            ReadingRow("За измерение",()=>$"{test.Joules} Дж");
            if(OpticalTrain.Fits(k))
            {
                ReadingRow("Объектив",()=>ScienceSpec.For(k).Brief);
                CameraCommand(p);
                if(OpticalTrain.Dedicated(k))return;
            }
            ReadingRow("Условия",()=>lab.Blocked(k)??"Готов");
            DeviceButton(k==K.Sampler?"Взять образец":"Снять показания",()=>
            {
                if(!lab.Capture(k)){DeviceOrder(false);return;}
                cardNotice=lab.Message;
            },!OpticalTrain.Fits(k),"FlaskConical");
            DeviceButton("Подробные данные",()=>{OpenScience(false);instrument=k;},false,"Layers");
        }

        void StageButtons(VehiclePart p)
        {
            var s=ContactFlight;
            var sequence=s.Vehicle.Sequence;
            int row=sequence.At(p.id);
            bool next=row>=0 && row==s.NextEvent;
            ReadingRow("Ступень",()=>row<0?"—":sequence.Number(row).ToString("00"));
            ReadingRow("Команда",()=>stagingLocked?"Защита включена":next?"Следующая":"В очереди");
            if(next)
            {
                var group=sequence[row];
                DeviceButton(group.Count>1?$"Выполнить ступень   ·   {group.Count} ком.":p.kind==K.Chute?"Автоматика купола":"Отделить",
                    stagingLocked?null:AdvanceSequence,false,"Unplug",string.Join(" + ",group.Select(a=>a.Spec.Code)));
            }
            DeviceButton("Изменить очередь",()=>OpenStageDesk(true),false,"ListTree");
        }

        void EngineButtons(VehiclePart p)
        {
            var s=ContactFlight;
            bool Active()=>s.Motor.Feed?.Engines.Contains(p)==true;
            var engine=p.Spec.Engine;
            ReadingRow("Тяга",()=>$"{(Active()?engine.Thrust(s.Loads.Air.Pressure,s.Motor.Spool)*p.ThrustFraction:0)/1000:N1} кН");
            ReadingRow("Расход",()=>$"{(Active()?engine.Flow*s.Motor.Spool*p.ThrustFraction:0):N2} кг/с");
            ReadingRow("Уд. импульс",()=>$"{engine.Isp(s.Loads.Air.Pressure):F1} с");
            ReadingRow("Ограничитель",()=>$"{p.ThrustFraction:P0}");
            if(!Active() || s.Motor.Waiting){StageButtons(p);return;}
            ReadingRow("Группа",()=>$"{s.Motor.Feed.Engines.Count} двиг.   ·   {s.Orders.Throttle:P0}");
            string label=s.Orders.Ignition?"Заглушить группу":"Зажигание группы";
            DeviceButton(label,()=>
            {
                var cmd=s.Orders;
                if(s.Recovery.Phase!=ReturnPhase.None || !s.Motor.Released && !cmd.Ignition && !AllowStageInput())return;
                cmd.Ignition=!cmd.Ignition;
                s.Command(Snapshot,cmd);
            },false,"Flame","Действует на весь работающий контур ступени");
        }
    }
}
