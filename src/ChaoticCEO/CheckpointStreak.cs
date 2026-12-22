using System;

namespace ChaoticCEO
{
    public static class CheckpointStreak
    {
        private static string _key = "";

        private static int _day = int.MinValue;

        private static int _days;

        public static void Reset()
        {
            _key = "";
            _day = int.MinValue;
            _days = 0;
        }

        public static int Note(string? key, int day, bool ready)
        {
            var id = key ?? "";
            if (day <= 0)
            {
                return _days;
            }

            if (!string.Equals(_key, id, StringComparison.Ordinal))
            {
                _key = id;
                _day = int.MinValue;
                _days = 0;
            }

            if (day == _day)
            {
                return _days;
            }

            if (!ready)
            {
                _days = 0;
            }
            else if (_day == int.MinValue || day == _day + 1)
            {
                _days++;
            }
            else
            {
                _days = 1;
            }

            _day = day;
            return _days;
        }
    }
}
