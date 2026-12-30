"""10.6e.5 two-part speed gate: full-window day mean plus a mod-time budget."""

from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
JUDGE_PATH = REPO / "script" / "soak_judge.py"
WALK_PATH = REPO / "script" / "soak_walk.py"
WALL_PATH = REPO / "script" / "Check-SoakWall.py"

VERSION = "1.25.42"
OLD_VERSION = "1.25.41"


def _load(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


judge = _load("soak_judge_speed_gate", JUDGE_PATH)
walk = _load("soak_walk_speed_gate", WALK_PATH)
wall_cli = _load("check_soak_wall_speed_gate", WALL_PATH)

# 10.6e.3 live cp_04 days 69-81. Mean skipActive 12.4869; mean modMs 2677.52.
LIVE_1_25_40_SKIP = (
    13.33, 12.32, 13.66, 12.42, 12.40, 12.32, 12.08, 12.47, 11.92, 12.75, 12.11, 12.40, 12.15,
)
LIVE_1_25_40_MOD = (
    3612.57, 2562.81, 4286.95, 2137.52, 2944.67, 2384.88, 2567.97,
    2343.71, 1867.33, 3062.42, 2296.17, 2433.68, 2307.02,
)
LIVE_1_25_40_TICK = (
    667.84, 1011.41, 791.12, 630.62, 467.04, 473.94, 539.37,
    561.05, 673.89, 485.81, 427.70, 598.12, 460.10,
)
# 10.6e.1 clock-only days 69-73.
CLOCK_ONLY_SKIP = (10.74, 10.61, 10.77, 10.65, 10.89)


def _perf(day: int, skip: float, mod_ms: float = 2000.0, tick: float = 400.0, skip_held: float = 0.0) -> str:
    return (
        f"perf.summary day={day} skipActive={skip} skipHeld={skip_held} toggles=0 hitches=1 "
        f"top=BizTick topMaxMs={tick} modMs={mod_ms} buildings=11"
    )


def _checkpoint_log(
    samples: tuple[float, ...] | list[float],
    mods: tuple[float, ...] | list[float] | None = None,
    ticks: tuple[float, ...] | list[float] | None = None,
    version: str = VERSION,
    load_day: int = 68,
    extra: list[str] | None = None,
    sales: float = 36990.0,
) -> str:
    mods = list(mods) if mods is not None else [2000.0] * len(samples)
    ticks = list(ticks) if ticks is not None else [400.0] * len(samples)
    rows = [
        f"mod.loaded version={version} build=3682",
        f"run.manifest version={version} dirty=false checkpoint=cp_04_wh_retail loadDay={load_day}",
        f"intro.started version={version} day={load_day} call=Intro.IntroCharacterCustomizer.StartGame",
        f"intro.continued version={version} day={load_day} call=Intro.IntroToGameTransition.Continue",
        f"time.advanced version={version} day={load_day} span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            f"spend.store version={version} day={load_day} street=ba:street_fifthavenue number=57 "
            f"kind=retail sales={sales} goods=0 wages=0 rent=453 marketing=0 theft=0 license=0 "
            f"ongoing=453 profit=6652 check=6652 gap=0"
        ),
        _perf(load_day, 11.7, 33801.38, 1706.94, skip_held=107.66),
    ]
    for offset, skip in enumerate(samples):
        day = load_day + 1 + offset
        rows.append(f"day.rolled version={version} day={day}")
        rows.append(f"autopilot.day version={version} day={day} ran=true")
        rows.append(_perf(day, skip, mods[offset], ticks[offset]))
        rows.append(
            f"spend.store version={version} day={day} street=ba:street_fifthavenue number=57 "
            f"kind=retail sales={sales} goods=0 wages=0 rent=453 marketing=0 theft=0 license=0 "
            f"ongoing=453 profit=6652 check=6652 gap=0"
        )
    if extra:
        rows.extend(extra)
    return "\n".join(rows) + "\n"


def _day1_log(samples: list[float], version: str = VERSION, mods: list[float] | None = None) -> str:
    mods = mods or [1800.0] * len(samples)
    rows = [
        f"mod.loaded version={version} build=3682",
        f"intro.started version={version} day=1 call=Intro.IntroCharacterCustomizer.StartGame",
        f"intro.continued version={version} day=1 call=Intro.IntroToGameTransition.Continue",
        f"time.advanced version={version} day=1 span=365d rate=153 reason=frame call=Timemachine.TimeMachine.SkipTime",
        (
            f"spend.store version={version} day=2 street=ba:street_seventhavenue number=15 "
            f"kind=retail sales=1404 goods=366 wages=0 rent=0 marketing=100 theft=0 license=0 "
            f"ongoing=100 profit=937 check=937 gap=0"
        ),
    ]
    for offset, skip in enumerate(samples):
        day = 2 + offset
        rows.append(f"day.rolled version={version} day={day + 1}")
        rows.append(f"autopilot.day version={version} day={day} ran=true")
        rows.append(_perf(day, skip, mods[offset], 400.0))
    return "\n".join(rows) + "\n"


def test_locked_limits_come_from_clock_only_and_10_6e_3():
    assert judge.ClockOnlyBaselineSec == 10.732
    assert judge.MaxModMs == 2677.52
    assert judge.MaxDayWallSec == 13.0
    assert judge.CheckpointMaxDayWallSec == 10.732 + 2677.52 / 1000.0
    assert judge.TickFailMs == 1011.41
    assert judge.StallDaySec == 20.0
    assert judge.FullWindowDay1Samples == 5
    assert judge.FullWindowCheckpointSamples == 6
    assert abs(sum(CLOCK_ONLY_SKIP) / len(CLOCK_ONLY_SKIP) - 10.732) < 1e-9
    assert abs(sum(LIVE_1_25_40_MOD) / len(LIVE_1_25_40_MOD) - 2677.52) < 0.01


def test_short_window_mean_over_limit_stays_pending():
    """n=3 mean 13.09 must not fail before the full checkpoint window."""
    samples = (15.98, 10.23, 13.05)
    parsed = judge.parse_log(_checkpoint_log(samples, mods=(2000.0, 2000.0, 2000.0)))
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert (wall.status, wall.reason) == ("pending", "wall_samples")
    judged = judge.judge_parsed(parsed, day_limit=6, expect_version=VERSION, from_checkpoint=True)
    assert judged.status == "pass"
    assert judged.reason == "sales"


def test_full_window_checkpoint_mean_over_limit_fails_slow_clock():
    samples = (14.0, 14.0, 14.0, 14.0, 14.0, 14.0)
    parsed = judge.parse_log(_checkpoint_log(samples))
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert (wall.status, wall.reason) == ("fail", "slow_clock")
    assert judge.mean(list(samples)) > judge.CheckpointMaxDayWallSec


def test_day1_short_window_mean_over_13_stays_pending():
    """Day-1 n=3 mean 14.0 must not fail before the full Day-1 window."""
    parsed = judge.parse_log(_day1_log([14.0, 14.0, 14.0]))
    wall = judge.wall_check(parsed, from_checkpoint=False)
    assert (wall.status, wall.reason) == ("pending", "wall_samples")
    judged = judge.judge_parsed(parsed, day_limit=6, expect_version=VERSION)
    assert judged.status == "pass"
    assert judged.reason == "sales"


def test_day1_full_window_keeps_13_0():
    samples = [13.2, 13.2, 13.2, 13.2, 13.2]
    parsed = judge.parse_log(_day1_log(samples))
    wall = judge.wall_check(parsed, from_checkpoint=False)
    assert (wall.status, wall.reason) == ("fail", "slow_clock")
    ok = judge.parse_log(_day1_log([12.4, 12.4, 12.4, 12.4, 12.4]))
    assert judge.wall_check(ok, from_checkpoint=False).reason == "wall"


def test_checkpoint_limit_is_clock_only_plus_mod_budget():
    """A checkpoint mean of 13.20 fails Day-1 13.0 and passes the checkpoint ceiling."""
    samples = (13.20, 13.20, 13.20, 13.20, 13.20, 13.20)
    parsed = judge.parse_log(_checkpoint_log(samples, mods=(2000.0,) * 6))
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert 13.0 < 13.20 < judge.CheckpointMaxDayWallSec
    assert (wall.status, wall.reason) == ("pass", "wall")


def test_two_days_over_20_fail_stall_before_the_full_window():
    samples = (20.01, 20.50, 12.0)
    parsed = judge.parse_log(_checkpoint_log(samples))
    wall = judge.wall_check(parsed, from_checkpoint=True)
    # Winner: stall over the incomplete window.
    assert (wall.status, wall.reason) == ("fail", "slow_clock")
    judged = judge.judge_parsed(parsed, day_limit=6, expect_version=VERSION, from_checkpoint=True)
    assert (judged.status, judged.reason) == ("fail", "slow_clock")


def test_stall_wins_when_the_full_window_mean_would_pass():
    samples = (20.01, 20.01, 10.0, 10.0, 10.0, 10.0)
    parsed = judge.parse_log(_checkpoint_log(samples, mods=(2000.0,) * 6))
    assert judge.mean(list(samples)) < judge.CheckpointMaxDayWallSec
    wall = judge.wall_check(parsed, from_checkpoint=True)
    # Winner: stall over a passing day mean.
    assert (wall.status, wall.reason) == ("fail", "slow_clock")


def test_one_day_over_20_does_not_stall():
    samples = (20.05, 12.0, 12.0)
    parsed = judge.parse_log(_checkpoint_log(samples))
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert (wall.status, wall.reason) == ("pending", "wall_samples")


def test_mod_budget_fails_when_day_mean_passes():
    samples = (12.0, 12.0, 12.0, 12.0, 12.0, 12.0)
    mods = (3000.0, 3000.0, 3000.0, 3000.0, 3000.0, 3000.0)
    parsed = judge.parse_log(_checkpoint_log(samples, mods=mods))
    wall = judge.wall_check(parsed, from_checkpoint=True)
    # Winner: mod budget. Day mean 12.0 is inside the checkpoint ceiling.
    assert (wall.status, wall.reason) == ("fail", "slow_mod")
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "meanMod=3000.00" in report
    assert "max_mod=2677.52" in report


def test_mod_budget_at_the_measured_mean_passes():
    parsed = judge.parse_log(
        _checkpoint_log(LIVE_1_25_40_SKIP, mods=LIVE_1_25_40_MOD, ticks=LIVE_1_25_40_TICK)
    )
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert (wall.status, wall.reason) == ("pass", "wall")
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "mean=12.49" in report
    assert "meanMod=2677.52" in report


def test_old_log_n3_mean_over_13_still_fails_slow_clock():
    """Old fixtures keep the n=3 mean gate."""
    samples = (15.98, 10.23, 13.05)
    parsed = judge.parse_log(_checkpoint_log(samples, version=OLD_VERSION, mods=(0.0, 0.0, 0.0)))
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert (wall.status, wall.reason) == ("fail", "slow_clock")


def test_routes_written_future_day_is_not_the_verdict_day():
    samples = (14.0, 14.0, 14.0, 14.0, 14.0, 14.0)
    extra = [
        (
            f"routes.written version={VERSION} routes=15 warehouses=21 "
            f"warehouse=ba:street_firststreet 37 destination=ba:street_thirdavenue 11 "
            f"item=ba:itemname_sodacan day=78"
        )
    ]
    parsed = judge.parse_log(_checkpoint_log(samples, extra=extra))
    assert parsed.max_day == 74
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.max_day == 74
    judged = judge.judge_parsed(parsed, day_limit=6, expect_version=VERSION, from_checkpoint=True)
    assert judged.reason == "slow_clock"
    assert judged.max_day == 74
    walked = walk.walk_log(
        _checkpoint_log(samples, extra=extra),
        expect_version=VERSION,
        from_checkpoint="cp_04_wh_retail",
        until_reason="sidecar",
        until_day=85,
    )
    assert walked.reason == "slow_clock"
    assert walked.day == 74


def test_tick_at_measured_max_passes_and_one_tick_over_fails():
    samples = (12.0, 12.0, 12.0, 12.0, 12.0, 12.0)
    ticks_ok = (400.0, 1011.41, 400.0, 400.0, 400.0, 400.0)
    alarms_ok = walk.scan_alarms(_checkpoint_log(samples, ticks=ticks_ok))
    assert alarms_ok[0] != "alarm_tick"
    ticks_bad = (400.0, 1011.42, 400.0, 400.0, 400.0, 400.0)
    alarms_bad = walk.scan_alarms(_checkpoint_log(samples, ticks=ticks_bad))
    assert alarms_bad[0] == "alarm_tick"


def test_load_day_intro_tick_does_not_fail_the_tightened_limit():
    samples = (12.0, 12.0, 12.0, 12.0, 12.0, 12.0)
    alarms = walk.scan_alarms(_checkpoint_log(samples))
    assert alarms[0] != "alarm_tick"


def test_old_log_tick_2500_still_allowed():
    samples = (12.0, 12.0, 12.0)
    ticks = (2500.0, 400.0, 400.0)
    alarms = walk.scan_alarms(
        _checkpoint_log(samples, ticks=ticks, version=OLD_VERSION, mods=(0.0, 0.0, 0.0))
    )
    assert alarms[0] != "alarm_tick"


def test_chain_day1_samples_full_window_then_13_0_verdict():
    # Chain: day samples → full window → Day-1 13.0 → verdict
    parsed = judge.parse_log(_day1_log([13.2, 13.2, 13.2, 13.2, 13.2]))
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=False)
    assert samples == [13.2, 13.2, 13.2, 13.2, 13.2]
    assert len(samples) >= judge.FullWindowDay1Samples
    wall = judge.wall_check(parsed, from_checkpoint=False)
    assert judge.mean(samples) > judge.MaxDayWallSec
    assert (wall.status, wall.reason) == ("fail", "slow_clock")
    judged = judge.judge_parsed(parsed, day_limit=6, expect_version=VERSION)
    # Winner: Day-1 13.0 over sales.
    assert (judged.status, judged.reason) == ("fail", "slow_clock")


def test_chain_day_samples_full_window_mod_budget_verdict():
    # Chain: day samples → full window → mod budget → verdict
    parsed = judge.parse_log(
        _checkpoint_log(LIVE_1_25_40_SKIP, mods=LIVE_1_25_40_MOD, ticks=LIVE_1_25_40_TICK)
    )
    samples = judge.day2_plus_wall_samples(parsed, from_checkpoint=True)
    assert samples == list(LIVE_1_25_40_SKIP)
    assert len(samples) >= judge.FullWindowCheckpointSamples
    mods = judge.day2_plus_mod_samples(parsed, from_checkpoint=True)
    assert mods == list(LIVE_1_25_40_MOD)
    wall = judge.wall_check(parsed, from_checkpoint=True)
    assert wall.status == "pass"
    assert wall.reason == "wall"
    report = judge.format_wall_report(parsed, from_checkpoint=True)
    assert "status=pass reason=wall" in report
    assert "meanMod=2677.52" in report
    over = judge.parse_log(
        _checkpoint_log(LIVE_1_25_40_SKIP, mods=tuple(m + 400.0 for m in LIVE_1_25_40_MOD))
    )
    failed = judge.wall_check(over, from_checkpoint=True)
    # Winner: slow_mod after the day mean still passes.
    assert (failed.status, failed.reason) == ("fail", "slow_mod")


def test_chain_stall_beats_pending_window_and_sales():
    # Chain: checkpoint load → sales → two stall days → slow_clock
    log = _checkpoint_log((21.0, 22.0, 12.0))
    judged = judge.judge_log(log, day_limit=6, expect_version=VERSION, from_checkpoint=True)
    wall = judge.wall_check(judge.parse_log(log), from_checkpoint=True)
    # Winner: stall. Sales exist and the window is short.
    assert (judged.status, judged.reason) == ("fail", "slow_clock")
    assert (wall.status, wall.reason) == ("fail", "slow_clock")


def test_chain_check_soak_wall_cli_scores_the_two_part_gate(tmp_path):
    # Chain: ceo.log → Check-SoakWall → full window → mod budget → verdict
    path = tmp_path / "ceo.log"
    path.write_text(
        _checkpoint_log(LIVE_1_25_40_SKIP, mods=LIVE_1_25_40_MOD, ticks=LIVE_1_25_40_TICK),
        encoding="utf-8",
    )
    assert wall_cli.main(["--log", str(path), "--expect-version", VERSION, "--from-checkpoint"]) == 0
    path.write_text(
        _checkpoint_log((12.0,) * 6, mods=(3100.0,) * 6),
        encoding="utf-8",
    )
    assert wall_cli.main(["--log", str(path), "--expect-version", VERSION, "--from-checkpoint"]) == 1
