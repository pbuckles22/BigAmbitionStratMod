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
        public const int Block = 8;

        public const string CleanerRole = "Cleaner";

        public const string TrainerSkill = "ba:skill_gymtrainer";

        public const string BoardItem = "ba:itemname_fitnessplanningboard";

        public static IReadOnlyList<GymWindow> Split(int openFrom, int openTo)
        {
            var windows = new List<GymWindow>();
            if (openTo <= openFrom)
            {
                return windows;
            }

            if (openTo - openFrom <= Block)
            {
                windows.Add(new GymWindow(openFrom, openTo));
                return windows;
            }

            var cursor = openFrom;
            while (cursor < openTo)
            {
                var end = cursor + Block;
                if (end > openTo)
                {
                    end = openTo;
                }

                windows.Add(new GymWindow(cursor, end));
                cursor = end;
            }

            return windows;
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
                foreach (var existing in File.ReadAllLines(path))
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

            File.AppendAllText(path, line + System.Environment.NewLine);
            CeoLedger.Ingest(line);
            return line;
        }
    }
}
