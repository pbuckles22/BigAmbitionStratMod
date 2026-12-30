"""Write the offline hub bug file (hub_bugs.md) from ceo.log. 10.6a.4h."""

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hub_monitor  # noqa: E402
import sidecar  # noqa: E402


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Report new foreign hub stock and rebalance evidence from ceo.log")
    parser.add_argument("--log", type=Path, default=Path(os.environ.get("LOCALAPPDATA", "")) / "ChaoticCEO" / "ceo.log")
    parser.add_argument("--out", type=Path, default=None, help="Defaults to hub_bugs.md beside the log")
    args = parser.parse_args(argv)
    if not args.log.is_file():
        print(f"hub.bugs status=missing_log path={args.log}")
        return 2
    out = args.out or args.log.with_name(hub_monitor.REPORT_NAME)
    text = sidecar.merge(args.log.read_text(encoding="utf-8", errors="replace"), args.log.parent)
    found = hub_monitor.write_report(text, out)
    print(f"{hub_monitor.summary(found)} path={out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
