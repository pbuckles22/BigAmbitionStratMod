using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    // 10.5-cash.3. Static type+stage hours. Doctrine: strategy/02_hours_shifts_and_hr.md.
    public enum ScheduleArchetype
    {
        WeekdayOffice = 0,
        OneShiftRetail = 1,
        TwoShiftExtended = 2,
        EveningSpecialist = 3,
        UnstaffedAlwaysOpen = 4,
    }

    public sealed class ShiftWindow
    {
        public ShiftWindow(int startHour, int endHour, int openDayMask)
        {
            StartHour = startHour;
            EndHour = endHour;
            OpenDayMask = openDayMask;
        }

        public int StartHour { get; }

        public int EndHour { get; }

        public int OpenDayMask { get; }

        public int DailyHours => EndHour > StartHour ? EndHour - StartHour : 0;

        public int OpenDaysCount
        {
            get
            {
                var count = 0;
                for (var d = 0; d < 7; d++)
                {
                    if ((OpenDayMask & (1 << d)) != 0)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public int WeeklyHours => DailyHours * OpenDaysCount;
    }

    public sealed class ScheduleTemplate
    {
        public ScheduleTemplate(
            string businessType,
            ScheduleArchetype archetype,
            int openHour,
            int closeHour,
            int openDayMask,
            IReadOnlyList<ShiftWindow> stationShifts,
            ShiftWindow? cleanerShift)
        {
            BusinessType = businessType ?? "";
            Archetype = archetype;
            OpenHour = openHour;
            CloseHour = closeHour;
            OpenDayMask = openDayMask;
            StationShifts = stationShifts ?? Array.Empty<ShiftWindow>();
            CleanerShift = cleanerShift;
        }

        public string BusinessType { get; }

        public ScheduleArchetype Archetype { get; }

        public int OpenHour { get; }

        public int CloseHour { get; }

        public int OpenDayMask { get; }

        public IReadOnlyList<ShiftWindow> StationShifts { get; }

        public ShiftWindow? CleanerShift { get; }

        public bool IsDayOpen(int dayOfWeekZeroMon)
        {
            return dayOfWeekZeroMon >= 0
                && dayOfWeekZeroMon < 7
                && (OpenDayMask & (1 << dayOfWeekZeroMon)) != 0;
        }
    }

    public static class SchedulePolicy
    {
        public const int MonToFriMask = 0b0011111;

        public const int MonToSatMask = 0b0111111;

        public const int AllDaysMask = 0b1111111;

        public const int ThuToSunMask = 0b1111000;

        public const int FtMinHours = 30;

        public const int FtNoOvertimeMax = 40;

        public const int FtUnrestrictedMax = 50;

        public const int FtHireMax = 49;

        public const int PtMinHours = 15;

        public const int PtSafeMaxHours = 25;

        public const int GoldenDailyHours = 14;

        public const int SupportDailyHours = 6;

        public static ScheduleTemplate ForBusiness(
            string? businessType,
            int stage,
            bool gymStaffed = false,
            bool forceNoOvertimeOffice = false)
        {
            var type = businessType ?? "";
            if (IsOffice(type))
            {
                var close = forceNoOvertimeOffice ? 16 : 17;
                var shift = new ShiftWindow(8, close, MonToFriMask);
                var cleaner = new ShiftWindow(10, 16, MonToFriMask);
                return new ScheduleTemplate(
                    type,
                    ScheduleArchetype.WeekdayOffice,
                    8,
                    close,
                    MonToFriMask,
                    new[] { shift },
                    cleaner);
            }

            if (type == BusinessTypes.Gym)
            {
                if (!gymStaffed)
                {
                    var cleaner = new ShiftWindow(10, 16, MonToSatMask);
                    return new ScheduleTemplate(
                        type,
                        ScheduleArchetype.UnstaffedAlwaysOpen,
                        0,
                        24,
                        AllDaysMask,
                        Array.Empty<ShiftWindow>(),
                        cleaner);
                }

                return TwoShift(type, 6, 20);
            }

            if (type == "ba:businesstype_cinema")
            {
                var shift = new ShiftWindow(14, 21, AllDaysMask);
                var cleaner = new ShiftWindow(15, 21, MonToSatMask);
                return new ScheduleTemplate(
                    type,
                    ScheduleArchetype.EveningSpecialist,
                    14,
                    21,
                    AllDaysMask,
                    new[] { shift },
                    cleaner);
            }

            if (type == BusinessTypes.Nightclub)
            {
                var shift = new ShiftWindow(17, 24, ThuToSunMask);
                var cleaner = new ShiftWindow(18, 24, ThuToSunMask);
                return new ScheduleTemplate(
                    type,
                    ScheduleArchetype.EveningSpecialist,
                    17,
                    24,
                    ThuToSunMask,
                    new[] { shift },
                    cleaner);
            }

            if (stage <= 1)
            {
                return StageOneRetail(type);
            }

            if (type == BusinessTypes.CoffeeShop || type == "ba:businesstype_supermarket")
            {
                return TwoShift(type, 6, 20);
            }

            if (type == BusinessTypes.FastFoodRestaurant)
            {
                return TwoShift(type, 7, 21);
            }

            if (type == BusinessTypes.LiquorStore)
            {
                return TwoShift(type, 9, 23);
            }

            if (type == BusinessTypes.GiftShop
                || type == BusinessTypes.Florist
                || type == BusinessTypes.Hairdresser
                || type == BusinessTypes.ClothingStore
                || type == BusinessTypes.ElectronicsStore
                || type == "ba:businesstype_jewelrystore"
                || type == "ba:businesstype_bookstore")
            {
                return TwoShift(type, 8, 22);
            }

            return StageOneRetail(type);
        }

        public static bool CanMutateSchedule(bool isInitialFitOut, int staffedCount, int dayOfWeekZeroMon)
        {
            if (isInitialFitOut || staffedCount <= 0)
            {
                return true;
            }

            return dayOfWeekZeroMon == 0;
        }

        public static bool IsOffice(string? businessType)
        {
            return businessType == BusinessTypes.LawFirm
                || businessType == BusinessTypes.WebDevelopmentAgency
                || businessType == BusinessTypes.GraphicsDesignAgency
                || businessType == BusinessTypes.TravelAgency;
        }

        /// <summary>
        /// Unstaffed gym hours stay 00:00–24:00 (strategy/02). The doors stay shut until the
        /// 6h cleaner is on the shift, so a weekend rent does not sell before that hire.
        /// </summary>
        public static bool AcceptsCustomers(ScheduleTemplate? template, bool cleanerOnShift)
        {
            if (template == null)
            {
                return false;
            }

            if (template.Archetype == ScheduleArchetype.UnstaffedAlwaysOpen)
            {
                return cleanerOnShift;
            }

            return true;
        }

        public static bool LegalShift(int startHour, int endHour)
        {
            return startHour >= 0 && startHour < endHour && endHour <= 24;
        }

        // 10.5-cash.4. 14h golden = two 7h blocks (49h × 7d). Never an 8h cutter on 19h/24h.
        public static IReadOnlyList<ShiftWindow> Partition(int openHour, int closeHour, int openDayMask)
        {
            if (!LegalShift(openHour, closeHour))
            {
                return Array.Empty<ShiftWindow>();
            }

            var daily = closeHour - openHour;
            if (daily > GoldenDailyHours)
            {
                return Array.Empty<ShiftWindow>();
            }

            if (daily == GoldenDailyHours)
            {
                var mid = openHour + 7;
                return new[]
                {
                    new ShiftWindow(openHour, mid, openDayMask),
                    new ShiftWindow(mid, closeHour, openDayMask),
                };
            }

            return new[] { new ShiftWindow(openHour, closeHour, openDayMask) };
        }

        public static string Record(
            string localAppData,
            StarterPick? pick,
            BuildingRent? rent,
            int day,
            ScheduleTemplate? template)
        {
            if (pick == null
                || !pick.Loaded
                || rent == null
                || !rent.Rented
                || template == null
                || template.BusinessType != pick.BusinessType)
            {
                return "";
            }

            var line = "schedule.applied version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + rent.Street
                + " number=" + rent.Number.ToString(CultureInfo.InvariantCulture)
                + " type=" + template.BusinessType
                + " archetype=" + template.Archetype.ToString()
                + " hours=" + template.OpenHour.ToString(CultureInfo.InvariantCulture)
                + "-" + template.CloseHour.ToString(CultureInfo.InvariantCulture)
                + " days=" + template.OpenDayMask.ToString(CultureInfo.InvariantCulture)
                + " shifts=" + template.StationShifts.Count.ToString(CultureInfo.InvariantCulture);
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

        private static ScheduleTemplate StageOneRetail(string type)
        {
            var start = 8;
            if (type == BusinessTypes.CoffeeShop)
            {
                start = 6;
            }
            else if (type == BusinessTypes.LiquorStore)
            {
                start = 14;
            }

            var end = start + 8;
            var shift = new ShiftWindow(start, end, MonToSatMask);
            var cleaner = new ShiftWindow(start, end, MonToSatMask);
            return new ScheduleTemplate(
                type,
                ScheduleArchetype.OneShiftRetail,
                start,
                end,
                MonToSatMask,
                new[] { shift },
                cleaner);
        }

        private static ScheduleTemplate TwoShift(string type, int openHour, int closeHour)
        {
            var shifts = Partition(openHour, closeHour, AllDaysMask);
            var cleanStart = openHour + 4;
            var cleanEnd = cleanStart + SupportDailyHours;
            var cleaner = new ShiftWindow(cleanStart, cleanEnd, MonToSatMask);
            return new ScheduleTemplate(
                type,
                ScheduleArchetype.TwoShiftExtended,
                openHour,
                closeHour,
                AllDaysMask,
                shifts,
                cleaner);
        }
    }
}
