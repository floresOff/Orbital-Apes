using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    // Bounded ephemeris for the map. Only a separate numerical copy is stepped ahead.
    public sealed class ProbePrediction
    {
        public readonly TrajectorySegment Segment;
        public readonly OrbitalState[] Points;
        public readonly double Period,Duration,Spacing;
        public readonly bool Contact;
        public readonly SimulationInstant Epoch;
        public readonly int Count;
        public readonly double Eccentricity;
        public const int Subdivisions=360;

        public ProbePrediction(ProbeFlight live, CelestialSnapshot start,Color color,double limit=0)
        {
            var launch=live.Launch;
            int id=launch.Primary;
            Epoch=launch.Instant;
            var body=start[id].Body;
            var x=launch.RelativeTo(start,id);
            double r=math.length(x.Position);
            double alpha=2/r-math.lengthsq(x.Velocity)/body.Mu;
            double p=math.lengthsq(math.cross(x.Position,x.Velocity))/body.Mu;
            Eccentricity=Math.Sqrt(Math.Max(0,1-p*alpha));
            Period=alpha*r>1e-8 ? 2*Math.PI/Math.Sqrt(alpha*alpha*alpha*body.Mu) : 0;
            double span=limit>0 ? limit : Period>0 ? Math.Min(12000,Period) : 3800;
            var copy=new ProbeFlight(launch,start,live.Field.Multiple,live.Step);
            Spacing=span/Subdivisions;
            var data=new OrbitalState[Subdivisions+1];
            for(int i=0;i<data.Length;i++)
            {
                var t=SimulationInstant.FromSeconds(Epoch.Total+(decimal)(i*Spacing));
                var frame=CelestialEphemeris.EvaluateAll(start.System,t);
                if(!copy.Advance(frame,8192)) throw new InvalidOperationException("Forecast budget");
                Contact=copy.State.Status==FlightStatus.SphereContact;
                if(Contact) frame=CelestialEphemeris.EvaluateAll(start.System,copy.State.Instant);
                var value=copy.State.RelativeTo(frame,id);
                data[i]=new OrbitalState(value.Position,value.Velocity,0,0);
                Count=i+1;
                if(Contact) break;
            }
            Points=data;
            Duration=copy.Elapsed;
            var kind=Contact || live.Field.Multiple || Period>span ? PathKind.Timed :
                Period>0 ? PathKind.Closed : PathKind.Flyby;
            Segment=new TrajectorySegment(id,kind,color,Sample,Epoch,copy.State.Instant);
        }

        OrbitalState Sample(SimulationInstant instant)
        {
            double elapsed=(double)(instant.Total-Epoch.Total);
            if(elapsed>=Duration) return Points[Count-1];
            int i=math.min(Count-2,(int)(elapsed/Spacing));
            var a=Points[i];var b=Points[i+1];
            double h=i==Count-2?Duration-i*Spacing:Spacing;
            double t=math.clamp((elapsed-i*Spacing)/h,0,1);
            // Hermite reconstruction between numerical knots.
            var d=b.Position-a.Position;
            var u=3*d-h*(2*a.Velocity+b.Velocity);
            var v=h*(a.Velocity+b.Velocity)-2*d;
            return new OrbitalState(a.Position+t*(h*a.Velocity+t*(u+t*v)),
                a.Velocity+(t/h)*(2*u+3*t*v),0,0);
        }

        public Mesh Ribbon()=>Strip(Count,i=>
        {
            var t=i==Count-1?Segment.End.Value:SimulationInstant.FromSeconds(Epoch.Total+(decimal)(i*Spacing));
            return (Segment.At(t),(float)((double)(t.Total-Epoch.Total)/Duration));
        });

        public static Mesh Strip(int count,Func<int,(OrbitalState value,float phase)> at)
        {
            int Count=count;
            var vertices=new Vector3[2*Count];
            var normals=new Vector3[2*Count];
            var uv=new Vector2[2*Count];
            var indices=new int[6*(Count-1)];
            for(int i=0;i<Count;i++)
            {
                var (sample,phase)=at(i);
                int k=i*2;
                vertices[k]=vertices[k+1]=(Vector3)(float3)sample.Position;
                normals[k]=normals[k+1]=(Vector3)(float3)math.normalizesafe(sample.Velocity,-math.normalize(sample.Position));
                uv[k]=new Vector2(phase,1);uv[k+1]=new Vector2(phase,-1);
                if(i==Count-1) break;
                int j=6*i;
                indices[j]=k;indices[j+1]=k+1;indices[j+2]=k+2;
                indices[j+3]=k+1;indices[j+4]=k+3;indices[j+5]=k+2;
            }
            var mesh=new Mesh{name="Numerical arc",vertices=vertices,normals=normals,uv=uv,triangles=indices};
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
