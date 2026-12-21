using System;
using UnityEngine;
using S=OrbitalApes.Celestial.Specialty;
using Op=OrbitalApes.Celestial.ActionCode;

namespace OrbitalApes.Celestial
{
    // Commands belong to a particular vehicle, not to the employee's profile.
    // The trigger is relative to the pad radius, not local ground clearance.
    [Serializable]
    public struct CrewSchedule
    {
        public const int ReturnHeight=150;
        public const S Switches=S.Pilot|S.Engineer|S.Scientist|S.Commander;
        static readonly int[] Levels={50,100,150,500,1000,2500,5000,10000,30000,90000,150000,300000};
        public S enabled;
        public int slot,level;
        public bool descending;
        public string signature;

        public readonly int Threshold=>Levels[level];
        public readonly bool Active(S role)=>(enabled&role)!=0;
        public void Set(S role,bool value)
        {
            if(value)enabled|=role;
            else enabled&=~role;
            if(!Active(S.Commander))signature=null;
        }
        public void Step(int step)
        {
            if(!Active(S.Commander))level=(level+Levels.Length+Math.Sign(step))%Levels.Length;
        }

        public static bool Suitable(VehiclePlan v)=>v!=null && v.Crewed &&
            v.Stages.Count==1 && v.PodRow>=0 && v.CanopyRow==v.PodRow &&
            v.Sequence.After(v.Sequence.First)==v.PodRow;

        // A scheduled slot must not be a way around manual staging, hatch,
        // parachute, steering or ignition safeguards. Only field devices.
        public static bool Safe(ActionSlot plan)
        {
            if(plan?.orders==null || plan.orders.Count==0)return false;
            foreach(var o in plan.orders)
                if(o==null || o.Confirm || !o.ValidValue || o.code is not (Op.Lamp or Op.Colour or
                    Op.Pitch or Op.Brightness or Op.Panel or Op.Radio or Op.Telescope or Op.Reading or
                    Op.Send or Op.Storage or Op.Program or Op.Survey or Op.Relay))return false;
            return true;
        }

        public bool Arm(ActionDeck deck)
        {
            if(Active(S.Commander) || (uint)level>=Levels.Length || slot<1 || slot>ActionDeck.Count)return false;
            var order=deck?.At(slot);
            if(!Safe(order))return false;
            signature=JsonUtility.ToJson(order);
            Set(S.Commander,true);
            return true;
        }
        public readonly bool Same(ActionDeck deck)
        {
            var order=deck?.At(slot);
            return Active(S.Commander) && Safe(order) && signature==JsonUtility.ToJson(order);
        }
        public readonly bool Crossed(double from,double to)=>Active(S.Commander) &&
            (descending?from>Threshold && to<=Threshold:from<Threshold && to>=Threshold);
        public readonly bool Valid(S licensed,VehiclePlan ship,ActionDeck deck)
        {
            if((enabled&~(Switches&licensed))!=0 || (uint)slot>ActionDeck.Count || (uint)level>=Levels.Length ||
                Active(S.Pilot) && !Suitable(ship))return false;
            return Active(S.Commander)?slot!=0 && Same(deck):string.IsNullOrEmpty(signature);
        }
    }
}
