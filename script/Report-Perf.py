"""Print day time, mod time, and growth per 100 days. 10.6e.1. Read-only."""

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import perf_trend  # noqa: E402


def main(argv: list[str] | None = None) -> str:
    parser = argparse.ArgumentParser(description="Score day time, mod time, and growth per 100 days")
    parser.add_argument("--root", type=Path, default=Path(os.environ.get("LOCALAPPDATA", "")) / "ChaoticCEO")
    parser.add_argument("--log", type=Path, default=None, help="Score this ceo.log only")
    args = parser.parse_args(argv)
    result = perf_trend.trend_from_root(args.root, args.log)
    line = perf_trend.summary_line(result)
    print(line)
    return line


if __name__ == "__main__":
    main()
    sys.exit(0)
