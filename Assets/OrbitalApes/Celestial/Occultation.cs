using System;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public readonly struct MoonPhase
    {
        public readonly double3 Sun, Observer, BrightLimb;
        public readonly double Angle, Fraction;
        public MoonPhase(CelestialSnapshot frame,int body,double3 eye)
        {
            double3 centre=frame[body].Position;
            Sun=math.normalize(frame[0].Position-centre);
            Observer=math.normalizesafe(eye-centre);
            double c=math.clamp(math.dot(Sun,Observer),-1,1);
            Angle=Math.Acos(c);
            Fraction=.5*(1+c);
            // Points on the terminator satisfy dot(surface normal,Sun)=0.
            BrightLimb=math.normalizesafe(Sun-c*Observer);
        }
    }

    public static class Occultation
    {
        internal static double Visible(CelestialSnapshot frame,double3 eye,int exclude,double3 sun,double distance,double angle)
        {
            Span<double3> circles=stackalloc double3[frame.System.Count];
            int count=0;
            double3 x=default,y=default;
            double slope=Math.Tan(angle),secant=1/Math.Cos(angle);
            for(int i=1;i<frame.System.Count;i++)
            {
                if(i==exclude) continue;
                var b=frame[i];
                double3 v=b.Position-eye;
                double z=math.dot(sun,v);
                if(z<=0 || z>=distance) continue;
                double miss=math.length(math.cross(sun,v));
                if(miss>b.Body.Radius+z*Math.Tan(angle)+b.Body.Radius*(1/Math.Cos(angle)-1)) continue;
                double sep=Math.Atan2(miss,z);
                double r=StellarLight.DiskRadius(b.Body.Radius,math.length(v));
                if(sep>=r+angle) continue;
                if(r>=angle+sep) return 0;
                if(count==0)
                {
                    x=math.normalize(math.cross(sun,Math.Abs(sun.y)<.8?new double3(0,1,0):new double3(1,0,0)));
                    y=math.cross(sun,x);
                }
                double k=miss>0 ? sep/miss : 0;
                circles[count++]=new double3(k*math.dot(x,v),k*math.dot(y,v),r)/angle;
            }
            return VisibleArea(circles.Slice(0,count));
        }

        // Union clipped to unit photosphere. Integrate oriented boundary arcs by Green's theorem.
        // Each (x,y,r) is in units of angular stellar radii in the observer's tangent plane.
        public static double VisibleArea(ReadOnlySpan<double3> disks)
        {
            int n=disks.Length;
            if(n==0) return 1;
            if(n==1) return StellarLight.Uncovered(1,disks[0].z,math.length(disks[0].xy));
            for(int i=0;i<n;i++) if(disks[i].z>=1+math.length(disks[i].xy)) return 0;
            double area=0;
            Span<double> cuts=stackalloc double[2*n+2];
            const double turn=2*Math.PI;
            var star=new double3(0,0,1);
            for(int i=0;i<=n;i++)
            {
                var a=i==n?star:disks[i];
                if(a.z<=0 || (i<n && math.length(a.xy)>=1+a.z)) continue;
                int m=2;
                cuts[0]=0; cuts[1]=turn;
                bool skip=false;
                for(int j=0;j<=n;j++)
                {
                    if(i==j) continue;
                    var b=j==n?star:disks[j];
                    double2 v=b.xy-a.xy;
                    double d=math.length(v);
                    if(i<n && j<n && d+a.z<=b.z && (d>0 || a.z<b.z || j<i)){skip=true;break;}
                    if(d>=a.z+b.z || d<=Math.Abs(a.z-b.z)) continue;
                    double centre=Math.Atan2(v.y,v.x);
                    double half=Math.Acos(math.clamp((d*d+a.z*a.z-b.z*b.z)/(2*d*a.z),-1,1));
                    cuts[m++]=(centre-half+turn)%turn;
                    cuts[m++]=(centre+half+turn)%turn;
                }
                if(skip) continue;
                for(int j=1;j<m;j++)
                    for(int k=j;k>0 && cuts[k]<cuts[k-1];k--)
                        (cuts[k],cuts[k-1])=(cuts[k-1],cuts[k]);
                for(int j=1;j<m;j++)
                {
                    double l=cuts[j-1],r=cuts[j],mid=.5*(l+r);
                    var p=a.xy+a.z*new double2(Math.Cos(mid),Math.Sin(mid));
                    if(i<n && math.lengthsq(p)>1+1e-14) continue;
                    bool covered=false;
                    for(int k=0;k<n;k++)
                    {
                        if(k==i || math.all(disks[k]==a) && i<n) continue;
                        if(math.distancesq(p,disks[k].xy)<disks[k].z*disks[k].z-1e-14){covered=true;break;}
                    }
                    if(covered!=(i==n)) continue;
                    area+=.5*a.z*(a.z*(r-l)+a.x*(Math.Sin(r)-Math.Sin(l))-a.y*(Math.Cos(r)-Math.Cos(l)));
                }
            }
            return math.saturate(1-area/Math.PI);
        }
    }
}
