using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ChaoticCEO
{
    public sealed class WholesalerOffer
    {
        public WholesalerOffer(string businessType, string wholesale)
        {
            BusinessType = businessType ?? "";
            Wholesale = wholesale ?? "";
        }

        public string BusinessType { get; }

        public string Wholesale { get; }
    }

    public sealed class WholesalerPick
    {
        public WholesalerPick(string wholesale, string street, int number, bool signed, string call)
        {
            Wholesale = wholesale ?? "";
            Street = street ?? "";
            Number = number;
            Signed = signed;
            Call = call ?? "";
        }

        public string Wholesale { get; }

        public string Street { get; }

        public int Number { get; }

        public bool Signed { get; }

        public string Call { get; }
    }

    public static class Wholesaler
    {
        /// <summary>Buffer days of stock when next delivery is pulled to tomorrow.</summary>
        public const int CoverOpenDays = 2;

        public const int MinContractAmount = 50;

        /// <summary>Live day-24: amount=70 sold through in about one open day.</summary>
        public const int StageOneDailyBurn = 70;

        public const string PaperBag = "ba:itemname_paperbag";

        /// <summary>One-day opening guess before any open day of sales. First drop is this times 1.5.</summary>
        public const int OpeningDailyGuess = 25;

        public const int PaperBagSeed = 50;

        public const int MinBurnFloor = 5;

        public const int MinLineAmount = 10;

        /// <summary>Pull check only. The order line does not multiply by this.</summary>
        public const decimal CoverMultiplier = 1.5m;

        /// <summary>Applied to the daily average only. Not applied to the stand floor, and not multiplied by the window.</summary>
        public const decimal SalesWindowMultiplier = 2.0m;

        /// <summary>A selling display at or above this fraction of its capacity stays green.</summary>
        public const decimal DisplayGreen = 2m / 3m;

        /// <summary>Below this fraction the display is red. The band between red and green is yellow.</summary>
        public const decimal DisplayRed = 1m / 3m;

        public const int MaxKeptWindow = 3;

        public const int DefaultGapDays = 2;

        /// <summary>Units one selling stand holds. Two stands are the retail floor of 200.</summary>
        public const int StandCap = 100;

        /// <summary>
        /// Units one cash register holds (live UI: Paper Bag N/1000). That capacity is the
        /// paper-bag floor only. Cover must not clip any buy line to free space (see Cover).
        /// Do not drop this back to 200 — that left the display yellow at ~1/3 full.
        /// </summary>
        public const int RegisterCap = 1000;

        public static int ContractAmount(int dailyBurn)
        {
            if (dailyBurn <= 0)
            {
                return MinContractAmount;
            }

            var sized = dailyBurn * CoverOpenDays;
            return sized < MinContractAmount ? MinContractAmount : sized;
        }

        public static int ItemAmount(string? item, int dailyBurn)
        {
            var amount = ContractAmount(dailyBurn);
            if (item == PaperBag)
            {
                return amount * 2;
            }

            return amount;
        }

        public static bool MidWeekSurvives(int onHand, int dailyBurn, int openDaysUntilNext)
        {
            if (dailyBurn <= 0)
            {
                return true;
            }

            if (openDaysUntilNext <= 0)
            {
                return onHand > 0;
            }

            return onHand >= dailyBurn * openDaysUntilNext;
        }

        public static bool NeedsReschedule(int currentDay, int nextDeliveryDay)
        {
            return nextDeliveryDay > currentDay + 1;
        }

        public static int RescheduleDay(int currentDay)
        {
            return currentDay + 1;
        }

        // Mirrors WholesaleStoreManagerDialog.OnDeliveryContractSettingsSet (deliveryFee = wholesaleStoreSettings.deliveryFee).
        public static float ContractDeliveryFee(float? settingsFee)
        {
            return settingsFee.HasValue && settingsFee.Value > 0f ? settingsFee.Value : 0f;
        }

        public static int GreenUnits(int fixtureCap)
        {
            if (fixtureCap <= 0)
            {
                return 0;
            }

            return CeilUnits(fixtureCap * DisplayGreen);
        }

        public static int RedUnits(int fixtureCap)
        {
            if (fixtureCap <= 0)
            {
                return 0;
            }

            return CeilUnits(fixtureCap * DisplayRed);
        }

        public const int PaperBagStands = 1;

        public const int DefaultRetailStands = 2;

        public const int SingleStandCount = 1;

        public static int RetailStands(string? item)
        {
            return item == PaperBag ? PaperBagStands : DefaultRetailStands;
        }

        public static int StandFloor(int stands)
        {
            if (stands <= SingleStandCount)
            {
                return 0;
            }

            return stands * StandCap;
        }

        public static int RegisterFloor(int registers)
        {
            if (registers <= 0)
            {
                return 0;
            }

            return registers * RegisterCap;
        }

        public static int Hold(string? fixture, string? item)
        {
            if (string.IsNullOrEmpty(item))
            {
                return 0;
            }

            // RegisterCap here is the paper floor for FixtureCapacity reads only.
            // Cover must ignore that capacity for paper (never clip to free space).
            var register = !string.IsNullOrEmpty(fixture)
                && fixture.IndexOf("cashregister", StringComparison.OrdinalIgnoreCase) >= 0;
            if (item == PaperBag)
            {
                return register ? RegisterCap : 0;
            }

            if (register)
            {
                return 0;
            }

            // Storage shelves: retail unit capacity for buy math. Racks keep StandCap.
            // Do not return Boxes (16 slots) — that made PlacedCount×16 look like unit capacity.
            if (!string.IsNullOrEmpty(fixture)
                && fixture.IndexOf("storageshelf", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return StorageShelf.UnitCapacity;
            }

            return StandCap;
        }

        public static int FreeSpace(int onHand, int fixtureCap)
        {
            if (fixtureCap <= 0)
            {
                return 0;
            }

            var stock = onHand < 0 ? 0 : onHand;
            var room = fixtureCap - stock;
            return room > 0 ? room : 0;
        }

        public static bool FixtureFull(int onHand, int fixtureCap)
        {
            return fixtureCap > 0 && onHand > 0 && FreeSpace(onHand, fixtureCap) == 0;
        }

        public static bool IsPointOfSaleFixture(string? fixture, bool? isPointOfSaleFlag = null)
        {
            if (isPointOfSaleFlag.HasValue)
            {
                return isPointOfSaleFlag.Value;
            }

            return !string.IsNullOrEmpty(fixture)
                && fixture.IndexOf("cashregister", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsStorageFixture(string? fixture, bool? isStorageFlag = null)
        {
            if (isStorageFlag.HasValue)
            {
                return isStorageFlag.Value;
            }

            if (string.IsNullOrEmpty(fixture))
            {
                return false;
            }

            return fixture.IndexOf("storageshelf", StringComparison.OrdinalIgnoreCase) >= 0
                || fixture.IndexOf("storagerack", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>A floor fixture that can show a product. Storage and the register do not.</summary>
        public static bool IsSellingFixture(
            string? fixture,
            bool? isStorageFlag = null,
            bool? isShowcaseFlag = null,
            bool? isPointOfSaleFlag = null)
        {
            if (IsStorageFixture(fixture, isStorageFlag) || IsPointOfSaleFixture(fixture, isPointOfSaleFlag))
            {
                return false;
            }

            if (isShowcaseFlag.HasValue)
            {
                return isShowcaseFlag.Value;
            }

            if (string.IsNullOrEmpty(fixture))
            {
                return false;
            }

            return fixture.IndexOf("productpanel", StringComparison.OrdinalIgnoreCase) >= 0
                || fixture.IndexOf("fridge", StringComparison.OrdinalIgnoreCase) >= 0
                || fixture.IndexOf("display", StringComparison.OrdinalIgnoreCase) >= 0
                || fixture.IndexOf("counter", StringComparison.OrdinalIgnoreCase) >= 0
                || (fixture.IndexOf("rack", StringComparison.OrdinalIgnoreCase) >= 0
                    && fixture.IndexOf("storage", StringComparison.OrdinalIgnoreCase) < 0);
        }

        public static CoverPlan Cover(
            string? item,
            int currentDay,
            int nextDeliveryDay,
            IReadOnlyList<CoverSale>? days,
            int onHand = 0,
            int fixtureCap = 0,
            int stands = 1)
        {
            var gap = nextDeliveryDay - currentDay;
            var stock = onHand < 0 ? 0 : onHand;

            var openDays = new List<int>();
            var soldByDay = new Dictionary<int, int>();
            var ordersByDay = new Dictionary<int, int>();
            if (days != null)
            {
                foreach (var day in days)
                {
                    if (day == null || !day.Open || day.Day <= 0 || day.Day >= currentDay)
                    {
                        continue;
                    }

                    if (!soldByDay.ContainsKey(day.Day))
                    {
                        soldByDay[day.Day] = 0;
                        ordersByDay[day.Day] = 0;
                        openDays.Add(day.Day);
                    }

                    soldByDay[day.Day] += day.Sold;
                    ordersByDay[day.Day] += day.StoreOrders;
                }
            }

            openDays.Sort();
            var name = item ?? "";
            var guess = openDays.Count == 0;
            var samples = guess ? 0 : openDays.Count == 1 ? 1 : 2;
            var older = 0;
            var newer = 0;
            decimal average;
            if (guess)
            {
                average = name == PaperBag ? PaperBagSeed : OpeningDailyGuess;
            }
            else
            {
                if (samples == 1)
                {
                    newer = soldByDay[openDays[0]];
                }
                else
                {
                    older = soldByDay[openDays[openDays.Count - 2]];
                    newer = soldByDay[openDays[openDays.Count - 1]];
                }

                if (name == PaperBag && older + newer == 0)
                {
                    if (samples == 1)
                    {
                        newer = ordersByDay[openDays[0]];
                    }
                    else
                    {
                        older = ordersByDay[openDays[openDays.Count - 2]];
                        newer = ordersByDay[openDays[openDays.Count - 1]];
                    }
                }

                if (samples == 2)
                {
                    var low = older < newer ? older : newer;
                    var high = older < newer ? newer : older;
                    if (high >= MinBurnFloor && low < MinBurnFloor)
                    {
                        older = 0;
                        newer = high;
                        samples = 1;
                    }
                }

                average = samples == 1 ? newer : (older + newer) / 2m;
                var burn = CeilUnits(average);
                if (burn < MinBurnFloor)
                {
                    burn = MinBurnFloor;
                }

                average = burn;
            }

            var daysUntilTruck = gap > 0 ? gap : 1;
            var requiredBeforeTruck = CeilUnits(average * daysUntilTruck * CoverMultiplier);
            var twoDays = CeilUnits(average * CoverOpenDays);
            var runsOut = gap > 1 && (stock < requiredBeforeTruck || stock < twoDays);
            int window;
            int next;
            bool replace;
            if (gap > MaxKeptWindow || runsOut)
            {
                window = DefaultGapDays;
                replace = true;
                next = RescheduleDay(currentDay);
            }
            else if (gap >= 1)
            {
                window = gap < DefaultGapDays ? DefaultGapDays : gap;
                replace = false;
                next = nextDeliveryDay;
            }
            else if (gap == 0)
            {
                window = DefaultGapDays;
                replace = false;
                next = currentDay;
            }
            else
            {
                window = DefaultGapDays;
                replace = true;
                next = currentDay;
            }

            var salesTarget = CeilUnits(average * SalesWindowMultiplier);
            var floor = name == PaperBag ? RegisterFloor(stands) : StandFloor(stands);
            var target = floor + salesTarget;
            var cap = fixtureCap < 0 ? 0 : fixtureCap;
            var green = GreenUnits(cap);
            var aboveGreen = green + CeilUnits(average);
            if (aboveGreen > target)
            {
                target = aboveGreen;
            }

            // A known display that is under the green line, or would fall under it before the
            // truck, is filled today. Capacity never cuts the line.
            var stillGreen = green + CeilUnits(average * daysUntilTruck);
            if (green > 0 && (stock < green || stock < stillGreen) && next != currentDay)
            {
                window = DefaultGapDays;
                replace = true;
                next = currentDay;
            }

            var raw = target - stock;
            // HARD LOCK — Cover buy amount. Do not clip need to free space for paper OR goods.
            // 14.15 clipped goods to shelf room and starved displays (paper yellow, then soda empty
            // while stock sat in storage). 1.17.8.3 restored paper; 1.17.9.1 restores goods.
            // Free space is for FixtureFull / storage-shelf orders only — never for this line.
            var need = raw < MinLineAmount ? MinLineAmount : raw;

            return new CoverPlan(
                name,
                guess,
                samples,
                older,
                newer,
                average,
                gap,
                window,
                replace,
                next,
                need,
                stock,
                target,
                cap);
        }

        private static int CeilUnits(decimal value)
        {
            if (value <= 0)
            {
                return 0;
            }

            return (int)Math.Ceiling(value);
        }

        public static string CoverLine(CoverPlan? plan, int day, string? street, int number)
        {
            if (plan == null)
            {
                return "";
            }

            var sold = plan.Guess
                ? ""
                : plan.Samples == 1
                    ? plan.NewerSold.ToString(CultureInfo.InvariantCulture)
                    : plan.OlderSold.ToString(CultureInfo.InvariantCulture)
                        + "|"
                        + plan.NewerSold.ToString(CultureInfo.InvariantCulture);
            return "contract.cover version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " item=" + plan.Item
                + " sold=" + sold
                + " average=" + plan.Average.ToString("0.##", CultureInfo.InvariantCulture)
                + " gap=" + plan.Gap.ToString(CultureInfo.InvariantCulture)
                + " window=" + plan.Window.ToString(CultureInfo.InvariantCulture)
                + " multiplier=" + SalesWindowMultiplier.ToString("0.0", CultureInfo.InvariantCulture)
                + " onHand=" + plan.OnHand.ToString(CultureInfo.InvariantCulture)
                + " target=" + plan.Target.ToString(CultureInfo.InvariantCulture)
                + " need=" + plan.Need.ToString(CultureInfo.InvariantCulture)
                + " cap=" + plan.FixtureCap.ToString(CultureInfo.InvariantCulture)
                + " replace=" + (plan.Replace ? "true" : "false")
                + " next=" + plan.NextDay.ToString(CultureInfo.InvariantCulture)
                + " guess=" + (plan.Guess ? "true" : "false");
        }

        public static string ShortRecord(SupplyGap? gap, int day, string? street, int number, int amount)
        {
            if (gap == null || gap.Reason != "short")
            {
                return "";
            }

            return "contract.short version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + (street ?? "")
                + " number=" + number.ToString(CultureInfo.InvariantCulture)
                + " item=" + gap.Item
                + " amount=" + amount.ToString(CultureInfo.InvariantCulture)
                + " line=" + gap.Target.ToString(CultureInfo.InvariantCulture);
        }

        public static string RecordShort(
            string localAppData,
            SupplyGap? gap,
            int day,
            string? street,
            int number,
            int amount)
        {
            var line = ShortRecord(gap, day, street, number, amount);
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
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

        public static string RecordCover(string localAppData, CoverPlan? plan, int day, string? street, int number)
        {
            var line = CoverLine(plan, day, street, number);
            if (line.Length == 0 || string.IsNullOrEmpty(localAppData))
            {
                return line;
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

        public static IReadOnlyList<WholesalerOffer> StageOne()
        {
            return new[]
            {
                new WholesalerOffer(BusinessTypes.GiftShop, "ba:street_firststreet 37"),
            };
        }

        /// <summary>
        /// NY Distro Inc at firststreet 37 stocks ba:itemname_paperbag.
        /// Clothing SKUs stay importer/factory; this offer is the paper-bag bridge only.
        /// </summary>
        public static IReadOnlyList<WholesalerOffer> ClothingPaperBagOffers()
        {
            return new[]
            {
                new WholesalerOffer(BusinessTypes.ClothingStore, "ba:street_firststreet 37"),
            };
        }

        public static StarterPick ClothingPaperBagPick(ApiNote? api)
        {
            var call = api == null ? "" : api.Call("wholesaler contract");
            return new StarterPick(
                BusinessTypes.ClothingStore,
                "ClothingPaperBag",
                "Flagship clothing",
                call.Length > 0,
                call,
                8,
                22);
        }

        public static IReadOnlyList<string> BridgeCatalog(string? businessType, bool paperBagOnly)
        {
            if (paperBagOnly)
            {
                return new[] { PaperBag };
            }

            return Catalog(businessType);
        }

        /// <summary>
        /// Sellable stock tokens from StreamingAssets GiftShop/*/GiftShopWholesalers.json.
        /// </summary>
        public static IReadOnlyList<string> GiftShopWholesalersStock()
        {
            return new[]
            {
                "ba:itemname_cheapgift",
                "ba:itemname_cheapflower",
                "ba:itemname_sodacan",
                "ba:itemname_paperbag",
                "ba:itemname_umbrella",
            };
        }

        /// <summary>
        /// Sellable stock from StreamingAssets Florist/A1/FloristWholesalers.json, register bag included.
        /// </summary>
        public static IReadOnlyList<string> FloristWholesalersStock()
        {
            return new[]
            {
                "ba:itemname_expensiveflower",
                "ba:itemname_umbrella",
                "ba:itemname_paperbag",
                "ba:itemname_sodacan",
                "ba:itemname_cheapflower",
            };
        }

        /// <summary>
        /// Sellable stock from StreamingAssets FastFoodRestaurant/A1/FastFoodKabob.json, register bag included.
        /// </summary>
        public static IReadOnlyList<string> FastFoodKabobStock()
        {
            return new[]
            {
                "ba:itemname_paperbag",
                "ba:itemname_sodacan",
                "ba:itemname_frenchfries",
                "ba:itemname_banana",
                "ba:itemname_apple",
                "ba:itemname_kabob",
            };
        }

        /// <summary>
        /// Cheap sellable stock from StreamingAssets InteriorDesigns/Retail/M1/ClothingStore/Competitive.json,
        /// register bag included. Expensive clothing stays factory-locked.
        /// </summary>
        public static IReadOnlyList<string> ClothingStoreStock()
        {
            return new[]
            {
                "ba:itemname_classiccheapfemaleclothing",
                "ba:itemname_classiccheapmaleclothing",
                "ba:itemname_moderncheapfemaleclothing",
                "ba:itemname_moderncheapmaleclothing",
                "ba:itemname_paperbag",
            };
        }

        public static IReadOnlyList<string> Catalog(string? businessType)
        {
            if (businessType == BusinessTypes.GiftShop)
            {
                return SkuScope.Order(GiftShopWholesalersStock());
            }

            if (businessType == BusinessTypes.Florist)
            {
                return SkuScope.Order(FloristWholesalersStock());
            }

            if (businessType == BusinessTypes.FastFoodRestaurant)
            {
                return SkuScope.Order(FastFoodKabobStock());
            }

            if (businessType == BusinessTypes.Gym)
            {
                return GymDrinks.Stock();
            }

            if (businessType == BusinessTypes.ClothingStore)
            {
                return SkuScope.Order(ClothingStoreStock());
            }

            if (businessType == BusinessTypes.JewelryStore)
            {
                return SkuScope.Order(FactoryConnect.JewelryCatalog());
            }

            return Array.Empty<string>();
        }

        public static string ContractType(string? openType, string? starterType)
        {
            if (!Modes.SignsContract(openType))
            {
                return "";
            }

            if (Catalog(openType).Count > 0)
            {
                return openType ?? "";
            }

            return starterType ?? "";
        }

        public static int FixtureCapacity(
            string? item,
            IReadOnlyList<ShelfFixture?>? fixtures,
            bool sellingOnly = false)
        {
            if (string.IsNullOrEmpty(item) || fixtures == null)
            {
                return 0;
            }

            var total = 0;
            foreach (var fixture in fixtures)
            {
                if (fixture == null || fixture.Item != item)
                {
                    continue;
                }

                if (sellingOnly && IsStorageFixture(fixture.Fixture))
                {
                    continue;
                }

                if (fixture.Capacity > 0)
                {
                    total += fixture.Capacity;
                }
            }

            return total;
        }

        public static SupplyGap? ShortLine(string? store, string? item, int contractAmount, int lineAmount)
        {
            if (string.IsNullOrEmpty(store) || string.IsNullOrEmpty(item) || lineAmount <= 0)
            {
                return null;
            }

            if (contractAmount >= lineAmount)
            {
                return null;
            }

            return new SupplyGap(store, "", item, "short", lineAmount);
        }

        public static bool Covers(IReadOnlyList<string>? needed, IReadOnlyList<string>? catalog)
        {
            if (needed == null || needed.Count == 0 || catalog == null || catalog.Count == 0)
            {
                return false;
            }

            foreach (var item in needed)
            {
                if (string.IsNullOrEmpty(item))
                {
                    continue;
                }

                var found = false;
                foreach (var entry in catalog)
                {
                    if (entry == item)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    return false;
                }
            }

            return true;
        }

        public static WholesalerPick Sign(
            BuildingRent? rent,
            StarterPick? layout,
            IReadOnlyList<WholesalerOffer>? offers,
            bool alreadySigned,
            ApiNote? api)
        {
            var call = api == null ? "" : api.Call("wholesaler contract");
            if (alreadySigned
                || rent == null
                || !rent.Rented
                || rent.Street.Length == 0
                || rent.Number <= 0
                || layout == null
                || !layout.Loaded
                || offers == null
                || call.Length == 0)
            {
                return None();
            }

            WholesalerOffer? winner = null;
            foreach (var offer in offers)
            {
                if (offer == null
                    || offer.BusinessType.Length == 0
                    || offer.Wholesale.Length == 0
                    || offer.BusinessType != layout.BusinessType)
                {
                    continue;
                }

                winner = offer;
            }

            if (winner == null)
            {
                return None();
            }

            return new WholesalerPick(winner.Wholesale, rent.Street, rent.Number, true, call);
        }

        public static string Record(string localAppData, WholesalerPick? pick, int day)
        {
            if (pick == null || !pick.Signed)
            {
                return "";
            }

            var line = "contract.signed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " wholesale=" + pick.Wholesale
                + " call=" + pick.Call;
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            LoadLog.NoteOnce(path, line);
            CeoLedger.Ingest(line);
            return line;
        }

        public static string Miss(string localAppData, WholesalerPick pick, int day)
        {
            var line = "contract.missed version=" + LoadLog.Version
                + " day=" + day.ToString(CultureInfo.InvariantCulture)
                + " street=" + pick.Street
                + " number=" + pick.Number.ToString(CultureInfo.InvariantCulture)
                + " wholesale=" + pick.Wholesale
                + " call=" + pick.Call;
            var path = LoadLog.CeoLogPath(localAppData ?? "");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            LoadLog.AppendRaw(path, line + System.Environment.NewLine);
            return line;
        }

        private static WholesalerPick None()
        {
            return new WholesalerPick("", "", 0, false, "");
        }
    }

    public sealed class ShelfFixture
    {
        public ShelfFixture(string fixture, string item, int capacity)
        {
            Fixture = fixture ?? "";
            Item = item ?? "";
            Capacity = capacity < 0 ? 0 : capacity;
        }

        public string Fixture { get; }

        public string Item { get; }

        public int Capacity { get; }
    }

    public sealed class CoverSale
    {
        public CoverSale(int day, int sold, bool open, int storeOrders = 0)
        {
            Day = day;
            Sold = sold;
            Open = open;
            StoreOrders = storeOrders;
        }

        public int Day { get; }

        public int Sold { get; }

        public bool Open { get; }

        public int StoreOrders { get; }
    }

    public sealed class CoverPlan
    {
        public CoverPlan(
            string item,
            bool guess,
            int samples,
            int olderSold,
            int newerSold,
            decimal average,
            int gap,
            int window,
            bool replace,
            int nextDay,
            int need,
            int onHand = 0,
            int target = 0,
            int fixtureCap = 0)
        {
            Item = item ?? "";
            Guess = guess;
            Samples = samples;
            OlderSold = olderSold;
            NewerSold = newerSold;
            Average = average;
            Gap = gap;
            Window = window;
            Replace = replace;
            NextDay = nextDay;
            Need = need;
            OnHand = onHand;
            Target = target;
            FixtureCap = fixtureCap;
        }

        public string Item { get; }

        public bool Guess { get; }

        public int Samples { get; }

        public int OlderSold { get; }

        public int NewerSold { get; }

        public decimal Average { get; }

        public int Gap { get; }

        public int Window { get; }

        public bool Replace { get; }

        public int NextDay { get; }

        public int Need { get; }

        public int OnHand { get; }

        public int Target { get; }

        public int FixtureCap { get; }
    }

    public sealed class WholesalerWatch
    {
        private object? _seen;

        public bool Due(object? save)
        {
            return save != null && !ReferenceEquals(_seen, save);
        }

        public void Mark(object? save)
        {
            _seen = save;
        }
    }
}
