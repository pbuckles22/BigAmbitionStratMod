using System;
using System.IO;
using System.Threading.Tasks;
using BAModAPI;
using BAModAPI.Services;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: RegisterModClass(typeof(ChaoticCEO.ChaoticCeoMod))]

namespace ChaoticCEO
{
    [ModEntryOnInitializationLoad]
    public class ChaoticCeoMod : IModBigAmbitions
    {
        private readonly DayWatch _days = new DayWatch();
        private readonly NeedsWatch _needs = new NeedsWatch();
        private readonly StaffHoldWatch _staff = new StaffHoldWatch();
        private readonly SlotWatch _slots = new SlotWatch();
        private readonly ConnectWatch _stores = new ConnectWatch();
        private readonly PlanWatch _plans = new PlanWatch();
        private readonly RestockWatch _restock = new RestockWatch();
        private readonly OutsideWatch _outside = new OutsideWatch();
        private readonly RentWatch _rents = new RentWatch();
        private readonly StarterWatch _layouts = new StarterWatch();
        private readonly SceneEnterWatch _sceneEnter = new SceneEnterWatch();
        private readonly StoreOpsWatch _ops = new StoreOpsWatch();
        private readonly CapacityWatch _capacity = new CapacityWatch();
        private readonly WholesalerWatch _contracts = new WholesalerWatch();
        private readonly CashierWatch _cashiers = new CashierWatch();
        private readonly CashierWatch _cleaners = new CashierWatch();
        private readonly HeadcountWatch _headcount = new HeadcountWatch();
        private readonly MorningWatch _mornings = new MorningWatch();
        private readonly BankLoanWatch _loans = new BankLoanWatch();
        private readonly BankRepayWatch _repays = new BankRepayWatch();
        private readonly StaffDemandWatch _demands = new StaffDemandWatch();
        private readonly FacilityWatch _facilities = new FacilityWatch();
        private readonly DeskWatch _desks = new DeskWatch();
        private readonly TaxBillWatch _taxes = new TaxBillWatch();
        private readonly TimeAdvanceWatch _time = new TimeAdvanceWatch();
        private readonly MarketingWatch _marketing = new MarketingWatch();
        private readonly RivalTakeoverWatch _takeovers = new RivalTakeoverWatch();
        private bool _hooked;
        private bool _panelFailed;
        private bool _panelReady;
        private string _localAppData = "";
        private float _nextTickTime;
        private float _nextBusinessTime;
        private int _daytimeFitOutDay;
        private int _daytimeHqDay;
        private int _daytimeWarehouseDay;
        private int _healthDumpDay;
        private int _openHealthDumpDay;
        private float _lastUnscaled;
        private float _lastF6At = -1f;
        private bool _clockNoted;

        public string[] RelativeAssetBundlePaths => Array.Empty<string>();

        public Task OnLoadAsync(ModContext context)
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            CrashTrace.Reset();
            SpendDumpBridge.Reset();
            Saga.Reset();
            BareOpen.Reset();
            StoreWalkBridge.Reset();
            IntroBridge.Reset();
            PerfProbe.Reset();
            StoreHealth.Reset();
            HrStaff.Reset();
            PricingStaff.Reset();
            RetailFlagshipBridge.Reset();
            LinkWriter.Start();
            LoadLog.StartSession(localAppData);
            CrashTrace.Bind(localAppData);
            StartShadowBrain(localAppData);
            _localAppData = localAppData;
            _panelReady = false;
            _lastUnscaled = 0f;
            _lastF6At = -1f;
            _clockNoted = false;
            try
            {
                Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
                Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            }
            catch (Exception)
            {
                // Hygiene only — never block load if the host rejects the call.
            }
            Controls.OnResumeSkip = () =>
            {
                TimeAdvanceBridge.Resume(_localAppData);
                _time.ClearWait();
            };
            Controls.MeasureBoost = () => false;
            if (!_hooked)
            {
                UnityLifecycleProvider.OnUpdate += OnFrame;
                _hooked = true;
            }

            return Task.CompletedTask;
        }

        private static void StartShadowBrain(string localAppData)
        {
            try
            {
                var root = Path.GetDirectoryName(typeof(ChaoticCeoMod).Assembly.Location) ?? "";
                var brain = Path.Combine(root, "Brain", Packaging.BrainExe);
                if (ChaoticCEO.Core.CoreStamp.Token != Packaging.CoreToken())
                {
                    LoadLog.Append(
                        LoadLog.CeoLogPath(localAppData),
                        "brain.failed version=" + LoadLog.Version + " reason=core");
                    return;
                }

                BrainHost.Start(brain, localAppData);
            }
            catch (Exception)
            {
                LoadLog.Append(
                    LoadLog.CeoLogPath(localAppData),
                    "brain.failed version=" + LoadLog.Version + " reason=load");
            }
        }

        public Task OnUnloadAsync()
        {
            Controls.OnResumeSkip = null;
            Controls.MeasureBoost = null;
            if (_hooked)
            {
                UnityLifecycleProvider.OnUpdate -= OnFrame;
                _hooked = false;
            }

            PanelView.Release();
            LinkWriter.Stop();
            BrainHost.StopCurrent();
            return Task.CompletedTask;
        }

        private void OnFrame()
        {
            using (PerfProbe.Measure(TimingPhase.ModWork))
            {
                OnFrameBody();
            }
        }

        private void OnFrameBody()
        {
            CrashTrace.Arm(_localAppData);
            var now = Time.unscaledTime;
            var delta = _lastUnscaled <= 0f ? 0f : now - _lastUnscaled;
            _lastUnscaled = now;
            PerfProbe.NoteSkip(TimeAdvanceBridge.Skipping(), delta);
            PerfProbe.NoteHitch(Time.unscaledDeltaTime * 1000f);

            var day = CurrentDay();
            var dayClosed = PerfProbe.NoteDay(day);
            var clockOnly = ClockOnly.Enabled(_localAppData);
            NoteClockOnly(clockOnly);
            var pulse = CrashTrace.Pulse(day);
            CrashTrace.Begin();
            CrashTrace.Guard("Dump", pulse, DumpOnHotkey);
            CrashTrace.Guard("RuntimeDump", pulse, DumpRuntimeDataOnHotkey);
            CrashTrace.Guard("Checkpoint", pulse, CheckpointOnHotkey);
            if (!_panelFailed && !_panelReady)
            {
                try
                {
                    using (PerfProbe.Measure(TimingPhase.PanelEnsure))
                    {
                        PanelView.Ensure(_localAppData);
                    }

                    _panelReady = true;
                    CrashTrace.Note("Panel", pulse);
                }
                catch (Exception ex)
                {
                    _panelFailed = true;
                    CrashTrace.Seen(ex, "Panel", pulse);
                }
            }

            CrashTrace.Guard("Stop", pulse, StopOnHotkey);
            CrashTrace.Guard("Resume", pulse, ResumeOnHotkey);
            CrashTrace.Guard("Escape", pulse, StopOnEscape);
            if (!FrameTick.Due(now, _nextTickTime))
            {
                if (clockOnly && dayClosed)
                {
                    FlushClockOnly(day, pulse);
                }

                return;
            }

            _nextTickTime = FrameTick.Next(now);
            // Hitch #1: Saga.Load only on the fast tick — not every rendered frame.
            if (ClockOnly.RunsBrain(clockOnly))
            {
                using (PerfProbe.Measure(TimingPhase.SagaLoad))
                {
                    Saga.Load(_localAppData, day);
                }
            }

            // Fast path: clock / needs / intro — never starve TryTime for business scans.
            using (PerfProbe.Measure(TimingPhase.FastTick))
            {
                if (ClockOnly.RunsBrain(clockOnly))
                {
                    CrashTrace.Guard("BeginGame", pulse, () => LiveDump.BeginGame(_localAppData));
                }

                CrashTrace.Guard("TryIntro", pulse, () => IntroBridge.Live(_localAppData));
                if (ClockOnly.RunsBrain(clockOnly))
                {
                    CrashTrace.Guard("HoldNeeds", pulse, () => LiveDump.HoldNeeds(_needs, _localAppData));
                    CrashTrace.Guard("StaffHold", pulse, () => StaffHoldBridge.Hold(_staff, _localAppData));
                }

                if (ClockOnly.RunsTiming(clockOnly))
                {
                    CrashTrace.Guard("TryTime", pulse, () => LiveDump.TryTime(_time, _localAppData));
                }

                if (ClockOnly.RunsBrain(clockOnly))
                {
                    CrashTrace.Guard("HourClock", pulse, () => LiveDump.TryHourClock(_localAppData));
                    if (day > 0 && _daytimeHqDay != day && CourseRun.IsSchoolOpen(CurrentHour()))
                    {
                        _daytimeHqDay = day;
                        CrashTrace.Guard("TryAdvanceHqDaytime", pulse, () => LiveDump.TryAdvanceHq(_localAppData));
                    }

                    if (WarehouseRent.DaytimeDue(
                        day,
                        _daytimeWarehouseDay,
                        WarehouseRent.Ready(TimeAdvanceBridge.SceneSettled(), TimeAdvanceBridge.TopBarReady())))
                    {
                        _daytimeWarehouseDay = day;
                        CrashTrace.Guard("TryAdvanceWarehouseDaytime", pulse, () => LiveDump.TryAdvanceWarehouse(_localAppData));
                        CrashTrace.Guard("TryAdvanceFactoryDaytime", pulse, () => LiveDump.TryAdvanceFactory(_localAppData));
                        CrashTrace.Guard("FillSlotsDaytime", pulse, () => LiveDump.FillSlots(_slots, _localAppData));
                    }
                }
            }

            if (clockOnly)
            {
                if (dayClosed)
                {
                    FlushClockOnly(day, pulse);
                }

                return;
            }

            if (!TimeAdvance.RunBusiness(
                    TimeAdvance.BusinessDue(now, _nextBusinessTime),
                    TimeAdvanceBridge.SceneSettled()))
            {
                return;
            }

            _nextBusinessTime = TimeAdvance.BusinessNext(now);
            string? rolled = null;
            using (PerfProbe.Measure(TimingPhase.BizTick))
            {
                PerfProbe.BeginBizTick();
                try
                {
                    BizGuard("TryExit", pulse, () => LiveDump.TryExit(_outside, _localAppData));
                    BizGuard("TryHome", pulse, () => LiveDump.TryHome(_localAppData));
                    string? rentLine = null;
                    BizGuard("TryRent", pulse, () => rentLine = LiveDump.TryRent(_rents, _localAppData));
                    if (SceneSettle.YieldAfterRent(SceneSettle.BuildingRentedLine(rentLine)))
                    {
                        return;
                    }

                    string? layoutLine = null;
                    BizGuard("TryLayout", pulse, () => layoutLine = LiveDump.TryLayout(_layouts, _localAppData));
                    if (SceneSettle.YieldAfterLoad(SceneSettle.LayoutLoadedLine(layoutLine)))
                    {
                        return;
                    }

                    string? sceneLine = null;
                    BizGuard(
                        "TrySceneLoad",
                        pulse,
                        () => sceneLine = LiveDump.TrySceneLoad(_sceneEnter, _ops, _localAppData));
                    if (SceneSettle.YieldAfterLoad(SceneSettle.LayoutLoadedLine(sceneLine)))
                    {
                        return;
                    }

                    BizGuard("TryOps", pulse, () => LiveDump.TryOps(_ops, _localAppData));
                    BizGuard("TryAgency", pulse, () => LiveDump.TryAgency(_localAppData));
                    BizGuard("RenameBuildings", pulse, () => LiveDump.RenameBuildings(_localAppData));
                    BizGuard("TryHr", pulse, () => LiveDump.TryHr(_localAppData));
                    BizGuard("ResetSearch", pulse, AgencyHireBridge.ResetSearch);
                    BizGuard("TryCapacity", pulse, () => LiveDump.TryCapacity(_capacity, _localAppData));
                    BizGuard("TryWholesaler", pulse, () => LiveDump.TryWholesaler(_contracts, _localAppData));
                    BizGuard("FillSlots", pulse, () => LiveDump.FillSlots(_slots, _localAppData));
                    // Hire/ops keep running on FF — LeaveSkipAlone is clock-hostile only.
                    BizGuard("TryCashier", pulse, () => LiveDump.TryCashier(_cashiers, _localAppData));
                    BizGuard("Headcount", pulse, () => HeadcountBridge.Hold(_headcount, _localAppData));
                    BizGuard("TryRestaff", pulse, () => LiveDump.TryRestaff(_cashiers, _localAppData));
                    BizGuard("FlagshipOpen", pulse, () => LiveDump.TryFlagshipOpen(_localAppData));
                    BizGuard("ReleaseCleaner", pulse, () => LiveDump.ReleaseCleaner(_cleaners, _mornings));
                    BizGuard("TryCleaner", pulse, () => LiveDump.TryCleaner(_cleaners, _localAppData));
                    BizGuard("TryWalk", pulse, () => StoreWalkBridge.Live(_localAppData));
                    BizGuard("TrySurvey", pulse, () => LiveDump.TrySurvey(_localAppData));
                    BizGuard("TryCover", pulse, () => LiveDump.TryCover(_mornings, _localAppData));
                    BizGuard("TryLoan", pulse, () => LiveDump.TryLoan(_loans, _localAppData));
                    BizGuard("TryRepay", pulse, () => LiveDump.TryRepay(_repays, _localAppData));
                    BizGuard("TryDesk", pulse, () => LiveDump.TryDesk(_desks, _localAppData));
                    BizGuard("TryDemand", pulse, () => LiveDump.TryDemand(_demands, _localAppData));
                    BizGuard("TryFacility", pulse, () => LiveDump.TryFacility(_facilities, _localAppData));
                    BizGuard("TryDeliveryPad", pulse, () => LiveDump.TryDeliveryPad(_localAppData));
                    BizGuard("TryTax", pulse, () => LiveDump.TryTax(_taxes, _localAppData));
                    if (StoreHealth.DumpDue(day, _healthDumpDay))
                    {
                        _healthDumpDay = day;
                        BizGuard("DumpOwnedHealth", pulse, () => LiveDump.DumpOwnedHealth(_localAppData));
                    }

                    var hour = CurrentHour();
                    if (StoreHealth.OpenDumpDue(day, hour, _openHealthDumpDay, StoreHealth.AnyUnstocked()))
                    {
                        _openHealthDumpDay = day;
                        BizGuard("DumpOpenHealth", pulse, () => LiveDump.DumpOpenHealth(_localAppData));
                    }

                    BizGuard("TryMarketing", pulse, () => LiveDump.TryMarketing(_marketing, _time, _localAppData));
                    BizGuard("NightCheck", pulse, () => LiveDump.NightCheck(_localAppData));
                    BizGuard("TryTakeover", pulse, () => LiveDump.TryTakeover(_marketing, _takeovers, _localAppData));
                    BizGuard("BareOpen", pulse, () => LiveDump.WatchBare(_localAppData));
                    // Once per day during school hours (6..19), retry fit-out so bare stores
                    // blocked on a course at midnight (reason=hours) can complete the course and open.
                    if (day > 0 && _daytimeFitOutDay != day && CourseRun.IsSchoolOpen(CurrentHour()))
                    {
                        _daytimeFitOutDay = day;
                        BizGuard("TryMarketDemands", pulse, () => LiveDump.TryMarketDemands(_localAppData));
                        BizGuard("TryOfficeBusinesses", pulse, () => LiveDump.TryOfficeBusinesses(_localAppData));
                        BizGuard("TryProductManufacturing", pulse, () => LiveDump.TryProductManufacturing(_localAppData));
                        BizGuard("TryFitOutDaytime", pulse, () => LiveDump.TryFitOut(_localAppData));
                    }

                    BizGuard("Roll", pulse, () => rolled = LiveDump.Roll(_days, _localAppData));
                    if (rolled != null)
                    {
                        using (PerfProbe.Measure(TimingPhase.DayRoll))
                        {
                            BizGuard("FillSlots", pulse, () => LiveDump.FillSlots(_slots, _localAppData));
                            BizGuard("ConnectStores", pulse, () => LiveDump.ConnectStores(_stores, _localAppData));
                            BizGuard("AssignPlans", pulse, () => LiveDump.AssignPlans(_plans, _localAppData));
                            BizGuard("Restock", pulse, () => LiveDump.RestockWarehouses(_restock, _localAppData));
                            BizGuard("NightCheck", pulse, () => LiveDump.NightCheck(_localAppData));
                            // Fit-out once per day roll — never per frame (scene scans stall the clock).
                            BizGuard("TryFitOut", pulse, () => LiveDump.TryFitOut(_localAppData));
                            BizGuard("TryInsurance", pulse, () => LiveDump.TryInsurance(_localAppData));
                            // Runs during SkipTime too: the playbook (open / where / money) lives here.
                            // The time-skip call inside it stays off while skipping (TimeAdvanceBridge.Defer).
                            if (Autopilot.Enabled)
                            {
                                BizGuard("RunAutopilot", pulse, () => LiveDump.RunAutopilot(_localAppData));
                            }
                        }
                    }
                }
                finally
                {
                    PerfProbe.EndBizTick();
                }
            }

            if (rolled != null)
            {
                var completed = day > 1 ? day - 1 : day;
                using (PerfProbe.Measure(TimingPhase.Telemetry))
                {
                    BizGuard("Telemetry", pulse, () => LiveDump.WriteTelemetry(_localAppData));
                }

                BizGuard(
                    "PerfSummary",
                    pulse,
                    () =>
                    {
                        PerfProbe.NoteBuildings(LiveDump.OwnedBuildingCount());
                        LiveDump.RecordPerf(_localAppData, PerfProbe.FlushBizTickLine(completed));
                        LiveDump.RecordPerf(_localAppData, PerfProbe.FlushDaySummary(completed));
                        LiveDump.RecordPerf(_localAppData, PerfProbe.FlushRollLine(completed));
                    });
            }
        }

        private void NoteClockOnly(bool clockOnly)
        {
            if (_clockNoted || !clockOnly)
            {
                return;
            }

            _clockNoted = true;
            LoadLog.AppendRaw(
                LoadLog.CeoLogPath(_localAppData),
                "clock.only version=" + LoadLog.Version + " on=true" + Environment.NewLine);
        }

        private void FlushClockOnly(int day, string pulse)
        {
            var completed = day > 1 ? day - 1 : day;
            BizGuard(
                "PerfSummary",
                pulse,
                () =>
                {
                    PerfProbe.NoteBuildings(LiveDump.OwnedBuildingCount());
                    LiveDump.RecordPerf(_localAppData, PerfProbe.FlushBizTickLine(completed));
                    LiveDump.RecordPerf(_localAppData, PerfProbe.FlushDaySummary(completed));
                    LiveDump.RecordPerf(_localAppData, PerfProbe.FlushRollLine(completed));
                });
        }

        private static void BizGuard(string name, string pulse, Action action)
        {
            using (PerfProbe.MeasureBizCall(name))
            {
                CrashTrace.Guard(name, pulse, action);
            }
        }

        private static int CurrentDay()
        {
            try
            {
                var current = SaveGameManager.Current;
                return current == null ? 0 : current.Day;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static int CurrentHour()
        {
            try
            {
                var current = SaveGameManager.Current;
                return current == null ? -1 : current.Hour;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        private void DumpOnHotkey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.f8Key.wasPressedThisFrame)
            {
                return;
            }

            LiveDump.Dump(_localAppData);
        }

        private void DumpRuntimeDataOnHotkey()
        {
            var keyboard = Keyboard.current;
            var pressed = keyboard != null && keyboard.f7Key.wasPressedThisFrame;
            if (!pressed && !Input.GetKeyDown(KeyCode.F7))
            {
                return;
            }

            RuntimeDataBridge.Dump(_localAppData);
        }

        private void CheckpointOnHotkey()
        {
            var keyboard = Keyboard.current;
            var pressed = keyboard != null && keyboard.f11Key.wasPressedThisFrame;
            if (!pressed && !Input.GetKeyDown(KeyCode.F11))
            {
                return;
            }

            CheckpointBridge.TryHotkey(_localAppData);
        }

        private void ResumeOnHotkey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.f6Key.wasPressedThisFrame)
            {
                return;
            }

            var now = Time.unscaledTime;
            if (!Controls.AcceptHotkey(now, _lastF6At))
            {
                return;
            }

            _lastF6At = now;
            var on = Controls.ToggleSkipOnly(TimeAdvanceBridge.DesiredOn);
            var cancelled = false;
            if (on)
            {
                TimeAdvanceBridge.Resume(_localAppData);
                _time.ClearWait();
            }
            else
            {
                cancelled = TimeAdvanceBridge.Stop();
                _time.ClearWait();
                if (cancelled)
                {
                    var current = SaveGameManager.Current;
                    TimeAdvance.RecordSynced(_localAppData, current == null ? 0 : current.Day, "stop", "f6");
                }
            }

            var running = TimeAdvanceBridge.IsRunning();
            LoadLog.AppendRaw(
                LoadLog.CeoLogPath(_localAppData),
                "controls.pressed version=" + LoadLog.Version
                    + " action=toggle-skip key=f6 on=" + (on ? "true" : "false")
                    + " cancelled=" + (cancelled ? "true" : "false")
                    + " running=" + (running ? "true" : "false")
                    + Environment.NewLine);
        }

        private void StopOnEscape()
        {
            var keyboard = Keyboard.current;
            var pressed = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            if (!pressed && !Input.GetKeyDown(KeyCode.Escape))
            {
                return;
            }

            if (!TimeAdvance.EscParks(true, TimeAdvanceBridge.DesiredOn))
            {
                return;
            }

            TimeAdvanceBridge.Stop();
            if (Controls.EscPausesAutopilot())
            {
                Controls.Pause();
            }

            _time.ClearWait();
            var current = SaveGameManager.Current;
            TimeAdvance.RecordSynced(_localAppData, current == null ? 0 : current.Day, "stop", "esc");
        }

        private void StopOnHotkey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.f10Key.wasPressedThisFrame || !Autopilot.Enabled)
            {
                return;
            }

            Controls.Pause();
            if (TimeAdvanceBridge.DesiredOn)
            {
                TimeAdvanceBridge.Toggle(_localAppData, "f10");
            }
            else
            {
                TimeAdvanceBridge.Stop();
            }

            LoadLog.AppendRaw(
                LoadLog.CeoLogPath(_localAppData),
                "autopilot.paused version=" + LoadLog.Version + " reason=f10" + Environment.NewLine);
        }
    }
}
