using System;
using System.Diagnostics;
using System.Globalization;

namespace OrbitalApes.Celestial
{
    // Floor representation: -0.25 s = (-1, 750000000).
    public readonly struct SimulationInstant : IEquatable<SimulationInstant>
    {
        public readonly long Seconds;
        public readonly int Nanos;
        public SimulationInstant(long seconds, int nanos = 0)
        {
            if ((uint)nanos >= 1000000000) throw new ArgumentOutOfRangeException(nameof(nanos));
            Seconds = seconds;
            Nanos = nanos;
        }

        public decimal Total => Seconds + Nanos / 1000000000m;

        public static SimulationInstant FromSeconds(decimal seconds)
        {
            decimal t = decimal.Round(seconds, 9, MidpointRounding.ToEven);
            decimal whole = decimal.Floor(t);
            return new SimulationInstant((long)whole, (int)((t - whole) * 1000000000m));
        }

        // Both whole parts are exactly representable even near Int64.MinValue.
        public double PhaseSeconds(double period)
        {
            long lo = Seconds & 0xffffffL;
            double hi = Seconds - lo;
            return Math.IEEERemainder(Math.IEEERemainder(hi, period) +
                Math.IEEERemainder(lo, period) + Nanos * 1e-9, period);
        }

        public bool Equals(SimulationInstant other) => Seconds == other.Seconds && Nanos == other.Nanos;
        public override string ToString() => Total.ToString("0.#########", CultureInfo.InvariantCulture);
    }

    public sealed class SimulationClock
    {
        static readonly int[] Rates = {1,2,5,10,50,100,1000,10000,100000,1000000};
        public static System.Collections.Generic.IReadOnlyList<int> ForwardRates { get; }=Array.AsReadOnly(Rates);
        readonly Func<long> ticks;
        readonly long frequency;
        long anchor;
        SimulationInstant epoch;
        int direction = 1, index;
        public bool Paused { get; private set; }
        public int Rate => Paused ? 0 : direction * Rates[index];
        public int ResumeRate => direction * Rates[index];

        public SimulationClock() : this(Stopwatch.GetTimestamp, Stopwatch.Frequency) {}
        public SimulationClock(Func<long> source, long frequency)
        {
            if (frequency <= 0) throw new ArgumentOutOfRangeException(nameof(frequency));
            this.frequency = frequency;
            ticks = source ?? throw new ArgumentNullException(nameof(source));
            anchor = ticks();
        }

        SimulationInstant At(long tick) => Paused ? epoch :
            SimulationInstant.FromSeconds(epoch.Total + ((decimal)tick - anchor) * Rate / frequency);
        public SimulationInstant Now => At(ticks());
        // Not persisted. Temporal consumers must discard history even for short forward seeks.
        public ulong SeekVersion { get; private set; }
        public void Seek(SimulationInstant value) { epoch = value; anchor = ticks(); SeekVersion++; }
        public void Jump(double seconds) => Seek(SimulationInstant.FromSeconds(Now.Total + (decimal)seconds));

        public void SetRate(int rate)
        {
            int next = Array.IndexOf(Rates, Math.Abs(rate));
            if (rate != 0 && next < 0) throw new ArgumentOutOfRangeException(nameof(rate));
            long t = ticks();
            epoch = At(t);
            anchor = t;
            Paused = rate == 0;
            if (!Paused) { direction = Math.Sign(rate); index = next; }
        }

        public void Toggle() => SetRate(Paused ? ResumeRate : 0);
        public void Reverse() => SetRate(-ResumeRate);
        public void Step(int delta) => SetRate(direction * Rates[Math.Clamp(index + delta, 0, Rates.Length-1)]);

        public string Save(string revision) => FormattableString.Invariant(
            $"AE0|{revision}|{Now}|{ResumeRate}|{(Paused ? 1 : 0)}");

        public void Restore(string data, string revision)
        {
            var fields = data.Split('|');
            if (fields.Length != 5 || fields[0] != "AE0" || fields[1] != revision ||
                (fields[4] != "1" && fields[4] != "0")) throw new FormatException("Incompatible clock");
            var instant = SimulationInstant.FromSeconds(decimal.Parse(fields[2], CultureInfo.InvariantCulture));
            int rate = int.Parse(fields[3], CultureInfo.InvariantCulture);
            if (rate == 0) throw new FormatException();
            SetRate(rate);
            Paused = fields[4] == "1";
            Seek(instant);
        }
    }
}
