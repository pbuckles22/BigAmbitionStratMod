using System.Collections.Generic;
using System.IO;
using ChaoticCEO;
using Xunit;

namespace ChaoticCEO.Tests;

public class DeskDemandTests
{
    [Fact]
    public void DeskDemand_buys_the_monitor_and_does_not_pay_a_bonus()
    {
        var api = GameApi.Live();
        var bonus = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: DeskDemand.MonitorDemand,
            employeeId: "hr-1",
            api);
        var buy = DeskDemand.Decide(
            DeskDemand.MonitorDemand,
            "hr-1",
            "desk-1",
            onDesk: System.Array.Empty<string>(),
            cash: 5000m,
            price: 180m,
            street: "ba:street_thirdavenue",
            number: 12,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-desk-" + Guid.NewGuid().ToString("N")));
        try
        {
            var written = DeskDemand.Record(dir.FullName, buy, 18);
            var again = DeskDemand.Record(dir.FullName, buy, 18);
            var met = DeskDemand.Met(DeskDemand.MonitorDemand, new[] { DeskDemand.MonitorItem });

            Assert.False(bonus.Cleared);
            Assert.Equal("", bonus.Call);
            Assert.True(buy.Place);
            Assert.Equal("place", buy.Reason);
            Assert.Equal(DeskDemand.MonitorDemand, buy.Demand);
            Assert.Equal(DeskDemand.MonitorItem, buy.Item);
            Assert.Equal("hr-1", buy.EmployeeId);
            Assert.Equal("desk-1", buy.DeskId);
            Assert.Equal("ba:street_thirdavenue", buy.Street);
            Assert.Equal(12, buy.Number);
            Assert.Equal(180, buy.Price);
            Assert.Equal(DeskDemand.PlaceCall, buy.Call);
            Assert.Equal(buy.Call, api.Call("desk place"));
            Assert.NotEqual(api.Call("employee demand"), buy.Call);
            Assert.NotEqual(api.Call("facility place"), buy.Call);
            Assert.True(met);
            Assert.False(DeskDemand.Met(DeskDemand.MonitorDemand, System.Array.Empty<string>()));
            Assert.Equal(
                "desk.placed version=" + LoadLog.Version
                    + " day=18 employee=hr-1 demand=" + DeskDemand.MonitorDemand
                    + " item=" + DeskDemand.MonitorItem
                    + " desk=desk-1"
                    + " street=ba:street_thirdavenue number=12 price=180 call=" + buy.Call,
                written);
            Assert.Equal(written, again);
            Assert.Equal(1, File.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("desk.placed ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void DeskDemand_maps_mouse_pad_and_the_same_workstation_class()
    {
        Assert.Equal(DeskDemand.MousePadItem, DeskDemand.ItemFor(DeskDemand.MousePadDemand));
        Assert.Equal("ba:itemname_graphictablet", DeskDemand.ItemFor("ba:jobdemand_hasgraphictablet"));
        Assert.Equal("ba:itemname_graphictabletwithscreen", DeskDemand.ItemFor("ba:jobdemand_hasgraphictabletwithscreen"));
        Assert.Equal("ba:itemname_officephone", DeskDemand.ItemFor("ba:jobdemand_hasofficephone"));
        Assert.Equal("desk-1", DeskDemand.WorkDesk("computer-1", "desk-1"));
        Assert.Equal("desk-1", DeskDemand.WorkDesk("computer-2", "desk-1"));
        Assert.Equal("desk-1", DeskDemand.WorkDesk("desk-1", ""));
        Assert.Equal("", DeskDemand.WorkDesk("", "desk-1"));
        Assert.Equal("ba:itemname_classicphone", DeskDemand.ItemFor("ba:jobdemand_hasphone"));
        Assert.Equal("ba:itemname_printer", DeskDemand.ItemFor("ba:jobdemand_hasprinter"));
        Assert.Equal("ba:itemname_calculator", DeskDemand.ItemFor("ba:jobdemand_hascalculator"));
        Assert.Equal("ba:itemname_deskglobe", DeskDemand.ItemFor("ba:jobdemand_hasdeskglobe"));
        Assert.Equal("ba:itemname_deskcalendar", DeskDemand.ItemFor("ba:jobdemand_hasdeskcalendar"));
        Assert.True(DeskDemand.IsDesk(DeskDemand.MonitorDemand));
        Assert.True(DeskDemand.IsDesk(DeskDemand.MousePadDemand));
        Assert.False(DeskDemand.IsDesk(FacilityDemand.WaterDemand));
        Assert.False(DeskDemand.IsDesk("ba:jobdemand_healthinsurance"));
        Assert.False(DeskDemand.IsDesk("ba:jobdemand_seatedatofficedesk1"));
        Assert.Equal("", DeskDemand.ItemFor(FacilityDemand.WaterDemand));
        Assert.Equal("", DeskDemand.ItemFor("ba:jobdemand_healthinsurance"));
    }

    [Fact]
    public void DeskDemand_holds_when_the_item_is_already_on_the_desk_or_the_seat_cash_or_address_is_short()
    {
        var api = GameApi.Live();
        var already = DeskDemand.Decide(
            DeskDemand.MonitorDemand,
            "hr-1",
            "desk-1",
            onDesk: new[] { DeskDemand.MonitorItem },
            cash: 5000m,
            price: 180m,
            street: "ba:street_thirdavenue",
            number: 12,
            api);
        var broke = DeskDemand.Decide(
            DeskDemand.MonitorDemand,
            "hr-1",
            "desk-1",
            onDesk: System.Array.Empty<string>(),
            cash: 50m,
            price: 180m,
            street: "ba:street_thirdavenue",
            number: 12,
            api);
        var free = DeskDemand.Decide(
            DeskDemand.MonitorDemand,
            "hr-1",
            "desk-1",
            onDesk: System.Array.Empty<string>(),
            cash: 5000m,
            price: 0m,
            street: "ba:street_thirdavenue",
            number: 12,
            api);
        var blankStreet = DeskDemand.Decide(
            DeskDemand.MonitorDemand,
            "hr-1",
            "desk-1",
            onDesk: System.Array.Empty<string>(),
            cash: 5000m,
            price: 180m,
            street: "",
            number: 12,
            api);
        var noSeat = DeskDemand.Decide(
            DeskDemand.MonitorDemand,
            "hr-1",
            "",
            onDesk: System.Array.Empty<string>(),
            cash: 5000m,
            price: 180m,
            street: "ba:street_thirdavenue",
            number: 12,
            api);
        var cooler = DeskDemand.Decide(
            FacilityDemand.WaterDemand,
            "hr-1",
            "desk-1",
            onDesk: System.Array.Empty<string>(),
            cash: 5000m,
            price: 450m,
            street: "ba:street_thirdavenue",
            number: 12,
            api);
        var insurance = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: "ba:jobdemand_healthinsurance",
            employeeId: "hr-1",
            api);
        var padBonus = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: DeskDemand.MousePadDemand,
            employeeId: "hr-1",
            api);

        Assert.False(already.Place);
        Assert.Equal("placed", already.Reason);
        Assert.True(DeskDemand.Met(DeskDemand.MonitorDemand, new[] { DeskDemand.MonitorItem }));
        Assert.False(broke.Place);
        Assert.Equal("cash", broke.Reason);
        Assert.False(free.Place);
        Assert.Equal("price", free.Reason);
        Assert.False(blankStreet.Place);
        Assert.Equal("address", blankStreet.Reason);
        Assert.False(noSeat.Place);
        Assert.Equal("noseat", noSeat.Reason);
        Assert.False(cooler.Place);
        Assert.Equal("blank", cooler.Reason);
        Assert.True(insurance.Cleared);
        Assert.Equal(api.Call("employee demand"), insurance.Call);
        Assert.False(padBonus.Cleared);
        Assert.Equal("", padBonus.Call);
    }

    [Fact]
    public void DeskDemand_records_a_miss_once_when_the_seat_or_the_cash_blocks_the_buy()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-desk-miss-" + Guid.NewGuid().ToString("N")));
        try
        {
            var missed = DeskDemand.RecordMiss(dir.FullName, 19, "hr-1", DeskDemand.MonitorDemand, "noseat");
            var again = DeskDemand.RecordMiss(dir.FullName, 19, "hr-1", DeskDemand.MonitorDemand, "noseat");
            var blank = DeskDemand.RecordMiss(dir.FullName, 19, "", DeskDemand.MonitorDemand, "noseat");

            Assert.Equal(
                "desk.missed version=" + LoadLog.Version
                    + " day=19 employee=hr-1 demand=" + DeskDemand.MonitorDemand
                    + " reason=noseat",
                missed);
            Assert.Equal(missed, again);
            Assert.Equal("", blank);
            Assert.Equal(1, File.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("desk.missed ")));
            var demanded = DeskDemand.RecordDemand(dir.FullName, 19, "hr-1", DeskDemand.MonitorDemand, "desk-1");
            var demandedAgain = DeskDemand.RecordDemand(dir.FullName, 19, "hr-1", DeskDemand.MonitorDemand, "desk-1");
            Assert.Equal(
                "desk.demand version=" + LoadLog.Version
                    + " day=19 employee=hr-1 demand=" + DeskDemand.MonitorDemand
                    + " desk=desk-1",
                demanded);
            Assert.Equal(demanded, demandedAgain);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void DeskWatch_runs_once_per_day_and_again_the_next_morning()
    {
        var watch = new DeskWatch();
        Assert.False(watch.Due(0));
        Assert.True(watch.Due(18));
        watch.Mark(18);
        Assert.False(watch.Due(18));
        Assert.True(watch.Due(19));
    }

    [Fact]
    public void DeskDemand_walks_an_office_shift_from_the_computer_to_the_parent_desk()
    {
        var desk = DeskDemand.WorkDesk("00tpn3Jm0Ui3eKRgUFzalQ==", "office-desk-1");
        var onComputer = DeskDemand.Met("ba:jobdemand_hasofficephone", new[] { "ba:itemname_computer" });
        var onDesk = DeskDemand.Met("ba:jobdemand_hasofficephone", new[] { "ba:itemname_officephone" });
        var api = GameApi.Live();
        var buy = DeskDemand.Decide(
            "ba:jobdemand_hasofficephone",
            "K7SYJO4S4EWyfcdOl1vQDQ==",
            desk,
            onDesk: new[] { "ba:itemname_computer" },
            cash: 5000m,
            price: 130m,
            street: "ba:street_secondstreet",
            number: 40,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-desk-met-" + Guid.NewGuid().ToString("N")));
        try
        {
            var placed = DeskDemand.Record(dir.FullName, buy, 16);
            var met = DeskDemand.RecordMet(dir.FullName, buy, 16);
            var again = DeskDemand.RecordMet(dir.FullName, buy, 16);

            Assert.Equal("office-desk-1", desk);
            Assert.False(onComputer);
            Assert.True(onDesk);
            Assert.True(buy.Place);
            Assert.Equal("ba:itemname_officephone", buy.Item);
            Assert.Equal("office-desk-1", buy.DeskId);
            Assert.Contains("desk.placed ", placed);
            Assert.Equal(
                "desk.met version=" + LoadLog.Version
                    + " day=16 employee=K7SYJO4S4EWyfcdOl1vQDQ== demand=ba:jobdemand_hasofficephone"
                    + " item=ba:itemname_officephone desk=office-desk-1",
                met);
            Assert.Equal(met, again);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_hr_seated_then_desk_demand_then_buy_item_then_demand_met()
    {
        // Chain: hr seated → desk demand → buy item → demand met
        var health = new List<StoreHealth>
        {
            new StoreHealth(true, true, true, true, true, "ba:street_third_54", 3),
            new StoreHealth(true, true, true, true, true, "ba:street_seventhavenue 26", 3),
        };
        var stage2 = HqGate.StageTwoReady(health, basicHrDone: true, cash: 30000m, reserve: 5000m);
        var lot = HqGate.PickOfficeLot(
            new List<SiteCandidate>
            {
                new SiteCandidate("ba:street_thirdavenue", 12, 0, 10m, 300m, 3000m, "lowermanhattan", 0),
            },
            cash: 30000m,
            reserve: 5000m);
        var pick = HrStaff.Decide(
            stage2,
            hqFitted: true,
            lot.Street + " " + lot.Number.ToString(),
            managerId: "",
            managerSkill: 0f,
            person: new HrPerson("hr-1", 10f, candidate: true),
            staff: new[]
            {
                new HrWorker("trainer-1", store: true, bound: false),
            },
            day: 18,
            lot.Street,
            lot.Number);
        var seated = HrStaff.Seated(18, lot.Street, lot.Number, pick.ManagerId, pick.MaxEmployees, shift: true, item: "desk-1");
        var employee = Field(seated, "employee");
        var desk = Field(seated, "item");
        var api = GameApi.Live();
        var bonus = StaffDemand.Clear(
            unmetDays: StaffDemand.DemandDays,
            demandName: DeskDemand.MonitorDemand,
            employeeId: employee,
            api);
        var buy = DeskDemand.Decide(
            DeskDemand.MonitorDemand,
            employee,
            desk,
            onDesk: System.Array.Empty<string>(),
            cash: 5000m,
            price: 180m,
            street: lot.Street,
            number: lot.Number,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-desk-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = DeskDemand.Record(dir.FullName, buy, 18);
            var after = new[] { DeskDemand.ItemFor(DeskDemand.MonitorDemand) };
            var met = DeskDemand.Met(DeskDemand.MonitorDemand, after);

            Assert.True(stage2);
            Assert.True(lot.Chosen);
            Assert.Equal(HrStep.Hire, pick.Step);
            Assert.Equal("hr-1", pick.ManagerId);
            Assert.StartsWith("hr.seated ", seated);
            Assert.Contains("shift=1", seated);
            Assert.Equal("hr-1", employee);
            Assert.Equal("desk-1", desk);
            Assert.False(bonus.Cleared);
            Assert.True(buy.Place);
            Assert.Equal(employee, buy.EmployeeId);
            Assert.Equal(desk, buy.DeskId);
            Assert.Equal(DeskDemand.MonitorItem, buy.Item);
            Assert.Equal(lot.Street, buy.Street);
            Assert.Equal(lot.Number, buy.Number);
            Assert.Equal(api.Call("desk place"), buy.Call);
            Assert.NotEqual(api.Call("employee demand"), buy.Call);
            Assert.Contains("desk.placed ", line);
            Assert.Contains("employee=" + employee, line);
            Assert.Contains("desk=" + desk, line);
            Assert.Contains("item=" + DeskDemand.MonitorItem, line);
            Assert.True(met);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_office_shift_on_the_computer_then_phone_on_the_parent_desk_meets_the_demand()
    {
        // Chain: hr seated → desk demand → parent desk → buy office phone → demand met
        var seated = HrStaff.Seated(
            16,
            "ba:street_secondstreet",
            40,
            "K7SYJO4S4EWyfcdOl1vQDQ==",
            20,
            shift: true,
            item: "computer-1");
        var desk = DeskDemand.WorkDesk(Field(seated, "item"), "office-desk-1");
        var api = GameApi.Live();
        var buy = DeskDemand.Decide(
            "ba:jobdemand_hasofficephone",
            Field(seated, "employee"),
            desk,
            onDesk: new[] { "ba:itemname_computer" },
            cash: 5000m,
            price: 130m,
            street: "ba:street_secondstreet",
            number: 40,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-desk-phone-" + Guid.NewGuid().ToString("N")));
        try
        {
            var placed = DeskDemand.Record(dir.FullName, buy, 16);
            var met = DeskDemand.RecordMet(dir.FullName, buy, 16);
            var after = new[] { "ba:itemname_computer", buy.Item };

            Assert.StartsWith("hr.seated ", seated);
            Assert.Equal("computer-1", Field(seated, "item"));
            Assert.Equal("office-desk-1", desk);
            Assert.NotEqual(Field(seated, "item"), desk);
            Assert.True(buy.Place);
            Assert.Equal("office-desk-1", buy.DeskId);
            Assert.Equal("ba:itemname_officephone", buy.Item);
            Assert.Contains("desk=office-desk-1", placed);
            Assert.Contains("desk.met ", met);
            Assert.True(DeskDemand.Met("ba:jobdemand_hasofficephone", after));
            Assert.False(DeskDemand.Met("ba:jobdemand_hasofficephone", new[] { "ba:itemname_computer" }));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_shared_desk_then_one_monitor_covers_both_seated_people()
    {
        // Chain: hr seated → shared desk → desk demand → one buy → demand met for both
        var first = HrStaff.Seated(72, "ba:street_secondstreet", 31, "stephen", 20, shift: true, item: "desk-1");
        var second = HrStaff.Seated(72, "ba:street_secondstreet", 31, "dorothy", 20, shift: true, item: "desk-1");
        var shifts = new[]
        {
            new HrShiftMark(Field(first, "employee"), Field(first, "item")),
            new HrShiftMark(Field(second, "employee"), Field(second, "item")),
        };
        var order = HrStaff.SeatOrder(new[] { "stephen", "dorothy" }, new[] { "stephen", "dorothy" });
        var shared = HrStaff.SharedItem(order, shifts);
        var api = GameApi.Live();
        var buy = DeskDemand.Decide(
            DeskDemand.MonitorDemand,
            Field(first, "employee"),
            shared,
            onDesk: System.Array.Empty<string>(),
            cash: 5000m,
            price: 180m,
            street: "ba:street_secondstreet",
            number: 31,
            api);
        var after = new[] { buy.Item };
        var held = DeskDemand.Decide(
            DeskDemand.MonitorDemand,
            Field(second, "employee"),
            shared,
            onDesk: after,
            cash: 5000m,
            price: 180m,
            street: "ba:street_secondstreet",
            number: 31,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-desk-shared-" + Guid.NewGuid().ToString("N")));
        try
        {
            var placed = DeskDemand.Record(dir.FullName, buy, 72);
            var skipped = DeskDemand.Record(dir.FullName, held, 72);

            Assert.Equal("desk-1", shared);
            Assert.Equal(shared, Field(first, "item"));
            Assert.Equal(shared, Field(second, "item"));
            Assert.True(buy.Place);
            Assert.Equal("stephen", buy.EmployeeId);
            Assert.Equal(DeskDemand.MonitorItem, buy.Item);
            Assert.False(held.Place);
            Assert.Equal("placed", held.Reason);
            Assert.True(DeskDemand.Met(DeskDemand.MonitorDemand, after));
            Assert.Contains("desk.placed ", placed);
            Assert.Contains("employee=stephen", placed);
            Assert.Equal("", skipped);
            Assert.Equal(1, File.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("desk.placed ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_hr_seated_leaves_a_monitor_that_is_already_on_the_desk()
    {
        // Chain: hr seated → desk demand → item already on desk → no second buy
        var seated = HrStaff.Seated(18, "ba:street_thirdavenue", 12, "hr-1", 10, shift: true, item: "desk-1");
        var api = GameApi.Live();
        var held = DeskDemand.Decide(
            DeskDemand.MousePadDemand,
            Field(seated, "employee"),
            Field(seated, "item"),
            onDesk: new[] { DeskDemand.MousePadItem },
            cash: 5000m,
            price: 40m,
            street: "ba:street_thirdavenue",
            number: 12,
            api);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-desk-held-" + Guid.NewGuid().ToString("N")));
        try
        {
            var line = DeskDemand.Record(dir.FullName, held, 18);

            Assert.StartsWith("hr.seated ", seated);
            Assert.Equal("hr-1", Field(seated, "employee"));
            Assert.Equal("desk-1", Field(seated, "item"));
            Assert.False(held.Place);
            Assert.Equal("placed", held.Reason);
            Assert.True(DeskDemand.Met(DeskDemand.MousePadDemand, new[] { DeskDemand.MousePadItem }));
            Assert.Equal("", line);
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    private static string Field(string line, string key)
    {
        var token = key + "=";
        var start = line.IndexOf(token, System.StringComparison.Ordinal);
        if (start < 0)
        {
            return "";
        }

        start += token.Length;
        var end = line.IndexOf(' ', start);
        return end < 0 ? line.Substring(start) : line.Substring(start, end - start);
    }
}
