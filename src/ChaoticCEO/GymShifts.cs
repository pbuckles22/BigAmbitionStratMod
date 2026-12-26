using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class GymWindow
    {
        public GymWindow(int from, int to)
        {
            From = from;
            To = to;
        }

        public int From { get; }

        public int To { get; }
    }

    public sealed class GymSeat
    {
        public GymSeat(int from, int to, string role)
        {
            From = from;
            To = to;
            Role = role ?? "";
        }

        public int From { get; }

        public int To { get; }

        public string Role { get; }
    }

    public static class GymShifts
    {
        public const int Block = 7;

        public const string CleanerRole = "Cleaner";

        public const string TrainerSkill = "ba:skill_gymtrainer";

        public const string BoardItem = "ba:itemname_fitnessplanningboard";

        public static IReadOnlyList<GymWindow> From(IReadOnlyList<ShiftWindow>? shifts)
        {
            var windows = new List<GymWindow>();
            if (shifts == null)
            {
                return windows;
            }

            foreach (var shift in shifts)
            {
                if (shift != null && shift.DailyHours > 0)
                {
                    windows.Add(new GymWindow(shift.StartHour, shift.EndHour));
                }
            }

            return windows;
        }

        public static IReadOnlyList<GymWindow> Split(int openFrom, int openTo)
        {
            var daily = openTo - openFrom;
            var mask = daily == SchedulePolicy.GoldenDailyHours
                ? SchedulePolicy.AllDaysMask
                : SchedulePolicy.MonToSatMask;
            return From(SchedulePolicy.Partition(openFrom, openTo, mask));
        }

        public static IReadOnlyList<GymWindow> CleanerWindows(ScheduleTemplate? template)
        {
            if (template?.CleanerShift == null || template.CleanerShift.DailyHours <= 0)
            {
                return Array.Empty<GymWindow>();
            }

            return new[]
            {
                new GymWindow(template.CleanerShift.StartHour, template.CleanerShift.EndHour),
            };
        }

        public static IReadOnlyList<GymSeat> Staff(ScheduleTemplate? template)
        {
            var seats = new List<GymSeat>();
            if (template == null)
            {
                return seats;
            }

            foreach (var window in From(template.StationShifts))
            {
                seats.Add(new GymSeat(window.From, window.To, TrainerSkill));
            }

            foreach (var window in CleanerWindows(template))
            {
                seats.Add(new GymSeat(window.From, window.To, CleanerRole));
            }

            return seats;
        }

        public static IReadOnlyList<GymSeat> Pair(IReadOnlyList<GymWindow>? windows)
        {
            var seats = new List<GymSeat>();
            if (windows == null || windows.Count < 2)
            {
                if (windows != null)
                {
                    foreach (var window in windows)
                    {
                        if (window != null)
                        {
                            seats.Add(new GymSeat(window.From, window.To, CleanerRole));
                        }
                    }
                }

                return seats;
            }

            foreach (var window in windows)
            {
                if (window == null)
                {
                    continue;
                }

                seats.Add(new GymSeat(window.From, window.To, CleanerRole));
                seats.Add(new GymSeat(window.From, window.To, TrainerSkill));
            }

            return seats;
        }

        public static int People(IReadOnlyList<GymSeat>? seats)
        {
            if (seats == null)
            {
                return 0;
            }

            var count = 0;
            foreach (var seat in seats)
            {
                if (seat != null && seat.Role.Length > 0)
                {
                    count++;
                }
            }

            return count;
        }

        public static int Hours(GymSeat? seat, int openDays)
        {
            if (seat == null || openDays <= 0 || seat.To <= seat.From)
            {
                return 0;
            }

            return (seat.To - seat.From) * openDays;
        }

        public static string Label(GymWindow? window)
        {
            if (window == null)
            {
                return "";
            }

            return window.From.ToString(CultureInfo.InvariantCulture)
                + "-"
                + window.To.ToString(CultureInfo.InvariantCulture);
        }

        public static IReadOnlyList<GymWindow> Assign(IReadOnlyList<GymWindow>? windows, GymWindow? only)
        {
            var chosen = new List<GymWindow>();
            if (only != null)
            {
                chosen.Add(only);
                return chosen;
            }

            if (windows != null && windows.Count > 0 && windows[0] != null)
            {
                chosen.Add(windows[0]);
            }

            return chosen;
        }

        public static string Record(string localAppData, BuildingRent? rent, int day, IReadOnlyList<GymSeat>? seats)
        {
            if (rent == null || !rent.Rented || seats == null || !HasTrainer(seats))
            {
                return "";
            }

            var written = new List<string>();
            foreach (var seat in seats)
            {
                if (seat == null || seat.Role.Length == 0)
                {
                    continue;
                }

                written.Add(AppendOnce(localAppData, Line(rent, day, seat)));
            }

            return string.Join(System.Environment.NewLine, written);
        }

        private static bool HasTrainer(IReadOnlyList<GymSeat> seats)
        {
            foreach (var seat in seats)
            {
                if (seat != null && seat.Role == TrainerSkill)
                {
                    return true;
                }
            }

            return false;
        }

        private static string Line(BuildingRent rent, int day, GymSeat seat)
        {
            return "shift.planned version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + rent.Street
                + " number=" + rent.Number.ToString(CultureInfo.InvariantCulture)
                + " from=" + seat.From.ToString(CultureInfo.InvariantCulture)
                + " to=" + seat.To.ToString(CultureInfo.InvariantCulture)
                + " role=" + seat.Role;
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
                        CeoLedger.Ingest(line);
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
            CeoLedger.Ingest(line);
            return line;
        }
    }
}
