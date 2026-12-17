using System.Collections.Generic;
using System.Linq;
using OrbitalApes.Celestial;
using UnityEngine;
using static OrbitalApes.Demo.OaTheme;

namespace OrbitalApes.Demo
{
    // Show one structural event at a time in the actual workshop. Only
    // renderer visibility and per-instance tint change, never the drawing.
    public sealed partial class AurelisView
    {
        int rehearsal=-1;
        string rehearsalLine;
        void EndRehearsal()
        {
            if(rehearsal<0)return;
            rehearsal=-1;rehearsalLine=null;
            Center?.Workshop?.Demonstrate(null,null,null);
        }

        void Rehearse(int row)
        {
            var plan=BuildPlan;
            if(plan==null || row<0 || row>=plan.Sequence.Count || plan.Sequence[row].Count==0)
            {
                EndRehearsal();uiDirty=true;
                return;
            }
            rehearsal=row;
            var order=plan.Sequence;
            var gone=new HashSet<int>();
            var released=new HashSet<int>();
            var enabled=new HashSet<int>();
            foreach(var p in plan.Stages[0].Parts)
            {
                bool pod=p.kind==ModuleKind.Cabin || p.kind==ModuleKind.Chute || p.kind==ModuleKind.Shield;
                int exit=pod?int.MaxValue:plan.Stages.Last(s=>s.Parts.Contains(p)).ExitRow;
                if(exit<row)gone.Add(p.id);
                else if(exit==row)released.Add(p.id);
                else if(p.Spec.Motor && order.At(p.id)<=row)enabled.Add(p.id);
                else if(pod && order.At(p.id)==row)enabled.Add(p.id);
            }
            Center.Workshop.Demonstrate(gone,released,enabled);
            string actions=string.Join("   +   ",order[row].GroupBy(p=>p.Spec.Code).Select(group=>
                group.Key+(group.Count()>1?" ×"+group.Count():"")));
            rehearsalLine=$"Ступень {order.Number(row):00}    /    {actions}";
            revealId=order[row][0].id;
            uiDirty=true;
        }

        void TraceControls()
        {
            var plan=BuildPlan;
            var panel=ui.Panel(page,W*.5f-305,24,610,76,TileArt);
            if(rehearsal<0 || plan==null)
            {
                ui.Button(panel,"Проверить по шагам",14,13,258,50,
                    plan==null?null:()=>Rehearse(plan.Sequence.First),false,"Play-Bold");
                ui.CaptionAt(panel,"Без запуска ракеты   ·   Пробел",292,38,306,17,Secondary);
                return;
            }
            var queue=plan.Sequence;
            int prev=rehearsal-1;
            while(prev>=0 && queue[prev].Count==0)prev--;
            ui.Tool(panel,"ChevronLeft",33,38,prev>=0?()=>Rehearse(prev):null,"Назад");
            ui.CaptionAt(panel,rehearsalLine,66,23,375,18,null,700);
            ui.CaptionAt(panel,"Работает",66,51,121,16,Success,600);
            ui.CaptionAt(panel,"Уходит",192,51,121,16,Warning,600);
            ui.Button(panel,queue.After(rehearsal)<0?"Готово":"Далее",434,13,110,50,()=>Rehearse(queue.After(rehearsal)));
            ui.Tool(panel,"X",577,38,()=>{EndRehearsal();uiDirty=true;},"Завершить проверку");
        }
    }
}
