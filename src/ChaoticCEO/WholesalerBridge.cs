using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BigAmbitions.Items;
using Entities;
using Helpers;
using Player.SaveSystem;

namespace ChaoticCEO
{
    public static class WholesalerBridge
    {
        private static readonly Dictionary<string, HandSeen> SeenStock = new Dictionary<string, HandSeen>();

        private static readonly Dictionary<string, int> LastPull = new Dictionary<string, int>();

        private sealed class HandSeen
        {
            public HandSeen(int day, int onHand)
            {
                Day = day;
                OnHand = onHand;
            }

            public int Day { get; }

            public int OnHand { get; }
        }

        public static bool Live(WholesalerPick? pick, string businessType)
        {
            return Live(pick, businessType, paperBagOnly: false);
        }

        public static bool Live(WholesalerPick? pick, string businessType, bool paperBagOnly)
        {
            if (pick == null || !pick.Signed || pick.Wholesale.Length == 0 || pick.Street.Length == 0 || pick.Number <= 0)
            {
                return false;
            }

            if (!Split(pick.Wholesale, out var wholesaleStreet, out var wholesaleNumber))
            {
                return false;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return false;
            }

            try
            {
                if (current.DeliveryContracts == null)
                {
                    current.DeliveryContracts = new List<DeliveryContract>();
                }

                foreach (var existing in current.DeliveryContracts)
                {
                    if (existing?.businessAddress == null)
                    {
                        continue;
                    }

                    if (existing.businessAddress.streetName == pick.Street
                        && existing.businessAddress.streetNumber == pick.Number)
                    {
                        return EnsureItems(existing, businessType, paperBagOnly);
                    }
                }

                var wholesaleBuilding = BuildingFor(current, wholesaleStreet, wholesaleNumber);
                var wholesaleSettings = wholesaleBuilding?.BuildingCached?.SpecialService?.settings as Buildings.WholesaleStoreSettings;
                var contract = new DeliveryContract
                {
                    enabled = true,
                    isUrgentOrder = false,
                    repeatingOrder = true,
                    nextDeliveryDay = Wholesaler.RescheduleDay(current.Day),
                    wholesaleAddress = new Address(wholesaleStreet, wholesaleNumber),
                    businessAddress = new Address(pick.Street, pick.Number),
                    deliveryFee = Wholesaler.ContractDeliveryFee(wholesaleSettings?.deliveryFee),
                    items = Items(businessType, paperBagOnly),
                };
                current.DeliveryContracts.Add(contract);
                GameEvent.Invoke(GameIds.EventNewDeliveryContract);
                SaveGameManager.MarkChange();
                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "WholesalerBridge.Live.1", "");
                return false;
            }
        }

        public static bool HasItem(string street, int number, string item)
        {
            var current = SaveGameManager.Current;
            if (current?.DeliveryContracts == null
                || street.Length == 0
                || number <= 0
                || string.IsNullOrEmpty(item))
            {
                return false;
            }

            foreach (var contract in current.DeliveryContracts)
            {
                if (contract?.businessAddress == null || contract.items == null)
                {
                    continue;
                }

                if (contract.businessAddress.streetName != street
                    || contract.businessAddress.streetNumber != number)
                {
                    continue;
                }

                foreach (var row in contract.items)
                {
                    if (row != null && row.itemName == item)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool HasContract(string street, int number)
        {
            var current = SaveGameManager.Current;
            if (current?.DeliveryContracts == null || street.Length == 0 || number <= 0)
            {
                return false;
            }

            foreach (var contract in current.DeliveryContracts)
            {
                if (contract?.businessAddress == null)
                {
                    continue;
                }

                if (contract.businessAddress.streetName == street
                    && contract.businessAddress.streetNumber == number)
                {
                    return true;
                }
            }

            return false;
        }

        public static int Maintain(string? localAppData, int day)
        {
            var current = SaveGameManager.Current;
            if (current == null || day <= 0)
            {
                return 0;
            }

            RecordFurniture(localAppData, day, current);
            if (current.DeliveryContracts == null)
            {
                return 0;
            }

            var changed = 0;
            var cash = Cash();
            foreach (var contract in current.DeliveryContracts)
            {
                if (contract == null || contract.businessAddress == null || !contract.enabled)
                {
                    continue;
                }

                var building = BuildingFor(
                    current,
                    contract.businessAddress.streetName,
                    contract.businessAddress.streetNumber);
                var touched = ApplyCover(localAppData, day, contract, building, cash);

                if (touched)
                {
                    changed++;
                }
            }

            if (changed > 0)
            {
                SaveGameManager.MarkChange();
            }

            return changed;
        }

        private static bool ApplyCover(
            string? localAppData,
            int day,
            DeliveryContract contract,
            BuildingRegistration? building,
            decimal cash)
        {
            if (contract.items == null || contract.businessAddress == null)
            {
                return false;
            }

            var touched = false;
            var spacesNeeded = 0;
            var displayCap = 0;
            var rackTarget = 0;
            var rackCap = 0;
            CoverPlan? replacement = null;
            var replacementRose = false;
            var stockShort = false;
            var stocks = new List<ShelfStock>();
            var shelves = Shelves(building);
            foreach (var item in contract.items)
            {
                if (item == null || string.IsNullOrEmpty(item.itemName))
                {
                    continue;
                }

                var onHand = UnitsOnHand(building, item.itemName);
                var sellingCap = Wholesaler.FixtureCapacity(item.itemName, shelves, sellingOnly: true);
                var plan = Wholesaler.Cover(
                    item.itemName,
                    day,
                    contract.nextDeliveryDay,
                    Sales(building, item.itemName),
                    onHand,
                    sellingCap,
                    Wholesaler.RetailStands(item.itemName));
                var twoDays = (int)Math.Ceiling((double)(plan.Average * Wholesaler.CoverOpenDays));
                if (twoDays < 1)
                {
                    twoDays = 1;
                }

                if (onHand < twoDays)
                {
                    stockShort = true;
                }
                var gap = Wholesaler.ShortLine(
                    contract.businessAddress.streetName
                        + " "
                        + contract.businessAddress.streetNumber.ToString(CultureInfo.InvariantCulture),
                    item.itemName,
                    item.amount,
                    plan.Need);
                if (gap != null && !string.IsNullOrEmpty(localAppData))
                {
                    Wholesaler.RecordShort(
                        localAppData,
                        gap,
                        day,
                        contract.businessAddress.streetName,
                        contract.businessAddress.streetNumber,
                        item.amount);
                }
                if (!string.IsNullOrEmpty(localAppData))
                {
                    Wholesaler.RecordCover(
                        localAppData,
                        plan,
                        day,
                        contract.businessAddress.streetName,
                        contract.businessAddress.streetNumber);
                }

                if (item.amount != plan.Need)
                {
                    item.amount = plan.Need;
                    touched = true;
                }

                // Shelf buy: leftover + inbound vs placed capacity. Never use "display looks full."
                // Paper bags live on the register, not storage shelves.
                if (item.itemName != Wholesaler.PaperBag)
                {
                    var units = StorageShelf.SpacesNeeded(onHand, plan.Need);
                    spacesNeeded += units;
                    displayCap += sellingCap;
                    stocks.Add(new ShelfStock(
                        item.itemName,
                        units,
                        StorageShelfBridge.DisplayCapacity(building, item.itemName),
                        StorageShelfBridge.BoxSize(item.itemName)));
                }

                if (sellingCap > 0
                    && plan.Target >= sellingCap * StorageRack.RackTriggerRatio
                    && (rackCap == 0 || plan.Target > rackTarget))
                {
                    rackTarget = plan.Target;
                    rackCap = sellingCap;
                }

                var roseNow = NoteGoods(
                    localAppData,
                    day,
                    contract.businessAddress.streetName,
                    contract.businessAddress.streetNumber,
                    item.itemName,
                    plan.Need,
                    onHand,
                    contract.nextDeliveryDay);
                if (plan.Replace)
                {
                    replacement = plan;
                    replacementRose = roseNow;
                }
            }

            var boxesNeeded = StorageShelf.BoxesNeeded(stocks);
            var shelfVerdict = StorageShelf.Verdict(
                boxesNeeded,
                building == null ? 0 : StorageShelfBridge.PlacedCount(building));
            StorageShelf.LoadGap(localAppData);
            RecordGap(localAppData, day);
            RecordBoxes(localAppData, day, contract, building, stocks, boxesNeeded);
            if (AttendShelf(localAppData, day, contract, building, spacesNeeded, displayCap, boxesNeeded, cash))
            {
                touched = true;
            }

            if (AttendRack(localAppData, day, contract, building, rackTarget, rackCap, cash, shelfVerdict))
            {
                touched = true;
            }

            if (replacement != null
                && TimeAdvance.MoveDelivery(true, TimeAdvanceBridge.Skipping(), stockShort))
            {
                var street = contract.businessAddress.streetName ?? "";
                var number = contract.businessAddress.streetNumber;
                var next = GoodsReconcile.NextDelivery(
                    replacement.Replace,
                    day,
                    replacement.NextDay,
                    contract.nextDeliveryDay,
                    LastPullDay(street, number, day),
                    replacementRose);
                if (next != contract.nextDeliveryDay)
                {
                    var from = contract.nextDeliveryDay;
                    contract.nextDeliveryDay = next;
                    touched = true;
                    RememberPull(street, number, day);
                    RecordReschedule(localAppData, day, contract, from);
                }
            }

            return touched;
        }

        private static bool AttendShelf(
            string? localAppData,
            int day,
            DeliveryContract contract,
            BuildingRegistration? building,
            int spacesNeeded,
            int displayCap,
            int boxesNeeded,
            decimal cash)
        {
            var current = SaveGameManager.Current;
            if (current == null || contract.businessAddress == null || building == null)
            {
                return false;
            }

            var street = contract.businessAddress.streetName;
            var number = contract.businessAddress.streetNumber;
            var pendingAmount = PendingShelfAmount(current, street, number);
            var pending = ShelfPending(current, street, number);
            var placedCap = displayCap
                + EmptySellingCapacity(building)
                + (StorageShelfBridge.PlacedCount(building) * StorageShelf.UnitCapacity);
            var arrived = FlushDueShelves(current, building, street, number, day);
            if (arrived > 0)
            {
                RecordArrived(localAppData, day, street, number, arrived);
            }

            var need = StorageShelf.NeedShelves(boxesNeeded, spacesNeeded, placedCap);
            var placedCount = StorageShelfBridge.PlacedCount(building);
            var spareSeats = StorageShelfBridge.CanSpare(building, need);
            var keep = StorageShelf.KeepFloor(
                StorageShelf.KeepTarget(need, spareSeats, placedCount),
                FlagshipStorageFloor(building));
            var cargo = StorageShelfBridge.BoxedCount(building);
            var shipping = StorageShelfBridge.ShippingCount(building);
            pendingAmount = PendingShelfAmount(current, street, number);
            var have = StorageShelf.Have(placedCount, cargo, pendingAmount, shipping);
            RecordKeep(localAppData, day, street, number, boxesNeeded, need, keep, placedCount, cargo, pendingAmount, have, spareSeats, shipping);

            var packed = StorageShelfBridge.PackForReseat(building, keep, out var packedRows);
            foreach (var row in packedRows)
            {
                RecordPacked(localAppData, day, street, number, row.x, row.z, row.yaw, row.reason);
            }

            var placedDone = 0;
            for (var tries = 0; tries < StorageShelf.Boxes; tries++)
            {
                if (StorageShelfBridge.PlacedCount(building) >= keep)
                {
                    break;
                }

                var fromShipping = !StorageShelfBridge.InCargo(building);
                if (fromShipping && StorageShelfBridge.ShippingCount(building) <= 0)
                {
                    break;
                }

                var seat = StorageShelfBridge.Seat(building);
                var attend = StorageShelf.Attend(
                    street,
                    number,
                    shelvesNeeded: 0,
                    inCargo: true,
                    pending: false,
                    cash,
                    seat,
                    GameApi.Live());
                if (attend.Action != ShelfAction.Place)
                {
                    Note(localAppData, attend, day);
                    break;
                }

                string moveReason;
                var moved = fromShipping
                    ? StorageShelfBridge.MoveShipping(building, attend.Seat, out moveReason)
                    : StorageShelfBridge.Place(building, attend.Seat, out moveReason);
                if (!moved)
                {
                    attend = new ShelfAttend(ShelfAction.Hold, street, number, true, attend.Seat, ShelfPick.None(), "", moveReason);
                    Note(localAppData, attend, day);
                    break;
                }

                placedDone++;
                Note(localAppData, attend, day);
            }

            cargo = StorageShelfBridge.BoxedCount(building);
            placedCount = StorageShelfBridge.PlacedCount(building);
            have = StorageShelf.Have(placedCount, cargo, pendingAmount);
            var excess = StorageShelf.Excess(have, keep);
            var sellPlan = StorageShelf.DecideSell(
                excess,
                cargo,
                StorageShelfBridge.EmptyPlacedCount(building),
                StorageShelfBridge.StockedPlacedCount(building),
                placedCount,
                keep);
            if (sellPlan.Cargo > 0)
            {
                var sold = StorageShelfBridge.SellCargo(building, sellPlan.Cargo, out var price);
                if (sold > 0)
                {
                    have = StorageShelf.Have(
                        StorageShelfBridge.PlacedCount(building),
                        StorageShelfBridge.BoxedCount(building),
                        pendingAmount);
                    RecordSold(
                        localAppData,
                        day,
                        street,
                        number,
                        "cargo",
                        sold,
                        price,
                        keep,
                        have,
                        "ICargoHolder.RemoveFromCargo+GameManager.ChangeMoneySafe");
                }
            }

            if (sellPlan.EmptyPlaced > 0)
            {
                var sold = StorageShelfBridge.SellEmptyPlaced(building, sellPlan.EmptyPlaced, out var price);
                if (sold > 0)
                {
                    have = StorageShelf.Have(
                        StorageShelfBridge.PlacedCount(building),
                        StorageShelfBridge.BoxedCount(building),
                        pendingAmount);
                    RecordSold(
                        localAppData,
                        day,
                        street,
                        number,
                        "placed",
                        sold,
                        price,
                        keep,
                        have,
                        "BuildingRegistration.RemoveItemInstanceFromBuilding+GameManager.ChangeMoneySafe");
                }
            }

            if (sellPlan.HoldStocked)
            {
                var hold = new ShelfAttend(
                    ShelfAction.Hold,
                    street,
                    number,
                    false,
                    ShelfSeat.None("stocked"),
                    ShelfPick.None(),
                    "",
                    "stocked");
                Note(localAppData, hold, day);
            }

            cargo = StorageShelfBridge.BoxedCount(building);
            placedCount = StorageShelfBridge.PlacedCount(building);
            shipping = StorageShelfBridge.ShippingCount(building);
            var shippingSell = StorageShelf.ShippingToSell(placedCount, cargo, pendingAmount, shipping, keep);
            if (shippingSell > 0)
            {
                var sold = StorageShelfBridge.SellShipping(building, shippingSell, out var price);
                if (sold > 0)
                {
                    have = StorageShelf.Have(
                        StorageShelfBridge.PlacedCount(building),
                        StorageShelfBridge.BoxedCount(building),
                        pendingAmount,
                        StorageShelfBridge.ShippingCount(building));
                    RecordSold(
                        localAppData,
                        day,
                        street,
                        number,
                        "shipping",
                        sold,
                        price,
                        keep,
                        have,
                        "BuildingRegistration.RemoveItemInstanceFromBuilding+GameManager.ChangeMoneySafe");
                }
            }

            cargo = StorageShelfBridge.BoxedCount(building);
            placedCount = StorageShelfBridge.PlacedCount(building);
            shipping = StorageShelfBridge.ShippingCount(building);
            pendingAmount = PendingShelfAmount(current, street, number);
            pending = pendingAmount > 0;
            have = StorageShelf.Have(placedCount, cargo, pendingAmount, shipping);
            var orderAmount = StorageShelf.OrderForKeep(keep, have);
            if (orderAmount <= 0 || pending)
            {
                return placedDone > 0 || packed > 0 || arrived > 0;
            }

            var pick = StorageShelf.Order(street, number, orderAmount, cash, pending, inCargo: cargo + shipping > 0, seat: true, GameApi.Live());
            if (!pick.Ordered)
            {
                var seat = StorageShelfBridge.Seat(building);
                if (!seat.Found)
                {
                    Note(
                        localAppData,
                        new ShelfAttend(ShelfAction.Hold, street, number, false, seat, ShelfPick.None(), "", seat.Reason),
                        day);
                }

                return placedDone > 0 || packed > 0 || arrived > 0;
            }

            var orderAttend = new ShelfAttend(
                ShelfAction.Order,
                street,
                number,
                false,
                StorageShelfBridge.Seat(building),
                pick,
                pick.Call,
                "");
            Note(localAppData, orderAttend, day);
            return OrderShelf(localAppData, day, current, pick) || placedDone > 0 || packed > 0 || arrived > 0;
        }

        private static void RecordBoxes(
            string? localAppData,
            int day,
            DeliveryContract contract,
            BuildingRegistration? building,
            IReadOnlyList<ShelfStock> stocks,
            int boxesNeeded)
        {
            if (string.IsNullOrEmpty(localAppData) || building == null || contract.businessAddress == null || stocks.Count == 0)
            {
                return;
            }

            var street = contract.businessAddress.streetName;
            var number = contract.businessAddress.streetNumber;
            var path = LoadLog.CeoLogPath(localAppData!);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            foreach (var stock in stocks)
            {
                var boxLine = StorageShelf.BoxLine(stock, day, street, number);
                LoadLog.AppendRaw(path, boxLine + System.Environment.NewLine);
                StoreWalkBridge.NoteShelf(boxLine);
            }

            var needShelves = StorageShelf.NeedShelves(boxesNeeded, spacesNeeded: 0, placedCap: 0);
            var placedNow = StorageShelfBridge.PlacedCount(building);
            var keep = StorageShelf.KeepFloor(
                StorageShelf.KeepTarget(needShelves, StorageShelfBridge.CanSpare(building, needShelves), placedNow),
                FlagshipStorageFloor(building));
            var need = StorageShelf.NeedLine(
                day,
                street,
                number,
                boxesNeeded,
                StorageShelfBridge.PlacedCount(building),
                StorageShelfBridge.UsedSlots(building),
                keep);
            LoadLog.AppendRaw(path, need + System.Environment.NewLine);
        }

        private static void RecordGap(string? localAppData, int day)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var path = LoadLog.CeoLogPath(localAppData!);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, StorageShelf.GapLine(day) + System.Environment.NewLine);
        }

        private static void RecordKeep(
            string? localAppData,
            int day,
            string? street,
            int number,
            int boxes,
            int need,
            int keep,
            int placed,
            int cargo,
            int pending,
            int have,
            bool spareSeats,
            int shipping)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var path = LoadLog.CeoLogPath(localAppData!);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(
                path,
                StorageShelf.KeepLine(day, street, number, boxes, need, keep, placed, cargo, pending, have, spareSeats, shipping)
                    + System.Environment.NewLine);
        }

        private static void RecordArrived(string? localAppData, int day, string? street, int number, int amount)
        {
            if (string.IsNullOrEmpty(localAppData) || amount <= 0)
            {
                return;
            }

            var path = LoadLog.CeoLogPath(localAppData!);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(
                path,
                StorageShelf.ArrivedLine(day, street, number, amount) + System.Environment.NewLine);
        }

        /// <summary>
        /// A shelf contract whose delivery day has arrived is handed to the store even when
        /// the clock is still before the delivery hour. The contract is dropped only after
        /// the shelf is actually in cargo or in the shipping area, so a failed payment is not lost.
        /// </summary>
        private static int FlushDueShelves(
            GameInstance current,
            BuildingRegistration building,
            string street,
            int number,
            int day)
        {
            if (current.FurnitureDeliveryContracts == null)
            {
                return 0;
            }

            var arrived = 0;
            var done = new List<FurnitureDeliveryContract>();
            foreach (var contract in current.FurnitureDeliveryContracts)
            {
                if (contract?.toAddress == null
                    || contract.toAddress.streetName != street
                    || contract.toAddress.streetNumber != number
                    || contract.itemsToDeliver == null
                    || !StorageShelf.ContractDue(day, contract.dayOfDelivery))
                {
                    continue;
                }

                var shelves = 0;
                foreach (var item in contract.itemsToDeliver)
                {
                    if (item != null && item.itemName == StorageShelf.Item && item.amount > 0)
                    {
                        shelves += item.amount;
                    }
                }

                if (shelves <= 0)
                {
                    continue;
                }

                var cost = contract.deliveryFee;
                foreach (var item in contract.itemsToDeliver)
                {
                    if (item != null && item.itemName == StorageShelf.Item && item.amount > 0)
                    {
                        cost += item.pricePerUnit * item.amount;
                    }
                }

                var info = new TransactionInfo(
                    "ba:transaction_itempurchase",
                    new Dictionary<string, string> { { "itemSoldInfo", StorageShelf.Item } },
                    isTaxDeductible: false);
                if (!GameManager.ChangeMoneySafe(-cost, info, null, null, force: false, showNotification: true))
                {
                    continue;
                }

                var before = StorageShelfBridge.BoxedCount(building) + StorageShelfBridge.ShippingCount(building);
                try
                {
                    Buildings.BuildingTypes.Special.FurnitureStore.FurnitureDeliveryHelper.UpdateDeliverySpot(
                        building,
                        contract.itemsToDeliver);
                }
                catch (System.Exception ex)
                {
                    CrashTrace.Seen(ex, "WholesalerBridge.FlushDueShelves.1", "");
                    GameManager.ChangeMoneySafe(cost, info);
                    continue;
                }

                var after = StorageShelfBridge.BoxedCount(building) + StorageShelfBridge.ShippingCount(building);
                if (after <= before)
                {
                    GameManager.ChangeMoneySafe(cost, info);
                    continue;
                }

                done.Add(contract);
                arrived += after - before;
            }

            foreach (var contract in done)
            {
                current.FurnitureDeliveryContracts.Remove(contract);
            }

            if (done.Count > 0)
            {
                SaveGameManager.MarkChange();
            }

            return arrived;
        }

        private static void RecordSold(
            string? localAppData,
            int day,
            string? street,
            int number,
            string where,
            int amount,
            float price,
            int keep,
            int haveAfter,
            string call)
        {
            if (string.IsNullOrEmpty(localAppData) || amount <= 0)
            {
                return;
            }

            var path = LoadLog.CeoLogPath(localAppData!);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(
                path,
                StorageShelf.SoldLine(day, street, number, where, amount, price, keep, haveAfter, call)
                    + System.Environment.NewLine);
        }

        private static void RecordPacked(
            string? localAppData,
            int day,
            string? street,
            int number,
            float x,
            float z,
            float yaw,
            string reason)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var path = LoadLog.CeoLogPath(localAppData!);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(
                path,
                StorageShelf.PackedLine(day, street, number, x, z, yaw, reason) + System.Environment.NewLine);
        }

        private static void Note(string? localAppData, ShelfAttend attend, int day)
        {
            if (!string.IsNullOrEmpty(localAppData))
            {
                StorageShelf.RecordAttend(localAppData, attend, day);
            }
        }

        private static bool OrderShelf(string? localAppData, int day, GameInstance current, ShelfPick pick)
        {
            return OrderFurniture(localAppData, day, current, pick, StorageShelf.Record);
        }

        private static bool OrderFurniture(
            string? localAppData,
            int day,
            GameInstance current,
            ShelfPick pick,
            System.Func<string, ShelfPick?, int, string> record)
        {
            if (!pick.Ordered)
            {
                return false;
            }

            if (current.FurnitureDeliveryContracts == null)
            {
                current.FurnitureDeliveryContracts = new List<FurnitureDeliveryContract>();
            }

            var row = new FurnitureDeliveryItem
            {
                itemName = pick.Item,
                amount = pick.Amount,
                pricePerUnit = pick.Price,
            };
            current.FurnitureDeliveryContracts.Add(new FurnitureDeliveryContract
            {
                fromAddress = new Address(pick.FromStreet, pick.FromNumber),
                toAddress = new Address(pick.Street, pick.Number),
                itemsToDeliver = new List<FurnitureDeliveryItem> { row },
                dayOfDelivery = day + 1,
                hourOfDelivery = 8,
                deliveryFee = 0f,
            });
            SaveGameManager.MarkChange();
            if (!string.IsNullOrEmpty(localAppData))
            {
                record(localAppData, pick, day);
            }

            return true;
        }

        public static List<OpenFurniture> FurnitureOpen(GameInstance? current)
        {
            var rows = new List<OpenFurniture>();
            if (current?.FurnitureDeliveryContracts == null)
            {
                return rows;
            }

            foreach (var contract in current.FurnitureDeliveryContracts)
            {
                if (contract == null)
                {
                    continue;
                }

                var itemName = "";
                var price = 0;
                if (contract.itemsToDeliver != null)
                {
                    foreach (var item in contract.itemsToDeliver)
                    {
                        if (item == null)
                        {
                            continue;
                        }

                        itemName = item.itemName ?? "";
                        price = System.Convert.ToInt32(
                            System.Math.Round(
                                System.Convert.ToDecimal(item.pricePerUnit, CultureInfo.InvariantCulture),
                                System.MidpointRounding.AwayFromZero),
                            CultureInfo.InvariantCulture);
                        break;
                    }
                }

                rows.Add(new OpenFurniture(
                    contract.fromAddress == null ? "" : contract.fromAddress.streetName,
                    contract.fromAddress == null ? 0 : contract.fromAddress.streetNumber,
                    contract.toAddress == null ? "" : contract.toAddress.streetName,
                    contract.toAddress == null ? 0 : contract.toAddress.streetNumber,
                    itemName,
                    contract.dayOfDelivery,
                    price));
            }

            return rows;
        }

        private static void RecordFurniture(string? localAppData, int day, GameInstance current)
        {
            foreach (var row in FurnitureOpen(current))
            {
                GoodsReconcile.RecordOnce(localAppData, GoodsReconcile.OpenLine(day, row));
            }
        }

        private static bool NoteGoods(
            string? localAppData,
            int day,
            string? street,
            int number,
            string item,
            int need,
            int onHand,
            int deliveryDay)
        {
            var key = (street ?? "") + "|" + number.ToString(CultureInfo.InvariantCulture) + "|" + item;
            var rose = false;
            if (SeenStock.TryGetValue(key, out var seen) && seen.Day > day)
            {
                SeenStock.Remove(key);
                seen = null;
            }

            if (seen != null && seen.Day < day)
            {
                rose = onHand > seen.OnHand;
                if (day == deliveryDay)
                {
                    GoodsReconcile.Record(
                        localAppData,
                        GoodsReconcile.GoodsLine(day, deliveryDay, street, number, item, need, seen.OnHand, onHand));
                }
            }

            if (!SeenStock.TryGetValue(key, out var current) || current.Day != day)
            {
                SeenStock[key] = new HandSeen(day, onHand);
            }

            return rose;
        }

        private static int LastPullDay(string street, int number, int currentDay)
        {
            var key = PullKey(street, number);
            if (!LastPull.TryGetValue(key, out var day))
            {
                return 0;
            }

            if (day > currentDay)
            {
                LastPull.Remove(key);
                return 0;
            }

            return day;
        }

        private static void RememberPull(string street, int number, int day)
        {
            LastPull[PullKey(street, number)] = day;
        }

        private static string PullKey(string street, int number)
        {
            return street + "|" + number.ToString(CultureInfo.InvariantCulture);
        }

        private static int RacksOwned(BuildingRegistration? building)
        {
            if (building?.itemInstances == null)
            {
                return 0;
            }

            var total = 0;
            foreach (var item in building.itemInstances.Values)
            {
                if (item != null && item.itemName == StorageRack.Item)
                {
                    total++;
                }
            }

            return total;
        }

        private static int RackPending(GameInstance current, string street, int number)
        {
            var total = FurniturePendingAmount(current, street, number, StorageRack.Item);
            if (current.FurnitureDeliveryContracts == null)
            {
                return total;
            }

            foreach (var contract in current.FurnitureDeliveryContracts)
            {
                if (contract?.itemsToDeliver == null)
                {
                    continue;
                }

                var to = contract.toAddress;
                var blank = to == null || string.IsNullOrEmpty(to.streetName) || to.streetNumber <= 0;
                if (!blank)
                {
                    continue;
                }

                foreach (var item in contract.itemsToDeliver)
                {
                    if (item != null && item.itemName == StorageRack.Item && item.amount > 0)
                    {
                        total += item.amount;
                    }
                }
            }

            return total;
        }

        private static bool AttendRack(
            string? localAppData,
            int day,
            DeliveryContract contract,
            BuildingRegistration? building,
            int target,
            int fixtureCap,
            decimal cash,
            string? shelfVerdict)
        {
            var current = SaveGameManager.Current;
            if (current == null || contract.businessAddress == null || fixtureCap <= 0 || target <= 0)
            {
                return false;
            }

            var street = contract.businessAddress.streetName;
            var number = contract.businessAddress.streetNumber;
            var pending = FurniturePending(current, street, number, StorageRack.Item);
            var floorRoom = StorageShelfBridge.Seat(building).Found;
            var spendRoom = Money.SpendRoom(
                cash,
                LiveDump.Operating(current),
                FullCapex.FreshSpend(BankLoanBridge.HasLoan(), LiveDump.LaterGymNeedsSetup(current)),
                RestockBridge.PendingDue(current));
            var pick = StorageRack.Order(
                street,
                number,
                target,
                fixtureCap,
                spendRoom,
                pending,
                floorRoom,
                GameApi.Live(),
                shelfVerdict,
                RacksOwned(building),
                RackPending(current, street, number));
            if (!pick.Ordered)
            {
                return false;
            }

            return OrderFurniture(localAppData, day, current, pick, StorageRack.Record);
        }

        private static bool ShelfPending(GameInstance current, string street, int number)
        {
            return PendingShelfAmount(current, street, number) > 0;
        }

        private static int PendingShelfAmount(GameInstance current, string street, int number)
        {
            return FurniturePendingAmount(current, street, number, StorageShelf.Item);
        }

        private static bool FurniturePending(GameInstance current, string street, int number, string itemName)
        {
            return FurniturePendingAmount(current, street, number, itemName) > 0;
        }

        private static int FurniturePendingAmount(GameInstance current, string street, int number, string itemName)
        {
            if (current.FurnitureDeliveryContracts == null)
            {
                return 0;
            }

            var total = 0;
            foreach (var contract in current.FurnitureDeliveryContracts)
            {
                if (contract?.toAddress == null
                    || contract.toAddress.streetName != street
                    || contract.toAddress.streetNumber != number
                    || contract.itemsToDeliver == null)
                {
                    continue;
                }

                foreach (var item in contract.itemsToDeliver)
                {
                    if (item != null && item.itemName == itemName && item.amount > 0)
                    {
                        total += item.amount;
                    }
                }
            }

            return total;
        }

        private static decimal Cash()
        {
            try
            {
                var wealth = Helpers.PlayerHelper.GetPersonalWealth();
                return System.Convert.ToDecimal(wealth.cash, CultureInfo.InvariantCulture);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "WholesalerBridge.Cash.1", "");
                return 0m;
            }
        }

        private static BuildingRegistration? BuildingFor(GameInstance current, string street, int number)
        {
            if (current.BuildingRegistrations == null || street.Length == 0 || number <= 0)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building != null
                    && building.StreetName == street
                    && building.StreetNumber == number)
                {
                    return building;
                }
            }

            return null;
        }

        private static IReadOnlyList<ShelfFixture> Shelves(BuildingRegistration? building)
        {
            var rows = new List<ShelfFixture>();
            if (building?.itemInstances == null)
            {
                return rows;
            }

            foreach (var placed in building.itemInstances.Values)
            {
                if (placed == null || !string.IsNullOrEmpty(placed.parentId))
                {
                    continue;
                }

                var sold = placed.playerItemPurchaserSettings == null
                    ? ""
                    : placed.playerItemPurchaserSettings.itemName;
                if (string.IsNullOrEmpty(sold))
                {
                    sold = FirstCargo(placed);
                }

                if (string.IsNullOrEmpty(sold))
                {
                    continue;
                }

                rows.Add(new ShelfFixture(placed.itemName, sold, Wholesaler.Hold(placed.itemName, sold)));
            }

            return rows;
        }

        /// <summary>
        /// Unassigned selling fixtures (no purchaser item / no cargo yet). After opening every box
        /// they would otherwise vanish from displayCap and force a fake shelf shortfall.
        /// </summary>
        private static int EmptySellingCapacity(BuildingRegistration? building)
        {
            if (building?.itemInstances == null)
            {
                return 0;
            }

            var total = 0;
            foreach (var placed in building.itemInstances.Values)
            {
                if (placed == null || !string.IsNullOrEmpty(placed.parentId))
                {
                    continue;
                }

                if (ItemTypeBridge.IsStorage(placed)
                    || ItemTypeBridge.IsPointOfSale(placed))
                {
                    continue;
                }

                var sold = placed.playerItemPurchaserSettings == null
                    ? ""
                    : placed.playerItemPurchaserSettings.itemName;
                if (string.IsNullOrEmpty(sold))
                {
                    sold = FirstCargo(placed);
                }

                if (!string.IsNullOrEmpty(sold))
                {
                    continue;
                }

                if (!ItemTypeBridge.IsSelling(placed))
                {
                    continue;
                }

                total += Wholesaler.StandCap;
            }

            return total;
        }

        private static string FirstCargo(ItemInstance placed)
        {
            if (placed.cargoInstances == null)
            {
                return "";
            }

            foreach (var box in placed.cargoInstances)
            {
                if (box != null && !string.IsNullOrEmpty(box.itemName))
                {
                    return box.itemName;
                }

                if (box?.nestedCargoInstances == null)
                {
                    continue;
                }

                foreach (var nested in box.nestedCargoInstances)
                {
                    if (nested != null && !string.IsNullOrEmpty(nested.itemName))
                    {
                        return nested.itemName;
                    }
                }
            }

            return "";
        }

        private static int UnitsOnHand(
            BuildingRegistration? building,
            string item,
            bool sellingOnly = false)
        {
            if (building?.itemInstances == null || item.Length == 0)
            {
                return 0;
            }

            var total = 0;
            foreach (var placed in building.itemInstances.Values)
            {
                if (placed?.cargoInstances == null)
                {
                    continue;
                }

                if (sellingOnly && ItemTypeBridge.IsStorage(placed))
                {
                    continue;
                }

                foreach (var box in placed.cargoInstances)
                {
                    if (box == null)
                    {
                        continue;
                    }

                    if (box.itemName == item)
                    {
                        total += box.amount;
                    }

                    if (box.nestedCargoInstances == null)
                    {
                        continue;
                    }

                    foreach (var nested in box.nestedCargoInstances)
                    {
                        if (nested != null && nested.itemName == item)
                        {
                            total += nested.amount;
                        }
                    }
                }
            }

            return total;
        }

        private static List<CoverSale> Sales(BuildingRegistration? building, string item)
        {
            var rows = new List<CoverSale>();
            if (building?.orderHistory == null)
            {
                return rows;
            }

            foreach (var entry in building.orderHistory)
            {
                if (entry == null)
                {
                    continue;
                }

                var sold = 0;
                var any = false;
                if (entry.itemSales != null)
                {
                    foreach (var sale in entry.itemSales)
                    {
                        if (sale == null)
                        {
                            continue;
                        }

                        if (sale.amountSold > 0)
                        {
                            any = true;
                        }

                        if (sale.itemName == item)
                        {
                            sold += sale.amountSold;
                        }
                    }
                }

                rows.Add(new CoverSale(
                    entry.dayNumber,
                    sold,
                    entry.totalCustomers > 0 || any,
                    entry.totalCustomers));
            }

            return rows;
        }

        private static void RecordReschedule(
            string? localAppData,
            int day,
            DeliveryContract contract,
            int fromDay)
        {
            if (string.IsNullOrEmpty(localAppData) || contract.businessAddress == null)
            {
                return;
            }

            var line = "contract.rescheduled version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + contract.businessAddress.streetName
                + " number=" + contract.businessAddress.streetNumber.ToString(CultureInfo.InvariantCulture)
                + " from=" + fromDay.ToString(CultureInfo.InvariantCulture)
                + " next=" + contract.nextDeliveryDay.ToString(CultureInfo.InvariantCulture);
            var path = LoadLog.CeoLogPath(localAppData);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
        }

        private static bool EnsureItems(DeliveryContract contract, string businessType, bool paperBagOnly)
        {
            if (contract.items == null)
            {
                contract.items = new List<DeliveryContractItem>();
            }

            if (!DeliveryHelper.CanModifyContract(contract.nextDeliveryDay))
            {
                return true;
            }

            var changed = false;
            foreach (var name in Wholesaler.BridgeCatalog(businessType, paperBagOnly))
            {
                var have = false;
                foreach (var row in contract.items)
                {
                    if (row != null && row.itemName == name)
                    {
                        have = true;
                        break;
                    }
                }

                if (have)
                {
                    continue;
                }

                var opening = Wholesaler.Cover(name, currentDay: 1, nextDeliveryDay: 2, days: null);
                contract.items.Add(new DeliveryContractItem
                {
                    itemName = name,
                    amount = opening.Need > 0 ? opening.Need : 1,
                });
                changed = true;
            }

            if (changed)
            {
                SaveGameManager.MarkChange();
            }

            return true;
        }

        private static List<DeliveryContractItem> Items(string businessType, bool paperBagOnly)
        {
            var items = new List<DeliveryContractItem>();
            foreach (var name in Wholesaler.BridgeCatalog(businessType, paperBagOnly))
            {
                var opening = Wholesaler.Cover(name, currentDay: 1, nextDeliveryDay: 2, days: null);
                items.Add(new DeliveryContractItem
                {
                    itemName = name,
                    amount = opening.Need,
                });
            }

            return items;
        }

        private static bool Split(string place, out string street, out int number)
        {
            street = "";
            number = 0;
            if (string.IsNullOrEmpty(place))
            {
                return false;
            }

            var at = place.LastIndexOf(' ');
            if (at <= 0 || at >= place.Length - 1)
            {
                return false;
            }

            street = place.Substring(0, at);
            return int.TryParse(place.Substring(at + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
                && street.Length > 0
                && number > 0;
        }

        public static IReadOnlyList<DisplayLine> SellingLines()
        {
            var rows = new List<DisplayLine>();
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null || !building.RentedByPlayer || string.IsNullOrEmpty(building.businessTypeName))
                {
                    continue;
                }

                foreach (var item in Wholesaler.Catalog(building.businessTypeName))
                {
                    rows.Add(new DisplayLine(item, UnitsOnHand(building, item, sellingOnly: true)));
                }
            }

            return rows;
        }

        public static int StockDisplays(string? localAppData, int day)
        {
            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null || day <= 0)
            {
                return 0;
            }

            var moved = 0;
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null || !building.RentedByPlayer || building.itemInstances == null)
                {
                    continue;
                }

                foreach (var item in Wholesaler.Catalog(building.businessTypeName))
                {
                    foreach (var placed in building.itemInstances.Values)
                    {
                        if (!Sells(placed, item) || OnFixture(placed, item) > 0)
                        {
                            continue;
                        }

                        if (MoveOnto(localAppData, day, building, placed, item))
                        {
                            moved++;
                        }
                    }
                }
            }

            if (moved > 0)
            {
                SaveGameManager.MarkChange();
            }

            return moved;
        }

        private static bool Sells(ItemInstance? placed, string item)
        {
            if (placed == null || !string.IsNullOrEmpty(placed.parentId) || ItemTypeBridge.IsStorage(placed))
            {
                return false;
            }

            var sold = placed.playerItemPurchaserSettings == null
                ? ""
                : placed.playerItemPurchaserSettings.itemName;
            return sold == item;
        }

        private static int OnFixture(ItemInstance fixture, string item)
        {
            if (fixture.cargoInstances == null)
            {
                return 0;
            }

            var total = 0;
            foreach (var box in fixture.cargoInstances)
            {
                if (box == null)
                {
                    continue;
                }

                if (box.itemName == item)
                {
                    total += box.amount;
                }

                if (box.nestedCargoInstances == null)
                {
                    continue;
                }

                foreach (var nested in box.nestedCargoInstances)
                {
                    if (nested != null && nested.itemName == item)
                    {
                        total += nested.amount;
                    }
                }
            }

            return total;
        }

        private static bool MoveOnto(
            string? localAppData,
            int day,
            BuildingRegistration building,
            ItemInstance display,
            string item)
        {
            if (!Source(building, display, item, out var holder, out var box) || box == null)
            {
                return false;
            }

            var cap = FixtureCap(display, item);
            var move = box.amount < cap ? box.amount : cap;
            if (move <= 0)
            {
                return false;
            }

            try
            {
                var copy = box.Copy();
                copy.amount = move;
                if (!display.TryToAddToCargo(copy))
                {
                    return false;
                }

                holder.ReduceFromCargo(box, move);

                GameEvent.Invoke(GameIds.EventItemCargoChanged);
                if (!string.IsNullOrEmpty(localAppData))
                {
                    var path = LoadLog.CeoLogPath(localAppData);
                    var directory = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    LoadLog.AppendRaw(
                        path,
                        DisplayStock.Stocked(day, building.StreetName, building.StreetNumber, item, move)
                            + System.Environment.NewLine);
                }

                return true;
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "WholesalerBridge.MoveOnto.1", "");
                return false;
            }
        }

        private static int FixtureCap(ItemInstance fixture, string item)
        {
            var boxSize = StorageShelfBridge.BoxSize(item);
            var cached = fixture.ItemCached;
            if (cached == null || boxSize <= 0)
            {
                return 1;
            }

            var cap = (int)System.Math.Ceiling(boxSize * (double)cached.cargoCapacityMultiplier);
            return cap < 1 ? 1 : cap;
        }

        private static bool Source(
            BuildingRegistration building,
            ItemInstance display,
            string item,
            out ItemInstance holder,
            out CargoInstance? box)
        {
            holder = display;
            box = null;
            if (building.itemInstances == null)
            {
                return false;
            }

            if (FindSource(building, display, item, storageOnly: true, out holder, out box))
            {
                return true;
            }

            return FindSource(building, display, item, storageOnly: false, out holder, out box);
        }

        private static bool FindSource(
            BuildingRegistration building,
            ItemInstance display,
            string item,
            bool storageOnly,
            out ItemInstance holder,
            out CargoInstance? box)
        {
            holder = display;
            box = null;
            foreach (var placed in building.itemInstances.Values)
            {
                if (placed == null
                    || ReferenceEquals(placed, display)
                    || placed.cargoInstances == null
                    || Sells(placed, item)
                    || ItemTypeBridge.IsStorage(placed) != storageOnly)
                {
                    continue;
                }

                foreach (var cargo in placed.cargoInstances)
                {
                    if (cargo != null && cargo.itemName == item && cargo.amount > 0)
                    {
                        holder = placed;
                        box = cargo;
                        return true;
                    }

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

        private static int FlagshipStorageFloor(BuildingRegistration? building)
        {
            if (building == null
                || building.businessTypeName != RetailFlagship.Type)
            {
                return 0;
            }

            return RetailFlagship.StorageFloor(RetailFlagshipBridge.SizeOf(building));
        }
    }
}
