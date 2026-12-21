using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace OrbitalApes.Celestial
{
    // A branch is portable between drawings. Use root space, not a second
    // parts format. Commands are assigned by the destination vehicle.
    public sealed partial class VehicleWorkshop
    {
        public VehicleDrawing CaptureBranch()
        {
            var root=Active;
            if(root==null)throw new InvalidOperationException();
            var result=new VehicleDrawing();
            var inv=Quaternion.Inverse(root.rotation);
            var ids=new Dictionary<int,int>();
            var groups=new Dictionary<int,int>();
            foreach(var p in Drawing.Branch(Selected))
            {
                var node=p.Copy();
                ids[p.id]=node.id=ids.Count+1;
                node.parent=p==root?0:ids[p.parent];
                node.command=0;
                node.position=inv*(p.position-root.position);
                node.rotation=(inv*p.rotation).normalized;
                if(p.bank!=0)
                {
                    if(!groups.TryGetValue(p.bank,out int id))groups[p.bank]=id=node.id;
                    node.bank=id;
                }
                result.parts.Add(node);
            }
            foreach(var p in result.parts)
                if(p.bank!=0 && !result.parts.Exists(q=>q!=p && q.bank==p.bank))p.bank=0;
            return result;
        }

        public static VehicleDrawing ReadBranch(string json)
        {
            var d=VehicleDrawing.Decode(json);
            if(d.version!=1 || d.parts.Count==0 || d.parts[0].parent!=0 ||
               d.parts.Count(p=>p.parent==0)!=1 || d.parts[0].position.sqrMagnitude>.000001f ||
               Quaternion.Angle(d.parts[0].rotation,Quaternion.identity)>.1f)
                throw new FormatException("Нужен один узел сборки");
            d.parts=d.Branch(d.parts[0].id);
            return d;
        }

        // Add handles the host(s), including mirrored and radial sockets.
        // Replicate each descendant at the same local transform per socket.
        public void PlaceBranch(VehicleDrawing branch,Mount face,int copies,float angle,V free,float height)
        {
            var root=branch.parts[0];
            var trial=new VehicleWorkshop(Drawing,Selected);
            int start=Drawing.parts.Count;
            trial.Add(root.kind,face,copies,angle,free,height);
            var d=trial.Drawing;
            int count=d.parts.Count-start;
            var placed=d.parts.GetRange(start,count);
            int next=checked(placed[^1].id+1);
            var parents=new Dictionary<int,int[]>();
            foreach(var source in branch.parts)
            {
                var ids=new int[count];
                int group=next;
                for(int i=0;i<count;i++)
                {
                    var anchor=placed[i];
                    var p=anchor;
                    if(source!=root)
                    {
                        p=source.Copy();
                        p.id=checked(next++);
                        p.parent=parents[source.parent][i];
                        p.position=anchor.position+anchor.rotation*source.position;
                        p.rotation=(anchor.rotation*source.rotation).normalized;
                        p.bank=count>1?group:0;
                        d.parts.Add(p);
                    }
                    p.fill=source.fill;
                    p.automatic=source.automatic;
                    p.isolated=source.isolated;
                    p.limiter=source.limiter;
                    p.upgraded=source.upgraded;
                    p.command=0;
                    ids[i]=p.id;
                }
                parents.Add(source.id,ids);
            }
            // In a single copy keep nested symmetry groups internal to
            // that copy. Replication above pairs corresponding parts across
            // copies, never with the original which supplied the template.
            if(count==1)
            {
                var groups=new Dictionary<int,int>();
                foreach(var source in branch.parts)
                    if(source!=root && source.bank!=0)
                    {
                        var p=d.Find(parents[source.id][0]);
                        if(!groups.TryGetValue(source.bank,out int bank))groups[source.bank]=bank=p.id;
                        p.bank=bank;
                    }
            }
            StageSequence.Extend(Drawing,d);
            Replace(d,trial.Selected);
        }

        // A linked motor, fairing or tank dragged to another set of
        // sockets must stay linked, including when dragged by a sibling.
        public bool Reconnect(int hostId,Mount face,float angle,float height)
        {
            if(Active==null)return false;
            if(Active.kind==ModuleKind.Radial || Active.Spec.SkinMount)return SlideBank(hostId,angle,height);
            if(Partners<2)return Join(hostId,face,angle,height);
            var host=Drawing.Find(hostId);
            if(host==null)return false;
            var group=Drawing.parts.FindAll(p=>p.bank==Active.bank);
            var destinations=Drawing.parts.FindAll(p=>host.bank!=0 && p.bank==host.bank);
            bool radial=face==Mount.Side && host.Spec.Capacity>0;
            if(!radial && destinations.Count!=group.Count)return false;
            var d=Drawing.Copy();
            var parent=Drawing.Find(Active.parent);
            int pivot=group.IndexOf(Active),socket=destinations.IndexOf(host);
            var exclude=new HashSet<int>();
            foreach(var p in group)
                foreach(var q in Drawing.Branch(p.id))exclude.Add(q.id);
            for(int i=0;i<group.Count;i++)
            {
                var p=group[i];
                var target=radial?host:destinations[(socket+i-pivot+group.Count)%group.Count];
                if(exclude.Contains(target.id))return false;
                float a=angle;
                if(radial)
                {
                    if(parent==null || p.parent!=parent.id)return false;
                    a+=SurfaceMount.Angle(Quaternion.Inverse(Active.rotation)*(p.rotation*V.right));
                }
                var rotation=target.rotation*(face==Mount.Side?Quaternion.AngleAxis(a,V.up):Quaternion.identity);
                TransformBranch(d,p,Snap(target,p.Spec,face,a,height)-p.position,rotation*Quaternion.Inverse(p.rotation));
                d.Find(p.id).parent=target.id;
            }
            Replace(d,Selected);
            return true;
        }

        public void TurnBank(Quaternion localTurn)
        {
            var pivot=Active;
            if(pivot==null)return;
            var d=Drawing.Copy();
            foreach(var p in Drawing.parts)
                if(p==pivot || pivot.bank!=0 && p.bank==pivot.bank)
                    TransformBranch(d,p,V.zero,p.rotation*localTurn*Quaternion.Inverse(p.rotation));
            Replace(d,pivot.id);
        }
    }
}
