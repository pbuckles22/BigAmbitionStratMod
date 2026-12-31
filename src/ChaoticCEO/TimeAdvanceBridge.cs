using System.Collections.Generic;
using System.Reflection;
using BigAmbitions.Items;
using Helpers;
using Timemachine;
using UnityEngine;

namespace ChaoticCEO
{
    public static class TimeAdvanceBridge
    {
        private const int CurveSamples = 64;

        private static readonly SleepSkip Gate = new SleepSkip();
        private static readonly FieldInfo? DistanceField =
            typeof(TimeMachine).GetField("_timeDistance", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo? DisableCancelField =
            typeof(TimeMachine).GetField("_disableCancel", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo? CurrentSpeedField =
            typeof(GameSpeedController).GetField("currentGameSpeed", BindingFlags.Instance | BindingFlags.NonPublic);

        private static TimeMachine? _machine;
        private static GameSpeedController? _clock;
        private static bool _clockBound;
        private static BedController[]? _beds;
        private static string _bedsScene = "";
        private static int _bedsGen;

        internal static void BindClockForTests(GameSpeedController? clock)
        {
            _clock = clock;
            _clockBound = true;
        }

        internal static void ClearClockForTests()
        {
            _clock = null;
            _clockBound = false;
        }

        public static bool DesiredOn => Gate.DesiredOn;

        public static bool Defer(TimeSkipPick pick)
        {
            _ = pick;
            return false;
        }

        public static bool SceneSettled()
        {
            return SceneReady(SaveGameManager.Current);
        }

        public static bool Skipping()
        {
            return Gate.Started && Running();
        }

        public static bool IsRunning()
        {
            return Running();
        }

        public static bool Toggle(string localAppData, string reason = "f6")
        {
            var on = Gate.Toggle();
            if (!on)
            {
                var current = SaveGameManager.Current;
                Cancel();
                TimeAdvance.RecordSynced(localAppData, current == null ? 0 : current.Day, "stop", reason);
            }

            return on;
        }

        public static string Sync(string localAppData, bool allowed, string reason = "frame")
        {
            var current = SaveGameManager.Current;
            var day = current == null ? 0 : current.Day;
            var action = Gate.Sync(SceneReady(current), current, allowed, Running(), Time.unscaledTime);
            if (action == "start")
            {
                var rate = Start();
                if (rate <= 0f)
                {
                    // Immediate refusal: machine did not run. Keep _started so Sync sees the stop.
                    action = Gate.Sync(SceneReady(current), current, allowed, running: false, Time.unscaledTime);
                    if (action == "storm")
                    {
                        ReleaseClock();
                        TimeAdvance.RecordRearmStorm(localAppData, day, SleepSkip.StormLimit);
                    }
                    else if (action == "interrupted")
                    {
                        ReleaseClock();
                    }

                    if (TimeAdvance.NoteIdleDue(Gate.Attempted, Running()))
                    {
                        NoteIdle(localAppData, day, running: false);
                    }

                    return action == "start" ? "hold" : action;
                }

                TimeAdvance.RecordSynced(localAppData, day, "start", reason, rate);
            }
            else if (action == "interrupted")
            {
                // Spontaneous stop keeps DesiredOn. Do not log time.stopped reason=esc.
                ReleaseClock();
            }
            else if (action == "storm")
            {
                ReleaseClock();
                TimeAdvance.RecordRearmStorm(localAppData, day, SleepSkip.StormLimit);
            }
            else if (action == "ended")
            {
                // Player stop path only (DesiredOn already cleared).
                ReleaseClock();
                TimeAdvance.RecordSynced(localAppData, day, "stop", "esc");
            }

            if (action != "start" && TimeAdvance.NoteIdleDue(Gate.Attempted, Running()))
            {
                NoteIdle(localAppData, day, running: false);
            }

            return action;
        }

        public static bool Fast()
        {
            try
            {
                var clock = Clock();
                if (_clockBound)
                {
                    if (ReferenceEquals(clock, null))
                    {
                        return false;
                    }
                }
                else if (clock == null)
                {
                    return false;
                }

                if (clock!.isFastForwarding)
                {
                    return true;
                }

                var now = clock.playerGameSpeed;
                return now != null && now.speed == TimeSpeed.FastForward;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.Fast.1", "");
                return false;
            }
        }

        public static string NoteIdle(string localAppData, int day, bool running)
        {
            var clock = Clock();
            var clockFound = _clockBound ? !ReferenceEquals(clock, null) : clock != null;
            return TimeAdvance.NoteIdle(
                localAppData,
                day,
                clockFound,
                Paused(),
                Fast(),
                running);
        }

        public static bool Resume(string localAppData)
        {
            _ = localAppData;
            Gate.Resume();
            return Gate.DesiredOn;
        }

        public static void EnsureLivingSpender()
        {
            try
            {
                if (SaveGameManager.Current?.gameVariables == null
                    || SaveGameManager.Current.gameVariables.disableEnergy)
                {
                    return;
                }

                EnergyHelper.AddEnergySpender("living", EnergyConsumption.Minimal);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.EnsureLivingSpender.1", "");
            }
        }

        public static PlayerNeeds Read()
        {
            var current = SaveGameManager.Current;
            if (current?.gameVariables == null)
            {
                return Needs.Hold();
            }

            return new PlayerNeeds(
                current.Energy,
                current.Hunger,
                current.Happiness,
                current.gameVariables.disableEnergy,
                current.gameVariables.disableHappiness);
        }

        public static bool Care(TimeCarePick? pick)
        {
            return CarePaid(pick);
        }

        public static bool TopBarReady()
        {
            try
            {
                var uis = InstanceBehavior<UI.UIs>.Instance;
                return uis != null && uis.topBar != null && uis.timeMachine != null;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.TopBarReady.1", "");
                return false;
            }
        }

        public static bool CarePaid(TimeCarePick? pick)
        {
            if (pick == null || !pick.Due)
            {
                return false;
            }

            if (!TimeAdvance.CareReady(SceneSettled(), TopBarReady()))
            {
                return false;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return false;
            }

            try
            {
                if (pick.Slept)
                {
                    SleepBed();
                    var missing = Needs.Full - current.Energy;
                    if (missing > 0f)
                    {
                        EnergyHelper.GenerateEnergy(missing);
                    }
                }

                if (pick.Ate)
                {
                    EatPaid();
                }

                if (pick.Happy || current.Happiness < PaidSurvival.HappinessFloor)
                {
                    RaiseHappiness(current);
                    HappinessHelper.UpdateHappiness();
                }

                SaveGameManager.MarkChange();
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.Care.1", "");
                return false;
            }
        }

        public static bool KeepHappy()
        {
            if (!TimeAdvance.CareReady(SceneSettled(), TopBarReady()))
            {
                return false;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return false;
            }

            try
            {
                RaiseHappiness(current);
                HappinessHelper.UpdateHappiness();
                SaveGameManager.MarkChange();
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.KeepHappy.1", "");
                return false;
            }
        }

        private static void RaiseHappiness(GameInstance current)
        {
            var active = new System.Collections.Generic.List<string>();
            if (current.happinessModifiers != null)
            {
                foreach (var modifier in current.happinessModifiers)
                {
                    if (modifier != null && !string.IsNullOrEmpty(modifier.type))
                    {
                        active.Add(modifier.type);
                    }
                }
            }

            var plan = HappinessCare.Plan(active);
            foreach (var type in plan.Add)
            {
                HappinessHelper.AddModifier(type, -1, true);
            }

            // Hygiene, swim, and park last 24h. Refresh the overnight set so a morning cannot land after expiry.
            foreach (var type in HappinessCare.OvernightKeep)
            {
                HappinessHelper.AddModifier(type, -1, true);
            }
        }

        private static void EatPaid()
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            var item = ItemsGetter.GetByName(PaidSurvival.FoodItem, true);
            if (item == null)
            {
                return;
            }

            var price = item.DefaultMarketPrice;
            if (price <= 0f)
            {
                price = 2f;
            }

            var info = new TransactionInfo(
                "ba:transaction_itempurchase",
                new Dictionary<string, string> { { "itemSoldInfo", PaidSurvival.FoodItem } },
                isTaxDeductible: false);
            if (!GameManager.ChangeMoneySafe(-price, info, null, null, force: false, showNotification: true))
            {
                return;
            }

            var ate = false;
            try
            {
                ate = item.TryToConsume();
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.EatPaid.1", "");
            }

            if (!ate && item.saturation > 0)
            {
                var game = InstanceBehavior<GameManager>.Instance;
                if (game != null)
                {
                    game.ChangeHunger(item.saturation);
                }
            }

            current = SaveGameManager.Current;
            if (current != null)
            {
                var missing = Needs.Full - current.Hunger;
                var game = InstanceBehavior<GameManager>.Instance;
                if (missing > 0f && game != null)
                {
                    game.ChangeHunger((int)System.Math.Ceiling(missing));
                }
            }
        }

        public static bool Stop()
        {
            Gate.Stop();
            return Cancel();
        }

        public static bool HoldForPause()
        {
            Gate.HoldForPause();
            return Cancel();
        }

        public static bool Paused()
        {
            try
            {
                var clock = Clock();
                if (_clockBound)
                {
                    if (ReferenceEquals(clock, null))
                    {
                        return false;
                    }
                }
                else if (clock == null)
                {
                    return false;
                }

                // GameSpeedController.Start leaves currentGameSpeed null until Init.
                // Paused reads that field and NREs; playerGameSpeed can also still be null.
                var now = clock!.playerGameSpeed;
                if (now == null)
                {
                    return false;
                }

                var current = CurrentSpeedField?.GetValue(clock) as GameSpeed;
                if (current == null)
                {
                    return false;
                }

                return current.paused || now.paused;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.Paused.1", "");
                return false;
            }
        }

        private static float Start()
        {
            try
            {
                var machine = Machine();
                if (machine == null)
                {
                    return 0f;
                }

                var rate = TimeAdvance.SleepRate(Sample(machine.timeSpeedCurve));
                TimeMachine.SkipTime(TimeAdvance.SoakSpan, TimeAdvance.ConstantSkip);
                if (!machine.isRunning)
                {
                    return 0f;
                }

                // Constant speed is _timeDistance minutes per second. Pin it to sleep's speed.
                DistanceField?.SetValue(machine, rate);
                return rate;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.Start.1", "");
                return 0f;
            }
        }

        private static float[] Sample(AnimationCurve? curve)
        {
            if (curve == null || curve.length == 0)
            {
                return System.Array.Empty<float>();
            }

            var samples = new float[CurveSamples + 1];
            for (var i = 0; i <= CurveSamples; i++)
            {
                samples[i] = curve.Evaluate(i / (float)CurveSamples);
            }

            return samples;
        }

        private static bool Running()
        {
            try
            {
                var machine = Machine();
                return machine != null && machine.isRunning;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.Running.1", "");
                return false;
            }
        }

        private static bool Cancel()
        {
            var cancelled = false;
            try
            {
                var machine = Machine();
                if (machine != null && machine.isRunning)
                {
                    DisableCancelField?.SetValue(machine, false);
                    machine.CancelTimeMachine();
                    cancelled = true;
                }
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.Cancel.1", "");
            }

            ReleaseClock();
            return cancelled;
        }

        private static bool SceneReady(object? current)
        {
            if (current == null)
            {
                return false;
            }

            try
            {
                var screenUp = InstanceBehavior<UI.Load.LoadingScreen>.Instance != null;
                return TimeAdvance.CityReady(UI.Load.LoadScene.isLoading, screenUp);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.SceneReady.1", "");
                return false;
            }
        }

        private static TimeMachine? Machine()
        {
            if (_machine == null)
            {
                var uis = InstanceBehavior<UI.UIs>.Instance;
                _machine = uis == null ? null : uis.timeMachine;
            }

            return _machine;
        }

        public static GameSpeedController? PlayerClock()
        {
            return Clock();
        }

        private static GameSpeedController? Clock()
        {
            if (_clockBound)
            {
                return _clock;
            }

            if (_clock == null)
            {
                using (PerfProbe.Measure(TimingPhase.SceneScan))
                {
                    _clock = Object.FindObjectOfType<GameSpeedController>();
                }
            }

            return _clock;
        }

        private static void ReleaseClock()
        {
            try
            {
                var clock = Clock();
                if (clock == null)
                {
                    return;
                }

                clock.isFastForwarding = false;
                clock.isTimeControlDisabled = false;
                clock.DisableTimeControl(false);
                if (clock.Paused)
                {
                    clock.SetPlayerPause(false, false);
                }

                clock.Set(new GameSpeed(false, TimeSpeed.Normal, false));
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.ReleaseClock.1", "");
            }
        }

        private static void SleepBed()
        {
            var beds = Beds();
            if (beds == null || beds.Length == 0)
            {
                return;
            }

            foreach (var bed in beds)
            {
                if (bed == null)
                {
                    continue;
                }

                try
                {
                    bed.PerformActivity();
                    return;
                }
                catch (System.Exception ex)
                {
                    CrashTrace.Seen(ex, "TimeAdvanceBridge.SleepBed.1", "");
                }
            }
        }

        private static BedController[] Beds()
        {
            var scene = LiveScene();
            var populated = _beds != null && _beds.Length > 0;
            if (_beds != null
                && _bedsGen == SceneCache.Generation
                && SceneCache.HoldFind(populated, _bedsScene, scene))
            {
                return _beds;
            }

            using (PerfProbe.Measure(TimingPhase.SceneScan))
            {
                TickWork.NoteSceneFind();
                _beds = Object.FindObjectsOfType<BedController>();
            }

            _bedsScene = scene;
            _bedsGen = SceneCache.Generation;
            SceneCache.Remember(scene, _beds != null && _beds.Length > 0);
            return _beds ?? System.Array.Empty<BedController>();
        }

        internal static string LiveScene()
        {
            try
            {
                var manager = InstanceBehavior<BuildingManager>.Instance;
                var registration = manager == null ? null : manager.buildingRegistration;
                var inside = BuildingManager.IsInsideBuilding && registration != null;
                return SceneCache.SceneKey(
                    registration == null ? "" : registration.StreetName,
                    registration == null ? 0 : registration.StreetNumber,
                    inside);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "TimeAdvanceBridge.LiveScene.1", "");
                return SceneCache.SceneKey("", 0, inside: false);
            }
        }
    }
}
