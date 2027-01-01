"""Soak ladder walker: print each live step through the second HR hire."""

from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
WALK_PATH = REPO / "script" / "soak_walk.py"
CLI_PATH = REPO / "script" / "Walk-Soak.py"
JUDGE_PATH = REPO / "script" / "soak_judge.py"


def _load(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


walk = _load("soak_walk", WALK_PATH)
cli = _load("walk_soak_cli", CLI_PATH)
judge = _load("soak_judge_for_walk", JUDGE_PATH)

VERSION = "1.28.5.3"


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


def _sales(day: int = 2, sales: float = 1272.0) -> str:
    return (
        f"spend.store version={VERSION} day={day} street=ba:street_seventhavenue "
        f"number=20 kind=service sales={sales} goods=0 wages=0 rent=0 marketing=500 "
        f"theft=0 license=0 ongoing=0 profit=900 check=900 gap=0"
    )


def _store(day: int, street: str, number: int) -> str:
    return "\n".join(
        [
            (
                f"building.rented version={VERSION} day={day} street={street} "
                f"number={number} call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"layout.loaded version={VERSION} day={day} street={street} "
                f"number={number} type=ba:businesstype_gym layout=GymWholesalers "
                f"open=6-22 call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"store.health version={VERSION} place={street} {number} "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=3200 profits=100"
            ),
        ]
    )


def _hq(day: int = 17) -> str:
    return "\n".join(
        [
            f"hq.stage2 version={VERSION} day=13 street= number=0",
            f"course.taken version={VERSION} day=16 course=headquarters street= number=0 price=640 hour=6 call=EducationHelper.Command_CompleteCourse",
            f"hq.rented version={VERSION} day={day} street=ba:street_firststreet number=60",
        ]
    )


def _hr(day: int, employee: str, skill: int) -> str:
    return "\n".join(
        [
            (
                f"hr.hired version={VERSION} day={day} street=ba:street_firststreet "
                f"number=60 employee={employee} skill={skill} max=20 "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"hr.seated version={VERSION} day={day} street=ba:street_firststreet "
                f"number=60 employee={employee} "
                f"assign=Buildings.Office.Headquarters.HrManagerPlan.AssignEmployee "
                f"max=20 shift=1 item=desk"
            ),
            (
                f"hr.bound version={VERSION} day={day} street=ba:street_firststreet "
                f"number=60 employee={employee} count=5 replace=true train=2 target=100 staff=a"
            ),
        ]
    )


def _live_through_hr2() -> str:
    return "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            "day.rolled version=" + VERSION + " day=3",
            _store(10, "ba:street_tenthavenue", 24),
            _store(14, "ba:street_eighthavenue", 2),
            _hq(),
            _hr(18, "hr-one", 37),
            _store(18, "ba:street_ninthavenue", 26),
            _hr(26, "hr-two", 42),
            "day.rolled version=" + VERSION + " day=27",
        ]
    )


def test_walk_live_line_through_second_hr_passes():
    result = walk.walk_log(_live_through_office(), expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"
    assert result.day == 32
    names = [step.name for step in result.steps if step.status == "pass"]
    assert "sales" in names
    assert "store" in names
    assert "hq" in names
    assert "hr1" in names
    assert "hr2" in names
    assert "headhunter" in names
    assert "pricing" not in names
    text = "\n".join(result.lines)
    assert "soak.walk step=sales status=pass" in text
    assert "soak.walk step=hq status=pass" in text
    assert "soak.walk step=hr1 status=pass" in text
    assert "soak.walk step=hr2 status=pass" in text
    assert "soak.walk status=pass reason=office_profitable" in text
    assert "waiting_for_pricing" not in text


def test_walk_stays_pending_after_first_hr_until_second():
    log = "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            _store(10, "ba:street_tenthavenue", 24),
            _hq(),
            _hr(18, "hr-one", 37),
            "day.rolled version=" + VERSION + " day=19",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_hr2"
    text = "\n".join(result.lines)
    assert "soak.walk step=hr1 status=pass" in text
    assert "soak.walk step=hr2 status=pass" not in text
    assert "soak.walk status=pending reason=waiting_for_hr2" in text


def test_walk_fails_when_day6_has_no_sales():
    lines = [_intro(), _store(1, "ba:street_seventhavenue", 20)]
    lines.append(f"autopilot.day version={VERSION} day=2 ran=true")
    for day in range(1, 7):
        lines.append(
            f"spend.store version={VERSION} day={day} street=ba:street_seventhavenue "
            f"number=20 kind=service sales=0 goods=0 wages=0 rent=87 marketing=0 "
            f"theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0"
        )
        lines.append(f"day.rolled version={VERSION} day={day + 1}")
    result = walk.walk_log("\n".join(lines), expect_version=VERSION, day_limit=6)
    assert result.status == "fail"
    assert result.reason == "no_sales"
    assert "soak.walk status=fail reason=no_sales" in "\n".join(result.lines)


def test_walk_fails_when_hr_hired_before_hq():
    log = "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            _store(10, "ba:street_tenthavenue", 24),
            _hr(12, "hr-one", 37),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "hr_before_hq"


def test_walk_prints_each_store_open_as_it_lands():
    result = walk.walk_log(_live_through_hr2(), expect_version=VERSION)
    store_lines = [line for line in result.lines if "step=store " in line]
    assert any("number=24" in line and "day=10" in line for line in store_lines)
    assert any("number=2" in line and "day=14" in line for line in store_lines)
    assert any("number=26" in line and "day=18" in line for line in store_lines)


def test_chain_mod_loaded_sales_store_hq_first_hr_second_hr():
    """Chain: mod.loaded → sales → store rent → HQ rent → first HR → second HR."""
    log = _live_through_office()
    judged = judge.judge_log(log, day_limit=6, expect_version=VERSION)
    assert judged.status == "pass"
    assert judged.reason == "sales"
    walked = walk.walk_log(log, expect_version=VERSION)
    assert walked.status == "pass"
    assert walked.reason == "office_profitable"
    sales_at = next(i for i, step in enumerate(walked.steps) if step.name == "sales")
    later_store_at = next(
        i
        for i, step in enumerate(walked.steps)
        if step.name == "store" and step.day >= 10
    )
    hq_at = next(i for i, step in enumerate(walked.steps) if step.name == "hq")
    hr1_at = next(i for i, step in enumerate(walked.steps) if step.name == "hr1")
    hr2_at = next(i for i, step in enumerate(walked.steps) if step.name == "hr2")
    hunt_at = next(i for i, step in enumerate(walked.steps) if step.name == "headhunter")
    assert sales_at < later_store_at < hq_at < hr1_at < hr2_at < hunt_at
    assert walked.steps[hr2_at].day == 26
    assert not any(step.name == "pricing" for step in walked.steps)


def test_chain_cli_reads_the_log_and_locks_hr2(tmp_path: Path):
    """Chain: Walk-Soak reads ceo.log → walk_log → status=pass reason=office_profitable."""
    log_path = tmp_path / "ceo.log"
    log_path.write_text(_live_through_office() + "\n", encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    assert code == 0


def test_continue_boot_without_intro_still_walks_second_hr():
    log = "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"game.opened version={VERSION} key=g1",
            f"autopilot.day version={VERSION} day=8 ran=true",
            _sales(8, 1896.0),
            _store(10, "ba:street_tenthavenue", 24),
            _hq(),
            _hr(18, "hr-one", 37),
            _hr(26, "hr-two", 42),
            _headhunter(),
            _audit(27, 0),
            _desk_placed(),
            _desk_met(),
            _insurance_on(27),
            _survival_paid(27),
            _office_course(),
            _office_open(),
            f"day.rolled version={VERSION} day=34",
        ]
    )
    judged = judge.judge_log(log, day_limit=6, expect_version=VERSION)
    assert judged.status == "fail"
    assert judged.reason == "intro_start"
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"


def test_walk_fails_when_hq_rents_before_the_next_store():
    log = "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            _hq(),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "missing_store"


def test_walk_watch_slice_without_boot_stays_pending():
    result = walk.walk_log(_sales(), expect_version=VERSION, require_boot=True)
    assert result.status == "pending"
    assert result.reason == "waiting_for_boot"


def test_chain_cli_stays_pending_until_the_second_hr(tmp_path: Path):
    """Chain: Walk-Soak reads a first-HR log → walk_log → exit 2 waiting_for_hr2."""
    log = "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            _store(10, "ba:street_tenthavenue", 24),
            _hq(),
            _hr(18, "hr-one", 37),
            f"day.rolled version={VERSION} day=19",
        ]
    )
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log + "\n", encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    assert code == 2


def _pricing(day: int, employee: str, neighborhood: str) -> str:
    return "\n".join(
        [
            (
                f"pricing.hired version={VERSION} day={day} street=ba:street_firststreet "
                f"number=60 employee={employee} skill=12 neighborhood={neighborhood} "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"pricing.seated version={VERSION} day={day} street=ba:street_firststreet "
                f"number=60 employee={employee} "
                f"assign=Buildings.Office.Headquarters.PricingManagerPlan.AssignEmployee "
                f"shift=1 item=desk"
            ),
            (
                f"pricing.bound version={VERSION} day={day} street=ba:street_firststreet "
                f"number=60 employee={employee} neighborhood={neighborhood} "
                f"create=UI.Smartphone.Apps.BizMan.PricingManagers.PricingManagersPlanList.AddPlan "
                f"assign=Buildings.Office.Headquarters.PricingManagerPlan.AssignEmployee "
                f"bind=Buildings.Office.Headquarters.PricingManagerPlan.SetSupervisedNeighborhood "
                f"manual=keep hour=8"
            ),
        ]
    )


def _live_through_pricing() -> str:
    return "\n".join(
        [
            _live_through_hr2(),
            _pricing(27, "pm-one", "ba:neighborhood_garmentdistrict"),
            "day.rolled version=" + VERSION + " day=28",
        ]
    )


def test_walk_does_not_wait_on_pricing_after_second_hr():
    result = walk.walk_log(_live_through_office(), expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"
    text = "\n".join(result.lines)
    assert "soak.walk step=hr2 status=pass" in text
    assert "soak.walk step=pricing status=pass" not in text
    assert "waiting_for_pricing" not in text


def test_walk_live_line_through_pricing_bind_still_passes_at_hr2():
    log = "\n".join([_live_through_pricing(), _headhunter(28), _audit(28, 0), _desk_placed(28), _desk_met(28), _insurance_on(28), _survival_paid(28), _office_course(), _office_open()])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"
    names = [step.name for step in result.steps if step.status == "pass"]
    assert "hr2" in names
    assert "pricing" in names
    text = "\n".join(result.lines)
    assert "soak.walk step=pricing status=pass" in text
    assert "neighborhood=ba:neighborhood_garmentdistrict" in text
    assert "soak.walk status=pass reason=office_profitable" in text


def test_walk_fails_when_pricing_hired_before_hr():
    log = "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            _store(10, "ba:street_tenthavenue", 24),
            _hq(),
            _pricing(18, "pm-one", "ba:neighborhood_garmentdistrict"),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "pricing_before_hr"


def test_walk_fails_on_a_duplicate_district_plan():
    log = "\n".join(
        [
            _live_through_hr2(),
            _pricing(27, "pm-one", "ba:neighborhood_garmentdistrict"),
            _pricing(28, "pm-two", "ba:neighborhood_garmentdistrict"),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "duplicate_district"


def test_chain_hq_hr2_pass_without_waiting_for_pricing():
    """Chain: hq fitted → hr1 → hr2 → headhunter → walk pass reason=office_profitable (no pricing wait)."""
    log = _live_through_office()
    walked = walk.walk_log(log, expect_version=VERSION)
    assert walked.status == "pass"
    assert walked.reason == "office_profitable"
    assert "pricing.hired" not in log
    assert not any(step.name == "pricing" for step in walked.steps)


def test_chain_hr2_then_pricing_hire_then_district_bind():
    """Chain: mod.loaded → sales → store rent → HQ rent → first HR → second HR → pricing hire → district bind."""
    log = "\n".join([_live_through_pricing(), _headhunter(28), _audit(28, 0), _desk_placed(28), _desk_met(28), _insurance_on(28), _survival_paid(28), _office_course(), _office_open()])
    judged = judge.judge_log(log, day_limit=6, expect_version=VERSION)
    assert judged.status == "pass"
    walked = walk.walk_log(log, expect_version=VERSION)
    assert walked.status == "pass"
    assert walked.reason == "office_profitable"
    hr2_at = next(i for i, step in enumerate(walked.steps) if step.name == "hr2")
    pricing_at = next(i for i, step in enumerate(walked.steps) if step.name == "pricing")
    assert hr2_at < pricing_at
    assert walked.steps[pricing_at].day == 27


def test_chain_cli_reads_the_log_and_locks_hr2_not_pricing(tmp_path: Path):
    """Chain: Walk-Soak reads ceo.log → walk_log → status=pass reason=office_profitable."""
    log_path = tmp_path / "ceo.log"
    log_path.write_text(
        "\n".join([_live_through_pricing(), _headhunter(28), _audit(28, 0), _desk_placed(28), _desk_met(28), _insurance_on(28), _survival_paid(28), _office_course(), _office_open()]) + "\n",
        encoding="utf-8",
    )
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    assert code == 0


def _alarm_base() -> str:
    return "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
        ]
    )


def _perf(day: int, top: str, top_max: float, scan_n: int = 0) -> str:
    return (
        f"perf.summary day={day} skipActive=12.0 skipHeld=0 toggles=0 hitches=10 "
        f"top={top} topMaxMs={top_max} fastMs=8 fastN=18 bizMs=700 bizN=3 "
        f"rollMs=170 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=0 scanN={scan_n}"
    )


def test_walk_fails_stuck_pause():
    log = "\n".join(
        [
            _alarm_base(),
            f"autopilot.paused version={VERSION} reason=stuck gate=g3 place=ba:street_seventhavenue 20",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "stuck"


def test_walk_fails_staffed_gym_hours_over_49():
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"schedule.applied version={VERSION} day=3 street=ba:street_seventhavenue "
                f"number=20 type=ba:businesstype_gym archetype=TwoShiftExtended "
                f"hours=0-24 days=127 shifts=3"
            ),
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=3200 profits=100"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_overtime"


def test_walk_allows_unstaffed_gym_24h():
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"schedule.applied version={VERSION} day=1 street=ba:street_seventhavenue "
                f"number=20 type=ba:businesstype_gym archetype=UnstaffedAlwaysOpen "
                f"hours=0-24 days=127 shifts=0"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_overtime"


def test_walk_fails_marketing_on_zero_sales_store():
    log = "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            (
                f"spend.store version={VERSION} day=2 street=ba:street_seventhavenue "
                f"number=20 kind=service sales=0 goods=0 wages=0 rent=87 marketing=500 "
                f"theft=0 license=0 ongoing=87 profit=-587 check=-587 gap=0"
            ),
            _sales(),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_unstaffed_mkt"


def test_walk_fails_gym_revenue_per_customer_under_easy_floor():
    log = "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=1600 profits=100"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_underpriced"


def test_walk_fails_repay_noop_two_days_running():
    log = "\n".join(
        [
            _alarm_base(),
            f"cost.read version={VERSION} day=8 cash=20000 wages=0 rent=23 marketing=0 loan=5000 truck=0 unassigned=0 daily=23 reserve=161",
            f"playbook.shown version={VERSION} kind=money detail=repay 5000",
            f"day.rolled version={VERSION} day=9",
            f"cost.read version={VERSION} day=9 cash=21000 wages=0 rent=23 marketing=0 loan=5000 truck=0 unassigned=0 daily=23 reserve=161",
            f"playbook.shown version={VERSION} kind=money detail=repay 5000",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_repay_noop"


def test_walk_allows_one_repay_day_while_principal_remains():
    log = "\n".join(
        [
            _alarm_base(),
            f"cost.read version={VERSION} day=8 cash=20000 wages=0 rent=23 marketing=0 loan=5000 truck=0 unassigned=0 daily=23 reserve=161",
            f"playbook.shown version={VERSION} kind=money detail=repay 5000",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_repay_noop"


def test_walk_fails_contested_peace_cap_breach():
    log = "\n".join(
        [
            _intro(),
            (
                f"layout.loaded version={VERSION} day=1 street=ba:street_seventhavenue "
                f"number=20 type=ba:businesstype_gym layout=GymWholesalers "
                f"neighborhood=ba:neighborhood_garmentdistrict open=6-22 "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=3200 profits=100"
            ),
            _sales(),
            (
                f"layout.loaded version={VERSION} day=6 street=ba:street_eighthavenue "
                f"number=2 type=ba:businesstype_gym layout=GymWholesalers "
                f"neighborhood=ba:neighborhood_garmentdistrict open=6-22 "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"spend.store version={VERSION} day=7 street=ba:street_eighthavenue "
                f"number=2 kind=service sales=1800 goods=0 wages=0 rent=87 marketing=0 "
                f"theft=0 license=0 ongoing=87 profit=1700 check=1700 gap=0"
            ),
            (
                f"layout.loaded version={VERSION} day=10 street=ba:street_ninthavenue "
                f"number=8 type=ba:businesstype_gym layout=GymWholesalers "
                f"neighborhood=ba:neighborhood_garmentdistrict open=6-22 "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"spend.store version={VERSION} day=11 street=ba:street_ninthavenue "
                f"number=8 kind=service sales=1900 goods=0 wages=0 rent=87 marketing=0 "
                f"theft=0 license=0 ongoing=87 profit=1800 check=1800 gap=0"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_contested"


def test_walk_allows_three_trading_stores_in_a_safe_district():
    log = "\n".join(
        [
            _intro(),
            (
                f"layout.loaded version={VERSION} day=1 street=ba:street_seventhavenue "
                f"number=20 type=ba:businesstype_gym layout=GymWholesalers "
                f"neighborhood=ba:neighborhood_lowermanhattan open=6-22 "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            _sales(),
            (
                f"layout.loaded version={VERSION} day=6 street=ba:street_eighthavenue "
                f"number=2 type=ba:businesstype_gym layout=GymWholesalers "
                f"neighborhood=ba:neighborhood_lowermanhattan open=6-22 "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"spend.store version={VERSION} day=7 street=ba:street_eighthavenue "
                f"number=2 kind=service sales=1800 goods=0 wages=0 rent=87 marketing=0 "
                f"theft=0 license=0 ongoing=87 profit=1700 check=1700 gap=0"
            ),
            (
                f"layout.loaded version={VERSION} day=10 street=ba:street_ninthavenue "
                f"number=8 type=ba:businesstype_gym layout=GymWholesalers "
                f"neighborhood=ba:neighborhood_lowermanhattan open=6-22 "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"spend.store version={VERSION} day=11 street=ba:street_ninthavenue "
                f"number=8 kind=service sales=1900 goods=0 wages=0 rent=87 marketing=0 "
                f"theft=0 license=0 ongoing=87 profit=1800 check=1800 gap=0"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_contested"


def test_walk_fails_any_crash_caught():
    log = "\n".join(
        [
            _intro(),
            (
                f"crash.caught version={VERSION} where=TimeAdvanceBridge.Paused.1 "
                f"type=NullReferenceException slug=UNHANDLED day=1 payload= trail= message= stack="
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_crash"


def test_walk_warns_tick_over_1000_and_still_passes_hr2():
    log = "\n".join([_live_through_office(), _perf(6, "BizTick", 1005.0, 4)])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"
    text = "\n".join(result.lines)
    assert "soak.walk warn=tick" in text
    assert "day=6" in text
    assert "top=BizTick" in text
    assert "topMaxMs=1005.0" in text
    assert "scanN=4" in text


def test_walk_fails_tick_over_2500():
    log = "\n".join([_alarm_base(), _perf(6, "BizTick", 2500.01, 4)])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_tick"


def test_walk_allows_tick_at_measured_max():
    log = "\n".join([_live_through_office(), _perf(6, "BizTick", 1011.41, 4)])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"
    assert "soak.walk warn=tick" in "\n".join(result.lines)


def test_walk_fails_tick_over_measured_max():
    log = "\n".join([_alarm_base(), _perf(6, "BizTick", 1011.42, 4)])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_tick"


def test_walk_fails_hard_gym_floor_when_difficulty_is_hard():
    log = "\n".join(
        [
            _intro(),
            "mod.difficulty version=" + VERSION + " difficulty=hard",
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=3200 profits=100"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_underpriced"


def test_walk_allows_marketing_stopped_on_the_same_store():
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"marketing.started version={VERSION} day=3 street=ba:street_seventhavenue "
                f"number=20 type=SmallBillboard dailyCost=500 call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet"
            ),
            (
                f"marketing.stopped version={VERSION} day=8 street=ba:street_seventhavenue "
                f"number=20 call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_wrong_store_stop"


def test_walk_fails_staffed_selling_store_with_marketing_zero():
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"marketing.held version={VERSION} day=1 street=ba:street_seventhavenue "
                f"number=20 reason=g1"
            ),
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=3200 profits=100"
            ),
            (
                f"spend.store version={VERSION} day=4 street=ba:street_seventhavenue "
                f"number=20 kind=service sales=3200 goods=0 wages=0 rent=23 marketing=0 "
                f"theft=0 license=0 ongoing=23 profit=3000 check=3000 gap=0"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_selling_no_mkt"


def test_walk_allows_selling_store_held_for_capacity():
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=200 revenue=3200 profits=100"
            ),
            (
                f"marketing.held version={VERSION} day=4 street=ba:street_seventhavenue "
                f"number=20 reason=capacity"
            ),
            (
                f"spend.store version={VERSION} day=4 street=ba:street_seventhavenue "
                f"number=20 kind=service sales=3200 goods=0 wages=0 rent=23 marketing=0 "
                f"theft=0 license=0 ongoing=23 profit=3000 check=3000 gap=0"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_selling_no_mkt"


def _fifth_avenue_57_health(miss, usable, floor90):
    status = "status=fail reason=marketing_miss" if miss else "status=pass reason=ok"
    place = "street=ba:street_fifthavenue number=57"
    return "\n".join(
        [
            f"warehouse.supplied version={VERSION} day=74 warehouse=Gym Hub stores=3",
            (
                f"store.health version={VERSION} place=ba:street_fifthavenue 57 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=123 revenue=14279 profits=8846.665"
            ),
            (
                f"marketing.held version={VERSION} day=75 {place} reason=cover peak=18 "
                f"floor90=68 peakSrc=actual_hourReports spawnPeak=65 promo=43 fitted=75 "
                f"dailyCost=6000 gain=5691.63"
            ),
            (
                f"marketing.usable version={VERSION} day=75 {place} promo=43 peak=18 "
                f"floor90={floor90} usable={usable} staffed=20 fitted=75 "
                f"miss={'true' if miss else 'false'}"
            ),
            (
                f"health.check version={VERSION} day=75 emptySlots=0 drinkDry=0 salesZero=0 "
                f"marketingMiss={miss} mktMissFloor={miss} mktMissCap=2 {status}"
            ),
            (
                f"spend.store version={VERSION} day=74 {place} kind=retail sales=14279 "
                f"goods=0 wages=0 rent=453 marketing=0 theft=0 license=0 ongoing=453 "
                f"profit=8846.665 check=8846.665 gap=0"
            ),
        ]
    )


def test_walk_alarms_on_live_1_25_33_day75_marketing_miss():
    reason, _ = walk.scan_alarms(_fifth_avenue_57_health(1, 75, 68), from_checkpoint=True)
    assert reason == "alarm_health"


def test_walk_accepts_cover_evidence_and_staffed_register_health():
    reason, _ = walk.scan_alarms(_fifth_avenue_57_health(0, 20, 18), from_checkpoint=True)
    assert reason == ""


def test_walk_allows_later_gym_after_its_own_capacity_hold():
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"marketing.started version={VERSION} day=3 street=ba:street_twentyfirststreet "
                f"number=9 type=SmallInternet+MediumInternet dailyCost=350 "
                f"call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet"
            ),
            (
                f"marketing.held version={VERSION} day=9 street=ba:street_fifthavenue "
                f"number=28 reason=capacity"
            ),
            (
                f"marketing.held version={VERSION} day=15 street=ba:street_seventhavenue "
                f"number=20 reason=capacity"
            ),
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=260 revenue=9359.84 profits=9099.294"
            ),
            (
                f"spend.store version={VERSION} day=14 street=ba:street_seventhavenue "
                f"number=20 kind=service sales=9359.84 goods=168.8524 wages=56.6938 "
                f"rent=35 marketing=0 theft=0 license=0 ongoing=91.6938 profit=9099.294 "
                f"check=9099.2938 gap=0.0002"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_selling_no_mkt"


def test_walk_fails_marketing_stopped_on_the_wrong_store():
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"marketing.started version={VERSION} day=3 street=ba:street_seventhavenue "
                f"number=20 type=SmallBillboard dailyCost=500 call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet"
            ),
            (
                f"marketing.stopped version={VERSION} day=8 street=ba:street_fifthavenue "
                f"number=80 call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_wrong_store_stop"


def test_walk_fails_store_n1_held_only_because_g5_is_false():
    log = "\n".join(
        [
            _alarm_base(),
            f"roi.unlocked version={VERSION} day=5 street=ba:street_seventhavenue number=20",
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=false ready=false "
                f"customers=200 revenue=3200 profits=100"
            ),
            f"day.rolled version={VERSION} day=6",
            f"day.rolled version={VERSION} day=7",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_g5_hold"


def test_walk_allows_g5_false_when_store_two_rents_the_next_day():
    log = "\n".join(
        [
            _alarm_base(),
            f"roi.unlocked version={VERSION} day=5 street=ba:street_seventhavenue number=20",
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=false ready=false "
                f"customers=200 revenue=3200 profits=100"
            ),
            f"building.rented version={VERSION} day=6 street=ba:street_fifthavenue number=80 call=Helpers.BuildingHelper.RentBuilding",
            _store(6, "ba:street_fifthavenue", 80),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_g5_hold"


def test_chain_ceo_log_crash_walk_alarm_fail(tmp_path: Path):
    """Chain: ceo.log → walk alarm → FAIL.

    Winner when crash.caught and a later stuck pause both appear: alarm_crash.
    """
    log = "\n".join(
        [
            _intro(),
            (
                f"crash.caught version={VERSION} where=TimeAdvanceBridge.Paused.1 "
                f"type=NullReferenceException slug=UNHANDLED day=1 payload= trail= message= stack="
            ),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            f"autopilot.paused version={VERSION} reason=stuck gate=g3 place=ba:street_seventhavenue 20",
        ]
    )
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log + "\n", encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    walked = walk.walk_log(log, expect_version=VERSION)
    assert walked.status == "fail"
    assert walked.reason == "alarm_crash"
    assert "soak.walk status=fail reason=alarm_crash" in "\n".join(walked.lines)
    assert code == 1


def test_chain_ceo_log_g5_hold_walk_alarm_fail():
    """Chain: ceo.log → roi.unlocked → g5=false → no Store N+1 → walk alarm → FAIL."""
    log = "\n".join(
        [
            _intro(),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
            f"roi.unlocked version={VERSION} day=5 street=ba:street_seventhavenue number=20",
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=false ready=false "
                f"customers=200 revenue=3200 profits=100"
            ),
            f"day.rolled version={VERSION} day=6",
            f"day.rolled version={VERSION} day=7",
        ]
    )
    judged = judge.judge_log(log, day_limit=6, expect_version=VERSION)
    assert judged.status == "pass"
    walked = walk.walk_log(log, expect_version=VERSION)
    assert walked.status == "fail"
    assert walked.reason == "alarm_g5_hold"


def test_chain_ceo_log_tick_warn_then_hr2_pass():
    """Chain: ceo.log → sales → tick warn over 1000 → hr2 pass.

    Winner when topMaxMs is 1005.0: warn, not alarm_tick.
    """
    log = "\n".join([_live_through_office(), _perf(6, "BizTick", 1005.0, 4)])
    judged = judge.judge_log(log, day_limit=6, expect_version=VERSION)
    assert judged.status == "pass"
    walked = walk.walk_log(log, expect_version=VERSION)
    assert walked.status == "pass"
    assert walked.reason == "office_profitable"
    text = "\n".join(walked.lines)
    assert "soak.walk warn=tick day=6 top=BizTick topMaxMs=1005.0 scanN=4" in text
    assert "reason=alarm_tick" not in text


def _needs_held(day: int = 1) -> str:
    return (
        f"needs.held version={VERSION} day={day} energy=50 hunger=100 happiness=100 "
        f"energyOff=false happinessOff=false"
    )


def _staff_held(day: int = 1, employees: int = 0) -> str:
    return (
        f"staff.held version={VERSION} day={day} employees={employees} "
        f"raised=0 aged=0 complaints=0 poach=0 sick=0"
    )


def test_walk_needs_held_does_not_fail_by_default():
    log = "\n".join([_intro(), _needs_held(), _store(1, "ba:street_seventhavenue", 20), _sales()])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_cheat_holds"


def test_walk_staff_held_does_not_fail_by_default():
    log = "\n".join([_live_through_office(), _staff_held(5, 1)])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"


def test_walk_needs_held_fails_with_strict_nocheats():
    log = "\n".join([_intro(), _needs_held()])
    result = walk.walk_log(log, expect_version=VERSION, strict_nocheats=True)
    assert result.status == "fail"
    assert result.reason == "alarm_cheat_holds"


def test_walk_staff_held_fails_with_strict_nocheats():
    log = "\n".join([_live_through_hr2(), _staff_held(5, 1)])
    result = walk.walk_log(log, expect_version=VERSION, strict_nocheats=True)
    assert result.status == "fail"
    assert result.reason == "alarm_cheat_holds"


def test_walk_staff_held_employees_zero_fails_with_strict_nocheats():
    log = "\n".join([_intro(), _staff_held(1, 0)])
    result = walk.walk_log(log, expect_version=VERSION, strict_nocheats=True)
    assert result.status == "fail"
    assert result.reason == "alarm_cheat_holds"


def test_walk_strict_nocheats_clean_boot_still_passes_hr2():
    result = walk.walk_log(_live_through_office(), expect_version=VERSION, strict_nocheats=True)
    assert result.status == "pass"
    assert result.reason == "office_profitable"


def test_walk_strict_nocheats_names_needs_held_when_both_holds_appear():
    log = "\n".join([_intro(), _needs_held(), _staff_held(1, 0)])
    result = walk.walk_log(log, expect_version=VERSION, strict_nocheats=True)
    assert result.status == "fail"
    assert result.reason == "alarm_cheat_holds"
    crash_and_hold = "\n".join(
        [
            _intro(),
            _needs_held(),
            (
                f"crash.caught version={VERSION} where=TimeAdvanceBridge.Paused.1 "
                f"type=NullReferenceException slug=UNHANDLED day=1 payload= trail= message= stack="
            ),
        ]
    )
    winner = walk.walk_log(crash_and_hold, expect_version=VERSION, strict_nocheats=True)
    assert winner.reason == "alarm_crash"


def test_chain_soak_boot_no_cheat_holds(tmp_path: Path):
    """Chain: soak boot → no cheat holds.

    Winner when needs.held and staff.held both appear: needs.held.
    """
    log = "\n".join(
        [
            _intro(),
            _needs_held(),
            _staff_held(1, 0),
            _store(1, "ba:street_seventhavenue", 20),
            _sales(),
        ]
    )
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log + "\n", encoding="utf-8")
    plain = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    walked_plain = walk.walk_log(log, expect_version=VERSION)
    strict = cli.main(
        ["--log", str(log_path), "--expect-version", VERSION, "--strict-nocheats"]
    )
    walked = walk.walk_log(log, expect_version=VERSION, strict_nocheats=True)
    assert walked_plain.reason != "alarm_cheat_holds"
    assert plain != 1 or walked_plain.reason != "alarm_cheat_holds"
    assert walked.status == "fail"
    assert walked.reason == "alarm_cheat_holds"
    assert "soak.walk status=fail reason=alarm_cheat_holds" in "\n".join(walked.lines)
    assert strict == 1


def test_walk_cli_default_does_not_fail_needs_held(tmp_path: Path):
    log = "\n".join([_intro(), _needs_held(), _store(1, "ba:street_seventhavenue", 20), _sales()])
    log_path = tmp_path / "ceo.log"
    log_path.write_text(log + "\n", encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    walked = walk.walk_log(log, expect_version=VERSION)
    assert walked.reason != "alarm_cheat_holds"
    assert code != 1


def test_chain_soak_boot_clean_strict_nocheats_still_walks_hr2(tmp_path: Path):
    """Chain: soak boot → no cheat holds → hr2."""
    log_path = tmp_path / "ceo.log"
    log_path.write_text(_live_through_office() + "\n", encoding="utf-8")
    code = cli.main(
        ["--log", str(log_path), "--expect-version", VERSION, "--strict-nocheats"]
    )
    walked = walk.walk_log(
        _live_through_office(), expect_version=VERSION, strict_nocheats=True
    )
    assert walked.status == "pass"
    assert walked.reason == "office_profitable"
    assert code == 0


def _headhunter(day: int = 27, employee: str = "hh-one", skill: int = 100) -> str:
    return "\n".join(
        [
            (
                f"headhunter.hired version={VERSION} day={day} street=ba:street_firststreet "
                f"number=60 employee={employee} skill={skill} max=2 "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"headhunter.seated version={VERSION} day={day} street=ba:street_firststreet "
                f"number=60 employee={employee} shift=1 item=desk"
            ),
            (
                f"headhunter.bound version={VERSION} day={day} street=ba:street_firststreet "
                f"number=60 employee={employee} plans=plan-a,plan-b replace=true dealbreakers=0"
            ),
        ]
    )


def _audit(day: int, unbound: int) -> str:
    return (
        f"audit.summary version={VERSION} day={day} unconnected=0 emptySlots=0 dry=0 "
        f"mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 "
        f"bareLeases=0 unboundHr={unbound} healed=0"
    )


def _desk_placed(day: int = 27, employee: str = "hr-one") -> str:
    return (
        f"desk.placed version={VERSION} day={day} employee={employee} "
        f"demand=ba:jobdemand_hascomputermonitor item=ba:itemname_computermonitor "
        f"desk=desk street=ba:street_firststreet number=60 price=180 "
        f"call=ItemHelper.InitializeNewInstance+BuildingRegistration.AddItemInstanceToBuilding+"
        f"GameManager.ChangeMoneySafe+ItemInstance.parentId+ItemInstance.stackedItems+"
        f"BuildingRegistration.UpdateEmployeesAssignedWorkStationItems"
    )


def _desk_met(day: int = 27, employee: str = "hr-one") -> str:
    return (
        f"desk.met version={VERSION} day={day} employee={employee} "
        f"demand=ba:jobdemand_hascomputermonitor item=ba:itemname_computermonitor "
        f"desk=desk"
    )


def _live_through_headhunter() -> str:
    return "\n".join(
        [
            _live_through_hr2(),
            _headhunter(),
            _audit(27, 0),
        ]
    )


def _live_through_desk_only() -> str:
    return "\n".join(
        [
            _live_through_headhunter(),
            _desk_placed(),
            _desk_met(),
        ]
    )


def _live_through_desk() -> str:
    return "\n".join(
        [
            _live_through_desk_only(),
            _staff_planned(),
            _insurance_on(),
            _survival_paid(),
        ]
    )


def test_walk_stays_pending_after_hr2_until_headhunter():
    result = walk.walk_log(_live_through_hr2(), expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_headhunter"
    text = "\n".join(result.lines)
    assert "soak.walk step=hr2 status=pass" in text
    assert "soak.walk status=pending reason=waiting_for_headhunter" in text


def test_walk_fails_missing_headhunter_after_hr2_and_campaign_order():
    """Harvest: 1.24.3.47 live soak ordered ba:skill_headhunter on day 17 after hr2, then never hired."""
    log = "\n".join(
        [
            _live_through_hr2(),
            (
                f"agency.ordered version={VERSION} day=27 street=ba:street_firststreet "
                f"number=60 skill=ba:skill_headhunter seat=batch agency=workforce "
                f"price=500 days=1 candidates=1 due=28 hour=8 "
                f"call=GameManager.ChangeMoneySafe transaction=ba:transaction_recruitmentcampaign"
            ),
            "day.rolled version=" + VERSION + " day=40",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "missing_headhunter"
    text = "\n".join(result.lines)
    assert "soak.walk step=hr2 status=pass" in text
    assert "soak.walk status=fail reason=missing_headhunter" in text


def test_walk_headhunter_without_unbound_hr_zero_stays_pending():
    log = "\n".join([_live_through_hr2(), _headhunter(), _audit(27, 1)])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_headhunter"


def test_walk_headhunter_hired_without_bound_stays_pending():
    """Campaign hire at skill 50 is not a supervise bind yet."""
    hired = (
        f"headhunter.hired version={VERSION} day=27 street=ba:street_firststreet "
        f"number=60 employee=hh-one skill=50 max=0 "
        f"call=Helpers.EmployeeHelper.HireCandidate"
    )
    seated = (
        f"headhunter.seated version={VERSION} day=27 street=ba:street_firststreet "
        f"number=60 employee=hh-one shift=1 item=desk"
    )
    log = "\n".join([_live_through_hr2(), hired, seated, _audit(27, 0)])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_headhunter"


def test_walk_stays_pending_after_headhunter_until_desk_placed():
    result = walk.walk_log(_live_through_headhunter(), expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_desk"
    text = "\n".join(result.lines)
    assert "soak.walk step=headhunter status=pass" in text
    assert "soak.walk status=pending reason=waiting_for_desk" in text


def test_walk_stays_pending_after_desk_placed_until_desk_met():
    log = "\n".join([_live_through_headhunter(), _desk_placed()])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_desk"


def test_walk_fails_when_office_phone_demand_repeats_after_desk_placed():
    """Harvest: 1.24.3.48 day 16 bought ba:itemname_officephone, then desk.demand repeated through day 48."""
    log = "\n".join(
        [
            _live_through_headhunter(),
            (
                f"desk.demand version={VERSION} day=16 employee=K7SYJO4S4EWyfcdOl1vQDQ== "
                f"demand=ba:jobdemand_hasofficephone desk=00tpn3Jm0Ui3eKRgUFzalQ=="
            ),
            (
                f"desk.placed version={VERSION} day=16 employee=K7SYJO4S4EWyfcdOl1vQDQ== "
                f"demand=ba:jobdemand_hasofficephone item=ba:itemname_officephone "
                f"desk=00tpn3Jm0Ui3eKRgUFzalQ== street=ba:street_secondstreet number=40 price=130 "
                f"call=ItemHelper.InitializeNewInstance+BuildingRegistration.AddItemInstanceToBuilding+"
                f"GameManager.ChangeMoneySafe+ItemInstance.parentId+ItemInstance.stackedItems+"
                f"BuildingRegistration.UpdateEmployeesAssignedWorkStationItems"
            ),
            (
                f"desk.demand version={VERSION} day=17 employee=K7SYJO4S4EWyfcdOl1vQDQ== "
                f"demand=ba:jobdemand_hasofficephone desk=00tpn3Jm0Ui3eKRgUFzalQ=="
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "desk_unmet"
    text = "\n".join(result.lines)
    assert "soak.walk status=fail reason=desk_unmet" in text


def test_walk_fails_missing_desk_demand_after_headhunter():
    log = "\n".join(
        [
            _live_through_headhunter(),
            (
                f"desk.demand version={VERSION} day=28 employee=hr-one "
                f"demand=ba:jobdemand_hascomputermonitor desk=desk"
            ),
            "day.rolled version=" + VERSION + " day=40",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "missing_desk_demand"


def test_walk_passes_office_profitable_when_no_workstation_demand_rolled():
    log = "\n".join([_live_through_headhunter(), _insurance_on(40), _survival_paid(40), _office_course(40), _office_open(40), "day.rolled version=" + VERSION + " day=40"])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"


def test_walk_live_line_through_desk_placed_passes():
    result = walk.walk_log(_live_through_office(), expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"
    assert result.day == 32
    names = [step.name for step in result.steps if step.status == "pass"]
    assert "hr2" in names
    assert "headhunter" in names
    assert "desk" in names
    text = "\n".join(result.lines)
    assert "soak.walk step=headhunter status=pass" in text
    assert "soak.walk step=desk status=pass" in text
    assert "item=ba:itemname_computermonitor" in text
    assert "soak.walk status=pass reason=office_profitable" in text


def test_chain_hr2_then_headhunter_then_unbound_hr_zero():
    """Chain: hr pair → headhunter → unboundHr=0 → desk.placed."""
    walked = walk.walk_log(_live_through_office(), expect_version=VERSION)
    assert walked.status == "pass"
    assert walked.reason == "office_profitable"
    hr2_at = next(i for i, step in enumerate(walked.steps) if step.name == "hr2")
    hunt_at = next(i for i, step in enumerate(walked.steps) if step.name == "headhunter")
    desk_at = next(i for i, step in enumerate(walked.steps) if step.name == "desk")
    assert hr2_at < hunt_at < desk_at
    assert walked.steps[hunt_at].day == 27
    assert walked.steps[desk_at].detail.startswith("item=ba:itemname_computermonitor")


def test_chain_cli_reads_the_log_and_locks_headhunter(tmp_path: Path):
    """Chain: Walk-Soak reads ceo.log → walk_log → status=pass reason=office_profitable."""
    log_path = tmp_path / "ceo.log"
    log_path.write_text(_live_through_office() + "\n", encoding="utf-8")
    code = cli.main(["--log", str(log_path), "--expect-version", VERSION])
    walked = walk.walk_log(_live_through_office(), expect_version=VERSION)
    assert walked.status == "pass"
    assert walked.reason == "office_profitable"
    assert code == 0


def _staff_planned(day: int = 27) -> str:
    return (
        f"staff.planned version={VERSION} day={day} kind=hr plan=plan-hr-1 "
        f"target=100 replace=true "
        f"call=Buildings.Office.Headquarters.HrManagerPlan.trainingTarget"
    )


def _insurance_on(day: int = 27, tier: str = "bronze") -> str:
    return (
        f"insurance.on version={VERSION} day={day} tier={tier} backups=1 cap=20 "
        f"call=Entities.HealthInsurancePlanOffer.AcceptOffer"
    )


def _survival_paid(day: int = 27, happiness: str = "62") -> str:
    return (
        f"survival.paid version={VERSION} day={day} happiness={happiness} "
        f"sleep=true food=true "
        f"foodCall=ItemHelper.TryToConsume sleepCall=BedController.PerformActivity"
    )


def _live_through_insured() -> str:
    return "\n".join(
        [
            _live_through_desk(),
            _staff_planned(),
            _insurance_on(),
            _survival_paid(),
        ]
    )


def test_walk_stays_pending_after_desk_until_hr_insured():
    result = walk.walk_log(_live_through_desk_only(), expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_hr_insured"


def test_walk_stays_pending_after_insurance_until_office_profitable():
    result = walk.walk_log(_live_through_insured(), expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_office_profitable"
    text = "\n".join(result.lines)
    assert "soak.walk status=pending reason=waiting_for_office_profitable" in text


def test_walk_fails_missing_hr_insured_after_desk():
    log = "\n".join([_live_through_desk_only(), "day.rolled version=" + VERSION + " day=40"])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "missing_hr_insured"


def test_walk_strict_nocheats_still_fails_holds_before_hr_insured():
    log = "\n".join(
        [
            _live_through_insured(),
            f"needs.held version={VERSION} day=28 energy=100 hunger=100 happiness=100",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION, strict_nocheats=True)
    assert result.status == "fail"
    assert result.reason == "alarm_cheat_holds"


def test_walk_live_1_25_1_desk_met_without_survival_is_missing_hr_insured():
    """Harvest: 2026-12-19 new game on 1.25.1. Starter 11th Street 24.

    Desk demands were asked, placed, and met on days 17, 22, and 32.
    insurance.on started day 14. No survival.paid through day 43.
    Walk-Soak scored desk_unmet. Winner: missing_hr_insured.
    """
    log = "\n".join(
        [
            _live_through_headhunter(),
            (
                f"desk.demand version={VERSION} day=17 employee=xqbecK8GJEOqBQiCSMwEfw== "
                f"demand=ba:jobdemand_hasofficephone desk=PRnLIpzAaUKK+xXwU0Umw=="
            ),
            (
                f"desk.placed version={VERSION} day=17 employee=xqbecK8GJEOqBQiCSMwEfw== "
                f"demand=ba:jobdemand_hasofficephone item=ba:itemname_officephone "
                f"desk=PRnLIpzAaUKK+xXwU0Umw== street=ba:street_firststreet number=48 price=130 "
                f"call=ItemHelper.InitializeNewInstance+BuildingRegistration.AddItemInstanceToBuilding+"
                f"GameManager.ChangeMoneySafe+ItemInstance.parentId+ItemInstance.stackedItems+"
                f"BuildingRegistration.UpdateEmployeesAssignedWorkStationItems"
            ),
            (
                f"desk.met version={VERSION} day=17 employee=xqbecK8GJEOqBQiCSMwEfw== "
                f"demand=ba:jobdemand_hasofficephone item=ba:itemname_officephone "
                f"desk=PRnLIpzAaUKK+xXwU0Umw=="
            ),
            _staff_planned(17),
            _insurance_on(17, "silver"),
            "day.rolled version=" + VERSION + " day=40",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "missing_hr_insured"


def _needs_read(day: int, energy: str, hunger: str, happiness: str, energy_off: str, happiness_off: str) -> str:
    return (
        f"needs.read version={VERSION} day={day} energy={energy} hunger={hunger} "
        f"happiness={happiness} energyOff={energy_off} happinessOff={happiness_off}"
    )


def test_walk_live_1_25_1_frozen_needs_without_survival_is_missing_hr_insured():
    """Harvest: 2026-12-19 new game on 1.25.1. Starter 3rd Street 54.

    Day 1 needs.read energy=50 flags false. Day 2 through day 43 froze at
    energy=100 hunger=100 happiness=100 energyOff=true happinessOff=true.
    Desk demands met on days 17 and 32. insurance.on from day 14.
    No needs.held. No survival.paid. Winner: missing_hr_insured.
    """
    log = "\n".join(
        [
            _live_through_headhunter(),
            _needs_read(1, "50", "100", "100", "false", "false"),
            _needs_read(2, "100", "100", "100", "true", "true"),
            (
                f"desk.demand version={VERSION} day=17 employee=NV9W3Gh0W5fphE5RqPQA== "
                f"demand=ba:jobdemand_hasofficephone desk=YDKGhs4HcEWL6ueyuotiTg=="
            ),
            (
                f"desk.placed version={VERSION} day=17 employee=NV9W3Gh0W5fphE5RqPQA== "
                f"demand=ba:jobdemand_hasofficephone item=ba:itemname_officephone "
                f"desk=YDKGhs4HcEWL6ueyuotiTg== street=ba:street_firststreet number=60 price=130 "
                f"call=ItemHelper.InitializeNewInstance+BuildingRegistration.AddItemInstanceToBuilding+"
                f"GameManager.ChangeMoneySafe+ItemInstance.parentId+ItemInstance.stackedItems+"
                f"BuildingRegistration.UpdateEmployeesAssignedWorkStationItems"
            ),
            (
                f"desk.met version={VERSION} day=17 employee=NV9W3Gh0W5fphE5RqPQA== "
                f"demand=ba:jobdemand_hasofficephone item=ba:itemname_officephone "
                f"desk=YDKGhs4HcEWL6ueyuotiTg=="
            ),
            _staff_planned(13),
            _insurance_on(14, "bronze"),
            _insurance_on(14, "silver"),
            (
                f"desk.met version={VERSION} day=32 employee=Z0+ioC+AWkiSAZ3zfShbA== "
                f"demand=ba:jobdemand_hasphone item=ba:itemname_classicphone "
                f"desk=GNMAaIaRnkC6EvAutSbf+w=="
            ),
            _needs_read(43, "100", "100", "100", "true", "true"),
            "day.rolled version=" + VERSION + " day=43",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION, strict_nocheats=True)
    assert result.status == "fail"
    assert result.reason == "missing_hr_insured"
    assert "survival.paid " not in log
    assert "needs.held " not in log
    assert "energyOff=true happinessOff=true" in log


def test_chain_frozen_needs_then_insurance_then_missing_hr_insured():
    """Chain: desk.met → staff.planned → insurance.on → frozen needs.read → missing_hr_insured."""
    log = "\n".join(
        [
            _live_through_desk_only(),
            _staff_planned(17),
            _insurance_on(17, "silver"),
            _needs_read(2, "100", "100", "100", "true", "true"),
            "day.rolled version=" + VERSION + " day=40",
        ]
    )
    walked = walk.walk_log(log, expect_version=VERSION, strict_nocheats=True)
    assert walked.status == "fail"
    assert walked.reason == "missing_hr_insured"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "desk" in names
    assert "insurance" in names
    desk_at = next(i for i, step in enumerate(walked.steps) if step.name == "desk")
    ins_at = next(i for i, step in enumerate(walked.steps) if step.name == "insurance")
    assert desk_at < ins_at


def test_chain_desk_then_staff_plan_then_insurance_then_office_profitable():
    """Chain: desk.met → staff.planned → insurance.on → survival.paid → office diploma → law firm profitable."""
    walked = walk.walk_log(_live_through_office(), expect_version=VERSION)
    assert walked.status == "pass"
    assert walked.reason == "office_profitable"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "desk" in names
    assert "insurance" in names
    assert "office" in names
    desk_at = next(i for i, step in enumerate(walked.steps) if step.name == "desk")
    ins_at = next(i for i, step in enumerate(walked.steps) if step.name == "insurance")
    office_at = next(i for i, step in enumerate(walked.steps) if step.name == "office")
    assert desk_at < ins_at < office_at


def _office_course(day: int = 31) -> str:
    return (
        f"course.taken version={VERSION} day={day} course=office-businesses "
        f"street=ba:street_thirdstreet number=41 call=EducationHelper.Command_CompleteCourse"
    )


def _office_open(day: int = 32) -> str:
    return "\n".join(
        [
            (
                f"building.rented version={VERSION} day={day} street=ba:street_thirdstreet "
                f"number=8 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"layout.loaded version={VERSION} day={day} street=ba:street_thirdstreet "
                f"number=8 type=ba:businesstype_lawfirm layout=LawFirm "
                f"open=8-17 neighborhood=ba:neighborhood_lowermanhattan "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"store.health version={VERSION} place=ba:street_thirdstreet 8 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=12 revenue=1800 profits=410"
            ),
        ]
    )


def _live_through_office() -> str:
    return "\n".join(
        [
            _live_through_insured(),
            _office_course(),
            _office_open(),
            f"day.rolled version={VERSION} day=34",
        ]
    )


def test_walk_stays_pending_after_hr_insured_until_office_profitable():
    result = walk.walk_log(_live_through_insured(), expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_office_profitable"


def test_walk_passes_office_profitable_after_law_firm_ready():
    result = walk.walk_log(_live_through_office(), expect_version=VERSION)
    assert result.status == "pass"
    assert result.reason == "office_profitable"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=office_profitable" in text


def test_walk_fails_missing_office_profitable_after_hr_insured():
    log = "\n".join([_live_through_insured(), "day.rolled version=" + VERSION + " day=40"])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "missing_office_profitable"


def test_walk_stays_pending_when_diploma_lands_before_law_firm_g5():
    log = "\n".join([_live_through_insured(), _office_course()])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_office_profitable"


def test_walk_stays_pending_when_law_firm_g5_lands_before_the_diploma():
    log = "\n".join([_live_through_insured(), _office_open()])
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_office_profitable"


def test_harvest_live_1_25_2_office_fitout_tick_over_2500():
    """Live 1.25.2 day 21: Law Firm fit-out topMaxMs=2714.1 scanN=9.

    Winner: alarm_tick. Office later reached g5, but the tick fail already locked the walk.
    """
    log = "\n".join(
        [
            _alarm_base(),
            _perf(21, "BizTick", 2714.1, 9),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_tick"


def test_harvest_live_1_25_5_office_fitout_tick_over_2500():
    """Live 1.25.5 day 17: Law Firm 4th Avenue 53 fit-out topMaxMs=2870.57 scanN=5.

    Winner: alarm_tick. The office was still g3=false, and the tick fail locked the walk.
    """
    log = "\n".join(
        [
            _alarm_base(),
            _perf(17, "BizTick", 2870.57, 5),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_tick"


def test_harvest_live_1_25_6_run_a_day17_tick_over_2500():
    """Live 1.25.10 Run A day 17: remint topMaxMs=3106.61 scanN=1.

    Winner: alarm_tick. Run A stop is cp_03 mint; the tick fail still locks the walk.
    """
    log = "\n".join(
        [
            _alarm_base(),
            _perf(17, "BizTick", 3106.61, 1),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_tick"


def test_harvest_live_1_25_6_continue_law_firm_closed_day_marketing_fails_unstaffed_mkt():
    """Live 1.25.10 continue day 41: Law Firm 5th Avenue 21 sales=0 marketing=3600.

    Winner: alarm_unstaffed_mkt. This is continue reading after warehouse_rented.
    """
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            (
                f"spend.store version={VERSION} day=41 street=ba:street_fifthavenue "
                f"number=21 kind=cost sales=0 goods=0 wages=0 rent=350 marketing=3600 "
                f"theft=0 license=0 ongoing=3950 profit=-3950 check=-3950 gap=0"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_unstaffed_mkt"


def test_harvest_live_1_25_2_later_gym_sells_without_marketing_hold():
    """Live 1.25.2 day 15: 7th Avenue 20 sold with marketing=0 and no hold.

    5th Avenue 28 last hold was capacity on day 9. Winner: alarm_selling_no_mkt.
    """
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"marketing.started version={VERSION} day=3 street=ba:street_twentyfirststreet "
                f"number=9 type=SmallInternet+MediumInternet dailyCost=350 "
                f"call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet"
            ),
            (
                f"marketing.held version={VERSION} day=9 street=ba:street_fifthavenue "
                f"number=28 reason=capacity"
            ),
            (
                f"store.health version={VERSION} place=ba:street_fifthavenue 28 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=499 revenue=12180.15 profits=12000.53"
            ),
            (
                f"spend.store version={VERSION} day=14 street=ba:street_fifthavenue "
                f"number=28 kind=service sales=12175.6 goods=0 wages=55.7774 rent=124 "
                f"marketing=0 theft=0 license=0 ongoing=179.7774 profit=11995.82 "
                f"check=11995.8226 gap=-0.0026"
            ),
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=260 revenue=9359.84 profits=9099.294"
            ),
            (
                f"spend.store version={VERSION} day=14 street=ba:street_seventhavenue "
                f"number=20 kind=service sales=9359.84 goods=168.8524 wages=56.6938 "
                f"rent=35 marketing=0 theft=0 license=0 ongoing=91.6938 profit=9099.294 "
                f"check=9099.2938 gap=0.0002"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_selling_no_mkt"


def test_harvest_live_1_25_2_1_law_firm_proving_g5_is_not_a_g5_hold():
    """Live 1.25.3 day 25: Broadway Street 21 had g1–g4 and g5=false.

    Profits were -297|-305.4333|499.0811 after one profitable weekday.
    Starter 21st Street 15 stayed g5=true. Winner: waiting, not alarm_g5_hold.
    """
    log = "\n".join(
        [
            _alarm_base(),
            f"roi.unlocked version={VERSION} day=20 street=ba:street_twentyfirststreet number=15",
            (
                f"building.rented version={VERSION} day=20 street=ba:street_broadwaystreet "
                f"number=21 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"layout.loaded version={VERSION} day=20 street=ba:street_broadwaystreet "
                f"number=21 type=ba:businesstype_lawfirm layout=LawFirm "
                f"open=8-17 neighborhood=ba:neighborhood_lowermanhattan "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"store.health version={VERSION} place=ba:street_twentyfirststreet 15 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=290 revenue=7173.25 profits=7092.11|7012.14|6703.909"
            ),
            (
                f"store.health version={VERSION} place=ba:street_broadwaystreet 21 "
                f"g1=true g2=true g3=true g4=true g5=false ready=false "
                f"customers=9 revenue=1233 profits=-297|-305.4333|499.0811"
            ),
            f"day.rolled version={VERSION} day=25",
            f"day.rolled version={VERSION} day=26",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_g5_hold"


def test_walk_allows_same_day_rent_after_roi_unlock():
    log = "\n".join(
        [
            _alarm_base(),
            f"roi.unlocked version={VERSION} day=5 street=ba:street_seventhavenue number=20",
            (
                f"store.health version={VERSION} place=ba:street_seventhavenue 20 "
                f"g1=true g2=true g3=true g4=true g5=false ready=false "
                f"customers=200 revenue=3200 profits=100"
            ),
            f"building.rented version={VERSION} day=5 street=ba:street_fifthavenue number=80 call=Helpers.BuildingHelper.RentBuilding",
            _store(5, "ba:street_fifthavenue", 80),
            f"day.rolled version={VERSION} day=7",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_g5_hold"


def test_chain_law_firm_proving_g5_does_not_fail_the_unlock_hold():
    """Chain: ceo.log → roi.unlocked → law firm g1–g4 → g5 still proving → walk stays clear.

    Winner: the unlocking gym is already g5=true. The new office is not a Store N+1 G5 hold.
    """
    log = "\n".join(
        [
            _intro(),
            _store(1, "ba:street_twentyfirststreet", 15),
            _sales(),
            f"roi.unlocked version={VERSION} day=20 street=ba:street_twentyfirststreet number=15",
            (
                f"store.health version={VERSION} place=ba:street_twentyfirststreet 15 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=290 revenue=7173.25 profits=100"
            ),
            (
                f"layout.loaded version={VERSION} day=20 street=ba:street_broadwaystreet "
                f"number=21 type=ba:businesstype_lawfirm layout=LawFirm "
                f"open=8-17 neighborhood=ba:neighborhood_lowermanhattan "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"store.health version={VERSION} place=ba:street_broadwaystreet 21 "
                f"g1=true g2=true g3=true g4=true g5=false ready=false "
                f"customers=9 revenue=1233 profits=499.0811"
            ),
            f"day.rolled version={VERSION} day=26",
        ]
    )
    judged = judge.judge_log(log, day_limit=6, expect_version=VERSION)
    assert judged.status == "pass"
    walked = walk.walk_log(log, expect_version=VERSION)
    assert walked.reason != "alarm_g5_hold"


def test_harvest_live_1_25_2_law_firm_weekday_loss_never_turns_g5():
    """Live 1.25.2: 2nd Avenue 10 sold, weekday profit about -226 vs rent 1040.

    Weekend profits=-231.3123|-1040|-1040 and g5=false. Winner: waiting_for_office_profitable.
    """
    log = "\n".join(
        [
            _live_through_insured(),
            _office_course(),
            (
                f"building.rented version={VERSION} day=16 street=ba:street_secondavenue "
                f"number=10 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"layout.loaded version={VERSION} day=16 street=ba:street_secondavenue "
                f"number=10 type=ba:businesstype_lawfirm layout=LawFirm "
                f"open=8-17 neighborhood=ba:neighborhood_hellskitchen "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"agency.hired version={VERSION} day=17 street=ba:street_secondavenue "
                f"number=10 skill=ba:skill_lawyer seat=desk@8-17 agency=workforce price=500 "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"store.health version={VERSION} place=ba:street_secondavenue 10 "
                f"g1=true g2=true g3=true g4=true g5=false ready=false "
                f"customers=9 revenue=1233 profits=-226.3982|-231.3123|-1040"
            ),
            f"day.rolled version={VERSION} day=21",
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "pending"
    assert result.reason == "waiting_for_office_profitable"


def test_chain_hr_insured_then_office_diploma_then_law_firm_profitable():
    """Chain: hr_insured → office diploma → law firm open → profitable."""
    walked = walk.walk_log(_live_through_office(), expect_version=VERSION)
    assert walked.status == "pass"
    assert walked.reason == "office_profitable"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "insurance" in names
    assert "office" in names
    ins_at = next(i for i, step in enumerate(walked.steps) if step.name == "insurance")
    office_at = next(i for i, step in enumerate(walked.steps) if step.name == "office")
    assert ins_at < office_at


def _checkpoint_boot(day: int = 19, version: str = VERSION) -> str:
    return "\n".join(
        [
            f"mod.loaded version={version} build=3682",
            (
                f"spend.store version={version} day={day} street=ba:street_seventhavenue "
                f"number=20 kind=service sales=3684.4 goods=0 wages=0 rent=0 marketing=500 "
                f"theft=0 license=0 ongoing=0 profit=900 check=900 gap=0"
            ),
            f"autopilot.day version={version} day={day} ran=true",
            f"day.rolled version={version} day={day}",
        ]
    )


def _warehouse_rented(day: int = 19, size: str = "I1", bays: int = 2, version: str = VERSION) -> str:
    return (
        f"warehouse.rented version={version} day={day} street=ba:street_sixthavenue "
        f"number=12 size={size} bays={bays} call=Helpers.BuildingHelper.RentBuilding"
    )


def test_walk_from_checkpoint_without_until_reason_does_not_force_warehouse_rented():
    log = "\n".join([_checkpoint_boot(), _warehouse_rented()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
    )
    assert result.reason != "warehouse_rented"


def test_harvest_live_1_25_6_checkpoint_walk_day_rolled_before_autopilot_stays_pending():
    """Harvest: 1.25.10 Aldo cp_03 Walk-Soak failed autopilot_absent before autopilot.day."""
    log = "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"needs.read version={VERSION} day=21 energy=93.12 hunger=100 happiness=100 energyOff=false happinessOff=false",
            (
                f"spend.store version={VERSION} day=21 street=ba:street_twentyfirststreet "
                f"number=21 kind=service sales=11432.61 goods=0 wages=52.6927 rent=88 marketing=0 "
                f"theft=0 license=0 ongoing=140.6927 profit=11291.92 check=11291.9173 gap=0.0027"
            ),
            f"day.rolled version={VERSION} day=22",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        require_boot=True,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert result.status == "pending"
    assert result.reason != "autopilot_absent"


def test_walk_from_checkpoint_stays_pending_until_warehouse_rented():
    log = _checkpoint_boot()
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_warehouse_rented"


def test_walk_from_checkpoint_passes_warehouse_rented():
    log = "\n".join([_checkpoint_boot(), _warehouse_rented()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert result.status == "pass"
    assert result.reason == "warehouse_rented"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=warehouse_rented" in text


def test_walk_from_checkpoint_fails_h_series_warehouse():
    log = "\n".join([_checkpoint_boot(), _warehouse_rented(size="H1", bays=1)])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert result.status == "fail"
    assert result.reason == "warehouse_h_series"


def test_chain_checkpoint_load_then_two_bay_warehouse_rent():
    """Chain: cp_03 load → sales → warehouse.rented size=I1 bays=2 → reason=warehouse_rented."""
    walked = walk.walk_log(
        "\n".join([_checkpoint_boot(), _warehouse_rented(size="I1", bays=2)]),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert walked.status == "pass"
    assert walked.reason == "warehouse_rented"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "sales" in names
    assert "warehouse" in names


def test_chain_cli_from_checkpoint_locks_warehouse_rented(tmp_path: Path):
    """Chain: Walk-Soak reads ceo.log → from-checkpoint → status=pass reason=warehouse_rented."""
    log_path = tmp_path / "ceo.log"
    log_path.write_text(
        "\n".join([_checkpoint_boot(), _warehouse_rented()]) + "\n",
        encoding="utf-8",
    )
    code = cli.main(
        [
            "--log",
            str(log_path),
            "--expect-version",
            VERSION,
            "--from-checkpoint",
            "cp_03_hq_office",
            "--until-reason",
            "warehouse_rented",
        ]
    )
    walked = walk.walk_log(
        "\n".join([_checkpoint_boot(), _warehouse_rented()]),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert walked.status == "pass"
    assert walked.reason == "warehouse_rented"
    assert code == 0


def test_harvest_live_1_25_6_checkpoint_day24_walk_stays_pending_before_sales():
    """Harvest: 1.25.10 cp_03 load day 24 Walk-Soak must wait for sales, not fail day-limit 6."""
    log = "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"needs.read version={VERSION} day=24 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_sales"


def test_chain_checkpoint_day24_sales_then_warehouse_rented():
    # Chain: checkpoint load → day past 6 → sales dump → warehouse.rented
    boot = "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"needs.read version={VERSION} day=24 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false",
            (
                f"spend.store version={VERSION} day=24 street=ba:street_seventhavenue "
                f"number=22 kind=service sales=7976.54 goods=0 wages=0 rent=0 marketing=0 "
                f"theft=0 license=0 ongoing=0 profit=7976.54 check=7976.54 gap=0"
            ),
        ]
    )
    waiting = walk.walk_log(
        boot,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert waiting.status == "pending"
    assert waiting.reason == "waiting_for_warehouse_rented"
    walked = walk.walk_log(
        boot + "\n" + _warehouse_rented(day=24, size="I1", bays=2),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert walked.status == "pass"
    assert walked.reason == "warehouse_rented"


def test_harvest_live_1_25_6_checkpoint_warehouse_rent_crash_fails_alarm_crash():
    """Harvest: 1.25.10 cp_03 load day 23 RentBridge.Live NRE before topBar."""
    log = "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"needs.read version={VERSION} day=23 energy=100 hunger=88.99 happiness=100 energyOff=false happinessOff=false",
            (
                f"crash.caught version={VERSION} where=RentBridge.Live.1 "
                f"type=NullReferenceException slug=UNHANDLED day=23 payload=- "
                f"trail=TryAdvanceWarehouseDaytime{{day=23}}>RentBridge.Live.1 "
                f"message=Object_reference_not_set_to_an_instance_of_an_object"
            ),
            f"warehouse.missed version={VERSION} day=23 reason=rent",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_crash"
    text = "\n".join(result.lines)
    assert "soak.walk status=fail reason=alarm_crash" in text


def test_harvest_live_1_25_6_checkpoint_load_day_wall_does_not_fail_slow_clock():
    """Harvest: 1.25.10 cp_03 load-day skipActive=15.84 must not fail Walk-Soak slow_clock."""
    log = "\n".join(
        [
            "mod.loaded version=1.25.10 build=3682",
            "needs.read version=1.25.10 day=24 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false",
            "time.advanced version=1.25.10 day=24 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            (
                "spend.store version=1.25.10 day=24 street=ba:street_tenthavenue "
                "number=12 kind=service sales=11148.57 goods=0 wages=0 rent=0 marketing=0 "
                "theft=0 license=0 ongoing=0 profit=11148.57 check=11148.57 gap=0"
            ),
            (
                "perf.summary day=24 skipActive=15.84 skipHeld=90.45 toggles=1 hitches=413 "
                "top=BizTick topMaxMs=1442.03 fastMs=37734.75 fastN=131 bizMs=1686.72 bizN=5 "
                "rollMs=903.07 rollN=1 panelMs=2.92 panelN=1 introMs=36734.84 introN=212 "
                "scanMs=36546.6 scanN=220"
            ),
            "perf.summary day=25 skipActive=12.36 skipHeld=0 toggles=0 hitches=254 top=BizTick topMaxMs=1937.44",
            "perf.summary day=26 skipActive=12.96 skipHeld=0 toggles=0 hitches=254 top=BizTick topMaxMs=1186.54",
            _warehouse_rented(day=24, size="I1", bays=2, version="1.25.10"),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version="1.25.10",
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert result.status == "pass"
    assert result.reason == "warehouse_rented"
    samples = judge.day2_plus_wall_samples(judge.parse_log(log), from_checkpoint=True)
    assert samples == [12.36, 12.96]


def test_chain_checkpoint_day24_sales_wall_then_warehouse_rented():
    # Chain: checkpoint load → sales dump → post-load wall samples → warehouse.rented
    log = "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"run.manifest version={VERSION} dirty=false checkpoint=cp_03_hq_office loadDay=24",
            f"needs.read version={VERSION} day=24 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false",
            f"time.advanced version={VERSION} day=24 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            (
                f"spend.store version={VERSION} day=24 street=ba:street_seventhavenue "
                f"number=22 kind=service sales=7976.54 goods=0 wages=0 rent=0 marketing=0 "
                f"theft=0 license=0 ongoing=0 profit=7976.54 check=7976.54 gap=0"
            ),
            (
                "perf.summary day=24 skipActive=15.84 skipHeld=90.45 toggles=1 hitches=413 "
                "top=BizTick topMaxMs=1442.03"
            ),
            "perf.summary day=25 skipActive=12.36 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=26 skipActive=12.96 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=27 skipActive=10.53 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=28 skipActive=12.10 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=29 skipActive=12.20 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=30 skipActive=12.30 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            _warehouse_rented(day=24, size="I1", bays=2),
        ]
    )
    samples = judge.day2_plus_wall_samples(judge.parse_log(log), from_checkpoint=True)
    assert samples == [12.36, 12.96, 10.53, 12.10, 12.20, 12.30]
    wall = judge.wall_check(judge.parse_log(log), from_checkpoint=True)
    assert wall.status == "pass"
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_rented",
    )
    assert result.status == "pass"
    assert result.reason == "warehouse_rented"


def _warehouse_fitted(
    day: int = 19,
    size: str = "I1",
    design: str = "Industrial",
    pallets: int = 42,
    version: str = VERSION,
) -> str:
    return (
        f"warehouse.fitted version={version} day={day} street=ba:street_sixthavenue "
        f"number=12 size={size} design={design} pallets={pallets} "
        f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
    )


def test_walk_from_checkpoint_stays_pending_until_warehouse_fitted():
    log = "\n".join([_checkpoint_boot(), _warehouse_rented()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_fitted",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_warehouse_fitted"


def test_walk_from_checkpoint_does_not_pass_warehouse_fitted_on_rent_alone():
    log = "\n".join([_checkpoint_boot(), _warehouse_rented()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_fitted",
    )
    assert result.reason != "warehouse_rented"
    assert result.reason != "office_profitable"


def test_walk_from_checkpoint_passes_warehouse_fitted():
    log = "\n".join([_checkpoint_boot(), _warehouse_rented(), _warehouse_fitted()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_fitted",
    )
    assert result.status == "pass"
    assert result.reason == "warehouse_fitted"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=warehouse_fitted" in text


def test_walk_from_checkpoint_fails_short_pallet_count():
    log = "\n".join(
        [_checkpoint_boot(), _warehouse_rented(), _warehouse_fitted(pallets=12)]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_fitted",
    )
    assert result.status == "fail"
    assert result.reason == "warehouse_pallets"


def test_chain_checkpoint_load_then_industrial_warehouse_fit():
    """Chain: cp_03 load → sales → warehouse.rented size=I1 bays=2 → warehouse.fitted Industrial pallets=42 → reason=warehouse_fitted."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(size="I1", bays=2),
                _warehouse_fitted(size="I1", design="Industrial", pallets=42),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_fitted",
    )
    assert walked.status == "pass"
    assert walked.reason == "warehouse_fitted"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "sales" in names
    assert "warehouse" in names
    assert "warehouse_fit" in names


def test_chain_checkpoint_load_then_i3_industrial_warehouse_fit():
    """Chain: cp_03 load → sales → warehouse.rented size=I3 bays=2 → warehouse.fitted Industrial pallets=39 → reason=warehouse_fitted."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(size="I3", bays=2),
                _warehouse_fitted(size="I3", design="Industrial", pallets=39),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="warehouse_fitted",
    )
    assert walked.status == "pass"
    assert walked.reason == "warehouse_fitted"


def _slot_filled(
    day: int = 20,
    warehouse: str = "ba:street_sixthavenue 12",
    slot: int = 1,
) -> str:
    return (
        f"slot.filled version={VERSION} day={day} warehouse={warehouse} "
        f"slot={slot} order=Buildings.ContractVehicleForSale.Order "
        f"assign=Entities.VehicleSlot.AssignVehicle driver="
    )


def test_walk_from_checkpoint_stays_pending_until_wh_ready():
    log = "\n".join(
        [_checkpoint_boot(), _warehouse_rented(), _warehouse_fitted()]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_ready",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_wh_ready"


def test_walk_from_checkpoint_does_not_pass_wh_ready_on_fit_alone():
    log = "\n".join(
        [_checkpoint_boot(), _warehouse_rented(), _warehouse_fitted()]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_ready",
    )
    assert result.reason != "warehouse_fitted"
    assert result.reason != "warehouse_rented"


def test_walk_from_checkpoint_passes_wh_ready_after_slot_filled():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_ready",
    )
    assert result.status == "pass"
    assert result.reason == "wh_ready"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=wh_ready" in text


def test_walk_from_checkpoint_does_not_pass_wh_ready_on_bought_zero():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            f"slot.summary version={VERSION} day=20 bought=0",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_ready",
    )
    assert result.status != "pass"
    assert result.reason != "wh_ready"


def test_chain_checkpoint_load_then_live_slot_fill():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → reason=wh_ready."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(size="I1", bays=2),
                _warehouse_fitted(size="I1", design="Industrial", pallets=42),
                _slot_filled(warehouse="ba:street_sixthavenue 12", slot=1),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_ready",
    )
    assert walked.status == "pass"
    assert walked.reason == "wh_ready"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "sales" in names
    assert "warehouse" in names
    assert "warehouse_fit" in names
    assert "slot_fill" in names


def test_chain_checkpoint_load_i3_fit_then_live_slot_fill():
    """Chain: cp_03 load → sales → warehouse.rented I3 → warehouse.fitted pallets=39 → slot.filled → reason=wh_ready."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(size="I3", bays=2),
                _warehouse_fitted(size="I3", design="Industrial", pallets=39),
                _slot_filled(warehouse="ba:street_sixthavenue 12", slot=1),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_ready",
    )
    assert walked.status == "pass"
    assert walked.reason == "wh_ready"


def test_harvest_live_1_25_7_fitted_then_bought_zero_is_not_wh_ready():
    """Harvest: 1.25.10 day-20 slot.summary bought=0 after Industrial fit is not wh_ready."""
    log = "\n".join(
        [
            _checkpoint_boot(),
            (
                f"warehouse.rented version={VERSION} day=19 "
                "street=ba:street_twentythirdstreet number=11 size=I1 bays=2 "
                "call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"warehouse.fitted version={VERSION} day=19 "
                "street=ba:street_twentythirdstreet number=11 size=I1 "
                "design=Industrial pallets=42 "
                "call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            f"slot.summary version={VERSION} day=20 bought=0",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_ready",
    )
    assert result.status != "pass"
    assert result.reason != "wh_ready"


def _driver_seated(
    day: int = 20,
    warehouse: str = "ba:street_sixthavenue 12",
    slot: int = 1,
    driver: str = "drv-1",
    skill: int = 50,
    vehicle: str = "ba:vehicletype_mersaididash",
) -> str:
    return (
        f"driver.seated version={VERSION} day={day} warehouse={warehouse} "
        f"slot={slot} driver={driver} skill={skill} vehicle={vehicle} "
        f"call=Entities.VehicleSlot.employeeDriverId"
    )


def test_walk_from_checkpoint_stays_pending_until_wh_driven():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_driven",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_wh_driven"


def test_walk_from_checkpoint_does_not_pass_wh_driven_on_empty_driver():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_driven",
    )
    assert result.status != "pass"
    assert result.reason != "wh_driven"


def test_walk_from_checkpoint_passes_wh_driven_after_driver_seated():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_driven",
    )
    assert result.status == "pass"
    assert result.reason == "wh_driven"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=wh_driven" in text


def test_chain_checkpoint_load_then_driver_skill_tier_and_seat():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → reason=wh_driven."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(),
                _warehouse_fitted(),
                _slot_filled(),
                _driver_seated(skill=50, vehicle="ba:vehicletype_mersaididash"),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_driven",
    )
    assert walked.status == "pass"
    assert walked.reason == "wh_driven"


def _pa_seated(
    day: int = 20,
    employee: str = "pa-1",
    skill: int = 22,
) -> str:
    return (
        f"pa.seated version={VERSION} day={day} street=ba:street_thirdavenue "
        f"number=12 employee={employee} skill={skill} shift=1 item=desk-1"
    )


def _importer_bound(
    day: int = 20,
    employee: str = "pa-1",
    street: str = "ba:street_pier",
    number: int = 1,
) -> str:
    return (
        f"importer.bound version={VERSION} day={day} street={street} "
        f"number={number} employee={employee} hq=ba:street_thirdavenue 12 "
        f"call=Entities.ImportPartnership"
    )


def test_walk_from_checkpoint_stays_pending_until_pa_bound():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="pa_bound",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_pa_bound"


def test_walk_from_checkpoint_does_not_pass_pa_bound_on_empty_employee():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(employee=""),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="pa_bound",
    )
    assert result.status != "pass"
    assert result.reason != "pa_bound"


def _pa_ready(day: int = 20, bound: int = 1) -> str:
    return (
        f"pa.ready version={VERSION} day={day} street=ba:street_thirdavenue "
        f"number=12 bound={bound}"
    )


def _pa_missed(day: int = 25, employee: str = "pa-3") -> str:
    return (
        f"pa.missed version={VERSION} day={day} street=ba:street_thirdavenue "
        f"number=12 employee={employee} reason=shift=0"
    )


def test_walk_from_checkpoint_stays_pending_after_the_first_importer_bind():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="pa_bound",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_pa_bound"


def test_walk_from_checkpoint_fails_pa_bound_when_a_later_pa_misses_the_seat():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_missed(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="pa_bound",
    )
    assert result.status == "fail"
    assert result.reason == "pa_unseated"


def test_walk_from_checkpoint_passes_pa_bound_after_importer_bind():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="pa_bound",
    )
    assert result.status == "pass"
    assert result.reason == "pa_bound"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=pa_bound" in text


def test_chain_checkpoint_load_then_purchasing_agent_seat_and_importer_bind():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → reason=pa_bound."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(),
                _warehouse_fitted(),
                _slot_filled(),
                _driver_seated(skill=50, vehicle="ba:vehicletype_mersaididash"),
                _pa_seated(),
                _importer_bound(),
                _pa_ready(),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="pa_bound",
    )
    assert walked.status == "pass"
    assert walked.reason == "pa_bound"


def _lm_seated(
    day: int = 28,
    employee: str = "lm-1",
) -> str:
    return (
        f"lm.seated version={VERSION} day={day} street=ba:street_thirdavenue "
        f"number=12 employee={employee} shift=1 item=desk-1"
    )


def _warehouse_bound(
    day: int = 28,
    employee: str = "lm-1",
    street: str = "ba:street_twentythirdstreet",
    number: int = 11,
) -> str:
    return (
        f"warehouse.bound version={VERSION} day={day} street={street} "
        f"number={number} employee={employee} hq=ba:street_thirdavenue 12 "
        f"create=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.AddPlan "
        f"assign=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.ChangeLogisticsManager "
        f"bind=Buildings.Office.Headquarters.LogisticsManagerPlan.targetAddress"
    )


def _lm_ready(day: int = 28, bound: int = 1) -> str:
    return (
        f"lm.ready version={VERSION} day={day} street=ba:street_thirdavenue "
        f"number=12 bound={bound}"
    )


def _lm_missed(day: int = 29, employee: str = "lm-2") -> str:
    return (
        f"lm.missed version={VERSION} day={day} street=ba:street_thirdavenue "
        f"number=12 employee={employee} reason=shift=0"
    )


def test_walk_from_checkpoint_stays_pending_until_lm_bound():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="lm_bound",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_lm_bound"


def test_walk_from_checkpoint_does_not_pass_lm_bound_on_empty_employee():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(employee=""),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="lm_bound",
    )
    assert result.status != "pass"
    assert result.reason != "lm_bound"


def test_walk_from_checkpoint_stays_pending_after_the_first_warehouse_bind():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="lm_bound",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_lm_bound"


def test_walk_from_checkpoint_fails_lm_bound_when_a_later_lm_misses_the_seat():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
            _lm_missed(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="lm_bound",
    )
    assert result.status == "fail"
    assert result.reason == "lm_unseated"


def test_walk_from_checkpoint_does_not_pass_lm_bound_when_assign_is_add_destination():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            (
                f"warehouse.bound version={VERSION} day=28 street=ba:street_twentythirdstreet "
                f"number=11 employee=lm-1 hq=ba:street_thirdavenue 12 "
                f"create=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.AddPlan "
                f"assign=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination "
                f"bind=Buildings.Office.Headquarters.LogisticsManagerPlan.targetAddress"
            ),
            _lm_ready(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="lm_bound",
    )
    assert result.status != "pass"
    assert result.reason != "lm_bound"


def test_walk_from_checkpoint_passes_lm_bound_after_plan_assign():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
            _lm_ready(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="lm_bound",
    )
    assert result.status == "pass"
    assert result.reason == "lm_bound"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=lm_bound" in text


def test_chain_checkpoint_load_then_logistics_manager_seat_and_plan_assign():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → reason=lm_bound."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(),
                _warehouse_fitted(),
                _slot_filled(),
                _driver_seated(skill=50, vehicle="ba:vehicletype_mersaididash"),
                _pa_seated(),
                _importer_bound(),
                _pa_ready(),
                _lm_seated(),
                _warehouse_bound(),
                _lm_ready(),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="lm_bound",
    )
    assert walked.status == "pass"
    assert walked.reason == "lm_bound"


def _import_delivered(
    day: int = 22,
    warehouse: str = "23rd Street 11",
    amount: int = 50,
) -> str:
    return (
        f"import.delivered version={VERSION} day={day} warehouse={warehouse} "
        f"amount={amount} call=Entities.ImportPartnership.DoDeliveries"
    )


def test_walk_from_checkpoint_stays_pending_until_import_delivered():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
            _lm_ready(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="import_delivered",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_import_delivered"


def test_walk_from_checkpoint_passes_import_delivered_after_monday_stock():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
            _lm_ready(),
            _import_delivered(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="import_delivered",
    )
    assert result.status == "pass"
    assert result.reason == "import_delivered"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=import_delivered" in text


def test_chain_checkpoint_load_then_restock_then_import_delivered():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → reason=import_delivered."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(),
                _warehouse_fitted(),
                _slot_filled(),
                _driver_seated(skill=50, vehicle="ba:vehicletype_mersaididash"),
                _pa_seated(),
                _importer_bound(),
                _pa_ready(),
                _lm_seated(),
                _warehouse_bound(),
                _lm_ready(),
                _import_delivered(),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="import_delivered",
    )
    assert walked.status == "pass"
    assert walked.reason == "import_delivered"


def test_walk_from_checkpoint_does_not_pass_import_delivered_on_zero_amount():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
            _lm_ready(),
            _import_delivered(amount=0),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="import_delivered",
    )
    assert result.status != "pass"
    assert result.reason != "import_delivered"


def test_chain_checkpoint_load_does_not_pass_lm_bound_before_pa_ready():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → lm.seated → warehouse.bound → lm.ready stays pending until pa.ready."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(),
                _warehouse_fitted(),
                _slot_filled(),
                _driver_seated(skill=50, vehicle="ba:vehicletype_mersaididash"),
                _pa_seated(),
                _importer_bound(),
                _lm_seated(),
                _warehouse_bound(),
                _lm_ready(),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="lm_bound",
    )
    assert walked.status == "pending"
    assert walked.reason == "waiting_for_lm_bound"


def _store_connected(
    day: int = 30,
    store: str = "ba:street_fifthavenue 36",
    warehouse: str = "23rd Street 11",
    item: str = "ba:itemname_cheapgift",
    drop: str = "Entities.DeliveryContract.Remove",
    target: int = 33,
) -> str:
    return (
        f"store.connected version={VERSION} day={day} store={store} "
        f"warehouse={warehouse} item={item} "
        f"add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination "
        f"drop={drop} target={target}"
    )


def _warehouse_supplied(
    day: int = 30,
    warehouse: str = "23rd Street 11",
    stores: int = 1,
) -> str:
    return (
        f"warehouse.supplied version={VERSION} day={day} warehouse={warehouse} "
        f"stores={stores} call=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination"
    )


def test_walk_from_checkpoint_stays_pending_until_wh_supplied():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
            _lm_ready(),
            _import_delivered(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_supplied",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_wh_supplied"


def test_walk_from_checkpoint_passes_wh_supplied_after_live_connect():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
            _lm_ready(),
            _import_delivered(),
            _store_connected(),
            _warehouse_supplied(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_supplied",
    )
    assert result.status == "pass"
    assert result.reason == "wh_supplied"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=wh_supplied" in text


def test_chain_checkpoint_load_then_import_delivered_then_wh_supplied():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → reason=wh_supplied."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(),
                _warehouse_fitted(),
                _slot_filled(),
                _driver_seated(skill=50, vehicle="ba:vehicletype_mersaididash"),
                _pa_seated(),
                _importer_bound(),
                _pa_ready(),
                _lm_seated(),
                _warehouse_bound(),
                _lm_ready(),
                _import_delivered(),
                _store_connected(),
                _warehouse_supplied(),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_supplied",
    )
    assert walked.status == "pass"
    assert walked.reason == "wh_supplied"


def test_walk_from_checkpoint_does_not_pass_wh_supplied_until_the_wholesaler_drops():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
            _lm_ready(),
            _import_delivered(),
            _store_connected(drop=""),
            _warehouse_supplied(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_supplied",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_wh_supplied"


def test_walk_from_checkpoint_does_not_pass_wh_supplied_on_zero_stores():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _slot_filled(),
            _driver_seated(),
            _pa_seated(),
            _importer_bound(),
            _pa_ready(),
            _lm_seated(),
            _warehouse_bound(),
            _lm_ready(),
            _import_delivered(),
            _store_connected(),
            _warehouse_supplied(stores=0),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_supplied",
    )
    assert result.status != "pass"
    assert result.reason != "wh_supplied"


def test_chain_checkpoint_load_does_not_pass_wh_supplied_before_import_delivered():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → store.connected stays pending until import.delivered."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(),
                _warehouse_rented(),
                _warehouse_fitted(),
                _slot_filled(),
                _driver_seated(),
                _pa_seated(),
                _importer_bound(),
                _pa_ready(),
                _lm_seated(),
                _warehouse_bound(),
                _lm_ready(),
                _store_connected(),
                _warehouse_supplied(),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_supplied",
    )
    assert walked.status == "pending"
    assert walked.reason == "waiting_for_wh_supplied"


def test_harvest_live_1_25_13_day20_tick_over_2500():
    """Live 1.25.13 cp_03 day 20: BizTick topMaxMs=2711.34 scanN=2.

    Winner: alarm_tick. Sales already passed; the tick fail locked the walk before wh_supplied.
    perf.biztick named Roll at 639.4 ms with worst tick total 1404.45 ms.
    """
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _perf(20, "BizTick", 2711.34, 2),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_supplied",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_tick"


def _hub_rented(day: int = 31, size: str = "H1", bays: int = 1) -> str:
    return (
        f"warehouse.rented version={VERSION} day={day} street=ba:street_fifthavenue "
        f"number=8 size={size} bays={bays} call=Helpers.BuildingHelper.RentBuilding"
    )


def _hub_fitted(day: int = 31, size: str = "H1", pallets: int = 24) -> str:
    return (
        f"warehouse.fitted version={VERSION} day={day} street=ba:street_fifthavenue "
        f"number=8 size={size} design=Industrial pallets={pallets} "
        f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
    )


def _hub_connected(day: int = 32) -> str:
    return _store_connected(
        day=day,
        store="ba:street_thirdstreet 54",
        warehouse="ba:street_fifthavenue 8",
        item="ba:itemname_sodacan",
    )


def _health_ok(day: int) -> str:
    return (
        f"health.check version={VERSION} day={day} emptySlots=0 drinkDry=0 "
        f"salesZero=0 marketingMiss=0 status=pass reason=ok"
    )


def _hub_held() -> list[str]:
    return [
        _hub_rented(),
        _hub_fitted(),
        _hub_connected(),
        _audit(33, 0),
        _health_ok(33),
        _audit(34, 0),
        _health_ok(34),
        _audit(35, 0),
        _health_ok(35),
    ]


def _supplied_ladder() -> list[str]:
    return [
        _checkpoint_boot(),
        _warehouse_rented(),
        _warehouse_fitted(),
        _slot_filled(),
        _driver_seated(),
        _pa_seated(),
        _importer_bound(),
        _pa_ready(),
        _lm_seated(),
        _warehouse_bound(),
        _lm_ready(),
        _import_delivered(),
        _store_connected(),
        _warehouse_supplied(),
    ]


def test_walk_from_checkpoint_stays_pending_until_hub_typed():
    result = walk.walk_log(
        "\n".join(_supplied_ladder()),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_hub_typed"


def test_walk_from_checkpoint_passes_hub_typed_after_gym_hub_connect():
    log = "\n".join(_supplied_ladder() + _hub_held())
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "pass"
    assert result.reason == "hub_typed"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=hub_typed" in text


def test_walk_from_checkpoint_does_not_fail_h_series_after_the_two_bay_import_hub():
    log = "\n".join(_supplied_ladder() + [_hub_rented(), _hub_fitted()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.reason != "warehouse_h_series"
    assert result.status == "pending"
    assert result.reason == "waiting_for_hub_typed"


def test_chain_checkpoint_load_then_wh_supplied_then_hub_typed():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → reason=hub_typed."""
    walked = walk.walk_log(
        "\n".join(_supplied_ladder() + _hub_held()),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert walked.status == "pass"
    assert walked.reason == "hub_typed"


def test_walk_from_checkpoint_does_not_pass_hub_typed_before_wh_supplied():
    log = "\n".join(
        [
            _checkpoint_boot(),
            _warehouse_rented(),
            _warehouse_fitted(),
            _hub_rented(),
            _hub_fitted(),
            _hub_connected(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status != "pass"
    assert result.reason != "hub_typed"


def test_harvest_live_1_25_14_day33_empty_slots_after_upgrade():
    """Live 1.25.14 cp_03 day 33: vehicle.upgraded sold both Dashes, then emptySlots=2.

    Winner: alarm_empty_slots. hub_typed on day 32 is not a pass after the import trucks vanish.
    """
    log = "\n".join(
        _supplied_ladder()
        + [
            _hub_rented(),
            _hub_fitted(),
            _hub_connected(),
            f"vehicle.upgraded version={VERSION} day=33 warehouse=ba:street_twentythirdstreet 11 "
            f"slot=1 from=ba:vehicletype_mersaididash to=ba:vehicletype_deliverytruck skill=76 "
            f"sell=Helpers.VehicleHelper.Delete order=Buildings.ContractVehicleForSale.Order",
            f"audit.summary version={VERSION} day=33 unconnected=0 emptySlots=2 dry=1 "
            f"mixed=0 unstaffed=0 missingPlans=1 cashBelowReserve=0 pinMismatch=0 "
            f"bareLeases=0 unboundHr=0 healed=0",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_empty_slots"


def _hub_fill_after_empty() -> list[str]:
    return [
        _hub_rented(day=30),
        (
            f"health.check version={VERSION} day=30 emptySlots=1 drinkDry=0 "
            f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
        ),
        _hub_fitted(day=31),
        (
            f"health.check version={VERSION} day=32 emptySlots=1 drinkDry=0 "
            f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
        ),
        _hub_connected(day=32),
        (
            f"slot.filled version={VERSION} day=32 warehouse=Gym Hub 8 12th Street, Lower Manhattan "
            f"slot=1 order=Buildings.ContractVehicleForSale.Order "
            f"assign=Entities.VehicleSlot.AssignVehicle driver=gym-hub-driver"
        ),
        _health_ok(32),
        _audit(33, 0),
        _health_ok(33),
        _audit(34, 0),
        _health_ok(34),
    ]


def test_harvest_live_1_25_15_2_watch_stays_pending_while_hub_awaits_driver():
    """Live 1.25.15.2 Barbara McPeak cp_03: H1 rented day 30, emptySlots=1 until the driver is due.

    Winner while the hub is still waiting to fill: waiting_for_hub_typed, not alarm_empty_slots.
    routes.written day=36 is the delivery day and is not the soak clock.
    """
    log = "\n".join(
        _supplied_ladder()
        + [
            _hub_rented(day=30),
            (
                f"health.check version={VERSION} day=30 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            _hub_fitted(day=31),
            (
                f"routes.written version={VERSION} routes=11 warehouses=0 "
                f"warehouse=ba:street_firststreet 37 destination=ba:street_thirdstreet 60 "
                f"item=ba:itemname_sodacan day=36"
            ),
            f"day.rolled version={VERSION} day=31",
            (
                f"health.check version={VERSION} day=31 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_hub_typed"


def test_harvest_live_1_25_15_1_hub_fill_clears_empty_slots():
    """Live 1.25.15.1 Barbara McPeak cp_03: H1 rent left emptySlots=1 until the driver seated.

    Winner after slot.filled and health.check emptySlots=0: hub_typed, not alarm_empty_slots.
    """
    result = walk.walk_log(
        "\n".join(_supplied_ladder() + _hub_fill_after_empty()),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "pass"
    assert result.reason == "hub_typed"


def test_walk_from_checkpoint_still_alarms_when_hub_slot_stays_empty():
    log = "\n".join(
        _supplied_ladder()
        + [
            _hub_rented(day=30),
            (
                f"health.check version={VERSION} day=30 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            _hub_fitted(day=31),
            _hub_connected(day=32),
            _audit(35, 0),
            (
                f"health.check version={VERSION} day=35 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            _audit(36, 0),
            (
                f"health.check version={VERSION} day=36 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_empty_slots"


def test_chain_checkpoint_hub_empty_then_filled_then_hub_typed():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → health.check emptySlots=1 → hub.fitted → slot.filled typed hub → health.check emptySlots=0 → hold 3 days → reason=hub_typed."""
    walked = walk.walk_log(
        "\n".join(_supplied_ladder() + _hub_fill_after_empty()),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert walked.status == "pass"
    assert walked.reason == "hub_typed"


def test_harvest_live_1_25_15_2_day36_drink_dry_after_partial_wholesaler_drop():
    """Live 1.25.15.2 Barbara McPeak cp_03: 10th Ave energy fridge 74 vs daily 134, then 60 3rd soda after=0.

    Winner: alarm_drink_dry. Hub fill clearing emptySlots does not clear a dry fridge after supply.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_fill_after_empty()
        + [
            (
                f"health.check version={VERSION} day=30 emptySlots=1 drinkDry=1 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            (
                f"goods.missed version={VERSION} day=36 street=ba:street_thirdstreet number=60 "
                f"item=ba:itemname_sodacan need=210 before=0 after=0 delta=0"
            ),
            (
                f"health.check version={VERSION} day=36 emptySlots=0 drinkDry=1 "
                f"salesZero=0 marketingMiss=0 status=fail reason=drink_dry"
            ),
            _health_ok(37),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_drink_dry"


def test_walk_goods_missed_with_stock_left_is_not_drink_dry():
    log = "\n".join(
        _supplied_ladder()
        + _hub_fill_after_empty()
        + [
            (
                f"goods.missed version={VERSION} day=32 street=ba:street_fifthavenue number=23 "
                f"item=ba:itemname_energydrink need=31 before=209 after=189 delta=-20"
            ),
            _health_ok(32),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "pass"
    assert result.reason == "hub_typed"


def test_harvest_live_1_25_15_3_day36_energy_dry_after_one_day_fridge_drop():
    """Live 1.25.15.3 Barbara McPeak cp_03: 60 3rd energy fridge 126 vs daily 80 dropped, then after=0.

    Winner: alarm_drink_dry. A one-day fridge is not enough cover for the hub handover.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_fill_after_empty()
        + [
            (
                f"store.connected version={VERSION} day=30 store=ba:street_thirdstreet 60 "
                f"warehouse=Import Hub 12 5th Street, Murray Hill item=ba:itemname_energydrink "
                f"add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination "
                f"drop=Entities.DeliveryContract.Remove target=644"
            ),
            (
                f"goods.missed version={VERSION} day=36 street=ba:street_thirdstreet number=60 "
                f"item=ba:itemname_energydrink need=348 before=48 after=0 delta=-48"
            ),
            (
                f"health.check version={VERSION} day=36 emptySlots=0 drinkDry=1 "
                f"salesZero=0 marketingMiss=0 status=fail reason=drink_dry"
            ),
            _health_ok(36),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_drink_dry"


def test_harvest_live_1_25_15_1_day36_drink_dry_after_soda_rebalance():
    """Live 1.25.15.1 Barbara McPeak cp_03 day 36: soda moved to Gym Hub, then drinkDry=1.

    Winner: alarm_drink_dry. A later health.check pass does not clear a dry fridge after supply.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_fill_after_empty()
        + [
            (
                f"health.check version={VERSION} day=36 emptySlots=0 drinkDry=1 "
                f"salesZero=0 marketingMiss=0 status=fail reason=drink_dry"
            ),
            _health_ok(36),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_drink_dry"


def _cp02_office_remint_log() -> str:
    return "\n".join(
        [
            f"mod.loaded version={VERSION} build=3682",
            f"TIMELINE_FORK version={VERSION} fromDay=43 toDay=15",
            (
                f"spend.store version={VERSION} day=15 street=ba:street_fifthavenue "
                f"number=23 kind=service sales=12962.78 goods=0 wages=0 rent=179 marketing=0 "
                f"theft=0 license=0 ongoing=179 profit=12722 check=12722 gap=0"
            ),
            (
                f"store.named version={VERSION} day=15 street=ba:street_thirdstreet "
                f"number=60 name=Gym_60_3rd_Street,_Garment_District"
            ),
            (
                f"store.named version={VERSION} day=15 street=ba:street_fifthavenue "
                f"number=23 name=Gym_23_5th_Avenue,_Murray_Hill"
            ),
            (
                f"store.named version={VERSION} day=15 street=ba:street_secondstreet "
                f"number=40 name=Headquarters_40_2nd_Street,_Garment_District"
            ),
            (
                f"store.named version={VERSION} day=15 street=ba:street_tenthavenue "
                f"number=2 name=Gym_2_10th_Avenue,_Industry_City"
            ),
            (
                f"hr.kept version={VERSION} day=15 street=ba:street_secondstreet "
                f"number=40 employee=hr-kept item=desk"
            ),
            (
                f"insurance.on version={VERSION} day=15 tier=silver backups=1 cap=20 "
                f"call=Entities.HealthInsurancePlanOffer.AcceptOffer"
            ),
            (
                f"survival.paid version={VERSION} day=15 happiness=100 sleep=true food=true "
                f"foodCall=ItemHelper.TryToConsume sleepCall=BedController.PerformActivity "
                f"happinessCall=Helpers.HappinessHelper.AddModifier"
            ),
            f"autopilot.day version={VERSION} day=16 ran=true",
            (
                f"hr.hired version={VERSION} day=16 street=ba:street_secondstreet "
                f"number=40 employee=hr-new skill=48 max=20 "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"headhunter.hired version={VERSION} day=17 street=ba:street_secondstreet "
                f"number=40 employee=hh-one skill=50 max=0 "
                f"call=Helpers.EmployeeHelper.HireCandidate"
            ),
            (
                f"desk.met version={VERSION} day=17 employee=hh-one "
                f"demand=ba:jobdemand_hasphone item=ba:itemname_classicphone desk=phone"
            ),
            (
                f"layout.loaded version={VERSION} day=17 street=ba:street_fourthavenue "
                f"number=53 type=ba:businesstype_lawfirm layout=LawFirm "
                f"open=8-17 neighborhood=ba:neighborhood_lowermanhattan "
                f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            (
                f"store.named version={VERSION} day=17 street=ba:street_fourthavenue "
                f"number=53 name=Law_Firm_53_4th_Avenue,_Lower_Manhattan"
            ),
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=18 revenue=2466 profits=1351.95"
            ),
            (
                f"headhunter.bound version={VERSION} day=23 street=ba:street_secondstreet "
                f"number=40 employee=hh-one plans=plan replace=true dealbreakers=0"
            ),
            (
                f"audit.summary version={VERSION} day=23 unconnected=0 emptySlots=0 dry=0 "
                f"mixed=0 unstaffed=0 missingPlans=0 cashBelowReserve=0 pinMismatch=0 "
                f"bareLeases=0 unboundHr=0 healed=0"
            ),
            f"day.rolled version={VERSION} day=23",
        ]
    )


def test_harvest_live_1_25_15_1_cp02_hr_after_named_hq_is_not_hr_before_hq():
    """Live 1.25.15.1 Barbara McPeak cp_02 day 15: HQ already named, then hr.hired day 16.

    Winner: already-rented HQ. The Day-1 hr_before_hq fail stays for a new game.
    """
    result = walk.walk_log(
        _cp02_office_remint_log(),
        expect_version=VERSION,
        from_checkpoint="cp_02_stage1_cap",
        until_reason="office_profitable",
    )
    assert result.reason != "hr_before_hq"
    assert result.status == "pass"
    assert result.reason == "office_profitable"


def test_chain_cp02_named_hq_then_hr_then_office_profitable():
    """Chain: cp_02 load → named gyms and HQ → HR hire → law firm g5 → office_profitable."""
    result = walk.walk_log(
        _cp02_office_remint_log(),
        expect_version=VERSION,
        from_checkpoint="cp_02_stage1_cap",
        until_reason="office_profitable",
    )
    assert result.status == "pass"
    assert result.reason == "office_profitable"
    names = [step.name for step in result.steps if step.status == "pass"]
    assert "hq" in names
    assert "hr1" in names
    assert "office" in names


def _retail_rented(
    day: int = 36,
    size: str = "M1",
    neighborhood: str = "ba:neighborhood_lowermanhattan",
    version: str = VERSION,
) -> str:
    return (
        f"retail.rented version={version} day={day} street=ba:street_broadway "
        f"number=22 size={size} neighborhood={neighborhood} "
        f"type=ba:businesstype_clothingstore call=Helpers.BuildingHelper.RentBuilding"
    )


def _retail_fitted(
    day: int = 36,
    size: str = "M1",
    design: str = "Competitive",
    storage: int = 12,
    interior: int = 100,
    version: str = VERSION,
) -> str:
    return (
        f"retail.fitted version={version} day={day} street=ba:street_broadway "
        f"number=22 size={size} design={design} storage={storage} interior={interior} "
        f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
    )


def _retail_named(
    day: int = 36,
    street: str = "ba:street_broadway",
    number: int = 22,
) -> str:
    return (
        f"store.named version={VERSION} day={day} street={street} "
        f"number={number} name=Clothing_Store_{number}_Broadway"
    )


def _retail_forecast(
    day: int = 36,
    street: str = "ba:street_broadway",
    number: int = 22,
) -> str:
    return (
        f"supply.forecast version={VERSION} day={day} store={street} {number} "
        f"warehouse= item=ba:itemname_classiccheapfemaleclothing reason=noplan buffer=0"
    )


def _retail_connected(
    day: int = 36,
    street: str = "ba:street_broadway",
    number: int = 22,
) -> str:
    return (
        f"store.connected version={VERSION} day={day} store={street} {number} "
        f"warehouse=Clothingstore Hub 13 9th Street "
        f"item=ba:itemname_classiccheapfemaleclothing "
        f"add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination "
        f"drop= target=201"
    )


def _retail_g2(
    street: str = "ba:street_broadway",
    number: int = 22,
) -> str:
    return (
        f"store.health version={VERSION} place={street} {number} "
        f"g1=false g2=true g3=false g4=false g5=false ready=false "
        f"customers=0 revenue=0 profits="
    )


def _retail_supply(
    day: int = 36,
    street: str = "ba:street_broadway",
    number: int = 22,
) -> list[str]:
    return [
        _retail_named(day=day, street=street, number=number),
        _retail_forecast(day=day, street=street, number=number),
        _retail_connected(day=day, street=street, number=number),
        _retail_g2(street=street, number=number),
    ]


def _retail_guarded(
    day: int = 37,
    guards: int = 2,
    shifts: int = 2,
    skill: int = 100,
    store_type: str = "ba:businesstype_clothingstore",
) -> str:
    return (
        f"retail.guarded version={VERSION} day={day} street=ba:street_broadway "
        f"number=22 type={store_type} guards={guards} shifts={shifts} skill={skill} "
        f"lockers=2 call=Controllers.SecurityGuardLockerController.AssignEmployee"
    )


def test_harvest_live_1_25_19_upgrade_empty_slot_then_flagship_still_passes():
    """Harvest: 1.25.19 cp_03 day 37. vehicle.upgraded left emptySlots=1, then retail.fitted.

    Winner after the later health.check emptySlots=0: retail_flagship, not alarm_empty_slots.
    routes.written day=43 is the delivery day and is not the soak clock.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            (
                f"vehicle.upgraded version={VERSION} day=37 warehouse=Import Hub 12 5th Street, Murray Hill "
                f"slot=1 from=ba:vehicletype_mersaididash to=ba:vehicletype_deliverytruck skill=76 "
                f"sell=Helpers.VehicleHelper.Delete order=Buildings.ContractVehicleForSale.Order"
            ),
            (
                f"health.check version={VERSION} day=37 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            (
                f"routes.written version={VERSION} routes=12 warehouses=2 "
                f"warehouse=ba:street_firststreet 37 destination=ba:street_tenthavenue 2 "
                f"item=ba:itemname_energydrink day=43"
            ),
            _retail_rented(day=37),
            _retail_fitted(day=37),
            _health_ok(37),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.status == "pass"
    assert result.reason == "retail_flagship"
    assert result.reason != "alarm_empty_slots"


def test_chain_upgrade_pending_slot_then_m1_flagship():
    """Chain: hub_typed → vehicle.upgraded → health.check emptySlots=0 → retail.rented M1 → retail.fitted Competitive storage=12 interior=100 → reason=retail_flagship."""
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            (
                f"vehicle.upgraded version={VERSION} day=37 warehouse=Import Hub 12 5th Street, Murray Hill "
                f"slot=1 from=ba:vehicletype_mersaididash to=ba:vehicletype_deliverytruck skill=76 "
                f"sell=Helpers.VehicleHelper.Delete order=Buildings.ContractVehicleForSale.Order"
            ),
            _health_ok(37),
            _retail_rented(day=37),
            _retail_fitted(day=37),
        ]
    )
    walked = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert walked.status == "pass"
    assert walked.reason == "retail_flagship"


def test_walk_from_checkpoint_stays_pending_until_retail_flagship():
    result = walk.walk_log(
        "\n".join(_supplied_ladder() + _hub_held()),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_retail_flagship"


def test_walk_from_checkpoint_passes_retail_flagship_after_m1_stamp():
    log = "\n".join(_supplied_ladder() + _hub_held() + [_retail_rented(), _retail_fitted()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.status == "pass"
    assert result.reason == "retail_flagship"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=retail_flagship" in text


def test_walk_from_checkpoint_does_not_pass_retail_flagship_before_hub_typed():
    log = "\n".join(_supplied_ladder() + [_retail_rented(), _retail_fitted()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.reason != "retail_flagship"
    assert result.status == "pending"


def test_walk_retail_flagship_rejects_short_interior_or_storage():
    short_interior = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [_retail_rented(), _retail_fitted(interior=83)]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert short_interior.reason != "retail_flagship"
    short_storage = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [_retail_rented(), _retail_fitted(storage=8)]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert short_storage.reason != "retail_flagship"
    small_lot = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [_retail_rented(size="C1"), _retail_fitted(size="C1")]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert small_lot.reason != "retail_flagship"


def test_chain_checkpoint_load_then_hub_typed_then_retail_flagship():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → retail.rented M1 → retail.fitted Competitive storage=12 interior=100 → reason=retail_flagship."""
    walked = walk.walk_log(
        "\n".join(_supplied_ladder() + _hub_held() + [_retail_rented(), _retail_fitted()]),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert walked.status == "pass"
    assert walked.reason == "retail_flagship"


def test_harvest_live_1_25_20_day36_tick_over_2500():
    """Harvest: 1.25.20 cp_03 day 36 BizTick topMaxMs=2610.54 scanN=2.

    Winner: alarm_tick. Sales already passed; the tick fail locked the walk before retail_flagship.
    perf.biztick named Roll at 997.12 ms with worst tick total 2610.48 ms.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _perf(36, "BizTick", 2610.54, 2),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_tick"


def test_harvest_live_1_25_19_flagship_rent_then_stamp_cash_miss():
    """Harvest: 1.25.19 cp_03 day 31 retail.rented 5th Avenue 57, then retail.missed reason=cash.

    Winner: retail_stamp_cash. Empty hub slots later are the downstream alarm, not the first defect.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=31),
            f"retail.missed version={VERSION} day=31 reason=cash",
            f"layout.missed version={VERSION} day=31 street=ba:street_fifthavenue "
            f"number=57 type=ba:businesstype_clothingstore layout= "
            f"call=BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.status == "fail"
    assert result.reason == "retail_stamp_cash"


def test_harvest_live_1_25_19_closed_flagship_layout_missed_inside_load():
    """Harvest: 1.25.19 day 31–38 layout.missed kept naming LoadBusinessLayoutSet on the closed flagship."""
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=31),
            _retail_fitted(day=31),
            f"layout.missed version={VERSION} day=32 street=ba:street_fifthavenue "
            f"number=57 type=ba:businesstype_clothingstore layout= "
            f"call=BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.status == "fail"
    assert result.reason == "retail_inside_load"


def test_harvest_live_1_25_19_stamp_paid_then_finish_cash_miss():
    """Harvest: 1.25.19 day 31 11th Street 21 stamp paid 121540, then retail.missed reason=cash.

    Winner: retail_stamp_cash. Interior finish never wrote retail.fitted.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            (
                f"retail.rented version={VERSION} day=31 street=ba:street_eleventhstreet "
                f"number=21 size=M1 neighborhood=ba:neighborhood_lowermanhattan "
                f"type=ba:businesstype_clothingstore call=Helpers.BuildingHelper.RentBuilding"
            ),
            f"spend.move version={VERSION} day=31 type=ba:transaction_itempurchase "
            f"cats= street=ba:street_eleventhstreet number=21 kind=retail amount=-121540",
            f"retail.missed version={VERSION} day=31 reason=cash",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.status == "fail"
    assert result.reason == "retail_stamp_cash"
    assert result.reason != "retail_flagship"


def _routes_forecast(day: int = 43) -> str:
    return (
        f"routes.written version={VERSION} routes=12 warehouses=2 "
        f"warehouse=ba:street_firststreet 37 destination=ba:street_thirdstreet 60 "
        f"item=ba:itemname_energydrink day={day}"
    )


def _first_hub_filled_and_held() -> list[str]:
    return _hub_fill_after_empty() + [
        _audit(35, 0),
        _health_ok(35),
    ]


def test_harvest_live_1_25_19_routes_forecast_day_does_not_fail_missing_flagship():
    """Harvest: 1.25.19 cp_03 day 37. routes.written day=43 is a delivery forecast.

    Winner: waiting_for_retail_flagship, not missing_retail_flagship.
    Calendar day is 37; the flagship is still on a cash hold.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _routes_forecast(43),
            f"day.rolled version={VERSION} day=37",
            f"retail.missed version={VERSION} day=37 reason=cash",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_retail_flagship"
    assert result.reason != "missing_retail_flagship"


def test_walk_retail_flagship_stays_pending_on_until_day_until_stamp():
    pending = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [f"needs.read version={VERSION} day=40 energy=97 hunger=90 happiness=100"]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert pending.status == "pending"
    assert pending.reason == "waiting_for_retail_flagship"
    stamped = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [
                f"needs.read version={VERSION} day=40 energy=97 hunger=90 happiness=100",
                _retail_rented(day=40),
                _retail_fitted(day=40),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert stamped.status == "pass"
    assert stamped.reason == "retail_flagship"


def test_walk_retail_flagship_fails_after_until_day_rolls():
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            f"needs.read version={VERSION} day=40 energy=97 hunger=90 happiness=100",
            f"day.rolled version={VERSION} day=40",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert result.status == "fail"
    assert result.reason == "missing_retail_flagship"


def test_harvest_live_1_25_19_second_hub_empty_slot_keeps_fill_grace():
    """Harvest: 1.25.19 cp_03 day 43. Clothingstore Hub rented after the Gym Hub filled.

    Winner while the second hub is still waiting to fill: waiting_for_retail_flagship,
    not alarm_empty_slots.
    """
    log = "\n".join(
        _supplied_ladder()
        + _first_hub_filled_and_held()
        + [
            (
                f"warehouse.rented version={VERSION} day=43 street=ba:street_twelfthstreet "
                f"number=3 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"health.check version={VERSION} day=43 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
        until_day=50,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_retail_flagship"
    assert result.reason != "alarm_empty_slots"


def test_walk_second_hub_empty_slot_alarms_after_fill_grace():
    log = "\n".join(
        _supplied_ladder()
        + _first_hub_filled_and_held()
        + [
            (
                f"warehouse.rented version={VERSION} day=43 street=ba:street_twelfthstreet "
                f"number=3 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"health.check version={VERSION} day=43 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            (
                f"health.check version={VERSION} day=49 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
        until_day=50,
    )
    assert result.status == "fail"
    assert result.reason == "alarm_empty_slots"


def test_chain_forecast_day_then_cash_hold_stays_pending_for_flagship():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → routes.written forecast day=43 → day.rolled day=37 → retail.missed cash → waiting_for_retail_flagship."""
    walked = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [
                _routes_forecast(43),
                f"day.rolled version={VERSION} day=37",
                f"retail.missed version={VERSION} day=37 reason=cash",
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert walked.status == "pending"
    assert walked.reason == "waiting_for_retail_flagship"
    assert walked.reason != "missing_retail_flagship"


def test_chain_until_day_then_m1_stamp_passes_retail_flagship():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → needs.read day=40 → retail.rented M1 → retail.fitted Competitive storage=12 interior=100 → reason=retail_flagship."""
    pending = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [f"needs.read version={VERSION} day=40 energy=97 hunger=90 happiness=100"]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert pending.status == "pending"
    walked = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [
                f"needs.read version={VERSION} day=40 energy=97 hunger=90 happiness=100",
                _retail_rented(day=40),
                _retail_fitted(day=40),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert walked.status == "pass"
    assert walked.reason == "retail_flagship"


def test_chain_first_hub_filled_then_second_hub_empty_slot_keeps_grace():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → slot.filled typed hub → health.check emptySlots=0 → second hub.rented H1 → health.check emptySlots=1 → waiting_for_retail_flagship."""
    walked = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _first_hub_filled_and_held()
            + [
                (
                    f"warehouse.rented version={VERSION} day=43 street=ba:street_twelfthstreet "
                    f"number=3 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
                ),
                (
                    f"health.check version={VERSION} day=43 emptySlots=1 drinkDry=0 "
                    f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
                ),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
        until_day=50,
    )
    assert walked.status == "pending"
    assert walked.reason == "waiting_for_retail_flagship"
    assert walked.reason != "alarm_empty_slots"


def test_walk_hub_typed_hold_ignores_routes_forecast_day():
    """routes.written day=36 is the delivery day and is not the soak clock.

    Winner while calendar day is still 31: waiting_for_hub_typed, not hub_typed.
    """
    log = "\n".join(
        _supplied_ladder()
        + [
            _hub_rented(day=30),
            _hub_fitted(day=31),
            _hub_connected(day=32),
            _health_ok(32),
            _routes_forecast(36),
            f"day.rolled version={VERSION} day=32",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="hub_typed",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_hub_typed"
    assert result.reason != "hub_typed"


def test_chain_until_day_roll_without_stamp_fails_missing_flagship():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → needs.read day=40 → day.rolled day=40 → missing_retail_flagship."""
    walked = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [
                f"needs.read version={VERSION} day=40 energy=97 hunger=90 happiness=100",
                f"day.rolled version={VERSION} day=40",
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert walked.status == "fail"
    assert walked.reason == "missing_retail_flagship"


def test_walk_retail_guarded_holds_on_one_untrained_shift():
    """Harvest: 1.25.20 day 39 retail.guarded guards=1 shifts=1 skill=45 is not cover."""
    result = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [_retail_rented(), _retail_fitted(), _retail_guarded(guards=1, shifts=1, skill=45)]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert result.reason != "retail_guarded"
    assert result.status == "pending"


def test_walk_from_checkpoint_stays_pending_until_retail_guarded():
    result = walk.walk_log(
        "\n".join(_supplied_ladder() + _hub_held() + [_retail_rented(), _retail_fitted()]),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_retail_guarded"


def test_walk_retail_guarded_rejects_gift_shop_or_low_skill():
    gift = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [
                _retail_rented(),
                _retail_fitted(),
                _retail_guarded(store_type="ba:businesstype_giftshop"),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert gift.reason != "retail_guarded"
    low = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [_retail_rented(), _retail_fitted(), _retail_guarded(skill=40)]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert low.reason != "retail_guarded"
    assert low.status == "pending"


def test_chain_checkpoint_load_then_retail_flagship_then_retail_guarded():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → retail.rented M1 → retail.fitted Competitive storage=12 interior=100 → pending M1 stamp earmark → retail.guarded guards=2 shifts=2 skill=100 → reason=retail_guarded."""
    walked = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [_retail_rented(), _retail_fitted(), _retail_guarded()]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert walked.status == "pass"
    assert walked.reason == "retail_guarded"


def test_harvest_weekend_second_hub_empty_slot_keeps_five_day_grace():
    """Second H-series hub rents Friday. Anderson is closed Saturday and Sunday.

    Winner while emptySlots=1 for four days after a Friday rent: waiting_for_retail_flagship,
    not alarm_empty_slots. Day 46 is Friday. Grace holds through day 50.
    """
    log = "\n".join(
        _supplied_ladder()
        + _first_hub_filled_and_held()
        + [
            (
                f"warehouse.rented version={VERSION} day=46 street=ba:street_twelfthstreet "
                f"number=3 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"health.check version={VERSION} day=46 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            (
                f"health.check version={VERSION} day=50 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
        until_day=55,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_retail_flagship"
    assert result.reason != "alarm_empty_slots"


def test_walk_weekend_second_hub_empty_slot_alarms_after_five_day_grace():
    log = "\n".join(
        _supplied_ladder()
        + _first_hub_filled_and_held()
        + [
            (
                f"warehouse.rented version={VERSION} day=46 street=ba:street_twelfthstreet "
                f"number=3 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"health.check version={VERSION} day=46 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            (
                f"health.check version={VERSION} day=52 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
        until_day=55,
    )
    assert result.status == "fail"
    assert result.reason == "alarm_empty_slots"


def test_harvest_live_1_25_21_law_firm_g1_hold_then_weekday_sales_alarms():
    """Harvest: 1.25.21 cp_03 day 30. Law Firm held cover on day 23, Saturday
    marketing.held reason=g1, then Tuesday spend.store sales=8631 marketing=0
    with last hold still g1.

    Winner: alarm_selling_no_mkt. g1 is not a MarketingHolds reason.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            (
                f"marketing.held version={VERSION} day=23 street=ba:street_fourthavenue "
                f"number=53 reason=cover"
            ),
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=45 revenue=6165 profits=2009.481|2945.935|3846.382"
            ),
            (
                f"spend.store version={VERSION} day=26 street=ba:street_fourthavenue "
                f"number=53 kind=cost sales=6165 goods=0 wages=1983.618 rent=335 "
                f"marketing=0 theft=0 license=0 ongoing=2318.618 profit=3846.382 "
                f"check=3846.382 gap=0"
            ),
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=false g2=true g3=true g4=true g5=true ready=true "
                f"customers=45 revenue=6165 profits=2009.481|2945.935|3846.382"
            ),
            (
                f"marketing.held version={VERSION} day=27 street=ba:street_fourthavenue "
                f"number=53 reason=g1"
            ),
            (
                f"spend.store version={VERSION} day=27 street=ba:street_fourthavenue "
                f"number=53 kind=cost sales=0 goods=0 wages=0 rent=335 marketing=0 "
                f"theft=0 license=0 ongoing=335 profit=-335 check=-335 gap=0"
            ),
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=63 revenue=8631 profits=2945.935|3846.382|5897.597"
            ),
            (
                f"spend.store version={VERSION} day=29 street=ba:street_fourthavenue "
                f"number=53 kind=cost sales=8631 goods=0 wages=2398.403 rent=335 "
                f"marketing=0 theft=0 license=0 ongoing=2733.403 profit=5897.597 "
                f"check=5897.597 gap=0"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_selling_no_mkt"


def test_walk_law_firm_cover_hold_after_weekend_g1_does_not_alarm():
    """After Saturday g1, a Tuesday cover hold is a MarketingHolds reason.

    Winner: waiting_for_retail_guarded, not alarm_selling_no_mkt.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            (
                f"marketing.held version={VERSION} day=23 street=ba:street_fourthavenue "
                f"number=53 reason=cover"
            ),
            (
                f"marketing.held version={VERSION} day=27 street=ba:street_fourthavenue "
                f"number=53 reason=g1"
            ),
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=63 revenue=8631 profits=2945.935|3846.382|5897.597"
            ),
            (
                f"marketing.held version={VERSION} day=30 street=ba:street_fourthavenue "
                f"number=53 reason=cover"
            ),
            (
                f"spend.store version={VERSION} day=29 street=ba:street_fourthavenue "
                f"number=53 kind=cost sales=8631 goods=0 wages=2398.403 rent=335 "
                f"marketing=0 theft=0 license=0 ongoing=2733.403 profit=5897.597 "
                f"check=5897.597 gap=0"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_retail_guarded"
    assert result.reason != "alarm_selling_no_mkt"


def test_chain_law_firm_weekend_g1_then_cover_hold_stays_pending_for_guards():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → Law Firm cover hold → Saturday g1 hold → Tuesday cover hold → weekday sales marketing=0 → waiting_for_retail_guarded."""
    walked = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [
                (
                    f"marketing.held version={VERSION} day=23 street=ba:street_fourthavenue "
                    f"number=53 reason=cover"
                ),
                (
                    f"marketing.held version={VERSION} day=27 street=ba:street_fourthavenue "
                    f"number=53 reason=g1"
                ),
                (
                    f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                    f"g1=true g2=true g3=true g4=true g5=true ready=true "
                    f"customers=63 revenue=8631 profits=2945.935|3846.382|5897.597"
                ),
                (
                    f"marketing.held version={VERSION} day=30 street=ba:street_fourthavenue "
                    f"number=53 reason=cover"
                ),
                (
                    f"spend.store version={VERSION} day=29 street=ba:street_fourthavenue "
                    f"number=53 kind=cost sales=8631 goods=0 wages=2398.403 rent=335 "
                    f"marketing=0 theft=0 license=0 ongoing=2733.403 profit=5897.597 "
                    f"check=5897.597 gap=0"
                ),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert walked.status == "pending"
    assert walked.reason == "waiting_for_retail_guarded"
    assert walked.reason != "alarm_selling_no_mkt"


def test_chain_friday_second_hub_empty_slot_keeps_weekend_fill_grace():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → slot.filled typed hub → health.check emptySlots=0 → Friday second hub.rented H1 → health.check emptySlots=1 for four weekend days → waiting_for_retail_flagship."""
    walked = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _first_hub_filled_and_held()
            + [
                (
                    f"warehouse.rented version={VERSION} day=46 street=ba:street_twelfthstreet "
                    f"number=3 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
                ),
                (
                    f"health.check version={VERSION} day=46 emptySlots=1 drinkDry=0 "
                    f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
                ),
                (
                    f"health.check version={VERSION} day=50 emptySlots=1 drinkDry=0 "
                    f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
                ),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
        until_day=55,
    )
    assert walked.status == "pending"
    assert walked.reason == "waiting_for_retail_flagship"
    assert walked.reason != "alarm_empty_slots"


def test_harvest_live_1_25_21_saturday_hub_fill_on_day_five_stays_pending():
    """Harvest: 1.25.21 cp_03 day 46. Clothing hub rented Saturday day 41,
    emptySlots=1 through day 45, then day 46 opened while yesterday's empty
    slot was still the last health.check.

    Winner: waiting_for_retail_guarded, not alarm_empty_slots. Fill landed
    later that same day.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            (
                f"warehouse.rented version={VERSION} day=41 street=ba:street_ninthstreet "
                f"number=13 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                f"health.check version={VERSION} day=41 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            (
                f"health.check version={VERSION} day=45 emptySlots=1 drinkDry=0 "
                f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
            ),
            f"needs.read version={VERSION} day=46 energy=86.45 hunger=93.89 happiness=100",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_retail_guarded"
    assert result.reason != "alarm_empty_slots"


def test_chain_saturday_hub_empty_then_day_five_open_stays_pending_for_guards():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → retail.rented M1 → retail.fitted Competitive storage=12 interior=100 → Saturday second hub.rented H1 → health.check emptySlots=1 through day 45 → day 46 open → waiting_for_retail_guarded."""
    walked = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [
                _retail_rented(day=38),
                _retail_fitted(day=38),
                (
                    f"warehouse.rented version={VERSION} day=41 street=ba:street_ninthstreet "
                    f"number=13 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
                ),
                (
                    f"health.check version={VERSION} day=45 emptySlots=1 drinkDry=0 "
                    f"salesZero=0 marketingMiss=0 status=fail reason=empty_slots"
                ),
                f"needs.read version={VERSION} day=46 energy=86.45 hunger=93.89 happiness=100",
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert walked.status == "pending"
    assert walked.reason == "waiting_for_retail_guarded"
    assert walked.reason != "alarm_empty_slots"


def test_harvest_live_1_25_21_law_firm_saturday_stop_then_weekday_sales_alarms():
    """Harvest: 1.25.21 cp_03 day 52. Law Firm campaign started day 44, Saturday
    day 48 marketing.stopped, then Monday spend.store sales=26852 marketing=0.

    Winner: alarm_selling_no_mkt. After the stop the store is not in started
    and the last hold is gone.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            (
                f"marketing.started version={VERSION} day=44 street=ba:street_fourthavenue "
                f"number=53 type=SmallBillboard+MediumBillboard dailyCost=3000 "
                f"call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet"
            ),
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=false g2=true g3=true g4=true g5=true ready=true "
                f"customers=180 revenue=24660 profits=11789.3|12648.93|13395.88"
            ),
            (
                f"marketing.stopped version={VERSION} day=48 street=ba:street_fourthavenue "
                f"number=53 call=UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency"
            ),
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=196 revenue=26852 profits=14155.15|10915.47|17863.71"
            ),
            (
                f"spend.store version={VERSION} day=51 street=ba:street_fourthavenue "
                f"number=53 kind=cost sales=26852 goods=0 wages=8728.922 rent=335 "
                f"marketing=0 theft=0 license=0 ongoing=9063.922 profit=17788.08 "
                f"check=17788.078 gap=0.002"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert result.status == "fail"
    assert result.reason == "alarm_selling_no_mkt"


def test_harvest_live_1_25_21_checkpoint_n40_mean_13_00_fails_walk_slow_clock():
    """Harvest: 1.25.21 cp_03 Walk failed slow_clock day 64 sales=36442.

    Winner: slow_clock. Post-load n=40 mean=13.0015 prints 13.00 and still
    fails mean > 13.0 while waiting for retail_guarded.
    """
    samples_in = [
        12.66, 10.14, 13.02, 12.95, 12.76, 12.68, 12.95, 12.68, 10.1, 12.51,
        12.84, 12.78, 12.87, 10.2, 15.66, 10.35, 13.66, 13.04, 13.28, 12.91,
        15.88, 12.68, 12.98, 12.55, 12.62, 13.22, 12.83, 12.66, 12.87, 13.34,
        16.06, 12.36, 13.13, 13.38, 16.01, 12.71, 13.52, 16.04, 12.44, 12.74,
    ]
    rows = [
        _checkpoint_boot(day=23, version="1.25.21"),
        (
            "spend.store version=1.25.21 day=23 street=ba:street_fifthavenue "
            "number=23 kind=service sales=12510.34 goods=0 wages=0 rent=0 marketing=0 "
            "theft=0 license=0 ongoing=0 profit=11041.8 check=11041.8 gap=0"
        ),
        "time.advanced version=1.25.21 day=23 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        "perf.summary day=23 skipActive=16.32 skipHeld=94.56 toggles=1 hitches=439 top=FastTick topMaxMs=1689.4",
        _warehouse_rented(day=23, version="1.25.21"),
        _warehouse_fitted(day=23, version="1.25.21"),
        _retail_rented(day=38, version="1.25.21"),
        _retail_fitted(day=38, version="1.25.21"),
    ]
    for offset, skip in enumerate(samples_in):
        rows.append(
            f"perf.summary day={24 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1759.17"
        )
    result = walk.walk_log(
        "\n".join(rows),
        expect_version="1.25.21",
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert result.status == "fail"
    assert result.reason == "slow_clock"


def test_chain_checkpoint_retail_fit_then_wall_slow_clock_before_guards():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → retail.rented M1 → retail.fitted Competitive storage=12 interior=100 → post-load wall mean over 13 → slow_clock."""
    samples_in = [
        12.66, 10.14, 13.02, 12.95, 12.76, 12.68, 12.95, 12.68, 10.1, 12.51,
        12.84, 12.78, 12.87, 10.2, 15.66, 10.35, 13.66, 13.04, 13.28, 12.91,
        15.88, 12.68, 12.98, 12.55, 12.62, 13.22, 12.83, 12.66, 12.87, 13.34,
        16.06, 12.36, 13.13, 13.38, 16.01, 12.71, 13.52, 16.04, 12.44, 12.74,
    ]
    rows = [
        _checkpoint_boot(day=23, version="1.25.21"),
        (
            "spend.store version=1.25.21 day=23 street=ba:street_fifthavenue "
            "number=23 kind=service sales=12510.34 goods=0 wages=0 rent=0 marketing=0 "
            "theft=0 license=0 ongoing=0 profit=11041.8 check=11041.8 gap=0"
        ),
        "time.advanced version=1.25.21 day=23 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        "perf.summary day=23 skipActive=16.32 skipHeld=94.56 toggles=1 hitches=439 top=FastTick topMaxMs=1689.4",
        _warehouse_rented(day=23, version="1.25.21"),
        _warehouse_fitted(day=23, version="1.25.21"),
        _retail_rented(day=38, version="1.25.21"),
        _retail_fitted(day=38, version="1.25.21"),
    ]
    for offset, skip in enumerate(samples_in):
        rows.append(
            f"perf.summary day={24 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1759.17"
        )
    result = walk.walk_log(
        "\n".join(rows),
        expect_version="1.25.21",
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert result.status == "fail"
    assert result.reason == "slow_clock"
    assert result.reason != "waiting_for_retail_guarded"


def _cp04_saved(day: int = 66) -> str:
    return (
        f"checkpoint.saved version={VERSION} name=cp_04_wh_retail day={day} "
        f"cash=12549.7 elapsedMs=12"
    )


def test_walk_from_checkpoint_stays_pending_until_wh_retail():
    result = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [_retail_rented(), _retail_fitted(), *_retail_supply(), _retail_guarded()]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_wh_retail"
    assert result.reason != "retail_guarded"


def test_walk_wh_retail_requires_cp04_mint_after_retail_guarded():
    missing = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [_retail_rented(), _retail_fitted(), *_retail_supply(), _cp04_saved()]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert missing.reason != "wh_retail"
    ready = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [
                _retail_rented(),
                _retail_fitted(),
                *_retail_supply(),
                _retail_guarded(),
                _cp04_saved(),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert ready.status == "pass"
    assert ready.reason == "wh_retail"


def test_chain_checkpoint_load_then_retail_guarded_then_cp04_wh_retail():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → retail.rented M1 → retail.fitted Competitive storage=12 interior=100 → store.named clothing flagship → supply.forecast cheap clothing → store.connected flagship → flagship g2=true → retail.guarded guards=2 shifts=2 skill=100 → checkpoint.saved cp_04_wh_retail → reason=wh_retail."""
    walked = walk.walk_log(
        "\n".join(
            _supplied_ladder()
            + _hub_held()
            + [
                _retail_rented(),
                _retail_fitted(),
                *_retail_supply(),
                _retail_guarded(),
                _cp04_saved(),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert walked.status == "pass"
    assert walked.reason == "wh_retail"


def test_walk_wh_retail_fails_missing_retail_named_three_days_after_fit():
    """Harvest: 1.25.23 day 38 retail.fitted 5th Avenue 57 wrote no store.named.

    Winner: missing_retail_named. Day 38 fit with no clothing store name fails
    on day 42, not after guards or a g2 stall.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            f"day.rolled version={VERSION} day=42",
            (
                f"spend.store version={VERSION} day=42 street=ba:street_fifthavenue "
                f"number=23 kind=service sales=12543.14 goods=0 wages=0 rent=0 marketing=0 "
                f"theft=0 license=0 ongoing=0 profit=12000 check=12000 gap=0"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "missing_retail_named"
    assert result.reason != "waiting_for_wh_retail"
    assert result.reason != "stuck"


def test_chain_checkpoint_retail_fitted_then_missing_clothing_name():
    """Chain: cp_03 load → sales → warehouse supplied → typed hub → retail.rented M1 → retail.fitted → no store.named → missing_retail_named."""
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            f"day.rolled version={VERSION} day=42",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "missing_retail_named"


def test_harvest_live_1_25_22_clothing_name_logged_before_retail_rented():
    """Harvest: 1.25.23 cp_03 day 38. store.named Clothing_Store_57 wrote
    before retail.rented / retail.fitted. Walk-Soak failed missing_retail_named
    on day 42 even though the flagship name, cheap-clothing forecast, and
    family=durables restock were already in ceo.log.

    Winner: named-before-rent still counts. Day 42 must not fail
    missing_retail_named.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            (
                f"store.named version={VERSION} day=38 street=ba:street_broadway "
                f"number=22 name=Clothing_Store_22_Broadway,_Lower_Manhattan"
            ),
            _retail_rented(day=38),
            _retail_fitted(day=38),
            _retail_forecast(day=38),
            f"day.rolled version={VERSION} day=42",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.reason != "missing_retail_named"
    assert result.reason != "stuck"
    names = [step.name for step in result.steps]
    assert "retail_named" in names
    assert "retail_forecast" in names


def test_chain_checkpoint_clothing_name_then_rent_then_fit_keeps_named():
    """Chain: cp_03 load → sales → warehouse supplied → typed hub → store.named clothing flagship → retail.rented M1 → retail.fitted → supply.forecast cheap clothing."""
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_named(day=38),
            _retail_rented(day=38),
            _retail_fitted(day=38),
            _retail_forecast(day=38),
            f"day.rolled version={VERSION} day=42",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.reason != "missing_retail_named"
    names = [step.name for step in result.steps]
    assert "retail_named" in names
    assert "retail_forecast" in names


def test_walk_wh_retail_fails_missing_retail_forecast_three_days_after_name():
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            _retail_named(day=38),
            f"day.rolled version={VERSION} day=42",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "missing_retail_forecast"


def test_walk_wh_retail_fails_missing_retail_connected_after_forecast():
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            _retail_named(day=38),
            _retail_forecast(day=38),
            f"day.rolled version={VERSION} day=46",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "missing_retail_connected"


def test_walk_wh_retail_fails_missing_retail_g2_after_connect():
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            _retail_named(day=38),
            _retail_forecast(day=38),
            _retail_connected(day=43),
            f"day.rolled version={VERSION} day=47",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "missing_retail_g2"


def test_walk_wh_retail_fails_missing_when_cp04_never_mints():
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(),
            _retail_fitted(),
            *_retail_supply(),
            _retail_guarded(),
            f"day.rolled version={VERSION} day=80",
            (
                f"spend.store version={VERSION} day=80 street=ba:street_seventhavenue "
                f"number=20 kind=service sales=3684.4 goods=0 wages=0 rent=0 marketing=500 "
                f"theft=0 license=0 ongoing=0 profit=900 check=900 gap=0"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
        until_day=80,
    )
    assert result.status == "fail"
    assert result.reason == "missing_wh_retail"


def test_harvest_live_1_25_22_flagship_g4_stuck_after_open_zero_sales():
    """Harvest: 1.25.23 cp_03 Walk failed stuck day 72 sales=12516.9.

    Winner: stuck. Cashier hired day 40. retail.guarded day 67 opened the
    flagship. Fifth Avenue 57 stayed g4=false customers=0 revenue=0.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            (
                f"agency.hired version={VERSION} day=40 street=ba:street_fifthavenue "
                f"number=57 skill=ba:skill_customerservice seat=register "
                f"agency=anderson price=500 call=Helpers.EmployeeHelper.HireCandidate "
                f"employee=cashier-1"
            ),
            f"headcount.held version={VERSION} day=41 cashiers=1 cleaners=7 dropped=0",
            _retail_guarded(day=67),
            (
                f"store.health version={VERSION} place=ba:street_fifthavenue 57 "
                f"g1=true g2=true g3=true g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=-890.55"
            ),
            (
                f"stall.remedy version={VERSION} day=69 place=ba:street_fifthavenue 57 "
                f"gate=g4 action=prices attempted=false"
            ),
            (
                f"autopilot.paused version={VERSION} reason=stuck gate=g4 "
                f"place=ba:street_fifthavenue 57"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "stuck"
    assert result.reason != "waiting_for_wh_retail"


def test_chain_checkpoint_cashier_then_retail_guarded_then_flagship_g4_stuck():
    """Chain: cp_03 load → sales → warehouse supplied → retail.rented M1 → retail.fitted → cashier hired → retail.guarded → flagship g4=false customers=0 → autopilot.paused stuck."""
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            (
                f"agency.hired version={VERSION} day=40 street=ba:street_fifthavenue "
                f"number=57 skill=ba:skill_customerservice seat=register "
                f"agency=anderson price=500 call=Helpers.EmployeeHelper.HireCandidate "
                f"employee=cashier-1"
            ),
            _retail_guarded(day=67),
            (
                f"store.health version={VERSION} place=ba:street_fifthavenue 57 "
                f"g1=true g2=true g3=true g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=-890.55"
            ),
            (
                f"autopilot.paused version={VERSION} reason=stuck gate=g4 "
                f"place=ba:street_fifthavenue 57"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "stuck"


def test_harvest_live_1_25_22_flagship_g3_stuck_after_guards_no_cashier():
    """Harvest: 1.25.23 cp_03 Walk failed stuck day 74 sales=12510.34.

    Winner: stuck. Flagship 5th Avenue 57 stayed g3=false customers=0 after
    retail.guarded. cashier.replaced logged while cashiers=0.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            (
                f"cashier.missed version={VERSION} day=38 street=ba:street_fifthavenue "
                f"number=57 reason=agency"
            ),
            (
                f"agency.hired version={VERSION} day=40 street=ba:street_fifthavenue "
                f"number=57 skill=ba:skill_securityguard seat=guard-1@8-15 "
                f"agency=anderson price=500 call=Helpers.EmployeeHelper.HireCandidate "
                f"employee=guard-1"
            ),
            (
                f"cashier.replaced version={VERSION} day=40 street=ba:street_fifthavenue "
                f"number=57 reason=absent role=Cashier skill=ba:skill_customerservice "
                f"call=Helpers.EmployeeHelper.HireCandidate "
                f"stationCall=Controllers.CashRegisterController.AssignEmployee"
            ),
            f"headcount.held version={VERSION} day=40 cashiers=0 cleaners=6 dropped=0",
            _retail_guarded(day=67),
            (
                f"store.health version={VERSION} place=ba:street_fifthavenue 57 "
                f"g1=true g2=true g3=false g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=-748.60"
            ),
            (
                f"stall.remedy version={VERSION} day=71 place=ba:street_fifthavenue 57 "
                f"gate=g3 action=restaff attempted=false"
            ),
            (
                f"autopilot.paused version={VERSION} reason=stuck gate=g3 "
                f"place=ba:street_fifthavenue 57"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "stuck"
    assert result.reason != "waiting_for_wh_retail"


def test_chain_checkpoint_retail_guarded_then_flagship_g3_stuck_without_cashier():
    """Chain: cp_03 load → sales → warehouse supplied → retail.rented M1 → retail.fitted → retail.guarded → flagship g3=false customers=0 → autopilot.paused stuck."""
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            _retail_guarded(day=67),
            (
                f"store.health version={VERSION} place=ba:street_fifthavenue 57 "
                f"g1=true g2=true g3=false g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=-748.60"
            ),
            (
                f"autopilot.paused version={VERSION} reason=stuck gate=g3 "
                f"place=ba:street_fifthavenue 57"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "stuck"


def test_harvest_live_1_25_22_flagship_g2_stuck_after_open_empty_racks():
    """Harvest: 1.25.23 cp_03 Walk failed stuck day 72 sales=12543.14.

    Winner: stuck. Cashier hired. retail.guarded day 67 opened the flagship.
    Fifth Avenue 57 stayed g2=false customers=0 revenue=0. Day 69 restock
    remedy attempted=false. No clothing supply.forecast and no durables restock.
    """
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            (
                f"agency.hired version={VERSION} day=40 street=ba:street_fifthavenue "
                f"number=57 skill=ba:skill_customerservice seat=register "
                f"agency=anderson price=500 call=Helpers.EmployeeHelper.HireCandidate "
                f"employee=cashier-1"
            ),
            f"headcount.held version={VERSION} day=41 cashiers=1 cleaners=7 dropped=0",
            _retail_guarded(day=67),
            (
                f"store.health version={VERSION} place=ba:street_fifthavenue 57 "
                f"g1=true g2=false g3=true g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=-751.4366"
            ),
            (
                f"stall.remedy version={VERSION} day=69 place=ba:street_fifthavenue 57 "
                f"gate=g2 action=restock attempted=false"
            ),
            (
                f"autopilot.paused version={VERSION} reason=stuck gate=g2 "
                f"place=ba:street_fifthavenue 57"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "stuck"
    assert result.reason != "waiting_for_wh_retail"


def test_chain_checkpoint_cashier_then_retail_guarded_then_flagship_g2_stuck():
    """Chain: cp_03 load → sales → warehouse supplied → retail.rented M1 → retail.fitted → cashier hired → retail.guarded → flagship g2=false customers=0 → autopilot.paused stuck."""
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            _retail_rented(day=38),
            _retail_fitted(day=38),
            (
                f"agency.hired version={VERSION} day=40 street=ba:street_fifthavenue "
                f"number=57 skill=ba:skill_customerservice seat=register "
                f"agency=anderson price=500 call=Helpers.EmployeeHelper.HireCandidate "
                f"employee=cashier-1"
            ),
            _retail_guarded(day=67),
            (
                f"store.health version={VERSION} place=ba:street_fifthavenue 57 "
                f"g1=true g2=false g3=true g4=false g5=false ready=false "
                f"customers=0 revenue=0 profits=-751.4366"
            ),
            (
                f"autopilot.paused version={VERSION} reason=stuck gate=g2 "
                f"place=ba:street_fifthavenue 57"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "stuck"


def test_harvest_live_1_25_22_checkpoint_n5_mean_13_39_fails_walk_slow_clock():
    """Harvest: 1.25.23 cp_03 Walk failed slow_clock day 29 sales=14340.08.

    Winner: slow_clock. Post-load n=5 mean=13.39 while waiting for wh_retail.
    """
    samples_in = [13.28, 12.69, 12.97, 13.99, 14.04]
    rows = [
        _checkpoint_boot(day=23, version="1.25.22"),
        (
            "spend.store version=1.25.22 day=23 street=ba:street_fifthavenue "
            "number=23 kind=service sales=12516.9 goods=0 wages=0 rent=0 marketing=0 "
            "theft=0 license=0 ongoing=0 profit=12269.36 check=12269.36 gap=0"
        ),
        "time.advanced version=1.25.22 day=23 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        "perf.summary day=23 skipActive=13.53 skipHeld=134.43 toggles=1 hitches=396 top=FastTick topMaxMs=1631.53",
        _warehouse_rented(day=23, version="1.25.22"),
        _warehouse_fitted(day=23, version="1.25.22"),
    ]
    for offset, skip in enumerate(samples_in):
        rows.append(
            f"perf.summary day={24 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1518.25"
        )
    result = walk.walk_log(
        "\n".join(rows),
        expect_version="1.25.22",
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "slow_clock"


def test_chain_checkpoint_warehouse_then_wall_slow_clock_before_wh_retail():
    """Chain: cp_03 load → sales → warehouse.rented → warehouse.fitted → post-load wall mean over 13 → slow_clock."""
    samples_in = [13.28, 12.69, 12.97, 13.99, 14.04]
    rows = [
        _checkpoint_boot(day=23, version="1.25.22"),
        (
            "spend.store version=1.25.22 day=23 street=ba:street_fifthavenue "
            "number=23 kind=service sales=12516.9 goods=0 wages=0 rent=0 marketing=0 "
            "theft=0 license=0 ongoing=0 profit=12269.36 check=12269.36 gap=0"
        ),
        "time.advanced version=1.25.22 day=23 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        "perf.summary day=23 skipActive=13.53 skipHeld=134.43 toggles=1 hitches=396 top=FastTick topMaxMs=1631.53",
        _warehouse_rented(day=23, version="1.25.22"),
        _warehouse_fitted(day=23, version="1.25.22"),
    ]
    for offset, skip in enumerate(samples_in):
        rows.append(
            f"perf.summary day={24 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1518.25"
        )
    result = walk.walk_log(
        "\n".join(rows),
        expect_version="1.25.22",
        from_checkpoint="cp_03_hq_office",
        until_reason="wh_retail",
    )
    assert result.status == "fail"
    assert result.reason == "slow_clock"
    assert result.reason != "waiting_for_wh_retail"


def test_walk_growth_debt_passes_after_three_self_fund_days():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            f"day.rolled version={VERSION} day=69",
            f"day.rolled version={VERSION} day=70",
            f"day.rolled version={VERSION} day=71",
        ]
    )
    pending = walk.walk_log(
        "\n".join([_checkpoint_boot(day=68), f"day.rolled version={VERSION} day=69"]),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="growth_debt",
    )
    ready = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="growth_debt",
    )
    assert pending.status == "pending"
    assert pending.reason == "waiting_for_growth_debt"
    assert ready.status == "pass"
    assert ready.reason == "growth_debt"


def test_walk_growth_debt_passes_on_loan_taken():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            (
                f"loan.taken version={VERSION} day=68 amount=48540 "
                "dailyPayment=200 call=Dialogs.BankDialog.LoanRequest"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="growth_debt",
    )
    assert result.status == "pass"
    assert result.reason == "growth_debt"


def test_harvest_live_1_25_23_cp04_saturday_stop_without_session_start():
    """Harvest: 1.25.23 cp_04 load stopped Fourth Avenue 53 on Saturday with no in-session marketing.started."""
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=295 revenue=40415 profits=21593.28"
            ),
            f"day.rolled version={VERSION} day=69",
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=false g2=true g3=true g4=true g5=true ready=true "
                f"customers=306 revenue=41922 profits=24392.74"
            ),
            (
                f"marketing.stopped version={VERSION} day=69 street=ba:street_fourthavenue "
                f"number=53 call=UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency"
            ),
            (
                f"marketing.held version={VERSION} day=69 street=ba:street_fourthavenue "
                f"number=53 reason=g1"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="growth_debt",
    )
    assert result.reason != "alarm_wrong_store_stop"


def test_walk_growth_debt_fails_when_loan_denied_does_not_retry():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            (
                f"capex.held version={VERSION} day=68 target=m1-stamp "
                "tier=1 shortfall=48540 reason=loan_denied"
            ),
            f"day.rolled version={VERSION} day=69",
            f"day.rolled version={VERSION} day=70",
            f"day.rolled version={VERSION} day=71",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="growth_debt",
    )
    assert result.status == "fail"
    assert result.reason == "missing_growth_retry"


def _day1_phase_c_city(cp04_day: int = 46) -> str:
    return "\n".join(
        [
            _live_through_office(),
            _warehouse_rented(day=35),
            _warehouse_fitted(day=35),
            _slot_filled(day=36),
            _driver_seated(day=36),
            _pa_seated(day=36),
            _importer_bound(day=36),
            _pa_ready(day=36),
            _lm_seated(day=37),
            _warehouse_bound(day=37),
            _lm_ready(day=37),
            _import_delivered(day=38),
            _store_connected(day=38),
            _warehouse_supplied(day=38),
            _hub_rented(day=39),
            _hub_fitted(day=39),
            _hub_connected(day=40),
            _audit(41, 0),
            _health_ok(41),
            _audit(42, 0),
            _health_ok(42),
            _audit(43, 0),
            _health_ok(43),
            _retail_rented(day=44),
            _retail_fitted(day=44),
            *_retail_supply(day=44),
            _retail_guarded(day=45),
            _cp04_saved(day=cp04_day),
            f"day.rolled version={VERSION} day={cp04_day}",
        ]
    )


def test_walk_day1_growth_debt_does_not_pass_after_three_sales_days():
    log = "\n".join(
        [
            _intro(),
            _sales(),
            f"day.rolled version={VERSION} day=2",
            f"day.rolled version={VERSION} day=3",
            f"day.rolled version={VERSION} day=4",
            f"day.rolled version={VERSION} day=5",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        until_reason="growth_debt",
    )
    assert result.status != "pass"
    assert result.reason != "growth_debt"


def test_walk_day1_growth_debt_does_not_pass_on_early_store_loan():
    """Winner: missing Phase C city. A Store #2 loan.taken is not growth_debt."""
    log = "\n".join(
        [
            _intro(),
            _sales(),
            (
                f"loan.taken version={VERSION} day=5 amount=48540 "
                "dailyPayment=200 call=Dialogs.BankDialog.LoanRequest"
            ),
            f"day.rolled version={VERSION} day=5",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        until_reason="growth_debt",
    )
    assert result.status != "pass"
    assert result.reason != "growth_debt"


def test_walk_day1_growth_debt_stays_pending_until_three_days_after_cp04():
    pending = walk.walk_log(
        _day1_phase_c_city(),
        expect_version=VERSION,
        until_reason="growth_debt",
    )
    ready = walk.walk_log(
        "\n".join(
            [
                _day1_phase_c_city(),
                f"day.rolled version={VERSION} day=47",
                f"day.rolled version={VERSION} day=48",
                f"day.rolled version={VERSION} day=49",
            ]
        ),
        expect_version=VERSION,
        until_reason="growth_debt",
    )
    assert pending.status == "pending"
    assert pending.reason == "waiting_for_growth_debt"
    assert ready.status == "pass"
    assert ready.reason == "growth_debt"


def test_chain_day1_new_game_then_phase_c_city_then_growth_debt():
    """Chain: new game → sales → office profitable → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → retail.rented M1 → retail.fitted Competitive storage=12 interior=100 → store.named clothing flagship → supply.forecast cheap clothing → store.connected flagship → flagship g2=true → retail.guarded guards=2 shifts=2 skill=100 → checkpoint.saved cp_04_wh_retail → three post-mint days → reason=growth_debt."""
    walked = walk.walk_log(
        "\n".join(
            [
                _day1_phase_c_city(),
                f"day.rolled version={VERSION} day=47",
                f"day.rolled version={VERSION} day=48",
                f"day.rolled version={VERSION} day=49",
            ]
        ),
        expect_version=VERSION,
        until_reason="growth_debt",
    )
    assert walked.status == "pass"
    assert walked.reason == "growth_debt"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "office" in names
    assert "cp04" in names
    office_at = next(i for i, step in enumerate(walked.steps) if step.name == "office")
    cp04_at = next(i for i, step in enumerate(walked.steps) if step.name == "cp04")
    assert office_at < cp04_at


def test_walk_day1_growth_debt_passes_on_loan_taken_after_cp04():
    log = "\n".join(
        [
            _day1_phase_c_city(),
            (
                f"loan.taken version={VERSION} day=46 amount=48540 "
                "dailyPayment=200 call=Dialogs.BankDialog.LoanRequest"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        until_reason="growth_debt",
    )
    assert result.status == "pass"
    assert result.reason == "growth_debt"


def test_walk_day1_early_loan_still_waits_three_days_after_cp04():
    """Winner after the city: three post-mint days. The day-5 loan does not close."""
    early_loan = (
        f"loan.taken version={VERSION} day=5 amount=48540 "
        "dailyPayment=200 call=Dialogs.BankDialog.LoanRequest"
    )
    pending = walk.walk_log(
        "\n".join([_day1_phase_c_city(), early_loan]),
        expect_version=VERSION,
        until_reason="growth_debt",
    )
    ready = walk.walk_log(
        "\n".join(
            [
                _day1_phase_c_city(),
                early_loan,
                f"day.rolled version={VERSION} day=47",
                f"day.rolled version={VERSION} day=48",
                f"day.rolled version={VERSION} day=49",
            ]
        ),
        expect_version=VERSION,
        until_reason="growth_debt",
    )
    assert pending.status == "pending"
    assert pending.reason == "waiting_for_growth_debt"
    assert ready.status == "pass"
    assert ready.reason == "growth_debt"


def _factory_course(day: int = 68) -> str:
    return (
        f"course.taken version={VERSION} day={day} course=product-manufacturing "
        f"street= number=0 call=EducationHelper.Command_CompleteCourse"
    )


def _factory_rented(day: int = 68, size: str = "I1", bays: int = 2) -> str:
    return (
        f"factory.rented version={VERSION} day={day} street=ba:street_sixthavenue "
        f"number=12 size={size} bays={bays} type=ba:businesstype_factory "
        f"call=Helpers.BuildingHelper.RentBuilding"
    )


def test_walk_from_checkpoint_without_until_reason_does_not_force_factory_rented():
    log = "\n".join([_checkpoint_boot(day=68), _factory_course(), _factory_rented()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_day=80,
    )
    assert result.reason != "factory_rented"


def test_walk_from_checkpoint_stays_pending_until_factory_rented():
    log = _checkpoint_boot(day=68)
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_rented",
        until_day=80,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_factory_rented"


def test_walk_from_checkpoint_fails_factory_rent_without_diploma():
    log = "\n".join([_checkpoint_boot(day=68), _factory_rented()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_rented",
        until_day=80,
    )
    assert result.status == "fail"
    assert result.reason == "factory_no_diploma"


def test_walk_from_checkpoint_passes_factory_rented():
    log = "\n".join([_checkpoint_boot(day=68), _factory_course(), _factory_rented()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_rented",
        until_day=80,
    )
    assert result.status == "pass"
    assert result.reason == "factory_rented"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=factory_rented" in text


def test_walk_from_checkpoint_fails_h_series_factory():
    log = "\n".join(
        [_checkpoint_boot(day=68), _factory_course(), _factory_rented(size="H1", bays=1)]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_rented",
        until_day=80,
    )
    assert result.status == "fail"
    assert result.reason == "factory_h_series"


def test_walk_from_checkpoint_passes_p1_factory_lot():
    log = "\n".join(
        [_checkpoint_boot(day=68), _factory_course(), _factory_rented(size="P1", bays=2)]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_rented",
        until_day=80,
    )
    assert result.status == "pass"
    assert result.reason == "factory_rented"


def test_walk_from_checkpoint_passes_q1_factory_lot():
    log = "\n".join(
        [_checkpoint_boot(day=68), _factory_course(), _factory_rented(size="Q1", bays=2)]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_rented",
        until_day=80,
    )
    assert result.status == "pass"
    assert result.reason == "factory_rented"


def test_chain_checkpoint_load_then_factory_diploma_then_factory_rent():
    """Chain: cp_04 load → sales → product-manufacturing → factory.rented size=I1 → reason=factory_rented."""
    walked = walk.walk_log(
        "\n".join(
            [_checkpoint_boot(day=68), _factory_course(), _factory_rented(size="I1", bays=2)]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_rented",
        until_day=80,
    )
    assert walked.status == "pass"
    assert walked.reason == "factory_rented"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "sales" in names
    assert "factory" in names


def _factory_fitted(day: int = 77, size: str = "I1", pallets: int = 24, jewelry: int = 1) -> str:
    return (
        f"factory.fitted version={VERSION} day={day} street=ba:street_fourthstreet "
        f"number=46 size={size} design=ElectronicsFactory pallets={pallets} "
        f"jewelry={jewelry} recipe=RioodCXVJ0uweKLPcaRqCg== "
        f"call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
    )


def _pier7_bound(day: int = 77) -> str:
    return (
        f"importer.bound version={VERSION} day={day} street=ba:street_pier "
        f"number=7 employee=pa-5 hq=ba:street_firststreet 48 "
        f"call=Entities.ImportPartnership"
    )


def test_walk_from_checkpoint_without_until_reason_does_not_force_factory_fitted():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_day=90,
    )
    assert result.reason != "factory_fitted"


def test_walk_from_checkpoint_stays_pending_until_factory_fitted():
    log = "\n".join([_checkpoint_boot(day=68), _factory_course(), _factory_rented()])
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_fitted",
        until_day=90,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_factory_fitted"


def test_walk_from_checkpoint_stays_pending_until_pier_7_is_bound():
    log = "\n".join(
        [_checkpoint_boot(day=68), _factory_course(), _factory_rented(), _factory_fitted()]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_fitted",
        until_day=90,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_factory_fitted"


def test_walk_from_checkpoint_fails_industrial_factory_stamp():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            (
                f"factory.fitted version={VERSION} day=77 street=ba:street_fourthstreet "
                f"number=46 size=I1 design=Industrial pallets=42 jewelry=0 "
                f"recipe= call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet"
            ),
            _pier7_bound(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_fitted",
        until_day=90,
    )
    assert result.status == "fail"
    assert result.reason == "factory_wrong_design"


def test_walk_from_checkpoint_passes_factory_fitted():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_fitted",
        until_day=90,
    )
    assert result.status == "pass"
    assert result.reason == "factory_fitted"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=factory_fitted" in text


def test_walk_from_checkpoint_fails_zero_jewelry_factory_stamp():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(jewelry=0),
            _pier7_bound(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_fitted",
        until_day=90,
    )
    assert result.status == "fail"
    assert result.reason == "factory_short_stamp"


def test_walk_from_checkpoint_fails_factory_stamp_cash_hold():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            f"factory.fit.missed version={VERSION} day=76 reason=cash",
            f"day.rolled version={VERSION} day=90",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_fitted",
        until_day=90,
    )
    assert result.status == "fail"
    assert result.reason == "factory_stamp_cash"


def test_chain_checkpoint_load_then_factory_rent_then_jewelry_stamp_then_pier_7():
    """Chain: cp_04 load → sales → factory.rented → factory.fitted ElectronicsFactory → importer.bound pier 7 → reason=factory_fitted."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(day=68),
                _factory_course(),
                _factory_rented(size="I1", bays=2),
                _factory_fitted(),
                _pier7_bound(),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_fitted",
        until_day=90,
    )
    assert walked.status == "pass"
    assert walked.reason == "factory_fitted"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "sales" in names
    assert "factory" in names
    assert "factory_fit" in names
    assert "importer_bind" in names


def _factory_staffed(
    day: int = 78,
    workers: int = 4,
    shifts: int = 4,
    hours: str = "0-24",
    weekly: int = 42,
    bound: int = 4,
    target: int = 100,
) -> str:
    return (
        f"factory.staffed version={VERSION} day={day} street=ba:street_fourthstreet "
        f"number=46 workers={workers} shifts={shifts} hours={hours} weekly={weekly} "
        f"bound={bound} target={target} skill=ba:skill_factoryworker "
        f"call=ScheduleDay.AddWorkShift"
    )


def _factory_produced(day: int = 81, units: int = 15, skill: int = 0) -> str:
    return (
        f"factory.produced version={VERSION} day={day} street=ba:street_fourthstreet "
        f"number=46 units={units} skill={skill} item=ba:itemname_expensivejewelry "
        f"call=Helpers.BuildingHelper.CountResourcesInPallets"
    )


def _factory_raw(
    day: int = 89,
    target: int = 5040,
    gems_on_hand: int = 0,
    bands_on_hand: int = 0,
    gems_amount: int = 1800,
    bands_amount: int = 1800,
    invoice: float = 491159.0,
    cash: float = 538070.0,
    cap: str = "cash",
) -> str:
    return (
        f"factory.raw.ordered version={VERSION} day={day} street=ba:street_fourthstreet "
        f"number=46 target={target} gemsOnHand={gems_on_hand} bandsOnHand={bands_on_hand} "
        f"gemsAmount={gems_amount} bandsAmount={bands_amount} invoice={invoice} cash={cash} "
        f"cap={cap} call=Helpers.BuildingHelper.CountResourcesInPallets"
    )


def test_walk_from_checkpoint_without_until_reason_does_not_force_factory_staffed():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(),
            _factory_produced(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_day=100,
    )
    assert result.reason != "factory_staffed"


def test_walk_from_checkpoint_stays_pending_until_factory_staffed():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_staffed",
        until_day=100,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_factory_staffed"


def test_walk_from_checkpoint_stays_pending_until_jewelry_units_are_produced():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_staffed",
        until_day=100,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_factory_staffed"


def test_walk_from_checkpoint_fails_short_factory_cover():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(workers=3, shifts=3, weekly=56),
            _factory_produced(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_staffed",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "factory_short_cover"


def test_walk_from_checkpoint_fails_factory_hours_that_are_not_0_24():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(hours="8-16"),
            _factory_produced(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_staffed",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "factory_short_cover"


def test_walk_from_checkpoint_fails_zero_jewelry_units():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(),
            _factory_produced(units=0),
            f"day.rolled version={VERSION} day=100",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_staffed",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "missing_factory_produced"


def test_walk_from_checkpoint_passes_factory_staffed():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(),
            _factory_produced(),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_staffed",
        until_day=100,
    )
    assert result.status == "pass"
    assert result.reason == "factory_staffed"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=factory_staffed" in text


def test_chain_checkpoint_load_then_jewelry_stamp_then_247_staff_then_units():
    """Chain: cp_04 load → sales → factory.fitted → factory.staffed 4x6h 0-24 → factory.produced → reason=factory_staffed."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(day=68),
                _factory_course(),
                _factory_rented(size="I1", bays=2),
                _factory_fitted(),
                _pier7_bound(),
                _factory_staffed(),
                _factory_produced(units=22, skill=50),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_staffed",
        until_day=100,
    )
    assert walked.status == "pass"
    assert walked.reason == "factory_staffed"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "sales" in names
    assert "factory_fit" in names
    assert "importer_bind" in names
    assert "factory_staff" in names
    assert "factory_produce" in names


def test_walk_from_checkpoint_harvests_live_factory_produced_1586():
    """Harvest: 2026-12-27 soak produced 1586 Expensive Jewelry on factory pallets after 24/7 staff."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(day=68),
                _factory_course(),
                _factory_rented(size="I1", bays=2),
                _factory_fitted(),
                _pier7_bound(),
                _factory_staffed(),
                _factory_produced(day=89, units=1586, skill=33),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_staffed",
        until_day=100,
    )
    assert walked.status == "pass"
    assert walked.reason == "factory_staffed"
    produce = [step for step in walked.steps if step.name == "factory_produce" and step.status == "pass"]
    assert produce
    assert "units=1586" in produce[0].detail


def test_walk_from_checkpoint_stays_pending_until_factory_raw_stock():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(),
            _factory_produced(),
            _factory_raw(gems_on_hand=0, bands_on_hand=0),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_raw",
        until_day=100,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_factory_raw"


def test_walk_from_checkpoint_fails_stale_2160_raw_target():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(),
            _factory_produced(),
            _factory_raw(target=2160, gems_amount=2160, bands_amount=2160, invoice=587391.0, cap=""),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_raw",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "factory_raw_stale"


def test_walk_from_checkpoint_passes_factory_raw_after_monday_stock():
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(),
            _factory_produced(),
            _factory_raw(day=89, gems_on_hand=0, bands_on_hand=0),
            _factory_raw(day=92, gems_on_hand=1800, bands_on_hand=1800, gems_amount=5040, bands_amount=5040),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_raw",
        until_day=100,
    )
    assert result.status == "pass"
    assert result.reason == "factory_raw"


def test_chain_checkpoint_load_then_247_staff_then_weekly_raw_then_monday_stock():
    """Chain: cp_04 load → sales → factory.fitted → factory.staffed → factory.produced → factory.raw.ordered target=5040 → Monday stock → reason=factory_raw."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(day=68),
                _factory_course(),
                _factory_rented(size="I1", bays=2),
                _factory_fitted(),
                _pier7_bound(),
                _factory_staffed(),
                _factory_produced(units=1586, skill=33),
                _factory_raw(day=89, gems_on_hand=0, bands_on_hand=0),
                _factory_raw(day=92, gems_on_hand=1800, bands_on_hand=1800),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_raw",
        until_day=100,
    )
    assert walked.status == "pass"
    assert walked.reason == "factory_raw"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "factory_staff" in names
    assert "factory_produce" in names
    assert "factory_raw" in names


def test_walk_from_checkpoint_harvests_live_factory_raw_monday_92_1018():
    """Harvest: 2026-12-27 soak Monday day 92 refilled factory raws to 1018 after a cash-capped Pier 7 buy."""
    walked = walk.walk_log(
        "\n".join(
            [
                _checkpoint_boot(day=68),
                _factory_course(),
                _factory_rented(size="I1", bays=2),
                _factory_fitted(),
                _pier7_bound(),
                _factory_staffed(day=89),
                _factory_produced(day=89, units=1112, skill=24),
                _factory_raw(day=91, gems_on_hand=0, bands_on_hand=0, gems_amount=1097, bands_amount=1097, invoice=297787.13, cash=367935.2),
                _factory_raw(day=92, gems_on_hand=1018, bands_on_hand=1018, gems_amount=1018, bands_amount=1018, invoice=0.0, cash=29608.22),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_raw",
        until_day=100,
    )
    assert walked.status == "pass"
    assert walked.reason == "factory_raw"
    raw = [step for step in walked.steps if step.name == "factory_raw" and step.status == "pass"]
    assert raw
    assert "gemsOnHand=1018" in raw[-1].detail
    assert "bandsOnHand=1018" in raw[-1].detail


HOLD_REASONS = {
    "retail_guard_hold",
    "factory_raw_hold",
    "factory_produce_hold",
    "flagship_sales_hold",
    "cash_below_reserve",
}


def _day_rolled(day: int) -> str:
    return f"day.rolled version={VERSION} day={day}"


def _flagship_spend(day: int, sales: float) -> str:
    return (
        f"spend.store version={VERSION} day={day} street=ba:street_fifthavenue "
        f"number=57 kind=retail sales={sales} goods=0 wages=288.6586 rent=453 "
        f"marketing=0 theft=795.7028 license=0 ongoing=1537.3614 profit=-1537.361 "
        f"check=-1537.3614 gap=0.0004"
    )


def _flagship_guarded(day: int, guards: int = 2, shifts: int = 2, skill: int = 100) -> str:
    return (
        f"retail.guarded version={VERSION} day={day} street=ba:street_fifthavenue "
        f"number=57 type=ba:businesstype_clothingstore guards={guards} shifts={shifts} "
        f"skill={skill} lockers=2 call=Controllers.SecurityGuardLockerController.AssignEmployee"
    )


def _audit_reserve(day: int, cash_below: int) -> str:
    return (
        f"audit.summary version={VERSION} day={day} unconnected=0 emptySlots=0 dry=0 "
        f"mixed=0 unstaffed=0 missingPlans=1 cashBelowReserve={cash_below} pinMismatch=0 "
        f"bareLeases=0 unboundHr=0 healed=0"
    )


def _factory_raw_ready_ladder() -> list[str]:
    return [
        _checkpoint_boot(day=68),
        _factory_course(),
        _factory_rented(size="I1", bays=2),
        _factory_fitted(),
        _pier7_bound(),
        _factory_staffed(day=89),
        _factory_produced(day=89, units=1112, skill=24),
        _factory_raw(
            day=89,
            gems_on_hand=2502,
            bands_on_hand=2502,
            gems_amount=2502,
            bands_amount=2502,
            invoice=0.0,
            cash=27667.69,
        ),
    ]


def _walk_factory_raw(lines: list[str]):
    return walk.walk_log(
        "\n".join(lines),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_raw",
        until_day=100,
    )


def test_walk_factory_raw_fails_when_later_day_raws_hit_zero():
    result = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _factory_produced(day=90, units=1634, skill=26),
            _factory_raw(
                day=90,
                gems_on_hand=0,
                bands_on_hand=0,
                gems_amount=290,
                bands_amount=290,
                invoice=79179.57,
                cash=323810.2,
            ),
            _day_rolled(90),
        ]
    )
    assert result.status == "fail"
    assert result.reason == "factory_raw_hold"


def test_walk_factory_raw_fails_when_later_day_jewelry_units_stall():
    result = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _factory_produced(day=91, units=1872, skill=28),
            _factory_produced(day=92, units=1872, skill=30),
            _day_rolled(92),
        ]
    )
    assert result.status == "fail"
    assert result.reason == "factory_produce_hold"


def test_walk_factory_raw_fails_when_flagship_open_day_sales_are_zero():
    result = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _flagship_spend(day=84, sales=0),
            _day_rolled(84),
        ]
    )
    assert result.status == "fail"
    assert result.reason == "flagship_sales_hold"


def test_walk_factory_raw_fails_when_cash_falls_below_reserve():
    result = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _audit_reserve(day=86, cash_below=1),
            _day_rolled(86),
        ]
    )
    assert result.status == "fail"
    assert result.reason == "cash_below_reserve"


def test_walk_factory_raw_fails_when_later_day_has_no_retail_guarded():
    result = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _flagship_guarded(day=69),
            _day_rolled(70),
        ]
    )
    assert result.status == "fail"
    assert result.reason == "retail_guard_hold"


def test_walk_factory_raw_fails_when_later_guard_cover_drops():
    result = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _flagship_guarded(day=69),
            _flagship_guarded(day=70, guards=1, shifts=1, skill=45),
            _day_rolled(70),
        ]
    )
    assert result.status == "fail"
    assert result.reason == "retail_guard_hold"


def test_chain_ceo_log_then_daily_guard_cover_then_hold_window_fail():
    """Chain: ceo.log → daily guard cover → hold window fail.

    Winner when the factory_raw ladder is otherwise stocked: retail_guard_hold,
    not factory_raw pass.
    """
    walked = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _flagship_guarded(day=69),
            _day_rolled(70),
            _audit_reserve(day=70, cash_below=0),
        ]
    )
    assert walked.status == "fail"
    assert walked.reason == "retail_guard_hold"
    names = [step.name for step in walked.steps if step.status == "pass"]
    assert "factory_raw" in names


def test_chain_stocked_raws_then_empty_monday_morning_then_raw_hold():
    """Chain: factory.raw.ordered stock → later day gemsOnHand=0 → factory_raw_hold.

    Monday refill may start at 0, but a completed day with no stocked line fails.
    """
    walked = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _factory_produced(day=90, units=1634, skill=26),
            _factory_raw(day=90, gems_on_hand=312, bands_on_hand=312, gems_amount=598, bands_amount=598),
            _factory_raw(day=90, gems_on_hand=0, bands_on_hand=0, gems_amount=290, bands_amount=290),
            _day_rolled(90),
            _factory_produced(day=91, units=1872, skill=28),
            _factory_raw(day=91, gems_on_hand=0, bands_on_hand=0, gems_amount=1097, bands_amount=1097),
            _day_rolled(91),
        ]
    )
    assert walked.status == "fail"
    assert walked.reason == "factory_raw_hold"


def test_harvest_live_1_25_27_cp04_log_fails_hold_windows():
    """Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.27. Walk latched factory_raw on day 89.

    Live holes: 5th Avenue 57 sales=0 on day 68; one retail.guarded on day 69;
    cashBelowReserve=1 on day 86; factory raws 0 on day 90; jewelry units stall
    1872 on day 92. Winner on this replay: flagship_sales_hold.
    """
    walked = _walk_factory_raw(
        [
            _checkpoint_boot(day=68),
            _flagship_spend(day=68, sales=0),
            _flagship_guarded(day=69),
            _day_rolled(69),
            _flagship_spend(day=69, sales=0),
            _day_rolled(70),
            _factory_course(),
            _factory_rented(size="I1", bays=2),
            _factory_fitted(),
            _pier7_bound(),
            _factory_raw(
                day=80,
                gems_on_hand=0,
                bands_on_hand=0,
                gems_amount=1190,
                bands_amount=1190,
                invoice=344383.4415,
                cash=523350,
            ),
            _audit_reserve(day=85, cash_below=0),
            _factory_raw(
                day=85,
                gems_on_hand=2502,
                bands_on_hand=2502,
                gems_amount=2502,
                bands_amount=2502,
                invoice=0.0,
                cash=27667.69,
            ),
            _audit_reserve(day=86, cash_below=1),
            _factory_staffed(day=89),
            _factory_produced(day=89, units=1112, skill=24),
            _factory_produced(day=90, units=1634, skill=26),
            _factory_raw(day=90, gems_on_hand=0, bands_on_hand=0, gems_amount=290, bands_amount=290),
            _day_rolled(90),
            _factory_produced(day=91, units=1872, skill=28),
            _factory_raw(day=91, gems_on_hand=0, bands_on_hand=0, gems_amount=1097, bands_amount=1097),
            _day_rolled(91),
            _factory_produced(day=92, units=1872, skill=30),
            _factory_raw(
                day=92,
                gems_on_hand=1018,
                bands_on_hand=1018,
                gems_amount=1018,
                bands_amount=1018,
                invoice=0.0,
                cash=29608.22,
            ),
        ]
    )
    assert walked.status == "fail"
    assert walked.reason in HOLD_REASONS
    assert walked.reason == "flagship_sales_hold"


def test_walk_factory_raw_hold_windows_still_pass_when_cover_holds():
    result = _walk_factory_raw(
        [
            _checkpoint_boot(day=68),
            _flagship_spend(day=68, sales=5207),
            _flagship_guarded(day=68),
            _day_rolled(68),
            _flagship_spend(day=69, sales=15216),
            _flagship_guarded(day=69),
            _audit_reserve(day=69, cash_below=0),
            _day_rolled(69),
            _factory_course(),
            _factory_rented(size="I1", bays=2),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(day=89),
            _factory_produced(day=89, units=1112, skill=24),
            _factory_raw(day=89, gems_on_hand=2502, bands_on_hand=2502),
            _flagship_spend(day=89, sales=15501),
            _flagship_guarded(day=89),
            _audit_reserve(day=89, cash_below=0),
            _day_rolled(89),
            _factory_produced(day=90, units=1634, skill=26),
            _factory_raw(day=90, gems_on_hand=312, bands_on_hand=312),
            _flagship_spend(day=90, sales=14448),
            _flagship_guarded(day=90),
            _audit_reserve(day=90, cash_below=0),
            _day_rolled(90),
            _factory_produced(day=91, units=1872, skill=28),
            _factory_raw(day=91, gems_on_hand=222, bands_on_hand=222),
            _flagship_spend(day=91, sales=15163),
            _flagship_guarded(day=91),
            _audit_reserve(day=91, cash_below=0),
            _day_rolled(91),
            _factory_produced(day=92, units=2052, skill=30),
            _factory_raw(day=92, gems_on_hand=0, bands_on_hand=0, gems_amount=1258, bands_amount=1258),
            _factory_raw(
                day=92,
                gems_on_hand=1018,
                bands_on_hand=1018,
                gems_amount=1018,
                bands_amount=1018,
                invoice=0.0,
                cash=29608.22,
            ),
            _flagship_spend(day=92, sales=14800),
            _flagship_guarded(day=92),
            _audit_reserve(day=92, cash_below=0),
            _day_rolled(92),
        ]
    )
    assert result.status == "pass"
    assert result.reason == "factory_raw"


def test_walk_factory_raw_keeps_pass_when_cash_stays_at_or_above_reserve():
    result = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _audit_reserve(day=89, cash_below=0),
            _day_rolled(89),
        ]
    )
    assert result.status == "pass"
    assert result.reason == "factory_raw"


def test_harvest_live_1_25_28_daily_retail_guarded_days_69_70():
    """Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.28 wrote retail.guarded on day 69 and day 70."""
    day69 = (
        "retail.guarded version=1.25.28 day=69 street=ba:street_fifthavenue "
        "number=57 type=ba:businesstype_clothingstore guards=2 shifts=2 skill=100 "
        "lockers=2 call=Controllers.SecurityGuardLockerController.AssignEmployee"
    )
    day70 = (
        "retail.guarded version=1.25.28 day=70 street=ba:street_fifthavenue "
        "number=57 type=ba:businesstype_clothingstore guards=2 shifts=2 skill=100 "
        "lockers=2 call=Controllers.SecurityGuardLockerController.AssignEmployee"
    )
    assert day69 != day70
    walked = _walk_factory_raw(_factory_raw_ready_ladder() + [day69, day70])
    assert walked.status == "pass"
    assert walked.reason == "factory_raw"


def test_chain_cli_harvest_1_25_27_fails_flagship_sales_hold(tmp_path: Path):
    """Chain: ceo.log → Walk-Soak CLI → flagship_sales_hold.

    Winner on the harvested 1.25.27 replay: flagship_sales_hold, not factory_raw.
    """
    log_path = tmp_path / "ceo.log"
    log_path.write_text(
        "\n".join(
            [
                _checkpoint_boot(day=68),
                _flagship_spend(day=68, sales=0),
                _flagship_guarded(day=69),
                _day_rolled(69),
                _factory_course(),
                _factory_rented(size="I1", bays=2),
                _factory_fitted(),
                _pier7_bound(),
                _factory_staffed(day=89),
                _factory_produced(day=89, units=1112, skill=24),
                _factory_raw(
                    day=89,
                    gems_on_hand=2502,
                    bands_on_hand=2502,
                    gems_amount=2502,
                    bands_amount=2502,
                    invoice=0.0,
                    cash=27667.69,
                ),
            ]
        )
        + "\n",
        encoding="utf-8",
    )
    code = cli.main(
        [
            "--log",
            str(log_path),
            "--expect-version",
            VERSION,
            "--from-checkpoint",
            "cp_04_wh_retail",
            "--until-reason",
            "factory_raw",
            "--until-day",
            "100",
        ]
    )
    assert code != 0


def test_harvest_live_1_25_29_flagship_sales_hold_day_68():
    """Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.29 Walk fail.

    Load day 68 5th Avenue 57 sales=0 after agency.ordered due=69.
    Later open days 71, 73, and 81 also logged sales=0.
    """
    day68 = (
        "spend.store version=1.25.29 day=68 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=0 goods=0 wages=288.6586 rent=453 "
        "marketing=0 theft=760.7364 license=0 ongoing=1502.395 profit=-1502.395 "
        "check=-1502.395 gap=0"
    )
    result = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            day68,
            _flagship_spend(day=71, sales=0),
            _flagship_spend(day=73, sales=0),
            _flagship_spend(day=81, sales=0),
        ]
    )
    assert result.status == "fail"
    assert result.reason == "flagship_sales_hold"
    assert result.day == 68


def test_harvest_live_1_25_29_cashier_true_still_sales_zero_day_68():
    """Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.29+1639 Walk fail.

    retail.open logged cashier=true, then day 68 and day 69 5th Avenue 57
    sales=0. Wage moves were two guards and a cleaner; no cashier seat.
    """
    opened = (
        "retail.open version=1.25.29 day=68 street=ba:street_fifthavenue "
        "number=57 requirements=true showcase=561 cashier=true hours=8-22 price=0"
    )
    day68 = (
        "spend.store version=1.25.29 day=68 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=0 goods=0 wages=288.6586 rent=453 "
        "marketing=0 theft=941.3024 license=0 ongoing=1682.961 profit=-1682.961 "
        "check=-1682.961 gap=0"
    )
    day69 = (
        "spend.store version=1.25.29 day=69 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=0 goods=0 wages=289.3182 rent=453 "
        "marketing=0 theft=1710.948 license=0 ongoing=2453.2662 profit=-2453.266 "
        "check=-2453.2662 gap=0.0002"
    )
    assert "cashier=true" in opened
    result = _walk_factory_raw(_factory_raw_ready_ladder() + [opened, day68, day69])
    assert result.status == "fail"
    assert result.reason == "flagship_sales_hold"
    assert result.day == 68


def test_harvest_live_1_25_29_1641_poached_keep_flagship_sales_hold_day_68():
    """Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.29+1641 Walk fail.

    headcount.held cashiers=1, retail.open cashier=false, agency.ordered
    due=69, then day 68 5th Avenue 57 sales=0. The kept cashier was poached
    and being replaced, so reuse skipped and the load day never seated.
    """
    held = (
        "headcount.held version=1.25.29 day=68 cashiers=1 cleaners=7 dropped=0"
    )
    opened = (
        "retail.open version=1.25.29 day=68 street=ba:street_fifthavenue "
        "number=57 requirements=true showcase=561 cashier=false hours=8-22 price=0"
    )
    order = (
        "agency.ordered version=1.25.29 day=68 street=ba:street_fifthavenue "
        "number=57 skill=ba:skill_customerservice seat=batch agency=anderson "
        "price=500 days=1 candidates=1 due=69 hour=8"
    )
    day68 = (
        "spend.store version=1.25.29 day=68 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=0 goods=0 wages=288.6586 rent=453 "
        "marketing=0 theft=830.9983 license=0 ongoing=1572.6569 profit=-1572.657 "
        "check=-1572.6569 gap=-0.0001"
    )
    assert "cashiers=1" in held
    assert "cashier=false" in opened
    assert "due=69" in order
    result = _walk_factory_raw(
        _factory_raw_ready_ladder() + [held, opened, order, day68]
    )
    assert result.status == "fail"
    assert result.reason == "flagship_sales_hold"
    assert result.day == 68


def test_harvest_live_1_25_29_1643_flagship_sales_hold_day_71():
    """Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.29+1643 Walk fail.

    Load day 68 seated a hired cashier and sold 7848. Days 69 and 70 also
    sold. Day 71 retail.open cashier=true showcase=710, then sales=0.
    """
    day68 = (
        "spend.store version=1.25.29 day=68 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=7848 goods=2540.731 wages=398.2387 rent=453 "
        "marketing=0 theft=633.3207 license=0 ongoing=1484.5594 profit=3822.709 "
        "check=3822.7096 gap=-0.0006"
    )
    day69 = (
        "spend.store version=1.25.29 day=69 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=13204 goods=4066.114 wages=400.717 rent=453 "
        "marketing=0 theft=1173.211 license=0 ongoing=2026.928 profit=7110.958 "
        "check=7110.958 gap=0"
    )
    day70 = (
        "spend.store version=1.25.29 day=70 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=9862 goods=3045.825 wages=403.1995 rent=453 "
        "marketing=0 theft=1026.13 license=0 ongoing=1882.3295 profit=4933.846 "
        "check=4933.8455 gap=0.0005"
    )
    opened = (
        "retail.open version=1.25.29 day=71 street=ba:street_fifthavenue "
        "number=57 requirements=true showcase=710 cashier=true hours=8-22 price=0"
    )
    day71 = (
        "spend.store version=1.25.29 day=71 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=0 goods=0 wages=405.6856 rent=453 "
        "marketing=0 theft=914.1512 license=0 ongoing=1772.8368 profit=-1772.837 "
        "check=-1772.8368 gap=-0.0002"
    )
    assert "cashier=true" in opened
    result = _walk_factory_raw(
        _factory_raw_ready_ladder() + [day68, day69, day70, opened, day71]
    )
    assert result.status == "fail"
    assert result.reason == "flagship_sales_hold"
    assert result.day == 71


def test_harvest_live_1_25_29_1645_flagship_sales_hold_day_71():
    """Harvest: 2026-12-27 Wanda Tocco cp_04 1.25.29+1645 Walk fail.

    Days 68-70 sold. Day 71 retail.open cashier=true showcase=686
    regBags=0 totalBags=0, then sales=0. Every register was dry.
    """
    day68 = (
        "spend.store version=1.25.29 day=68 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=7905 goods=2558.987 wages=398.2387 rent=453 "
        "marketing=0 theft=799.3336 license=0 ongoing=1650.5723 profit=3695.441 "
        "check=3695.4407 gap=0.0003"
    )
    day69 = (
        "spend.store version=1.25.29 day=69 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=14010 goods=4326.595 wages=400.717 rent=453 "
        "marketing=0 theft=875.4318 license=0 ongoing=1729.1488 profit=7954.256 "
        "check=7954.2562 gap=-0.0002"
    )
    day70 = (
        "spend.store version=1.25.29 day=70 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=10923 goods=3350.811 wages=403.1997 rent=453 "
        "marketing=0 theft=1003.665 license=0 ongoing=1859.8647 profit=5712.324 "
        "check=5712.3243 gap=-0.0003"
    )
    opened = (
        "retail.open version=1.25.29 day=71 street=ba:street_fifthavenue "
        "number=57 requirements=true showcase=686 cashier=true hours=8-22 price=0 "
        "regBags=0 totalBags=0"
    )
    day71 = (
        "spend.store version=1.25.29 day=71 street=ba:street_fifthavenue "
        "number=57 kind=retail sales=0 goods=0 wages=405.6859 rent=453 "
        "marketing=0 theft=847.7366 license=0 ongoing=1706.4225 profit=-1706.423 "
        "check=-1706.4225 gap=-0.0005"
    )
    assert "cashier=true" in opened
    assert "regBags=0" in opened
    assert "totalBags=0" in opened
    result = _walk_factory_raw(
        _factory_raw_ready_ladder() + [day68, day69, day70, opened, day71]
    )
    assert result.status == "fail"
    assert result.reason == "flagship_sales_hold"
    assert result.day == 71


def _cashiers(
    day: int,
    cover: str = "8-22",
    registers: int = 2,
    wanted: int = 2,
    weekly: int = 49,
) -> str:
    shifts = 2 if cover == "8-22" else 1
    return (
        f"retail.cashiers version={VERSION} day={day} hour=8 street=ba:street_fifthavenue "
        f"number=57 district=ba:neighborhood_lowermanhattan hours=8-22 days=7 cover={cover} "
        f"shifts={shifts} registers={registers} wanted={wanted} cashiers=4 open=0 "
        f"peak=19 cap1=20 busy=17 served=8-22 weekly={weekly}"
    )


def _flagship_open(day: int, bags: int = 900) -> str:
    return (
        f"retail.open version={VERSION} day={day} hour=8 street=ba:street_fifthavenue "
        f"number=57 requirements=true showcase=1500 cashier=true hours=8-22 price=0 "
        f"regBags={bags} totalBags={bags}"
    )


def _flagship_health(day: int, miss: int = 0) -> str:
    status = "fail reason=marketing_miss" if miss else "pass reason=ok"
    return (
        f"health.check version={VERSION} day={day} emptySlots=0 drinkDry=0 salesZero=0 "
        f"marketingMiss={miss} mktMissFloor={miss} mktMissCap=1 status={status}"
    )


def _walk_flagship_cashiers(lines: list[str]):
    return walk.walk_log(
        "\n".join(lines),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="flagship_cashiers",
        until_day=90,
    )


def _cashier_days(start: int, end: int) -> list[str]:
    rows: list[str] = []
    for day in range(start, end + 1):
        rows += [_flagship_health(day), _cashiers(day), _flagship_open(day)]
        rows += [_flagship_spend(day=day, sales=30000), _day_rolled(day + 1)]
    return rows


def _cashier_load() -> list[str]:
    return [
        _checkpoint_boot(day=68),
        _flagship_health(68, miss=1),
        _cashiers(68, cover="8-15", registers=1),
        _flagship_open(68, bags=70),
        _flagship_spend(day=68, sales=7887),
        _day_rolled(69),
    ]


def test_walk_flagship_cashiers_waits_for_a_full_week():
    result = _walk_flagship_cashiers(_cashier_load() + _cashier_days(69, 74))
    assert (result.status, result.reason) == ("pending", "waiting_for_flagship_cashiers")


def test_chain_cp04_load_two_shift_cover_then_week_hold_passes():
    """Chain: cp_04 load → two-shift cover → extra register → seven-day hold → pass."""
    result = _walk_flagship_cashiers(_cashier_load() + _cashier_days(69, 75))
    assert (result.status, result.reason, result.day) == ("pass", "flagship_cashiers", 76)


def test_walk_flagship_cashiers_harvest_1_25_33_single_shift_never_passes():
    """Harvest: live 1.25.33 kept one cashier on 8-15 while 19 customers wanted two registers."""
    rows = _cashier_load()
    for day in range(69, 91):
        rows += [_cashiers(day, cover="8-15", registers=1), _flagship_spend(day, 14000), _day_rolled(day)]
    result = _walk_flagship_cashiers(rows)
    assert (result.status, result.reason) == ("fail", "missing_flagship_cashiers")


def test_walk_flagship_cashiers_needs_the_extra_register_when_wanted():
    rows = _cashier_load()
    for day in range(69, 80):
        rows += [_cashiers(day, registers=1, wanted=2), _flagship_spend(day, 20000), _day_rolled(day)]
    assert _walk_flagship_cashiers(rows).status == "pending"


def test_walk_flagship_cashiers_fails_when_cover_drops():
    rows = _cashier_load() + _cashier_days(69, 70)
    rows += [_cashiers(71, cover="8-15"), _flagship_spend(71, 9000), _day_rolled(72)]
    result = _walk_flagship_cashiers(rows + _cashier_days(72, 75))
    assert (result.status, result.reason, result.day) == ("fail", "flagship_cover_hold", 71)


def test_walk_flagship_cashiers_accepts_same_day_recovery():
    rows = _cashier_load() + _cashier_days(69, 70) + [_cashiers(71, cover="8-15")]
    rows += _cashier_days(71, 75)
    assert _walk_flagship_cashiers(rows).status == "pass"


def test_walk_flagship_cashiers_fails_on_dry_bags_miss_and_no_sales():
    base = _cashier_load() + _cashier_days(69, 70)
    cases = [
        (_flagship_open(71, bags=0), "flagship_bags_hold"),
        (_flagship_health(71, miss=1), "flagship_marketing_hold"),
        (_flagship_spend(71, 0), "flagship_sales_hold"),
    ]
    for line, reason in cases:
        early = _walk_flagship_cashiers(base + [line])
        assert (early.status, early.reason) == ("pending", "waiting_for_flagship_cashiers")
        assert f"soak.walk step={reason} status=fail day=71" in early.lines
        result = _walk_flagship_cashiers(base + [line] + _cashier_days(71, 75))
        assert (result.status, result.reason, result.day) == ("fail", reason, 71)


def test_walk_flagship_cashiers_reports_a_hold_at_the_ceiling():
    rows = _cashier_load() + [_flagship_spend(69, 0), _day_rolled(90)]
    result = _walk_flagship_cashiers(rows)
    assert (result.status, result.reason, result.day) == ("fail", "flagship_sales_hold", 69)


def test_walk_flagship_cashiers_overtime_alarms():
    result = _walk_flagship_cashiers(_cashier_load() + [_cashiers(69, weekly=56)])
    assert (result.status, result.reason) == ("fail", "alarm_overtime")


def _runway_hold(day: int, place: str = "street=ba:street_fifthavenue number=57") -> str:
    return (
        f"marketing.held version={VERSION} day={day} {place} reason=supply_runway "
        f"peak=38 floor90=68 peakSrc=actual_hourReports spawnPeak=49 promo=43 fitted=75 "
        f"onHand=687 need=1638 days=6 lift=1.399 item=ba:itemname_classiccheapmaleclothing "
        f"targetPromo=100"
    )


def test_walk_supply_runway_hold_is_a_marketing_hold():
    place = "street=ba:street_fourthavenue number=53"
    log = "\n".join(
        _supplied_ladder()
        + _hub_held()
        + [
            (
                f"store.health version={VERSION} place=ba:street_fourthavenue 53 "
                f"g1=true g2=true g3=true g4=true g5=true ready=true "
                f"customers=63 revenue=8631 profits=2945.935|3846.382|5897.597"
            ),
            _runway_hold(30, place),
            (
                f"spend.store version={VERSION} day=29 {place} kind=cost sales=8631 "
                f"goods=0 wages=2398.403 rent=335 marketing=0 theft=0 license=0 "
                f"ongoing=2733.403 profit=5897.597 check=5897.597 gap=0"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_guarded",
    )
    assert (result.status, result.reason) == ("pending", "waiting_for_retail_guarded")


def _held_cashiers(day: int) -> str:
    return (
        _cashiers(day, cover="8-15", registers=1, wanted=1)
        + " reason=supply_runway onHand=348 need=672 days=4 lift=3 "
        "item=ba:itemname_classiccheapmaleclothing queuedHours=21"
    )


def test_chain_cp04_runway_hold_then_tuesday_expansion_passes_day_79():
    """Chain: cp_04 load → supply_runway hold → Tuesday expansion → seven-day hold → pass."""
    rows = [_checkpoint_boot(day=68)]
    for day in range(68, 72):
        rows += [_flagship_health(day), _held_cashiers(day), _flagship_open(day, bags=70)]
        rows += [_flagship_spend(day=day, sales=14000), _day_rolled(day + 1)]
    waiting = _walk_flagship_cashiers(rows)
    assert (waiting.status, waiting.reason) == ("pending", "waiting_for_flagship_cashiers")

    rows += _cashier_days(72, 72) + [_runway_hold(73)] + _cashier_days(73, 78)
    result = _walk_flagship_cashiers(rows)
    assert (result.status, result.reason, result.day) == ("pass", "flagship_cashiers", 79)


def test_walk_supply_runway_hold_does_not_excuse_a_dry_day():
    rows = [_checkpoint_boot(day=68), _held_cashiers(68), _flagship_spend(day=68, sales=0)]
    result = _walk_flagship_cashiers(rows + [_day_rolled(69)] + _cashier_days(69, 75))
    assert (result.status, result.reason, result.day) == ("fail", "flagship_sales_hold", 68)


def _walk_flagship_sales(lines: list[str]):
    return walk.walk_log(
        "\n".join(lines),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="flagship_sales",
        until_day=100,
    )


def _flagship_sales_hold_days(start: int = 68, end: int = 87) -> list[str]:
    rows: list[str] = []
    for day in range(start, end + 1):
        rows.append(_flagship_spend(day=day, sales=7781 if day == start else 12000))
        rows.append(_flagship_guarded(day=day))
        rows.append(_day_rolled(day))
    return rows


def test_walk_flagship_sales_stays_pending_before_day_87():
    result = _walk_flagship_sales(
        [_checkpoint_boot(day=68), _flagship_spend(day=68, sales=7781), _day_rolled(68)]
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_flagship_sales"


def test_walk_flagship_sales_fails_when_open_day_sales_are_zero():
    result = _walk_flagship_sales(
        [
            _checkpoint_boot(day=68),
            _flagship_spend(day=68, sales=7781),
            _day_rolled(68),
            _flagship_spend(day=69, sales=0),
        ]
    )
    assert result.status == "fail"
    assert result.reason == "flagship_sales_hold"
    assert result.day == 69


def test_walk_flagship_sales_does_not_fail_cash_below_reserve():
    result = _walk_flagship_sales(
        [
            _checkpoint_boot(day=68),
            _flagship_spend(day=68, sales=7781),
            _audit_reserve(day=79, cash_below=1),
            _day_rolled(79),
        ]
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_flagship_sales"


def test_walk_flagship_sales_passes_after_day_87_when_open_days_sell():
    result = _walk_flagship_sales(
        [_checkpoint_boot(day=68)] + _flagship_sales_hold_days()
    )
    assert result.status == "pass"
    assert result.reason == "flagship_sales"
    assert result.day == 87


def test_harvest_live_1_25_31_10_factory_raw_fails_cash_below_reserve_day_79():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.10.

    Flagship sold every open day 68-86. Walk factory_raw still failed
    cash_below_reserve day 79. That cash hold stays 10.6a.4d.
    """
    result = _walk_factory_raw(
        _factory_raw_ready_ladder()
        + [
            _flagship_spend(day=68, sales=7781),
            _flagship_spend(day=78, sales=15755),
            _audit_reserve(day=79, cash_below=1),
            _day_rolled(79),
        ]
    )
    assert result.status == "fail"
    assert result.reason == "cash_below_reserve"
    assert result.day == 79


def test_harvest_live_1_25_31_10_flagship_sales_held_through_day_86():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.10.

    5th Avenue 57 sold every open day from load day 68 through day 86.
    Day 68 retail.open cashier=false then hire.cashier; sales still 7781.
    """
    day68_open = (
        "retail.open version=1.25.31.10 day=68 hour=8 street=ba:street_fifthavenue "
        "number=57 requirements=true showcase=561 cashier=false hours=8-22 price=0 "
        "regBags=70 totalBags=70"
    )
    assert "cashier=false" in day68_open
    result = _walk_flagship_sales(
        [_checkpoint_boot(day=68)]
        + _flagship_sales_hold_days(start=68, end=86)
        + [_flagship_spend(day=86, sales=14684)]
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_flagship_sales"


def test_chain_cp04_log_then_flagship_open_day_sales_then_hold():
    """Chain: cp_04 load → flagship open-day sales > 0 → hold window.

    Winner when cash falls below reserve on day 79 while sales hold:
    waiting_for_flagship_sales, not cash_below_reserve.
    """
    boot = _checkpoint_boot(day=68)
    sold = _flagship_spend(day=68, sales=7781)
    cash = _audit_reserve(day=79, cash_below=1)
    rolled = _day_rolled(79)
    held = _walk_flagship_sales([boot, sold, cash, rolled])
    assert held.status == "pending"
    assert held.reason == "waiting_for_flagship_sales"
    factory = _walk_factory_raw(
        _factory_raw_ready_ladder() + [sold, cash, rolled]
    )
    assert factory.status == "fail"
    assert factory.reason == "cash_below_reserve"


def test_chain_cli_flagship_sales_pass_after_day_87(tmp_path: Path):
    """Chain: ceo.log → Walk-Soak CLI → flagship_sales.

    Winner after day 87 with open-day sales held: flagship_sales.
    """
    log_path = tmp_path / "ceo.log"
    log_path.write_text(
        "\n".join([_checkpoint_boot(day=68)] + _flagship_sales_hold_days()) + "\n",
        encoding="utf-8",
    )
    code = cli.main(
        [
            "--log",
            str(log_path),
            "--expect-version",
            VERSION,
            "--from-checkpoint",
            "cp_04_wh_retail",
            "--until-reason",
            "flagship_sales",
            "--until-day",
            "100",
        ]
    )
    assert code == 0


def test_chain_cli_flagship_sales_fails_when_open_day_sales_are_zero(tmp_path: Path):
    """Chain: ceo.log → Walk-Soak CLI → flagship_sales_hold.

    Winner when day 69 flagship sales are 0: flagship_sales_hold.
    """
    log_path = tmp_path / "ceo.log"
    log_path.write_text(
        "\n".join(
            [
                _checkpoint_boot(day=68),
                _flagship_spend(day=68, sales=7781),
                _day_rolled(68),
                _flagship_spend(day=69, sales=0),
            ]
        )
        + "\n",
        encoding="utf-8",
    )
    code = cli.main(
        [
            "--log",
            str(log_path),
            "--expect-version",
            VERSION,
            "--from-checkpoint",
            "cp_04_wh_retail",
            "--until-reason",
            "flagship_sales",
            "--until-day",
            "100",
        ]
    )
    assert code != 0



# 10.6a.4d. Days 85 and 92 are Mondays.
_CAP_STOCK = {85: 1500, 86: 1000, 87: 300, 88: 0, 89: 0, 90: 0, 91: 0, 92: 1557, 93: 1077}


def _cap_order(day: int, due: int, stock: int, reason: str = "cash_reserve") -> str:
    line = _factory_raw(day=day, gems_on_hand=stock, bands_on_hand=stock, gems_amount=1557, bands_amount=1557)
    return f"{line} due={due} rawCapBy={reason}"


def _cap_clip(day: int, due: int, reason: str = "cash_reserve") -> str:
    return (
        f"factory.raw.capped version={VERSION} day={day} street=ba:street_fourthstreet number=46 "
        f"item=ba:itemname_uncutgemsexpensive due={due} avail=392536 need=635040 needTotal=1270080 "
        f"reserve=253197 pending=175263 rawCapBy={reason} needUnits=5040 buy=1557 invoice=196182 "
        f"debt=0 loanPayDay=0 suppressed=0"
    )


def _cap_week(end=93, stock=None, reason="cash_reserve", clip=True, below=0, staffed=87):
    stock = {**_CAP_STOCK, **(stock or {})}
    rows = [_checkpoint_boot(day=68), _factory_course(), _factory_rented(), _factory_fitted(), _pier7_bound()]
    units = 0
    for day in range(85, end + 1):
        monday = day - (day - 1) % 7
        if day == monday:
            rows.append(_cap_order(day, day, 0, reason))
            if clip:
                rows.append(_cap_clip(day, day, reason))
        rows.append(_flagship_guarded(day=day))
        rows.append(_day_rolled(day))
        rows.append(_audit_reserve(day=day, cash_below=1 if day == below else 0))
        rows.append(_cap_order(day, monday + 7, stock[day], reason))
        if clip:
            rows.append(_cap_clip(day, monday + 7, reason))
        if day >= staffed:
            units += 100 if day == staffed or stock.get(day - 1, 0) > 0 else 0
            rows.append(_factory_staffed(day=day))
            rows.append(_factory_produced(day=day, units=units))
    return rows


def _walk_cap(lines):
    return walk.walk_log(
        "\n".join(lines),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_raw_cap",
        until_day=100,
    )


def _starved(result):
    return [line for line in result.lines if line.startswith("soak.walk warn=factory_raw_starved ")]


def test_walk_raw_cap_waits_through_the_next_monday():
    result = _walk_cap(_cap_week(end=92))
    assert (result.status, result.reason) == ("pending", "waiting_for_factory_raw_cap")


def test_walk_raw_cap_excuses_midweek_stockout_with_warning():
    result = _walk_cap(_cap_week())
    assert (result.status, result.reason, result.day) == ("pass", "factory_raw_cap", 93)
    warns = _starved(result)
    assert len(warns) == 4
    assert warns[0] == (
        "soak.walk warn=factory_raw_starved day=88 buyDay=85 rawCapBy=cash_reserve "
        "avail=392536 need=1270080 reserve=253197 staffed=true followup=doctrine01_loan_review"
    )


def test_harvest_live_1_25_35_raw_cap_stall_logged_before_day_rolled_stays_pending():
    """Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.36.

    factory.produced day=89 (units flat at 1199) was written before day.rolled
    day=89, so the watcher judged the stall before scoring the dry day 88.
    """
    lines = _cap_week(end=88) + [
        "factory.raw.ordered version=1.25.36 day=89 street=ba:street_fourthstreet number=46 target=5040 "
        "gemsOnHand=0 bandsOnHand=0 gemsAmount=1609 bandsAmount=1609 invoice=432592.596918258 "
        "cash=683929.6 cap=cash call=Helpers.BuildingHelper.CountResourcesInPallets due=92 rawCapBy=cash_reserve",
        _factory_produced(day=89, units=200),
    ]
    result = _walk_cap(lines)
    assert (result.status, result.reason) == ("pending", "waiting_for_factory_raw_cap")
    result = _walk_cap(lines + [_flagship_guarded(day=89), _day_rolled(89)])
    assert (result.status, result.reason) == ("pending", "waiting_for_factory_raw_cap")
    assert "day=88 buyDay=85" in _starved(result)[0]


def test_walk_raw_cap_still_fails_early_logged_stall_once_the_day_closes():
    full = {day: 3000 for day in _CAP_STOCK}
    lines = _cap_week(end=88, stock=full) + [_factory_produced(day=89, units=200), _flagship_guarded(day=89), _day_rolled(89)]
    result = _walk_cap(lines)
    assert (result.status, result.reason, result.day) == ("fail", "factory_produce_hold", 89)


def test_walk_raw_cap_marks_unstaffed_stockout_without_loan_followup():
    result = _walk_cap(_cap_week(staffed=89))
    assert result.status == "pass"
    assert _starved(result)[0].endswith("staffed=false followup=none")
    assert _starved(result)[1].endswith("staffed=true followup=doctrine01_loan_review")


def test_walk_raw_cap_warns_when_stock_runs_out_during_the_day():
    lines = _cap_week(end=87) + [_cap_order(87, 92, 0), _flagship_guarded(day=88), _day_rolled(88)]
    result = _walk_cap(lines)
    assert result.status == "pending"
    assert "day=87 buyDay=85" in _starved(result)[0]


def test_walk_raw_cap_fails_cash_below_reserve_at_once():
    result = _walk_cap(_cap_week(end=86, below=86))
    assert (result.status, result.reason, result.day) == ("fail", "cash_below_reserve", 86)


def test_walk_raw_cap_fails_empty_tuesday_even_when_capped():
    result = _walk_cap(_cap_week(stock={86: 0}))
    assert (result.status, result.reason, result.day) == ("fail", "factory_raw_hold", 86)


def test_walk_raw_cap_fails_when_monday_delivery_brings_nothing():
    lines = [
        line.replace("gemsOnHand=0 bandsOnHand=0", "gemsOnHand=50 bandsOnHand=50")
        if "day=92 " in line and "due=92 " in line else line
        for line in _cap_week(stock={92: 0})
    ]
    result = _walk_cap(lines)
    assert (result.status, result.reason, result.day) == ("fail", "factory_raw_hold", 92)


def test_walk_raw_cap_fails_midweek_stockout_after_uncapped_buy():
    result = _walk_cap(_cap_week(reason="none", clip=False))
    assert (result.status, result.reason, result.day) == ("fail", "factory_raw_hold", 88)


def test_walk_raw_cap_fails_midweek_stockout_for_another_cap_reason():
    result = _walk_cap(_cap_week(reason="mov"))
    assert (result.status, result.reason, result.day) == ("fail", "factory_raw_hold", 88)


def test_walk_raw_cap_ignores_an_early_cap_that_was_later_lifted():
    lines = _cap_week(reason="none", clip=False)
    lines[5:5] = [_cap_order(84, 85, 0), _cap_clip(84, 85)]
    result = _walk_cap(lines)
    assert (result.status, result.reason, result.day) == ("fail", "factory_raw_hold", 88)


def test_walk_raw_cap_does_not_reuse_next_weeks_cap():
    lines = [
        line.replace("rawCapBy=cash_reserve", "rawCapBy=none") if "due=85 " in line else line
        for line in _cap_week()
    ]
    result = _walk_cap(lines)
    assert (result.status, result.reason, result.day) == ("fail", "factory_raw_hold", 88)


def test_walk_raw_cap_fails_cap_without_evidence():
    result = _walk_cap(_cap_week(clip=False))
    assert (result.status, result.reason) == ("fail", "factory_raw_evidence")
    broken = [line.replace(" reserve=253197", "") for line in _cap_week()]
    assert _walk_cap(broken).reason == "factory_raw_evidence"
    funded = [line.replace("avail=392536", "avail=2000000") for line in _cap_week()]
    assert _walk_cap(funded).reason == "factory_raw_evidence"


def test_walk_raw_cap_fails_production_stall_while_stocked():
    full = {day: 3000 for day in _CAP_STOCK}
    lines = _cap_week(stock=full, reason="none", clip=False)
    assert _walk_cap(lines).status == "pass"
    assert _starved(_walk_cap(lines)) == []
    stalled = [line.replace("units=300", "units=200") if "factory.produced" in line else line for line in lines]
    result = _walk_cap(stalled)
    assert (result.status, result.reason, result.day) == ("fail", "factory_produce_hold", 89)


def test_walk_raw_cap_fails_missing_audit_and_keeps_sales_hold():
    lines = [line for line in _cap_week() if not (line.startswith("audit.summary") and "day=89 " in line)]
    result = _walk_cap(lines)
    assert (result.status, result.reason, result.day) == ("fail", "missing_cash_audit", 89)
    result = _walk_cap(_cap_week(end=88) + [_flagship_spend(day=88, sales=0)])
    assert (result.status, result.reason) == ("fail", "flagship_sales_hold")


def test_walk_raw_cap_expires_without_a_factory():
    result = _walk_cap([_checkpoint_boot(day=68), _day_rolled(100)])
    assert (result.status, result.reason) == ("fail", "missing_factory_raw_cap")


def test_harvest_live_1_25_34_day_79_breach_fails_raw_cap():
    """Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.34. A Sunday-based reserve breached on Tuesday 79."""
    result = _walk_cap([
        _checkpoint_boot(day=68),
        _factory_raw(day=78, gems_amount=733, bands_amount=733, invoice=201724.5, cash=586504.1),
        _audit_reserve(day=78, cash_below=0),
        _factory_raw(day=78, gems_on_hand=733, bands_on_hand=733, gems_amount=733, bands_amount=733,
                     invoice=0.0, cash=74706.38),
        _day_rolled(79),
        _audit_reserve(day=79, cash_below=1),
    ])
    assert (result.status, result.reason, result.day) == ("fail", "cash_below_reserve", 79)


def test_chain_cli_weekly_raw_cover_cap_then_reserve_holds(tmp_path: Path):
    """Chain: weekly raw cover → Available cap → Monday cash stays at or above reserve → clip evidence.

    Winner when a capped week runs dry on Thursday: factory_raw_cap. The older
    factory_raw hold still fails the same log.
    """
    lines = _cap_week()
    assert _walk_factory_raw(lines).reason == "factory_raw_hold"
    log_path = tmp_path / "ceo.log"
    log_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    code = cli.main([
        "--log", str(log_path), "--expect-version", VERSION, "--from-checkpoint", "cp_04_wh_retail",
        "--until-reason", "factory_raw_cap", "--until-day", "100",
    ])
    assert code == 0


def _factory_bound(day: int = 90) -> str:
    return (
        f"factory.bound version={VERSION} day={day} street=ba:street_fourthstreet "
        f"number=46 employee=lm-factory hq=ba:street_thirdavenue 12 isFactory=true "
        f"call=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.ChangeLogisticsManager"
    )


def _factory_hub(day: int = 90) -> str:
    return (
        f"factory.hub version={VERSION} day={day} street=ba:street_fourthstreet "
        f"number=46 hub=Jewelrystore Hub 8 5th Avenue, Midtown "
        f"item=ba:itemname_expensivejewelry target=242 "
        f"call=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination"
    )


def _factory_live(day: int = 91, hub: int = 210, shelf: int = 33) -> str:
    return (
        f"factory.live version={VERSION} day={day} street=ba:street_fourthstreet "
        f"number=46 hub={hub} shelf={shelf} item=ba:itemname_expensivejewelry"
    )


def _factory_live_log(*, hub: int = 210, shelf: int = 33, bound: bool = True) -> str:
    rows = [
        _checkpoint_boot(day=68),
        _factory_course(),
        _factory_rented(),
        _factory_fitted(),
        _pier7_bound(),
        _factory_staffed(),
        _factory_produced(),
    ]
    if bound:
        rows.append(_factory_bound())
        rows.append(_factory_hub())
    rows.append(_factory_live(hub=hub, shelf=shelf))
    rows.append(f"day.rolled version={VERSION} day=91")
    return "\n".join(rows)


def test_walk_from_checkpoint_passes_factory_live():
    result = walk.walk_log(
        _factory_live_log(),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert result.status == "pass"
    assert result.reason == "factory_live"
    text = "\n".join(result.lines)
    assert "soak.walk status=pass reason=factory_live" in text


def test_harvest_live_1_27_2_factory_live_day_90_hub_233_shelf_9():
    """Harvest: 1.27.2 Wanda Tocco cp_04 day 90 factory.live hub=233 shelf=9."""
    result = walk.walk_log(
        _factory_live_log(hub=233, shelf=9),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert result.status == "pass"
    assert result.reason == "factory_live"
    text = "\n".join(result.lines)
    assert "hub=233" in text
    assert "shelf=9" in text


def test_harvest_live_1_27_2_factory_live_day_93_hub_242_shelf_191():
    """Harvest: 1.27.2 Wanda Tocco cp_04 day 93 factory.live hub=242 shelf=191."""
    result = walk.walk_log(
        _factory_live_log(hub=242, shelf=191),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert result.status == "pass"
    assert result.reason == "factory_live"
    text = "\n".join(result.lines)
    assert "hub=242" in text
    assert "shelf=191" in text


def test_walk_factory_live_fails_when_retail_shelf_is_empty():
    result = walk.walk_log(
        _factory_live_log(shelf=0),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "missing_factory_shelf"


def test_walk_factory_live_fails_when_hub_stock_is_empty():
    result = walk.walk_log(
        _factory_live_log(hub=0),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "missing_factory_hub"


def test_walk_factory_live_fails_when_factory_plan_is_unbound():
    result = walk.walk_log(
        _factory_live_log(bound=False),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "missing_factory_bound"


def test_walk_from_cp04_jewelry_hub_h1_is_not_warehouse_h_series():
    """Harvest: 1.27.2 cp_04 day 87 rented Jewelrystore Hub H1 after the import warehouse already existed."""
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            _factory_course(),
            _factory_rented(),
            _factory_fitted(),
            _pier7_bound(),
            _factory_staffed(),
            _factory_produced(day=87, units=622),
            (
                f"warehouse.rented version={VERSION} day=87 street=ba:street_twelfthstreet "
                f"number=26 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
            ),
            _factory_bound(day=87),
            _factory_hub(day=87),
            f"day.rolled version={VERSION} day=87",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert result.reason != "warehouse_h_series"
    assert result.status == "pending"
    assert result.reason == "waiting_for_factory_live"


def test_chain_checkpoint_load_then_factory_output_then_hub_then_retail_shelf():
    """Chain: cp_04 load → factory.produced → factory.bound → factory.hub → factory.live shelf.

    Winner: factory_live. Hub stock without a retail shelf stays a miss.
    """
    hub_log = "\n".join(
        [
            _factory_live_log(),
            (
                f"warehouse.rented version={VERSION} day=87 street=ba:street_twelfthstreet "
                f"number=26 size=H1 bays=1 call=Helpers.BuildingHelper.RentBuilding"
            ),
        ]
    )
    walked = walk.walk_log(
        hub_log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert walked.status == "pass"
    assert walked.reason == "factory_live"
    empty = walk.walk_log(
        _factory_live_log(shelf=0),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert empty.reason == "missing_factory_shelf"


def test_harvest_live_1_28_5_1_jewelry_g3_overwrite_alarms_selling_no_mkt():
    """Harvest: 1.28.5.2 cp_04 day 85-86. 8th Street 9 sold 1879.73 with a cover
    hold, then a later pulse wrote marketing.held reason=g3.

    Winner: alarm_selling_no_mkt. g3 is not a MarketingHolds reason.
    """
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"marketing.held version={VERSION} day=86 street=ba:street_eighthstreet "
                f"number=9 reason=cover"
            ),
            (
                f"store.health version={VERSION} place=ba:street_eighthstreet 9 "
                f"g1=true g2=false g3=true g4=true g5=true ready=false "
                f"customers=1 revenue=1879.73 profits=1232.992"
            ),
            (
                f"spend.store version={VERSION} day=85 street=ba:street_eighthstreet "
                f"number=9 kind=retail sales=1879.73 goods=0.084 wages=230.2337 rent=416 "
                f"marketing=0 theft=0.42 license=0 ongoing=646.6537 profit=1232.992 "
                f"check=1232.9923 gap=-0.0003"
            ),
            (
                f"marketing.held version={VERSION} day=86 street=ba:street_eighthstreet "
                f"number=9 reason=g3"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.status == "fail"
    assert result.reason == "alarm_selling_no_mkt"


def test_walk_jewelry_cover_hold_after_first_sale_does_not_alarm_selling_no_mkt():
    """After the first jewelry sale, a cover hold that stays cover is legal.

    Winner: not alarm_selling_no_mkt. Doctrine 07 marketing_miss may still fail
    health; that is alarm_health, not a missing campaign hold.
    """
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"marketing.held version={VERSION} day=86 street=ba:street_eighthstreet "
                f"number=9 reason=cover"
            ),
            (
                f"store.health version={VERSION} place=ba:street_eighthstreet 9 "
                f"g1=true g2=false g3=true g4=true g5=true ready=false "
                f"customers=1 revenue=1879.73 profits=1232.992"
            ),
            (
                f"spend.store version={VERSION} day=85 street=ba:street_eighthstreet "
                f"number=9 kind=retail sales=1879.73 goods=0.084 wages=230.2337 rent=416 "
                f"marketing=0 theft=0.42 license=0 ongoing=646.6537 profit=1232.992 "
                f"check=1232.9923 gap=-0.0003"
            ),
        ]
    )
    result = walk.walk_log(log, expect_version=VERSION)
    assert result.reason != "alarm_selling_no_mkt"


def test_chain_jewelry_zero_sales_skip_then_cover_hold_stays_off_selling_no_mkt():
    """Chain: jewelry rented → zero-sales skip → first selling day cover hold → walker keeps cover, not g3."""
    log = "\n".join(
        [
            _alarm_base(),
            (
                f"retail.rented version={VERSION} day=81 street=ba:street_eighthstreet "
                f"number=9 size=M1 type=ba:businesstype_jewelrystore"
            ),
            (
                f"marketing.usable version={VERSION} day=83 street=ba:street_eighthstreet "
                f"number=9 promo=37 peak=0 floor90=18 usable=20 staffed=20 fitted=75 "
                f"miss=false skip=zero_sales"
            ),
            (
                f"health.check version={VERSION} day=83 emptySlots=0 drinkDry=0 salesZero=0 "
                f"marketingMiss=0 mktMissFloor=0 mktMissCap=0 status=pass reason=ok"
            ),
            (
                f"marketing.held version={VERSION} day=86 street=ba:street_eighthstreet "
                f"number=9 reason=cover"
            ),
            (
                f"store.health version={VERSION} place=ba:street_eighthstreet 9 "
                f"g1=true g2=false g3=true g4=true g5=true ready=false "
                f"customers=1 revenue=1879.73 profits=1232.992"
            ),
            (
                f"spend.store version={VERSION} day=85 street=ba:street_eighthstreet "
                f"number=9 kind=retail sales=1879.73 goods=0.084 wages=230.2337 rent=416 "
                f"marketing=0 theft=0.42 license=0 ongoing=646.6537 profit=1232.992 "
                f"check=1232.9923 gap=-0.0003"
            ),
        ]
    )
    walked = walk.walk_log(log, expect_version=VERSION)
    assert walked.reason != "alarm_selling_no_mkt"


def _jewelry_rented(day: int = 89) -> str:
    return (
        f"retail.rented version={VERSION} day={day} street=ba:street_eighthstreet "
        f"number=9 size=M1 neighborhood=ba:neighborhood_lowermanhattan "
        f"type=ba:businesstype_jewelrystore call=Helpers.BuildingHelper.RentBuilding"
    )


def _jewelry_health(*, g2: str, day: int = 95) -> str:
    return (
        f"store.health version={VERSION} day={day} place=ba:street_eighthstreet 9 "
        f"g1=true g2={g2} g3=true g4=true g5=true ready=false "
        f"customers=43 revenue=86843.68 profits=92196.76|90144.04|80191.85"
    )


def test_walk_jewelry_g2_passes_when_the_jewelry_store_is_stocked():
    log = "\n".join(
        [
            _factory_live_log(),
            _jewelry_rented(),
            _jewelry_health(g2="true", day=96),
            f"day.rolled version={VERSION} day=96",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="jewelry_g2",
        until_day=100,
    )
    assert result.status == "pass"
    assert result.reason == "jewelry_g2"


def test_walk_jewelry_g2_stays_pending_while_cheap_jewelry_is_missing():
    log = "\n".join(
        [
            _factory_live_log(),
            _jewelry_rented(),
            _jewelry_health(g2="false", day=94),
            f"day.rolled version={VERSION} day=94",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="jewelry_g2",
        until_day=100,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_jewelry_g2"


def test_harvest_live_1_28_5_2_jewelry_g2_stuck_fails_walk():
    """Harvest: 1.28.5.2 cp_04 day 95. 8th Street 9 g2=false, then stuck."""
    log = "\n".join(
        [
            _factory_live_log(),
            _jewelry_rented(),
            _jewelry_health(g2="false", day=95),
            (
                f"autopilot.paused version={VERSION} reason=stuck gate=g2 "
                f"place=ba:street_eighthstreet 9"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="jewelry_g2",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "stuck"


def test_chain_factory_live_then_jewelry_g2():
    # Chain: factory_live → jewelry rented → cheap jewelry on shelf → jewelry g2 true
    live = walk.walk_log(
        _factory_live_log(),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    assert live.status == "pass"
    waiting = walk.walk_log(
        "\n".join([_factory_live_log(), _jewelry_rented(), _jewelry_health(g2="false")]),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="jewelry_g2",
        until_day=100,
    )
    assert waiting.reason == "waiting_for_jewelry_g2"
    stocked = walk.walk_log(
        "\n".join(
            [
                _factory_live_log(),
                _jewelry_rented(),
                _jewelry_health(g2="true", day=96),
            ]
        ),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="jewelry_g2",
        until_day=100,
    )
    # Winner: jewelry g2 true after factory_live.
    assert stocked.status == "pass"
    assert stocked.reason == "jewelry_g2"


def test_harvest_live_1_28_5_3_cp04_day70_tick_over_1011_fails_jewelry_g2():
    """Harvest: 1.28.5.3 Wanda Tocco cp_04 day 70 BizTick topMaxMs=1216.05.

    Winner: alarm_tick. Sales already passed; jewelry g2 had not opened yet.
    Load-day 68 hitch is skipped. Day 70 RunAutopilot 630.88 Telemetry 526.79.
    """
    log = "\n".join(
        [
            _checkpoint_boot(day=68),
            f"run.manifest version={VERSION} dirty=false checkpoint=cp_04_wh_retail loadDay=68",
            _perf(68, "BizTick", 1896.35, 368),
            _perf(70, "BizTick", 1216.05, 4),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="jewelry_g2",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "alarm_tick"


def test_walk_jewelry_g2_passes_after_midnight_false_then_post_truck_true():
    """Harvest: 1.28.5.3 day 94 midnight g2=false, then hour 8 g2=true.

    Winner: jewelry_g2. A pre-truck midnight read is not the day's open.
    """
    log = "\n".join(
        [
            _factory_live_log(),
            _jewelry_rented(),
            _jewelry_health(g2="false", day=94),
            _jewelry_health(g2="true", day=94),
            f"day.rolled version={VERSION} day=95",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="jewelry_g2",
        until_day=100,
    )
    assert result.status == "pass"
    assert result.reason == "jewelry_g2"


def test_harvest_live_1_28_5_3_jewelry_g2_stuck_after_cheap_shelf_fails_walk():
    """Harvest: 1.28.5.3 Wanda Tocco cp_04 day 95.

    Cheap jewelry imported on day 90 (amount=207) and the shelf held 73 at
    hour 2 on day 95, then sold through to 0 by close. Morning store.health
    stayed g2=false. Winner: stuck gate=g2.
    """
    log = "\n".join(
        [
            _factory_live_log(),
            _jewelry_rented(),
            _jewelry_health(g2="false", day=95),
            (
                f"autopilot.paused version={VERSION} reason=stuck gate=g2 "
                f"place=ba:street_eighthstreet 9"
            ),
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="jewelry_g2",
        until_day=100,
    )
    assert result.status == "fail"
    assert result.reason == "stuck"


def test_harvest_live_1_28_5_3_jewelry_g2_passes_after_cheap_shelf():
    """Harvest: 1.28.5.3 Wanda Tocco cp_04 day 93.

    Midnight cheapjewelry=0, hour 2 shelf 604, hour 8 g2=true.
    Winner: jewelry_g2. No stuck pause.
    """
    log = "\n".join(
        [
            _factory_live_log(),
            _jewelry_rented(),
            _jewelry_health(g2="false", day=93),
            _jewelry_health(g2="true", day=93),
            f"day.rolled version={VERSION} day=94",
        ]
    )
    result = walk.walk_log(
        log,
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="jewelry_g2",
        until_day=100,
    )
    assert result.status == "pass"
    assert result.reason == "jewelry_g2"
