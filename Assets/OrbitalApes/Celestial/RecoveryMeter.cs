using System.Diagnostics;

namespace OrbitalApes.Celestial
{
    // Single simulation thread. Timers are compiled out of release builds.
    public static class RecoveryMeter
    {
        public static bool Enabled;
        public static readonly long[] Ticks=new long[6],Calls=new long[6];
        static long begin;
        [Conditional("DEVELOPMENT_BUILD")]
        public static void Begin()
        {
            if(Enabled) begin=Stopwatch.GetTimestamp();
        }
        [Conditional("DEVELOPMENT_BUILD")]
        public static void End(int index)
        {
            if(!Enabled) return;
            Ticks[index]+=Stopwatch.GetTimestamp()-begin;
            Calls[index]++;
        }
    }
}
