"""10.6e.1 day time, mod time, and growth per 100 days from perf.summary lines."""

from __future__ import annotations

import re
from pathlib import Path

_TOKEN = re.compile(r"(\w+)=(\S+)")


def parse_summary(line: str) -> dict[str, str] | None:
    text = (line or "").strip()
    if not text.startswith("perf.summary "):
        return None
    return {key: value for key, value in _TOKEN.findall(text)}


def _float(row: dict[str, str], key: str) -> float:
    try:
        return float(row.get(key, "0") or 0)
    except ValueError:
        return 0.0


def _int(row: dict[str, str], key: str) -> int:
    try:
        return int(float(row.get(key, "0") or 0))
    except ValueError:
        return 0


def samples_from_lines(lines: list[str]) -> list[dict[str, float]]:
    rows: list[dict[str, float]] = []
    for line in lines:
        fields = parse_summary(line)
        if fields is None:
            continue
        day = _int(fields, "day")
        if day < 2:
            continue
        if _float(fields, "skipHeld") > 0:
            continue
        skip = _float(fields, "skipActive")
        if skip <= 0:
            continue
        rows.append(
            {
                "day": float(day),
                "daySec": skip,
                "modMs": _float(fields, "modMs"),
                "buildings": float(_int(fields, "buildings")),
            }
        )
    return rows


def _mean(values: list[float]) -> float:
    if not values:
        return 0.0
    return sum(values) / len(values)


def growth_per_100(rows: list[dict[str, float]]) -> float:
    if len(rows) < 2:
        return 0.0
    ordered = sorted(rows, key=lambda row: row["day"])
    first_day = ordered[0]["day"]
    last_day = ordered[-1]["day"]
    span = last_day - first_day
    if span <= 0:
        return 0.0
    early = [row["modMs"] for row in ordered if row["day"] <= first_day + 9]
    late = [row["modMs"] for row in ordered if row["day"] >= last_day - 9]
    delta = _mean(late) - _mean(early)
    return delta * (100.0 / span)


def trend_from_lines(lines: list[str]) -> dict[str, float | int | str]:
    rows = samples_from_lines(lines)
    buildings = 0
    for row in rows:
        if row["buildings"] > buildings:
            buildings = int(row["buildings"])
    return {
        "status": "scored" if rows else "empty",
        "days": len(rows),
        "meanDay": round(_mean([row["daySec"] for row in rows]), 2),
        "meanMod": round(_mean([row["modMs"] for row in rows]), 2),
        "growthPer100": round(growth_per_100(rows), 2),
        "buildings": buildings,
    }


def read_log(path: Path) -> list[str]:
    if not path.is_file():
        return []
    return path.read_text(encoding="utf-8", errors="replace").splitlines()


def run_logs(root: Path) -> list[Path]:
    found: list[Path] = []
    games = root / "games"
    if games.is_dir():
        for folder in sorted(games.iterdir()):
            log = folder / "ceo.log"
            if log.is_file():
                found.append(log)
    live = root / "ceo.log"
    if live.is_file() and live not in found:
        found.append(live)
    return found


def trend_from_root(root: Path, log: Path | None = None) -> dict[str, float | int | str]:
    paths = [log] if log is not None else run_logs(root)
    rows: list[dict[str, float]] = []
    runs = 0
    for path in paths:
        if path is None:
            continue
        sample = samples_from_lines(read_log(path))
        if not sample:
            continue
        runs += 1
        rows.extend(sample)
    buildings = 0
    for row in rows:
        if row["buildings"] > buildings:
            buildings = int(row["buildings"])
    return {
        "status": "scored" if rows else "empty",
        "runs": runs,
        "days": len(rows),
        "meanDay": round(_mean([row["daySec"] for row in rows]), 2),
        "meanMod": round(_mean([row["modMs"] for row in rows]), 2),
        "growthPer100": round(growth_per_100(rows), 2),
        "buildings": buildings,
    }


def summary_line(result: dict[str, float | int | str]) -> str:
    return (
        f"perf.trend status={result['status']} runs={result.get('runs', 1)} "
        f"days={result['days']} meanDay={result['meanDay']} meanMod={result['meanMod']} "
        f"growthPer100={result['growthPer100']} buildings={result['buildings']}"
    )
