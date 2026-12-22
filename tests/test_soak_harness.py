"""Soak watcher arms checkpoint auto-save beside ceo.log."""

from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
HARNESS_PATH = REPO / "script" / "soak_harness.py"


def _load(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


harness = _load("soak_harness", HARNESS_PATH)


def test_soak_harness_watch_writes_marker_beside_the_log(tmp_path: Path):
    log = tmp_path / "ChaoticCEO" / "ceo.log"
    marker = harness.arm(log)
    assert marker == tmp_path / "ChaoticCEO" / "soak.harness"
    assert marker.is_file()
    assert marker.read_text(encoding="utf-8") == "1\n"
    harness.disarm(log)
    assert not marker.exists()


def test_soak_harness_second_watcher_keeps_the_marker(tmp_path: Path):
    log = tmp_path / "ceo.log"
    harness.arm(log)
    harness.arm(log)
    marker = harness.marker_path(log)
    assert marker.read_text(encoding="utf-8") == "2\n"
    harness.disarm(log)
    assert marker.is_file()
    harness.disarm(log)
    assert not marker.exists()


def test_chain_watch_arm_marker_then_disarm(tmp_path: Path):
    # Chain: soak watch start → soak.harness → disarm on exit
    log = tmp_path / "ceo.log"
    armed = harness.arm(log)
    assert armed.name == "soak.harness"
    assert armed.is_file()
    harness.disarm(log)
    assert not armed.exists()
