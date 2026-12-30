"""Archive one inactive ceo.log, then replace it with a compact view. 10.6d.2."""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import log_audit  # noqa: E402
import log_cleanup  # noqa: E402


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Archive games/<n>/ceo.log to ceo.log.gz, then compact it. Previews unless --apply")
    parser.add_argument("--log", type=Path, required=True, help="games/<n>/ceo.log")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--apply", action="store_true", help="Write the archive and remove the original")
    mode.add_argument("--restore", action="store_true", help="Put the original ceo.log back from its archive")
    parser.add_argument("--audit", type=Path, default=None, help="Defaults to log_audit.json in the ChaoticCEO folder")
    parser.add_argument("--doctrine", type=Path, default=log_audit.DOCTRINE_PATH)
    args = parser.parse_args(argv)
    try:
        policy = log_cleanup.load_policy(args.doctrine)
        root, _ = log_cleanup.locate(args.log)
        ctx = log_cleanup.open_root(root, policy, args.audit)
        done = log_cleanup.restore_run(ctx, args.log) if args.restore else log_cleanup.compact_run(ctx, args.log, args.apply)
    except log_audit.DoctrineError as err:
        print(f"log.compact status=doctrine_drift detail={err}")
        return 2
    except log_cleanup.CleanupError as err:
        print(f"log.compact status={err.status} detail={err.detail}")
        return 2
    print(log_cleanup.compact_line(ctx, done))
    return 1 if done.action == "failed" else 0


if __name__ == "__main__":
    sys.exit(main())
