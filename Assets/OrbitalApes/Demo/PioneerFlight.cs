using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.UI;
using static OrbitalApes.Demo.OaTheme;
using K=OrbitalApes.Celestial.ModuleKind;
using Op=OrbitalApes.Celestial.ActionCode;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        bool flightTipsFolded;
        bool TipArea=>NewCatalogue && !flightTipsFolded && LaunchLab && ContactFlight!=null && !ContactFlight.Recovery.Detached;

        // Only advertise *exactly* a reading followed by a downlink. A user can edit,
        // reorder or remove a group at any moment. Never fire a mixed macro from a shortcut.
        static bool SampleGroup(ActionSlot slot,SciencePayload lab,bool air)
        {
            if(lab==null || lab.Broken || slot?.orders.Count!=2 ||
                slot.orders[0].code!=Op.Reading || slot.orders[1].code!=Op.Send)return false;
            var ids=slot.orders[0].targets;
            if(!air)return ids.Length==1 && lab.Bus.Find(ids[0])?.kind==K.Gravimeter;
            return ids.Length==2 && lab.Bus.Find(ids[0])?.kind==K.Densimeter &&
                lab.Bus.Find(ids[1])?.kind==K.Barometer;
        }

        void FlightTips(ProbeFlight s,RectTransform summary)
        {
            if(!NewCatalogue || s.Vehicle==null || s.Recovery.Phase!=ReturnPhase.None || s.Wrecked ||
                s.Recovery.Detached || flightActions==null)return;
            bool shortFlight=CrewSchedule.Suitable(s.Vehicle) && s.Vehicle.Ablator==0;
            bool pilot=shortFlight && !s.Motor.Released && (FlightSkills&Specialty.Pilot)!=0;
            ActionSlot air=null,gravity=null;
            foreach(var group in flightActions.slots)
            {
                if(SampleGroup(group,Payload,true))air??=group;
                if(SampleGroup(group,Payload,false))gravity??=group;
            }
            if(!shortFlight && air==null && gravity==null)return;
            ui.Tool(summary,"Подсказки полёта",284,29,()=>{flightTipsFolded=!flightTipsFolded;uiDirty=true;},
                flightTipsFolded?"Показать подсказки":"Свернуть подсказки",flightTipsFolded?"ChevronDown":"ChevronUp");
            if(flightTipsFolded)return;
            bool kit=air!=null || gravity!=null;
            float top=pilot?122:shortFlight?68:0;
            var card=ui.Panel(page,92,193,314,top+(kit?132:0),Strip);
            card.name="Бортовая памятка";

            if(shortFlight)
            {
                ui.Icon(card,"Parachute",27,24,20,Lavender);
                var hint=ui.CaptionAt(card,"",48,24,253,17,OaTheme.Text,700);
                var help=ui.CaptionAt(card,"",18,51,282,16,Secondary);
                onTelemetry+=()=>{
                    bool armed=duties.Active(Specialty.Pilot);
                    hint.text=armed?CallSign+" отделит кабину":"Короткий полёт без щита";
                    help.text=armed?"После подъёма на 150 м":stagingLocked?"Защита блокирует отделение":
                        !s.Motor.Released?"Проверь ступень с куполом":
                        FromPad(s)<100?"Ручной сброс   ·   кнопка ступени":"Отдели кабину для спуска";
                };
                if(pilot)
                {
                    bool armed=duties.Active(Specialty.Pilot);
                    var command=ui.Button(card,armed?"Отменить возврат":"Возврат с 150 м",12,72,290,44,
                        armed || CanDelegate(Specialty.Pilot)?()=>{
                            if(s==ContactFlight && !s.Motor.Released && Delegate(Specialty.Pilot))uiDirty=true;
                        }:null,false,"Compass",armed,"После старта пилот отделит кабину. Двигатель и бак останутся позади.");
                    command.name="Поручение пилоту";
                }
            }
            if(!kit)return;

            if(shortFlight)ui.Rule(card,17,top+3,280);
            var display=ui.CaptionAt(card,"",17,top+28,280,17,OaTheme.Text,700);
            var feedback=ui.CaptionAt(card,"",17,top+56,280,16,Secondary);
            bool Air()=>air!=null && (gravity==null || !Payload.Site.Air.Vacuum);
            int used=0;
            var take=ui.Button(card,"Измерить",12,top+78,290,44,()=>{
                bool gas=Air();
                var slot=gas?air:gravity;
                if(s!=ContactFlight || !CanUseActions || !SampleGroup(slot,Payload,gas) ||
                    flightActions.At(slot.number)!=slot || slot.number!=used)return;
                UseAction(slot.number);
            },false,"Radio",false,"Замерить и поставить все новые записи в очередь на передачу. Понадобятся связь и заряд.");
            take.name="Быстрый замер";
            var caption=take.GetComponentInChildren<Text>();
            onTelemetry+=()=>{
                var lab=Payload;
                if(lab==null || lab.Broken || s.Wrecked)return;
                bool gas=Air();
                var slot=gas?air:gravity;
                if(used!=slot.number)
                {
                    used=slot.number;
                    caption.text=(gas?"Замерить":"Измерить g")+" и передать   "+used;
                }
                var reason=gas?lab.Blocked(K.Densimeter)??lab.Blocked(K.Barometer):lab.Blocked(K.Gravimeter);
                take.interactable=reason==null;
                var kind=gas?K.Densimeter:K.Gravimeter;
                Specimen latest=null;
                for(int i=lab.Records.Count-1;i>=0;i--)
                    if(lab.Records[i].data.kind==kind){latest=lab.Records[i];break;}
                var r=latest?.data;
                display.text=r==null?gas?"Плотность и давление":"Тяготение":
                    gas?$"{r.value:N3} кг/м³    {r.aux*.001:N2} кПа":$"{r.value:N3} м/с²    {r.altitude*.001:N1} км";
                bool queue=lab.Active!=null;
                feedback.text=reason!=null?reason:queue?lab.Bus.Link.State!=LinkState.Ready?
                    "Очередь ждёт сигнала Венца":Clock.Paused?"Передача ждёт хода времени":"Идёт передача в Венец":
                    r==null?!s.Motor.Released?"Доступен замер на старте":
                        !gas?"Сравни с тяготением у земли":shortFlight?"Передай до отделения кабины":"Можно снять профиль атмосферы":
                    latest.sent?$"В архиве   {lab.Sent}    ·    Замер {r.altitude:N0} м":"Запись осталась на борту";
                feedback.color=reason!=null || queue?Warning:latest?.sent==true?Success:Secondary;
            };
        }
    }
}
