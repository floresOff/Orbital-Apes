using System;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Planets
{
    [Serializable]
    public struct Landmark
    {
        public string id, name, kind;
        public double longitude, latitude;
        public double3 Direction => PlanetAtlas.Direction(longitude, latitude);
    }

    // One point-filtered linear texture. The top row in the source is row zero here too.
    public sealed class PlanetAtlas : ScriptableObject
    {
        public const int Width = 4096, Height = 2048, Version = 1;
        public const double MaxHeight = 6000;
        public int version;
        public string checksum;
        public Texture2D map;
        public Landmark[] sites;
        [NonSerialized] byte[] pixels;

        public void Prepare()
        {
            if (pixels != null) return;
            if (version != Version || !map || map.width != Width || map.height != Height ||
                map.format != TextureFormat.RGBA32 || map.mipmapCount != 1)
                throw new InvalidOperationException("Unsupported planetary atlas");
            var bytes = map.GetRawTextureData();
            if (Digest(bytes) != checksum) throw new InvalidOperationException("Atlas checksum mismatch");
            pixels = bytes;
        }

        public static string Digest(byte[] bytes)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        }

        public static double3 Direction(double longitude, double latitude)
        {
            double a = math.radians(longitude), b = math.radians(latitude);
            return new double3(math.sin(a)*math.cos(b), math.sin(b), -math.cos(a)*math.cos(b));
        }

        // Unit direction in body space. atan2 avoids the loss of latitude accuracy near poles.
        public static double2 UV(double3 n)
        {
            double r = math.sqrt(n.x*n.x+n.z*n.z);
            return new double2(r < 1e-14 ? .5 : math.frac(.5+math.atan2(n.x,-n.z)/(2*Math.PI)),
                               .5-math.atan2(n.y,r)/Math.PI);
        }

        static int Index(int x, int y) => ((x & (Width-1)) + Width*math.clamp(y,0,Height-1))*4;
        double Metres(int i) => (pixels[i+2]+256*pixels[i+3])*.25-8192;

        public readonly struct Region
        {
            public readonly int Water, Landmass, Relief, Biome, Climate;
            public readonly double Elevation;
            internal Region(byte r, byte g, double h)
            {
                Relief = r & 15;
                Climate = r >> 4;
                Biome = g & 15;
                int id = g >> 4;
                Water = id == 7 ? 2 : id == 0 ? 0 : 1;
                Landmass = id == 7 ? 0 : id;
                Elevation = h;
            }
        }

        public Region At(double3 n)
        {
            double2 uv = UV(n);
            int i = Index((int)(uv.x*Width),(int)(uv.y*Height));
            return new Region(pixels[i],pixels[i+1],Metres(i));
        }

        double H(int x, int y) => math.max(0, Metres(Index(x,y)));

        // Cubic B-spline. Nonnegative weights, partition of unity, analytic gradient.
        static double4 Weights(double t)
        {
            double q = 1-t;
            return new double4(q*q*q,4-6*t*t+3*t*t*t,1+3*t+3*t*t-3*t*t*t,t*t*t)/6;
        }
        static double4 Derivative(double t) =>
            new double4(-.5*(1-t)*(1-t),1.5*t*t-2*t,.5+t-1.5*t*t,.5*t*t);

        double4 Row(int x, int y) => new(H(x-1,y),H(x,y),H(x+1,y),H(x+2,y));

        public double Sample(double3 n, double radius, out double3 normal)
        {
            double2 p = UV(n)*new double2(Width,Height)-.5;
            int x = (int)math.floor(p.x), y = (int)math.floor(p.y);
            double u = p.x-x, v = p.y-y;
            var a = Row(x,y-1);
            var b = Row(x,y);
            var c = Row(x,y+1);
            var d = Row(x,y+2);
            var wx = Weights(u);
            var wy = Weights(v);
            var rows = new double4(math.dot(a,wx),math.dot(b,wx),math.dot(c,wx),math.dot(d,wx));
            double h = math.dot(rows,wy);
            double cos = math.sqrt(n.x*n.x+n.z*n.z);
            normal = n;
            if (cos > 1e-9)
            {
                var east = new double3(-n.z,0,n.x)/cos;
                double du = math.dot(a*wy.x+b*wy.y+c*wy.z+d*wy.w,Derivative(u))/cos;
                double dv = math.dot(rows,Derivative(v));
                normal = math.normalize(n-(east*du+math.cross(n,east)*dv)*(Height/Math.PI/(radius+h)));
            }
            return h;
        }

        // Cover the directional cap including both outer spline taps. Large caps
        // fall back to the full elevation envelope to bound work per split.
        public void Range(double3 n, double chord, out double low, out double high)
        {
            low = 0;
            high = MaxHeight;
            double angle = 2*math.asin(math.min(1,chord*.5));
            double cos = math.sqrt(n.x*n.x+n.z*n.z);
            if (angle > .026 || cos <= math.sin(angle)) return;
            int dx = (int)math.ceil(math.asin(math.sin(angle)/cos)*Height/Math.PI)+3;
            int dy = (int)math.ceil(angle*Height/Math.PI)+3;
            if (dx > 48) return;
            double2 uv = UV(n);
            int x = (int)(uv.x*Width), y = (int)(uv.y*Height);
            low = MaxHeight;
            high = 0;
            for (int j=y-dy;j<=y+dy;j++)
            for (int i=x-dx;i<=x+dx;i++)
            {
                double h = H(i,j);
                low = math.min(low,h);
                high = math.max(high,h);
            }
        }

        public double Elevation(double3 n) => Sample(n,1,out _);
    }
}
