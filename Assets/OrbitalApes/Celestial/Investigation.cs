using System;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // A project closes once, when two different studied observations support the conclusion.
    // Keep the original citations stable even as later expeditions add better observations.
    public sealed class Investigation
    {
        public readonly K Sensor;
        public readonly string Title,Question,FirstStep,SecondStep;
        public readonly int Reward;
        public ScienceReading First {get;private set;}
        public ScienceReading Second {get;private set;}
        public bool Complete=>First!=null && Second!=null;
        public int Progress=>(First==null?0:1)+(Second==null?0:1);
        readonly Predicate<ScienceReading> baseline,contrast;
        readonly Func<ScienceReading,ScienceReading,string> explain;
        public string Conclusion=>Complete?explain(First,Second):null;

        Investigation(K k,string title,int reward,string question,string a,string b,
            Predicate<ScienceReading> from,Predicate<ScienceReading> to,Func<ScienceReading,ScienceReading,string> report)
        {
            Sensor=k;Title=title;Reward=reward;Question=question;
            FirstStep=a;SecondStep=b;baseline=from;contrast=to;explain=report;
        }

        public bool Supports(ScienceReading r,bool second)=>!r.HasImage && r.body=="elyria" && r.kind==Sensor &&
            (second?contrast(r):baseline(r));
        internal int Consider(Finding f)
        {
            var r=f.Data;
            if(Complete || r.HasImage || r.kind!=Sensor || !f.Studied || r.body!="elyria" || r.Physical && !f.Material)return 0;
            if(First==null && baseline(r))First=r;
            else if(Second==null && contrast(r))Second=r;
            return Complete?Reward:0;
        }

        static double Fall(ScienceReading a,ScienceReading b)=>100*(a.value-b.value)/a.value;
        internal static Investigation[] Campaign()=>new[]
        {
            new Investigation(K.Densimeter,"Воздух над Венцом",8,
                "Как быстро разрежается воздух при подъёме? Запусти серию с шагом 2 с до старта. Передай данные и изучи две записи.",
                "Плотность ниже 100 м","Плотность на высоте от 350 м до 5 км",
                r=>r.altitude<100,r=>r.altitude>=350 && r.altitude<=5000,
                (a,b)=>$"Перепад высот {b.altitude-a.altitude:N0} м. Плотность снизилась на {Fall(a,b):F2} %. Один кубометр газа наверху содержит меньше вещества. В этом интервале на каждые 100 м приходится в среднем {(a.value-b.value)*1e5/(b.altitude-a.altitude):F1} г/м³ разницы."),
            new Investigation(K.Barometer,"Сколько воздуха сверху?",8,
                "Сравни атмосферное давление у побережья и над облаками. Зафиксируй давление на старте и в верхней части подъёма.",
                "Давление ниже 1 км","Давление на высоте 8–20 км",
                r=>r.altitude<1000,r=>r.altitude>=8000 && r.altitude<=20000,
                (a,b)=>$"Давление стало в {a.value/b.value:F2} раза меньше. Нижняя точка выдерживает дополнительную нагрузку {(a.value-b.value)*.001:F1} кН на каждый квадратный метр по сравнению с верхней."),
            new Investigation(K.Thermometer,"Тепловая полка",10,
                "Продолжается ли похолодание на всей высоте? Измерь температуру в двух частях изотермического слоя.",
                "Температура на высоте 12–14 км","Температура на высоте 17–19 км",
                r=>r.altitude>=12000 && r.altitude<=14000,r=>r.altitude>=17000 && r.altitude<=19000,
                (a,b)=>$"Высота изменилась на {(b.altitude-a.altitude)/1000:F2} км, температура на {b.value-a.value:F3} К. В этой части модели Элирии есть слой постоянной температуры. Плотность газа при этом продолжает меняться."),
            new Investigation(K.Anemometer,"Ветер над равнинами",8,
                "Как ветер меняется по высоте? Сравни перенос газа относительно грунта внизу и выше.",
                "Ветер ниже 500 м","Ветер на высоте 4–12 км",
                r=>r.altitude<500,r=>r.altitude>=4000 && r.altitude<=12000,
                (a,b)=>$"Скорость ветра в нижней точке {a.value:F2} м/с, в верхней {b.value:F2} м/с. Разность восточных составляющих {b.aux-a.aux:F2} м/с, северных {b.third-a.third:F2} м/с. Сравнение включает изменение места и времени."),
            new Investigation(K.ImpactProbe,"Звуковой барьер",10,
                "Сопоставь два режима обтекания во время разгона. Измеряй напор, пока аппарат ещё в атмосфере.",
                "Дозвуковой поток 0,3–0,9 М","Сверхзвуковой поток от 1,1 М",
                r=>r.third>=.3 && r.third<=.9,r=>r.third>=1.1,
                (a,b)=>$"Число Маха изменилось с {a.third:F2} до {b.third:F2}. Напор составил {a.value/1000:F2} и {b.value/1000:F2} кПа. Кроме скорости на него влияет плотность, поэтому максимум не обязан совпадать с переходом через скорость звука."),
            new Investigation(K.Gravimeter,"Притяжение в полёте",10,
                "Исчезает ли тяготение за атмосферой? Сравни гравитационное поле на Элирии и над ней.",
                "Замер ниже 1 км","Замер выше 90 км",
                r=>r.altitude<1000,r=>r.altitude>90000,
                (a,b)=>$"На высоте {b.altitude/1000:F1} км осталось {100*b.value/a.value:F2} % исходного ускорения. Из отношения квадратов расстояний до центра получается {100*a.aux*a.aux/(b.aux*b.aux):F2} %. Орбитальная невесомость объясняется свободным падением."),
            new Investigation(K.VacuumGauge,"Граница газовой оболочки",12,
                "Что способен зарегистрировать прибор при выходе в космос? Найди остаточный газ и пересечи верхнюю границу модели.",
                "Измеримое давление выше 60 км","Давление ниже порога на высоте от 90 км",
                r=>r.altitude>60000 && r.value>=1e-6,r=>r.altitude>=90000 && r.value<1e-6,
                (a,b)=>$"На высоте {a.altitude/1000:F1} км измерено {a.value:G4} Па. На {b.altitude/1000:F1} км давления уже не видно. Для Элирии расчётная граница газа находится на {b.third/1000:F0} км. Это предел модели."),
            new Investigation(K.Radiometer,"Цена тени",12,
                "Как сильно меняется энергия для солнечных панелей при заходе за диск Элирии? Сравни прямой свет и полную тень.",
                "Виден весь диск Аурелиса","Аурелис полностью скрыт",
                r=>r.third>99.99,r=>r.third<.01,
                (a,b)=>$"На свету идеальная площадка получает {a.value:F1} Вт/м², в тени {b.value:F1} Вт/м². За минуту в тени одна плитка S1 недополучит около {(a.value-b.value)*ScienceSpec.For(K.SolarTile).Area*ScienceSpec.For(K.SolarTile).Efficiency/60:F2} Вт·ч при нормальном падении лучей."),
            new Investigation(K.Radar,"Пересечение берега",8,
                "Можно ли увидеть берег по радиовысоте? Собери отметки над сушей и над открытой водой.",
                "Радиовысота над сушей","Радиовысота над океаном",
                r=>r.surveyed && r.water==1,r=>r.surveyed && r.water==0,
                (a,b)=>$"Отметка суши в точке измерения {a.aux:F1} м, воды {b.aux:F1} м. При одинаковой высоте полёта радиальный просвет меняется на {Math.Abs(a.aux-b.aux):F1} м. Дно этим прибором не видно."),
            new Investigation(K.Telescope,"Две луны",12,
                "Какой спутник занимает больше места на небе? Выбери Селену и Фобрис на астрокамере, когда они видны с аппарата.",
                "Видимый диаметр Селены","Видимый диаметр Фобриса",
                r=>r.target=="selena",r=>r.target=="phobris",
                (a,b)=>$"Диаметры на небе в моменты наблюдений составили {a.value:F3}° и {b.value:F3}°. Более крупный диск у {(a.value>b.value?"Селены":"Фобриса")}. Отношение угловых размеров {Math.Max(a.value,b.value)/Math.Min(a.value,b.value):F2}. На него влияют и размеры тел, и расстояния до них."),
            new Investigation(K.Pyrometer,"Нагрев на скорости",10,
                "Как меняются температуры обшивки и внутреннего слоя при торможении или разгоне в газе?",
                "Нагрев ниже 100 Вт/м²","Нагрев от 10 кВт/м²",
                r=>r.third<100,r=>r.third>=10000,
                (a,b)=>$"При потоке {b.third*.001:F1} кВт/м² обшивка имеет температуру {b.value:F1} К, внутренний слой — {b.aux:F1} К. По сравнению со слабым нагревом разница температур изменилась на {(b.value-b.aux)-(a.value-a.aux):+0.0;-0.0;0} К. Теплопроводность и теплоёмкость определяют задержку прогрева."),
            new Investigation(K.Sampler,"Суша и океан",16,
                "Собери две физические пробы из разных экспедиций. Для этого нужны две мягкие посадки на Элирии и целый K1.",
                "Возвращён грунт","Возвращена вода",
                r=>r.mode==SiteMode.Ground,r=>r.mode==SiteMode.Water,
                (a,b)=>$"Два контейнера вернулись с отметок {a.altitude:F1} и {b.altitude:F1} м. На суше уклон {a.third:F1}°. Плотность воды в расчёте плавучести {ProbeFlight.WaterDensity:N0} кг/м³. Образцы имеют разное происхождение, состав ещё не определён.")
        };
    }
}
