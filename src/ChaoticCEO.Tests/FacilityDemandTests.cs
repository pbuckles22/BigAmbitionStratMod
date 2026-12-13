using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class FacilityDemandTests
{
    [Fact]
    public void FacilityDemand_places_a_water_cooler_and_does_not_pay_a_bonus()
    {
        var api = GameApi.Live();
        var bonus = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: FacilityDemand.WaterDemand,
            employeeId: "trainer-1",
            api);
        var placed = FacilityDemand.Decide(
            FacilityDemand.WaterDemand,
            "trainer-1",
            FacilityDemand.ItemFor(FacilityDemand.WaterDemand),
            alreadyPlaced: false,
            cash: 5000m,
            price: 450m,
            street: "ba:street_seventhavenue",
            number: 15,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-facility-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = FacilityDemand.Record(dir.FullName, placed, 3);
            var again = FacilityDemand.Record(dir.FullName, placed, 3);

            Assert.False(bonus.Cleared);
            Assert.Equal("", bonus.Call);
            Assert.True(placed.Place);
            Assert.Equal("place", placed.Reason);
            Assert.Equal(FacilityDemand.WaterDemand, placed.Demand);
            Assert.Equal(FacilityDemand.WaterItem, placed.Item);
            Assert.Equal("trainer-1", placed.EmployeeId);
            Assert.Equal("ba:street_seventhavenue", placed.Street);
            Assert.Equal(15, placed.Number);
            Assert.Equal(450, placed.Price);
            Assert.Equal(
                "ItemHelper.InitializeNewInstance+BuildingRegistration.AddItemInstanceToBuilding+GameManager.ChangeMoneySafe",
                placed.Call);
            Assert.Equal(placed.Call, api.Call("facility place"));
            Assert.NotEqual(api.Call("employee demand"), placed.Call);
            Assert.Equal(
                "facility.placed version=" + LoadLog.Version
                    + " day=3 employee=trainer-1 demand=" + FacilityDemand.WaterDemand
                    + " item=" + FacilityDemand.WaterItem
                    + " street=ba:street_seventhavenue number=15 price=450 call=" + placed.Call,
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, File.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("facility.placed ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void FacilityDemand_holds_when_the_cooler_is_already_there_or_the_cash_or_address_is_short()
    {
        var api = GameApi.Live();
        var already = FacilityDemand.Decide(
            FacilityDemand.WaterDemand,
            "trainer-1",
            FacilityDemand.WaterItem,
            alreadyPlaced: true,
            cash: 5000m,
            price: 450m,
            street: "ba:street_seventhavenue",
            number: 15,
            api);
        var broke = FacilityDemand.Decide(
            FacilityDemand.WaterDemand,
            "trainer-1",
            FacilityDemand.WaterItem,
            alreadyPlaced: false,
            cash: 100m,
            price: 450m,
            street: "ba:street_seventhavenue",
            number: 15,
            api);
        var free = FacilityDemand.Decide(
            FacilityDemand.WaterDemand,
            "trainer-1",
            FacilityDemand.WaterItem,
            alreadyPlaced: false,
            cash: 5000m,
            price: 0m,
            street: "ba:street_seventhavenue",
            number: 15,
            api);
        var blankStreet = FacilityDemand.Decide(
            FacilityDemand.WaterDemand,
            "trainer-1",
            FacilityDemand.WaterItem,
            alreadyPlaced: false,
            cash: 5000m,
            price: 450m,
            street: "",
            number: 15,
            api);
        var blankItem = FacilityDemand.Decide(
            "ba:jobdemand_healthinsurance",
            "trainer-1",
            FacilityDemand.ItemFor("ba:jobdemand_healthinsurance"),
            alreadyPlaced: false,
            cash: 5000m,
            price: 450m,
            street: "ba:street_seventhavenue",
            number: 15,
            api);
        var insurance = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: "ba:jobdemand_healthinsurance",
            employeeId: "trainer-1",
            api);

        Assert.False(already.Place);
        Assert.Equal("placed", already.Reason);
        Assert.False(broke.Place);
        Assert.Equal("cash", broke.Reason);
        Assert.False(free.Place);
        Assert.Equal("price", free.Reason);
        Assert.False(blankStreet.Place);
        Assert.Equal("address", blankStreet.Reason);
        Assert.False(blankItem.Place);
        Assert.Equal("blank", blankItem.Reason);
        Assert.True(insurance.Cleared);
        Assert.Equal(api.Call("employee demand"), insurance.Call);
    }

    [Fact]
    public void FacilityDemand_records_a_miss_once_when_the_seat_or_the_cash_blocks_the_place()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-facility-miss-" + Guid.NewGuid().ToString("N")));
        try
        {
            var missed = FacilityDemand.RecordMiss(dir.FullName, 4, "trainer-1", FacilityDemand.WaterDemand, "noseat");
            var again = FacilityDemand.RecordMiss(dir.FullName, 4, "trainer-1", FacilityDemand.WaterDemand, "noseat");
            var blank = FacilityDemand.RecordMiss(dir.FullName, 4, "", FacilityDemand.WaterDemand, "noseat");

            Assert.Equal(
                "facility.missed version=" + LoadLog.Version
                    + " day=4 employee=trainer-1 demand=" + FacilityDemand.WaterDemand
                    + " reason=noseat",
                missed);
            Assert.Equal(missed, again);
            Assert.Equal("", blank);
            Assert.Equal(1, File.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("facility.missed ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void FacilityDemand_seats_the_cooler_inside_the_furniture_and_rejects_the_sidewalk()
    {
        (float X, float Z)[] gym =
        {
            (0f, 0f),
            (4f, 0f),
            (0f, 3f),
            (4f, 3f),
            (2f, 1.5f),
        };
        var outside = FacilityDemand.Within(-1.25f, 0f, gym);
        var seat = FacilityDemand.Inside(gym);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-facility-seat-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = FacilityDemand.RecordReseat(dir.FullName, 8, "ba:street_seventhavenue", 20, -1.25f, 0f, seat.X, seat.Z);
            var again = FacilityDemand.RecordReseat(dir.FullName, 8, "ba:street_seventhavenue", 20, -1.25f, 0f, seat.X, seat.Z);

            Assert.False(outside);
            Assert.True(seat.Found);
            Assert.True(FacilityDemand.Within(seat.X, seat.Z, gym));
            Assert.InRange(seat.X, 0f, 4f);
            Assert.InRange(seat.Z, 0f, 3f);
            Assert.Contains("facility.reseat ", line);
            Assert.Contains("fromX=-1.25", line);
            Assert.Contains("toX=" + seat.X.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), line);
            Assert.Equal(line, again);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void FacilityWatch_runs_once_per_day_and_again_the_next_morning()
    {
        var watch = new FacilityWatch();
        Assert.False(watch.Due(0));
        Assert.True(watch.Due(3));
        watch.Mark(3);
        Assert.False(watch.Due(3));
        Assert.True(watch.Due(4));
    }

    [Fact]
    public void Chain_gym_open_hires_a_trainer_then_places_the_water_cooler_instead_of_a_bonus()
    {
        // Chain: load → rent → gym layout → trainer shift → demand → facility place
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-facility-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            var loaded = LoadLog.StartSession(dir.FullName);
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 5000m,
                anyRented: false,
                api);
            var layout = Starter.Choose(
                Starter.Catalog(),
                alreadyOpen: false,
                api,
                "ba:businesstype_gym");
            var staffed = SchedulePolicy.ForBusiness(layout.BusinessType, 2, gymStaffed: true);
            var seats = GymShifts.Pair(GymShifts.From(staffed.StationShifts));
            var trainers = 0;
            foreach (var seat in seats)
            {
                if (seat.Role == GymShifts.TrainerSkill)
                {
                    trainers++;
                }
            }

            var bonus = StaffDemand.Clear(
                unmetDays: StaffDemand.DemandDays,
                demandName: FacilityDemand.WaterDemand,
                employeeId: "trainer-1",
                api);
            var placed = FacilityDemand.Decide(
                FacilityDemand.WaterDemand,
                "trainer-1",
                FacilityDemand.ItemFor(FacilityDemand.WaterDemand),
                alreadyPlaced: false,
                cash: 5000m,
                price: 450m,
                street: rented.Street,
                number: rented.Number,
                api);
            var line = FacilityDemand.Record(dir.FullName, placed, 3);

            Assert.Contains("mod.loaded ", loaded);
            Assert.True(rented.Rented);
            Assert.Equal("ba:street_seventhavenue", rented.Street);
            Assert.Equal(15, rented.Number);
            Assert.True(layout.Loaded);
            Assert.Equal("GymWholesalers", layout.Layout);
            Assert.True(trainers >= 1);
            Assert.False(bonus.Cleared);
            Assert.True(placed.Place);
            Assert.Equal(rented.Street, placed.Street);
            Assert.Equal(rented.Number, placed.Number);
            Assert.Equal(api.Call("facility place"), placed.Call);
            Assert.NotEqual(api.Call("employee demand"), placed.Call);
            Assert.Contains("facility.placed ", line);
            Assert.Contains("street=" + rented.Street, line);
            Assert.Contains("number=" + rented.Number.ToString(), line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_gym_open_leaves_a_water_cooler_that_is_already_in_the_building()
    {
        // Chain: load → rent → gym layout → trainer shift → facility already placed
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-facility-held-" + Guid.NewGuid().ToString("N")));
        try
        {
            var loaded = LoadLog.StartSession(dir.FullName);
            var api = GameApi.Live();
            var rented = Rent.Choose(
                new[] { new RentLot("ba:street_seventhavenue", 15, 40m) },
                cash: 5000m,
                anyRented: false,
                api);
            var layout = Starter.Choose(
                Starter.Catalog(),
                alreadyOpen: false,
                api,
                "ba:businesstype_gym");
            var staffed = SchedulePolicy.ForBusiness(layout.BusinessType, 2, gymStaffed: true);
            var seats = GymShifts.Pair(GymShifts.From(staffed.StationShifts));
            var held = FacilityDemand.Decide(
                FacilityDemand.WaterDemand,
                "trainer-1",
                FacilityDemand.WaterItem,
                alreadyPlaced: true,
                cash: 5000m,
                price: 450m,
                street: rented.Street,
                number: rented.Number,
                api);
            var line = FacilityDemand.Record(dir.FullName, held, 4);

            Assert.Contains("mod.loaded ", loaded);
            Assert.True(rented.Rented);
            Assert.True(layout.Loaded);
            Assert.True(seats.Count >= 1);
            Assert.False(held.Place);
            Assert.Equal("placed", held.Reason);
            Assert.Equal("", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }
}
