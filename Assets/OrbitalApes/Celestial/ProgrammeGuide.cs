using System;
using System.Collections.Generic;
using Unity.Mathematics;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Bit positions are part of the save. Measurements refer to the paid
    // vehicle's primary, never the camera or a detached part being followed.
    [Flags] public enum FlightFeat
    {
        None=0,Ascent=1,Separation=2,High=4,Space=8,Orbit=16,Probe=32,
        Cargo=64,Platform=128,Recovered=256,Splash=512,Crew=1024,Spacewalk=2048,
        CrewReturn=4096,Lost=8192,Fieldwork=16384,LongOrbit=32768,Released=65536
    }

    [Serializable]
    public struct Expedition
    {
        public long launch;
        public FlightFeat feats;
        public int pilot;
        public Specialty skills,work;
        public bool dated;
        public long seconds;
        public string name;
        [UnityEngine.SerializeField] internal AscentLog profile;
        // A pre-log expedition can deserialize as an empty inline object.
        public AscentLog Log=>profile?.Pieces>0?profile:null;
        public double coastStart,coastPeriod;
        public bool Has(FlightFeat value)=>value!=0 && (feats&value)==value;

        internal FlightFeat Observe(ProbeFlight sim,bool outside)
        {
            double previous=coastStart,period=coastPeriod;
            coastStart=coastPeriod=0;
            var f=feats;
            if(sim?.Vehicle==null || Has(FlightFeat.Lost))return f;
            bool crew=sim.Vehicle.Crewed;
            if(crew && outside && (!sim.Motor.Released || sim.Recovery.Success))f|=FlightFeat.Fieldwork;
            if(sim.Wrecked || sim.Recovery.Hull.Failed)return f|FlightFeat.Lost;
            if(!sim.Motor.Released)return f;
            f|=FlightFeat.Released;
            var world=sim.System[sim.Launch.Primary];
            double radius=math.length(sim.Working.Position);
            double agl=radius-math.length(sim.Stand);
            if(agl>=100)f|=FlightFeat.Ascent;
            if(agl>=5000)f|=FlightFeat.High;
            for(int i=0;i<sim.StageIndex && (f&FlightFeat.Separation)==0;i++)
                if(!sim.Vehicle.Stages[i].ShellOnly)f|=FlightFeat.Separation;
            if(crew && (f&FlightFeat.Ascent)!=0)f|=FlightFeat.Crew;
            if(sim.Recovery.Success && sim.Recovery.Detached && (f&FlightFeat.Ascent)!=0)
            {
                f|=FlightFeat.Recovered;
                if(crew)f|=FlightFeat.CrewReturn;
                if(sim.Recovery.Water)f|=FlightFeat.Splash;
            }
            double top=world.Radius+new PlanetScienceProfile(world).GasTop;
            if(radius<top)return f;
            f|=FlightFeat.Space;
            if(crew && outside)f|=FlightFeat.Spacewalk;
            var orbit=sim.CurrentOrbit;
            // Going high once on a ballistic trajectory is not orbit.
            if(!(orbit.Periapsis>=top &&
                double.IsFinite(orbit.Period)))return f;
            f|=FlightFeat.Orbit;
            if(!Has(FlightFeat.LongOrbit) && sim.Motor.Spool==0 && !sim.Orders.Ignition)
            {
                if(period<=0 || sim.Elapsed<previous || Math.Abs(orbit.Period/period-1)>.01)
                {
                    previous=sim.Elapsed;
                    period=orbit.Period;
                }
                if(sim.Elapsed-previous>=period)f|=FlightFeat.LongOrbit;
                else {coastStart=previous;coastPeriod=period;}
            }
            if(Has(FlightFeat.Cargo) && (crew || Has(FlightFeat.Platform|FlightFeat.Probe)))return f;
            if(sim.IsSatellite && !crew)f|=FlightFeat.Probe;
            bool antenna=false,panel=false,science=false,recorder=false;
            for(int i=0;i<sim.Stack.Parts.Count;i++)
            {
                var part=sim.Stack.Parts[i];
                if(sim.Stack.Enclosed(part.id) || sim.Recovery.Detached && !sim.Stack.IsReturned(part))continue;
                switch(part.kind)
                {
                    case K.Whip:case K.Dish:case K.DeepDish:antenna=true;break;
                    case K.SolarStrip:case K.SolarTile:case K.SolarWing:panel=true;break;
                    case K.Recorder:recorder=true;break;
                    case >=K.Gravimeter and <=K.Observatory:case K.Spectrograph:science=true;break;
                }
            }
            if(science)f|=FlightFeat.Cargo;
            if(antenna && panel && recorder && science && !crew)f|=FlightFeat.Platform;
            return f;
        }
    }

    // These are predicates, not quest stages. A measurement can count for
    // more than one programme. Only orders filter evidence by acceptance.
    public enum Proof { Flight,Analysis,LocalLab,LocalOcean,Selena,Phobris,DoubleMoon,Inner,Giant,Ice,Signal }
    public enum Programme { Launch,Orbit,Planet,Moons,Planets,Crew,Infrastructure }

    public readonly struct Achievement
    {
        public readonly Programme Programme;
        public readonly string Id,Title,Hint;
        public readonly int Grant;
        public readonly FlightFeat Feat;
        public readonly Proof Proof;
        public Achievement(Programme programme,string id,string title,string hint,int grant,FlightFeat feat)
            :this(programme,id,title,hint,grant,Proof.Flight){Feat=feat;}
        public Achievement(Programme programme,string id,string title,string hint,int grant,Proof proof)
        {Programme=programme;Id=id;Title=title;Hint=hint;Grant=grant;Proof=proof;Feat=0;}
    }

    public static class ProgrammeGuide
    {
        public static string Title(Programme id)=>id switch
        {
            Programme.Launch=>"Первые запуски",Programme.Orbit=>"На орбите",Programme.Planet=>"Живая Элирия",
            Programme.Moons=>"Две луны",Programme.Planets=>"Дальние миры",
            Programme.Crew=>"Пилотируемые полёты",_=>"Инфраструктура"
        };

        public static string Icon(Programme id)=>id switch
        {
            Programme.Launch=>"Rocket",Programme.Orbit=>"Orbit",Programme.Planet=>"Globe",
            Programme.Moons=>"Telescope",Programme.Planets=>"Sparkles",
            Programme.Crew=>"UsersRound",_=>"Satellite"
        };

        public static readonly IReadOnlyList<Achievement> Goals=Array.AsReadOnly(new Achievement[]
        {
            new(Programme.Launch,"first","Отрыв","Поднимись на 100 м над стартом.",1200,FlightFeat.Ascent),
            new(Programme.Launch,"stage","Сброс массы","Отдели отработавшую ступень в полёте.",1400,FlightFeat.Separation),
            new(Programme.Launch,"space","За пределами воздуха","Выйди за границу атмосферы Элирии.",3500,FlightFeat.Space),

            new(Programme.Orbit,"orbit","Первая орбита","Подними перицентр замкнутой орбиты выше атмосферы.",8500,FlightFeat.Orbit),
            new(Programme.Orbit,"sat","Самостоятельный спутник","Оставь на орбите беспилотный блок без двигателя.",6000,FlightFeat.Probe),
            new(Programme.Orbit,"lap","Долгая вахта","Лети по орбите без тяги в течение одного периода.",5200,FlightFeat.LongOrbit),

            new(Programme.Planet,"lab","Первая работа","Разбери в архиве любое измерение на Элирии.",0,Proof.Analysis),
            new(Programme.Planet,"layers","Профиль атмосферы","Изучи давление или плотность в трёх слоях.",2200,Proof.LocalLab),
            new(Programme.Planet,"ocean","За береговой чертой","Исследуй пробу воды, вернув образец в Венец.",4700,Proof.LocalOcean),

            new(Programme.Moons,"selena","Вид на Селену","Выполни анализ снимка или замера Селены.",2400,Proof.Selena),
            new(Programme.Moons,"phobris","Ближний сосед","Изучи Фобрис через телескоп или по снимку.",2400,Proof.Phobris),
            new(Programme.Moons,"twins","Сравнить две луны","Получи и изучи наблюдения обеих лун.",3700,Proof.DoubleMoon),

            new(Programme.Planets,"neighbour","Ближайшие миры","Изучи Игнис, Весперу или Рубис на расстоянии.",2800,Proof.Inner),
            new(Programme.Planets,"giant","Облачные пояса","Проанализируй наблюдение Титанора или Кроноса.",3200,Proof.Giant),
            new(Programme.Planets,"ice","Холодный свет","Получи и изучи наблюдение Нереи или Нокса.",3800,Proof.Ice),

            new(Programme.Crew,"crew","Первый экипаж","Поднимись с пилотом на 100 м над стартом.",850,FlightFeat.Crew),
            new(Programme.Crew,"home","С возвращением","Верни пилота в целой капсуле после подъёма на 100 м.",2450,FlightFeat.CrewReturn),
            new(Programme.Crew,"eva","За бортом","Покинь кабину за пределами атмосферы.",3900,FlightFeat.Spacewalk),

            new(Programme.Infrastructure,"link","Первый сеанс","Доставь замер с высоты от 5 км над уровнем моря.",1250,Proof.Signal),
            new(Programme.Infrastructure,"cargo","Орбитальная лаборатория","Выведи на орбиту открытый научный прибор.",3800,FlightFeat.Cargo),
            new(Programme.Infrastructure,"platform","Автономная станция","Без пилота выведи на орбиту прибор, антенну, панель и регистратор без обтекателя.",6200,FlightFeat.Platform)
        });
    }
}
