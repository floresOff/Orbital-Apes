using System;
using System.Collections.Generic;
using System.Linq;

namespace OrbitalApes.Celestial
{
    public sealed class StageConfigurationError : FormatException
    {
        public readonly int Row;
        public StageConfigurationError(int row,string message):base(message){Row=row;}
    }

    // One row = one operator command. Index zero is the first event (shown
    // at the bottom of the stack). A burn segment is a separate physical
    // concept: a single command may drop a bank and ignite the core together.
    public sealed class StageSequence
    {
        public const int Limit=256;
        readonly List<List<VehiclePart>> rows=new();
        readonly Dictionary<int,int> index=new();
        public int Count=>rows.Count;
        public IReadOnlyList<VehiclePart> this[int i]=>rows[i];
        public int At(int id)=>index.TryGetValue(id,out var i)?i:-1;
        public int First=>rows.FindIndex(row=>row.Count>0);
        public int Number(int row)=>Count-1-row;
        public int After(int row)
        {
            for(int i=row+1;i<Count;i++)if(rows[i].Count>0)return i;
            return -1;
        }

        // Work on this compiled command list only. The player's drawing
        // and row numbers stay intact even for an incomplete test stand.
        internal int Retain(HashSet<int> selected)
        {
            int removed=0;
            foreach(var row in rows)
                for(int i=row.Count-1;i>=0;i--)
                {
                    if(selected.Contains(row[i].id))continue;
                    index.Remove(row[i].id);
                    row.RemoveAt(i);
                    removed++;
                }
            return removed;
        }

        public static bool Commandable(VehiclePart p)=>p.Spec.Motor || FairingProfile.IsBase(p) ||
            p.kind==ModuleKind.Radial || p.kind==ModuleKind.Decoupler ||
            p.kind==ModuleKind.Cabin || p.kind==ModuleKind.Chute;
        public static bool IsCut(VehiclePart p)=>p.kind==ModuleKind.Radial || p.kind==ModuleKind.Decoupler;

        public StageSequence(VehicleDrawing drawing,bool reset=false)
        {
            // Derive the default plan from topology, even while the craft
            // is incomplete. Never use UI order or part placement order.
            drawing=drawing.LaunchStack();
            var parts=drawing.parts;
            var tree=drawing;
            var pod=parts.Find(p=>p.Spec.Control);
            if(pod!=null && pod.parent!=0)
            {
                tree=drawing.Copy();
                tree.Reroot(pod.id);
            }
            var spine=parts.Where(p=>p.kind==ModuleKind.Decoupler)
                .OrderBy(p=>p.position.y).ThenBy(p=>p.id).ToList();
            var owner=new Dictionary<int,int>();
            var bank=new Dictionary<int,int>();
            var map=tree.parts.ToDictionary(p=>p.id);
            var sleeves=new HashSet<int>();
            foreach(var p in parts)
            {
                if(!Commandable(p))continue;
                int id=p.id,rail=0,ring=0;
                for(int guard=0;id!=0 && guard<parts.Count;guard++)
                {
                    if(!map.TryGetValue(id,out var ancestor))break;
                    if(ancestor.kind==ModuleKind.Decoupler){ring=id;break;}
                    if(ancestor.kind==ModuleKind.Radial)rail=id;
                    id=ancestor.parent;
                }
                owner[p.id]=ring;
                bank[p.id]=rail;
                if(rail!=0)sleeves.Add(ring);
            }
            var defaults=new Dictionary<int,int>();
            int position=0;
            for(int i=0;i<=spine.Count;i++)
            {
                int ring=i==spine.Count?0:spine[i].id;
                bool boosters=sleeves.Contains(ring);
                foreach(var p in parts)
                {
                    if(!owner.TryGetValue(p.id,out var segment) || segment!=ring)continue;
                    if(p.kind==ModuleKind.Radial)defaults[p.id]=position+1;
                    if(p.Spec.Motor)defaults[p.id]=position+(boosters && bank[p.id]==0?1:0);
                }
                if(boosters)position++;
                // A fairing opens by its own action after ignition and before
                // the parent ring would detach the payload. Custom rows win.
                bool shell=false;
                foreach(var p in parts)
                    if(FairingProfile.IsBase(p) && owner[p.id]==ring)
                    {
                        if(!shell)position++;
                        defaults[p.id]=position;
                        shell=true;
                    }
                if(ring!=0)defaults[ring]=++position;
            }
            foreach(var p in parts)
                if(p.kind==ModuleKind.Cabin || p.kind==ModuleKind.Chute)defaults[p.id]=position+1;

            bool custom=!reset && drawing.sequenceSize>0;
            int count=custom?drawing.sequenceSize:position+(pod?.kind==ModuleKind.FlightComputer && !parts.Exists(p=>p.kind==ModuleKind.Chute)?1:2);
            for(int i=0;i<count;i++)rows.Add(new List<VehiclePart>());
            foreach(var p in parts)
            {
                if(!Commandable(p))continue;
                int eventIndex=custom && p.command>0?p.command-1:Math.Min(defaults[p.id],count-1);
                rows[eventIndex].Add(p);
                index[p.id]=eventIndex;
            }
            foreach(var row in rows)row.Sort((a,b)=>Priority(a).CompareTo(Priority(b)));
        }

        // Keep authored timing when the builder adds a new physical segment.
        // Match the existing actions by part ID, never by display number.
        // Only open new slots where topology has introduced an ignition.
        internal static void Extend(VehicleDrawing previous,VehicleDrawing added)
        {
            if(previous.sequenceSize==0 || !added.parts.Skip(previous.parts.Count).Any(Commandable))return;
            var oldOrder=new StageSequence(previous);
            var priorShape=new StageSequence(previous,true);
            var shape=new StageSequence(added,true);
            if(added.parts.Skip(previous.parts.Count).All(p=>shape.At(p.id)<0))return;
            int extra=Math.Max(0,shape.Count-priorShape.Count);
            if(oldOrder.Count+extra>Limit)return; // Keep existing order for manual correction.
            added.sequenceSize=oldOrder.Count+extra;
            int first=previous.parts.Count;
            int at=oldOrder.Count,slot=priorShape.Count;
            for(int i=0;i<first;i++)
            {
                var p=added.parts[i];
                if(!Commandable(p))continue;
                int ordinal=priorShape.At(p.id);
                if(ordinal<0 || shape.At(p.id)<0)continue;
                if(shape.At(p.id)<=ordinal || ordinal>slot)continue;
                if(ordinal<slot)at=oldOrder.Count;
                slot=ordinal;
                at=Math.Min(at,oldOrder.At(p.id));
            }
            var anchors=new Dictionary<int,int>();
            for(int i=0;i<first;i++)
            {
                var p=added.parts[i];
                if(!Commandable(p))continue;
                int was=oldOrder.At(p.id);
                if(was<0 || shape.At(p.id)<0)continue;
                p.command=1+was+(was>=at?extra:0);
                // A manual coast can move the next motor later than its cut.
                // New actions associated with separation follow the cut.
                int target=shape.At(p.id);
                if(IsCut(p) || !anchors.ContainsKey(target))anchors[target]=p.command;
            }
            for(int i=first;i<added.parts.Count;i++)
            {
                var p=added.parts[i];
                if(!Commandable(p))continue;
                int target=shape.At(p.id);
                if(target<0)continue;
                if(anchors.TryGetValue(target,out int peer))p.command=peer;
                else if(target>=slot && target<slot+extra)p.command=at+1+target-slot;
                else
                {
                    int next=target+1;
                    while(next<shape.Count && !anchors.ContainsKey(next))next++;
                    p.command=next==shape.Count?Math.Min(target+1,added.sequenceSize):
                        Math.Max(1,anchors[next]-(next-target));
                }
            }
        }

        static int Priority(VehiclePart p)=>IsCut(p)?0:p.Spec.Motor?1:p.kind==ModuleKind.Cabin?2:3;

        public List<int> Group(int id)
        {
            int row=At(id);
            if(row<0)return new List<int>();
            var part=rows[row].Find(p=>p.id==id);
            return rows[row].Where(p=>p.id==id || part.bank>0 && part.bank==p.bank)
                .Select(p=>p.id).ToList();
        }
    }

    public sealed partial class VehicleWorkshop
    {
        // Snapshot every row together with the drawing. Empty rows are
        // permitted in the editor and skipped by the physical sequence.
        bool Arrange(Func<List<List<int>>,bool> edit)
        {
            var sequence=new StageSequence(Drawing);
            var rows=Enumerable.Range(0,sequence.Count).Select(i=>sequence[i].Select(p=>p.id).ToList()).ToList();
            if(!edit(rows) || rows.Count<1 || rows.Count>StageSequence.Limit)return false;
            var next=Drawing.Copy();
            next.version=2;next.sequenceSize=rows.Count;
            foreach(var p in next.parts)if(p.command>rows.Count)p.command=0;
            for(int i=0;i<rows.Count;i++)
                foreach(var id in rows[i])next.Find(id).command=i+1;
            Replace(next,Selected);
            return true;
        }

        public bool InsertEvent(int at)=>Arrange(rows=>{
            if(at<0 || at>rows.Count)return false;
            rows.Insert(at,new List<int>());
            return true;
        });

        public bool RemoveEmpty(int at)=>Arrange(rows=>{
            if(at<0 || at>=rows.Count || rows[at].Count!=0)return false;
            rows.RemoveAt(at);
            return true;
        });

        public bool MoveEvent(int from,int to)=>Arrange(rows=>{
            if(from<0 || to<0 || from>=rows.Count || to>=rows.Count || from==to)return false;
            var row=rows[from];
            rows.RemoveAt(from);
            rows.Insert(to,row);
            return true;
        });

        public bool MoveActions(IReadOnlyCollection<int> ids,int to,bool insert=false)=>Arrange(rows=>{
            if(to<0 || to>rows.Count || !insert && to==rows.Count || ids==null || ids.Count==0)return false;
            if(!insert && ids.All(rows[to].Contains))return false;
            var moving=new HashSet<int>(ids);
            if(moving.Count!=ids.Count || rows.Sum(row=>row.RemoveAll(moving.Contains))!=moving.Count)return false;
            if(insert)rows.Insert(to,new List<int>());
            rows[to].AddRange(ids);
            return true;
        });

        public void ResetEvents()
        {
            if(Drawing.sequenceSize==0)return;
            var d=Drawing.Copy();
            d.version=1;d.sequenceSize=0;
            foreach(var p in d.parts)p.command=0;
            Replace(d,Selected);
        }
    }
}
