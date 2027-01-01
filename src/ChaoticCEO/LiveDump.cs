using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BigAmbitions.Items;
using Entities;
using Extensions;
using Vehicles.VehicleTypes;

namespace ChaoticCEO
{
    public static partial class LiveDump
    {
        public static string Dump(string localAppData)
        {
            var current = SaveGameManager.Current;
            var line = StatementDump.Write(
                localAppData,
                current == null ? 0 : current.Day,
                Days(current));
            RouteDump.Write(localAppData, Plans(current), Holds(current));
            return line;
        }

        private static IReadOnlyList<StoreHealth>? _playbookHealth;

        public static bool InCity()
        {
            return SaveGameManager.Current != null;
        }

        public static string BeginGame(string localAppData)
        {
            return BeginGame(localAppData, SaveGameManager.Current);
        }

        public static string BeginGame(string localAppData, object? save)
        {
            var opened = GameLog.Bind(localAppData, GameLog.Key(save));
            if (opened.Length == 0)
            {
                return "";
            }

            _loanScanned = false;
            _loanLogged = false;
            StorageShelfBridge.ResetSurvey();
            Stall.Clear();
            AgencyHireBridge.Reset();
            VehicleTierBridge.Reset();
            RemoteShelfBridge.Reset();
            CheckpointBridge.Reset();
            StockTraceBridge.Reset();
            FlagshipOpen.Reset();
            PaidSurvival.Reset();
            RetailSecurity.Reset();
            Win.Forget(LoadLog.CeoLogPath(localAppData));
            Telemetry.Forget(LoadLog.CeoLogPath(localAppData));
            WarehouseFill.Reset();
            VehicleTier.Reset();
            RegisterScale.Reset();
            CapacityBridge.Reset();
            IntroDismiss.Forget();
            SceneCache.Forget();
            HourClockOnce.Clear();
            HourClockLastDay = -1;
            HourClockLastHour = -1;
            StockTraceBridge.WriteManifest(localAppData, save);
            StockTraceBridge.LiveLoad(localAppData, save);
            return opened;
        }

        public static CityBoard Board()
        {
            var current = SaveGameManager.Current;
            return Roadshow.Compose(
                Days(current),
                Plans(current),
                Holds(current),
                Asks(current),
                Portfolio(current),
                Shut(current));
        }

        public static IReadOnlyList<BuildingAsk> Asks(GameInstance? current)
        {
            return Roadshow.Prices(SaleAsks(current), EstateAsks(current));
        }

        private static void ReadStores(GameInstance? current, List<GoodsNeed> needs, List<DailyUnits> burn)
        {
            if (current == null || current.BuildingRegistrations == null)
            {
                return;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                ReadStore(needs, burn, building);
            }
        }

        private static void ReadStore(List<GoodsNeed> needs, List<DailyUnits> burn, BuildingRegistration building)
        {
            if (building == null || string.IsNullOrEmpty(building.StreetName) || building.StreetNumber <= 0)
            {
                return;
            }

            var place = building.StreetName + " " + building.StreetNumber.ToString(CultureInfo.InvariantCulture);
            var items = new List<string>();
            if (building.retailPrices != null)
            {
                foreach (var price in building.retailPrices)
                {
                    if (price != null && !string.IsNullOrEmpty(price.itemName))
                    {
                        items.Add(price.itemName);
                    }
                }
            }

            var latest = new Supply.LatestSales();
            if (building.orderHistory != null)
            {
                foreach (var entry in building.orderHistory)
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

                        latest.Add(sale.itemName, entry.dayNumber, sale.amountSold);
                    }
                }
            }

            var ticks = latest.Ticks();

            var store = new StoreRecord(
                building.BusinessName,
                building.RentedByPlayer,
                building.BuildingOwnedByPlayer,
                building.businessOwnerRivalId,
                building.businessTypeName,
                place);
            Supply.FromBuilding(needs, burn, store, items, ticks, BusinessTypeBridge.Products(building.businessTypeName));
        }

        public static void HoldNeeds(NeedsWatch watch, string localAppData)
        {
            var current = SaveGameManager.Current;
            if (watch == null || current == null || current.gameVariables == null)
            {
                return;
            }

            var now = new PlayerNeeds(
                current.Energy,
                current.Hunger,
                current.Happiness,
                current.gameVariables.disableEnergy,
                current.gameVariables.disableHappiness);
            var held = ProductionHolds.TickNeeds(watch, localAppData, current, current.Day, now);
            if (held == null)
            {
                return;
            }

            current.gameVariables.disableEnergy = held.EnergyOff;
            current.gameVariables.disableHappiness = held.HappinessOff;
            current.Energy = held.Energy;
            current.Hunger = held.Hunger;
            current.Happiness = held.Happiness;
        }

        public static void FillSlots(SlotWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            if (TryFillOwnedWarehouse(localAppData, current))
            {
                return;
            }

            watch.Tick(
                localAppData,
                current,
                current.Day,
                GameApi.Live(),
                Garage(current),
                Drivers(current));
        }

        private static bool TryFillOwnedWarehouse(string localAppData, GameInstance current)
        {
            var filledAny = false;
            foreach (var warehouse in OwnedWarehouses(current))
            {
                if (FillOneWarehouse(localAppData, current, warehouse))
                {
                    filledAny = true;
                }
            }

            var factory = FindOwnedFactory(current) as Warehouse;
            if (factory != null && FillOneFactory(localAppData, current, factory))
            {
                filledAny = true;
            }

            return filledAny;
        }

        private static bool FillOneFactory(
            string localAppData,
            GameInstance current,
            Warehouse factory)
        {
            var fitted = FactoryFitBridge.Fitted(factory);
            var slotFilled = factory.vehicleSlots != null
                && factory.vehicleSlots.Count > 0
                && factory.vehicleSlots[0] != null
                && !string.IsNullOrEmpty(factory.vehicleSlots[0].vehicleInstanceId);
            if (!FactoryConnect.ShouldFillTruck(fitted, slotFilled)
                && !fitted)
            {
                return false;
            }

            return FillOneWarehouse(localAppData, current, factory, fitted);
        }

        private static bool FillOneWarehouse(
            string localAppData,
            GameInstance current,
            Warehouse warehouse)
        {
            var size = WarehouseFitBridge.SizeOf(warehouse);
            var pallets = WarehouseFitBridge.CountPallets(warehouse);
            return FillOneWarehouse(
                localAppData,
                current,
                warehouse,
                WarehouseFit.Fitted(size, pallets));
        }

        private static bool FillOneWarehouse(
            string localAppData,
            GameInstance current,
            Warehouse warehouse,
            bool fitted)
        {
            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            VehicleTierBridge.Hire(localAppData, warehouse, fitted);
            VehicleTierBridge.Upgrade(localAppData, current, warehouse, cash, reserve);
            cash = ToMoney(current.Money);
            if (!WarehouseFillBridge.Live(
                current,
                warehouse,
                fitted,
                cash,
                reserve,
                out _,
                out var reason)
                && !string.IsNullOrEmpty(reason)
                && reason != "unfitted")
            {
                WarehouseFill.Miss(localAppData, current.Day, reason);
            }

            VehicleTierBridge.Seat(localAppData, current, warehouse);
            VehicleTierBridge.RepairMorning(localAppData, current, warehouse);

            var key = WarehouseFill.Key(
                warehouse.BusinessName,
                warehouse.StreetName,
                warehouse.StreetNumber);
            if (warehouse.vehicleSlots != null)
            {
                var index = 1;
                foreach (var slot in warehouse.vehicleSlots)
                {
                    if (slot != null && !string.IsNullOrEmpty(slot.vehicleInstanceId))
                    {
                        WarehouseFill.Record(
                            localAppData,
                            current.Day,
                            key,
                            index,
                            slot.employeeDriverId ?? "");
                    }

                    index++;
                }
            }

            return true;
        }

        public static void ConnectStores(ConnectWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            var needs = new List<GoodsNeed>();
            var sales = new List<DailyUnits>();
            QueueBeforeSupply(current);
            ReadProjected(current, needs, sales);
            var profits = ConnectBridge.Profits(current);
            var holds = Holds(current);
            var plans = Plans(current);
            // Story 10.5f.4. Live AddDestination, Smart Delivery targets, and RefillDays wholesaler drop.
            var fridges = ReadFridges(current);
            var links = StoreConnect.Connect(GameApi.Live(), plans, holds, needs, sales, profits, fridges);
            links = MergeJewelryRetail(current, links, holds, needs, sales);
            EdgeDiff.Memory.ClearGates();
            links = RebalanceTypedHubs(current, links, holds, sales, plans, fridges);
            RefreshSpokes(localAppData, current, needs, sales, links);
            ConnectBridge.Live(localAppData, current, links);
            var drops = ShortFeedDrops(current, holds, sales);
            var paused = ConnectBridge.DropFeeds(current, drops, localAppData);
            LogPausedFeeds(localAppData, current.Day, paused);
            if (paused.Count > 0)
            {
                plans = Plans(current);
            }

            ConnectBridge.SettleAfterDrop(current, localAppData);
            plans = Plans(current);
            RouteDump.Write(localAppData, plans, Holds(current));

            RestoreGymDrinks(localAppData, current, holds, sales);
            RestoreFlagshipBags(localAppData, current, Holds(current), sales);
            watch.Tick(
                localAppData,
                current,
                current.Day,
                GameApi.Live(),
                plans,
                holds,
                needs,
                sales,
                profits,
                links);
        }

        public static void AssignPlans(PlanWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            // Story 10.5f.2. Live plan create and assign. Destinations write on ConnectStores.
            _ = watch;
            LogisticsStaffBridge.AssignLive(localAppData, current);
            FactoryConnectBridge.AssignLive(localAppData, current);
        }

        private static IReadOnlyList<StoreLink> MergeJewelryRetail(
            GameInstance current,
            IReadOnlyList<StoreLink> links,
            IReadOnlyList<WarehouseHold> holds,
            IReadOnlyList<GoodsNeed> needs,
            IReadOnlyList<DailyUnits> sales)
        {
            var jewelryStores = new List<string>();
            if (current.BuildingRegistrations != null)
            {
                foreach (var building in current.BuildingRegistrations)
                {
                    var registration = building as BuildingRegistration;
                    if (registration == null
                        || !registration.RentedByPlayer
                        || registration.businessTypeName != BusinessTypes.JewelryStore
                        || string.IsNullOrEmpty(registration.StreetName)
                        || registration.StreetNumber <= 0)
                    {
                        continue;
                    }

                    jewelryStores.Add(
                        registration.StreetName + " " + registration.StreetNumber.ToString(CultureInfo.InvariantCulture));
                }
            }

            var extra = FactoryConnect.RetailLinks(GameApi.Live(), holds, needs, sales, jewelryStores);
            if (extra.Count == 0)
            {
                return links;
            }

            var merged = new List<StoreLink>();
            if (links != null)
            {
                foreach (var link in links)
                {
                    if (link != null)
                    {
                        merged.Add(link);
                    }
                }
            }

            foreach (var link in extra)
            {
                if (link == null)
                {
                    continue;
                }

                var seen = false;
                foreach (var have in merged)
                {
                    if (have.Store == link.Store && have.Item == link.Item)
                    {
                        seen = true;
                        break;
                    }
                }

                if (!seen)
                {
                    merged.Add(link);
                }
            }

            return merged;
        }

        private static bool PricingPlan(GameInstance current)
        {
            return current.pricingManagerPlans != null && current.pricingManagerPlans.Count > 0;
        }

        private static List<HqSeat> Seats(GameInstance current)
        {
            var seats = new List<HqSeat>();
            if (current.logisticsManagerPlans != null)
            {
                foreach (var plan in current.logisticsManagerPlans)
                {
                    AddSeat(seats, "logistics", plan == null ? "" : plan.assignedEmployeeId);
                }
            }

            if (current.hrManagerPlans != null)
            {
                foreach (var plan in current.hrManagerPlans)
                {
                    AddSeat(seats, "hr", plan == null ? "" : plan.assignedEmployeeId);
                }
            }

            if (current.headhunterPlans != null)
            {
                foreach (var plan in current.headhunterPlans)
                {
                    AddSeat(seats, "headhunter", plan == null ? "" : plan.assignedEmployeeId);
                }
            }

            if (current.importPartnerships != null)
            {
                foreach (var partnership in current.importPartnerships)
                {
                    AddSeat(seats, "purchasing", partnership == null ? "" : partnership.employeeInstanceId);
                }
            }

            return seats;
        }

        private static void AddSeat(List<HqSeat> seats, string role, string? employee)
        {
            var id = employee ?? "";
            seats.Add(new HqSeat(role, id.Length > 0, id));
        }

        private static List<HiredHand> Hired(GameInstance current)
        {
            var hired = new List<HiredHand>();
            if (current.EmployeeInstances == null)
            {
                return hired;
            }

            var skills = new[]
            {
                HqPlans.LogisticsSkill,
                HqPlans.HrSkill,
                HqPlans.PurchasingSkill,
                HqPlans.HeadhunterSkill,
            };
            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null || string.IsNullOrEmpty(employee.id))
                {
                    continue;
                }

                foreach (var skill in skills)
                {
                    if (employee.HasSkill(skill))
                    {
                        hired.Add(new HiredHand(employee.id, skill, employee.IsCandidate));
                    }
                }
            }

            return hired;
        }

        public static void RestockWarehouses(RestockWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            var needs = new List<GoodsNeed>();
            var sales = new List<DailyUnits>();
            ReadProjected(current, needs, sales);
            var shelves = new Dictionary<string, int>();
            var holds = Holds(current, shelves);
            var plans = Plans(current);
            KeepImportRestock(current, ref holds, shelves, ref plans);
            var ordered = OrderedWarehouses(current, holds);
            var arranged = Restock.Arrange(holds, shelves);
            var demanded = Restock.WithBurn(arranged.Homes, plans, sales, ordered);
            var seeded = Restock.SeedOpening(demanded, needs);
            // Truck loads are not read yet. Overflow only trips on ordered-and-short until that read exists.
            var overflow = Restock.Overflow(seeded, null);
            RestockBridge.Live(localAppData, current, overflow.Homes, sales, needs);
            LogPaperBagState(localAppData, current, "restock");
            StockTraceBridge.Live(localAppData, current, "restock");
            var displays = DisplayStock.Morning(current.Day, WholesalerBridge.SellingLines());
            watch.Tick(
                localAppData,
                current,
                current.Day,
                GameApi.Live(),
                overflow.Homes,
                arranged.Drains,
                overflow.Claims,
                displays.Ordered);
        }

        public static AutopilotDay RunAutopilot(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return AutopilotDay.Skipped("");
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return AutopilotDay.Skipped("");
            }

            var world = AuditWorldFrom(current);
            var guard = Guard(current);
            var wealth = Helpers.PlayerHelper.GetPersonalWealth();
            StoreHealth.ResetIfNewSave(current);
            var ownedHealth = OwnedStoreHealth(current);
            _playbookHealth = ownedHealth;
            try
            {
                StoreHealth.RecordMany(localAppData, ownedHealth);
                foreach (var row in ownedHealth)
                {
                    Saga.After(localAppData, StoreHealth.Line(row), current.Day);
                    if (Autopilot.Enabled)
                    {
                        Stall.Track(localAppData, row, current.Day, current.Hour);
                    }
                }

                var day = WinRun.Day(
                    localAppData,
                    current.Day,
                    ToMoney(wealth.CurrentWealth),
                    GameApi.Live(),
                    world,
                    guard,
                    heal => LiveHeal(localAppData, heal),
                    NextPlaybook(localAppData),
                    TimeAdvanceBridge.Read(),
                    HudLine(),
                    Health.Latest(localAppData),
                    timeBridge: TimeAdvanceBridge.Defer,
                    actionBridge: (step, call) => ExecutePlaybook(localAppData, step, call),
                    checkpoints: CheckpointWorldFrom(current, ownedHealth));
                CheckpointBridge.ExecuteDue(localAppData, day.Checkpoints);
                if (HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun))
                {
                    TryAdvanceHq(localAppData);
                    TryAdvanceWarehouse(localAppData);
                    TryAdvanceFactory(localAppData);
                }

                return day.Loop;
            }
            finally
            {
                _playbookHealth = null;
            }
        }

        public static string? TryAdvanceHq(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun))
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || current.BuildingRegistrations == null)
            {
                return null;
            }

            BuildingRegistration? hq = null;
            foreach (var reg in current.BuildingRegistrations)
            {
                if (reg != null
                    && reg.RentedByPlayer
                    && reg.businessTypeName == BusinessTypes.Headquarters)
                {
                    hq = reg;
                    break;
                }
            }

            var ownedHealth = OwnedStoreHealth(current);
            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            var basicHrDone = CourseBridge.HasDiploma("basic-hr");
            var stage2 = HqGate.StageTwoReady(ownedHealth, basicHrDone, cash, reserve);
            var hqCourseDone = CourseBridge.HasDiploma("headquarters");
            var hqFitted = hq != null && HqGate.BlueprintFitted(StoreOpsBridge.HasItems(hq));
            var action = HqGate.NextAction(stage2, hq != null, hqCourseDone, hqFitted);
            if (action == HqAction.None)
            {
                return TryOfficeBusinesses(localAppData);
            }

            if (action == HqAction.TakeCourse)
            {
                HqGate.Record(localAppData, "hq.stage2", current.Day, "", 0);
                return ReleaseCourse(
                    localAppData,
                    current,
                    "",
                    0,
                    "headquarters",
                    HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
            }

            if (action == HqAction.RentHq)
            {
                var sites = SiteCandidates(current, BusinessTypes.Headquarters);
                var pick = HqGate.PickOfficeLot(sites, cash, reserve);
                if (!pick.Chosen)
                {
                    var reason = sites.Count == 0 ? "no-lot" : "cash";
                    return HqGate.Miss(localAppData, current.Day, reason);
                }

                var rent = new BuildingRent(pick.Street, pick.Number, true, "BuildingHelper.RentBuilding");
                if (!RentBridge.Live(rent))
                {
                    return HqGate.Miss(localAppData, current.Day, "rent");
                }

                var reg = FindRented(current, pick.Street, pick.Number);
                if (reg != null)
                {
                    reg.businessTypeName = BusinessTypes.Headquarters;
                }

                return HqGate.Record(localAppData, "hq.rented", current.Day, pick.Street, pick.Number);
            }

            if (action == HqAction.FitOutHq && hq != null)
            {
                var chosen = Starter.Choose(
                    StarterBridge.Offers(hq),
                    alreadyOpen: false,
                    GameApi.Live(),
                    BusinessTypes.Headquarters);
                if (!Starter.Hold(chosen)
                    && StarterBridge.Live(hq, chosen, entered: false, insideReady: false))
                {
                    return HqGate.Record(localAppData, "hq.fitted", current.Day, hq.StreetName ?? "", hq.StreetNumber);
                }

                // No BusinessLayouts/Headquarters blueprint. The game ships
                // InteriorDesigns/Office/*/Headquarters (Modern, Classic, Competitive).
                if (HrStaffBridge.PlaceInterior(hq))
                {
                    return HqGate.Record(localAppData, "hq.fitted", current.Day, hq.StreetName ?? "", hq.StreetNumber);
                }

                return HqGate.Miss(localAppData, current.Day, "no-layout");
            }

            return null;
        }

        public static string? TryAdvanceWarehouse(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData)
                || !HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun))
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || current.BuildingRegistrations == null)
            {
                return null;
            }

            if (!WarehouseRent.Ready(TimeAdvanceBridge.SceneSettled(), TimeAdvanceBridge.TopBarReady()))
            {
                return null;
            }

            if (!WarehouseRent.AfterOfficeCheckpoint(
                CheckpointBridge.OfficeCheckpointReady(current.SaveGameName)))
            {
                return null;
            }

            var warehouseOwned = WarehouseOwned(current);
            if (!WarehouseRent.NeedHealthScan(warehouseOwned))
            {
                var ownedFit = TryFitOwnedWarehouse(localAppData, current);
                var hubs = TryAdvanceTypedHubs(localAppData, current);
                var flagship = TryAdvanceRetailFlagship(localAppData, current);
                var security = TryAdvanceRetailSecurity(localAppData, current);
                var flagshipOpen = FlagshipOpenBridge.Live(localAppData, current);
                var registers = TryAdvanceRegisterScale(localAppData, current);
                var factory = TryAdvanceFactory(localAppData);
                return factory ?? registers ?? flagshipOpen ?? security ?? flagship ?? hubs ?? ownedFit;
            }

            var ownedLots = OwnedLots(current);
            var gymCount = Where.GymCount(ownedLots);
            var hqFitted = HeadquartersFitted(current);
            var diplomaDone = CourseBridge.HasDiploma(OfficeLeap.DiplomaSlug);
            var lawOwned = OfficeLeap.LawFirmCount(ownedLots) > 0;

            var lawReady = LawFirmReady(current, OwnedStoreHealth(current));
            if (!WarehouseRent.ShouldRent(
                gymCount,
                hqFitted,
                diplomaDone,
                lawOwned,
                lawReady,
                warehouseOwned))
            {
                return null;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            var lots = WarehouseLots(current);
            var pick = WarehouseRent.Pick(lots, cash, reserve);
            if (!pick.Chosen)
            {
                return WarehouseRent.Miss(localAppData, current.Day, pick.Reason);
            }

            var rent = new BuildingRent(pick.Street, pick.Number, true, "BuildingHelper.RentBuilding");
            if (!RentBridge.Live(rent))
            {
                return WarehouseRent.Miss(localAppData, current.Day, "rent");
            }

            var reg = FindRented(current, pick.Street, pick.Number);
            if (reg != null)
            {
                reg.businessTypeName = BusinessTypes.Warehouse;
                ApplyWantedName(localAppData, current.Day, reg);
            }

            var rented = WarehouseRent.Record(
                localAppData,
                current.Day,
                pick.Street,
                pick.Number,
                pick.Size,
                pick.Bays);
            var fitted = TryFitOwnedWarehouse(localAppData, current);
            var factoryAfterWarehouse = TryAdvanceFactory(localAppData);
            return factoryAfterWarehouse ?? fitted ?? rented;
        }

        public static string? TryAdvanceFactory(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData)
                || !HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun))
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || current.BuildingRegistrations == null)
            {
                return null;
            }

            if (!FactoryRent.Ready(TimeAdvanceBridge.SceneSettled(), TimeAdvanceBridge.TopBarReady()))
            {
                return null;
            }

            if (!FactoryRent.AfterRetailCheckpoint(
                CheckpointBridge.RetailCheckpointReady(current.SaveGameName)))
            {
                return null;
            }

            var ownedHealth = OwnedStoreHealth(current);
            var world = CheckpointWorldFrom(current, ownedHealth);
            var phaseD = FactoryRent.PhaseDReady(
                world.WarehouseReady,
                world.ImporterBound,
                world.RetailFlagshipReady);
            var diplomaDone = CourseBridge.HasDiploma(SchoolCatalog.FactoryCourseSlug);
            if (FactoryRent.NeedsDiploma(phaseD, diplomaDone))
            {
                return TryProductManufacturing(localAppData);
            }

            var factoryOwned = FactoryOwned(current);
            if (factoryOwned)
            {
                return TryFitOwnedFactory(localAppData, current);
            }

            if (!FactoryRent.ShouldRent(phaseD, diplomaDone, factoryOwned))
            {
                return null;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            var lots = WarehouseLots(current);
            var pick = FactoryRent.Pick(lots, cash, reserve);
            if (!pick.Chosen)
            {
                return FactoryRent.Miss(localAppData, current.Day, pick.Reason);
            }

            var rent = new BuildingRent(pick.Street, pick.Number, true, "BuildingHelper.RentBuilding");
            if (!RentBridge.Live(rent))
            {
                return FactoryRent.Miss(localAppData, current.Day, "rent");
            }

            var reg = FindRented(current, pick.Street, pick.Number);
            if (reg != null)
            {
                // StartBusinessUI.SetUpBusiness writes ba:businesstype_factory after ProductManufacturing.
                reg.businessTypeName = BusinessTypes.Factory;
                ApplyWantedName(localAppData, current.Day, reg);
            }

            var rented = FactoryRent.Record(
                localAppData,
                current.Day,
                pick.Street,
                pick.Number,
                pick.Size,
                pick.Bays);
            var fitted = TryFitOwnedFactory(localAppData, current);
            return fitted ?? rented;
        }

        private static string? TryFitOwnedFactory(string localAppData, GameInstance current)
        {
            var factory = FindOwnedFactory(current);
            if (factory == null)
            {
                return null;
            }

            var size = FactoryFitBridge.SizeOf(factory);
            FactoryFitBridge.CountForFit(factory, out var pallets, out var jewelry, out var expensive);
            if (!FactoryFit.ShouldFit(factoryOwned: true, size, pallets, jewelry, expensive)
                && FactoryFitBridge.Fitted(factory))
            {
                FactoryFitBridge.EnsureRaw(localAppData, current, factory);
                var producedLine = FactoryStaffBridge.Live(localAppData, current, factory);
                var hubLine = TryAdvanceFactoryConnect(localAppData, current);
                return hubLine ?? producedLine;
            }

            if (!FactoryFit.ShouldFit(factoryOwned: true, size, pallets, jewelry, expensive))
            {
                return null;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            if (!FactoryFitBridge.Live(factory, cash, reserve, out pallets, out jewelry, out var reason))
            {
                return FactoryFit.Miss(localAppData, current.Day, reason);
            }

            FactoryFitBridge.EnsureRaw(localAppData, current, factory);
            var fitted = FactoryFit.Record(
                localAppData,
                current.Day,
                factory.StreetName ?? "",
                factory.StreetNumber,
                size,
                pallets,
                jewelry);
            var staffLine = FactoryStaffBridge.Live(localAppData, current, factory);
            var connectLine = TryAdvanceFactoryConnect(localAppData, current);
            return connectLine ?? staffLine ?? fitted;
        }

        private static string? TryAdvanceFactoryConnect(string localAppData, GameInstance current)
        {
            if (!FactoryConnectBridge.FactoryProduced(current))
            {
                return null;
            }

            var hub = FactoryConnectBridge.FindJewelryHub(current);
            if (hub == null)
            {
                return null;
            }

            var flagship = TryAdvanceJewelryFlagship(localAppData, current);
            FactoryConnectBridge.AssignLive(localAppData, current);
            return flagship;
        }

        private static string? TryAdvanceJewelryFlagship(string localAppData, GameInstance current)
        {
            var hubOwned = FactoryConnectBridge.FindJewelryHub(current) != null;
            var ownedStore = FactoryConnectBridge.FindJewelryFlagship(current);
            var count = ownedStore == null ? 0 : 1;
            if (!JewelryFlagship.ShouldRent(hubOwned, count))
            {
                return FitOwnedJewelryFlagship(localAppData, current);
            }

            var fitted = FitOwnedJewelryFlagship(localAppData, current);
            if (fitted != null)
            {
                return fitted;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            var stampDue = JewelryFlagshipBridge.CompetitivePrice();
            var finishDue = JewelryFlagshipBridge.FinishPrice();
            var lots = JewelryLots(current);
            var owned = OwnedLots(current);
            var pick = JewelryFlagship.Pick(lots, owned, cash, reserve, stampDue, finishDue);
            if (!pick.Chosen)
            {
                var need = JewelryFlagship.Need(
                    JewelryFlagship.CheapestLegalLotCost(lots, owned),
                    stampDue,
                    finishDue);
                if (pick.Reason == "cash")
                {
                    CapitalQueueBridge.NoteHold(localAppData, current, cash, reserve);
                }

                return RetailFlagship.MissEvidence(
                    localAppData,
                    current.Day,
                    pick.Reason,
                    need,
                    stampDue,
                    cash - reserve);
            }

            var rent = new BuildingRent(pick.Street, pick.Number, true, "BuildingHelper.RentBuilding");
            if (!RentBridge.Live(rent))
            {
                return RetailFlagship.Miss(localAppData, current.Day, "rent");
            }

            var reg = FindRented(current, pick.Street, pick.Number);
            if (reg != null)
            {
                reg.businessTypeName = JewelryFlagship.Type;
                reg.temporarilyClosed = true;
                ApplyWantedName(localAppData, current.Day, reg);
            }

            var rented = JewelryFlagshipBridge.RecordRent(
                localAppData,
                current.Day,
                pick.Street,
                pick.Number,
                pick.Size,
                pick.Neighborhood);
            var stamp = FitOwnedJewelryFlagship(localAppData, current);
            return stamp ?? rented;
        }

        private static string? FitOwnedJewelryFlagship(string localAppData, GameInstance current)
        {
            var store = FactoryConnectBridge.FindJewelryFlagship(current);
            if (store == null)
            {
                return null;
            }

            var size = RetailFlagshipBridge.SizeOf(store);
            var storage = RetailFlagshipBridge.CountStorage(store);
            var interior = RetailFlagshipBridge.Score(store);
            if (!RetailFlagship.ShouldFit(owned: true, size, storage, interior))
            {
                store.temporarilyClosed = false;
                SeedJewelryPrices(localAppData, current, store);
                return null;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            if (!JewelryFlagshipBridge.Live(store, cash, reserve, out storage, out interior, out var reason))
            {
                CapitalQueueBridge.NoteHold(localAppData, current, cash, reserve);
                var stampDue = JewelryFlagshipBridge.CompetitivePrice();
                var finishDue = JewelryFlagshipBridge.FinishPrice();
                return RetailFlagship.MissEvidence(
                    localAppData,
                    current.Day,
                    reason,
                    JewelryFlagship.Need(0m, stampDue, finishDue),
                    stampDue,
                    cash - reserve);
            }

            store.temporarilyClosed = false;
            SeedJewelryPrices(localAppData, current, store);
            return RetailFlagship.RecordFit(
                localAppData,
                current.Day,
                store.StreetName ?? "",
                store.StreetNumber,
                size,
                JewelryFlagship.Design,
                storage,
                interior);
        }

        private static void SeedJewelryPrices(
            string localAppData,
            GameInstance current,
            BuildingRegistration store)
        {
            foreach (var item in FactoryConnect.JewelryCatalog())
            {
                var currentPrice = CoverPrice(store, item);
                if (!FactoryConnect.ShouldSeedPrice(item, currentPrice))
                {
                    continue;
                }

                var market = MarketPriceBridge.District(item, store.Neighborhood);
                if (market <= 0m)
                {
                    continue;
                }

                var quote = new PricePick(
                    item,
                    decimal.Round(market * FluidPricing.SeedFactor, 2, MidpointRounding.AwayFromZero),
                    true);
                if (!quote.Chosen || quote.Price <= 0m)
                {
                    continue;
                }

                BillBridge.Live(store, quote);
                Modes.Record(localAppData, quote, current.Day);
            }
        }

        public static string? TryProductManufacturing(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !CourseRun.IsSchoolOpen(current.Hour))
            {
                return null;
            }

            if (!FactoryRent.AfterRetailCheckpoint(
                CheckpointBridge.RetailCheckpointReady(current.SaveGameName)))
            {
                return null;
            }

            var ownedHealth = OwnedStoreHealth(current);
            var world = CheckpointWorldFrom(current, ownedHealth);
            var phaseD = FactoryRent.PhaseDReady(
                world.WarehouseReady,
                world.ImporterBound,
                world.RetailFlagshipReady);
            var diplomaDone = CourseBridge.HasDiploma(SchoolCatalog.FactoryCourseSlug);
            if (!FactoryRent.NeedsDiploma(phaseD, diplomaDone))
            {
                return null;
            }

            return ReleaseCourse(
                localAppData,
                current,
                "",
                0,
                SchoolCatalog.FactoryCourseSlug,
                HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
        }

        private static string? TryFitOwnedWarehouse(string localAppData, GameInstance current)
        {
            string? last = null;
            foreach (var warehouse in OwnedWarehouses(current))
            {
                var fitted = FitOneWarehouse(localAppData, current, warehouse);
                if (fitted != null)
                {
                    last = fitted;
                }
            }

            return last;
        }

        private static string? FitOneWarehouse(
            string localAppData,
            GameInstance current,
            BuildingRegistration warehouse)
        {
            var size = WarehouseFitBridge.SizeOf(warehouse);
            var pallets = WarehouseFitBridge.CountPallets(warehouse);
            var needsPad = WarehouseFitBridge.NeedsPad(warehouse);
            if (!WarehouseFit.ShouldFit(warehouseOwned: true, size, pallets)
                && !(WarehouseFit.Fitted(size, pallets) && needsPad))
            {
                return null;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            if (!WarehouseFitBridge.Live(warehouse, cash, reserve, out pallets, out var reason))
            {
                return WarehouseFit.Miss(localAppData, current.Day, reason);
            }

            return WarehouseFit.Record(
                localAppData,
                current.Day,
                warehouse.StreetName ?? "",
                warehouse.StreetNumber,
                size,
                WarehouseFit.Design,
                pallets);
        }

        private static string? TryAdvanceTypedHubs(string localAppData, GameInstance current)
        {
            if (!TypedHub.Stage3Ready(HasSuppliedStores(current)))
            {
                return null;
            }

            var importHub = FindOwnedWarehouse(current);
            if (importHub == null)
            {
                return null;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            var lots = WarehouseLots(current);
            foreach (var type in OwnedGoodsTypes(current))
            {
                var typed = FindTypedHub(current, type);
                var typeHasHub = typed != null;
                var stopsUsed = typeHasHub ? CountPlanStops(current, typed!) : CountOwnedType(current, type);
                var maxStops = TypedHub.MaxStops(TypedHub.FreightBaseStops, 100f);
                if (!TypedHub.ShouldSpawnTyped(
                    warehouseSupplied: true,
                    type,
                    typeHasHub,
                    stopsUsed,
                    maxStops))
                {
                    continue;
                }

                var stampDue = WarehouseFitBridge.IndustrialPrice("H1");
                var truckDue = WarehouseFill.Cost(
                    VehicleTier.DashPrice,
                    WarehouseFillBridge.DeliveryFee());
                var hubDue = stampDue + truckDue;
                if (!CapitalQueueBridge.Allow(
                    current,
                    cash,
                    reserve,
                    hubDue,
                    CapitalQueue.Bottleneck))
                {
                    CapitalQueueBridge.NoteHold(localAppData, current, cash, reserve);
                    return TypedHub.Miss(localAppData, current.Day, "cash");
                }

                var pick = TypedHub.PickTyped(lots, cash, reserve, stampDue, truckDue);
                if (pick.Chosen)
                {
                    stampDue = WarehouseFitBridge.IndustrialPrice(pick.Size);
                    var sized = TypedHub.PickTyped(lots, cash, reserve, stampDue, truckDue);
                    if (!sized.Chosen
                        || sized.Street != pick.Street
                        || sized.Number != pick.Number)
                    {
                        pick = sized.Chosen
                            ? sized
                            : WarehouseRentPick.None(sized.Reason.Length > 0 ? sized.Reason : "cash");
                    }
                }

                if (!pick.Chosen)
                {
                    return TypedHub.Miss(localAppData, current.Day, pick.Reason);
                }

                var rent = new BuildingRent(pick.Street, pick.Number, true, "BuildingHelper.RentBuilding");
                if (!RentBridge.Live(rent))
                {
                    return TypedHub.Miss(localAppData, current.Day, "rent");
                }

                var reg = FindRented(current, pick.Street, pick.Number);
                if (reg != null)
                {
                    reg.businessTypeName = BusinessTypes.Warehouse;
                    reg.BusinessName = TypedHub.HubName(
                        type,
                        reg.Neighborhood,
                        reg.StreetName,
                        reg.StreetNumber);
                    Starter.RecordName(
                        localAppData,
                        current.Day,
                        reg.StreetName,
                        reg.StreetNumber,
                        reg.BusinessName);
                }

                return TypedHub.Record(
                    localAppData,
                    current.Day,
                    pick.Street,
                    pick.Number,
                    pick.Size,
                    pick.Bays);
            }

            return null;
        }

        private static string? TryAdvanceRetailFlagship(string localAppData, GameInstance current)
        {
            var diploma = CourseBridge.HasDiploma("headquarters");
            var hubTyped = HubTypedReady(current);
            var owned = OwnedLots(current);
            var flagships = CountFlagships(current);
            if (!RetailFlagship.ShouldRent(hubTyped, diploma, flagships))
            {
                return FitOwnedFlagships(localAppData, current);
            }

            var fitted = FitOwnedFlagships(localAppData, current);
            if (fitted != null)
            {
                return fitted;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            var stampDue = RetailFlagshipBridge.CompetitivePrice();
            var finishDue = RetailFlagshipBridge.FinishPrice();
            var pick = RetailFlagship.Pick(RetailLots(current), owned, cash, reserve, stampDue, finishDue);
            if (!pick.Chosen)
            {
                if (flagships > 0)
                {
                    return null;
                }

                return RetailFlagship.Miss(localAppData, current.Day, pick.Reason);
            }

            var rent = new BuildingRent(pick.Street, pick.Number, true, "BuildingHelper.RentBuilding");
            if (!RentBridge.Live(rent))
            {
                return RetailFlagship.Miss(localAppData, current.Day, "rent");
            }

            var reg = FindRented(current, pick.Street, pick.Number);
            if (reg != null)
            {
                reg.businessTypeName = RetailFlagship.Type;
                reg.temporarilyClosed = true;
                ApplyWantedName(localAppData, current.Day, reg);
            }

            var rented = RetailFlagship.RecordRent(
                localAppData,
                current.Day,
                pick.Street,
                pick.Number,
                pick.Size,
                pick.Neighborhood,
                RetailFlagship.Type);
            var stamp = FitOwnedFlagships(localAppData, current);
            return stamp ?? rented;
        }

        private static string? TryAdvanceRetailSecurity(string localAppData, GameInstance current)
        {
            return RetailSecurityBridge.Live(localAppData, current, ReadStage(current));
        }

        public static string? TryFlagshipOpen(string localAppData)
        {
            var current = SaveGameManager.Current;
            if (current != null
                && current.Hour != FlagshipOpen.StartHour
                && !string.IsNullOrEmpty(localAppData)
                && !Autopilot.DryRun
                && InCity())
            {
                FlagshipOpenBridge.RetryCashiers(localAppData, current);
            }

            if (current != null
                && FlagshipOpen.SkipBizCover(
                    current.Hour,
                    FlagshipOpen.AlreadyLatched(localAppData, current.Day)))
            {
                return null;
            }

            return TryFlagshipOpen(localAppData, current == null ? -1 : current.Hour);
        }

        public static string? TryFlagshipOpen(string localAppData, int hour)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity() || Autopilot.DryRun)
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return null;
            }

            var latchHour = FlagshipOpen.LatchHour(current.Hour, hour);
            var line = FlagshipOpenBridge.Live(localAppData, current, latchHour);
            if (FlagshipOpen.MayLatch(latchHour, FlagshipOpen.StartHour))
            {
                BridgeAfterTruck(localAppData, current);
                LogPaperBagState(localAppData, current, "open");
                StockTraceBridge.Live(localAppData, current, "open", latchHour);
            }

            return line;
        }

        private static readonly HashSet<string> HourClockOnce = new HashSet<string>();

        private static int HourClockLastDay = -1;

        private static int HourClockLastHour = -1;

        public static void TryHourClock(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity() || Autopilot.DryRun)
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current == null || current.Day <= 0)
            {
                return;
            }

            WatchDemand(localAppData, current);
            if (current.Day != HourClockLastDay)
            {
                HourClockLastDay = current.Day;
                HourClockLastHour = -1;
            }

            var due = FlagshipOpen.ClockCatchHours(HourClockLastHour, current.Hour);
            HourClockLastHour = current.Hour;
            if (due.Count == 0)
            {
                return;
            }

            var pendingWhen = new List<string>();
            var pendingHour = new List<int>();
            foreach (var hour in due)
            {
                var stamp = current.Day.ToString(CultureInfo.InvariantCulture)
                    + "\n"
                    + hour.ToString(CultureInfo.InvariantCulture);
                if (!HourClockOnce.Add(stamp))
                {
                    continue;
                }

                foreach (var phase in FlagshipOpen.ClockPhases(hour))
                {
                    if (phase == "truck")
                    {
                        DailyCost.Record(localAppData, TruckLoad.Line(current.Day, ReadGarageCargo(current)));
                        pendingWhen.Add("truck");
                        pendingHour.Add(2);
                    }
                    else if (phase == "import")
                    {
                        StockTraceBridge.NoteImportSkus(localAppData, current);
                        pendingWhen.Add("import");
                        pendingHour.Add(8);
                    }
                    else if (phase == "open")
                    {
                        pendingWhen.Add("open");
                        pendingHour.Add(8);
                    }
                    else if (phase == "close")
                    {
                        pendingWhen.Add("close");
                        pendingHour.Add(22);
                    }
                }
            }

            if (pendingWhen.Count > 0)
            {
                StockTraceBridge.LivePending(localAppData, current, pendingWhen, pendingHour);
            }
            foreach (var hour in due)
            {
                if (hour == FlagshipOpen.StartHour)
                {
                    TryFlagshipOpen(localAppData, hour);
                }
            }
        }

        private static string? TryAdvanceRegisterScale(string localAppData, GameInstance current)
        {
            return RegisterScaleBridge.Live(localAppData, current, ReadStage(current));
        }

        private static int ReadStage(GameInstance current)
        {
            var wealth = Helpers.PlayerHelper.GetPersonalWealth();
            var cash = ToMoney(wealth.cash);
            var needs = new List<GoodsNeed>();
            var sales = new List<DailyUnits>();
            ReadStores(current, needs, sales);
            var stage = Stage.Read(current.Day, cash, needs, Plans(current), Holds(current), Garage(current));
            if (stage < Stage.Scale && OwnedWarehouses(current).Count > 0)
            {
                return Stage.Scale;
            }

            return stage;
        }

        public static void DumpOwnedHealth(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            StoreHealth.ResetIfNewSave(current);
            var ownedHealth = OwnedStoreHealth(current);
            StoreHealth.RecordMany(localAppData, ownedHealth);
        }

        public static void DumpOpenHealth(string localAppData)
        {
            DumpOwnedHealth(localAppData);
            if (!Autopilot.Enabled || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            foreach (var row in OwnedStoreHealth(current))
            {
                Stall.Track(localAppData, row, current.Day, current.Hour);
            }
        }

        private static string? FitOwnedFlagships(string localAppData, GameInstance current)
        {
            string? last = null;
            foreach (var store in OwnedFlagships(current))
            {
                var size = RetailFlagshipBridge.SizeOf(store);
                var storage = RetailFlagshipBridge.CountStorage(store);
                var interior = RetailFlagshipBridge.Score(store);
                if (!RetailFlagship.ShouldFit(owned: true, size, storage, interior))
                {
                    continue;
                }

                var cash = ToMoney(current.Money);
                var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
                if (!RetailFlagshipBridge.Live(store, cash, reserve, out storage, out interior, out var reason))
                {
                    CapitalQueueBridge.NoteHold(localAppData, current, cash, reserve);
                    return RetailFlagship.Miss(localAppData, current.Day, reason);
                }

                last = RetailFlagship.RecordFit(
                    localAppData,
                    current.Day,
                    store.StreetName ?? "",
                    store.StreetNumber,
                    size,
                    RetailFlagship.Design,
                    storage,
                    interior);
            }

            return last;
        }

        private static bool HubTypedReady(GameInstance current)
        {
            if (!HasSuppliedStores(current))
            {
                return false;
            }

            var hub = FindTypedHub(current, BusinessTypes.Gym);
            if (hub == null)
            {
                return false;
            }

            var size = WarehouseFitBridge.SizeOf(hub);
            var pallets = WarehouseFitBridge.CountPallets(hub);
            return WarehouseFit.Fitted(size, pallets);
        }

        private static int CountFlagships(GameInstance current)
        {
            var count = 0;
            foreach (var store in OwnedFlagships(current))
            {
                count++;
            }

            return count;
        }

        private static List<BuildingRegistration> OwnedFlagships(GameInstance current)
        {
            var rows = new List<BuildingRegistration>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || registration.businessTypeName != RetailFlagship.Type)
                {
                    continue;
                }

                if (!RetailFlagship.IsFlagshipLot(
                    RetailFlagshipBridge.SizeOf(registration),
                    registration.customerCapacity > 0
                        ? registration.customerCapacity
                        : RetailFlagship.Capacity))
                {
                    continue;
                }

                rows.Add(registration);
            }

            return rows;
        }

        private static IReadOnlyList<RetailLot> JewelryLots(GameInstance current)
        {
            return RetailLots(current, JewelryFlagship.Type);
        }

        internal static decimal JewelryCheapestLotCost(GameInstance current)
        {
            return JewelryFlagship.CheapestLegalLotCost(JewelryLots(current), OwnedLots(current));
        }

        private static IReadOnlyList<RetailLot> RetailLots(GameInstance current)
        {
            return RetailLots(current, RetailFlagship.Type);
        }

        private static IReadOnlyList<RetailLot> RetailLots(GameInstance current, string businessType)
        {
            var rows = new List<RetailLot>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            var wanted = Helpers.BusinessTypeHelper.GetSuitableBuildingType(businessType);
            var rivalsEnabled = BigAmbitions.Rivals.RivalsHelper.IsFeatureEnabled;
            var owned = OwnedLots(current);
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null)
                {
                    continue;
                }

                var def = Helpers.BuildingHelper.GetBuilding(registration.Address);
                var dlcOwned = def == null || def.requiredDLC.DlcIsOwned();
                var activeRival = false;
                if (rivalsEnabled && !registration.BuildingOwnedByPlayer)
                {
                    var rival = BigAmbitions.Rivals.RivalsHelper.GetSpecialRival(registration.buildingOwnerRivalId);
                    if (rival != null && rival.rivalData != null)
                    {
                        var state = BigAmbitions.Rivals.RivalsHelper.GetSpecialRivalState(rival.rivalData.id);
                        activeRival = state != null && state.isActive;
                    }
                }

                var screen = Rent.ScreenLot(
                    registration.AvailableForRent,
                    registration.RentedByPlayer,
                    registration.BuildingCached?.BuildingType,
                    wanted,
                    dlcOwned,
                    registration.BuildingOwnedByPlayer,
                    rivalsEnabled,
                    activeRival,
                    starterOffer: null,
                    requireStarterOffer: false);
                if (!screen.Accepted)
                {
                    continue;
                }

                var street = registration.StreetName ?? "";
                var number = registration.StreetNumber;
                if (street.Length == 0 || number <= 0)
                {
                    continue;
                }

                var sizeId = def?.BuildingSize ?? registration.BuildingCached?.BuildingSize ?? "";
                var version = def != null ? def.BuildingVersion : (registration.BuildingCached?.BuildingVersion ?? 1);
                var size = WarehouseRent.SizeCode(sizeId, version);
                var capacity = registration.customerCapacity;
                if (capacity <= 0 && def != null)
                {
                    capacity = def.GetCustomerCapacity;
                }

                var dailyRentInt = def != null ? def.GetBuildingDailyMarketRent() : (int)registration.RentPerDay;
                var deposit = Helpers.BuildingHelper.CalculateDeposit(registration, dailyRentInt);
                var defaultLayout = def != null ? Helpers.BuildingHelper.CalculateDefaultLayoutPrice(def.Address) : 0;
                var cost = Where.UpfrontRentCost(ToMoney(deposit), ToMoney(defaultLayout), ToMoney(dailyRentInt));
                var traffic = def != null && def.trafficIndex > 0 ? (decimal)def.trafficIndex : 0m;
                var neighborhood = def?.Neighbourhood ?? "";
                rows.Add(new RetailLot(
                    street,
                    number,
                    neighborhood,
                    size,
                    capacity,
                    traffic,
                    Where.NormalizedRent(ToMoney(dailyRentInt)),
                    cost,
                    TradingInDistrict(owned, neighborhood)));
            }

            return rows;
        }

        private static int TradingInDistrict(IReadOnlyList<OwnedLot> owned, string neighborhood)
        {
            var count = 0;
            foreach (var lot in owned)
            {
                if (lot != null
                    && lot.Trading
                    && string.Equals(lot.Neighborhood, neighborhood, StringComparison.OrdinalIgnoreCase))
                {
                    count++;
                }
            }

            return count;
        }

        private static bool ExecutePlaybook(string localAppData, PlaybookStep step, string call)
        {
            if (step != null && step.Chosen && step.Kind == "where" && BareOpen.Holding)
            {
                return false;
            }

            if (step == null || !step.Chosen || Autopilot.DryRun)
            {
                return true;
            }

            if (step.Kind == "where")
            {
                if (!SplitPlace(step.Detail, out var street, out var number))
                {
                    return false;
                }

                var rent = new BuildingRent(street, number, true, call);
                if (!RentBridge.Live(rent))
                {
                    return false;
                }

                var current = SaveGameManager.Current;
                var day = current == null ? 0 : current.Day;
                var actual = current == null ? "not-rented" : RentReading(current, rent.Street, rent.Number);
                var recorded = Checked(
                    localAppData,
                    day,
                    "rent",
                    rent.Street,
                    rent.Number,
                    "rented",
                    actual,
                    () => Rent.Record(localAppData, rent, day));
                if (recorded != null && recorded.StartsWith("building.rented ", StringComparison.Ordinal))
                {
                    var opened = StoreBusinessType();
                    var rentedLot = current == null ? null : FindRented(current, rent.Street, rent.Number);
                    if (rentedLot != null && OfficeLeap.IsLawFirm(opened))
                    {
                        rentedLot.businessTypeName = BusinessTypes.LawFirm;
                    }

                    Open.RecordDecided(
                        localAppData,
                        day,
                        opened,
                        rent.Street + "_" + rent.Number.ToString(CultureInfo.InvariantCulture),
                        OfficeLeap.IsLawFirm(opened) ? OfficeLeap.Why : "stage1_gym");
                    TryFitOut(localAppData);
                    return true;
                }

                return false;
            }

            if (step.Kind == "run")
            {
                return ExecuteRun(localAppData, step.Detail);
            }

            if (step.Kind == "money" && step.Detail.StartsWith("loan ", StringComparison.Ordinal))
            {
                return ExecuteLoan(localAppData, step.Detail);
            }

            if (step.Kind == "money" && step.Detail.StartsWith("repay ", StringComparison.Ordinal))
            {
                return ExecuteRepay(localAppData, step.Detail);
            }

            // open / others: log through Autopilot; expand bridges as Stage 1 needs them.
            return true;
        }

        private static bool ExecuteLoan(string localAppData, string detail)
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return false;
            }

            var business = TopBar.Yesterday(Days(current), current.Day);
            var profit = Money.ProjectedProfit(TopBar.ShownProfit(DayTotal(current, business), business));
            var cost = Operating(current);
            var cash = ToMoney(Helpers.PlayerHelper.GetPersonalWealth().cash);
            var shortfall = FullCapexShortfall(current, cash, cost, profit);
            var reserve = Money.Reserve(cost, RestockBridge.PendingDue(current));
            var pendingTop = CapitalQueueBridge.Top(current);
            var continuity = JewelryContinuitySpend(current, pendingTop);
            var availableForLoan = JewelryLoanAvailable(cash - reserve, continuity);
            if (Money.GrowthEligible(pendingTop) && pendingTop!.Cost > availableForLoan)
            {
                var growthShortfall = pendingTop.Cost - availableForLoan;
                if (growthShortfall > shortfall)
                {
                    shortfall = growthShortfall;
                }
            }

            var existingDaily = BankLoan.SumDailyPayments(BankLoanBridge.LiveLoans());
            var pick = BankLoan.Fulfill(
                detail,
                BankLoanBridge.Offers(profit, shortfall, existingDaily),
                alreadyBorrowed: false,
                GameApi.Live(),
                existingDaily,
                profit);
            if (!pick.Taken || !BankLoanBridge.Take(pick))
            {
                return false;
            }

            BankLoan.RecordTake(localAppData, pick, current.Day);
            return true;
        }

        public static string? TryRepay(BankRepayWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current, current.Day))
            {
                return null;
            }

            if (!BankLoanBridge.HasLoan())
            {
                return null;
            }

            var step = NextPlaybook(localAppData);
            if (step == null
                || !step.Chosen
                || step.Kind != "money"
                || !step.Detail.StartsWith("repay ", StringComparison.Ordinal))
            {
                return null;
            }

            watch.Mark(current, current.Day);
            return ExecuteRepay(localAppData, step.Detail) ? step.Detail : "";
        }

        private static bool ExecuteRepay(string localAppData, string detail)
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return false;
            }

            var loan = LiveLoan(current);
            var cost = Operating(current);
            var cash = ToMoney(Helpers.PlayerHelper.GetPersonalWealth().cash);
            var pick = BankLoan.FulfillRepay(
                detail,
                loan,
                cash,
                cost,
                GameApi.Live(),
                pendingImports: RestockBridge.PendingDue(current),
                higherRoiQueued: HigherRoiQueued(current, cash, cost));
            if (!pick.Repaid || !BankLoanBridge.Repay(pick))
            {
                return false;
            }

            BankLoan.RecordRepay(localAppData, pick, current.Day);
            return BankLoan.PrincipalAfter(loan, pick) == 0m && !BankLoanBridge.HasLoan();
        }

        private static bool ExecuteRun(string localAppData, string action)
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return false;
            }

            switch (action)
            {
                case "tax":
                {
                    var paid = PayAssessedTax(localAppData);
                    return paid != null && paid.StartsWith("tax.paid ", StringComparison.Ordinal);
                }
                case "demand":
                {
                    var any = false;
                    foreach (var row in StaffDemandBridge.Due())
                    {
                        var pick = StaffDemand.Clear(
                            row.unmetDays,
                            row.demand,
                            row.employeeId,
                            GameApi.Live());
                        if (!pick.Cleared || !StaffDemandBridge.Live(pick))
                        {
                            continue;
                        }

                        StaffDemand.Record(localAppData, pick, current.Day);
                        any = true;
                    }

                    return any;
                }
                case "marketing":
                {
                    var started = Marketing.Next(
                        OwnedMarketingFacts(current),
                        hasLoan: false,
                        GameApi.Live());
                    if (!started.Started || !MarketingBridge.Start(started))
                    {
                        if (started.Reason.Length > 0)
                        {
                            Marketing.RecordHeld(localAppData, started, current.Day);
                        }

                        return false;
                    }

                    Marketing.RecordStart(localAppData, started, current.Day);
                    return true;
                }
                case "decline":
                {
                    var pending = RivalTakeoverBridge.Pending();
                    if (pending == null)
                    {
                        return false;
                    }

                    var declined = RivalTakeover.Decline(
                        pending.Value.offer,
                        pending.Value.dailyProfit,
                        pending.Value.street,
                        pending.Value.number,
                        alreadyDeclined: false,
                        GameApi.Live());
                    if (!declined.Declined)
                    {
                        return false;
                    }

                    RivalTakeoverBridge.Decline(declined);
                    RivalTakeover.Record(localAppData, declined, current.Day);
                    return true;
                }
                default:
                    return true;
            }
        }

        private static bool SplitPlace(string place, out string street, out int number)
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

        private static AuditWorld AuditWorldFrom(GameInstance current)
        {
            var needs = new List<GoodsNeed>();
            var sales = new List<DailyUnits>();
            ReadStores(current, needs, sales);
            var shelves = new Dictionary<string, int>();
            var holds = Holds(current, shelves);
            var plans = Plans(current);
            KeepImportRestock(current, ref holds, shelves, ref plans);
            var ordered = OrderedWarehouses(current, holds);
            var arranged = Restock.Arrange(holds, shelves);
            var demanded = Restock.WithBurn(arranged.Homes, plans, sales, ordered);
            var overflow = Restock.Overflow(demanded, null);
            RegisterLists(current, out var stores, out var staffed);
            return new AuditWorld(
                plans,
                holds,
                needs,
                sales,
                Garage(current),
                Drivers(current),
                overflow.Homes,
                PricingPlan(current),
                Seats(current),
                Hired(current),
                stores,
                staffed,
                CountBareLeases(current),
                CountUnboundHr(current));
        }

        private static int CountBareLeases(GameInstance current)
        {
            if (current?.BuildingRegistrations == null)
            {
                return 0;
            }

            var facts = new List<BareLeaseFact>();
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null || HomeRent.SkipStoreWork(building.GetBuildingType()))
                {
                    continue;
                }

                facts.Add(new BareLeaseFact(
                    building.RentedByPlayer,
                    building.businessTypeName,
                    building.StreetName,
                    building.StreetNumber));
            }

            return BareLease.Count(facts);
        }

        private static int CountUnboundHr(GameInstance current)
        {
            if (current?.EmployeeInstances == null)
            {
                return 0;
            }

            var managers = new HashSet<string>(StringComparer.Ordinal);
            if (current.hrManagerPlans != null)
            {
                foreach (var plan in current.hrManagerPlans)
                {
                    if (plan != null && !string.IsNullOrEmpty(plan.assignedEmployeeId))
                    {
                        managers.Add(plan.assignedEmployeeId);
                    }
                }
            }

            var marks = new List<HrBindMark>();
            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null || employee.IsCandidate || string.IsNullOrEmpty(employee.id))
                {
                    continue;
                }

                var manager = managers.Contains(employee.id) || employee.HasSkill(HqPlans.HrSkill);
                marks.Add(new HrBindMark(employee.id, manager, employee.assignedHrManagerPlanId));
            }

            return Audit.UnboundHr(marks);
        }

        private static void RegisterLists(
            GameInstance current,
            out List<string> stores,
            out List<string> staffed)
        {
            stores = new List<string>();
            staffed = new List<string>();
            if (current?.BuildingRegistrations == null)
            {
                return;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || !building.RentedByPlayer
                    || string.IsNullOrEmpty(building.StreetName)
                    || building.StreetNumber <= 0
                    || !GoodsStore(building)
                    || !CashierBridge.HasRegister(building))
                {
                    continue;
                }

                var place = building.StreetName
                    + " "
                    + building.StreetNumber.ToString(CultureInfo.InvariantCulture);
                stores.Add(place);
                if (SenseStaff(building).RegisterStaffed)
                {
                    staffed.Add(place);
                }
            }
        }

        private static bool GoodsStore(BuildingRegistration building)
        {
            var family = StoreFamily.For(building.businessTypeName ?? "");
            return family == "specialty"
                || family == "food"
                || family == "durables"
                || family == "service";
        }

        public static string WatchBare(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData))
            {
                return "";
            }

            var current = SaveGameManager.Current;
            if (current == null
                || current.BuildingRegistrations == null
                || current.BuildingRegistrations.Count == 0
                || !BareOpen.Arm(current.Day))
            {
                return "";
            }

            var facts = new List<BareLeaseFact>();
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null)
                {
                    continue;
                }

                var canFit = true;
                if (BareLease.IsBare(new BareLeaseFact(
                    building.RentedByPlayer,
                    building.businessTypeName,
                    building.StreetName,
                    building.StreetNumber)))
                {
                    try
                    {
                        canFit = StarterBridge.Offers(building).Count > 0;
                    }
                    catch (Exception ex)
                    {
                        CrashTrace.Seen(ex, "LiveDump.WatchBare.1", "");
                        canFit = true;
                    }
                }

                facts.Add(new BareLeaseFact(
                    building.RentedByPlayer,
                    building.businessTypeName,
                    building.StreetName,
                    building.StreetNumber,
                    canFit));
            }

            return BareOpen.Watch(localAppData, current.Day, facts);
        }

        public static string? TryHome(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return null;
            }

            return HomeRentBridge.Live(localAppData, current.Day);
        }

        public static string? TryRent(RentWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current))
            {
                return null;
            }

            if (PlayerRents(current))
            {
                watch.Mark(current);
                var skipped = "building.skipped version=" + LoadLog.Version
                    + " day=" + current.Day.ToString(CultureInfo.InvariantCulture)
                    + " reason=rented";
                LoadLog.AppendRaw(LoadLog.CeoLogPath(localAppData), skipped + System.Environment.NewLine);
                return skipped;
            }

            var wealth = Helpers.PlayerHelper.GetPersonalWealth();
            var chosen = Rent.Choose(OpenLots(current, StoreBusinessType()), ToMoney(wealth.cash), anyRented: false, GameApi.Live());
            if (!chosen.Rented)
            {
                return null;
            }

            watch.Mark(current);
            if (!RentBridge.Live(chosen))
            {
                return Rent.Miss(localAppData, chosen, current.Day);
            }

            return Checked(
                localAppData,
                current.Day,
                "rent",
                chosen.Street,
                chosen.Number,
                "rented",
                RentReading(current, chosen.Street, chosen.Number),
                () => Rent.Record(localAppData, chosen, current.Day));
        }

        private static string RentReading(GameInstance current, string street, int number)
        {
            if (current == null || current.BuildingRegistrations == null)
            {
                return "not-rented";
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.StreetName == street
                    && registration.StreetNumber == number
                    && registration.RentedByPlayer)
                {
                    return "rented";
                }
            }

            return "not-rented";
        }

        private static string Checked(
            string localAppData,
            int day,
            string where,
            string street,
            int number,
            string expected,
            string actual,
            Func<string> success)
        {
            if (StateCheck.Line(day, where, street, number, expected, actual).Length > 0)
            {
                return StateCheck.Record(localAppData, day, where, street, number, expected, actual);
            }

            return Saga.After(localAppData, success(), day);
        }

        public static string? TryExit(OutsideWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var loadFlag = false;
            var screenUp = false;
            try
            {
                loadFlag = UI.Load.LoadScene.isLoading;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.TryExit.1", "");
                loadFlag = true;
            }

            try
            {
                screenUp = InstanceBehavior<UI.Load.LoadingScreen>.Instance != null;
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.TryExit.2", "");
                screenUp = true;
            }

            if (!OutsideSpawn.ShouldExit(
                BuildingManager.IsInsideBuilding,
                loadFlag,
                screenUp,
                watch.Requested))
            {
                return null;
            }

            try
            {
                var manager = InstanceBehavior<BuildingManager>.Instance;
                if (manager == null || manager.enteringBuilding || manager.exitingBuilding)
                {
                    return null;
                }

                manager.ExitFromBuilding(0, false);
                watch.Mark();
                var day = SaveGameManager.Current == null ? 0 : SaveGameManager.Current.Day;
                return OutsideSpawn.Record(localAppData, day);
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.TryExit.3", "");
                return null;
            }
        }

        public static string? TryLayout(StarterWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current))
            {
                return null;
            }

            if (PlayerRents(current))
            {
                watch.Mark(current);
                return Starter.Skip(localAppData, current.Day);
            }

            if (!LastRent(localAppData, out var street, out var number))
            {
                return NamedBlock.Record(localAppData, current.Day, "layout", "no-rent", "", 0);
            }

            var registration = FindLot(current, street, number);
            if (registration == null)
            {
                return NamedBlock.Record(localAppData, current.Day, "layout", "no-lot", street, number);
            }

            var rented = new BuildingRent(street, number, true, GameApi.Live().Call("clone"));
            StarterPick chosen;
            try
            {
                chosen = Starter.Choose(
                    StarterBridge.Offers(registration),
                    alreadyOpen: false,
                    GameApi.Live(),
                    registration.businessTypeName);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.TryLayout.1", "");
                return null;
            }

            if (Starter.Hold(chosen))
            {
                return NamedBlock.Record(localAppData, current.Day, "layout", "no-pick", street, number);
            }

            if (!Starter.Settle(watch, current, chosen))
            {
                return NamedBlock.Record(localAppData, current.Day, "layout", "no-pick", street, number);
            }

            if (!chosen.Loaded)
            {
                return Starter.Miss(localAppData, chosen, rented, current.Day);
            }

            if (!StarterBridge.Live(registration, chosen, entered: false, insideReady: false))
            {
                return Starter.Miss(localAppData, chosen, rented, current.Day);
            }

            SceneCache.Forget();
            return Checked(
                localAppData,
                current.Day,
                "layout",
                street,
                number,
                chosen.BusinessType,
                registration.businessTypeName ?? "",
                () =>
                {
                    QuoteBill(localAppData, registration, chosen, current.Day);
                    var stamped = Starter.Stamp(localAppData, chosen, rented, current.Day);
                    if (StoreOpsBridge.HasItems(registration))
                    {
                        return Starter.Record(
                            localAppData,
                            chosen,
                            rented,
                            current.Day,
                            true,
                            RemoteLayout.InsertCall,
                            registration.Neighborhood);
                    }

                    return stamped;
                });
        }

        public static string? TrySceneLoad(SceneEnterWatch watch, StoreOpsWatch ops, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !LastLayout(localAppData, out var street, out var number, out var skipped))
            {
                return null;
            }

            if (skipped)
            {
                return null;
            }

            var registration = FindRented(current, street, number);
            if (registration == null)
            {
                return null;
            }

            var rented = new BuildingRent(street, number, true, "");
            var insideReady = StarterBridge.InsideReady(rented);
            var typed = !BareLease.IsEmptyType(registration.businessTypeName)
                && !string.IsNullOrEmpty(registration.businessTypeName);
            var hasItems = StoreOpsBridge.HasItems(registration);
            var pulse = watch.Next(insideReady, typed, hasItems);
            if (!SceneEnter.MayLoad(pulse))
            {
                return null;
            }

            StarterPick chosen;
            try
            {
                chosen = Starter.Choose(
                    Starter.StageOne(),
                    alreadyOpen: false,
                    GameApi.Live(),
                    registration.businessTypeName);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.TrySceneLoad.1", "");
                return null;
            }

            if (Starter.Hold(chosen) || !chosen.Loaded)
            {
                watch.Clear();
                return NamedBlock.Record(localAppData, current.Day, "layout", "no-pick", street, number);
            }

            if (!StarterBridge.Live(registration, chosen, entered: true, insideReady: true))
            {
                watch.Clear();
                if (StarterBridge.TypeLanded(registration, chosen))
                {
                    return NamedBlock.Record(localAppData, current.Day, "layout", "waiting", street, number);
                }

                return NamedBlock.Record(localAppData, current.Day, "layout", "scene-miss", street, number);
            }

            if (!StoreOpsBridge.HasItems(registration))
            {
                watch.Clear();
                return NamedBlock.Record(localAppData, current.Day, "layout", "waiting", street, number);
            }

            if (ops != null)
            {
                ops.Clear();
            }

            SceneCache.Forget();
            return Starter.Record(
                localAppData,
                chosen,
                rented,
                current.Day,
                hasItems: true,
                neighborhood: registration.Neighborhood);
        }

        public static void TryInsurance(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return;
            }

            try
            {
                InsuranceBridge.Advance(localAppData, current);
            }
            catch (System.Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.TryInsurance", "");
            }
        }

        public static void NightCheck(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return;
            }

            var emptySlots = 0;
            foreach (var warehouse in OwnedWarehouses(current))
            {
                if (warehouse?.vehicleSlots == null)
                {
                    continue;
                }

                emptySlots += NightHealth.OpenSlots(
                    warehouse.vehicleSlots.Count,
                    WarehouseFillBridge.CountFilled(warehouse),
                    WarehouseFillBridge.CountPending(current, warehouse));
            }

            var drinkDry = 0;
            var salesZero = 0;
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || !building.RentedByPlayer
                    || building.businessTypeName != BusinessTypes.Gym)
                {
                    continue;
                }

                var cargo = FixtureCargo(building);
                cargo.TryGetValue(GymDrinks.EnergyDrink, out var energy);
                cargo.TryGetValue(GymDrinks.Soda, out var soda);
                if (energy <= 0 || soda <= 0)
                {
                    drinkDry++;
                }

                var sales = OrderDaySales(building, current.Day - 1);
                if (current.Day > 2 && sales.Revenue <= 0m)
                {
                    salesZero++;
                }
            }

            var miss = MarketingBridge.CountMisses(localAppData);
            NightHealth.Record(localAppData, current.Day, emptySlots, drinkDry, salesZero, miss.Floor, miss.Cap);
        }

        // Night miss uses yesterday sales plus yesterday staffed proof. Live
        // SenseStaff is only the fallback for stores with no registers.
        internal static void MarketingNightFacts(
            BuildingRegistration building,
            int yesterday,
            out bool open,
            out bool staffed,
            out bool selling)
        {
            open = false;
            staffed = false;
            selling = false;
            if (building == null)
            {
                return;
            }

            var scheduled = StoreHealth.ScheduledOpenToday(false, ScheduleOpenToday(building));
            open = Marketing.DoorOpen(!building.temporarilyClosed, scheduled);
            var type = building.businessTypeName ?? "";
            var staff = SenseStaff(building);
            var liveStaffed = StoreHealth.StaffedProof(
                new StoreFacts(
                    (building.StreetName ?? "") + " " + building.StreetNumber,
                    building.temporarilyClosed,
                    Array.Empty<string>(),
                    new Dictionary<string, int>(),
                    staff.RegisterStaffed,
                    staff.CleanerStaffed,
                    staff.Satisfaction,
                    scheduled,
                    0,
                    0m,
                    Array.Empty<decimal>(),
                    type,
                    stationRequired: StationRequired(building, type)));
            var hasRegisters = MarketingBridge.HasRegisters(building);
            var place = (building.StreetName ?? "") + " " + building.StreetNumber;
            var servedCap = hasRegisters
                ? MarketingMiss.ServedCap(
                    place,
                    yesterday,
                    MarketingBridge.StaffedRegisterCap(building, yesterday))
                : 0;
            staffed = MarketingMiss.NightStaffed(hasRegisters, servedCap, liveStaffed);
            var sales = OrderDaySales(building, yesterday);
            selling = sales.Customers > 0 && sales.Revenue > 0m;
        }

        public static void RenameBuildings(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return;
            }

            foreach (var registration in current.BuildingRegistrations)
            {
                if (registration == null || !registration.RentedByPlayer)
                {
                    continue;
                }

                try
                {
                    ApplyWantedName(localAppData, current.Day, registration);
                }
                catch (System.Exception ex)
                {
                    CrashTrace.Seen(ex, "LiveDump.RenameBuildings", registration.StreetName ?? "");
                }
            }
        }

        public static void TryHr(string localAppData)
        {
            // A fitted headquarters is the hire gate. The rent budget was already spent to open it.
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return;
            }

            RenameBuildings(localAppData);

            if (!HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun))
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return;
            }

            foreach (var registration in current.BuildingRegistrations)
            {
                if (registration == null
                    || !registration.RentedByPlayer
                    || registration.businessTypeName != BusinessTypes.Headquarters
                    || !HqGate.BlueprintFitted(StoreOpsBridge.HasItems(registration)))
                {
                    continue;
                }

                try
                {
                    StarterBridge.NameIfBlank(localAppData, current.Day, registration);
                    HrStaffBridge.Advance(localAppData, current, registration);
                    PricingStaffBridge.Advance(localAppData, current, registration);
                    HeadhunterStaffBridge.Advance(localAppData, current, registration);
                    HrStaffBridge.GrowDesks(localAppData, current, registration);
                    PurchasingStaffBridge.Advance(localAppData, current, registration);
                    LogisticsStaffBridge.Advance(localAppData, current, registration);
                    FactoryConnectBridge.Advance(localAppData, current, registration);
                    HrPlanWriteBridge.Apply(localAppData, current, registration);
                    InsuranceBridge.Advance(localAppData, current);
                }
                catch (System.Exception ex)
                {
                    CrashTrace.Seen(ex, "LiveDump.TryHr", registration.StreetName ?? "");
                }

                return;
            }
        }

        public static void TryAgency(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || !building.RentedByPlayer
                    || string.IsNullOrEmpty(building.StreetName)
                    || building.StreetNumber <= 0)
                {
                    continue;
                }

                var type = building.businessTypeName ?? "";
                if (type.Length == 0 || type == BareLease.EmptyType)
                {
                    continue;
                }

                try
                {
                    StoreOpsBridge.Deliver(
                        building,
                        localAppData,
                        new BuildingRent(building.StreetName, building.StreetNumber, true, ""),
                        current.Day);
                }
                catch (System.Exception ex)
                {
                    CrashTrace.Seen(ex, "LiveDump.TryAgency", building.StreetName ?? "");
                }
            }
        }

        public static string? TryOps(StoreOpsWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current != null && watch.VerifyDue())
            {
                var kept = FindRented(current, watch.VerifyStreet, watch.VerifyNumber);
                var shift = false;
                var person = false;
                var type = "";
                var uniform = "";
                if (kept != null)
                {
                    StoreOpsBridge.Verify(kept, out shift, out person, out type, out uniform);
                }

                return StoreOps.Verify(
                    localAppData,
                    watch.VerifyPick,
                    new BuildingRent(watch.VerifyStreet, watch.VerifyNumber, true, ""),
                    watch.VerifyDay,
                    shift,
                    person,
                    type,
                    uniform);
            }

            if (current == null || !watch.Due(current))
            {
                return null;
            }

            if (!LastLayout(localAppData, out var street, out var number, out var skipped))
            {
                return NamedBlock.Record(localAppData, current.Day, "ops", "no-layout", "", 0);
            }

            if (skipped)
            {
                watch.Mark(current);
                return StoreOps.Skip(localAppData, current.Day);
            }

            var registration = FindRented(current, street, number);
            if (registration == null)
            {
                return NamedBlock.Record(localAppData, current.Day, "ops", "no-lot", street, number);
            }

            var rented = new BuildingRent(street, number, true, "");
            if (!StoreOpsBridge.HasItems(registration))
            {
                watch.Note();
                if (watch.Waiting())
                {
                    return NamedBlock.Record(localAppData, current.Day, "ops", "waiting", street, number);
                }

                watch.Mark(current);
                return StoreOps.Miss(localAppData, StoreOps.Assign(null, null, null), rented, current.Day, "noitems");
            }

            var chosen = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live(), registration.businessTypeName);
            var fixtures = StoreOpsBridge.Fixtures(registration);
            var assigned = StoreOps.Assign(
                chosen,
                StoreOps.Opening(),
                fixtures,
                GameApi.Live());
            var assignMiss = StoreOps.AssignMissReason(assigned, fixtures);
            if (assignMiss.Length > 0)
            {
                if (StoreOps.Retry(assignMiss))
                {
                    watch.Note();
                    if (watch.Waiting())
                    {
                        return NamedBlock.Record(localAppData, current.Day, "ops", "waiting", street, number);
                    }
                }

                watch.Mark(current);
                return StoreOps.Miss(localAppData, assigned, rented, current.Day, assignMiss);
            }

            string reason;
            StoreOpsCleaner? placed;
            var entered = StarterBridge.Inside(rented);
            var live = entered
                ? StoreOpsBridge.Live(registration, assigned, out reason, out placed, localAppData, rented, current.Day)
                : StoreOpsBridge.LiveRemote(registration, assigned, out reason, out placed, localAppData, rented, current.Day);
            StoreOps.CleanerLine(localAppData, rented, current.Day, placed);
            if (!live)
            {
                if (reason == "ops-station-not-initialized-frame0")
                {
                    NamedBlock.Record(localAppData, current.Day, "ops", reason, street, number);
                }

                if (StoreOps.Retry(reason))
                {
                    watch.Note();
                    if (watch.Waiting())
                    {
                        return NamedBlock.Record(localAppData, current.Day, "ops", "waiting", street, number);
                    }
                }

                watch.Mark(current);
                return StoreOps.Miss(localAppData, assigned, rented, current.Day, reason);
            }

            watch.Mark(current);
            if (assigned.Cleaner.Length > 0)
            {
                watch.Arm(street, number, current.Day, StoreOps.VerifyFrames, assigned);
            }

            return Saga.After(
                localAppData,
                StoreOps.Record(localAppData, assigned, rented, current.Day),
                current.Day);
        }

        public static string? TryCapacity(CapacityWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current))
            {
                return null;
            }

            if (!LastOps(localAppData, out var street, out var number, out var skipped))
            {
                return null;
            }

            if (skipped)
            {
                watch.Mark(current);
                return null;
            }

            var registration = FindRented(current, street, number);
            if (registration == null)
            {
                return null;
            }

            var rented = new BuildingRent(street, number, true, "");
            var chosen = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live(), registration.businessTypeName);
            var already = CapacityBridge.AlreadyMatched(localAppData, street, number);
            var matched = Capacity.Match(rented, chosen, already, GameApi.Live());
            if (!matched.Matched)
            {
                watch.Mark(current);
                return "";
            }

            if (!CapacityBridge.Live(registration, matched))
            {
                watch.Mark(current);
                return Capacity.Miss(localAppData, matched, current.Day);
            }

            watch.Mark(current);
            return Capacity.Record(localAppData, matched, current.Day);
        }

        public static string? TryWholesaler(WholesalerWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current))
            {
                return null;
            }

            if (!LastOps(localAppData, out var street, out var number, out var skipped))
            {
                return null;
            }

            if (skipped)
            {
                watch.Mark(current);
                return null;
            }

            var registration = FindRented(current, street, number);
            if (registration == null)
            {
                return null;
            }

            var rented = new BuildingRent(street, number, true, "");
            var chosen = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live(), registration.businessTypeName);
            var already = WholesalerBridge.HasContract(street, number);
            var signed = Wholesaler.Sign(rented, chosen, Wholesaler.StageOne(), already, GameApi.Live());
            if (!signed.Signed)
            {
                watch.Mark(current);
                return "";
            }

            watch.Mark(current);
            if (!WholesalerBridge.Live(
                signed,
                Wholesaler.ContractType(registration.businessTypeName, chosen.BusinessType)))
            {
                return Wholesaler.Miss(localAppData, signed, current.Day);
            }

            return Saga.After(
                localAppData,
                Wholesaler.Record(localAppData, signed, current.Day),
                current.Day);
        }

        public static string? TryCashier(CashierWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current))
            {
                return null;
            }

            if (!LastContract(localAppData, out var street, out var number, out var skipped))
            {
                return null;
            }

            if (skipped)
            {
                watch.Mark(current);
                return null;
            }

            var registration = FindRented(current, street, number);
            if (registration == null)
            {
                return null;
            }

            var rented = new BuildingRent(street, number, true, "");
            var chosen = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live(), registration.businessTypeName);
            var signed = Wholesaler.Sign(
                rented,
                chosen,
                Wholesaler.StageOne(),
                alreadySigned: false,
                GameApi.Live());
            var entered = StarterBridge.Inside(rented);
            var already = CashierBridge.HasCashier(registration)
                || (!entered && CashierBridge.Scheduled(registration));
            var hired = Cashier.Hire(rented, chosen, signed, already, GameApi.Live());
            if (!hired.Hired)
            {
                watch.Mark(current);
                return "";
            }

            if (!ApplyCashier(registration, rented, hired, out var reason, out var plan, out var employeeId))
            {
                if (reason == "agency")
                {
                    return "";
                }

                if (Cashier.Retry(reason))
                {
                    // Keep Due — FastForward must not stop background hire retries.
                    watch.Note();
                    Cashier.Miss(localAppData, hired, current.Day, reason);
                    return null;
                }

                watch.Mark(current);
                return Cashier.Miss(localAppData, hired, current.Day, reason);
            }

            watch.Mark(current);
            var recorded = Cashier.Record(localAppData, hired, current.Day);
            if (plan != null)
            {
                RemoteCashier.Note(localAppData, rented, current.Day, plan, employeeId);
            }

            return recorded;
        }

        private static string? ReleaseCourse(
            string localAppData,
            GameInstance current,
            string street,
            int number,
            string gate,
            bool? autopilotOverride = null)
        {
            var day = current.Day;
            var needed = CourseGate.Record(localAppData, gate, day, street, number);
            var enrolled = CourseTake.Enroll(gate, day, street, number);
            if (!enrolled.Enroll)
            {
                return needed;
            }

            var line = CourseRunBridge.Apply(
                localAppData,
                enrolled.Course,
                day,
                current.Hour,
                Cash(current),
                street,
                number,
                autopilotOverride ?? Autopilot.Enabled);
            if (line.StartsWith("course.taken "))
            {
                return null;
            }

            return line.Length == 0 ? needed : line;
        }

        public static string? TryMarketDemands(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !CourseRun.IsSchoolOpen(current.Hour))
            {
                return null;
            }

            var owned = OwnedStoreHealth(current);
            if (owned.Count < 1 || !StoreHealthGate.ExpansionAllowed(owned))
            {
                return null;
            }

            var course = CourseBridge.Required(owned.Count);
            if (course.Length == 0)
            {
                return null;
            }

            foreach (var row in owned)
            {
                if (row == null || !row.Ready || !SplitPlace(row.Place, out var street, out var number))
                {
                    continue;
                }

                return ReleaseCourse(localAppData, current, street, number, CourseGate.Slug(course));
            }

            return null;
        }

        public static string? TryOfficeBusinesses(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !CourseRun.IsSchoolOpen(current.Hour))
            {
                return null;
            }

            var ownedLots = OwnedLots(current);
            var gymCount = Where.GymCount(ownedLots);
            var hqFitted = HeadquartersFitted(current);
            var diplomaDone = CourseBridge.HasDiploma(OfficeLeap.DiplomaSlug);
            if (!OfficeLeap.NeedsDiploma(gymCount, hqFitted, diplomaDone))
            {
                return null;
            }

            var owned = OwnedStoreHealth(current);
            foreach (var row in owned)
            {
                if (row == null || !SplitPlace(row.Place, out var street, out var number))
                {
                    continue;
                }

                return ReleaseCourse(
                    localAppData,
                    current,
                    street,
                    number,
                    OfficeLeap.DiplomaSlug,
                    HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
            }

            return ReleaseCourse(
                localAppData,
                current,
                "",
                0,
                OfficeLeap.DiplomaSlug,
                HqGate.MayAdvance(Autopilot.Enabled, Autopilot.StallPaused, Autopilot.DryRun));
        }

        public static string? TryFitOut(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return null;
            }

            BuildingRegistration? target = null;
            BuildingRegistration? bareBuilding = null;
            string place = "";
            FitOutProgress? progress = null;
            var sites = new List<FitOutSite>();
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || !building.RentedByPlayer
                    || string.IsNullOrEmpty(building.StreetName)
                    || building.StreetNumber <= 0
                    || HomeRent.SkipStoreWork(building.GetBuildingType()))
                {
                    continue;
                }

                var family = StoreFamily.For(building.businessTypeName ?? "");
                var goods = family == "specialty"
                    || family == "food"
                    || family == "durables"
                    || family == "service";
                var bare = BareLease.IsEmptyType(building.businessTypeName);
                if (!goods && Modes.FitOut(building.businessTypeName).Length == 0 && !bare)
                {
                    continue;
                }

                var flagship = building as BuildingRegistration;
                if (flagship != null
                    && (RetailFlagship.SkipStarterFitOut(
                        flagship.businessTypeName,
                        RetailFlagshipBridge.SizeOf(flagship),
                        flagship.customerCapacity > 0
                            ? flagship.customerCapacity
                            : RetailFlagship.Capacity)
                        || JewelryFlagship.SkipStarterFitOut(
                            flagship.businessTypeName,
                            RetailFlagshipBridge.SizeOf(flagship),
                            flagship.customerCapacity > 0
                                ? flagship.customerCapacity
                                : JewelryFlagship.Capacity)))
                {
                    continue;
                }

                var row = FitProgress(localAppData, building);
                if (bare && bareBuilding == null)
                {
                    bareBuilding = building;
                }

                sites.Add(
                    new FitOutSite(
                        building.StreetName,
                        building.StreetNumber,
                        bare,
                        bare ? FitOutProgress.Bare() : row));
                if (!bare
                    && row.LayoutLoaded
                    && row.OpsAssigned
                    && row.CapacityMatched
                    && row.ContractSigned
                    && row.CashierHired)
                {
                    continue;
                }

                if (target != null)
                {
                    continue;
                }

                target = building;
                place = building.StreetName
                    + " "
                    + building.StreetNumber.ToString(CultureInfo.InvariantCulture);
                progress = bare ? FitOutProgress.Bare() : row;
            }

            var opsPlace = FitOut.PlaceNeedingOps(sites);
            if (opsPlace.Length > 0 && opsPlace != place)
            {
                foreach (var building in current.BuildingRegistrations)
                {
                    if (building == null
                        || !building.RentedByPlayer
                        || string.IsNullOrEmpty(building.StreetName)
                        || building.StreetNumber <= 0)
                    {
                        continue;
                    }

                    var candidate = building.StreetName
                        + " "
                        + building.StreetNumber.ToString(CultureInfo.InvariantCulture);
                    if (candidate != opsPlace)
                    {
                        continue;
                    }

                    target = building;
                    place = opsPlace;
                    progress = FitProgress(localAppData, building);
                    break;
                }
            }

            var owned = OwnedStoreHealth(current);
            if (bareBuilding != null)
            {
                var barePlace = bareBuilding.StreetName
                    + " "
                    + bareBuilding.StreetNumber.ToString(CultureInfo.InvariantCulture);
                var barePriors = 0;
                foreach (var health in owned)
                {
                    if (health != null && health.Place != barePlace)
                    {
                        barePriors++;
                    }
                }

                var barePick = FitOut.BareLot(owned, sites, CourseBridge.Required(barePriors));
                if (barePick.Gate.Length > 0)
                {
                    var held = ReleaseCourse(
                        localAppData,
                        current,
                        bareBuilding.StreetName ?? "",
                        bareBuilding.StreetNumber,
                        barePick.Gate);
                    if (held != null)
                    {
                        return held;
                    }

                    barePick = FitOut.BareLot(owned, sites, "");
                    if (barePick.Gate.Length > 0)
                    {
                        return CourseGate.Record(
                            localAppData,
                            barePick.Gate,
                            current.Day,
                            bareBuilding.StreetName ?? "",
                            bareBuilding.StreetNumber);
                    }

                    if (barePick.Chosen)
                    {
                        var bareLine = RunFitOutStep(
                            localAppData,
                            current,
                            bareBuilding,
                            barePick.Place,
                            barePick);
                        if (bareLine == null)
                        {
                            return null;
                        }

                        SceneCache.Forget();
                        FitOut.Record(localAppData, barePick, current.Day);
                        return bareLine;
                    }
                }
            }

            if (target == null || progress == null || place.Length == 0)
            {
                return null;
            }

            var priors = new List<StoreHealth>();
            foreach (var health in owned)
            {
                if (health != null && health.Place != place)
                {
                    priors.Add(health);
                }
            }

            var pick = FitOut.Decide(priors, place, progress, CourseBridge.Required(priors.Count));
            if (!pick.Chosen)
            {
                if (pick.Gate.Length == 0)
                {
                    return null;
                }

                var held = ReleaseCourse(
                    localAppData,
                    current,
                    target.StreetName ?? "",
                    target.StreetNumber,
                    pick.Gate);
                if (held != null)
                {
                    return held;
                }

                pick = FitOut.Decide(priors, place, progress, "");
                if (!pick.Chosen)
                {
                    if (pick.Gate.Length > 0)
                    {
                        return CourseGate.Record(
                            localAppData,
                            pick.Gate,
                            current.Day,
                            target.StreetName ?? "",
                            target.StreetNumber);
                    }

                    return null;
                }
            }

            var line = RunFitOutStep(localAppData, current, target, place, pick);
            if (line == null)
            {
                return null;
            }

            SceneCache.Forget();
            FitOut.Record(localAppData, pick, current.Day);
            return line;
        }

        public static string? TryLoan(BankLoanWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current, current.Day))
            {
                return null;
            }

            var opsSeen = LastOps(localAppData, out _, out _, out var opsSkipped);
            var cashierSeen = LastCashier(localAppData, out _, out _, out var cashierSkipped);
            if (!BankLoan.SetupReady(opsSeen, cashierSeen))
            {
                return null;
            }

            if ((opsSeen && opsSkipped) || (cashierSeen && cashierSkipped && !opsSeen))
            {
                watch.Mark(current, current.Day);
                return null;
            }

            var step = NextPlaybook(localAppData);
            if (step == null
                || !step.Chosen
                || step.Kind != "money"
                || !step.Detail.StartsWith("loan ", StringComparison.Ordinal))
            {
                return null;
            }

            watch.Mark(current, current.Day);
            return ExecuteLoan(localAppData, step.Detail) ? step.Detail : "";
        }

        public static string? TryDemand(StaffDemandWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current))
            {
                return null;
            }

            DemandPick? cleared = null;
            foreach (var row in StaffDemandBridge.Due())
            {
                var pick = StaffDemand.Clear(row.unmetDays, row.demand, row.employeeId, GameApi.Live());
                if (!pick.Cleared)
                {
                    continue;
                }

                if (!StaffDemandBridge.Live(pick))
                {
                    continue;
                }

                cleared = pick;
                break;
            }

            watch.Mark(current);
            if (cleared == null)
            {
                return "";
            }

            return StaffDemand.Record(localAppData, cleared, current.Day);
        }

        public static string? TryDesk(DeskWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current.Day))
            {
                return null;
            }

            var line = DeskDemandBridge.Live(localAppData, current, out var waiting, out var seen);
            if (seen && !waiting)
            {
                watch.Mark(current.Day);
            }

            return line;
        }

        public static string? TryFacility(FacilityWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current.Day))
            {
                return null;
            }

            var line = FacilityDemandBridge.Live(localAppData, current, out var waiting, out var seen);
            if (seen && !waiting)
            {
                watch.Mark(current.Day);
            }

            return line;
        }

        public static string? TryDeliveryPad(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return null;
            }

            string? written = null;
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || !building.RentedByPlayer
                    || HomeRent.SkipStoreWork(building.GetBuildingType())
                    || !DeliveryPad.ReadyForPad(building.businessTypeName, building.Layout, DeliveryPadBridge.HasNonPadItems(building))
                    || string.IsNullOrEmpty(building.StreetName)
                    || building.StreetNumber <= 0
                    || DeliveryPad.Kept(localAppData, building.StreetName, building.StreetNumber))
                {
                    continue;
                }

                DeliveryPadBridge.Ensure(
                    building,
                    out var spots,
                    out var trucks,
                    out var dropped,
                    out var placed,
                    out var fromBlueprint);
                if (!DeliveryPad.Accept(fromBlueprint, spots, trucks))
                {
                    continue;
                }

                written = DeliveryPad.Record(
                    localAppData,
                    DeliveryPad.Line(current.Day, building.StreetName, building.StreetNumber, spots, trucks, dropped, placed));
            }

            return written;
        }

        public static string? TryTax(TaxBillWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current, current.Day))
            {
                return null;
            }

            return PayAssessedTax(localAppData);
        }

        private static string? PayAssessedTax(string localAppData)
        {
            var current = SaveGameManager.Current;
            if (current == null || string.IsNullOrEmpty(localAppData))
            {
                return null;
            }

            var gate = new TaxBillWatch();
            if (!gate.Due(current, current.Day))
            {
                return null;
            }

            gate.Mark(current, current.Day);
            var due = TaxBillBridge.Due();
            var wealth = Helpers.PlayerHelper.GetPersonalWealth();
            var cash = ToMoney(wealth.cash);
            var cost = Operating(current);
            var policy = TaxPolicy.DecidePayment(
                cash,
                cost,
                due.current,
                due.back,
                daysUntilDue: TaxBillBridge.DaysUntilDue(current.Day));
            if (!policy.Chosen)
            {
                if (due.current <= 0m && due.back <= 0m)
                {
                    return "";
                }

                var held = TaxPolicy.HoldLine(current.Day);
                LoadLog.AppendRaw(LoadLog.CeoLogPath(localAppData), held + Environment.NewLine);
                return held;
            }

            var amounts = TaxPolicy.Amounts(policy);
            var paid = TaxBill.Pay(amounts.current, amounts.back, GameApi.Live());
            if (!paid.Paid || !TaxBillBridge.Live(paid))
            {
                return "";
            }

            return TaxBill.Record(localAppData, paid, current.Day);
        }

        public static string? TryMarketing(MarketingWatch watch, TimeAdvanceWatch time, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return null;
            }

            var owned = OwnedMarketingFacts(current);
            var pending = new List<MarketingStoreFacts>();
            foreach (var store in owned)
            {
                if (store == null)
                {
                    continue;
                }

                if (store.AlreadyActive)
                {
                    watch.MarkStarted(current, store.Place);
                    continue;
                }

                if (watch.StartDue(current, store.Place))
                {
                    pending.Add(store);
                }
            }

            TrackRunwayHolds(current, owned, pending);

            var dueStop = Marketing.NextStop(owned, GameApi.Live());
            if (dueStop.Stopped)
            {
                var stopPlace = dueStop.Street + " " + dueStop.Number.ToString(CultureInfo.InvariantCulture);
                if (!MarketingBridge.Stop(dueStop))
                {
                    return "";
                }

                watch.MarkStopped(current, stopPlace);
                return Marketing.RecordStop(localAppData, dueStop, current.Day);
            }

            if (pending.Count > 0)
            {
                var started = Marketing.NextUnheld(
                    pending,
                    HasLoan(localAppData),
                    GameApi.Live(),
                    (placeKey, reason) => watch.HoldDue(current, placeKey, reason));
                var place = started.Street + " " + started.Number.ToString(CultureInfo.InvariantCulture);
                if (!started.Started || !MarketingBridge.Start(started))
                {
                    if (started.Reason.Length > 0
                        && watch.HoldDue(current, place, started.Reason))
                    {
                        watch.MarkHeld(current, place, started.Reason);
                        return Marketing.RecordHeld(localAppData, started, current.Day);
                    }

                    return null;
                }

                watch.MarkStarted(current, place);
                return Marketing.RecordStart(localAppData, started, current.Day);
            }

            _ = time;
            return null;
        }

        public static string? TryTakeover(MarketingWatch marketing, RivalTakeoverWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !watch.Due(current) || !HasLoan(localAppData))
            {
                return null;
            }

            string street;
            int number;
            decimal offer;
            decimal profit;
            var pending = RivalTakeoverBridge.Pending();
            if (pending != null)
            {
                street = pending.Value.street;
                number = pending.Value.number;
                offer = pending.Value.offer;
                profit = pending.Value.dailyProfit;
            }
            else if (marketing != null
                && !marketing.Active(current)
                && !marketing.StartDue(current)
                && LastRent(localAppData, out street, out number))
            {
                offer = 1000m;
                profit = 10m;
            }
            else
            {
                return null;
            }

            var declined = RivalTakeover.Decline(
                offer,
                profit,
                street,
                number,
                alreadyDeclined: false,
                GameApi.Live());
            watch.Mark(current);
            if (!declined.Declined)
            {
                return "";
            }

            RivalTakeoverBridge.Decline(declined);
            return RivalTakeover.Record(localAppData, declined, current.Day);
        }

        public static string? TryTime(TimeAdvanceWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return null;
            }

            var current = SaveGameManager.Current;
            // Keep the watch due after WeekDays. The clock is activity speed, and it stays on across days.
            if (current == null || !TimeAdvance.KeepSkipping(watch, current))
            {
                return null;
            }

            // A loaded save is a new object. A wait aimed at the previous save's next day must not block start.
            if (watch.Bind(current))
            {
                _loanScanned = false;
            }

            watch.Arrive(current.Day);

            TimeAdvanceBridge.EnsureLivingSpender();
            var needs = TimeAdvanceBridge.Read();
            PaidSurvival.RecordNeeds(localAppData, needs, current.Day);
            if (TimeAdvance.CareReady(TimeAdvanceBridge.SceneSettled(), TimeAdvanceBridge.TopBarReady()))
            {
                TimeAdvanceBridge.KeepHappy();
                needs = TimeAdvanceBridge.Read();
            }

            if (TimeAdvance.BelowFloor(needs))
            {
                if (!TimeAdvance.CareReady(TimeAdvanceBridge.SceneSettled(), TimeAdvanceBridge.TopBarReady()))
                {
                    return null;
                }

                var care = TimeAdvance.Care(needs, GameApi.Live());
                if (!care.Due || !PaidSurvivalBridge.Care(localAppData, care, current.Day))
                {
                    return null;
                }

                TimeAdvance.RecordCare(localAppData, care, current.Day);
                var after = TimeAdvanceBridge.Read();
                return PaidSurvival.Record(
                    localAppData,
                    PaidSurvival.AfterCare(
                        PaidSurvival.Decide(needs, Cash(current), GameApi.Live()),
                        after),
                    current.Day);
            }

            var allowed = TimeAdvance.SkipWanted(
                TimeAdvanceBridge.Paused(),
                ReadyToSkip(localAppData, current.Day, watch));
            var action = TimeAdvanceBridge.Sync(localAppData, allowed, "frame");
            if ((action == "start" || TimeAdvanceBridge.Skipping()) && !watch.Waiting(current.Day))
            {
                watch.WaitFor(current.Day + 1);
            }

            return action == "hold" ? null : action;
        }

        private static bool _loanScanned;
        private static bool _loanLogged;

        private static bool ReadyToSkip(string localAppData, int day, TimeAdvanceWatch watch)
        {
            var dayReady = TimeAdvance.ReadyToSkip(saveHasLoan: false, logRecorded: false, day);
            if (!dayReady || day > 1)
            {
                return TimeAdvance.SkipAllowed(day, dayReady, openingDone: true, settled: true);
            }

            var layout = CeoLedger.TryOpeningLayout(localAppData, out var street, out var number, out var layoutSkip)
                && !layoutSkip;
            var ops = CeoLedger.TryOps(localAppData, out _, out _, out var opsSkip) && !opsSkip;
            var signed = CeoLedger.TryContract(localAppData, out _, out _, out var contractSkip) && !contractSkip;
            var needsContract = true;
            var current = SaveGameManager.Current;
            if (layout && current != null)
            {
                var building = FindRented(current, street, number);
                if (building != null)
                {
                    needsContract = TimeAdvance.NeedsContract(building.businessTypeName);
                }
            }

            var openingDone = TimeAdvance.StarterOpeningDone(layout, ops, signed, needsContract);
            watch.NoteOpening(openingDone);
            var holdReason = TimeAdvance.Day1SkipHoldReason(
                layout, ops, signed, watch.OpeningSettleFrames, needsContract);
            var settled = TimeAdvance.OpeningSettled(openingDone, watch.OpeningSettleFrames);
            if (holdReason.Length > 0)
            {
                TimeAdvance.RecordHeld(localAppData, day, holdReason);
            }

            return TimeAdvance.SkipAllowed(day, dayReady, openingDone, settled);
        }

        private static bool HasLoan(string localAppData)
        {
            if (BankLoanBridge.HasLoan())
            {
                return true;
            }

            if (_loanScanned)
            {
                return _loanLogged;
            }

            _loanScanned = true;
            var path = LoadLog.CeoLogPath(localAppData);
            if (File.Exists(path))
            {
                foreach (var line in LoadLog.ReadAllLines(path))
                {
                    if (line.StartsWith("loan.taken ", System.StringComparison.Ordinal))
                    {
                        _loanLogged = true;
                        break;
                    }
                }
            }

            return _loanLogged;
        }

        private static bool LastContract(string localAppData, out string street, out int number, out bool skipped)
        {
            return CeoLedger.TryContract(localAppData, out street, out number, out skipped);
        }

        private static bool LastCashier(string localAppData, out string street, out int number, out bool skipped)
        {
            return CeoLedger.TryCashier(localAppData, out street, out number, out skipped);
        }

        private static bool LastOps(string localAppData, out string street, out int number, out bool skipped)
        {
            return CeoLedger.TryOps(localAppData, out street, out number, out skipped);
        }

        private static bool LastLayout(string localAppData, out string street, out int number, out bool skipped)
        {
            return CeoLedger.TryLayout(localAppData, out street, out number, out skipped);
        }

        private static BuildingRegistration? FindRented(GameInstance current, string street, int number)
        {
            if (current.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.StreetName == street
                    && registration.StreetNumber == number
                    && registration.RentedByPlayer)
                {
                    return registration;
                }
            }

            return null;
        }

        private static bool LastRent(string localAppData, out string street, out int number)
        {
            return CeoLedger.TryRent(localAppData, out street, out number);
        }

        private static List<MarketingStoreFacts> OwnedMarketingFacts(GameInstance current)
        {
            return OwnedMarketingFacts(current, OwnedStoreHealth(current));
        }

        private static List<MarketingStoreFacts> OwnedMarketingFacts(
            GameInstance current,
            IReadOnlyList<StoreHealth>? health)
        {
            var facts = new List<MarketingStoreFacts>();
            if (health == null)
            {
                return facts;
            }

            foreach (var row in health)
            {
                if (row == null || row.Untyped || !SplitPlace(row.Place, out var street, out var number))
                {
                    continue;
                }

                var staffed = row.Staffed;
                var building = FindRented(current, street, number);
                if (building != null && MarketingBridge.HasRegisters(building))
                {
                    staffed = MarketingMiss.DayStaffed(
                        true,
                        MarketingBridge.StaffedRegisterCap(building, current.Day),
                        row.Staffed);
                }

                var store = MarketingBridge.FactsLive(
                        street,
                        number,
                        Marketing.DoorOpen(row.Open, row.ScheduledOpen),
                        staffed,
                        MarketingBridge.HasCampaign(street, number),
                        row.Customers,
                        row.Revenue);
                AttachRunway(store, street, number);
                facts.Add(store);
            }

            return facts;
        }

        private static BuildingRegistration? FindLot(GameInstance current, string street, int number)
        {
            if (current.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.StreetName == street
                    && registration.StreetNumber == number
                    && registration.RentedByPlayer
                    && string.IsNullOrEmpty(registration.BusinessName))
                {
                    return registration;
                }
            }

            return null;
        }

        private static void QuoteBill(string localAppData, BuildingRegistration registration, StarterPick chosen, int day)
        {
            var entranceFee = BusinessTypeBridge.EntranceFee(chosen.BusinessType);
            var market = 0m;
            if ((chosen.BusinessType ?? "") == BusinessTypes.Gym)
            {
                var item = Modes.Fee(chosen.BusinessType, entranceFee);
                market = MarketPriceBridge.District(item, registration.Neighborhood);
            }

            var quote = Modes.Standard(chosen.BusinessType, entranceFee, market);
            if (!quote.Chosen)
            {
                return;
            }

            BillBridge.Live(registration, quote);
            Modes.Record(localAppData, quote, day);
        }

        private static readonly Dictionary<string, int> FluidCooldown = new Dictionary<string, int>(StringComparer.Ordinal);

        private static void SignGymDrinks(string localAppData, GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || (registration.businessTypeName ?? "") != BusinessTypes.Gym)
                {
                    continue;
                }

                var street = registration.StreetName ?? "";
                var number = registration.StreetNumber;
                var fitted = StoreOpsBridge.HasItems(registration);
                var already = WholesalerBridge.HasContract(street, number);
                if (!GymDrinks.Decide(fitted, cash, reserve, already))
                {
                    continue;
                }

                var rented = new BuildingRent(street, number, true, "");
                var chosen = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live(), BusinessTypes.Gym);
                var signed = Wholesaler.Sign(rented, chosen, GymDrinks.Offers(), alreadySigned: false, GameApi.Live());
                if (!signed.Signed)
                {
                    continue;
                }

                if (!WholesalerBridge.Live(signed, BusinessTypes.Gym))
                {
                    Wholesaler.Miss(localAppData, signed, current.Day);
                    continue;
                }

                Wholesaler.Record(localAppData, signed, current.Day);
                GymDrinks.Record(localAppData, signed, current.Day);
                SeedDrinkPrices(localAppData, current, registration);
            }

            RestoreGymDrinks(localAppData, current, Holds(current), null);
        }

        private static List<StoreFridge> ReadFridges(GameInstance current)
        {
            var rows = new List<StoreFridge>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || (registration.businessTypeName ?? "") != BusinessTypes.Gym)
                {
                    continue;
                }

                var place = Place(registration);
                var cargo = FixtureCargo(registration);
                foreach (var item in GymDrinks.Stock())
                {
                    cargo.TryGetValue(item, out var onHand);
                    rows.Add(new StoreFridge(place, item, onHand));
                }
            }

            return rows;
        }

        private static void RestoreGymDrinks(
            string localAppData,
            GameInstance current,
            IReadOnlyList<WarehouseHold> holds,
            IReadOnlyList<DailyUnits>? sales)
        {
            if (current.BuildingRegistrations == null)
            {
                return;
            }

            var cash = ToMoney(current.Money);
            var reserve = Money.Reserve(Operating(current), RestockBridge.PendingDue(current));
            if (cash <= reserve + GymDrinks.CashBuffer)
            {
                return;
            }

            var importHub = FindOwnedWarehouse(current);
            var hubKey = importHub == null ? "" : WarehouseKey(importHub);
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || (registration.businessTypeName ?? "") != BusinessTypes.Gym
                    || !StoreOpsBridge.HasItems(registration))
                {
                    continue;
                }

                var street = registration.StreetName ?? "";
                var number = registration.StreetNumber;
                var place = Place(registration);
                var cargo = FixtureCargo(registration);
                var missing = false;
                foreach (var item in GymDrinks.Stock())
                {
                    cargo.TryGetValue(item, out var fridge);
                    var daily = sales == null ? 1 : DailyBurn(sales, place, item);
                    var importOnHand = importHub == null
                        ? 0
                        : HoldAmount(holds, hubKey, importHub, item);
                    var typed = FindTypedHub(current, BusinessTypes.Gym);
                    var typedKey = typed == null ? "" : WarehouseKey(typed);
                    var typedOnHand = typed == null ? 0 : HoldAmount(holds, typedKey, typed, item);
                    var home = TypedHub.HomeWarehouse(
                        BusinessTypes.Gym,
                        typedKey,
                        hubKey,
                        typedOnHand,
                        daily,
                        importOnHand,
                        fridge);
                    var hubOnHand = TypedHub.CoverOnHand(home, typedKey, typedOnHand, importOnHand);
                    if (GymDrinks.ShouldRestore(
                        WholesalerBridge.HasItem(street, number, item),
                        fridge,
                        hubOnHand,
                        daily))
                    {
                        missing = true;
                        break;
                    }
                }

                if (!missing)
                {
                    continue;
                }

                var rented = new BuildingRent(street, number, true, "");
                var chosen = Starter.Choose(Starter.Catalog(), alreadyOpen: false, GameApi.Live(), BusinessTypes.Gym);
                var signed = Wholesaler.Sign(rented, chosen, GymDrinks.Offers(), alreadySigned: false, GameApi.Live());
                if (!signed.Signed)
                {
                    continue;
                }

                if (!WholesalerBridge.Live(signed, BusinessTypes.Gym))
                {
                    Wholesaler.Miss(localAppData, signed, current.Day);
                    continue;
                }

                Wholesaler.Record(localAppData, signed, current.Day);
                GymDrinks.Record(localAppData, signed, current.Day);
            }
        }

        private static void RestoreFlagshipBags(
            string localAppData,
            GameInstance current,
            IReadOnlyList<WarehouseHold> holds,
            IReadOnlyList<DailyUnits> sales,
            string phase = "restock")
        {
            if (current?.BuildingRegistrations == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var importHub = FindOwnedWarehouse(current);
            var hubKey = importHub == null ? "" : WarehouseKey(importHub);
            var typed = FindTypedHub(current, BusinessTypes.ClothingStore);
            var typedKey = typed == null ? "" : WarehouseKey(typed);
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || registration.businessTypeName != RetailFlagship.Type)
                {
                    continue;
                }

                if (!RetailFlagship.IsFlagshipLot(
                    RetailFlagshipBridge.SizeOf(registration),
                    registration.customerCapacity > 0 ? registration.customerCapacity : RetailFlagship.Capacity))
                {
                    continue;
                }

                var street = registration.StreetName ?? "";
                var number = registration.StreetNumber;
                var place = Place(registration);
                var daily = DailyBurn(sales, place, Wholesaler.PaperBag);
                var importOnHand = importHub == null
                    ? 0
                    : HoldAmount(holds, hubKey, importHub, Wholesaler.PaperBag);
                var typedOnHand = typed == null
                    ? 0
                    : HoldAmount(holds, typedKey, typed, Wholesaler.PaperBag);
                var cargo = FixtureCargo(registration);
                cargo.TryGetValue(Wholesaler.PaperBag, out var shelfBags);
                var homeOnHand = TypedHub.CoverOnHand(
                    TypedHub.HomeWarehouse(
                        BusinessTypes.ClothingStore,
                        typedKey,
                        hubKey,
                        typedOnHand,
                        daily,
                        importOnHand),
                    typedKey,
                    typedOnHand,
                    importOnHand);

                if (WholesalerBridge.HasItem(street, number, Wholesaler.PaperBag)
                    && TypedHub.DropWholesalerBridge(homeOnHand, daily))
                {
                    ConnectBridge.DropStoreItem(
                        current, street, number, Wholesaler.PaperBag, localAppData, phase, EdgeGate.Drop(homeOnHand, daily));
                    continue;
                }

                var days = DemandProjection.RunwayDays(current.Day, current.Hour);
                if (!TypedHub.NeedWholesalerBridge(importOnHand, typedOnHand, daily, shelfBags, days))
                {
                    continue;
                }

                var rented = new BuildingRent(street, number, true, "");
                var chosen = Wholesaler.ClothingPaperBagPick(GameApi.Live());
                var signed = Wholesaler.Sign(
                    rented,
                    chosen,
                    Wholesaler.ClothingPaperBagOffers(),
                    alreadySigned: false,
                    GameApi.Live());
                if (!signed.Signed)
                {
                    continue;
                }

                if (!WholesalerBridge.Live(signed, BusinessTypes.ClothingStore, paperBagOnly: true))
                {
                    continue;
                }

                LoadLog.AppendRaw(
                    LoadLog.CeoLogPath(localAppData),
                    "contract.bridge version=" + LoadLog.Version
                        + " day=" + current.Day.ToString(CultureInfo.InvariantCulture)
                        + " hour=" + current.Hour.ToString(CultureInfo.InvariantCulture)
                        + " phase=" + phase + " store=" + place
                        + " item=" + Wholesaler.PaperBag
                        + " importOnHand=" + importOnHand.ToString(CultureInfo.InvariantCulture)
                        + " typedOnHand=" + typedOnHand.ToString(CultureInfo.InvariantCulture)
                        + " days=" + days.ToString(CultureInfo.InvariantCulture)
                        + DemandProjection.Evidence(sales, place, Wholesaler.PaperBag)
                        + Environment.NewLine);
            }
        }

        private static void SeedDrinkPrices(
            string localAppData,
            GameInstance current,
            BuildingRegistration registration)
        {
            foreach (var item in GymDrinks.Stock())
            {
                if (CoverPrice(registration, item) > 0m)
                {
                    continue;
                }

                var market = MarketPriceBridge.District(item, registration.Neighborhood);
                if (market <= 0m)
                {
                    continue;
                }

                var quote = new PricePick(item, decimal.Round(market * GymCover.SeedFactor, 2, MidpointRounding.AwayFromZero), true);
                if (!quote.Chosen || quote.Price <= 0m)
                {
                    continue;
                }

                BillBridge.Live(registration, quote);
                Modes.Record(localAppData, quote, current.Day);
            }
        }

        private static void ClimbGymCovers(string localAppData, GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return;
            }

            var listings = CompetitorListings(current);
            var stage = PricingStage(current);
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || !registration.RentedByPlayer)
                {
                    continue;
                }

                var family = StoreFamily.For(registration.businessTypeName ?? "");
                if (!FluidPricing.PricesOwnedFamily(family))
                {
                    continue;
                }

                foreach (var item in OwnedPriceItems(registration))
                {
                    PriceOwnedSku(localAppData, current, registration, item, family, stage, listings);
                }
            }
        }

        private static void PriceOwnedSku(
            string localAppData,
            GameInstance current,
            BuildingRegistration registration,
            string item,
            string? family,
            int stage,
            IReadOnlyList<CompetitorPrice> listings)
        {
            var market = MarketPriceBridge.District(item, registration.Neighborhood);
            var ceiling = MarketPriceBridge.HighestAcceptable(item, registration.Neighborhood);
            var currentPrice = CoverPrice(registration, item);
            var satisfaction = registration.satisfaction == null ? 0m : registration.satisfaction.overall;
            var key = CoverKey(registration, item);
            FluidCooldown.TryGetValue(key, out var cooldown);
            CoverUnits(registration, item, current.Day, out var priorUnits, out var currentUnits);
            var trials = CoverTrials(registration, item);
            var competitor = FluidPricing.CompetitorLowest(registration.Neighborhood, item, listings);
            var spike = SupplySpikeBridge.Read(item, registration.Neighborhood);
            var capacity = registration.customerCapacity > 0 ? registration.customerCapacity : 1;
            var peak = currentUnits < capacity ? currentUnits : capacity;
            var utilization = FluidPricing.CapacityUtilization(peak, capacity, capacity);
            var rent = Convert.ToDecimal(registration.RentPerDay, CultureInfo.InvariantCulture);
            var storeUnits = StoreDayUnits(registration, current.Day);
            var floor = FluidPricing.OwnedFloor(
                family,
                stage,
                unitCost: 0m,
                dailyRent: rent,
                dailyWages: 0m,
                dailyStoreUnits: storeUnits);
            var gymCover = item == Modes.Fee(
                registration.businessTypeName,
                BusinessTypeBridge.EntranceFee(registration.businessTypeName));
            FluidPricePick next;
            if (gymCover)
            {
                var owns = MarketPriceBridge.PricingOwns(registration.Neighborhood);
                var seedFloor = market > 0m
                    ? decimal.Round(market * GymCover.SeedFactor, 2, MidpointRounding.AwayFromZero)
                    : currentPrice;
                if (seedFloor > floor)
                {
                    floor = seedFloor;
                }

                next = GymCover.Night(
                    currentPrice,
                    market,
                    satisfaction,
                    owns,
                    ceiling: ceiling,
                    priorUnits: priorUnits,
                    currentUnits: currentUnits,
                    cooldownRemaining: cooldown,
                    trials: trials,
                    entranceFee: BusinessTypeBridge.EntranceFee(registration.businessTypeName),
                    competitor: competitor,
                    utilization: utilization);
            }
            else
            {
                if (currentPrice <= 0m)
                {
                    var seed = decimal.Round(market * FluidPricing.SeedFactor, 2, MidpointRounding.AwayFromZero);
                    if (seed <= 0m)
                    {
                        FluidCooldown[key] = cooldown;
                        return;
                    }

                    next = new FluidPricePick(
                        item,
                        0m,
                        seed > floor ? seed : floor,
                        true,
                        true,
                        FluidPricing.ModeSeedMarket,
                        0);
                }
                else
                {
                    next = FluidPricing.Decide(
                        item,
                        currentPrice,
                        unitCost: 0m,
                        floor: floor,
                        ceiling: ceiling,
                        market: market,
                        priorUnits: priorUnits,
                        currentUnits: currentUnits,
                        satisfaction: satisfaction,
                        cooldownRemaining: cooldown,
                        trials: trials,
                        competitor: competitor,
                        utilization: utilization,
                        primarySku: true,
                        shortage: spike.Shortage,
                        backorder: spike.Backorder);
                }
            }

            FluidCooldown[key] = next.CooldownRemaining;
            if (!next.Chosen || !next.Wrote)
            {
                return;
            }

            var quote = next.AsPricePick();
            BillBridge.Live(registration, quote);
            if (gymCover)
            {
                Modes.Record(localAppData, quote, current.Day);
            }

            FluidPricing.Record(
                localAppData,
                next,
                current.Day,
                registration.Neighborhood,
                floor: floor,
                market: market,
                ceiling: ceiling,
                competitor: competitor,
                utilization: utilization,
                satisfaction: satisfaction);
        }

        private static List<CompetitorPrice> CompetitorListings(GameInstance current)
        {
            var listings = new List<CompetitorPrice>();
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || registration.retailPrices == null)
                {
                    continue;
                }

                foreach (var row in registration.retailPrices)
                {
                    if (row == null || string.IsNullOrEmpty(row.itemName) || row.price <= 0f)
                    {
                        continue;
                    }

                    listings.Add(
                        new CompetitorPrice(
                            registration.Neighborhood ?? "",
                            row.itemName,
                            Convert.ToDecimal(row.price, CultureInfo.InvariantCulture),
                            registration.RentedByPlayer));
                }
            }

            return listings;
        }

        private static int PricingStage(GameInstance current)
        {
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && (registration.businessTypeName ?? "") == BusinessTypes.Headquarters)
                {
                    return 2;
                }
            }

            return 1;
        }

        private static List<string> OwnedPriceItems(BuildingRegistration registration)
        {
            var items = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (registration.retailPrices != null)
            {
                foreach (var row in registration.retailPrices)
                {
                    if (row == null || string.IsNullOrEmpty(row.itemName) || !seen.Add(row.itemName))
                    {
                        continue;
                    }

                    items.Add(row.itemName);
                }
            }

            if ((registration.businessTypeName ?? "") == BusinessTypes.Gym)
            {
                var cover = Modes.Fee(
                    registration.businessTypeName,
                    BusinessTypeBridge.EntranceFee(registration.businessTypeName));
                if (cover.Length > 0 && seen.Add(cover))
                {
                    items.Add(cover);
                }

                foreach (var drink in GymDrinks.Stock())
                {
                    if (seen.Add(drink))
                    {
                        items.Add(drink);
                    }
                }
            }

            return items;
        }

        private static string CoverKey(BuildingRegistration registration, string item)
        {
            return (registration.StreetName ?? "")
                + "|"
                + registration.StreetNumber.ToString(CultureInfo.InvariantCulture)
                + "|"
                + item;
        }

        private static void CoverUnits(
            BuildingRegistration registration,
            string item,
            int today,
            out int priorUnits,
            out int currentUnits)
        {
            priorUnits = 0;
            currentUnits = 0;
            if (registration.orderHistory == null || string.IsNullOrEmpty(item))
            {
                return;
            }

            var priorDay = 0;
            var currentDay = 0;
            foreach (var entry in registration.orderHistory)
            {
                if (entry == null || entry.itemSales == null || entry.dayNumber <= 0)
                {
                    continue;
                }

                var units = 0;
                foreach (var sale in entry.itemSales)
                {
                    if (sale != null && sale.itemName == item)
                    {
                        units += sale.amountSold;
                    }
                }

                if (units <= 0)
                {
                    continue;
                }

                if (entry.dayNumber >= currentDay)
                {
                    priorDay = currentDay;
                    priorUnits = currentUnits;
                    currentDay = entry.dayNumber;
                    currentUnits = units;
                }
                else if (entry.dayNumber >= priorDay)
                {
                    priorDay = entry.dayNumber;
                    priorUnits = units;
                }
            }

            if (currentDay > 0 && currentDay < today && priorUnits == 0)
            {
                priorUnits = currentUnits;
            }
        }

        private static int StoreDayUnits(BuildingRegistration registration, int today)
        {
            if (registration.orderHistory == null)
            {
                return 0;
            }

            var latestDay = 0;
            foreach (var entry in registration.orderHistory)
            {
                if (entry == null || entry.dayNumber <= 0 || entry.dayNumber >= today)
                {
                    continue;
                }

                if (entry.dayNumber > latestDay)
                {
                    latestDay = entry.dayNumber;
                }
            }

            if (latestDay <= 0)
            {
                return 0;
            }

            var units = 0;
            foreach (var entry in registration.orderHistory)
            {
                if (entry == null || entry.itemSales == null || entry.dayNumber != latestDay)
                {
                    continue;
                }

                foreach (var sale in entry.itemSales)
                {
                    if (sale != null && sale.amountSold > 0)
                    {
                        units += sale.amountSold;
                    }
                }
            }

            return units;
        }

        private static List<ItemSoldPerPriceEntry> CoverTrials(BuildingRegistration registration, string item)
        {
            var trials = new List<ItemSoldPerPriceEntry>();
            if (registration.orderHistory == null || string.IsNullOrEmpty(item))
            {
                return trials;
            }

            foreach (var entry in registration.orderHistory)
            {
                if (entry == null || entry.itemSales == null)
                {
                    continue;
                }

                foreach (var sale in entry.itemSales)
                {
                    if (sale == null || sale.itemName != item)
                    {
                        continue;
                    }

                    if (sale.itemSoldBreakdownEntries == null || sale.itemSoldBreakdownEntries.Length == 0)
                    {
                        if (sale.amountSold > 0 && sale.totalPrice > 0f)
                        {
                            var unit = sale.totalPrice / sale.amountSold;
                            trials.Add(new ItemSoldPerPriceEntry(item, unit, sale.amountSold));
                        }

                        continue;
                    }

                    foreach (var row in sale.itemSoldBreakdownEntries)
                    {
                        if (row == null || row.amount <= 0 || row.price <= 0f)
                        {
                            continue;
                        }

                        trials.Add(new ItemSoldPerPriceEntry(item, row.price, row.amount));
                    }
                }
            }

            return Prices.FoldTrials(trials);
        }

        private static decimal CoverPrice(BuildingRegistration registration, string item)
        {
            if (registration.retailPrices == null || string.IsNullOrEmpty(item))
            {
                return 0m;
            }

            foreach (var row in registration.retailPrices)
            {
                if (row != null && row.itemName == item && row.price > 0f)
                {
                    return Convert.ToDecimal(row.price, CultureInfo.InvariantCulture);
                }
            }

            return 0m;
        }

        private static FitOutProgress FitProgress(string localAppData, BuildingRegistration building)
        {
            var street = building.StreetName ?? "";
            var number = building.StreetNumber;
            // Stamp alone (BusinessName) is not layout for FitOut — need fixtures (layout.loaded path).
            var layout = StoreOpsBridge.HasItems(building);
            var shifts = StoreStaff.FromShifts(
                ReadStaffShifts(building),
                building.warnedLastHourAboutNoEmployee);
            var ops = StoreStaff.CleanerOnStation(
                shifts.CleanerStaffed,
                InsideBuilding(building),
                () => StoreOpsBridge.HasCleaner(building)).Staffed;
            var capacity = CapacityBridge.AlreadyMatched(localAppData, street, number);
            var contract = !Modes.SignsContract(building.businessTypeName)
                || WholesalerBridge.HasContract(street, number);
            var rented = new BuildingRent(street, number, true, "");
            var headcount = building.aiEmployees == null ? 0 : building.aiEmployees.Count;
            var readsRegister = StoreStaff.ReadsCashRegister(building.businessTypeName);
            var cashier = StoreStaff.RegisterOnDuty(
                    shifts.RegisterStaffed,
                    FitOut.CashierNeeded(building.businessTypeName),
                    StationRequired(building, building.businessTypeName),
                    headcount,
                    readsRegister ? () => CashierBridge.HasCashier(building) : null).Staffed
                || (readsRegister && !StarterBridge.Inside(rented) && CashierBridge.Scheduled(building));
            return FitOut.Progress(building.businessTypeName, layout, ops, capacity, contract, cashier);
        }

        private static string MatchCapacityIfNeeded(
            string localAppData,
            GameInstance current,
            BuildingRegistration registration,
            BuildingRent rented)
        {
            var chosen = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live(), registration.businessTypeName);
            var already = CapacityBridge.AlreadyMatched(localAppData, rented.Street, rented.Number);
            var matched = Capacity.Match(rented, chosen, already, GameApi.Live());
            if (!matched.Matched)
            {
                return "";
            }

            if (!CapacityBridge.Live(registration, matched))
            {
                return Capacity.Miss(localAppData, matched, current.Day);
            }

            return Capacity.Record(localAppData, matched, current.Day);
        }

        private static string? RunFitOutStep(
            string localAppData,
            GameInstance current,
            BuildingRegistration registration,
            string place,
            FitOutPick pick)
        {
            if (!SplitPlace(place, out var street, out var number))
            {
                return NamedBlock.Record(localAppData, current.Day, "fitout", "bad-place", place ?? "", 0);
            }

            var rented = new BuildingRent(street, number, true, "");
            switch (pick.Step)
            {
                case "layout":
                {
                    IReadOnlyList<StarterOffer> offers;
                    StarterPick chosen;
                    var api = GameApi.Live();
                    try
                    {
                        offers = StarterBridge.Offers(registration);
                        chosen = Starter.Choose(
                            offers,
                            alreadyOpen: false,
                            api,
                            registration.businessTypeName);
                    }
                    catch (Exception ex)
                    {
                        CrashTrace.Seen(ex, "LiveDump.RunFitOutStep.1", "");
                        return null;
                    }

                    if (Starter.Hold(chosen))
                    {
                        var buildingType = "";
                        try
                        {
                            var building = registration.BuildingCached
                                ?? Helpers.BuildingHelper.GetBuilding(registration.Address);
                            buildingType = building?.BuildingType ?? "";
                        }
                        catch (Exception ex)
                        {
                            CrashTrace.Seen(ex, "LiveDump.RunFitOutStep.2", "");
                        }

                        var detail = Starter.NoPickLine(
                            current.Day,
                            street,
                            number,
                            buildingType,
                            registration.businessTypeName,
                            offers.Count,
                            Starter.EmptyBranch(offers, false, api, registration.businessTypeName));
                        return NamedBlock.RecordExact(localAppData, detail, "fitout", "no-pick");
                    }

                    if (!chosen.Loaded)
                    {
                        return Starter.Miss(localAppData, chosen, rented, current.Day);
                    }

                    // Remote layout (Epic 18.2): works from outside so Store #2+ never stalls on not-inside.
                    if (!StarterBridge.Live(registration, chosen, entered: false, insideReady: false))
                    {
                        if (StarterBridge.TypeLanded(registration, chosen))
                        {
                            return NamedBlock.Record(localAppData, current.Day, "fitout", "waiting", street, number);
                        }

                        return Starter.Miss(localAppData, chosen, rented, current.Day);
                    }

                    return Checked(
                        localAppData,
                        current.Day,
                        "layout",
                        street,
                        number,
                        chosen.BusinessType,
                        registration.businessTypeName ?? "",
                        () =>
                        {
                            QuoteBill(localAppData, registration, chosen, current.Day);
                            var stamped = Starter.Stamp(localAppData, chosen, rented, current.Day);
                            if (StoreOpsBridge.HasItems(registration))
                            {
                                return Starter.Record(
                                    localAppData,
                                    chosen,
                                    rented,
                                    current.Day,
                                    true,
                                    RemoteLayout.InsertCall,
                                    registration.Neighborhood);
                            }

                            return stamped;
                        });
                }

                case "ops":
                {
                    if (!StoreOpsBridge.HasItems(registration))
                    {
                        return NamedBlock.Record(localAppData, current.Day, "fitout", "no-items", street, number);
                    }

                    var chosen = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live(), registration.businessTypeName);
                    var fixtures = StoreOpsBridge.Fixtures(registration);
                    var assigned = StoreOps.Assign(
                        chosen,
                        StoreOps.Opening(),
                        fixtures,
                        GameApi.Live());
                    var assignMiss = StoreOps.AssignMissReason(assigned, fixtures);
                    if (assignMiss.Length > 0)
                    {
                        if (StoreOps.Retry(assignMiss))
                        {
                            return NamedBlock.Record(localAppData, current.Day, "fitout", "waiting", street, number);
                        }

                        return StoreOps.Miss(localAppData, assigned, rented, current.Day, assignMiss);
                    }

                    string reason;
                    StoreOpsCleaner? placed;
                    var entered = StarterBridge.Inside(rented);
                    var live = entered
                        ? StoreOpsBridge.Live(registration, assigned, out reason, out placed, localAppData, rented, current.Day)
                        : StoreOpsBridge.LiveRemote(registration, assigned, out reason, out placed, localAppData, rented, current.Day);
                    if (!live)
                    {
                        if (reason == "ops-station-not-initialized-frame0")
                        {
                            NamedBlock.Record(localAppData, current.Day, "fitout", reason, street, number);
                        }

                        return StoreOps.Miss(localAppData, assigned, rented, current.Day, reason);
                    }

                    StoreOps.CleanerLine(localAppData, rented, current.Day, placed);
                    var opsRecorded = Saga.After(
                        localAppData,
                        StoreOps.Record(localAppData, assigned, rented, current.Day),
                        current.Day);
                    MatchCapacityIfNeeded(localAppData, current, registration, rented);
                    return opsRecorded;
                }

                case "capacity":
                {
                    return MatchCapacityIfNeeded(localAppData, current, registration, rented);
                }

                case "contract":
                {
                    var chosen = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live(), registration.businessTypeName);
                    var already = WholesalerBridge.HasContract(street, number);
                    var signed = Wholesaler.Sign(rented, chosen, Wholesaler.StageOne(), already, GameApi.Live());
                    if (!signed.Signed)
                    {
                        return "";
                    }

                    if (!WholesalerBridge.Live(
                        signed,
                        Wholesaler.ContractType(registration.businessTypeName, chosen.BusinessType)))
                    {
                        return Wholesaler.Miss(localAppData, signed, current.Day);
                    }

                    return Saga.After(
                        localAppData,
                        Wholesaler.Record(localAppData, signed, current.Day),
                        current.Day);
                }

                case "cashier":
                {
                    var chosen = Starter.Choose(Starter.StageOne(), alreadyOpen: false, GameApi.Live(), registration.businessTypeName);
                    var signed = Wholesaler.Sign(
                        rented,
                        chosen,
                        Wholesaler.StageOne(),
                        alreadySigned: false,
                        GameApi.Live());
                    var entered = StarterBridge.Inside(rented);
                    var already = CashierBridge.HasCashier(registration)
                        || (!entered && CashierBridge.Scheduled(registration));
                    var hired = Cashier.Hire(rented, chosen, signed, already, GameApi.Live());
                    if (!hired.Hired)
                    {
                        if (already)
                        {
                            RemoteShelfBridge.Live(localAppData, registration, current.Day, true);
                        }

                        return "";
                    }

                    if (!ApplyCashier(registration, rented, hired, out var reason, out var plan, out var employeeId))
                    {
                        return Cashier.Miss(localAppData, hired, current.Day, reason);
                    }

                    var recorded = Cashier.Record(localAppData, hired, current.Day);
                    if (plan != null)
                    {
                        RemoteCashier.Note(localAppData, rented, current.Day, plan, employeeId);
                    }

                    RemoteShelfBridge.Live(localAppData, registration, current.Day, true);
                    return recorded;
                }

                default:
                    return null;
            }
        }

        private static bool ApplyCashier(
            BuildingRegistration registration,
            BuildingRent rented,
            CashierPick hired,
            out string reason,
            out RemoteCashierPlan? plan,
            out string employeeId)
        {
            plan = null;
            employeeId = "";
            if (StarterBridge.Inside(rented))
            {
                return CashierBridge.Live(registration, hired, out reason);
            }

            return CashierBridge.LiveRemote(registration, hired, out reason, out plan, out employeeId);
        }

        private static bool PlayerRents(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return false;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && !string.IsNullOrEmpty(registration.BusinessName))
                {
                    return true;
                }
            }

            return false;
        }

        // The store this autopilot opens. Stage 1 is a Gym until the office leap.
        private static string StoreBusinessType()
        {
            if (WinRun.PendingOpen.Length > 0)
            {
                return WinRun.PendingOpen;
            }

            var current = SaveGameManager.Current;
            if (current != null)
            {
                var ownedLots = OwnedLots(current);
                if (OfficeLeap.ShouldOpen(
                    Where.GymCount(ownedLots),
                    HeadquartersFitted(current),
                    CourseBridge.HasDiploma(OfficeLeap.DiplomaSlug),
                    OfficeLeap.LawFirmCount(ownedLots) > 0))
                {
                    return BusinessTypes.LawFirm;
                }
            }

            return "ba:businesstype_gym";
        }

        // The game's own "for rent" rule (CityMapFilters.ApplyFilters, Voodoo Maps):
        // AvailableForRent and the building type the business needs, which the game gives us.
        private static bool RentableFor(BuildingRegistration registration, string wantedBuildingType)
        {
            return StoreLot.IsRentable(
                registration.AvailableForRent,
                registration.RentedByPlayer,
                registration.BuildingCached?.BuildingType,
                wantedBuildingType);
        }

        // Mirrors BizManPresentation.RentBuilding (DLC ownership + active Special Rival gates + suitable building type).
        private static List<RentLot> OpenLots(GameInstance current, string businessTypeName)
        {
            var lots = new List<RentLot>();
            if (current.BuildingRegistrations == null)
            {
                return lots;
            }

            var wanted = Helpers.BusinessTypeHelper.GetSuitableBuildingType(businessTypeName);
            var rivalsEnabled = BigAmbitions.Rivals.RivalsHelper.IsFeatureEnabled;
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || !RentableFor(registration, wanted))
                {
                    continue;
                }

                var def = Helpers.BuildingHelper.GetBuilding(registration.Address);
                var dlcOwned = def == null || def.requiredDLC.DlcIsOwned();
                var activeRival = false;
                if (rivalsEnabled && !registration.BuildingOwnedByPlayer)
                {
                    var rival = BigAmbitions.Rivals.RivalsHelper.GetSpecialRival(registration.buildingOwnerRivalId);
                    if (rival != null && rival.rivalData != null)
                    {
                        var state = BigAmbitions.Rivals.RivalsHelper.GetSpecialRivalState(rival.rivalData.id);
                        activeRival = state != null && state.isActive;
                    }
                }

                if (!Rent.IsLotRentable(
                    registration.AvailableForRent,
                    registration.RentedByPlayer,
                    dlcOwned,
                    registration.BuildingOwnedByPlayer,
                    rivalsEnabled,
                    activeRival,
                    hasStarterOffer: OfficeLeap.IsLawFirm(businessTypeName)
                        || StarterBridge.Offers(registration).Count > 0))
                {
                    continue;
                }

                var dailyRent = def != null ? def.GetBuildingDailyMarketRent() : registration.RentPerDay;
                lots.Add(new RentLot(
                    registration.StreetName ?? "",
                    registration.StreetNumber,
                    ToMoney(dailyRent)));
            }

            return lots;
        }

        public static void WriteTelemetry(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return;
            }

            var current = SaveGameManager.Current;
            if (current != null && current.Day > 1)
            {
                Telemetry.Seal(localAppData, current.Day - 1);
            }

            var hud = HudLine();
            Telemetry.Record(
                localAppData,
                hud,
                Health.Latest(localAppData),
                Controls.Row(Autopilot.Enabled, Autopilot.DryRun));
            if (current != null)
            {
                var wealth = Helpers.PlayerHelper.GetPersonalWealth();
                Win.Record(
                    LoadLog.CeoLogPath(localAppData),
                    current.Day,
                    ToMoney(wealth.CurrentWealth));
                SnapshotPush.Run(
                    localAppData,
                    current.Day,
                    hud,
                    Health.Latest(localAppData),
                    Controls.Row(Autopilot.Enabled, Autopilot.DryRun));
                if (PlannerCapture.Last == null)
                {
                    NextPlaybook(localAppData);
                }
                else
                {
                    PlannerCutover.Pick(localAppData, current.Day, PlannerCapture.Last);
                }
            }
        }

        private static HealFate LiveHeal(string localAppData, AuditHeal heal)
        {
            if (heal == null)
            {
                return HealFate.Skip;
            }

            if (heal.Kind == "hire")
            {
                return ReplaceCashier(localAppData, heal) ? HealFate.Done : HealFate.Failed;
            }

            if (heal.Kind != "connect")
            {
                return HealFate.Skip;
            }

            return AuditBridge.Live(heal) ? HealFate.Done : HealFate.Failed;
        }

        private static bool ReplaceCashier(string localAppData, AuditHeal heal)
        {
            var current = SaveGameManager.Current;
            if (current == null || !SplitPlace(heal.Store, out var street, out var number))
            {
                return false;
            }

            var registration = FindOwned(current, street, number);
            if (registration == null)
            {
                return false;
            }

            if (SenseStaff(registration).RegisterStaffed)
            {
                return true;
            }

            CashierBridge.Departure(registration, out var resigned, out var retired, out var poached);
            var gap = Cashier.Cover(heal.Store, registerStaffed: false, resigned, retired, poached, GameApi.Live());
            if (!gap.Hire)
            {
                return false;
            }

            if (!CashierBridge.Fill(registration, gap.Pick, out var reason))
            {
                Cashier.Missed(localAppData, gap.Pick, current.Day, reason);
                return false;
            }

            Cashier.Replaced(localAppData, gap.Pick, current.Day, gap.Reason);
            return true;
        }

        public static string? TryRestaff(CashierWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity() || Autopilot.DryRun)
            {
                return null;
            }

            var manager = InstanceBehavior<BuildingManager>.Instance;
            var registration = manager == null ? null : manager.buildingRegistration;
            if (registration == null || !registration.RentedByPlayer || !GoodsStore(registration))
            {
                watch.ClearFill();
                return null;
            }

            if (!SceneSettle.RestaffReady(
                    StoreOpsBridge.HasItems(registration),
                    LastCashier(localAppData, out _, out _, out _)))
            {
                return null;
            }

            var place = (registration.StreetName ?? "")
                + " "
                + registration.StreetNumber.ToString(CultureInfo.InvariantCulture);
            if (watch.Filled(place) || !watch.RestaffAgain(place))
            {
                return null;
            }

            if (CashierBridge.HasCashier(registration))
            {
                watch.Fill(place);
                return null;
            }

            if (HeadcountBridge.Blocks(Cashier.Skill))
            {
                var kept = new CashierPick(
                    true,
                    Cashier.RoleName,
                    Cashier.Skill,
                    Cashier.GiftType,
                    registration.StreetName ?? "",
                    registration.StreetNumber,
                    "",
                    "");
                CashierBridge.Fill(registration, kept, out _);
                watch.Fill(place);
                return null;
            }

            var current = SaveGameManager.Current;
            CashierBridge.Departure(registration, out var resigned, out var retired, out var poached);
            var gap = Cashier.Cover(
                place,
                registerStaffed: false,
                resigned,
                retired,
                poached,
                GameApi.Live());
            if (!gap.Hire || current == null)
            {
                return null;
            }

            if (!CashierBridge.Fill(registration, gap.Pick, out var reason))
            {
                if (Cashier.Retry(reason))
                {
                    watch.RestaffNote();
                    return null;
                }

                watch.Fill(place);
                return Cashier.Missed(localAppData, gap.Pick, current.Day, reason);
            }

            watch.Fill(place);
            return Cashier.Replaced(localAppData, gap.Pick, current.Day, gap.Reason);
        }

        public static void ReleaseCleaner(CashierWatch watch, MorningWatch morning)
        {
            var current = SaveGameManager.Current;
            if (watch == null || morning == null || current == null || morning.Day == 0 || current.Day == morning.Day)
            {
                return;
            }

            watch.ClearFill();
        }

        public static string? TryCleaner(CashierWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity() || Autopilot.DryRun)
            {
                return null;
            }

            var manager = InstanceBehavior<BuildingManager>.Instance;
            var registration = manager == null ? null : manager.buildingRegistration;
            if (registration == null || !registration.RentedByPlayer || !GoodsStore(registration))
            {
                watch.ClearFill();
                return null;
            }

            if (!SceneSettle.RestaffReady(
                    StoreOpsBridge.HasItems(registration),
                    LastOps(localAppData, out _, out _, out _)))
            {
                return null;
            }

            var place = (registration.StreetName ?? "")
                + " "
                + registration.StreetNumber.ToString(CultureInfo.InvariantCulture);
            if (watch.Filled(place) || !watch.RestaffAgain(place))
            {
                return null;
            }

            var shiftStaffed = StoreStaff.FromShifts(
                ReadStaffShifts(registration),
                registration.warnedLastHourAboutNoEmployee).CleanerStaffed;
            if (StoreStaff.CleanerOnStation(
                shiftStaffed,
                InsideBuilding(registration),
                () => StoreOpsBridge.HasCleaner(registration)).Staffed)
            {
                watch.Fill(place);
                return null;
            }

            if (HeadcountBridge.Blocks(Cleaner.Skill))
            {
                var seated = new StoreOpsPick(true, Cleaner.RoleName, "", false, "", "", "");
                StoreOpsBridge.Live(registration, seated, out _, out _);
                watch.Fill(place);
                return null;
            }

            var current = SaveGameManager.Current;
            CashierBridge.Departure(registration, out var resigned, out var retired, out var poached);
            var gap = Cleaner.Cover(place, cleanerStaffed: false, resigned, retired, poached, GameApi.Live());
            if (!gap.Hire || current == null)
            {
                return null;
            }

            var ops = new StoreOpsPick(true, gap.Pick.Role, "", false, gap.Pick.StationCall, "", "");
            if (!StoreOpsBridge.Live(registration, ops, out var reason, out _))
            {
                if (Cleaner.Retry(reason))
                {
                    watch.RestaffNote();
                    return null;
                }

                watch.Fill(place);
                return Cleaner.Missed(localAppData, gap.Pick, current.Day, reason);
            }

            watch.Fill(place);
            return Cleaner.Replaced(localAppData, gap.Pick, current.Day, gap.Reason);
        }

        public static int TryCover(MorningWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return 0;
            }

            var current = SaveGameManager.Current;
            if (current == null)
            {
                return 0;
            }

            if (!TickGate.CoverDue(current.Day, watch.Day))
            {
                return 0;
            }

            var day = Morning.CoverDay(null, Autopilot.Enabled, current.Day, watch.Day);
            if (day == 0)
            {
                return 0;
            }

            var changed = WholesalerBridge.Maintain(localAppData, day);
            changed += WholesalerBridge.StockDisplays(localAppData, day);
            watch.Mark(day);
            return changed;
        }

        public static int TrySurvey(string localAppData)
        {
            if (string.IsNullOrEmpty(localAppData) || !InCity())
            {
                return 0;
            }

            var current = SaveGameManager.Current;
            if (current?.BuildingRegistrations == null)
            {
                return 0;
            }

            var written = 0;
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null || !building.RentedByPlayer)
                {
                    continue;
                }

                written += StorageShelfBridge.Survey(localAppData, building, current.Day);
            }

            return written;
        }

        private static BuildingRegistration? FindOwned(GameInstance current, string street, int number)
        {
            if (current?.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building != null
                    && building.RentedByPlayer
                    && building.StreetName == street
                    && building.StreetNumber == number)
                {
                    return building;
                }
            }

            return null;
        }

        private static HashSet<string> OrderedWarehouses(GameInstance current, IReadOnlyList<WarehouseHold> holds)
        {
            var byPlace = new Dictionary<string, string>();
            foreach (var hold in holds)
            {
                if (hold == null || hold.Warehouse.Length == 0)
                {
                    continue;
                }

                var place = hold.Street + " " + hold.Number.ToString(CultureInfo.InvariantCulture);
                if (!byPlace.ContainsKey(place))
                {
                    byPlace[place] = hold.Warehouse;
                }
            }

            var ordered = new HashSet<string>();
            if (current.importPartnerships == null)
            {
                return ordered;
            }

            foreach (var partnership in current.importPartnerships)
            {
                if (partnership == null || partnership.products == null)
                {
                    continue;
                }

                foreach (var product in partnership.products)
                {
                    if (product == null || product.assignedWarehouse == null)
                    {
                        continue;
                    }

                    var place = Place(product.assignedWarehouse);
                    if (byPlace.TryGetValue(place, out var warehouse))
                    {
                        ordered.Add(warehouse);
                    }
                }
            }

            return ordered;
        }

        private static List<GarageSlot> Garage(GameInstance current)
        {
            var slots = new List<GarageSlot>();
            if (current.BuildingRegistrations == null)
            {
                return slots;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var warehouse = building as Warehouse;
                if (warehouse == null
                    || warehouse.businessTypeName != GameIds.BusinessWarehouse
                    || warehouse.vehicleSlots == null)
                {
                    continue;
                }

                var key = WarehouseFill.Key(
                    warehouse.BusinessName,
                    warehouse.StreetName,
                    warehouse.StreetNumber);
                if (key.Length == 0)
                {
                    continue;
                }

                var pending = WarehouseFillBridge.CountPending(current, warehouse);
                var index = 1;
                foreach (var slot in warehouse.vehicleSlots)
                {
                    if (slot != null)
                    {
                        var filled = !string.IsNullOrEmpty(slot.vehicleInstanceId);
                        if (!filled && pending > 0)
                        {
                            filled = true;
                            pending--;
                        }

                        slots.Add(new GarageSlot(key, index, filled, slot.employeeDriverId ?? ""));
                    }

                    index++;
                }
            }

            return slots;
        }

        private static List<string> Drivers(GameInstance current)
        {
            var taken = new HashSet<string>();
            if (current.BuildingRegistrations != null)
            {
                foreach (var building in current.BuildingRegistrations)
                {
                    var warehouse = building as Warehouse;
                    if (warehouse == null || warehouse.vehicleSlots == null)
                    {
                        continue;
                    }

                    foreach (var slot in warehouse.vehicleSlots)
                    {
                        if (slot != null && !string.IsNullOrEmpty(slot.employeeDriverId))
                        {
                            taken.Add(slot.employeeDriverId);
                        }
                    }
                }
            }

            var free = new List<string>();
            if (current.EmployeeInstances == null)
            {
                return free;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee == null
                    || employee.IsCandidate
                    || string.IsNullOrEmpty(employee.id)
                    || taken.Contains(employee.id)
                    || !employee.HasSkill(Slots.DriverSkill))
                {
                    continue;
                }

                free.Add(employee.id);
            }

            free.Sort(System.StringComparer.Ordinal);
            return free;
        }

        public static string? Roll(DayWatch watch, string localAppData)
        {
            if (watch == null || string.IsNullOrEmpty(localAppData))
            {
                return null;
            }

            var current = SaveGameManager.Current;
            if (current == null || !TickGate.RollDue(watch, current.Day))
            {
                return null;
            }

            var needs = new List<GoodsNeed>();
            var sales = new List<DailyUnits>();
            using (PerfProbe.MeasureRollStep("Roll.ReadStores"))
            {
                ReadStores(current, needs, sales);
            }

            CostParts parts;
            using (PerfProbe.MeasureRollStep("Roll.ReadCost"))
            {
                parts = ReadCost(current);
            }

            DailyCost.Record(localAppData, DailyCost.Line(current.Day, Cash(current), parts));
            using (PerfProbe.MeasureRollStep("Roll.SpendDump"))
            {
                var spent = SpendDumpBridge.Lines(current);
                DailyCost.RecordMany(localAppData, spent);

                PrepareSidecar(localAppData, current, parts.Daily, spent);
            }

            IReadOnlyList<GarageCargo> cargos;
            using (PerfProbe.MeasureRollStep("Roll.ReadGarageCargo"))
            {
                cargos = ReadGarageCargo(current);
            }

            PaybackBest payback;
            using (PerfProbe.MeasureRollStep("Roll.ReadYields"))
            {
                payback = PaybackRate.Best(ReadYields(current));
            }

            BuildingSignal pulse;
            using (PerfProbe.MeasureRollStep("Roll.ReadBuildings"))
            {
                pulse = BuildingSignalRead.Read(ReadBuildings(current));
            }

            DailyCost.RecordRoll(
                localAppData,
                new[]
                {
                    TruckLoad.Line(current.Day, cargos),
                    PaybackRate.Line(current.Day, payback),
                    BuildingSignalRead.Line(current.Day, pulse),
                });
            using (PerfProbe.MeasureRollStep("Roll.SignGymDrinks"))
            {
                SignGymDrinks(localAppData, current);
            }

            using (PerfProbe.MeasureRollStep("Roll.ClimbGymCovers"))
            {
                ClimbGymCovers(localAppData, current);
            }

            return watch.Tick(
                localAppData,
                current.Day,
                Days(current),
                Plans(current),
                Holds(current),
                needs,
                sales);
        }

        private static void PrepareSidecar(string localAppData, GameInstance current, decimal dailyCost, IReadOnlyList<string> spent)
        {
            if (!LogRouter.IsOpen(localAppData))
            {
                return;
            }

            MoneyEval? money = null;
            try
            {
                money = new MoneyEval(Cash(current), dailyCost, RestockBridge.PendingDue(current), BankLoanBridge.LiveLoans());
            }
            catch (Exception ex)
            {
                CrashTrace.Seen(ex, "LiveDump.PrepareSidecar.1", "");
            }

            LogRouter.Prepare(localAppData, current.Day, spent, money);
        }

        public static IReadOnlyList<FinancialDay> Days(GameInstance? current)
        {
            if (current == null || current.financialSummaries == null)
            {
                return new FinancialDay[0];
            }

            var days = new List<FinancialDay>();
            foreach (var summary in current.financialSummaries)
            {
                days.Add(ToDay(summary));
            }

            return days;
        }

        private static FinancialDay ToDay(FinancialSummary summary)
        {
            if (summary == null)
            {
                return new FinancialDay(0, new StatementRow[0]);
            }

            var rows = new List<StatementRow>();
            if (summary.businessIncomeStatements != null)
            {
                foreach (var business in summary.businessIncomeStatements)
                {
                    if (business == null)
                    {
                        continue;
                    }

                    var address = business.Address;
                    var street = address == null || address.streetName == null ? "" : address.streetName;
                    var number = address == null ? 0 : address.streetNumber;
                    rows.Add(new StatementRow(
                        street,
                        number,
                        business.TotalSales,
                        business.TotalResources,
                        business.SalaryExpenses,
                        business.RentExpenses,
                        business.MarketingExpenses,
                        business.Theft,
                        business.TotalProfit));
                }
            }

            return new FinancialDay(summary.dayNumber, rows);
        }

        private static List<DeliveryStop> Plans(GameInstance? current)
        {
            var routes = new List<DeliveryStop>();
            if (current == null)
            {
                return routes;
            }

            if (current.DeliveryContracts != null)
            {
                foreach (var contract in current.DeliveryContracts)
                {
                    AddContract(routes, contract);
                }
            }

            if (current.logisticsManagerPlans != null)
            {
                foreach (var plan in current.logisticsManagerPlans)
                {
                    AddPlan(current, routes, plan);
                }
            }

            return routes;
        }

        private static void AddContract(List<DeliveryStop> routes, DeliveryContract contract)
        {
            if (contract == null || contract.items == null)
            {
                return;
            }

            var warehouse = Place(contract.wholesaleAddress);
            var destination = Place(contract.businessAddress);
            foreach (var item in contract.items)
            {
                if (item == null)
                {
                    continue;
                }

                routes.Add(new DeliveryStop(
                    warehouse,
                    destination,
                    item.itemName,
                    contract.nextDeliveryDay,
                    ""));
            }
        }

        private static void AddPlan(
            GameInstance current,
            List<DeliveryStop> routes,
            Buildings.Office.Headquarters.LogisticsManagerPlan plan)
        {
            if (plan == null || plan.destinations == null)
            {
                return;
            }

            var warehouse = Place(plan.targetAddress);
            var home = FindRented(current, plan.targetAddress?.streetName ?? "", plan.targetAddress?.streetNumber ?? 0);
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
                    if (target == null)
                    {
                        continue;
                    }

                    routes.Add(new DeliveryStop(warehouse, label, target.itemName, null, ""));
                }
            }
        }

        public static IReadOnlyList<PortfolioBusiness> Shut(GameInstance? current)
        {
            var rows = new List<PortfolioBusiness>();
            if (current == null || current.BuildingRegistrations == null)
            {
                return rows;
            }

            var buildings = new List<(string Street, int Number, bool Named)>();
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null)
                {
                    continue;
                }

                buildings.Add((
                    building.StreetName ?? "",
                    building.StreetNumber,
                    !string.IsNullOrEmpty(building.BusinessName)));
            }

            return WithoutABusiness(buildings);
        }

        public static IReadOnlyList<PortfolioBusiness> WithoutABusiness(
            IReadOnlyList<(string Street, int Number, bool Named)>? buildings)
        {
            var rows = new List<PortfolioBusiness>();
            var named = new Dictionary<(string Street, int Number), bool>();
            if (buildings != null)
            {
                foreach (var building in buildings)
                {
                    if (string.IsNullOrEmpty(building.Street) || building.Number <= 0)
                    {
                        continue;
                    }

                    var key = (building.Street, building.Number);
                    if (!named.ContainsKey(key))
                    {
                        named[key] = building.Named;
                    }
                    else if (building.Named)
                    {
                        named[key] = true;
                    }
                }
            }

            foreach (var pair in named)
            {
                if (pair.Value)
                {
                    continue;
                }

                rows.Add(new PortfolioBusiness("", "", pair.Key.Street, pair.Key.Number));
            }

            return rows;
        }

        public static IReadOnlyList<PortfolioBusiness> Portfolio(GameInstance? current)
        {
            var rows = new List<PortfolioBusiness>();
            if (current == null || current.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                AddBusiness(rows, building);
            }

            return rows;
        }

        public static List<WarehouseHold> Holds(GameInstance? current, Dictionary<string, int>? shelves = null)
        {
            var rows = new List<WarehouseHold>();
            if (current == null || current.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                AddWarehouse(rows, building, shelves);
            }

            return rows;
        }

        private static List<BuildingAsk> SaleAsks(GameInstance? current)
        {
            var rows = new List<BuildingAsk>();
            if (current == null || current.buildingsForSale == null)
            {
                return rows;
            }

            foreach (var sale in current.buildingsForSale)
            {
                if (sale == null || sale.address == null)
                {
                    continue;
                }

                rows.Add(new BuildingAsk(
                    sale.address.streetName ?? "",
                    sale.address.streetNumber,
                    sale.buildingPrice));
            }

            return rows;
        }

        private static List<BuildingAsk> EstateAsks(GameInstance? current)
        {
            var rows = new List<BuildingAsk>();
            if (current == null || current.realEstate == null)
            {
                return rows;
            }

            foreach (var estate in current.realEstate)
            {
                if (estate == null || estate.address == null)
                {
                    continue;
                }

                rows.Add(new BuildingAsk(
                    estate.address.streetName ?? "",
                    estate.address.streetNumber,
                    estate.purchasePrice));
            }

            return rows;
        }

        private static void AddBusiness(List<PortfolioBusiness> rows, BuildingRegistration building)
        {
            if (building == null)
            {
                return;
            }

            var family = StoreFamily.For(building.businessTypeName);
            if (family == null || string.IsNullOrEmpty(building.BusinessName) || string.IsNullOrEmpty(building.StreetName))
            {
                return;
            }

            rows.Add(new PortfolioBusiness(
                building.BusinessName,
                family,
                building.StreetName,
                building.StreetNumber));
        }

        private static void AddWarehouse(
            List<WarehouseHold> rows,
            BuildingRegistration building,
            Dictionary<string, int>? shelves)
        {
            if (building == null)
            {
                return;
            }

            var key = Restock.DumpWarehouse(
                building.businessTypeName,
                building.BusinessName,
                building.StreetName,
                building.StreetNumber);
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            if (building.itemInstances == null)
            {
                return;
            }

            var placed = new List<string>();
            var cargo = new List<CargoAmount>();
            foreach (var item in building.itemInstances.Values)
            {
                CollectCargo(item, placed, cargo);
            }

            if (shelves != null)
            {
                var count = RouteDump.PlacedShelves(placed);
                if (count > 0)
                {
                    shelves[key] = count;
                }
            }

            rows.AddRange(RouteDump.CountHolds(
                key,
                building.StreetName,
                building.StreetNumber,
                placed,
                cargo));
        }

        private static void CollectCargo(ItemInstance item, List<string> placed, List<CargoAmount> cargo)
        {
            if (item == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(item.itemName))
            {
                placed.Add(item.itemName);
            }

            if (item.cargoInstances == null)
            {
                return;
            }

            foreach (var box in item.cargoInstances)
            {
                if (box == null)
                {
                    continue;
                }

                cargo.Add(new CargoAmount(box.itemName, box.amount));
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

                    cargo.Add(new CargoAmount(nested.itemName, nested.amount));
                }
            }
        }

        public static string HudLine()
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return TopBar.Line(0, 0m, 0m, 0m, 1, Autopilot.Enabled, 0);
            }

            var wealth = Helpers.PlayerHelper.GetPersonalWealth();
            var cash = ToMoney(wealth.cash);
            var net = ToMoney(wealth.CurrentWealth);
            var needs = new List<GoodsNeed>();
            var sales = new List<DailyUnits>();
            ReadStores(current, needs, sales);
            var stage = Stage.Read(current.Day, cash, needs, Plans(current), Holds(current), Garage(current));
            var business = TopBar.Yesterday(Days(current), current.Day);
            var profit = TopBar.ShownProfit(DayTotal(current, business), business);
            return TopBar.Line(current.Day, cash, net, profit, stage, Autopilot.Enabled, ReadSpeed());
        }

        public static PlaybookStep NextPlaybook(string? localAppData = null)
        {
            var current = SaveGameManager.Current;
            if (current == null)
            {
                return PlaybookStep.None();
            }

            var wealth = Helpers.PlayerHelper.GetPersonalWealth();
            var cash = ToMoney(wealth.cash);
            var needs = new List<GoodsNeed>();
            var sales = new List<DailyUnits>();
            ReadStores(current, needs, sales);
            var plans = Plans(current);
            var holds = Holds(current);
            var slots = Garage(current);
            var stage = Stage.Read(current.Day, cash, needs, plans, holds, slots);
            var health = _playbookHealth ?? OwnedStoreHealth(current);
            var ownedLots = OwnedLots(current);
            var gymCount = Where.GymCount(ownedLots);
            var hqFitted = HeadquartersFitted(current);
            var diplomaDone = CourseBridge.HasDiploma(OfficeLeap.DiplomaSlug);
            var lawOwned = OfficeLeap.LawFirmCount(ownedLots) > 0;
            var officeLeap = OfficeLeap.ShouldOpen(gymCount, hqFitted, diplomaDone, lawOwned);
            var opens = officeLeap
                ? OfficeLeap.Candidates()
                : Open.StageOneCandidates(
                    Starter.Catalog(),
                    OwnedByFamily(current),
                    WinRun.PendingOpen);
            var ownedCountForNeed = ownedLots == null ? 0 : ownedLots.Count;
            var nextType = WinRun.PendingOpen.Length > 0
                ? WinRun.PendingOpen
                : officeLeap ? BusinessTypes.LawFirm : BusinessTypes.Gym;
            var sites = SiteCandidates(
                current,
                nextType,
                FullCapex.WagesForNextStore(ReadCost(current).Wages, ownedCountForNeed));
            var business = TopBar.Yesterday(Days(current), current.Day);
            var profit = Money.ProjectedProfit(TopBar.ShownProfit(DayTotal(current, business), business));
            var cost = Operating(current);
            var payback = PaybackRate.Best(ReadYields(current));
            var loanRoom = MaxLoanRoom(BankLoanBridge.Offers(
                profit,
                existingDailyPayments: BankLoan.SumDailyPayments(BankLoanBridge.LiveLoans())));
            var ownedCount = ownedCountForNeed;
            var hard = HardMode(current);
            var roiStores = RoiStores(current, health);
            var roi = health != null && health.Count > 0
                ? UnitRoi.ForStores(roiStores, hard)
                : UnitRoiPick.Proven();
            var fullCapexNeed = 0m;
            var pendingForLoan = WinRun.PendingOpen;
            var reserveForLoan = Money.Reserve(cost, RestockBridge.PendingDue(current));
            if (roi.Unlock && pendingForLoan.Length > 0 && ownedCount > 0)
            {
                var scored = Where.ScoreLaterStore(sites, ownedLots, cash, reserveForLoan, pendingForLoan, loanRoom);
                fullCapexNeed = NeedForPick(sites, scored);
            }

            var pendingTop = CapitalQueueBridge.Top(current);
            var continuity = JewelryContinuitySpend(current, pendingTop);
            var availableForLoan = JewelryLoanAvailable(cash - reserveForLoan, continuity);
            var shortfall = fullCapexNeed > availableForLoan ? fullCapexNeed - availableForLoan : 0m;
            if (Money.GrowthEligible(pendingTop) && pendingTop!.Cost > availableForLoan)
            {
                var growthShortfall = pendingTop.Cost - availableForLoan;
                if (growthShortfall > shortfall)
                {
                    shortfall = growthShortfall;
                }
            }

            var liveLoans = BankLoanBridge.LiveLoans();
            var existingDaily = BankLoan.SumDailyPayments(liveLoans);
            var offers = BankLoanBridge.Offers(profit, shortfall, existingDaily);
            LogRouter.LoanDecision(
                localAppData,
                current.Day,
                stage,
                cash,
                cost,
                profit,
                offers: offers,
                loan: LiveLoan(current),
                bestPaybackRate: payback.Rate,
                fullCapexNeed: fullCapexNeed,
                ownedStores: ownedCount,
                pendingImports: RestockBridge.PendingDue(current),
                higherRoiQueued: HigherRoiQueued(current, cash, cost, pendingForLoan, fullCapexNeed, ownedCount),
                pendingTop: pendingTop,
                existingDailyPayments: existingDaily,
                pick: out var money,
                continuitySpend: continuity);
            var run = Run.Decide(LiveRunFacts(current, localAppData, health));
            var cargos = ReadGarageCargo(current);
            var due = TaxBillBridge.Due();
            var tax = TaxPolicy.DecidePayment(cash, cost, due.current, due.back, daysUntilDue: TaxBillBridge.DaysUntilDue(current.Day));
            var requiredCourse = health != null && health.Count > 0
                ? CourseBridge.Required(health.Count)
                : "";
            if (OfficeLeap.NeedsDiploma(gymCount, hqFitted, diplomaDone))
            {
                requiredCourse = OfficeLeap.DiplomaCourse;
            }
            else if (string.IsNullOrEmpty(requiredCourse))
            {
                requiredCourse = SchoolCatalog.RequiredBeforeWarehouse();
            }
            if (!string.IsNullOrEmpty(localAppData)
                && WinRun.PendingOpen.Length > 0
                && SplitPlace(roi.Place, out var roiStreet, out var roiNumber))
            {
                UnitRoi.Record(localAppData, roi, current.Day, roiStreet, roiNumber);
            }

            var pendingOpen = WinRun.PendingOpen;
            var reserve = Money.Reserve(cost, RestockBridge.PendingDue(current));
            if (!string.IsNullOrEmpty(localAppData)
                && roi.Unlock
                && health != null
                && health.Count > 0
                && pendingOpen.Length > 0)
            {
                Where.RecordLater(
                    localAppData,
                    Where.ScoreLaterStore(sites, ownedLots, cash, reserve, pendingOpen, loanRoom),
                    current.Day);
            }

            PlannerCapture.Last = new PlannerFacts(
                current.Day,
                stage,
                opens,
                pendingOpen,
                sites,
                cash,
                reserve,
                money,
                run,
                health,
                tax,
                TruckLoad.Fraction(cargos),
                requiredCourse,
                roiStores,
                hard,
                ownedLots,
                loanRoom,
                officeLeap);
            return PlannerCutover.Pick(localAppData ?? "", current.Day, PlannerCapture.Last).Step;
        }

        private static decimal JewelryContinuitySpend(GameInstance current, CapitalItem? pendingTop)
        {
            if (pendingTop == null || !JewelryFlagship.IsQueuedTarget(pendingTop.Target))
            {
                return 0m;
            }

            return FactoryFitBridge.ContinuityRawDue(current);
        }

        private static decimal JewelryLoanAvailable(decimal available, decimal continuitySpend)
        {
            if (continuitySpend <= 0m)
            {
                return available;
            }

            return JewelryFlagship.DurableAvailable(available, continuitySpend);
        }

        private static decimal MaxLoanRoom(IReadOnlyList<LoanOffer>? offers)
        {
            var room = 0m;
            if (offers == null)
            {
                return room;
            }

            foreach (var offer in offers)
            {
                if (offer != null && offer.Amount > room)
                {
                    room = offer.Amount;
                }
            }

            return room;
        }

        private static decimal NeedForPick(IReadOnlyList<SiteCandidate>? sites, SitePick pick)
        {
            if (sites == null || pick == null || !pick.Chosen)
            {
                return 0m;
            }

            foreach (var site in sites)
            {
                if (site != null && site.Street == pick.Street && site.Number == pick.Number)
                {
                    return site.FullCapexNeed;
                }
            }

            return 0m;
        }

        private static decimal FullCapexShortfall(
            GameInstance current,
            decimal cash,
            decimal cost,
            decimal profit)
        {
            var ownedLots = OwnedLots(current);
            var ownedCount = ownedLots == null ? 0 : ownedLots.Count;
            var pending = WinRun.PendingOpen;
            if (ownedCount <= 0 || pending.Length == 0)
            {
                return 0m;
            }

            var health = OwnedStoreHealth(current);
            var roiStores = RoiStores(current, health);
            var roi = health != null && health.Count > 0
                ? UnitRoi.ForStores(roiStores, HardMode(current))
                : UnitRoiPick.Proven();
            if (!roi.Unlock)
            {
                return 0m;
            }

            var sites = SiteCandidates(
                current,
                StoreBusinessType(),
                FullCapex.WagesForNextStore(ReadCost(current).Wages, ownedCount));
            var reserve = Money.Reserve(cost, RestockBridge.PendingDue(current));
            var scored = Where.ScoreLaterStore(
                sites,
                ownedLots,
                cash,
                reserve,
                pending,
                MaxLoanRoom(BankLoanBridge.Offers(
                    profit,
                    existingDailyPayments: BankLoan.SumDailyPayments(BankLoanBridge.LiveLoans()))));
            var need = NeedForPick(sites, scored);
            var available = cash - reserve;
            return need > available ? need - available : 0m;
        }

        public static bool LaterGymNeedsSetup(GameInstance? current)
        {
            if (current?.BuildingRegistrations == null)
            {
                return false;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || (registration.businessTypeName ?? "") != BusinessTypes.Gym)
                {
                    continue;
                }

                var street = registration.StreetName ?? "";
                var number = registration.StreetNumber;
                if (!StoreOpsBridge.HasItems(registration)
                    || !WholesalerBridge.HasContract(street, number))
                {
                    return true;
                }
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || !OfficeLeap.IsLawFirm(registration.businessTypeName))
                {
                    continue;
                }

                if (!StoreOpsBridge.HasItems(registration))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HardMode(GameInstance current)
        {
            return current?.gameVariables != null && current.gameVariables.difficulty == Difficulty.Hard;
        }

        private static IReadOnlyList<UnitRoiStore> RoiStores(GameInstance current, IReadOnlyList<StoreHealth>? health)
        {
            var rows = new List<UnitRoiStore>();
            if (health == null)
            {
                return rows;
            }

            foreach (var row in health)
            {
                if (row == null)
                {
                    continue;
                }

                var building = FindRegistration(current, row.Place);
                if (building == null)
                {
                    rows.Add(new UnitRoiStore(row, SchedulePolicy.FtHireMax, 0m, 0m, checkPrice: false));
                    continue;
                }

                var item = Modes.Fee(building.businessTypeName);
                var checkPrice = item.Length > 0;
                var cover = checkPrice ? CoverPrice(building, item) : 0m;
                var market = checkPrice ? MarketPriceBridge.District(item, building.Neighborhood) : 0m;
                rows.Add(new UnitRoiStore(row, WeeklyHours(building), cover, market, checkPrice));
            }

            return rows;
        }

        private static BuildingRegistration? FindRegistration(GameInstance current, string place)
        {
            if (current?.BuildingRegistrations == null || !SplitPlace(place, out var street, out var number))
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

        private static int WeeklyHours(BuildingRegistration building)
        {
            if (building?.scheduleDays == null)
            {
                return 0;
            }

            var spans = new List<ShiftHours>();
            foreach (var day in building.scheduleDays)
            {
                if (day?.workShifts == null)
                {
                    continue;
                }

                foreach (var shift in day.workShifts)
                {
                    if (shift == null)
                    {
                        continue;
                    }

                    var hours = shift.endingHour - shift.startingHour;
                    if (hours <= 0)
                    {
                        continue;
                    }

                    var who = shift.employeeId;
                    if (string.IsNullOrEmpty(who))
                    {
                        who = "open:"
                            + (shift.itemInstanceId ?? "")
                            + ":"
                            + shift.startingHour.ToString(CultureInfo.InvariantCulture)
                            + "-"
                            + shift.endingHour.ToString(CultureInfo.InvariantCulture);
                    }

                    spans.Add(new ShiftHours(who, hours));
                }
            }

            return UnitRoi.BusiestWeek(spans);
        }

        private static RunFacts LiveRunFacts(
            GameInstance current,
            string? localAppData,
            IReadOnlyList<StoreHealth>? health)
        {
            var unmetDays = 0;
            foreach (var row in StaffDemandBridge.Due())
            {
                if (row.unmetDays > unmetDays)
                {
                    unmetDays = row.unmetDays;
                }
            }

            var tax = TaxBillBridge.Due();
            var pending = RivalTakeoverBridge.Pending();
            var marketingCost = 0m;
            var marketingGain = 0m;
            if (!string.IsNullOrEmpty(localAppData))
            {
                var owned = OwnedMarketingFacts(current, health);
                var next = Marketing.Next(owned, hasLoan: false, GameApi.Live());
                if (next.Started)
                {
                    foreach (var store in owned)
                    {
                        if (store == null
                            || store.Street != next.Street
                            || store.Number != next.Number)
                        {
                            continue;
                        }

                        var quote = Marketing.QuoteFor(store);
                        marketingCost = quote.Cost;
                        marketingGain = quote.Gain;
                        break;
                    }
                }
            }

            var pulse = BuildingSignalRead.Read(ReadBuildings(current));
            return new RunFacts(
                current.Energy,
                current.Hunger,
                current.Happiness,
                unmetDays,
                employeeState: "",
                pulse.HasDirt,
                pulse.Theft,
                pulse.Sales,
                pulse.Unmet,
                marketingCost,
                marketingGain,
                taxDue: tax.current + tax.back,
                takeoverOffer: pending == null ? 0m : pending.Value.offer,
                takeoverDailyProfit: pending == null ? 0m : pending.Value.dailyProfit);
        }

        private static bool HigherRoiQueued(
            GameInstance current,
            decimal cash,
            decimal cost,
            string? pendingOpen = null,
            decimal fullCapexNeed = 0m,
            int ownedStores = 0)
        {
            var pending = pendingOpen ?? WinRun.PendingOpen;
            if (!string.IsNullOrEmpty(pending))
            {
                return true;
            }

            var ownedLots = OwnedLots(current);
            var ownedCount = ownedStores > 0 ? ownedStores : (ownedLots == null ? 0 : ownedLots.Count);
            if (Money.FullCapexTakeQueued(cash, cost, fullCapexNeed, ownedCount))
            {
                return true;
            }

            return ownedCount >= 2 && !HeadquartersFitted(current);
        }

        private static bool HeadquartersFitted(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return false;
            }

            foreach (var registration in current.BuildingRegistrations)
            {
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == BusinessTypes.Headquarters
                    && HqGate.BlueprintFitted(StoreOpsBridge.HasItems(registration)))
                {
                    return true;
                }
            }

            return false;
        }

        private static LoanBalance? LiveLoan(GameInstance current)
        {
            if (current.Loans == null)
            {
                return null;
            }

            foreach (var loan in current.Loans)
            {
                if (loan == null || loan.remainingAmount <= 0f)
                {
                    continue;
                }

                var rate = loan.dailyInterest <= 0
                    ? 0m
                    : (decimal)loan.dailyInterest / (decimal)loan.remainingAmount;
                return new LoanBalance((decimal)loan.remainingAmount, loan.dailyInterest, rate, loan.dailyPayment);
            }

            return null;
        }

        private static List<BuildingYield> ReadYields(GameInstance current)
        {
            var rows = new List<BuildingYield>();
            if (current.buildingsForSale == null)
            {
                return rows;
            }

            foreach (var sale in current.buildingsForSale)
            {
                if (sale == null || sale.address == null)
                {
                    continue;
                }

                var rent = 0m;
                var registration = sale.BuildingRegistration;
                if (registration != null)
                {
                    rent = ToMoney(registration.RentPerDay);
                }

                rows.Add(new BuildingYield(
                    sale.address.streetName ?? "",
                    sale.address.streetNumber,
                    ToMoney(sale.buildingPrice),
                    rent));
            }

            return rows;
        }

        public static int OwnedBuildingCount()
        {
            try
            {
                var current = SaveGameManager.Current;
                return current == null ? 0 : ReadBuildings(current).Count;
            }
            catch (Exception)
            {
                return 0;
            }
        }

        private static List<BuildingReading> ReadBuildings(GameInstance current)
        {
            var rows = new List<BuildingReading>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || !building.RentedByPlayer
                    || string.IsNullOrEmpty(building.businessTypeName)
                    || string.IsNullOrEmpty(building.StreetName)
                    || building.StreetNumber <= 0)
                {
                    continue;
                }

                rows.Add(new BuildingReading(
                    building.StreetName,
                    building.StreetNumber,
                    DirtSpots(building),
                    building.stolenItemsCost > 0f ? (decimal)building.stolenItemsCost : 0m,
                    CompletedSales(building, current.Day),
                    DemandSets(building, out var fulfilled),
                    fulfilled));
            }

            return rows;
        }

        private static int DirtSpots(BuildingRegistration building)
        {
            if (building.dirtSpots == null)
            {
                return 0;
            }

            var spots = 0;
            foreach (var spot in building.dirtSpots)
            {
                if (spot != null && spot.dirtiness > 0f)
                {
                    spots++;
                }
            }

            return spots;
        }

        private static decimal CompletedSales(BuildingRegistration building, int today)
        {
            if (building.orderHistory == null)
            {
                return 0m;
            }

            var revenue = 0f;
            var day = 0;
            foreach (var entry in building.orderHistory)
            {
                if (entry == null || entry.dayNumber >= today || entry.dayNumber < day)
                {
                    continue;
                }

                day = entry.dayNumber;
                revenue = entry.totalRevenue;
            }

            return revenue > 0f ? (decimal)revenue : 0m;
        }

        private static int DemandSets(BuildingRegistration building, out int fulfilled)
        {
            fulfilled = 0;
            var type = Helpers.BusinessTypeHelper.GetData(building);
            if (type == null || type.customerDemandSets == null)
            {
                return 0;
            }

            var met = new HashSet<string>(System.StringComparer.Ordinal);
            if (building.cachedFulfilledCustomerDemands != null)
            {
                foreach (var name in building.cachedFulfilledCustomerDemands)
                {
                    if (!string.IsNullOrEmpty(name))
                    {
                        met.Add(name);
                    }
                }
            }

            var sets = 0;
            foreach (var demand in type.customerDemandSets)
            {
                if (demand == null || string.IsNullOrEmpty(demand.type))
                {
                    continue;
                }

                sets++;
                if (met.Contains(demand.type))
                {
                    fulfilled++;
                }
            }

            return sets;
        }

        private static List<GarageCargo> ReadGarageCargo(GameInstance current)
        {
            var rows = new List<GarageCargo>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            var vehicles = new Dictionary<string, VehicleInstance>(System.StringComparer.Ordinal);
            if (current.VehicleInstances != null)
            {
                foreach (var vehicle in current.VehicleInstances)
                {
                    if (vehicle == null || string.IsNullOrEmpty(vehicle.id) || vehicles.ContainsKey(vehicle.id))
                    {
                        continue;
                    }

                    vehicles.Add(vehicle.id, vehicle);
                }
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var warehouse = building as Warehouse;
                if (warehouse == null
                    || warehouse.businessTypeName != GameIds.BusinessWarehouse
                    || warehouse.vehicleSlots == null)
                {
                    continue;
                }

                foreach (var slot in warehouse.vehicleSlots)
                {
                    if (slot == null)
                    {
                        continue;
                    }

                    var filled = !string.IsNullOrEmpty(slot.vehicleInstanceId);
                    if (!filled
                        || slot.vehicleInstanceId == null
                        || !vehicles.TryGetValue(slot.vehicleInstanceId, out var vehicle))
                    {
                        rows.Add(new GarageCargo(0, 0, filled));
                        continue;
                    }

                    var kind = VehicleTypeHelper.GetVehicleType(vehicle.vehicleTypeName);
                    var capacity = kind == null ? 0 : kind.maxCargoCapacity;
                    var carried = 0;
                    if (vehicle.cargoInstances != null)
                    {
                        foreach (var box in vehicle.cargoInstances)
                        {
                            if (box != null && box.amount > 0)
                            {
                                carried += box.amount;
                            }
                        }
                    }

                    rows.Add(new GarageCargo(carried, capacity, true));
                }
            }

            return rows;
        }

        private static IReadOnlyList<StoreHealth> OwnedStoreHealth(GameInstance current)
        {
            StoreHealth.ResetIfNewSave(current);
            var rows = new List<StoreHealth>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            var profitIndex = StoreHealth.IndexForDay(Days(current), current.Day);
            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null
                    || !building.RentedByPlayer
                    || string.IsNullOrEmpty(building.StreetName)
                    || building.StreetNumber <= 0
                    || HomeRent.SkipStoreWork(building.GetBuildingType()))
                {
                    continue;
                }

                var type = building.businessTypeName ?? "";
                var family = StoreFamily.For(type);
                var mode = Modes.Of(type);
                var goods = family == "specialty" || family == "food" || family == "durables" || family == "service";
                var bare = BareLease.IsEmptyType(type);
                if (!bare && !goods && mode != BusinessMode.Workstation)
                {
                    continue;
                }

                var place = building.StreetName
                    + " "
                    + building.StreetNumber.ToString(CultureInfo.InvariantCulture);
                var headcount = building.aiEmployees == null ? 0 : building.aiEmployees.Count;
                var reused = StoreHealth.ReuseReady(
                    place,
                    current.Day,
                    headcount,
                    building.temporarilyClosed);
                if (reused != null)
                {
                    rows.Add(reused);
                    continue;
                }

                var cargo = bare ? new Dictionary<string, int>() : FixtureCargo(building);
                var needed = bare ? new List<string>() : Wholesaler.Catalog(type);
                var staff = SenseStaff(building);
                var todayOrder = bare ? StoreHealth.OrderDaySales(0, 0m) : OrderDaySales(building, current.Day);
                var priorOrder = bare ? StoreHealth.OrderDaySales(0, 0m) : OrderDaySales(building, current.Day - 1);
                var sales = StoreHealth.CompletedDaySales(
                    todayOrder.Customers,
                    todayOrder.Revenue,
                    priorOrder.Customers,
                    priorOrder.Revenue);
                var statementProfits = bare
                    ? Array.Empty<decimal>()
                    : StoreHealth.LookupProfits(
                        profitIndex,
                        building.StreetName,
                        building.StreetNumber);
                var incomeProfits = bare ? Array.Empty<decimal>() : OpenDayProfits(building);
                var rawProfits = statementProfits.Count > 0 ? statementProfits : incomeProfits;
                if (OfficeLeap.IsLawFirm(type) && statementProfits.Count > 0)
                {
                    rawProfits = StoreHealth.OpenScheduleProfits(
                        StoreHealth.LookupDays(
                            profitIndex,
                            building.StreetName,
                            building.StreetNumber),
                        statementProfits,
                        SchedulePolicy.MonToFriMask);
                }

                var profits = StoreHealth.DropIncompleteTail(rawProfits, sales.Customers);
                var stations = bare
                    ? Modes.Read("", Array.Empty<string>())
                    : Modes.Read(type, PlacedNames(building));
                var health = StoreHealth.Assess(
                    new StoreFacts(
                        place,
                        building.temporarilyClosed,
                        needed,
                        cargo,
                        bare ? false : staff.RegisterStaffed,
                        bare ? false : staff.CleanerStaffed,
                        bare ? 0f : staff.Satisfaction,
                        scheduledOpen: StoreHealth.ScheduledOpenToday(bare, ScheduleOpenToday(building)),
                        dailyCustomers: sales.Customers,
                        dailyRevenue: sales.Revenue,
                        recentOpenDayProfits: profits,
                        businessType: type,
                        stylingStations: stations.Styling,
                        completeWorkstations: stations.Workstations,
                        stationRequired: StationRequired(building, type),
                        bare: bare));
                StoreHealth.KeepReady(place, health, current.Day, headcount, building.temporarilyClosed);
                rows.Add(health);
            }

            return rows;
        }

        // Same schedule day vanilla BusinessHelper.IsBusinessOpen reads (BuildingHelper.GetTodaySchedule).
        // Null when the building has no schedule today. Pure gating lives in StoreHealth.ScheduledOpenToday.
        private static bool? ScheduleOpenToday(BuildingRegistration building)
        {
            return Helpers.BuildingHelper.GetTodaySchedule(building)?.isOpen;
        }

        private static bool InsideBuilding(BuildingRegistration building)
        {
            return StarterBridge.Inside(
                new BuildingRent(
                    building.StreetName ?? "",
                    building.StreetNumber,
                    true,
                    ""));
        }

        private static StaffSense SenseStaff(BuildingRegistration building)
        {
            var fromShifts = StoreStaff.FromShifts(
                ReadStaffShifts(building),
                building.warnedLastHourAboutNoEmployee);
            var type = building.businessTypeName ?? "";
            var stationRequired = StationRequired(building, type);
            var headcount = building.aiEmployees == null ? 0 : building.aiEmployees.Count;
            var register = StoreStaff.RegisterOnDuty(
                fromShifts.RegisterStaffed,
                FitOut.CashierNeeded(type),
                stationRequired,
                headcount,
                StoreStaff.ReadsCashRegister(type) ? () => CashierBridge.HasCashier(building) : null).Staffed;
            var cleaner = StoreStaff.CleanerOnStation(
                fromShifts.CleanerStaffed,
                InsideBuilding(building),
                () => StoreOpsBridge.HasCleaner(building)).Staffed;
            var satisfaction = StoreStaff.Satisfaction(
                register,
                cleaner,
                building.warnedLastHourAboutNoEmployee,
                ReadEmployeeSatisfactions(building),
                type,
                stationRequired);
            return StoreStaff.Sense(
                register,
                cleaner,
                satisfaction,
                employeeHeadcount: building.aiEmployees == null ? 0 : building.aiEmployees.Count);
        }

        // Same 14h golden window StoreOpsBridge uses to treat a gym as staffed.
        private static bool StationRequired(BuildingRegistration building, string? type)
        {
            var from = RemoteOps.StartHour;
            var to = RemoteOps.EndHour;
            if (building?.scheduleDays != null)
            {
                foreach (var day in building.scheduleDays)
                {
                    if (day == null || !day.isOpen || day.openingHourSlots == null || day.openingHourSlots.Count == 0)
                    {
                        continue;
                    }

                    var slot = day.openingHourSlots[0];
                    if (slot == null)
                    {
                        continue;
                    }

                    from = slot.startingHour;
                    to = slot.endingHour;
                    break;
                }
            }

            return StoreHealth.StationRequired(type, from, to);
        }

        // 19.4.5: reads real employee satisfaction (0..100) for player staff assigned to this building.
        private static IReadOnlyList<float> ReadEmployeeSatisfactions(BuildingRegistration building)
        {
            var values = new List<float>();
            if (building?.Address == null)
            {
                return values;
            }

            var employees = Helpers.EmployeeHelper.GetEmployeeInstances(
                new EmployeeInstancesQueryInfo { withAssignedAddress = building.Address });
            if (employees == null)
            {
                return values;
            }

            foreach (var employee in employees)
            {
                if (employee != null)
                {
                    values.Add(employee.satisfaction);
                }
            }

            return values;
        }

        private static IReadOnlyList<StaffShift> ReadStaffShifts(BuildingRegistration building)
        {
            var rows = new List<StaffShift>();
            if (building?.scheduleDays == null)
            {
                return rows;
            }

            var cleanerStations = new HashSet<string>(StringComparer.Ordinal);
            if (building.itemInstances != null)
            {
                foreach (var item in building.itemInstances.Values)
                {
                    if (item != null
                        && item.itemName == "ba:itemname_cleaningstation"
                        && !string.IsNullOrEmpty(item.id))
                    {
                        cleanerStations.Add(item.id);
                    }
                }
            }

            // 10.6a.4e. Score today's schedule only. A Monday register shift
            // must not keep g3=true when today's register is empty.
            var today = Helpers.BuildingHelper.GetTodaySchedule(building);
            if (today?.workShifts == null)
            {
                return rows;
            }

            foreach (var shift in today.workShifts)
            {
                if (shift == null || string.IsNullOrEmpty(shift.employeeId))
                {
                    continue;
                }

                var itemId = shift.itemInstanceId ?? "";
                var kind = RemoteOps.ShiftKind(
                    ShiftItemName(building, itemId, cleanerStations),
                    shift.type == WorkShiftType.Cleaning);
                if (kind.Length == 0)
                {
                    continue;
                }

                rows.Add(new StaffShift(shift.employeeId, itemId, kind));
            }

            return rows;
        }

        private static string ShiftItemName(
            BuildingRegistration building,
            string itemId,
            HashSet<string> cleanerStations)
        {
            if (cleanerStations.Contains(itemId))
            {
                return "ba:itemname_cleaningstation";
            }

            if (building?.itemInstances == null || itemId.Length == 0)
            {
                return "";
            }

            foreach (var item in building.itemInstances.Values)
            {
                if (item != null && item.id == itemId)
                {
                    return item.itemName ?? "";
                }
            }

            return "";
        }

        private static IReadOnlyList<string> PlacedNames(BuildingRegistration building)
        {
            var names = new List<string>();
            if (building.itemInstances == null)
            {
                return names;
            }

            foreach (var item in building.itemInstances.Values)
            {
                if (item != null && !string.IsNullOrEmpty(item.itemName))
                {
                    names.Add(item.itemName);
                }
            }

            return names;
        }

        private static IReadOnlyDictionary<string, int> FixtureCargo(BuildingRegistration building)
        {
            var rows = new List<CargoAmount>();
            if (building.itemInstances == null)
            {
                return StoreHealth.CountCargoAmounts(rows);
            }

            foreach (var item in building.itemInstances.Values)
            {
                CollectCargoAmounts(item, rows);
            }

            return StoreHealth.CountCargoAmounts(rows);
        }

        private static void CollectCargoAmounts(ItemInstance item, List<CargoAmount> rows)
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

        private static DaySales OrderDaySales(BuildingRegistration building, int day)
        {
            if (building?.orderHistory == null || day <= 0)
            {
                return StoreHealth.OrderDaySales(0, 0m);
            }

            foreach (var entry in building.orderHistory)
            {
                if (entry == null || entry.dayNumber != day)
                {
                    continue;
                }

                return StoreHealth.OrderDaySales(entry.totalCustomers, (decimal)entry.totalRevenue);
            }

            return StoreHealth.OrderDaySales(0, 0m);
        }

        private static IReadOnlyList<decimal> OpenDayProfits(BuildingRegistration building)
        {
            if (building.dailyIncomes == null || building.dailyIncomes.Count == 0)
            {
                return Array.Empty<decimal>();
            }

            var rows = new List<decimal>(building.dailyIncomes.Count);
            foreach (var income in building.dailyIncomes)
            {
                rows.Add((decimal)income);
            }

            return rows;
        }

        private static IReadOnlyDictionary<string, int> OwnedByFamily(GameInstance current)
        {
            var owned = new Dictionary<string, int>(StringComparer.Ordinal);
            if (current.BuildingRegistrations == null)
            {
                return owned;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                if (building == null || !building.RentedByPlayer || string.IsNullOrEmpty(building.businessTypeName))
                {
                    continue;
                }

                var family = StoreFamily.For(building.businessTypeName);
                if (string.IsNullOrEmpty(family))
                {
                    continue;
                }

                owned.TryGetValue(family, out var count);
                owned[family] = count + 1;
            }

            return owned;
        }

        // Mirrors BizManPresentation.RentBuilding (trafficIndex, Neighbourhood, deposit + default layout + day-1 rent)
        // plus CityMapFilters.ApplyFilters suitable building type for the store being opened.
        private static IReadOnlyList<SiteCandidate> SiteCandidates(
            GameInstance current,
            string businessTypeName,
            decimal dailyWages = 0m)
        {
            var rows = new List<SiteCandidate>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            var wanted = Helpers.BusinessTypeHelper.GetSuitableBuildingType(businessTypeName);

            var byStreet = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var byNeighborhood = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var building in current.BuildingRegistrations)
            {
                var reg = building as BuildingRegistration;
                if (reg == null || (!reg.RentedByPlayer && !reg.BuildingOwnedByPlayer))
                {
                    continue;
                }

                var family = StoreFamily.For(reg.businessTypeName ?? "");
                if (string.IsNullOrEmpty(family))
                {
                    continue;
                }

                var streetKey = reg.StreetName ?? "";
                if (streetKey.Length > 0)
                {
                    byStreet.TryGetValue(streetKey, out var sc);
                    byStreet[streetKey] = sc + 1;
                }

                var ownedDef = Helpers.BuildingHelper.GetBuilding(reg.Address);
                var hoodKey = ownedDef?.Neighbourhood ?? "";
                if (hoodKey.Length > 0)
                {
                    byNeighborhood.TryGetValue(hoodKey, out var nc);
                    byNeighborhood[hoodKey] = nc + 1;
                }
            }

            var rivalsEnabled = BigAmbitions.Rivals.RivalsHelper.IsFeatureEnabled;
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null)
                {
                    continue;
                }

                var def = Helpers.BuildingHelper.GetBuilding(registration.Address);
                var dlcOwned = def == null || def.requiredDLC.DlcIsOwned();
                var activeRival = false;
                if (rivalsEnabled && !registration.BuildingOwnedByPlayer)
                {
                    var rival = BigAmbitions.Rivals.RivalsHelper.GetSpecialRival(registration.buildingOwnerRivalId);
                    if (rival != null && rival.rivalData != null)
                    {
                        var state = BigAmbitions.Rivals.RivalsHelper.GetSpecialRivalState(rival.rivalData.id);
                        activeRival = state != null && state.isActive;
                    }
                }

                var requireStarterOffer = businessTypeName != BusinessTypes.Headquarters
                && !OfficeLeap.IsLawFirm(businessTypeName);
                var screen = Rent.ScreenLot(
                    registration.AvailableForRent,
                    registration.RentedByPlayer,
                    registration.BuildingCached?.BuildingType,
                    wanted,
                    dlcOwned,
                    registration.BuildingOwnedByPlayer,
                    rivalsEnabled,
                    activeRival,
                    requireStarterOffer
                        ? () =>
                        {
                            try
                            {
                                return StarterBridge.Offers(registration).Count > 0;
                            }
                            catch (Exception ex)
                            {
                                CrashTrace.Seen(ex, "LiveDump.SiteCandidates.1", "");
                                return false;
                            }
                        }
                        : null,
                    requireStarterOffer);
                if (!screen.Accepted)
                {
                    continue;
                }

                var street = registration.StreetName ?? "";
                var number = registration.StreetNumber;
                if (street.Length == 0 || number <= 0)
                {
                    continue;
                }

                var dailyRentInt = def != null ? def.GetBuildingDailyMarketRent() : (int)registration.RentPerDay;
                var deposit = Helpers.BuildingHelper.CalculateDeposit(registration, dailyRentInt);
                var defaultLayout = def != null ? Helpers.BuildingHelper.CalculateDefaultLayoutPrice(def.Address) : 0;
                var cost = Where.UpfrontRentCost(ToMoney(deposit), ToMoney(defaultLayout), ToMoney(dailyRentInt));
                var traffic = def != null && def.trafficIndex > 0 ? (decimal)def.trafficIndex : 0m;
                var neighborhood = def?.Neighbourhood ?? "";
                byStreet.TryGetValue(street, out var familyOnStreet);
                byNeighborhood.TryGetValue(neighborhood, out var inNeighborhood);
                var capacity = registration.customerCapacity;
                if (capacity <= 0 && def != null)
                {
                    capacity = def.GetCustomerCapacity;
                }

                if (capacity < 0)
                {
                    capacity = 0;
                }

                rows.Add(new SiteCandidate(
                    street,
                    number,
                    familyOnStreet: familyOnStreet,
                    traffic: traffic,
                    dailyRent: Where.NormalizedRent(ToMoney(dailyRentInt)),
                    cost: cost,
                    neighborhood: neighborhood,
                    businessesInNeighborhood: inNeighborhood,
                    capacity: capacity,
                    fullCapexNeed: FullCapex.ForSite(
                        cost,
                        ToMoney(deposit),
                        ToMoney(defaultLayout),
                        OfficeLeap.SeedStock(businessTypeName),
                        dailyWages)));
            }

            return rows;
        }

        private static IReadOnlyList<WarehouseLot> WarehouseLots(GameInstance current)
        {
            var rows = new List<WarehouseLot>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            var wanted = Helpers.BusinessTypeHelper.GetSuitableBuildingType(BusinessTypes.Warehouse);
            var rivalsEnabled = BigAmbitions.Rivals.RivalsHelper.IsFeatureEnabled;
            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null)
                {
                    continue;
                }

                var def = Helpers.BuildingHelper.GetBuilding(registration.Address);
                var dlcOwned = def == null || def.requiredDLC.DlcIsOwned();
                var activeRival = false;
                if (rivalsEnabled && !registration.BuildingOwnedByPlayer)
                {
                    var rival = BigAmbitions.Rivals.RivalsHelper.GetSpecialRival(registration.buildingOwnerRivalId);
                    if (rival != null && rival.rivalData != null)
                    {
                        var state = BigAmbitions.Rivals.RivalsHelper.GetSpecialRivalState(rival.rivalData.id);
                        activeRival = state != null && state.isActive;
                    }
                }

                var screen = Rent.ScreenLot(
                    registration.AvailableForRent,
                    registration.RentedByPlayer,
                    registration.BuildingCached?.BuildingType,
                    wanted,
                    dlcOwned,
                    registration.BuildingOwnedByPlayer,
                    rivalsEnabled,
                    activeRival,
                    starterOffer: null,
                    requireStarterOffer: false);
                if (!screen.Accepted)
                {
                    continue;
                }

                var street = registration.StreetName ?? "";
                var number = registration.StreetNumber;
                if (street.Length == 0 || number <= 0)
                {
                    continue;
                }

                var sizeId = def?.BuildingSize ?? registration.BuildingCached?.BuildingSize ?? "";
                var version = def != null ? def.BuildingVersion : (registration.BuildingCached?.BuildingVersion ?? 1);
                var size = WarehouseRent.SizeCode(sizeId, version);
                var bays = WarehouseRent.FallbackBays(size);
                try
                {
                    var data = Buildings.BuildingSizeHelper.GetData(sizeId);
                    if (data != null && data.numberOfVehicleSlots > 0)
                    {
                        bays = data.numberOfVehicleSlots;
                    }
                }
                catch (Exception ex)
                {
                    CrashTrace.Seen(ex, "LiveDump.WarehouseLots.1", sizeId);
                }

                var dailyRentInt = def != null ? def.GetBuildingDailyMarketRent() : (int)registration.RentPerDay;
                var deposit = Helpers.BuildingHelper.CalculateDeposit(registration, dailyRentInt);
                var defaultLayout = def != null ? Helpers.BuildingHelper.CalculateDefaultLayoutPrice(def.Address) : 0;
                var cost = Where.UpfrontRentCost(ToMoney(deposit), ToMoney(defaultLayout), ToMoney(dailyRentInt));
                var traffic = def != null && def.trafficIndex > 0 ? (decimal)def.trafficIndex : 0m;
                rows.Add(new WarehouseLot(
                    street,
                    number,
                    def?.Neighbourhood ?? "",
                    size,
                    bays,
                    Where.NormalizedRent(ToMoney(dailyRentInt)),
                    cost,
                    traffic));
            }

            return rows;
        }

        private static bool WarehouseOwned(GameInstance current)
        {
            return FindOwnedWarehouse(current) != null;
        }

        private static bool FactoryOwned(GameInstance current)
        {
            return FindOwnedFactory(current) != null;
        }

        private static BuildingRegistration? FindOwnedFactory(GameInstance current)
        {
            if (current.BuildingRegistrations == null)
            {
                return null;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == BusinessTypes.Factory)
                {
                    return registration;
                }
            }

            return null;
        }

        private static BuildingRegistration? FindOwnedWarehouse(GameInstance current)
        {
            BuildingRegistration? fallback = null;
            foreach (var warehouse in OwnedWarehouses(current))
            {
                var size = WarehouseFitBridge.SizeOf(warehouse);
                var bays = WarehouseRent.FallbackBays(size);
                if (TypedHub.IsImportSize(size, bays))
                {
                    return warehouse;
                }

                if (fallback == null)
                {
                    fallback = warehouse;
                }
            }

            return fallback;
        }

        private static List<Warehouse> OwnedWarehouses(GameInstance current)
        {
            var rows = new List<Warehouse>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var warehouse = building as Warehouse;
                if (warehouse != null
                    && warehouse.RentedByPlayer
                    && warehouse.businessTypeName == BusinessTypes.Warehouse)
                {
                    rows.Add(warehouse);
                }
            }

            return rows;
        }

        private static bool HasSuppliedStores(GameInstance current)
        {
            foreach (var stop in Plans(current))
            {
                if (stop != null && stop.Day == null && stop.Destination.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static List<string> OwnedGoodsTypes(GameInstance current)
        {
            var types = new List<string>();
            if (current.BuildingRegistrations == null)
            {
                return types;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || !TypedHub.NeedsGoodsHub(registration.businessTypeName)
                    || types.Contains(registration.businessTypeName))
                {
                    continue;
                }

                types.Add(registration.businessTypeName);
            }

            if (FactoryConnect.ShouldRentJewelryHub(
                    FactoryConnectBridge.FactoryProduced(current),
                    FactoryConnectBridge.FindJewelryHub(current) != null)
                && !types.Contains(BusinessTypes.JewelryStore))
            {
                types.Add(BusinessTypes.JewelryStore);
            }

            return types;
        }

        private static int CountOwnedType(GameInstance current, string type)
        {
            var count = 0;
            if (current.BuildingRegistrations == null)
            {
                return count;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration != null
                    && registration.RentedByPlayer
                    && registration.businessTypeName == type)
                {
                    count++;
                }
            }

            return count;
        }

        private static void ApplyWantedName(string localAppData, int day, BuildingRegistration registration)
        {
            var wanted = WantedName(registration);
            if (!Starter.NeedsRename(registration.BusinessName, wanted))
            {
                return;
            }

            registration.BusinessName = wanted;
            Starter.RecordName(
                localAppData,
                day,
                registration.StreetName,
                registration.StreetNumber,
                wanted);
            SaveGameManager.MarkChange();
        }

        private static string WantedName(BuildingRegistration registration)
        {
            if (registration.businessTypeName == BusinessTypes.Warehouse)
            {
                var size = WarehouseFitBridge.SizeOf(registration);
                var bays = WarehouseRent.FallbackBays(size);
                if (TypedHub.IsTypedSize(size, bays))
                {
                    var type = TypedHub.TypeFromHubName(registration.BusinessName);
                    if (type.Length == 0)
                    {
                        return registration.BusinessName ?? "";
                    }

                    return TypedHub.HubName(
                        type,
                        registration.Neighborhood,
                        registration.StreetName,
                        registration.StreetNumber);
                }

                return Starter.ImportHubName(
                    registration.Neighborhood,
                    registration.StreetName,
                    registration.StreetNumber);
            }

            return Starter.BusinessName(
                registration.businessTypeName,
                registration.Neighborhood,
                registration.StreetName,
                registration.StreetNumber);
        }

        private static Warehouse? FindTypedHub(GameInstance current, string type)
        {
            Warehouse? unnamed = null;
            foreach (var warehouse in OwnedWarehouses(current))
            {
                var size = WarehouseFitBridge.SizeOf(warehouse);
                var bays = WarehouseRent.FallbackBays(size);
                if (!TypedHub.IsTypedSize(size, bays) || !TypedHub.OwnsHub(warehouse.BusinessName, type))
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(warehouse.BusinessName))
                {
                    return warehouse;
                }

                if (unnamed == null)
                {
                    unnamed = warehouse;
                }
            }

            return unnamed;
        }

        private static int CountPlanStops(GameInstance current, BuildingRegistration warehouse)
        {
            var key = Restock.DumpWarehouse(
                warehouse.businessTypeName,
                warehouse.BusinessName,
                warehouse.StreetName,
                warehouse.StreetNumber);
            var place = (warehouse.StreetName ?? "") + " " + warehouse.StreetNumber.ToString(CultureInfo.InvariantCulture);
            var stops = new HashSet<string>();
            foreach (var stop in Plans(current))
            {
                if (stop == null || stop.Day != null || stop.Destination.Length == 0)
                {
                    continue;
                }

                if (stop.Warehouse == key || stop.Warehouse == place)
                {
                    stops.Add(stop.Destination);
                }
            }

            return stops.Count;
        }

        private static IReadOnlyList<StoreLink> RebalanceTypedHubs(
            GameInstance current,
            IReadOnlyList<StoreLink> links,
            IReadOnlyList<WarehouseHold> holds,
            IReadOnlyList<DailyUnits> sales,
            IReadOnlyList<DeliveryStop> plans,
            IReadOnlyList<StoreFridge>? fridges)
        {
            var importHub = FindOwnedWarehouse(current);
            if (importHub == null)
            {
                return links ?? Array.Empty<StoreLink>();
            }

            var importKey = WarehouseKey(importHub);
            var rows = new List<StoreLink>();
            if (links != null)
            {
                foreach (var link in links)
                {
                    if (link == null)
                    {
                        continue;
                    }

                    var type = StoreType(current, link.Store);
                    var typed = FindTypedHub(current, type);
                    if (typed == null)
                    {
                        rows.Add(link);
                        continue;
                    }

                    var typedKey = WarehouseKey(typed);
                    var daily = DailyBurn(sales, link.Store, link.Item);
                    var onHand = HoldAmount(holds, typedKey, typed, link.Item);
                    var importOnHand = HoldAmount(holds, importKey, importHub, link.Item);
                    var fridge = FridgeAmount(fridges, link.Store, link.Item);
                    var home = TypedHub.HomeWarehouse(type, typedKey, importKey, onHand, daily, importOnHand, fridge);
                    EdgeDiff.Memory.Note(link.Store, link.Item, EdgeGate.Spoke(type, importOnHand, onHand, daily, fridge));
                    rows.Add(new StoreLink(link.Store, home, link.Item, link.Add, link.Drop, link.Target));
                }
            }

            if (plans != null)
            {
                foreach (var stop in plans)
                {
                    if (stop == null || stop.Day != null || stop.Destination.Length == 0)
                    {
                        continue;
                    }

                    var type = StoreType(current, stop.Destination);
                    var typed = FindTypedHub(current, type);
                    if (typed == null)
                    {
                        continue;
                    }

                    var typedKey = WarehouseKey(typed);
                    var daily = DailyBurn(sales, stop.Destination, stop.Item);
                    var onHand = HoldAmount(holds, typedKey, typed, stop.Item);
                    var importOnHand = HoldAmount(holds, importKey, importHub, stop.Item);
                    var fridge = FridgeAmount(fridges, stop.Destination, stop.Item);
                    var moved = TypedHub.SpokeLink(
                        stop.Destination,
                        type,
                        typedKey,
                        importKey,
                        onHand,
                        daily,
                        stop.Item,
                        stop.Warehouse,
                        importOnHand,
                        fridge);
                    if (moved != null)
                    {
                        EdgeDiff.Memory.Note(moved.Store, moved.Item, EdgeGate.Spoke(type, importOnHand, onHand, daily, fridge));
                        rows.Add(moved);
                    }
                }
            }

            foreach (var type in OwnedGoodsTypes(current))
            {
                var typed = FindTypedHub(current, type);
                if (typed == null)
                {
                    continue;
                }

                var typedPlace = Place(typed);
                foreach (var hold in holds)
                {
                    if (hold == null || hold.Amount <= 0 || hold.Item.Length == 0)
                    {
                        continue;
                    }

                    if (hold.Warehouse != importKey
                        && (hold.Street != importHub.StreetName || hold.Number != importHub.StreetNumber))
                    {
                        continue;
                    }

                    if (!TypedHub.ShouldFeed(type, hold.Item))
                    {
                        continue;
                    }

                    var daily = TypedHub.FeedDaily(type, hold.Item, TypeBurn(current, sales, type, hold.Item));
                    if (!TypedHub.FeedReady(hold.Amount, daily))
                    {
                        continue;
                    }

                    EdgeDiff.Memory.Note(typedPlace, hold.Item, EdgeGate.Feed(hold.Amount, daily));
                    rows.Add(TypedHub.FeedLink(typedPlace, importKey, hold.Item, daily));
                }
            }

            return rows;
        }

        private static IReadOnlyList<StoreLink> ShortFeedDrops(
            GameInstance current,
            IReadOnlyList<WarehouseHold> holds,
            IReadOnlyList<DailyUnits> sales)
        {
            var importHub = FindOwnedWarehouse(current);
            if (importHub == null)
            {
                return Array.Empty<StoreLink>();
            }

            var importKey = WarehouseKey(importHub);
            var rows = new List<StoreLink>();
            foreach (var type in OwnedGoodsTypes(current))
            {
                var typed = FindTypedHub(current, type);
                if (typed == null)
                {
                    continue;
                }

                var typedPlace = Place(typed);
                foreach (var item in Wholesaler.Catalog(type))
                {
                    if (!TypedHub.ShouldFeed(type, item) || !FactoryConnect.ImportHubFeeds(item))
                    {
                        continue;
                    }

                    var onHand = HoldAmount(holds, importKey, importHub, item);
                    var daily = TypedHub.FeedDaily(type, item, TypeBurn(current, sales, type, item));
                    var drop = TypedHub.FeedDrop(typedPlace, importKey, item, onHand, daily);
                    if (drop != null)
                    {
                        EdgeDiff.Memory.Note(typedPlace, item, EdgeGate.Feed(onHand, daily));
                        rows.Add(drop);
                    }
                }
            }

            return rows;
        }

        private static readonly HashSet<string> PaperBagLogged = new HashSet<string>();

        private static void LogPaperBagState(string localAppData, GameInstance current, string when)
        {
            if (current == null || string.IsNullOrEmpty(localAppData))
            {
                return;
            }

            var key = current.Day.ToString(CultureInfo.InvariantCulture) + "\n" + (when ?? "");
            if (!PaperBagLogged.Add(key))
            {
                return;
            }

            var holds = Holds(current);
            var importHub = "";
            var clothingHub = "";
            var gymHub = "";
            var importBags = 0;
            var clothingBags = 0;
            var gymBags = 0;
            foreach (var hold in holds)
            {
                if (hold == null || hold.Item != Wholesaler.PaperBag)
                {
                    continue;
                }

                if (hold.Warehouse.StartsWith("Import Hub", StringComparison.Ordinal))
                {
                    importHub = hold.Warehouse;
                    importBags = hold.Amount;
                }
                else if (TypedHub.TypeFromHubName(hold.Warehouse) == BusinessTypes.ClothingStore)
                {
                    clothingHub = hold.Warehouse;
                    clothingBags = hold.Amount;
                }
                else if (TypedHub.TypeFromHubName(hold.Warehouse) == BusinessTypes.Gym)
                {
                    gymHub = hold.Warehouse;
                    gymBags = hold.Amount;
                }
            }

            if (importHub.Length == 0)
            {
                importHub = NamedHub(current, "Import Hub");
            }

            if (clothingHub.Length == 0)
            {
                clothingHub = NamedHub(current, "Clothingstore Hub");
            }

            if (gymHub.Length == 0)
            {
                gymHub = NamedHub(current, "Gym Hub");
            }

            var path = LoadLog.CeoLogPath(localAppData);
            if (importHub.Length > 0)
            {
                LoadLog.AppendRaw(path, Supply.PaperBagLine(current.Day, importHub, importBags, when ?? "") + Environment.NewLine);
                RestockBridge.LogClothingContract(localAppData, current, importHub, when ?? "");
            }

            if (clothingHub.Length > 0)
            {
                LoadLog.AppendRaw(path, Supply.PaperBagLine(current.Day, clothingHub, clothingBags, when ?? "") + Environment.NewLine);
            }

            if (gymHub.Length > 0)
            {
                LoadLog.AppendRaw(path, Supply.PaperBagLine(current.Day, gymHub, gymBags, when ?? "") + Environment.NewLine);
            }

            LogFlagshipSpoke(path, current, importBags, clothingBags, when ?? "");
        }

        private static string NamedHub(GameInstance current, string prefix)
        {
            if (current.BuildingRegistrations == null)
            {
                return "";
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null || !registration.RentedByPlayer)
                {
                    continue;
                }

                var key = Restock.DumpWarehouse(
                    registration.businessTypeName,
                    registration.BusinessName,
                    registration.StreetName,
                    registration.StreetNumber);
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return key;
                }
            }

            return "";
        }

        private static void LogFlagshipSpoke(
            string path,
            GameInstance current,
            int importBags,
            int clothingBags,
            string when)
        {
            const string flagship = "ba:street_fifthavenue 57";
            var warehouse = "";
            var target = 0;
            var rank = 0;
            if (current.logisticsManagerPlans != null)
            {
                foreach (var plan in current.logisticsManagerPlans)
                {
                    if (plan?.destinations == null)
                    {
                        continue;
                    }

                    var home = FindRented(current, plan.targetAddress?.streetName ?? "", plan.targetAddress?.streetNumber ?? 0);
                    var hub = home == null
                        ? ""
                        : Restock.DumpWarehouse(
                            home.businessTypeName,
                            home.BusinessName,
                            home.StreetName,
                            home.StreetNumber);
                    var index = 0;
                    foreach (var destination in plan.destinations)
                    {
                        index++;
                        if (destination?.deliveryTargetAddress == null || destination.stockTargets == null)
                        {
                            continue;
                        }

                        var label = Place(destination.deliveryTargetAddress);
                        if (label != flagship)
                        {
                            continue;
                        }

                        foreach (var row in destination.stockTargets)
                        {
                            if (row == null || row.itemName != Wholesaler.PaperBag)
                            {
                                continue;
                            }

                            warehouse = hub;
                            target = row.targetAmount;
                            rank = index;
                        }
                    }
                }
            }

            LoadLog.AppendRaw(
                path,
                Supply.SpokeLine(
                    current.Day,
                    flagship,
                    warehouse,
                    Wholesaler.PaperBag,
                    target,
                    rank,
                    importBags,
                    clothingBags,
                    when) + Environment.NewLine);
        }

        private static void LogPausedFeeds(string localAppData, int day, IReadOnlyList<StoreLink> drops)
        {
            if (drops == null || drops.Count == 0)
            {
                return;
            }

            var path = LoadLog.CeoLogPath(localAppData);
            foreach (var drop in drops)
            {
                if (drop == null)
                {
                    continue;
                }

                LoadLog.AppendRaw(
                    path,
                    "hub.feed.paused version=" + LoadLog.Version
                    + " day=" + day.ToString(CultureInfo.InvariantCulture)
                    + " store=" + drop.Store
                    + " warehouse=" + drop.Warehouse
                    + " item=" + drop.Item
                    + " reason=short"
                    + Environment.NewLine);
            }
        }

        private static string WarehouseKey(BuildingRegistration warehouse)
        {
            return Restock.DumpWarehouse(
                warehouse.businessTypeName,
                warehouse.BusinessName,
                warehouse.StreetName,
                warehouse.StreetNumber);
        }

        private static string Place(BuildingRegistration building)
        {
            return (building.StreetName ?? "") + " "
                + building.StreetNumber.ToString(CultureInfo.InvariantCulture);
        }

        private static int TypeBurn(
            GameInstance current,
            IReadOnlyList<DailyUnits> sales,
            string type,
            string item)
        {
            var burn = 0;
            if (current.BuildingRegistrations == null || sales == null)
            {
                return burn;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null
                    || !registration.RentedByPlayer
                    || registration.businessTypeName != type)
                {
                    continue;
                }

                burn += DailyBurn(sales, Place(registration), item);
            }

            return burn;
        }

        private static void KeepImportRestock(
            GameInstance current,
            ref List<WarehouseHold> holds,
            Dictionary<string, int> shelves,
            ref List<DeliveryStop> plans)
        {
            var importHub = FindOwnedWarehouse(current);
            if (importHub == null)
            {
                return;
            }

            var size = WarehouseFitBridge.SizeOf(importHub);
            if (!TypedHub.RestockHome(size, WarehouseRent.FallbackBays(size)))
            {
                return;
            }

            var importKey = WarehouseKey(importHub);
            var importPlace = Place(importHub);
            holds = new List<WarehouseHold>(TypedHub.ImportHolds(holds, importKey.Length > 0 ? importKey : importPlace));
            if (importKey != importPlace)
            {
                foreach (var hold in TypedHub.ImportHolds(Holds(current), importPlace))
                {
                    holds.Add(hold);
                }
            }

            var keep = new HashSet<string>();
            if (importKey.Length > 0)
            {
                keep.Add(importKey);
            }

            keep.Add(importPlace);
            var drop = new List<string>();
            foreach (var pair in shelves)
            {
                if (!keep.Contains(pair.Key))
                {
                    drop.Add(pair.Key);
                }
            }

            foreach (var key in drop)
            {
                shelves.Remove(key);
            }

            var typed = new List<string>();
            foreach (var warehouse in OwnedWarehouses(current))
            {
                var hubSize = WarehouseFitBridge.SizeOf(warehouse);
                if (!TypedHub.IsTypedSize(hubSize, WarehouseRent.FallbackBays(hubSize)))
                {
                    continue;
                }

                typed.Add(WarehouseKey(warehouse));
                typed.Add(Place(warehouse));
            }

            plans = new List<DeliveryStop>(TypedHub.RestockStops(plans, importKey.Length > 0 ? importKey : importPlace, typed));
        }

        private static string StoreType(GameInstance current, string store)
        {
            if (current.BuildingRegistrations == null || string.IsNullOrEmpty(store))
            {
                return "";
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var registration = building as BuildingRegistration;
                if (registration == null)
                {
                    continue;
                }

                var place = (registration.StreetName ?? "") + " "
                    + registration.StreetNumber.ToString(CultureInfo.InvariantCulture);
                if (place == store)
                {
                    return registration.businessTypeName ?? "";
                }
            }

            return "";
        }

        private static int DailyBurn(IReadOnlyList<DailyUnits> sales, string store, string item)
        {
            var burn = 0;
            if (sales == null)
            {
                return burn;
            }

            foreach (var day in sales)
            {
                if (day != null && day.Store == store && day.Item == item && day.Units > burn)
                {
                    burn = day.Units;
                }
            }

            return burn;
        }

        private static int FridgeAmount(IReadOnlyList<StoreFridge>? fridges, string store, string item)
        {
            if (fridges == null)
            {
                return -1;
            }

            foreach (var fridge in fridges)
            {
                if (fridge != null && fridge.Store == store && fridge.Item == item)
                {
                    return fridge.OnHand;
                }
            }

            return -1;
        }

        private static int HoldAmount(
            IReadOnlyList<WarehouseHold> holds,
            string typedKey,
            BuildingRegistration typed,
            string item)
        {
            var total = 0;
            if (holds == null)
            {
                return total;
            }

            foreach (var hold in holds)
            {
                if (hold == null || hold.Item != item)
                {
                    continue;
                }

                if (hold.Warehouse == typedKey
                    || (hold.Street == typed.StreetName && hold.Number == typed.StreetNumber))
                {
                    total += hold.Amount;
                }
            }

            return total;
        }

        private static bool LawFirmReady(GameInstance current, IReadOnlyList<StoreHealth> ownedHealth)
        {
            var lots = OwnedLots(current);
            if (lots == null)
            {
                return false;
            }

            foreach (var lot in lots)
            {
                if (lot == null || !OfficeLeap.IsLawFirm(lot.BusinessType))
                {
                    continue;
                }

                var place = lot.Street + " " + lot.Number.ToString(CultureInfo.InvariantCulture);
                var health = HealthAt(ownedHealth, place);
                return health != null && health.Ready;
            }

            return false;
        }

        private static IReadOnlyList<OwnedLot> OwnedLots(GameInstance current)
        {
            var rows = new List<OwnedLot>();
            if (current.BuildingRegistrations == null)
            {
                return rows;
            }

            foreach (var building in current.BuildingRegistrations)
            {
                var reg = building as BuildingRegistration;
                if (reg == null || (!reg.RentedByPlayer && !reg.BuildingOwnedByPlayer))
                {
                    continue;
                }

                var type = reg.businessTypeName ?? "";
                if (string.IsNullOrEmpty(StoreFamily.For(type)))
                {
                    continue;
                }

                var def = Helpers.BuildingHelper.GetBuilding(reg.Address);
                var capacity = reg.customerCapacity;
                if (capacity <= 0 && def != null)
                {
                    capacity = def.GetCustomerCapacity;
                }

                if (capacity < 0)
                {
                    capacity = 0;
                }

                rows.Add(new OwnedLot(
                    reg.StreetName ?? "",
                    reg.StreetNumber,
                    def?.Neighbourhood ?? "",
                    type,
                    trading: true,
                    capacity: capacity));
            }

            return rows;
        }

        private static decimal DayTotal(GameInstance current, decimal business)
        {
            if (current.financialSummaries == null)
            {
                return business;
            }

            foreach (var summary in current.financialSummaries)
            {
                if (summary != null && summary.dayNumber == current.Day - 1)
                {
                    return ToMoney(summary.totalProfit);
                }
            }

            return business;
        }

        private static int ReadSpeed()
        {
            // Hitch #1: reuse the TimeAdvanceBridge cache — never Find every HUD refresh.
            var clock = TimeAdvanceBridge.PlayerClock();
            if (clock == null)
            {
                return TopBar.Clock(paused: false, rate: null);
            }

            var now = clock.playerGameSpeed;
            var paused = clock.Paused || now.paused;
            int? rate = paused ? null : System.Convert.ToInt32(now.speed);
            return TopBar.Clock(paused, rate);
        }

        public static string RecordPerf(string localAppData, string line)
        {
            if (string.IsNullOrEmpty(localAppData) || string.IsNullOrEmpty(line))
            {
                return "";
            }

            var path = LoadLog.CeoLogPath(localAppData);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + Environment.NewLine);
            return line;
        }

        public static decimal Operating(GameInstance? current)
        {
            return ReadCost(current).Daily;
        }

        private static AuditGuard Guard(GameInstance current)
        {
            return new AuditGuard(
                Autopilot.Enabled,
                Autopilot.DryRun,
                Cash(current),
                Operating(current),
                truckCost: 0,
                LoadLog.PinnedBuild,
                RestockBridge.PendingDue(current));
        }

        private static CostParts ReadCost(GameInstance? current)
        {
            if (current == null)
            {
                return DailyCost.Read(null, 0, 0m, 0m);
            }

            return DailyCost.Read(
                Days(current),
                current.Day,
                DailyCost.FromLoans(BankLoanBridge.LiveLoans()),
                truckCost: 0m,
                YesterdayAmount(current, summary => summary.totalUnassignedStaffWages));
        }

        private static decimal Cash(GameInstance current)
        {
            return ToMoney(Helpers.PlayerHelper.GetPersonalWealth().cash);
        }

        private static decimal YesterdayAmount(GameInstance current, Func<FinancialSummary, float> read)
        {
            if (current.financialSummaries == null)
            {
                return 0m;
            }

            var yesterday = current.Day - 1;
            foreach (var summary in current.financialSummaries)
            {
                if (summary != null && summary.dayNumber == yesterday)
                {
                    return (decimal)read(summary);
                }
            }

            return 0m;
        }

        private static CheckpointWorld CheckpointWorldFrom(
            GameInstance current,
            IReadOnlyList<StoreHealth> ownedHealth)
        {
            var lots = OwnedLots(current);
            var gymCount = Where.GymCount(lots);
            var gym1Ready = false;
            var gym1Key = "";
            var allGymsReady = gymCount > 0;
            var lawFirmReady = false;
            var sawGym = false;
            var sawLawFirm = false;
            if (lots != null)
            {
                foreach (var lot in lots)
                {
                    if (lot == null)
                    {
                        continue;
                    }

                    var place = lot.Street + " " + lot.Number.ToString(CultureInfo.InvariantCulture);
                    var health = HealthAt(ownedHealth, place);
                    if (string.Equals(lot.BusinessType, BusinessTypes.Gym, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!sawGym)
                        {
                            sawGym = true;
                            gym1Key = place;
                            gym1Ready = health != null && health.Ready;
                        }

                        if (health == null || !health.Ready)
                        {
                            allGymsReady = false;
                        }
                    }

                    if (!sawLawFirm && OfficeLeap.IsLawFirm(lot.BusinessType))
                    {
                        sawLawFirm = true;
                        lawFirmReady = health != null && health.Ready;
                    }
                }
            }

            if (!sawGym)
            {
                allGymsReady = false;
            }

            var gym1Days = CheckpointStreak.Note(
                (current.characterId ?? "") + "\n" + gym1Key,
                current.Day,
                gym1Ready);
            var warehouse = FindOwnedWarehouse(current);
            var warehouseFitted = warehouse != null
                && WarehouseFit.Fitted(
                    WarehouseFitBridge.SizeOf(warehouse),
                    WarehouseFitBridge.CountPallets(warehouse));
            var warehouseReady = CheckpointReady.Warehouse(warehouseFitted, HasSuppliedStores(current));
            var retailFlagshipReady = false;
            foreach (var store in OwnedFlagships(current))
            {
                var fitted = RetailFlagship.Fitted(
                    RetailFlagshipBridge.SizeOf(store),
                    RetailFlagshipBridge.CountStorage(store),
                    RetailFlagshipBridge.Score(store));
                var place = store.StreetName + " " + store.StreetNumber.ToString(CultureInfo.InvariantCulture);
                var health = HealthAt(ownedHealth, place);
                if (CheckpointReady.Flagship(fitted, health != null && health.Ready))
                {
                    retailFlagshipReady = true;
                    break;
                }
            }

            return new CheckpointWorld(
                gym1Ready,
                gym1Days,
                gymCount,
                allGymsReady,
                CountBareLeases(current),
                HeadquartersStaffed(current),
                lawFirmReady,
                warehouseReady: warehouseReady,
                importerBound: PurchasingStaffBridge.ImporterBound(current),
                retailFlagshipReady: retailFlagshipReady,
                factoriesRunning: false,
                goldInsurance: false,
                warChestReady: false,
                rivalsDefeated: 0,
                midtownStores: 0,
                current.SaveGameName,
                current.characterId ?? "",
                current.Day,
                ToMoney(current.Money),
                ExistingCheckpoints(current));
        }

        private static IReadOnlyList<string> ExistingCheckpoints(GameInstance current)
        {
            if (current == null || string.IsNullOrEmpty(current.characterId))
            {
                return Array.Empty<string>();
            }

            try
            {
                return CheckpointFiles.NamesIn(SaveGamePathHelper.GetCharacterFolderPath(current.characterId));
            }
            catch (Exception)
            {
                return Array.Empty<string>();
            }
        }

        private static StoreHealth? HealthAt(IReadOnlyList<StoreHealth>? ownedHealth, string place)
        {
            if (ownedHealth == null || string.IsNullOrEmpty(place))
            {
                return null;
            }

            foreach (var row in ownedHealth)
            {
                if (row != null && string.Equals(row.Place, place, StringComparison.Ordinal))
                {
                    return row;
                }
            }

            return null;
        }

        private static bool HeadquartersStaffed(GameInstance current)
        {
            if (!HeadquartersFitted(current) || current.EmployeeInstances == null)
            {
                return false;
            }

            foreach (var employee in current.EmployeeInstances)
            {
                if (employee != null
                    && !employee.IsCandidate
                    && employee.HasSkill(HqPlans.HrSkill))
                {
                    return true;
                }
            }

            return false;
        }

        private static decimal ToMoney(object value)
        {
            return System.Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        }

        private static string Place(Address address)
        {
            if (address == null)
            {
                return "";
            }

            var street = address.streetName ?? "";
            return street + " " + address.streetNumber.ToString(CultureInfo.InvariantCulture);
        }
    }
}
