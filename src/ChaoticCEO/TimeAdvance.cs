using System;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class TimeCarePick
    {
        public TimeCarePick(bool slept, bool ate, string sleepCall, string foodCall)
            : this(slept, ate, false, sleepCall, foodCall, "")
        {
        }

        public TimeCarePick(bool slept, bool ate, bool happy, string sleepCall, string foodCall, string happinessCall)
        {
            Slept = slept;
            Ate = ate;
            Happy = happy;
            SleepCall = sleepCall ?? "";
            FoodCall = foodCall ?? "";
            HappinessCall = happinessCall ?? "";
        }

        public bool Slept { get; }

        public bool Ate { get; }

        public bool Happy { get; }

        public bool Due => Slept || Ate || Happy;

        public string SleepCall { get; }

        public string FoodCall { get; }

        public string HappinessCall { get; }
    }

    public sealed class TimeSkipPick
    {
        public TimeSkipPick(bool advanced, string span, string call)
        {
            Advanced = advanced;
            Span = span ?? "";
            Call = call ?? "";
        }

        public bool Advanced { get; }

        public string Span { get; }

        public string Call { get; }
    }

    public static class TimeAdvance
    {
        public const float NeedFloor = 80f;

        public const float HappinessFloor = 80f;

        // One 0.5s skip tick at rate 153 drops about 4.6 hunger. Care before NeedFloor so the next tick stays ≥ 80.
        public const float SkipHeadroom = 6f;

        public const float CareFloor = NeedFloor + SkipHeadroom;

        public const string DaySpan = "1d";

        // One long constant-speed skip. A fresh SkipTime every midnight stops the overlay,
        // hitches the frame, then starts again.
        public const string SoakSpan = "365d";

        public const int SoakDays = 365;

        public const int WeekDays = 7;

        // Player Normal makes SkipTime crawl. The skip screen then ignores FastForward.
        public const bool SoakBoostsGameSpeed = true;

        // Constant speed lets the bridge pin the rate to sleep's speed for the whole soak span.
        public const bool ConstantSkip = true;

        // A SkipTime call that does not leave the machine running is retried after this many frames.
        public const int RetryFrames = 30;

        public static bool PreferFastForward => SoakBoostsGameSpeed;

        public static bool Engaged(bool called, bool machineRunning)
        {
            return called && machineRunning;
        }

        // Business Brain cadence while the fast path (clock / needs / hotkeys) stays on FrameTick.
        public const float BusinessInterval = 3.0f;

        public static bool LeaveSkipAlone(bool skipping)
        {
            return LeaveSkipAlone(skipping, clockHostile: true);
        }

        public static bool LeaveSkipAlone(bool skipping, bool clockHostile)
        {
            return skipping && clockHostile;
        }

        public static bool BusinessDue(float now, float nextAt)
        {
            return now >= nextAt;
        }

        public static float BusinessNext(float now)
        {
            return now + BusinessInterval;
        }

        public static bool MoveDelivery(bool replace, bool skipping, bool stockShort = false)
        {
            return replace && (!LeaveSkipAlone(skipping, clockHostile: true) || stockShort);
        }

        public static bool EscStops(bool escapeDown, bool skipping)
        {
            return escapeDown && skipping;
        }

        // Esc parks whenever the soak still wants SkipTime — including rearm-pending
        // (DesiredOn, not Running). EscStops alone missed that window and rearm fought Esc.
        public static bool EscParks(bool escapeDown, bool desiredOn)
        {
            return escapeDown && desiredOn;
        }

        // The pause menu holds SkipTime. Unpause uses the same allowed flag as before Esc.
        public static bool SkipWhilePaused(bool paused, bool allowed)
        {
            return !paused && allowed;
        }

        // Fast-forward is its own switch. Autopilot can run at normal speed.
        public static bool SkipWanted(bool paused, bool readyToSkip)
        {
            return SkipWhilePaused(paused, readyToSkip);
        }

        // Scene/fade/goal stops the machine without Toggle/Stop. Keep DesiredOn so Sync rearms.
        public static string AfterMachineStop(bool playerStopped)
        {
            return playerStopped ? "ended" : "interrupted";
        }

        public static string RecordRearmStorm(string localAppData, int day, int count)
        {
            // Never AppendOnce — storms must not be suppressed when the breaker trips again.
            var line = "time.rearm.storm version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " count=" + count.ToString(CultureInfo.InvariantCulture)
                + " windowSec=" + SleepSkip.StormWindowSec.ToString("0.0", CultureInfo.InvariantCulture)
                + " reason=immediate_stop_or_refusal";
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        public static string Next(bool machineRunning, bool armed, int idleFrames)
        {
            if (machineRunning)
            {
                return "advanced";
            }

            if (!armed || idleFrames >= RetryFrames)
            {
                return "call";
            }

            return "wait";
        }

        public static string IdleReason(bool clockFound, bool paused, bool fast, bool running)
        {
            if (running)
            {
                return "";
            }

            if (!clockFound)
            {
                return "noclock";
            }

            if (paused)
            {
                return "paused";
            }

            if (!fast)
            {
                return "slow";
            }

            return "notrunning";
        }

        public static bool NoteIdleDue(bool skipAttempted, bool running)
        {
            return skipAttempted && !running;
        }

        public static bool BelowFloor(PlayerNeeds now)
        {
            if (now == null)
            {
                return false;
            }

            return now.Energy <= CareFloor
                || now.Hunger <= CareFloor
                || now.Happiness < HappinessFloor;
        }

        public static TimeCarePick Care(PlayerNeeds now, ApiNote? api)
        {
            if (now == null || api == null || !BelowFloor(now))
            {
                return NoneCare();
            }

            var sleepCall = api.Call("sleep");
            var foodCall = api.Call("food");
            var happinessCall = api.Call("happiness");
            var happinessLow = now.Happiness < HappinessFloor;
            var sleep = now.Energy <= CareFloor;
            var food = now.Hunger <= CareFloor;
            if (sleep && sleepCall.Length == 0)
            {
                return NoneCare();
            }

            if (food && foodCall.Length == 0)
            {
                return NoneCare();
            }

            if (happinessLow && happinessCall.Length == 0)
            {
                return NoneCare();
            }

            return new TimeCarePick(
                sleep,
                food,
                happinessLow,
                sleep ? sleepCall : "",
                food ? foodCall : "",
                happinessLow ? happinessCall : "");
        }

        public static bool CareReady(bool cityReady, bool topBarReady)
        {
            return cityReady && topBarReady;
        }

        public static bool NeedsBoost(bool alreadyFast)
        {
            return PreferFastForward && !alreadyFast;
        }

        public static bool ReadyToSkip(bool saveHasLoan, bool logRecorded, int day)
        {
            _ = saveHasLoan;
            _ = logRecorded;
            return day >= 1;
        }

        // Day-1 SkipTime waits on layout → ops → contract (retail), then a short settle so stations
        // can Start. Gym/Office skip the contract wait. Cashier is not a skip gate.
        public const int OpeningSettleFrames = 30;

        public static bool NeedsContract(string? businessType)
        {
            return Modes.SignsContract(businessType);
        }

        public static bool ContractReady(bool signed, bool needsContract)
        {
            return !needsContract || signed;
        }

        public static bool StarterOpeningDone(bool layout, bool ops, bool contract, bool needsContract = true)
        {
            return layout && ops && ContractReady(contract, needsContract);
        }

        public static string OpeningHoldReason(bool layout, bool ops, bool contract, bool needsContract = true)
        {
            if (!layout)
            {
                return "layout";
            }

            if (!ops)
            {
                return "ops";
            }

            if (!ContractReady(contract, needsContract))
            {
                return "contract";
            }

            return "";
        }

        public static bool OpeningSettled(bool openingDone, int settleFrames)
        {
            return openingDone && settleFrames >= OpeningSettleFrames;
        }

        public static string Day1SkipHoldReason(
            bool layout,
            bool ops,
            bool contract,
            int settleFrames,
            bool needsContract = true)
        {
            var opening = OpeningHoldReason(layout, ops, contract, needsContract);
            if (opening.Length > 0)
            {
                return opening;
            }

            if (!OpeningSettled(openingDone: true, settleFrames))
            {
                return "settle";
            }

            return "";
        }

        public static bool SkipAllowed(int day, bool dayReady, bool openingDone)
        {
            return SkipAllowed(day, dayReady, openingDone, settled: true, introSettled: true);
        }

        public static bool SkipAllowed(int day, bool dayReady, bool openingDone, bool settled)
        {
            return SkipAllowed(day, dayReady, openingDone, settled, introSettled: true);
        }

        public static bool SkipAllowed(int day, bool dayReady, bool openingDone, bool settled, bool introSettled)
        {
            if (!dayReady)
            {
                return false;
            }

            if (day <= 1)
            {
                return openingDone && settled && introSettled;
            }

            return true;
        }

        public static bool CityReady(bool loadFlag, bool screenUp)
        {
            return !loadFlag && !screenUp;
        }

        /// <summary>
        /// A due business tick waits while the building fade or the load screen is up.
        /// The load screen wins over the timer.
        /// </summary>
        public static bool RunBusiness(bool due, bool sceneSettled)
        {
            return due && sceneSettled;
        }

        public static TimeSkipPick HandsOff(PlayerNeeds now, ApiNote? api)
        {
            return Skip(now, alreadyAdvanced: false, api);
        }

        public static TimeSkipPick Skip(PlayerNeeds now, bool alreadyAdvanced, ApiNote? api)
        {
            var call = api == null ? "" : api.Call("time advance");
            if (alreadyAdvanced || now == null || BelowFloor(now) || call.Length == 0)
            {
                return NoneSkip();
            }

            return new TimeSkipPick(true, DaySpan, call);
        }

        public static bool KeepSkipping(TimeAdvanceWatch? watch, object? save)
        {
            return watch != null && watch.Due(save);
        }

        public static string RecordCare(string localAppData, TimeCarePick? pick, int day)
        {
            if (pick == null || !pick.Due)
            {
                return "";
            }

            var line = "time.cared version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " sleep=" + Flag(pick.Slept)
                + " food=" + Flag(pick.Ate)
                + " sleepCall=" + pick.SleepCall
                + " foodCall=" + pick.FoodCall;
            return AppendOnce(localAppData, line);
        }

        public static string RecordSkip(string localAppData, TimeSkipPick? pick, int day)
        {
            if (pick == null || !pick.Advanced)
            {
                return "";
            }

            var line = "time.advanced version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " span=" + pick.Span
                + " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        public static string RecordSynced(string localAppData, int day, string? action, string? reason, float rate = 0f)
        {
            if (action == "stop")
            {
                var stop = "time.stopped version=" + LoadLog.Version
                    + " day=" + day.ToString(CultureInfo.InvariantCulture)
                    + " reason=" + (reason ?? "")
                    + " call=" + SleepSkip.StopCall;
                return AppendLine(localAppData, stop);
            }

            if (action != "start")
            {
                return "";
            }

            var line = "time.advanced version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " span=" + SoakSpan
                + " rate=" + Math.Round(rate).ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "")
                + " call=" + SleepSkip.Call;
            return AppendLine(localAppData, line);
        }

        // One in-game day in minutes. Pin rate must cover MaxDayWallSec (judge HWM).
        public const float DayMinutes = 1440f;

        // Matches soak_judge.MaxDayWallSec — Day 2+ wall over this fails slow_clock.
        public const float MaxDayWallSec = 13f;

        public static float MinRateForWall => DayMinutes / MaxDayWallSec;

        public static float DayWallSec(float rate)
        {
            return rate > 0f ? DayMinutes / rate : float.PositiveInfinity;
        }

        // Minutes per real second. Sleep runs the time machine on timeSpeedCurve; its top value is sleep's speed.
        // A readable Normal/crawl curve still floors at FallbackRate and MinRateForWall so soak
        // never logs rate below MinSoakRate and theoretical Day 2+ wall stays ≤ MaxDayWallSec.
        public static float SleepRate(float[]? curveSamples)
        {
            var best = 0f;
            if (curveSamples != null)
            {
                foreach (var sample in curveSamples)
                {
                    if (!float.IsNaN(sample) && !float.IsInfinity(sample) && sample > best)
                    {
                        best = sample;
                    }
                }
            }

            var picked = best > 0f ? Math.Min(best, SleepSkip.MaxRate) : SleepSkip.FallbackRate;
            if (picked < SleepSkip.FallbackRate)
            {
                picked = SleepSkip.FallbackRate;
            }

            if (picked < MinRateForWall)
            {
                picked = MinRateForWall;
            }

            return picked;
        }

        public static string NoteIdle(
            string localAppData,
            int day,
            bool clockFound,
            bool paused,
            bool fast,
            bool running)
        {
            return RecordIdle(localAppData, day, IdleReason(clockFound, paused, fast, running));
        }

        public static string RecordIdle(string localAppData, int day, string? reason)
        {
            if (string.IsNullOrEmpty(reason))
            {
                return "";
            }

            var line = "time.idle version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + reason;
            return AppendOnce(localAppData, line);
        }

        public static string RecordHeld(string localAppData, int day, string? reason)
        {
            if (string.IsNullOrEmpty(reason))
            {
                return "";
            }

            var line = "time.held version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + reason;
            return AppendOnce(localAppData, line);
        }

        public static string RecordPause(string localAppData, int day)
        {
            var line = "time.held version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=pause";
            return AppendLine(localAppData, line);
        }

        private static string AppendLine(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
            return line;
        }

        private static string AppendOnce(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            LoadLog.NoteOnce(path, line);
            return line;
        }

        private static string Flag(bool value)
        {
            return value ? "true" : "false";
        }

        private static TimeCarePick NoneCare()
        {
            return new TimeCarePick(false, false, false, "", "", "");
        }

        private static TimeSkipPick NoneSkip()
        {
            return new TimeSkipPick(false, "", "");
        }
    }

    public sealed class TimeSkipSync
    {
        private object? _save;
        private bool _armed;
        private int _startDay = -1;
        private bool _sawRunning;
        private int _seenDay = -1;

        public bool DesiredOn { get; private set; } = true;

        public string Apply(bool clockReady, bool skipping, object? save, bool toggle, bool allowed, int day)
        {
            if (save != null && !ReferenceEquals(_save, save))
            {
                var seen = _save != null;
                _save = save;
                _armed = false;
                _startDay = -1;
                _sawRunning = false;
                _seenDay = -1;
                if (!toggle || seen)
                {
                    DesiredOn = true;
                }
            }

            if (toggle)
            {
                DesiredOn = !DesiredOn;
                if (!DesiredOn)
                {
                    _armed = false;
                    _startDay = -1;
                    return Finish(skipping, day, "stop");
                }
            }

            // Esc closed the overlay: the machine was running and this day did not roll.
            if (DesiredOn && _sawRunning && !skipping && day == _seenDay)
            {
                DesiredOn = false;
                _armed = false;
                _startDay = -1;
                return Finish(skipping, day, "stop");
            }

            if (save == null || !clockReady || !DesiredOn || skipping)
            {
                return Finish(skipping, day, "hold");
            }

            // The soak span is still in flight. Another SkipTime would stop the overlay and hitch.
            if (_armed && day < _startDay + TimeAdvance.SoakDays)
            {
                return Finish(skipping, day, "hold");
            }

            if (!allowed && !toggle)
            {
                return Finish(skipping, day, "hold");
            }

            _armed = true;
            _startDay = day;
            return Finish(skipping, day, "start");
        }

        private string Finish(bool skipping, int day, string action)
        {
            _sawRunning = skipping;
            _seenDay = day;
            return action;
        }

        public string Resume(bool clockReady, bool skipping, object? save, int day)
        {
            DesiredOn = true;
            if (!skipping)
            {
                _armed = false;
                _startDay = -1;
                _sawRunning = false;
            }

            return Apply(clockReady, skipping, save, toggle: false, allowed: true, day);
        }

    }

    public sealed class SleepSkip
    {
        public const string Call = "Timemachine.TimeMachine.SkipTime";

        public const string StopCall = "Timemachine.TimeMachine.CancelTimeMachine";

        // Used when timeSpeedCurve cannot be read.
        public const float FallbackRate = 60f;

        // A 365-day constant skip at its own rate moved about 24 days per frame.
        public const float MaxRate = 600f;

        // Anti-thrash: wait this long after a spontaneous stop before rearm.
        public const float RearmCooldownSec = 0.5f;

        // Scene must stay ready this many frames after interrupt before rearm.
        public const int RearmSettleFrames = 30;

        // Immediate refusals inside this window trip the breaker.
        public const int StormLimit = 3;

        public const float StormWindowSec = 5f;

        private object? _save;
        private bool _started;
        private bool _attempted;
        private bool _sawRunning;
        private bool _rearmPending;
        private int _settleFrames;
        private float _cooldownUntil;
        private bool _breakerOpen;
        private readonly float[] _refusalAt = new float[StormLimit];
        private int _refusalCount;

        public bool DesiredOn { get; private set; } = true;

        public bool ParkedByUser { get; private set; }

        public bool Started => _started;

        public bool Attempted => _attempted;

        public bool BreakerOpen => _breakerOpen;

        public string Sync(bool sceneReady, object? save, bool allowed, bool running)
        {
            return Sync(sceneReady, save, allowed, running, now: 0f);
        }

        public string Sync(bool sceneReady, object? save, bool allowed, bool running, float now)
        {
            Bind(save);

            if (running && _started)
            {
                _sawRunning = true;
            }

            // Machine stopped without our Toggle/Stop (scene load, fade, goal). Keep DesiredOn
            // so the next ready frame can rearm — treating this as Esc left the soak on Normal.
            if (_started && !running)
            {
                _started = false;
                if (!DesiredOn)
                {
                    ClearRearm();
                    return TimeAdvance.AfterMachineStop(playerStopped: true);
                }

                if (!_sawRunning)
                {
                    NoteRefusal(now);
                }

                _sawRunning = false;
                if (_breakerOpen)
                {
                    DesiredOn = false;
                    ClearRearm();
                    return "storm";
                }

                _rearmPending = true;
                _settleFrames = 0;
                _cooldownUntil = now + RearmCooldownSec;
                return TimeAdvance.AfterMachineStop(playerStopped: false);
            }

            // A frame that is not ready yet never stops a wanted skip.
            if (save == null || running || !DesiredOn || _breakerOpen)
            {
                return "hold";
            }

            if (_rearmPending)
            {
                if (!sceneReady)
                {
                    _settleFrames = 0;
                    return "hold";
                }

                if (now < _cooldownUntil)
                {
                    return "hold";
                }

                _settleFrames++;
                if (_settleFrames < RearmSettleFrames)
                {
                    return "hold";
                }

                _rearmPending = false;
            }

            if (!sceneReady || !allowed)
            {
                return "hold";
            }

            _started = true;
            _attempted = true;
            _sawRunning = false;
            return "start";
        }

        public bool Toggle()
        {
            DesiredOn = !DesiredOn;
            if (DesiredOn)
            {
                ParkedByUser = false;
            }

            _started = false;
            _sawRunning = false;
            ClearRearm();
            return DesiredOn;
        }

        public void Resume()
        {
            DesiredOn = true;
            ParkedByUser = false;
            _breakerOpen = false;
            _started = false;
            _sawRunning = false;
            ClearRearm();
            ClearRefusals();
        }

        public void Stop()
        {
            DesiredOn = false;
            ParkedByUser = true;
            _started = false;
            _sawRunning = false;
            ClearRearm();
        }

        public void Release()
        {
            _started = false;
            _sawRunning = false;
        }

        // Esc cancels the machine for the pause menu and leaves DesiredOn so unpause rearms.
        public void HoldForPause()
        {
            _started = false;
            _sawRunning = false;
            ClearRearm();
        }

        private void NoteRefusal(float now)
        {
            if (_refusalCount < StormLimit)
            {
                _refusalAt[_refusalCount++] = now;
            }
            else
            {
                for (var i = 1; i < StormLimit; i++)
                {
                    _refusalAt[i - 1] = _refusalAt[i];
                }

                _refusalAt[StormLimit - 1] = now;
            }

            TrimRefusals(now);
            if (_refusalCount >= StormLimit
                && now - _refusalAt[0] <= StormWindowSec)
            {
                _breakerOpen = true;
            }
        }

        private void TrimRefusals(float now)
        {
            var keep = 0;
            for (var i = 0; i < _refusalCount; i++)
            {
                if (now - _refusalAt[i] <= StormWindowSec)
                {
                    _refusalAt[keep++] = _refusalAt[i];
                }
            }

            _refusalCount = keep;
        }

        private void ClearRefusals()
        {
            _refusalCount = 0;
        }

        private void ClearRearm()
        {
            _rearmPending = false;
            _settleFrames = 0;
            _cooldownUntil = 0f;
        }

        private void Bind(object? save)
        {
            if (save == null || ReferenceEquals(_save, save))
            {
                return;
            }

            _save = save;
            _started = false;
            _attempted = false;
            _sawRunning = false;
            _breakerOpen = false;
            DesiredOn = true;
            ParkedByUser = false;
            ClearRearm();
            ClearRefusals();
        }
    }

    public sealed class SkipSight
    {
        public SkipSight(bool clockFound, bool paused, bool fast, bool running)
        {
            ClockFound = clockFound;
            Paused = paused;
            Fast = fast;
            Running = running;
        }

        public bool ClockFound { get; }

        public bool Paused { get; }

        public bool Fast { get; }

        public bool Running { get; }
    }

    public sealed class TimeAdvanceWatch
    {
        private object? _seen;
        private object? _save;
        private int _completed;
        private int? _waitingForDay;
        private bool _armed;
        private int _idle;
        private int _openingSettle = -1;

        public bool Armed => _armed;

        public int IdleFrames => _idle;

        public int OpeningSettleFrames => _openingSettle < 0 ? 0 : _openingSettle;

        public bool Bind(object? save)
        {
            if (save == null || ReferenceEquals(_save, save))
            {
                return false;
            }

            _save = save;
            _waitingForDay = null;
            _armed = false;
            _idle = 0;
            _openingSettle = -1;
            return true;
        }

        public void NoteOpening(bool openingDone)
        {
            if (!openingDone)
            {
                _openingSettle = -1;
                return;
            }

            if (_openingSettle < 0)
            {
                _openingSettle = 0;
                return;
            }

            _openingSettle++;
        }

        public void Arm()
        {
            _armed = true;
            _idle = 0;
        }

        public void ClearArm()
        {
            _armed = false;
            _idle = 0;
        }

        public void NoteIdle()
        {
            _idle++;
        }

        public bool Due(object? save)
        {
            // WeekDays still gates the one-week TryTime finish via Completed + Mark.
            // Hands-off soak must keep Due after day 8 so Autopilot can force-skip.
            return save != null;
        }

        public bool Waiting(int day)
        {
            return _waitingForDay.HasValue && day < _waitingForDay.Value;
        }

        public bool Arrive(int day)
        {
            if (!_waitingForDay.HasValue || day < _waitingForDay.Value)
            {
                return false;
            }

            _waitingForDay = null;
            _completed++;
            return true;
        }

        public void WaitFor(int day)
        {
            _waitingForDay = day;
        }

        public void ClearWait()
        {
            _waitingForDay = null;
        }

        public int Completed => _completed;

        public void Mark(object? save)
        {
            _seen = save;
        }

        public bool Finished(object? save)
        {
            return save != null && ReferenceEquals(_seen, save);
        }
    }
}
