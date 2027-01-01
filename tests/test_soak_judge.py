"""Soak outcome judge: false-green patterns from the Dec 2025 sales cliff."""

from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
JUDGE_PATH = REPO / "script" / "soak_judge.py"


def _load(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


judge = _load("soak_judge", JUDGE_PATH)


def test_baseline_new_game_with_sales_passes():
    """Harvest: 1.18.7.1 spike day-3 profit — sales are the outcome lock."""
    log = """
mod.loaded version=1.18.7.1 build=3682
spend.store version=1.18.7.1 day=1 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
spend.store version=1.18.7.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
spend.store version=1.18.7.1 day=3 street=ba:street_seventhavenue number=15 kind=retail sales=1320 goods=200 wages=40 rent=87 marketing=0 theft=0 license=0 ongoing=127 profit=951 check=993 gap=-42
store.health version=1.18.7.1 place=ba:street_seventhavenue 15 g1=true g2=true g3=true g4=true g5=true ready=true customers=48 revenue=1320 profits=951
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.18.7.1")
    assert result.status == "pass"
    assert result.reason == "sales"
    assert result.max_day == 3
    assert result.max_sales == 1320


def test_pass_day_is_first_selling_day_not_later_session_day():
    log = """
mod.loaded version=1.18.7.1 build=3682
spend.store version=1.18.7.1 day=2 street=ba:street_seventhavenue number=30 kind=retail sales=1298 goods=340 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=958 check=958 gap=0
spend.store version=1.18.7.1 day=3 street=ba:street_seventhavenue number=30 kind=retail sales=1459 goods=380 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=1077 check=1077 gap=0
day.rolled version=1.18.7.1 day=8
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.18.7.1")
    assert result.status == "pass"
    assert result.reason == "sales"
    assert result.max_day == 2
    assert result.max_sales == 1298
    line = judge.format_judgment(result)
    assert "day=2" in line
    assert "sales=1298" in line
    assert "day=8" not in line


def test_staffed_with_zero_revenue_fails():
    """Harvest: g3=true + revenue=0 looked green and sold nothing."""
    log = """
mod.loaded version=1.20.2.6 build=3682
hire.cashier version=1.20.2.6 day=2 street=ba:street_seventhavenue number=15
store.health version=1.20.2.6 place=ba:street_seventhavenue 15 g1=true g2=true g3=true g4=false g5=false ready=false customers=0 revenue=0 profits=
spend.store version=1.20.2.6 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
store.health version=1.20.2.6 place=ba:street_seventhavenue 15 g1=true g2=true g3=true g4=false g5=false ready=false customers=0 revenue=0 profits=
spend.store version=1.20.2.6 day=3 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
store.health version=1.20.2.6 place=ba:street_seventhavenue 15 g1=true g2=true g3=true g4=false g5=false ready=false customers=0 revenue=0 profits=
""".strip()
    result = judge.judge_log(log, day_limit=6)
    assert result.status == "fail"
    assert result.reason == "staffed_no_revenue"


def test_hire_every_morning_with_no_sales_fails():
    """Harvest: endless hire.cashier while revenue stayed 0."""
    log = """
mod.loaded version=1.20.1 build=3682
hire.cashier version=1.20.1 day=2
hire.cashier version=1.20.1 day=3
hire.cashier version=1.20.1 day=4
hire.cashier version=1.20.1 day=5
hire.cashier version=1.20.1 day=6
spend.store version=1.20.1 day=6 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6)
    assert result.status == "fail"
    assert result.reason == "hire_no_sales"


def test_empty_display_with_goods_and_no_sales_fails():
    """Harvest: displayCap=0 with units on hand and zero sales."""
    log = """
mod.loaded version=1.20.2.6 build=3682
shelf.box version=1.20.2.6 day=4 street=ba:street_seventhavenue number=15 item=ba:itemname_gift units=65 displayCap=0 boxSize=1 boxes=65
spend.store version=1.20.2.6 day=4 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
spend.store version=1.20.2.6 day=5 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
spend.store version=1.20.2.6 day=6 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6)
    assert result.status == "fail"
    assert result.reason == "empty_display"


def test_early_days_without_sales_stay_pending():
    log = """
mod.loaded version=1.18.7.1 build=3682
spend.store version=1.18.7.1 day=1 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
spend.store version=1.18.7.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6)
    assert result.status == "pending"
    assert result.reason == "waiting_for_sales"


def test_empty_log_stays_pending_so_watch_can_start_before_the_game():
    bare = judge.judge_log("", day_limit=6)
    assert bare.status == "pending"
    assert bare.reason == "waiting_for_sales"
    # --expect-version must not fail before mod.loaded exists (start watch, then new game).
    early = judge.judge_log("", day_limit=6, expect_version="1.18.7.1")
    assert early.status == "pending"
    assert early.reason == "waiting_for_sales"


def test_watch_slice_without_new_boot_stays_pending_even_if_old_sales_existed():
    # New bytes after --watch start: empty or chatter without mod.loaded.
    result = judge.judge_log("", day_limit=6, expect_version="1.18.7.1", require_boot=True)
    assert result.status == "pending"
    assert result.reason == "waiting_for_boot"
    chatter = "needs.held version=1.18.7.1 day=1\n"
    result = judge.judge_log(chatter, day_limit=6, expect_version="1.18.7.1", require_boot=True)
    assert result.status == "pending"
    assert result.reason == "waiting_for_boot"


def test_watch_slice_scores_only_the_new_boot():
    stale_and_new = """
mod.loaded version=1.18.7.1 build=3682
spend.store version=1.18.7.1 day=3 street=ba:street_seventhavenue number=15 kind=retail sales=1299 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=900 check=900 gap=0
mod.loaded version=1.18.7.1 build=3682
spend.store version=1.18.7.1 day=2 street=ba:street_seventhavenue number=20 kind=retail sales=0 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
""".strip()
    # Without require_boot, old sales would pass; with boot, only last session (sales=0) is pending.
    whole = judge.judge_log(stale_and_new, day_limit=6, require_boot=False)
    assert whole.status == "pass"
    session = judge.session_from_last_boot(stale_and_new)
    result = judge.judge_log(session, day_limit=6, expect_version="1.18.7.1", require_boot=True)
    assert result.status == "pending"
    assert result.max_sales == 0.0


def test_wrong_version_fails_when_expected():
    log = """
mod.loaded version=1.18.7 build=3682
spend.store version=1.18.7 day=3 street=ba:street_seventhavenue number=15 kind=retail sales=900 goods=100 wages=40 rent=87 marketing=0 theft=0 license=0 ongoing=127 profit=673 check=673 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.18.7.1")
    assert result.status == "fail"
    assert result.reason == "wrong_version"


def test_boot_without_version_line_stays_pending_until_sales_need_version():
    log = """
spend.store version=1.18.7.1 day=1 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.18.7.1")
    assert result.status == "pending"


def test_chain_mod_loaded_to_sales_verdict():
    """Chain: mod.loaded → day rolls → spend.store → judge."""
    # Chain: mod.loaded → spend.store → judge
    lines = [
        "mod.loaded version=1.21.1 build=3682",
        "day.rolled version=1.21.1 day=1",
        "day.rolled version=1.21.1 day=2",
        "day.rolled version=1.21.1 day=3",
        (
            "spend.store version=1.21.1 day=3 street=ba:street_seventhavenue number=15 "
            "kind=retail sales=500 goods=50 wages=0 rent=87 marketing=0 theft=0 "
            "license=0 ongoing=87 profit=363 check=363 gap=0"
        ),
    ]
    parsed = judge.parse_log("\n".join(lines))
    assert parsed.version == "1.21.1"
    assert parsed.max_day >= 3
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.21.1")
    assert result.status == "pass"
    assert result.max_sales == 500.0


def test_frame0_cashier_exception_and_verify_kept_false_with_zero_sales_fails():
    """Harvest: 1.21.2.4 frame-0 CashierBridge NRE + ops.verified kept=false + sales=0."""
    log = """
mod.loaded version=1.21.2.4 build=3682
layout.loaded version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 type=ba:businesstype_giftshop layout=GiftShopWholesalers open=true call=BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet
block.named version=1.21.2.4 day=1 where=ops slug=ops-station-not-initialized-frame0 street=ba:street_seventhavenue number=15
crash.caught version=1.21.2.4 where=CashierBridge.Live.1 type=NullReferenceException slug=UNHANDLED day=1 payload= trail=TrySceneLoad>TryOps>TryCashier message=Object_reference_not_set stack=
cashier.missed version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 reason=exception
cleaner.missed version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 reason=ops-station-not-initialized-frame0
ops.assigned version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 cleaner=Cleaner guard= uniforms=false
hire.cashier version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15
ops.verified version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 cleaner=Cleaner shift=false person=false type= uniform=nopreset kept=false
staff.held version=1.21.2.4 day=1 employees=2 raised=0 aged=0 complaints=0 poach=0 sick=0
spend.store version=1.21.2.4 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
spend.store version=1.21.2.4 day=3 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.4")
    assert result.status == "fail"
    assert result.reason == "cashier_exception"


def test_cashier_missed_exception_fails_even_before_day_limit():
    log = """
mod.loaded version=1.21.2.4 build=3682
cashier.missed version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 reason=exception
spend.store version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6)
    assert result.status == "fail"
    assert result.reason == "cashier_exception"


def test_bridge_crash_outranks_sales_pass():
    """An AssignEmployee NRE is not a green soak even if a later spend line has sales."""
    log = """
mod.loaded version=1.21.2.4 build=3682
crash.caught version=1.21.2.4 where=CashierBridge.Live.1 type=NullReferenceException slug=UNHANDLED day=1 payload= trail=TryCashier message=nre stack=
spend.store version=1.21.2.4 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=900 goods=100 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=713 check=713 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.4")
    assert result.status == "fail"
    assert result.reason == "cashier_exception"


def test_ops_verified_kept_false_with_zero_sales_fails():
    """Harvest: cleaner/cashier verify lost (kept=false) while the store never sold."""
    log = """
mod.loaded version=1.21.2.4 build=3682
hire.cashier version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15
ops.verified version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 cleaner=Cleaner shift=false person=false type= uniform=nopreset kept=false
spend.store version=1.21.2.4 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
spend.store version=1.21.2.4 day=3 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6)
    assert result.status == "fail"
    assert result.reason == "ops_verify_lost"


def test_ghost_staff_held_after_verify_lost_fails():
    """Harvest: staff.held employees>0 after ops.verified kept=false and still no sales."""
    log = """
mod.loaded version=1.21.2.4 build=3682
hire.cashier version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15
ops.verified version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 cleaner=Cleaner shift=false person=false type= uniform=nopreset kept=false
staff.held version=1.21.2.4 day=1 employees=2 raised=0 aged=0 complaints=0 poach=0 sick=0
spend.store version=1.21.2.4 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6)
    assert result.status == "fail"
    assert result.reason == "ghost_staff"


def test_frame0_cleaner_missed_instead_of_retry_fails():
    """Harvest: TryCleaner used Cashier.Retry → permanent cleaner.missed on frame0."""
    log = """
mod.loaded version=1.21.2.4 build=3682
cleaner.missed version=1.21.2.4 day=1 street=ba:street_seventhavenue number=15 reason=ops-station-not-initialized-frame0
spend.store version=1.21.2.4 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=-87 check=-87 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6)
    assert result.status == "fail"
    assert result.reason == "frame0_cleaner_miss"


def test_ops_verified_kept_true_with_sales_still_passes():
    log = """
mod.loaded version=1.21.1 build=3682
ops.verified version=1.21.1 day=1 street=ba:street_seventhavenue number=15 cleaner=Cleaner shift=true person=true type=CleaningEmployee uniform=preset kept=true
spend.store version=1.21.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=965 goods=200 wages=40 rent=87 marketing=0 theft=0 license=0 ongoing=127 profit=638 check=638 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.1")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_chain_frame0_crash_to_named_fail():
    # Chain: mod.loaded → crash.caught CashierBridge → judge cashier_exception
    lines = [
        "mod.loaded version=1.21.2.4 build=3682",
        (
            "crash.caught version=1.21.2.4 where=CashierBridge.Live.1 "
            "type=NullReferenceException slug=UNHANDLED day=1 payload= "
            "trail=TryCashier message=nre stack="
        ),
        (
            "spend.store version=1.21.2.4 day=2 street=ba:street_seventhavenue number=15 "
            "kind=retail sales=0 goods=0 wages=0 rent=87 marketing=0 theft=0 "
            "license=0 ongoing=87 profit=-87 check=-87 gap=0"
        ),
    ]
    parsed = judge.parse_log("\n".join(lines))
    assert any("CashierBridge" in c.get("where", "") for c in parsed.crashes)
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.21.2.4")
    assert result.status == "fail"
    assert result.reason == "cashier_exception"


def test_transition_hold_then_sales_still_passes():
    """18.2b: mid-fade / not-inside hold is not a soak fail when sales land."""
    log = """
mod.loaded version=1.21.2.1 build=3682
block.named version=1.21.2.1 day=1 where=layout slug=transition street=ba:street_seventhavenue number=15
block.named version=1.21.2.1 day=1 where=layout slug=not-inside street=ba:street_seventhavenue number=15
layout.loaded version=1.21.2.1 day=1 street=ba:street_seventhavenue number=15 type=ba:businesstype_giftshop layout=GiftShopWholesalers open=true call=BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet
spend.store version=1.21.2.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1443 goods=200 wages=40 rent=87 marketing=0 theft=0 license=0 ongoing=127 profit=1016 check=1016 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.1")
    assert result.status == "pass"
    assert result.reason == "sales"
    assert result.max_day == 2
    assert result.max_sales == 1443.0


def test_starterbridge_live_crash_fails_as_scene_load_exception():
    """18.2b harvest: LoadBusinessLayoutSet / Live crash mid-enter is never a green soak."""
    log = """
mod.loaded version=1.21.2.1 build=3682
crash.caught version=1.21.2.1 where=StarterBridge.Live.1 type=NullReferenceException slug=UNHANDLED day=1 payload= trail=TrySceneLoad message=nre stack=
spend.store version=1.21.2.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=900 goods=100 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=713 check=713 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.1")
    assert result.status == "fail"
    assert result.reason == "scene_load_exception"


def test_tryscene_load_crash_fails_even_with_later_sales():
    log = """
mod.loaded version=1.21.2.1 build=3682
crash.caught version=1.21.2.1 where=LiveDump.TrySceneLoad.1 type=Exception slug=UNHANDLED day=1 payload= trail=TrySceneLoad message=fade stack=
spend.store version=1.21.2.1 day=3 street=ba:street_seventhavenue number=15 kind=retail sales=500 goods=50 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=363 check=363 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.1")
    assert result.status == "fail"
    assert result.reason == "scene_load_exception"


def test_chain_transition_hold_to_sales_pass():
    # Chain: mod.loaded → layout transition hold → spend.store → judge pass
    lines = [
        "mod.loaded version=1.21.2.1 build=3682",
        (
            "block.named version=1.21.2.1 day=1 where=layout slug=transition "
            "street=ba:street_seventhavenue number=15"
        ),
        (
            "spend.store version=1.21.2.1 day=2 street=ba:street_seventhavenue number=15 "
            "kind=retail sales=1200 goods=100 wages=0 rent=87 marketing=0 theft=0 "
            "license=0 ongoing=87 profit=1013 check=1013 gap=0"
        ),
    ]
    parsed = judge.parse_log("\n".join(lines))
    assert parsed.version == "1.21.2.1"
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.21.2.1")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_rearm_storm_fails_even_with_sales():
    """Harvest 18.2b.4b: immediate-refusal breaker trips — thrash is not a green soak."""
    log = """
mod.loaded version=1.21.9.2 build=3682
intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
time.advanced version=1.21.9.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
time.rearm.storm version=1.21.9.2 day=2 count=3 windowSec=5.0 reason=immediate_stop_or_refusal
spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.9.2")
    assert result.status == "fail"
    assert result.reason == "rearm_storm"


def test_time_idle_slow_fails_as_slow_clock():
    """Harvest: Normal game speed left SkipTime crawling (time.idle reason=slow)."""
    log = """
mod.loaded version=1.21.2.3.1 build=3682
time.idle version=1.21.2.3.1 day=1 reason=slow
spend.store version=1.21.2.3.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=900 goods=100 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=713 check=713 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.3.1")
    assert result.status == "fail"
    assert result.reason == "slow_clock"


def test_harvest_live_1_26_1_cp04_load_idle_slow_fails_slow_clock():
    """Harvest: 1.26.1 Wanda Tocco cp_04 load wrote time.idle slow, then skip and sales still fail."""
    log = """
mod.loaded version=1.26.1 build=3682
brain.started version=1.26.1 port=8340 pid=107308 job=true
brain.health version=1.26.1 port=8340 body=brain-ok
run.manifest version=1.26.1 dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9 orphans=7
needs.read version=1.26.1 day=68 energy=86.2 hunger=96.29 happiness=100 energyOff=false happinessOff=false
time.idle version=1.26.1 day=68 reason=noclock
time.idle version=1.26.1 day=68 reason=slow
time.advanced version=1.26.1 day=68 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.26.1 day=68 street=ba:street_broadwaystreet number=21 kind=cost sales=36990 goods=0 wages=12459.63 rent=297 marketing=3250 theft=0 license=0 ongoing=16006.63 profit=20983.37 check=20983.37 gap=0
""".strip()
    result = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.26.1",
        from_checkpoint=True,
    )
    assert result.status == "fail"
    assert result.reason == "slow_clock"
    assert result.max_day == 68
    assert result.max_sales == 36990.0


def _live_1_26_1_cp04_n6_wall_log(*, idle_after_stop: bool = False) -> str:
    rows = [
        "mod.loaded version=1.26.1 build=3682",
        "brain.started version=1.26.1 port=8340 pid=265796 job=true",
        "brain.health version=1.26.1 port=8340 body=brain-ok",
        "run.manifest version=1.26.1 dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9 orphans=7",
        "intro.started version=1.26.1 day=68 call=Intro.IntroCharacterCustomizer.StartGame",
        "intro.continued version=1.26.1 day=68 call=Intro.IntroToGameTransition.Continue",
        "time.advanced version=1.26.1 day=68 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        "spend.store version=1.26.1 day=68 street=ba:street_broadwaystreet number=21 kind=cost sales=36990 goods=0 wages=12424.18 rent=297 marketing=3250 theft=0 license=0 ongoing=15971.18 profit=21018.82 check=21018.82 gap=0",
        "perf.summary day=68 skipActive=11.99 skipHeld=120.76 toggles=1 hitches=375 top=BizTick topMaxMs=1772.52 modMs=39114 buildings=10",
        "day.rolled version=1.26.1 day=69",
        "autopilot.day version=1.26.1 day=69 ran=true",
        "perf.summary day=69 skipActive=13.31 skipHeld=0 toggles=0 hitches=246 top=BizTick topMaxMs=732.21 modMs=3456.8 buildings=10",
        "day.rolled version=1.26.1 day=70",
        "autopilot.day version=1.26.1 day=70 ran=true",
        "perf.summary day=70 skipActive=12.94 skipHeld=0 toggles=0 hitches=225 top=FastTick topMaxMs=1040.76 modMs=2885.28 buildings=11",
        "day.rolled version=1.26.1 day=71",
        "autopilot.day version=1.26.1 day=71 ran=true",
        "perf.summary day=71 skipActive=13.81 skipHeld=0 toggles=0 hitches=149 top=BizTick topMaxMs=561.68 modMs=4267.15 buildings=11",
        "day.rolled version=1.26.1 day=72",
        "autopilot.day version=1.26.1 day=72 ran=true",
        "perf.summary day=72 skipActive=13.49 skipHeld=0 toggles=0 hitches=149 top=BizTick topMaxMs=446.53 modMs=2546.43 buildings=11",
        "day.rolled version=1.26.1 day=73",
        "autopilot.day version=1.26.1 day=73 ran=true",
        "perf.summary day=73 skipActive=12.35 skipHeld=0 toggles=0 hitches=268 top=BizTick topMaxMs=505.94 modMs=2358.78 buildings=11",
        "day.rolled version=1.26.1 day=74",
        "autopilot.day version=1.26.1 day=74 ran=true",
        "perf.summary day=74 skipActive=12.05 skipHeld=0 toggles=0 hitches=206 top=BizTick topMaxMs=561.11 modMs=2449.98 buildings=11",
        "day.rolled version=1.26.1 day=75",
    ]
    if idle_after_stop:
        rows += [
            "time.stopped version=1.26.1 day=75 reason=esc call=Timemachine.TimeMachine.CancelTimeMachine",
            "time.idle version=1.26.1 day=75 reason=slow",
        ]
    return "\n".join(rows) + "\n"


def test_harvest_live_1_26_1_cp04_n6_mod_mean_fails_slow_mod():
    """Harvest: 1.26.1 Wanda Tocco cp_04. Day mean 12.99; n=6 meanMod 2994.07.

    The n=13 lock 2677.52 failed this window. The matching n=6 budget 3137.65
    keeps the harvested samples and now scores them inside the checkpoint gate.
    """
    log = _live_1_26_1_cp04_n6_wall_log()
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    mods = judge.day2_plus_mod_samples(parsed, from_checkpoint=True)
    assert samples == [13.31, 12.94, 13.81, 13.49, 12.35, 12.05]
    assert mods == [3456.8, 2885.28, 4267.15, 2546.43, 2358.78, 2449.98]
    assert judge.mean(samples) < judge.CheckpointMaxDayWallSec
    assert judge.mean(mods) > judge.MaxModMs
    assert judge.mean(mods) < judge.CheckpointMaxModMs
    wall = judge.wall_check(parsed, from_checkpoint=True)
    # Winner: n=6 checkpoint mod budget. Day mean 12.99 is inside 13.40952.
    assert (wall.status, wall.reason) == ("pass", "wall")
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.26.1",
        from_checkpoint=True,
    )
    assert (judged.status, judged.reason) == ("pass", "sales")
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=6" in report
    assert "mean=12.99" in report
    assert "meanMod=2994.07" in report
    assert "max_mod=3137.65" in report
    assert "samples=13.31,12.94,13.81,13.49,12.35,12.05" in report


def test_harvest_live_1_26_1_cp04_stop_after_day_74_idle_slow_fails_slow_clock():
    """Harvest: 1.26.1 Wanda Tocco cp_04. ESC after day 74 wrote time.idle slow and Judge failed slow_clock."""
    log = _live_1_26_1_cp04_n6_wall_log(idle_after_stop=True)
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.26.1",
        from_checkpoint=True,
    )
    # Winner: time.idle slow over a passing n=6 wall.
    assert (judged.status, judged.reason) == ("fail", "slow_clock")
    wall = judge.wall_check(judge.parse_log(log), from_checkpoint=True)
    assert (wall.status, wall.reason) == ("pass", "wall")


def test_soak_skip_with_low_rate_fails_as_slow_clock():
    log = """
mod.loaded version=1.21.2.3.1 build=3682
time.advanced version=1.21.2.3.1 day=1 span=365d rate=1 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.21.2.3.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=900 goods=100 wages=0 rent=87 marketing=0 theft=0 license=0 ongoing=87 profit=713 check=713 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.3.1")
    assert result.status == "fail"
    assert result.reason == "slow_clock"


def test_boosted_soak_rate_still_passes_with_sales():
    log = """
mod.loaded version=1.21.2.3.1 build=3682
intro.started version=1.21.2.3.1 day=1 call=Intro.IntroCharacterCustomizer.StartGame
time.advanced version=1.21.2.3.1 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.21.2.3.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.3.1")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_single_day_wallSec_spike_does_not_fail():
    """18.2b.4c post-mortem: one Day 2+ spike over 13 is not slow_clock; average is."""
    log = """
mod.loaded version=1.21.9.2 build=3682
intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
time.advanced version=1.21.9.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1268 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
day.rolled version=1.21.9.2 day=3 wallSec=15.0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.9.2")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_day2_wallSec_at_hwm_still_passes_with_sales():
    log = """
mod.loaded version=1.21.2.3.1 build=3682
intro.started version=1.21.2.3.1 day=1 call=Intro.IntroCharacterCustomizer.StartGame
time.advanced version=1.21.2.3.1 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.21.2.3.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1484 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
day.rolled version=1.21.2.3.1 day=3 wallSec=13.0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.3.1")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_day1_wallSec_over_hwm_does_not_fail():
    """Day 1 load can exceed 13s; HWM applies only to finished Day 2+."""
    log = """
mod.loaded version=1.21.2.3.1 build=3682
intro.started version=1.21.2.3.1 day=1 call=Intro.IntroCharacterCustomizer.StartGame
time.advanced version=1.21.2.3.1 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.21.2.3.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1484 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
day.rolled version=1.21.2.3.1 day=2 wallSec=230.0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.3.1")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_skipActive_avg_over_hwm_fails_as_slow_clock():
    """18.2b.4c: Day 2+ perf.summary skipActive mean > 13 fails (log-native; no watch)."""
    log = """
mod.loaded version=1.21.9.2 build=3682
intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
time.advanced version=1.21.9.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1268 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
perf.summary day=1 skipActive=8.9 skipHeld=100 toggles=1 hitches=1 top=BizTick topMaxMs=1
perf.summary day=2 skipActive=15.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=3 skipActive=15.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=4 skipActive=15.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.9.2")
    assert result.status == "fail"
    assert result.reason == "slow_clock"


def test_skipActive_avg_under_hwm_passes_with_single_spike():
    """Harvest 1.21.9.2: day3/day8 ~13 spikes, Day 2–11 mean ~10.7 — pass."""
    log = """
mod.loaded version=1.21.9.2 build=3682
intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
time.advanced version=1.21.9.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1268 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
perf.summary day=1 skipActive=8.94 skipHeld=137.99 toggles=1 hitches=380 top=BizTick topMaxMs=708.2
perf.summary day=2 skipActive=9.47 skipHeld=0 toggles=0 hitches=48 top=BizTick topMaxMs=802.9
perf.summary day=3 skipActive=12.99 skipHeld=0 toggles=0 hitches=74 top=BizTick topMaxMs=861.4
perf.summary day=4 skipActive=9.43 skipHeld=0 toggles=0 hitches=86 top=BizTick topMaxMs=792.39
perf.summary day=5 skipActive=12.59 skipHeld=0 toggles=0 hitches=56 top=BizTick topMaxMs=954.14
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.9.2")
    assert result.status == "pass"
    assert result.reason == "sales"
    samples = judge.day2_plus_wall_samples(judge.parse_log(log))
    assert len(samples) >= judge.MinWallAvgSamples
    assert judge.mean(samples) <= judge.MaxDayWallSec


def test_skipHeld_is_the_wall_when_skipActive_stays_zero():
    """Harvest 1.21.9.2: skipActive=0 must not pass as a 0s day. skipHeld is the wall."""
    log = """
mod.loaded version=1.21.9.2 build=3682
perf.summary day=2 skipActive=0 skipHeld=13.06 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=3 skipActive=0 skipHeld=9.74 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=4 skipActive=0 skipHeld=9.94 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=5 skipActive=0 skipHeld=12.86 toggles=0 hitches=1 top=BizTick topMaxMs=1
""".strip()
    samples = judge.day2_plus_wall_samples(judge.parse_log(log))
    assert samples == [13.06, 9.74, 9.94, 12.86]
    assert judge.mean(samples) <= judge.MaxDayWallSec
    assert judge.wall_check(judge.parse_log(log)).status == "pass"


def test_skipHeld_mean_over_hwm_fails_when_the_skip_flag_stays_off():
    """Harvest 1.21.9.2: skipHeld mean over 13 fails even when skipActive is 0."""
    log = """
mod.loaded version=1.21.9.2 build=3682
intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=100 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=100 check=100 gap=0
perf.summary day=2 skipActive=0 skipHeld=15.0 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=3 skipActive=0 skipHeld=15.0 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=4 skipActive=0 skipHeld=15.0 toggles=0 hitches=1 top=BizTick topMaxMs=1
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.9.2")
    assert result.status == "fail"
    assert result.reason == "slow_clock"


def test_skipActive_few_samples_do_not_fail_average_yet():
    """Need MinWallAvgSamples Day 2+ before average HWM arms."""
    log = """
mod.loaded version=1.21.9.2 build=3682
intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
time.advanced version=1.21.9.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1268 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
perf.summary day=2 skipActive=15.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=3 skipActive=15.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.9.2")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_watch_day2_plus_avg_over_hwm():
    # Chain: watch Day 2+ poll spans → mean > MaxDayWallSec → slow_clock
    timing = judge.SoakTiming(
        boot_at=100.0,
        day_at={2: 110.0, 3: 125.0, 4: 140.0, 5: 155.0},
    )
    assert judge.watch_day_avg_over_hwm(timing)
    ok = judge.SoakTiming(
        boot_at=100.0,
        day_at={2: 110.0, 3: 119.0, 4: 128.0, 5: 137.0},
    )
    assert not judge.watch_day_avg_over_hwm(ok)


def test_phase_sums_still_leave_skipActive_as_the_wall():
    # Chain: mod.loaded → perf.summary phase sums → skipActive mean → slow_clock
    phases = (
        "fastMs=800 fastN=26 bizMs=4200 bizN=6 rollMs=2500 rollN=1 "
        "panelMs=0 panelN=0 introMs=0 introN=0 scanMs=40 scanN=2"
    )
    lines = [
        "mod.loaded version=1.28.5.3 build=3682",
        "intro.started version=1.28.5.3 day=1 call=Intro.IntroCharacterCustomizer.StartGame",
        "time.advanced version=1.28.5.3 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "spend.store version=1.28.5.3 day=2 street=ba:street_seventhavenue number=15 "
            "kind=retail sales=900 goods=100 wages=0 rent=87 marketing=0 theft=0 "
            "license=0 ongoing=87 profit=713 check=713 gap=0"
        ),
        f"perf.summary day=2 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=2500 {phases}",
        f"perf.summary day=3 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=2500 {phases}",
        f"perf.summary day=4 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=2500 {phases}",
        f"perf.summary day=5 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=2500 {phases}",
        f"perf.summary day=6 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=2500 {phases}",
    ]
    parsed = judge.parse_log("\n".join(lines))
    assert parsed.perf_summaries[0]["bizMs"] == "4200"
    assert parsed.perf_summaries[0]["bizN"] == "6"
    assert parsed.perf_summaries[0]["skipActive"] == "14.0"
    samples = judge.day2_plus_wall_samples(parsed)
    assert samples == [14.0, 14.0, 14.0, 14.0, 14.0]
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.28.5.3")
    assert result.status == "fail"
    assert result.reason == "slow_clock"


def _perf(day, skip, fast, biz, roll, held=0):
    return (
        f"perf.summary day={day} skipActive={skip} skipHeld={held} toggles=0 hitches=1 "
        f"top=BizTick topMaxMs=2500 fastMs={fast} fastN=20 bizMs={biz} bizN=4 "
        f"rollMs={roll} rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=100 scanN=1"
    )


def test_continue_wall_mean_is_reported_and_does_not_fail():
    """Days 51–52: wall mean over 13 is the game. Our tick did not jump. Roll stayed under 2s."""
    log = "\n".join(
        [
            "mod.loaded version=1.28.5.3 build=3682",
            "time.advanced version=1.28.5.3 day=51 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            "staff.held version=1.28.5.3 day=51 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
            _perf(51, 13.92, 11, 3700, 1090),
            "staff.held version=1.28.5.3 day=52 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
            _perf(52, 15.72, 468, 3076, 1090),
            "staff.held version=1.28.5.3 day=53 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
            _perf(53, 13.03, 506, 3295, 1191),
            "staff.held version=1.28.5.3 day=54 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
            _perf(54, 13.40, 500, 3200, 1100),
            "staff.held version=1.28.5.3 day=55 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
            _perf(55, 13.50, 500, 3200, 1100),
        ]
    )
    parsed = judge.parse_log(log)
    wall = judge.wall_check(parsed)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    clock = judge.continue_clock(parsed)
    assert clock.status == "pass"
    assert clock.reason == "tick"
    report = judge.format_continue_report(parsed)
    assert "status=pass" in report
    assert "reason=tick" in report
    assert "wallMean=" in report
    assert "13.91" in report


def test_continue_roll_over_two_seconds_fails():
    log = "\n".join(
        [
            "mod.loaded version=1.28.5.3 build=3682",
            "staff.held version=1.28.5.3 day=55 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(55, 16.07, 13, 4296, 2500),
        ]
    )
    clock = judge.continue_clock(judge.parse_log(log))
    assert clock.status == "fail"
    assert clock.reason == "roll"
    assert clock.day == 55


def test_continue_tick_jump_without_growth_fails():
    log = "\n".join(
        [
            "mod.loaded version=1.28.5.3 build=3682",
            "staff.held version=1.28.5.3 day=56 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(56, 12.98, 14, 4150, 1100),
            "staff.held version=1.28.5.3 day=57 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(57, 15.67, 14, 5600, 1100),
        ]
    )
    clock = judge.continue_clock(judge.parse_log(log))
    assert clock.status == "fail"
    assert clock.reason == "tick_jump"
    assert clock.day == 57


def test_continue_tick_jump_is_allowed_when_staff_or_a_building_grows():
    hired = "\n".join(
        [
            "mod.loaded version=1.28.5.3 build=3682",
            "staff.held version=1.28.5.3 day=54 employees=47 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(54, 13.44, 500, 3600, 1100),
            "staff.held version=1.28.5.3 day=55 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(55, 14.00, 500, 5200, 1100),
        ]
    )
    assert judge.continue_clock(judge.parse_log(hired)).status == "pass"
    rented = "\n".join(
        [
            "mod.loaded version=1.28.5.3 build=3682",
            "staff.held version=1.28.5.3 day=57 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(57, 13.00, 100, 3000, 1100),
            "building.rented version=1.28.5.3 day=58 street=ba:street_ninthavenue number=26 call=Helpers.BuildingHelper.RentBuilding",
            "staff.held version=1.28.5.3 day=58 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(58, 15.74, 100, 4500, 1100),
        ]
    )
    assert judge.continue_clock(judge.parse_log(rented)).status == "pass"


def test_continue_partial_day_and_a_slow_rate_stay_out_of_the_wall_mean():
    partial = "\n".join(
        [
            "mod.loaded version=1.28.5.3 build=3682",
            _perf(50, 3.26, 298, 935, 5000, held=72.13),
            "staff.held version=1.28.5.3 day=51 employees=47 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(51, 13.92, 11, 3700, 1090),
        ]
    )
    clock = judge.continue_clock(judge.parse_log(partial))
    assert clock.status == "pass"
    assert clock.reason == "tick"
    slow = "\n".join(
        [
            "mod.loaded version=1.28.5.3 build=3682",
            "time.advanced version=1.28.5.3 day=2 span=365d rate=40 reason=frame call=Timemachine.TimeMachine.SkipTime",
            _perf(2, 12.0, 10, 800, 400),
        ]
    )
    assert judge.continue_clock(judge.parse_log(slow)).reason == "slow_clock"
    idle = "\n".join(
        [
            "mod.loaded version=1.28.5.3 build=3682",
            "time.idle version=1.28.5.3 day=3 reason=slow",
            _perf(3, 12.0, 10, 800, 400),
        ]
    )
    assert judge.continue_clock(judge.parse_log(idle)).reason == "slow_clock"


def test_chain_perf_sums_to_continue_log_clock():
    # Chain: mod.loaded → perf.summary phase sums → continue log clock, wall mean reported
    lines = [
        "mod.loaded version=1.28.5.3 build=3682",
        "time.advanced version=1.28.5.3 day=51 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        "staff.held version=1.28.5.3 day=51 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
        _perf(51, 13.92, 11, 3700, 1090),
        "staff.held version=1.28.5.3 day=52 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
        _perf(52, 15.72, 468, 3076, 1090),
    ]
    parsed = judge.parse_log("\n".join(lines))
    assert parsed.perf_summaries[0]["bizMs"] == "3700"
    assert parsed.perf_summaries[0]["rollMs"] == "1090"
    clock = judge.continue_clock(parsed)
    assert clock.status == "pass"
    assert clock.reason == "tick"
    assert clock.wall_mean > judge.MaxDayWallSec
    report = judge.format_continue_report(parsed)
    assert report.startswith("soak.log status=pass reason=tick ")
    assert "wallMean=" in report


def test_chain_perf_summary_avg_wall_to_slow_clock():
    # Chain: mod.loaded → perf.summary Day 2+ → mean > 13 → slow_clock
    lines = [
        "mod.loaded version=1.21.9.2 build=3682",
        "intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame",
        "time.advanced version=1.21.9.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=15 "
            "kind=retail sales=900 goods=100 wages=0 rent=87 marketing=0 theft=0 "
            "license=0 ongoing=87 profit=713 check=713 gap=0"
        ),
        "perf.summary day=2 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
        "perf.summary day=3 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
        "perf.summary day=4 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
    ]
    parsed = judge.parse_log("\n".join(lines))
    samples = judge.day2_plus_wall_samples(parsed)
    assert judge.mean(samples) > judge.MaxDayWallSec
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.21.9.2")
    assert result.status == "fail"
    assert result.reason == "slow_clock"


def test_wall_check_pass_and_report_from_temp_log(tmp_path):
    """Post-run: live-shaped .log on disk → wall_check pass (no checked-in log)."""
    log = "\n".join(
        [
            "mod.loaded version=1.21.9.2 build=3682",
            "intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            "time.advanced version=1.21.9.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            (
                "spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=22 "
                "kind=retail sales=1638 goods=428 wages=0 rent=0 marketing=100 theft=0 "
                "license=0 ongoing=100 profit=1109 check=1109 gap=0"
            ),
            "perf.summary day=1 skipActive=8.94 skipHeld=137.99 toggles=1 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=2 skipActive=9.47 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=3 skipActive=12.99 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=4 skipActive=9.43 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=5 skipActive=12.59 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=8 skipActive=13.03 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
        ]
    )
    path = tmp_path / "ceo.log"
    path.write_text(log, encoding="utf-8")
    parsed = judge.parse_log(path.read_text(encoding="utf-8"))
    report = judge.format_wall_report(parsed)
    assert "soak.wall status=pass" in report
    assert "mean=" in report
    wall = judge.wall_check(parsed)
    assert wall.status == "pass"
    assert wall.reason == "wall"
    assert max(judge.day2_plus_wall_samples(parsed)) > judge.MaxDayWallSec


def test_wall_check_fails_when_day_mean_drifts_over_hwm(tmp_path):
    """Foundational drift: Day 2+ mean > 13 from a real .log path fails post-run."""
    log = "\n".join(
        [
            "mod.loaded version=1.21.9.2 build=3682",
            "time.advanced version=1.21.9.2 day=1 span=365d rate=153 reason=frame call=x",
            "perf.summary day=2 skipActive=15.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=3 skipActive=15.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=4 skipActive=15.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
        ]
    )
    path = tmp_path / "ceo.log"
    path.write_text(log, encoding="utf-8")
    parsed = judge.parse_log(path.read_text(encoding="utf-8"))
    wall = judge.wall_check(parsed)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    assert "soak.wall status=fail" in judge.format_wall_report(parsed)


def test_chain_temp_log_judge_sales_then_wall_check(tmp_path):
    # Chain: temp ceo.log → judge sales → wall_check mean ≤ 13 → pass
    log = "\n".join(
        [
            "mod.loaded version=1.21.9.2 build=3682",
            "intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            "time.advanced version=1.21.9.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            (
                "spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=22 "
                "kind=retail sales=1638 goods=428 wages=0 rent=0 marketing=100 theft=0 "
                "license=0 ongoing=100 profit=1109 check=1109 gap=0"
            ),
            "perf.summary day=2 skipActive=9.47 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=3 skipActive=12.99 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=4 skipActive=9.43 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
            "perf.summary day=5 skipActive=10.23 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
        ]
    )
    path = tmp_path / "ceo.log"
    path.write_text(log, encoding="utf-8")
    text = path.read_text(encoding="utf-8")
    sales = judge.judge_log(text, day_limit=6, expect_version="1.21.9.2")
    assert sales.status == "pass"
    assert sales.reason == "sales"
    parsed = judge.parse_log(text)
    wall = judge.wall_check(parsed)
    assert wall.status == "pass"
    assert judge.mean(judge.day2_plus_wall_samples(parsed)) <= judge.MaxDayWallSec


def test_sales_without_intro_continued_fails_after_reland():
    """18.2b.5: Continue re-landed. Sales without intro.continued fails intro_continue."""
    log = """
mod.loaded version=1.21.14.3 build=3682
intro.started version=1.21.14.3 day=1 call=Intro.IntroCharacterCustomizer.StartGame
spend.store version=1.21.14.3 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.14.3")
    assert result.status == "fail"
    assert result.reason == "intro_continue"


def test_intro_closed_with_sales_fails_after_reland():
    """InstantClose stays out. intro.closed blocks a sales pass."""
    log = """
mod.loaded version=1.21.14.3 build=3682
intro.started version=1.21.14.3 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.continued version=1.21.14.3 day=1 call=Intro.IntroToGameTransition.Continue
intro.closed version=1.21.14.3 day=1 call=UI.Monologues.MonologueUI.InstantClose
spend.store version=1.21.14.3 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.14.3")
    assert result.status == "fail"
    assert result.reason == "intro_closed"


def test_intro_skipped_does_not_count_as_continue_or_close():
    """18.2b.6: duration zero is intro.skipped. It is not Continue and not InstantClose."""
    log = """
mod.loaded version=1.21.14.3 build=3682
intro.started version=1.21.14.3 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.skipped version=1.21.14.3 day=1 call=Intro.IntroToGameTransition.durationBetween
spend.store version=1.21.14.3 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    parsed = judge.parse_log(log)
    assert parsed.intro_started
    assert not parsed.intro_continued
    assert not parsed.intro_closed
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.14.3")
    assert result.status == "fail"
    assert result.reason == "intro_continue"


def test_chain_grey_fade_skipped_then_continue_sales():
    # Chain: mod.loaded → intro.started → intro.skipped → intro.continued → spend.store → judge
    lines = [
        "mod.loaded version=1.21.14.3 build=3682",
        "intro.started version=1.21.14.3 day=1 call=Intro.IntroCharacterCustomizer.StartGame",
        "intro.skipped version=1.21.14.3 day=1 call=Intro.IntroToGameTransition.durationBetween",
        "intro.continued version=1.21.14.3 day=1 call=Intro.IntroToGameTransition.Continue",
        (
            "spend.store version=1.21.14.3 day=2 street=ba:street_seventhavenue number=15 "
            "kind=retail sales=1688 goods=400 wages=0 rent=0 marketing=100 theft=0 "
            "license=0 ongoing=100 profit=1000 check=1000 gap=0"
        ),
    ]
    parsed = judge.parse_log("\n".join(lines))
    assert parsed.intro_started
    assert parsed.intro_continued
    assert not parsed.intro_closed
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.21.14.3")
    assert result.status == "pass"
    assert result.reason == "sales"
    assert result.max_sales == 1688.0


def test_chain_start_continue_sales():
    # Chain: mod.loaded → intro.started → intro.continued → spend.store → judge
    lines = [
        "mod.loaded version=1.21.14.3 build=3682",
        "intro.started version=1.21.14.3 day=1 call=Intro.IntroCharacterCustomizer.StartGame",
        "intro.continued version=1.21.14.3 day=1 call=Intro.IntroToGameTransition.Continue",
        (
            "spend.store version=1.21.14.3 day=2 street=ba:street_seventhavenue number=15 "
            "kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 "
            "license=0 ongoing=100 profit=937 check=937 gap=0"
        ),
    ]
    parsed = judge.parse_log("\n".join(lines))
    assert parsed.intro_started
    assert parsed.intro_continued
    assert not parsed.intro_closed
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.21.14.3")
    assert result.status == "pass"
    assert result.reason == "sales"
    assert result.max_sales == 1404.0


def test_sales_with_intro_started_only_passes():
    """Grey CONTINUE parked — started alone is enough for the intro gate."""
    log = """
mod.loaded version=1.21.2.3.1 build=3682
intro.started version=1.21.2.3.1 day=1 call=Intro.IntroCharacterCustomizer.StartGame
spend.store version=1.21.2.3.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.3.1")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_sales_without_intro_start_fails():
    log = """
mod.loaded version=1.21.2.3.1 build=3682
spend.store version=1.21.2.3.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.3.1")
    assert result.status == "fail"
    assert result.reason == "intro_start"


def test_checkpoint_load_sales_without_intro_passes():
    log = """
mod.loaded version=1.28.5.3 build=3682
spend.store version=1.28.5.3 day=19 street=ba:street_seventhavenue number=15 kind=retail sales=3684.4 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    blocked = judge.judge_log(log, day_limit=6, expect_version="1.28.5.3")
    assert blocked.status == "fail"
    assert blocked.reason == "intro_start"
    result = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.28.5.3",
        from_checkpoint=True,
    )
    assert result.status == "pass"
    assert result.reason == "sales"
    assert result.max_sales == 3684.4


def test_harvest_live_1_25_6_checkpoint_day23_no_sales_stays_pending():
    """Harvest: 1.25.10 cp_03 load day 23 before the first dump stays pending past calendar day 6."""
    log = """
mod.loaded version=1.28.5.3 build=3682
needs.read version=1.28.5.3 day=23 energy=100 hunger=88.99 happiness=100 energyOff=false happinessOff=false
crash.caught version=1.28.5.3 where=RentBridge.Live.1 type=NullReferenceException slug=UNHANDLED day=23 payload=- trail=TryAdvanceWarehouseDaytime message=nre
warehouse.missed version=1.28.5.3 day=23 reason=rent
""".strip()
    result = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.28.5.3",
        from_checkpoint=True,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_sales"
    assert result.max_day == 23
    assert result.max_sales == 0.0


def test_harvest_live_1_25_6_checkpoint_day24_needs_read_stays_pending():
    """Harvest: 1.25.10 cp_03 load day 24 needs.read must not fail no_sales on day-limit 6."""
    log = """
mod.loaded version=1.28.5.3 build=3682
needs.read version=1.28.5.3 day=24 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false
""".strip()
    result = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.28.5.3",
        from_checkpoint=True,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_sales"
    assert result.max_day == 24
    assert result.max_sales == 0.0


def test_checkpoint_load_day29_without_sales_stays_pending():
    log = """
mod.loaded version=1.28.5.3 build=3682
needs.read version=1.28.5.3 day=24 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false
needs.read version=1.28.5.3 day=29 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false
""".strip()
    result = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.28.5.3",
        from_checkpoint=True,
    )
    assert result.status == "pending"
    assert result.reason == "waiting_for_sales"
    assert result.max_day == 29


def test_checkpoint_load_fails_no_sales_six_days_after_the_load_day():
    log = """
mod.loaded version=1.28.5.3 build=3682
needs.read version=1.28.5.3 day=24 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false
needs.read version=1.28.5.3 day=30 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false
""".strip()
    result = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.28.5.3",
        from_checkpoint=True,
    )
    assert result.status == "fail"
    assert result.reason == "no_sales"
    assert result.max_day == 30
    assert result.max_sales == 0.0


def test_chain_checkpoint_day24_waits_then_sales_passes():
    # Chain: checkpoint load → day past 6 → sales dump → judge
    boot = """
mod.loaded version=1.28.5.3 build=3682
needs.read version=1.28.5.3 day=24 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false
""".strip()
    waiting = judge.judge_log(
        boot,
        day_limit=6,
        expect_version="1.28.5.3",
        from_checkpoint=True,
    )
    assert waiting.status == "pending"
    assert waiting.reason == "waiting_for_sales"
    sold = boot + "\nspend.store version=1.28.5.3 day=24 street=ba:street_seventhavenue number=22 kind=service sales=7976.54 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=7976.54 check=7976.54 gap=0"
    result = judge.judge_log(
        sold,
        day_limit=6,
        expect_version="1.28.5.3",
        from_checkpoint=True,
    )
    assert result.status == "pass"
    assert result.reason == "sales"
    assert result.max_sales == 7976.54


_LIVE_CHECKPOINT_LOAD_WALL = (
    "perf.summary day=24 skipActive=15.84 skipHeld=90.45 toggles=1 hitches=413 "
    "top=BizTick topMaxMs=1442.03 fastMs=37734.75 fastN=131 bizMs=1686.72 bizN=5 "
    "rollMs=903.07 rollN=1 panelMs=2.92 panelN=1 introMs=36734.84 introN=212 "
    "scanMs=36546.6 scanN=220"
)


def _checkpoint_wall_log(*perf_lines: str) -> str:
    rows = [
        "mod.loaded version=1.25.10 build=3682",
        "needs.read version=1.25.10 day=24 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false",
        "time.advanced version=1.25.10 day=24 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "spend.store version=1.25.10 day=24 street=ba:street_tenthavenue number=12 "
            "kind=service sales=11148.57 goods=0 wages=0 rent=0 marketing=0 theft=0 "
            "license=0 ongoing=0 profit=11148.57 check=11148.57 gap=0"
        ),
        _LIVE_CHECKPOINT_LOAD_WALL,
    ]
    rows.extend(perf_lines)
    return "\n".join(rows)


def test_harvest_live_1_25_6_checkpoint_load_day_wall_sample_is_excluded():
    """Harvest: 1.25.10 cp_03 load day=24 skipActive=15.84 skipHeld=90.45 is not a wall sample."""
    log = _checkpoint_wall_log(
        "perf.summary day=25 skipActive=12.36 skipHeld=0 toggles=0 hitches=254 top=BizTick topMaxMs=1937.44",
        "perf.summary day=26 skipActive=12.96 skipHeld=0 toggles=0 hitches=254 top=BizTick topMaxMs=1186.54",
        "perf.summary day=27 skipActive=10.53 skipHeld=0 toggles=0 hitches=70 top=BizTick topMaxMs=1380.92",
    )
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [12.36, 12.96, 10.53]
    assert 15.84 not in samples
    assert judge.mean(samples) <= judge.MaxDayWallSec
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "pass"
    assert wall.reason == "wall"
    result = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.10",
        from_checkpoint=True,
    )
    assert result.status == "pass"
    assert result.reason == "sales"


def test_harvest_live_1_25_6_checkpoint_n3_including_load_day_does_not_fail_slow_clock():
    """Harvest: Walk-Soak must not abort at n=3 when the first sample is the load day."""
    log = _checkpoint_wall_log(
        "perf.summary day=25 skipActive=12.36 skipHeld=0 toggles=0 hitches=254 top=BizTick topMaxMs=1937.44",
        "perf.summary day=26 skipActive=12.96 skipHeld=0 toggles=0 hitches=254 top=BizTick topMaxMs=1186.54",
    )
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [12.36, 12.96]
    result = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.10",
        from_checkpoint=True,
    )
    assert result.status == "pass"
    assert result.reason == "sales"
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "pending"
    assert wall.reason == "wall_samples"


def test_checkpoint_post_load_skipHeld_day_is_not_a_wall_sample():
    log = _checkpoint_wall_log(
        "perf.summary day=25 skipActive=12.36 skipHeld=4.2 toggles=1 hitches=1 top=BizTick topMaxMs=1",
        "perf.summary day=26 skipActive=12.96 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
        "perf.summary day=27 skipActive=10.53 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
        "perf.summary day=28 skipActive=11.10 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1",
    )
    samples = judge.day2_plus_wall_samples(judge.parse_log(log), from_checkpoint=True)
    assert samples == [12.96, 10.53, 11.10]


def test_day1_wall_samples_still_start_on_calendar_day_2():
    log = """
mod.loaded version=1.21.9.2 build=3682
intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
perf.summary day=1 skipActive=8.94 skipHeld=137.99 toggles=1 hitches=1 top=BizTick topMaxMs=1
perf.summary day=2 skipActive=9.47 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=3 skipActive=12.99 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1
perf.summary day=4 skipActive=9.43 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1
""".strip()
    samples = judge.day2_plus_wall_samples(judge.parse_log(log), from_checkpoint=False)
    assert samples == [9.47, 12.99, 9.43]


def test_chain_checkpoint_load_sales_then_post_load_wall_check(tmp_path):
    # Chain: checkpoint load → sales dump → post-load wall samples → Check-SoakWall
    log = _checkpoint_wall_log(
        "perf.summary day=25 skipActive=12.36 skipHeld=0 toggles=0 hitches=254 top=BizTick topMaxMs=1937.44",
        "perf.summary day=26 skipActive=12.96 skipHeld=0 toggles=0 hitches=254 top=BizTick topMaxMs=1186.54",
        "perf.summary day=27 skipActive=10.53 skipHeld=0 toggles=0 hitches=70 top=BizTick topMaxMs=1380.92",
    )
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.10",
        from_checkpoint=True,
    )
    assert judged.status == "pass"
    assert judged.reason == "sales"
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [12.36, 12.96, 10.53]
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "pass"
    assert wall.reason == "wall"
    path = tmp_path / "ceo.log"
    path.write_text(log, encoding="utf-8")
    check_path = REPO / "script" / "Check-SoakWall.py"
    spec = importlib.util.spec_from_file_location("check_soak_wall_chain", check_path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    code = module.main(
        ["--log", str(path), "--expect-version", "1.25.10", "--from-checkpoint"]
    )
    assert code == 0
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "samples=12.36,12.96,10.53" in report
    assert "15.84" not in report


_LIVE_ALDO_LOAD_WALL = (
    "perf.summary day=19 skipActive=16.11 skipHeld=107.78 toggles=1 hitches=416 "
    "top=FastTick topMaxMs=2056.02 fastMs=46084.19 fastN=153 bizMs=1762.65 bizN=5 "
    "rollMs=1023.98 rollN=1 panelMs=2.89 panelN=1 introMs=44166.66 introN=260 "
    "scanMs=43799.82 scanN=268"
)
_LIVE_ALDO_DAY20 = (
    "perf.summary day=20 skipActive=15.61 skipHeld=0 toggles=0 hitches=267 "
    "top=BizTick topMaxMs=2524.68 fastMs=875.16 fastN=24 bizMs=2900.76 bizN=5 "
    "rollMs=331.09 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=628.29 scanN=2"
)
_LIVE_ALDO_DAY21 = (
    "perf.summary day=21 skipActive=12.83 skipHeld=0 toggles=0 hitches=219 "
    "top=BizTick topMaxMs=1566.42 fastMs=838.19 fastN=21 bizMs=1738.53 bizN=4 "
    "rollMs=620.58 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=647.44 scanN=2"
)
_LIVE_ALDO_DAY22 = (
    "perf.summary day=22 skipActive=12.98 skipHeld=0 toggles=0 hitches=154 "
    "top=BizTick topMaxMs=2024.53 fastMs=504.87 fastN=20 bizMs=2171.64 bizN=4 "
    "rollMs=200.79 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=312.44 scanN=1"
)
_LIVE_ALDO_DAY23 = (
    "perf.summary day=23 skipActive=12.95 skipHeld=0 toggles=0 hitches=131 "
    "top=BizTick topMaxMs=1851.81 fastMs=745.56 fastN=20 bizMs=2030.04 bizN=4 "
    "rollMs=197.14 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=558.55 scanN=2"
)


def _aldo_checkpoint_wall_log() -> str:
    return "\n".join(
        [
            "mod.loaded version=1.25.10 build=3682",
            "needs.read version=1.25.10 day=19 energy=86.16 hunger=86.72 happiness=100 energyOff=false happinessOff=false",
            "time.advanced version=1.25.10 day=19 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            (
                "warehouse.rented version=1.25.10 day=19 street=ba:street_twentythirdstreet "
                "number=11 size=I1 bays=2 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                "spend.store version=1.25.10 day=19 street=ba:street_twentyfirststreet number=21 "
                "kind=service sales=10935.54 goods=0 wages=51.4834 rent=88 marketing=0 theft=0 "
                "license=0 ongoing=139.4834 profit=10796.06 check=10796.0566 gap=0.0034"
            ),
            _LIVE_ALDO_LOAD_WALL,
            _LIVE_ALDO_DAY20,
            _LIVE_ALDO_DAY21,
            _LIVE_ALDO_DAY22,
            _LIVE_ALDO_DAY23,
        ]
    )


def test_harvest_live_1_25_6_checkpoint_n4_mean_13_59_fails_slow_clock():
    """Harvest: 1.25.10 Aldo cp_03 post-load n=4 mean=13.59 fails checkpoint wall slow_clock."""
    log = _aldo_checkpoint_wall_log()
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [15.61, 12.83, 12.98, 12.95]
    assert 16.11 not in samples
    assert judge.mean(samples) > judge.MaxDayWallSec
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=4" in report
    assert "mean=13.59" in report
    assert "samples=15.61,12.83,12.98,12.95" in report


def test_harvest_live_1_25_6_checkpoint_roll_ms_197_to_621_does_not_fail_continue():
    """Harvest: Aldo post-load rollMs 197–621 stays under the 2000 ms continue fail."""
    parsed = judge.parse_log(_aldo_checkpoint_wall_log())
    rolls = [float(row["rollMs"]) for row in parsed.perf_summaries if row.get("skipHeld") == "0"]
    assert rolls == [331.09, 620.58, 200.79, 197.14]
    assert max(rolls) < judge.MaxRollMs
    clock = judge.continue_clock(parsed)
    assert clock.status == "pass"
    assert clock.reason == "tick"
    assert clock.reason != "roll"


def test_chain_aldo_checkpoint_warehouse_then_wall_slow_clock(tmp_path):
    # Chain: checkpoint load → warehouse rented → post-load wall samples → Check-SoakWall slow_clock
    log = _aldo_checkpoint_wall_log()
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.10",
        from_checkpoint=True,
    )
    assert judged.max_sales == 10935.54
    assert judged.status == "fail"
    assert judged.reason == "slow_clock"
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [15.61, 12.83, 12.98, 12.95]
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    path = tmp_path / "ceo.log"
    path.write_text(log, encoding="utf-8")
    check_path = REPO / "script" / "Check-SoakWall.py"
    spec = importlib.util.spec_from_file_location("check_soak_wall_aldo", check_path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    code = module.main(
        ["--log", str(path), "--expect-version", "1.25.10", "--from-checkpoint"]
    )
    assert code == 1
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "status=fail" in report
    assert "reason=slow_clock" in report
    clock = judge.continue_clock(parsed)
    assert clock.status == "pass"
    assert clock.reason != "roll"


def test_harvest_live_1_25_6_checkpoint_n3_mean_13_20_fails_slow_clock():
    """Harvest: 1.25.10 cp_03 reload n=3 mean=13.20 fails checkpoint wall slow_clock."""
    log = "\n".join(
        [
            "mod.loaded version=1.25.10 build=3682",
            "needs.read version=1.25.10 day=20 energy=88.08 hunger=91.22 happiness=100 energyOff=false happinessOff=false",
            "time.advanced version=1.25.10 day=20 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            (
                "spend.store version=1.25.10 day=20 street=ba:street_twentyfirststreet number=21 "
                "kind=service sales=11432.61 goods=0 wages=52.0891 rent=88 marketing=0 theft=0 "
                "license=0 ongoing=140.0891 profit=11292.52 check=11292.5209 gap=-0.0009"
            ),
            (
                "perf.summary day=20 skipActive=12.76 skipHeld=102.25 toggles=1 hitches=388 "
                "top=BizTick topMaxMs=1378.78 fastMs=50932.34 fastN=134 bizMs=1577.44 bizN=4 "
                "rollMs=1034.63 rollN=1 panelMs=2.47 panelN=1 introMs=49951.86 introN=228 "
                "scanMs=49650.18 scanN=235"
            ),
            (
                "perf.summary day=21 skipActive=16.16 skipHeld=0 toggles=0 hitches=295 "
                "top=BizTick topMaxMs=1944.18 fastMs=751.02 fastN=25 bizMs=2116.89 bizN=5 "
                "rollMs=205.51 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=577.44 scanN=2"
            ),
            (
                "perf.summary day=22 skipActive=10.3 skipHeld=0 toggles=0 hitches=199 "
                "top=BizTick topMaxMs=1465.34 fastMs=768.13 fastN=16 bizMs=1577.06 bizN=3 "
                "rollMs=477.82 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=633.48 scanN=2"
            ),
            (
                "perf.summary day=23 skipActive=13.15 skipHeld=0 toggles=0 hitches=127 "
                "top=BizTick topMaxMs=1514.66 fastMs=766.29 fastN=21 bizMs=1668.2 bizN=4 "
                "rollMs=245.88 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=618.4 scanN=2"
            ),
        ]
    )
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [16.16, 10.3, 13.15]
    assert 12.76 not in samples
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=3" in report
    assert "mean=13.20" in report
    assert "samples=16.16,10.3,13.15" in report
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.10",
        from_checkpoint=True,
    )
    assert judged.status == "fail"
    assert judged.reason == "slow_clock"


def test_harvest_live_1_25_6_mary_brewer_checkpoint_n4_mean_13_36_fails_slow_clock():
    """Harvest: 1.25.10 Mary Brewer cp_03 post-load n=4 mean=13.36 fails slow_clock."""
    log = "\n".join(
        [
            "mod.loaded version=1.25.10 build=3682",
            "needs.read version=1.25.10 day=1129 energy=91.27 hunger=87.21 happiness=90 energyOff=false happinessOff=false",
            "time.advanced version=1.25.10 day=1129 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            (
                "warehouse.rented version=1.25.10 day=1129 street=ba:street_twentythirdstreet "
                "number=11 size=I1 bays=2 call=Helpers.BuildingHelper.RentBuilding"
            ),
            (
                "spend.store version=1.25.10 day=1129 street=ba:street_broadwaystreet number=12 "
                "kind=cost sales=58773 goods=0 wages=22097.88 rent=297 marketing=3250 theft=0 "
                "license=0 ongoing=25644.88 profit=33128.12 check=33128.12 gap=0"
            ),
            (
                "perf.summary day=1129 skipActive=13.82 skipHeld=135.16 toggles=1 hitches=416 "
                "top=FastTick topMaxMs=1744.36 fastMs=52134.78 fastN=198 bizMs=1805.24 bizN=4 "
                "rollMs=1353.22 rollN=1 panelMs=2.67 panelN=1 introMs=50467.71 introN=358 "
                "scanMs=49803.88 scanN=366"
            ),
            (
                "perf.summary day=1130 skipActive=16.98 skipHeld=0 toggles=0 hitches=282 "
                "top=BizTick topMaxMs=3731.24 fastMs=690.1 fastN=24 bizMs=4182.01 bizN=5 "
                "rollMs=134.44 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=534.69 scanN=2"
            ),
            (
                "perf.summary day=1131 skipActive=10.83 skipHeld=0 toggles=0 hitches=216 "
                "top=BizTick topMaxMs=855.2 fastMs=556.83 fastN=18 bizMs=1065.7 bizN=3 "
                "rollMs=761.06 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=455.24 scanN=2"
            ),
            (
                "perf.summary day=1132 skipActive=13.03 skipHeld=0 toggles=0 hitches=120 "
                "top=BizTick topMaxMs=1408.88 fastMs=457.62 fastN=21 bizMs=1884.08 bizN=4 "
                "rollMs=162.02 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=332.18 scanN=1"
            ),
            (
                "perf.summary day=1133 skipActive=12.59 skipHeld=0 toggles=0 hitches=193 "
                "top=BizTick topMaxMs=806.22 fastMs=706.66 fastN=22 bizMs=1257.21 bizN=4 "
                "rollMs=246.69 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=548.71 scanN=2"
            ),
        ]
    )
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [16.98, 10.83, 13.03, 12.59]
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=4" in report
    assert "mean=13.36" in report
    assert "samples=16.98,10.83,13.03,12.59" in report


def test_harvest_live_1_25_6_mary_brewer_checkpoint_n48_mean_13_57_fails_slow_clock():
    """Harvest: 1.25.10 Mary Brewer cp_03 post-load n=48 mean=13.57 fails slow_clock."""
    samples = [
        16.98, 10.83, 13.03, 12.59, 12.72, 12.56, 12.77, 12.69, 12.43, 13.04,
        12.33, 12.35, 13.46, 15.79, 13.95, 15.57, 12.55, 15.84, 13.02, 12.63,
        13.71, 15.54, 13.10, 15.59, 12.86, 12.98, 13.09, 12.69, 13.02, 12.45,
        13.23, 12.56, 13.43, 15.65, 12.82, 15.78, 12.58, 15.54, 15.54, 12.89,
        15.66, 12.89, 16.05, 12.95, 12.73, 13.34, 12.58, 12.98,
    ]
    lines = [
        "mod.loaded version=1.25.10 build=3682",
        "needs.read version=1.25.10 day=1129 energy=91.27 hunger=87.21 happiness=90 energyOff=false happinessOff=false",
        "time.advanced version=1.25.10 day=1129 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "warehouse.rented version=1.25.10 day=1129 street=ba:street_twentythirdstreet "
            "number=11 size=I1 bays=2 call=Helpers.BuildingHelper.RentBuilding"
        ),
        (
            "spend.store version=1.25.10 day=1129 street=ba:street_broadwaystreet number=12 "
            "kind=cost sales=58773 goods=0 wages=22097.88 rent=297 marketing=3250 theft=0 "
            "license=0 ongoing=25644.88 profit=33128.12 check=33128.12 gap=0"
        ),
        "perf.summary day=1129 skipActive=13.82 skipHeld=135.16 toggles=1 hitches=416 top=FastTick topMaxMs=1744.36",
    ]
    for offset, skip in enumerate(samples):
        lines.append(
            f"perf.summary day={1130 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1"
        )
    parsed = judge.parse_log("\n".join(lines))
    got = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert got == samples
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=48" in report
    assert "mean=13.57" in report
    assert "max=16.98" in report


def test_older_version_ignores_intro_closed():
    """InstantClose fail starts at 1.21.11. Earlier ships keep a sales pass."""
    log = """
mod.loaded version=1.21.9.2 build=3682
intro.started version=1.21.9.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.closed version=1.21.9.2 day=1 call=UI.Monologues.MonologueUI.InstantClose
spend.store version=1.21.9.2 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.9.2")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_older_version_sales_pass_without_intro_lines():
    log = """
mod.loaded version=1.21.2.1 build=3682
spend.store version=1.21.2.1 day=2 street=ba:street_seventhavenue number=15 kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 ongoing=100 profit=937 check=937 gap=0
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.21.2.1")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_chain_slow_idle_to_named_fail():
    # Chain: mod.loaded → time.idle slow → judge slow_clock
    lines = [
        "mod.loaded version=1.21.2.3.1 build=3682",
        "time.idle version=1.21.2.3.1 day=1 reason=slow",
        (
            "spend.store version=1.21.2.3.1 day=2 street=ba:street_seventhavenue number=15 "
            "kind=retail sales=500 goods=50 wages=0 rent=87 marketing=0 theft=0 "
            "license=0 ongoing=87 profit=363 check=363 gap=0"
        ),
    ]
    parsed = judge.parse_log("\n".join(lines))
    assert any(row.get("reason") == "slow" for row in parsed.time_idles)
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.21.2.3.1")
    assert result.status == "fail"
    assert result.reason == "slow_clock"


def test_watch_timing_stamps_boot_and_day_rolls_once():
    timing = judge.SoakTiming()
    assert judge.note_watch_marks("", now=100.0, timing=timing) == []
    lines = judge.note_watch_marks(
        "mod.loaded version=1.21.2.3.1 build=1\n",
        now=10.0,
        timing=timing,
    )
    assert lines == ["soak.timing event=boot elapsed_sec=0.0"]
    assert timing.boot_at == 10.0
    assert judge.note_watch_marks(
        "mod.loaded version=1.21.2.3.1 build=1\n",
        now=11.0,
        timing=timing,
    ) == []
    rolled = judge.note_watch_marks(
        "mod.loaded version=1.21.2.3.1 build=1\n"
        "day.rolled version=1.21.2.3.1 day=2\n",
        now=25.5,
        timing=timing,
    )
    assert rolled == ["soak.timing event=day.rolled day=2 elapsed_sec=15.5"]
    assert timing.day_at[2] == 25.5


def test_watch_timing_day1_to_day5_uses_day6_roll():
    """day.rolled day=6 means days 1–5 finished; that span is the stutter benchmark."""
    timing = judge.SoakTiming(boot_at=100.0, day_at={2: 110.0, 3: 120.0, 4: 130.0, 5: 140.0, 6: 250.0})
    assert not judge.timing_complete(
        judge.SoakTiming(boot_at=100.0, day_at={2: 110.0, 3: 120.0}),
        through_day=5,
    )
    assert judge.timing_complete(timing, through_day=5)
    summary = judge.format_timing(timing, through_day=5)
    assert "day1_to_day5_sec=150.0" in summary
    assert "day1_sec=10.0" in summary
    assert "day5_sec=110.0" in summary


def test_chain_watch_marks_to_day1_to_day5_summary():
    # Chain: mod.loaded → day.rolled 2..6 → day1_to_day5_sec
    timing = judge.SoakTiming()
    text = "mod.loaded version=1.21.2.3.1 build=1\n"
    judge.note_watch_marks(text, now=0.0, timing=timing)
    for day, at in ((2, 10.0), (3, 20.0), (4, 30.0), (5, 40.0), (6, 90.0)):
        text += f"day.rolled version=1.21.2.3.1 day={day}\n"
        judge.note_watch_marks(text, now=at, timing=timing)
    summary = judge.format_timing(timing, through_day=5)
    assert timing.boot_at == 0.0
    assert timing.day_at[6] == 90.0
    assert "day1_to_day5_sec=90.0" in summary


def test_route_forecast_day_does_not_fail_autopilot_absent():
    """Harvest 1.24.3.48.1: routes.written day=3 is the delivery day, logged before autopilot.day.

    The clock is day.rolled. A forecast must not fail autopilot_absent while the roll is still day 2 and sales are unlogged.
    """
    # Chain: mod.loaded → routes.written forecast → day.rolled day=2 → still waiting for sales
    log = """
mod.loaded version=1.28.5.3 build=3682
intro.started version=1.28.5.3 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.continued version=1.28.5.3 day=1 call=Intro.IntroToGameTransition.Continue
time.advanced version=1.28.5.3 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.28.5.3 day=1 street=ba:street_thirdstreet number=35 kind=service sales=0 goods=0 wages=0 rent=23 marketing=0 theft=0 license=0 ongoing=23 profit=-23 check=-23 gap=0
routes.written version=1.28.5.3 routes=2 warehouses=0 warehouse=ba:street_firststreet 37 destination=ba:street_thirdstreet 35 item=ba:itemname_energydrink day=3
day.rolled version=1.28.5.3 day=2
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.28.5.3")
    assert result.status == "pending"
    assert result.reason == "waiting_for_sales"


def test_selling_store_with_no_autopilot_day_fails_as_autopilot_absent():
    """Harvest 10.4 soak: Store #1 sold day 2, but the playbook never ran (no autopilot.day).

    The SkipTime gate on the day roll kept RunAutopilot silent for days 2-10, so Store #2 never opened.
    Sales alone passed the judge. From 1.24.2.18 a roll past day 2 with no autopilot.day line fails.
    """
    log = """
mod.loaded version=1.28.5.3 build=3750
intro.started version=1.28.5.3 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.continued version=1.28.5.3 day=1 call=Intro.IntroToGameTransition.Continue
time.advanced version=1.28.5.3 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.28.5.3 day=2 street=ba:street_seventhavenue number=20 kind=service sales=1688 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=1524 check=1524 gap=0
day.rolled version=1.28.5.3 day=3
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.28.5.3")
    assert result.status == "fail"
    assert result.reason == "autopilot_absent"
    line = judge.format_judgment(result)
    assert "status=fail reason=autopilot_absent" in line


def test_harvest_live_1_25_6_checkpoint_watch_day_rolled_before_autopilot_stays_pending():
    """Harvest: 1.25.10 Aldo cp_03 watch failed autopilot_absent on day.rolled day=22.

    Live order writes sales and day.rolled before autopilot.day on the same roll.
    Watch mode must stay pending until that roll closes.
    """
    log = """
mod.loaded version=1.28.5.3 build=3682
needs.read version=1.28.5.3 day=21 energy=93.12 hunger=100 happiness=100 energyOff=false happinessOff=false
time.advanced version=1.28.5.3 day=21 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.28.5.3 day=21 street=ba:street_twentyfirststreet number=21 kind=service sales=11432.61 goods=0 wages=52.6927 rent=88 marketing=0 theft=0 license=0 ongoing=140.6927 profit=11291.92 check=11291.9173 gap=0.0027
day.rolled version=1.28.5.3 day=22
""".strip()
    watched = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.28.5.3",
        require_boot=True,
        from_checkpoint=True,
    )
    assert watched.status == "pending"
    assert watched.reason == "waiting_for_sales"
    closed = judge.judge_log(
        log + "\nperf.summary day=21 skipActive=15.73 skipHeld=116.74 toggles=1 hitches=419 top=BizTick topMaxMs=1364.1 fastMs=49325.73 fastN=166 bizMs=1610.24 bizN=5 rollMs=342.42 rollN=1 panelMs=4.04 panelN=1 introMs=48340.87 introN=282 scanMs=47921.38 scanN=289",
        day_limit=6,
        expect_version="1.28.5.3",
        require_boot=True,
        from_checkpoint=True,
    )
    assert closed.status == "fail"
    assert closed.reason == "autopilot_absent"


def test_chain_checkpoint_watch_waits_for_autopilot_day_then_sales():
    """Chain: mod.loaded → checkpoint load → day.rolled → autopilot.day → sales."""
    partial = """
mod.loaded version=1.28.5.3 build=3682
needs.read version=1.28.5.3 day=21 energy=93.12 hunger=100 happiness=100 energyOff=false happinessOff=false
spend.store version=1.28.5.3 day=21 street=ba:street_twentyfirststreet number=21 kind=service sales=11432.61 goods=0 wages=52.6927 rent=88 marketing=0 theft=0 license=0 ongoing=140.6927 profit=11291.92 check=11291.9173 gap=0.0027
day.rolled version=1.28.5.3 day=22
""".strip()
    waiting = judge.judge_log(
        partial,
        day_limit=6,
        expect_version="1.28.5.3",
        require_boot=True,
        from_checkpoint=True,
    )
    assert waiting.status == "pending"
    assert waiting.reason == "waiting_for_sales"
    done = judge.judge_log(
        partial + "\nautopilot.day version=1.28.5.3 day=22 ran=true",
        day_limit=6,
        expect_version="1.28.5.3",
        require_boot=True,
        from_checkpoint=True,
    )
    assert done.status == "pass"
    assert done.reason == "sales"
    assert done.max_sales == 11432.61


def test_selling_store_with_autopilot_day_passes_sales():
    log = """
mod.loaded version=1.28.5.3 build=3750
intro.started version=1.28.5.3 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.continued version=1.28.5.3 day=1 call=Intro.IntroToGameTransition.Continue
time.advanced version=1.28.5.3 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.28.5.3 day=2 street=ba:street_seventhavenue number=20 kind=service sales=1688 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=1524 check=1524 gap=0
autopilot.day version=1.28.5.3 day=2 ran=true
day.rolled version=1.28.5.3 day=3
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.28.5.3")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_autopilot_absent_gate_starts_at_1_24_1_so_older_sales_passes_stay_green():
    """Harvest: 1.21.x / 1.22.x / 1.23.x human PASS logs had no autopilot.day. They must stay green."""
    log = """
mod.loaded version=1.23.23 build=3740
intro.started version=1.23.23 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.continued version=1.23.23 day=1 call=Intro.IntroToGameTransition.Continue
spend.store version=1.23.23 day=2 street=ba:street_seventhavenue number=20 kind=service sales=1688 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=1524 check=1524 gap=0
day.rolled version=1.23.23 day=3
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.23.23")
    assert result.status == "pass"
    assert result.reason == "sales"


def test_empty_office_rent_no_pick_fails_no_sales():
    # Harvest: 1.23.23 soak rented 37 3rd Street (Empty Office, $23/day),
    # hit block.named where=layout slug=no-pick + breaker.tripped bare-open, $0 sales through Day 6.
    lines = [
        "mod.loaded version=1.23.23 build=3682",
        "building.rented version=1.23.23 day=1 street=ba:street_thirdstreet number=37 call=Helpers.BuildingHelper.RentBuilding",
        "block.named version=1.23.23 day=1 where=layout slug=no-pick street=ba:street_thirdstreet number=37",
        "breaker.tripped version=1.23.23 day=2 slug=bare-open street=ba:street_thirdstreet number=37",
    ]
    for day in range(1, 7):
        lines.append(
            f"spend.store version=1.23.23 day={day} street=ba:street_thirdstreet number=37 "
            "kind=other sales=0 goods=0 wages=0 rent=23 marketing=0 theft=0 "
            "license=0 ongoing=23 profit=-23 check=-23 gap=0"
        )
        lines.append(f"day.rolled version=1.23.23 day={day + 1}")
    parsed = judge.parse_log("\n".join(lines))
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.23.23")
    assert result.status == "fail"
    assert result.reason == "no_sales"
    assert result.max_sales == 0.0


def test_harvest_live_1_25_2_1_law_firm_g5_proof_is_not_alarm_g5_hold():
    """Harvest: 1.25.4.1 day 25 Law Firm g5=false while proving weekday profit.

    testing-gates harvest sink. Walk alarm must ignore a new office still proving G5.
    """
    walk_path = REPO / "script" / "soak_walk.py"
    spec = importlib.util.spec_from_file_location("soak_walk_harvest_g5", walk_path)
    walk = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_walk_harvest_g5"] = walk
    spec.loader.exec_module(walk)
    version = "1.28.5.3"
    log = "\n".join(
        [
            f"mod.loaded version={version} build=3682",
            f"intro.started version={version} day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            f"intro.continued version={version} day=1 call=Intro.IntroToGameTransition.Continue",
            f"time.advanced version={version} day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            f"layout.loaded version={version} day=1 street=ba:street_twentyfirststreet number=15 type=ba:businesstype_gym layout=Gym open=0-24 neighborhood=ba:neighborhood_lowermanhattan call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            f"spend.store version={version} day=2 street=ba:street_twentyfirststreet number=15 kind=service sales=2556.36 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=2000 check=2000 gap=0",
            f"roi.unlocked version={version} day=20 street=ba:street_twentyfirststreet number=15",
            f"store.health version={version} place=ba:street_twentyfirststreet 15 g1=true g2=true g3=true g4=true g5=true ready=true customers=290 revenue=7173.25 profits=100",
            f"store.health version={version} place=ba:street_broadwaystreet 21 g1=true g2=true g3=true g4=true g5=false ready=false customers=9 revenue=1233 profits=-297|-305.4333|499.0811",
            f"day.rolled version={version} day=26",
        ]
    )
    walked = walk.walk_log(log, expect_version=version)
    assert walked.reason != "alarm_g5_hold"


def test_harvest_live_1_25_2_1_stall_remedy_g3_fails_regress():
    """Harvest: 1.25.4.1 day 23 stall.remedy gate=g3 on Broadway Street 21."""
    regress_path = REPO / "script" / "soak_regress.py"
    spec = importlib.util.spec_from_file_location("soak_regress_harvest_g3", regress_path)
    regress = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_regress_harvest_g3"] = regress
    spec.loader.exec_module(regress)
    version = "1.28.5.3"
    log = "\n".join(
        [
            f"mod.loaded version={version} build=3682",
            f"stall.remedy version={version} day=23 place=ba:street_broadwaystreet 21 gate=g3 action=restaff attempted=false",
        ]
    )
    result = regress.regress_log(log, expect_version=version)
    assert result.status == "fail"
    assert result.reason == "alarm_g3_stall_early"


def test_harvest_live_1_25_11_checkpoint_n8_mean_13_28_fails_slow_clock():
    """Harvest: 1.25.11 Jeri cp_03 ship-window n=8 mean=13.28 fails checkpoint wall slow_clock."""
    samples_in = [12.3, 13.48, 12.82, 12.5, 13.4, 13.22, 12.71, 15.79]
    rows = [
        "mod.loaded version=1.25.11 build=3682",
        "needs.read version=1.25.11 day=19 energy=96.26 hunger=98.72 happiness=100 energyOff=false happinessOff=false",
        "time.advanced version=1.25.11 day=19 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "spend.store version=1.25.11 day=19 street=ba:street_broadwaystreet number=19 "
            "kind=service sales=11041.8 goods=0 wages=0 rent=0 marketing=0 theft=0 "
            "license=0 ongoing=0 profit=11041.8 check=11041.8 gap=0"
        ),
        "perf.summary day=19 skipActive=15.51 skipHeld=98.7 toggles=1 hitches=402 top=FastTick topMaxMs=1516.34",
    ]
    for offset, skip in enumerate(samples_in):
        rows.append(
            f"perf.summary day={20 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1939.05"
        )
    parsed = judge.parse_log("\n".join(rows))
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == samples_in
    assert 15.51 not in samples
    assert judge.mean(samples) > judge.MaxDayWallSec
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=8" in report
    assert "mean=13.28" in report
    assert "samples=12.3,13.48,12.82,12.5,13.4,13.22,12.71,15.79" in report


def test_harvest_live_1_25_11_checkpoint_n10_mean_13_18_fails_slow_clock():
    """Harvest: 1.25.11 Jeri cp_03 post-load n=10 mean=13.18 fails checkpoint wall slow_clock."""
    samples_in = [12.3, 13.48, 12.82, 12.5, 13.4, 13.22, 12.71, 15.79, 12.68, 12.88]
    rows = [
        "mod.loaded version=1.25.11 build=3682",
        "needs.read version=1.25.11 day=19 energy=96.26 hunger=98.72 happiness=100 energyOff=false happinessOff=false",
        "time.advanced version=1.25.11 day=19 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "spend.store version=1.25.11 day=19 street=ba:street_broadwaystreet number=19 "
            "kind=service sales=11041.8 goods=0 wages=0 rent=0 marketing=0 theft=0 "
            "license=0 ongoing=0 profit=11041.8 check=11041.8 gap=0"
        ),
        "perf.summary day=19 skipActive=15.51 skipHeld=98.7 toggles=1 hitches=402 top=FastTick topMaxMs=1516.34",
    ]
    for offset, skip in enumerate(samples_in):
        rows.append(
            f"perf.summary day={20 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1939.05"
        )
    parsed = judge.parse_log("\n".join(rows))
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == samples_in
    assert 15.51 not in samples
    assert judge.mean(samples) > judge.MaxDayWallSec
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=10" in report
    assert "mean=13.18" in report
    assert "samples=12.3,13.48,12.82,12.5,13.4,13.22,12.71,15.79,12.68,12.88" in report


def test_harvest_live_1_25_11_1_checkpoint_n8_mean_13_03_fails_slow_clock():
    """Harvest: 1.25.11.1 Jeri cp_03 ship-window n=8 mean=13.03 fails checkpoint wall slow_clock."""
    samples_in = [12.65, 12.67, 12.99, 13.13, 13.01, 13.06, 13.3, 13.44]
    rows = [
        "mod.loaded version=1.25.11.1 build=3682",
        "needs.read version=1.25.11.1 day=19 energy=96.26 hunger=98.72 happiness=100 energyOff=false happinessOff=false",
        "time.advanced version=1.25.11.1 day=19 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "spend.store version=1.25.11.1 day=19 street=ba:street_broadwaystreet number=19 "
            "kind=service sales=11041.8 goods=0 wages=0 rent=0 marketing=0 theft=0 "
            "license=0 ongoing=0 profit=11041.8 check=11041.8 gap=0"
        ),
        "perf.summary day=19 skipActive=15.96 skipHeld=113.3 toggles=1 hitches=428 top=FastTick topMaxMs=1512.43",
    ]
    for offset, skip in enumerate(samples_in):
        rows.append(
            f"perf.summary day={20 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1854.94"
        )
    parsed = judge.parse_log("\n".join(rows))
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == samples_in
    assert 15.96 not in samples
    assert judge.mean(samples) > judge.MaxDayWallSec
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=8" in report
    assert "mean=13.03" in report
    assert "samples=12.65,12.67,12.99,13.13,13.01,13.06,13.3,13.44" in report


def test_harvest_live_1_25_19_retail_rent_then_stamp_cash_fails_walk():
    """Harvest: 1.25.19 day 31 retail.rented then retail.missed reason=cash.

    testing-gates harvest sink. Walk must fail retail_stamp_cash, not wait for day 40.
    """
    walk_path = REPO / "script" / "soak_walk.py"
    spec = importlib.util.spec_from_file_location("soak_walk_harvest_retail_cash", walk_path)
    walk = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_walk_harvest_retail_cash"] = walk
    spec.loader.exec_module(walk)
    version = "1.28.5.3"
    log = "\n".join(
        [
            f"mod.loaded version={version} build=3682",
            f"intro.started version={version} day=1 call=Intro.IntroCharacterCustomizer.StartGame",
            f"intro.continued version={version} day=1 call=Intro.IntroToGameTransition.Continue",
            f"time.advanced version={version} day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            f"layout.loaded version={version} day=1 street=ba:street_twentyfirststreet number=15 type=ba:businesstype_gym layout=Gym open=0-24 neighborhood=ba:neighborhood_lowermanhattan call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet",
            f"spend.store version={version} day=23 street=ba:street_fifthavenue number=23 kind=service sales=12503.78 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=2000 check=2000 gap=0",
            f"retail.rented version={version} day=31 street=ba:street_fifthavenue number=57 size=M1 neighborhood=ba:neighborhood_lowermanhattan type=ba:businesstype_clothingstore call=Helpers.BuildingHelper.RentBuilding",
            f"retail.missed version={version} day=31 reason=cash",
        ]
    )
    walked = walk.walk_log(
        log,
        expect_version=version,
        from_checkpoint="cp_03_hq_office",
        until_reason="retail_flagship",
    )
    assert walked.status == "fail"
    assert walked.reason == "retail_stamp_cash"


def _live_1_25_21_checkpoint_n40_wall_log() -> str:
    samples_in = [
        12.66, 10.14, 13.02, 12.95, 12.76, 12.68, 12.95, 12.68, 10.1, 12.51,
        12.84, 12.78, 12.87, 10.2, 15.66, 10.35, 13.66, 13.04, 13.28, 12.91,
        15.88, 12.68, 12.98, 12.55, 12.62, 13.22, 12.83, 12.66, 12.87, 13.34,
        16.06, 12.36, 13.13, 13.38, 16.01, 12.71, 13.52, 16.04, 12.44, 12.74,
    ]
    rows = [
        "mod.loaded version=1.25.21 build=3682",
        "needs.read version=1.25.21 day=23 energy=86.57 hunger=94.95 happiness=100 energyOff=false happinessOff=false",
        "time.advanced version=1.25.21 day=23 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "spend.store version=1.25.21 day=23 street=ba:street_fifthavenue number=23 "
            "kind=service sales=12510.34 goods=0 wages=0 rent=0 marketing=0 theft=0 "
            "license=0 ongoing=0 profit=11041.8 check=11041.8 gap=0"
        ),
        "perf.summary day=23 skipActive=16.32 skipHeld=94.56 toggles=1 hitches=439 top=FastTick topMaxMs=1689.4",
    ]
    for offset, skip in enumerate(samples_in):
        rows.append(
            f"perf.summary day={24 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1759.17"
        )
    return "\n".join(rows)


def test_harvest_live_1_25_21_checkpoint_n40_mean_13_00_fails_slow_clock():
    """Harvest: 1.25.21 Barbara cp_03 Walk day 64 n=40 mean=13.0015 fails slow_clock.

    Printed mean=13.00 still fails because the gate is mean > 13.0.
    """
    samples_in = [
        12.66, 10.14, 13.02, 12.95, 12.76, 12.68, 12.95, 12.68, 10.1, 12.51,
        12.84, 12.78, 12.87, 10.2, 15.66, 10.35, 13.66, 13.04, 13.28, 12.91,
        15.88, 12.68, 12.98, 12.55, 12.62, 13.22, 12.83, 12.66, 12.87, 13.34,
        16.06, 12.36, 13.13, 13.38, 16.01, 12.71, 13.52, 16.04, 12.44, 12.74,
    ]
    parsed = judge.parse_log(_live_1_25_21_checkpoint_n40_wall_log())
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == samples_in
    assert 16.32 not in samples
    assert judge.mean(samples) > judge.MaxDayWallSec
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=40" in report
    assert "mean=13.00" in report
    assert "samples=12.66,10.14,13.02,12.95,12.76,12.68,12.95,12.68,10.1,12.51,12.84,12.78,12.87,10.2,15.66,10.35,13.66,13.04,13.28,12.91,15.88,12.68,12.98,12.55,12.62,13.22,12.83,12.66,12.87,13.34,16.06,12.36,13.13,13.38,16.01,12.71,13.52,16.04,12.44,12.74" in report


def test_chain_barbara_checkpoint_sales_then_wall_slow_clock():
    # Chain: checkpoint load → sales → post-load wall samples → Check-SoakWall slow_clock
    parsed = judge.parse_log(_live_1_25_21_checkpoint_n40_wall_log())
    judged = judge.judge_log(
        _live_1_25_21_checkpoint_n40_wall_log(),
        day_limit=6,
        expect_version="1.25.21",
        from_checkpoint=True,
    )
    assert judged.status == "fail"
    assert judged.reason == "slow_clock"
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"


def _live_1_25_22_checkpoint_n5_wall_log() -> str:
    samples_in = [13.28, 12.69, 12.97, 13.99, 14.04]
    rows = [
        "mod.loaded version=1.25.22 build=3682",
        "needs.read version=1.25.22 day=23 energy=90.43 hunger=100 happiness=100 energyOff=false happinessOff=false",
        "time.advanced version=1.25.22 day=23 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "spend.store version=1.25.22 day=23 street=ba:street_fifthavenue number=23 "
            "kind=service sales=12516.9 goods=0 wages=0 rent=0 marketing=0 theft=0 "
            "license=0 ongoing=0 profit=12269.36 check=12269.36 gap=0"
        ),
        "perf.summary day=23 skipActive=13.53 skipHeld=134.43 toggles=1 hitches=396 top=FastTick topMaxMs=1631.53",
    ]
    for offset, skip in enumerate(samples_in):
        rows.append(
            f"perf.summary day={24 + offset} skipActive={skip} skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=1518.25"
        )
    return "\n".join(rows)


def test_harvest_live_1_25_22_checkpoint_n5_mean_13_39_fails_slow_clock():
    """Harvest: 1.25.23 Barbara cp_03 Walk day 29 n=5 mean=13.39 fails slow_clock.

    Winner: slow_clock. Post-load samples 13.28,12.69,12.97,13.99,14.04.
    Load-day skipActive=13.53 skipHeld=134.43 stays out of the mean.
    """
    samples_in = [13.28, 12.69, 12.97, 13.99, 14.04]
    parsed = judge.parse_log(_live_1_25_22_checkpoint_n5_wall_log())
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == samples_in
    assert 13.53 not in samples
    assert judge.mean(samples) > judge.MaxDayWallSec
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=5" in report
    assert "mean=13.39" in report
    assert "samples=13.28,12.69,12.97,13.99,14.04" in report


def test_chain_barbara_1_25_22_checkpoint_sales_then_wall_slow_clock():
    # Chain: checkpoint load → sales → post-load wall samples → Check-SoakWall slow_clock
    parsed = judge.parse_log(_live_1_25_22_checkpoint_n5_wall_log())
    judged = judge.judge_log(
        _live_1_25_22_checkpoint_n5_wall_log(),
        day_limit=6,
        expect_version="1.25.22",
        from_checkpoint=True,
    )
    assert judged.status == "fail"
    assert judged.reason == "slow_clock"
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"


def test_harvest_live_1_25_31_1_checkpoint_sales_pass_does_not_hide_flagship_bag_zero():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.1. Judge sales pass is the load-day checkpoint."""
    log = """
mod.loaded version=1.25.31.1 build=3682
spend.store version=1.25.31.1 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=36990 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
retail.open version=1.25.31.1 day=68 street=ba:street_fifthavenue number=57 requirements=true showcase=561 cashier=false hours=8-22 price=0 regBags=70 totalBags=70
retail.open version=1.25.31.1 day=69 street=ba:street_fifthavenue number=57 requirements=true showcase=404 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
supply.forecast version=1.25.31.1 day=69 store=ba:street_fifthavenue 57 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag reason=short buffer=483
store.connected version=1.25.31.1 day=70 store=ba:street_fifthavenue 57 warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination drop= target=942
retail.open version=1.25.31.1 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=748 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
retail.open version=1.25.31.1 day=72 street=ba:street_fifthavenue number=57 requirements=true showcase=687 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
""".strip()
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.31.1",
        from_checkpoint=True,
    )
    assert judged.status == "pass"
    assert judged.reason == "sales"
    assert judged.max_sales == 36990
    assert "totalBags=0" in log
    assert "reason=short buffer=483" in log
    assert "target=942" in log


def test_harvest_live_1_25_31_1_paused_feed_still_dry_day_69_and_71():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 second 1.25.31.1 soak. Feed pause did not keep morning bags."""
    log = """
mod.loaded version=1.25.31.1 build=3682
spend.store version=1.25.31.1 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=36990 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
retail.open version=1.25.31.1 day=68 street=ba:street_fifthavenue number=57 requirements=true showcase=561 cashier=false hours=8-22 price=0 regBags=70 totalBags=70
retail.open version=1.25.31.1 day=69 street=ba:street_fifthavenue number=57 requirements=true showcase=385 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
supply.forecast version=1.25.31.1 day=69 store=ba:street_fifthavenue 57 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag reason=short buffer=483
hub.feed.paused version=1.25.31.1 day=69 store=ba:street_twelfthstreet 7 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag reason=short
spend.store version=1.25.31.1 day=69 street=ba:street_fifthavenue number=57 kind=retail sales=13890 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
restock.ordered version=1.25.31.1 day=69 warehouse=Import Hub 11 23rd Street, Industry City family=durables amount=3482 assign=UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentProductCellView.ChangeAssignedWarehouse start=UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder
retail.open version=1.25.31.1 day=70 street=ba:street_fifthavenue number=57 requirements=true showcase=900 cashier=true hours=8-22 price=0 regBags=81 totalBags=81
supply.forecast version=1.25.31.1 day=70 store=ba:street_fifthavenue 57 warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag reason=noplan buffer=826
store.connected version=1.25.31.1 day=70 store=ba:street_fifthavenue 57 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination drop= target=950
spend.store version=1.25.31.1 day=70 street=ba:street_fifthavenue number=57 kind=retail sales=9188 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
restock.ordered version=1.25.31.1 day=70 warehouse=Import Hub 11 23rd Street, Industry City family=durables amount=6040 assign=UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentProductCellView.ChangeAssignedWarehouse start=UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder
retail.open version=1.25.31.1 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=685 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
supply.forecast version=1.25.31.1 day=71 store=ba:street_fifthavenue 57 warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag reason=noplan buffer=560
""".strip()
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.31.1",
        from_checkpoint=True,
    )
    assert judged.status == "pass"
    assert judged.reason == "sales"
    assert judged.max_sales == 36990
    assert "totalBags=0" in log
    assert "hub.feed.paused" in log
    assert "amount=3482" in log
    assert "amount=6040" in log
    assert "target=950" in log
    assert "reason=noplan buffer=826" in log


def test_harvest_live_1_25_31_2_import_hub_bags_returned_while_registers_stayed_zero():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.2. Import Hub paper bags returned on day 72 while registers stayed at 0."""
    log = """
mod.loaded version=1.25.31.2 build=3682
spend.store version=1.25.31.2 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=36990 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
retail.open version=1.25.31.2 day=68 street=ba:street_fifthavenue number=57 requirements=true showcase=561 cashier=false hours=8-22 price=0 regBags=70 totalBags=70
hub.paperbag version=1.25.31.2 day=69 warehouse=Import Hub 11 23rd Street, Industry City amount=207 when=open
retail.open version=1.25.31.2 day=69 street=ba:street_fifthavenue number=57 requirements=true showcase=396 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
retail.open version=1.25.31.2 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=653 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
spend.store version=1.25.31.2 day=71 street=ba:street_fifthavenue number=57 kind=retail sales=0 goods=0 wages=405.686 rent=453 marketing=0 theft=865.7609 license=0 ongoing=1724.4469 profit=-1724.447 check=-1724.4469 gap=-0.0001
hub.paperbag version=1.25.31.2 day=72 warehouse=Import Hub 11 23rd Street, Industry City amount=1898 when=open
retail.open version=1.25.31.2 day=72 street=ba:street_fifthavenue number=57 requirements=true showcase=603 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
import.delivered version=1.25.31.2 day=72 warehouse=Import Hub 11 23rd Street, Industry City amount=6367 call=Entities.ImportPartnership.DoDeliveries
restock.contract version=1.25.31.2 day=72 warehouse=Import Hub 11 23rd Street, Industry City family=clothing active=true next=78 modify=true paperbag=1898 assigned=Import Hub 11 23rd Street, Industry City when=open
""".strip()
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.31.2",
        from_checkpoint=True,
    )
    assert judged.status == "pass"
    assert judged.reason == "sales"
    assert judged.max_sales == 36990
    assert "totalBags=0" in log
    assert "amount=1898" in log
    assert "amount=6367" in log
    assert "hub.stock" not in log
    assert "import.sku.delivered" not in log
    assert "store.register" not in log


def test_harvest_live_1_25_31_3_open_bags_zero_while_hub_still_holds_paperbags():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.3. Day 69 and 71 opened dry while Import Hub still held bags or waited on next=71."""
    log = """
mod.loaded version=1.25.31.3 build=3682
spend.store version=1.25.31.3 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=7551 goods=2445.935 wages=398.2387 rent=453 marketing=0 theft=579.9326 license=0 ongoing=1431.1713 profit=3673.894 check=3673.8937 gap=0.0003
retail.open version=1.25.31.3 day=68 street=ba:street_fifthavenue number=57 requirements=true showcase=561 cashier=false hours=8-22 price=0 regBags=70 totalBags=70
hub.stock version=1.25.31.3 day=69 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag amount=207 when=open
store.stock version=1.25.31.3 day=69 store=ba:street_fifthavenue 57 item=ba:itemname_paperbag amount=0 when=open
store.register version=1.25.31.3 day=69 store=ba:street_fifthavenue 57 register=QEjlYyMwXk+H14mLmd1s6A== bags=0 when=open
retail.open version=1.25.31.3 day=69 street=ba:street_fifthavenue number=57 requirements=true showcase=394 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
stock.delta version=1.25.31.3 day=69 place=ba:street_fifthavenue 57 item=ba:itemname_paperbag before=70 after=0 delta=-70 when=open
retail.open version=1.25.31.3 day=71 street=ba:street_fifthavenue number=57 requirements=true showcase=671 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
spend.store version=1.25.31.3 day=71 street=ba:street_fifthavenue number=57 kind=retail sales=0 goods=0 wages=405.6856 rent=453 marketing=0 theft=1043.537 license=0 ongoing=1902.2226 profit=-1902.223 check=-1902.2226 gap=-0.0004
retail.open version=1.25.31.3 day=72 street=ba:street_fifthavenue number=57 requirements=true showcase=610 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
store.register version=1.25.31.3 day=72 store=ba:street_fifthavenue 57 register=QEjlYyMwXk+H14mLmd1s6A== bags=1000 when=open
store.stock version=1.25.31.3 day=72 store=ba:street_fifthavenue 57 item=ba:itemname_paperbag amount=1039 when=open
import.sku.delivered version=1.25.31.3 day=72 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag amount=668 call=Entities.ImportPartnership.DoDeliveries
""".strip()
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.31.3",
        from_checkpoint=True,
    )
    assert judged.status == "pass"
    assert judged.reason == "sales"
    assert "totalBags=0" in log
    assert "amount=207" in log
    assert "delta=-70" in log
    assert "sales=0" in log
    assert "bags=1000" in log
    assert "item=ba:itemname_paperbag amount=668" in log


def test_harvest_live_1_25_31_5_shelf_trim_restamp_wiped_bags_and_day74_open_miss():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.5. Days 71-72 restamp wiped bags; day 74 sold with no retail.open."""
    log = """
mod.loaded version=1.25.31.5 build=3682
shelf.keep version=1.25.31.5 day=71 street=ba:street_fifthavenue number=57 boxes=0 need=0 keep=0 placed=12 cargo=0 pending=0 have=12 shipping=0 spareSeats=false
shelf.sold version=1.25.31.5 day=71 street=ba:street_fifthavenue number=57 where=cargo amount=11 price=13200 keep=0 haveAfter=1 call=ICargoHolder.RemoveFromCargo+GameManager.ChangeMoneySafe
retail.fitted version=1.25.31.5 day=71 street=ba:street_fifthavenue number=57 size=M1 design=Competitive storage=12 interior=100 call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet
retail.open version=1.25.31.5 day=71 hour=8 street=ba:street_fifthavenue number=57 requirements=true showcase=0 cashier=true hours=8-22 price=0 regBags=1000 totalBags=1200
spend.store version=1.25.31.5 day=71 street=ba:street_fifthavenue number=57 kind=retail sales=0 goods=0 wages=191.4915 rent=453 marketing=0 theft=1.0584 license=0 ongoing=645.5499 profit=-645.5499 check=-645.5499 gap=0
shelf.keep version=1.25.31.5 day=72 street=ba:street_fifthavenue number=57 boxes=0 need=0 keep=0 placed=12 cargo=0 pending=0 have=12 shipping=0 spareSeats=false
retail.fitted version=1.25.31.5 day=72 street=ba:street_fifthavenue number=57 size=M1 design=Competitive storage=12 interior=100 call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet
stock.delta version=1.25.31.5 day=72 hour=8 phase=import place=ba:street_fifthavenue 57 item=ba:itemname_paperbag before=1191 after=0 delta=-1191
retail.open version=1.25.31.5 day=72 hour=8 street=ba:street_fifthavenue number=57 requirements=true showcase=0 cashier=true hours=8-22 price=0 regBags=0 totalBags=0
spend.store version=1.25.31.5 day=72 street=ba:street_fifthavenue number=57 kind=retail sales=0 goods=0 wages=193.9801 rent=453 marketing=0 theft=0 license=0 ongoing=646.9801 profit=-646.9801 check=-646.9801 gap=0
spend.store version=1.25.31.5 day=74 street=ba:street_fifthavenue number=57 kind=retail sales=13959 goods=3774.286 wages=343.0045 rent=453 marketing=0 theft=729.7767 license=0 ongoing=1525.7812 profit=8658.933 check=8658.9328 gap=0.0002
""".strip()
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.31.5",
        from_checkpoint=True,
    )
    assert judged.status == "pass"
    assert judged.reason == "sales"
    assert "keep=0 placed=12" in log
    assert "retail.fitted" in log
    assert "delta=-1191" in log
    assert "sales=0" in log
    assert "day=74" in log
    assert "retail.open version=1.25.31.5 day=74" not in log
    assert "sales=13959" in log


def test_harvest_live_1_25_31_6_checkpoint_wall_mean_13_18_fails_slow_clock():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.6. Sales passed; Day 2+ mean 13.18 failed slow_clock."""
    log = "\n".join(
        [
            "mod.loaded version=1.25.31.6 build=3682",
            "run.manifest version=1.25.31.6 dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9",
            "spend.store version=1.25.31.6 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=7343 goods=0 wages=0 rent=453 marketing=0 theft=0 license=0 ongoing=453 profit=6890 check=6890 gap=0",
            "perf.summary day=68 skipActive=12.74 skipHeld=107.96 toggles=1 hitches=400 top=BizTick topMaxMs=1181.87",
            "perf.summary day=69 skipActive=12.57 skipHeld=0 toggles=0 hitches=235 top=BizTick topMaxMs=741.18",
            "perf.summary day=70 skipActive=12.67 skipHeld=0 toggles=0 hitches=250 top=BizTick topMaxMs=1653.4",
            "perf.summary day=71 skipActive=15.58 skipHeld=0 toggles=0 hitches=149 top=BizTick topMaxMs=1116",
            "perf.summary day=72 skipActive=12.84 skipHeld=0 toggles=0 hitches=180 top=BizTick topMaxMs=774.9",
            "perf.summary day=73 skipActive=12.85 skipHeld=0 toggles=0 hitches=234 top=BizTick topMaxMs=872.09",
            "perf.summary day=74 skipActive=12.56 skipHeld=0 toggles=0 hitches=153 top=BizTick topMaxMs=907.63",
            "time.advanced version=1.25.31.6 day=74 span=6d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        ]
    )
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [12.57, 12.67, 15.58, 12.84, 12.85, 12.56]
    assert judge.mean(samples) > judge.MaxDayWallSec
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.31.6",
        from_checkpoint=True,
    )
    assert judged.status == "fail"
    assert judged.reason == "slow_clock"
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=6" in report
    assert "mean=13.18" in report
    assert "samples=12.57,12.67,15.58,12.84,12.85,12.56" in report


def test_harvest_live_1_25_31_7_continue_wall_mean_13_38_fails_slow_clock():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.7. Ship window passed; continue mean 13.38 failed slow_clock."""
    log = "\n".join(
        [
            "mod.loaded version=1.25.31.7 build=3682",
            "run.manifest version=1.25.31.7 dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9",
            "spend.store version=1.25.31.7 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=7347 goods=0 wages=0 rent=453 marketing=0 theft=0 license=0 ongoing=453 profit=6894 check=6894 gap=0",
            "perf.summary day=68 skipActive=12.74 skipHeld=107.96 toggles=1 hitches=400 top=BizTick topMaxMs=1181.87",
            "perf.summary day=69 skipActive=12.74 skipHeld=0 toggles=0 hitches=266 top=BizTick topMaxMs=1155.26",
            "perf.summary day=70 skipActive=12.78 skipHeld=0 toggles=0 hitches=243 top=BizTick topMaxMs=1442.1",
            "perf.summary day=71 skipActive=12.95 skipHeld=0 toggles=0 hitches=95 top=BizTick topMaxMs=1072.17",
            "perf.summary day=72 skipActive=12.62 skipHeld=0 toggles=0 hitches=196 top=BizTick topMaxMs=713.11",
            "perf.summary day=73 skipActive=12.79 skipHeld=0 toggles=0 hitches=188 top=BizTick topMaxMs=1080.83",
            "perf.summary day=74 skipActive=12.9 skipHeld=0 toggles=0 hitches=67 top=BizTick topMaxMs=852.92",
            "perf.summary day=75 skipActive=12.78 skipHeld=0 toggles=0 hitches=190 top=BizTick topMaxMs=1001.83",
            "perf.summary day=76 skipActive=12.62 skipHeld=0 toggles=0 hitches=186 top=BizTick topMaxMs=952.26",
            "perf.summary day=77 skipActive=13.13 skipHeld=0 toggles=0 hitches=171 top=BizTick topMaxMs=918.41",
            "perf.summary day=78 skipActive=15.58 skipHeld=0 toggles=0 hitches=288 top=BizTick topMaxMs=1106.23",
            "perf.summary day=79 skipActive=12.38 skipHeld=0 toggles=0 hitches=140 top=BizTick topMaxMs=1131.96",
            "perf.summary day=80 skipActive=12.64 skipHeld=0 toggles=0 hitches=89 top=BizTick topMaxMs=1099.44",
            "perf.summary day=81 skipActive=13.28 skipHeld=0 toggles=0 hitches=267 top=BizTick topMaxMs=1146.75",
            "perf.summary day=82 skipActive=15.95 skipHeld=0 toggles=0 hitches=242 top=BizTick topMaxMs=1336.19",
            "perf.summary day=83 skipActive=12.78 skipHeld=0 toggles=0 hitches=83 top=BizTick topMaxMs=1422.11",
            "perf.summary day=84 skipActive=16.08 skipHeld=0 toggles=0 hitches=238 top=BizTick topMaxMs=1242.82",
            "time.advanced version=1.25.31.7 day=84 span=16d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        ]
    )
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [12.74, 12.78, 12.95, 12.62, 12.79, 12.9, 12.78, 12.62, 13.13, 15.58, 12.38, 12.64, 13.28, 15.95, 12.78, 16.08]
    assert judge.mean(samples) > judge.MaxDayWallSec
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.31.7",
        from_checkpoint=True,
    )
    assert judged.status == "fail"
    assert judged.reason == "slow_clock"
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=16" in report
    assert "mean=13.38" in report
    assert "samples=12.74,12.78,12.95,12.62,12.79,12.9,12.78,12.62,13.13,15.58,12.38,12.64,13.28,15.95,12.78,16.08" in report


def test_harvest_live_1_25_31_8_continue_wall_mean_13_01_fails_slow_clock():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.8. Ship window passed; continue mean 13.01 failed slow_clock."""
    log = "\n".join(
        [
            "mod.loaded version=1.25.31.8 build=3682",
            "run.manifest version=1.25.31.8 dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9",
            "spend.store version=1.25.31.8 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=6942 goods=0 wages=0 rent=453 marketing=0 theft=0 license=0 ongoing=453 profit=6489 check=6489 gap=0",
            "perf.summary day=68 skipActive=12.49 skipHeld=85.54 toggles=1 hitches=357 top=BizTick topMaxMs=1129.81",
            "perf.summary day=69 skipActive=12.89 skipHeld=0 toggles=0 hitches=235 top=BizTick topMaxMs=635.59",
            "perf.summary day=70 skipActive=12.83 skipHeld=0 toggles=0 hitches=212 top=BizTick topMaxMs=1650.42",
            "perf.summary day=71 skipActive=12.64 skipHeld=0 toggles=0 hitches=57 top=BizTick topMaxMs=1033.17",
            "perf.summary day=72 skipActive=13.07 skipHeld=0 toggles=0 hitches=242 top=BizTick topMaxMs=773.02",
            "perf.summary day=73 skipActive=12.5 skipHeld=0 toggles=0 hitches=251 top=BizTick topMaxMs=827.06",
            "perf.summary day=74 skipActive=12.85 skipHeld=0 toggles=0 hitches=104 top=BizTick topMaxMs=1313.96",
            "perf.summary day=75 skipActive=12.45 skipHeld=0 toggles=0 hitches=225 top=BizTick topMaxMs=865.92",
            "perf.summary day=76 skipActive=12.5 skipHeld=0 toggles=0 hitches=189 top=BizTick topMaxMs=1159.84",
            "perf.summary day=77 skipActive=13.41 skipHeld=0 toggles=0 hitches=191 top=BizTick topMaxMs=951.95",
            "perf.summary day=78 skipActive=12.54 skipHeld=0 toggles=0 hitches=229 top=BizTick topMaxMs=1100.77",
            "perf.summary day=79 skipActive=15.41 skipHeld=0 toggles=0 hitches=189 top=BizTick topMaxMs=1135.1",
            "time.advanced version=1.25.31.8 day=79 span=11d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        ]
    )
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [12.89, 12.83, 12.64, 13.07, 12.5, 12.85, 12.45, 12.5, 13.41, 12.54, 15.41]
    assert judge.mean(samples) > judge.MaxDayWallSec
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.31.8",
        from_checkpoint=True,
    )
    assert judged.status == "fail"
    assert judged.reason == "slow_clock"
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=11" in report
    assert "mean=13.01" in report
    assert "samples=12.89,12.83,12.64,13.07,12.5,12.85,12.45,12.5,13.41,12.54,15.41" in report


def test_harvest_live_1_25_31_9_continue_wall_mean_13_15_fails_slow_clock():
    """Harvest: 2026-12-28 Wanda Tocco cp_04 1.25.31.9. Bags held; continue mean 13.15 failed slow_clock."""
    log = "\n".join(
        [
            "mod.loaded version=1.25.31.9 build=3682",
            "run.manifest version=1.25.31.9 dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9",
            "spend.store version=1.25.31.9 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=7388 goods=0 wages=0 rent=453 marketing=0 theft=0 license=0 ongoing=453 profit=6935 check=6935 gap=0",
            "perf.summary day=68 skipActive=12.59 skipHeld=102.45 toggles=1 hitches=380 top=FastTick topMaxMs=1068.81",
            "perf.summary day=69 skipActive=12.97 skipHeld=0 toggles=0 hitches=274 top=BizTick topMaxMs=986.9",
            "perf.summary day=70 skipActive=13.06 skipHeld=0 toggles=0 hitches=236 top=BizTick topMaxMs=1918.62",
            "perf.summary day=71 skipActive=13.11 skipHeld=0 toggles=0 hitches=105 top=BizTick topMaxMs=1028.28",
            "perf.summary day=72 skipActive=12.6 skipHeld=0 toggles=0 hitches=165 top=BizTick topMaxMs=1052.71",
            "perf.summary day=73 skipActive=12.57 skipHeld=0 toggles=0 hitches=229 top=BizTick topMaxMs=773.86",
            "perf.summary day=74 skipActive=12.82 skipHeld=0 toggles=0 hitches=187 top=BizTick topMaxMs=817.95",
            "perf.summary day=75 skipActive=12.72 skipHeld=0 toggles=0 hitches=161 top=BizTick topMaxMs=840.06",
            "perf.summary day=76 skipActive=12.47 skipHeld=0 toggles=0 hitches=228 top=BizTick topMaxMs=1334.28",
            "perf.summary day=77 skipActive=15.64 skipHeld=0 toggles=0 hitches=197 top=BizTick topMaxMs=1255.16",
            "perf.summary day=78 skipActive=15.58 skipHeld=0 toggles=0 hitches=228 top=BizTick topMaxMs=997.8",
            "perf.summary day=79 skipActive=12.73 skipHeld=0 toggles=0 hitches=231 top=BizTick topMaxMs=1000.95",
            "perf.summary day=80 skipActive=12.86 skipHeld=0 toggles=0 hitches=110 top=BizTick topMaxMs=1154.92",
            "perf.summary day=81 skipActive=13.25 skipHeld=0 toggles=0 hitches=199 top=BizTick topMaxMs=990.36",
            "perf.summary day=82 skipActive=12.62 skipHeld=0 toggles=0 hitches=211 top=BizTick topMaxMs=1058.1",
            "perf.summary day=83 skipActive=12.66 skipHeld=0 toggles=0 hitches=105 top=BizTick topMaxMs=1571.74",
            "perf.summary day=84 skipActive=12.92 skipHeld=0 toggles=0 hitches=160 top=BizTick topMaxMs=1106.9",
            "perf.summary day=85 skipActive=12.96 skipHeld=0 toggles=0 hitches=260 top=BizTick topMaxMs=1154.81",
            "time.advanced version=1.25.31.9 day=85 span=17d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        ]
    )
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == [12.97, 13.06, 13.11, 12.6, 12.57, 12.82, 12.72, 12.47, 15.64, 15.58, 12.73, 12.86, 13.25, 12.62, 12.66, 12.92, 12.96]
    assert judge.mean(samples) > judge.MaxDayWallSec
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.25.31.9",
        from_checkpoint=True,
    )
    assert judged.status == "fail"
    assert judged.reason == "slow_clock"
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "fail"
    assert wall.reason == "slow_clock"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=17" in report
    assert "mean=13.15" in report
    assert "samples=12.97,13.06,13.11,12.6,12.57,12.82,12.72,12.47,15.64,15.58,12.73,12.86,13.25,12.62,12.66,12.92,12.96" in report


def _live_1_25_34_cp04_wall_log(perf_rows: list[str]) -> str:
    return "\n".join(
        [
            "mod.loaded version=1.25.36 build=3682",
            "run.manifest version=1.25.36 dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9",
            "time.advanced version=1.25.36 day=68 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            "spend.store version=1.25.36 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=7105 goods=0 wages=0 rent=453 marketing=0 theft=0 license=0 ongoing=453 profit=6652 check=6652 gap=0",
            *perf_rows,
        ]
    )


def test_harvest_live_1_25_34_cp04_n4_mean_13_44_fails_slow_clock():
    """Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.36. Four days just over 13s failed slow_clock."""
    log = _live_1_25_34_cp04_wall_log(
        [
            "perf.summary day=68 skipActive=12.69 skipHeld=102.7 toggles=1 hitches=372 top=BizTick topMaxMs=1710.31",
            "perf.summary day=69 skipActive=13.46 skipHeld=0 toggles=0 hitches=215 top=BizTick topMaxMs=995.69",
            "perf.summary day=70 skipActive=13.28 skipHeld=0 toggles=0 hitches=229 top=BizTick topMaxMs=955.15",
            "perf.summary day=71 skipActive=13.67 skipHeld=0 toggles=0 hitches=199 top=BizTick topMaxMs=872.78",
            "perf.summary day=72 skipActive=13.35 skipHeld=0 toggles=0 hitches=165 top=BizTick topMaxMs=1037.25",
        ]
    )
    parsed = judge.parse_log(log)
    assert judge.day2_plus_wall_samples(parsed, from_checkpoint=True) == [13.46, 13.28, 13.67, 13.35]
    judged = judge.judge_log(log, day_limit=6, expect_version="1.25.36", from_checkpoint=True)
    assert (judged.status, judged.reason) == ("fail", "slow_clock")
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert (wall.status, wall.reason) == ("fail", "slow_clock")
    assert "n=4 mean=13.44" in judge.format_wall_report(parsed, from_checkpoint=True)


def test_harvest_live_1_25_34_cp04_rerun_n4_mean_12_68_passes():
    """Harvest: 2026-12-29 rerun of the same build. One 13.08s day stays inside the mean."""
    log = _live_1_25_34_cp04_wall_log(
        [
            "perf.summary day=68 skipActive=12.81 skipHeld=101.02 toggles=1 hitches=390 top=BizTick topMaxMs=1657.84",
            "perf.summary day=69 skipActive=12.31 skipHeld=0 toggles=0 hitches=222 top=BizTick topMaxMs=798.9",
            "perf.summary day=70 skipActive=12.75 skipHeld=0 toggles=0 hitches=248 top=BizTick topMaxMs=869.14",
            "perf.summary day=71 skipActive=12.56 skipHeld=0 toggles=0 hitches=107 top=BizTick topMaxMs=655.08",
            "perf.summary day=72 skipActive=13.08 skipHeld=0 toggles=0 hitches=247 top=BizTick topMaxMs=729.18",
        ]
    )
    parsed = judge.parse_log(log)
    judged = judge.judge_log(log, day_limit=6, expect_version="1.25.36", from_checkpoint=True)
    assert (judged.status, judged.reason) == ("pass", "sales")
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert (wall.status, wall.reason) == ("pass", "wall")
    assert "n=4 mean=12.68" in judge.format_wall_report(parsed, from_checkpoint=True)


def test_harvest_live_1_25_35_cp04_day92_spend_dump_tick_fails_raw_cap_walk():
    """Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.36.

    Cash held above reserve, but the day 92 tick took 2785.24 ms, 1623.08 ms of
    it in Roll.SpendDump. Winner: alarm_tick.
    """
    walk_path = REPO / "script" / "soak_walk.py"
    spec = importlib.util.spec_from_file_location("soak_walk_harvest_raw_cap", walk_path)
    walk = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_walk_harvest_raw_cap"] = walk
    spec.loader.exec_module(walk)
    log = """
mod.loaded version=1.28.5.3 build=3682
spend.store version=1.28.5.3 day=68 street=ba:street_fifthavenue number=57 kind=retail sales=36990 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=0 check=0 gap=0
autopilot.day version=1.28.5.3 day=68 ran=true
day.rolled version=1.28.5.3 day=68
day.rolled version=1.28.5.3 day=93
cost.read version=1.28.5.3 day=93 cash=362720.8 wages=25131.8122 rent=2587 marketing=6500 loan=0 truck=0 unassigned=0 daily=34218.8122 reserve=239531.6853
autopilot.day version=1.28.5.3 day=93 ran=true
audit.summary version=1.28.5.3 day=93 unconnected=0 emptySlots=0 dry=0 mixed=1 unstaffed=0 missingPlans=1 cashBelowReserve=0 pinMismatch=0 bareLeases=0 unboundHr=0 healed=0
perf.biztick day=92 top=Roll topMs=1705.1 totalMs=2785.18 calls=4
perf.summary day=92 skipActive=12.45 skipHeld=0 toggles=0 hitches=195 top=BizTick topMaxMs=2785.24 fastMs=1284.8 fastN=21 bizMs=2972.02 bizN=4 rollMs=637.94 rollN=1 panelMs=0 panelN=0 introMs=0 introN=0 scanMs=670.49 scanN=2
perf.roll day=92 top=Roll.SpendDump topMs=1623.08 totalMs=1697.25 ReadStoresMs=5.75 ReadCostMs=0.3 SpendDumpMs=1623.08 ReadGarageCargoMs=0.13 ReadYieldsMs=0.11 ReadBuildingsMs=0.4 SignGymDrinksMs=4.93 ClimbGymCoversMs=6.81 StatementDumpMs=14.72 RouteDumpMs=18.64 SupplyNightMs=22.37
""".strip()
    judged = judge.judge_log(log, day_limit=6, expect_version="1.28.5.3", from_checkpoint=True)
    assert (judged.status, judged.reason) == ("pass", "sales")
    walked = walk.walk_log(
        log,
        expect_version="1.28.5.3",
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_raw_cap",
        until_day=100,
    )
    assert (walked.status, walked.reason) == ("fail", "alarm_tick")


def _live_1_25_37_cp04_sidecar_wall_log(last_roll: int = 76, samples=(15.87, 12.97, 12.74, 13.22, 13.23, 12.65, 20.05)) -> str:
    v = "version=1.25.37"
    skips = {68: 15.97, **{69 + i: s for i, s in enumerate(samples)}}
    rows = [
        f"mod.loaded {v} build=3682",
        f"run.manifest {v} dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9 orphans=7",
        f"sidecar.opened {v} day=68 run_id=20261230T004753Z-7413826a schema=1 keepDays=7 maxPinned=10",
        f"sidecar.snapshot {v} day=68 hour=3 phase=load snap=1 rows=86 zeroes=3",
        f"time.advanced {v} day=68 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        f"spend.store {v} day=68 street=ba:street_broadwaystreet number=21 kind=cost sales=36990 goods=0 wages=12542.24 rent=297 marketing=3250 theft=0 license=0 ongoing=16089.24 profit=20900.77 check=20900.76 gap=0.01",
    ]
    for day in range(69, last_roll + 1):
        if day == 72:
            rows.append("routes.written version=1.25.37 routes=15 warehouses=21 warehouse=ba:street_firststreet 37 destination=ba:street_thirdavenue 11 item=ba:itemname_sodacan day=78")
        rows += [
            f"day.rolled {v} day={day}",
            f"sidecar.rolled {v} day={day} kept={min(day - 68, 7)} purged={int(day >= 76)} pinned=0 stores=10 decisions=1 debt=0 dailyInterest=0 loanPayDay=0 reserve=170531.09 avail=543791.91 rawCapBy=none",
            f"sidecar.snapshot {v} day={day} hour=1 phase=restock snap={day} rows=78 zeroes=4",
            f"loan.skipped {v} day={day} reason=self_fund target=factory-stamp avail=500001.4 need=570000 shortfall=69998.6 reserve=206367.2 profit=39911 loanPayDay=0 cover=19955.5",
            f"autopilot.day {v} day={day} ran=true",
            f"perf.summary day={day - 1} skipActive={skips[day - 1]} skipHeld={98.09 if day == 69 else 0} toggles=0 hitches=192 top=BizTick topMaxMs=1717.92 fastMs=1737.32 fastN=22 bizMs=2045.54 bizN=5 rollMs=1069.72 rollN=1",
        ]
    return "\n".join(rows) + "\n"


def test_harvest_live_1_25_37_cp04_n3_mean_13_86_fails_slow_clock():
    """Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.37. One 15.87 s day failed the sidecar walk at n=3."""
    parsed = judge.parse_log(_live_1_25_37_cp04_sidecar_wall_log(72))
    assert judge.day2_plus_wall_samples(parsed, from_checkpoint=True) == [15.87, 12.97, 12.74]
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert (wall.status, wall.reason) == ("fail", "slow_clock")
    assert "n=3 mean=13.86" in judge.format_wall_report(parsed, from_checkpoint=True)


def test_chain_1_25_37_sidecar_pass_does_not_hide_slow_clock():
    # Chain: checkpoint load → sidecar.opened → sales → first trace purge → slow_clock
    walk_path = REPO / "script" / "soak_walk.py"
    spec = importlib.util.spec_from_file_location("soak_walk_harvest_sidecar", walk_path)
    walk = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_walk_harvest_sidecar"] = walk
    spec.loader.exec_module(walk)
    log = _live_1_25_37_cp04_sidecar_wall_log()
    assert judge.evidence_fault(judge.parse_log(log)) is None
    assert walk.load_sidecar().score(log) == ("pass", "sidecar", 76)
    walked = walk.walk_log(log, expect_version="1.25.37", from_checkpoint="cp_04_wh_retail", until_reason="sidecar", until_day=85)
    # Winner: slow_clock over the passing sidecar hold.
    assert (walked.status, walked.reason) == ("fail", "slow_clock")


def _live_1_27_2_cp04_n6_slow_mod_log() -> str:
    rows = [
        "mod.loaded version=1.28.5.3 build=3682",
        "run.manifest version=1.28.5.3 dirty=false checkpoint=cp_04_wh_retail loadDay=68",
        "time.advanced version=1.28.5.3 day=68 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        "spend.store version=1.28.5.3 day=68 street=ba:street_broadwaystreet number=21 kind=cost sales=36990 goods=0 wages=12459.63 rent=297 marketing=3250 theft=0 license=0 ongoing=16006.63 profit=20983.37 check=20983.37 gap=0",
        "perf.summary day=68 skipActive=12.24 skipHeld=111.38 toggles=1 hitches=384 top=BizTick topMaxMs=1834.17 modMs=41230.57 buildings=10",
        "day.rolled version=1.28.5.3 day=69",
        "perf.summary day=69 skipActive=13.91 skipHeld=0 toggles=0 hitches=249 top=BizTick topMaxMs=694.21 modMs=4200.39 buildings=10",
        "day.rolled version=1.28.5.3 day=70",
        "perf.summary day=70 skipActive=12.5 skipHeld=0 toggles=0 hitches=262 top=BizTick topMaxMs=990.51 modMs=3204.48 buildings=11",
        "day.rolled version=1.28.5.3 day=71",
        "perf.summary day=71 skipActive=13.48 skipHeld=0 toggles=0 hitches=172 top=BizTick topMaxMs=747.66 modMs=3427.79 buildings=11",
        "day.rolled version=1.28.5.3 day=72",
        "perf.summary day=72 skipActive=13.03 skipHeld=0 toggles=0 hitches=189 top=BizTick topMaxMs=603.89 modMs=3018.7 buildings=11",
        "day.rolled version=1.28.5.3 day=73",
        "perf.summary day=73 skipActive=12.54 skipHeld=0 toggles=0 hitches=251 top=BizTick topMaxMs=582.09 modMs=2617.4 buildings=11",
        "day.rolled version=1.28.5.3 day=74",
        "perf.summary day=74 skipActive=12.27 skipHeld=0 toggles=0 hitches=224 top=BizTick topMaxMs=656.43 modMs=2578.76 buildings=11",
        "day.rolled version=1.28.5.3 day=75",
    ]
    return "\n".join(rows) + "\n"


def test_harvest_live_1_27_2_cp04_n6_mod_mean_3174_fails_slow_mod():
    """Harvest: 1.27.2 Wanda Tocco cp_04 after the jewelry tick cache.

    Day mean 12.96 is inside 13.40952. n=6 meanMod 3174.59 is over 3137.65.
    Day 69 modMs 4200.39 is the heavy first post-load sample.
    """
    log = _live_1_27_2_cp04_n6_slow_mod_log()
    parsed = judge.parse_log(log)
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    mods = judge.day2_plus_mod_samples(parsed, from_checkpoint=True)
    assert samples == [13.91, 12.5, 13.48, 13.03, 12.54, 12.27]
    assert mods == [4200.39, 3204.48, 3427.79, 3018.7, 2617.4, 2578.76]
    assert judge.mean(samples) < judge.CheckpointMaxDayWallSec
    assert judge.mean(mods) > judge.CheckpointMaxModMs
    wall = judge.wall_check(parsed, from_checkpoint=True)
    # Winner: checkpoint mod budget. Day mean 12.96 does not hide slow_mod.
    assert (wall.status, wall.reason) == ("fail", "slow_mod")
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "n=6" in report
    assert "mean=12.96" in report
    assert "meanMod=3174.59" in report
    assert "max_mod=3137.65" in report
    assert "samples=13.91,12.5,13.48,13.03,12.54,12.27" in report


def test_chain_1_27_2_checkpoint_sales_then_n6_mod_budget_fails_slow_mod():
    # Chain: checkpoint load → sales → n=6 post-load samples → n=6 mod budget → slow_mod
    walk_path = REPO / "script" / "soak_walk.py"
    spec = importlib.util.spec_from_file_location("soak_walk_harvest_1272", walk_path)
    walk = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_walk_harvest_1272"] = walk
    spec.loader.exec_module(walk)
    log = _live_1_27_2_cp04_n6_slow_mod_log()
    judged = judge.judge_log(
        log,
        day_limit=6,
        expect_version="1.28.5.3",
        from_checkpoint=True,
    )
    walked = walk.walk_log(
        log,
        expect_version="1.28.5.3",
        from_checkpoint="cp_04_wh_retail",
        until_reason="factory_live",
        until_day=100,
    )
    # Winner: slow_mod after sales. Day mean 12.96 stays inside 13.40952.
    assert (judged.status, judged.reason) == ("fail", "slow_mod")
    assert (walked.status, walked.reason) == ("fail", "slow_mod")


def test_harvest_live_1_25_37_rerun_n3_mean_13_09_fails_slow_clock():


    """Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.37 rerun.

    perf.summary closes on the 3 s business tick, so five ticks (15.98 s) were
    followed by three (10.23 s). The gate fails at n=3; the seven-day mean is 12.95.
    """
    samples = (15.98, 10.23, 13.05, 13.18, 12.75, 12.56, 12.92)
    early = judge.parse_log(_live_1_25_37_cp04_sidecar_wall_log(72, samples))
    wall = judge.wall_check(early, from_checkpoint=True)
    assert (wall.status, wall.reason) == ("fail", "slow_clock")
    assert "n=3 mean=13.09" in judge.format_wall_report(early, from_checkpoint=True)
    full = judge.parse_log(_live_1_25_37_cp04_sidecar_wall_log(76, samples))
    assert "status=pass reason=wall n=7 mean=12.95" in judge.format_wall_report(full, from_checkpoint=True)
