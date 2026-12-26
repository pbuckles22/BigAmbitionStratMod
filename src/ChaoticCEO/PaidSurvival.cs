using System;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class SurvivalPick
    {
        public SurvivalPick(
            bool due,
            bool paid,
            bool slept,
            bool ate,
            float happiness,
            string sleepCall,
            string foodCall,
            string happinessCall,
            string reason)
        {
            Due = due;
            Paid = paid;
            Slept = slept;
            Ate = ate;
            Happiness = happiness;
            SleepCall = sleepCall ?? "";
            FoodCall = foodCall ?? "";
            HappinessCall = happinessCall ?? "";
            Reason = reason ?? "";
        }

        public bool Due { get; }

        public bool Paid { get; }

        public bool Slept { get; }

        public bool Ate { get; }

        public float Happiness { get; }

        public string SleepCall { get; }

        public string FoodCall { get; }

        public string HappinessCall { get; }

        public string Reason { get; }
    }

    public static class PaidSurvival
    {
        public const float HappinessFloor = 80f;

        public const string FoodItem = "ba:itemname_pizza";

        public const string HappinessModifier = "ba:happinessmodifier_walked_in_the_park";

        public static bool Due(PlayerNeeds? now)
        {
            if (now == null)
            {
                return false;
            }

            return TimeAdvance.BelowFloor(now);
        }

        public static string HappinessCall(ApiNote? api)
        {
            return api == null ? "" : api.Call("happiness");
        }

        public static SurvivalPick Decide(PlayerNeeds? now, decimal cash, ApiNote? api)
        {
            if (now == null || !Due(now))
            {
                return None(now == null ? 0f : now.Happiness, "ok");
            }

            if (cash <= 0m)
            {
                return new SurvivalPick(true, false, false, false, now.Happiness, "", "", "", "cash");
            }

            var care = TimeAdvance.Care(now, api);
            var happy = HappinessCall(api);
            if (!care.Due || happy.Length == 0)
            {
                return None(now.Happiness, "nocall");
            }

            return new SurvivalPick(
                true,
                true,
                care.Slept,
                care.Ate,
                now.Happiness,
                care.SleepCall,
                care.FoodCall,
                happy,
                "paid");
        }

        public static SurvivalPick AfterCare(SurvivalPick? pick, PlayerNeeds? after)
        {
            if (pick == null)
            {
                return None(after == null ? 0f : after.Happiness, "ok");
            }

            if (!pick.Paid || after == null)
            {
                return pick;
            }

            return new SurvivalPick(
                pick.Due,
                pick.Paid,
                pick.Slept,
                pick.Ate,
                after.Happiness,
                pick.SleepCall,
                pick.FoodCall,
                pick.HappinessCall,
                pick.Reason);
        }

        public static string RecordNeeds(string localAppData, PlayerNeeds? now, int day)
        {
            if (now == null || day <= 0)
            {
                return "";
            }

            var line = "needs.read version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " energy=" + now.Energy.ToString("0.##", CultureInfo.InvariantCulture)
                + " hunger=" + now.Hunger.ToString("0.##", CultureInfo.InvariantCulture)
                + " happiness=" + now.Happiness.ToString("0.##", CultureInfo.InvariantCulture)
                + " energyOff=" + (now.EnergyOff ? "true" : "false")
                + " happinessOff=" + (now.HappinessOff ? "true" : "false");
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            if (File.Exists(path))
            {
                foreach (var existing in LoadLog.ReadAllLines(path))
                {
                    if (existing.StartsWith("needs.read ", StringComparison.Ordinal)
                        && existing.IndexOf(" day=" + day.ToString(CultureInfo.InvariantCulture) + " ", StringComparison.Ordinal) >= 0)
                    {
                        return existing;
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

        public static string Record(string localAppData, SurvivalPick? pick, int day)
        {
            if (pick == null || !pick.Paid)
            {
                return "";
            }

            var line = "survival.paid version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " happiness=" + pick.Happiness.ToString("0.#", CultureInfo.InvariantCulture)
                + " sleep=" + (pick.Slept ? "true" : "false")
                + " food=" + (pick.Ate ? "true" : "false")
                + " foodCall=" + pick.FoodCall
                + " sleepCall=" + pick.SleepCall
                + " happinessCall=" + pick.HappinessCall;
            return AppendOnce(localAppData, line);
        }

        private static SurvivalPick None(float happiness, string reason)
        {
            return new SurvivalPick(false, false, false, false, happiness, "", "", "", reason);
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
