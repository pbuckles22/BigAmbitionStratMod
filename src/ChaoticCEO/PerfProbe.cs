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

        private static string _tickTopCall = "";

        private static long _tickTopTicks;

        private static long _tickTotalTicks;

        private static string _dayBizTopCall = "";

        private static long _dayBizTopCallTicks;

        private static long _dayBizWorstTicks;

        private static int _dayBizCalls;

        private static bool _tickOpen;

        private static readonly string[] RollSteps =
        {
            "Roll.ReadStores",
            "Roll.ReadCost",
            "Roll.SpendDump",
            "Roll.ReadGarageCargo",
            "Roll.ReadYields",
            "Roll.ReadBuildings",
            "Roll.SignGymDrinks",
            "Roll.ClimbGymCovers",
            "Roll.StatementDump",
            "Roll.RouteDump",
            "Roll.SupplyNight",
        };

        private static readonly long[] RollTicks = new long[RollSteps.Length];

        private static string _rollTop = "";

        private static long _rollTopTicks;

        private static long _rollTotalTicks;

        public static void Reset()
        {
            ResetPhases();
            ResetBizTick();
        }

        private static void ResetPhases()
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

        public static void BeginBizTick()
        {
            _tickTopCall = "";
            _tickTopTicks = 0;
            _tickTotalTicks = 0;
            _tickOpen = true;
        }

        public static BizCallScope MeasureBizCall(string name)
        {
            return new BizCallScope(name ?? "");
        }

        public static RollStepScope MeasureRollStep(string name)
        {
            return new RollStepScope(name ?? "");
        }

        public static void EndBizTick()
        {
            if (!_tickOpen)
            {
                return;
            }

            _tickOpen = false;
            _dayBizCalls++;
            if (_tickTotalTicks > _dayBizWorstTicks)
            {
                _dayBizWorstTicks = _tickTotalTicks;
                _dayBizTopCall = _tickTopCall;
                _dayBizTopCallTicks = _tickTopTicks;
            }
        }

        public static string FlushBizTickLine(int day)
        {
            if (_dayBizCalls <= 0)
            {
                return "";
            }

            var line = "perf.biztick day=" + day.ToString(CultureInfo.InvariantCulture)
                + " top=" + _dayBizTopCall
                + " topMs=" + ((float)(_dayBizTopCallTicks * TicksToMs)).ToString("0.##", CultureInfo.InvariantCulture)
                + " totalMs=" + ((float)(_dayBizWorstTicks * TicksToMs)).ToString("0.##", CultureInfo.InvariantCulture)
                + " calls=" + _dayBizCalls.ToString(CultureInfo.InvariantCulture);
            _dayBizTopCall = "";
            _dayBizTopCallTicks = 0;
            _dayBizWorstTicks = 0;
            _dayBizCalls = 0;
            return line;
        }

        public static string FlushRollLine(int day)
        {
            if (_rollTotalTicks <= 0 && string.IsNullOrEmpty(_rollTop))
            {
                return "";
            }

            var line = "perf.roll day=" + day.ToString(CultureInfo.InvariantCulture)
                + " top=" + _rollTop
                + " topMs=" + ((float)(_rollTopTicks * TicksToMs)).ToString("0.##", CultureInfo.InvariantCulture)
                + " totalMs=" + ((float)(_rollTotalTicks * TicksToMs)).ToString("0.##", CultureInfo.InvariantCulture);
            for (var i = 0; i < RollSteps.Length; i++)
            {
                line += " " + ShortRollName(RollSteps[i]) + "Ms="
                    + ((float)(RollTicks[i] * TicksToMs)).ToString("0.##", CultureInfo.InvariantCulture);
            }

            ResetRoll();
            return line;
        }

        private static void ResetBizTick()
        {
            _tickTopCall = "";
            _tickTopTicks = 0;
            _tickTotalTicks = 0;
            _tickOpen = false;
            _dayBizTopCall = "";
            _dayBizTopCallTicks = 0;
            _dayBizWorstTicks = 0;
            _dayBizCalls = 0;
            ResetRoll();
        }

        private static void ResetRoll()
        {
            for (var i = 0; i < RollTicks.Length; i++)
            {
                RollTicks[i] = 0;
            }

            _rollTop = "";
            _rollTopTicks = 0;
            _rollTotalTicks = 0;
        }

        private static string ShortRollName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "";
            }

            return name.StartsWith("Roll.", StringComparison.Ordinal) ? name.Substring(5) : name;
        }

        internal static void AddRollStep(string name, long ticks)
        {
            if (ticks <= 0)
            {
                return;
            }

            _rollTotalTicks += ticks;
            if (ticks > _rollTopTicks)
            {
                _rollTopTicks = ticks;
                _rollTop = name ?? "";
            }

            for (var i = 0; i < RollSteps.Length; i++)
            {
                if (string.Equals(RollSteps[i], name, StringComparison.Ordinal))
                {
                    RollTicks[i] += ticks;
                    break;
                }
            }
        }

        internal static void AddBizCall(string name, long ticks)
        {
            if (ticks <= 0)
            {
                return;
            }

            _tickTotalTicks += ticks;
            if (ticks > _tickTopTicks)
            {
                _tickTopTicks = ticks;
                _tickTopCall = name ?? "";
            }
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
            float topMaxMs,
            string phases)
        {
            return "perf.summary day=" + day.ToString(CultureInfo.InvariantCulture)
                + " skipActive=" + skipActiveSec.ToString("0.##", CultureInfo.InvariantCulture)
                + " skipHeld=" + skipHeldSec.ToString("0.##", CultureInfo.InvariantCulture)
                + " toggles=" + toggles.ToString(CultureInfo.InvariantCulture)
                + " hitches=" + hitches.ToString(CultureInfo.InvariantCulture)
                + " top=" + (topPhase ?? "")
                + " topMaxMs=" + topMaxMs.ToString("0.##", CultureInfo.InvariantCulture)
                + " " + (phases ?? "");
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
                topMs,
                PhaseFields());
            ResetPhases();
            return line;
        }

        // DayRoll is nested inside BizTick, and SceneScan is nested inside the
        // phase that scanned. Each sum is that phase alone. Compare a field to
        // the same field on another day.
        private static string PhaseFields()
        {
            return Field("fast", TimingPhase.FastTick)
                + " " + Field("biz", TimingPhase.BizTick)
                + " " + Field("roll", TimingPhase.DayRoll)
                + " " + Field("panel", TimingPhase.PanelEnsure)
                + " " + Field("intro", TimingPhase.IntroLive)
                + " " + Field("scan", TimingPhase.SceneScan);
        }

        private static string Field(string name, TimingPhase phase)
        {
            ref var bucket = ref Buckets[(int)phase];
            var ms = (float)(bucket.TotalTicks * TicksToMs);
            return name + "Ms=" + ms.ToString("0.##", CultureInfo.InvariantCulture)
                + " " + name + "N=" + bucket.Calls.ToString(CultureInfo.InvariantCulture);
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

        public readonly struct BizCallScope : IDisposable
        {
            private readonly string _name;

            private readonly long _start;

            public BizCallScope(string name)
            {
                _name = name ?? "";
                _start = Stopwatch.GetTimestamp();
            }

            public void Dispose()
            {
                AddBizCall(_name, Stopwatch.GetTimestamp() - _start);
            }
        }

        public readonly struct RollStepScope : IDisposable
        {
            private readonly string _name;

            private readonly long _start;

            public RollStepScope(string name)
            {
                _name = name ?? "";
                _start = Stopwatch.GetTimestamp();
            }

            public void Dispose()
            {
                AddRollStep(_name, Stopwatch.GetTimestamp() - _start);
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
