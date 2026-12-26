using System;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public enum InsuranceTier
    {
        None = 0,
        Bronze = 1,
        Silver = 2,
        Gold = 3,
    }

    public sealed class HrPolicyPick
    {
        public HrPolicyPick(
            bool act,
            InsuranceTier wanted,
            string action,
            int backupCashiers,
            int backupCleaners,
            int liveCap,
            string call,
            string reason,
            string winner)
        {
            Act = act;
            Wanted = wanted;
            Action = action ?? "";
            BackupCashiers = backupCashiers;
            BackupCleaners = backupCleaners;
            LiveCap = liveCap;
            Call = call ?? "";
            Reason = reason ?? "";
            Winner = winner ?? "";
        }

        public bool Act { get; }

        public InsuranceTier Wanted { get; }

        public string Action { get; }

        public int BackupCashiers { get; }

        public int BackupCleaners { get; }

        public int LiveCap { get; }

        public string Call { get; }

        public string Reason { get; }

        public string Winner { get; }
    }

    public static class HrPolicy
    {
        public const int GoldBeforeStores = 8;

        public const int GoldContactStores = 6;

        public const int BronzeStaff = 10;

        public const int SilverSkill = 33;

        public const int GoldSkill = 66;

        public const string BronzeDemand = "ba:jobdemand_bronzehealthinsurance";

        public const string SilverDemand = "ba:jobdemand_silverhealthinsurance";

        public const string GoldDemand = "ba:jobdemand_goldhealthinsurance";

        public static bool IsInsurance(string? demand)
        {
            var name = demand ?? "";
            return name == BronzeDemand
                || name == SilverDemand
                || name == GoldDemand
                || name == "ba:jobdemand_healthinsurance"
                || name.IndexOf("healthinsurance", StringComparison.Ordinal) >= 0;
        }

        public static bool IsHours(string? demand)
        {
            var name = demand ?? "";
            return name == "ba:jobdemand_fulltime"
                || name == "ba:jobdemand_parttime"
                || name == "ba:jobdemand_fourdaysweek"
                || name == "ba:jobdemand_fivedaysweek"
                || name == "ba:jobdemand_freeweekends"
                || name == "ba:jobdemand_nomornings"
                || name == "ba:jobdemand_noevenings"
                || name == "ba:jobdemand_nonights"
                || name == "ba:jobdemand_noafternoons";
        }

        public static bool On(InsuranceTier current, InsuranceTier wanted)
        {
            return current != InsuranceTier.None && current >= wanted;
        }

        public static HrPolicyPick Decide(
            bool hrSeated,
            bool stageTwo,
            int assignedStaff,
            int districtStores,
            InsuranceTier current,
            float hrSkill,
            int liveCap,
            bool offerPending,
            bool offerReady,
            ApiNote? api)
        {
            var backups = hrSeated && liveCap > 0 ? 1 : 0;
            if (!hrSeated || !stageTwo)
            {
                return Hold(InsuranceTier.None, 0, 0, liveCap, "stage1", "stage1");
            }

            var wanted = Wanted(assignedStaff, districtStores, current);
            if (offerPending && !offerReady)
            {
                return Hold(wanted, backups, backups, liveCap, "pending", "pending");
            }

            if (current == InsuranceTier.None)
            {
                if (offerReady)
                {
                    var accept = api == null ? "" : api.Call("insurance accept");
                    if (accept.Length == 0)
                    {
                        return Hold(wanted, backups, backups, liveCap, "nocall", "nocall");
                    }

                    return new HrPolicyPick(true, wanted, "accept", backups, backups, liveCap, accept, "accept", "accept");
                }

                var contact = api == null ? "" : api.Call("insurance contact");
                if (contact.Length == 0)
                {
                    return Hold(wanted, backups, backups, liveCap, "nocall", "nocall");
                }

                return new HrPolicyPick(
                    true,
                    wanted == InsuranceTier.None ? InsuranceTier.Bronze : wanted,
                    "contact",
                    backups,
                    backups,
                    liveCap,
                    contact,
                    TierName(wanted == InsuranceTier.None ? InsuranceTier.Bronze : wanted),
                    "contact");
            }

            if (current >= wanted)
            {
                return Hold(wanted, backups, backups, liveCap, "held", "held");
            }

            var needSkill = current == InsuranceTier.Bronze ? SilverSkill : GoldSkill;
            if (hrSkill < needSkill)
            {
                return Hold(wanted, backups, backups, liveCap, "skill", "skill");
            }

            var upgrade = api == null ? "" : api.Call("insurance upgrade");
            if (upgrade.Length == 0)
            {
                return Hold(wanted, backups, backups, liveCap, "nocall", "nocall");
            }

            return new HrPolicyPick(true, wanted, "upgrade", backups, backups, liveCap, upgrade, "upgrade", "upgrade");
        }

        public static string Record(string localAppData, HrPolicyPick? pick, int day)
        {
            if (pick == null || !pick.Act)
            {
                return "";
            }

            var prefix = pick.Action == "accept" || pick.Action == "upgrade"
                ? "insurance.on"
                : "insurance.contacted";
            var line = prefix + " version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " tier=" + TierName(pick.Wanted)
                + " backups=" + pick.BackupCashiers.ToString(CultureInfo.InvariantCulture)
                + " cap=" + pick.LiveCap.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        public static string RecordOn(string localAppData, InsuranceTier tier, int backups, int cap, string call, int day)
        {
            if (tier == InsuranceTier.None || string.IsNullOrEmpty(call))
            {
                return "";
            }

            var line = "insurance.on version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " tier=" + TierName(tier)
                + " backups=" + backups.ToString(CultureInfo.InvariantCulture)
                + " cap=" + cap.ToString(CultureInfo.InvariantCulture)
                + " call=" + call;
            return AppendOnce(localAppData, line);
        }

        public static string TierName(InsuranceTier tier)
        {
            if (tier == InsuranceTier.Gold)
            {
                return "gold";
            }

            if (tier == InsuranceTier.Silver)
            {
                return "silver";
            }

            if (tier == InsuranceTier.Bronze)
            {
                return "bronze";
            }

            return "none";
        }

        public static InsuranceTier Parse(string? name)
        {
            if (string.Equals(name, "Gold", StringComparison.OrdinalIgnoreCase) || name == "gold")
            {
                return InsuranceTier.Gold;
            }

            if (string.Equals(name, "Silver", StringComparison.OrdinalIgnoreCase) || name == "silver")
            {
                return InsuranceTier.Silver;
            }

            if (string.Equals(name, "Bronze", StringComparison.OrdinalIgnoreCase) || name == "bronze")
            {
                return InsuranceTier.Bronze;
            }

            return InsuranceTier.None;
        }

        private static InsuranceTier Wanted(int assignedStaff, int districtStores, InsuranceTier current)
        {
            _ = assignedStaff;
            if (districtStores >= GoldContactStores)
            {
                return InsuranceTier.Gold;
            }

            if (current >= InsuranceTier.Bronze)
            {
                return InsuranceTier.Silver;
            }

            return InsuranceTier.Bronze;
        }

        private static HrPolicyPick Hold(
            InsuranceTier wanted,
            int cashiers,
            int cleaners,
            int liveCap,
            string reason,
            string winner)
        {
            return new HrPolicyPick(false, wanted, "", cashiers, cleaners, liveCap, "", reason, winner);
        }

        private static string AppendOnce(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        return line;
                    }
                }
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
            return line;
        }
    }
}
