using System;
using System.Collections.Generic;
using K=OrbitalApes.Celestial.ModuleKind;
using Q=OrbitalApes.Celestial.Inquiry;

namespace OrbitalApes.Celestial
{
    // One deterministic read of the agency. No timers, random refresh, world
    // queries behind the player's back or hidden contract acceptance.
    public static class MissionOpportunitySystem
    {
        public static IReadOnlyList<ContractTerms> Evaluate(SpaceProgram agency)
        {
            var fund=agency.Fund;
            var archive=fund.Archive;
            var graph=archive.Graph;
            var candidates=new List<(int rank,ContractTerms terms)>();
            var researched=archive.Results;
            bool launched=agency.Achieved("first"),orbital=agency.Achieved("orbit");
            bool affordable=agency.Balance>=SpaceProgram.Reserve;
            bool lastLoss=agency.Current.Has(FlightFeat.Lost);
            bool Equipment(K k)=>agency.EquipmentAvailable(k);
            bool canObserve=Equipment(K.Telescope) || Equipment(K.Observatory) || Equipment(K.Reflector);
            void Offer(ContractTerms terms,int rank,string reason=null)
            {
                if(!agency.Offered(terms.id))return;
                if(terms.Research && !terms.Question && !Equipment(terms.instrument) &&
                   (string.IsNullOrEmpty(terms.target) || !canObserve))return;
                terms.reason=reason;
                candidates.Add((rank,terms));
            }

            // The archive supplies the question, progress, verdict and evidence.
            // Avoid financing a row of near-identical tests on the same packet.
            var choices=new Dictionary<string,(int rank,Discovery node)>();
            foreach(var d in graph.Programs)
            {
                if(d.Resolved || d.Source.First.body!=PlanetScienceProfile.Home)continue;
                var source=d.Source.First;
                if(!d.Ready && (!Equipment(source.kind) || d.Partner is K other && !Equipment(other)))continue;
                if(!agency.Offered("review/"+d.Id))continue;
                string family=d.Grants!=0?"engineering":ScienceKnowledgeGraph.Key(source);
                int rank=(graph.Active==d?520:0)+(d.Ready?390:d.Parent!=null?330:300);
                if(!choices.TryGetValue(family,out var prev) || prev.rank<rank)
                    choices[family]=(rank,d);
            }
            foreach(var item in choices.Values)
            {
                var d=item.node;
                var r=d.Source.First;
                string what=PartSpec.Get(r.kind).Code+(d.Partner is K partner?" + "+PartSpec.Get(partner).Code:"");
                string subject=d.Subject;
                if(string.IsNullOrWhiteSpace(subject))subject="Элирия";
                int grant=d.Kind switch
                {
                    Q.Telemetry or Q.Economy=>1800,
                    Q.MaxLoads or Q.ThermalLag or Q.Layers=>4200,
                    Q.Sunlight=>3100,
                    Q.Transect or Q.Polarity or Q.RepeatProfile=>5600,
                    Q.Gravity or Q.Field or Q.Diameter or Q.Sample=>3800,
                    Q.Scale or Q.Gas or Q.Habitat=>3000,
                    _=>2200
                };
                var terms=ContractTerms.Delivery("review/"+d.Id,d.Title,
                    d.Grants!=0?"Инженерный фонд":"Академия   /   "+subject,
                    d.Grants!=0?"Wrench":r.kind==K.Magnetometer?"Magnet":r.kind==K.Telescope?"Telescope":"Microscope",
                    d.Ready?"Данные собраны. Проведи проверку в лаборатории. Любой научный вывод засчитывается.":
                    what+"   ·   "+d.Conditions,r.kind,grant,grant/2);
                terms.question=d.Id;
                terms.target=r.target;
                terms.extra="Изучи ещё один подходящий замер из другого рейса с тем же прибором.";
                string from=d.Parent!=null?"После работы «"+d.Parent.Title+"»":what+"   ·   "+subject;
                Offer(terms,item.rank,from+"    /    "+d.Progress);
            }

            // Keep a mix of quick recoveries, observations and large expeditions.
            // Advanced work can be done without ever signing an earlier order.
            foreach(var job in FoundingContracts.Notices)
            {
                switch(job.id)
                {
                    case "climb":Offer(job,lastLoss?284:220);break;
                    case "baro":Offer(job,!affordable || lastLoss?290:210);break;
                    case "cut":if(Equipment(K.Decoupler))Offer(job,175);break;
                    case "return":Offer(job,launched?208:166);break;
                    case "rider":Offer(job,launched?184:152);break;
                    case "orbit":if((launched || agency.Achieved("space")) && Equipment(K.Decoupler))Offer(job,219);break;
                    case "freight":if(launched && Equipment(K.Gravimeter))Offer(job,196);break;
                    case "node":
                        if(orbital && Equipment(K.Recorder) && Equipment(K.FlightComputer) &&
                            Equipment(K.SolarTile) && Equipment(K.Whip))Offer(job,221);
                        break;
                }
            }

            if(agency.Built(GroundService.Training))
                Offer(ContractTerms.Flight("school","Зачётный полёт","Лётная школа","UsersRound",
                    "Подними экипаж на 5 км над стартом и мягко верни капсулу в том же рейсе.",
                    FlightFeat.CrewReturn|FlightFeat.High,4500,"Заверши полёт приводнением.",FlightFeat.Splash,1850),
                    299,"Школа открылась. Проверим полёт с нагрузкой и возвращение экипажа.");
            if(agency.Built(GroundService.Control) && Equipment(K.Barometer))
                Offer(ContractTerms.Delivery("profile","Высотное давление","Служба прогноза","Pressure",
                    "Доставь показание барометра M1 с высоты от 12 км. Подойдёт и ручной замер.",
                    K.Barometer,3100,1200,12000),269,"Из управления полётами можно включить съёмку каждого слоя воздуха.");

            if(researched.Observed(K.Barometer) && !researched.Observed(K.Densimeter))
                Offer(ContractTerms.Delivery("airmass","Вес воздуха","Метеослужба Тарры","Haze",
                    "Доставь новое показание плотномера M3. Можно начать у самой площадки.",
                    K.Densimeter,1450,650),258,"Уже есть давление. Теперь можно сравнить его с плотностью газа.");
            if(researched.Observed(K.Densimeter) && launched && !researched.Observed(K.ImpactProbe))
                Offer(ContractTerms.Delivery("gust","Набегающий поток","Группа аэродинамики","Wind",
                    "Запиши скоростной напор D3 выше 5 км и доставь показание в Венец.",
                    K.ImpactProbe,2400,1050,5000),230,"Плотномер показал среду вокруг ракеты. Насколько велик напор в движении?");
            if(agency.Achieved("space") && !researched.Observed(K.VacuumGauge))
                Offer(ContractTerms.Delivery("thin","Граница разрежения","Орбитальная служба","Gauge",
                    "Передай или верни показание вакуумметра с высоты от 90 км.",
                    K.VacuumGauge,3500,1200,90000),239,"Твой аппарат уже достиг верхней границы атмосферы.");
            if(agency.Achieved("home") && !researched.Observed(K.Sampler))
                Offer(ContractTerms.Delivery("sample","Материал с места посадки","Полевой институт","SampleCanister",
                    "Верни физическую пробу воды или грунта после мягкой посадки. Одной передачи паспорта мало.",
                    K.Sampler,3600,1500),254,"Есть опыт возвращения капсулы. Подойдут контейнер K1 или сбор пробы снаружи.");

            if(canObserve && (launched || researched.Observed(K.Telescope)))
            {
                void Observe(string id,string name,int rank,int pay,string reason)
                {
                    if(researched.Visited(id))return;
                    Offer(ContractTerms.Delivery("sky/"+id,"В объективе   ·   "+name,"Обсерватория","Telescope",
                        "Доставь снимок с распознанной целью или замер диаметра. Цель — "+name+".",
                        K.Telescope,pay,pay/3,0,id),rank,reason);
                }
                Observe("phobris","Фобрис",218,2600,"Ближайшая луна. Дождись, пока она появится над горизонтом.");
                Observe("selena","Селена",researched.Visited("phobris")?255:174,2800,
                    researched.Visited("phobris")?"В архиве уже есть Фобрис. Сравни обе луны.":"Для первого наблюдения хватит астрокамеры O1.");
                if(researched.Visited("selena") || researched.Visited("phobris") || orbital)
                {
                    string[] targets={"vespera","rubis","ignis","titanor","kronos","nerea","nox"};
                    string[] names={"Веспера","Рубис","Игнис","Титанор","Кронос","Нерея","Нокс"};
                    // Offer a single missing neighbour. Already observed worlds
                    // are skipped, even if they were studied without an order.
                    for(int i=0;i<targets.Length;i++)
                    {
                        if(researched.Visited(targets[i]) || !agency.Offered("sky/"+targets[i]))continue;
                        Observe(targets[i],names[i],201,3300+i*300,"Пробел в архиве наблюдений. Можно измерить диск через O1 с орбиты Элирии.");
                        break;
                    }
                }
            }

            void Mapping(K k,int count,int reward,int rank,string title,string hint)
            {
                if(!Equipment(k) || fund.Coverage(PlanetScienceProfile.Home,k)>SurveyGrid.Count-count)return;
                string unit=PartSpec.Get(k).Code;
                var t=ContractTerms.Delivery("scan/"+unit+"/"+count,title,"Картографическая служба","Scan",
                    "Открой новые секторы Элирии прибором "+unit+". Нужно "+count+". Маршрут и высоту выбери сам.",
                    k,reward,reward/2);
                t.sectors=count;
                t.extra="Изучи все "+count+" первых записей, которые открыли эти секторы.";
                Offer(t,rank,hint+" Можно включить автосъёмку новых районов.");
            }
            if(orbital)
            {
                Mapping(K.Radar,3,4800,256,"Первые контуры","Высота радара до 250 км.");
                if(graph.Capabilities.HasFlag(EngineeringCapability.PacketCoding))
                    Mapping(K.Gravimeter,8,7100,268,"Полоса тяготения","Новый протокол ускорит передачу.");
                if(graph.Capabilities.HasFlag(EngineeringCapability.LowPower))
                    Mapping(K.Radiometer,12,8400,269,"Маршрут света","Передатчик теперь экономнее.");
            }

            candidates.Sort((a,b)=>a.rank!=b.rank?b.rank.CompareTo(a.rank):string.CompareOrdinal(a.terms.id,b.terms.id));
            var board=new List<ContractTerms>(candidates.Count);
            foreach(var pair in candidates)board.Add(pair.terms);
            return board.AsReadOnly();
        }
    }
}
