"""Audit live logs against doctrine 07 and name the gaps. 10.6d.1."""

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import log_audit  # noqa: E402

SAVES = Path.home() / "AppData" / "LocalLow" / "Hovgaard Games" / "Big Ambitions" / "SaveGames"


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Audit T3 summaries, ceo.log, trace/, and the save against doctrine 07")
    parser.add_argument("--log", type=Path, default=Path(os.environ.get("LOCALAPPDATA", "")) / "ChaoticCEO" / "ceo.log")
    parser.add_argument("--out", type=Path, default=None, help="Markdown report. Defaults to log_audit.md beside the log")
    parser.add_argument("--doctrine", type=Path, default=log_audit.DOCTRINE_PATH)
    parser.add_argument("--save", type=Path, default=None, help="An .hsg to check. Default: the checkpoint this run loaded")
    parser.add_argument("--saves", type=Path, default=SAVES, help="Folder searched for that checkpoint")
    parser.add_argument("--no-save", action="store_true")
    parser.add_argument("--strict", action="store_true", help="Exit 1 when a gap is found")
    args = parser.parse_args(argv)

    if not args.log.is_file():
        print(f"log.audit status=missing_log path={args.log}")
        return 2
    out = args.out or args.log.with_name(log_audit.REPORT_NAME)
    if out.suffix.lower() != ".md":
        print(f"log.audit status=bad_out path={out}")
        return 2
    try:
        doc = log_audit.load_doctrine(args.doctrine)
        result = log_audit.run_audit(args.log, doc, save=args.save, saves_root=None if args.no_save else args.saves)
    except log_audit.DoctrineError as err:
        print(f"log.audit status=doctrine_drift detail={err}")
        return 2
    except log_audit.SaveError as err:
        print(f"log.audit status=bad_save detail={err}")
        return 2
    log_audit.write(result, out)
    print(f"{log_audit.summary(result)} path={out}")
    for line in log_audit.lines(result):
        print(line)
    return 1 if args.strict and result.count("gap") else 0


if __name__ == "__main__":
    sys.exit(main())
