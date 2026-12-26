using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class HrPlanWritePick
    {
        public HrPlanWritePick(
            bool write,
            string kind,
            string planId,
            int trainingTarget,
            bool replaceAbsent,
            bool autoReplace,
            int dealbreakers,
            int skillTarget,
            string call,
            string reason)
        {
            Write = write;
            Kind = kind ?? "";
            PlanId = planId ?? "";
            TrainingTarget = trainingTarget;
            ReplaceAbsent = replaceAbsent;
            AutoReplace = autoReplace;
            Dealbreakers = dealbreakers;
            SkillTarget = skillTarget;
            Call = call ?? "";
            Reason = reason ?? "";
        }

        public bool Write { get; }

        public string Kind { get; }

        public string PlanId { get; }

        public int TrainingTarget { get; }

        public bool ReplaceAbsent { get; }

        public bool AutoReplace { get; }

        public int Dealbreakers { get; }

        public int SkillTarget { get; }

        public string Call { get; }

        public string Reason { get; }
    }

    public static class HrPlanWrite
    {
        public const string HrWriteCall = "Buildings.Office.Headquarters.HrManagerPlan.trainingTarget";

        public const string HuntWriteCall = "Buildings.Office.Headquarters.HeadhunterPlan.StartRecruiting";

        public static HrPlanWritePick WriteHr(
            bool hrSeated,
            string? planId,
            int trainingTarget,
            bool replaceAbsent,
            ApiNote? api)
        {
            _ = trainingTarget;
            _ = replaceAbsent;
            var id = planId ?? "";
            var call = api == null ? "" : api.Call("staff plan write");
            if (!hrSeated)
            {
                return None("hr", id, "unseated");
            }

            if (id.Length == 0)
            {
                return None("hr", id, "blank");
            }

            if (call.Length == 0)
            {
                return None("hr", id, "nocall");
            }

            return new HrPlanWritePick(
                true,
                "hr",
                id,
                HrStaff.TrainingTarget,
                true,
                false,
                0,
                0,
                call,
                "write");
        }

        public static HrPlanWritePick WriteHunt(
            bool hunterBound,
            string? planId,
            bool autoReplace,
            int dealbreakers,
            int skillTarget,
            ApiNote? api)
        {
            _ = autoReplace;
            _ = dealbreakers;
            _ = skillTarget;
            var id = planId ?? "";
            var call = api == null ? "" : api.Call("headhunter plan write");
            if (!hunterBound)
            {
                return None("headhunter", id, "unbound");
            }

            if (id.Length == 0)
            {
                return None("headhunter", id, "blank");
            }

            if (call.Length == 0)
            {
                return None("headhunter", id, "nocall");
            }

            return new HrPlanWritePick(
                true,
                "headhunter",
                id,
                0,
                false,
                true,
                0,
                (int)HeadhunterStaff.MinSkill,
                call,
                "write");
        }

        public static string Record(string localAppData, HrPlanWritePick? pick, int day)
        {
            if (pick == null || !pick.Write)
            {
                return "";
            }

            var line = "staff.planned version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " kind=" + pick.Kind
                + " plan=" + pick.PlanId;
            if (pick.Kind == "hr")
            {
                line += " target=" + pick.TrainingTarget.ToString(CultureInfo.InvariantCulture)
                    + " replace=" + (pick.ReplaceAbsent ? "true" : "false");
            }
            else
            {
                line += " skill=" + pick.SkillTarget.ToString(CultureInfo.InvariantCulture)
                    + " replace=" + (pick.AutoReplace ? "true" : "false")
                    + " dealbreakers=" + pick.Dealbreakers.ToString(CultureInfo.InvariantCulture);
            }

            line += " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        private static HrPlanWritePick None(string kind, string planId, string reason)
        {
            return new HrPlanWritePick(false, kind, planId, 0, false, false, 0, 0, "", reason);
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
