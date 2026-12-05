"""Export-ChatTranscript appends verbatim chat to CONTEXT.md for gemini this."""

from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
SCRIPT = REPO / "script" / "Export-ChatTranscript.py"


def _load():
    spec = importlib.util.spec_from_file_location("export_chat_transcript", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["export_chat_transcript"] = module
    spec.loader.exec_module(module)
    return module


def test_append_context_adds_verbatim_section_at_end(tmp_path: Path):
    ect = _load()
    context = tmp_path / "CONTEXT.md"
    context.write_text("# CONTEXT\n\nAsk: why sales died.\n", encoding="utf-8")
    ect.append_context(context, "# Chat transcript\n\n## user\n\ngemini this\n")
    text = context.read_text(encoding="utf-8")
    assert text.startswith("# CONTEXT")
    assert "Ask: why sales died." in text
    assert text.index("Ask: why sales died.") < text.index("Verbatim chat (auto-appended by gemini this)")
    assert "gemini this" in text


def test_append_context_creates_file_when_missing(tmp_path: Path):
    ect = _load()
    context = tmp_path / "CONTEXT.md"
    ect.append_context(context, "body only")
    text = context.read_text(encoding="utf-8")
    assert text.startswith("# CONTEXT")
    assert "Verbatim chat (auto-appended by gemini this)" in text
    assert "body only" in text
