using System;
using System.Linq;

namespace OrbitalApes.Celestial
{
    public sealed partial class VehicleWorkshop
    {
        public void SetAutomation(bool enabled)
        {
            var d=Drawing.Copy();
            var active=Drawing.LaunchStack();
            foreach(var p in d.parts)if(StageSequence.IsCut(p) && active.Find(p.id)!=null)p.automatic=enabled;
            Replace(d,Selected);
        }

        // Recreate a deterministic launch order without changing hardware.
        // Leave axial ignitions above their separators. Only share fuel
        // through a radial mount explicitly configured for that purpose.
        static int IgnitionRow(StageSequence defaults,VehiclePart p,bool concurrent)
        {
            int row=defaults.At(p.id);
            return p.Spec.Motor && concurrent && row>0 &&
                   defaults[row].Any(q=>q.kind==ModuleKind.Radial)?row-1:row;
        }

        public enum Pattern { Structure, Sequential, Parallel, Transfer, Custom }
        public Pattern LaunchPattern()
        {
            if(Drawing.sequenceSize==0)return Pattern.Structure;
            var defaults=new StageSequence(Drawing,true);
            if(defaults.Count!=Drawing.sequenceSize)return Pattern.Custom;
            bool serial=true,parallel=true,open=true,closed=true;
            foreach(var p in Drawing.LaunchStack().parts)
            {
                if(!StageSequence.Commandable(p))continue;
                serial&=p.command-1==defaults.At(p.id);
                parallel&=p.command-1==IgnitionRow(defaults,p,true);
                if(p.kind==ModuleKind.Radial){open&=!p.isolated;closed&=p.isolated;}
            }
            if(serial && closed)return Pattern.Sequential;
            if(parallel && open)return Pattern.Transfer;
            if(parallel && closed)return Pattern.Parallel;
            return Pattern.Custom;
        }

        public void LaunchOrder(bool concurrent,bool transfer)
        {
            var d=Drawing.Copy();
            var defaults=new StageSequence(d,true);
            d.version=2;d.sequenceSize=defaults.Count;
            foreach(var p in d.parts)
            {
                if(!StageSequence.Commandable(p))continue;
                if(defaults.At(p.id)<0){p.command=0;continue;}
                int row=IgnitionRow(defaults,p,concurrent);
                if(p.kind==ModuleKind.Radial)p.isolated=!transfer;
                p.command=row+1;
            }
            Replace(d,Selected);
        }

        // Split a pair of opposed mounts out of the selected firing group.
        // A bad guess must never silently break an asymmetric layout.
        public int Opposite(int id)
        {
            var a=Drawing.Find(id);
            if(a?.kind!=ModuleKind.Radial)return 0;
            var host=Drawing.Find(a.parent);
            if(host==null)return 0;
            var sequence=new StageSequence(Drawing);
            if(sequence.At(id)<0)return 0;
            var peers=sequence[sequence.At(id)].Where(p=>p.kind==a.kind && p.parent==a.parent).ToList();
            if(peers.Count<4)return 0;
            // The ring plane can be anywhere along the tank. Reflect about
            // the centre of that plane, not about the centre of the tank.
            var centre=host.position+UnityEngine.Vector3.Project(a.position-host.position,host.Axis);
            var mate=peers.Find(p=>p!=a && ((a.position-centre)+(p.position-centre)).sqrMagnitude<.000025f);
            return mate?.id??0;
        }

        public bool SplitPair(int id)
        {
            int mate=Opposite(id);
            return mate!=0 && MoveActions(new[]{id,mate},new StageSequence(Drawing).At(id),true);
        }

        public bool CompactEvents()=>Arrange(rows=>rows.RemoveAll(row=>row.Count==0)>0);
    }

    public sealed partial class ProbeFlight
    {
        public int LastEvent=>Vehicle==null?-1:Recovery.Detached?NextEvent<0?Vehicle.CanopyRow:Vehicle.PodRow:
            Motor.Released || Motor.Spool>0 || Orders.Ignition || Motor.Spent?Motor.Feed.Row:-1;

        // Only command assignments are editable in flight. Validate the
        // prefix by stable part ID; visible stage numbers count backwards
        // and can change when a new future row is inserted.
        public bool CheckProgram(VehicleDrawing edit,out VehiclePlan candidate,out string reason,out int row)
        {
            candidate=null;reason="Нужен активный полёт";row=-1;
            if(Vehicle==null || Mode!=PhysicsMode.Active || Recovery.Phase!=ReturnPhase.None || edit==null)return false;
            var original=VehicleDrawing.Decode(Vehicle.Blueprint);
            original.version=edit.version;original.sequenceSize=edit.sequenceSize;
            foreach(var p in original.parts)
            {
                var other=edit.Find(p.id);
                if(other==null)return false;
                p.command=other.command;
            }
            if(original.Encode()!=edit.Encode()){reason="В полёте доступен только порядок";return false;}
            var order=new StageSequence(edit);
            for(int i=0;i<=LastEvent;i++)
            {
                if(i<order.Count && Vehicle.Sequence[i].Select(p=>p.id).OrderBy(n=>n)
                    .SequenceEqual(order[i].Select(p=>p.id).OrderBy(n=>n)))continue;
                reason="Команда уже выполнена";row=i;return false;
            }
            if(Vehicle.Stages[0].Flexible)
            {
                candidate=VehiclePlan.Prepare(original);
                for(int i=0;i<=LastEvent;i++)
                    if(i>=candidate.Sequence.Count || !candidate.Sequence[i].Select(p=>p.id).OrderBy(n=>n)
                        .SequenceEqual(Vehicle.Sequence[i].Select(p=>p.id).OrderBy(n=>n)))
                    {
                        reason="Команда уже выполнена";row=i;return false;
                    }
            }
            else if(!VehiclePlan.TryCompile(original,out candidate,out reason,out row))return false;
            if(candidate.Stages.Count<=StageIndex ||
               !candidate.Stages[StageIndex].Parts.Select(p=>p.id).SequenceEqual(Stack.Parts.Select(p=>p.id)))
            {
                candidate=null;reason="Нельзя изменить состав аппарата";return false;
            }
            return true;
        }

        // A part-menu command fires this one set of locks. If it shared a row
        // with an engine or separation, keep every other action in its old order.
        public bool EjectFairing(CelestialSnapshot date,int deck,out string reason)
        {
            reason="Створки уже сброшены";
            if(Vehicle==null || Stack.Shroud(deck)==null || Wrecked || Recovery.Phase!=ReturnPhase.None)return false;
            if(Mode!=PhysicsMode.Active){reason="Вернись в активный полёт";return false;}
            if(!Motor.Released || Phase>=ContactPhase.Contact || Clearance<5)
            {reason="Сброс после отрыва на 5 м";return false;}
            if(!date.Instant.Equals(State.Instant) || date.System!=System){reason="Обнови время";return false;}
            int row=Vehicle.Sequence.At(deck);
            reason="Проверь очередь ступеней";
            if(row>=0 && row<=LastEvent)return false;
            if(row<0 || row!=NextEvent || Vehicle.Sequence[row].Count>1)
            {
                // A later D1 can eclipse the N2 action in the effective
                // sequence. The hardware is still fitted and can be released
                // early. Resolve its authored row before moving a single ID.
                var w=new VehicleWorkshop(VehicleDrawing.Decode(Vehicle.Blueprint),deck);
                var layout=new StageSequence(w.Drawing);
                int original=layout.At(deck);
                if(original<0)return false;
                bool moved=layout[original].Count==1 && original>LastEvent+1?
                    w.MoveEvent(original,LastEvent+1):w.MoveActions(new[]{deck},LastEvent+1,true);
                if(!moved || !CheckProgram(w.Drawing,out var draft,out reason,out _))return false;
                var first=draft.Stages[StageIndex];
                if(!first.ShellOnly || !first.Opens(deck) || first.ExitRow!=LastEvent+1)
                {reason="Проверь очередь ступеней";return false;}
                if(!Reprogram(date,w.Drawing,out reason))return false;
            }
            if(!Stack.ShellOnly || !Stack.Opens(deck) || !ExecuteEvent(date))
            {reason="Створки остались на месте";return false;}
            reason=null;
            return true;
        }

        public bool Reprogram(CelestialSnapshot date,VehicleDrawing edit,out string reason)
        {
            if(!CheckProgram(edit,out var candidate,out reason,out _))return false;
            if(!date.Instant.Equals(State.Instant) || date.System!=System){reason="Обнови время";return false;}
            int next=LastEvent<0?candidate.InitialFeed.Row:LastEvent;
            var feed=PropellantInterval.Begin(candidate,StageIndex,next,Motor);
            var m=Motor;
            var before=m.Mass;
            m.Connect(feed);
            var after=m.Mass;
            if(Math.Abs(before.Mass-after.Mass)>1e-6 || Math.Abs(before.Centre-after.Centre)>1e-6 ||
                m.Spool>0 && feed.Engines.Count==0)
            {
                reason="Изменился баланс работающих двигателей";return false;
            }
            // Commit the displayed substep before changing any references.
            Command(date,Orders,LaunchPhase.Hand);
            Vehicle=candidate;
            ConfigureStack(StageIndex);
            Motor=motorKnot=m;
            return true;
        }
    }
}
