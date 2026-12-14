using System;
using OrbitalApes.Coordinates;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Providers sample exactly this ephemeris, never wall time or scene transforms.
    public interface IAccelerationSource
    {
        double3 MetresPerSecondSquared(CelestialSnapshot snapshot, double3 barycentricMetres);
    }

    public readonly struct BodyEnvironment
    {
        public readonly CelestialSnapshot Snapshot;
        public readonly int Index;
        public BodyState State => Snapshot[Index];
        public SimulationInstant Instant => Snapshot.Instant;
        public BodyDefinition Body => State.Body;
        public AtmosphereProfile? Atmosphere
        {
            get
            {
                var profile=AtmosphereProfile.For(Body.Id);
                return profile.Id==null ? (AtmosphereProfile?)null : profile;
            }
        }

        public BodyEnvironment(CelestialSnapshot snapshot,int index)
        {
            Snapshot=snapshot??throw new ArgumentNullException(nameof(snapshot));
            if((uint)index>=snapshot.System.Count) throw new ArgumentOutOfRangeException(nameof(index));
            Index=index;
        }

        // Height above catalogue radius, sampled in body-fixed coordinates by the terrain owner.
        public ReferenceFrame Surface(double3 bodyDirection,double elevationMetres) =>
            State.FixedFrame.Surface(bodyDirection,Body.Radius+elevationMetres);
    }
}
