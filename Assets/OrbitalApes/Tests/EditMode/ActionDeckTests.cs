using System;
using System.Linq;
using NUnit.Framework;
using OrbitalApes.Celestial;
using UnityEngine;
using K=OrbitalApes.Celestial.ModuleKind;
using Op=OrbitalApes.Celestial.ActionCode;

namespace OrbitalApes.Tests
{
    public sealed class ActionDeckTests
    {
        static VehicleWorkshop Ship()
        {
            var w=new VehicleWorkshop();
            int cab=w.Add(K.Cabin);
            w.Add(K.Chute,Mount.Top);
            w.Selected=cab;
            w.Add(K.Shield);
            int tank=w.Add(K.TankS);
            w.Add(K.MotorS);
            w.Selected=tank;
            int first=w.Add(K.Floodlight,Mount.Side,4);
            w.SetAction(new ActionSlot{number=3,title="Посадка",orders={
                new ActionOrder{code=Op.Colour,targets=new[]{first,first+2},value=(int)LampTint.Amber},
                new ActionOrder{code=Op.Lamp,targets=new[]{first,first+2},value=1},
                new ActionOrder{code=Op.Stabilize,value=(int)Sas.Vertical}
            }});
            return w;
        }

        [Test] public void DrawingHistoryAndPlanOwnTheirBindings()
        {
            var w=Ship();
            var copy=VehicleDrawing.Decode(w.Drawing.Encode());
            var plan=VehiclePlan.Prepare(copy);
            var expected=w.Drawing.actions.At(3).orders[0].targets.ToArray();
            Assert.AreEqual(2,expected.Length);
            var flight=plan.NewActions();
            Assert.AreEqual("Посадка",flight.At(3).title);
            Assert.AreEqual(Op.Colour,flight.At(3).orders[0].code);
            flight.At(3).orders[0].targets[0]=22;
            copy.actions.At(3).orders[0].targets[1]=123;
            CollectionAssert.AreEqual(expected,plan.NewActions().At(3).orders[0].targets);
            CollectionAssert.AreEqual(expected,w.Drawing.actions.At(3).orders[0].targets);
            w.History(false);
            Assert.IsNull(w.Drawing.actions.At(3));
            w.History(true);
            CollectionAssert.AreEqual(expected,w.Drawing.actions.At(3).orders[0].targets);
        }

        [Test] public void OldJsonWithoutActionsLoadsWithEightFreeSlots()
        {
            var legacy=VehicleDrawing.Decode("{\"version\":1,\"parts\":[]}");
            for(int i=1;i<=8;i++)Assert.IsNull(legacy.actions.At(i));
            Assert.AreEqual(1,legacy.actions.version);
            Assert.DoesNotThrow(()=>VehicleDrawing.Decode(legacy.Encode()));
        }

        [Test] public void RemovingPartnersPrunesRowsEvenIfSameLampReusesId()
        {
            var w=Ship();
            int id=w.Drawing.actions.At(3).orders[0].targets[0];
            int parent=w.Drawing.parts.Single(p=>p.id==id).parent;
            w.Selected=id;
            w.Delete(true);
            Assert.AreEqual(Op.Stabilize,w.Drawing.actions.At(3).orders.Single().code);
            w.Selected=parent;
            Assert.AreEqual(id,w.Add(K.Floodlight,Mount.Side));
            Assert.AreEqual(Op.Stabilize,w.Drawing.actions.At(3).orders.Single().code);
            w.History(false);
            w.History(false);
            Assert.AreEqual(3,w.Drawing.actions.At(3).orders.Count);
        }

        [Test] public void ADetachedBenchSubassemblyCannotLeaveAnOrphanBinding()
        {
            var w=Ship();
            int id=w.Drawing.actions.At(3).orders[0].targets[0];
            w.Selected=id;
            w.Edit(p=>{p.parent=0;p.bank=0;});
            var plan=VehiclePlan.Prepare(w.Drawing);
            Assert.IsFalse(plan.Stages[0].Parts.Any(p=>p.id==id));
            var slot=plan.NewActions().At(3);
            Assert.AreEqual(1,slot.orders[0].targets.Length);
            Assert.AreEqual(2,w.Drawing.actions.At(3).orders[0].targets.Length);
            Assert.IsNull(slot.Problem(plan.Stages[0].Parts));
        }

        [Test] public void CorruptBindingsNeverFallBackToAllParts()
        {
            var w=Ship();
            void Bad(Action<ActionDeck> mutate)
            {
                var d=w.Drawing.Copy();
                mutate(d.actions);
                Assert.Throws<FormatException>(()=>VehicleDrawing.Decode(d.Encode()));
            }
            Bad(d=>d.version=9);
            Bad(d=>d.slots.Add(d.At(3).Copy()));
            Bad(d=>d.At(3).number=9);
            Bad(d=>d.At(3).title="<b>");
            Bad(d=>d.At(3).orders[0].value=999);
            Bad(d=>d.At(3).orders[0].targets=new[]{1});
            Bad(d=>d.At(3).orders[0].targets=new[]{9824});
            Bad(d=>d.At(3).orders[1].targets=Array.Empty<int>());
            Bad(d=>d.At(3).orders[0].code=(Op)777);
            Bad(d=>d.At(3).orders[0].targets[0]=d.At(3).orders[0].targets[1]);
            Bad(d=>d.At(3).orders.Add(new ActionOrder{code=Op.Stabilize}));
            Bad(d=>d.At(3).orders.Add(new ActionOrder{code=Op.Throttle,value=101}));
            Bad(d=>d.At(3).orders.Add(new ActionOrder{code=Op.Pitch,value=-1,targets=new[]{6}}));
            Bad(d=>d.At(3).orders.Add(new ActionOrder{code=Op.Stage,targets=new[]{1}}));
        }

        [Test] public void IrreversibleGroupsRequireASecondPressAndCannotDoubleStage()
        {
            var d=Ship().Drawing;
            var slot=d.actions.At(3);
            Assert.False(slot.Confirm);
            slot.orders.Add(new ActionOrder{code=Op.Ignition,value=1});
            Assert.True(slot.Confirm);
            slot.orders[^1].value=2;
            Assert.False(slot.Confirm);
            slot.orders.Add(new ActionOrder{code=Op.Stage});
            Assert.True(slot.Confirm);
            Assert.NotNull(slot.Problem(d.parts));
            slot.orders.RemoveAt(slot.orders.Count-2);
            Assert.IsNull(slot.Problem(d.parts));
            Assert.True(new ActionOrder{code=Op.Fairing}.Confirm);
        }
    }
}
