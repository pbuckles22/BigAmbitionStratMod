"""Walk ceo.log with the live game through the latest shipped ladder step.

The day-6 sales gate stays. After sales, the walker prints each store open,
HQ rent, first HR hire, second HR hire, then the Pricing Manager bind as
those lines land, then stops on PASS or FAIL. A continue boot with sales
and no intro still walks.
"""

from __future__ import annotations

import importlib.util
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
_TOKEN = re.compile(r"(\w+)=(\S+)")
UntilDay = 40


def _load_judge():
    path = REPO / "script" / "soak_judge.py"
    spec = importlib.util.spec_from_file_location("soak_judge", path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_judge"] = module
    spec.loader.exec_module(module)
    return module


soak = _load_judge()


@dataclass
class WalkStep:
    name: str
    status: str
    day: int = 0
    detail: str = ""


@dataclass
class WalkResult:
    status: str
    reason: str
    day: int = 0
    sales: float = 0.0
    version: str = ""
    steps: list[WalkStep] = field(default_factory=list)
    lines: list[str] = field(default_factory=list)


def _fields(line: str) -> dict[str, str]:
    return {key: value for key, value in _TOKEN.findall(line)}


def _day(fields: dict[str, str]) -> int:
    raw = fields.get("day", "")
    try:
        return int(float(raw))
    except (TypeError, ValueError):
        return 0


def _step_line(step: WalkStep) -> str:
    extra = f" {step.detail}" if step.detail else ""
    return (
        f"soak.walk step={step.name} status={step.status} day={step.day}{extra}"
    )


def format_walk(result: WalkResult) -> str:
    return (
        f"soak.walk status={result.status} reason={result.reason} "
        f"day={result.day} sales={result.sales} version={result.version or 'missing'}"
    )


def _sales_judgment(text: str, day_limit: int, expect_version: str | None, require_boot: bool):
    judged = soak.judge_log(
        text,
        day_limit=day_limit,
        expect_version=expect_version,
        require_boot=require_boot,
    )
    if judged.status == "fail" and judged.reason in ("intro_start", "intro_continue"):
        body = soak.session_from_last_boot(text) if require_boot else text
        parsed = soak.parse_log(body)
        if parsed.max_day > day_limit and parsed.max_sales > 0:
            return soak.Judgment(
                "pass",
                "sales",
                parsed.first_sales_day or parsed.max_day,
                parsed.first_sales or parsed.max_sales,
                parsed.version,
            )
    return judged


def walk_log(
    text: str,
    day_limit: int = 6,
    expect_version: str | None = None,
    require_boot: bool = False,
    until_day: int = UntilDay,
) -> WalkResult:
    if require_boot and "mod.loaded " not in (text or ""):
        result = WalkResult("pending", "waiting_for_boot")
        result.lines = [format_walk(result)]
        return result

    body = soak.session_from_last_boot(text) if (require_boot or text) else text
    parsed = soak.parse_log(body)
    version = parsed.version
    judged = _sales_judgment(text, day_limit, expect_version, require_boot)

    steps: list[WalkStep] = []
    stores_after_start: list[WalkStep] = []
    hq_day = 0
    hr_ids: list[str] = []
    pricing_ids: list[str] = []
    pricing_districts: dict[str, str] = {}
    pricing_before_hr = False
    duplicate_district = False
    stuck = False

    for raw in (body or "").splitlines():
        line = raw.strip()
        if not line:
            continue
        fields = _fields(line)
        day = _day(fields)

        if line.startswith("layout.loaded "):
            street = fields.get("street", "")
            number = fields.get("number", "")
            step = WalkStep(
                "store",
                "pass",
                day,
                f"street={street} number={number}",
            )
            steps.append(step)
            if day > 1:
                stores_after_start.append(step)
            continue

        if line.startswith("hq.rented "):
            hq_day = day
            steps.append(
                WalkStep(
                    "hq",
                    "pass",
                    day,
                    f"street={fields.get('street', '')} number={fields.get('number', '')}",
                )
            )
            continue

        if line.startswith("hr.hired "):
            employee = fields.get("employee", "")
            if employee and employee in hr_ids:
                continue
            if employee:
                hr_ids.append(employee)
            name = "hr1" if len(hr_ids) == 1 else "hr2" if len(hr_ids) == 2 else "hr"
            steps.append(
                WalkStep(
                    name,
                    "pass",
                    day,
                    f"skill={fields.get('skill', '')} street={fields.get('street', '')} "
                    f"number={fields.get('number', '')}",
                )
            )
            continue

        if line.startswith("pricing.hired ") or line.startswith("pricing.bound "):
            employee = fields.get("employee", "")
            neighborhood = fields.get("neighborhood", "")
            if not hr_ids:
                pricing_before_hr = True
            if line.startswith("pricing.bound ") and neighborhood:
                prior = pricing_districts.get(neighborhood, "")
                if prior and employee and prior != employee:
                    duplicate_district = True
                elif employee:
                    pricing_districts[neighborhood] = employee
            if line.startswith("pricing.hired "):
                if employee and employee in pricing_ids:
                    continue
                if employee:
                    pricing_ids.append(employee)
                steps.append(
                    WalkStep(
                        "pricing",
                        "pass",
                        day,
                        f"employee={employee} neighborhood={neighborhood} "
                        f"street={fields.get('street', '')} number={fields.get('number', '')}",
                    )
                )
            continue

        if line.startswith("autopilot.paused ") and fields.get("reason") == "stuck":
            stuck = True

    if judged.status == "pass":
        sales_step = WalkStep(
            "sales",
            "pass",
            judged.max_day,
            f"sales={judged.max_sales}",
        )
        insert_at = 0
        for index, step in enumerate(steps):
            if step.day and step.day <= judged.max_day:
                insert_at = index + 1
        steps.insert(insert_at, sales_step)

    lines = [_step_line(step) for step in steps]

    def finish(status: str, reason: str, day: int | None = None) -> WalkResult:
        result = WalkResult(
            status,
            reason,
            day if day is not None else parsed.max_day,
            judged.max_sales,
            version,
            steps,
            lines + [format_walk(
                WalkResult(status, reason, day if day is not None else parsed.max_day, judged.max_sales, version)
            )],
        )
        return result

    if judged.status == "fail":
        return finish("fail", judged.reason, judged.max_day)

    if stuck:
        return finish("fail", "stuck")

    if judged.status == "pending":
        return finish("pending", judged.reason, judged.max_day)

    wall = soak.wall_check(parsed)
    if wall.status == "fail":
        return finish("fail", wall.reason)

    hr_steps = [step for step in steps if step.name in ("hr1", "hr2")]
    if hr_steps and hq_day == 0:
        return finish("fail", "hr_before_hq", hr_steps[0].day)

    if pricing_before_hr:
        pricing_day = next((step.day for step in steps if step.name == "pricing"), parsed.max_day)
        return finish("fail", "pricing_before_hr", pricing_day)

    if duplicate_district:
        return finish("fail", "duplicate_district")

    if hq_day and not stores_after_start:
        return finish("fail", "missing_store", hq_day)

    bound = bool(pricing_districts)
    if any(step.name == "hr2" for step in steps) and bound:
        pricing = next((step for step in steps if step.name == "pricing"), None)
        day = pricing.day if pricing is not None else parsed.max_day
        return finish("pass", "pricing", day)

    if any(step.name == "hr2" for step in steps):
        return finish("pending", "waiting_for_pricing")

    if parsed.max_day >= until_day:
        if not stores_after_start:
            return finish("fail", "missing_store")
        if not hq_day:
            return finish("fail", "missing_hq")
        if not any(step.name == "hr1" for step in steps):
            return finish("fail", "missing_hr1")
        if not any(step.name == "hr2" for step in steps):
            return finish("fail", "missing_hr2")
        return finish("fail", "missing_pricing")

    if not stores_after_start:
        return finish("pending", "waiting_for_store")
    if not hq_day:
        return finish("pending", "waiting_for_hq")
    if not any(step.name == "hr1" for step in steps):
        return finish("pending", "waiting_for_hr1")
    return finish("pending", "waiting_for_hr2")
