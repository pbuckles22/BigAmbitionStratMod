namespace ChaoticCEO
{
    public static class TickGate
    {
        public static bool RollDue(DayWatch watch, int day)
        {
            return watch != null && watch.Due(day);
        }

        public static bool CoverDue(int day, int coveredDay)
        {
            return Morning.CoverDay(null, autopilotOn: true, day, coveredDay) != 0;
        }
    }
}
