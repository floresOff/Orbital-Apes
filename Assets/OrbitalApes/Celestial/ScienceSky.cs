using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Ideal tracking optics. The target centre must be visible past the solid limbs.
    // No claim about atmospheric refraction, terrain occultation or optical magnification.
    public readonly struct ScienceSky
    {
        public readonly SkyDirection Direction;
        public readonly string Obstacle;
        public readonly double Range,RangeRate;
        public ScienceSky(in ScienceSite site,int target)
        {
            if(target==site.Primary || (uint)target>=site.Frame.System.Count)
                throw new ArgumentOutOfRangeException(nameof(target));
            var host=site.Frame[site.Primary];
            var body=site.Frame[target];
            var sky=new SolarSite(site.FixedUp,math.length(site.Local.Position));
            Direction=sky.Observe(host,body);
            var ray=body.Position-host.Position-site.Local.Position;
            Range=math.length(ray);
            RangeRate=math.dot(Direction.Direction,body.Velocity-host.Velocity-site.Local.Velocity);
            Obstacle=null;
            for(int i=0;i<site.Frame.System.Count;i++)
            {
                if(i==target)continue;
                var b=site.Frame[i];
                var vector=b.Position-host.Position-site.Local.Position;
                double along=math.dot(vector,Direction.Direction);
                if(along<=0 || along>=Range)continue;
                if(math.lengthsq(vector-Direction.Direction*along)<b.Body.Radius*b.Body.Radius)
                {
                    Obstacle=b.Body.Name;
                    return;
                }
            }
        }

        public static int Next(in ScienceSite site,int start,int step,bool visible)
        {
            if(step!=-1 && step!=1)throw new ArgumentOutOfRangeException(nameof(step));
            int n=site.Frame.System.Count;
            if(n<2)throw new InvalidOperationException("No sky targets");
            for(int j=1;j<=n;j++)
            {
                int i=(n+start+step*j)%n;
                if(i!=site.Primary && (!visible || new ScienceSky(site,i).Obstacle==null))return i;
            }
            return start==site.Primary || start<0? (site.Primary+1)%n:start;
        }
    }
}
