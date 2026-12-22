"""Post-run foundational clock check against a live ceo.log.

Use after (or instead of waiting on) Judge-Soak --watch wall stamps. Reads the
real log's perf.summary skipActive Day 2+ mean and time.advanced rate so day
time cannot drift above MaxDayWallSec without a fail. Does not check in logs.

Examples:
  python script/Check-SoakWall.py --expect-version 1.21.2.11
  python script/Check-SoakWall.py --log path/to/ceo.log --expect-version 1.21.2.11
  python script/Check-SoakWall.py --expect-version 1.25.6 --from-checkpoint
"""

from __future__ import annotations

import argparse
import importlib.util
import os
import sys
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


def _default_log() -> Path:
    local = os.environ.get("LOCALAPPDATA", "")
    return Path(local) / "ChaoticCEO" / "ceo.log"


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Post-run Day 2+ mean wall / rate check from ceo.log"
    )
    parser.add_argument("--log", type=Path, default=None, help="ceo.log path")
    parser.add_argument("--expect-version", default=None, help="Required mod.loaded version")
    parser.add_argument(
        "--max-mean",
        type=float,
        default=None,
        help=f"Day 2+ mean ceiling (default {None} → soak_judge.MaxDayWallSec)",
    )
    parser.add_argument(
        "--min-samples",
        type=int,
        default=None,
        help="Minimum Day 2+ samples (default soak_judge.MinWallAvgSamples)",
    )
    parser.add_argument(
        "--from-checkpoint",
        action="store_true",
        help="Checkpoint load: wall samples start after the load day and skipHeld == 0",
    )
    args = parser.parse_args(argv)

    soak = _load_judge()
    path = args.log or _default_log()
    if not path.is_file():
        print(f"soak.wall status=fail reason=missing_log path={path}")
        return 1

    text = path.read_text(encoding="utf-8", errors="replace")
    body = soak.session_from_last_boot(text)
    parsed = soak.parse_log(body)

    if args.expect_version and parsed.version and parsed.version != args.expect_version:
        print(
            f"soak.wall status=fail reason=wrong_version "
            f"version={parsed.version} expect={args.expect_version}"
        )
        return 1
    if args.expect_version and not parsed.version:
        print("soak.wall status=fail reason=missing_version")
        return 1

    max_mean = soak.MaxDayWallSec if args.max_mean is None else args.max_mean
    min_samples = soak.MinWallAvgSamples if args.min_samples is None else args.min_samples
    print(soak.format_wall_report(parsed, from_checkpoint=args.from_checkpoint))
    result = soak.wall_check(
        parsed,
        max_mean=max_mean,
        min_samples=min_samples,
        from_checkpoint=args.from_checkpoint,
    )
    print(soak.format_judgment(result).replace("soak.judge", "soak.wall.judge", 1))
    # Post-run requires a scored mean — pending (too few days) is a fail here.
    return 0 if result.status == "pass" else 1


if __name__ == "__main__":
    raise SystemExit(main())
