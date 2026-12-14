using System;
using OrbitalApes.Planets;
using Unity.Mathematics;

namespace OrbitalApes.Demo
{
    public enum ExploreMode { Orbit, Flight, Surface }

    // Geodetic bookmarks follow the body, even if it has moved since saving.
    [Serializable]
    public struct Viewpoint
    {
        public string name;
        public double lat,lon,agl,bearing,tilt,fov;
        public Viewpoint(string name,double lat,double lon,double agl,double bearing=0,double tilt=28,double fov=55)
        {
            this.name=name;this.lat=lat;this.lon=lon;this.agl=agl;
            this.bearing=bearing;this.tilt=tilt;this.fov=fov;
        }
        public bool Valid=>math.all(math.isfinite(new double3(lat,lon,agl))) &&
            math.all(math.isfinite(new double3(tilt,bearing,fov))) && math.abs(lat)<=90 &&
            math.abs(lon)<=180 && agl>=1 && agl<=1e10 && math.abs(tilt)<=90 && fov>=20 && fov<=95;
    }

    // Position, local horizon and target are in rotating planet space (metres).
    public sealed class SurveyRig
    {
        readonly PlanetAtlas atlas;
        readonly double radius;
        double3 up,nose,velocity,pivot,arm,tangent;
        double pitch,range,wanted;
        bool centred;
        public ExploreMode Mode {get;private set;}
        public double3 Position {get;private set;}
        public double3 Forward {get;private set;}
        public double3 Top {get;private set;}
        public double Clearance {get;private set;}
        public double Fov {get;private set;}
        public double Speed {get;private set;}
        public bool Limited {get;private set;}
        public bool Flying=>duration>0;
        public double Gain=1,Sensitivity=.16;
        public bool Smooth=true;
        public double Cruise=>math.clamp(.38*Clearance,2,2e8)*Gain;
        public SurveyRig(PlanetAtlas atlas,double radius)
        {
            this.atlas=atlas;this.radius=radius;
            Go(new Viewpoint("Элирия",10,-35,2.4e6,0,90));
            Orbit(default);
        }

        double Height(double3 n)=>radius+atlas.Sample(n,radius,out _);
        static double3 Flat(double3 n,double3 v)=>math.normalizesafe(v-n*math.dot(n,v),North(n));
        static double3 North(double3 n)=>math.normalizesafe(new double3(0,1,0)-n*n.y,new double3(0,0,math.sign(n.y)));
        public Viewpoint Point(string title)
        {
            double2 uv=PlanetAtlas.UV(up);
            var north=North(up);
            return new Viewpoint(title,90-180*uv.y,360*uv.x-180,Clearance,
                math.degrees(math.atan2(math.dot(nose,math.cross(up,north)),math.dot(nose,north))),pitch,Fov);
        }
        static double3 Turn(double3 n,double3 f,double degrees)=>
            f*math.cos(math.radians(degrees))+math.cross(n,f)*math.sin(math.radians(degrees));
        void Face()
        {
            double a=math.radians(pitch);
            Forward=nose*math.cos(a)-up*math.sin(a);
            Top=up*math.cos(a)+nose*math.sin(a);
        }
        void Place(Viewpoint p)
        {
            up=PlanetAtlas.Direction(p.lon,p.lat);
            nose=Turn(up,North(up),p.bearing);
            Clearance=p.agl;Position=up*(Height(up)+Clearance);
            pitch=p.tilt; Fov=p.fov;
            Face();
        }
        public void Go(Viewpoint point)
        {
            if(!point.Valid) throw new ArgumentOutOfRangeException(nameof(point));
            Stop();Limited=false;Mode=ExploreMode.Surface;
            Place(point);
        }
        public void Stop(){duration=0;velocity=default;Speed=0;wanted=range;}
        public void SetMode(ExploreMode mode)
        {
            Stop();
            if(mode==ExploreMode.Orbit)
            {
                if(!Pick(Forward)) Orbit(default);
            }
            else Mode=mode;
        }
        public bool Pick(double3 ray)
        {
            ray=math.normalizesafe(ray);
            double b=-math.dot(Position,ray);
            if(b<=0) return false;
            double outer=radius+12000;
            double h=b*b-math.lengthsq(Position)+outer*outer;
            if(h<0) return false;
            double start=math.max(0,b-math.sqrt(h)),lo=start;
            // March only the shell in front of the limb, refine the first crossing.
            for(int i=1;i<=128;i++)
            {
                double hi=start+(b-start)*math.pow(i/128d,3);
                var p=Position+ray*hi;
                if(math.length(p)<=Height(math.normalizesafe(p,up)))
                {
                    for(int j=0;j<36;j++)
                    {
                        double m=(lo+hi)*.5;
                        p=Position+ray*m;
                        if(math.length(p)>Height(math.normalizesafe(p,up))) lo=m;else hi=m;
                    }
                    Orbit(Position+ray*lo);
                    return true;
                }
                lo=hi;
            }
            return false;
        }
        public void Orbit(double3 target)
        {
            Stop();Mode=ExploreMode.Orbit;
            pivot=target;centred=math.lengthsq(target)<1;
            var axis=centred?up:math.normalize(target);
            arm=math.normalize(Position-target);
            tangent=Flat(arm,Top);
            range=wanted=centred?Clearance:math.max(1,math.distance(Position,pivot));
            if(!centred && math.dot(arm,axis)<0) arm=math.normalize(arm-axis*math.dot(arm,axis)+axis*.03);
            PoseOrbit();
        }
        void PoseOrbit()
        {
            var p=centred?arm*(Height(arm)+range):pivot+arm*range;
            up=math.normalize(p);
            double floor=Height(up);
            Clearance=math.length(p)-floor;
            Limited=Clearance<1;
            Clearance=math.max(1,Clearance);
            Position=up*(floor+Clearance);
            Forward=math.normalizesafe(pivot-Position,-up);
            Top=Flat(Forward,tangent);
            pitch=math.degrees(math.asin(math.clamp(-math.dot(up,Forward),-1,1)));
            nose=math.abs(pitch)>89.999?Top:Flat(up,Forward);
        }
        void OrbitStep(double dt,double2 look,double2 pan,double wheel)
        {
            wanted=math.clamp(wanted*math.exp(-wheel*.17),1,1e10);
            range=math.exp(math.lerp(math.log(range),math.log(wanted),Smooth?1-math.exp(-13*dt):1));
            if(centred)
            {
                var right=math.cross(tangent,-arm);
                var move=right*look.x+tangent*look.y;
                double a=math.radians(math.length(move));
                arm=math.normalize(arm*math.cos(a)+math.normalizesafe(move)*math.sin(a));
                tangent=Flat(arm,tangent);
            }
            else
            {
                var axis=math.normalize(pivot);
                var horizontal=math.abs(math.dot(arm,axis))>.999999?-tangent:Flat(axis,arm);
                horizontal=Turn(axis,horizontal,-look.x);
                double a=math.clamp(math.asin(math.saturate(math.dot(arm,axis)))+math.radians(look.y),.015,math.PI*.5);
                arm=horizontal*math.cos(a)+axis*math.sin(a);
                tangent=axis*math.cos(a)-horizontal*math.sin(a);
            }
            if(math.any(pan!=0))
            {
                var n=centred?arm:math.normalize(pivot);
                var next=math.normalize(n*radius-(math.cross(tangent,-arm)*pan.x+Flat(n,tangent)*pan.y)*math.min(range,radius*3));
                if(centred) arm=next;else pivot=next*Height(next);
                tangent=Flat(arm,tangent);
            }
            PoseOrbit();
        }

        Viewpoint start,end;
        double elapsed,duration,angle;
        double3 first,along,startFacing;
        double turn;
        public void Fly(Viewpoint point,double seconds)
        {
            if(!point.Valid || !math.isfinite(seconds) || seconds<=0) throw new ArgumentOutOfRangeException();
            Stop();Mode=ExploreMode.Surface;
            start=Point("");end=point;first=up;
            var dest=PlanetAtlas.Direction(end.lon,end.lat);
            angle=math.acos(math.clamp(math.dot(first,dest),-1,1));
            along=math.abs(math.sin(angle))<1e-10?nose:Flat(first,dest);
            // Parallel transport along the great circle, then interpolate the
            // remaining heading. Geographic north itself flips at a pole.
            startFacing=nose;
            double3 atEnd=Transport(angle,first,along,startFacing);
            double3 goal=Turn(dest,North(dest),end.bearing);
            turn=math.degrees(math.atan2(math.dot(math.cross(atEnd,goal),dest),math.dot(atEnd,goal)));
            duration=seconds;elapsed=0;
        }
        static double3 Transport(double a,double3 from,double3 dir,double3 v)=>
            v+math.dot(v,dir)*((math.cos(a)-1)*dir-math.sin(a)*from);

        void Advance(double dt)
        {
            elapsed+=dt;
            if(elapsed>=duration){Go(end);return;}
            double t=math.smoothstep(0,1,elapsed/duration);
            double3 n=first*math.cos(angle*t)+along*math.sin(angle*t);
            var uv=PlanetAtlas.UV(n);
            double arc=math.min(2*radius,.22*angle*radius)*math.pow(math.sin(math.PI*t),2);

            Place(new Viewpoint("",90-uv.y*180,uv.x*360-180,
                math.exp(math.lerp(math.log(start.agl),math.log(end.agl),t))+arc,
                0,math.lerp(start.tilt,end.tilt,t),math.lerp(start.fov,end.fov,t)));
            nose=Turn(up,Transport(angle*t,first,along,startFacing),turn*t);
            Face();
        }

        public void Step(double dt,double3 keys,double2 look,double2 pan,double wheel,bool boost=false)
        {
            if(dt<=0) return;
            dt=math.min(dt,.1);
            var old=Position;
            if(math.any(keys!=0)||math.any(look!=0)||wheel!=0||math.any(pan!=0)) duration=0;
            if(Flying) Advance(dt);
            else if(Mode==ExploreMode.Orbit) OrbitStep(dt,look,pan,wheel);
            else
            {
                Gain=math.clamp(Gain*math.exp(.18*wheel),.01,100);
                nose=Turn(up,nose,look.x);
                pitch=math.clamp(pitch-look.y,-90,90);
                var target=math.normalizesafe(keys)*(Cruise*(boost?5:1));
                velocity=math.lerp(velocity,target,Smooth?1-math.exp(-10*dt):1);
                var move=velocity*dt;
                var next=math.normalize(Position+math.cross(up,nose)*move.x+nose*move.z);
                double floor=Height(next);
                double current=Mode==ExploreMode.Surface?Clearance:math.length(Position)-floor;
                double a=current+move.y;
                Limited=a<1;
                Clearance=math.clamp(a,1,1e10);
                if(Limited) velocity.y=math.max(0,velocity.y);
                up=next;nose=Flat(up,nose);
                Position=next*(floor+Clearance);Face();
            }
            Speed=math.distance(old,Position)/dt;
        }
    }
}
