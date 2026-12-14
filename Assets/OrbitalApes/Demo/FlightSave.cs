using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public sealed partial class AurelisView
    {
        const string FlightSlot="Aurelis.probe.1";
        [Serializable] sealed class Record
        {
            public string revision;
            public Trial trial;
            public bool multi;
            public int index,reference;
            public long epoch,instant;
            public int nanos,fraction;
            public double speed;
            public int[] steps;
            public double3[] positions,velocities;
        }

        public void SaveFlight()
        {
            int n=probes.Length;
            var record=new Record{revision=Snapshot.Revision,trial=Experiment,multi=MultiCheck,index=choice,
                reference=reference,epoch=ActiveProbeOrigin.Seconds,nanos=ActiveProbeOrigin.Nanos,
                instant=Snapshot.Instant.Seconds,fraction=Snapshot.Instant.Nanos,speed=customSpeed,
                steps=new int[n],positions=new double3[n],velocities=new double3[n]};
            for(int i=0;i<n;i++)
            {
                var sim=probes[i].Physics;
                record.steps[i]=sim.Steps;
                record.positions[i]=sim.Committed.Position;
                record.velocities[i]=sim.Committed.Velocity;
            }
            PlayerPrefs.SetString(FlightSlot,JsonUtility.ToJson(record));
            PlayerPrefs.Save();
        }

        public bool LoadFlight()
        {
            if(!PlayerPrefs.HasKey(FlightSlot)){flightNote="Нет сохранённого опыта";return false;}
            var r=JsonUtility.FromJson<Record>(PlayerPrefs.GetString(FlightSlot));
            if(r==null || r.revision!=Catalogue.Revision || (uint)r.trial>(int)Trial.Rotation ||
                (uint)r.reference>=Catalogue.Count || r.steps==null || r.steps.Length!=(r.trial==Trial.Race?3:1) ||
                (uint)r.index>=r.steps.Length || r.positions?.Length!=r.steps.Length || r.velocities?.Length!=r.steps.Length)
                return false;
            var start=new SimulationInstant(r.epoch,r.nanos);
            var instant=new SimulationInstant(r.instant,r.fraction);
            if(instant.Total<start.Total) return false;
            Clock.SetRate(0);
            Clock.Seek(start);
            Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,start);
            RunTrial(r.trial,r.speed,r.multi);
            choice=r.index;reference=r.reference;
            Clock.SetRate(0);
            Clock.Seek(instant);
            Snapshot=CelestialEphemeris.EvaluateAll(Catalogue,instant);
            for(int i=0;i<probes.Length;i++)
                probes[i].Physics.Restore(r.steps[i],new Cartesian(r.positions[i],r.velocities[i]));
            StepProbes();
            return true;
        }
    }
}
