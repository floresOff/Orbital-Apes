using System;
using System.Collections.Generic;
using K=OrbitalApes.Celestial.ModuleKind;
using F=OrbitalApes.Celestial.FlightFeat;

namespace OrbitalApes.Celestial
{
    // Terms are copied into the save. Updating the notice board cannot
    // change the price, text or conditions of an order already in flight.
    [Serializable]
    public struct ContractTerms
    {
        public string id,client,title,icon,goal,extra;
        public int reward,bonus;
        public F required,optional;
        public K instrument;
        public string target;
        public string question,reason;
        public int sectors;
        public bool Question=>!string.IsNullOrEmpty(question);
        public int minAltitude;
        public bool singleAttempt;
        public bool Research=>required==0;

        public static ContractTerms Delivery(string id,string title,string client,string icon,
            string description,K sensor,int reward,int bonus,int minHeight=0,string target=null)=>
            new(){id=id,title=title,client=client,icon=icon,goal=description,
                instrument=sensor,target=target,reward=reward,bonus=bonus,minAltitude=minHeight,
                extra="Проведи анализ этой же записи в архиве."};

        public static ContractTerms Flight(string id,string title,string client,string icon,
            string description,F test,int reward,string extra,F second,int bonus,bool once=false)=>
            new(){id=id,title=title,client=client,icon=icon,goal=description,required=test,
                reward=reward,extra=extra,optional=second,bonus=bonus,singleAttempt=once};

        internal bool Matches(Finding item)
        {
            var r=item.Data;
            if(!Research || r.body!=PlanetScienceProfile.Home ||
                minAltitude>0 && (r.altitude<minAltitude || r.mode!=SiteMode.Flight))return false;
            if(!string.IsNullOrEmpty(target))return r.target==target && (r.HasImage || r.kind==K.Telescope);
            return r.kind==instrument && (!r.Physical || item.Material);
        }

        internal bool Valid=>!string.IsNullOrWhiteSpace(id) && id.Length<=160 &&
            !string.IsNullOrWhiteSpace(goal) && !string.IsNullOrWhiteSpace(title) &&
            !string.IsNullOrWhiteSpace(extra) && !string.IsNullOrWhiteSpace(client) &&
            !string.IsNullOrWhiteSpace(icon) && reward>0 && bonus>0 && minAltitude>=0 &&
            sectors>=0 && sectors<=SurveyGrid.Count &&
            (sectors==0 || Research && !Question && SurveyGrid.Supports(instrument)) &&
            (!Question || Research && id=="review/"+question) &&
            (Research?optional==0 && !singleAttempt && instrument>=K.Gravimeter && instrument<=K.Spectrograph:
                optional!=0 && (uint)required<(1<<17) && (uint)optional<(1<<17));
    }

    public enum ContractState { Open,Complete,WithBonus,Withdrawn,Lost,Replaced }
    [Serializable] public struct Agreement
    {
        public ContractTerms terms;
        public ContractState state;
        public int after;
        public string source;
        public long first,launch,signed,closed;
        public bool Active=>state==ContractState.Open;
        public bool Succeeded=>state is ContractState.Complete or ContractState.WithBonus;
        public int Paid=>!Succeeded?0:terms.reward+(state==ContractState.WithBonus?terms.bonus:0);
    }

    public static class FoundingContracts
    {
        public static readonly IReadOnlyList<ContractTerms> Notices=Array.AsReadOnly(new[]
        {
            ContractTerms.Flight("climb","Пробный подъём","Дирекция Венца","Rocket",
                "Поднимись на 100 м над площадкой на своём аппарате.",F.Ascent,1600,
                "Продолжи подъём до 5 км над стартом.",F.High,1150),
            ContractTerms.Delivery("baro","Сводка с берега","Метеослужба Тарры","Pressure",
                "Доставь новое показание барометра. Подойдёт даже замер на стартовом столе.",K.Barometer,1100,450),
            ContractTerms.Flight("cut","Чистое отделение","Конструкторское бюро","RadialDecoupler",
                "Отдели в воздухе отработавшую ступень. Сброс створок не считается.",F.Separation,2350,
                "Достигни границы атмосферы в том же полёте.",F.Space,1400),
            ContractTerms.Flight("return","Мягкая посадка","Служба спасения","Parachute",
                "Поднимись на 100 м и верни отделившуюся капсулу без разрушения корпуса.",F.Recovered,3400,
                "Приводнись на Элирии.",F.Splash,1850,true),
            ContractTerms.Flight("orbit","Первый заказ на орбите","Агентство навигации","Orbit",
                "Выведи аппарат на замкнутую орбиту. Перицентр должен быть выше атмосферы.",F.Orbit,8200,
                "Пройди виток без тяги, сохранив период в пределах 1%.",F.LongOrbit,3500),
            ContractTerms.Flight("rider","На борту пилот","Лётная школа","UsersRound",
                "Поднимись с экипажем минимум на 5 км над Венцом.",F.Crew|F.High,2950,
                "Верни экипаж в целой капсуле.",F.CrewReturn,2200),
            ContractTerms.Flight("freight","Научный груз","Орбитальная почта","Package",
                "Доставь на орбиту научный прибор. Сними закрывающий его обтекатель.",F.Cargo,6200,
                "Оставь на орбите беспилотный блок без двигателя.",F.Probe,3300),
            ContractTerms.Flight("node","Пост наблюдения","Сеть наблюдений","Satellite",
                "Выведи без пилота прибор, антенну, панель и регистратор на орбиту без обтекателя.",
                F.Platform,9500,"Оставь станцию на орбите без тяги на один период.",F.LongOrbit,4000)
        });
    }
}
