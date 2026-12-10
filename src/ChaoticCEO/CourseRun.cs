using System;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class CoursePick
    {
        public CoursePick(
            bool take,
            string course,
            string stillRequired,
            int price,
            string call,
            string reason,
            string line,
            int day,
            int hour,
            string street,
            int number,
            int sessionMinutes = 0)
        {
            Take = take;
            Course = course ?? "";
            StillRequired = stillRequired ?? "";
            Price = price;
            Call = call ?? "";
            Reason = reason ?? "";
            Line = line ?? "";
            Day = day;
            Hour = hour;
            Street = street ?? "";
            Number = number;
            SessionMinutes = sessionMinutes;
        }

        public bool Take { get; }

        public string Course { get; }

        public string StillRequired { get; }

        public int Price { get; }

        public string Call { get; }

        public string Reason { get; }

        public string Line { get; }

        public int Day { get; }

        public int Hour { get; }

        public string Street { get; }

        public int Number { get; }

        public int SessionMinutes { get; }
    }

    public static class CourseRun
    {
        public const int OpenHour = 6;

        public const int CloseHour = 20;

        public static bool IsSchoolOpen(int hour)
        {
            return hour >= OpenHour && hour < CloseHour;
        }

        public static CoursePick Decide(
            bool autopilot,
            string? course,
            decimal cash,
            int hour,
            int pricePerHour,
            int requiredMinutes,
            int day,
            string? street,
            int number,
            int studiedMinutes = 0)
        {
            var slug = course ?? "";
            var where = street ?? "";
            if (CourseTake.Diploma(slug).Length == 0)
            {
                return Blank(day, hour, where, number);
            }

            if (!autopilot)
            {
                return Hold(slug, "attend", day, hour, where, number);
            }

            if (pricePerHour <= 0 || requiredMinutes <= 0)
            {
                return Hold(slug, "price", day, hour, where, number);
            }

            var schoolDayMinutes = (CloseHour - OpenHour) * 60;
            if (requiredMinutes > schoolDayMinutes)
            {
                if (hour < OpenHour || hour >= CloseHour)
                {
                    return Hold(slug, "hours", day, hour, where, number);
                }

                var doneBefore = Math.Max(0, studiedMinutes);
                var remaining = Math.Max(0, requiredMinutes - doneBefore);
                var available = (CloseHour - hour) * 60;
                var session = Math.Min(remaining, available);
                if (session <= 0)
                {
                    return Hold(slug, "hours", day, hour, where, number);
                }

                var sessionTuition = (int)Math.Round(
                    (decimal)pricePerHour * session / 60m,
                    0,
                    MidpointRounding.AwayFromZero);
                if (sessionTuition <= 0)
                {
                    return Hold(slug, "price", day, hour, where, number);
                }

                if (cash < sessionTuition)
                {
                    return Hold(slug, "cash", day, hour, where, number);
                }

                var doneAfter = doneBefore + session;
                if (doneAfter >= requiredMinutes)
                {
                    var completeCall = CourseTake.Call;
                    return new CoursePick(
                        true,
                        slug,
                        "",
                        sessionTuition,
                        completeCall,
                        "taken",
                        Taken(slug, day, where, number, sessionTuition, hour, completeCall),
                        day,
                        hour,
                        where,
                        number,
                        session);
                }

                var studiedLine = "course.studied version=" + LoadLog.Version
                    + " day=" + day.ToString(CultureInfo.InvariantCulture)
                    + " course=" + slug
                    + " minutes=" + session.ToString(CultureInfo.InvariantCulture)
                    + " done=" + doneAfter.ToString(CultureInfo.InvariantCulture)
                    + "/" + requiredMinutes.ToString(CultureInfo.InvariantCulture)
                    + " price=" + sessionTuition.ToString(CultureInfo.InvariantCulture)
                    + " hour=" + hour.ToString(CultureInfo.InvariantCulture);
                return new CoursePick(
                    false,
                    slug,
                    slug,
                    sessionTuition,
                    "",
                    "studied",
                    studiedLine,
                    day,
                    hour,
                    where,
                    number,
                    session);
            }

            var tuition = (int)Math.Round(
                (decimal)pricePerHour * requiredMinutes / 60m,
                0,
                MidpointRounding.AwayFromZero);
            if (tuition <= 0)
            {
                return Hold(slug, "price", day, hour, where, number);
            }

            var ends = (long)hour * 60L + requiredMinutes;
            if (hour < OpenHour || hour >= CloseHour || ends > CloseHour * 60L)
            {
                return Hold(slug, "hours", day, hour, where, number);
            }

            if (cash < tuition)
            {
                return Hold(slug, "cash", day, hour, where, number);
            }

            var call = CourseTake.Call;
            return new CoursePick(
                true,
                slug,
                "",
                tuition,
                call,
                "taken",
                Taken(slug, day, where, number, tuition, hour, call),
                day,
                hour,
                where,
                number,
                requiredMinutes);
        }

        public static CoursePick Fail(CoursePick pick, string reason)
        {
            return Hold(pick.Course, reason, pick.Day, pick.Hour, pick.Street, pick.Number);
        }

        public static string Record(string? localAppData, CoursePick? pick)
        {
            if (pick == null || pick.Line.Length == 0)
            {
                return pick == null ? "" : pick.Line;
            }

            if (string.IsNullOrEmpty(localAppData))
            {
                return pick.Line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                foreach (var existing in File.ReadAllLines(path))
                {
                    if (existing == pick.Line)
                    {
                        return pick.Line;
                    }
                }
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(path, pick.Line + Environment.NewLine);
            CrashTrace.Note(pick.Take ? "course.taken" : "course." + pick.Reason, pick.Course);
            return pick.Line;
        }

        private static CoursePick Blank(int day, int hour, string street, int number)
        {
            return new CoursePick(false, "", "", 0, "", "", "", day, hour, street, number);
        }

        private static CoursePick Hold(string course, string reason, int day, int hour, string street, int number)
        {
            var head = reason == "attend" ? "course.attend" : "course.missed";
            var line = head + " version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " course=" + course
                + " street=" + street
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " hour=" + hour.ToString(CultureInfo.InvariantCulture);
            if (reason != "attend")
            {
                line += " reason=" + reason;
            }

            return new CoursePick(false, course, course, 0, "", reason, line, day, hour, street, number);
        }

        private static string Taken(string course, int day, string street, int number, int price, int hour, string call)
        {
            return "course.taken version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " course=" + course
                + " street=" + street
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " price=" + price.ToString(CultureInfo.InvariantCulture)
                + " hour=" + hour.ToString(CultureInfo.InvariantCulture)
                + " call=" + call;
        }
    }
}
