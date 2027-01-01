"""Walk the live ceo.log through the latest shipped ladder step.

Preferred order:
  1. Start this script with --watch FIRST.
  2. Then start a NEW game in Big Ambitions.
  3. AFK until soak.walk status=pass reason=office_profitable after the Law Firm is profitable, or a fail.

The day-6 sales gate stays. After sales the walker keeps printing store
opens, HQ, first HR, second HR, Headhunter, a workstation demand that is marked met, hospital insurance, paid survival, the office diploma, and a profitable Law Firm. It does not wait on a Pricing Manager
(10.5-cash.1c). You do not have to guess when to stop skip to see the
second HR hire.

Examples:
  python script/Walk-Soak.py --expect-version 1.24.3.15 --watch
  python script/Walk-Soak.py --expect-version 1.24.3.15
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


def _load(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


def _default_log() -> Path:
    local = os.environ.get("LOCALAPPDATA", "")
    return Path(local) / "ChaoticCEO" / "ceo.log"


def _baseline_size(path: Path) -> int:
    if not path.is_file():
        return 0
    return path.stat().st_size


def _new_text(path: Path, baseline: int) -> tuple[str, int]:
    if not path.is_file():
        return "", baseline
    data = path.read_bytes()
    size = len(data)
    if size < baseline:
        baseline = 0
    chunk = data[baseline:]
    return chunk.decode("utf-8", errors="replace"), baseline


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Walk ChaoticCEO ceo.log through sales, stores, HQ, and two HR hires"
    )
    parser.add_argument("--log", type=Path, default=None, help="ceo.log path")
    parser.add_argument("--day-limit", type=int, default=6, help="Sales must appear by this day")
    parser.add_argument("--until-day", type=int, default=40, help="Fail a missing later step after this day")
    parser.add_argument("--expect-version", default=None, help="Required mod.loaded version")
    parser.add_argument("--watch", action="store_true", help="Re-read until pass/fail (start before the game)")
    parser.add_argument("--interval", type=float, default=1.0, help="Watch poll seconds")
    parser.add_argument("--timeout", type=float, default=0.0, help="Watch timeout seconds (0=none)")
    parser.add_argument(
        "--strict-nocheats",
        action="store_true",
        help="Fail on needs.held / staff.held (10.5-cash.15).",
    )
    parser.add_argument(
        "--from-checkpoint",
        default="",
        help="Named cp_* save for a Phase C-E mini-win.",
    )
    parser.add_argument(
        "--until-reason",
        default="",
        help="Walk until this pass reason (jewelry_g2 on the cheap-jewelry stall; factory_live on 10.6a.5; sidecar on 10.6d.3; hub_monitor on 10.6a.4h; factory_raw_cap on 10.6a.4d; flagship_cashiers on 10.6a.4j; flagship_sales on 10.6a.4e; factory_raw on 10.6a.4b; factory_staffed on 10.6a.4; factory_fitted on 10.6a.3; factory_rented on 10.6a.2; growth_debt on Phase C close).",
    )
    args = parser.parse_args(argv)

    sibling = HERE / "soak_walk.py"
    walk_path = sibling if sibling.is_file() else (REPO / "script" / "soak_walk.py")
    walk = _load("soak_walk", walk_path)
    path = args.log or _default_log()
    started = time.monotonic()
    printed: set[str] = set()
    baseline = _baseline_size(path) if args.watch else 0
    watch_text = ""
    side = walk.load_sidecar()

    def _body(raw: str) -> str:
        return side.merge(raw, path.parent) if side and args.until_reason == "hub_monitor" else raw

    if args.watch:
        print(
            f"soak.walk.watch path={path} day_limit={args.day_limit} "
            f"expect_version={args.expect_version or 'any'} "
            f"ignore_bytes={baseline}"
        )
        if args.from_checkpoint:
            print(
                "soak.walk.watch Ignoring prior log. Load checkpoint "
                f"{args.from_checkpoint} when ready. "
                "Waiting for a new mod.loaded, then sales and "
                f"{args.until_reason or 'wh_retail'}."
            )
        else:
            print(
                "soak.walk.watch Ignoring prior log. Start a NEW game when ready. "
                "Waiting for a new mod.loaded, then sales, stores, HQ, and two HR hires."
            )
        sys.stdout.flush()
        import soak_harness

        soak_harness.arm(path)

    try:
        while True:
            if args.watch:
                if not path.is_file() and baseline == 0:
                    watch_text = ""
                else:
                    watch_text, baseline = _new_text(path, baseline)
                result = walk.walk_log(
                    _body(watch_text),
                    day_limit=args.day_limit,
                    expect_version=args.expect_version,
                    require_boot=True,
                    until_day=args.until_day,
                    strict_nocheats=args.strict_nocheats,
                    from_checkpoint=args.from_checkpoint,
                    until_reason=args.until_reason,
                )
            elif not path.is_file():
                result = walk.WalkResult("pending", "missing_log")
                result.lines = [walk.format_walk(result)]
            else:
                text = path.read_text(encoding="utf-8", errors="replace")
                result = walk.walk_log(
                    _body(text),
                    day_limit=args.day_limit,
                    expect_version=args.expect_version,
                    require_boot=False,
                    until_day=args.until_day,
                    strict_nocheats=args.strict_nocheats,
                    from_checkpoint=args.from_checkpoint,
                    until_reason=args.until_reason,
                )

            evidence = ""
            if side and result.status in ("pass", "fail"):
                evidence, fault = side.report(walk.soak, watch_text if args.watch else text, path.parent, live=args.watch)
                if fault and result.status == "pass":
                    result = walk.WalkResult("fail", fault[0], fault[1], result.sales, result.version, result.steps, result.lines[:-1])
                    result.lines.append(walk.format_walk(result))

            for line in result.lines:
                if line not in printed:
                    print(line)
                    printed.add(line)
                    sys.stdout.flush()

            if evidence:
                print(evidence)
            if args.until_reason == "hub_monitor" and result.status in ("pass", "fail"):
                hub = walk.load_hub_monitor()
                out = path.with_name(hub.REPORT_NAME)
                found = hub.write_report(_body(watch_text if args.watch else text), out)
                print(f"{hub.summary(found)} path={out}")
            if result.status == "fail":
                return 1
            if result.status == "pass":
                return 0
            if not args.watch:
                return 2
            if args.timeout > 0 and (time.monotonic() - started) >= args.timeout:
                timeout = walk.WalkResult(
                    "fail",
                    "timeout",
                    result.day,
                    result.sales,
                    result.version,
                )
                print(walk.format_walk(timeout))
                return 1
            time.sleep(max(1.0, args.interval))
    finally:
        if args.watch:
            import soak_harness

            soak_harness.disarm(path)


if __name__ == "__main__":
    raise SystemExit(main())
