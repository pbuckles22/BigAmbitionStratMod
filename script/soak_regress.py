"""Full regression soak: sales + shipped feature matrix through HR #2.

Day-6 sales remains a checkpoint. A pass requires every required matrix row
for the running version plus the Walk-Soak ladder through hr2. Silent skips
cover unshipped milestones (warehouse / factory / war).

Deadlines use finished_day (midnight-synced). requires enforce causal line order.
--stop-at g3 ends the walkback as soon as starter G3 is proven.
"""

from __future__ import annotations

import importlib.util
import json
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path

_TOKEN = re.compile(r"(\w+)=(\S+)")
TOOLS = Path(__file__).resolve().parent
MATRIX_NAME = "soak_regress_matrix.json"
STOP_AT_IDS = {
    "g3": "g3_staffed",
    "g3_staffed": "g3_staffed",
    "store1_ready": "store1_ready",
    "regress": "",
}


def _load(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


def _load_neighbors():
    judge = _load("soak_judge", TOOLS / "soak_judge.py")
    walk = _load("soak_walk", TOOLS / "soak_walk.py")
    return judge, walk


soak, walk = _load_neighbors()


@dataclass
class CheckResult:
    id: str
    status: str
    day: int = 0
    detail: str = ""
    line: int = 0


@dataclass
class RegressResult:
    status: str
    reason: str
    day: int = 0
    sales: float = 0.0
    version: str = ""
    checks: list[CheckResult] = field(default_factory=list)
    lines: list[str] = field(default_factory=list)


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
    return (value or "").strip().lower() in ("1", "true", "yes")


def _version_parts(version: str) -> tuple[int, ...]:
    parts: list[int] = []
    for piece in (version or "").split("."):
        try:
            parts.append(int(piece))
        except (TypeError, ValueError):
            break
    return tuple(parts)


def _version_at_least(version: str, since: str) -> bool:
    if not since:
        return True
    return _version_parts(version) >= _version_parts(since)


def load_matrix(path: Path | None = None) -> dict:
    matrix_path = path or (TOOLS / MATRIX_NAME)
    return json.loads(matrix_path.read_text(encoding="utf-8"))


def format_check(check: CheckResult) -> str:
    extra = f" {check.detail}" if check.detail else ""
    day = f" day={check.day}" if check.day else ""
    return f"soak.regress check={check.id} status={check.status}{day}{extra}"


def format_regress(result: RegressResult) -> str:
    return (
        f"soak.regress status={result.status} reason={result.reason} "
        f"day={result.day} sales={result.sales} version={result.version or 'missing'}"
    )


def _iter_lines(body: str):
    for index, raw in enumerate((body or "").splitlines(), start=1):
        yield index, raw.strip()


def _event_hits(body: str, prefix: str) -> list[tuple[int, int, dict[str, str]]]:
    hits: list[tuple[int, int, dict[str, str]]] = []
    for line_no, line in _iter_lines(body):
        if not line.startswith(prefix + " ") and line != prefix:
            continue
        fields = _fields(line)
        hits.append((line_no, _day(fields), fields))
    return hits


def _first_day(hits: list[tuple[int, int, dict[str, str]]]) -> int:
    days = [day for _, day, _ in hits if day > 0]
    return min(days) if days else (hits[0][1] if hits else 0)


PRICE_MODES = {
    "yield_climb",
    "profit_stepback",
    "hold_optimal",
    "hold_ceiling",
    "hold_cooldown",
    "seed_market",
    "capacity_squeeze",
    "selective_defense",
    "floor_recovery",
}
PRICE_HOLD_MODES = {"hold_optimal", "hold_ceiling", "hold_cooldown"}
PRICE_CLIMB_MODES = {"yield_climb", "capacity_squeeze"}


def _int_field(fields: dict[str, str], key: str) -> int:
    raw = fields.get(key, "")
    try:
        return int(float(raw))
    except (TypeError, ValueError):
        return 0


def _price_mode_inputs_ok(mode: str, fields: dict[str, str]) -> bool:
    """Reject hold/climb logs whose inputs contradict the named mode (dropzone 6.C)."""
    new = _num(fields, "new")
    old = _num(fields, "old")
    ceiling = _num(fields, "ceiling")
    sat = _num(fields, "sat")
    wrote = _truthy(fields.get("wrote", ""))
    cooldown = _int_field(fields, "cooldown")
    prior = _int_field(fields, "prior")
    units = _int_field(fields, "units")

    if mode in PRICE_HOLD_MODES:
        if abs(new - old) > 0.001:
            return False
        if mode == "hold_ceiling":
            if ceiling > 0 and round(old * 1.05, 2) <= ceiling:
                return False
            return True
        if mode == "hold_cooldown":
            return cooldown >= 0
        if mode == "hold_optimal":
            return units < prior or sat < 0.75
        return True

    if mode in PRICE_CLIMB_MODES:
        return new > old and wrote

    return True


def _score_price_decision(body: str, finished: int, pending_or_miss, hit):
    decided = None
    for line_no, day, fields in _event_hits(body, "price.decided"):
        mode = fields.get("mode", "")
        new = _num(fields, "new")
        if mode not in PRICE_MODES or new <= 0:
            continue
        if "sat" not in fields or "ceiling" not in fields:
            continue
        if not _price_mode_inputs_ok(mode, fields):
            continue
        decided = (line_no, day, fields)
        break
    if decided is None:
        return pending_or_miss()

    line_no, day, fields = decided
    item = fields.get("item", "")
    new = _num(fields, "new")
    for store_line, store_day, store_fields in _event_hits(body, "price.store"):
        if store_line <= line_no:
            continue
        if item and store_fields.get("item", "") != item:
            continue
        if not _truthy(store_fields.get("match", "")):
            continue
        store = _num(store_fields, "store")
        decided_price = _num(store_fields, "decided")
        if abs(store - new) <= 0.001 and abs(decided_price - new) <= 0.001:
            detail = (
                f"mode={fields.get('mode', '')} old={fields.get('old', '')} "
                f"new={fields.get('new', '')} store={store_fields.get('store', '')}"
            )
            return hit(day or store_day, store_line, detail)
    return pending_or_miss("waiting_for=price.store")


def finished_day(body: str) -> int:
    """How many in-game days have fully completed.

    `day.rolled day=N` finishes in-game day N-1 (same rule as soak_judge timing).
    Calendar `day=1` lines before midnight still mean finished_day=0.
    """
    rolls = _event_hits(body, "day.rolled")
    if not rolls:
        return 0
    return max(0, max(day for _, day, _ in rolls) - 1)


def _place_key(fields: dict[str, str], line: str = "") -> str:
    street = fields.get("street", "")
    number = fields.get("number", "")
    if street and number:
        return f"{street} {number}".strip()
    place = fields.get("place", "")
    match = re.search(r"\bplace=(\S+)\s+(\S+)", line or "")
    if match:
        return f"{match.group(1)} {match.group(2)}".strip()
    return place.strip()


def _starter_place(body: str) -> str:
    for _, _, fields in _event_hits(body, "building.rented"):
        key = _place_key(fields)
        if key:
            return key
    for line_no, line in _iter_lines(body):
        if line.startswith("layout.loaded "):
            key = _place_key(_fields(line), line)
            if key:
                return key
        _ = line_no
    return ""


def _layout_stores(body: str) -> list[tuple[int, int, str]]:
    stores: list[tuple[int, int, str]] = []
    for line_no, line in _iter_lines(body):
        if not line.startswith("layout.loaded "):
            continue
        fields = _fields(line)
        stores.append((line_no, _day(fields), _place_key(fields, line)))
    return stores


def _store_types(body: str) -> dict[str, str]:
    types: dict[str, str] = {}
    for line_no, line in _iter_lines(body):
        if not line.startswith("layout.loaded "):
            continue
        fields = _fields(line)
        key = _place_key(fields, line)
        kind = (fields.get("type") or "").strip().lower()
        if key and kind:
            types[key] = kind
        _ = line_no
    return types


def _is_gym_type(kind: str) -> bool:
    return "gym" in (kind or "").lower()


def _is_retail_type(kind: str) -> bool:
    text = (kind or "").lower()
    if not text or _is_gym_type(text):
        return False
    blocked = ("headquarter", "warehouse", "factory", "office", "lawfirm", "webdevelopment", "graphicdesign")
    return not any(token in text for token in blocked)


def _starter_is_gym(body: str, starter: str) -> bool:
    types = _store_types(body)
    if starter and starter in types:
        return _is_gym_type(types[starter])
    for _, _, fields in _event_hits(body, "schedule.applied"):
        hours = fields.get("hours", "")
        shifts = fields.get("shifts", "")
        if hours in ("0-24", "00-24") and shifts in ("0", "0.0"):
            return True
    for _, _, fields in _event_hits(body, "bill.quoted"):
        item = (fields.get("item") or "").lower()
        if "gymcover" in item:
            return True
    return bool(starter)


def _retail_places(body: str) -> list[str]:
    places: list[str] = []
    for key, kind in _store_types(body).items():
        if _is_retail_type(kind) and key not in places:
            places.append(key)
    return places


def _skill_is_cleaning(fields: dict[str, str]) -> bool:
    skill = (fields.get("skill") or "").lower()
    return "cleaning" in skill or skill.endswith("cleaner")


def _seat_is_midday_cleaner(fields: dict[str, str]) -> bool:
    seat = fields.get("seat") or ""
    return "10-16" in seat


def _place_matches(fields: dict[str, str], line: str, target: str) -> bool:
    key = _place_key(fields, line)
    if not target:
        return True
    if not key:
        return True
    return key == target


def _health_rows(body: str) -> list[tuple[int, int, dict[str, str], str]]:
    rows: list[tuple[int, int, dict[str, str], str]] = []
    last_day = 0
    for line_no, line in _iter_lines(body):
        fields = _fields(line)
        day = _day(fields)
        if day > 0:
            last_day = day
        if not line.startswith("store.health "):
            continue
        key = _place_key(fields, line)
        rows.append((line_no, day or last_day, fields, key))
    return rows


def _known_crashes(allow_known_crash) -> set[str]:
    if not allow_known_crash:
        return set()
    if isinstance(allow_known_crash, str):
        parts = [piece.strip() for piece in allow_known_crash.split(",")]
        return {piece for piece in parts if piece}
    return {str(piece).strip() for piece in allow_known_crash if str(piece).strip()}


def _checks_for_stop(matrix: dict, stop_at: str) -> list[dict]:
    checks = list(matrix.get("checks", []))
    target = STOP_AT_IDS.get(stop_at or "regress", "")
    if not target:
        return checks
    kept: list[dict] = []
    for spec in checks:
        kept.append(spec)
        if spec.get("id") == target:
            break
    return kept


def _order_fail(check_id: str, this_line: int, done: dict[str, CheckResult], needs: list[str]) -> CheckResult | None:
    if this_line <= 0:
        return None
    for need in needs:
        prior = done.get(need)
        if prior is None or prior.status != "hit" or prior.line <= 0:
            continue
        if this_line < prior.line:
            reason = f"order_{check_id}_before_{need}"
            return CheckResult(check_id, "miss", 0, reason, this_line)
    return None


def _score_check(
    spec: dict,
    body: str,
    version: str,
    until_day: int,
    walk_result,
    done: dict[str, CheckResult],
    finished: int,
    starter: str,
    store2: str,
) -> CheckResult:
    check_id = spec["id"]
    kind = spec.get("kind", "event")
    since = spec.get("since", "0")
    optional = bool(spec.get("optional")) or not bool(spec.get("required", True))
    by_day = spec.get("by_day")
    ceiling = int(by_day) if by_day is not None else int(until_day)
    needs = list(spec.get("requires", []) or [])

    if kind == "skip" or not _version_at_least(version, since):
        reason = spec.get("skip_reason", "not_shipped" if kind == "skip" else "before_version")
        return CheckResult(check_id, "skip", finished, f"reason={reason}")

    for need in needs:
        prior = done.get(need)
        if prior is None or prior.status not in ("hit", "skip"):
            detail = f"waiting_for={need}"
            if prior is not None and prior.status == "miss":
                return CheckResult(check_id, "pending", finished, f"blocked_by={need}")
            return CheckResult(check_id, "pending", finished, detail)

    def pending_or_miss(detail: str = "") -> CheckResult:
        if finished >= ceiling:
            return CheckResult(check_id, "miss", finished, detail)
        return CheckResult(check_id, "pending", finished, detail)

    def optional_done() -> CheckResult:
        return CheckResult(check_id, "skip", finished, "reason=optional_absent")

    def hit(day: int, line: int, detail: str = "") -> CheckResult:
        ordered = _order_fail(check_id, line, done, needs)
        if ordered is not None:
            ordered.day = day
            return ordered
        return CheckResult(check_id, "hit", day, detail, line)

    if kind == "event":
        prefix = spec["event"]
        hits = _event_hits(body, prefix)
        if hits:
            line_no, day, _fields_row = hits[0]
            return hit(day or _first_day(hits), line_no)
        if optional:
            return optional_done()
        return pending_or_miss()

    if kind == "price_decision":
        return _score_price_decision(body, finished, pending_or_miss, hit)

    if kind == "place_event":
        prefix = spec["event"]
        for line_no, line in _iter_lines(body):
            if not line.startswith(prefix + " "):
                continue
            fields = _fields(line)
            key = _place_key(fields, line)
            if starter and key and key != starter:
                continue
            return hit(_day(fields), line_no, f"place={key}" if key else "")
        setup_event = spec.get("setup_event", "")
        if setup_event:
            setup_reason = spec.get("setup_reason", "")
            setup_day = spec.get("setup_day")
            for line_no, line in _iter_lines(body):
                if not line.startswith(setup_event + " "):
                    continue
                fields = _fields(line)
                if setup_reason and fields.get("reason", "") != setup_reason:
                    continue
                day = _day(fields)
                if setup_day is not None and day != int(setup_day):
                    continue
                key = _place_key(fields, line)
                if starter and key and key != starter:
                    continue
                detail = f"reason={setup_reason}" if setup_reason else ""
                return hit(day, line_no, detail)
        if optional:
            return optional_done()
        return pending_or_miss()

    if kind == "time_advanced":
        for line_no, day, fields in _event_hits(body, "time.advanced"):
            if _num(fields, "rate") >= 60:
                return hit(day, line_no, f"rate={fields.get('rate', '')}")
        return pending_or_miss()

    if kind == "autopilot_day":
        for line_no, day, fields in _event_hits(body, "autopilot.day"):
            if _truthy(fields.get("ran", "true")):
                return hit(day, line_no, "ran=true")
        return pending_or_miss()

    if kind == "absent":
        prefix = spec["event"]
        hits = _event_hits(body, prefix)
        if hits:
            return CheckResult(check_id, "miss", _first_day(hits), f"event={prefix}", hits[0][0])
        return CheckResult(check_id, "hit", finished)

    if kind == "sales":
        spend_hits = [
            (line_no, day, fields)
            for line_no, day, fields in _event_hits(body, "spend.store")
            if _num(fields, "sales") > 0
        ]
        sales_line = spend_hits[0][0] if spend_hits else 0
        if walk_result and walk_result.sales > 0 and any(
            step.name == "sales" and step.status == "pass" for step in walk_result.steps
        ):
            sales_step = next(step for step in walk_result.steps if step.name == "sales")
            return hit(sales_step.day, sales_line, f"sales={walk_result.sales}")
        judged = soak.judge_log(body, day_limit=6, expect_version=None, require_boot=False)
        if judged.status == "pass" and judged.max_sales > 0:
            return hit(judged.max_day, sales_line, f"sales={judged.max_sales}")
        soft = {"no_sales", "hire_no_sales", "staffed_no_revenue", "empty_display", "autopilot_absent"}
        if judged.status == "fail" and judged.reason not in soft:
            return CheckResult(check_id, "miss", finished, f"reason={judged.reason}")
        return pending_or_miss()

    if kind == "schedule_unstaffed":
        for line_no, day, fields in _event_hits(body, "schedule.applied"):
            hours = fields.get("hours", "")
            shifts = fields.get("shifts", "")
            if hours in ("0-24", "00-24") and shifts in ("0", "0.0"):
                return hit(day, line_no, f"hours={hours} shifts={shifts}")
        return pending_or_miss()

    if kind == "ops_cleaner":
        hits = _event_hits(body, "ops.cleaner")
        if hits:
            return hit(_first_day(hits), hits[0][0], "event=ops.cleaner")
        for line_no, day, fields, key in _health_rows(body):
            if starter and key and key != starter:
                continue
            if _truthy(fields.get("clean", "")):
                return hit(day, line_no, "clean=true")
        return pending_or_miss()

    if kind == "ops_verified":
        for line_no, day, fields in _event_hits(body, "ops.verified"):
            if _truthy(fields.get("kept", "")):
                return hit(day, line_no, "kept=true")
        for line_no, day, fields, key in _health_rows(body):
            if starter and key and key != starter:
                continue
            if _truthy(fields.get("clean", "")):
                return hit(day, line_no, "clean=true")
        return pending_or_miss()

    if kind == "delivery_kept":
        for line_no, day, fields in _event_hits(body, "delivery.kept"):
            if fields.get("spots", "") in ("1", "1.0") and fields.get("trucks", "") in ("1", "1.0"):
                return hit(day, line_no, "spots=1 trucks=1")
        return pending_or_miss()

    if kind == "facility_outcome":
        placed = _event_hits(body, "facility.placed")
        missed = _event_hits(body, "facility.missed")
        if placed:
            return hit(_first_day(placed), placed[0][0], "outcome=placed")
        if missed:
            return hit(_first_day(missed), missed[0][0], "outcome=missed")
        if optional:
            if finished >= ceiling:
                return optional_done()
            return CheckResult(check_id, "pending", finished)
        return pending_or_miss()

    if kind == "bill_quoted_not_eight":
        quotes = _event_hits(body, "bill.quoted")
        if not quotes:
            return pending_or_miss()
        for line_no, day, fields in quotes:
            if abs(_num(fields, "price") - 8.0) < 0.001:
                return CheckResult(check_id, "miss", day, "price=8.00", line_no)
        return hit(_first_day(quotes), quotes[0][0])

    if kind == "gym_cleaning_ordered":
        if not _starter_is_gym(body, starter):
            return CheckResult(check_id, "skip", finished, "reason=not_gym")
        for line_no, line in _iter_lines(body):
            if not line.startswith("agency.ordered "):
                continue
            fields = _fields(line)
            if not _skill_is_cleaning(fields):
                continue
            if not _place_matches(fields, line, starter):
                continue
            return hit(_day(fields), line_no, "skill=ba:skill_cleaning")
        return pending_or_miss()

    if kind == "gym_cleaner_hired":
        if not _starter_is_gym(body, starter):
            return CheckResult(check_id, "skip", finished, "reason=not_gym")
        for line_no, line in _iter_lines(body):
            if not line.startswith("agency.hired "):
                continue
            fields = _fields(line)
            if not _skill_is_cleaning(fields):
                continue
            if not _place_matches(fields, line, starter):
                continue
            return hit(_day(fields), line_no, "skill=ba:skill_cleaning")
        return pending_or_miss()

    if kind == "gym_cleaner_seat":
        if not _starter_is_gym(body, starter):
            return CheckResult(check_id, "skip", finished, "reason=not_gym")
        for line_no, line in _iter_lines(body):
            if not line.startswith("agency.hired "):
                continue
            fields = _fields(line)
            if not _skill_is_cleaning(fields):
                continue
            if not _place_matches(fields, line, starter):
                continue
            if _seat_is_midday_cleaner(fields):
                return hit(_day(fields), line_no, f"seat={fields.get('seat', '')}")
        return pending_or_miss()

    if kind == "retail_cashier_hired":
        places = _retail_places(body)
        if not places:
            return CheckResult(check_id, "skip", finished, "reason=no_retail_store")
        target = places[0]
        for line_no, line in _iter_lines(body):
            if not line.startswith("hire.cashier "):
                continue
            fields = _fields(line)
            if _place_matches(fields, line, target):
                return hit(_day(fields), line_no, f"place={target}")
        return pending_or_miss(f"place={target}")

    if kind == "retail_register_g3":
        places = _retail_places(body)
        if not places:
            return CheckResult(check_id, "skip", finished, "reason=no_retail_store")
        target = places[0]
        for line_no, day, fields, key in _health_rows(body):
            if key != target:
                continue
            if (
                _truthy(fields.get("g3", ""))
                and _truthy(fields.get("reg", ""))
                and _truthy(fields.get("reqReg", "true"))
            ):
                return hit(day, line_no, f"place={target} reg=true reqReg=true")
        return pending_or_miss(f"place={target}")

    if kind == "g3_staffed":
        gym = _starter_is_gym(body, starter)
        for line_no, day, fields, key in _health_rows(body):
            if starter and key and key != starter:
                continue
            if not _truthy(fields.get("g3", "")):
                continue
            if gym and "reqReg" in fields and _truthy(fields.get("reqReg", "")):
                continue
            if gym and "clean" in fields and not _truthy(fields.get("clean", "")):
                continue
            detail = "g3=true"
            if gym:
                detail += " reqReg=false" if fields.get("reqReg") == "false" else ""
            return hit(day, line_no, detail.strip())
        return pending_or_miss()

    if kind == "store1_ready":
        for line_no, day, fields, key in _health_rows(body):
            if starter and key and key != starter:
                continue
            if _truthy(fields.get("ready", "")):
                return hit(day, line_no, "ready=true")
        return pending_or_miss()

    if kind == "store2_loaded":
        for line_no, day, key in _layout_stores(body):
            if starter and key == starter:
                continue
            if key:
                return hit(day, line_no, f"place={key}")
        return pending_or_miss()

    if kind == "store2_g3_staffed":
        target = store2
        if not target:
            return pending_or_miss()
        for line_no, day, fields, key in _health_rows(body):
            if key != target or not _truthy(fields.get("g3", "")):
                continue
            types = _store_types(body)
            if _is_gym_type(types.get(target, "gym" if "reqReg" in fields else "")):
                if "reqReg" in fields and _truthy(fields.get("reqReg", "")):
                    continue
                if "clean" in fields and not _truthy(fields.get("clean", "")):
                    continue
            return hit(day, line_no, f"place={key} g3=true")
        return pending_or_miss()

    if kind == "store2_ready":
        target = store2
        if not target:
            return pending_or_miss()
        for line_no, day, fields, key in _health_rows(body):
            if key == target and _truthy(fields.get("ready", "")):
                return hit(day, line_no, f"place={key}")
        return pending_or_miss()

    if kind == "course_hq":
        for line_no, day, fields in _event_hits(body, "course.taken"):
            if fields.get("course", "") == "headquarters":
                return hit(day, line_no, "course=headquarters")
        return pending_or_miss()

    if kind == "hr_count":
        min_count = int(spec.get("min_count", 1))
        employees: list[str] = []
        first_day = 0
        first_line = 0
        for line_no, day, fields in _event_hits(body, "hr.hired"):
            employee = fields.get("employee", "")
            if employee and employee in employees:
                continue
            if employee:
                employees.append(employee)
            if len(employees) == min_count:
                first_day = day
                first_line = line_no
                break
        if len(employees) >= min_count:
            return hit(first_day, first_line, f"count={len(employees)}")
        return pending_or_miss(f"count={len(employees)}")

    if kind == "audit_unbound_hr":
        for line_no, day, fields in _event_hits(body, "audit.summary"):
            if fields.get("unboundHr", "") == "0":
                return hit(day, line_no, "unboundHr=0")
        if optional:
            return optional_done()
        return pending_or_miss()

    if kind == "marketing_g1_g3":
        return _score_marketing_g1_g3(body, pending_or_miss, hit)

    return CheckResult(check_id, "miss", finished, "reason=unknown_kind")


def _marketing_place(fields: dict[str, str]) -> str:
    street = fields.get("street", "")
    number = fields.get("number", "")
    if street and number:
        return f"{street} {number}".strip()
    return ""


def _gates_open(fields: dict[str, str]) -> bool:
    return _truthy(fields.get("g1", "")) and _truthy(fields.get("g3", ""))


def _health_on_or_before(
    rows: list[tuple[int, int, dict[str, str], str]],
    place: str,
    day: int,
) -> dict[str, str] | None:
    same = [fields for _, row_day, fields, key in rows if key == place and row_day == day]
    if same:
        return same[-1]
    prior = [fields for _, row_day, fields, key in rows if key == place and row_day <= day]
    if prior:
        return prior[-1]
    return None


def _health_on_day(
    rows: list[tuple[int, int, dict[str, str], str]],
    place: str,
    day: int,
) -> dict[str, str] | None:
    same = [fields for _, row_day, fields, key in rows if key == place and row_day == day]
    if same:
        return same[-1]
    return None


def _score_marketing_g1_g3(body: str, pending_or_miss, hit) -> CheckResult:
    """A campaign may start only after that store is open and staffed.

    A shut door wins (reason=g1). An open store with no staff is reason=g3.
    No marketing.held while a store is shut, and no marketing.started after it
    opens, means the gate was never asked.
    Live mornings can write marketing.started before that day's store.health.
    Yesterday's closed door is stale until the same-morning health line lands.
    """
    rows = _health_rows(body)
    starts = _event_hits(body, "marketing.started")
    helds = [
        (line_no, day, fields)
        for line_no, day, fields in _event_hits(body, "marketing.held")
        if fields.get("reason") in ("g1", "g3")
    ]
    roi = [
        (line_no, day, fields)
        for line_no, day, fields in _event_hits(body, "marketing.held")
        if fields.get("reason") in ("capacity", "cliff", "cover", "supply_runway")
    ]
    finished = finished_day(body)
    for line_no, day, fields in starts:
        place = _marketing_place(fields)
        health = _health_on_day(rows, place, day)
        if health is None and finished <= day:
            prior = _health_on_or_before(rows, place, day)
            if prior is not None and _gates_open(prior):
                continue
            return pending_or_miss("waiting_for=store.health")
        if health is None:
            health = _health_on_or_before(rows, place, day)
        if health is not None and _gates_open(health):
            continue
        if health is None or not _truthy(health.get("g1", "")):
            blocked = "g1" if health is not None else "no_health"
        else:
            blocked = "g3"
        return CheckResult("marketing_g1_g3", "miss", day, f"reason={blocked}", line_no)

    failing = any(key and not _gates_open(fields) for _, _, fields, key in rows)
    opened = any(key and _gates_open(fields) for _, _, fields, key in rows)
    if failing and not helds:
        return pending_or_miss("gate_not_asked")
    if opened and not starts and not roi:
        return pending_or_miss("not_started")
    if not rows:
        return pending_or_miss("gate_not_asked")
    if starts:
        line_no, day, _fields_row = starts[0]
        return hit(day, line_no, "reason=allowed")
    if roi:
        line_no, day, fields = roi[0]
        return hit(day, line_no, f"reason={fields.get('reason', '')}")
    line_no, day, fields = helds[0]
    return hit(day, line_no, f"reason={fields.get('reason', '')}")


def _health_detail(fields: dict[str, str], place: str) -> str:
    bits = [f"place={place}"] if place else []
    for key in ("reg", "clean", "sat", "reqReg"):
        if key in fields:
            bits.append(f"{key}={fields[key]}")
    return " ".join(bits)


def _consecutive_mismatch(rows: list[tuple[int, dict[str, str], str]], place: str) -> dict[str, str] | None:
    by_day: dict[int, dict[str, str]] = {}
    for day, fields, key in rows:
        if key != place or day <= 0:
            continue
        by_day[day] = fields
    days = sorted(by_day)
    for index in range(1, len(days)):
        prev = days[index - 1]
        cur = days[index]
        if cur != prev + 1:
            continue
        left = by_day[prev]
        right = by_day[cur]
        if (
            _truthy(left.get("g1", ""))
            and _truthy(left.get("g2", ""))
            and _truthy(left.get("g4", ""))
            and not _truthy(left.get("g3", ""))
            and _truthy(right.get("g1", ""))
            and _truthy(right.get("g2", ""))
            and _truthy(right.get("g4", ""))
            and not _truthy(right.get("g3", ""))
        ):
            return right
    return None


def _score_alarm(
    spec: dict,
    body: str,
    version: str,
    *,
    strict_nocheats: bool,
    finished: int,
    allow_known_crash: set[str],
    day_limit: int = 6,
    until_day: int = 40,
) -> CheckResult | None:
    """Return a miss/waived CheckResult when an alarm fires; None when clear/skip."""
    check_id = spec["id"]
    kind = spec.get("kind", "")
    since = spec.get("since", "0")
    if not _version_at_least(version, since):
        return None
    if spec.get("strict_nocheats_only") and not strict_nocheats:
        return None

    if kind == "alarm_crash":
        waived: CheckResult | None = None
        for line_no, day, fields in _event_hits(body, "crash.caught"):
            where = fields.get("where", "")
            if where in allow_known_crash:
                waived = CheckResult(check_id, "waived", day, f"where={where}", line_no)
                continue
            return CheckResult(check_id, "miss", day, f"where={where}", line_no)
        return waived

    if kind == "alarm_stuck":
        for line_no, day, fields in _event_hits(body, "autopilot.paused"):
            if fields.get("reason") == "stuck":
                gate = fields.get("gate", "")
                place = fields.get("place", "")
                detail = "reason=stuck"
                if gate:
                    detail += f" gate={gate}"
                if place:
                    detail += f" place={place}"
                return CheckResult(check_id, "miss", day, detail, line_no)
        return None

    if kind == "alarm_cheat_holds":
        for prefix in ("needs.held", "staff.held"):
            hits = _event_hits(body, prefix)
            if hits:
                return CheckResult(check_id, "miss", _first_day(hits), f"event={prefix}", hits[0][0])
        return None

    if kind == "alarm_unstaffed_mkt":
        sales_places: set[str] = set()
        g3_places: set[str] = set()
        for _, _, fields in _event_hits(body, "spend.store"):
            if _num(fields, "sales") > 0:
                sales_places.add(f"{fields.get('street', '')} {fields.get('number', '')}".strip())
        for _, _, fields, key in _health_rows(body):
            if _truthy(fields.get("g3", "")):
                g3_places.add(key)
        pending: CheckResult | None = None
        sales_deadline = max(1, int(day_limit))
        g3_deadline = 3
        ceiling = max(sales_deadline, g3_deadline, int(until_day))
        for line_no, day, fields in _event_hits(body, "marketing.started"):
            place = f"{fields.get('street', '')} {fields.get('number', '')}".strip()
            if not place:
                continue
            has_sales = place in sales_places
            has_g3 = place in g3_places
            if has_sales and has_g3:
                continue
            sales_open = (not has_sales) and finished < sales_deadline
            g3_open = (not has_g3) and finished < g3_deadline
            if (sales_open or g3_open) and finished < ceiling:
                waiting = []
                if not has_sales:
                    waiting.append("sales")
                if not has_g3:
                    waiting.append("g3")
                pending = CheckResult(
                    check_id,
                    "pending",
                    day,
                    f"place={place} waiting_for={'+'.join(waiting)}",
                    line_no,
                )
                continue
            return CheckResult(check_id, "miss", day, f"place={place}", line_no)
        return pending

    if kind == "alarm_pricing_hired":
        hits = _event_hits(body, "pricing.hired")
        if hits:
            return CheckResult(check_id, "miss", _first_day(hits), "event=pricing.hired", hits[0][0])
        return None

    if kind == "alarm_g3_selling_mismatch":
        if finished < 3:
            return None
        rows = [(day, fields, key) for _, day, fields, key in _health_rows(body)]
        places = []
        for _, _, key in rows:
            if key and key not in places:
                places.append(key)
        for place in places:
            match = _consecutive_mismatch(rows, place)
            if match is not None:
                return CheckResult(
                    check_id,
                    "miss",
                    finished,
                    _health_detail(match, place),
                )
        return None

    if kind == "alarm_g3_stall_early":
        for line_no, day, fields in _event_hits(body, "stall.remedy"):
            if fields.get("gate", "") == "g3":
                return CheckResult(check_id, "miss", day, "gate=g3", line_no)
        return None

    if kind == "alarm_g3_regression":
        seen_true: dict[str, int] = {}
        false_days: dict[str, list[int]] = {}
        for _, day, fields, key in _health_rows(body):
            if not key or day <= 0:
                continue
            if _truthy(fields.get("g3", "")):
                seen_true[key] = day
                false_days[key] = []
                continue
            if key in seen_true and day > seen_true[key]:
                false_days.setdefault(key, []).append(day)
                days = sorted(set(false_days[key]))
                for index in range(1, len(days)):
                    if days[index] == days[index - 1] + 1:
                        return CheckResult(check_id, "miss", day, f"place={key}")
        return None

    if kind == "alarm_silent_noop":
        for line_no, line in _iter_lines(body):
            if "SILENT_NOOP" in line:
                fields = _fields(line)
                return CheckResult(check_id, "miss", _day(fields), "event=SILENT_NOOP", line_no)
        return None

    if kind == "alarm_bare_open":
        for line_no, day, fields in _event_hits(body, "breaker.tripped"):
            if fields.get("slug", "") == "bare-open":
                return CheckResult(check_id, "miss", day, "slug=bare-open", line_no)
        return None

    return None


def regress_log(
    text: str,
    day_limit: int = 6,
    expect_version: str | None = None,
    require_boot: bool = False,
    until_day: int = 40,
    matrix: dict | None = None,
    strict_nocheats: bool = False,
    stop_at: str = "regress",
    allow_known_crash=None,
) -> RegressResult:
    matrix = matrix or load_matrix()
    if require_boot and "mod.loaded " not in (text or ""):
        result = RegressResult("pending", "waiting_for_boot")
        result.lines = [format_regress(result)]
        return result

    body = soak.session_from_last_boot(text) if (require_boot or text) else (text or "")
    finished = finished_day(body)
    walked = walk.walk_log(
        text,
        day_limit=day_limit,
        expect_version=expect_version,
        require_boot=require_boot,
        until_day=until_day,
        strict_nocheats=strict_nocheats,
    )
    version = walked.version or soak.parse_log(body).version
    starter = _starter_place(body)
    store2 = ""
    for _, _, key in _layout_stores(body):
        if key and key != starter:
            store2 = key
            break
    checks: list[CheckResult] = []
    done: dict[str, CheckResult] = {}
    allowed = _known_crashes(allow_known_crash)
    stop_key = stop_at or "regress"
    pass_reason = "g3" if stop_key in ("g3", "g3_staffed") else (
        "store1_ready" if stop_key == "store1_ready" else "regress"
    )

    for spec in _checks_for_stop(matrix, stop_key):
        scored = _score_check(
            spec, body, version, until_day, walked, done, finished, starter, store2
        )
        checks.append(scored)
        done[scored.id] = scored

    alarm_hits: list[CheckResult] = []
    waived: list[CheckResult] = []
    for spec in matrix.get("alarms", []):
        hit = _score_alarm(
            spec,
            body,
            version,
            strict_nocheats=strict_nocheats,
            finished=finished,
            allow_known_crash=allowed,
            day_limit=day_limit,
            until_day=until_day,
        )
        if hit is None:
            continue
        checks.append(hit)
        if hit.status == "waived":
            waived.append(hit)
        elif hit.status == "miss":
            alarm_hits.append(hit)

    lines = [format_check(check) for check in checks]

    def finish(status: str, reason: str, day: int | None = None) -> RegressResult:
        day_v = finished if day is None else day
        result = RegressResult(
            status,
            reason,
            day_v,
            walked.sales,
            version,
            checks,
            lines + [format_regress(RegressResult(status, reason, day_v, walked.sales, version))],
        )
        return result

    soft_walk_fails = {
        "missing_store",
        "missing_hq",
        "missing_hr1",
        "missing_hr2",
        "missing_headhunter",
        "missing_hr_insured",
        "no_sales",
        "hire_no_sales",
        # Walk flags stuck; regress reports the matrix alarm id instead.
        "stuck",
        # Walk flags any crash.caught; regress still owns the known-crash waive.
        "alarm_crash",
    }
    if stop_key in ("g3", "g3_staffed", "store1_ready"):
        soft_walk_fails.update({"autopilot_absent"})
    if walked.status == "fail" and walked.reason not in soft_walk_fails:
        if stop_key == "regress" or walked.reason not in ("missing_store", "missing_hq", "missing_hr1", "missing_hr2", "missing_headhunter"):
            if not (
                stop_key in ("g3", "g3_staffed", "store1_ready")
                and walked.reason in ("no_sales", "hire_no_sales", "missing_store", "missing_hq", "missing_hr1", "missing_hr2", "missing_headhunter")
            ):
                return finish("fail", walked.reason, finished)

    if alarm_hits:
        return finish("fail", alarm_hits[0].id, alarm_hits[0].day)

    required_pending = [c for c in checks if c.status == "pending"]
    required_miss = [c for c in checks if c.status == "miss"]

    if required_miss:
        miss = required_miss[0]
        reason = miss.detail if miss.detail.startswith("order_") else miss.id
        return finish("fail", reason, miss.day or finished)

    if stop_key in ("g3", "g3_staffed") and finished >= 3:
        g3 = done.get("g3_staffed")
        if g3 is None or g3.status != "hit":
            return finish("fail", "g3_staffed", finished)

    if required_pending:
        reason = f"waiting_for_{required_pending[0].id}"
        return finish("pending", reason, finished)

    return finish("pass", pass_reason, finished)
