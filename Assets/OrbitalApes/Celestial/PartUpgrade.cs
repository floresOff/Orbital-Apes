using System;
using System.Collections.Generic;
using System.IO;
using K=OrbitalApes.Celestial.ModuleKind;
using Q=OrbitalApes.Celestial.Inquiry;

namespace OrbitalApes.Celestial
{
    // Stable flags in program format 6. The drawing holds only the fitted
    // option. Never infer the capabilities of a flying vehicle from a career.
    [Flags] public enum Kit { None=0, Recorder=1, Buffer=2, Composite=4 }

    public sealed class PartUpgrade
    {
        public readonly Kit Id;
        public readonly string Name,Goal,Effect;
        public readonly PartSpec Stock,Fitted;
        public readonly int TestCost,Surcharge;
        public readonly bool Precision;

        PartUpgrade(Kit id,K kind,string code,string label,string name,string goal,string effect,
            double mass,int test,int extra,bool precision)
        {
            Id=id;Name=name;Goal=goal;Effect=effect;TestCost=test;Surcharge=extra;Precision=precision;
            Stock=PartSpec.Get(kind);
            Fitted=new PartSpec(kind,code,label,Stock.Height,Stock.Radius,mass,Stock.Capacity,Stock.Seats,Stock.Engine);
        }

        static readonly PartUpgrade recorder=new(Kit.Recorder,K.FlightComputer,"C0-R","Память","Автономная запись",
            "Сравни две пробы M3 с перепадом от 2 км. Подойдут и выводы по гравитации, магнитному полю или размеру диска.",
            "96 записей вместо 24",106,1400,130,false);
        static readonly PartUpgrade buffer=new(Kit.Buffer,K.SolarStrip,"S3-B","Буфер","Энергия в тени",
            "Изучи два замера L1 у одного мира. Нужен открытый диск от 90 % и тень до 10 %.",
            "48 Вт·ч, площадь 0,98 м²",10.2,1900,190,true);
        static readonly PartUpgrade composite=new(Kit.Composite,K.Shield,"H1-R","Композит","Запас на вход",
            "D3 и T1 вместе. От 4 пар, перепад от 5 км в одном полёте. Для нагрева превысь две скорости звука в атмосфере.",
            "30 кг аблятора вместо 18",30,2600,260,true);

        public static IReadOnlyList<PartUpgrade> All {get;}=Array.AsReadOnly(new[]{recorder,buffer,composite});
        public static PartUpgrade For(K kind)=>kind switch
        {
            K.FlightComputer=>recorder,K.SolarStrip=>buffer,K.Shield=>composite,_=>null
        };
        public static PartUpgrade For(Kit key)=>key switch
        {
            Kit.Recorder=>recorder,Kit.Buffer=>buffer,Kit.Composite=>composite,_=>null
        };
        public bool Accepts(Q question)=>Id switch
        {
            Kit.Recorder=>question is Q.Density or Q.Uniform or Q.Gravity or Q.Field or Q.Disk,
            Kit.Buffer=>question==Q.Sunlight,
            Kit.Composite=>question==Q.ThermalLag,
            _=>false
        };

        // A measured negative result is still useful. Witnesses are fixed by
        // the archive's Test event, not by whatever data is in the latest flight.
        public Discovery Basis(ScienceKnowledgeGraph graph)
        {
            foreach(var d in graph.Journal)
                if(Accepts(d.Kind) && d.WitnessA!=null && d.WitnessB!=null)return d;
            return null;
        }
        public Discovery Next(ScienceKnowledgeGraph graph)
        {
            Discovery found=null;
            foreach(var node in graph.Programs)
            {
                if(node.Resolved || !(Accepts(node.Kind) || Id==Kit.Composite && node.Kind==Q.MaxLoads))continue;
                if(node.Ready)return node;
                found??=node;
            }
            return found;
        }

        internal string Key(Discovery d)=>Fitted.Code+"|"+d.Id+"|"+d.WitnessA.id+"|"+d.WitnessB.id;
        internal static Kit Receipt(in ProgramPayment bill,Kit installed)
        {
            var fields=bill.ticket?.Split('|');
            if(fields?.Length==4 && !string.IsNullOrEmpty(fields[1]) &&
                Guid.TryParseExact(fields[2],"N",out _) && Guid.TryParseExact(fields[3],"N",out _))
                foreach(var kit in All)
                    if(fields[0]==kit.Fitted.Code && bill.amount==-kit.TestCost && (installed&kit.Id)==0)
                        return installed|kit.Id;
            throw new InvalidDataException("Unknown, duplicate or unbalanced bench test");
        }
    }

    public sealed partial class SpaceProgram
    {
        public Kit Certified=>record.kits;
        public bool Qualified(Kit kit)=>kit!=Kit.None && (Certified&kit)==kit;
        public Kit Missing(in LaunchQuote invoice)=>invoice.Kits&~Certified;
        bool citationsValid=true;

        bool CheckCitations()
        {
            if(Certified==Kit.None)return true;
            var graph=fund.Archive.Graph;
            foreach(var kit in PartUpgrade.All)
            {
                if(!Qualified(kit.Id))continue;
                var d=kit.Basis(graph);
                if(d==null)return false;
                string proof=kit.Key(d);
                if(!record.book.Exists(p=>p.kind==AccountKind.Trial && p.ticket==proof))return false;
            }
            return true;
        }

        public bool Certify(BenchTrial trial)
        {
            if(trial==null || !trial.Passed || Qualified(trial.Part.Id) || !Ready ||
                trial.Part.TestCost>ConstructionBudget)return false;
            var kit=trial.Part;
            var verified=BenchTrial.Run(Fund.Archive.Graph,kit.Id,trial.Load);
            if(verified?.Passed!=true || trial.Citation!=verified.Citation)return false;
            var next=Begin();
            next.paid+=kit.TestCost;
            next.kits|=kit.Id;
            Append(next,new ProgramPayment{kind=AccountKind.Trial,amount=-kit.TestCost,ticket=verified.Citation,
                name=kit.Fitted.Code+"   "+kit.Name,launch=Launches});
            return Commit(next);
        }
    }
}
