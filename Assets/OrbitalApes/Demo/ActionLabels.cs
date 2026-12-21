using System;
using OrbitalApes.Celestial;
using Op=OrbitalApes.Celestial.ActionCode;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        static readonly Op[] CommandList={
            Op.Gear,Op.Lamp,Op.Colour,Op.Pitch,Op.Brightness,Op.Hatch,
            Op.Panel,Op.Radio,Op.Telescope,Op.Viewfinder,Op.Reading,Op.Send,
            Op.Survey,Op.Program,Op.Storage,Op.Relay,Op.Stabilize,Op.Throttle,
            Op.Ignition,Op.Chute,Op.Fairing,Op.Stage
        };

        static string ActionName(ActionSlot slot)
        {
            if(!string.IsNullOrWhiteSpace(slot.title))return slot.title;
            if(slot.orders.Count==0)return "Группа "+slot.number;
            var order=slot.orders[0];
            return OrderName(order.code)+(slot.orders.Count==1?"":"   +"+(slot.orders.Count-1));
        }

        static string OrderName(Op op)=>op switch
        {
            Op.Lamp=>"Свет",Op.Colour=>"Оттенок",Op.Pitch=>"Наклон луча",Op.Brightness=>"Мощность света",
            Op.Gear=>"Опоры",Op.Panel=>"Солнечные панели",Op.Radio=>"Антенны",Op.Hatch=>"Люк кабины",
            Op.Telescope=>"Телескоп",Op.Viewfinder=>"Видоискатель",Op.Program=>"Серия замеров",
            Op.Survey=>"Съёмка районов",Op.Reading=>"Измерить",Op.Send=>"Передать записи",
            Op.Storage=>"Запись данных",Op.Relay=>"Автопередача",Op.Stabilize=>"Стабилизация",
            Op.Throttle=>"Тяга",Op.Ignition=>"Зажигание",Op.Chute=>"Парашют",Op.Fairing=>"Сброс створок",
            Op.Stage=>"Следующая ступень",_=>throw new ArgumentOutOfRangeException(nameof(op))
        };

        static string OrderIcon(Op op)=>op switch
        {
            Op.Lamp=>"Light",Op.Colour=>"Blend",Op.Brightness=>"Sun",Op.Pitch=>"SlidersVertical",
            Op.Gear=>"LandingGear",Op.Panel=>OaSymbols.Solar,Op.Radio=>OaSymbols.Radio,Op.Hatch=>"Capsule",
            Op.Viewfinder=>"Aperture",Op.Telescope=>"Telescope",Op.Reading=>"Microscope",Op.Survey=>"ScanSearch",
            Op.Program=>"Clock",Op.Send=>OaSymbols.Upload,Op.Relay=>"RadioTower",Op.Storage=>OaSymbols.Memory,
            Op.Stabilize=>OaSymbols.Steering,Op.Throttle=>"Gauge",Op.Ignition=>OaSymbols.Engine,Op.Chute=>OaSymbols.Chute,
            Op.Fairing=>OaSymbols.FairingRelease,Op.Stage=>"Layers",_=>"LayoutGrid"
        };

        static string OrderValue(Op op,int v)=>op switch
        {
            Op.Pitch=>v+"°", Op.Throttle=>v+" %",Op.Colour=>TintCaption((LampTint)v),
            Op.Stabilize=>AssistName((Sas)v),Op.Program=>v==0?"Стоп":v+" с",
            Op.Telescope=>v==0?"Убрать":v==1?"Открыть":"Выдвинуть",
            Op.Brightness=>v==1?"Полная":"Экономная",Op.Storage=>v==1?"Рекордер":"Компьютер",
            Op.Panel when v>0=>v==1?"Разложить":"Сложить",Op.Hatch when v>0=>v==1?"Открыть":"Закрыть",
            Op.Gear when v==1=>"Выпустить",Op.Gear when v==2=>"Убрать",Op.Chute=>v==1?"Запросить выпуск":"Авто",
            Op.Send=>"В очередь",Op.Stage or Op.Fairing=>"Подтвердить дважды",
            Op.Reading=>"Записать",Op.Viewfinder=>"Открыть",
            _=>v switch{0=>"Переключать",1=>"Включить",2=>"Выключить",_=>"Авто"}
        };

        static bool SingleChannel(Op op)=>op is Op.Reading or Op.Program or Op.Survey;

        static string OrderHint(Op op)=>op switch
        {
            Op.Send=>"Новые записи встанут в очередь. Для передачи нужна связь.",
            Op.Survey=>"Снимки новых районов по пути. Один канал на тип прибора.",
            Op.Program=>"Интервал в секундах. Ноль останавливает серию.",
            Op.Reading=>"Один замер на тип прибора. Образец нужно вернуть.",
            Op.Viewfinder=>"Выбери одну камеру или телескоп.",
            Op.Stage=>"Повторное нажатие активирует текущую ступень.",
            Op.Fairing=>"Повторное нажатие отделит выбранные створки.",
            Op.Ignition=>"Для запуска двигателя нажми кнопку группы дважды.",
            Op.Chute=>"Условия безопасного раскрытия остаются в силе.",
            Op.Throttle=>"Только положение ручки тяги. Зажигание отдельно.",
            Op.Stabilize=>"Управление перейдёт в выбранный режим.",
            Op.Lamp=>"Авто включает свет при низком солнце.",
            Op.Colour or Op.Pitch or Op.Brightness=>"Чтобы зажечь лампы, добавь команду «Свет».",
            Op.Gear=>"Для посадки выпускай весь комплект опор.",
            Op.Telescope=>"Створка и выдвижной модуль оптического отсека.",
            Op.Relay=>"Новые записи автоматически встанут в очередь.",
            Op.Storage=>"Назначь предпочтительное место для новых записей.",
            _=>"Переключение меняет состояние каждой детали отдельно."
        };
    }
}
