using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    public sealed class BodyDefinition
    {
        public readonly string Id, Name;
        public readonly int Parent;
        public readonly double Radius, Mass, Mu, SpinPeriod, Tilt, Prime;
        public readonly int Sense;
        public readonly double? PressurePa, BondAlbedo;
        public readonly KeplerOrbit Orbit;
        public readonly double3x3 Equator;

        internal BodyDefinition(string id, string name, int parent, double r, double m, double mu,
            double spin, double tilt, double prime, int sense, KeplerOrbit orbit, double? pressure,double? bond=null)
        {
            BondAlbedo=bond; PressurePa=pressure; Id=id; Name=name; Parent=parent; Radius=r; Mass=m; Mu=mu;
            SpinPeriod=spin; Tilt=tilt; Prime=prime; Sense=sense; Orbit=orbit;
            var plane=orbit==null ? KeplerOrbit.Plane : new double3x3(orbit.P,orbit.Q,orbit.W);
            Equator=new double3x3(plane.c0, KeplerOrbit.Rotate(plane.c1,plane.c0,tilt),
                KeplerOrbit.Rotate(plane.c2,plane.c0,tilt));
        }
    }

    public sealed class CelestialSystem
    {
        public const string AurelisRevision="OA-CS-001.R1";
        public const string SourceSha="e0adb7643f4eeb889a5e797a4194443dd0c56f4f24bd4e4ad1d99753a37a3c72";
        public const string SystemSha="f5983ebddd6b60d86e145fd685a8e2147d56cf0e16637ce083373c04994b7fab";
        readonly List<BodyDefinition> bodies=new();
        readonly Dictionary<string,int> ids=new(StringComparer.Ordinal);
        public string Revision { get; private set; }
        public double LuminosityWatts { get; private set; }
        public double StarTemperature { get; private set; }
        public double PlanetaryOrbitScale { get; private set; }
        public double Mass { get; private set; }
        public int Count => bodies.Count;
        public BodyDefinition this[int i] => bodies[i];
        public int Index(string id) => ids[id];

        public static string Hash(string json)
        {
            using var sha=SHA256.Create();
            var data=Encoding.UTF8.GetBytes(json.Replace("\r\n","\n"));
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
        }

        public static CelestialSystem Aurelis(string json)
        {
            if (Hash(json)!=SystemSha) throw new InvalidDataException("Aurelis SHA-256");
            return Load(json,AurelisRevision,SourceSha);
        }

        static void Require(bool ok,string field)
        {
            if (!ok) throw new InvalidDataException("Catalogue: "+field);
        }

        static double Number(JToken t)
        {
            Require(t!=null && (t.Type==JTokenType.Integer || t.Type==JTokenType.Float),"number "+t?.Path);
            double v=(double)t;
            Require(double.IsFinite(v),t.Path);
            return v;
        }

        static void Check(JToken token,double expected)
        {
            Require(Math.Abs(Number(token)-expected)<=Math.Abs(expected)*1e-12,token.Path);
        }

        public static CelestialSystem Load(string json,string revision,string sourceSha)
        {
            var root=JObject.Parse(json,new JsonLoadSettings {DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
            Require(Number(root["schema"])==1 && (string)root["epoch"]=="AE0","schema/epoch");
            Require(!string.IsNullOrEmpty(revision) && (string)root["revision"]==revision &&
                sourceSha?.Length==64 && (string)root["sourceSHA256"]==sourceSha,"version/digest");
            const double g=6.67430e-11;
            Check(root["G"],g);
            Check(root["au_m"],149597870700d);
            Require(JToken.DeepEquals(root["units"],JObject.Parse(
                @"{'radius_m':'m','mass_kg':'kg','spin_s':'s','p_Pa':'Pa','temperature_K':'K',
                    'bond':'1','orbit':['m','1','rad','rad','rad','rad'],'tilt_rad':'rad','prime_rad':'rad'}")),"units");
            var pending=new SortedDictionary<string,JObject>(StringComparer.Ordinal);
            Require(root["bodies"] is JArray {Count:>0},"bodies");
            foreach (var b in (JArray)root["bodies"])
            {
                Require(b is JObject && b["id"]?.Type==JTokenType.String &&
                    b["name"]?.Type==JTokenType.String && b["parent"]!=null && b["orbit"]!=null,"required field");
                var id=(string)b["id"];
                Require(!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace((string)b["name"]) &&
                    !pending.ContainsKey(id),"id/name");
                pending.Add(id,(JObject)b);
            }
            var system=new CelestialSystem
            {
                Revision=revision, StarTemperature=Number(root["starTeff_K"]),
                PlanetaryOrbitScale=Number(root["planetaryOrbitScale"])
            };
            Require(system.StarTemperature>0 && system.PlanetaryOrbitScale>0,"star/scale");
            while (pending.Count>0)
            {
                var ready=new List<string>();
                foreach (var entry in pending)
                {
                    var b=entry.Value;
                    int parent=-1;
                    if (b["parent"].Type!=JTokenType.Null)
                    {
                        Require(b["parent"].Type==JTokenType.String,"parent");
                        if (!system.ids.TryGetValue((string)b["parent"],out parent)) continue;
                    }
                    double m=Number(b["mass_kg"]), r=Number(b["radius_m"]), spin=Number(b["spin_s"]),
                        tilt=Number(b["tilt_rad"]), prime=Number(b["prime_rad"]), sense=Number(b["sense"]);
                    Require(m>0 && r>0 && spin>0 && Math.Abs(sense)==1 && tilt>=0 && tilt<=Math.PI/2 &&
                        prime>=0 && prime<Math.PI*2,"physical values");
                    Check(b["mu_m3_s2"],g*m);
                    Check(b["g_m_s2"],g*m/(r*r));
                    Check(b["rho_kg_m3"],3*m/(4*Math.PI*r*r*r));
                    KeplerOrbit orbit=null;
                    if (parent<0)
                    {
                        Require(system.Count==0 && b["orbit"].Type==JTokenType.Null,"unique root");
                        system.LuminosityWatts=Number(b["luminosity_W"]);
                        Require(system.LuminosityWatts>0,"luminosity");
                        Check(b["luminosity_W"],4*Math.PI*r*r*Number(root["sigma"])*Math.Pow(system.StarTemperature,4));
                    }
                    else
                    {
                        var p=system[parent];
                        Require(b["orbit"] is JArray {Count:6},"elements");
                        var a=b["orbit"];
                        double mu=g*(p.Mass+m);
                        Check(b["pairMu_m3_s2"],mu);
                        orbit=new KeplerOrbit(Number(a[0]),Number(a[1]),Number(a[2]),Number(a[3]),Number(a[4]),
                            Number(a[5]),mu,p.Parent<0 ? KeplerOrbit.Plane : p.Equator);
                        Check(b["period_s"],orbit.Period);
                        Check(b["peri_m"],orbit.Periapsis);
                        Check(b["apo_m"],orbit.Apoapsis);
                        Require(orbit.Periapsis>p.Radius+r,"surface intersection");
                    }
                    double? bond=b["bond"]==null || b["bond"].Type==JTokenType.Null?null:Number(b["bond"]);
                    Require(bond==null || bond>=0 && bond<=1,"bond");
                    system.ids.Add(entry.Key,system.Count);
                    system.bodies.Add(new BodyDefinition(entry.Key,(string)b["name"],parent,r,m,g*m,
                        spin,tilt,prime,(int)sense,orbit,parent<0 ? (double?)null : Number(b["p_Pa"]),bond));
                    system.Mass+=m;
                    ready.Add(entry.Key);
                }
                Require(ready.Count>0,"cycle or unknown parent");
                foreach (string key in ready) pending.Remove(key);
            }
            Require(double.IsFinite(system.Mass),"mass");
            return system;
        }
    }
}
