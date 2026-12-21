using System;
using System.Collections.Generic;
using System.IO;
using K=OrbitalApes.Celestial.ModuleKind;
using G=OrbitalApes.Celestial.GroundService;

namespace OrbitalApes.Celestial
{
    // One bit per installed facility, not a series of invisible levels. These
    // values and project keys are stable across save versions.
    [Flags] public enum GroundService
    {
        None=0,Assembly=1,Pad=2,Production=4,Tracking=8,Science=16,Control=32,Training=64
    }

    public readonly struct PortProject
    {
        public readonly G Service;
        public readonly int Site,Cost;
        public readonly string Id,Title,Name,Icon,Before,After,Use;

        PortProject(G key,int site,int cost,string id,string title,string name,string icon,
            string before,string after,string use)
        {
            Service=key;Site=site;Cost=cost;Id=id;Title=title;Name=name;
            Icon=icon;Before=before;After=after;Use=use;
        }

        public const int BaseParts=40,BaseHeight=26,BaseMass=32000;
        public static readonly IReadOnlyList<PortProject> All=Array.AsReadOnly(new[]
        {
            new PortProject(G.Assembly,0,6800,"bay","Сборочный цех","Высотный кран","Warehouse",
                "До 40 деталей и 26 м по высоте","Сняты ограничения цеха на высоту и число деталей",
                "Собирай длинные ступени, сложные связки и исследовательские станции. Прочность площадки проверяется отдельно."),
            new PortProject(G.Pad,5,8800,"pad","Стартовая А","Тяжёлый старт","Rocket",
                "Стартовая масса до 32 т","Площадка принимает тяжёлые аппараты",
                "Добавь боковые ускорители или больше топлива. Например, для готового тяжёлого носителя нужна усиленная площадка."),
            new PortProject(G.Production,3,6400,"mill","Производство","Точная сборка","Wrench",
                "Серийные детали и приборы","Осевой телескоп, спектрограф и дальняя антенна",
                "Выпускай исследованные приборы и доработки S3-B, H1-R. Как открыть конструкции, видно в дереве технологий."),
            new PortProject(G.Tracking,1,5800,"array","Центр связи","Антенное поле","SatelliteDish",
                "Штыревая антенна до 8 тыс. км","Штыревая антенна до 16 тыс. км",
                "Дальность всех передатчиков удваивается. Планировщик связи и борт учитывают наземный приёмник. Планета по-прежнему перекрывает сигнал."),
            new PortProject(G.Science,2,4600,"lab","Научный центр","Линия обработки","FlaskConical",
                "Разбор по отдельным приборам и сериям","Общая обработка до 512 записей за раз",
                "Запускай обработку телеметрии сразу из нескольких рейсов. Снимки, образцы и решения по гипотезам остаются у исследователя."),
            new PortProject(G.Control,4,4900,"range","Управление полётом","Профиль атмосферы","RadioTower",
                "Ручной замер и съёмка по времени","По одному замеру в каждом слое воздуха",
                "Включи профиль и установи M1 или M3. Автоматика измерит давление и плотность на новых высотах. Для передачи включи очередь на борту."),
            new PortProject(G.Training,3,4200,"school","Подготовка экипажа","Лётная школа","UsersRound",
                "Найм и назначение без дополнительных курсов","Новые специальности для участников полётов",
                "После подъёма на 100 м доступен первый курс. После мягкого возвращения или выхода в космос — второй. Доступен и зачётный полёт.")
        });

        public static PortProject Get(G service)
        {
            foreach(var p in All)if(p.Service==service)return p;
            throw new ArgumentOutOfRangeException(nameof(service));
        }

        public static bool Precision(K k)=>k is K.Observatory or K.Spectrograph or K.DeepDish;
        internal static G Receipt(ProgramPayment bill,G installed)
        {
            foreach(var p in All)
                if(bill.ticket==p.Id && bill.amount==-p.Cost && (installed&p.Service)==0)
                    return installed|p.Service;
            throw new InvalidDataException("Unknown, duplicate or unbalanced capital project");
        }
    }

    public sealed partial class SpaceProgram
    {
        public G Facilities=>record.facilities;
        public bool Built(G key)=>key!=G.None && (Facilities&key)==key;
        public int Installed
        {
            get {int count=0;foreach(var site in PortProject.All)if(Built(site.Service))count++;return count;}
        }

        // Building purchases may not be financed by emergency launch grants.
        public long ConstructionBudget=>Math.Max(0,Balance-Reserve);
        public bool Upgrade(G key)
        {
            if(!Ready || key==G.None || Built(key))return false;
            foreach(var project in PortProject.All)
            {
                if(key!=project.Service)continue;
                if(project.Cost>ConstructionBudget)return false;
                var next=Begin();
                next.paid+=project.Cost;
                next.facilities|=key;
                Append(next,new ProgramPayment{kind=AccountKind.Facility,amount=-project.Cost,
                    ticket=project.Id,name=project.Name,launch=Launches});
                return Commit(next);
            }
            return false;
        }

        public bool Profiling=>record.profile;
        public bool SetProfiling(bool enabled)
        {
            if(!Ready || !Built(G.Control) || enabled==Profiling)return false;
            var next=Begin();
            next.profile=enabled;
            return Commit(next);
        }

        public G Needs(in LaunchQuote invoice)
        {
            G need=G.None;
            if(invoice.Parts>PortProject.BaseParts || invoice.Height>PortProject.BaseHeight+.0001)
                need|=G.Assembly;
            if(invoice.Mass>PortProject.BaseMass+.001)need|=G.Pad;
            if(invoice.Precision)need|=G.Production;
            return need&~Facilities;
        }

        public bool EquipmentAvailable(K kind)=>Technology.Known(kind) &&
            PartSpec.Get(kind).Kind==kind && (!PortProject.Precision(kind) || Built(G.Production));

        public int ProcessTelemetry()=>Ready && Built(G.Science)?Fund.Archive.StudyTelemetry():0;

        void ApplyServices()
        {
            if(fund==null)return;
            fund.Archive.Station=Facilities;
            fund.Archive.Profile=Profiling;
        }
    }
}
