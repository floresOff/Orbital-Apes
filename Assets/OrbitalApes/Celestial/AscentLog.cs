using System;
using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Celestial
{
    // Display samples only. Never rewind or integrate a ship from these.
    [Serializable]
    public struct FlightSample
    {
        public float seconds,metres,pascals;
    }

    [Serializable]
    public sealed class AscentLog
    {
        public const int Limit=64,Window=600;
        [SerializeField] List<FlightSample> samples=new();
        [SerializeField] double lift=-1,until,step=.5,highest,peak,perigee,apogee;
        [SerializeField] bool finished;
        [SerializeField] ulong startParts;
        [SerializeField] int pieces;
        [SerializeField] double mass;
        [SerializeField] string lab,pack,design;

        public int Count=>samples.Count;
        public FlightSample this[int index]=>samples[index];
        public double Highest=>highest;
        public double Peak=>peak;
        public double Elapsed=>until;
        public double Periapsis=>perigee;
        public double Apoapsis=>apogee;
        public int Pieces=>pieces;
        public string Blueprint=>design;
        public double Mass=>mass;
        public ulong StartParts=>startParts;
        public bool Source(string id)=>!string.IsNullOrEmpty(id) && (id==lab || id==pack);

        internal AscentLog(in LaunchQuote invoice,ulong blueprints,string payload)
        {
            mass=invoice.Mass;pieces=invoice.Parts;startParts=blueprints;lab=payload;
        }

        internal AscentLog Copy()
        {
            var a=(AscentLog)MemberwiseClone();
            a.samples=new List<FlightSample>(samples);
            return a;
        }

        internal void Validate()
        {
            if(pieces<=0 || !double.IsFinite(mass) || mass<=0 ||
               !double.IsFinite(lift+until+step+highest+peak+perigee+apogee) ||
               highest<0 || peak<0 || lift< -1 || until<0 || step<.5 ||
               perigee<0 || apogee<perigee || samples==null || samples.Count>Limit ||
               !string.IsNullOrEmpty(lab) && !Guid.TryParseExact(lab,"N",out _) ||
               !string.IsNullOrEmpty(pack) && !Guid.TryParseExact(pack,"N",out _))
                throw new InvalidDataException("Ascent log");
            double prev=-1;
            foreach(var p in samples)
            {
                if(!float.IsFinite(p.seconds+p.metres+p.pascals) || p.seconds<0 || p.seconds<=prev ||
                   p.seconds>Window || p.pascals<0 || p.seconds>until+.001)
                    throw new InvalidDataException("Ascent sample");
                prev=p.seconds;
            }
        }

        internal void Observe(ProbeFlight ship,string field)
        {
            if(string.IsNullOrEmpty(design))design=ship.Vehicle.Blueprint;
            if(string.IsNullOrEmpty(pack) && Guid.TryParseExact(field,"N",out _))pack=field;
            if(finished || !ship.Motor.Released)return;
            if(lift<0)lift=ship.Elapsed;
            double seconds=ship.Elapsed-lift;
            if(seconds<until)return;
            until=seconds;
            double metres=math.length(ship.Working.Position)-math.length(ship.Stand);
            double q=ship.Loads.Dynamic;
            highest=Math.Max(highest,metres);
            peak=Math.Max(peak,q);
            finished=ship.Wrecked || ship.Recovery.Hull.Failed || ship.Recovery.Success;
            if(ship.CanDrift && ship.Recovery.Phase==ReturnPhase.None)
            {
                var orbit=ship.CurrentOrbit;
                double r=ship.System[ship.Launch.Primary].Radius;
                perigee=Math.Max(0,orbit.Periapsis-r);
                apogee=Math.Max(perigee,orbit.Apoapsis-r);
            }
            if(seconds>Window || Count>0 && (seconds<=samples[Count-1].seconds+.001 ||
               !finished && seconds<samples[Count-1].seconds+step))return;
            // Decimate old samples in place, keeping real timestamps. The
            // running maxima above are independent of this display budget.
            if(Count==Limit)
            {
                for(int i=1;i<Limit/2;i++)samples[i]=samples[2*i];
                samples.RemoveRange(Limit/2,Limit/2);
                step*=2;
            }
            samples.Add(new FlightSample{seconds=(float)seconds,metres=(float)metres,pascals=(float)q});
        }
    }

    public sealed partial class SpaceProgram
    {
        // Do not write on every rendered frame. Publish a copy of the running
        // profile alongside milestones, checkpoints and changes of command.
        AscentLog liveAscent;
        long sampledLaunch;

        public AscentLog Profile(int i)
        {
            var flight=Flight(i);
            return sampledLaunch==flight.launch && liveAscent!=null?liveAscent:flight.Log;
        }

        void ObserveAscent(in Expedition flight,ProbeFlight sim,string field)
        {
            if(flight.Log==null)return;
            if(liveAscent==null || sampledLaunch!=flight.launch)
            {
                sampledLaunch=flight.launch;liveAscent=flight.Log.Copy();
            }
            liveAscent.Observe(sim,field);
        }

        void FileAscent(Record next)
        {
            if(liveAscent==null || ControlIndex(next)<0)return;
            var flight=next.missions.flights[ControlIndex(next)];
            if(flight.launch!=sampledLaunch)return;
            flight.profile=liveAscent.Copy();
            next.missions.flights[ControlIndex(next)]=flight;
        }
    }
}
