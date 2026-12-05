"""Judge the live ceo.log for new-game sales (Epic 18 hard gate).

Preferred order (no multitasking):
  1. Start this script with --watch FIRST.
  2. Then start a NEW game in Big Ambitions.
  3. AFK until status=pass or status=fail.

Examples:
  python script/Judge-Soak.py --expect-version 1.21.1 --day-limit 6 --watch
  python script/Judge-Soak.py --expect-version 1.21.1 --day-limit 6
"""

from __future__ import annotations

import argparse
import importlib.util
import os
import sys
import time
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]


def _load_judge():
    path = REPO / "script" / "soak_judge.py"
    spec = importlib.util.spec_from_file_location("soak_judge", path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_judge"] = module
    spec.loader.exec_module(module)
    return module


def _default_log() -> Path:
    local = os.environ.get("LOCALAPPDATA", "")
    return Path(local) / "ChaoticCEO" / "ceo.log"


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Judge ChaoticCEO soak outcome from ceo.log")
    parser.add_argument("--log", type=Path, default=None, help="ceo.log path")
    parser.add_argument("--day-limit", type=int, default=6, help="Sales must appear by this day")
    parser.add_argument("--expect-version", default=None, help="Required mod.loaded version")
    parser.add_argument("--watch", action="store_true", help="Re-read until pass/fail (start before the game)")
    parser.add_argument("--interval", type=float, default=30.0, help="Watch poll seconds")
    parser.add_argument("--timeout", type=float, default=0.0, help="Watch timeout seconds (0=none)")
    args = parser.parse_args(argv)

    soak = _load_judge()
    path = args.log or _default_log()
    started = time.monotonic()
    last = ""

    if args.watch:
        print(
            f"soak.watch path={path} day_limit={args.day_limit} "
            f"expect_version={args.expect_version or 'any'}"
        )
        print("soak.watch Start a NEW game when ready. Pending until sales or a hard fail.")
        sys.stdout.flush()

    while True:
        if not path.is_file():
            result = soak.Judgment("pending", "missing_log", 0, 0.0, "")
        else:
            text = path.read_text(encoding="utf-8", errors="replace")
            result = soak.judge_log(
                text,
                day_limit=args.day_limit,
                expect_version=args.expect_version,
            )

        line = soak.format_judgment(result)
        if line != last:
            print(line)
            sys.stdout.flush()
            last = line

        if result.status in ("pass", "fail"):
            return 0 if result.status == "pass" else 1

        if not args.watch:
            return 2

        if args.timeout > 0 and (time.monotonic() - started) >= args.timeout:
            print(
                soak.format_judgment(
                    soak.Judgment("fail", "timeout", result.max_day, result.max_sales, result.version)
                )
            )
            return 1

        time.sleep(max(1.0, args.interval))


if __name__ == "__main__":
    raise SystemExit(main())
