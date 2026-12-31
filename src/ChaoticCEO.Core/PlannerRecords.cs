using System.Collections.Generic;

namespace ChaoticCEO
{
    public enum LogisticsStep
    {
        None = 0,
        Order = 1,
        Hire = 2,
        Bind = 3,
    }

    public sealed class LogisticsPerson
    {
        public LogisticsPerson(string id, float skill, bool candidate, bool seated)
        {
            Id = id ?? "";
            Skill = skill;
            Candidate = candidate;
            Seated = seated;
        }

        public string Id { get; }

        public float Skill { get; }

        public bool Candidate { get; }

        public bool Seated { get; }
    }

    public sealed class LogisticsWarehouse
    {
        public LogisticsWarehouse(string street, int number, bool factory)
        {
            Street = street ?? "";
            Number = number;
            Factory = factory;
        }

        public string Street { get; }

        public int Number { get; }

        public bool Factory { get; }
    }

    public sealed class LogisticsBind
    {
        public LogisticsBind(string street, int number, string employeeId)
        {
            Street = street ?? "";
            Number = number;
            EmployeeId = employeeId ?? "";
        }

        public string Street { get; }

        public int Number { get; }

        public string EmployeeId { get; }
    }

    public sealed class LogisticsPick
    {
        public LogisticsPick(
            LogisticsStep step,
            string employeeId,
            string warehouseStreet,
            int warehouseNumber,
            string hiredLine,
            string boundLine,
            bool writesDestinations)
        {
            Step = step;
            EmployeeId = employeeId ?? "";
            WarehouseStreet = warehouseStreet ?? "";
            WarehouseNumber = warehouseNumber;
            HiredLine = hiredLine ?? "";
            BoundLine = boundLine ?? "";
            WritesDestinations = writesDestinations;
        }

        public LogisticsStep Step { get; }

        public string EmployeeId { get; }

        public string WarehouseStreet { get; }

        public int WarehouseNumber { get; }

        public string HiredLine { get; }

        public string BoundLine { get; }

        public bool WritesDestinations { get; }

        public static LogisticsPick None()
        {
            return new LogisticsPick(LogisticsStep.None, "", "", 0, "", "", false);
        }
    }

    public sealed class StoreLink
    {
        public StoreLink(string store, string warehouse, string item, string add, string drop, int target = 0)
        {
            Store = store ?? "";
            Warehouse = warehouse ?? "";
            Item = item ?? "";
            Add = add ?? "";
            Drop = drop ?? "";
            Target = target;
        }

        public string Store { get; }

        public string Warehouse { get; }

        public string Item { get; }

        public string Add { get; }

        public string Drop { get; }

        public int Target { get; }
    }

    public sealed class GoodsNeed
    {
        public GoodsNeed(string store, string item)
        {
            Store = store ?? "";
            Item = item ?? "";
        }

        public string Store { get; }

        public string Item { get; }
    }

    public sealed class DemandEstimate
    {
        public DemandEstimate(
            int rawBurn,
            int uncensoredBurn,
            int projectedBurn,
            decimal capacityFactor,
            decimal marketingLift,
            string scaleReason)
        {
            RawBurn = rawBurn;
            UncensoredBurn = uncensoredBurn;
            ProjectedBurn = projectedBurn;
            CapacityFactor = capacityFactor;
            MarketingLift = marketingLift;
            ScaleReason = scaleReason ?? "";
        }

        public int RawBurn { get; }

        public int UncensoredBurn { get; }

        public int ProjectedBurn { get; }

        public decimal CapacityFactor { get; }

        public decimal MarketingLift { get; }

        public string ScaleReason { get; }
    }

    public sealed class DailyUnits
    {
        public DailyUnits(string store, string item, int day, int units, bool open = true, DemandEstimate? estimate = null)
        {
            Estimate = estimate;
            Store = store ?? "";
            Item = item ?? "";
            Day = day;
            Units = units;
            Open = open;
        }

        public string Store { get; }

        public string Item { get; }

        public int Day { get; }

        public int Units { get; }

        public bool Open { get; }

        public DemandEstimate? Estimate { get; }
    }

    public sealed class WarehouseHold
    {
        public WarehouseHold(string warehouse, string street, int number, string item, int amount)
        {
            Warehouse = warehouse ?? "";
            Street = street ?? "";
            Number = number;
            Item = item ?? "";
            Amount = amount;
        }

        public string Warehouse { get; }

        public string Street { get; }

        public int Number { get; }

        public string Item { get; }

        public int Amount { get; }
    }

    public sealed class ApiNote
    {
        public ApiNote(
            string build,
            string close,
            string buy,
            string price,
            string delivery,
            string clone = "",
            Dictionary<string, string>? recorded = null)
        {
            Build = build ?? "";
            Close = close ?? "";
            Buy = buy ?? "";
            Price = price ?? "";
            Delivery = delivery ?? "";
            Clone = clone ?? "";
            this.recorded = recorded;
        }

        public string Build { get; }

        public string Close { get; }

        public string Buy { get; }

        public string Price { get; }

        public string Delivery { get; }

        public string Clone { get; }

        public string Call(string action)
        {
            if (action == null || recorded == null || !recorded.TryGetValue(action, out var call) || call == null)
            {
                return "";
            }

            if (!IsRecordedCall(call))
            {
                return "";
            }

            return call;
        }

        private static bool IsRecordedCall(string call)
        {
            return System.Text.RegularExpressions.Regex.IsMatch(
                call,
                "^(?:[A-Za-z_][A-Za-z0-9_]*(?:\\.[A-Za-z_][A-Za-z0-9_]*)+)(?:\\+(?:[A-Za-z_][A-Za-z0-9_]*(?:\\.[A-Za-z_][A-Za-z0-9_]*)+))*$");
        }

        private readonly Dictionary<string, string>? recorded;
    }

    public sealed class RetailLot
    {
        public RetailLot(
            string street,
            int number,
            string neighborhood,
            string size,
            int capacity,
            decimal traffic,
            decimal dailyRent,
            decimal cost,
            int tradingInDistrict)
        {
            Street = street ?? "";
            Number = number;
            Neighborhood = neighborhood ?? "";
            Size = size ?? "";
            Capacity = capacity > 0 ? capacity : 0;
            Traffic = traffic;
            DailyRent = dailyRent;
            Cost = cost;
            TradingInDistrict = tradingInDistrict > 0 ? tradingInDistrict : 0;
        }

        public string Street { get; }

        public int Number { get; }

        public string Neighborhood { get; }

        public string Size { get; }

        public int Capacity { get; }

        public decimal Traffic { get; }

        public decimal DailyRent { get; }

        public decimal Cost { get; }

        public int TradingInDistrict { get; }
    }

    public sealed class RetailPick
    {
        public RetailPick(
            string street,
            int number,
            string size,
            string neighborhood,
            bool chosen,
            string reason = "")
        {
            Street = street ?? "";
            Number = number;
            Size = size ?? "";
            Neighborhood = neighborhood ?? "";
            Chosen = chosen;
            Reason = reason ?? "";
        }

        public string Street { get; }

        public int Number { get; }

        public string Size { get; }

        public string Neighborhood { get; }

        public bool Chosen { get; }

        public string Reason { get; }

        public static RetailPick None(string reason = "")
        {
            return new RetailPick("", 0, "", "", false, reason);
        }
    }

    public sealed class OwnedLot
    {
        public OwnedLot(
            string street,
            int number,
            string neighborhood,
            string businessType,
            bool trading,
            int capacity = 0)
        {
            Street = street ?? "";
            Number = number;
            Neighborhood = neighborhood ?? "";
            BusinessType = businessType ?? "";
            Trading = trading;
            Capacity = capacity > 0 ? capacity : 0;
        }

        public string Street { get; }

        public int Number { get; }

        public string Neighborhood { get; }

        public string BusinessType { get; }

        public bool Trading { get; }

        public int Capacity { get; }
    }
}
