using System.Collections.Generic;
using BigAmbitions.Items;

namespace ChaoticCEO
{
    /// <summary>
    /// One open address. Moves nested product onto an empty selling fixture when that
    /// fixture's display cap is still zero. Does not hire and does not stamp a job board.
    /// </summary>
    public static class RemoteShelfBridge
    {
        internal static readonly Dictionary<string, int> Unmet = new Dictionary<string, int>();

        internal static readonly HashSet<string> Finished = new HashSet<string>();

        public static void Reset()
        {
            Unmet.Clear();
            Finished.Clear();
        }

        public static void Live(string? localAppData, BuildingRegistration? building, int day, bool cashierOn)
        {
            if (!cashierOn || building?.itemInstances == null || day <= 0)
            {
                return;
            }

            var street = building.StreetName ?? "";
            var number = building.StreetNumber;
            if (street.Length == 0 || number <= 0)
            {
                return;
            }

            foreach (var pair in Group(building))
            {
                Attend(localAppData, building, day, street, number, pair.Key, pair.Value);
            }
        }

        private static void Attend(
            string? localAppData,
            BuildingRegistration building,
            int day,
            string street,
            int number,
            string item,
            List<NestedCargo> nested)
        {
            var entity = Key(street, number, item);
            if (Finished.Contains(entity))
            {
                return;
            }

            var prior = 0;
            Unmet.TryGetValue(entity, out prior);
            for (var attempt = 0; attempt < RemoteShelf.HealStrikeMax; attempt++)
            {
                var cap = StorageShelfBridge.DisplayCapacity(building, item);
                var plan = RemoteShelf.Decide(true, day, street, number, item, cap, nested, prior);
                if (plan.Tripped)
                {
                    RemoteShelfNote(localAppData, plan.Line);
                    Finished.Add(entity);
                    return;
                }

                if (!plan.Stock)
                {
                    if (plan.Reason == "shown" && plan.Boxes > 0)
                    {
                        RemoteShelfNote(localAppData, RemoteShelf.StockLine(day, street, number, item, cap, plan.Boxes));
                        Finished.Add(entity);
                    }

                    return;
                }

                var moved = MoveOne(building, item);
                var after = StorageShelfBridge.DisplayCapacity(building, item);
                var met = moved && after > 0;
                prior = RemoteShelf.Record(prior, met);
                Unmet[entity] = prior;
                if (met)
                {
                    RemoteShelfNote(localAppData, RemoteShelf.StockLine(day, street, number, item, after, plan.Boxes));
                    Finished.Add(entity);
                    SaveGameManager.MarkChange();
                    return;
                }

                if (RemoteShelf.Paused(prior))
                {
                    var tripped = RemoteShelf.Decide(true, day, street, number, item, after, nested, prior);
                    RemoteShelfNote(localAppData, tripped.Line);
                    Finished.Add(entity);
                    return;
                }
            }
        }

        private static bool MoveOne(BuildingRegistration building, string item)
        {
            var display = EmptySelling(building);
            if (display == null || !Promote(building, item, out var holder, out var box) || box == null || holder == null)
            {
                return false;
            }

            var room = StorageShelfBridge.BoxSize(item);
            if (room <= 0)
            {
                room = 1;
            }

            var take = box.amount < room ? box.amount : room;
            if (take <= 0)
            {
                return false;
            }

            try
            {
                var copy = box.Copy();
                copy.amount = take;
                if (!display.TryToAddToCargo(copy))
                {
                    return false;
                }

                holder.ReduceFromCargo(box, take);
                GameEvent.Invoke(GameIds.EventItemCargoChanged);
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "RemoteShelfBridge.MoveOne.1", "");
                return false;
            }
        }

        private static ItemInstance? EmptySelling(BuildingRegistration building)
        {
            foreach (var placed in building.itemInstances.Values)
            {
                if (placed == null || !string.IsNullOrEmpty(placed.parentId))
                {
                    continue;
                }

                if (!ItemTypeBridge.IsSelling(placed))
                {
                    continue;
                }

                var sold = placed.playerItemPurchaserSettings == null
                    ? ""
                    : placed.playerItemPurchaserSettings.itemName;
                if (!string.IsNullOrEmpty(sold))
                {
                    continue;
                }

                if (placed.cargoInstances != null && placed.cargoInstances.Count > 0)
                {
                    continue;
                }

                return placed;
            }

            return null;
        }

        private static bool Promote(
            BuildingRegistration building,
            string item,
            out ItemInstance? holder,
            out CargoInstance? box)
        {
            holder = null;
            box = null;
            foreach (var placed in building.itemInstances.Values)
            {
                if (placed?.cargoInstances == null)
                {
                    continue;
                }

                foreach (var cargo in placed.cargoInstances)
                {
                    if (cargo?.nestedCargoInstances == null)
                    {
                        continue;
                    }

                    for (var i = 0; i < cargo.nestedCargoInstances.Count; i++)
                    {
                        var nested = cargo.nestedCargoInstances[i];
                        if (nested == null || nested.itemName != item || nested.amount <= 0)
                        {
                            continue;
                        }

                        var promoted = nested.ConvertToCargoInstance();
                        cargo.nestedCargoInstances.RemoveAt(i);
                        placed.AddToCargo(promoted, 0);
                        holder = placed;
                        box = promoted;
                        return true;
                    }
                }
            }

            return false;
        }

        private static Dictionary<string, List<NestedCargo>> Group(BuildingRegistration building)
        {
            var grouped = new Dictionary<string, List<NestedCargo>>();
            foreach (var placed in building.itemInstances.Values)
            {
                if (placed?.cargoInstances == null)
                {
                    continue;
                }

                foreach (var cargo in placed.cargoInstances)
                {
                    if (cargo?.nestedCargoInstances == null)
                    {
                        continue;
                    }

                    foreach (var nested in cargo.nestedCargoInstances)
                    {
                        if (nested == null || nested.amount <= 0 || string.IsNullOrEmpty(nested.itemName))
                        {
                            continue;
                        }

                        if (nested.itemName == StorageShelf.Item)
                        {
                            continue;
                        }

                        if (!grouped.TryGetValue(nested.itemName, out var rows))
                        {
                            rows = new List<NestedCargo>();
                            grouped[nested.itemName] = rows;
                        }

                        rows.Add(new NestedCargo(nested.itemName, nested.amount));
                    }
                }
            }

            return grouped;
        }

        private static string Key(string street, int number, string item)
        {
            return street + "\n" + number.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" + item;
        }

        private static void RemoteShelfNote(string? localAppData, string line)
        {
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            var directory = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                System.IO.Directory.CreateDirectory(directory);
            }

            System.IO.File.AppendAllText(path, line + System.Environment.NewLine);
            CeoLedger.Ingest(line);
            StoreWalkBridge.NoteShelf(line);
        }
    }
}
