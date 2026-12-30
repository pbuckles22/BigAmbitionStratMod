"""Print the DREAM look-back over analytics/ summaries. 10.6d.3. Read-only unless --out is given."""

from __future__ import annotations

import argparse
import os
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import dream  # noqa: E402


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Score past decisions against d+1 and d+7 profit and loan interest")
    parser.add_argument("--root", type=Path, default=Path(os.environ.get("LOCALAPPDATA", "")) / "ChaoticCEO")
    parser.add_argument("--run", default="", help="Only this run_id")
    parser.add_argument("--out", type=Path, default=None, help="Also write a Markdown report here")
    args = parser.parse_args(argv)
    if args.out is not None:
        target = args.out.resolve()
        if target.suffix.lower() != ".md" or {"analytics", "trace", "games"} & {p.lower() for p in target.parts}:
            print(f"dream.lookback status=refused reason=out_path path={args.out}")
            return 2
    result = dream.lookback(args.root, args.run)
    for line in dream.lines(result):
        print(line)
    if args.out is not None:
        args.out.write_text(dream.render(result), encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
