using ChaoticCEO;

namespace ChaoticCEO.Tests;

[Collection(nameof(CeoLedgerState))]
public class OfficeLeapTests
{
    [Fact]
    public void OfficeLeap_after_three_gyms_and_a_fitted_hq_requires_the_office_diploma()
    {
        Assert.Equal("office-businesses", OfficeLeap.DiplomaSlug);
        Assert.Equal("OfficeBusinesses", CourseTake.Diploma(OfficeLeap.DiplomaSlug));
        Assert.Equal("ba:skill_lawyer", OfficeLeap.LawyerSkill);
        Assert.Equal(50, OfficeLeap.CapacityFloor);
        Assert.Equal(0m, OfficeLeap.SeedStock(BusinessTypes.LawFirm));
        Assert.Equal(GymDrinks.CashBuffer, OfficeLeap.SeedStock(BusinessTypes.Gym));

        Assert.True(OfficeLeap.NeedsDiploma(gymCount: 3, hqFitted: true, diplomaDone: false));
        Assert.False(OfficeLeap.NeedsDiploma(gymCount: 2, hqFitted: true, diplomaDone: false));
        Assert.False(OfficeLeap.NeedsDiploma(gymCount: 3, hqFitted: false, diplomaDone: false));
        Assert.False(OfficeLeap.NeedsDiploma(gymCount: 3, hqFitted: true, diplomaDone: true));
    }

    [Fact]
    public void OfficeLeap_opens_a_law_firm_only_after_the_diploma()
    {
        Assert.Equal("", OfficeLeap.NextType(3, hqFitted: true, diplomaDone: false, lawFirmOwned: false));
        Assert.Equal(
            BusinessTypes.LawFirm,
            OfficeLeap.NextType(3, hqFitted: true, diplomaDone: true, lawFirmOwned: false));
        Assert.Equal(
            BusinessTypes.Gym,
            OfficeLeap.NextType(2, hqFitted: true, diplomaDone: true, lawFirmOwned: false));
        Assert.Equal("", OfficeLeap.NextType(3, hqFitted: true, diplomaDone: true, lawFirmOwned: true));

        var blocked = Open.Decide(1, OfficeLeap.Candidates(), 0m);
        Assert.False(blocked.Chosen);

        var pick = Open.Decide(1, OfficeLeap.Candidates(), 0m, officeLeap: true);
        Assert.True(pick.Chosen);
        Assert.Equal(BusinessTypes.LawFirm, pick.Type);
        Assert.Equal("LawFirm", Modes.FitOut(pick.Type));
        Assert.False(Modes.SignsContract(pick.Type));
        Assert.False(FitOut.CashierNeeded(pick.Type));
    }

    [Fact]
    public void OfficeLeap_site_score_prefers_a_fifty_cap_office_and_keeps_the_gym_cap()
    {
        var owned = ThreeGyms();
        var thirty = OfficeLot("ba:street_broadway", 10, "ba:neighborhood_lowermanhattan", 30);
        var fifty = OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50);

        Assert.Equal("gymcap", Where.LaterReject(fifty, owned, BusinessTypes.Gym));
        Assert.Equal("", Where.LaterReject(fifty, owned, BusinessTypes.LawFirm));

        var gymHold = Where.ScoreLaterStore(
            new[] { fifty },
            owned,
            cash: 80_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.Gym);
        Assert.False(gymHold.Chosen);
        Assert.Equal("gymcap", gymHold.Reason);

        var pick = Where.ScoreLaterStore(
            new[] { thirty, fifty },
            owned,
            cash: 80_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.LawFirm);
        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_thirdstreet", pick.Street);
        Assert.Equal(8, pick.Number);
    }

    [Fact]
    public void OfficeLeap_lawyer_hires_from_city_workforce()
    {
        Assert.True(AgencyHire.UsesWorkforce(OfficeLeap.LawyerSkill));
        Assert.False(AgencyHire.UsesWorkforce(GameIds.SkillCleaning));
        Assert.True(AgencyHire.UsesWorkforce("ba:skill_hrmanager"));

        var hours = SchedulePolicy.ForBusiness(BusinessTypes.LawFirm, 1);
        Assert.Equal(ScheduleArchetype.WeekdayOffice, hours.Archetype);
        Assert.Equal(8, hours.OpenHour);
        Assert.Equal(17, hours.CloseHour);
        Assert.Equal(SchedulePolicy.MonToFriMask, hours.OpenDayMask);
    }

    [Fact]
    public void Chain_gym_cap_office_diploma_law_firm_open_profitable()
    {
        // Chain: gym cap → office diploma → law firm open → profitable
        // Winner while the diploma is unfinished: office-businesses. The rent stays unchosen.
        WinRun.ClearPending();
        var gyms = ThreeReadyGyms();
        var owned = ThreeGyms();
        var fifty = OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50);
        var seed = GymCover.Seed(26.16m);
        var roi = new[]
        {
            new UnitRoiStore(gyms[0], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            new UnitRoiStore(gyms[1], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            new UnitRoiStore(gyms[2], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
        };

        var gymHold = Where.ScoreLaterStore(
            new[] { fifty },
            owned,
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            pendingType: BusinessTypes.Gym);
        Assert.Equal("gymcap", gymHold.Reason);

        Assert.True(OfficeLeap.NeedsDiploma(Where.GymCount(owned), hqFitted: true, diplomaDone: false));
        var enrolled = CourseTake.Enroll(OfficeLeap.DiplomaSlug, 16, "ba:street_thirdstreet", 41);
        Assert.True(enrolled.Enroll);
        Assert.Equal("office-businesses", enrolled.Course);
        Assert.Contains("course=office-businesses", enrolled.Line);

        var held = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: "",
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            requiredCourse: "Office Businesses",
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.NotEqual("open", held.Kind);
        Assert.NotEqual("where", held.Kind);

        var open = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: "",
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            requiredCourse: "",
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.Equal("open", open.Kind);
        Assert.Equal(BusinessTypes.LawFirm, open.Detail);

        WinRun.NotePending(BusinessTypes.LawFirm);
        var rent = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: BusinessTypes.LawFirm,
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.Equal("where", rent.Kind);
        Assert.Equal("ba:street_thirdstreet 8", rent.Detail);

        var layout = Starter.Choose(
            Array.Empty<StarterOffer>(),
            alreadyOpen: false,
            GameApi.Live(),
            BusinessTypes.LawFirm);
        Assert.Equal("LawFirm", layout.Layout);

        var fee = Modes.Standard(BusinessTypes.LawFirm);
        Assert.Equal(Modes.HourlyLawyerFee, fee.Item);
        Assert.True(fee.Price > 0m);

        var billed = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_thirdstreet 8",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 12,
                dailyRevenue: 1800m,
                recentOpenDayProfits: new[] { 400m, 420m, 410m },
                businessType: BusinessTypes.LawFirm,
                completeWorkstations: Modes.OfficeDesks));
        Assert.True(billed.Stocked);
        Assert.True(billed.Staffed);
        Assert.True(billed.Selling);
        Assert.True(billed.Profitable);
        WinRun.ClearPending();
    }

    [Fact]
    public void OfficeLeap_does_not_take_the_diploma_before_the_third_gym()
    {
        Assert.False(OfficeLeap.Ready(gymCount: 2, hqFitted: true));
        Assert.True(OfficeLeap.Ready(gymCount: 3, hqFitted: true));
        Assert.False(OfficeLeap.Ready(gymCount: 3, hqFitted: false));
        Assert.Equal(
            BusinessTypes.Gym,
            Open.Decide(1, Open.StageOneCandidates(Starter.Catalog(), null, ""), 0m).Type);
    }

    [Fact]
    public void Chain_unfinished_office_diploma_holds_the_law_firm_rent()
    {
        // Chain: gym cap → office diploma → law firm open → profitable
        // Winner while Office Businesses is unfinished: the course. Open stays unchosen.
        WinRun.ClearPending();
        var gyms = ThreeReadyGyms();
        var owned = ThreeGyms();
        var fifty = OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50);
        var seed = GymCover.Seed(26.16m);

        Assert.Equal(
            OfficeLeap.DiplomaSlug,
            CourseGate.Slug("Office Businesses"));

        var held = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: BusinessTypes.LawFirm,
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            requiredCourse: "Office Businesses",
            roiStores: new[]
            {
                new UnitRoiStore(gyms[0], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
                new UnitRoiStore(gyms[1], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
                new UnitRoiStore(gyms[2], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            },
            ownedLots: owned,
            officeLeap: true);
        Assert.NotEqual("where", held.Kind);
        WinRun.ClearPending();
    }

    [Fact]
    public void OfficeLeap_retries_lawyer_cover_after_the_campaign_is_due()
    {
        Assert.True(StoreOps.RetryStationCover(BusinessTypes.LawFirm));
        Assert.True(StoreOps.RetryStationCover(BusinessTypes.Gym));
        Assert.False(StoreOps.RetryStationCover(BusinessTypes.GiftShop));
        Assert.False(StoreOps.RetryStationCover(""));
    }

    [Fact]
    public void OfficeLeap_law_firm_g3_reads_the_lawyer_shift_not_a_cash_register()
    {
        Assert.False(StoreStaff.ReadsCashRegister(BusinessTypes.LawFirm));
        Assert.False(StoreStaff.ReadsCashRegister(BusinessTypes.Gym));
        Assert.True(StoreStaff.ReadsCashRegister(BusinessTypes.GiftShop));

        var reads = 0;
        var probe = StoreStaff.RegisterOnDuty(
            shiftRegister: false,
            cashierNeeded: FitOut.CashierNeeded(BusinessTypes.LawFirm),
            stationRequired: StoreHealth.StationRequired(BusinessTypes.LawFirm, 8, 17),
            employeeCount: 1,
            liveRead: StoreStaff.ReadsCashRegister(BusinessTypes.LawFirm)
                ? () =>
                {
                    reads++;
                    return true;
                }
                : null);

        Assert.Equal(0, reads);
        Assert.False(probe.ReadLive);
        Assert.False(probe.Staffed);

        var seated = StoreStaff.RegisterOnDuty(
            shiftRegister: true,
            cashierNeeded: false,
            stationRequired: true,
            employeeCount: 2,
            liveRead: null);
        Assert.True(seated.Staffed);
    }

    [Fact]
    public void Chain_law_firm_open_then_lawyer_cover_then_profitable()
    {
        // Chain: gym cap → office diploma → law firm open → lawyer cover → profitable
        // Winner after the Workforce campaign is due: claim the lawyer and seat the computer.
        WinRun.ClearPending();
        var gyms = ThreeReadyGyms();
        var owned = ThreeGyms();
        var fifty = OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50);
        var seed = GymCover.Seed(26.16m);
        var roi = new[]
        {
            new UnitRoiStore(gyms[0], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            new UnitRoiStore(gyms[1], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            new UnitRoiStore(gyms[2], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
        };

        Assert.Equal("gymcap", Where.LaterReject(fifty, owned, BusinessTypes.Gym));
        Assert.True(OfficeLeap.NeedsDiploma(Where.GymCount(owned), hqFitted: true, diplomaDone: false));

        var open = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: "",
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            requiredCourse: "",
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.Equal("open", open.Kind);
        Assert.Equal(BusinessTypes.LawFirm, open.Detail);

        WinRun.NotePending(BusinessTypes.LawFirm);
        var rent = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: BusinessTypes.LawFirm,
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.Equal("where", rent.Kind);
        Assert.Equal("ba:street_thirdstreet 8", rent.Detail);

        Assert.True(AgencyHire.UsesWorkforce(OfficeLeap.LawyerSkill));
        Assert.True(StoreOps.RetryStationCover(open.Detail));
        Assert.False(StoreStaff.ReadsCashRegister(open.Detail));

        var waiting = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_thirdstreet 8",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: false,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 0,
                dailyRevenue: 0m,
                recentOpenDayProfits: new[] { -677m },
                businessType: BusinessTypes.LawFirm,
                completeWorkstations: Modes.OfficeDesks));
        Assert.True(waiting.Stocked);
        Assert.False(waiting.Staffed);

        var billed = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_thirdstreet 8",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 12,
                dailyRevenue: 1800m,
                recentOpenDayProfits: new[] { 400m, 420m, 410m },
                businessType: BusinessTypes.LawFirm,
                completeWorkstations: Modes.OfficeDesks));
        Assert.True(billed.Staffed);
        Assert.True(billed.Selling);
        Assert.True(billed.Profitable);
        WinRun.ClearPending();
    }

    [Fact]
    public void OfficeLeap_claims_one_agency_hire_per_business_pulse()
    {
        AgencyHire.ResetSearch();
        Assert.Equal(1, AgencyHire.MaxClaimsPerPulse);
        Assert.True(AgencyHire.ClaimDue());
        AgencyHire.NotePulseClaim();
        Assert.False(AgencyHire.ClaimDue());
        AgencyHire.ResetSearch();
        Assert.True(AgencyHire.ClaimDue());
    }

    [Fact]
    public void Chain_law_firm_claim_budget_then_lawyer_on_the_next_pulse()
    {
        // Chain: gym cap → office diploma → law firm open → lawyer cover → profitable
        // Winner on the claim pulse: one HireCandidate. The lawyer stays due for the next pulse.
        Assert.True(StoreOps.RetryStationCover(BusinessTypes.LawFirm));
        AgencyHire.ResetSearch();
        Assert.True(AgencyHire.ClaimDue());
        AgencyHire.NotePulseClaim();
        Assert.False(AgencyHire.ClaimDue());
        AgencyHire.ResetSearch();
        Assert.True(AgencyHire.ClaimDue());
        Assert.True(AgencyHire.UsesWorkforce(OfficeLeap.LawyerSkill));
    }

    [Fact]
    public void OfficeLeap_harvest_live_1_25_2_lawyer_ordered_never_claimed()
    {
        // Live 1.25.2: 8th Street 4 ordered ba:skill_lawyer day 16 due 17.
        // Day 17 claimed the cleaner and the headhunter. CoverLawyer never ran again.
        // Winner: law firm station cover retries until the lawyer is seated.
        Assert.True(AgencyHire.UsesWorkforce("ba:skill_lawyer"));
        Assert.True(StoreOps.RetryStationCover(BusinessTypes.LawFirm));
        Assert.False(StoreStaff.ReadsCashRegister(BusinessTypes.LawFirm));

        var stuck = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_eighthstreet 4",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: false,
                cleanerStaffed: true,
                staffSatisfaction: 0f,
                scheduledOpen: true,
                dailyCustomers: 0,
                dailyRevenue: 0m,
                recentOpenDayProfits: new[] { -677m, -729.7843m, -745.7914m },
                businessType: BusinessTypes.LawFirm,
                completeWorkstations: Modes.OfficeDesks));
        Assert.True(stuck.Open);
        Assert.True(stuck.Stocked);
        Assert.False(stuck.Staffed);
        Assert.False(stuck.Selling);
        Assert.False(stuck.Profitable);
    }

    [Fact]
    public void OfficeLeap_harvest_live_1_25_2_one_lawyer_loses_against_1040_rent()
    {
        // Live 1.25.2: 2nd Avenue 10 hired one lawyer, billed 9 × 137 = 1233,
        // and posted weekday profit -226.3982 against rent 1040. g5 stayed false.
        Assert.Equal(4, OfficeLeap.LawyerSeats(Modes.OfficeDesks));
        Assert.Equal(4, Modes.OfficeDesks);
        Assert.Equal(
            "desk-b",
            OfficeLeap.NextLawyerSeat(
                new[] { "desk-a", "desk-b", "desk-c", "desk-d" },
                new[] { "desk-a" }));

        var oneLawyer = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_secondavenue 10",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 9,
                dailyRevenue: 1233m,
                recentOpenDayProfits: new[] { -226.3982m, -231.3123m, -1040m },
                businessType: BusinessTypes.LawFirm,
                completeWorkstations: Modes.OfficeDesks));
        Assert.True(oneLawyer.Staffed);
        Assert.True(oneLawyer.Selling);
        Assert.False(oneLawyer.Profitable);
    }

    [Fact]
    public void OfficeLeap_g5_reads_weekday_open_days_not_weekend_rent()
    {
        // TimeHelper.GetDayOfWeek(day): (day - 1) % 7, Monday = 0.
        // Live 1.25.2 days 18–21: Thu/Fri sales, then Sat/Sun rent -1040.
        Assert.Equal(3, StoreHealth.GameWeekdayZeroMon(18));
        Assert.Equal(4, StoreHealth.GameWeekdayZeroMon(19));
        Assert.Equal(5, StoreHealth.GameWeekdayZeroMon(20));
        Assert.Equal(6, StoreHealth.GameWeekdayZeroMon(21));

        var open = StoreHealth.OpenScheduleProfits(
            new[] { 18, 19, 20, 21 },
            new[] { 400m, 420m, -1040m, -1040m },
            SchedulePolicy.MonToFriMask);
        Assert.Equal(new[] { 400m, 420m }, open);

        var billed = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_secondavenue 10",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: false,
                dailyCustomers: 0,
                dailyRevenue: 0m,
                recentOpenDayProfits: open,
                businessType: BusinessTypes.LawFirm,
                completeWorkstations: Modes.OfficeDesks));
        Assert.True(billed.Profitable);
    }

    [Fact]
    public void Chain_law_firm_desks_then_weekday_profit_then_g5()
    {
        // Chain: gym cap → office diploma → law firm open → lawyer cover → profitable
        // Winner after one lawyer is seated: the next empty computer. Weekend rent
        // days stay out of g5.
        WinRun.ClearPending();
        var gyms = ThreeReadyGyms();
        var owned = ThreeGyms();
        var fifty = OfficeLot("ba:street_secondavenue", 10, "ba:neighborhood_hellskitchen", 50);
        var seed = GymCover.Seed(26.16m);
        var roi = new[]
        {
            new UnitRoiStore(gyms[0], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            new UnitRoiStore(gyms[1], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
            new UnitRoiStore(gyms[2], SchedulePolicy.FtHireMax, seed.Price, 26.16m),
        };

        Assert.Equal("gymcap", Where.LaterReject(fifty, owned, BusinessTypes.Gym));
        Assert.True(OfficeLeap.NeedsDiploma(Where.GymCount(owned), hqFitted: true, diplomaDone: false));

        var open = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: "",
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            requiredCourse: "",
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.Equal("open", open.Kind);
        Assert.Equal(BusinessTypes.LawFirm, open.Detail);

        WinRun.NotePending(BusinessTypes.LawFirm);
        var rent = WinRun.Next(
            stage: 1,
            opens: OfficeLeap.Candidates(),
            pendingOpen: BusinessTypes.LawFirm,
            sites: new[] { fifty },
            cash: 80_000m,
            reserve: Money.Reserve(500m),
            money: MoneyPick.None(),
            run: RunPick.None(),
            ownedHealth: gyms,
            roiStores: roi,
            ownedLots: owned,
            officeLeap: true);
        Assert.Equal("where", rent.Kind);
        Assert.Equal("ba:street_secondavenue 10", rent.Detail);

        Assert.Equal(4, OfficeLeap.LawyerSeats(Modes.OfficeDesks));
        Assert.Equal(
            "desk-b",
            OfficeLeap.NextLawyerSeat(
                new[] { "desk-a", "desk-b", "desk-c", "desk-d" },
                new[] { "desk-a" }));
        Assert.True(StoreOps.RetryStationCover(open.Detail));

        var weekendTail = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_secondavenue 10",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: false,
                dailyCustomers: 0,
                dailyRevenue: 0m,
                recentOpenDayProfits: new[] { -231.3123m, -1040m, -1040m },
                businessType: BusinessTypes.LawFirm,
                completeWorkstations: Modes.OfficeDesks));
        Assert.False(weekendTail.Profitable);

        var openDays = StoreHealth.OpenScheduleProfits(
            new[] { 19, 20, 21, 22, 23 },
            new[] { 410m, -1040m, -1040m, 400m, 420m },
            SchedulePolicy.MonToFriMask);
        Assert.Equal(new[] { 410m, 400m, 420m }, openDays);

        var billed = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_secondavenue 10",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 36,
                dailyRevenue: 4932m,
                recentOpenDayProfits: openDays,
                businessType: BusinessTypes.LawFirm,
                completeWorkstations: Modes.OfficeDesks));
        Assert.True(billed.Staffed);
        Assert.True(billed.Selling);
        Assert.True(billed.Profitable);
        WinRun.ClearPending();
    }

    [Fact]
    public void OfficeLeap_next_lawyer_seat_is_empty_when_every_computer_is_covered()
    {
        Assert.Equal(
            "",
            OfficeLeap.NextLawyerSeat(
                new[] { "desk-a", "desk-b" },
                new[] { "desk-a", "desk-b" }));
        Assert.Equal(0, OfficeLeap.LawyerSeats(0));
        Assert.Equal(
            new[] { 120m, 80m },
            StoreHealth.OpenScheduleProfits(
                new[] { 18, 19 },
                new[] { 120m, 80m },
                SchedulePolicy.AllDaysMask));
    }

    [Fact]
    public void OfficeLeap_harvest_live_1_25_2_1_weekend_hire_does_not_stall_g3_on_tuesday()
    {
        // Live 1.25.3: Broadway Street 21 rented Saturday day 20.
        // Agency closed days 20–21. Lawyer ordered day 22 due 23.
        // Tuesday morning g3=false is the campaign landing, not a stall.
        Assert.Equal(5, StoreHealth.GameWeekdayZeroMon(20));
        Assert.Equal(6, StoreHealth.GameWeekdayZeroMon(21));
        Assert.Equal(0, StoreHealth.GameWeekdayZeroMon(22));
        Assert.Equal(1, StoreHealth.GameWeekdayZeroMon(23));
        Assert.False(AgencyHire.Open(20, 8));
        Assert.False(AgencyHire.Open(21, 8));
        Assert.True(AgencyHire.Open(22, 8));

        var health = new StoreHealth(
            open: true,
            stocked: true,
            staffed: false,
            selling: false,
            profitable: false,
            place: "ba:street_broadwaystreet 21");
        Assert.Equal("g3", Stall.FailedGate(health));

        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-office-g3-" + Guid.NewGuid().ToString("N")));
        try
        {
            Stall.Clear();
            foreach (var day in new[] { 21, 22, 23 })
            {
                var tracked = Stall.Track(dir.FullName, health, day);
                Assert.False(tracked.Chosen);
                Assert.False(tracked.Pause);
            }

            var path = LoadLog.CeoLogPath(dir.FullName);
            var text = File.Exists(path) ? LoadLog.ReadAllText(path) : "";
            Assert.DoesNotContain("gate=g3", text);
            Assert.DoesNotContain("action=restaff", text);
        }
        finally
        {
            Stall.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void OfficeLeap_weekday_g3_still_stalls_after_three_open_agency_days()
    {
        var health = new StoreHealth(
            open: true,
            stocked: true,
            staffed: false,
            selling: false,
            profitable: false,
            place: "ba:street_broadwaystreet 21");

        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-office-g3-weekday-" + Guid.NewGuid().ToString("N")));
        try
        {
            Stall.Clear();
            Assert.False(Stall.Track(dir.FullName, health, 22).Chosen);
            Assert.False(Stall.Track(dir.FullName, health, 23).Chosen);
            var tracked = Stall.Track(dir.FullName, health, 24);
            Assert.True(tracked.Chosen);
            Assert.Equal("g3", tracked.Gate);
            Assert.Equal("restaff", tracked.Action);

            var path = LoadLog.CeoLogPath(dir.FullName);
            var text = LoadLog.ReadAllText(path);
            Assert.Contains("stall.remedy", text);
            Assert.Contains("gate=g3", text);
            Assert.Contains("day=24", text);
        }
        finally
        {
            Stall.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_saturday_law_firm_rent_sunday_closed_monday_order_tuesday_no_g3_stall()
    {
        // Chain: gym cap → office diploma → law firm open → lawyer cover → profitable
        // Winner on Tuesday morning: campaign due, not stall.remedy gate=g3.
        Assert.True(OfficeLeap.NeedsDiploma(gymCount: 3, hqFitted: true, diplomaDone: false));
        Assert.Equal(
            BusinessTypes.LawFirm,
            OfficeLeap.NextType(3, hqFitted: true, diplomaDone: true, lawFirmOwned: false));
        Assert.False(AgencyHire.Open(21, 10));
        Assert.True(AgencyHire.Open(22, 8));

        var health = new StoreHealth(
            open: true,
            stocked: true,
            staffed: false,
            selling: false,
            profitable: false,
            place: "ba:street_broadwaystreet 21");
        var dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "ceo-office-g3-chain-" + Guid.NewGuid().ToString("N")));
        try
        {
            Stall.Clear();
            Stall.Track(dir.FullName, health, 21);
            Stall.Track(dir.FullName, health, 22);
            var tuesday = Stall.Track(dir.FullName, health, 23);
            Assert.False(tuesday.Chosen);
            Assert.NotEqual("restaff", tuesday.Action);

            var path = LoadLog.CeoLogPath(dir.FullName);
            var text = File.Exists(path) ? LoadLog.ReadAllText(path) : "";
            Assert.DoesNotContain("stall.remedy", text);
        }
        finally
        {
            Stall.Clear();
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_statement_days_drop_weekend_rent_before_law_firm_g5()
    {
        // Chain: gym cap → office diploma → law firm open → lawyer cover → profitable
        // Winner on Sunday: weekday profits. Saturday and Sunday rent stay out of g5.
        StoreHealth.Reset();
        var days = new[]
        {
            new FinancialDay(
                19,
                new[]
                {
                    new StatementRow("ba:street_secondavenue", 10, 1233f, 0f, 419f, 1040f, 0f, 0f, 410f),
                }),
            new FinancialDay(
                20,
                new[]
                {
                    new StatementRow("ba:street_secondavenue", 10, 0f, 0f, 0f, 1040f, 0f, 0f, -1040f),
                }),
            new FinancialDay(
                21,
                new[]
                {
                    new StatementRow("ba:street_secondavenue", 10, 0f, 0f, 0f, 1040f, 0f, 0f, -1040f),
                }),
            new FinancialDay(
                22,
                new[]
                {
                    new StatementRow("ba:street_secondavenue", 10, 4932f, 0f, 1600f, 1040f, 0f, 0f, 400f),
                }),
            new FinancialDay(
                23,
                new[]
                {
                    new StatementRow("ba:street_secondavenue", 10, 4932f, 0f, 1600f, 1040f, 0f, 0f, 420f),
                }),
        };
        var index = StoreHealth.IndexForDay(days, 23);
        var profits = StoreHealth.LookupProfits(index, "ba:street_secondavenue", 10);
        var statementDays = StoreHealth.LookupDays(index, "ba:street_secondavenue", 10);
        Assert.Equal(new[] { 410m, -1040m, -1040m, 400m, 420m }, profits);

        var openDays = StoreHealth.OpenScheduleProfits(
            statementDays,
            profits,
            SchedulePolicy.MonToFriMask);
        var billed = StoreHealth.Assess(
            new StoreFacts(
                place: "ba:street_secondavenue 10",
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 36,
                dailyRevenue: 4932m,
                recentOpenDayProfits: openDays,
                businessType: BusinessTypes.LawFirm,
                completeWorkstations: Modes.OfficeDesks));
        Assert.True(billed.Profitable);
        Assert.Equal(new[] { 410m, 400m, 420m }, openDays);
    }

    [Fact]
    public void OfficeLeap_fifty_cap_still_wins_when_rent_is_1040()
    {
        var owned = ThreeGyms();
        var thirty = new SiteCandidate(
            "ba:street_broadway",
            10,
            familyOnStreet: 0,
            traffic: 50m,
            dailyRent: 40m,
            cost: 8_000m,
            neighborhood: "ba:neighborhood_lowermanhattan",
            businessesInNeighborhood: 0,
            capacity: 30,
            fullCapexNeed: 8_000m);
        var fifty = new SiteCandidate(
            "ba:street_secondavenue",
            10,
            familyOnStreet: 0,
            traffic: 50m,
            dailyRent: 1040m,
            cost: 63_120m,
            neighborhood: "ba:neighborhood_hellskitchen",
            businessesInNeighborhood: 0,
            capacity: 50,
            fullCapexNeed: 63_120m);

        var pick = Where.ScoreLaterStore(
            new[] { thirty, fifty },
            owned,
            cash: 80_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.LawFirm);
        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_secondavenue", pick.Street);
        Assert.Equal(10, pick.Number);
        Assert.Equal(4, OfficeLeap.LawyerSeats(Modes.OfficeDesks));
    }

    [Fact]
    public void OfficeLeap_peace_cap_still_rejects_a_third_contested_office()
    {
        var owned = ThreeGyms();
        var third = OfficeLot(
            "ba:street_seventhavenue",
            18,
            "ba:neighborhood_garmentdistrict",
            50,
            businessesInNeighborhood: Where.ContestedPeaceCap);
        var safe = OfficeLot("ba:street_thirdstreet", 8, "ba:neighborhood_lowermanhattan", 50);

        Assert.Equal("peace", Where.LaterReject(third, owned, BusinessTypes.LawFirm));

        var pick = Where.ScoreLaterStore(
            new[] { third, safe },
            owned,
            cash: 80_000m,
            reserve: 3_500m,
            pendingType: BusinessTypes.LawFirm);
        Assert.True(pick.Chosen);
        Assert.Equal("ba:street_thirdstreet", pick.Street);
        Assert.Equal("peace", pick.Rejected);
    }

    private static OwnedLot[] ThreeGyms()
    {
        return new[]
        {
            new OwnedLot("ba:street_thirdstreet", 54, "ba:neighborhood_garmentdistrict", BusinessTypes.Gym, true, 15),
            new OwnedLot("ba:street_broadway", 22, "ba:neighborhood_lowermanhattan", BusinessTypes.Gym, true, 30),
            new OwnedLot("ba:street_fifthavenue", 8, "ba:neighborhood_hellskitchen", BusinessTypes.Gym, true, 30),
        };
    }

    private static StoreHealth[] ThreeReadyGyms()
    {
        return new[]
        {
            ReadyGym("ba:street_thirdstreet 54"),
            ReadyGym("ba:street_broadway 22"),
            ReadyGym("ba:street_fifthavenue 8"),
        };
    }

    private static StoreHealth ReadyGym(string place)
    {
        return StoreHealth.Assess(
            new StoreFacts(
                place: place,
                temporarilyClosed: false,
                neededItems: Array.Empty<string>(),
                cargoOnHand: new Dictionary<string, int>(),
                registerStaffed: true,
                cleanerStaffed: true,
                staffSatisfaction: 90f,
                scheduledOpen: true,
                dailyCustomers: 30,
                dailyRevenue: 1600m,
                recentOpenDayProfits: new[] { 120m, 80m },
                businessType: BusinessTypes.Gym,
                completeWorkstations: Modes.GymDesks));
    }

    private static SiteCandidate OfficeLot(
        string street,
        int number,
        string neighborhood,
        int capacity,
        int businessesInNeighborhood = 0)
    {
        return new SiteCandidate(
            street,
            number,
            familyOnStreet: 0,
            traffic: 50m,
            dailyRent: 40m,
            cost: 8_000m,
            neighborhood: neighborhood,
            businessesInNeighborhood: businessesInNeighborhood,
            capacity: capacity,
            fullCapexNeed: 8_000m);
    }
}
