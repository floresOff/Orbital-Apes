using OrbitalApes.Celestial;
using UnityEngine;
using S=OrbitalApes.Celestial.Specialty;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        void CabinMode()
        {
            showDuties=!showDuties;
            crewTool.Dirty=true;
        }

        void DutyPanel(FlightTool tool)
        {
            var p=tool.Body;
            var roles=FlightSkills;
            var person=OnBoard;
            var role=person.Id>0?CrewRoster.Title(person.Primary):Career==null?"Песочница":"Пилот";
            FeedImage(p,"Бортовая камера",cabin.Image,15,62,143,128);
            ui.CaptionAt(p,person.Name??"Чип Бананов",168,80,170,17,OaTheme.Text,700);
            ui.CaptionAt(p,role,168,108,170,16,Secondary,600);
            var phase=ui.CaptionAt(p,"",168,134,170,15,Success,600);
            ui.Button(p,"Крупнее",167,152,172,40,CabinMode,false,"Expand",false,"Развернуть бортовую камеру");
            var activity=ui.CaptionAt(p,"",19,213,322,16,Secondary);
            ui.Rule(p,18,235,320);
            int y=249;

            void Automatic(S job,string label,string on,string ready,string unavailable)
            {
                if((roles&job)==0)return;
                bool active=duties.Active(job),allowed=active || CanDelegate(job);
                if(!allowed && (Done&job)!=0)
                {
                    ui.Icon(p,"BadgeCheck",33,y+18,24,Success);
                    ui.CaptionAt(p,job==S.Pilot?"Капсула отделена пилотом":"Данные перенесены",55,y+18,282,16,Success,600);
                    y+=49;
                    return;
                }
                string tip=allowed?Practice(job):unavailable;
                ui.Button(p,active?on:label,18,y,320,43,()=>Delegate(job),false,Occupation(job),
                    active,tip).interactable=allowed;
                ui.CaptionAt(p,!allowed?unavailable:active?job==S.Pilot?"Отделить C1 и P1 на 150 м":"Включено  ·  нажми для отмены":ready,
                    23,y+61,312,15,active?Success:Secondary,500,TextAnchor.MiddleCenter);
                y+=82;
            }
            Automatic(S.Pilot,"Возврат с 150 м","Отменить возврат",
                "Старт вручную, дальше автоспуск",stagingLocked?"Сними защиту ступеней":
                ContactFlight.Motor.Released?"Ручное управление ступенями":"Нужна одна ступень и общий сброс C1 и P1");
            Automatic(S.Engineer,"Страховка записей","Перенос записей включён",
                "Переносить до разделения",ContactFlight.Recovery.Detached?"Капсула уже отделена":"Нужны приборы и память");
            Automatic(S.Scientist,"Разбирать телеметрию","Авторазбор включён",
                "Только данные этого рейса","Нет доступа к архиву");

            if((roles&S.Commander)!=0)CommandPanel(p,ref y);
            bool geo=(roles&S.Geologist)!=0,bio=(roles&S.Biologist)!=0;
            if(geo || bio)
            {
                ui.Icon(p,Occupation(geo?S.Geologist:S.Biologist),33,y+13,20,Accent);
                ui.CaptionAt(p,geo && bio?"На выходе  ·  проба и воздух":geo?
                    "На выходе  ·  проба и гравитация":"На выходе  ·  давление и температура",52,y+13,286,16);
                y+=41;
            }
            var exit=ui.Button(p,"Выход из люка",18,y,320,45,()=>LeaveCabin(),false,"LogOut");
            tool.Window.SetHeight(y+61);
            tool.Update=()=>{
                if(cabin==null)return;
                phase.text=cabin.Caption;
                activity.text=cabin.Hint;
                exit.interactable=LockReason(ContactFlight)==null;
                tool.Window.Summary(duties.Active(S.Pilot)?"Автоспуск  ·  150 м":CallSign+"   ·   "+cabin.Caption);
            };
        }

        void CommandPanel(RectTransform p,ref int y)
        {
            bool fixedOrder=duties.Active(S.Commander);
            int slot=duties.slot;
            var order=flightActions.At(slot);
            bool ready=CanDelegate(S.Commander);
            string title=order?.orders.Count>0?ActionName(order):"Настроить";
            string tip=order?.orders.Count>0?"Настроить группу   ·   "+title:"Добавить команду для этой высоты";
            ui.Button(p,slot+"    /    "+title,18,y,263,43,()=>EditActions(true,slot),false,"LayoutGrid",false,
                tip).interactable=!fixedOrder;
            ui.Tool(p,"Следующая группа",314,y+21,()=>{
                if(fixedOrder)return;
                duties.slot=slot%ActionDeck.Count+1;
                crewTool.Dirty=true;
            },fixedOrder?"Сначала отмени команду":"Перебрать группы 1–8",fixedOrder?"Lock":"ArrowRight");
            y+=52;
            ui.Button(p,duties.descending?"Снижение":"Подъём",18,y,141,42,()=>{
                duties.descending=!duties.descending;
                crewTool.Dirty=true;
            },false,duties.descending?"ArrowDown":"ArrowUp",false,"Когда выполнить команду").interactable=!fixedOrder;
            void Adjust(int direction)
            {
                if(fixedOrder)return;
                duties.Step(direction);
                crewTool.Dirty=true;
            }
            int h=duties.Threshold;
            ui.Tool(p,"Ниже",188,y+21,()=>Adjust(-1),"Высота над стартом",fixedOrder?"Lock":"Minus");
            ui.CaptionAt(p,h<1000?h+" м":$"{h*.001:0.#} км",209,y+21,85,16,null,700,TextAnchor.MiddleCenter);
            ui.Tool(p,"Выше",314,y+21,()=>Adjust(1),"Высота над стартом",fixedOrder?"Lock":"Plus");
            y+=51;
            ui.Button(p,fixedOrder?"Отменить команду":"Команда по высоте",18,y,320,42,
                ()=>Delegate(S.Commander),false,"Flag",fixedOrder,Practice(S.Commander)).interactable=fixedOrder || ready;
            string hint=ready?"Один раз  ·  отсчёт от старта":order?.orders.Count>0?
                "Допустимы только свет, связь и приборы":"Выбери группу или добавь команды";
            ui.CaptionAt(p,hint,18,y+59,320,15,fixedOrder?Success:Secondary,600,TextAnchor.MiddleCenter);
            y+=82;
        }
    }
}
