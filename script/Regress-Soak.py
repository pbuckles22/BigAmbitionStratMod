"""Full regression soak: sales checkpoint + shipped feature matrix through HR #2.

Preferred order:
  1. Start this script with --watch FIRST.
  2. Then start a NEW game in Big Ambitions.
  3. AFK until soak.regress status=pass reason=regress, or a fail.

Day-6 sales is a checkpoint inside this runner. Quitting after sales alone is
not a ship PASS. A vault copy under .dll-archive/tools/ loads sibling modules
from the same folder so git checkout rollbacks still judge archived DLLs.

Examples:
  python script/Regress-Soak.py --expect-version 1.24.3.22 --watch
  python .dll-archive/tools/Regress-Soak.py --expect-version 1.24.3.14 --watch
"""

from __future__ import annotations

import argparse
import importlib.util
import os
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent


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
        description="Full ChaoticCEO regression soak from ceo.log through HR #2"
    )
    parser.add_argument("--log", type=Path, default=None, help="ceo.log path")
    parser.add_argument("--day-limit", type=int, default=6, help="Sales must appear by this day")
    parser.add_argument(
        "--until-day",
        type=int,
        default=40,
        help="Fail a missing later step after this day",
    )
    parser.add_argument("--expect-version", default=None, help="Required mod.loaded version")
    parser.add_argument("--watch", action="store_true", help="Re-read until pass/fail (start before the game)")
    parser.add_argument("--interval", type=float, default=1.0, help="Watch poll seconds")
    parser.add_argument("--timeout", type=float, default=0.0, help="Watch timeout seconds (0=none)")
    parser.add_argument(
        "--matrix",
        type=Path,
        default=None,
        help="Path to soak_regress_matrix.json (default: beside this script)",
    )
    parser.add_argument(
        "--strict-nocheats",
        action="store_true",
        help="Fail on needs.held / staff.held (10.5-cash.15).",
    )
    parser.add_argument(
        "--stop-at",
        default="regress",
        help="Stop at g3, store1_ready, or regress (default full ship gate).",
    )
    parser.add_argument(
        "--allow-known-crash",
        default="",
        help="Walkback-only comma-separated crash.caught where= allowlist. Never default.",
    )
    args = parser.parse_args(argv)

    regress = _load("soak_regress", HERE / "soak_regress.py")
    matrix = regress.load_matrix(args.matrix) if args.matrix else regress.load_matrix()
    path = args.log or _default_log()
    started = time.monotonic()
    printed: set[str] = set()
    baseline = _baseline_size(path) if args.watch else 0
    watch_text = ""

    if args.watch:
        print(
            f"soak.regress.watch path={path} day_limit={args.day_limit} "
            f"until_day={args.until_day} expect_version={args.expect_version or 'any'} "
            f"ignore_bytes={baseline} stop_at={args.stop_at}"
        )
        print(
            "soak.regress.watch Ignoring prior log. Start a NEW game when ready. "
            "Waiting for mod.loaded, then sales + shipped feature matrix through HR #2."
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
                result = regress.regress_log(
                    watch_text,
                    day_limit=args.day_limit,
                    expect_version=args.expect_version,
                    require_boot=True,
                    until_day=args.until_day,
                    matrix=matrix,
                    strict_nocheats=args.strict_nocheats,
                    stop_at=args.stop_at,
                    allow_known_crash=args.allow_known_crash,
                )
            elif not path.is_file():
                result = regress.RegressResult("pending", "missing_log")
                result.lines = [regress.format_regress(result)]
            else:
                text = path.read_text(encoding="utf-8", errors="replace")
                result = regress.regress_log(
                    text,
                    day_limit=args.day_limit,
                    expect_version=args.expect_version,
                    require_boot=False,
                    until_day=args.until_day,
                    matrix=matrix,
                    strict_nocheats=args.strict_nocheats,
                    stop_at=args.stop_at,
                    allow_known_crash=args.allow_known_crash,
                )

            for line in result.lines:
                if line not in printed:
                    print(line)
                    printed.add(line)
                    sys.stdout.flush()

            if result.status == "fail":
                return 1
            if result.status == "pass":
                return 0
            if not args.watch:
                return 2
            if args.timeout > 0 and (time.monotonic() - started) >= args.timeout:
                timeout = regress.RegressResult(
                    "fail",
                    "timeout",
                    result.day,
                    result.sales,
                    result.version,
                )
                print(regress.format_regress(timeout))
                return 1
            time.sleep(max(1.0, args.interval))
    finally:
        if args.watch:
            import soak_harness

            soak_harness.disarm(path)


if __name__ == "__main__":
    raise SystemExit(main())
