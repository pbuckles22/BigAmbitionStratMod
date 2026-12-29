using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5-rb.2. Clothing, jewelry, and electronics keep an HR-trained guard
    // on every open shift. Gift shops still use the theft gate.
    // 10.6a.4c. retail.guarded writes once per store per day so Walk-Soak can score cover.
    public static class RetailSecurity
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, string> Guarded =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly HashSet<string> Seeded =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public const string Locker = "ba:itemname_securityguardlocker";

        public const string Skill = "ba:skill_securityguard";

        public const string HireSkill = "SecurityGuard";

        public const string Role = "Guard";

        public const int TrainingTarget = 100;

        public const int LockerFloor = 2;

        public const string GuardCall = "Controllers.SecurityGuardLockerController.AssignEmployee";

        public const string PlaceCall = "BuildingRegistration.AddItemInstanceToBuilding";

        public static bool NeedsGuard(string? type)
        {
            return type == BusinessTypes.ClothingStore
                || type == BusinessTypes.JewelryStore
                || type == BusinessTypes.ElectronicsStore;
        }

        public static bool Ready(bool fitted)
        {
            return fitted;
        }

        public static int HoursStage(int stage, bool fitted)
        {
            if (fitted && stage < 2)
            {
                return 2;
            }

            return stage;
        }

        public static int OpenShifts(string? type, int stage)
        {
            if (!NeedsGuard(type))
            {
                return 0;
            }

            var hours = SchedulePolicy.ForBusiness(type, stage);
            return hours.StationShifts.Count;
        }

        public static int GuardsNeeded(string? type, int stage)
        {
            return OpenShifts(type, stage);
        }

        public static bool NeedsLocker(string? type, int lockerCount, int stage)
        {
            if (!NeedsGuard(type))
            {
                return false;
            }

            var need = GuardsNeeded(type, stage);
            return need > 0 && lockerCount < need;
        }

        public static bool Covered(string? type, int stage, int guardsOnOpenShifts, int minSkill)
        {
            if (!NeedsGuard(type))
            {
                return true;
            }

            var need = GuardsNeeded(type, stage);
            return need > 0
                && guardsOnOpenShifts >= need
                && minSkill >= TrainingTarget;
        }

        public static bool HoldClosedUntilCovered(string? type, bool fitted, bool covered)
        {
            if (!NeedsGuard(type))
            {
                return false;
            }

            return !fitted || !covered;
        }

        public static bool NeedsOpenDays(bool fitted, bool anyDayOpen)
        {
            return fitted && !anyDayOpen;
        }

        public static bool ShouldOpenDoors(string? type, bool fitted, bool covered)
        {
            return NeedsGuard(type) && fitted && covered;
        }

        public static bool ShouldRecord(string? type, int stage, int guardsOnOpenShifts, int minSkill)
        {
            return NeedsGuard(type) && Covered(type, stage, guardsOnOpenShifts, minSkill);
        }

        public static string GuardLine(
            int day,
            string street,
            int number,
            string type,
            int guards,
            int shifts,
            int skill,
            int lockers)
        {
            return "retail.guarded version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " type=" + (type ?? "")
                + " guards=" + guards.ToString(CultureInfo.InvariantCulture)
                + " shifts=" + shifts.ToString(CultureInfo.InvariantCulture)
                + " skill=" + skill.ToString(CultureInfo.InvariantCulture)
                + " lockers=" + lockers.ToString(CultureInfo.InvariantCulture)
                + " call=" + GuardCall;
        }

        public static string MissLine(int day, string reason)
        {
            return "retail.security.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "");
        }

        public static string Record(
            string localAppData,
            int day,
            string street,
            int number,
            string type,
            int guards,
            int shifts,
            int skill,
            int lockers,
            int stage)
        {
            var line = GuardLine(day, street, number, type, guards, shifts, skill, lockers);
            if (!ShouldRecord(type, stage, guards, skill))
            {
                return "";
            }

            if (string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            var key = path + "\n"
                + day.ToString(CultureInfo.InvariantCulture) + "\n"
                + (street ?? "") + "\n"
                + number.ToString(CultureInfo.InvariantCulture) + "\n"
                + skill.ToString(CultureInfo.InvariantCulture);
            lock (Gate)
            {
                if (Guarded.TryGetValue(key, out var cached))
                {
                    return cached;
                }

                SeedGuarded(path);
                if (Guarded.TryGetValue(key, out cached))
                {
                    return cached;
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? localAppData);
            LoadLog.AppendRaw(path, line + Environment.NewLine);
            lock (Gate)
            {
                Guarded[key] = line;
            }

            return line;
        }

        public static void Reset()
        {
            lock (Gate)
            {
                Guarded.Clear();
                Seeded.Clear();
            }
        }

        private static void SeedGuarded(string path)
        {
            if (!Seeded.Add(path) || !File.Exists(path))
            {
                return;
            }

            foreach (var prior in LoadLog.ReadAllLines(path))
            {
                if (!prior.StartsWith("retail.guarded ", StringComparison.Ordinal))
                {
                    continue;
                }

                var day = Field(prior, "day");
                var street = Field(prior, "street");
                var number = Field(prior, "number");
                var skill = Field(prior, "skill");
                if (day.Length == 0 || street.Length == 0 || number.Length == 0 || skill.Length == 0)
                {
                    continue;
                }

                Guarded[path + "\n" + day + "\n" + street + "\n" + number + "\n" + skill] = prior;
            }
        }

        private static string Field(string line, string key)
        {
            var token = " " + key + "=";
            var start = line.IndexOf(token, StringComparison.Ordinal);
            if (start < 0)
            {
                return "";
            }

            start += token.Length;
            var end = line.IndexOf(' ', start);
            return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
        }
    }
}
