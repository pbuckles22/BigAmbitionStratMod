using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class StaffSense
    {
        public StaffSense(bool registerStaffed, bool cleanerStaffed, float satisfaction)
        {
            RegisterStaffed = registerStaffed;
            CleanerStaffed = cleanerStaffed;
            Satisfaction = satisfaction;
        }

        public bool RegisterStaffed { get; }

        public bool CleanerStaffed { get; }

        public float Satisfaction { get; }

        public bool Staffed =>
            RegisterStaffed
            && CleanerStaffed
            && Satisfaction >= StoreHealthGate.SatisfactionFloor;
    }

    public sealed class StaffShift
    {
        public const string Register = "register";

        public const string Cleaner = "cleaner";

        public StaffShift(string? employeeId, string? itemInstanceId, string? kind)
        {
            EmployeeId = employeeId ?? "";
            ItemInstanceId = itemInstanceId ?? "";
            Kind = kind ?? "";
        }

        public string EmployeeId { get; }

        public string ItemInstanceId { get; }

        public string Kind { get; }
    }

    public static class StoreStaff
    {
        public static StaffSense Sense(
            bool registerAssigned,
            bool cleanerAssigned,
            float satisfaction,
            int employeeHeadcount = 0)
        {
            _ = employeeHeadcount;
            return new StaffSense(registerAssigned, cleanerAssigned, satisfaction);
        }

        public static StaffSense Sense(StaffSense? stations)
        {
            if (stations == null)
            {
                return new StaffSense(false, false, 0f);
            }

            return Sense(stations.RegisterStaffed, stations.CleanerStaffed, stations.Satisfaction);
        }

        // 19.4.5: real employee satisfaction readings (0..100 from EmployeeInstance.satisfaction) replace
        // the synthetic 100f/0f boolean. Missing stations or a no-employee warning still return 0f.
        // Empty/non-finite readings fall back to 100f when stations are staffed and not warned.
        public static float Satisfaction(
            bool registerStaffed,
            bool cleanerStaffed,
            bool warnedNoEmployee,
            IReadOnlyList<float>? employeeSatisfactions,
            string? businessType = null,
            bool stationRequired = true)
        {
            var needsStation = stationRequired
                || FitOut.CashierNeeded(businessType)
                || (businessType ?? "") != BusinessTypes.Gym;
            // Unstaffed gym: vanilla warnedLastHourAboutNoEmployee stays true because
            // BusinessHelper.HasMissingRequiredEmployee ignores cleaning stations and wants a
            // Default trainer on the fitness planning board. That warning is the unstaffed
            // design, not a G3 miss. Still require a cleaner and the satisfaction floor.
            var unstaffedGym = !needsStation;
            if ((needsStation && !registerStaffed)
                || !cleanerStaffed
                || (warnedNoEmployee && !unstaffedGym))
            {
                return 0f;
            }

            if (employeeSatisfactions == null || employeeSatisfactions.Count == 0)
            {
                return 100f;
            }

            var sum = 0f;
            var count = 0;
            for (var i = 0; i < employeeSatisfactions.Count; i++)
            {
                var value = employeeSatisfactions[i];
                if (float.IsNaN(value) || float.IsInfinity(value))
                {
                    continue;
                }

                if (value < 0f)
                {
                    value = 0f;
                }
                else if (value > 100f)
                {
                    value = 100f;
                }

                sum += value;
                count++;
            }

            return count == 0 ? 100f : sum / count;
        }

        public static StaffSense FromShifts(
            IReadOnlyList<StaffShift>? shifts,
            bool warnedNoEmployee,
            float satisfactionWhenOk = 100f)
        {
            if (shifts == null || shifts.Count == 0)
            {
                return Sense(false, false, 0f);
            }

            var register = false;
            var cleaner = false;
            foreach (var shift in shifts)
            {
                if (shift == null || shift.EmployeeId.Length == 0)
                {
                    continue;
                }

                if (shift.Kind == StaffShift.Register)
                {
                    register = true;
                }
                else if (shift.Kind == StaffShift.Cleaner)
                {
                    cleaner = true;
                }
            }

            var satisfaction = register && cleaner && !warnedNoEmployee
                ? satisfactionWhenOk
                : 0f;
            return Sense(register, cleaner, satisfaction);
        }

        public static LiveProbe CleanerOnStation(bool shiftStaffed, Func<bool>? liveRead)
        {
            return CleanerOnStation(shiftStaffed, playerInside: true, liveRead);
        }

        public static LiveProbe CleanerOnStation(
            bool shiftStaffed,
            bool playerInside,
            Func<bool>? liveRead)
        {
            // Winner: a staffed shift skips the live read. Outside, the scene
            // cannot see that building's station, so the schedule stays the answer.
            if (shiftStaffed || !SceneCache.NeedSceneFind(playerInside))
            {
                return new LiveProbe(Cleaner.OnStation(shiftStaffed, false), false);
            }

            var live = liveRead != null && liveRead();
            return new LiveProbe(Cleaner.OnStation(false, live), true);
        }

        public static bool ReadsCashRegister(string? businessType)
        {
            return FitOut.CashierNeeded(businessType);
        }

        public static LiveProbe RegisterOnDuty(
            bool shiftRegister,
            bool cashierNeeded,
            bool stationRequired,
            int employeeCount,
            Func<bool>? liveRead)
        {
            if (shiftRegister)
            {
                return new LiveProbe(true, false);
            }

            if (!cashierNeeded && !stationRequired && employeeCount <= 0)
            {
                return new LiveProbe(false, false);
            }

            if (liveRead == null)
            {
                return new LiveProbe(false, false);
            }

            var live = liveRead();
            return new LiveProbe(live, true);
        }
    }

    public readonly struct LiveProbe
    {
        public LiveProbe(bool staffed, bool readLive)
        {
            Staffed = staffed;
            ReadLive = readLive;
        }

        public bool Staffed { get; }

        public bool ReadLive { get; }
    }

    public sealed class FitOutProgress
    {
        public FitOutProgress(
            bool layoutLoaded,
            bool opsAssigned,
            bool capacityMatched,
            bool contractSigned,
            bool cashierHired)
        {
            LayoutLoaded = layoutLoaded;
            OpsAssigned = opsAssigned;
            CapacityMatched = capacityMatched;
            ContractSigned = contractSigned;
            CashierHired = cashierHired;
        }

        public bool LayoutLoaded { get; }

        public bool OpsAssigned { get; }

        public bool CapacityMatched { get; }

        public bool ContractSigned { get; }

        public bool CashierHired { get; }

        public static FitOutProgress Bare()
        {
            return new FitOutProgress(false, false, false, false, false);
        }

        public static FitOutProgress Fitted()
        {
            return new FitOutProgress(true, true, true, true, true);
        }
    }

    public sealed class FitOutPick
    {
        public FitOutPick(string place, string step, bool chosen, string? gate = null)
        {
            Place = place ?? "";
            Step = step ?? "";
            Chosen = chosen;
            Gate = gate ?? "";
        }

        public string Place { get; }

        public string Step { get; }

        public bool Chosen { get; }

        public string Gate { get; }

        public static FitOutPick None()
        {
            return new FitOutPick("", "", false);
        }
    }

    public sealed class FitOutSite
    {
        public FitOutSite(string street, int number, bool bare, FitOutProgress? progress)
        {
            Street = street ?? "";
            Number = number;
            Bare = bare;
            Progress = progress ?? FitOutProgress.Bare();
        }

        public string Street { get; }

        public int Number { get; }

        public bool Bare { get; }

        public FitOutProgress Progress { get; }

        public string Place
        {
            get
            {
                return Street + " " + Number.ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    public static class FitOut
    {
        /// <summary>
        /// Cashier step applies only to stores that sign a wholesaler contract. Cashier.Hire needs a
        /// signed contract, and a Gym (Workstation) never signs one, so its register is staffed by shift
        /// roles (gym trainer) instead. Without this, the cashier step stays open forever and TryFitOut
        /// starves every later rented store (10.5a.2, live 1.24.2.13: 3rd Street stuck on cashier day 2+).
        /// </summary>
        public static bool CashierNeeded(string? businessType)
        {
            return Modes.SignsContract(businessType);
        }

        public static FitOutProgress Progress(
            string? businessType,
            bool layout,
            bool ops,
            bool capacity,
            bool contract,
            bool cashierHired)
        {
            return new FitOutProgress(
                layout,
                ops,
                capacity,
                contract,
                !CashierNeeded(businessType) || cashierHired);
        }

        public static FitOutPick Decide(
            IReadOnlyList<StoreHealth>? priorStores,
            string? place,
            FitOutProgress? bare,
            string? requiredCourse = null)
        {
            var gate = CourseGate.Name(priorStores, place, bare, requiredCourse);
            if (gate.Length > 0)
            {
                return new FitOutPick(place ?? "", "", false, gate);
            }

            if (string.IsNullOrEmpty(place) || bare == null)
            {
                return FitOutPick.None();
            }

            if (!bare.LayoutLoaded
                && (priorStores == null
                    || priorStores.Count == 0
                    || !StoreHealthGate.ExpansionAllowed(priorStores)))
            {
                return FitOutPick.None();
            }

            if (!bare.LayoutLoaded)
            {
                return new FitOutPick(place, "layout", true);
            }

            if (!bare.OpsAssigned)
            {
                return new FitOutPick(place, "ops", true);
            }

            if (!bare.CapacityMatched)
            {
                return new FitOutPick(place, "capacity", true);
            }

            if (!bare.ContractSigned)
            {
                return new FitOutPick(place, "contract", true);
            }

            if (!bare.CashierHired)
            {
                return new FitOutPick(place, "cashier", true);
            }

            return FitOutPick.None();
        }

        public static string PlaceNeedingOps(IReadOnlyList<FitOutSite>? sites)
        {
            if (sites == null)
            {
                return "";
            }

            foreach (var site in sites)
            {
                if (site == null || site.Bare || site.Street.Length == 0 || site.Number <= 0)
                {
                    continue;
                }

                if (site.Progress.LayoutLoaded && !site.Progress.OpsAssigned)
                {
                    return site.Place;
                }
            }

            return "";
        }

        public static FitOutPick BareLot(
            IReadOnlyList<StoreHealth>? owned,
            IReadOnlyList<FitOutSite>? sites,
            string? requiredCourse)
        {
            if (sites == null)
            {
                return FitOutPick.None();
            }

            foreach (var site in sites)
            {
                if (site == null || !site.Bare || site.Street.Length == 0 || site.Number <= 0)
                {
                    continue;
                }

                var priors = new List<StoreHealth>();
                if (owned != null)
                {
                    foreach (var health in owned)
                    {
                        if (health != null && health.Place != site.Place)
                        {
                            priors.Add(health);
                        }
                    }
                }

                var pick = Decide(priors, site.Place, FitOutProgress.Bare(), requiredCourse);
                if (pick.Gate.Length > 0 || pick.Chosen)
                {
                    return pick;
                }
            }

            return FitOutPick.None();
        }

        public static string Line(FitOutPick? pick, int day)
        {
            if (pick == null || !pick.Chosen)
            {
                return "store.fitout version=" + LoadLog.Version
                    + " day=" + day.ToString(CultureInfo.InvariantCulture)
                    + " place= step= chosen=false";
            }

            return "store.fitout version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " place=" + pick.Place
                + " step=" + pick.Step
                + " chosen=true";
        }

        public static string Record(string localAppData, FitOutPick? pick, int day)
        {
            var line = Line(pick, day);
            if (pick == null || !pick.Chosen)
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(path, line + System.Environment.NewLine);
            return line;
        }
    }
}
