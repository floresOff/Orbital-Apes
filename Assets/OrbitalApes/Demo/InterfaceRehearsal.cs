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
            ClearActionMarks();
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
                else if(p.Spec.Motor && order.At(p.id)<=row &&
                    plan.Budgets.First(b=>plan.Stages[b.Index].ExitRow>row).Running.Any(engine=>engine.id==p.id))
                    enabled.Add(p.id);
                else if(pod && order.At(p.id)==row)enabled.Add(p.id);
            }
            foreach(var cover in plan.Stages[0].Covers)
            {
                int open=order.At(cover.Deck.id);
                if(open<0 || open>row)continue;
                foreach(var leaf in cover.Leaves)
                    (open==row?released:gone).Add(leaf.id);
            }
            Center.Workshop.Demonstrate(gone,released,enabled);
            string actions=string.Join("   +   ",order[row].GroupBy(p=>p.Spec.Code).Select(group=>
                group.Key+(group.Count()>1?" ×"+group.Count():"")));
            rehearsalLine=$"Ступень {order.Number(row):00}    /    {actions}";
            revealId=order[row][0].id;
            uiDirty=true;
        }

        void DescribeRehearsal(Transform card,VehiclePlan plan)
        {
            var sequence=plan.Sequence;
            var commands=sequence[rehearsal];
            int i=0;
            while(i<plan.Stages.Count && plan.Stages[i].ExitRow<=rehearsal)i++;
            bool separated=i>0 && plan.Stages[i-1].ExitRow==rehearsal;
            bool cabin=i==plan.Stages.Count;
            var budget=cabin?null:plan.Budgets[i];
            bool coast=!cabin && rehearsal<budget.Row;
            bool satellite=!cabin && plan.Stages[i].Passive;
            string title=satellite?"Отделение спутника":cabin?rehearsal==plan.PodRow?"Отделение кабины":"Страховка спуска":
                separated?coast?"Сброс и полёт без тяги":commands.Any(p=>p.Spec.Motor)?"Сброс и зажигание":"Сброс блока":"Зажигание";
            ui.CaptionAt(card,title,19,29,395,21,null,700);
            if(cabin)
            {
                ui.CaptionAt(card,plan.Ablator>0?"С кабиной остаются щит и купол":"Кабина без теплового щита",19,68,396,17,plan.Ablator>0?Secondary:Warning);
                ui.CaptionAt(card,!plan.HasCanopy?"Купол не установлен":rehearsal==plan.CanopyRow?"Купол ждёт безопасных условий":"Купол включится отдельным шагом",19,102,396,17,Secondary);
            }
            else
            {
                var ready=budget.Running.Where(p=>sequence.At(p.id)<=rehearsal).ToArray();
                string engines=satellite?"На борту нет двигателя":ready.Length==0?coast?"Ожидание запуска":"Нет подачи топлива":
                    "Тяга   /   "+string.Join("   +   ",ready.GroupBy(p=>p.Spec.Code).Select(group=>group.Key+" ×"+group.Count()));
                ui.CaptionAt(card,engines,19,67,394,18,ready.Length>0 || satellite?Success:Warning,600);
                string kg=budget.StartMass.ToString("N0");
                ui.CaptionAt(card,"Масса блока с грузом    "+kg+" кг",19,101,395,16,Secondary);
                string fuel=satellite?"Приборы остаются со спутником":budget.Seconds==0?"Проверь расход и переток":coast?"Дождись команды зажигания":
                    "Работа блока    ≈ "+budget.Seconds.ToString("F1")+" с";
                ui.CaptionAt(card,fuel,19,130,395,16,Secondary);
            }
            int next=sequence.After(rehearsal);
            ui.Rule(card,18,153,396);
            ui.CaptionAt(card,next<0?"Конец программы":$"Далее   {sequence.Number(next):00}    /    "+SequenceTitle(sequence[next][0]),19,179,395,18,Lavender,600);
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
