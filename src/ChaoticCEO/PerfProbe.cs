using System;
using System.Diagnostics;
using System.Globalization;

namespace ChaoticCEO
{
    public enum TimingPhase : byte
    {
        FastTick = 0,
        BizTick,
        DayRoll,
        PanelEnsure,
        IntroLive,
        SceneScan,
        Count
    }

    // Slim day-roll hitch probe — zero alloc on Measure/Dispose; one ceo.log line on flush.
    public static class PerfProbe
    {
        private static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;

        private static readonly PhaseBucket[] Buckets = new PhaseBucket[(int)TimingPhase.Count];

        private static float _daySkipActiveSec;

        private static float _daySkipHeldSec;

        private static int _daySkipToggles;

        private static int _dayHitches;

        private static bool _lastSkipActive;

        private static bool _haveSkipSample;

        private static TimingPhase _dayTopPhase;

        private static long _dayTopTicks;

        public static void Reset()
        {
            for (var i = 0; i < Buckets.Length; i++)
            {
                Buckets[i] = default;
            }

            _daySkipActiveSec = 0f;
            _daySkipHeldSec = 0f;
            _daySkipToggles = 0;
            _dayHitches = 0;
            _lastSkipActive = false;
            _haveSkipSample = false;
            _dayTopPhase = TimingPhase.FastTick;
            _dayTopTicks = 0;
        }

        public static MeasureScope Measure(TimingPhase phase)
        {
            return new MeasureScope(phase);
        }

        public static void NoteSkip(bool skipActive, float unscaledDeltaSec)
        {
            if (unscaledDeltaSec < 0f)
            {
                unscaledDeltaSec = 0f;
            }

            if (skipActive)
            {
                _daySkipActiveSec += unscaledDeltaSec;
            }
            else
            {
                _daySkipHeldSec += unscaledDeltaSec;
            }

            if (_haveSkipSample && skipActive != _lastSkipActive)
            {
                _daySkipToggles++;
            }

            _lastSkipActive = skipActive;
            _haveSkipSample = true;
        }

        public static void NoteHitch(float frameMs)
        {
            if (frameMs >= 25f)
            {
                _dayHitches++;
            }
        }

        public static string Line(
            int day,
            float skipActiveSec,
            float skipHeldSec,
            int toggles,
            int hitches,
            string topPhase,
            float topMaxMs)
        {
            return "perf.summary day=" + day.ToString(CultureInfo.InvariantCulture)
                + " skipActive=" + skipActiveSec.ToString("0.##", CultureInfo.InvariantCulture)
                + " skipHeld=" + skipHeldSec.ToString("0.##", CultureInfo.InvariantCulture)
                + " toggles=" + toggles.ToString(CultureInfo.InvariantCulture)
                + " hitches=" + hitches.ToString(CultureInfo.InvariantCulture)
                + " top=" + (topPhase ?? "")
                + " topMaxMs=" + topMaxMs.ToString("0.##", CultureInfo.InvariantCulture);
        }

        public static string FlushDaySummary(int completedDay)
        {
            var top = _dayTopPhase.ToString();
            var topMs = (float)(_dayTopTicks * TicksToMs);
            for (var i = 0; i < Buckets.Length; i++)
            {
                if (Buckets[i].MaxTicks > _dayTopTicks)
                {
                    _dayTopTicks = Buckets[i].MaxTicks;
                    _dayTopPhase = (TimingPhase)i;
                    top = _dayTopPhase.ToString();
                    topMs = (float)(_dayTopTicks * TicksToMs);
                }
            }

            var line = Line(
                completedDay,
                _daySkipActiveSec,
                _daySkipHeldSec,
                _daySkipToggles,
                _dayHitches,
                top,
                topMs);
            Reset();
            return line;
        }

        internal static void Add(TimingPhase phase, long ticks)
        {
            if (phase < 0 || phase >= TimingPhase.Count || ticks <= 0)
            {
                return;
            }

            ref var bucket = ref Buckets[(int)phase];
            bucket.Calls++;
            bucket.TotalTicks += ticks;
            if (ticks > bucket.MaxTicks)
            {
                bucket.MaxTicks = ticks;
            }

            if (ticks > _dayTopTicks)
            {
                _dayTopTicks = ticks;
                _dayTopPhase = phase;
            }
        }

        public readonly struct MeasureScope : IDisposable
        {
            private readonly TimingPhase _phase;

            private readonly long _start;

            public MeasureScope(TimingPhase phase)
            {
                _phase = phase;
                _start = Stopwatch.GetTimestamp();
            }

            public void Dispose()
            {
                Add(_phase, Stopwatch.GetTimestamp() - _start);
            }
        }

        private struct PhaseBucket
        {
            public int Calls;

            public long TotalTicks;

            public long MaxTicks;
        }
    }
}
