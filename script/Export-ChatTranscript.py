"""Export a Cursor agent transcript jsonl to a readable markdown file."""

from __future__ import annotations

import argparse
import json
from pathlib import Path


def blocks_to_text(content) -> str:
    if isinstance(content, str):
        return content
    if not isinstance(content, list):
        return ""
    parts: list[str] = []
    for block in content:
        if not isinstance(block, dict):
            continue
        kind = block.get("type")
        if kind == "text":
            parts.append(block.get("text") or "")
        elif kind == "tool_use":
            parts.append(f"[tool_use: {block.get('name', 'tool')}]")
        elif kind == "tool_result":
            parts.append("[tool_result]")
    return "\n".join(parts).strip()


def export(src: Path, out: Path, include_tools: bool = False) -> int:
    parts = [
        "# Chat transcript (verbatim extract)",
        "",
        f"Source: `{src}`",
        "",
        "---",
        "",
    ]
    count = 0
    for line in src.read_text(encoding="utf-8", errors="replace").splitlines():
        if not line.strip():
            continue
        try:
            row = json.loads(line)
        except json.JSONDecodeError:
            continue
        role = row.get("role") or row.get("type") or "unknown"
        msg = row.get("message") or row
        content = msg.get("content") if isinstance(msg, dict) else None
        body = blocks_to_text(content)
        if not body:
            continue
        if (
            not include_tools
            and role == "assistant"
            and body.startswith("[tool_use:")
            and "\n" not in body
        ):
            continue
        parts.append(f"## {role}")
        parts.append("")
        parts.append(body)
        parts.append("")
        parts.append("---")
        parts.append("")
        count += 1
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text("\n".join(parts), encoding="utf-8")
    return count


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--src", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--include-tools", action="store_true")
    args = parser.parse_args()
    n = export(args.src, args.out, include_tools=args.include_tools)
    print(f"wrote {args.out} turns={n} bytes={args.out.stat().st_size}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
