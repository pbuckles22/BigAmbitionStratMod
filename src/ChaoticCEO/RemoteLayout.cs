namespace ChaoticCEO
{
    public static class RemoteLayout
    {
        public const string InsertCall = "BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet";

        public static string Decide(bool hasItems, bool typed)
        {
            if (hasItems)
            {
                return "done";
            }

            if (!typed)
            {
                return "hold";
            }

            return "insert";
        }
    }

    public static class OutsideSpawn
    {
        public const string ExitCall = "BuildingManager.ExitFromBuilding";

        public static bool ShouldExit(bool inside, bool loadFlag, bool screenUp, bool already)
        {
            return inside && !already && TimeAdvance.CityReady(loadFlag, screenUp);
        }

        public static string Record(string localAppData, int day)
        {
            var line = "player.outside version=" + LoadLog.Version
                + " day=" + day.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + " call=" + ExitCall;
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                System.IO.Directory.CreateDirectory(directory);
            }

            if (System.IO.File.Exists(path))
            {
                foreach (var existing in System.IO.File.ReadAllLines(path))
                {
                    if (existing == line)
                    {
                        CeoLedger.Ingest(line);
                        return line;
                    }
                }
            }

            System.IO.File.AppendAllText(path, line + System.Environment.NewLine);
            CeoLedger.Ingest(line);
            return line;
        }
    }

    public sealed class OutsideWatch
    {
        public bool Requested { get; private set; }

        public void Mark()
        {
            Requested = true;
        }
    }
}
