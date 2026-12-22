"""Arm ChaoticCEO checkpoint auto-save while a soak watcher is running."""

from __future__ import annotations

from pathlib import Path

MARKER_NAME = "soak.harness"


def marker_path(log_path: Path) -> Path:
    return Path(log_path).parent / MARKER_NAME


def _count(path: Path) -> int:
    if not path.is_file():
        return 0
    text = path.read_text(encoding="utf-8").strip()
    if text.isdigit():
        return int(text)
    return 1 if text else 0


def arm(log_path: Path) -> Path:
    path = marker_path(log_path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(str(_count(path) + 1) + "\n", encoding="utf-8")
    return path


def disarm(log_path: Path) -> None:
    path = marker_path(log_path)
    left = _count(path) - 1
    if left <= 0:
        if path.is_file():
            path.unlink()
        return
    path.write_text(str(left) + "\n", encoding="utf-8")
