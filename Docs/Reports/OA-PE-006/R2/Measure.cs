using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using OrbitalApes.Planets;

public static class Measure
{
    const double R=PlanetAtlas.ReferenceRadius;
    sealed class Bin
    {
        readonly List<double> slope=new(),curve=new(),small=new(),medium=new(),large=new();
        int flat,steep,cuts;
        double x,y,xx,yy,xy;
        public void Add(double angle,bool cut)
        {
            slope.Add(angle);
            if(angle<2) flat++;
            if(angle>25) steep++;
            if(cut) cuts++;
        }
        public void Detail(double a,double b,double s,double m,double l)
        {
            curve.Add(math.abs(a)); small.Add(s); medium.Add(m); large.Add(l);
            x+=a; y+=b; xx+=a*a; yy+=b*b; xy+=a*b;
        }
        public string Report()
        {
            int n=slope.Count,k=curve.Count;
            slope.Sort(); curve.Sort(); small.Sort(); medium.Sort(); large.Sort();
            double P(List<double> v,int pct)=>v.Count==0 ? 0 : v[v.Count*pct/100];
            double corr=(k*xy-x*y)/math.sqrt(math.max(1e-20,(k*xx-x*x)*(k*yy-y*y)));
            return FormattableString.Invariant($"{n},{P(slope,50):F4},{P(slope,95):F4},{P(slope,99):F4},{100d*flat/n:F4},{100d*steep/n:F4},{100d*cuts/n:F4},{k},{P(curve,50):F5},{P(curve,95):F5},{P(small,50):F4},{P(medium,50):F4},{P(large,50):F4},{corr:F4}");
        }
    }

    public static string Run()
    {
        var a=AssetDatabase.LoadAssetAtPath<PlanetAtlas>("Assets/OrbitalApes/Demo/Elyria.planetatlas");
        var csv=new System.Text.StringBuilder("preset,group,n,slope50,slope95,slope99,flatPct,steepPct,cutPct,windows,curvature50_km,curvature95_km,span40,span300,span2000,corr2000\n");
        foreach(TerrainStyle style in Enum.GetValues(typeof(TerrainStyle)))
        {
            var view=a.WithDetail(DetailMode.Full,style:style);
            try
            {
                var bins=new Dictionary<string,Bin>();
                Bin Group(string label)
                {
                    if(!bins.TryGetValue(label,out var v)) bins[label]=v=new Bin();
                    return v;
                }
                const int N=600000;
                var names=new[]{"Sea","Nivar","Araveya","Veloria","Taris","Arc","Islands"};
                var forms=Enum.GetNames(typeof(Landform));
                for(int i=0;i<N;i++)
                {
                    double lon=math.frac(i*.618033988749895)*360-180,lat=math.degrees(math.asin((i+.5)*2/N-1));
                    var n=PlanetAtlas.Direction(lon,lat);
                    int r=a.At(n).Landmass;
                    if(r==0) continue;
                    int kind=a.protection[(int)((lon+180)*4096/360)+4096*(int)((90-lat)*2048/180)]>>3;
                    var reg=Group(names[r]);
                    var form=Group(r==4 && kind==1?"Desert":forms[kind]);
                    var sub=r==4?Group(lon>=111 && lon<=115 && lat>=-26 && lat<=-20?"Anar":"OtherTaris"):null;
                    double h=view.Sample(n,R,out var normal),d=h-a.Elevation(n);
                    double angle=math.degrees(math.acos(math.clamp(math.dot(n,normal),-1,1)));
                    var east=math.normalize(new double3(-n.z,0,n.x))/R;
                    var north=math.cross(east,n);
                    double Delta(double3 t)
                    {
                        var dir=math.normalize(n+t);
                        return view.Elevation(dir)-a.Elevation(dir);
                    }
                    bool Cut(double3 t)=>Delta(t)-d>18 && Delta(-t)-d>18;
                    bool cut=Cut(east*500)||Cut(north*500);
                    reg.Add(angle,cut); form.Add(angle,cut); sub?.Add(angle,cut);
                    if (i%8!=0) continue;
                    double Span(double size)
                    {
                        var v=new double4(view.Elevation(math.normalize(n+east*size)),view.Elevation(math.normalize(n-east*size)),
                            view.Elevation(math.normalize(n+north*size)),view.Elevation(math.normalize(n-north*size)));
                        return math.max(h,math.cmax(v))-math.min(h,math.cmin(v));
                    }
                    double Curvature(double m,double centre)=>(Delta(east*(m+100))+Delta(east*(m-100))-2*centre)*.1;
                    double u=Curvature(0,d),v=Curvature(2000,Delta(east*2000));
                    double s=Span(20),m=Span(150),l=Span(1000);
                    reg.Detail(u,v,s,m,l); form.Detail(u,v,s,m,l); sub?.Detail(u,v,s,m,l);
                }
                foreach(var bin in bins) csv.AppendLine($"{style},{bin.Key},{bin.Value.Report()}");
                File.WriteAllText("Temp/Landforms.csv",csv.ToString());
            }
            finally { UnityEngine.Object.DestroyImmediate(view); }
        }
        return "Temp/Landforms.csv";
    }
}