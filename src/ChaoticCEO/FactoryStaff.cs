using System;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.6a.4. After the Jewelry stamp and Pier 7 bind, open the factory
    // 00:00–24:00, cover the jewelry station with 4 FT × 6h = 42h/wk, bind
    // those Factory Workers to HQ HR training toward 100%, and record units
    // produced. Factory→hub stays 10.6a.5.
    public static class FactoryStaff
    {
        public const string Skill = "ba:skill_factoryworker";

        public const string JewelryItem = "ba:itemname_expensivejewelry";

        public const int OpenHour = 0;

        public const int CloseHour = 24;

        public const int OpenDays = 7;

        public const int ShiftHours = 6;

        public const int WorkersPerStation = 4;

        public const int WeeklyHours = 42;

        public const int TrainingTarget = 100;

        public const int JewelryRecipeOutput = 30;

        public const string HireCall = "Helpers.EmployeeHelper.HireCandidate";

        public const string ShiftCall = "ScheduleDay.AddWorkShift";

        public const string TrainCall = "Buildings.Office.Headquarters.HrManagerPlan.TrainEmployees";

        public const string BindCall = "HrManagerPlan.assignedEmployees";

        public const string HoursCall = "BuildingRegistration.scheduleDays";

        public const string ProduceCall = "Helpers.BuildingHelper.CountResourcesInPallets";

        public static ShiftWindow[] StationWindows()
        {
            return new[]
            {
                new ShiftWindow(0, 6, 127),
                new ShiftWindow(6, 12, 127),
                new ShiftWindow(12, 18, 127),
                new ShiftWindow(18, 24, 127),
            };
        }

        public static bool LegalShift(int startHour, int endHour)
        {
            return startHour >= OpenHour
                && endHour <= CloseHour
                && endHour - startHour == ShiftHours;
        }

        public static bool ShouldStaff(bool factoryFitted, bool rawBound)
        {
            return factoryFitted && rawBound;
        }

        public static bool NeedsHours(bool factoryFitted, bool hoursOpen)
        {
            return factoryFitted && !hoursOpen;
        }

        public static bool HoursOpen(int openDays, int openHour, int closeHour, bool temporarilyClosed)
        {
            return !temporarilyClosed
                && openDays >= OpenDays
                && openHour == OpenHour
                && closeHour == CloseHour;
        }

        public static bool Covered(int workers, int shiftHours, int weeklyHours, int openHour, int closeHour)
        {
            return workers >= WorkersPerStation
                && shiftHours == ShiftHours
                && weeklyHours == WeeklyHours
                && openHour == OpenHour
                && closeHour == CloseHour;
        }

        public static bool ShouldHire(bool factoryFitted, bool rawBound, int seated)
        {
            return ShouldStaff(factoryFitted, rawBound) && seated < WorkersPerStation;
        }

        public static bool HrBound(int bound, int trainingTarget)
        {
            return bound >= WorkersPerStation && trainingTarget >= TrainingTarget;
        }

        public static bool Staffed(
            bool hoursOpen,
            int workers,
            int shiftHours,
            int weeklyHours,
            int bound,
            int trainingTarget)
        {
            return hoursOpen
                && Covered(workers, shiftHours, weeklyHours, OpenHour, CloseHour)
                && HrBound(bound, trainingTarget);
        }

        public static int ScaledOutput(float skill, int recipeAmount = JewelryRecipeOutput)
        {
            if (recipeAmount <= 0)
            {
                return 0;
            }

            // Recipe.GetScaledOutputAmount: (int)Math.Round(output.amount * ((skill / 2 + 50) / 100))
            var scaled = recipeAmount * ((skill / 2f + 50f) / 100f);
            return (int)Math.Round(scaled);
        }

        public static bool CanProduce(bool staffed, bool hoursOpen, int rawsOnHand)
        {
            return staffed && hoursOpen && rawsOnHand > 0;
        }

        public static bool Produced(int units)
        {
            return units > 0;
        }

        public static string Line(
            int day,
            string street,
            int number,
            int workers,
            int shifts,
            string hours,
            int weekly,
            int bound,
            int target)
        {
            return "factory.staffed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " workers=" + workers.ToString(CultureInfo.InvariantCulture)
                + " shifts=" + shifts.ToString(CultureInfo.InvariantCulture)
                + " hours=" + (hours ?? "")
                + " weekly=" + weekly.ToString(CultureInfo.InvariantCulture)
                + " bound=" + bound.ToString(CultureInfo.InvariantCulture)
                + " target=" + target.ToString(CultureInfo.InvariantCulture)
                + " skill=" + Skill
                + " call=" + ShiftCall;
        }

        public static string ProducedLine(
            int day,
            string street,
            int number,
            int units,
            int skill)
        {
            return "factory.produced version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " units=" + units.ToString(CultureInfo.InvariantCulture)
                + " skill=" + skill.ToString(CultureInfo.InvariantCulture)
                + " item=" + JewelryItem
                + " call=" + ProduceCall;
        }

        public static string MissLine(int day, string reason)
        {
            return "factory.staff.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " reason=" + (reason ?? "");
        }

        public static string Record(
            string? localAppData,
            int day,
            string street,
            int number,
            int workers,
            int shifts,
            string hours,
            int weekly,
            int bound,
            int target)
        {
            return Append(localAppData, Line(day, street, number, workers, shifts, hours, weekly, bound, target));
        }

        public static string RecordProduced(
            string? localAppData,
            int day,
            string street,
            int number,
            int units,
            int skill)
        {
            return Append(localAppData, ProducedLine(day, street, number, units, skill));
        }

        public static string Miss(string? localAppData, int day, string reason)
        {
            return Append(localAppData, MissLine(day, reason));
        }

        private static string Append(string? localAppData, string line)
        {
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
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

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? localAppData);
            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }
    }
}
