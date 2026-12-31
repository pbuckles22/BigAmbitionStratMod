using System.Collections.Generic;

namespace ChaoticCEO
{
    public sealed class PlaybookStep
    {
        public PlaybookStep(string kind, string detail, bool chosen)
        {
            Kind = kind ?? "";
            Detail = detail ?? "";
            Chosen = chosen;
        }

        public string Kind { get; }

        public string Detail { get; }

        public bool Chosen { get; }

        public static PlaybookStep None()
        {
            return new PlaybookStep("", "", false);
        }
    }

    public sealed class OpenCandidate
    {
        public OpenCandidate(
            string type,
            string kind,
            decimal dailyProfit,
            bool wholesalerSells,
            string family,
            int ownedOfFamily,
            bool familyHasWarehouse)
        {
            Type = type ?? "";
            Kind = kind ?? "";
            DailyProfit = dailyProfit;
            WholesalerSells = wholesalerSells;
            Family = family ?? "";
            OwnedOfFamily = ownedOfFamily;
            FamilyHasWarehouse = familyHasWarehouse;
        }

        public string Type { get; }

        public string Kind { get; }

        public decimal DailyProfit { get; }

        public bool WholesalerSells { get; }

        public string Family { get; }

        public int OwnedOfFamily { get; }

        public bool FamilyHasWarehouse { get; }
    }

    public sealed class OpenPick
    {
        public OpenPick(string type, bool chosen)
        {
            Type = type ?? "";
            Chosen = chosen;
        }

        public string Type { get; }

        public bool Chosen { get; }

        public static OpenPick None()
        {
            return new OpenPick("", false);
        }
    }

    public sealed class SiteCandidate
    {
        public SiteCandidate(
            string street,
            int number,
            int familyOnStreet,
            decimal traffic,
            decimal dailyRent,
            decimal cost,
            string neighborhood = "",
            int businessesInNeighborhood = 0,
            int capacity = 0,
            decimal fullCapexNeed = 0m)
        {
            Street = street ?? "";
            Number = number;
            FamilyOnStreet = familyOnStreet;
            Traffic = traffic;
            DailyRent = dailyRent;
            Cost = cost;
            Neighborhood = neighborhood ?? "";
            BusinessesInNeighborhood = businessesInNeighborhood;
            Capacity = capacity > 0 ? capacity : 0;
            FullCapexNeed = fullCapexNeed > 0m ? fullCapexNeed : cost;
        }

        public string Street { get; }

        public int Number { get; }

        public int FamilyOnStreet { get; }

        public decimal Traffic { get; }

        public decimal DailyRent { get; }

        public decimal Cost { get; }

        public string Neighborhood { get; }

        public int BusinessesInNeighborhood { get; }

        public int Capacity { get; }

        public decimal FullCapexNeed { get; }
    }

    public sealed class SitePick
    {
        public SitePick(string street, int number, bool chosen, string reason = "", string rejected = "")
        {
            Street = street ?? "";
            Number = number;
            Chosen = chosen;
            Reason = reason ?? "";
            Rejected = rejected ?? "";
        }

        public string Street { get; }

        public int Number { get; }

        public bool Chosen { get; }

        public string Reason { get; }

        public string Rejected { get; }

        public static SitePick None(string reason = "", string rejected = "")
        {
            return new SitePick("", 0, false, reason, rejected);
        }
    }

    public sealed class LayoutPick
    {
        public LayoutPick(string blueprint, bool chosen)
        {
            Blueprint = blueprint ?? "";
            Chosen = chosen;
        }

        public string Blueprint { get; }

        public bool Chosen { get; }

        public static LayoutPick None()
        {
            return new LayoutPick("", false);
        }
    }

    public sealed class PricePick
    {
        public PricePick(string item, decimal price, bool chosen)
        {
            Item = item ?? "";
            Price = price;
            Chosen = chosen;
        }

        public string Item { get; }

        public decimal Price { get; }

        public bool Chosen { get; }

        public static PricePick None()
        {
            return new PricePick("", 0m, false);
        }
    }

    public sealed class SupplyPick
    {
        public SupplyPick(string source, string warehouse, bool dropContract, bool chosen)
        {
            Source = source ?? "";
            Warehouse = warehouse ?? "";
            DropContract = dropContract;
            Chosen = chosen;
        }

        public string Source { get; }

        public string Warehouse { get; }

        public bool DropContract { get; }

        public bool Chosen { get; }

        public static SupplyPick None()
        {
            return new SupplyPick("", "", false, false);
        }
    }

    public sealed class TruckPick
    {
        public TruckPick(string warehouse, int slot, bool chosen)
        {
            Warehouse = warehouse ?? "";
            Slot = slot;
            Chosen = chosen;
        }

        public string Warehouse { get; }

        public int Slot { get; }

        public bool Chosen { get; }

        public static TruckPick None()
        {
            return new TruckPick("", 0, false);
        }
    }

    public sealed class WarehousePick
    {
        public WarehousePick(string family, string warehouse, string action, string reason, bool chosen)
        {
            Family = family ?? "";
            Warehouse = warehouse ?? "";
            Action = action ?? "";
            Reason = reason ?? "";
            Chosen = chosen;
        }

        public string Family { get; }

        public string Warehouse { get; }

        public string Action { get; }

        public string Reason { get; }

        public bool Chosen { get; }

        public static WarehousePick None()
        {
            return new WarehousePick("", "", "", "", false);
        }
    }

    public sealed class ManagerPick
    {
        public ManagerPick(string role, string action, string warehouse, bool chosen)
        {
            Role = role ?? "";
            Action = action ?? "";
            Warehouse = warehouse ?? "";
            Chosen = chosen;
        }

        public string Role { get; }

        public string Action { get; }

        public string Warehouse { get; }

        public bool Chosen { get; }

        public static ManagerPick None()
        {
            return new ManagerPick("", "", "", false);
        }
    }

    public sealed class MoneyPick
    {
        public MoneyPick(string action, decimal amount, int dailyPayment, bool chosen, string bank = "")
        {
            Action = action ?? "";
            Amount = amount;
            DailyPayment = dailyPayment;
            Chosen = chosen;
            Bank = bank ?? "";
        }

        public string Action { get; }

        public decimal Amount { get; }

        public int DailyPayment { get; }

        public bool Chosen { get; }

        public string Bank { get; }

        public static MoneyPick None()
        {
            return new MoneyPick("", 0m, 0, false);
        }
    }

    public sealed class EstatePick
    {
        public EstatePick(string street, int number, string kind, decimal days, bool chosen)
        {
            Street = street ?? "";
            Number = number;
            Kind = kind ?? "";
            Days = days;
            Chosen = chosen;
        }

        public string Street { get; }

        public int Number { get; }

        public string Kind { get; }

        public decimal Days { get; }

        public bool Chosen { get; }

        public static EstatePick None()
        {
            return new EstatePick("", 0, "", 0m, false);
        }
    }

    public sealed class ClosePick
    {
        public ClosePick(string action, bool chosen)
        {
            Action = action ?? "";
            Chosen = chosen;
        }

        public string Action { get; }

        public bool Chosen { get; }

        public static ClosePick None()
        {
            return new ClosePick("", false);
        }
    }

    public sealed class RunPick
    {
        public RunPick(string action, bool chosen)
        {
            Action = action ?? "";
            Chosen = chosen;
        }

        public string Action { get; }

        public bool Chosen { get; }

        public static RunPick None()
        {
            return new RunPick("", false);
        }
    }

    public sealed class TaxPaymentPick
    {
        public TaxPaymentPick(string kind, decimal amount, bool chosen)
        {
            Kind = kind ?? "";
            Amount = amount;
            Chosen = chosen;
        }

        public string Kind { get; }

        public decimal Amount { get; }

        public bool Chosen { get; }

        public static TaxPaymentPick None()
        {
            return new TaxPaymentPick("", 0m, false);
        }
    }

    public sealed class StarterPick
    {
        public StarterPick(
            string businessType,
            string layout,
            string name,
            bool loaded,
            string call,
            int openFrom,
            int openTo)
        {
            BusinessType = businessType ?? "";
            Layout = layout ?? "";
            Name = name ?? "";
            Loaded = loaded;
            Call = call ?? "";
            OpenFrom = openFrom;
            OpenTo = openTo;
        }

        public string BusinessType { get; }

        public string Layout { get; }

        public string Name { get; }

        public bool Loaded { get; }

        public string Call { get; }

        public int OpenFrom { get; }

        public int OpenTo { get; }
    }

    public sealed class StarterOffer
    {
        public StarterOffer(string businessType, string layout, decimal dailyProfit)
        {
            BusinessType = businessType ?? "";
            Layout = layout ?? "";
            DailyProfit = dailyProfit;
        }

        public string BusinessType { get; }

        public string Layout { get; }

        public decimal DailyProfit { get; }
    }

    public sealed class GarageSlot
    {
        public GarageSlot(string warehouse, int index, bool filled, string driver = "")
        {
            Warehouse = warehouse ?? "";
            Index = index;
            Filled = filled;
            Driver = driver ?? "";
        }

        public string Warehouse { get; }

        public int Index { get; }

        public bool Filled { get; }

        public string Driver { get; }
    }

    public sealed class DeliveryStop
    {
        public DeliveryStop(string warehouse, string destination, string item, int? day, string truck)
        {
            Warehouse = warehouse ?? "";
            Destination = destination ?? "";
            Item = item ?? "";
            Day = day;
            Truck = truck ?? "";
        }

        public string Warehouse { get; }

        public string Destination { get; }

        public string Item { get; }

        public int? Day { get; }

        public string Truck { get; }
    }

    public sealed class StatementRow
    {
        public StatementRow(
            string street,
            int number,
            float sales,
            float goods,
            float wages,
            float rent,
            float marketing,
            float theft,
            float profit)
        {
            Street = street ?? "";
            Number = number;
            Sales = sales;
            Goods = goods;
            Wages = wages;
            Rent = rent;
            Marketing = marketing;
            Theft = theft;
            Profit = profit;
        }

        public string Street { get; }

        public int Number { get; }

        public float Sales { get; }

        public float Goods { get; }

        public float Wages { get; }

        public float Rent { get; }

        public float Marketing { get; }

        public float Theft { get; }

        public float Profit { get; }
    }

    public sealed class FinancialDay
    {
        public FinancialDay(int day, IReadOnlyList<StatementRow> rows)
        {
            Day = day;
            Rows = rows ?? System.Array.Empty<StatementRow>();
        }

        public int Day { get; }

        public IReadOnlyList<StatementRow> Rows { get; }
    }
}
