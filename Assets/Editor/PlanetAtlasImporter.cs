using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor.AssetImporters;
using UnityEngine;
using OrbitalApes.Planets;

// Atlas input stays outside Assets. Commit the recipe and hashes, not the Library artifact.
[ScriptedImporter(4, "planetatlas")]
public sealed class PlanetAtlasImporter : ScriptedImporter
{
    const int W = PlanetAtlas.Width, H = PlanetAtlas.Height, N = W*H;
    const string Root = "Docs/WorldDesign/Elyria/";
    const string Recipe = "Assets/OrbitalApes/Demo/Elyria.planetatlas";

    static Dictionary<string,byte[]> Sources(string recipe)
    {
        string[] lines = File.ReadAllLines(recipe);
        if (lines[0] != PlanetAtlas.Version.ToString()) throw new InvalidDataException("Atlas version");
        var files = new Dictionary<string, byte[]>();
        for (int i=1;i<lines.Length;i++)
        {
            string[] entry = lines[i].Split(' ');
            string path = Root + entry[0];
            byte[] data = path.EndsWith(".png") ? File.ReadAllBytes(path)
                : Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("\r\n","\n"));
            if (PlanetAtlas.Digest(data) != entry[1]) throw new InvalidDataException("Atlas hash " + path);
            files.Add(entry[0],data);
        }
        return files;
    }

    [UnityEditor.MenuItem("Orbital Apes/Validate Atlas Sources")]
    public static void ValidateSources() => Sources(Recipe);

    // Lossless subset used by v1: non-interlaced gray8 or indexed4, one byte per filter step.
    static byte[] Decode(byte[] png)
    {
        int Int(int i) => png[i]<<24 | png[i+1]<<16 | png[i+2]<<8 | png[i+3];
        bool gray = png[24]==8 && png[25]==0;
        if (Int(16)!=W || Int(20)!=H || png[28]!=0 || !(gray || png[24]==4 && png[25]==3))
            throw new InvalidDataException("Atlas PNG format");
        using var buffer = new MemoryStream();
        for (int i=8;i<png.Length;i+=Int(i)+12)
            if (Int(i+4)==0x49444154) buffer.Write(png,i+8,Int(i));
        buffer.Position=2;
        using var stream = new DeflateStream(buffer,CompressionMode.Decompress);
        var output = new byte[N];
        int stride = (gray ? W : W/2)+1;
        var row = new byte[stride];
        var prev = new byte[stride];
        for (int y=0;y<H;y++)
        {
            for (int n=0;n<stride;)
            {
                int count = stream.Read(row,n,stride-n);
                if (count==0) throw new EndOfStreamException();
                n+=count;
            }
            int filter = row[0];
            row[0]=0;
            for (int j=1;j<stride;j++)
            {
                int a=row[j-1], b=prev[j], c=prev[j-1];
                int da=Math.Abs(b-c), db=Math.Abs(a-c), dc=Math.Abs(a+b-2*c);
                int prediction = filter switch {
                    0=>0, 1=>a, 2=>b, 3=>(a+b)/2,
                    4=>da<=db && da<=dc ? a : db<=dc ? b : c,
                    _=>throw new InvalidDataException("PNG filter")
                };
                byte code = row[j]=unchecked((byte)(row[j]+prediction));
                if (gray) output[y*W+j-1]=code;
                else
                {
                    output[y*W+2*j-2]=(byte)(code>>4);
                    output[y*W+2*j-1]=(byte)(code&15);
                }
            }
            (row,prev)=(prev,row);
        }
        return output;
    }

    static int Cell(int x,int y) => (x&(W-1))+Math.Clamp(y,0,H-1)*W;
    static void Lake(byte[] water, float[] heights, int start, float level)
    {
        if (water[start]!=2) throw new InvalidDataException("Inland outlet");
        var queue=new Queue<int>();
        void Visit(int i)
        {
            if (water[i]!=2 || heights[i]==level) return;
            if (heights[i]!=0) throw new InvalidDataException("Conflicting lake stages");
            heights[i]=level;
            queue.Enqueue(i);
        }
        Visit(start);
        while (queue.Count>0)
        {
            int i=queue.Dequeue();
            Visit(Cell(i%W-1,i/W)); Visit(Cell(i%W+1,i/W));
            Visit(Cell(i%W,i/W-1)); Visit(Cell(i%W,i/W+1));
        }
    }

    static void Smooth(float[] h, byte[] water)
    {
        var temp = new float[N];
        for (int pass=0;pass<6;pass++)
        {
            int delta = pass%2==0 ? 1 : W;
            for (int i=0;i<N;i++)
            {
                int a=i-delta, b=i+delta;
                if (delta==1 && i%W==0) a+=W;
                if (delta==1 && i%W==W-1) b-=W;
                float sum=h[i]*2;
                sum+=a>=0 && water[a]==water[i] ? h[a] : h[i];
                sum+=b<N && water[b]==water[i] ? h[b] : h[i];
                temp[i]=sum*.25f;
            }
            (h,temp)=(temp,h);
        }
    }

    // Project the prescribed control heights onto the spline basis. Never change
    // water or the two protected land samples along the shoreline.
    static void FitProfiles(string json, float[] h, byte[] water, byte[] shore)
    {
        static double Weight(double x)
        {
            x=Math.Abs(x);
            return x<1 ? (4-6*x*x+3*x*x*x)/6 : Math.Pow(2-x,3)/6;
        }
        var features=JObject.Parse(json)["features"];
        var cells=new int[16];
        var weights=new double[16];
        for (int sweep=0;sweep<5;sweep++)
        foreach (var f in features)
        {
            var line=(JArray)f["geometry"]["coordinates"];
            for (int k=0;k<line.Count;k++)
            {
                double x=((double)line[k][0]+180)*W/360-.5, y=(90-(double)line[k][1])*H/180-.5;
                double residual=(double)f["properties"]["profile_m"][k], support=0;
                int count=0;
                for (int j=(int)y-1;j<=(int)y+2;j++)
                for (int i=(int)x-1;i<=(int)x+2;i++)
                {
                    int a=Cell(i,j);
                    double w=Weight(i-x)*Weight(j-y);
                    residual-=Math.Max(0,h[a])*w;
                    if (water[a]!=1 || shore[a]==1 || shore[a]==2) continue;
                    cells[count]=a;
                    weights[count++]=w;
                    support+=w*w;
                }
                if (support<.01) continue;
                for (int i=0;i<count;i++)
                {
                    int a=cells[i];
                    h[a]=(float)Math.Clamp(h[a]+residual*weights[i]/support,0,6000);
                }
            }
        }
    }

    public override void OnImportAsset(AssetImportContext ctx)
    {
        var files=Sources(ctx.assetPath);
        byte[] Layer(string key) => Decode(files[key+".png"]);
        string Data(string key) => Encoding.UTF8.GetString(files["Data/"+key]);
        var land=Layer("A/Land");
        var region=Layer("A/Regions");
        var water=Layer("A/WaterClass");
        var relief=Layer("B/Relief");
        var climate=Layer("C/Climate");
        var biome=Layer("C/Biomes");
        float[] bands={-6200,-4100,-1860,-540,-89,0,95,390,950,1870,3060,4350};
        var h=new float[N];
        var protection=new byte[N];
        var zones=new byte[N];
        for (int i=0;i<N;i++)
        {
            bool dry=land[i]==255;
            if (dry!=(water[i]==1) || dry!=(region[i]!=0) || dry!=(relief[i]>=6))
                throw new InvalidDataException("Inconsistent coast");
            h[i]=bands[relief[i]];
            if (region[i]==1 && biome[i]==9) h[i]+=110;
            if (region[i]==4 && relief[i]==9) h[i]+=130;
        }
        var sites=new List<Landmark>();
        void Add(string id,string name,string kind,double lon,double lat) =>
            sites.Add(new Landmark { id=id,name=name,kind=kind,longitude=lon,latitude=lat });
        Add("EL-A02","Аравея","continent",-116,6);
        Add("EL-A04","Тарис","continent",87,-13);
        Add("EL-A03","Велория","continent",79,55);
        Add("EL-A01","Нивар","continent",-42,-75);
        foreach (string file in new[]{"Gazetteer.csv","Sites.csv"})
        foreach (string row in Data(file).Split('\n'))
        {
            if (row.Length==0 || row.StartsWith("id,")) continue;
            var p=row.Split(',');
            Add(p[0],p[1],p[2],double.Parse(p[3],CultureInfo.InvariantCulture),
                double.Parse(p[4],CultureInfo.InvariantCulture));
        }

        // All stamps follow atlas lines. Heights and widths here are design parameters.
        foreach (string group in new[]{"Geology","Ranges","Rivers"})
        foreach (var f in JObject.Parse(Data(group+".geojson"))["features"])
        {
            var p=f["properties"];
            string kind=(string)p["kind"];
            if (kind=="motion") continue;
            var line=(JArray)f["geometry"]["coordinates"];
            if (kind=="volcano") line=new JArray { line.DeepClone() };
            var mid=line[line.Count/2];
            bool river=group=="Rivers";
            if (river || group=="Ranges")
                Add((string)p["id"],(string)p["name"],river?"river":"range",(double)mid[0],(double)mid[1]);
            double oldX=0,oldY=0,oldZ=0;
            for (int k=0;k<line.Count;k++)
            {
                double x=((double)line[k][0]+180)*W/360, y=(90-(double)line[k][1])*H/180;
                double z=river ? (double)p["profile_m"][k] : 0;
                if (k==0) { oldX=x; oldY=y; oldZ=z; }
                double length=Math.Max(Math.Abs(x-oldX),Math.Abs(y-oldY));
                int steps=Math.Max(1,(int)Math.Ceiling(length/(river?1:6)));
                for (int j=1;j<=steps;j++)
                {
                    double t=j/(double)steps;
                    int cx=(int)(oldX+t*(x-oldX)), cy=(int)(oldY+t*(y-oldY));
                    if (river)
                    {
                        bool anara=(string)p["id"]=="EL-H14";
                        for (int j2=-12;j2<=12;j2++)
                        for (int i2=-12;i2<=12;i2++)
                        {
                            if(i2*i2+j2*j2>144) continue;
                            zones[Cell(cx+i2,cy+j2)]|=(byte)(anara?12:4);
                        }
                    }
                    int size=river?4:kind=="volcano"?17:kind=="range"?20:11;
                    for (int dy=-size;dy<=size;dy++)
                    for (int dx=-size;dx<=size;dx++)
                    {
                        int i=Cell(cx+dx,cy+dy);
                        float weight=1-(dx*dx+dy*dy)/(float)(size*size);
                        if (weight<=0) continue;
                        if (water[i]==0 && kind=="sub" && relief[i]<3)
                            h[i]=Math.Min(h[i],-6600*weight);
                        if (water[i]!=1) continue;
                        if (!river) zones[i]|=(byte)(kind=="volcano"?2:1);
                        if (river)
                        {
                            // A 2-pixel core covers both bilinear taps along the entire polyline.
                            if (Math.Abs(dx)<=2 && Math.Abs(dy)<=2) protection[i]|=2;
                            float target=(float)(oldZ+t*(z-oldZ));
                            h[i]+=weight*weight*(target-h[i]);
                        }
                        else if (kind=="riftland" || kind=="fault")
                            h[i]=Math.Min(h[i],bands[relief[i]]*(1-.38f*weight));
                        else if (relief[i]>=8)
                        {
                            float lift=kind=="volcano"?1550:kind=="range"?820:kind=="suture"?440:300;
                            h[i]=Math.Max(h[i],bands[relief[i]]+lift*weight*weight);
                        }
                    }
                }
                oldX=x; oldY=y; oldZ=z;
            }
            if (river && (int)p["water_id"]>1) Lake(water,h,Cell((int)oldX,(int)oldY),(float)oldZ);
        }
        for (int i=0;i<N;i++) if (water[i]==2 && h[i]==0) h[i]=80;
        Smooth(h,water);
        // Flat banks through the entire spline support, feathered over four more cells.
        var shore=new byte[N];
        for (int i=0;i<N;i++)
        {
            if (water[i]==1) continue;
            int x=i%W,y=i/W;
            if (water[Cell(x-1,y)]!=1 && water[Cell(x+1,y)]!=1 &&
                water[Cell(x,y-1)]!=1 && water[Cell(x,y+1)]!=1) continue;
            for (int dy=-6;dy<=6;dy++)
            for (int dx=-6;dx<=6;dx++)
            {
                int a=Cell(x+dx,y+dy);
                int distance=Math.Max(Math.Abs(dx),Math.Abs(dy));
                if (water[a]!=1 || shore[a]!=0 && shore[a]<=distance) continue;
                shore[a]=(byte)distance;
            }
        }

        for (int i=0;i<N;i++)
        {
            if (shore[i]>0)
            {
                int x=i%W,y=i/W,r=shore[i];
                float stage=0;
                for (int dy=-r;dy<=r;dy++)
                for (int dx=-r;dx<=r;dx++)
                {
                    int a=Cell(x+dx,y+dy);
                    if (water[a]==2) stage=h[a];
                }
                h[i]=Mathf.Lerp(stage,h[i],Mathf.SmoothStep(0,1,(r-2)/4f));
            }
        }
        FitProfiles(Data("Rivers.geojson"),h,water,shore);
        // Site footprints are editable here without changing the source gazetteer.
        void Protect(Landmark site,int radius)
        {
            int x=(int)((site.longitude+180)*W/360), y=(int)((90-site.latitude)*H/180);
            for (int j=-radius;j<=radius;j++)
            for (int i=-radius;i<=radius;i++)
                if (i*i+j*j<=radius*radius) protection[Cell(x+i,y+j)]|=4;
        }
        foreach (var site in sites)
            if (site.id.StartsWith("EL-S",StringComparison.Ordinal) || site.kind=="range")
                Protect(site,site.kind=="spaceport"?4:2);

        // Upper bits store one province per raster cell. Blend functions, never IDs.
        // Macro slope/curvature use centred taps over ~11 km north/south.
        Landform Classify(int i)
        {
            int x=i%W,y=i/W,r=region[i],z=zones[i];
            double lon=360.0*(x+.5)/W-180,lat=90-180.0*(y+.5)/H;
            double ew=Math.Max(.12,Math.Cos(lat*Math.PI/180));
            double a=h[Cell(x-3,y)],b=h[Cell(x+3,y)],c=h[Cell(x,y-3)],d=h[Cell(x,y+3)];
            double incline=(Math.Abs(a-b)/ew+Math.Abs(c-d))/11045;
            double convex=h[i]-(a+b+c+d)*.25;
            double patch=Math.Sin(lon*Math.PI/9+Math.Sin(lat*.38))+
                .7*Math.Cos(lat*.52+Math.Sin(lon*Math.PI/5));
            bool axis=(z&1)!=0, arid=climate[i]==4 || climate[i]==5;
            if ((z&2)!=0 && h[i]>160) return Landform.Volcanic;
            if (shore[i]>0) return Landform.Coast;
            if (r==4 && (z&8)!=0 && lat>-26 && lat< -20 && lon>110 && lon<116)
                return Landform.Canyon;
            if ((z&4)!=0 && h[i]<2600) return Landform.Fluvial;
            if (r==1 || climate[i]==10)
            {
                if (axis && incline>.09 && convex>35) return Landform.Alpine;
                return h[i]>1350 || climate[i]==10 ? Landform.Glacial : Landform.Tundra;
            }
            if (r==3 && h[i]>1400 && (convex< -80 || !axis && lat>59 && patch<.2))
                return Landform.Glacial;
            if (h[i]>2950 || axis && h[i]>1150 && incline>.045)
                return r==3 || axis && r==2 ? Landform.Alpine : Landform.Old;
            if (r==4 || arid)
            {
                if ((axis || incline>.045) && patch>.57 && h[i]>300) return Landform.Badlands;
                if (h[i]>750 || axis && patch>.6) return Landform.Plateau;
                return patch>1.25 && h[i]>200 ? Landform.Hills : Landform.Plain;
            }
            if (h[i]>1250) return Landform.Old;
            if (climate[i]==9) return Landform.Tundra;
            return h[i]>290 || patch>.85 || incline>.04 ? Landform.Hills : Landform.Plain;
        }

        var packed=new byte[4*N];
        for (int i=0;i<N;i++)
        {
            if (water[i]!=1 || shore[i]==1 || shore[i]==2) protection[i]|=1;
            if (water[i]==1) protection[i]|=(byte)((int)Classify(i)<<3);
            int value=(int)Math.Round((Math.Min(h[i],6000)+8192)*4);
            packed[4*i]=(byte)(climate[i]*16+relief[i]);
            packed[4*i+1]=(byte)((water[i]==2?7:region[i])*16+biome[i]);
            packed[4*i+2]=(byte)(value&255);
            packed[4*i+3]=(byte)(value>>8);
        }
        var map=new Texture2D(W,H,TextureFormat.RGBA32,false,true)
        {
            name="Atlas codes and elevations",filterMode=FilterMode.Point,
            wrapModeU=TextureWrapMode.Repeat,wrapModeV=TextureWrapMode.Clamp
        };
        map.LoadRawTextureData(packed);
        map.Apply(false,false);
        var atlas=ScriptableObject.CreateInstance<PlanetAtlas>();
        atlas.version=PlanetAtlas.Version;
        atlas.checksum=PlanetAtlas.Digest(packed);
        atlas.map=map;
        atlas.protection=protection;
        atlas.protectionHash=PlanetAtlas.Digest(protection);
        atlas.sites=sites.ToArray();
        ctx.AddObjectToAsset("Map",map);
        ctx.AddObjectToAsset("Atlas",atlas);
        ctx.SetMainObject(atlas);
    }
}

public sealed class AtlasBuildCheck : UnityEditor.Build.IPreprocessBuildWithReport
{
    public int callbackOrder => 0;
    public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report) =>
        PlanetAtlasImporter.ValidateSources();
}
