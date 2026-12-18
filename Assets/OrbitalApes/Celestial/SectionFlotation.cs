using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public sealed partial class LooseSection
    {
        internal double3 WaterRunout;
        const double SettleSeconds=5;

        // A damped aftermath for wreckage with trapped gas. It is not the
        // four-ring displacement and self-righting model of a piloted C1.
        internal void BeginFloat(BodyRotation body,IContactSurface terrain)
        {
            var up=math.normalize(Rest);
            var relative=State.Velocity-math.cross(body.Spin,State.Position);
            var local=math.mul(math.transpose(body.Axes),relative);
            var skid=local-up*math.dot(local,up);
            double speed=math.length(skid);
            if(speed<.0001)return;
            // Initially follow the tangential impact impulse. Stop at the
            // last wet point if the runout would cross the shore.
            var heading=skid/speed;
            double distance=math.min(12,speed*SettleSeconds/4);
            var sea=terrain as ISeaLevel;
            int samples=(int)math.ceil(distance/.4);
            for(int i=1;i<=samples;i++)
            {
                var delta=heading*(distance*i/samples);
                if(sea==null || !sea.Ocean(math.normalize(Rest+delta)))break;
                WaterRunout=delta;
            }
        }

        // Fill of a lying round section. A torn tank retains a smaller
        // fraction of its envelope than an intact one. Open parts mostly flood.
        double FloatHeight()
        {
            double volume=0;
            foreach(var p in Parts)
            {
                var spec=p.Spec;
                double gas=spec.Capacity>0?(Charred?.18:.88):spec.Motor?.22:.32;
                volume+=math.PI*spec.Radius*spec.Radius*spec.Height*gas;
            }
            double fraction=math.clamp(Mass/(1000*volume),.12,.54);
            double lo=-1,hi=1;
            for(int i=0;i<14;i++)
            {
                double level=(lo+hi)*.5;
                double wet=(math.acos(level)-level*math.sqrt(1-level*level))/math.PI;
                if(wet>fraction)lo=level;else hi=level;
            }
            return (lo+hi)*.5*math.sqrt(Front/math.PI);
        }

        double? waterline;
        AirNode WaterPose(BodyDefinition primary,BodyRotation body,SimulationInstant date)
        {
            double elapsed=(double)(date.Total-Strike.Time.Total);
            double f=math.saturate(elapsed/SettleSeconds);
            double l=1-f,cube=l*l*l;
            double slip=1-l*cube,slide=4*cube/SettleSeconds;
            double settle=1-(1+4*f)*l*cube,rate=20*f*cube/SettleSeconds;
            var up=math.normalize(Rest);
            var vertical=math.dot(RestAxes.c2,up);
            var tangent=RestAxes.c2-up*vertical;
            var direction=math.normalizesafe(WaterRunout,RestAxes.c0);
            if(math.lengthsq(tangent)<.05)tangent=direction-up*math.dot(up,direction);
            tangent=math.normalizesafe(tangent);
            var axis=math.normalizesafe(math.cross(RestAxes.c2,tangent));
            double angle=math.acos(math.clamp(math.dot(RestAxes.c2,tangent),-1,1));
            var roll=DriftAxes(RestAxes,axis,angle*settle);
            double z=math.length(Rest)-primary.Radius;
            double target=waterline??=FloatHeight();
            double rebound=.12*math.sin(5.1*elapsed)*f*cube*8;
            double rocking=.96*(5.1*math.cos(5.1*elapsed)*f*cube+
                math.sin(5.1*elapsed)*(cube-3*f*l*l)/SettleSeconds);
            var point=Rest+slip*WaterRunout+up*((target-z)*settle+rebound);
            var speed=slide*WaterRunout+up*((target-z)*rate+rocking);
            var p=math.mul(body.Axes,point);
            var v=math.cross(body.Spin,p)+math.mul(body.Axes,speed);
            var spin=body.Spin+math.mul(body.Axes,axis)*(angle*rate);
            return new AirNode(p,v,math.mul(body.Axes,roll),spin,State.Heat);
        }
    }
}
