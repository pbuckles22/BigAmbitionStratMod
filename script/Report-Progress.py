"""Progress report from telemetry.csv. One row per day."""

from __future__ import annotations

import csv
import io
import os
import sys
from pathlib import Path

VERSION = "1.21.5"


def read_telemetry_text(text: str) -> list[dict[str, str]]:
    rows = list(csv.DictReader(io.StringIO(text)))
    rows.sort(key=lambda row: int(row.get("day", "0") or 0))
    return rows


def read_telemetry(path: Path) -> list[dict[str, str]]:
    return read_telemetry_text(path.read_text(encoding="utf-8-sig"))


def read_current_day(log_text: str) -> int:
    for raw in reversed(log_text.splitlines()):
        day = _field_int(raw, "day")
        if day is not None:
            return day
    return 0


def rows_for_current_day(rows: list[dict[str, str]], current_day: int) -> list[dict[str, str]]:
    if current_day <= 0:
        return rows
    current = [row for row in rows if int(row.get("day", "0") or 0) <= current_day]
    return current or rows


def render_progress(rows: list[dict[str, str]]) -> str:
    if not rows:
        return "# Progress\n\nNo days yet.\n"

    latest = rows[-1]
    lines = [
        "# Progress",
        "",
        (
            f"Latest day {latest.get('day', '')}. "
            f"Cash {latest.get('cash', '')}. "
            f"Net worth {latest.get('netWorth', '')}. "
            f"Profit {latest.get('profit', '')}. "
            f"Stage {latest.get('stage', '')}."
        ),
        "",
        "## Days",
        "",
        "| day | cash | net worth | profit | stage | healed | actions |",
        "| --- | --- | --- | --- | --- | --- | --- |",
    ]
    for row in rows:
        lines.append(
            "| {day} | {cash} | {net} | {profit} | {stage} | {healed} | {actions} |".format(
                day=row.get("day", ""),
                cash=row.get("cash", ""),
                net=row.get("netWorth", ""),
                profit=row.get("profit", ""),
                stage=row.get("stage", ""),
                healed=row.get("healed", ""),
                actions=row.get("actions", ""),
            )
        )
    lines.extend(
        [
            "",
            "## Health",
            "",
            (
                f"unconnected {latest.get('unconnected', '')}. "
                f"empty slots {latest.get('emptySlots', '')}. "
                f"dry {latest.get('dry', '')}. "
                f"mixed {latest.get('mixed', '')}. "
                f"unstaffed {latest.get('unstaffed', '')}. "
                f"missing plans {latest.get('missingPlans', '')}. "
                f"cash below reserve {latest.get('cashBelowReserve', '')}. "
                f"pin mismatch {latest.get('pinMismatch', '')}. "
                f"healed {latest.get('healed', '')}."
            ),
            "",
            "## Forensics",
            "",
            (
                f"blocked {latest.get('spendBlocked', '')}. "
                f"named blocks {latest.get('namedBlocks', '')}. "
                f"repeated blocks {latest.get('repeatedBlocks', '')}. "
                f"silent noops {latest.get('silentNoops', '')}. "
                f"partial mutations {latest.get('partialMutations', '')}. "
                f"crashes {latest.get('crashes', '')}. "
                f"breaker trips {latest.get('breakerTrips', '')}. "
                f"rollback paths {latest.get('rollbackPaths', '')}. "
                f"cash gap alerts {latest.get('cashGapAlerts', '')}. "
                f"forensic anomalies {latest.get('forensicAnomalies', '')}."
            ),
            "",
        ]
    )
    return "\n".join(lines)


def write_progress(csv_path: Path, report_path: Path, log_path: Path) -> int:
    rows = read_telemetry(csv_path)
    log_text = log_path.read_text(encoding="utf-8") if log_path.exists() else ""
    rows = rows_for_current_day(rows, read_current_day(log_text))
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(render_progress(rows), encoding="utf-8")
    latest = rows[-1] if rows else {}
    line = (
        f"progress.written version={VERSION} days={len(rows)} "
        f"latest={latest.get('day', '')} profit={latest.get('profit', '')}\n"
    )
    log_path.parent.mkdir(parents=True, exist_ok=True)
    with log_path.open("a", encoding="utf-8") as handle:
        handle.write(line)
    return len(rows)


def _field_int(line: str, name: str) -> int | None:
    token = f"{name}="
    try:
        rest = line.split(token, 1)[1]
    except IndexError:
        return None
    value = rest.split(" ", 1)[0]
    return int(value) if value.isdigit() else None


def main(argv: list[str] | None = None) -> int:
    del argv
    root = Path(os.environ["LOCALAPPDATA"]) / "ChaoticCEO"
    count = write_progress(root / "telemetry.csv", root / "progress.md", root / "ceo.log")
    print(f"version {VERSION}")
    print(f"Wrote {count} days to {root / 'progress.md'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
