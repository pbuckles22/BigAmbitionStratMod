using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class FacilitySpot
    {
        public FacilitySpot(bool found, float x, float z)
        {
            Found = found;
            X = x;
            Z = z;
        }

        public bool Found { get; }

        public float X { get; }

        public float Z { get; }

        public static FacilitySpot None()
        {
            return new FacilitySpot(false, 0f, 0f);
        }
    }

    public sealed class FacilityPick
    {
        public FacilityPick(
            bool place,
            string demand,
            string employeeId,
            string item,
            string street,
            int number,
            int price,
            string call,
            string reason)
        {
            Place = place;
            Demand = demand ?? "";
            EmployeeId = employeeId ?? "";
            Item = item ?? "";
            Street = street ?? "";
            Number = number;
            Price = price;
            Call = call ?? "";
            Reason = reason ?? "";
        }

        public bool Place { get; }

        public string Demand { get; }

        public string EmployeeId { get; }

        public string Item { get; }

        public string Street { get; }

        public int Number { get; }

        public int Price { get; }

        public string Call { get; }

        public string Reason { get; }

        public static FacilityPick None(string reason)
        {
            return new FacilityPick(false, "", "", "", "", 0, 0, "", reason);
        }
    }

    public static class FacilityDemand
    {
        public const string WaterDemand = "ba:jobdemand_watercooler";

        public const string WaterItem = "ba:itemname_watercooler";

        public static string ItemFor(string? demand)
        {
            return demand == WaterDemand ? WaterItem : "";
        }

        public static bool IsFacility(string? demand)
        {
            return ItemFor(demand).Length > 0;
        }

        /// <summary>
        /// A point is inside the store when it sits in the box of the other furniture.
        /// An offset past that box is outside the walls.
        /// </summary>
        public static bool Within(float x, float z, IReadOnlyList<(float X, float Z)>? points)
        {
            if (!Bounds(points, out var minX, out var maxX, out var minZ, out var maxZ))
            {
                return false;
            }

            const float pad = 0.05f;
            return x >= minX - pad && x <= maxX + pad && z >= minZ - pad && z <= maxZ + pad;
        }

        /// <summary>The open point inside the furniture box. Never a step past the outermost piece.</summary>
        public static FacilitySpot Inside(IReadOnlyList<(float X, float Z)>? points)
        {
            if (!Bounds(points, out var minX, out var maxX, out var minZ, out var maxZ))
            {
                return FacilitySpot.None();
            }

            var bestX = (minX + maxX) * 0.5f;
            var bestZ = (minZ + maxZ) * 0.5f;
            var best = Clearance(bestX, bestZ, points);
            const float step = 0.5f;
            for (var x = minX; x <= maxX + 0.001f; x += step)
            {
                for (var z = minZ; z <= maxZ + 0.001f; z += step)
                {
                    var room = Clearance(x, z, points);
                    if (room > best)
                    {
                        best = room;
                        bestX = x;
                        bestZ = z;
                    }
                }
            }

            return new FacilitySpot(true, bestX, bestZ);
        }

        public static string RecordReseat(
            string localAppData,
            int day,
            string? street,
            int number,
            float fromX,
            float fromZ,
            float toX,
            float toZ)
        {
            var line = "facility.reseat version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " fromX=" + fromX.ToString("0.00", CultureInfo.InvariantCulture)
                + " fromZ=" + fromZ.ToString("0.00", CultureInfo.InvariantCulture)
                + " toX=" + toX.ToString("0.00", CultureInfo.InvariantCulture)
                + " toZ=" + toZ.ToString("0.00", CultureInfo.InvariantCulture);
            return AppendOnce(localAppData, line);
        }

        private static float Clearance(float x, float z, IReadOnlyList<(float X, float Z)>? points)
        {
            var best = float.MaxValue;
            if (points == null)
            {
                return 0f;
            }

            foreach (var point in points)
            {
                var dx = x - point.X;
                var dz = z - point.Z;
                var dist = (float)System.Math.Sqrt((dx * dx) + (dz * dz));
                if (dist < best)
                {
                    best = dist;
                }
            }

            return best == float.MaxValue ? 0f : best;
        }

        private static bool Bounds(
            IReadOnlyList<(float X, float Z)>? points,
            out float minX,
            out float maxX,
            out float minZ,
            out float maxZ)
        {
            minX = 0f;
            maxX = 0f;
            minZ = 0f;
            maxZ = 0f;
            if (points == null || points.Count == 0)
            {
                return false;
            }

            var first = true;
            foreach (var point in points)
            {
                if (first)
                {
                    minX = maxX = point.X;
                    minZ = maxZ = point.Z;
                    first = false;
                    continue;
                }

                if (point.X < minX)
                {
                    minX = point.X;
                }

                if (point.X > maxX)
                {
                    maxX = point.X;
                }

                if (point.Z < minZ)
                {
                    minZ = point.Z;
                }

                if (point.Z > maxZ)
                {
                    maxZ = point.Z;
                }
            }

            return true;
        }

        public static FacilityPick Decide(
            string? demand,
            string? employeeId,
            string? item,
            bool alreadyPlaced,
            decimal cash,
            decimal price,
            string? street,
            int number,
            ApiNote? api)
        {
            var call = api == null ? "" : api.Call("facility place");
            var name = demand ?? "";
            var employee = employeeId ?? "";
            var wanted = item ?? "";
            if (wanted.Length == 0 || name.Length == 0 || employee.Length == 0 || call.Length == 0)
            {
                return FacilityPick.None("blank");
            }

            if (alreadyPlaced)
            {
                return FacilityPick.None("placed");
            }

            if (string.IsNullOrEmpty(street) || number <= 0)
            {
                return FacilityPick.None("address");
            }

            var cost = (int)decimal.Round(price, 0, System.MidpointRounding.AwayFromZero);
            if (cost <= 0)
            {
                return FacilityPick.None("price");
            }

            if (cash < cost)
            {
                return FacilityPick.None("cash");
            }

            return new FacilityPick(true, name, employee, wanted, street, number, cost, call, "place");
        }

        public static string Record(string localAppData, FacilityPick? pick, int day)
        {
            if (pick == null || !pick.Place)
            {
                return "";
            }

            var line = "facility.placed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " employee=" + pick.EmployeeId
                + " demand=" + pick.Demand
                + " item=" + pick.Item
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " price=" + pick.Price.ToString(CultureInfo.InvariantCulture)
                + " call=" + pick.Call;
            return AppendOnce(localAppData, line);
        }

        public static string RecordMiss(string localAppData, int day, string? employeeId, string? demand, string? reason)
        {
            var employee = employeeId ?? "";
            var name = demand ?? "";
            var why = reason ?? "";
            if (employee.Length == 0 || name.Length == 0 || why.Length == 0)
            {
                return "";
            }

            var line = "facility.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " employee=" + employee
                + " demand=" + name
                + " reason=" + why;
            return AppendOnce(localAppData, line);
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

    public sealed class FacilityWatch
    {
        private int _day;

        public bool Due(int day)
        {
            return day > 0 && _day != day;
        }

        public void Mark(int day)
        {
            _day = day;
        }
    }
}
