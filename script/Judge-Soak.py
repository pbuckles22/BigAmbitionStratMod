"""Judge the live ceo.log for new-game sales (Epic 18 hard gate).

Preferred order (no multitasking):
  1. Start this script with --watch FIRST.
  2. Then start a NEW game in Big Ambitions.
  3. AFK until status=pass or status=fail.

Watch mode ignores bytes already in ceo.log when you start. It waits for a
new mod.loaded (this soak), then judges only that session. One evidence file.

After a sales verdict, prints soak.wall from perf.summary Day 2+ mean (live
log). Full post-run hard fail on pending samples: script/Check-SoakWall.py.

Examples:
  python script/Judge-Soak.py --expect-version 1.18.7.1 --day-limit 6 --watch
  python script/Judge-Soak.py --expect-version 1.18.7.1 --day-limit 6
"""

from __future__ import annotations

import argparse
import importlib.util
import os
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parent


def _load_judge():
    sibling = HERE / "soak_judge.py"
    path = sibling if sibling.is_file() else (REPO / "script" / "soak_judge.py")
    spec = importlib.util.spec_from_file_location("soak_judge", path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_judge"] = module
    spec.loader.exec_module(module)
    return module


def _evidence(soak, path: Path, text: str, watching: bool):
    """10.6d.3 sidecar check. Archived tool sets without sidecar.py skip it."""
    tool = HERE / "sidecar.py"
    if "sidecar." not in (text or "") or not tool.is_file():
        return "", None
    spec = importlib.util.spec_from_file_location("sidecar", tool)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    return module.report(soak, text, path.parent, live=watching)


def _default_log() -> Path:
    local = os.environ.get("LOCALAPPDATA", "")
    return Path(local) / "ChaoticCEO" / "ceo.log"


def _baseline_size(path: Path) -> int:
    if not path.is_file():
        return 0
    return path.stat().st_size


def _new_text(path: Path, baseline: int) -> tuple[str, int]:
    """Return text written after baseline. If the file shrank (boot replace), reset."""
    if not path.is_file():
        return "", baseline
    data = path.read_bytes()
    size = len(data)
    if size < baseline:
        baseline = 0
    chunk = data[baseline:]
    return chunk.decode("utf-8", errors="replace"), baseline


def _session_text(path: Path, watch_text: str, watching: bool) -> str:
    if watching:
        return watch_text
    if not path.is_file():
        return ""
    return path.read_text(encoding="utf-8", errors="replace")


def _print_wall(soak, text: str, from_checkpoint: bool = False) -> object:
    if "mod.loaded " not in (text or ""):
        return None
    body = soak.session_from_last_boot(text)
    parsed = soak.parse_log(body)
    print(soak.format_wall_report(parsed, from_checkpoint=from_checkpoint))
    return soak.wall_check(parsed, from_checkpoint=from_checkpoint)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Judge ChaoticCEO soak outcome from ceo.log")
    parser.add_argument("--log", type=Path, default=None, help="ceo.log path")
    parser.add_argument("--day-limit", type=int, default=6, help="Sales must appear by this day")
    parser.add_argument("--expect-version", default=None, help="Required mod.loaded version")
    parser.add_argument("--watch", action="store_true", help="Re-read until pass/fail (start before the game)")
    parser.add_argument(
        "--interval",
        type=float,
        default=1.0,
        help="Watch poll seconds (default 1 for Day 2+ wall HWM)",
    )
    parser.add_argument("--timeout", type=float, default=0.0, help="Watch timeout seconds (0=none)")
    parser.add_argument(
        "--from-checkpoint",
        default="",
        help="Named cp_* save for a Phase C-E mini-win. Skips the new-game intro gate.",
    )
    args = parser.parse_args(argv)

    soak = _load_judge()
    path = args.log or _default_log()
    started = time.monotonic()
    last = ""
    timing = soak.SoakTiming()
    timing_printed: set[str] = set()
    baseline = _baseline_size(path) if args.watch else 0
    watch_text = ""

    if args.watch:
        print(
            f"soak.watch path={path} day_limit={args.day_limit} "
            f"expect_version={args.expect_version or 'any'} "
            f"ignore_bytes={baseline}"
        )
        if args.from_checkpoint:
            print(
                "soak.watch Ignoring prior log. Load checkpoint "
                f"{args.from_checkpoint} when ready. "
                "Waiting for a new mod.loaded, then sales or a hard fail."
            )
        else:
            print(
                "soak.watch Ignoring prior log. Start a NEW game when ready. "
                "Waiting for a new mod.loaded, then sales or a hard fail."
            )
        print(
            "soak.ritual New game: character START GAME should auto "
            "(intro.started; click grey CONTINUE yourself). Then leave the starter "
            "store (go outside / apartment). Stay outside through day "
            f"{args.day_limit}. Confirm FastForward / soak skip rate "
            f"(time.advanced rate>={int(soak.MinSoakRate)}; "
            "time.idle reason=slow fails; "
            f"Day 2+ mean wall >{soak.MaxDayWallSec:g}s over "
            f"{soak.MinWallAvgSamples}+ samples fails slow_clock; "
            "prefer perf.summary skipActive — one spike is OK). "
            "After sales, run Check-SoakWall.py on the same ceo.log."
        )
        print(
            "soak.timing Wall-clock marks on mod.loaded and each day.rolled; "
            "after sales pass, watch keeps running until day.rolled day=6 "
            "(day1_to_day5_sec). Day 2+ poll-span *mean* over "
            f"{soak.MaxDayWallSec:g}s fails (not a single day)."
        )
        sys.stdout.flush()

    timing_through = 5
    waiting_timing_note = False

    if args.watch:
        import soak_harness

        soak_harness.arm(path)

    try:
        return _watch_loop(
            args,
            soak,
            path,
            started,
            last,
            timing,
            timing_printed,
            baseline,
            watch_text,
            timing_through,
            waiting_timing_note,
        )
    finally:
        if args.watch:
            import soak_harness

            soak_harness.disarm(path)


def _watch_loop(
    args,
    soak,
    path,
    started,
    last,
    timing,
    timing_printed,
    baseline,
    watch_text,
    timing_through,
    waiting_timing_note,
) -> int:
    while True:
        if args.watch:
            if not path.is_file() and baseline == 0:
                result = soak.Judgment("pending", "missing_log", 0, 0.0, "")
                watch_text = ""
            else:
                watch_text, baseline = _new_text(path, baseline)
                for mark in soak.note_watch_marks(
                    watch_text, now=time.time(), timing=timing
                ):
                    if mark not in timing_printed:
                        print(mark)
                        timing_printed.add(mark)
                        sys.stdout.flush()
                result = soak.judge_log(
                    watch_text,
                    day_limit=args.day_limit,
                    expect_version=args.expect_version,
                    require_boot=True,
                    from_checkpoint=bool(args.from_checkpoint),
                )
                load_day = 1
                if args.from_checkpoint and watch_text:
                    load_day = soak.parse_log(soak.session_from_last_boot(watch_text)).first_day or 1
                if result.status != "fail" and soak.watch_day_avg_over_hwm(
                    timing,
                    from_checkpoint=bool(args.from_checkpoint),
                    load_day=load_day,
                    version=result.version,
                ):
                    result = soak.Judgment(
                        "fail",
                        "slow_clock",
                        result.max_day,
                        result.max_sales,
                        result.version,
                    )
        elif not path.is_file():
            result = soak.Judgment("pending", "missing_log", 0, 0.0, "")
        else:
            text = path.read_text(encoding="utf-8", errors="replace")
            result = soak.judge_log(
                text,
                day_limit=args.day_limit,
                expect_version=args.expect_version,
                require_boot=False,
                from_checkpoint=bool(args.from_checkpoint),
            )

        evidence = ""
        timing_due = args.watch and not args.from_checkpoint and not soak.timing_complete(timing, timing_through)
        if result.status == "fail" or (result.status == "pass" and not timing_due):
            evidence, fault = _evidence(soak, path, _session_text(path, watch_text, args.watch), args.watch)
            if fault and result.status == "pass":
                result = soak.Judgment("fail", fault[0], fault[1], result.max_sales, result.version)

        line = soak.format_judgment(result)
        if line != last:
            print(line)
            sys.stdout.flush()
            last = line
        if evidence:
            print(evidence)

        if result.status == "fail":
            if args.watch:
                print(soak.format_timing(timing, through_day=timing_through))
            _print_wall(
                soak,
                _session_text(path, watch_text, args.watch),
                from_checkpoint=bool(args.from_checkpoint),
            )
            sys.stdout.flush()
            return 1

        if result.status == "pass":
            if (
                args.watch
                and not args.from_checkpoint
                and not soak.timing_complete(timing, timing_through)
            ):
                if not waiting_timing_note:
                    print(
                        "soak.timing waiting_for=day.rolled "
                        f"day={timing_through + 1} "
                        f"(day1_to_day{timing_through}_sec); sales already passed"
                    )
                    sys.stdout.flush()
                    waiting_timing_note = True
            else:
                if args.watch:
                    print(soak.format_timing(timing, through_day=timing_through))
                wall = _print_wall(
                    soak,
                    _session_text(path, watch_text, args.watch),
                    from_checkpoint=bool(args.from_checkpoint),
                )
                if wall is not None and wall.status == "fail":
                    print(
                        soak.format_judgment(wall).replace(
                            "soak.judge", "soak.wall.judge", 1
                        )
                    )
                    sys.stdout.flush()
                    return 1
                sys.stdout.flush()
                return 0

        if not args.watch:
            return 2

        if args.timeout > 0 and (time.monotonic() - started) >= args.timeout:
            print(
                soak.format_judgment(
                    soak.Judgment("fail", "timeout", result.max_day, result.max_sales, result.version)
                )
            )
            if args.watch:
                print(soak.format_timing(timing, through_day=timing_through))
            return 1

        time.sleep(max(1.0, args.interval))


if __name__ == "__main__":
    raise SystemExit(main())
