using System;
using System.Collections.Generic;
using OrbitalApes.Celestial;
using UnityEngine;
using UnityEngine.InputSystem;
using Op=OrbitalApes.Celestial.ActionCode;
using K=OrbitalApes.Celestial.ModuleKind;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        ActionDeck flightActions;
        ActionDeck previousActions;
        ActionSlot pendingSlot;
        VehiclePlan pendingVehicle;
        int pendingEvent,pendingStage,lastAction;
        bool pendingRelease;
        double confirmUntil,actionFlash;
        string actionFeedback;
        internal ActionDeck FlightActions=>flightActions;
        internal int AcceptedActions {get;private set;}
        internal int SkippedActions {get;private set;}

        void ReleaseFlightActions()
        {
            if(groupPanel?.Flight==true)groupPanel.Paper.Close();
            flightActions=previousActions=null;
            pendingSlot=null;
            pendingVehicle=null;
            confirmUntil=actionFlash=0;
            actionFeedback=null;
            AcceptedActions=SkippedActions=lastAction=0;
        }

        bool CanUseActions=>CanSeeFlightTools && flightActions!=null && ContactFlight is {Wrecked:false};
        static IReadOnlyList<VehiclePart> OriginalModules(ProbeFlight s)=>
            s.Vehicle?.Stages[0].Parts??Array.Empty<VehiclePart>();



        internal bool BindInFlight(ActionSlot slot)
        {
            if(!CanUseActions || slot==null || slot.Problem(OriginalModules(ContactFlight))!=null)return false;
            previousActions=flightActions;
            flightActions=flightActions.Copy();
            flightActions.Put(slot);
            ResetActionFeedback();
            return true;
        }

        void ResetActionFeedback()
        {
            InspectOrders();
            pendingSlot=null;pendingVehicle=null;
            confirmUntil=actionFlash=0;
            actionFeedback=null;
            uiDirty=true;
        }

        bool GroupKeys(Keyboard k)
        {
            if(!CanUseActions || k.altKey.isPressed || k.ctrlKey.isPressed)return false;
            for(int i=0;i<ActionDeck.Count;i++)
            {
                if(!k[Key.Digit1+i].wasPressedThisFrame && !k[Key.Numpad1+i].wasPressedThisFrame)continue;
                UseAction(i+1);
                return true;
            }
            return false;
        }

        bool Confirming(ActionSlot slot,ProbeFlight s)=>slot!=null && slot==pendingSlot &&
            Time.unscaledTimeAsDouble<confirmUntil && pendingVehicle==s.Vehicle &&
            pendingEvent==s.NextEvent && pendingStage==s.StageIndex && pendingRelease==s.Motor.Released;

        // The entire group waits for the second press. In particular its harmless
        // toggles must not fire once on preview and again on confirmation.
        internal bool UseAction(int number)
        {
            if(!CanUseActions || number<1 || number>ActionDeck.Count)return false;
            var s=ContactFlight;
            lastSlot=number;
            var slot=flightActions.At(number);
            if(pendingSlot!=slot)pendingSlot=null;
            AcceptedActions=SkippedActions=0;
            if(slot==null || slot.orders.Count==0)
            {
                EditActions(true,number);
                return false;
            }
            if(slot.Confirm && !Confirming(slot,s))
            {
                pendingSlot=slot;
                pendingVehicle=s.Vehicle;
                pendingEvent=s.NextEvent;
                pendingStage=s.StageIndex;
                pendingRelease=s.Motor.Released;
                confirmUntil=Time.unscaledTimeAsDouble+3.5;
                string risk=slot.orders.Exists(o=>o.code==Op.Stage)?"ступень":
                    slot.orders.Exists(o=>o.code==Op.Fairing)?"сброс створок":"зажигание";
                actionFeedback=$"Повтори {number}   ·   {risk}";
                FlightMessage(actionFeedback);
                return false;
            }
            pendingSlot=null;
            pendingVehicle=null;
            return ExecuteSlot(s,slot);
        }

        bool ExecuteSlot(ProbeFlight s,ActionSlot slot)
        {
            int number=slot.number;
            AcceptedActions=SkippedActions=0;
            string first=null;
            void Issue(ActionOrder order,int id)
            {
                var why=RunOrder(s,order,id);
                if(why==null)AcceptedActions++;
                else {first??=why;SkippedActions++;}
            }
            foreach(var order in slot.orders)
            {
                if(ActionOrder.WholeShip(order.code))Issue(order,0);
                else foreach(int id in order.targets)Issue(order,id);
            }
            foreach(var c in partCards)c.Dirty=true;
            propulsionTool.Dirty=energyTool.Dirty=true;
            lastAction=number;
            actionFlash=Time.unscaledTimeAsDouble+1.6;
            actionFeedback=ActionName(slot)+"   ·   "+(SkippedActions==0?$"Команд принято   {slot.orders.Count}":
                $"{AcceptedActions}/{AcceptedActions+SkippedActions}   ·   {first}");
            FlightMessage(actionFeedback);
            return AcceptedActions>0;
        }

        string RunOrder(ProbeFlight s,ActionOrder order,int id)
        {
            if(s!=ContactFlight || s.Wrecked)return "Аппарат недоступен";
            var p=Attached(id);
            if(id!=0 && !ActionOrder.Accepts(order.code,p))return $"№{id} отделена";
            int v=order.value;
            var lab=Payload;
            if(id!=0 && p.Spec.Lamp)
            {
                var lamp=lab?.Lamp(id);
                if(lamp==null || lab.Broken)return "Свет недоступен";
                var mode=lamp.Mode;
                int pitch=lamp.Pitch;
                bool low=lamp.Low;
                var colour=lamp.Tint;
                switch(order.code)
                {
                    case Op.Lamp:
                        mode=v==(int)SwitchOrder.Automatic?LampMode.Automatic:
                            order.Set(lamp.Enabled(lab.Site.SolarElevation))?LampMode.On:LampMode.Off;
                        break;
                    case Op.Colour:colour=(LampTint)v;break;
                    case Op.Pitch:pitch=v;break;
                    case Op.Brightness:low=v==(int)SwitchOrder.Off;break;
                }
                return lab.SetLamp(id,mode,pitch,low,colour)?null:"Проверь светильник";
            }
            switch(order.code)
            {
                case Op.Gear:
                    int leg=s.Stack.Landing.Index(id);
                    if(leg<0)return "Нужна опора на C1";
                    var setting=v==(int)SwitchOrder.Automatic?GearMode.Automatic:
                        order.Set(s.Recovery.Support(leg).Out)?GearMode.Lower:GearMode.Raise;
                    return s.SetGear(id,setting)?null:s.GearLocked?"Уже на поверхности":"Опора повреждена";
                case Op.Hatch:
                    return SetHatch(order.Set(hatchOpen))?null:"Люк закрыт на время полёта";
                case Op.Stabilize:
                    if(s.Recovery.Phase!=ReturnPhase.None)return "Идёт возвращение";
                    SetSteering((Sas)v);
                    return null;
                case Op.Throttle:
                case Op.Ignition:
                    if(s.Mode!=PhysicsMode.Active || s.Stack?.Passive==true ||
                        s.Recovery.Phase!=ReturnPhase.None || s.Motor.Waiting || s.Motor.Spent)
                        return "Двигатель недоступен";
                    var engine=s.Orders;
                    if(order.code==Op.Throttle)engine.Throttle=v/100d;
                    else
                    {
                        engine.Ignition=order.Set(engine.Ignition);
                        if(engine.Ignition && stagingLocked)return "Защита ступеней";
                        if(engine.Ignition && !s.Motor.Released)Clock.SetRate(1);
                    }
                    s.Command(Snapshot,engine);
                    return null;
                case Op.Chute:
                    if(!s.Recovery.Detached || s.NextEvent>=0 || s.Mode!=PhysicsMode.Active ||
                        s.Recovery.PackMissing || s.Recovery.ImpactImpulse>0 || s.Recovery.Success)
                        return "Купол пока недоступен";
                    bool request=v==(int)SwitchOrder.On;
                    if(request && (s.Recovery.Main.Stage!=Fabric.Packed ||
                        s.Recovery.NoMain && s.Recovery.Drogue.Stage!=Fabric.Packed))return "Купол уже выпущен";
                    s.ChuteCommand(request,request);
                    return null;
                case Op.Fairing:
                    if(stagingLocked)return "Защита ступеней";
                    if(!s.EjectFairing(Snapshot,id,out var problem))return problem??"Сброс недоступен";
                    SyncPayload();
                    uiDirty=true;
                    return null;
                case Op.Stage:
                    if(stagingLocked)return "Защита ступеней";
                    if(s.Vehicle==null || s.Mode!=PhysicsMode.Active || s.NextEvent<0)return "Нет доступной ступени";
                    int before=s.NextEvent;
                    bool lit=s.Orders.Ignition;
                    AdvanceSequence();
                    return s.NextEvent!=before || lit!=s.Orders.Ignition?null:"Ступень пока недоступна";
            }
            if(lab==null || lab.Broken || id!=0 && lab.Bus.Find(id)==null)return "Нет связи с модулем";
            string Result(bool ok)=>ok?null:lab.Message??"Команда недоступна";
            switch(order.code)
            {
                case Op.Panel:return Result(lab.Extend(id,order.Set(lab.Bus.Extended(id))));
                case Op.Radio:return Result(lab.ConnectRadio(id,order.Set(lab.Bus.Connected(id))));
                case Op.Telescope:return Result(lab.MoveBay(id,(BayStop)v));
                case Op.Reading:return Result(lab.Capture(p.kind));
                case Op.Program:return Result(lab.Series(p.kind,v));
                case Op.Survey:return Result(lab.MapNewAreas(p.kind,order.Set(false)));
                case Op.Send:return lab.QueueAll()>0?null:"Нет новых записей";
                case Op.Relay:lab.Relay=order.Set(lab.Relay);return null;
                case Op.Storage:
                    if(v==1 && lab.Bus.First(K.Recorder)==null)return "Нет рекордера";
                    lab.PreferRecorder=v==1;
                    return null;
                case Op.Viewfinder:return OpenOptics(id)?null:"Проверь видоискатель";
                default:return "Нет команды";
            }
        }
    }
}
