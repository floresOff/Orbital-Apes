using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Celestial
{
    // Assembly diagnostics and permission to take a craft to the pad are
    // different questions. Preserve the certified budgets and feed circuits
    // for existing ships. The sandbox uses exactly the same flight integrator.
    public sealed partial class VehiclePlan
    {
        public string Advisory {get;private set;}
        public bool TestStand=>!Stages[0].Parts.Any(p=>p.Spec.Motor);
        public bool HasCanopy=>CanopyRow>=0;
        public bool SatelliteBus=>Stages[0].Parts.Any(p=>p.kind==K.FlightComputer);

        public static VehiclePlan Prepare(VehicleDrawing source)
        {
            if(source==null || source.parts==null || source.parts.Count==0)
                throw new FormatException("Добавь любую деталь");
            if(source.parts.Count(p=>p.parent==0)>1)
            {
                // Check the whole save first. Parked hardware never crosses into
                // the flight blueprint, even when it contains a second cabin.
                var stack=VehicleDrawing.Decode(source.Encode()).LaunchStack();
                var ready=Prepare(stack);
                ready.Advisory??=$"Останется в цехе деталей · {source.parts.Count-stack.parts.Count}";
                return ready;
            }
            string message=null;
            if(!source.parts.Exists(FairingProfile.IsBase) && TryCompile(source,out var ordinary,out message))
            {
                ordinary.Advisory=ordinary.StartAdvice();
                return ordinary;
            }
            // Only a valid graph and finite transforms may cross into the
            // simulation. Never repair a corrupted drawing behind the user's back.
            var drawing=VehicleDrawing.Decode(source.Encode());
            var main=drawing.parts.FirstOrDefault(p=>p.Spec.Control)??drawing.parts.First(p=>p.parent==0);
            drawing.Reroot(main.id);

            // Keep the drawn order in the serialized vehicle (sensor ordering,
            // tank bits and saved IDs are significant). Never pool a loose tank.
            var all=drawing.parts;
            string initial=drawing.Encode();
            bool passenger=main.kind==K.Cabin && all.Count(p=>p.kind==K.Cabin)==1;
            var kit=all.Find(p=>p.kind==K.Sampler);
            var top=kit??main;
            var pod=all.Where(p=>p.Spec.Returns || p.parent==kit?.id).ToList();
            var chute=all.Find(p=>p.kind==K.Chute);
            var order=new StageSequence(drawing);
            int first=all.Where(p=>p.Spec.Motor).Select(p=>order.At(p.id)).DefaultIfEmpty(0).Min();
            // The C1 recovery simulation is specific to one return assembly.
            // Flying a different shape is allowed; it stays part of the stack.
            bool recover=passenger && order.At(main.id)>first &&
                all.Exists(p=>!pod.Contains(p)) &&
                all.Count(p=>p.kind==K.Shield)<=1 && all.Count(p=>p.kind==K.Sampler)<=1 &&
                all.Count(p=>p.kind==K.Chute)<=1 &&
                (chute==null || chute.parent==top.id && order.At(chute.id)>=order.At(main.id)) &&
                (kit==null || kit.parent==main.id) &&
                all.TrueForAll(p=>p.kind!=K.Shield || p.parent==main.id) &&
                all.Count(p=>p.kind==K.LandingLeg)<=LandingKit.Limit &&
                all.TrueForAll(p=>p.kind!=K.LandingLeg || p.parent==main.id) &&
                pod.TrueForAll(p=>p.Spec.Returns || p.Spec.SkinMount);
            int cabin=recover?order.At(main.id):-1;
            int canopy=recover && chute!=null?order.At(chute.id):-1;
            int end=recover?cabin:order.Count;

            // Resolve each authored release by membership rather than by a
            // balance threshold. A single side booster is a valid experiment.
            var selected=new HashSet<int>();
            var current=all;
            var stages=new List<VehicleStage>();
            var skins=FairingProfile.All(all);
            var open=new HashSet<int>();
            var cuts=all.Where(p=>StageSequence.IsCut(p) || FairingProfile.IsBase(p))
                .GroupBy(p=>order.At(p.id)).OrderBy(g=>g.Key);
            int enter=first;
            void Append(List<VehiclePart> drop,VehiclePart joint,int exit,HashSet<int> opening=null)
            {
                var engines=current.Where(p=>p.Spec.Motor && order.At(p.id)<exit).ToList();
                foreach(var engine in engines)selected.Add(engine.id);
                int ignition=engines.Count==0?enter:Math.Max(enter,engines.Min(p=>order.At(p.id)));
                stages.Add(new VehicleStage(current,drop,main,joint,
                    engines.FindAll(p=>order.At(p.id)<=ignition),enter,ignition,exit,true,
                    skins.Where(s=>current.Contains(s.Deck) && !open.Contains(s.Deck.id)).ToArray(),opening));
                enter=exit;
            }
            foreach(var group in cuts)
            {
                if(group.Key<=first || group.Key>=end)continue;
                var joints=group.Where(p=>current.Contains(p) && StageSequence.IsCut(p))
                    .OrderBy(p=>p.kind==K.Radial).ToList();
                var doors=group.Where(p=>current.Contains(p) && FairingProfile.IsBase(p)).ToList();
                if(joints.Count==0 && doors.Count==0)continue;
                var ids=new HashSet<int>(joints.SelectMany(p=>drawing.Branch(p.id)).Select(p=>p.id));
                var keep=current.FindAll(p=>!ids.Contains(p.id));
                if(keep.Count==0 || recover && pod.Exists(p=>!keep.Contains(p)))continue;
                if(recover && keep.TrueForAll(pod.Contains))
                {
                    // Nothing but the whole return pod would remain. Do not
                    // schedule a second zero-mass separation at the next row.
                    recover=false;cabin=canopy=-1;end=order.Count;
                }
                foreach(var joint in joints)selected.Add(joint.id);
                var opening=new HashSet<int>(doors.Select(p=>p.id));
                Append(current.FindAll(p=>ids.Contains(p.id)),joints.Count>0?joints[0]:doors[0],group.Key,opening);
                open.UnionWith(opening);
                selected.UnionWith(opening);
                current=keep;
            }
            Append(current,null,end);
            if(recover)
            {
                selected.Add(main.id);
                if(chute!=null)selected.Add(chute.id);
            }
            int inactive=order.Retain(selected);
            var plan=new VehiclePlan(initial,stages,order,cabin,canopy,drawing.actions);
            bool standardSatellite=!passenger && plan.SatelliteBus && all.Count(p=>p.Spec.Control)==1;
            string note=inactive>0 && !plan.TestStand?
                $"Без действия команд · {inactive}":plan.StartAdvice();
            if(skins.Any(s=>s.Tight))note="Груз касается створок N2";
            if(note==null && !standardSatellite && !passenger)note="Нет штатного управления";
            if(note==null && passenger && !recover)note="Кабина останется на аппарате";
            if(note==null && !standardSatellite)note=message;
            if(note==null && all.Exists(p=>p.Axis.y<.99999f))note="Проверь направление тяги";
            plan.Advisory=note;
            return plan;
        }

        string StartAdvice()
        {
            if(TestStand)return "Без двигателя · испытания на столе";
            if(InitialFeed.Engines.Count==0)return "Нет подачи топлива";
            if(LaunchTwr<=1)return "Тяга меньше веса";
            if(Crewed && !HasCanopy)return "Парашют не установлен";
            if(Crewed && Ablator==0)return "Без H1 опасен вход с орбиты";
            return null;
        }
    }
}
