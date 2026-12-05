"""Export a Cursor agent transcript jsonl to markdown.

For the hard trigger **gemini this**: export the current chat, then append
that markdown to doc/gemini/CONTEXT.md (--append-context).
"""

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


def render(src: Path, include_tools: bool = False) -> tuple[str, int]:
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
    return "\n".join(parts), count


def export(src: Path, out: Path, include_tools: bool = False) -> int:
    text, count = render(src, include_tools=include_tools)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(text, encoding="utf-8")
    return count


def append_context(context_path: Path, transcript_text: str) -> None:
    """Append the verbatim chat to the end of CONTEXT.md. Create the file if missing."""
    block = (
        "\n\n## Verbatim chat (auto-appended by gemini this)\n\n"
        + transcript_text.strip()
        + "\n"
    )
    context_path.parent.mkdir(parents=True, exist_ok=True)
    if context_path.is_file():
        existing = context_path.read_text(encoding="utf-8")
        context_path.write_text(existing.rstrip() + block, encoding="utf-8")
    else:
        context_path.write_text("# CONTEXT\n" + block, encoding="utf-8")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--src", type=Path, required=True, help="Agent transcript .jsonl")
    parser.add_argument(
        "--out",
        type=Path,
        required=True,
        help="Markdown output path (also used when appending)",
    )
    parser.add_argument(
        "--append-context",
        type=Path,
        default=None,
        help="Append the export to this CONTEXT.md (end of file)",
    )
    parser.add_argument("--include-tools", action="store_true")
    args = parser.parse_args()

    text, n = render(args.src, include_tools=args.include_tools)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(text, encoding="utf-8")
    print(f"wrote {args.out} turns={n} bytes={args.out.stat().st_size}")

    if args.append_context is not None:
        append_context(args.append_context, text)
        print(f"appended verbatim chat to {args.append_context}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
