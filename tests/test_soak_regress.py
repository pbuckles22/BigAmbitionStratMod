"""Full regression soak: sales alone is not enough; Store #2 / G3 / HR2 required."""

from __future__ import annotations

import importlib.util
import json
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
REGRESS_PATH = REPO / "script" / "soak_regress.py"
CLI_PATH = REPO / "script" / "Regress-Soak.py"
MATRIX_PATH = REPO / "script" / "soak_regress_matrix.json"

VERSION = "1.28.5.2"
PRIOR = "1.24.3.20"


def _load(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


regress = _load("soak_regress", REGRESS_PATH)
cli = _load("regress_soak_cli", CLI_PATH)


def _intro() -> str:
    return "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"intro.started version={VERSION} day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            f"intro.continued version={VERSION} day=1 call=Intro.IntroToGameTransition.Continue",
            f"time.advanced version={VERSION} day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            f"autopilot.day version={VERSION} day=2 ran=true",
        ]
    )


def _starter_fitout() -> str:
    street = "ba:street_seventhavenue"
    number = 20
    return "\n".join(
        [
            (
                f"building.rented version={VERSION} day=1 street={street} "
                f"number={number} call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"layout.stamped version={VERSION} day=1 street={street} "
                f"number={number} call=BuildingRegistration.Stamp"
            ),
            (
                f"layout.loaded version={VERSION} day=1 street={street} "
                f"number={number} type=ba:businesstype_gym layout=GymWholesalers "
                f"open=0-24 call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            f"store.named version={VERSION} day=1 street={street} number={number} name=IronPeak",
            f"schedule.applied version={VERSION} day=1 street={street} number={number} hours=0-24 shifts=0",
            f"ops.assigned version={VERSION} day=1 street={street} number={number} cleaner=Cleaner",
            f"ops.cleaner version={VERSION} day=1 street={street} number={number} shift=true",
            f"ops.verified version={VERSION} day=1 street={street} number={number} kept=true",
            (
                f"agency.ordered version={VERSION} day=1 street={street} number={number} "
                f"skill=ba:skill_cleaning seat=batch agency=anderson price=500"
            ),
            (
                f"agency.hired version={VERSION} day=2 street={street} number={number} "
                f"skill=ba:skill_cleaning seat=cleaner-one@10-16 agency=anderson"
            ),
            f"headcount.held version={VERSION} day=2 cashiers=0 cleaners=1 dropped=0",
            f"delivery.kept version={VERSION} day=1 street={street} number={number} spots=1 trucks=1",
            f"facility.placed version={VERSION} day=3 street={street} number={number} demand=ba:jobdemand_watercooler item=ba:itemname_watercooler price=130",
            f"bill.quoted version={VERSION} day=1 street={street} number={number} item=gymcovercharge price=24.40",
            f"price.set version={VERSION} day=3 street={street} number={number} item=gymcovercharge from=24.40 to=25.62 mode=yield_climb",
            (
                f"price.decided version={VERSION} day=3 district=ba:neighborhood_garmentdistrict "
                f"item=ba:itemname_gymcovercharge old=24.40 new=25.62 floor=24.40 market=25.68 "
                f"ceiling=26.00 comp=0.00 util=0.50 sat=0.80 mode=yield_climb wrote=true "
                f"cooldown=0 prior=191 units=191"
            ),
            (
                f"price.store version={VERSION} day=3 district=ba:neighborhood_garmentdistrict "
                f"item=ba:itemname_gymcovercharge decided=25.62 store=25.62 match=true"
            ),
            f"drinks.contracted version={VERSION} day=2 street={street} number={number} items=2",
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=3200 profits=100 "
                f"reg=false clean=true sat=100 reqReg=false"
            ),
            (
                f"spend.store version={VERSION} day=2 street={street} "
                f"number={number} kind=service sales=1272.0 goods=0 wages=0 rent=0 marketing=0 "
                f"theft=0 license=0 ongoing=0 profit=900 check=900 gap=0"
            ),
            f"day.rolled version={VERSION} day=3",
            f"perf.summary version={VERSION} day=2 skipActive=11.0 skipHeld=0 rollMs=100 fastMs=50 bizMs=50",
            f"perf.summary version={VERSION} day=3 skipActive=11.2 skipHeld=0 rollMs=100 fastMs=50 bizMs=50",
            f"perf.summary version={VERSION} day=4 skipActive=11.1 skipHeld=0 rollMs=100 fastMs=50 bizMs=50",
            f"perf.summary version={VERSION} day=5 skipActive=11.0 skipHeld=0 rollMs=100 fastMs=50 bizMs=50",
            f"perf.summary version={VERSION} day=6 skipActive=11.3 skipHeld=0 rollMs=100 fastMs=50 bizMs=50",
        ]
    )


def _store2() -> str:
    street = "ba:street_tenthavenue"
    number = 24
    return "\n".join(
        [
            f"open.decided version={VERSION} day=4 where={street}_{number} why=stage1_gym",
            (
                f"building.rented version={VERSION} day=4 street={street} "
                f"number={number} call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"layout.stamped version={VERSION} day=4 street={street} "
                f"number={number} call=BuildingRegistration.Stamp"
            ),
            (
                f"layout.loaded version={VERSION} day=4 street={street} "
                f"number={number} type=ba:businesstype_gym layout=GymWholesalers "
                f"open=0-24 call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            f"store.named version={VERSION} day=4 street={street} number={number} name=IronPeakTwo",
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=180 revenue=2880 profits=90 "
                f"reg=false clean=true sat=100 reqReg=false"
            ),
        ]
    )


def _hq_hr() -> str:
    return "\n".join(
        [
            f"course.taken version={VERSION} day=12 course=headquarters street= number=0 price=640 hour=6 call=EducationHelper.Command_CompleteCourse",
            f"hq.rented version={VERSION} day=14 street=ba:street_firststreet number=60",
            f"hq.fitted version={VERSION} day=14 street=ba:street_firststreet number=60",
            (
                f"hr.hired version={VERSION} day=16 street=ba:street_firststreet "
                f"number=60 employee=hr-one skill=37 max=20 "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"hr.seated version={VERSION} day=16 street=ba:street_firststreet "
                f"number=60 employee=hr-one "
                f"assign=Buildings.Office.Headquarters.HrManagerPlan.AssignEmployee "
                f"max=20 shift=1 item=desk"
            ),
            (
                f"hr.bound version={VERSION} day=16 street=ba:street_firststreet "
                f"number=60 employee=hr-one count=5 replace=true train=2 target=100 staff=a"
            ),
            f"audit.summary version={VERSION} day=16 unboundHr=0 cash=20000",
            (
                f"hr.hired version={VERSION} day=20 street=ba:street_firststreet "
                f"number=60 employee=hr-two skill=38 max=20 "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"hr.seated version={VERSION} day=20 street=ba:street_firststreet "
                f"number=60 employee=hr-two "
                f"assign=Buildings.Office.Headquarters.HrManagerPlan.AssignEmployee "
                f"max=20 shift=1 item=desk"
            ),
            (
                f"hr.bound version={VERSION} day=20 street=ba:street_firststreet "
                f"number=60 employee=hr-two count=5 replace=true train=2 target=100 staff=a"
            ),
            (
                f"headhunter.hired version={VERSION} day=21 street=ba:street_firststreet "
                f"number=60 employee=hh-one skill=100 max=2 "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"headhunter.seated version={VERSION} day=21 street=ba:street_firststreet "
                f"number=60 employee=hh-one shift=1 item=desk"
            ),
            (
                f"headhunter.bound version={VERSION} day=21 street=ba:street_firststreet "
                f"number=60 employee=hh-one plans=plan-a,plan-b replace=true dealbreakers=0"
            ),
            f"audit.summary version={VERSION} day=21 unboundHr=0 cash=20000",
            f"day.rolled version={VERSION} day=22",
        ]
    )


def _marketing_allowed() -> str:
    street = "ba:street_seventhavenue"
    number = 20
    return "\n".join(
        [
            (
                f"marketing.held version={VERSION} day=1 street={street} "
                f"number={number} reason=g1"
            ),
            (
                f"marketing.started version={VERSION} day=3 street={street} "
                f"number={number} type=SmallInternet dailyCost=100 "
                f"call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet"
            ),
        ]
    )


def _full_regress_log() -> str:
    return "\n".join([_intro(), _starter_fitout(), _store2(), _hq_hr(), _marketing_allowed()])


def _sales_only_log() -> str:
    return "\n".join(
        [
            _intro(),
            (
                f"building.rented version={VERSION} day=1 street=ba:street_seventhavenue "
                f"number=20 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"layout.loaded version={VERSION} day=1 street=ba:street_seventhavenue "
                f"number=20 type=ba:businesstype_gym layout=GymWholesalers"
            ),
            (
                f"spend.store version={VERSION} day=2 street=ba:street_seventhavenue "
                f"number=20 kind=service sales=1272.0 goods=0 wages=0 rent=0 marketing=0 "
                f"theft=0 license=0 ongoing=0 profit=900 check=900 gap=0"
            ),
            f"day.rolled version={VERSION} day=6",
            f"perf.summary version={VERSION} day=2 skipActive=11.0 skipHeld=0",
            f"perf.summary version={VERSION} day=3 skipActive=11.0 skipHeld=0",
            f"perf.summary version={VERSION} day=4 skipActive=11.0 skipHeld=0",
            f"perf.summary version={VERSION} day=5 skipActive=11.0 skipHeld=0",
            f"perf.summary version={VERSION} day=6 skipActive=11.0 skipHeld=0",
        ]
    )


def test_sales_only_must_not_pass_regress():
    result = regress.regress_log(_sales_only_log(), expect_version=VERSION, until_day=40)
    assert result.status != "pass"
    assert result.reason != "regress"
    text = "\n".join(result.lines)
    assert "check=sales status=hit" in text or "check=sales status=pending" in text or result.status == "pending"


def test_sales_only_fails_missing_store2_at_ceiling():
    result = regress.regress_log(_sales_only_log(), expect_version=VERSION, until_day=6)
    assert result.status == "fail"
    assert result.reason in ("missing_store", "store2_loaded", "store2_ready", "g3_staffed", "layout_stamped")


def test_full_live_line_passes_regress():
    result = regress.regress_log(_full_regress_log(), expect_version=VERSION)
    assert result.status == "pass", "\n".join(result.lines)
    assert result.reason == "regress"
    assert result.version == VERSION
    text = "\n".join(result.lines)
    assert "check=sales status=hit" in text
    assert "check=g3_staffed status=hit" in text
    assert "check=store2_ready status=hit" in text
    assert "check=hr2 status=hit" in text
    assert "check=headhunter status=hit" in text
    assert "check=no_pricing_hired status=hit" in text
    assert "check=marketing_g1_g3 status=hit" in text
    assert "soak.regress status=pass reason=regress" in text


def test_missing_store2_ready_fails():
    log = "\n".join(
        [
            _intro(),
            _starter_fitout(),
            f"open.decided version={VERSION} day=4 where=ba:street_tenthavenue_24 why=stage1_gym",
            (
                f"layout.loaded version={VERSION} day=4 street=ba:street_tenthavenue "
                f"number=24 type=ba:businesstype_gym layout=GymWholesalers"
            ),
            # health never ready on store 2
            (
                f"store.health version={VERSION} place=ba:street_tenthavenue 24 "
                f"g1=true g2=true g3=true g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=0"
            ),
            f"course.taken version={VERSION} day=12 course=headquarters",
            f"hq.rented version={VERSION} day=14 street=ba:street_firststreet number=60",
            f"hr.hired version={VERSION} day=16 employee=hr-one skill=37",
            f"hr.seated version={VERSION} day=16 employee=hr-one",
            f"hr.bound version={VERSION} day=16 employee=hr-one",
            f"hr.hired version={VERSION} day=20 employee=hr-two skill=38",
            f"day.rolled version={VERSION} day=40",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    assert result.status == "fail"
    assert result.reason == "store2_ready"
    text = "\n".join(result.lines)
    assert "check=store2_ready status=miss" in text


def test_g3_staffed_without_ready_still_hits_g3():
    street = "ba:street_seventhavenue"
    number = 20
    log = "\n".join(
        [
            _intro(),
            f"building.rented version={VERSION} day=1 street={street} number={number}",
            f"layout.stamped version={VERSION} day=1 street={street} number={number}",
            f"layout.loaded version={VERSION} day=1 street={street} number={number}",
            f"ops.assigned version={VERSION} day=1 street={street} number={number}",
            f"ops.cleaner version={VERSION} day=1 street={street} number={number} shift=true",
            f"ops.verified version={VERSION} day=1 street={street} number={number} kept=true",
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=false g5=false ready=false "
                f"customers=0 revenue=100 profits=0"
            ),
            f"day.rolled version={VERSION} day=2",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=g3_staffed status=hit" in text
    assert "check=store1_ready status=pending" in text


def test_pricing_hired_fails_alarm():
    log = _full_regress_log() + "\n" + (
        f"pricing.hired version={VERSION} day=17 street=ba:street_firststreet "
        f"number=60 employee=pm-one neighborhood=ba:neighborhood_garmentdistrict"
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason in ("no_pricing_hired", "alarm_pricing_hired")


def test_needs_held_boot_snapshot_does_not_fail_by_default():
    # Production logs needs.held on first frame; that is not the ship cheat gate.
    log = "\n".join(
        [
            _intro(),
            f"needs.held version={VERSION} day=1 energy=40 hunger=40 happiness=40 energyOff=false happinessOff=false",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason != "alarm_cheat_holds"
    assert result.day == 0  # no day.rolled yet → finished_day 0


def test_cheat_hold_fails_only_with_strict_nocheats():
    log = _full_regress_log() + f"\nstaff.held version={VERSION} day=5 employees=1"
    plain = regress.regress_log(log, expect_version=VERSION)
    assert plain.status == "pass"
    strict = regress.regress_log(log, expect_version=VERSION, strict_nocheats=True)
    assert strict.status == "fail"
    assert strict.reason == "alarm_cheat_holds"


def test_needs_held_fails_with_strict_nocheats():
    log = _full_regress_log() + (
        f"\nneeds.held version={VERSION} day=1 energy=50 hunger=100 happiness=100 "
        f"energyOff=false happinessOff=false"
    )
    plain = regress.regress_log(log, expect_version=VERSION)
    assert plain.status == "pass"
    strict = regress.regress_log(log, expect_version=VERSION, strict_nocheats=True)
    assert strict.status == "fail"
    assert strict.reason == "alarm_cheat_holds"


def test_staff_held_employees_zero_fails_with_strict_nocheats():
    log = _full_regress_log() + (
        f"\nstaff.held version={VERSION} day=1 employees=0 raised=0 aged=0 "
        f"complaints=0 poach=0 sick=0"
    )
    strict = regress.regress_log(log, expect_version=VERSION, strict_nocheats=True)
    assert strict.status == "fail"
    assert strict.reason == "alarm_cheat_holds"


def test_chain_soak_boot_no_cheat_holds(tmp_path: Path, capsys):
    """Chain: soak boot → no cheat holds.

    Winner when needs.held and staff.held both appear: needs.held.
    """
    log = "\n".join(
        [
            _intro(),
            (
                f"needs.held version={VERSION} day=1 energy=50 hunger=100 happiness=100 "
                f"energyOff=false happinessOff=false"
            ),
            (
                f"staff.held version={VERSION} day=1 employees=0 raised=0 aged=0 "
                f"complaints=0 poach=0 sick=0"
            ),
        ]
    )
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log + "\n", encoding="utf-8")
    plain = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured_plain = capsys.readouterr()
    strict = cli.main(
        ["--log", str(log_path), "--expect-version", VERSION, "--strict-nocheats"]
    )
    captured = capsys.readouterr()
    assert "reason=alarm_cheat_holds" not in captured_plain.out
    assert plain != 1 or "reason=alarm_cheat_holds" not in captured_plain.out
    assert strict == 1
    assert "soak.regress status=fail reason=alarm_cheat_holds" in captured.out
    assert "event=needs.held" in captured.out


def test_chain_regress_walk_strict_nocheats_fails_needs_held():
    """Chain: soak boot → walk_log strict → regress alarm_cheat_holds."""
    log = _full_regress_log() + (
        f"\nneeds.held version={VERSION} day=1 energy=50 hunger=100 happiness=100 "
        f"energyOff=false happinessOff=false"
    )
    result = regress.regress_log(log, expect_version=VERSION, strict_nocheats=True)
    assert result.status == "fail"
    assert result.reason == "alarm_cheat_holds"


def test_chain_soak_boot_clean_strict_nocheats_still_regresses(tmp_path: Path, capsys):
    """Chain: soak boot → no cheat holds → regress."""
    log_path = tmp_path / "ceo.log"
    log_path.write_text(_full_regress_log(), encoding="utf-8")
    code = cli.main(
        ["--log", str(log_path), "--expect-version", VERSION, "--strict-nocheats"]
    )
    captured = capsys.readouterr()
    assert code == 0
    assert "soak.regress status=pass reason=regress" in captured.out


def test_finished_day_zero_until_midnight_roll():
    log = "\n".join(
        [
            _intro(),
            f"needs.held version={VERSION} day=1 energy=100 hunger=100 happiness=100 energyOff=true happinessOff=true",
            (
                f"building.rented version={VERSION} day=1 street=ba:street_seventhavenue "
                f"number=20 call=Helpers.BuildingHelper.RentBuilding"
            ),
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.day == 0
    assert result.status == "pending"
    text = "\n".join(result.lines)
    assert "check=building_rented status=hit" in text
    assert "check=sales status=pending" in text
    assert "waiting_for=" in text or "waiting_for_sales" in result.reason or "waiting_for_" in result.reason


def test_day1_deadline_misses_without_rent_after_midnight():
    log = "\n".join(
        [
            _intro(),
            f"day.rolled version={VERSION} day=2",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    assert result.status == "fail"
    assert result.day == 1  # day.rolled day=2 finished day 1
    assert result.reason == "building_rented"
    text = "\n".join(result.lines)
    assert "check=building_rented status=miss" in text


def test_sales_waits_for_layout_prereq():
    log = "\n".join(
        [
            _intro(),
            (
                f"spend.store version={VERSION} day=2 street=ba:street_seventhavenue "
                f"number=20 kind=service sales=1272.0 goods=0 wages=0 rent=0 marketing=0 "
                f"theft=0 license=0 ongoing=0 profit=900 check=900 gap=0"
            ),
            f"day.rolled version={VERSION} day=7",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION)
    text = "\n".join(result.lines)
    assert "check=sales status=pending" in text
    assert "waiting_for=" in text
    assert result.status == "fail"  # building_rented missed at finished_day>=1


def test_bill_quoted_eight_fails():
    log = _full_regress_log().replace("price=24.40", "price=8.00")
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    assert result.status == "fail"
    assert result.reason == "bill_quoted_not_eight"


def test_older_version_skips_later_checks():
    old = VERSION.replace("1.28.5.2", "1.21.4")
    log = "\n".join(
        [
            f"mod.loaded version={old} build=3682",
            f"intro.started version={old} day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            f"intro.continued version={old} day=1 call=Intro.IntroToGameTransition.Continue",
            f"time.advanced version={old} day=1 span=365d rate=153",
            f"building.rented version={old} day=1 street=ba:street_seventhavenue number=20",
            f"layout.stamped version={old} day=1 street=ba:street_seventhavenue number=20",
            f"layout.loaded version={old} day=1 street=ba:street_seventhavenue number=20",
            f"ops.assigned version={old} day=1",
            f"ops.cleaner version={old} day=1 shift=true",
            f"ops.verified version={old} day=1 kept=true",
            f"agency.ordered version={old} day=1",
            f"agency.hired version={old} day=2",
            f"delivery.kept version={old} day=1 spots=1 trucks=1",
            f"facility.placed version={old} day=3",
            (
                f"store.health version={old} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=3200 profits=100"
            ),
            (
                f"spend.store version={old} day=2 street=ba:street_seventhavenue "
                f"number=20 kind=service sales=1131.0 goods=0 wages=0 rent=0 marketing=0 "
                f"theft=0 license=0 ongoing=0 profit=900 check=900 gap=0"
            ),
            f"day.rolled version={old} day=6",
        ]
    )
    # 1.21.4 has no Store #2 / HQ / HR requirements in the matrix.
    result = regress.regress_log(log, expect_version=old, until_day=6)
    text = "\n".join(result.lines)
    assert "check=store2_ready status=skip" in text
    assert "check=hr2 status=skip" in text
    assert "check=drinks_contracted status=skip" in text
    assert "check=store_named status=skip" in text
    assert result.status == "pass", text
    assert result.reason == "regress"


def _first_hr_lines():
    hired = (
        f"hr.hired version={VERSION} day=16 street=ba:street_firststreet "
        f"number=60 employee=hr-one skill=37 max=20 "
        f"call=Helpers.EmployeeHelper.HireCandidate"
    )
    seated = (
        f"hr.seated version={VERSION} day=16 street=ba:street_firststreet "
        f"number=60 employee=hr-one "
        f"assign=Buildings.Office.Headquarters.HrManagerPlan.AssignEmployee "
        f"max=20 shift=1 item=desk"
    )
    bound = (
        f"hr.bound version={VERSION} day=16 street=ba:street_firststreet "
        f"number=60 employee=hr-one count=5 replace=true train=2 target=100 staff=a"
    )
    return hired, seated, bound


def _full_regress_with_first_hr(*events: str) -> str:
    hired, seated, bound = _first_hr_lines()
    block = {"hired": hired, "seated": seated, "bound": bound}
    original = "\n".join([hired, seated, bound])
    return _full_regress_log().replace(original, "\n".join(block[name] for name in events), 1)


def test_chain_store2_ready_hq_then_hr_log_order():
    """Chain: mod.loaded → sales → store2 ready → hq.rented → hr.seated before hr.hired → order_hr_seated_before_hr1.

    Winner when the first line is seated: order_hr_seated_before_hr1.
    Winner when bound sits between hired and seated: order_hr_bound_before_hr_seated.
    """
    # Harvest 1.24.3.48.1 day 10 at 60 1st Street: seated, bound, hired, seated.
    buggy = regress.regress_log(
        _full_regress_with_first_hr("seated", "bound", "hired", "seated"),
        expect_version=VERSION,
    )
    assert buggy.status == "fail"
    assert buggy.reason == "order_hr_seated_before_hr1"

    bound_early = regress.regress_log(
        _full_regress_with_first_hr("hired", "bound", "seated"),
        expect_version=VERSION,
    )
    assert bound_early.status == "fail"
    assert bound_early.reason == "order_hr_bound_before_hr_seated"

    fixed = regress.regress_log(
        _full_regress_with_first_hr("hired", "seated", "bound"),
        expect_version=VERSION,
    )
    by_id = {check.id: check for check in fixed.checks}
    assert by_id["hr1"].status == "hit"
    assert by_id["hr_seated"].status == "hit"
    assert by_id["hr_bound"].status == "hit"
    assert fixed.status == "pass"
    assert fixed.reason == "regress"


def test_chain_mod_loaded_sales_store_ready_hq_hr2_regress():
    """Chain: mod.loaded → sales → Store #1 ready/G3 → Store #2 ready → HQ → HR2 → headhunter → regress."""
    result = regress.regress_log(_full_regress_log(), expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "regress"
    by_id = {check.id: check for check in result.checks}
    assert by_id["mod_loaded"].status == "hit"
    assert by_id["sales"].status == "hit"
    assert by_id["g3_staffed"].status == "hit"
    assert by_id["store1_ready"].status == "hit"
    assert by_id["store2_ready"].status == "hit"
    assert by_id["hq_rented"].status == "hit"
    assert by_id["hr2"].status == "hit"
    assert by_id["headhunter"].status == "hit"


def test_chain_cli_reads_log_and_locks_regress(tmp_path: Path):
    log_path = tmp_path / "ceo.log"
    log_path.write_text(_full_regress_log(), encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    assert code == 0


def test_chain_cli_stays_pending_until_hr2(tmp_path: Path):
    partial = "\n".join([_intro(), _starter_fitout(), _store2()])
    log_path = tmp_path / "ceo.log"
    log_path.write_text(partial, encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    assert code == 2


def test_matrix_file_loads():
    matrix = regress.load_matrix(MATRIX_PATH)
    assert matrix["schema"] == 2
    ids = [row["id"] for row in matrix["checks"]]
    assert "sales" in ids
    assert "store2_ready" in ids
    assert "hr2" in ids
    assert "headhunter" in ids
    assert "rival_defeat" in ids
    sales = next(row for row in matrix["checks"] if row["id"] == "sales")
    assert sales["by_day"] == 6
    assert "layout_loaded" in sales["requires"]


def test_vault_tools_path_scores_fixture(tmp_path: Path):
    tools = tmp_path / "tools"
    tools.mkdir()
    for name in (
        "soak_judge.py",
        "soak_walk.py",
        "soak_regress.py",
        "soak_regress_matrix.json",
        "Regress-Soak.py",
        "soak_harness.py",
    ):
        src = REPO / "script" / name
        (tools / name).write_text(src.read_text(encoding="utf-8"), encoding="utf-8")
    vault = _load("vault_soak_regress", tools / "soak_regress.py")
    result = vault.regress_log(_full_regress_log(), expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "regress"


def _g3_gate_log(*, g3: bool, rolls_through: int) -> str:
    street = "ba:street_seventhavenue"
    number = 20
    health = (
        f"store.health version={VERSION} place={street} {number} "
        f"g1=true g2=true g3={'true' if g3 else 'false'} g4=true g5=false ready=false "
        f"customers=80 revenue=1600 profits=100"
    )
    lines = [
        _intro(),
        _starter_fitout().replace(
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=3200 profits=100 "
                f"reg=false clean=true sat=100 reqReg=false"
            ),
            health,
        ),
    ]
    for day in range(2, rolls_through + 1):
        lines.append(f"day.rolled version={VERSION} day={day}")
    return "\n".join(lines)


def test_stop_at_g3_passes_on_starter_g3_and_fails_at_day3_midnight_never_g3():
    passed = regress.regress_log(
        _g3_gate_log(g3=True, rolls_through=3),
        expect_version=VERSION,
        stop_at="g3",
    )
    assert passed.status == "pass", "\n".join(passed.lines)
    assert passed.reason == "g3"
    text = "\n".join(passed.lines)
    assert "check=g3_staffed status=hit" in text
    assert "soak.regress status=pass reason=g3" in text

    failed = regress.regress_log(
        _g3_gate_log(g3=False, rolls_through=4),
        expect_version=VERSION,
        stop_at="g3",
    )
    assert failed.status == "fail"
    assert failed.reason == "g3_staffed"
    assert failed.day >= 3


def test_alarm_g3_selling_mismatch_fails_before_day7_stuck_pause():
    street = "ba:street_seventhavenue"
    number = 20
    log = "\n".join(
        [
            _intro(),
            _starter_fitout().replace("g3=true", "g3=false").replace("ready=true", "ready=false"),
            (
                f"store.health version={VERSION} day=2 place={street} {number} "
                f"g1=true g2=true g3=false g4=true g5=false ready=false "
                f"reg=false clean=true sat=80 reqReg=true customers=80 revenue=1600 profits=100"
            ),
            (
                f"store.health version={VERSION} day=3 place={street} {number} "
                f"g1=true g2=true g3=false g4=true g5=false ready=false "
                f"reg=false clean=true sat=80 reqReg=true customers=90 revenue=1700 profits=110"
            ),
            f"day.rolled version={VERSION} day=4",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    assert result.status == "fail"
    assert result.reason == "alarm_g3_selling_mismatch"
    text = "\n".join(result.lines)
    assert "check=alarm_g3_selling_mismatch status=miss" in text
    assert "place=" in text


def test_store2_gym_sells_with_g3_false_fails_alarm_g3_selling_mismatch():
    """Harvest 1.24.3.27: 7th Avenue 22 rented day 6, sold days 7–9 with g3=false.

    Winner: alarm_g3_selling_mismatch, ahead of alarm_g3_stall_early.
    The health lines use the live field set (no reg/clean/sat/reqReg).
    """
    place = "ba:street_seventhavenue 22"
    lines = [
        _intro(),
        f"day.rolled version={VERSION} day=6",
        f"store.fitout version={VERSION} day=6 place={place} step=ops chosen=true",
    ]
    for day, customers, revenue in ((7, 40, 900), (8, 264, 8205), (9, 180, 4100)):
        lines.append(f"day.rolled version={VERSION} day={day}")
        lines.append(
            f"store.fitout version={VERSION} day={day} place={place} step=ops chosen=true"
        )
        lines.append(
            f"store.health version={VERSION} place={place} "
            f"g1=true g2=true g3=false g4=true g5=true ready=false "
            f"customers={customers} revenue={revenue} profits=100,110,120"
        )
    lines.append(
        f"stall.remedy version={VERSION} day=9 place={place} "
        f"gate=g3 action=restaff attempted=false"
    )
    lines.append(f"day.rolled version={VERSION} day=10")
    result = regress.regress_log("\n".join(lines), expect_version=VERSION, until_day=40)
    assert result.status == "fail"
    assert result.reason == "alarm_g3_selling_mismatch"
    text = "\n".join(result.lines)
    assert "check=alarm_g3_selling_mismatch status=miss" in text
    assert f"place={place}" in text


def test_alarm_g3_regression_fails_when_g3_drops_after_passing():
    street = "ba:street_seventhavenue"
    number = 20
    log = "\n".join(
        [
            _intro(),
            _starter_fitout(),
            (
                f"store.health version={VERSION} day=3 place={street} {number} "
                f"g1=true g2=true g3=false g4=false g5=true ready=false "
                f"customers=0 revenue=0 profits=110"
            ),
            (
                f"store.health version={VERSION} day=4 place={street} {number} "
                f"g1=true g2=true g3=false g4=false g5=true ready=false "
                f"customers=0 revenue=0 profits=110"
            ),
            f"day.rolled version={VERSION} day=5",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    assert result.status == "fail"
    assert result.reason == "alarm_g3_regression"


def test_requires_fails_when_child_event_precedes_prereq_line_order():
    street = "ba:street_seventhavenue"
    number = 20
    log = "\n".join(
        [
            _intro(),
            (
                f"layout.loaded version={VERSION} day=1 street={street} "
                f"number={number} type=ba:businesstype_gym layout=GymWholesalers"
            ),
            (
                f"building.rented version={VERSION} day=1 street={street} "
                f"number={number} call=Helpers.BuildingHelper.RentBuilding"
            ),
            f"layout.stamped version={VERSION} day=1 street={street} number={number}",
            f"day.rolled version={VERSION} day=2",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    assert result.status == "fail"
    assert result.reason.startswith("order_")
    assert "layout_loaded" in result.reason or "layout_stamped" in result.reason


def test_allow_known_crash_waives_paused1_only_and_still_fails_other_crashes():
    paused = (
        f"crash.caught version={VERSION} where=TimeAdvanceBridge.Paused.1 "
        f"type=NullReferenceException slug=UNHANDLED day=1"
    )
    other = (
        f"crash.caught version={VERSION} where=LiveDump.OwnedStoreHealth.1 "
        f"type=NullReferenceException slug=UNHANDLED day=1"
    )
    waived = regress.regress_log(
        _full_regress_log() + "\n" + paused,
        expect_version=VERSION,
        allow_known_crash=("TimeAdvanceBridge.Paused.1",),
    )
    assert waived.status == "pass", "\n".join(waived.lines)
    assert waived.reason == "regress"
    text = "\n".join(waived.lines)
    assert "check=alarm_crash status=waived" in text
    assert "where=TimeAdvanceBridge.Paused.1" in text

    blocked = regress.regress_log(
        _full_regress_log() + "\n" + paused + "\n" + other,
        expect_version=VERSION,
        allow_known_crash=("TimeAdvanceBridge.Paused.1",),
    )
    assert blocked.status == "fail"
    assert blocked.reason == "alarm_crash"

    strict = regress.regress_log(
        _full_regress_log() + "\n" + paused,
        expect_version=VERSION,
    )
    assert strict.status == "fail"
    assert strict.reason == "alarm_crash"


def test_chain_mod_loaded_day1_midnight_ops_starter_g3_stop_at_g3():
    """Chain: mod.loaded → day1 midnight → ops → starter g3=true → stop_at=g3 PASS."""
    result = regress.regress_log(
        _g3_gate_log(g3=True, rolls_through=2),
        expect_version=VERSION,
        stop_at="g3",
    )
    assert result.status == "pass", "\n".join(result.lines)
    assert result.reason == "g3"
    by_id = {check.id: check for check in result.checks}
    assert by_id["mod_loaded"].status == "hit"
    assert by_id["building_rented"].status == "hit"
    assert by_id["ops_assigned"].status == "hit"
    assert by_id["g3_staffed"].status == "hit"


def test_live_day1_named_and_bill_before_layout_loaded_is_not_an_order_fail():
    """Harvest 1.24.3.48.1 soak: store.named and bill.quoted land before layout.loaded."""
    log = "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"intro.started version={VERSION} day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            f"intro.continued version={VERSION} day=1 call=Intro.IntroToGameTransition.Continue",
            (
                f"building.rented version={VERSION} day=1 street=ba:street_thirdstreet "
                f"number=35 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"store.named version={VERSION} day=1 street=ba:street_thirdstreet "
                f"number=35 name=Starter_Gym_3ST35_GD"
            ),
            f"bill.quoted version={VERSION} day=1 item=ba:itemname_gymcovercharge price=24.40",
            (
                f"layout.stamped version={VERSION} day=1 street=ba:street_thirdstreet "
                f"number=35 type=ba:businesstype_gym layout=GymWholesalers open=0-24"
            ),
            (
                f"schedule.applied version={VERSION} day=1 street=ba:street_thirdstreet "
                f"number=35 hours=0-24 shifts=0"
            ),
            (
                f"layout.loaded version={VERSION} day=1 street=ba:street_thirdstreet "
                f"number=35 type=ba:businesstype_gym layout=GymWholesalers open=0-24"
            ),
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "order_store_named_before_layout_loaded" not in text
    assert "order_bill_quoted_not_eight_before_layout_loaded" not in text
    assert "order_schedule_unstaffed_gym_before_layout_loaded" not in text
    assert "check=store_named status=hit" in text
    assert "check=bill_quoted_not_eight status=hit" in text
    assert "check=schedule_unstaffed_gym status=hit" in text
    assert "check=layout_loaded status=hit" in text
    assert result.status != "fail" or not str(result.reason).startswith("order_")


def test_ops_cleaner_hits_from_health_clean_when_ops_cleaner_line_never_logs():
    """Harvest 1.24.3.48.1 soak: remote gym hired a cleaner and g3 went true, but ops.cleaner never logged."""
    street = "ba:street_thirdstreet"
    number = 35
    log = "\n".join(
        [
            _intro(),
            (
                f"building.rented version={VERSION} day=1 street={street} "
                f"number={number} call=Helpers.BuildingHelper.RentBuilding"
            ),
            f"store.named version={VERSION} day=1 street={street} number={number} name=Starter_Gym_3ST35_GD",
            f"bill.quoted version={VERSION} day=1 item=ba:itemname_gymcovercharge price=24.40",
            f"layout.stamped version={VERSION} day=1 street={street} number={number}",
            f"schedule.applied version={VERSION} day=1 street={street} number={number} hours=0-24 shifts=0",
            f"layout.loaded version={VERSION} day=1 street={street} number={number}",
            f"ops.assigned version={VERSION} day=1 street={street} number={number} cleaner=Cleaner",
            f"agency.ordered version={VERSION} day=1 street={street} number={number} skill=ba:skill_cleaning",
            f"delivery.kept version={VERSION} day=1 street={street} number={number} spots=1 trucks=1",
            f"day.rolled version={VERSION} day=2",
            (
                f"agency.hired version={VERSION} day=2 street={street} number={number} "
                f"skill=ba:skill_cleaning"
            ),
            (
                f"spend.store version={VERSION} day=2 street={street} number={number} "
                f"kind=service sales=4660.4 goods=0 wages=44 rent=23 marketing=0 theft=0 "
                f"license=0 ongoing=67 profit=4592 check=4592 gap=0"
            ),
            f"day.rolled version={VERSION} day=3",
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=191 revenue=4660.4 profits=-23|4592.969 "
                f"reg=false clean=true sat=100 reqReg=false"
            ),
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=ops_cleaner status=hit" in text
    assert "check=ops_verified status=hit" in text
    assert "check=g3_staffed status=hit" in text
    assert result.reason != "ops_cleaner"
    assert result.status != "fail" or result.reason not in ("ops_cleaner", "ops_verified")


def test_matrix_overkill_deadlines_and_optional_facility():
    matrix = regress.load_matrix(MATRIX_PATH)
    by_id = {row["id"]: row for row in matrix["checks"]}
    assert by_id["mod_loaded"]["by_day"] == 1
    assert by_id["ops_cleaner"]["by_day"] == 3
    assert by_id["ops_verified"]["by_day"] == 3
    assert by_id["store1_ready"]["by_day"] == 4
    assert by_id["drinks_contracted"]["by_day"] == 4
    assert by_id["facility_outcome"].get("optional") is True
    assert "store2_g3_staffed" in by_id
    alarm_ids = [row["id"] for row in matrix["alarms"]]
    assert "alarm_g3_selling_mismatch" in alarm_ids
    assert "alarm_g3_stall_early" in alarm_ids
    assert "alarm_g3_regression" in alarm_ids
    assert "gym_cleaning_ordered" in by_id
    assert "gym_cleaner_hired" in by_id
    assert "gym_cleaner_seat" in by_id
    assert "retail_cashier_hired" in by_id
    assert "retail_register_g3" in by_id


def _live_gym_starter() -> str:
    street = "ba:street_thirdstreet"
    number = 54
    return "\n".join(
        [
            _intro(),
            (
                f"building.rented version={VERSION} day=1 street={street} "
                f"number={number} call=Helpers.BuildingHelper.RentBuilding"
            ),
            f"store.named version={VERSION} day=1 street={street} number={number} name=Starter_Gym_3ST54_GD",
            f"bill.quoted version={VERSION} day=1 item=ba:itemname_gymcovercharge price=24.40",
            (
                f"layout.stamped version={VERSION} day=1 street={street} "
                f"number={number} type=ba:businesstype_gym layout=GymWholesalers open=0-24"
            ),
            (
                f"schedule.applied version={VERSION} day=1 street={street} number={number} "
                f"type=ba:businesstype_gym archetype=UnstaffedAlwaysOpen hours=0-24 days=127 shifts=0"
            ),
            (
                f"layout.loaded version={VERSION} day=1 street={street} "
                f"number={number} type=ba:businesstype_gym layout=GymWholesalers open=0-24"
            ),
            (
                f"agency.ordered version={VERSION} day=1 street={street} number={number} "
                f"skill=ba:skill_cleaning seat=batch agency=anderson price=500"
            ),
            (
                f"ops.assigned version={VERSION} day=1 street={street} number={number} "
                f"cleaner=Cleaner"
            ),
            f"delivery.kept version={VERSION} day=1 street={street} number={number} spots=1 trucks=1",
            f"headcount.held version={VERSION} day=1 cashiers=0 cleaners=0 dropped=0",
            f"day.rolled version={VERSION} day=2",
            f"headcount.held version={VERSION} day=2 cashiers=0 cleaners=0 dropped=0",
            (
                f"agency.hired version={VERSION} day=2 street={street} number={number} "
                f"skill=ba:skill_cleaning seat=JnLTr0LxC066ZV0awMy14g==@10-16 agency=anderson"
            ),
            (
                f"spend.store version={VERSION} day=2 street={street} number={number} "
                f"kind=service sales=4611.6 goods=0 wages=46.5716 rent=22 marketing=0 "
                f"theft=0 license=0 ongoing=68.5716 profit=4543.028 check=4543.0284 gap=-0.0004"
            ),
            f"drinks.contracted version={VERSION} day=2 street={street} number={number} items=2",
            f"price.set version={VERSION} day=3 street={street} number={number} item=gymcovercharge from=24.40 to=25.62 mode=yield_climb",
            (
                f"price.decided version={VERSION} day=3 district=ba:neighborhood_garmentdistrict "
                f"item=ba:itemname_gymcovercharge old=24.40 new=25.62 floor=24.40 market=25.68 "
                f"ceiling=26.00 comp=0.00 util=0.50 sat=0.80 mode=yield_climb wrote=true "
                f"cooldown=0 prior=189 units=189"
            ),
            (
                f"price.store version={VERSION} day=3 district=ba:neighborhood_garmentdistrict "
                f"item=ba:itemname_gymcovercharge decided=25.62 store=25.62 match=true"
            ),
            f"day.rolled version={VERSION} day=3",
            f"headcount.held version={VERSION} day=3 cashiers=0 cleaners=1 dropped=0",
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=189 revenue=4611.6 profits=-22|4543.028 "
                f"reg=false clean=true sat=100 reqReg=false"
            ),
        ]
    )


def test_gym_sales_with_zero_cashiers_still_hits_sales():
    result = regress.regress_log(_live_gym_starter(), expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=sales status=hit" in text
    assert "sales=4611.6" in text
    by_id = {check.id: check for check in result.checks}
    assert by_id["sales"].status == "hit"


def test_gym_cleaner_rows_skip_before_1_24_3_21():
    result = regress.regress_log(
        _live_gym_starter().replace(VERSION, PRIOR),
        expect_version=PRIOR,
        until_day=40,
    )
    by_id = {check.id: check for check in result.checks}
    assert by_id["gym_cleaning_ordered"].status == "skip"
    assert by_id["gym_cleaner_hired"].status == "skip"
    assert by_id["gym_cleaner_seat"].status == "skip"
    assert "before_version" in by_id["gym_cleaning_ordered"].detail
    assert by_id["g3_staffed"].status == "hit"
    assert by_id["retail_cashier_hired"].status == "skip"
    assert by_id["retail_register_g3"].status == "skip"


def test_gym_cleaner_rows_hit_from_1_24_3_21():
    result = regress.regress_log(_live_gym_starter(), expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["gym_cleaning_ordered"].status == "hit"
    assert by_id["gym_cleaner_hired"].status == "hit"
    assert by_id["gym_cleaner_seat"].status == "hit"
    assert by_id["g3_staffed"].status == "hit"


def test_gym_profit_without_cleaning_order_does_not_miss_on_1_24_3_19():
    log = _live_gym_starter().replace(VERSION, PRIOR).replace(
        "agency.ordered version=1.24.3.20 day=1 street=ba:street_thirdstreet number=54 skill=ba:skill_cleaning",
        "agency.ordered version=1.24.3.20 day=1 street=ba:street_thirdstreet number=54 skill=ba:skill_personaltrainer",
    )
    result = regress.regress_log(log, expect_version=PRIOR, until_day=3)
    by_id = {check.id: check for check in result.checks}
    assert by_id["sales"].status == "hit"
    assert by_id["gym_cleaning_ordered"].status == "skip"
    assert result.reason != "gym_cleaning_ordered"


def test_gym_profit_without_cleaning_order_misses_from_1_24_3_21():
    log = _live_gym_starter().replace(
        "agency.ordered version=1.28.5.2 day=1 street=ba:street_thirdstreet number=54 skill=ba:skill_cleaning",
        "agency.ordered version=1.28.5.2 day=1 street=ba:street_thirdstreet number=54 skill=ba:skill_personaltrainer",
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=3)
    by_id = {check.id: check for check in result.checks}
    assert by_id["sales"].status == "hit"
    assert by_id["gym_cleaning_ordered"].status == "miss"
    assert result.reason == "gym_cleaning_ordered"


def test_gym_hire_without_midday_seat_does_not_miss_on_1_24_3_19():
    log = _live_gym_starter().replace(VERSION, PRIOR).replace(
        "seat=JnLTr0LxC066ZV0awMy14g==@10-16",
        "seat=JnLTr0LxC066ZV0awMy14g==@8-16",
    )
    result = regress.regress_log(log, expect_version=PRIOR, until_day=3)
    by_id = {check.id: check for check in result.checks}
    assert by_id["gym_cleaner_hired"].status == "skip"
    assert by_id["gym_cleaner_seat"].status == "skip"
    assert result.reason != "gym_cleaner_seat"


def test_gym_hire_without_midday_seat_misses_from_1_24_3_21():
    log = _live_gym_starter().replace("seat=JnLTr0LxC066ZV0awMy14g==@10-16", "seat=JnLTr0LxC066ZV0awMy14g==@8-16")
    result = regress.regress_log(log, expect_version=VERSION, until_day=3)
    by_id = {check.id: check for check in result.checks}
    assert by_id["gym_cleaner_hired"].status == "hit"
    assert by_id["gym_cleaner_seat"].status == "miss"
    assert result.reason == "gym_cleaner_seat"


def test_retail_store_still_requires_cashier_and_register_g3():
    gym = _live_gym_starter()
    retail = "\n".join(
        [
            f"open.decided version={VERSION} day=8 where=ba:street_fifthavenue_12 why=stage2_gift",
            (
                f"building.rented version={VERSION} day=8 street=ba:street_fifthavenue "
                f"number=12 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"layout.loaded version={VERSION} day=8 street=ba:street_fifthavenue "
                f"number=12 type=ba:businesstype_giftshop layout=GiftShop open=8-16"
            ),
            (
                f"hire.cashier version={VERSION} day=8 street=ba:street_fifthavenue "
                f"number=12 skill=ba:skill_customerservice"
            ),
            (
                f"store.health version={VERSION} place=ba:street_fifthavenue 12 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=40 revenue=800 profits=200 "
                f"reg=true clean=true sat=80 reqReg=true"
            ),
            f"day.rolled version={VERSION} day=9",
        ]
    )
    waiting = regress.regress_log(gym + "\n" + retail.replace(
        f"hire.cashier version={VERSION} day=8 street=ba:street_fifthavenue number=12 skill=ba:skill_customerservice\n",
        "",
    ), expect_version=VERSION, until_day=40)
    waiting_ids = {check.id: check for check in waiting.checks}
    assert waiting_ids["retail_cashier_hired"].status in ("pending", "miss")
    assert waiting_ids["g3_staffed"].status == "hit"

    scored = regress.regress_log(gym + "\n" + retail, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in scored.checks}
    assert by_id["retail_cashier_hired"].status == "hit"
    assert by_id["retail_register_g3"].status == "hit"
    assert by_id["gym_cleaner_seat"].status == "hit"


def test_chain_gym_unstaffed_sales_g3_scores_cleaner_rows():
    """Chain: mod.loaded → gym 0-24 → sales cashiers=0 → g3 reqReg=false → cleaner rows hit from 1.25.3."""
    result = regress.regress_log(_live_gym_starter(), expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=mod_loaded status=hit" in text
    assert "check=schedule_unstaffed_gym status=hit" in text
    assert "check=sales status=hit" in text
    assert "check=g3_staffed status=hit" in text
    assert "check=gym_cleaning_ordered status=hit" in text
    assert "check=gym_cleaner_hired status=hit" in text
    assert "check=gym_cleaner_seat status=hit" in text
    by_id = {check.id: check for check in result.checks}
    assert by_id["mod_loaded"].status == "hit"
    assert by_id["schedule_unstaffed_gym"].status == "hit"
    assert by_id["sales"].status == "hit"
    assert by_id["g3_staffed"].status == "hit"
    assert by_id["gym_cleaning_ordered"].status == "hit"
    assert by_id["gym_cleaner_hired"].status == "hit"
    assert by_id["gym_cleaner_seat"].status == "hit"


def _live_price_silent_day4() -> str:
    """Harvest: 2026-12-14 live soak 48 3rd Street. Seed quote and sales, no price.set by finished day 4."""
    street = "ba:street_thirdstreet"
    number = 48
    starter = _live_gym_starter().replace("number=54", f"number={number}").replace(
        "Starter_Gym_3ST54_GD", "Starter_Gym_3ST48_GD"
    )
    silent = starter.replace(
        f"price.set version={VERSION} day=3 street={street} number=54 item=gymcovercharge from=24.40 to=25.62 mode=yield_climb\n",
        "",
    ).replace(
        f"price.set version={VERSION} day=3 street={street} number={number} item=gymcovercharge from=24.40 to=25.62 mode=yield_climb\n",
        "",
    )
    kept = []
    for line in silent.splitlines():
        if line.startswith("price.decided ") or line.startswith("price.store "):
            continue
        kept.append(line)
    silent = "\n".join(kept)
    return "\n".join(
        [
            silent,
            (
                f"spend.store version={VERSION} day=2 street={street} number={number} "
                f"kind=service sales=4782.4 goods=0 wages=0 rent=25 marketing=0 "
                f"theft=0 license=0 ongoing=25 profit=4711.272 check=4711.272 gap=0"
            ),
            (
                f"spend.item version={VERSION} day=2 street={street} number={number} "
                f"kind=service side=sales name=ba:itemname_gymcovercharge amount=4782.4"
            ),
            f"day.rolled version={VERSION} day=4",
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=196 revenue=4782.4 profits=-25|4711.272 "
                f"reg=false clean=true sat=100 reqReg=false"
            ),
            (
                f"spend.item version={VERSION} day=3 street={street} number={number} "
                f"kind=service side=sales name=ba:itemname_gymcovercharge amount=4611.6"
            ),
            f"day.rolled version={VERSION} day=5",
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=189 revenue=5020.16 profits=-25|4711.272|4883.294 "
                f"reg=false clean=true sat=100 reqReg=false"
            ),
            (
                f"spend.item version={VERSION} day=4 street={street} number={number} "
                f"kind=service side=sales name=ba:itemname_gymcovercharge amount=4611.6"
            ),
        ]
    )


def test_hold_without_price_set_does_not_fail_1_24_3_19():
    log = _live_price_silent_day4()
    assert "bill.quoted" in log
    assert "price=24.40" in log
    assert "price.set" not in log
    assert "price.decided" not in log
    assert "sales=4782.4" in log
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["bill_quoted_not_eight"].status == "hit"
    assert by_id["sales"].status == "hit"
    assert by_id["price_set"].status in ("skip", "hit")
    assert result.reason != "price_set"


def test_price_set_hits_when_1_24_3_19_logs_a_write():
    result = regress.regress_log(_live_gym_starter(), expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["bill_quoted_not_eight"].status == "hit"
    assert by_id["price_set"].status == "hit"
    assert "price.set" in _live_gym_starter()


def test_price_decided_is_not_required_on_1_24_3_19():
    log = _live_gym_starter()
    kept = [line for line in log.splitlines() if not line.startswith("price.decided ") and not line.startswith("price.store ")]
    result = regress.regress_log("\n".join(kept), expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["price_set"].status == "hit"
    assert result.reason != "price_set"


def test_chain_bill_quoted_sales_price_set_on_1_24_3_19():
    """Chain: mod.loaded → bill.quoted 24.40 → sales → price.set write."""
    result = regress.regress_log(_live_gym_starter(), expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=mod_loaded status=hit" in text
    assert "check=bill_quoted_not_eight status=hit" in text
    assert "check=sales status=hit" in text
    assert "check=price_set status=hit" in text
    by_id = {check.id: check for check in result.checks}
    assert by_id["mod_loaded"].status == "hit"
    assert by_id["bill_quoted_not_eight"].status == "hit"
    assert by_id["sales"].status == "hit"
    assert by_id["price_set"].status == "hit"


def test_chain_bill_quoted_sales_hold_without_price_set_stays_open():
    """Chain: mod.loaded → bill.quoted 24.40 → sales → silent hold → price_set does not fail."""
    result = regress.regress_log(_live_price_silent_day4(), expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=mod_loaded status=hit" in text
    assert "check=bill_quoted_not_eight status=hit" in text
    assert "check=sales status=hit" in text
    by_id = {check.id: check for check in result.checks}
    assert by_id["price_set"].status in ("skip", "hit")
    assert result.reason != "price_set"



def test_open_decided_before_sales_line_fails_order():
    lines = _full_regress_log().splitlines()
    open_line = next(line for line in lines if line.startswith("open.decided "))
    without_open = [line for line in lines if not line.startswith("open.decided ")]
    rebuilt: list[str] = []
    inserted = False
    for line in without_open:
        # Keep store1_ready before open.decided; only break sales line order.
        if not inserted and line.startswith("spend.store "):
            rebuilt.append(open_line)
            inserted = True
        rebuilt.append(line)
    result = regress.regress_log("\n".join(rebuilt), expect_version=VERSION, until_day=40)
    assert result.status == "fail"
    assert result.reason == "order_open_decided_before_sales"


def test_autopilot_paused_stuck_fails_alarm_stuck():
    log = _full_regress_log() + "\n" + (
        f"autopilot.paused version={VERSION} day=7 reason=stuck gate=g3 "
        f"place=ba:street_seventhavenue 20"
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_stuck"


def test_marketing_started_while_the_door_is_shut_misses_g1():
    street = "ba:street_seventhavenue"
    number = 20
    log = "\n".join(
        [
            _full_regress_log(),
            (
                f"store.health version={VERSION} day=1 place={street} {number} "
                f"g1=false g2=false g3=false g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=0"
            ),
            (
                f"marketing.started version={VERSION} day=1 street={street} number={number} "
                f"type=SmallInternet dailyCost=100"
            ),
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "marketing_g1_g3"
    text = "\n".join(result.lines)
    assert "check=marketing_g1_g3 status=miss" in text
    assert "reason=g1" in text


def test_marketing_before_sales_stays_pending_while_the_sales_window_is_open():
    street = "ba:street_seventhavenue"
    number = 20
    log = "\n".join(
        [
            _intro(),
            (
                f"building.rented version={VERSION} day=1 street={street} "
                f"number={number} call=Helpers.BuildingHelper.RentBuilding"
            ),
            f"store.named version={VERSION} day=1 street={street} number={number} name=IronPeak",
            f"bill.quoted version={VERSION} day=1 item=ba:itemname_gymcovercharge price=24.40",
            (
                f"layout.stamped version={VERSION} day=1 street={street} "
                f"number={number} type=ba:businesstype_gym layout=GymWholesalers open=0-24"
            ),
            (
                f"schedule.applied version={VERSION} day=1 street={street} number={number} "
                f"type=ba:businesstype_gym hours=0-24 shifts=0"
            ),
            (
                f"layout.loaded version={VERSION} day=1 street={street} "
                f"number={number} type=ba:businesstype_gym layout=GymWholesalers"
            ),
            (
                f"ops.assigned version={VERSION} day=1 street={street} number={number} "
                f"cleaner=Cleaner"
            ),
            (
                f"agency.ordered version={VERSION} day=1 street={street} number={number} "
                f"skill=ba:skill_cleaning seat=batch agency=anderson price=500"
            ),
            f"delivery.kept version={VERSION} day=1 street={street} number={number} spots=1 trucks=1",
            (
                f"spend.store version={VERSION} day=1 street={street} number={number} "
                f"kind=service sales=0 goods=0 wages=0 rent=22 marketing=0 theft=0 "
                f"license=0 ongoing=22 profit=-22 check=-22 gap=0"
            ),
            f"day.rolled version={VERSION} day=2",
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=false g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=-22 reg=false clean=false sat=0 reqReg=false"
            ),
            (
                f"marketing.started version={VERSION} day=2 street={street} number={number} "
                f"type=SmallInternet dailyCost=100"
            ),
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["alarm_unstaffed_mkt"].status == "pending"
    assert by_id["marketing_g1_g3"].status == "miss"
    assert by_id["marketing_g1_g3"].detail == "reason=g3"
    assert result.status == "fail"
    assert result.reason == "marketing_g1_g3"


def test_marketing_before_sales_and_g3_fails_alarm_unstaffed_mkt():
    street = "ba:street_ninthavenue"
    number = 9
    log = _full_regress_log() + "\n" + (
        f"marketing.started version={VERSION} day=3 street={street} number={number} "
        f"type=SmallInternet dailyCost=100"
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_unstaffed_mkt"


def test_chain_closed_door_holds_then_staffed_store_may_start():
    # Chain: store open → staffed → marketing allowed. Winner while shut: g1.
    street = "ba:street_thirdstreet"
    number = 41
    log = "\n".join(
        [
            _intro(),
            (
                f"store.health version={VERSION} day=2 place={street} {number} "
                f"g1=false g2=false g3=false g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=0"
            ),
            (
                f"marketing.held version={VERSION} day=2 street={street} "
                f"number={number} reason=g1"
            ),
            (
                f"store.health version={VERSION} day=4 place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=40 revenue=800 profits=100"
            ),
            (
                f"marketing.started version={VERSION} day=4 street={street} "
                f"number={number} type=SmallInternet dailyCost=100"
            ),
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["marketing_g1_g3"].status == "hit"
    assert "reason=allowed" in by_id["marketing_g1_g3"].detail


def test_supply_runway_hold_satisfies_the_marketing_gate():
    street = "ba:street_thirdstreet"
    number = 35
    log = "\n".join(
        [
            _intro(),
            (
                f"store.health version={VERSION} day=4 place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=191 revenue=4660.4 profits=100"
            ),
            (
                f"marketing.held version={VERSION} day=4 street={street} "
                f"number={number} reason=supply_runway onHand=687 need=1638 days=6 "
                f"lift=1.399 item=ba:itemname_classiccheapmaleclothing targetPromo=100"
            ),
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["marketing_g1_g3"].status == "hit"
    assert by_id["marketing_g1_g3"].detail == "reason=supply_runway"


def test_chain_staffed_store_capacity_hold_satisfies_the_roi_gate():
    # Chain: staffed store → knapsack mix → ROI gate → marketing.held
    # Winner at the 90% line: capacity
    street = "ba:street_thirdstreet"
    number = 35
    log = "\n".join(
        [
            _intro(),
            (
                f"store.health version={VERSION} day=4 place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=191 revenue=4660.4 profits=100"
            ),
            (
                f"marketing.held version={VERSION} day=4 street={street} "
                f"number={number} reason=capacity"
            ),
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["marketing_g1_g3"].status == "hit"
    assert by_id["marketing_g1_g3"].detail == "reason=capacity"


def test_no_loan_closed_then_open_without_a_gate_line_misses():
    # Harvest: 1.24.3.35 vs 1.24.3.34 pass. Sales 3123.2 vs 4172.4.
    # No loan.taken, every spend.store marketing=0, no marketing.held, no marketing.started.
    # 3rd Street 41, 7th Avenue 22, 10th Avenue 10, 8th Avenue 2, 5th Avenue 61
    # sat g1=false g3=false, then later g1=true g3=true.
    body = "\n".join(
        line for line in _full_regress_log().splitlines() if not line.startswith("marketing.")
    )
    places = (
        ("ba:street_thirdstreet", 41),
        ("ba:street_seventhavenue", 22),
        ("ba:street_tenthavenue", 10),
        ("ba:street_eighthavenue", 2),
        ("ba:street_fifthavenue", 61),
    )
    extra = []
    for street, number in places:
        extra.append(
            f"spend.store version={VERSION} day=4 street={street} number={number} "
            f"kind=service sales=0 goods=0 wages=0 rent=0 marketing=0 "
            f"theft=0 license=0 ongoing=0 profit=0 check=0 gap=0"
        )
        extra.append(
            f"store.health version={VERSION} day=4 place={street} {number} "
            f"g1=false g2=false g3=false g4=false g5=false ready=false "
            f"customers=0 revenue=0 profits=0"
        )
        extra.append(
            f"store.health version={VERSION} day=8 place={street} {number} "
            f"g1=true g2=true g3=true g4=true g5=true ready=true "
            f"customers=20 revenue=400 profits=40"
        )
    log = body + "\n" + "\n".join(extra)
    result = regress.regress_log(log, expect_version=VERSION, until_day=20)
    assert result.status == "fail"
    assert result.reason == "marketing_g1_g3"
    text = "\n".join(result.lines)
    assert "check=marketing_g1_g3 status=miss" in text
    assert "gate_not_asked" in text


def test_hr2_required_without_occupancy_skip():
    log = "\n".join(
        [
            _intro(),
            _starter_fitout(),
            _store2(),
            f"course.taken version={VERSION} day=12 course=headquarters street= number=0 price=640 hour=6 call=EducationHelper.Command_CompleteCourse",
            f"hq.rented version={VERSION} day=14 street=ba:street_firststreet number=60",
            (
                f"hr.hired version={VERSION} day=16 street=ba:street_firststreet "
                f"number=60 employee=hr-one skill=37 max=20 "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"hr.seated version={VERSION} day=16 street=ba:street_firststreet "
                f"number=60 employee=hr-one "
                f"assign=Buildings.Office.Headquarters.HrManagerPlan.AssignEmployee "
                f"max=20 shift=1 item=desk"
            ),
            (
                f"hr.bound version={VERSION} day=16 street=ba:street_firststreet "
                f"number=60 employee=hr-one count=5 replace=true train=2 target=100 staff=a"
            ),
            f"headcount.held version={VERSION} day=20 cashiers=0 cleaners=1 employees=4 dropped=0",
            f"day.rolled version={VERSION} day=41",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["hr2"].status == "miss"
    assert "occupancy_not_due" not in by_id["hr2"].detail
    assert result.status == "fail"
    assert result.reason in ("hr2", "missing_hr2")


def test_harvest_live_1_25_2_1_broadway_g3_stall_fails_regress():
    """Live 1.25.3 day 23: stall.remedy gate=g3 on Broadway Street 21.

    Winner: alarm_g3_stall_early. The Tuesday hire landed later that day.
    """
    log = _full_regress_log() + "\n" + (
        f"stall.remedy version={VERSION} day=23 place=ba:street_broadwaystreet 21 "
        f"gate=g3 action=restaff attempted=false"
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_g3_stall_early"


def test_stall_remedy_gate_g3_fails_alarm_g3_stall_early():
    log = _full_regress_log() + "\n" + (
        f"stall.remedy version={VERSION} day=5 gate=g3 place=ba:street_seventhavenue 20"
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_g3_stall_early"


def test_silent_noop_line_fails_alarm_silent_noop():
    log = _full_regress_log() + "\n" + (
        f"SILENT_NOOP version={VERSION} day=2 where=layout expected=ready actual=bare "
        f"street=ba:street_seventhavenue number=20"
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_silent_noop"


def test_breaker_bare_open_fails_alarm_bare_open():
    log = _full_regress_log() + "\n" + (
        f"breaker.tripped version={VERSION} day=2 slug=bare-open "
        f"street=ba:street_seventhavenue number=20"
    )
    result = regress.regress_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_bare_open"


def _live_hq_course_before_store2_ready() -> str:
    """Harvest: 2026-12-14 live soak. HQ course landed day 5; Store #2 Ready landed day 7."""
    lines = _full_regress_log().splitlines()
    course = next(line for line in lines if "course=headquarters" in line)
    without = [line for line in lines if "course=headquarters" not in line]
    rebuilt: list[str] = []
    inserted = False
    for line in without:
        if not inserted and "place=ba:street_tenthavenue 24" in line and "ready=true" in line:
            rebuilt.append(
                f"course.taken version={VERSION} day=5 course=headquarters street= number=0 "
                f"price=640 hour=7 call=EducationHelper.Command_CompleteCourse"
            )
            inserted = True
        rebuilt.append(line)
    if not inserted:
        rebuilt.append(course)
    return "\n".join(rebuilt)


def test_live_hq_course_before_store2_ready_fails_order():
    log = _live_hq_course_before_store2_ready()
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["store2_ready"].status == "hit"
    assert by_id["course_hq"].status == "miss"
    assert "order_course_hq_before_store2_ready" in by_id["course_hq"].detail
    assert result.status == "fail"
    assert result.reason == "order_course_hq_before_store2_ready"


def test_chain_store2_ready_then_hq_course_order_fail():
    """Chain: mod.loaded → sales → store2 ready → course.taken headquarters before ready → fail order."""
    result = regress.regress_log(
        _live_hq_course_before_store2_ready(),
        expect_version=VERSION,
        until_day=40,
    )
    text = "\n".join(result.lines)
    assert "check=mod_loaded status=hit" in text
    assert "check=sales status=hit" in text
    assert "check=store2_ready status=hit" in text
    assert "check=course_hq status=miss" in text
    assert result.status == "fail"
    assert result.reason == "order_course_hq_before_store2_ready"


def _livefail_1_24_3_19_day1_crash() -> str:
    """Harvest: 2026-12-14 new-game Regress-Soak on 1.24.3.48.1 died day 1 alarm_crash."""
    return "\n".join(
        [
            "mod.loaded version=1.28.5.2 build=3682",
            "intro.started version=1.28.5.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            "intro.continued version=1.28.5.2 day=1 call=Intro.IntroToGameTransition.Continue",
            (
                "crash.caught version=1.28.5.2 where=TimeAdvanceBridge.Paused.1 "
                "type=NullReferenceException slug=UNHANDLED day=1 payload=- "
                "trail=Dump{day=1}>RuntimeDump{day=1}>Stop{day=1}>Resume{day=1}>"
                "Escape{day=1}>BeginGame{day=1}>TryIntro{day=1}>HoldNeeds{day=1}>"
                "StaffHold{day=1}>TryTime{day=1}>TimeAdvanceBridge.Paused.1 "
                "message=Object_reference_not_set_to_an_instance_of_an_object"
            ),
        ]
    )


def test_livefail_1_24_3_19_paused_nre_fails_alarm_crash():
    result = regress.regress_log(
        _livefail_1_24_3_19_day1_crash(),
        expect_version=VERSION,
        until_day=40,
    )
    assert result.status == "fail"
    assert result.reason == "alarm_crash"
    text = "\n".join(result.lines)
    assert "check=alarm_crash status=miss" in text
    assert "where=TimeAdvanceBridge.Paused.1" in text
    assert "version=1.28.5.2" in text


def test_chain_mod_loaded_intro_paused_crash_known_red():
    """Chain: mod.loaded → intro.continued → crash.caught Paused.1 → alarm_crash."""
    result = regress.regress_log(
        _livefail_1_24_3_19_day1_crash(),
        expect_version=VERSION,
        until_day=40,
    )
    text = "\n".join(result.lines)
    assert "check=mod_loaded status=hit" in text
    assert "check=intro_continued status=hit" in text
    assert "check=alarm_crash status=miss" in text
    assert result.status == "fail"
    assert result.reason == "alarm_crash"
    assert "soak.regress status=fail reason=alarm_crash" in text


def _livefail_1_24_3_19_unstaffed_g3_stall() -> str:
    """Harvest: same 1.24.3.48.1 run kept selling with g3=false, then paused stuck gate=g3."""
    return "\n".join(
        [
            _livefail_1_24_3_19_day1_crash(),
            "building.rented version=1.28.5.2 day=1 street=ba:street_thirdstreet number=35 call=Helpers.BuildingHelper.RentBuilding",
            "layout.stamped version=1.28.5.2 day=1 street=ba:street_thirdstreet number=35 type=ba:businesstype_gym layout=GymWholesalers open=0-24 call=BuildingRegistration.Stamp",
            "schedule.applied version=1.28.5.2 day=1 street=ba:street_thirdstreet number=35 type=ba:businesstype_gym archetype=UnstaffedAlwaysOpen hours=0-24 days=127 shifts=0",
            "layout.loaded version=1.28.5.2 day=1 street=ba:street_thirdstreet number=35 type=ba:businesstype_gym layout=GymWholesalers open=0-24 call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            "ops.assigned version=1.28.5.2 day=1 street=ba:street_thirdstreet number=35 cleaner=Cleaner guard= uniforms=false cleanerCall=CleaningStationController.AssignEmployee guardCall= uniformsCall=",
            "time.advanced version=1.28.5.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            "agency.hired version=1.28.5.2 day=2 street=ba:street_thirdstreet number=35 skill=ba:skill_cleaning seat=N4b7j4C4UGeSDjc6Clkkg==@10-16 agency=anderson price=500 call=Helpers.EmployeeHelper.HireCandidate",
            "headcount.held version=1.28.5.2 day=3 cashiers=0 cleaners=1 dropped=0",
            "autopilot.day version=1.28.5.2 day=2 ran=true",
            "spend.store version=1.28.5.2 day=2 street=ba:street_thirdstreet number=35 kind=service sales=4660.4 goods=0 wages=45.6854 rent=23 marketing=0 theft=0 license=0 ongoing=68.6854 profit=4591.714 check=4591.7146 gap=-0.0006",
            "store.health version=1.28.5.2 place=ba:street_thirdstreet 35 g1=true g2=true g3=false g4=true g5=true ready=false customers=191 revenue=4660.4 profits=-23|4591.714",
            "autopilot.day version=1.28.5.2 day=3 ran=true",
            "day.rolled version=1.28.5.2 day=3",
            "store.health version=1.28.5.2 place=ba:street_thirdstreet 35 g1=true g2=true g3=false g4=true g5=true ready=false customers=182 revenue=4834.36 profits=-23|4591.714|4701.178",
            "stall.remedy version=1.28.5.2 day=4 place=ba:street_thirdstreet 35 gate=g3 action=restaff",
            "autopilot.day version=1.28.5.2 day=4 ran=true",
            "day.rolled version=1.28.5.2 day=4",
            "autopilot.day version=1.28.5.2 day=5 ran=true",
            "day.rolled version=1.28.5.2 day=5",
            "autopilot.day version=1.28.5.2 day=6 ran=true",
            "day.rolled version=1.28.5.2 day=6",
            "spend.store version=1.28.5.2 day=6 street=ba:street_thirdstreet number=35 kind=service sales=5206.4 goods=45.3862 wages=45.6854 rent=23 marketing=0 theft=0 license=0 ongoing=68.6854 profit=5092.328 check=5092.3284 gap=-0.0004",
            "day.rolled version=1.28.5.2 day=7",
            "store.health version=1.28.5.2 place=ba:street_thirdstreet 35 g1=true g2=true g3=false g4=true g5=true ready=false customers=201 revenue=5206.4 profits=-23|4591.714|4701.178|4773.748|5008.948|5092.328",
            "autopilot.paused version=1.28.5.2 reason=stuck gate=g3 place=ba:street_thirdstreet 35",
            "autopilot.day version=1.28.5.2 day=7 ran=false",
        ]
    )


def test_livefail_1_24_3_19_g3_stall_fails_after_known_crash_waive():
    result = regress.regress_log(
        _livefail_1_24_3_19_unstaffed_g3_stall(),
        expect_version=VERSION,
        until_day=40,
        allow_known_crash=("TimeAdvanceBridge.Paused.1",),
    )
    assert result.status == "fail"
    text = "\n".join(result.lines)
    assert "check=alarm_crash status=waived" in text
    assert "check=sales status=hit" in text
    assert result.reason == "alarm_stuck"
    assert "check=alarm_stuck status=miss" in text
    assert "gate=g3" in text


def test_chain_livefail_waived_crash_sales_then_alarm_stuck():
    """Chain: mod.loaded → waived Paused.1 crash → sales → g3=false → alarm_stuck."""
    result = regress.regress_log(
        _livefail_1_24_3_19_unstaffed_g3_stall(),
        expect_version=VERSION,
        until_day=40,
        allow_known_crash=("TimeAdvanceBridge.Paused.1",),
    )
    text = "\n".join(result.lines)
    assert "check=mod_loaded status=hit" in text
    assert "check=alarm_crash status=waived" in text
    assert "check=sales status=hit" in text
    assert result.status == "fail"
    assert result.reason == "alarm_stuck"
    assert "soak.regress status=fail reason=alarm_stuck" in text


def test_post_fix_tip_names_next_wait_not_old_alarms():
    """1.24.3.48.1 cleared Paused.1 and unstaffed-gym G3. A short run names the next wait."""
    log = "\n".join([_intro(), _starter_fitout()])
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert result.status == "pending", text
    assert result.reason.startswith("waiting_for_"), text
    assert "check=alarm_crash status=miss" not in text
    assert "check=alarm_stuck status=miss" not in text
    assert "reason=alarm_crash" not in text
    assert "reason=alarm_stuck" not in text
    assert f"version={VERSION}" in text


def test_chain_mod_loaded_runner_reason_regress(tmp_path, capsys):
    """Chain: mod.loaded → runner → reason=regress."""
    log_path = tmp_path / "ceo.log"
    log_path.write_text(_full_regress_log(), encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured = capsys.readouterr()
    assert code == 0
    assert "check=mod_loaded status=hit" in captured.out
    assert "soak.regress status=pass reason=regress" in captured.out
    assert f"version={VERSION}" in captured.out


def _livefail_1_24_3_22_ops_cleaner() -> str:
    """Harvest: 2026-12-15 new game. Cleaner hired, G3 true, ops.cleaner never logged."""
    street = "ba:street_twentyfirststreet"
    number = 11
    return "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"intro.started version={VERSION} day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            f"intro.continued version={VERSION} day=1 call=Intro.IntroToGameTransition.Continue",
            f"time.advanced version={VERSION} day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            (
                f"building.rented version={VERSION} day=1 street={street} "
                f"number={number} call=Helpers.BuildingHelper.RentBuilding"
            ),
            f"store.named version={VERSION} day=1 street={street} number={number} name=Starter_Gym_11_IC",
            f"bill.quoted version={VERSION} day=1 item=ba:itemname_gymcovercharge price=23.67",
            (
                f"layout.stamped version={VERSION} day=1 street={street} number={number} "
                f"type=ba:businesstype_gym layout=GymWholesalers open=0-24"
            ),
            f"schedule.applied version={VERSION} day=1 street={street} number={number} hours=0-24 shifts=0",
            (
                f"layout.loaded version={VERSION} day=1 street={street} number={number} "
                f"type=ba:businesstype_gym layout=GymWholesalers open=0-24"
            ),
            (
                f"agency.ordered version={VERSION} day=1 street={street} number={number} "
                f"skill=ba:skill_cleaning seat=batch agency=anderson price=500"
            ),
            (
                f"ops.assigned version={VERSION} day=1 street={street} number={number} "
                f"cleaner=Cleaner guard= uniforms=false"
            ),
            f"delivery.kept version={VERSION} day=1 street={street} number={number} spots=1 trucks=1",
            f"day.rolled version={VERSION} day=2",
            f"autopilot.day version={VERSION} day=2 ran=true",
            (
                f"drinks.contracted version={VERSION} day=2 street={street} number={number} "
                f"items=ba:itemname_energydrink,ba:itemname_sodacan"
            ),
            (
                f"agency.hired version={VERSION} day=2 street={street} number={number} "
                f"skill=ba:skill_cleaning seat=E8ynD3uSm0WqWT0UCjuBw==@10-16 agency=anderson"
            ),
            f"headcount.held version={VERSION} day=3 cashiers=0 cleaners=1 dropped=0",
            (
                f"spend.store version={VERSION} day=2 street={street} number={number} "
                f"kind=service sales=4828.68 goods=0 wages=18.99 rent=22 marketing=0 "
                f"theft=0 license=0 ongoing=40.99 profit=4787.69 check=4787.69 gap=0"
            ),
            f"day.rolled version={VERSION} day=3",
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=204 revenue=4828.68 profits=-22|4787.69"
            ),
            f"day.rolled version={VERSION} day=4",
        ]
    )


def test_livefail_1_24_3_22_g3_without_ops_cleaner_fails():
    result = regress.regress_log(
        _livefail_1_24_3_22_ops_cleaner(),
        expect_version=VERSION,
        until_day=40,
    )
    text = "\n".join(result.lines)
    assert result.status == "fail", text
    assert result.reason == "ops_cleaner"
    assert "check=ops_cleaner status=miss" in text
    assert "check=gym_cleaner_hired status=hit" in text
    assert "check=g3_staffed status=hit" in text
    assert "clean=" not in _livefail_1_24_3_22_ops_cleaner()
    assert result.sales == 4828.68


def test_chain_agency_hired_ops_cleaner_line_hits_regress():
    """Chain: agency.hired cleaning → ops.cleaner → regress."""
    street = "ba:street_twentyfirststreet"
    number = 11
    hired = _livefail_1_24_3_22_ops_cleaner()
    line = (
        f"ops.cleaner version={VERSION} day=2 street={street} number={number} "
        f"employee=E8ynD3uSm0WqWT0UCjuBw== name=Cleaner station=station-1 "
        f"shift=true person=false type=CleanerEmployee placed=false"
    )
    log = hired.replace(
        f"day.rolled version={VERSION} day=4",
        line + "\n" + f"day.rolled version={VERSION} day=4",
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=gym_cleaner_hired status=hit" in text
    assert "check=ops_cleaner status=hit" in text
    assert "event=ops.cleaner" in text
    assert result.reason != "ops_cleaner"
    assert "clean=" not in hired


def test_chain_mod_loaded_hired_cleaner_g3_ops_cleaner_miss():
    """Chain: mod.loaded → agency.hired cleaning → store.health g3=true → ops_cleaner."""
    result = regress.regress_log(
        _livefail_1_24_3_22_ops_cleaner(),
        expect_version=VERSION,
        until_day=40,
    )
    text = "\n".join(result.lines)
    assert "check=mod_loaded status=hit" in text
    assert "check=agency_hired status=hit" in text
    assert "check=g3_staffed status=hit" in text
    assert "check=ops_cleaner status=miss" in text
    assert result.status == "fail"
    assert result.reason == "ops_cleaner"
    assert "soak.regress status=fail reason=ops_cleaner" in text


def _live_1_24_3_23_outside_cleaner(bare_open: bool = False) -> str:
    """Harvest: 2026-12-15 new game on 1.24.3.48.1.

    The cleaner line landed from outside (person=false, placed=false). store.health
    has no clean= field and there is no ops.verified line. Store #2 sat bare and
    tripped bare-open on day 6. The headquarters course landed on day 4, before
    that store was ready.
    """
    street = "ba:street_thirdstreet"
    number = 60
    second = "ba:street_tenthavenue"
    second_no = 19
    lines = [
        f"mod.loaded version={VERSION} build=3682",
        f"intro.started version={VERSION} day=1 call=Intro.IntroCharacterCustomizer.StartGame",
        f"intro.continued version={VERSION} day=1 call=Intro.IntroToGameTransition.Continue",
        f"time.advanced version={VERSION} day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            f"building.rented version={VERSION} day=1 street={street} "
            f"number={number} call=Helpers.BuildingHelper.RentBuilding"
        ),
        f"store.named version={VERSION} day=1 street={street} number={number} name=Starter_Gym_3ST60_GD",
        f"bill.quoted version={VERSION} day=1 item=ba:itemname_gymcovercharge price=24.40",
        (
            f"layout.stamped version={VERSION} day=1 street={street} number={number} "
            f"type=ba:businesstype_gym layout=GymWholesalers open=0-24"
        ),
        f"schedule.applied version={VERSION} day=1 street={street} number={number} hours=0-24 shifts=0",
        (
            f"layout.loaded version={VERSION} day=1 street={street} number={number} "
            f"type=ba:businesstype_gym layout=GymWholesalers open=0-24"
        ),
        (
            f"ops.assigned version={VERSION} day=1 street={street} number={number} "
            f"cleaner=Cleaner guard= uniforms=false"
        ),
        (
            f"agency.ordered version={VERSION} day=1 street={street} number={number} "
            f"skill=ba:skill_cleaning seat=batch agency=anderson price=500"
        ),
        f"delivery.kept version={VERSION} day=1 street={street} number={number} spots=1 trucks=1",
        f"autopilot.day version={VERSION} day=2 ran=true",
        (
            f"drinks.contracted version={VERSION} day=2 street={street} number={number} "
            f"items=ba:itemname_energydrink,ba:itemname_sodacan"
        ),
        (
            f"agency.hired version={VERSION} day=2 street={street} number={number} "
            f"skill=ba:skill_cleaning seat=Ncba2rvTk0udr5O14PHGdQ==@10-16 agency=anderson"
        ),
        (
            f"ops.cleaner version={VERSION} day=2 street={street} number={number} "
            f"employee=iCDvhj6jeEScIf75KeBNtA== name=Kelly_Keisler "
            f"station=Ncba2rvTk0udr5O14PHGdQ== shift=true person=false "
            f"type=CleanerEmployee placed=false"
        ),
        (
            f"spend.store version={VERSION} day=2 street={street} number={number} "
            f"kind=service sales=4660.4 goods=0 wages=18.23 rent=23 marketing=0 "
            f"theft=0 license=0 ongoing=41.23 profit=4619.17 check=4619.17 gap=0"
        ),
        f"day.rolled version={VERSION} day=3",
        (
            f"store.health version={VERSION} place={street} {number} "
            f"g1=true g2=true g3=true g4=true g5=true ready=true "
            f"customers=191 revenue=4660.4 profits=-23|4619.172"
        ),
        (
            f"building.rented version={VERSION} day=4 street={second} "
            f"number={second_no} call=Helpers.BuildingHelper.RentBuilding"
        ),
        f"open.decided version={VERSION} day=4 where={second}_{second_no} why=stage1_gym",
        (
            f"course.taken version={VERSION} day=4 course=headquarters street= number=0 "
            f"price=800 hour=7 call=EducationHelper.Command_CompleteCourse"
        ),
        (
            f"course.missed version={VERSION} day=4 course=market-demands "
            f"street={second} number={second_no} hour=10 reason=hours"
        ),
        f"day.rolled version={VERSION} day=6",
        (
            f"store.health version={VERSION} place={second} {second_no} "
            f"g1=true g2=false g3=false g4=false g5=false ready=false gate=layout "
            f"customers=0 revenue=0 profits="
        ),
        (
            f"layout.loaded version={VERSION} day=6 street={second} number={second_no} "
            f"type=ba:businesstype_gym layout=GymWholesalers open=0-24"
        ),
        f"day.rolled version={VERSION} day=9",
        (
            f"store.health version={VERSION} place={second} {second_no} "
            f"g1=true g2=true g3=true g4=true g5=true ready=true "
            f"customers=255 revenue=6575.51 profits=-34|6413.767"
        ),
    ]
    if bare_open:
        lines.append(
            f"breaker.tripped version={VERSION} day=6 slug=bare-open "
            f"street={second} number={second_no}"
        )
    return "\n".join(lines)


def test_outside_cleaner_without_verified_names_ops_verified():
    """No bare-open breaker. ops_verified wins over the headquarters course that landed too early."""
    log = _live_1_24_3_23_outside_cleaner(bare_open=False)
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=ops_cleaner status=hit" in text
    assert "check=ops_verified status=miss" in text
    assert "check=course_hq status=miss" in text
    assert "order_course_hq_before_store2_ready" in text
    assert "person=false" in log
    assert "placed=false" in log
    assert "ops.verified" not in log
    assert "clean=" not in log
    assert result.status == "fail"
    assert result.reason == "ops_verified"
    assert "course=market-demands" in log
    assert "soak.regress status=fail reason=ops_verified" in text
    assert result.sales == 4660.4


def test_live_1_24_3_24_outside_hire_kept_true():
    """Harvest: 2026-12-15 new game on 1.24.3.48.1. Starter 41 3rd Street.

    Day-2 outside hire writes kept=true. Winner: kept=true.
    """
    street = "ba:street_thirdstreet"
    number = 41
    log = "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"intro.started version={VERSION} day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            f"intro.continued version={VERSION} day=1 call=Intro.IntroToGameTransition.Continue",
            (
                f"building.rented version={VERSION} day=1 street={street} number={number} "
                f"call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"layout.stamped version={VERSION} day=1 street={street} number={number} "
                f"type=ba:businesstype_gym layout=GymWholesalers open=0-24"
            ),
            (
                f"schedule.applied version={VERSION} day=1 street={street} number={number} "
                f"hours=0-24 shifts=0"
            ),
            (
                f"layout.loaded version={VERSION} day=1 street={street} number={number} "
                f"type=ba:businesstype_gym layout=GymWholesalers open=0-24"
            ),
            (
                f"ops.assigned version={VERSION} day=1 street={street} number={number} "
                f"cleaner=Cleaner guard= uniforms=false"
            ),
            f"time.advanced version={VERSION} day=1 span=365d rate=153 reason=frame",
            f"autopilot.day version={VERSION} day=2 ran=true",
            (
                f"agency.hired version={VERSION} day=2 street={street} number={number} "
                f"skill=ba:skill_cleaning seat=7KA0jDFPSkm7vClMr5+25g==@10-16"
            ),
            (
                f"ops.cleaner version={VERSION} day=2 street={street} number={number} "
                f"employee=FS18rgfcD0uG24oUVMigw== name=Jeannette_Cunningham "
                f"station=7KA0jDFPSkm7vClMr5+25g== shift=true person=false "
                f"type=CleanerEmployee placed=false"
            ),
            (
                f"ops.verified version={VERSION} day=2 street={street} number={number} "
                f"cleaner=Cleaner shift=true person=false type=CleanerEmployee "
                f"uniform=nopreset kept=true"
            ),
            (
                f"spend.store version={VERSION} day=2 street={street} number={number} "
                f"kind=service sales=4611.6"
            ),
            f"day.rolled version={VERSION} day=3",
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=ops_cleaner status=hit" in text
    assert "soak.regress check=ops_verified status=hit day=2 kept=true" in text
    assert "person=false" in log
    assert "placed=false" in log
    assert result.reason != "ops_verified"


def test_chain_outside_cleaner_verified_kept_true_beats_scene_false():
    """Chain: ops.cleaner outside → ops.verified kept=true → regress.

    Winner: kept=true. A scene line with kept=false in the same log does not win.
    """
    log = _live_1_24_3_23_outside_cleaner(bare_open=False)
    scene = (
        f"ops.verified version={VERSION} day=1 street=ba:street_thirdstreet number=60 "
        f"cleaner=Cleaner shift=true person=false type=CleanerEmployee uniform=nopreset kept=false"
    )
    hire = (
        f"ops.verified version={VERSION} day=2 street=ba:street_thirdstreet number=60 "
        f"cleaner=Cleaner shift=true person=false type=CleanerEmployee uniform=nopreset kept=true"
    )
    log = log.replace("placed=false", "placed=false\n" + scene + "\n" + hire, 1)
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=ops_cleaner status=hit" in text
    assert "soak.regress check=ops_verified status=hit day=2 kept=true" in text
    assert "kept=false" in log
    assert result.reason != "ops_verified"
    assert "soak.regress status=fail reason=ops_verified" not in text


def _live_1_24_3_24_verified_bare_open() -> str:
    """Harvest: 2026-12-15 regress on 1.24.3.48.1. Starter 21st Street 17.

    Day-2 outside hire writes kept=true. Store #2 at 20 9th Avenue sits gate=layout
    and trips bare-open on day 6. Sales checkpoint is 5089.05.
    """
    log = _live_1_24_3_23_outside_cleaner(bare_open=True)
    log = log.replace("ba:street_thirdstreet", "ba:street_twentyfirststreet")
    log = log.replace("ba:street_tenthavenue", "ba:street_ninthavenue")
    log = log.replace("number=60", "number=17")
    log = log.replace("number=19", "number=20")
    log = log.replace("3ST60", "21ST17")
    log = log.replace("ba:street_twentyfirststreet 60", "ba:street_twentyfirststreet 17")
    log = log.replace("ba:street_ninthavenue 19", "ba:street_ninthavenue 20")
    log = log.replace("ninthavenue_19", "ninthavenue_20")
    log = log.replace("sales=4660.4", "sales=5089.05")
    log = log.replace("revenue=4660.4", "revenue=5089.05")
    verified = (
        f"ops.verified version={VERSION} day=2 street=ba:street_twentyfirststreet number=17 "
        f"cleaner=Cleaner shift=true person=false type=CleanerEmployee uniform=nopreset kept=true"
    )
    return log.replace("placed=false", "placed=false\n" + verified, 1)


def test_verified_kept_true_then_bare_open_names_alarm():
    """kept=true does not clear a later bare-open breaker. Winner: alarm_bare_open."""
    log = _live_1_24_3_24_verified_bare_open()
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "soak.regress check=ops_verified status=hit day=2 kept=true" in text
    assert "check=alarm_bare_open status=miss" in text
    assert "gate=layout" in log
    assert "course=market-demands" in log
    assert "ba:street_twentyfirststreet" in log
    assert "ba:street_ninthavenue" in log
    assert result.status == "fail"
    assert result.reason == "alarm_bare_open"
    assert result.sales == 5089.05
    assert "soak.regress status=fail reason=alarm_bare_open" in text


def test_verified_kept_true_without_breaker_is_not_bare_open():
    """gate=layout alone is not the bare-open alarm. Winner is not alarm_bare_open."""
    log = _live_1_24_3_24_verified_bare_open()
    log = "\n".join(line for line in log.splitlines() if "slug=bare-open" not in line)
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "soak.regress check=ops_verified status=hit day=2 kept=true" in text
    assert "check=course_hq status=miss" in text
    assert "gate=layout" in log
    assert result.status == "fail"
    assert result.reason == "order_course_hq_before_store2_ready"
    assert "soak.regress status=fail reason=order_course_hq_before_store2_ready" in text


def test_chain_mod_loaded_outside_cleaner_bare_open_names_alarm(tmp_path, capsys):
    """Chain: mod.loaded → ops.cleaner outside → breaker.tripped bare-open → alarm_bare_open.

    Winner when ops_verified, the early headquarters course, and bare-open all miss: alarm_bare_open.
    """
    log = _live_1_24_3_23_outside_cleaner(bare_open=True)
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log, encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured = capsys.readouterr()
    assert code == 1
    assert "check=mod_loaded status=hit" in captured.out
    assert "check=ops_cleaner status=hit" in captured.out
    assert "event=ops.cleaner" in captured.out
    assert "check=ops_verified status=miss" in captured.out
    assert "check=course_hq status=miss" in captured.out
    assert "order_course_hq_before_store2_ready" in captured.out
    assert "check=alarm_bare_open status=miss" in captured.out
    assert "gate=layout" in log
    assert "course=market-demands" in log
    assert "soak.regress status=fail reason=alarm_bare_open" in captured.out
    assert "day=6" in captured.out
    assert "sales=4660.4" in captured.out
    assert f"version={VERSION}" in captured.out


def test_chain_mod_loaded_verified_kept_true_bare_open_names_alarm(tmp_path, capsys):
    """Chain: mod.loaded → ops.verified kept=true → breaker.tripped bare-open → alarm_bare_open.

    Winner: alarm_bare_open. kept=true is a hit and does not take the fail.
    """
    log = _live_1_24_3_24_verified_bare_open()
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log, encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured = capsys.readouterr()
    assert code == 1
    assert "check=mod_loaded status=hit" in captured.out
    assert "soak.regress check=ops_verified status=hit day=2 kept=true" in captured.out
    assert "check=alarm_bare_open status=miss" in captured.out
    assert "slug=bare-open" in captured.out
    assert "course=market-demands" in log
    assert "soak.regress status=fail reason=alarm_bare_open" in captured.out
    assert "day=6" in captured.out
    assert "sales=5089.05" in captured.out
    assert "version=1.28.5.2" in captured.out


def test_chain_mod_loaded_verified_kept_true_early_course_names_order(tmp_path, capsys):
    """Chain: mod.loaded → ops.verified kept=true → course.taken → order_course_hq_before_store2_ready.

    Winner when the bare-open breaker is absent: order_course_hq_before_store2_ready.
    """
    log = _live_1_24_3_24_verified_bare_open()
    log = "\n".join(line for line in log.splitlines() if "slug=bare-open" not in line)
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log, encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured = capsys.readouterr()
    assert code == 1
    assert "check=mod_loaded status=hit" in captured.out
    assert "soak.regress check=ops_verified status=hit day=2 kept=true" in captured.out
    assert "check=course_hq status=miss" in captured.out
    assert "order_course_hq_before_store2_ready" in captured.out
    assert "slug=bare-open" not in log
    assert "soak.regress status=fail reason=order_course_hq_before_store2_ready" in captured.out
    assert "sales=5089.05" in captured.out


def _live_1_24_3_26_open_late() -> str:
    """Harvest: 2026-12-15 regress on 1.24.3.48.1. Starter 21st Street 15.

    Store #1 was ready on day 3 and day-2 sales were 4923.36. Market Demands
    missed school close on days 3-7 (hours 9, 10, 11, 11, 12) and was taken at
    hour 6 on day 8. Day 8 finished with no open.decided. The rent line on day
    10 is after the watcher stopped, so this slice leaves it out.
    """
    log = "\n".join([_intro(), _starter_fitout()])
    log = log.replace("ba:street_seventhavenue", "ba:street_twentyfirststreet")
    log = log.replace("number=20", "number=15")
    log = log.replace("ba:street_twentyfirststreet 20", "ba:street_twentyfirststreet 15")
    log = log.replace("sales=1272.0", "sales=4923.36")
    log = log.replace("revenue=1600", "revenue=4923.36")
    street = "ba:street_twentyfirststreet"
    misses = [
        (3, 9),
        (4, 10),
        (5, 11),
        (6, 11),
        (7, 12),
    ]
    lines = [
        (
            f"course.missed version={VERSION} day={day} course=market-demands "
            f"street={street} number=15 hour={hour} reason=hours"
        )
        for day, hour in misses
    ]
    lines.append(
        f"course.taken version={VERSION} day=8 course=market-demands "
        f"street={street} number=15 price=960 hour=6 "
        f"call=EducationHelper.Command_CompleteCourse"
    )
    # day.rolled day=N finishes day N-1. Day 9 finishes day 8.
    lines.append(f"day.rolled version={VERSION} day=9")
    return log + "\n" + "\n".join(lines)


def test_open_decided_missing_when_day_8_finishes_names_that_check():
    """Market Demands taken at hour 6 on day 8 is not an open decision.

    Winner: open_decided. Sales and store 1 ready already hit.
    """
    log = _live_1_24_3_26_open_late()
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=store1_ready status=hit" in text
    assert "check=sales status=hit" in text
    assert "sales=4923.36" in text
    assert "course=market-demands" in log
    assert "hour=9" in log and "reason=hours" in log
    assert "course.taken" in log
    assert "hour=6" in log
    assert "open.decided" not in log
    assert "check=open_decided status=miss" in text
    assert result.status == "fail"
    assert result.reason == "open_decided"
    assert result.day == 8
    assert result.sales == 4923.36
    assert "soak.regress status=fail reason=open_decided" in text
    assert f"version={VERSION}" in text


def test_open_decided_stays_pending_until_day_8_finishes():
    """Day 7 finished is still waiting. The miss starts when day 8 finishes."""
    log = _live_1_24_3_26_open_late()
    log = log.replace(f"day.rolled version={VERSION} day=9", f"day.rolled version={VERSION} day=8")
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=sales status=hit" in text
    assert "check=open_decided status=pending" in text
    assert result.status == "pending"
    assert result.reason == "waiting_for_open_decided"
    assert result.day == 7
    assert "soak.regress status=fail reason=open_decided" not in text


def test_open_decided_on_day_8_is_a_hit():
    """An open.decided line on day 8, before that day finishes, hits the check."""
    log = _live_1_24_3_26_open_late()
    decided = (
        f"open.decided version={VERSION} day=8 "
        f"where=ba:street_seventhavenue_22 why=stage1_gym"
    )
    log = log.replace(
        f"day.rolled version={VERSION} day=9",
        decided + f"\nday.rolled version={VERSION} day=9",
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=open_decided status=hit" in text
    assert result.reason != "open_decided"
    assert "soak.regress status=fail reason=open_decided" not in text


def test_chain_mod_loaded_ready_sales_missed_course_names_open_decided(tmp_path, capsys):
    """Chain: mod.loaded → store1 ready → sales → course.missed market-demands → open_decided.

    Winner: open_decided. The day-8 course.taken line does not take the fail.
    """
    log = _live_1_24_3_26_open_late()
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log, encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured = capsys.readouterr()
    assert code == 1
    assert "check=mod_loaded status=hit" in captured.out
    assert "check=store1_ready status=hit" in captured.out
    assert "check=sales status=hit" in captured.out
    assert "course=market-demands" in log
    assert "reason=hours" in log
    assert "course.taken" in log
    assert "open.decided" not in log
    assert "check=open_decided status=miss" in captured.out
    assert "soak.regress status=fail reason=open_decided" in captured.out
    assert "day=8" in captured.out
    assert "sales=4923.36" in captured.out
    assert f"version={VERSION}" in captured.out


def test_chain_mod_loaded_open_decided_on_day_8_is_a_hit(tmp_path, capsys):
    """Chain: mod.loaded → store1 ready → sales → open.decided day 8.

    Winner is not open_decided. The runner treats the day-8 line as a hit.
    """
    log = _live_1_24_3_26_open_late()
    decided = (
        f"open.decided version={VERSION} day=8 "
        f"where=ba:street_seventhavenue_22 why=stage1_gym"
    )
    log = log.replace(
        f"day.rolled version={VERSION} day=9",
        decided + f"\nday.rolled version={VERSION} day=9",
    )
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log, encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured = capsys.readouterr()
    assert code == 2
    assert "check=mod_loaded status=hit" in captured.out
    assert "check=store1_ready status=hit" in captured.out
    assert "check=sales status=hit" in captured.out
    assert "check=open_decided status=hit" in captured.out
    assert "soak.regress status=fail reason=open_decided" not in captured.out
    assert "soak.regress status=pending reason=waiting_for_store2_loaded" in captured.out


def _day1_ops_setup(ops_line: str, *extra: str) -> str:
    """Starter gym through the day-1 ops step. Harvest: 21st Street 11, 1.24.3.48.1."""
    street = "ba:street_twentyfirststreet"
    number = 11
    lines = [
        _intro(),
        (
            f"building.rented version={VERSION} day=1 street={street} "
            f"number={number} call=Helpers.BuildingHelper.RentBuilding"
        ),
        (
            f"layout.stamped version={VERSION} day=1 street={street} number={number} "
            f"type=ba:businesstype_gym layout=GymWholesalers open=0-24 "
            f"call=BuildingRegistration.Stamp"
        ),
        (
            f"layout.loaded version={VERSION} day=1 street={street} number={number} "
            f"type=ba:businesstype_gym layout=GymWholesalers open=0-24 "
            f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
        ),
        f"store.named version={VERSION} day=1 street={street} number={number} name=Starter_Gym_11",
        (
            f"schedule.applied version={VERSION} day=1 street={street} number={number} "
            f"type=ba:businesstype_gym archetype=UnstaffedAlwaysOpen hours=0-24 shifts=0"
        ),
        f"bill.quoted version={VERSION} day=1 item=ba:itemname_gymcovercharge price=23.67",
        f"delivery.kept version={VERSION} day=1 street={street} number={number} spots=1 trucks=1",
        (
            f"agency.ordered version={VERSION} day=1 street={street} number={number} "
            f"skill=ba:skill_cleaning seat=batch agency=anderson price=500"
        ),
        ops_line,
        f"day.rolled version={VERSION} day=2",
    ]
    lines.extend(extra)
    return "\n".join(lines)


def test_day1_nocleaner_counts_as_ops_setup():
    """Day-1 setup logs ops.missed reason=nocleaner. That is the ops_assigned hit."""
    log = _day1_ops_setup(
        f"ops.missed version={VERSION} day=1 street=ba:street_twentyfirststreet "
        f"number=11 cleaner=Cleaner guard= uniforms=false reason=nocleaner"
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=ops_assigned status=hit day=1 reason=nocleaner" in text
    assert result.reason != "ops_assigned"
    assert "soak.regress status=fail reason=ops_assigned" not in text


def test_day1_other_miss_does_not_count_as_setup():
    """A day-1 ops.missed for a fixture gap is not the nocleaner setup hit."""
    log = _day1_ops_setup(
        f"ops.missed version={VERSION} day=1 street=ba:street_twentyfirststreet "
        f"number=11 cleaner=Cleaner guard= uniforms=false reason=nofixtures"
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert result.status == "fail"
    assert result.reason == "ops_assigned"
    assert "check=ops_assigned status=miss" in text


def test_later_nocleaner_does_not_cover_a_missing_assign():
    """After day 1, a nocleaner miss is not the setup exception."""
    log = _day1_ops_setup(
        f"ops.missed version={VERSION} day=2 street=ba:street_twentyfirststreet "
        f"number=11 cleaner=Cleaner guard= uniforms=false reason=nocleaner"
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert result.status == "fail"
    assert result.reason == "ops_assigned"
    assert "check=ops_assigned status=miss" in text


def test_ops_assigned_wins_when_the_cleaner_is_already_seated():
    """Winner: ops.assigned. A same-day nocleaner line does not replace a real assign."""
    street = "ba:street_twentyfirststreet"
    log = _day1_ops_setup(
        f"ops.assigned version={VERSION} day=1 street={street} number=11 cleaner=Cleaner",
        f"ops.missed version={VERSION} day=1 street={street} number=11 "
        f"cleaner=Cleaner guard= uniforms=false reason=nocleaner",
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    text = "\n".join(result.lines)
    assert "check=ops_assigned status=hit day=1 place=ba:street_twentyfirststreet 11" in text
    assert "check=ops_assigned status=hit day=1 reason=nocleaner" not in text


def test_chain_layout_nocleaner_then_cleaner_verified(tmp_path, capsys):
    """Chain: mod.loaded → layout.loaded → ops.missed nocleaner → ops.cleaner → ops.verified.

    Winner of the day-1 ops step: nocleaner. The day-2 hire still has to verify.
    """
    street = "ba:street_twentyfirststreet"
    log = _day1_ops_setup(
        f"ops.missed version={VERSION} day=1 street={street} number=11 "
        f"cleaner=Cleaner guard= uniforms=false reason=nocleaner",
        (
            f"agency.hired version={VERSION} day=2 street={street} number=11 "
            f"skill=ba:skill_cleaning seat=cleaner@10-16 agency=anderson price=500 "
            f"call=Helpers.EmployeeHelper.HireCandidate"
        ),
        (
            f"ops.cleaner version={VERSION} day=2 street={street} number=11 "
            f"shift=true person=false type=CleanerEmployee placed=false"
        ),
        (
            f"ops.verified version={VERSION} day=2 street={street} number=11 "
            f"cleaner=Cleaner shift=true person=false type=CleanerEmployee kept=true"
        ),
    )
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log, encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured = capsys.readouterr()
    assert "check=mod_loaded status=hit" in captured.out
    assert "check=layout_loaded status=hit" in captured.out
    assert "check=ops_assigned status=hit day=1 reason=nocleaner" in captured.out
    assert "check=ops_cleaner status=hit" in captured.out
    assert "check=ops_verified status=hit day=2 kept=true" in captured.out
    assert code == 2
    assert "soak.regress status=pending" in captured.out
    assert "soak.regress status=fail reason=ops_assigned" not in captured.out


def _live_day3_start_before_health(health_after: str | None = None) -> str:
    """Live 1.24.3.48.1 order: marketing.started on day 3 before that morning's store.health."""
    street = "ba:street_thirdstreet"
    number = 41
    lines = [
        _intro(),
        (
            f"building.rented version={VERSION} day=1 street={street} "
            f"number={number} call=Helpers.BuildingHelper.RentBuilding"
        ),
        f"store.named version={VERSION} day=1 street={street} number={number} name=Starter_Gym_3ST41_GD",
        f"bill.quoted version={VERSION} day=1 item=ba:itemname_gymcovercharge price=24.40",
        (
            f"layout.stamped version={VERSION} day=1 street={street} "
            f"number={number} type=ba:businesstype_gym layout=GymWholesalers open=0-24"
        ),
        (
            f"schedule.applied version={VERSION} day=1 street={street} number={number} "
            f"type=ba:businesstype_gym archetype=UnstaffedAlwaysOpen hours=0-24 shifts=0"
        ),
        (
            f"layout.loaded version={VERSION} day=1 street={street} "
            f"number={number} type=ba:businesstype_gym layout=GymWholesalers "
            f"neighborhood=ba:neighborhood_garmentdistrict"
        ),
        (
            f"ops.assigned version={VERSION} day=1 street={street} number={number} "
            f"cleaner=Cleaner"
        ),
        (
            f"agency.ordered version={VERSION} day=1 street={street} number={number} "
            f"skill=ba:skill_cleaning seat=batch agency=anderson price=500"
        ),
        f"delivery.kept version={VERSION} day=1 street={street} number={number} spots=1 trucks=1",
        (
            f"agency.hired version={VERSION} day=2 street={street} number={number} "
            f"skill=ba:skill_cleaning seat=f1+PtewgnkqwFc8QqWYOA==@10-16 agency=anderson price=500 "
            f"call=Helpers.EmployeeHelper.HireCandidate"
        ),
        (
            f"ops.cleaner version={VERSION} day=2 street={street} number={number} "
            f"employee=SaIMnhB9kUiGTOtdQjyo6A== name=Marvin_Dove "
            f"station=f1+PtewgnkqwFc8QqWYOA== shift=true person=false type=CleanerEmployee placed=false"
        ),
        (
            f"ops.verified version={VERSION} day=2 street={street} number={number} "
            f"cleaner=Cleaner shift=true person=false type=CleanerEmployee uniform=nopreset kept=true"
        ),
        (
            f"drinks.contracted version={VERSION} day=2 street={street} number={number} "
            f"wholesale=ba:street_firststreet 37 items=ba:itemname_energydrink,ba:itemname_sodacan"
        ),
        f"autopilot.day version={VERSION} day=2 ran=true",
        f"day.rolled version={VERSION} day=2",
        (
            f"store.health version={VERSION} place={street} {number} "
            f"g1=false g2=true g3=false g4=false g5=false ready=false "
            f"customers=0 revenue=0 profits=-22"
        ),
        (
            f"marketing.held version={VERSION} day=1 street={street} "
            f"number={number} reason=g1"
        ),
        (
            f"marketing.held version={VERSION} day=2 street={street} "
            f"number={number} reason=cover"
        ),
        f"staff.held version={VERSION} day=3 employees=1 raised=0 aged=0 complaints=0 poach=0 sick=0",
        (
            f"marketing.started version={VERSION} day=3 street={street} number={number} "
            f"type=SmallBillboard dailyCost=500 "
            f"call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet"
        ),
        (
            f"spend.store version={VERSION} day=2 street={street} number={number} "
            f"kind=service sales=2366.8 goods=0 wages=18.8373 rent=22 marketing=0 "
            f"theft=0 license=0 ongoing=40.8373 profit=2325.963 check=2325.9627 gap=0.0003"
        ),
    ]
    if health_after:
        lines.append(f"day.rolled version={VERSION} day=3")
        lines.append(health_after)
    return "\n".join(lines)


def test_marketing_started_before_same_morning_health_stays_pending():
    # Harvest: 1.24.3.48.1 watch FAIL day=3 sales=2366.8. Watcher scored
    # marketing.started before store.health and used yesterday's g1=false.
    # Replay of the finished log later hit reason=allowed.
    log = _live_day3_start_before_health()
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["marketing_g1_g3"].status == "pending"
    assert "store.health" in by_id["marketing_g1_g3"].detail
    assert result.status == "pending"
    assert result.reason != "marketing_g1_g3"


def test_chain_day3_start_then_open_staffed_health_allows_marketing():
    # Chain: closed-door health → marketing.started → same-morning g1+g3 health
    # Winner after the late health line: allowed
    street = "ba:street_thirdstreet"
    number = 41
    log = _live_day3_start_before_health(
        (
            f"store.health version={VERSION} place={street} {number} "
            f"g1=true g2=true g3=true g4=true g5=true ready=true "
            f"customers=97 revenue=2366.8 profits=-22|2325.963"
        )
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["marketing_g1_g3"].status == "hit"
    assert "reason=allowed" in by_id["marketing_g1_g3"].detail
    assert result.reason != "marketing_g1_g3"


def test_prior_open_health_lets_start_before_todays_health_hit():
    street = "ba:street_thirdstreet"
    number = 41
    log = "\n".join(
        [
            _live_day3_start_before_health().replace(
                (
                    f"store.health version={VERSION} place={street} {number} "
                    f"g1=false g2=true g3=false g4=false g5=false ready=false "
                    f"customers=0 revenue=0 profits=-22"
                ),
                (
                    f"store.health version={VERSION} place={street} {number} "
                    f"g1=true g2=true g3=true g4=true g5=true ready=true "
                    f"customers=97 revenue=2366.8 profits=100"
                ),
            )
        ]
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["marketing_g1_g3"].status == "hit"
    assert "reason=allowed" in by_id["marketing_g1_g3"].detail


def test_chain_cli_partial_live_start_does_not_fail_marketing(tmp_path, capsys):
    # Chain: watch poll sees marketing.started → yesterday g1=false → wait
    # Winner while same-morning health is still unwritten: pending
    log_path = tmp_path / "ceo.log"
    log_path.write_text(_live_day3_start_before_health(), encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured = capsys.readouterr()
    assert code == 2
    assert "check=marketing_g1_g3 status=pending" in captured.out
    assert "soak.regress status=fail reason=marketing_g1_g3" not in captured.out


def test_same_morning_shut_health_after_start_still_misses_g1():
    street = "ba:street_thirdstreet"
    number = 41
    log = _live_day3_start_before_health(
        (
            f"store.health version={VERSION} place={street} {number} "
            f"g1=false g2=true g3=true g4=true g5=false ready=false "
            f"customers=97 revenue=2366.8 profits=100"
        )
    )
    result = regress.regress_log(log, expect_version=VERSION, until_day=40)
    by_id = {check.id: check for check in result.checks}
    assert by_id["marketing_g1_g3"].status == "miss"
    assert by_id["marketing_g1_g3"].detail == "reason=g1"
    assert result.status == "fail"
    assert result.reason == "marketing_g1_g3"


def test_chain_setup_then_no_cleaner_fails_ops_cleaner(tmp_path, capsys):
    """Chain: mod.loaded → layout.loaded → ops.missed nocleaner → ops_cleaner.

    Winner after setup: ops_cleaner. The day-1 nocleaner line already hit.
    """
    street = "ba:street_twentyfirststreet"
    log = _day1_ops_setup(
        f"ops.missed version={VERSION} day=1 street={street} number=11 "
        f"cleaner=Cleaner guard= uniforms=false reason=nocleaner",
        (
            f"agency.hired version={VERSION} day=2 street={street} number=11 "
            f"skill=ba:skill_cleaning seat=cleaner@10-16 agency=anderson price=500 "
            f"call=Helpers.EmployeeHelper.HireCandidate"
        ),
        f"day.rolled version={VERSION} day=4",
    )
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log, encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    captured = capsys.readouterr()
    assert code == 1
    assert "check=ops_assigned status=hit day=1 reason=nocleaner" in captured.out
    assert "check=gym_cleaner_hired status=hit" in captured.out
    assert "check=ops_cleaner status=miss" in captured.out
    assert "soak.regress status=fail reason=ops_cleaner" in captured.out
