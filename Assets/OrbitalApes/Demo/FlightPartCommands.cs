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
        void ModuleContent(PartCard card,VehiclePart p)
        {
            var s=ContactFlight;
            var lab=Payload;
            if(FairingProfile.IsBase(p))
            {
                var cover=s.Stack.Shroud(p.id);
                if(cover==null){card.Reading("Створки",()=>"Сброшены");return;}
                card.Reading("Оболочка",()=>$"{cover.Count} шт.   ·   {cover.Mass:N1} кг");
                card.Reading("Габариты",()=>$"Ø {cover.Radius*2:F2} × {cover.Height:F2} м");
                card.Reading("Скоростной напор",()=>$"{s.Loads.Dynamic:N0} Па");
                if(stagingLocked)card.Reading("Сброс",()=>"Защита включена");
                card.Button("Сбросить створки",stagingLocked?null:()=>
                {
                    if(stagingLocked || !s.EjectFairing(Snapshot,p.id,out card.Notice))return;
                    SyncPayload();
                    uiDirty=true;
                },true,OaSymbols.FairingRelease,"Отделить только эту оболочку. Остальные команды сохранят порядок.");
                card.Button("Очередь ступеней",()=>OpenStageDesk(true),false,"ListTree");
                return;
            }
            if(s.Stack.Enclosed(p.id) && !s.Recovery.Detached)card.Reading("Обтекатель",()=>"Под защитой N2");
            if(p.Spec.Motor){EngineButtons(card,p);return;}
            if(p.Spec.Capacity>0)
            {
                double Fuel()=>s.Motor.Feed?.Remaining(p.id,s.Motor.Fuel)??p.Fuel;
                card.Reading("Остаток",()=>$"{Fuel():N1} кг");
                card.Reading("Вместимость",()=>$"{p.Spec.Capacity:N0} кг");
                card.Meter(()=>Fuel()/p.Spec.Capacity);
                card.Reading("Подача",()=>p.isolated?"Изолирован":s.Motor.Feed?.FeedingAcross==true?"С перетоком":"Своя ступень");
                card.Button("Очередь ступеней",()=>OpenStageDesk(true),false,"ListTree");
                return;
            }
            if(p.kind is K.Decoupler or K.Radial or K.Chute)
            {
                if(p.kind==K.Chute && s.Recovery.Detached && s.NextEvent<0)
                {
                    card.Reading("Основной купол",()=>Silk[(int)s.Recovery.Main.Stage]);
                    if(s.Mode==PhysicsMode.Active && !s.Recovery.PackMissing)
                    {
                        if(s.Recovery.Main.Stage==Fabric.Packed && !s.Recovery.Request &&
                            (!s.Recovery.NoMain || s.Recovery.Drogue.Stage==Fabric.Packed))
                            card.Button("Запросить раскрытие",()=>s.ChuteCommand(true,true),true,OaSymbols.Chute);
                        if(s.Recovery.Manual)card.Button("Вернуть автоматику",()=>s.ChuteCommand(false,false));
                    }
                }
                else StageButtons(card,p);
                return;
            }
            if(p.kind==K.Shield)
            {
                card.Reading("Аблятор",()=>$"{(s.Recovery.Detached?s.Recovery.Shield:s.Vehicle?.Ablator??18):N2} кг");
                card.Reading("Нагрев корпуса",()=>$"{s.AirState.Heat.Surface:N0} K");
                return;
            }
            if(p.Spec.Control)
            {
                card.Reading("Управление",()=>p.kind==K.Cabin?$"{p.Spec.Seats} мест":"Автономное");
                card.Reading("Стабилизация",()=>s.Motor.Phase==LaunchPhase.Hand?AssistName(s.Orders.Assist):"Автопилот",summary:true);
                if(s.Recovery.Phase==ReturnPhase.None)
                    card.Button("Сменить режим",CycleSteering,false,OaSymbols.Steering,"Следующая кнопка на блоке направлений   ·   Tab");
            }
            if(lab==null || lab.Broken || lab.Bus.Find(p.id)==null)
            {
                if(!p.Spec.Control)
                {
                    card.Reading("Размер",()=>$"Ø {p.Spec.Radius*2:F2} × {p.Spec.Height:F2} м");
                    card.Reading("На креплении",()=>$"{s.Stack.Parts.Count(other=>other.parent==p.id)} дет.");
                }
                return;
            }
            if(p.Spec.Lamp){LightCard(card,p,lab);return;}
            var spec=ScienceSpec.For(p.kind);
            if(p.kind==K.Spectrograph)
            {
                var lens=lab.Bus.Parts.FirstOrDefault(q=>lab.Spectrometer(q.id)?.id==p.id);
                card.Reading("Окно",()=>"0,28 – 28 мкм");
                card.Reading("Канал",()=>lens?.Spec.Code??"Нужен O4 или O5 сверху");
                card.Reading("Расход",()=>$"+{SpectralTrace.Joules} Дж за кадр");
                if(lens!=null)card.Button("Открыть спектрометр",()=>
                {
                    if(!OpenOptics(lens.id,true))
                        card.Notice=lab.SpectrumBlock(lens.id)??"Открой видоискатель";
                },true,OaSymbols.Spectrum);
                return;
            }
            if(spec.Area>0)
            {
                card.Reading("Фотоэлементы",()=>$"{spec.Area:N2} м²    ·    {spec.Efficiency:P0}");
                card.Reading("Выработка",()=>$"{lab.Bus.Output(lab.Site,p):N1} Вт",OaTheme.Focus,true);
                card.Reading("Поток света",()=>$"{lab.Site.Light.DirectFlux:N0} Вт/м²");
                card.Reading("Все панели",()=>$"{lab.Bus.Generation:N1} Вт");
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
                    card.Reading("Привод",State);
                    card.Meter(()=>lab.Bus.Wing(p.id)?.Progress??0);
                    card.Button(deployed?"Сложить панель":"Раскрыть панель",
                        ()=>card.Order(lab.Extend(p.id,!deployed)),true,deployed?"SolarFolded":OaSymbols.Solar,"Привод 26 Вт, ход 4,8 с. Можно развернуть обратно. Защита при напоре выше 240 Па");
                }
            }
            if(spec.Antenna)
            {
                bool on=lab.Bus.Connected(p.id);
                bool Sending()=>lab.Bus.Link.Transmitter==p.id && lab.Bus.Link.State==LinkState.Ready;
                card.Reading("Дальность",()=>$"{spec.Range/1000:N0} км");
                card.Reading("Канал",()=>!on?"Выключен":lab.Bus.Enclosed(p.id)?"Под обтекателем":
                    lab.Bus.Link.Distance>spec.Range?"Вне дальности":
                    lab.Bus.Link.State==LinkState.Occulted?"Нет видимости":Sending()?$"{lab.Bus.Link.Rate:N1} КиБ/с":"Резерв",summary:true);
                card.Reading("Потребление",()=>$"{(Sending()?lab.RadioLoad:0):N1} Вт");
                card.Button(on?"Отключить антенну":"Включить антенну",()=>card.Order(lab.ConnectRadio(p.id,!on)),!on,OaSymbols.Part(p.kind));
                card.Button("Связь с Венцом",OpenContact,true,"RadioTower","Прогноз и очередь всего аппарата");
                card.Button("Передать все записи",()=>lab.QueueAll(),false,null,"Выбор канала автоматический. Образцы остаются на борту");
            }
            if(spec.BatteryJ>0)
            {
                card.Reading("Заряд",()=>$"{lab.Bus.Stored(p.id)/3600:N1} / {spec.BatteryJ/3600:N0} Вт·ч");
                card.Meter(()=>lab.Bus.Stored(p.id)/spec.BatteryJ);
                card.Reading("Баланс борта",()=>$"{lab.Bus.Generation-lab.RadioLoad-lab.DriveLoad-lab.LightingWatts:+0.0;-0.0;0} Вт");
            }
            if(spec.Slots>0 && !p.Spec.Instrument)
            {
                card.Reading("Записи",()=>$"{lab.Used(p.id)} из {spec.Slots}");
                card.Button("Память аппарата",()=>{OpenScience(false);ChangeSciencePage(LabPage.Cargo);},false,"FolderOpen");
                if(p.kind==K.Recorder)card.Button("Связь с Венцом",OpenContact,false,"RadioTower");
                if(p.kind==K.Recorder)card.Button(lab.PreferRecorder?"Писать в компьютер":"Сначала на рекордер",
                    ()=>lab.PreferRecorder=!lab.PreferRecorder);
            }
            if(p.kind==K.Reflector && lab.Bus.Bay(p.id) is { } bay)
            {
                card.Reading("Створки",()=>$"{bay.Shutter:P0}");
                card.Reading("Выдвижение",()=>$"{bay.Rail*OpticalBay.Stroke:F2} м");
                card.Reading("Привод",()=>bay.Moving?Clock.Rate==0?"Пауза":
                    lab.Bus.Charge<=1e-8 && lab.Bus.Generation<=0?"Нет энергии":"В движении":bay.Working?"Готов":bay.Stowed?"Уложен":"Открыто",OaTheme.Focus,true);
                card.Meter(()=>bay.Progress);
                if(bay.Target==BayStop.Stowed)
                    card.Button("Открыть створки",()=>card.Order(lab.MoveBay(p.id,BayStop.Open)),true,"UnfoldHorizontal");
                if(bay.Target!=BayStop.Working)
                    card.Button(bay.Target==BayStop.Stowed?"Развернуть за один шаг":"Выдвинуть телескоп",
                        ()=>card.Order(lab.MoveBay(p.id,BayStop.Working)),bay.Target!=BayStop.Stowed,"Telescope");
                if(bay.Working && !bay.Moving)CameraCommand(card,p);
                if(bay.Target==BayStop.Working)
                    card.Button("Убрать телескоп",()=>card.Order(lab.MoveBay(p.id,BayStop.Open)),false,"Telescope");
                if(bay.Target!=BayStop.Stowed)
                    card.Button("Закрыть створки",()=>card.Order(lab.MoveBay(p.id,BayStop.Stowed)),false,"Combine",
                        "Привод сначала уберёт телескоп внутрь отсека");
            }
            else if(p.Spec.Instrument)InstrumentButtons(card,p);
        }

        void CameraCommand(PartCard card,VehiclePart p)
        {
            card.Button("Видоискатель",()=>OpenOptics(p.id),true,"Aperture");
        }

        void InstrumentButtons(PartCard card,VehiclePart p)
        {
            var lab=Payload;
            var k=p.kind;
            var test=Rule.For(k);
            card.Reading("За измерение",()=>$"{test.Joules} Дж");
            if(OpticalTrain.Fits(k))
            {
                card.Reading("Объектив",()=>ScienceSpec.For(k).Brief);
                CameraCommand(card,p);
                if(OpticalTrain.Dedicated(k))return;
            }
            card.Reading("Условия",()=>lab.Blocked(k)??"Готов",summary:true);
            card.Button(k==K.Sampler?"Взять образец":"Снять показания",()=>
            {
                if(!lab.Capture(k)){card.Order(false);return;}
                card.Notice=lab.Message;
            },!OpticalTrain.Fits(k),OaSymbols.Part(k));
            card.Button("Подробные данные",()=>{OpenScience(false);instrument=k;},false,"FileChartLine");
        }

        void StageButtons(PartCard card,VehiclePart p)
        {
            var s=ContactFlight;
            var sequence=s.Vehicle.Sequence;
            int row=sequence.At(p.id);
            bool next=row>=0 && row==s.NextEvent;
            card.Reading("Ступень",()=>row<0?"—":sequence.Number(row).ToString("00"));
            card.Reading("Команда",()=>stagingLocked?"Защита включена":next?"Следующая":"В очереди");
            if(next)
            {
                var group=sequence[row];
                card.Button(group.Count>1?$"Выполнить ступень   ·   {group.Count} ком.":p.kind==K.Chute?"Автоматика купола":"Отделить",
                    stagingLocked?null:AdvanceSequence,false,OaSymbols.Step(group),string.Join(" + ",group.Select(a=>a.Spec.Code)));
            }
            card.Button("Изменить очередь",()=>OpenStageDesk(true),false,"ListTree");
        }

        void EngineButtons(PartCard card,VehiclePart p)
        {
            var s=ContactFlight;
            bool Active()=>s.Motor.Feed?.Engines.Contains(p)==true;
            var engine=p.Spec.Engine;
            card.Reading("Тяга",()=>$"{(Active()?engine.Thrust(s.Loads.Air.Pressure,s.Motor.Spool)*p.ThrustFraction:0)/1000:N1} кН");
            card.Reading("Расход",()=>$"{(Active()?engine.Flow*s.Motor.Spool*p.ThrustFraction:0):N2} кг/с");
            card.Reading("Уд. импульс",()=>$"{engine.Isp(s.Loads.Air.Pressure):F1} с");
            card.Reading("Ограничитель",()=>$"{p.ThrustFraction:P0}");
            if(!Active() || s.Motor.Waiting){StageButtons(card,p);return;}
            card.Reading("Группа",()=>$"{s.Motor.Feed.Engines.Count} двиг.   ·   {s.Orders.Throttle:P0}");
            string label=s.Orders.Ignition?"Заглушить группу":"Зажигание группы";
            card.Button(label,()=>
            {
                var cmd=s.Orders;
                if(s.Recovery.Phase!=ReturnPhase.None || !s.Motor.Released && !cmd.Ignition && !AllowStageInput())return;
                cmd.Ignition=!cmd.Ignition;
                s.Command(Snapshot,cmd);
            },false,OaSymbols.Engine,"Действует на весь работающий контур ступени");
        }
    }
}
