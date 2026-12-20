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
        "mod.loaded version=1.25.2.2 build=3682",
        "intro.started version=1.25.2.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame",
        "time.advanced version=1.25.2.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            "spend.store version=1.25.2.2 day=2 street=ba:street_seventhavenue number=15 "
            "kind=retail sales=900 goods=100 wages=0 rent=87 marketing=0 theft=0 "
            "license=0 ongoing=87 profit=713 check=713 gap=0"
        ),
        f"perf.summary day=2 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=2500 {phases}",
        f"perf.summary day=3 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=2500 {phases}",
        f"perf.summary day=4 skipActive=14.0 skipHeld=0 toggles=0 hitches=1 top=BizTick topMaxMs=2500 {phases}",
    ]
    parsed = judge.parse_log("\n".join(lines))
    assert parsed.perf_summaries[0]["bizMs"] == "4200"
    assert parsed.perf_summaries[0]["bizN"] == "6"
    assert parsed.perf_summaries[0]["skipActive"] == "14.0"
    samples = judge.day2_plus_wall_samples(parsed)
    assert samples == [14.0, 14.0, 14.0]
    result = judge.judge_parsed(parsed, day_limit=6, expect_version="1.25.2.2")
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
            "mod.loaded version=1.25.2.2 build=3682",
            "time.advanced version=1.25.2.2 day=51 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
            "staff.held version=1.25.2.2 day=51 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
            _perf(51, 13.92, 11, 3700, 1090),
            "staff.held version=1.25.2.2 day=52 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
            _perf(52, 15.72, 468, 3076, 1090),
            "staff.held version=1.25.2.2 day=53 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
            _perf(53, 13.03, 506, 3295, 1191),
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
    assert "14." in report


def test_continue_roll_over_two_seconds_fails():
    log = "\n".join(
        [
            "mod.loaded version=1.25.2.2 build=3682",
            "staff.held version=1.25.2.2 day=55 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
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
            "mod.loaded version=1.25.2.2 build=3682",
            "staff.held version=1.25.2.2 day=56 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(56, 12.98, 14, 4150, 1100),
            "staff.held version=1.25.2.2 day=57 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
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
            "mod.loaded version=1.25.2.2 build=3682",
            "staff.held version=1.25.2.2 day=54 employees=47 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(54, 13.44, 500, 3600, 1100),
            "staff.held version=1.25.2.2 day=55 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(55, 14.00, 500, 5200, 1100),
        ]
    )
    assert judge.continue_clock(judge.parse_log(hired)).status == "pass"
    rented = "\n".join(
        [
            "mod.loaded version=1.25.2.2 build=3682",
            "staff.held version=1.25.2.2 day=57 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(57, 13.00, 100, 3000, 1100),
            "building.rented version=1.25.2.2 day=58 street=ba:street_ninthavenue number=26 call=Helpers.BuildingHelper.RentBuilding",
            "staff.held version=1.25.2.2 day=58 employees=51 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(58, 15.74, 100, 4500, 1100),
        ]
    )
    assert judge.continue_clock(judge.parse_log(rented)).status == "pass"


def test_continue_partial_day_and_a_slow_rate_stay_out_of_the_wall_mean():
    partial = "\n".join(
        [
            "mod.loaded version=1.25.2.2 build=3682",
            _perf(50, 3.26, 298, 935, 5000, held=72.13),
            "staff.held version=1.25.2.2 day=51 employees=47 raised=0 aged=0 complaints=0 poach=0 sick=0",
            _perf(51, 13.92, 11, 3700, 1090),
        ]
    )
    clock = judge.continue_clock(judge.parse_log(partial))
    assert clock.status == "pass"
    assert clock.reason == "tick"
    slow = "\n".join(
        [
            "mod.loaded version=1.25.2.2 build=3682",
            "time.advanced version=1.25.2.2 day=2 span=365d rate=40 reason=frame call=Timemachine.TimeMachine.SkipTime",
            _perf(2, 12.0, 10, 800, 400),
        ]
    )
    assert judge.continue_clock(judge.parse_log(slow)).reason == "slow_clock"
    idle = "\n".join(
        [
            "mod.loaded version=1.25.2.2 build=3682",
            "time.idle version=1.25.2.2 day=3 reason=slow",
            _perf(3, 12.0, 10, 800, 400),
        ]
    )
    assert judge.continue_clock(judge.parse_log(idle)).reason == "slow_clock"


def test_chain_perf_sums_to_continue_log_clock():
    # Chain: mod.loaded → perf.summary phase sums → continue log clock, wall mean reported
    lines = [
        "mod.loaded version=1.25.2.2 build=3682",
        "time.advanced version=1.25.2.2 day=51 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        "staff.held version=1.25.2.2 day=51 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
        _perf(51, 13.92, 11, 3700, 1090),
        "staff.held version=1.25.2.2 day=52 employees=47 raised=1 aged=0 complaints=0 poach=0 sick=0",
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
mod.loaded version=1.25.2.2 build=3682
intro.started version=1.25.2.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.continued version=1.25.2.2 day=1 call=Intro.IntroToGameTransition.Continue
time.advanced version=1.25.2.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.25.2.2 day=1 street=ba:street_thirdstreet number=35 kind=service sales=0 goods=0 wages=0 rent=23 marketing=0 theft=0 license=0 ongoing=23 profit=-23 check=-23 gap=0
routes.written version=1.25.2.2 routes=2 warehouses=0 warehouse=ba:street_firststreet 37 destination=ba:street_thirdstreet 35 item=ba:itemname_energydrink day=3
day.rolled version=1.25.2.2 day=2
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.25.2.2")
    assert result.status == "pending"
    assert result.reason == "waiting_for_sales"


def test_selling_store_with_no_autopilot_day_fails_as_autopilot_absent():
    """Harvest 10.4 soak: Store #1 sold day 2, but the playbook never ran (no autopilot.day).

    The SkipTime gate on the day roll kept RunAutopilot silent for days 2-10, so Store #2 never opened.
    Sales alone passed the judge. From 1.24.2.18 a roll past day 2 with no autopilot.day line fails.
    """
    log = """
mod.loaded version=1.25.2.2 build=3750
intro.started version=1.25.2.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.continued version=1.25.2.2 day=1 call=Intro.IntroToGameTransition.Continue
time.advanced version=1.25.2.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.25.2.2 day=2 street=ba:street_seventhavenue number=20 kind=service sales=1688 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=1524 check=1524 gap=0
day.rolled version=1.25.2.2 day=3
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.25.2.2")
    assert result.status == "fail"
    assert result.reason == "autopilot_absent"
    line = judge.format_judgment(result)
    assert "status=fail reason=autopilot_absent" in line


def test_selling_store_with_autopilot_day_passes_sales():
    log = """
mod.loaded version=1.25.2.2 build=3750
intro.started version=1.25.2.2 day=1 call=Intro.IntroCharacterCustomizer.StartGame
intro.continued version=1.25.2.2 day=1 call=Intro.IntroToGameTransition.Continue
time.advanced version=1.25.2.2 day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime
spend.store version=1.25.2.2 day=2 street=ba:street_seventhavenue number=20 kind=service sales=1688 goods=0 wages=0 rent=0 marketing=0 theft=0 license=0 ongoing=0 profit=1524 check=1524 gap=0
autopilot.day version=1.25.2.2 day=2 ran=true
day.rolled version=1.25.2.2 day=3
""".strip()
    result = judge.judge_log(log, day_limit=6, expect_version="1.25.2.2")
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
    """Harvest: 1.25.2.2 day 25 Law Firm g5=false while proving weekday profit.

    testing-gates harvest sink. Walk alarm must ignore a new office still proving G5.
    """
    walk_path = REPO / "script" / "soak_walk.py"
    spec = importlib.util.spec_from_file_location("soak_walk_harvest_g5", walk_path)
    walk = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_walk_harvest_g5"] = walk
    spec.loader.exec_module(walk)
    version = "1.25.2.2"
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
    """Harvest: 1.25.2.2 day 23 stall.remedy gate=g3 on Broadway Street 21."""
    regress_path = REPO / "script" / "soak_regress.py"
    spec = importlib.util.spec_from_file_location("soak_regress_harvest_g3", regress_path)
    regress = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_regress_harvest_g3"] = regress
    spec.loader.exec_module(regress)
    version = "1.25.2.2"
    log = "\n".join(
        [
            f"mod.loaded version={version} build=3682",
            f"stall.remedy version={version} day=23 place=ba:street_broadwaystreet 21 gate=g3 action=restaff attempted=false",
        ]
    )
    result = regress.regress_log(log, expect_version=version)
    assert result.status == "fail"
    assert result.reason == "alarm_g3_stall_early"
