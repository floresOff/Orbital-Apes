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
        public const int DetailVersion=3;
        public const uint DetailSeed=0xE171A006;
        public const double ReferenceRadius=1200000;
        [HideInInspector] public byte[] protection;
        [HideInInspector] public string protectionHash;
        public bool HasVenets { get; internal set; }
        public bool Ocean(double3 n)
        {
            bool ocean=At(n).Water==0;
            if(!HasVenets || math.distancesq(n,VenetsRelief.Up)>.000011) return ocean;
            var q=VenetsRelief.Project(n);
            return Sample(n,ReferenceRadius,out _)<=0 && (ocean ||
                VenetsRelief.Fade(math.length(q))>.5 && VenetsRelief.Bed(q.x,q.y)<=0);
        }

        public DetailMode Mode { get; private set; }
        public double Intensity { get; private set; }
        public double Ruggedness { get; private set; }
        bool reference;
        public TerrainStyle Style { get; private set; }
        public double Extra => Mode==DetailMode.Canonical ? 0 : Intensity*TerrainDetail.Limit;

        // A per-surface read-only view. No mutation of the ScriptableImporter asset
        // or copies of its CPU data. The owning surface releases the view.
        public PlanetAtlas WithDetail(DetailMode mode,double intensity=1,double ruggedness=1,bool referencePath=false,
            TerrainStyle style=TerrainStyle.R2Balanced,bool includeVenets=false)
        {
            Prepare();
            if ((uint)style>4 || (uint)mode>2 || !(intensity>=0 && intensity<=1) || !(ruggedness>=0 && ruggedness<=1) || protection?.Length!=Width*Height)
                throw new ArgumentOutOfRangeException();
            var view=CreateInstance<PlanetAtlas>();
            view.hideFlags=HideFlags.HideAndDontSave;
            view.version=version;
            view.map=map;
            view.checksum=checksum;
            view.sites=sites;
            view.pixels=pixels;
            view.protection=protection;
            view.protectionHash=protectionHash;
            view.HasVenets=HasVenets || includeVenets;
            view.Mode=mode;
            view.Intensity=intensity;
            view.Ruggedness=ruggedness;
            view.reference=referencePath;
            view.Style=style;
            return view;
        }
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
            if (protection!=null && protection.Length!=0 &&
                (protection.Length!=Width*Height || Digest(protection)!=protectionHash))
                throw new InvalidOperationException("Detail mask checksum mismatch");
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

        public double Sample(double3 n, double radius, out double3 normal) =>
            Sample(n,radius,out normal,out _);

        static Field Blend(int a,int b,int c,int d,int bit,Field u,Field v)
        {
            int aa=(a&bit)==0?0:1,bb=(b&bit)==0?0:1,cc=(c&bit)==0?0:1,dd=(d&bit)==0?0:1;
            if (aa==bb && bb==cc && cc==dd) return aa;
            Field top=aa+u*(bb-aa),bottom=cc+u*(dd-cc);
            return top+v*(bottom-top);
        }

        Field Continent(int x,int y,int code,Field u,Field v)
        {
            int Is(int i,int j)=>pixels[Index(i,j)+1]>>4==code ? 1 : 0;
            int a=Is(x,y),b=Is(x+1,y),c=Is(x,y+1),d=Is(x+1,y+1);
            Field top=a+u*(b-a),bottom=c+u*(d-c);
            return top+v*(bottom-top);
        }

        // Diagnostic channels: fine height in metres, coast, river, landmark.
        public double Sample(double3 n,double radius,out double3 normal,out Vector4 diagnostics) =>
            Sample(n,radius,out normal,out diagnostics,out _,out _);

        public double Sample(double3 n,double radius,out double3 normal,out Vector4 diagnostics,out double3 broad,out double rugged)
        {
            diagnostics=default;
            rugged=0;
            double3 fine=default;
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
                var south=math.cross(n,east);
                var slope=(east*du+south*dv)*(Height/Math.PI);
                if (Mode!=DetailMode.Canonical)
                {
                    const double scale=Height/Math.PI/ReferenceRadius;
                    Field fx=Field.Ease(new Field(u,east*(scale/cos)));
                    Field fy=Field.Ease(new Field(v,south*scale));
                    int aa=protection[Index(x,y)>>2],bb=protection[Index(x+1,y)>>2];
                    int cc=protection[Index(x,y+1)>>2],dd=protection[Index(x+1,y+1)>>2];
                    Field coast=Blend(aa,bb,cc,dd,1,fx,fy), river=Blend(aa,bb,cc,dd,2,fx,fy);
                    Field site=Blend(aa,bb,cc,dd,4,fx,fy);
                    diagnostics=new Vector4(0,(float)coast.H,(float)river.H,(float)site.H);
                    Field weight=(1-coast)*(1-river)*(1-site)*Intensity;
                    if (weight.H>0 && h>0)
                    {
                        // Fade the last polar cap to the atlas pole normal.
                        weight*=Field.Ease(new Field(cos*100,south*(100*n.y/ReferenceRadius)));
                        var basis=new Field(h,slope/ReferenceRadius);
                        Field change,local;
                        if (Style==TerrainStyle.V1Character)
                        {
                            change=TerrainDetail.Original(n*ReferenceRadius,basis,weight*Ruggedness,
                                Continent(x,y,1,fx,fy),Continent(x,y,3,fx,fy),Continent(x,y,4,fx,fy),
                                Continent(x,y,5,fx,fy),Mode,out local);
                            rugged=Ruggedness*weight.H;
                        }
                        else change=TerrainDetail.Evaluate(n*ReferenceRadius,basis,
                            weight,fx,fy,aa>>3,bb>>3,cc>>3,dd>>3,Mode,Ruggedness,reference,Style,out local,out rugged);
                        diagnostics.x=(float)local.H;
                        fine=ReferenceRadius*(local.D-n*math.dot(n,local.D));
                        h+=change.H;
                        slope+=ReferenceRadius*(change.D-n*math.dot(n,change.D));
                    }
                }
                if(HasVenets)
                {
                    if(math.distancesq(n,VenetsRelief.Up)<.000011)
                        fine*=1-VenetsRelief.Fade(math.length(VenetsRelief.Project(n)));
                    VenetsRelief.Apply(n,ref h,ref slope);
                }
                normal=math.normalize(n-slope/(radius+h));
                broad=math.normalize(n-(slope-fine)/(radius+h));
            }
            else broad=n;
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
            if(HasVenets && math.distance(n,VenetsRelief.Up)<=chord+.0032)
            {
                low=0;
                high=math.max(high,900);
            }
            if (high>0 && Extra>0)
            {
                low=math.max(0,low-Extra);
                high=math.min(MaxHeight,high+Extra);
            }
        }

        public double Elevation(double3 n) => Sample(n,1,out _);
    }
}
