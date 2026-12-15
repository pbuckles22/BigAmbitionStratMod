"""Continue clock check against a live ceo.log.

The 6-day new-game soak stays Judge-Soak plus Check-SoakWall (mean wall <= 13).
This reader is for a continue, which the soak does not cover. It fails a slow
skip rate, time.idle reason=slow, a midnight roll over 2000 ms, or our tick
(fastMs + bizMs) jumping more than 1000 ms on a day that added no staff and
rented no building. The wall mean is printed and does not fail.

Examples:
  python script/Check-SoakLog.py --expect-version 1.24.3.4
  python script/Check-SoakLog.py --log path/to/ceo.log --expect-version 1.24.3.4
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
    parser = argparse.ArgumentParser(description="Continue clock check from ceo.log phase sums")
    parser.add_argument("--log", type=Path, default=None, help="ceo.log path")
    parser.add_argument("--expect-version", default=None, help="Required mod.loaded version")
    args = parser.parse_args(argv)

    soak = _load_judge()
    path = args.log or _default_log()
    if not path.is_file():
        print(f"soak.log status=fail reason=missing_log path={path}")
        return 1

    text = path.read_text(encoding="utf-8", errors="replace")
    body = soak.session_from_last_boot(text)
    parsed = soak.parse_log(body)

    if args.expect_version and parsed.version and parsed.version != args.expect_version:
        print(
            f"soak.log status=fail reason=wrong_version "
            f"version={parsed.version} expect={args.expect_version}"
        )
        return 1
    if args.expect_version and not parsed.version:
        print("soak.log status=fail reason=missing_version")
        return 1

    print(soak.format_continue_report(parsed))
    result = soak.continue_clock(parsed)
    return 0 if result.status == "pass" else 1


if __name__ == "__main__":
    raise SystemExit(main())
