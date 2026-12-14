using System;
using OrbitalApes.Celestial;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Demo
{
    public enum ForecastStatus { Pending, CentralConic, Numerical, Cancelled, Failed }

    // One cached, time-bounded arc per trajectory revision. Unity meshes are
    // created only after the final knot has been validated.
    public sealed class ProbePrediction
    {
        public TrajectorySegment Segment {get;private set;}
        public readonly OrbitalState[] Points=new OrbitalState[Subdivisions+1];
        public readonly double Period,Spacing,Eccentricity;
        public double Duration {get;private set;}
        public bool Contact {get;private set;}
        public readonly SimulationInstant Epoch;
        public readonly int Revision,Centre;
        public readonly string Id;
        public readonly bool Multiple;
        public ForecastStatus Status {get;private set;}
        public bool Ready=>Status==ForecastStatus.CentralConic || Status==ForecastStatus.Numerical;
        public int Count {get;private set;}
        public int Peri {get;private set;}
        public int Apo {get;private set;}
        public int Entry {get;private set;}=-1;
        public int Exit {get;private set;}=-1;
        public const int Subdivisions=360;
        readonly Color paint;
        readonly UniversalArc conic;
        readonly ProbeFlight copy;
        readonly CelestialSystem system;
        readonly double soi;
        readonly double span;

        public ProbePrediction(ProbeFlight live,CelestialSnapshot start,Color color,double limit=0,bool deferred=false,UniversalArc? proposal=null)
        {
            var launch=live.State;
            if(!launch.Instant.Equals(start.Instant)) throw new ArgumentException();
            Id=launch.Id;
            Revision=live.Revision;
            Centre=launch.Primary;
            Multiple=live.Field.Multiple;
            Epoch=launch.Instant;
            system=start.System;
            paint=color;
            soi=WarpSafety.Influence(system,Centre);
            conic=proposal??(live.Powered?live.CurrentOrbit:Multiple?new UniversalArc(launch.RelativeTo(start,Centre),system[Centre].Mu,Epoch):live.Arc);
            Eccentricity=conic.Eccentricity;
            Period=conic.Alpha*math.length(conic.Initial.Position)>1e-8?conic.Period:0;
            span=limit>0?limit:Period>0?Math.Min(12000,Period):3800;
            if(Multiple) copy=new ProbeFlight(launch,start,true,live.Step);
            else if(live.Powered)
            {
                double hit=conic.Crossing(system[Centre].Radius,false);
                if(hit<=span){Contact=true;span=hit;}
            }
            else if(live.Boundary.Pending && live.Remaining<=span)
            {
                Contact=live.Boundary.Kind==Hazard.Surface;
                span=live.Remaining;
            }
            Spacing=span/Subdivisions;
            if(span<=1e-6) Status=ForecastStatus.Failed;
            if(!deferred) while(Status==ForecastStatus.Pending) Work();
        }

        public void Cancel()=>Status=ForecastStatus.Cancelled;
        public bool Matches(ProbeFlight live)=>Id==live.State.Id && Revision==live.Revision &&
            Multiple==live.Field.Multiple && Centre==live.State.Primary && Status!=ForecastStatus.Cancelled;

        // A slice is at most four numerical steps or one conic evaluation.
        public void Work()
        {
            if(Status!=ForecastStatus.Pending) return;
            var t=SimulationInstant.FromSeconds(Epoch.Total+(decimal)(Count*Spacing));
            Cartesian x;
            if(Multiple)
            {
                var snapshot=CelestialEphemeris.EvaluateAll(system,t);
                if(!copy.Advance(snapshot,4)) return;
                Contact=copy.State.Status==FlightStatus.SphereContact;
                if(Contact)
                {
                    t=copy.State.Instant;
                    snapshot=CelestialEphemeris.EvaluateAll(system,t);
                }
                x=copy.State.RelativeTo(snapshot,Centre);
            }
            else if(!conic.TryAt(t,out x)){Status=ForecastStatus.Failed;return;}
            var next=new OrbitalState(x.Position,x.Velocity,0,0);
            Points[Count]=next;
            if(next.Radius<Points[Peri].Radius) Peri=Count;
            if(next.Radius>Points[Apo].Radius) Apo=Count;
            if(Count>0 && Multiple)
            {
                if(Points[Count-1].Radius>soi && next.Radius<=soi) Entry=Count;
                if(Points[Count-1].Radius<1.08*soi && next.Radius>=1.08*soi) Exit=Count;
            }
            Count++;
            if(Count<=Subdivisions && !(Multiple && Contact)) return;
            Duration=(double)(t.Total-Epoch.Total);
            var kind=Contact || Multiple || Period>span ? PathKind.Timed :
                Period>0 ? PathKind.Closed : PathKind.Flyby;
            Segment=new TrajectorySegment(Centre,kind,paint,Sample,Epoch,t);
            Status=Multiple?ForecastStatus.Numerical:ForecastStatus.CentralConic;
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
            var mesh=new Mesh{name="Forecast arc",vertices=vertices,normals=normals,uv=uv,triangles=indices};
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
