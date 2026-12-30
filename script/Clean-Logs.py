"""Sweep old inactive runs under the doctrine 07 retention rules. 10.6d.2."""

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import log_audit  # noqa: E402
import log_cleanup  # noqa: E402


def _hold_text(kind, run, checkpoint, note=""):
    target = f"checkpoint={checkpoint}" if checkpoint else f"run={run}"
    return f"kind={kind} {target}" + (f" note={note}" if note else "")


def _holds(ctx, args) -> None:
    if args.hold:
        log_cleanup.hold(ctx, args.hold, args.run, args.checkpoint, args.note)
        print(f"log.hold status=held {_hold_text(args.hold, args.run, args.checkpoint, args.note)}")
    elif args.release:
        log_cleanup.release(ctx, args.release, args.run, args.checkpoint)
        print(f"log.hold status=released {_hold_text(args.release, args.run, args.checkpoint)}")
    elif args.harvest:
        log_cleanup.harvest(ctx, args.harvest, args.evidence)
        print(f"log.hold status=harvested run={args.harvest} evidence={args.evidence}")
    else:
        holds, harvested = ctx.holds["holds"], ctx.holds["harvested"]
        print(f"log.hold status=listed holds={len(holds)} harvested={len(harvested)}")
        for h in holds:
            print(f"log.hold status=held {_hold_text(h['kind'], h.get('run'), h.get('checkpoint'), h.get('note'))}")
        for run, evidence in harvested.items():
            print(f"log.hold status=harvested run={run} evidence={evidence}")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Archive and compact old runs in games/<n>/. Previews unless --apply")
    parser.add_argument("--root", type=Path, default=Path(os.environ.get("LOCALAPPDATA", "")) / "ChaoticCEO")
    parser.add_argument("--apply", action="store_true")
    parser.add_argument("--purge", action="store_true", help="With --apply: delete the oldest archives if still over the disk cap")
    parser.add_argument("--keep-view", action="store_true", help="Also leave a readable ceo.compact.log in each run")
    parser.add_argument("--verbose", action="store_true", help="Print one line per run")
    parser.add_argument("--audit", type=Path, default=None, help="Defaults to log_audit.json in --root")
    parser.add_argument("--doctrine", type=Path, default=log_audit.DOCTRINE_PATH)
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--hold", choices=log_cleanup.HOLDS, help="Protect --run N, or --checkpoint cp_* for cp_investigation")
    group.add_argument("--release", choices=log_cleanup.HOLDS)
    group.add_argument("--harvest", metavar="N", help="Mark run N's failure as covered by --evidence")
    group.add_argument("--holds", action="store_true", help="List holds")
    parser.add_argument("--run", default="")
    parser.add_argument("--checkpoint", default="")
    parser.add_argument("--note", default="")
    parser.add_argument("--evidence", default="", help="A Tier 1 test name, or 'special case: <reason>'")
    args = parser.parse_args(argv)
    if args.purge and not args.apply:
        print("log.clean status=bad_args detail=--purge needs --apply")
        return 2
    try:
        ctx = log_cleanup.open_root(args.root, log_cleanup.load_policy(args.doctrine), args.audit)
        if args.hold or args.release or args.harvest or args.holds:
            _holds(ctx, args)
            return 0
        result = log_cleanup.sweep(ctx, args.apply, args.purge, args.keep_view)
    except log_audit.DoctrineError as err:
        print(f"log.clean status=doctrine_drift detail={err}")
        return 2
    except log_cleanup.CleanupError as err:
        print(f"log.clean status={err.status} detail={err.detail}")
        return 2
    except OSError as err:
        print(f"log.clean status=io_error detail={err}")
        return 1
    for line in log_cleanup.sweep_lines(ctx, result, args.verbose):
        print(line)
    return 1 if result.status in ("partial", "over_cap") else 0


if __name__ == "__main__":
    sys.exit(main())
