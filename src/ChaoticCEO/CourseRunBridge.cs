using System.Collections.Generic;
using System.Globalization;

namespace ChaoticCEO
{
    public static class CourseRunBridge
    {
        private static readonly Dictionary<string, int> _studied = new Dictionary<string, int>();
        private static int _lastDay;

        public static string Apply(
            string localAppData,
            string? course,
            int day,
            int hour,
            decimal cash,
            string? street,
            int number,
            bool autopilot)
        {
            if (day < _lastDay)
            {
                _studied.Clear();
            }
            _lastDay = day;

            var key = course ?? "";
            _studied.TryGetValue(key, out var studied);
            Quote(course, out var pricePerHour, out var minutes);
            var pick = CourseRun.Decide(
                autopilot,
                course,
                cash,
                hour,
                pricePerHour,
                minutes,
                day,
                street,
                number,
                studied);
            if (pick.Reason == "studied")
            {
                if (GameApi.Live().Call("course pay").Length == 0 || !Pay(pick, pick.SessionMinutes))
                {
                    return CourseRun.Record(localAppData, CourseRun.Fail(pick, "cash"));
                }

                _studied[key] = studied + pick.SessionMinutes;
                return CourseRun.Record(localAppData, pick);
            }

            if (!pick.Take)
            {
                return CourseRun.Record(localAppData, pick);
            }

            var payMinutes = pick.SessionMinutes > 0 ? pick.SessionMinutes : minutes;
            if (GameApi.Live().Call("course pay").Length == 0 || !Pay(pick, payMinutes))
            {
                return CourseRun.Record(localAppData, CourseRun.Fail(pick, "cash"));
            }

            if (!CourseBridge.Complete(pick.Course))
            {
                Refund(pick, payMinutes);
                return CourseRun.Record(localAppData, CourseRun.Fail(pick, "cash"));
            }

            _studied.Remove(key);
            return CourseRun.Record(localAppData, pick);
        }

        private static void Quote(string? course, out int pricePerHour, out int minutes)
        {
            pricePerHour = 0;
            minutes = 0;
            var name = CourseTake.Diploma(course);
            if (name.Length == 0)
            {
                return;
            }

            try
            {
                var diploma = (DiplomaName)System.Enum.Parse(typeof(DiplomaName), name);
                var data = EducationHelper.GetDiplomaData(diploma);
                if (data == null)
                {
                    return;
                }

                pricePerHour = data.pricePerHour;
                minutes = data.requiredMinutes;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "CourseRunBridge.Quote", course ?? "");
            }
        }

        private static bool Pay(CoursePick pick, int minutes)
        {
            var info = Fee(pick, minutes);
            return GameManager.ChangeMoneySafe(
                -(float)pick.Price,
                info,
                null,
                null,
                force: false,
                showNotification: true);
        }

        private static void Refund(CoursePick pick, int minutes)
        {
            GameManager.ChangeMoneySafe(pick.Price, Fee(pick, minutes));
        }

        private static TransactionInfo Fee(CoursePick pick, int minutes)
        {
            return new TransactionInfo(
                "ba:transaction_tuitionfee",
                new Dictionary<string, string>
                {
                    { "diplomaName", pick.Course },
                    { "hours", (minutes / 60).ToString(CultureInfo.InvariantCulture) },
                    { "minutes", (minutes % 60).ToString(CultureInfo.InvariantCulture) },
                },
                isTaxDeductible: false);
        }

    }
}
