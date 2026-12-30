using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BigAmbitions.Items;
using Buildings;
using Entities;
using Helpers;
using Streets;

namespace ChaoticCEO
{
    public static class StockTraceBridge
    {
        private static readonly Dictionary<string, int> LastImportSku =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly HashSet<string> DeliveredOnce = new HashSet<string>();

        public static void Live(string localAppData, GameInstance current, string when)
        {
            Live(localAppData, current, when, current == null ? -1 : current.Hour);
        }

        public static void Live(string localAppData, GameInstance current, string when, int hour)
        {
            if (current == null || string.IsNullOrEmpty(localAppData) || current.Day <= 0)
            {
                return;
            }

            if (!StockTrace.NeedScan(current.Day, when ?? ""))
            {
                return;
            }

            try
            {
                var holds = LiveDump.Holds(current);
                var stores = new List<StockRow>();
                var registers = new List<RegisterRow>();
                var factories = new List<StockRow>();
                var sold = new List<StockRow>();
                var rentals = IndexRentals(current);
                ReadBuildings(current, stores, registers, factories, sold);
                StockTrace.Write(
                    localAppData,
                    current.Day,
                    when ?? "",
                    holds,
                    stores,
                    registers,
                    ReadRoutes(current, rentals),
                    ReadImports(current, rentals),
                    factories,
                    ReadTrucks(current),
                    sold,
                    hour,
                    ReadMap(current));
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "StockTraceBridge.Live.1", "");
            }
        }

        public static void LivePending(
            string localAppData,
            GameInstance current,
            IReadOnlyList<string> whens,
            IReadOnlyList<int> hours)
        {
            if (current == null
                || string.IsNullOrEmpty(localAppData)
                || current.Day <= 0
                || whens == null
                || hours == null
                || whens.Count == 0
                || whens.Count != hours.Count)
            {
                return;
            }

            var pendingWhen = new List<string>();
            var pendingHour = new List<int>();
            for (var i = 0; i < whens.Count; i++)
            {
                var when = whens[i] ?? "";
                if (!StockTrace.NeedScan(current.Day, when))
                {
                    continue;
                }

                pendingWhen.Add(when);
                pendingHour.Add(hours[i]);
            }

            if (pendingWhen.Count == 0)
            {
                return;
            }

            try
            {
                var holds = LiveDump.Holds(current);
                var stores = new List<StockRow>();
                var registers = new List<RegisterRow>();
                var factories = new List<StockRow>();
                var sold = new List<StockRow>();
                var rentals = IndexRentals(current);
                ReadBuildings(current, stores, registers, factories, sold);
                var routes = ReadRoutes(current, rentals);
                var imports = ReadImports(current, rentals);
                var trucks = ReadTrucks(current);
                var map = ReadMap(current);
                for (var i = 0; i < pendingWhen.Count; i++)
                {
                    StockTrace.Write(
                        localAppData,
                        current.Day,
                        pendingWhen[i],
                        holds,
                        stores,
                        registers,
                        routes,
                        imports,
                        factories,
                        trucks,
                        sold,
                        pendingHour[i],
                        map);
                }
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "StockTraceBridge.LivePending.1", "");
            }
        }

        public static void LiveLoad(string localAppData, object? save)
        {
            var current = save as GameInstance;
            if (current == null)
            {
                return;
            }

            Live(localAppData, current, "load", current.Hour);
        }

        public static void WriteManifest(string localAppData, object? save)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var current = save as GameInstance;
            var checkpoint = current == null ? "" : (current.SaveGameName ?? "");
            var loadDay = current == null ? 0 : current.Day;
            var inherited = current == null ? "" : HubMonitor.Inherited(LiveDump.Holds(current));

            var path = LoadLog.CeoLogPath(localAppData);
            LoadLog.AppendRaw(
                path,
                StockTrace.ManifestLine(LoadLog.Version, dirty: false, checkpoint, loadDay, inherited)
                    + Environment.NewLine);
            if (current != null)
            {
                LogRouter.Open(localAppData, loadDay);
            }
        }

        public static void NoteImportSkus(string localAppData, GameInstance current)
        {
            if (current?.BuildingRegistrations == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            try
            {
                foreach (var building in current.BuildingRegistrations)
                {
                    var warehouse = building as BuildingRegistration;
                    if (warehouse == null || !warehouse.RentedByPlayer)
                    {
                        continue;
                    }

                    var key = Restock.DumpWarehouse(
                        warehouse.businessTypeName,
                        warehouse.BusinessName,
                        warehouse.StreetName,
                        warehouse.StreetNumber);
                    if (key.Length == 0 || !key.StartsWith("Import Hub", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var now = CountCargo(warehouse);
                    foreach (var pair in now)
                    {
                        var sku = key + "\n" + pair.Key;
                        if (LastImportSku.TryGetValue(sku, out var before)
                            && pair.Value > before
                            && DeliveredOnce.Add(sku + "\n" + current.Day.ToString(CultureInfo.InvariantCulture)))
                        {
                            Record(
                                localAppData,
                                StockTrace.ImportDeliveredLine(current.Day, key, pair.Key, pair.Value - before));
                        }

                        LastImportSku[sku] = pair.Value;
                    }
                }
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "StockTraceBridge.NoteImportSkus.1", "");
            }
        }

        public static void Reset()
        {
            StockTrace.Reset();
            LastImportSku.Clear();
            DeliveredOnce.Clear();
        }

        private static void ReadBuildings(
            GameInstance current,
            List<StockRow> stores,
            List<RegisterRow> registers,
            List<StockRow> factories,
            List<StockRow> sold)
        {
            if (current.BuildingRegistrations == null)
            {
                return;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || !registration.RentedByPlayer)
                {
                    continue;
                }

                if (!StockTrace.TracksStock(registration.businessTypeName, registration.BusinessName))
                {
                    continue;
                }

                var warehouse = Restock.DumpWarehouse(
                    registration.businessTypeName,
                    registration.BusinessName,
                    registration.StreetName,
                    registration.StreetNumber);
                if (warehouse.Length > 0)
                {
                    continue;
                }

                var place = Place(registration);
                if (registration.businessTypeName == GameIds.BusinessFactory)
                {
                    var cargoFactory = CountCargo(registration);
                    var factory = WarehouseFill.Key(
                        registration.BusinessName,
                        registration.StreetName,
                        registration.StreetNumber);
                    foreach (var pair in cargoFactory)
                    {
                        factories.Add(new StockRow(factory, pair.Key, pair.Value));
                    }

                    continue;
                }

                if (string.IsNullOrEmpty(registration.BusinessName) || string.IsNullOrEmpty(registration.StreetName))
                {
                    continue;
                }

                var cargo = ReadStoreItems(registration, place, registers);

                foreach (var pair in cargo)
                {
                    stores.Add(new StockRow(place, pair.Key, pair.Value));
                }

                if (!cargo.ContainsKey(Wholesaler.PaperBag)
                    && StoreFamily.For(registration.businessTypeName) != null)
                {
                    stores.Add(new StockRow(place, Wholesaler.PaperBag, 0));
                }

                AddSold(registration, place, sold);
            }
        }

        private static Dictionary<string, int> ReadStoreItems(
            BuildingRegistration store,
            string place,
            List<RegisterRow> registers)
        {
            var rows = new List<CargoAmount>();
            if (store.itemInstances != null)
            {
                foreach (var item in store.itemInstances.Values)
                {
                    CollectCargo(item, rows);
                    if (item == null || string.IsNullOrEmpty(item.id))
                    {
                        continue;
                    }

                    if (!ItemTypeBridge.IsPointOfSale(item)
                        && (item.itemName == null
                            || item.itemName.IndexOf("cashregister", StringComparison.OrdinalIgnoreCase) < 0))
                    {
                        continue;
                    }

                    var stock = item.GetStockInstance();
                    var bags = stock == null || stock.amount < 0 ? 0 : stock.amount;
                    registers.Add(new RegisterRow(place, item.id, bags));
                }
            }

            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in StoreHealth.CountCargoAmounts(rows))
            {
                counts[pair.Key] = pair.Value;
            }

            return counts;
        }

        private static void AddSold(BuildingRegistration store, string place, List<StockRow> sold)
        {
            if (store.orderHistory == null)
            {
                return;
            }

            var days = new List<StockTrace.SaleDay>();
            foreach (var entry in store.orderHistory)
            {
                if (entry == null || entry.itemSales == null)
                {
                    continue;
                }

                foreach (var sale in entry.itemSales)
                {
                    if (sale == null || string.IsNullOrEmpty(sale.itemName))
                    {
                        continue;
                    }

                    days.Add(new StockTrace.SaleDay(entry.dayNumber, sale.itemName, sale.amountSold));
                }
            }

            sold.AddRange(StockTrace.LatestSold(place, days));
        }

        private static HubMap ReadMap(GameInstance current)
        {
            var map = new HubMap();
            if (current.BuildingRegistrations == null)
            {
                return map;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || !registration.RentedByPlayer || string.IsNullOrEmpty(registration.StreetName))
                {
                    continue;
                }

                var key = Restock.DumpWarehouse(
                    registration.businessTypeName,
                    registration.BusinessName,
                    registration.StreetName,
                    registration.StreetNumber);
                if (key.Length > 0)
                {
                    map.AddHub(key, Place(registration));
                }
                else if (StockTrace.TracksStock(registration.businessTypeName, registration.BusinessName))
                {
                    map.AddStore(Place(registration), registration.businessTypeName);
                    if (registration.businessTypeName == GameIds.BusinessFactory)
                    {
                        map.AddAlias(
                            WarehouseFill.Key(registration.BusinessName, registration.StreetName, registration.StreetNumber),
                            Place(registration));
                    }
                }
            }

            return map;
        }

        private static Dictionary<string, BuildingRegistration> IndexRentals(GameInstance current)
        {
            var map = new Dictionary<string, BuildingRegistration>(StringComparer.Ordinal);
            if (current.BuildingRegistrations == null)
            {
                return map;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null)
                {
                    continue;
                }

                map[RentalKey(registration.StreetName, registration.StreetNumber)] = registration;
            }

            return map;
        }

        private static string RentalKey(string? street, int number)
        {
            return (street ?? "") + "\n" + number.ToString(CultureInfo.InvariantCulture);
        }

        private static List<RouteRow> ReadRoutes(
            GameInstance current,
            Dictionary<string, BuildingRegistration> rentals)
        {
            var rows = new List<RouteRow>();
            if (current.logisticsManagerPlans == null)
            {
                return rows;
            }

            foreach (var plan in current.logisticsManagerPlans)
            {
                if (plan == null || plan.destinations == null)
                {
                    continue;
                }

                var warehouse = Place(plan.targetAddress);
                var home = FindRented(rentals, plan.targetAddress?.streetName ?? "", plan.targetAddress?.streetNumber ?? 0);
                if (home != null)
                {
                    var key = Restock.DumpWarehouse(
                        home.businessTypeName,
                        home.BusinessName,
                        home.StreetName,
                        home.StreetNumber);
                    if (key.Length > 0)
                    {
                        warehouse = key;
                    }
                }

                foreach (var destination in plan.destinations)
                {
                    if (destination == null || destination.stockTargets == null)
                    {
                        continue;
                    }

                    var label = Place(destination.deliveryTargetAddress);
                    foreach (var target in destination.stockTargets)
                    {
                        if (target == null || string.IsNullOrEmpty(target.itemName))
                        {
                            continue;
                        }

                        rows.Add(new RouteRow(warehouse, label, target.itemName, target.targetAmount));
                    }
                }
            }

            return rows;
        }

        private static List<ImportRow> ReadImports(
            GameInstance current,
            Dictionary<string, BuildingRegistration> rentals)
        {
            var rows = new List<ImportRow>();
            if (current.importPartnerships == null)
            {
                return rows;
            }

            foreach (var partnership in current.importPartnerships)
            {
                if (partnership == null || partnership.products == null)
                {
                    continue;
                }

                foreach (var product in partnership.products)
                {
                    if (product == null || string.IsNullOrEmpty(product.itemName))
                    {
                        continue;
                    }

                    if (product.amount <= 0 && product.itemName != Wholesaler.PaperBag)
                    {
                        continue;
                    }

                    var assigned = AssignedWarehouseName(rentals, product.assignedWarehouse);
                    var family = Restock.HoldFamily(product.itemName) ?? "";
                    rows.Add(new ImportRow(
                        assigned,
                        family,
                        product.itemName,
                        product.amount,
                        partnership.nextDeliveryDay,
                        assigned));
                }
            }

            return rows;
        }

        private static List<TruckRow> ReadTrucks(GameInstance current)
        {
            var rows = new List<TruckRow>();
            if (current.VehicleInstances == null)
            {
                return rows;
            }

            foreach (var vehicle in current.VehicleInstances)
            {
                if (vehicle == null || string.IsNullOrEmpty(vehicle.id) || vehicle.cargoInstances == null)
                {
                    continue;
                }

                var counts = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var box in vehicle.cargoInstances)
                {
                    if (box == null || string.IsNullOrEmpty(box.itemName) || box.amount <= 0)
                    {
                        continue;
                    }

                    counts.TryGetValue(box.itemName, out var prior);
                    counts[box.itemName] = prior + box.amount;
                }

                foreach (var pair in counts)
                {
                    rows.Add(new TruckRow(vehicle.id, pair.Key, pair.Value));
                }
            }

            return rows;
        }

        private static Dictionary<string, int> CountCargo(BuildingRegistration building)
        {
            var rows = new List<CargoAmount>();
            if (building.itemInstances != null)
            {
                foreach (var item in building.itemInstances.Values)
                {
                    CollectCargo(item, rows);
                }
            }

            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in StoreHealth.CountCargoAmounts(rows))
            {
                counts[pair.Key] = pair.Value;
            }

            return counts;
        }

        private static void CollectCargo(ItemInstance item, List<CargoAmount> rows)
        {
            if (item?.cargoInstances == null)
            {
                return;
            }

            foreach (var box in item.cargoInstances)
            {
                if (box == null)
                {
                    continue;
                }

                rows.Add(new CargoAmount(box.itemName, box.amount));
                if (box.nestedCargoInstances == null)
                {
                    continue;
                }

                foreach (var nested in box.nestedCargoInstances)
                {
                    if (nested == null)
                    {
                        continue;
                    }

                    rows.Add(new CargoAmount(nested.itemName, nested.amount));
                }
            }
        }

        private static BuildingRegistration? FindRented(
            Dictionary<string, BuildingRegistration> rentals,
            string street,
            int number)
        {
            if (!rentals.TryGetValue(RentalKey(street, number), out var registration)
                || registration == null
                || !registration.RentedByPlayer)
            {
                return null;
            }

            return registration;
        }

        private static string AssignedWarehouseName(
            Dictionary<string, BuildingRegistration> rentals,
            Address? address)
        {
            if (address == null
                || !rentals.TryGetValue(RentalKey(address.streetName, address.streetNumber), out var registration)
                || registration == null)
            {
                return "";
            }

            var key = Restock.DumpWarehouse(
                registration.businessTypeName,
                registration.BusinessName,
                registration.StreetName,
                registration.StreetNumber);
            return key.Length > 0 ? key : Place(registration);
        }

        private static string Place(BuildingRegistration building)
        {
            return (building.StreetName ?? "") + " "
                + building.StreetNumber.ToString(CultureInfo.InvariantCulture);
        }

        private static string Place(Address? address)
        {
            if (address == null)
            {
                return "";
            }

            return (address.streetName ?? "") + " "
                + address.streetNumber.ToString(CultureInfo.InvariantCulture);
        }

        private static void Record(string localAppData, string line)
        {
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
        }
    }
}
