"""Judge a ChaoticCEO ceo.log for the Epic 18 new-game sales outcome.

A soak that only checks proxies (g3, hire.cashier, mod.loaded) is not a pass.
Sales by day_limit are the lock. Staffed-with-zero-revenue, endless hire with
no sales, and empty displays with goods are hard fails.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field

_TOKEN = re.compile(r"(\w+)=(\S+)")


@dataclass
class ParsedLog:
    version: str = ""
    max_day: int = 0
    max_sales: float = 0.0
    first_sales_day: int = 0
    first_sales: float = 0.0
    spend_days: set[int] = field(default_factory=set)
    health: list[dict[str, str]] = field(default_factory=list)
    hires: list[dict[str, str]] = field(default_factory=list)
    boxes: list[dict[str, str]] = field(default_factory=list)


@dataclass(frozen=True)
class Judgment:
    status: str
    reason: str
    max_day: int = 0
    max_sales: float = 0.0
    version: str = ""


def _fields(line: str) -> dict[str, str]:
    return {key: value for key, value in _TOKEN.findall(line)}


def _day(fields: dict[str, str]) -> int:
    raw = fields.get("day", "")
    try:
        return int(float(raw))
    except (TypeError, ValueError):
        return 0


def _num(fields: dict[str, str], key: str) -> float:
    raw = fields.get(key, "")
    try:
        return float(raw)
    except (TypeError, ValueError):
        return 0.0


def _truthy(value: str) -> bool:
    return value.strip().lower() in ("true", "1", "yes")


def session_from_last_boot(text: str) -> str:
    """Keep only the current boot: from the last mod.loaded line to EOF."""
    lines = (text or "").splitlines()
    start = 0
    for index, raw in enumerate(lines):
        if raw.strip().startswith("mod.loaded "):
            start = index
    return "\n".join(lines[start:])


def parse_log(text: str) -> ParsedLog:
    parsed = ParsedLog()
    for raw in (text or "").splitlines():
        line = raw.strip()
        if not line:
            continue
        fields = _fields(line)
        day = _day(fields)
        if day > parsed.max_day:
            parsed.max_day = day

        if line.startswith("mod.loaded "):
            parsed.version = fields.get("version", parsed.version)
            continue

        if line.startswith("spend.store "):
            sales = _num(fields, "sales")
            if day:
                parsed.spend_days.add(day)
            if sales > 0:
                if parsed.first_sales_day == 0 or day < parsed.first_sales_day:
                    parsed.first_sales_day = day
                    parsed.first_sales = sales
                elif day == parsed.first_sales_day and sales > parsed.first_sales:
                    parsed.first_sales = sales
            if sales > parsed.max_sales:
                parsed.max_sales = sales
            continue

        if line.startswith("store.health "):
            parsed.health.append(fields)
            continue

        if line.startswith("hire.cashier "):
            parsed.hires.append(fields)
            continue

        if line.startswith("shelf.box "):
            parsed.boxes.append(fields)
            continue

        if line.startswith("day.rolled "):
            if day > parsed.max_day:
                parsed.max_day = day

    return parsed


def judge_parsed(
    parsed: ParsedLog,
    day_limit: int = 6,
    expect_version: str | None = None,
    staffed_min_day: int = 3,
    hire_fail_count: int = 3,
) -> Judgment:
    version = parsed.version
    # Watch may start before the game: no mod.loaded yet stays pending, not wrong_version.
    if expect_version and version and version != expect_version:
        return Judgment("fail", "wrong_version", parsed.max_day, parsed.max_sales, version)

    if parsed.first_sales_day > 0 and parsed.first_sales > 0:
        if expect_version and not version:
            return Judgment("fail", "wrong_version", parsed.max_day, parsed.max_sales, version)
        # day= first selling day; sales= that day's sales (not later peak / max session day)
        return Judgment(
            "pass",
            "sales",
            parsed.first_sales_day,
            parsed.first_sales,
            version,
        )

    for health in parsed.health:
        day = _day(health)
        if day and day < staffed_min_day:
            continue
        if _truthy(health.get("g3", "")) and _num(health, "revenue") <= 0:
            return Judgment(
                "fail",
                "staffed_no_revenue",
                day or parsed.max_day,
                parsed.max_sales,
                version,
            )

    for box in parsed.boxes:
        if _num(box, "displayCap") <= 0 and _num(box, "units") > 0:
            return Judgment(
                "fail",
                "empty_display",
                _day(box) or parsed.max_day,
                parsed.max_sales,
                version,
            )

    hires_after_open = [h for h in parsed.hires if _day(h) >= 2]
    if (
        parsed.max_day >= day_limit
        and parsed.max_sales <= 0
        and len(hires_after_open) >= hire_fail_count
    ):
        return Judgment("fail", "hire_no_sales", parsed.max_day, parsed.max_sales, version)

    if parsed.max_day >= day_limit and parsed.max_sales <= 0:
        return Judgment("fail", "no_sales", parsed.max_day, parsed.max_sales, version)

    return Judgment("pending", "waiting_for_sales", parsed.max_day, parsed.max_sales, version)


def judge_log(
    text: str,
    day_limit: int = 6,
    expect_version: str | None = None,
    staffed_min_day: int = 3,
    hire_fail_count: int = 3,
    require_boot: bool = False,
) -> Judgment:
    """Judge a ceo.log slice.

    require_boot=True (watch mode): stay pending until a mod.loaded appears in
    this slice. That lets --watch start before the game without scoring old sales.
    """
    if require_boot and "mod.loaded " not in (text or ""):
        return Judgment("pending", "waiting_for_boot", 0, 0.0, "")

    body = session_from_last_boot(text) if require_boot else text
    return judge_parsed(
        parse_log(body),
        day_limit=day_limit,
        expect_version=expect_version,
        staffed_min_day=staffed_min_day,
        hire_fail_count=hire_fail_count,
    )


def format_judgment(result: Judgment) -> str:
    return (
        f"soak.judge status={result.status} reason={result.reason} "
        f"day={result.max_day} sales={result.max_sales} version={result.version or 'missing'}"
    )
