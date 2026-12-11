using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public static class DeliveryPad
    {
        public const string Spot = "ba:itemname_deliveryspot";

        public const string Truck = "ba:itemname_handtruckspawner";

        public static bool Copies(string? businessType)
        {
            return !string.IsNullOrEmpty(businessType);
        }

        public static bool ReadyForPad(string? businessType, string? layout)
        {
            return Copies(businessType)
                && !BareLease.IsEmptyType(businessType)
                && !string.IsNullOrEmpty(layout);
        }

        public static bool ReadyForPad(string? businessType, string? layout, bool hasNonPadItems)
        {
            return ReadyForPad(businessType, layout) && hasNonPadItems;
        }

        /// <summary>
        /// Floor pose from the blueprint. A missing layout pad is not installed.
        /// The building prefab default is not a pose.
        /// </summary>
        public static bool Install(
            bool hasLayoutPad,
            float layoutX,
            float layoutZ,
            float anchorLayoutX,
            float anchorLayoutZ,
            float anchorX,
            float anchorZ,
            float buildingYaw,
            out float x,
            out float z)
        {
            x = 0f;
            z = 0f;
            if (!hasLayoutPad)
            {
                return false;
            }

            At(
                layoutX,
                layoutZ,
                anchorLayoutX,
                anchorLayoutZ,
                anchorX,
                anchorZ,
                buildingYaw,
                out x,
                out z);
            return true;
        }

        /// <summary>
        /// True only after the blueprint pose is on the lot. A prefab pad pair does not count.
        /// </summary>
        public static bool Accept(bool fromBlueprint, int spots, int trucks)
        {
            return fromBlueprint && spots == 1 && trucks == 1;
        }

        /// <summary>
        /// Indexes to remove. The first delivery spot stays and the first hand-truck station stays.
        /// A later copy of either pad goes.
        /// </summary>
        public static int[] Drop(IReadOnlyList<string?>? names)
        {
            if (names == null || names.Count == 0)
            {
                return System.Array.Empty<int>();
            }

            var spots = new List<int>();
            var trucks = new List<int>();
            for (var i = 0; i < names.Count; i++)
            {
                if (names[i] == Spot)
                {
                    spots.Add(i);
                }
                else if (names[i] == Truck)
                {
                    trucks.Add(i);
                }
            }

            var drop = new List<int>();
            for (var i = 1; i < spots.Count; i++)
            {
                drop.Add(spots[i]);
            }

            for (var i = 1; i < trucks.Count; i++)
            {
                drop.Add(trucks[i]);
            }

            return drop.ToArray();
        }

        /// <summary>The pad that is missing. Empty when both are present.</summary>
        public static string Missing(int spots, int trucks)
        {
            if (spots <= 0)
            {
                return Spot;
            }

            if (trucks <= 0)
            {
                return Truck;
            }

            return "";
        }

        /// <summary>
        /// Blueprint floor position, shifted by the same offset that put the anchor item on this lot.
        /// </summary>
        public static void At(
            float layoutX,
            float layoutZ,
            float anchorLayoutX,
            float anchorLayoutZ,
            float anchorX,
            float anchorZ,
            float buildingYaw,
            out float x,
            out float z)
        {
            var (dx, dz) = StorageShelf.ToWorld(layoutX - anchorLayoutX, layoutZ - anchorLayoutZ, buildingYaw);
            x = anchorX + dx;
            z = anchorZ + dz;
        }

        public static float Yaw(float w, float x, float y, float z)
        {
            var siny = 2f * ((w * y) + (z * x));
            var cosy = 1f - (2f * ((y * y) + (z * z)));
            return (float)(System.Math.Atan2(siny, cosy) * (180.0 / System.Math.PI));
        }

        public static float BuildingYaw(
            float anchorLayoutX,
            float anchorLayoutZ,
            float otherLayoutX,
            float otherLayoutZ,
            float anchorX,
            float anchorZ,
            float otherX,
            float otherZ)
        {
            var ldx = otherLayoutX - anchorLayoutX;
            var ldz = otherLayoutZ - anchorLayoutZ;
            var wdx = otherX - anchorX;
            var wdz = otherZ - anchorZ;
            if ((ldx * ldx) + (ldz * ldz) < 0.04f || (wdx * wdx) + (wdz * wdz) < 0.04f)
            {
                return 0f;
            }

            var layout = System.Math.Atan2(ldx, ldz);
            var live = System.Math.Atan2(wdx, wdz);
            return (float)((live - layout) * (180.0 / System.Math.PI));
        }

        public static bool Near(float x, float z, float otherX, float otherZ)
        {
            var dx = x - otherX;
            var dz = z - otherZ;
            return (dx * dx) + (dz * dz) < 0.05f * 0.05f;
        }

        public static string Line(int day, string? street, int number, int spots, int trucks, int dropped, int placed)
        {
            return "delivery.kept version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " spots=" + spots.ToString(CultureInfo.InvariantCulture)
                + " trucks=" + trucks.ToString(CultureInfo.InvariantCulture)
                + " dropped=" + dropped.ToString(CultureInfo.InvariantCulture)
                + " placed=" + placed.ToString(CultureInfo.InvariantCulture);
        }

        public static bool Kept(string? localAppData, string? street, int number)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return false;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (!File.Exists(path))
            {
                return false;
            }

            var mark = " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " ";
            foreach (var existing in File.ReadAllLines(path))
            {
                if (existing.StartsWith("delivery.kept ")
                    && existing.Contains(" version=" + LoadLog.Version + " ")
                    && existing.Contains(mark)
                    && existing.Contains(" spots=1 trucks=1 "))
                {
                    return true;
                }
            }

            return false;
        }

        public static string Record(string? localAppData, string line)
        {
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                foreach (var existing in File.ReadAllLines(path))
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

            File.AppendAllText(path, line + System.Environment.NewLine);
            return line;
        }
    }
}
