using System;
using System.Linq;
using K=OrbitalApes.Celestial.ModuleKind;
using D=OrbitalApes.Celestial.Discipline;
using Q=OrbitalApes.Celestial.Inquiry;
using E=OrbitalApes.Celestial.EngineeringCapability;

namespace OrbitalApes.Celestial
{
    // Statements and predicates have no special cases for particular planets.
    public static class ScienceDefinitions
    {
        internal static Inquiry[] Leads(ScienceReading r)=>r.kind switch
        {
            K.Densimeter when r.value>0=>new[]{Q.Density,Q.Uniform},
            K.Radiometer when Evidence.ValidFlux(r)=>new[]{Q.Sunlight},
            K.Gravimeter when r.aux>0=>new[]{Q.Gravity},
            K.Telescope when r.range>0=>new[]{Q.Disk},
            K.Sampler when r.surveyed=>new[]{Q.Sample},
            K.Magnetometer when r.model==PlanetScienceProfile.Model=>new[]{Q.Field},
            _=>Array.Empty<Q>()
        };

        internal static (D,string,string,string,E) Describe(Q kind,ScienceReading r)=>kind switch
        {
            Q.Sunlight=>(D.Physics|D.Engineering,"Запас на затмение",
                "Хватит ли энергии ленты S3 за десять минут света на работу A9 на свету и ещё двадцать минут в тени?",
                "Изучи два замера L1 у одного мира. Видимость диска до 10 % и от 90 %. Идеальная ориентация и внешний накопитель.",0),
            Q.MaxLoads=>(D.Engineering|D.Physics,"Пики нагрузок",
                "Совпадут ли в одном отсчёте максимальный скоростной напор и максимальный тепловой поток?",
                "Изучи D3 и T1 одного полёта. От 4 синхронных пар, перепад от 5 км и нагрев в газе на скорости свыше 2 М.",0),
            Q.ThermalLag=>(D.Physics|D.Engineering,"Тепловая инерция",
                "Приходится ли пик температуры обшивки на более позднюю пробу, чем максимум потока?",
                "Проверь те же пары D3 и T1. Сравнение ограничено точностью шага съёмки.",0),
            Q.Density=>(D.Physics|D.Planetology,"Воздух по высоте",
                "Верхняя проба менее плотная, чем нижняя?","Сними профиль при наборе высоты. Разнеси замеры хотя бы на 2 км.",0),
            Q.Uniform=>(D.Physics,"Однородная оболочка",
                "Достаточно ли одной плотности для расчёта всего слоя с точностью 5 %?","Сопоставь плотность в двух точках с перепадом от 2 км.",0),
            Q.RepeatProfile=>(D.Planetology|D.Computing,"Контрольный рейс",
                "Сработает ли сохранённый прогноз плотности на другом аппарате с ошибкой до 20 %?",
                "Новый запуск с M3. Изучи минимум три разных слоя внутри диапазона прогноза. У каждой высоты учитывается первый замер в километровом слое.",0),
            Q.Scale=>(D.Planetology|D.Computing,"Высота спада",
                "Предскажет ли одна экспонента плотность в промежуточных слоях с ошибкой до 20 %?",
                "Нужны три километровых слоя с общим перепадом не менее 5 км.",0),
            Q.Layers=>(D.Computing|D.Planetology,"Послойная модель",
                "Снизится ли максимальная ошибка до 20 %, если оценивать спад между соседними опорными слоями?",
                "Сними пять слоёв или больше. Каждая вторая точка останется для независимой проверки.",0),
            Q.Gas=>(D.Chemistry|D.Physics,"Газовая постоянная",
                "Сохраняется ли отношение давления к произведению плотности и температуры в пределах 2 %?",
                "Сравни три слоя. M3 записывает все три величины одновременно.",0),
            Q.Habitat=>(D.Biology|D.Chemistry,"Тепловое окно",
                "Есть ли в пробах среда с 273–310 К и давлением от 60 кПа? Это поиск условий, а не жизни.",
                "Проверь нижние 500 м и слой выше 2 км. Химический состав пока неизвестен.",0),
            Q.Gravity=>(D.Physics|D.Astronomy,"Поле тяготения",
                "Сохраняется ли произведение g на квадрат расстояния до центра с точностью 1 %?",
                "Отнеси вторую точку минимум на 30 км выше первой.",0),
            Q.Disk=>(D.Astronomy,"Переменный диск",
                "Растёт ли угловой диаметр при сближении с целью?",
                "Одна цель в двух ракурсах. Разница дальности от 0,5 %. Следи за горизонтом.",0),
            Q.Diameter=>(D.Astronomy|D.Computing,"Истинный радиус",
                "Дают ли независимые угловые замеры один радиус с разбросом до 1 %?",
                "Запиши три разные дальности с общим изменением не менее 1 %.",0),
            Q.Sample when r.mode==SiteMode.Water=>(D.Geology|D.Physics,"Проба воды",
                "Какова масса литра возвращённой воды в модели плавучести?",
                "Мягко приводнись, отбери воду и верни контейнер K1 целиком. Паспорт не заменяет материал.",0),
            Q.Sample=>(D.Geology|D.Planetology,"Сито · тестовая проба",
                "Превышает ли мелкая фракция половину условной пробы? Тестовая модель по уклону участка.",
                "Мягко сядь на грунт. Отбери и верни целый K1. Реальной минералогии пока нет.",0),
            Q.Transect=>(D.Geology|D.Planetology,"Второй участок",
                "Меняется ли отметка или глубина более чем на 5 м между участками?",
                "Верни тот же тип материала из второй ячейки 5° × 5°. Для воды нужна известная глубина.",0),
            Q.Field=>(D.Physics|D.Planetology,"Карта поля · тест",
                "Меняется ли величина тестового поля от сектора к сектору более чем на 1 %?",
                "Вся орбита в пределах 90–450 км. Три сектора по 30°. Выключи передачу и держи ориентацию 3 с.",0),
            Q.Polarity=>(D.Planetology|D.Physics,"Два полюса · тест",
                "Меняет ли радиальная компонента тестового поля знак на протяжении витка?",
                "Собери пригодные замеры хотя бы в шести долготных секторах.",0),
            Q.Telemetry=>(D.Engineering|D.Computing,"Пакетная передача",
                "Сэкономит ли укрупнение пакетов не менее 10 % времени передачи?",
                "Стенд A2. Сравни исходный и компактный протокол на принятой серии.",E.PacketCoding),
            Q.Economy=>(D.Engineering|D.Physics,"Питание передатчика",
                "Хватит ли экономичного режима, чтобы сберечь 10 % энергии на двух сериях?",
                "Стенд A9. Совместное испытание двух методик с разными приборами.",E.LowPower),
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };

        static double Relative(Evidence e)=>e.Low==null?0:e.Span/e.Low.range;

        internal static bool Ready(Discovery d)
        {
            var e=d.Source;
            if(e.Low==null)return false;
            return d.Kind switch
            {
                Q.Density or Q.Uniform=>e.Span>=2000,
                Q.Sunlight=>e.Low.third<=10 && e.High.third>=90,
                Q.Scale=>e.Span>=5000 && e.Coverage>=3,
                Q.Layers=>e.Coverage>=5,
                Q.RepeatProfile=>d.Forecast.Count>=3,
                Q.Gas=>e.Coverage>=3,
                Q.Habitat=>e.Low.altitude<=500 && e.High.altitude>=2000,
                Q.Gravity=>e.Span>=30000,
                Q.Disk=>Relative(e)>=.005,
                Q.Diameter=>Relative(e)>=.01 && e.Coverage>=3,
                Q.MaxLoads or Q.ThermalLag=>d.CurrentPass?.Ready==true,
                Q.Sample=>e.Material,
                Q.Transect=>Pair(e,out _,out _),
                Q.Field=>e.Coverage>=3,
                Q.Polarity=>e.Coverage>=6,
                Q.Telemetry=>e.Coverage>=2,
                Q.Economy=>d.Other!=null && e.Coverage>=2 && d.Other.Source.Coverage>=2,
                _=>false
            };
        }

        // Leave every other altitude bin out of the fit. Compare a single
        // log-linear profile to piecewise interpolation on exactly the same holdouts.
        static (bool,string) Fit(Evidence e,bool segmented)
        {
            var samples=e.Samples.OrderBy(r=>r.altitude).ToArray();
            double worst=-1,height=0;
            int tested=0;
            for(int i=1;i<samples.Length-1;i+=2)
            {
                var a=segmented?samples[i-1]:samples[0];
                var b=segmented?samples[i+1]:samples[samples.Length-1];
                var point=samples[i];
                double predicted=DensityForecast.Between(a,b,point.altitude);
                double error=Math.Abs(predicted/point.value-1);
                if(error>worst){worst=error;height=point.altitude;}
                tested++;
            }
            double scale=e.Span/Math.Log(e.Low.value/e.High.value);
            string basis=scale>0 && double.IsFinite(scale)?$"Средняя высота спада {scale:F0} м. ":"";
            return (tested>0 && worst<=.2,basis+$"Контрольных точек — {tested}. Макс. ошибка {worst:P1} на {height/1000:F2} км. Допуск 20 %.");
        }

        internal static bool Pair(Evidence e,out ScienceReading first,out ScienceReading last)
        {
            first=last=null;
            foreach(var r in e.Samples)
            {
                if(r.mode==SiteMode.Water && r.waterDepth<0)continue;
                if(first==null){first=r;continue;}
                last=r;
                return true;
            }
            return false;
        }

        internal static string Progress(Discovery d)
        {
            var e=d.Source;
            if(d.Forecast is { } model)
                return $"Контроль   {model.Count} сл.    /    {model.Bottom.altitude/1000:F2}–{model.Top.altitude/1000:F2} км";
            if(d.Partner.HasValue)
            {
                var pass=d.CurrentPass;
                if(pass==null || pass.Pairs==0)return "D3 + T1   /   запусти совместную серию в полёте";
                string row=$"Пар   {pass.Pairs}    /    перепад {pass.AltitudeSpan/1000:F2} км";
                if(pass.Heat.third<=0)return row+"    /    нет нагрева, нужна скорость > 2 М";
                if(pass.Pressure.value<=0)return row+"    /    нет скоростного напора";
                return row+$"    /    пик {pass.Heat.third/1000:N2} кВт/м²";
            }
            if(e.First.Physical && !e.Material)return "Нужна доставленная и изученная проба";
            if(e.Analyzed==0)return $"Получено {e.Received}   /   нужен анализ";
            return e.First.kind switch
            {
                K.Magnetometer=>$"Секторы   {e.Coverage} из 12   /   изоляция от 75 %",
                K.Radiometer when e.Low!=null=>$"Видимость диска   {e.Low.third:F1}–{e.High.third:F1} %",
                K.Telescope=>$"Дальности   {e.Coverage}   /   Δ {Relative(e):P2}",
                K.Sampler=>$"Районы отбора   {e.Coverage}",
                _=>$"Слои   {e.Coverage}    /    перепад {e.Span/1000:F2} км"
            };
        }

        static double DiskRadius(ScienceReading r)=>r.range*Math.Sin(r.value*Math.PI/360);
        static double Spread(double a,double b)=>Math.Abs(a-b)/Math.Max(1e-20,Math.Max(a,b));
        static double Level(ScienceReading r)=>r.mode==SiteMode.Water?r.waterDepth:r.aux;

        internal static (bool,string) Test(Discovery d)
        {
            var e=d.Source;
            var a=e.Low;
            var b=e.High;
            double lo=double.MaxValue,hi=double.MinValue;
            void Add(double x){lo=Math.Min(lo,x);hi=Math.Max(hi,x);}
            switch(d.Kind)
            {
                case Q.MaxLoads:
                case Q.ThermalLag:
                    var (left,right)=d.Witnesses();
                    double delta=(double)(right.Instant.Total-left.Instant.Total);
                    if(d.Kind==Q.MaxLoads)
                        return (delta==0,$"Напор {left.value/1000:F1} кПа на {left.altitude/1000:F1} км. Поток {right.third/1000:F1} кВт/м² на {right.altitude/1000:F1} км. Разность времён пиков {delta:+0.0;-0.0;0} с.");
                    return (delta>0,$"Обшивка достигла {right.value:F1} К. Сдвиг относительно пика теплового потока {delta:+0.0;-0.0;0} с. Это максимумы среди отсчётов.");
                case Q.Sunlight:
                    double net=BenchTrial.Surplus(b.value,a.value);
                    return (net>=0,$"На свету {b.value:F1} Вт/м², в тени {a.value:F1} Вт/м². Баланс цикла {net:+0.00;-0.00;0} Вт·ч. Встроенного запаса у обычной S3 нет.");
                case Q.Density:
                    return (a.value>b.value,$"На высотах {a.altitude:F0} и {b.altitude:F0} м плотности составили {a.value:G4} и {b.value:G4} кг/м³. Вывод ограничен этим интервалом.");
                case Q.Uniform:
                    return (Spread(a.value,b.value)<=.05,$"Между краями профиля отличие {Spread(a.value,b.value):P1} при допуске 5 %.");
                case Q.Scale:
                case Q.Layers:
                    return Fit(e,d.Kind==Q.Layers);
                case Q.RepeatProfile:
                    var fit=d.Forecast;
                    var probe=fit.Worst;
                    return (fit.MaximumError<=.2,$"Макс. ошибка {fit.MaximumError:P1} на {probe.altitude/1000:F2} км. Прогноз {fit.Predict(probe.altitude):G4} кг/м³, M3 измерил {probe.value:G4} кг/м³. Допуск 20 %.");
                case Q.Gas:
                    foreach(var r in e.Samples)Add(r.aux/(r.value*r.third));
                    return (Spread(lo,hi)<=.02,$"Удельная газовая постоянная {lo:F2}–{hi:F2} Дж/(кг·К). Эти измерения не разделяют компоненты смеси.");
                case Q.Habitat:
                    foreach(var r in e.Samples)
                        if(r.third>=273 && r.third<=310 && r.aux>=60000)
                            return (true,$"На высоте {r.altitude:F0} м получены {r.third:F1} К и {r.aux/1000:F1} кПа. Сведений о наличии жизни нет.");
                    return (false,"Ни одна изученная проба не попала в заданное окно. За его пределами условия не проверены.");
                case Q.Gravity:
                    foreach(var r in e.Samples)Add(r.value*r.aux*r.aux);
                    return (Spread(lo,hi)<=.01,$"По крайним оценкам μ от {lo:G5} до {hi:G5} м³/с². Разброс {Spread(lo,hi):P3}.");
                case Q.Disk:
                    return (a.value>b.value,$"При сближении с {b.range/1000:G5} до {a.range/1000:G5} км диск изменился с {b.value:G5}° до {a.value:G5}°.");
                case Q.Diameter:
                    foreach(var r in e.Samples)Add(DiskRadius(r));
                    return (Spread(lo,hi)<=.01,$"Радиус по дальности и половине угла от {lo/1000:G6} до {hi/1000:G6} км. Предполагаем сферу.");
                case Q.Sample:
                    if(a.mode==SiteMode.Water)return (true,$"По модели плавучести масса литра {ProbeFlight.WaterDensity*.001:F3} кг. Солёность и состав не определены.");
                    double coarse=PlanetScienceProfile.TestCoarsePercent(a);
                    return (coarse<50,$"Тестовое сито v1 при уклоне {a.third:F1}° даёт {100-coarse:F1} % мелкой фракции. Это учебная проба.");
                case Q.Transect:
                    Pair(e,out var x,out var y);
                    return (Math.Abs(Level(x)-Level(y))>5,$"В двух районах значения {Level(x):F1} и {Level(y):F1} м. Сравнение относится только к этим точкам.");
                case Q.Field:
                    var (weak,strong)=d.Witnesses();
                    double lower=strong.value-strong.ErrorBand,upper=weak.value+weak.ErrorBand;
                    return (lower>upper*1.01,$"Тестовый диполь. От {weak.value:F2} ± {weak.ErrorBand:F2} до {strong.value:F2} ± {strong.ErrorBand:F2} мкТл. Учтён допуск B0. Высота тоже влияет на поле.");
                case Q.Polarity:
                    var (inward,outward)=d.Witnesses();
                    return (inward.aux+inward.ErrorBand<0 && outward.aux-outward.ErrorBand>0,
                        $"Радиальное поле от {inward.aux:F2} до {outward.aux:F2} мкТл. Проверен знак с учётом допуска прибора.");
                case Q.Telemetry:
                case Q.Economy:
                    return RadioEngineering.Trial(d);
                default:throw new ArgumentOutOfRangeException();
            }
        }
    }
}
