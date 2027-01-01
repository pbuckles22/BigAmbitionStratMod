"""10.6e.1 offline day-time, mod-time, and growth-per-100-days report."""

from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "script"))


def _load(name: str, file: str):
    spec = importlib.util.spec_from_file_location(name, REPO / "script" / file)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


perf = _load("perf_trend", "perf_trend.py")
cli = _load("report_perf_cli", "Report-Perf.py")


def _summary(day: int, skip: float, mod_ms: float, buildings: int = 10) -> str:
    return (
        f"perf.summary day={day} skipActive={skip} skipHeld=0 toggles=0 hitches=1 "
        f"top=BizTick topMaxMs=10 modMs={mod_ms} buildings={buildings} "
        f"fastMs=1 fastN=1 bizMs=1 bizN=1 rollMs=1 rollN=1 panelMs=0 panelN=0 "
        f"introMs=0 introN=0 scanMs=1 scanN=1"
    )


def test_perf_trend_reports_day_time_mod_time_and_growth_per_100_days():
    lines = [_summary(day, 12.0, 1000.0) for day in range(2, 12)]
    lines += [_summary(day, 13.0, 1500.0) for day in range(102, 112)]
    result = perf.trend_from_lines(lines)
    assert result["status"] == "scored"
    assert result["days"] == 20
    assert result["meanDay"] == 12.5
    assert result["meanMod"] == 1250.0
    assert result["growthPer100"] == 458.72


def test_perf_trend_reads_two_runs_and_prints_the_score_line(tmp_path: Path):
    root = tmp_path / "ChaoticCEO"
    run_a = root / "games" / "1"
    run_b = root / "games" / "2"
    run_a.mkdir(parents=True)
    run_b.mkdir(parents=True)
    (run_a / "ceo.log").write_text(
        "\n".join(_summary(day, 12.0, 1800.0) for day in range(69, 79)) + "\n",
        encoding="utf-8",
    )
    (run_b / "ceo.log").write_text(
        "\n".join(_summary(day, 12.4, 1900.0) for day in range(69, 79)) + "\n",
        encoding="utf-8",
    )
    text = cli.main(["--root", str(root)])
    assert "perf.trend status=scored" in text
    assert "runs=2" in text
    assert "days=20" in text
    assert "meanDay=12.2" in text
    assert "meanMod=1850" in text
    assert "growthPer100=" in text


def test_perf_trend_skips_the_checkpoint_load_day():
    # Live 1.25.38 day 68 load modMs=38902 made growthPer100=-9136.
    load = (
        "perf.summary day=68 skipActive=11.64 skipHeld=85.66 toggles=1 hitches=369 "
        "top=BizTick topMaxMs=10 modMs=38902.71 buildings=10 "
        "fastMs=1 fastN=1 bizMs=1 bizN=1 rollMs=1 rollN=1 panelMs=0 panelN=0 "
        "introMs=0 introN=0 scanMs=1 scanN=1"
    )
    lines = [load] + [_summary(day, 12.4, 2500.0) for day in range(69, 79)]
    result = perf.trend_from_lines(lines)
    assert result["status"] == "scored"
    assert result["days"] == 10
    assert result["meanDay"] == 12.4
    assert result["meanMod"] == 2500.0
    assert result["growthPer100"] == 0.0


def test_perf_trend_empty_log_is_empty(tmp_path: Path):
    log = tmp_path / "ceo.log"
    log.write_text("mod.loaded version=1.28.5.3 build=3682\n", encoding="utf-8")
    text = cli.main(["--log", str(log)])
    assert "perf.trend status=empty" in text
    assert "days=0" in text


def test_chain_day_change_sample_mod_attribution_trend_report(tmp_path: Path):
    # Chain: day change → day sample → mod attribution → trend report
    log = tmp_path / "ceo.log"
    log.write_text(
        "day.rolled version=1.28.5.3 day=69\n"
        + _summary(68, 12.4, 1600.0, buildings=10)
        + "\n"
        + "day.rolled version=1.28.5.3 day=70\n"
        + _summary(69, 12.1, 1700.0, buildings=10)
        + "\n",
        encoding="utf-8",
    )
    text = cli.main(["--log", str(log)])
    assert "perf.trend status=scored" in text
    assert "runs=1" in text
    assert "days=2" in text
    assert "meanDay=12.25" in text
    assert "meanMod=1650" in text
    assert "buildings=10" in text
