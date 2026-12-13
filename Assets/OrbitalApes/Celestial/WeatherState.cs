using System;
using System.Globalization;
using Unity.Mathematics;

namespace OrbitalApes.Celestial
{
    // Analytic, periodic trajectories. Reduce the epoch before converting to float.
    public readonly struct WeatherState
    {
        public const string Algorithm="OA-weather.1";
        public readonly double3 Low,High,Storm,SeedOffset;
        public readonly double Spiral,Front,Strength;

        static double Phase(SimulationInstant t,int seconds)=>2*Math.PI*t.PhaseSeconds(seconds)/seconds;

        public WeatherState(SimulationInstant t,int seed)
        {
            uint value=math.hash(new uint2((uint)seed,0xb8476));
            SeedOffset=new double3(value&1023,(value>>10)&1023,(value>>20)&1023)/1024;
            double a=Phase(t,70883), b=Phase(t,42751), c=Phase(t,100103);
            Low=new double3(118*Math.Sin(a),48*Math.Sin(c),70*Math.Cos(a));
            High=new double3(-164*Math.Sin(b),48*Math.Sin(a),140*Math.Cos(b));
            double phase=Phase(t,172321);
            double lon=math.radians(-38+19*Math.Sin(phase)+8*(SeedOffset.x-.5));
            double lat=math.radians(26+5*Math.Sin(c));
            Storm=new double3(Math.Sin(lon)*Math.Cos(lat),Math.Sin(lat),-Math.Cos(lon)*Math.Cos(lat));
            Spiral=Phase(t,37777);
            Front=Phase(t,155111);
            Strength=.62+.38*Math.Cos(phase);
        }

        public static string Save(SimulationClock clock,int seed,string revision,string profile)=>
            Algorithm+"|"+profile+"|"+seed.ToString(CultureInfo.InvariantCulture)+"|"+clock.Save(revision);

        public static int Restore(SimulationClock clock,string payload,string revision,string profile)
        {
            var fields=payload.Split(new[]{'|'},4);
            if(fields.Length!=4 || fields[0]!=Algorithm || fields[1]!=profile)
                throw new FormatException("Incompatible weather state");
            int seed=int.Parse(fields[2],CultureInfo.InvariantCulture);
            clock.Restore(fields[3],revision);
            return seed;
        }
    }
}
