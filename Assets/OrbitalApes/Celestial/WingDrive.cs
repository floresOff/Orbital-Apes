using System;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // One physical accordion per S8. Commands live in the switch list.
    // Travel and orientation live in accepted simulation time and are saved.
    [Serializable]
    public sealed class WingDrive
    {
        public const int Leaves=8;
        public const double SpreadSeconds=3.2,RollSeconds=1.6;
        public const double Duration=SpreadSeconds+RollSeconds,Watts=26;
        public const double HalfWidth=.252,Offset=.016,Foot=-.128;

        [SerializeField] int part;
        [SerializeField] double seconds,roll;
        [SerializeField] bool opening,safe;

        internal WingDrive(int id,bool deployed)
        {
            part=id;opening=deployed;
            seconds=deployed?Duration:0;
        }

        public int Part=>part;
        public bool Opening=>opening;
        public bool Stowed=>seconds==0;
        public bool Ready=>seconds==Duration && opening;
        public bool Moving=>seconds!=(opening?Duration:0);
        public bool Spring=>safe && Moving;
        public double Progress=>seconds/Duration;
        public double Spread=>math.smoothstep(0d,SpreadSeconds,seconds);
        public double Roll=>roll*math.smoothstep(SpreadSeconds,Duration,seconds);
        public double HalfAngle=>(1-Spread)*(.5*math.PI);
        public double Pitch=>2*(HalfWidth*math.cos(HalfAngle)+Offset*math.sin(HalfAngle));
        public double Extension=>math.saturate((Pitch-2*Offset)/(2*HalfWidth-2*Offset));
        public double Slider=>Offset*math.cos(HalfAngle)-HalfWidth*math.sin(HalfAngle);
        internal double Remaining=>opening?Duration-seconds:seconds;
        internal bool Valid=>part>0 && seconds>=0 && seconds<=Duration && math.isfinite(roll) &&
            (!safe || !opening && !Stowed);

        internal void Order(bool extend,bool protect=false)
        {
            opening=extend;
            // Under overload an independent spring retracts even with no bus.
            safe=!opening && !Stowed && (safe || protect);
        }

        internal void Track(double radians)
        {
            if(!opening)return;
            // Keep the pivot parked while the leaves are folded. Unwrap the
            // roll when tracking through the -pi/+pi boundary mid-stroke.
            if(seconds<=SpreadSeconds || Ready)roll=radians;
            else roll+=math.atan2(math.sin(radians-roll),math.cos(radians-roll));
        }

        internal double Advance(double budget)
        {
            double left=Remaining;
            double used=math.min(left,budget);
            seconds=left-used<1e-10?(opening?Duration:0):seconds+(opening?used:-used);
            if(Stowed){safe=false;roll=0;}
            return used;
        }
    }
}
