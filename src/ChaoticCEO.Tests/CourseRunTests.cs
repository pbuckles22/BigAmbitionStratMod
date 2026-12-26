using ChaoticCEO;

namespace ChaoticCEO.Tests;

public class CourseRunTests
{
    [Fact]
    public void CourseRun_pays_basic_hr_inside_school_hours()
    {
        var api = GameApi.Live();
        var paid = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 300m,
            hour: 6,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 2,
            street: "ba:street_fourthavenue",
            number: 7);

        Assert.True(paid.Take);
        Assert.Equal("basic-hr", paid.Course);
        Assert.Equal("", paid.StillRequired);
        Assert.Equal(300, paid.Price);
        Assert.Equal("EducationHelper.Command_CompleteCourse", paid.Call);
        Assert.Equal("GameManager.ChangeMoneySafe", api.Call("course pay"));
        Assert.Equal(
            "course.taken version=" + LoadLog.Version
                + " day=2 course=basic-hr street=ba:street_fourthavenue number=7 price=300 hour=6 call="
                + paid.Call,
            paid.Line);
    }

    [Fact]
    public void CourseRun_holds_when_cash_is_short()
    {
        var held = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 299m,
            hour: 6,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 2,
            street: "ba:street_fourthavenue",
            number: 7);

        Assert.False(held.Take);
        Assert.Equal("cash", held.Reason);
        Assert.Equal("basic-hr", held.StillRequired);
        Assert.Equal(0, held.Price);
        Assert.Equal("", held.Call);
        Assert.Contains("course.missed version=" + LoadLog.Version, held.Line);
        Assert.Contains("reason=cash", held.Line);
        Assert.DoesNotContain("Command_CompleteCourse", held.Line);
    }

    [Fact]
    public void CourseRun_holds_when_the_lesson_runs_past_close()
    {
        var late = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 5000m,
            hour: 11,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 2,
            street: "ba:street_fourthavenue",
            number: 7);
        var closes = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 5000m,
            hour: 20,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 2,
            street: "ba:street_fourthavenue",
            number: 7);
        var finishes = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 5000m,
            hour: 10,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 2,
            street: "ba:street_fourthavenue",
            number: 7);

        Assert.False(late.Take);
        Assert.Equal("studied", late.Reason);
        Assert.Equal(540, late.SessionMinutes);
        Assert.Equal("basic-hr", late.StillRequired);
        Assert.Contains("done=540/600", late.Line);
        Assert.False(closes.Take);
        Assert.Equal("hours", closes.Reason);
        Assert.True(finishes.Take);
        Assert.Equal(300, finishes.Price);
    }

    [Fact]
    public void CourseRun_banks_until_close_and_finishes_the_next_school_day()
    {
        var day1 = CourseRun.Decide(
            autopilot: true,
            course: "market-demands",
            cash: 25_000m,
            hour: 9,
            pricePerHour: 80,
            requiredMinutes: 720,
            day: 3,
            street: "ba:street_twentyfirststreet",
            number: 15);

        Assert.False(day1.Take);
        Assert.Equal("studied", day1.Reason);
        Assert.Equal(660, day1.SessionMinutes);
        Assert.Equal(880, day1.Price);
        Assert.Equal("market-demands", day1.StillRequired);
        Assert.Contains("course.studied", day1.Line);
        Assert.Contains("done=660/720", day1.Line);
        Assert.Contains("hour=9", day1.Line);

        var day2 = CourseRun.Decide(
            autopilot: true,
            course: "market-demands",
            cash: 25_000m,
            hour: 10,
            pricePerHour: 80,
            requiredMinutes: 720,
            day: 4,
            street: "ba:street_twentyfirststreet",
            number: 15,
            studiedMinutes: day1.SessionMinutes);

        Assert.True(day2.Take);
        Assert.Equal("taken", day2.Reason);
        Assert.Equal(60, day2.SessionMinutes);
        Assert.Equal(80, day2.Price);
        Assert.Equal("", day2.StillRequired);
        Assert.Contains("course.taken", day2.Line);
        Assert.Contains("hour=10", day2.Line);
    }

    [Fact]
    public void CourseRun_before_open_banks_nothing_and_waits_for_school()
    {
        var early = CourseRun.Decide(
            autopilot: true,
            course: "market-demands",
            cash: 25_000m,
            hour: 4,
            pricePerHour: 80,
            requiredMinutes: 720,
            day: 3,
            street: "ba:street_twentyfirststreet",
            number: 15);

        Assert.False(early.Take);
        Assert.Equal("hours", early.Reason);
        Assert.Equal(0, early.SessionMinutes);
        Assert.Equal("market-demands", early.StillRequired);
        Assert.Contains("reason=hours", early.Line);
        Assert.Contains("hour=4", early.Line);
    }

    [Fact]
    public void CourseRun_holds_when_the_catalog_price_is_zero()
    {
        var held = CourseRun.Decide(
            autopilot: true,
            course: "market-demands",
            cash: 5000m,
            hour: 8,
            pricePerHour: 0,
            requiredMinutes: 0,
            day: 4,
            street: "ba:street_ninthavenue",
            number: 19);

        Assert.False(held.Take);
        Assert.Equal("price", held.Reason);
        Assert.Equal("market-demands", held.StillRequired);
        Assert.Contains("reason=price", held.Line);
    }

    [Fact]
    public void CourseRun_advisor_attends_and_does_not_complete()
    {
        var attend = CourseRun.Decide(
            autopilot: false,
            course: "basic-hr",
            cash: 5000m,
            hour: 8,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 2,
            street: "ba:street_fourthavenue",
            number: 7);

        Assert.False(attend.Take);
        Assert.Equal("attend", attend.Reason);
        Assert.Equal("basic-hr", attend.StillRequired);
        Assert.Equal("", attend.Call);
        Assert.Contains("course.attend version=" + LoadLog.Version, attend.Line);
        Assert.Contains("hour=8", attend.Line);
        Assert.DoesNotContain("Command_CompleteCourse", attend.Line);
        Assert.DoesNotContain("course.taken", attend.Line);
    }

    [Fact]
    public void CourseRun_advisor_attends_even_when_the_catalog_price_is_zero()
    {
        var attend = CourseRun.Decide(
            autopilot: false,
            course: "basic-hr",
            cash: 5000m,
            hour: 8,
            pricePerHour: 0,
            requiredMinutes: 0,
            day: 2,
            street: "ba:street_fourthavenue",
            number: 7);

        Assert.False(attend.Take);
        Assert.Equal("attend", attend.Reason);
        Assert.Contains("course.attend", attend.Line);
        Assert.DoesNotContain("reason=price", attend.Line);
    }

    [Fact]
    public void CourseRun_records_a_miss_once()
    {
        var held = CourseRun.Decide(
            autopilot: true,
            course: "basic-hr",
            cash: 10m,
            hour: 6,
            pricePerHour: 30,
            requiredMinutes: 600,
            day: 2,
            street: "ba:street_fourthavenue",
            number: 7);
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ceo-course-run-" + Guid.NewGuid().ToString("N")));
        try
        {
            var first = CourseRun.Record(dir.FullName, held);
            var again = CourseRun.Record(dir.FullName, held);
            Assert.Equal(first, again);
            Assert.Equal(1, LoadLog.ReadAllLines(LoadLog.CeoLogPath(dir.FullName)).Count(line => line.StartsWith("course.missed ")));
        }
        finally
        {
            Directory.Delete(dir.FullName, true);
        }
    }

    [Fact]
    public void Chain_course_needed_enroll_paid_retry()
    {
        // Chain: course.needed → enroll → course.paid → retry
        var lot = new BareLeaseFact(true, BareLease.EmptyType, "ba:street_ninthavenue", 19);
        Assert.True(BareLease.IsBare(lot));
        var place = lot.Street + " " + lot.Number.ToString();
        var priors = new[] { StoreHealth.Healthy("ba:street_seventhavenue 15") };
        var needed = FitOut.Decide(priors, place, FitOutProgress.Bare(), "Market Demands");
        var neededLine = CourseGate.Line(needed.Gate, 37, lot.Street, lot.Number);
        var enrolled = CourseTake.Enroll(needed.Gate, 37, lot.Street, lot.Number);
        var paid = CourseRun.Decide(
            autopilot: true,
            course: enrolled.Course,
            cash: 320m,
            hour: 8,
            pricePerHour: 40,
            requiredMinutes: 480,
            day: 37,
            street: lot.Street,
            number: lot.Number);
        var retry = FitOut.Decide(priors, place, FitOutProgress.Bare(), paid.StillRequired);

        Assert.Contains("course.needed", neededLine);
        Assert.Contains("course=market-demands", neededLine);
        Assert.Equal(needed.Gate, enrolled.Course);
        Assert.True(paid.Take);
        Assert.Equal(320, paid.Price);
        Assert.Contains("course.taken", paid.Line);
        Assert.Contains("price=320", paid.Line);
        Assert.Contains("call=EducationHelper.Command_CompleteCourse", paid.Line);
        Assert.True(retry.Chosen);
        Assert.Equal("layout", retry.Step);
        Assert.Equal("", retry.Gate);
    }

    [Fact]
    public void Chain_short_cash_keeps_the_course_gate()
    {
        // Chain: course.needed → enroll → course.missed → gate
        var lot = new BareLeaseFact(true, BareLease.EmptyType, "ba:street_ninthavenue", 19);
        Assert.True(BareLease.IsBare(lot));
        var place = lot.Street + " " + lot.Number.ToString();
        var priors = new[] { StoreHealth.Healthy("ba:street_seventhavenue 15") };
        var needed = FitOut.Decide(priors, place, FitOutProgress.Bare(), "Market Demands");
        var enrolled = CourseTake.Enroll(needed.Gate, 37, lot.Street, lot.Number);
        var held = CourseRun.Decide(
            autopilot: true,
            course: enrolled.Course,
            cash: 10m,
            hour: 8,
            pricePerHour: 40,
            requiredMinutes: 480,
            day: 37,
            street: lot.Street,
            number: lot.Number);
        var retry = FitOut.Decide(priors, place, FitOutProgress.Bare(), held.StillRequired);

        Assert.Equal("market-demands", needed.Gate);
        Assert.Equal(needed.Gate, enrolled.Course);
        Assert.False(held.Take);
        Assert.Equal("cash", held.Reason);
        Assert.Contains("course.missed", held.Line);
        Assert.Contains("reason=cash", held.Line);
        Assert.False(retry.Chosen);
        Assert.Equal("market-demands", retry.Gate);
    }

    [Fact]
    public void Chain_advisor_attend_keeps_the_course_gate()
    {
        // Chain: course.needed → enroll → course.attend → gate
        var lot = new BareLeaseFact(true, BareLease.EmptyType, "ba:street_ninthavenue", 19);
        Assert.True(BareLease.IsBare(lot));
        var place = lot.Street + " " + lot.Number.ToString();
        var priors = new[] { StoreHealth.Healthy("ba:street_seventhavenue 15") };
        var needed = FitOut.Decide(priors, place, FitOutProgress.Bare(), "Market Demands");
        var enrolled = CourseTake.Enroll(needed.Gate, 37, lot.Street, lot.Number);
        var attend = CourseRun.Decide(
            autopilot: false,
            course: enrolled.Course,
            cash: 5000m,
            hour: 8,
            pricePerHour: 40,
            requiredMinutes: 480,
            day: 37,
            street: lot.Street,
            number: lot.Number);
        var retry = FitOut.Decide(priors, place, FitOutProgress.Bare(), attend.StillRequired);

        Assert.Equal("market-demands", needed.Gate);
        Assert.Equal(needed.Gate, enrolled.Course);
        Assert.False(attend.Take);
        Assert.Equal("attend", attend.Reason);
        Assert.Contains("course.attend", attend.Line);
        Assert.DoesNotContain("Command_CompleteCourse", attend.Line);
        Assert.False(retry.Chosen);
        Assert.Equal("market-demands", retry.Gate);
    }
}
