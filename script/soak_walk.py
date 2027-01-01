"""Walk ceo.log with the live game through the latest shipped ladder step.

The day-6 sales gate stays. After sales, the walker prints each store open,
HQ rent, first HR hire, second HR hire, Headhunter with unboundHr=0, a workstation demand buy, hospital insurance, paid survival, the office diploma, and a profitable Law Firm, then stops on PASS or FAIL.
Pricing Manager lines are recorded when present but are not a ladder wait
(10.5-cash.1c: UseNativePricingManager = false). A continue boot with sales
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
TickWarnMs = 1000.0
TickFailMs = 2500.0
TickFailMsTwoPart = 1011.41
GymFloorEasy = 12.0
GymFloorHard = 18.0
RetailNamedDays = 3
RetailForecastDays = 3
RetailConnectDays = 7
RetailG2Days = 3
SafeDistricts = {
    "ba:neighborhood_lowermanhattan",
    "lower manhattan",
    "ba:neighborhood_industrycity",
    "industry city",
    "ba:neighborhood_thehamptons",
    "the hamptons",
}
MarketingHolds = {"capacity", "cliff", "cover", "supply_runway"}


def _load_judge():
    here = Path(__file__).resolve().parent
    sibling = here / "soak_judge.py"
    path = sibling if sibling.is_file() else (REPO / "script" / "soak_judge.py")
    spec = importlib.util.spec_from_file_location("soak_judge", path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["soak_judge"] = module
    spec.loader.exec_module(module)
    return module


soak = _load_judge()


def load_hub_monitor():
    here = Path(__file__).resolve().parent
    sibling = here / "hub_monitor.py"
    path = sibling if sibling.is_file() else (REPO / "script" / "hub_monitor.py")
    spec = importlib.util.spec_from_file_location("hub_monitor", path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules["hub_monitor"] = module
    spec.loader.exec_module(module)
    return module


def load_sidecar():
    path = Path(__file__).resolve().parent / "sidecar.py"
    if not path.is_file():
        return None
    spec = importlib.util.spec_from_file_location("sidecar", path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    return module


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


def _num(fields: dict[str, str], key: str) -> float:
    raw = fields.get(key, "")
    try:
        return float(raw)
    except (TypeError, ValueError):
        return 0.0


def _place(fields: dict[str, str], line: str = "") -> str:
    street = fields.get("street", "")
    number = fields.get("number", "")
    if street and number:
        return f"{street} {number}".strip()
    match = re.search(r"\bplace=(\S+)\s+(\S+)", line or "")
    if match:
        return f"{match.group(1)} {match.group(2)}".strip()
    return (fields.get("place", "") or "").strip()


def _store_place(line: str) -> str:
    match = re.search(r"\bstore=(\S+)\s+(\S+)", line or "")
    if match:
        return f"{match.group(1)} {match.group(2)}".strip()
    return ""


def _safe_district(neighborhood: str) -> bool:
    return (neighborhood or "").strip().lower() in SafeDistricts


def _hours_span(raw: str) -> int:
    if "-" not in (raw or ""):
        return 0
    start, end = raw.split("-", 1)
    try:
        return max(0, int(float(end)) - int(float(start)))
    except (TypeError, ValueError):
        return 0


def scan_alarms(
    body: str,
    strict_nocheats: bool = False,
    from_checkpoint: bool = False,
) -> tuple[str, list[str]]:
    last_day = 0
    crash = False
    stuck = False
    cheat_event = ""
    overtime = False
    unstaffed_mkt = False
    underpriced = False
    repay_noop = False
    contested = False
    tick_fail = False
    selling_no_mkt = False
    wrong_stop = False
    g5_hold = False
    empty_slots = False
    drink_dry = False
    health_fail = False
    supplied = False
    hub_rent_day = 0
    hub_filled = False
    clock_day = 0
    empty_count = 0
    warns: list[str] = []
    version = ""
    load_day = 0

    gyms: set[str] = set()
    districts: dict[str, str] = {}
    health: dict[str, dict[str, str]] = {}
    holds: dict[str, str] = {}
    started: set[str] = set()
    last_spend: dict[str, dict[str, str]] = {}
    trading: dict[str, set[str]] = {}
    repay_days: list[int] = []
    loan = 0.0
    repaid = False
    unlock_day = 0
    unlock_place = ""
    later_rent_after_unlock = False
    hard = False
    marketing_era = False

    for raw in (body or "").splitlines():
        line = raw.strip()
        if not line:
            continue
        fields = _fields(line)
        day = _day(fields)
        if day:
            last_day = day
        if day and not line.startswith("routes.written "):
            clock_day = day
        place = _place(fields, line)

        if line.startswith("mod.loaded "):
            version = fields.get("version", version)
        if line.startswith("run.manifest "):
            try:
                load_day = int(float(fields.get("loadDay", "0") or 0))
            except (TypeError, ValueError):
                load_day = 0
        if line.startswith("crash.caught "):
            crash = True
        if strict_nocheats and not cheat_event:
            if line.startswith("needs.held "):
                cheat_event = "needs.held"
            elif line.startswith("staff.held "):
                cheat_event = "staff.held"
        if line.startswith("autopilot.paused ") and fields.get("reason") == "stuck":
            stuck = True
        if fields.get("difficulty", "").lower() == "hard" or fields.get("hard") == "true":
            hard = True

        if line.startswith("layout.loaded "):
            if "gym" in (fields.get("type", "") or "").lower():
                gyms.add(place)
            neighborhood = fields.get("neighborhood", "")
            if place and neighborhood:
                districts[place] = neighborhood

        if line.startswith("store.health "):
            health[place] = fields
            row = fields
            customers = _num(row, "customers")
            revenue = _num(row, "revenue")
            if (
                place in gyms
                and row.get("g1") == "true"
                and customers > 0
                and revenue / customers < (GymFloorHard if hard else GymFloorEasy)
            ):
                underpriced = True
            if (
                unlock_day
                and (not unlock_place or place == unlock_place)
                and row.get("g1") == "true"
                and row.get("g2") == "true"
                and row.get("g3") == "true"
                and row.get("g4") == "true"
                and row.get("g5") == "false"
            ):
                g5_hold = True

        if line.startswith("schedule.applied "):
            weekly = _num(fields, "maxWeeklyHrs")
            overtime_count = _num(fields, "overtimeCount")
            span = _hours_span(fields.get("hours", ""))
            archetype = fields.get("archetype", "")
            staffed_gym = (
                "gym" in (fields.get("type", "") or "").lower()
                and archetype
                and archetype != "UnstaffedAlwaysOpen"
            )
            if weekly > 49 or overtime_count > 0 or (staffed_gym and span > 14):
                overtime = True

        if line.startswith("retail.cashiers ") and _num(fields, "weekly") > 49:
            overtime = True

        if line.startswith("shift.planned "):
            span = int(_num(fields, "to") - _num(fields, "from"))
            if span > 49:
                overtime = True

        if line.startswith("warehouse.supplied "):
            supplied = True
        if supplied and line.startswith("warehouse.rented "):
            size = (fields.get("size", "") or "").upper()
            if size.startswith("H"):
                hub_rent_day = day or hub_rent_day
                hub_filled = False
        if hub_rent_day and line.startswith("slot.filled "):
            hub_filled = True
        if supplied and line.startswith("audit.summary ") and _num(fields, "emptySlots") > 0:
            empty_slots = True
            empty_count = int(_num(fields, "emptySlots"))
        if supplied and line.startswith("health.check "):
            empty_count = int(_num(fields, "emptySlots"))
            empty_slots = (
                fields.get("reason") == "empty_slots" or empty_count > 0
            )
            if fields.get("reason") == "drink_dry" or _num(fields, "drinkDry") > 0:
                drink_dry = True
            if fields.get("status") == "fail" and fields.get("reason") != "empty_slots":
                health_fail = True
            elif fields.get("status") == "pass":
                health_fail = False
        if supplied and line.startswith("goods.missed ") and (
            "energydrink" in (fields.get("item", "") or "")
            or "sodacan" in (fields.get("item", "") or "")
        ) and _num(fields, "after") <= 0:
            drink_dry = True

        if line.startswith("spend.store "):
            sales = _num(fields, "sales")
            marketing = _num(fields, "marketing")
            last_spend[place] = fields
            if sales == 0 and marketing > 0:
                unstaffed_mkt = True
            if sales > 0 and place:
                hood = districts.get(place, "")
                if hood:
                    trading.setdefault(hood, set()).add(place)

        if line.startswith("marketing.held "):
            marketing_era = True
            holds[place] = fields.get("reason", "")
        if line.startswith("marketing.started "):
            marketing_era = True
            started.add(place)
            holds.pop(place, None)
        if line.startswith("marketing.stopped "):
            if place not in started and (not from_checkpoint or started):
                wrong_stop = True
            started.discard(place)

        if line.startswith("cost.read "):
            loan = _num(fields, "loan")
        if line.startswith("playbook.shown ") and (fields.get("detail", "") or "").startswith("repay"):
            if last_day and (not repay_days or repay_days[-1] != last_day):
                repay_days.append(last_day)
        if line.startswith("loan.repaid "):
            repaid = True
            loan = 0.0

        if line.startswith("roi.unlocked "):
            unlock_day = day or last_day
            unlock_place = place
            later_rent_after_unlock = False
            g5_hold = False
        if line.startswith("building.rented ") and unlock_day and (day or last_day) >= unlock_day:
            later_rent_after_unlock = True
            g5_hold = False

        if line.startswith("perf.summary "):
            top_max = _num(fields, "topMaxMs")
            scan_n = fields.get("scanN", "0")
            top = fields.get("top", "")
            perf_day = day or last_day
            two_part = soak.two_part_gate(version) if hasattr(soak, "two_part_gate") else False
            fail_ms = TickFailMsTwoPart if two_part else TickFailMs
            skip_tick_fail = two_part and perf_day <= (load_day or 1)
            if top_max > fail_ms and not skip_tick_fail:
                tick_fail = True
            elif top_max > TickWarnMs:
                warns.append(
                    f"soak.walk warn=tick day={perf_day} top={top} "
                    f"topMaxMs={fields.get('topMaxMs', top_max)} scanN={scan_n}"
                )

    if len(repay_days) >= 2 and repay_days[-1] == repay_days[-2] + 1 and loan > 0 and not repaid:
        repay_noop = True

    for hood, places in trading.items():
        if not _safe_district(hood) and len(places) > 2:
            contested = True

    if g5_hold and (later_rent_after_unlock or last_day <= unlock_day + 1):
        g5_hold = False

    if marketing_era:
        for place, spend in last_spend.items():
            sales = _num(spend, "sales")
            marketing = _num(spend, "marketing")
            row = health.get(place, {})
            hold = holds.get(place, "")
            if (
                sales > 0
                and marketing == 0
                and row.get("g1") == "true"
                and row.get("g3") == "true"
                and place not in started
                and hold not in MarketingHolds
            ):
                selling_no_mkt = True

    ordered = (
        (crash, "alarm_crash"),
        (bool(cheat_event), "alarm_cheat_holds"),
        (stuck, "stuck"),
        (overtime, "alarm_overtime"),
        (unstaffed_mkt, "alarm_unstaffed_mkt"),
        (underpriced, "alarm_underpriced"),
        (repay_noop, "alarm_repay_noop"),
        (contested, "alarm_contested"),
        (tick_fail, "alarm_tick"),
        (selling_no_mkt, "alarm_selling_no_mkt"),
        (wrong_stop, "alarm_wrong_store_stop"),
        (g5_hold, "alarm_g5_hold"),
        (
            empty_slots
            and not (
                hub_rent_day
                and not hub_filled
                and empty_count <= 1
                and clock_day <= hub_rent_day + 5
            ),
            "alarm_empty_slots",
        ),
        (drink_dry, "alarm_drink_dry"),
        (health_fail, "alarm_health"),
    )
    for hit, reason in ordered:
        if hit:
            return reason, warns
    return "", warns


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


def _sales_judgment(
    text: str,
    day_limit: int,
    expect_version: str | None,
    require_boot: bool,
    from_checkpoint: bool = False,
):
    judged = soak.judge_log(
        text,
        day_limit=day_limit,
        expect_version=expect_version,
        require_boot=require_boot,
        from_checkpoint=from_checkpoint,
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


def _monday(day: int) -> int:
    # Game day 1 is a Monday.
    return day - (day - 1) % 7


def _finite(fields: dict[str, str], key: str) -> float | None:
    try:
        value = float(fields[key])
    except (KeyError, ValueError):
        return None
    return value if value == value and abs(value) != float("inf") else None


def _clip_proven(fields: dict[str, str]) -> bool:
    avail, need, reserve = (_finite(fields, key) for key in ("avail", "need", "reserve"))
    if avail is None or need is None or reserve is None or need <= 0 or reserve < 0:
        return False
    if fields.get("rawCapBy") != "cash_reserve":
        return True
    total = _finite(fields, "needTotal") if "needTotal" in fields else need
    return total is not None and total > avail


def score_raw_cap(body: str) -> tuple[str, str, int, list[str]]:
    """10.6a.4d hold. Returns (status, reason, day, warnings).

    Cash stays at or above reserve every day. Raw stock is required after each
    Monday delivery and on Tuesday. A Wednesday-Sunday stockout is excused only
    when that week's final buy was clipped by cash_reserve with evidence.
    """
    stocked: set[int] = set()
    dry: set[int] = set()
    read: set[int] = set()
    audited: set[int] = set()
    final_cap: dict[int, str] = {}
    clips: dict[tuple[int, str], dict[str, str]] = {}
    stalls: list[int] = []
    first_stock = staffed = produced = finished = 0
    last_units = last_units_day = 0

    for raw in (body or "").splitlines():
        line = raw.strip()
        if not line.startswith(("factory.", "audit.summary ", "day.rolled ")):
            continue
        fields = _fields(line)
        day = _day(fields)
        if day <= 0:
            continue
        due = int(_num(fields, "due"))
        cap = fields.get("rawCapBy", "")
        if line.startswith("day.rolled "):
            finished = max(finished, day - 1)
        elif line.startswith("audit.summary "):
            if fields.get("cashBelowReserve") == "1":
                return "fail", "cash_below_reserve", day, []
            if fields.get("cashBelowReserve") == "0":
                audited.add(day)
        elif line.startswith("factory.staffed "):
            staffed = staffed or day
        elif line.startswith("factory.produced "):
            units = int(_num(fields, "units"))
            if produced and (units <= 0 or (day > last_units_day and units <= last_units)):
                stalls.append(day)
            if units > 0:
                produced = produced or day
                last_units, last_units_day = units, day
        elif line.startswith("factory.raw.capped "):
            if not _clip_proven(fields):
                return "fail", "factory_raw_evidence", day, []
            clips[(due, cap)] = fields
        elif line.startswith("factory.raw.ordered "):
            if due:
                final_cap[due] = cap
            if due == day:
                continue  # Monday before the 08:00 delivery.
            read.add(day)
            if _num(fields, "gemsOnHand") > 0 and _num(fields, "bandsOnHand") > 0:
                stocked.add(day)
                first_stock = first_stock or day
            else:
                dry.add(day)

    def excuse(day: int) -> dict[str, str] | None:
        monday = _monday(day)
        if final_cap.get(monday) != "cash_reserve":
            return None
        return clips.get((monday, "cash_reserve"))

    for due in sorted(final_cap):
        cap = final_cap[due]
        if due <= finished and cap != "none" and (due, cap) not in clips:
            return "fail", "factory_raw_evidence", due, []

    if not first_stock:
        return "pending", "waiting_for_factory_raw_cap", 0, []

    verdict = 0
    if staffed and produced:
        verdict = _monday(max(first_stock, staffed, produced)) + 8
    last = min(finished, verdict) if verdict else finished
    warns: list[str] = []
    starved_weeks: set[int] = set()
    for day in range(first_stock, last + 1):
        if day not in audited:
            return "fail", "missing_cash_audit", day, warns
        if (day - 1) % 7 < 2 or day not in read:
            if day not in stocked:
                return "fail", "factory_raw_hold", day, warns
            continue
        if day not in dry:
            continue
        clip = excuse(day)
        if clip is None:
            if day not in stocked:
                return "fail", "factory_raw_hold", day, warns
            continue
        starved_weeks.add(_monday(day))
        running = bool(staffed) and staffed <= day
        warns.append(
            f"soak.walk warn=factory_raw_starved day={day} buyDay={_monday(day)} rawCapBy=cash_reserve "
            f"avail={clip['avail']} need={clip.get('needTotal', clip['need'])} reserve={clip['reserve']} "
            f"staffed={'true' if running else 'false'} "
            f"followup={'doctrine01_loan_review' if running else 'none'}"
        )

    for day in stalls:
        # A stall read at the start of `day` describes the day before.
        # factory.produced is written before day.rolled, so wait until that day is scored.
        if day - 1 > last:
            continue
        if _monday(day - 1) not in starved_weeks:
            return "fail", "factory_produce_hold", day, warns

    if verdict and last >= verdict - 1 and verdict in audited and verdict in stocked:
        return "pass", "factory_raw_cap", verdict, warns
    return "pending", "waiting_for_factory_raw_cap", 0, warns


def walk_log(
    text: str,
    day_limit: int = 6,
    expect_version: str | None = None,
    require_boot: bool = False,
    until_day: int = UntilDay,
    strict_nocheats: bool = False,
    from_checkpoint: str = "",
    until_reason: str = "",
) -> WalkResult:
    if require_boot and "mod.loaded " not in (text or ""):
        result = WalkResult("pending", "waiting_for_boot")
        result.lines = [format_walk(result)]
        return result

    body = soak.session_from_last_boot(text) if (require_boot or text) else text
    parsed = soak.parse_log(body)
    version = parsed.version
    judged = _sales_judgment(
        text,
        day_limit,
        expect_version,
        require_boot,
        from_checkpoint=bool(from_checkpoint),
    )
    alarm_reason, tick_warns = scan_alarms(
        body,
        strict_nocheats=strict_nocheats,
        from_checkpoint=bool(from_checkpoint),
    )

    steps: list[WalkStep] = []
    stores_after_start: list[WalkStep] = []
    hq_day = 0
    hr_ids: list[str] = []
    hunt_ids: list[str] = []
    hunt_day = 0
    hunt_bound = False
    desk_placed = False
    desk_asked = False
    desk_met = False
    desk_unmet = False
    desk_placed_keys: set[tuple[str, str]] = set()
    desk_day = 0
    insured = False
    survived = False
    insured_day = 0
    office_diploma = False
    office_day = 0
    law_places: set[str] = set()
    office_profitable = False
    warehouse_rented = from_checkpoint == "cp_04_wh_retail"
    warehouse_h_series = False
    factory_diploma = False
    factory_rented = False
    factory_h_series = False
    factory_fitted = False
    factory_wrong_design = False
    factory_short_stamp = False
    factory_stamp_cash = False
    jewelry_raw_bound = False
    factory_staffed = False
    factory_short_cover = False
    factory_produced = False
    factory_bound = False
    factory_hub = False
    factory_live = False
    factory_live_hub = 0
    factory_live_shelf = 0
    factory_live_day = 0
    factory_zero_produced = False
    factory_raw_sized = False
    factory_raw_stocked = False
    factory_raw_stale = False
    factory_raw_overcash = False
    factory_day = 0
    factory_fit_day = 0
    factory_staff_day = 0
    factory_produce_day = 0
    factory_raw_day = 0
    flagship_sales_hold = False
    flagship_sales_hold_day = 0
    warehouse_fitted = False
    warehouse_short_pallets = False
    slot_filled = False
    driver_seated = False
    pa_seated = False
    importer_bound = False
    pa_ready = False
    pa_missed = False
    lm_seated = False
    warehouse_bound = False
    lm_ready = False
    lm_missed = False
    import_delivered = False
    store_connected = False
    store_dropped = False
    warehouse_supplied = False
    hub_typed_rented = False
    hub_typed_fitted = False
    hub_typed_connected = False
    hub_typed_day = 0
    retail_rented = False
    retail_fitted = False
    retail_street = ""
    retail_number = ""
    retail_fit_day = 0
    retail_named = False
    retail_named_day = 0
    pending_retail_names: list[tuple[str, str, int]] = []
    retail_forecast = False
    retail_forecast_day = 0
    retail_connected = False
    retail_connected_day = 0
    retail_g2 = False
    jewelry_street = ""
    jewelry_number = ""
    jewelry_g2 = False
    jewelry_g2_day = 0
    retail_short = False
    retail_stamp_cash = False
    retail_inside_load = False
    retail_guarded = False
    retail_guard_short = False
    retail_day = 0
    hold_fail = ""
    hold_fail_day = 0
    guard_ok_days: dict[tuple[str, str], set[int]] = {}
    produce_hold_day = 0
    produce_hold_units = 0
    raw_stock_day = 0
    raw_stocked_days: set[int] = set()
    cp04_saved = False
    cp04_day = 0
    restock_held = False
    warehouse_day = 0
    warehouse_fit_day = 0
    slot_fill_day = 0
    driver_seat_day = 0
    pa_seat_day = 0
    importer_bound_day = 0
    lm_seat_day = 0
    warehouse_bound_day = 0
    import_delivered_day = 0
    store_connected_day = 0
    warehouse_supplied_day = 0
    unbound_hr: int | None = None
    unbound_day = 0
    pricing_ids: list[str] = []
    pricing_districts: dict[str, str] = {}
    pricing_before_hr = False
    duplicate_district = False
    stuck = False
    clock_day = 0
    finished_day = 0
    first_clock_day = 0
    loan_taken = False
    loan_taken_day = 0
    capex_denied_day = 0
    capex_retry_day = 0
    cashier_cover_seen = False
    cashier_covered = False
    cashier_ready_day = 0
    cashier_holds: list[WalkStep] = []
    want_raw_cap = until_reason == "factory_raw_cap"

    def _cashier_hold(reason: str, on_day: int) -> None:
        if not any(step.name == reason and step.day == on_day for step in cashier_holds):
            cashier_holds.append(WalkStep(reason, "fail", on_day))

    for raw in (body or "").splitlines():
        line = raw.strip()
        if not line:
            continue
        fields = _fields(line)
        day = _day(fields)
        if day and not line.startswith("routes.written ") and day > clock_day:
            clock_day = day
        if day and first_clock_day == 0 and not line.startswith("routes.written "):
            first_clock_day = day
        if line.startswith("retail.cashiers "):
            cashier_covered = fields.get("cover") == "8-22" and _num(fields, "shifts") >= 2
            cashier_cover_seen = cashier_cover_seen or cashier_covered
            scaled = _num(fields, "registers") >= 2 or _num(fields, "wanted") == 1
            if cashier_covered and scaled and not cashier_ready_day:
                cashier_ready_day = day
                if until_reason == "flagship_cashiers":
                    steps.append(WalkStep(
                        "flagship_cashiers",
                        "pass",
                        day,
                        f"cover=8-22 registers={fields.get('registers', '')} verdict_day={day + 7}",
                    ))
            continue
        if cashier_ready_day and day > cashier_ready_day:
            if line.startswith("retail.open ") and _num(fields, "totalBags") <= 0:
                _cashier_hold("flagship_bags_hold", day)
            if line.startswith("health.check ") and fields.get("reason") == "marketing_miss":
                _cashier_hold("flagship_marketing_hold", day)
        if line.startswith("day.rolled ") and day:
            if cashier_cover_seen and not cashier_covered:
                _cashier_hold("flagship_cover_hold", day - 1)
            finished_day = day
            if raw_stock_day and day > raw_stock_day and day not in raw_stocked_days and not hold_fail and not want_raw_cap:
                hold_fail = "factory_raw_hold"
                hold_fail_day = day
            if retail_guarded and not hold_fail:
                missing_guard = any(day not in days for days in guard_ok_days.values())
                if missing_guard or not guard_ok_days:
                    hold_fail = "retail_guard_hold"
                    hold_fail_day = day
        if line.startswith("spend.store "):
            kind = fields.get("kind", "") or ""
            sales = 0.0
            try:
                sales = float(fields.get("sales", "") or 0)
            except (TypeError, ValueError):
                sales = 0.0
            if kind == "retail" and sales <= 0:
                _cashier_hold("flagship_sales_hold", day)
            if kind == "retail" and sales <= 0 and not flagship_sales_hold:
                flagship_sales_hold = True
                flagship_sales_hold_day = day
            if kind == "retail" and sales <= 0 and not hold_fail:
                hold_fail = "flagship_sales_hold"
                hold_fail_day = day
            continue
        if line.startswith("loan.taken "):
            loan_taken = True
            loan_taken_day = day or loan_taken_day
            steps.append(WalkStep("loan_taken", "pass", day, "loan.taken"))
            continue
        if line.startswith("capex.held "):
            tier_raw = fields.get("tier", "")
            reason = fields.get("reason", "") or ""
            try:
                tier = int(float(tier_raw))
            except (TypeError, ValueError):
                tier = 0
            if tier in (1, 2, 3) and reason == "loan_denied":
                if capex_denied_day == 0:
                    capex_denied_day = day
                elif day > capex_denied_day:
                    capex_retry_day = day
            steps.append(
                WalkStep(
                    "capex_held",
                    "pass",
                    day,
                    f"tier={tier_raw} reason={reason}",
                )
            )
            continue

        if line.startswith("factory.rented "):
            size = (fields.get("size", "") or "").upper()
            bays_raw = fields.get("bays", "")
            try:
                bays = int(float(bays_raw))
            except (TypeError, ValueError):
                bays = 0
            factory_day = day or factory_day
            rejected = size.startswith("H") or bays < 2 or not (
                size.startswith("I") or size.startswith("P") or size.startswith("Q")
            )
            if rejected:
                factory_h_series = True
            else:
                factory_rented = True
            steps.append(
                WalkStep(
                    "factory",
                    "fail" if rejected else "pass",
                    day,
                    f"size={size} bays={bays}",
                )
            )
            continue

        if line.startswith("factory.fitted "):
            size = (fields.get("size", "") or "").upper()
            design = fields.get("design", "") or ""
            pallets_raw = fields.get("pallets", "")
            jewelry_raw = fields.get("jewelry", "")
            recipe = fields.get("recipe", "") or ""
            try:
                pallets = int(float(pallets_raw))
            except (TypeError, ValueError):
                pallets = 0
            try:
                jewelry = int(float(jewelry_raw))
            except (TypeError, ValueError):
                jewelry = 0
            pallet_floor = (
                24 if size == "I1"
                else 13 if size == "I2"
                else 23 if size == "I3"
                else 24 if size == "P1"
                else 16 if size == "P2"
                else 17 if size == "P3"
                else 26 if size == "Q1"
                else 13 if size == "Q2"
                else 26 if size == "Q3"
                else 0
            )
            jewelry_floor = 1 if pallet_floor > 0 else 0
            factory_fit_day = day or factory_fit_day
            wrong = design != "ElectronicsFactory" or recipe != "RioodCXVJ0uweKLPcaRqCg=="
            short = (
                pallet_floor <= 0
                or jewelry_floor <= 0
                or pallets < pallet_floor
                or jewelry < jewelry_floor
            )
            if wrong:
                factory_wrong_design = True
            elif short:
                factory_short_stamp = True
            else:
                factory_fitted = True
            steps.append(
                WalkStep(
                    "factory_fit",
                    "fail" if wrong or short else "pass",
                    day,
                    f"size={size} design={design} pallets={pallets} jewelry={jewelry}",
                )
            )
            continue

        if line.startswith("factory.fit.missed "):
            reason = fields.get("reason", "") or ""
            factory_fit_day = day or factory_fit_day
            if reason == "cash":
                factory_stamp_cash = True
            steps.append(
                WalkStep(
                    "factory_fit",
                    "fail",
                    day,
                    f"reason={reason}",
                )
            )
            continue

        if line.startswith("warehouse.rented "):
            size = (fields.get("size", "") or "").upper()
            bays_raw = fields.get("bays", "")
            try:
                bays = int(float(bays_raw))
            except (TypeError, ValueError):
                bays = 0
            warehouse_day = day or warehouse_day
            typed_hub = size.startswith("H") or bays < 2
            if typed_hub and not warehouse_rented:
                warehouse_h_series = True
            elif typed_hub and warehouse_rented:
                hub_typed_rented = True
                hub_typed_day = day or hub_typed_day
            else:
                warehouse_rented = True
            steps.append(
                WalkStep(
                    "warehouse",
                    "fail" if (typed_hub and not warehouse_rented) else "pass",
                    day,
                    f"size={size} bays={bays}",
                )
            )
            continue

        if line.startswith("retail.rented "):
            size = (fields.get("size", "") or "").upper()
            store_type = fields.get("type", "") or ""
            retail_day = day or retail_day
            if size == "M1" and store_type == "ba:businesstype_clothingstore":
                retail_rented = True
                retail_street = fields.get("street", "") or ""
                retail_number = fields.get("number", "") or ""
                if not retail_named:
                    for pending_street, pending_number, pending_day in pending_retail_names:
                        if (
                            pending_street == retail_street
                            and pending_number == retail_number
                        ):
                            retail_named = True
                            retail_named_day = pending_day or retail_named_day
                            steps.append(
                                WalkStep(
                                    "retail_named",
                                    "pass",
                                    pending_day or day,
                                    f"street={retail_street} number={retail_number}",
                                )
                            )
                            break
            elif store_type == "ba:businesstype_jewelrystore":
                jewelry_street = fields.get("street", "") or ""
                jewelry_number = fields.get("number", "") or ""
            else:
                retail_short = True
            steps.append(
                WalkStep(
                    "retail",
                    "fail" if size != "M1" else "pass",
                    day,
                    f"size={size} type={store_type}",
                )
            )
            continue

        if line.startswith("retail.missed "):
            if retail_rented and not retail_fitted and (fields.get("reason", "") or "") == "cash":
                retail_stamp_cash = True
            continue

        if line.startswith("layout.missed "):
            store_type = fields.get("type", "") or ""
            call = fields.get("call", "") or ""
            if (
                store_type == "ba:businesstype_clothingstore"
                and "LoadBusinessLayoutSet" in call
            ):
                retail_inside_load = True
            continue

        if line.startswith("retail.fitted "):
            size = (fields.get("size", "") or "").upper()
            design = fields.get("design", "") or ""
            storage_raw = fields.get("storage", "")
            interior_raw = fields.get("interior", "")
            try:
                storage = int(float(storage_raw))
            except (TypeError, ValueError):
                storage = 0
            try:
                interior = int(float(interior_raw))
            except (TypeError, ValueError):
                interior = 0
            retail_day = day or retail_day
            short = size != "M1" or design != "Competitive" or storage < 12 or interior < 100
            if short:
                retail_short = True
            else:
                retail_fitted = True
                retail_fit_day = day or retail_fit_day
            steps.append(
                WalkStep(
                    "retail_fit",
                    "fail" if short else "pass",
                    day,
                    f"size={size} design={design} storage={storage} interior={interior}",
                )
            )
            continue

        if line.startswith("store.named "):
            street = fields.get("street", "") or ""
            number = fields.get("number", "") or ""
            if street and number:
                pending_retail_names.append((street, number, day or 0))
            named = (
                retail_street
                and retail_number
                and street == retail_street
                and number == retail_number
            )
            if named:
                retail_named = True
                retail_named_day = day or retail_named_day
                steps.append(
                    WalkStep(
                        "retail_named",
                        "pass",
                        day,
                        f"street={street} number={number}",
                    )
                )
                continue

        if line.startswith("supply.forecast "):
            store = _store_place(line)
            item = fields.get("item", "") or ""
            flagship = f"{retail_street} {retail_number}".strip()
            clothing = item in {
                "ba:itemname_classiccheapfemaleclothing",
                "ba:itemname_classiccheapmaleclothing",
                "ba:itemname_moderncheapfemaleclothing",
                "ba:itemname_moderncheapmaleclothing",
                "ba:itemname_paperbag",
            }
            if retail_street and retail_number and store == flagship and clothing:
                retail_forecast = True
                retail_forecast_day = day or retail_forecast_day
                steps.append(
                    WalkStep(
                        "retail_forecast",
                        "pass",
                        day,
                        f"store={store} item={item}",
                    )
                )

        if line.startswith("retail.guarded "):
            guards_raw = fields.get("guards", "")
            shifts_raw = fields.get("shifts", "")
            skill_raw = fields.get("skill", "")
            store_type = fields.get("type", "") or ""
            try:
                guards = int(float(guards_raw))
            except (TypeError, ValueError):
                guards = 0
            try:
                shifts = int(float(shifts_raw))
            except (TypeError, ValueError):
                shifts = 0
            try:
                skill = int(float(skill_raw))
            except (TypeError, ValueError):
                skill = 0
            retail_day = day or retail_day
            high_value = store_type in {
                "ba:businesstype_clothingstore",
                "ba:businesstype_jewelrystore",
                "ba:businesstype_electronicsstore",
            }
            short = (not high_value) or guards < 2 or shifts < 2 or skill < 100
            store_key = (fields.get("street", "") or "", fields.get("number", "") or "")
            if short:
                retail_guard_short = skill < 100 and guards >= 2 and shifts >= 2 and high_value
                if retail_guarded and not hold_fail:
                    hold_fail = "retail_guard_hold"
                    hold_fail_day = day
            else:
                retail_guarded = True
                retail_guard_short = False
                guard_ok_days.setdefault(store_key, set()).add(day)
            steps.append(
                WalkStep(
                    "retail_guard",
                    "fail" if (not high_value or guards < 1) else "pass",
                    day,
                    f"type={store_type} guards={guards} shifts={shifts} skill={skill}",
                )
            )
            continue

        if line.startswith("checkpoint.saved "):
            name = fields.get("name", "") or ""
            if name == "cp_04_wh_retail":
                cp04_saved = True
                cp04_day = day or cp04_day
                steps.append(WalkStep("cp04", "pass", day, "name=cp_04_wh_retail"))
            continue

        if line.startswith("warehouse.fitted "):
            size = (fields.get("size", "") or "").upper()
            design = fields.get("design", "") or ""
            pallets_raw = fields.get("pallets", "")
            try:
                pallets = int(float(pallets_raw))
            except (TypeError, ValueError):
                pallets = 0
            floor = (
                42 if size == "I1"
                else 39 if size == "I3"
                else 24 if size == "H1"
                else 32 if size == "H2"
                else 40 if size == "H3"
                else 56 if size == "P1"
                else 60 if size == "Q1"
                else 0
            )
            warehouse_fit_day = day or warehouse_fit_day
            short = floor <= 0 or pallets < floor or design != "Industrial"
            if short and not (size.startswith("H") and warehouse_fitted):
                warehouse_short_pallets = True
            elif not short and size.startswith("H"):
                hub_typed_fitted = True
            elif not short:
                warehouse_fitted = True
            steps.append(
                WalkStep(
                    "warehouse_fit",
                    "fail" if short else "pass",
                    day,
                    f"size={size} design={design} pallets={pallets}",
                )
            )
            continue

        if line.startswith("slot.filled "):
            order = fields.get("order", "") or ""
            assign = fields.get("assign", "") or ""
            slot_fill_day = day or slot_fill_day
            live = (
                order == "Buildings.ContractVehicleForSale.Order"
                and assign == "Entities.VehicleSlot.AssignVehicle"
            )
            if live:
                slot_filled = True
            steps.append(
                WalkStep(
                    "slot_fill",
                    "pass" if live else "fail",
                    day,
                    f"order={order} assign={assign}",
                )
            )
            continue

        if line.startswith("pa.missed "):
            reason = fields.get("reason", "") or ""
            pa_missed = reason == "shift=0" or pa_missed
            steps.append(
                WalkStep(
                    "pa_miss",
                    "fail",
                    day,
                    f"reason={reason}",
                )
            )
            continue

        if line.startswith("pa.ready "):
            pa_ready = True
            steps.append(
                WalkStep(
                    "pa_ready",
                    "pass",
                    day,
                    f"bound={fields.get('bound', '')}",
                )
            )
            continue

        if line.startswith("pa.seated "):
            employee = fields.get("employee", "") or ""
            shift = fields.get("shift", "") or ""
            pa_seat_day = day or pa_seat_day
            seated = len(employee) > 0 and shift == "1"
            if seated:
                pa_seated = True
            steps.append(
                WalkStep(
                    "pa_seat",
                    "pass" if seated else "fail",
                    day,
                    f"employee={employee} shift={shift}",
                )
            )
            continue

        if line.startswith("factory.staffed "):
            workers_raw = fields.get("workers", "")
            shifts_raw = fields.get("shifts", "")
            hours = fields.get("hours", "") or ""
            weekly_raw = fields.get("weekly", "")
            bound_raw = fields.get("bound", "")
            target_raw = fields.get("target", "")
            skill = fields.get("skill", "") or ""
            try:
                workers = int(float(workers_raw))
            except (TypeError, ValueError):
                workers = 0
            try:
                shifts = int(float(shifts_raw))
            except (TypeError, ValueError):
                shifts = 0
            try:
                weekly = int(float(weekly_raw))
            except (TypeError, ValueError):
                weekly = 0
            try:
                bound = int(float(bound_raw))
            except (TypeError, ValueError):
                bound = 0
            try:
                target = int(float(target_raw))
            except (TypeError, ValueError):
                target = 0
            factory_staff_day = day or factory_staff_day
            short = (
                workers < 4
                or shifts < 4
                or hours != "0-24"
                or weekly != 42
                or bound < 4
                or target < 100
                or skill != "ba:skill_factoryworker"
            )
            if short:
                factory_short_cover = True
            else:
                factory_staffed = True
            steps.append(
                WalkStep(
                    "factory_staff",
                    "fail" if short else "pass",
                    day,
                    f"workers={workers} shifts={shifts} hours={hours} weekly={weekly} bound={bound} target={target}",
                )
            )
            continue

        if line.startswith("factory.bound "):
            factory_bound = fields.get("isFactory", "") == "true" or "isFactory=true" in line
            steps.append(
                WalkStep(
                    "factory_bound",
                    "pass" if factory_bound else "fail",
                    day,
                    f"isFactory={fields.get('isFactory', '')}",
                )
            )
            continue

        if line.startswith("factory.hub "):
            item = fields.get("item", "") or ""
            factory_hub = item == "ba:itemname_expensivejewelry"
            steps.append(
                WalkStep(
                    "factory_hub",
                    "pass" if factory_hub else "fail",
                    day,
                    f"item={item} hub={fields.get('hub', '')}",
                )
            )
            continue

        if line.startswith("factory.live "):
            try:
                factory_live_hub = int(float(fields.get("hub", "0") or 0))
            except (TypeError, ValueError):
                factory_live_hub = 0
            try:
                factory_live_shelf = int(float(fields.get("shelf", "0") or 0))
            except (TypeError, ValueError):
                factory_live_shelf = 0
            factory_live = factory_live_hub > 0 and factory_live_shelf > 0
            factory_live_day = day or factory_live_day
            steps.append(
                WalkStep(
                    "factory_live",
                    "pass" if factory_live else "fail",
                    day,
                    f"hub={factory_live_hub} shelf={factory_live_shelf}",
                )
            )
            continue

        if line.startswith("factory.produced "):
            units_raw = fields.get("units", "")
            item = fields.get("item", "") or ""
            try:
                units = int(float(units_raw))
            except (TypeError, ValueError):
                units = 0
            factory_produce_day = day or factory_produce_day
            if units > 0 and item == "ba:itemname_expensivejewelry":
                if (
                    factory_produced
                    and day > produce_hold_day
                    and units <= produce_hold_units
                    and not hold_fail
                    and not want_raw_cap
                ):
                    hold_fail = "factory_produce_hold"
                    hold_fail_day = day
                factory_produced = True
                produce_hold_day = day or produce_hold_day
                produce_hold_units = units
            else:
                factory_zero_produced = True
                if factory_produced and not hold_fail and not want_raw_cap:
                    hold_fail = "factory_produce_hold"
                    hold_fail_day = day
            steps.append(
                WalkStep(
                    "factory_produce",
                    "pass" if units > 0 and item == "ba:itemname_expensivejewelry" else "fail",
                    day,
                    f"units={units} item={item}",
                )
            )
            continue

        if line.startswith("factory.raw.ordered "):
            target_raw = fields.get("target", "")
            gems_hand_raw = fields.get("gemsOnHand", "")
            bands_hand_raw = fields.get("bandsOnHand", "")
            gems_amt_raw = fields.get("gemsAmount", "")
            bands_amt_raw = fields.get("bandsAmount", "")
            invoice_raw = fields.get("invoice", "")
            cash_raw = fields.get("cash", "")
            try:
                target = int(float(target_raw))
            except (TypeError, ValueError):
                target = 0
            try:
                gems_hand = int(float(gems_hand_raw))
            except (TypeError, ValueError):
                gems_hand = 0
            try:
                bands_hand = int(float(bands_hand_raw))
            except (TypeError, ValueError):
                bands_hand = 0
            try:
                gems_amt = int(float(gems_amt_raw))
            except (TypeError, ValueError):
                gems_amt = 0
            try:
                bands_amt = int(float(bands_amt_raw))
            except (TypeError, ValueError):
                bands_amt = 0
            try:
                invoice = float(invoice_raw)
            except (TypeError, ValueError):
                invoice = 0.0
            try:
                cash = float(cash_raw)
            except (TypeError, ValueError):
                cash = 0.0
            factory_raw_day = day or factory_raw_day
            stale = target == 2160
            overcash = invoice > cash + 0.01
            sized = target == 5040 and not overcash and (gems_amt > 0 or bands_amt > 0 or gems_hand >= 5040)
            stocked = gems_hand > 0 and bands_hand > 0
            if stale:
                factory_raw_stale = True
            if overcash:
                factory_raw_overcash = True
            if sized:
                factory_raw_sized = True
            if stocked:
                factory_raw_stocked = True
                if not raw_stock_day:
                    raw_stock_day = day
                if day:
                    raw_stocked_days.add(day)
            steps.append(
                WalkStep(
                    "factory_raw",
                    "fail" if stale or overcash else ("pass" if sized else "fail"),
                    day,
                    f"target={target} gemsOnHand={gems_hand} bandsOnHand={bands_hand} gemsAmount={gems_amt} invoice={invoice} cash={cash}",
                )
            )
            continue

        if line.startswith("importer.bound "):
            employee = fields.get("employee", "") or ""
            street = fields.get("street", "") or ""
            number = fields.get("number", "") or ""
            call = fields.get("call", "") or ""
            importer_bound_day = day or importer_bound_day
            bound = (
                len(employee) > 0
                and street == "ba:street_pier"
                and len(number) > 0
                and call == "Entities.ImportPartnership"
            )
            if bound:
                importer_bound = True
            if bound and number == "7":
                jewelry_raw_bound = True
            steps.append(
                WalkStep(
                    "importer_bind",
                    "pass" if bound else "fail",
                    day,
                    f"employee={employee} street={street} number={number}",
                )
            )
            continue

        if line.startswith("lm.missed "):
            reason = fields.get("reason", "") or ""
            lm_missed = reason == "shift=0" or lm_missed
            steps.append(
                WalkStep(
                    "lm_miss",
                    "fail",
                    day,
                    f"reason={reason}",
                )
            )
            continue

        if line.startswith("lm.ready "):
            lm_ready = True
            steps.append(
                WalkStep(
                    "lm_ready",
                    "pass",
                    day,
                    f"bound={fields.get('bound', '')}",
                )
            )
            continue

        if line.startswith("lm.seated "):
            employee = fields.get("employee", "") or ""
            shift = fields.get("shift", "") or ""
            lm_seat_day = day or lm_seat_day
            seated = len(employee) > 0 and shift == "1"
            if seated:
                lm_seated = True
            steps.append(
                WalkStep(
                    "lm_seat",
                    "pass" if seated else "fail",
                    day,
                    f"employee={employee} shift={shift}",
                )
            )
            continue

        if line.startswith("restock.held "):
            restock_held = True
            steps.append(
                WalkStep(
                    "restock_held",
                    "fail",
                    day,
                    f"reason={fields.get('reason', '')}",
                )
            )
            continue

        if line.startswith("store.connected "):
            add = fields.get("add", "") or ""
            store = _store_place(line)
            drop = fields.get("drop", "") or ""
            connected = len(store) > 0 and "AddDestination" in add
            if connected:
                store_connected = True
                store_connected_day = day or store_connected_day
            if connected and hub_typed_rented:
                hub_typed_connected = True
            if connected and "DeliveryContract.Remove" in drop:
                store_dropped = True
            flagship = f"{retail_street} {retail_number}".strip()
            if connected and retail_street and retail_number and store == flagship:
                retail_connected = True
                retail_connected_day = day or retail_connected_day
            steps.append(
                WalkStep(
                    "store_connected",
                    "pass" if connected else "fail",
                    day,
                    f"store={store} add={add} drop={drop}",
                )
            )
            continue

        if line.startswith("warehouse.supplied "):
            warehouse = fields.get("warehouse", "") or ""
            stores_raw = fields.get("stores", "") or ""
            try:
                stores = int(float(stores_raw))
            except (TypeError, ValueError):
                stores = 0
            supplied = len(warehouse) > 0 and stores > 0
            if supplied:
                warehouse_supplied = True
                warehouse_supplied_day = day or warehouse_supplied_day
            steps.append(
                WalkStep(
                    "warehouse_supplied",
                    "pass" if supplied else "fail",
                    day,
                    f"warehouse={warehouse} stores={stores}",
                )
            )
            continue

        if line.startswith("import.delivered "):
            warehouse = fields.get("warehouse", "") or ""
            amount_raw = fields.get("amount", "") or ""
            try:
                amount = int(float(amount_raw))
            except (TypeError, ValueError):
                amount = 0
            delivered = len(warehouse) > 0 and amount > 0
            if delivered:
                import_delivered = True
                import_delivered_day = day or import_delivered_day
            steps.append(
                WalkStep(
                    "import_delivered",
                    "pass" if delivered else "fail",
                    day,
                    f"warehouse={warehouse} amount={amount}",
                )
            )
            continue

        if line.startswith("warehouse.bound "):
            employee = fields.get("employee", "") or ""
            street = fields.get("street", "") or ""
            number = fields.get("number", "") or ""
            assign = fields.get("assign", "") or ""
            bind = fields.get("bind", "") or ""
            warehouse_bound_day = day or warehouse_bound_day
            bound = (
                len(employee) > 0
                and len(street) > 0
                and len(number) > 0
                and assign
                == "UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.ChangeLogisticsManager"
                and bind == "Buildings.Office.Headquarters.LogisticsManagerPlan.targetAddress"
            )
            if bound:
                warehouse_bound = True
            steps.append(
                WalkStep(
                    "warehouse_bind",
                    "pass" if bound else "fail",
                    day,
                    f"employee={employee} street={street} number={number}",
                )
            )
            continue

        if line.startswith("driver.seated "):
            driver = fields.get("driver", "") or ""
            vehicle = fields.get("vehicle", "") or ""
            skill_raw = fields.get("skill", "")
            try:
                skill = float(skill_raw)
            except (TypeError, ValueError):
                skill = 0.0
            driver_seat_day = day or driver_seat_day
            seated = len(driver) > 0 and len(vehicle) > 0 and skill >= 50.0
            if seated:
                driver_seated = True
            steps.append(
                WalkStep(
                    "driver_seat",
                    "pass" if seated else "fail",
                    day,
                    f"driver={driver} skill={skill_raw} vehicle={vehicle}",
                )
            )
            continue

        if from_checkpoint and line.startswith("store.named "):
            street = fields.get("street", "")
            number = fields.get("number", "")
            named = fields.get("name", "") or ""
            if named.startswith("Headquarters") and not hq_day:
                hq_day = day
                steps.append(
                    WalkStep(
                        "hq",
                        "pass",
                        day,
                        f"street={street} number={number}",
                    )
                )
                continue
            if named.startswith("Gym_"):
                step = WalkStep(
                    "store",
                    "pass",
                    day,
                    f"street={street} number={number}",
                )
                steps.append(step)
                stores_after_start.append(step)
                continue
            if named.startswith("Law_Firm"):
                office_diploma = True
                continue

        if line.startswith("layout.loaded "):
            street = fields.get("street", "")
            number = fields.get("number", "")
            kind = (fields.get("type", "") or "").lower()
            if "lawfirm" in kind:
                place = f"{street} {number}".strip()
                if place:
                    law_places.add(place)
                if from_checkpoint:
                    office_diploma = True
                if not office_day:
                    office_day = day
                steps.append(
                    WalkStep(
                        "office",
                        "pass",
                        day,
                        f"street={street} number={number}",
                    )
                )
                continue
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

        if line.startswith("headhunter.bound "):
            hunt_bound = True
            continue

        if line.startswith("desk.demand "):
            desk_asked = True
            key = (fields.get("employee", ""), fields.get("demand", ""))
            if key in desk_placed_keys and not desk_met:
                desk_unmet = True
            continue

        if line.startswith("desk.placed "):
            desk_placed = True
            desk_placed_keys.add((fields.get("employee", ""), fields.get("demand", "")))
            continue

        if line.startswith("insurance.on "):
            insured = True
            insured_day = day
            steps.append(
                WalkStep(
                    "insurance",
                    "pass",
                    day,
                    f"tier={fields.get('tier', '')} cap={fields.get('cap', '')}",
                )
            )
            continue

        if line.startswith("survival.paid "):
            survived = True
            continue

        if line.startswith("course.taken ") and fields.get("course") == "office-businesses":
            office_diploma = True
            continue

        if line.startswith("course.taken ") and fields.get("course") == "product-manufacturing":
            factory_diploma = True
            continue

        if line.startswith("store.health "):
            place = _place(fields, line)
            if place in law_places and fields.get("g5") == "true":
                office_profitable = True
                if day:
                    office_day = day
            flagship = f"{retail_street} {retail_number}".strip()
            if retail_street and retail_number and place == flagship and fields.get("g2") == "true":
                retail_g2 = True
            jewelry_place = f"{jewelry_street} {jewelry_number}".strip()
            if jewelry_street and jewelry_number and place == jewelry_place and fields.get("g2") == "true":
                jewelry_g2 = True
                jewelry_g2_day = day or jewelry_g2_day
            continue

        if line.startswith("desk.met "):
            desk_met = True
            desk_day = day
            steps.append(
                WalkStep(
                    "desk",
                    "pass",
                    day,
                    f"item={fields.get('item', '')} desk={fields.get('desk', '')} "
                    f"employee={fields.get('employee', '')}",
                )
            )
            continue

        if line.startswith("headhunter.hired "):
            employee = fields.get("employee", "")
            if employee and employee in hunt_ids:
                continue
            if employee:
                hunt_ids.append(employee)
            hunt_day = day
            steps.append(
                WalkStep(
                    "headhunter",
                    "pass",
                    day,
                    f"skill={fields.get('skill', '')} street={fields.get('street', '')} "
                    f"number={fields.get('number', '')}",
                )
            )
            continue

        if line.startswith("audit.summary "):
            raw_unbound = fields.get("unboundHr", "")
            try:
                unbound_hr = int(float(raw_unbound))
                unbound_day = day
            except (TypeError, ValueError):
                pass
            raw_below = fields.get("cashBelowReserve", "")
            try:
                if int(float(raw_below)) == 1 and not hold_fail:
                    hold_fail = "cash_below_reserve"
                    hold_fail_day = day
            except (TypeError, ValueError):
                pass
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

    if until_reason == "flagship_cashiers":
        steps.extend(cashier_holds)
    lines = [_step_line(step) for step in steps] + tick_warns
    raw_cap = ("pending", "", 0, [])
    if want_raw_cap:
        raw_cap = score_raw_cap(body)
        lines += raw_cap[3]
    hub_watch = ("pending", "", 0, [])
    if until_reason == "hub_monitor":
        hub_watch = load_hub_monitor().score(body)
        lines += hub_watch[3]
    soak_day = clock_day or parsed.max_day

    def _past_until() -> bool:
        return soak_day > until_day or finished_day >= until_day

    def finish(status: str, reason: str, day: int | None = None) -> WalkResult:
        result = WalkResult(
            status,
            reason,
            day if day is not None else soak_day,
            judged.max_sales,
            version,
            steps,
            lines + [format_walk(
                WalkResult(status, reason, day if day is not None else soak_day, judged.max_sales, version)
            )],
        )
        return result

    if warehouse_h_series:
        return finish("fail", "warehouse_h_series", warehouse_day or soak_day)

    if warehouse_short_pallets:
        return finish("fail", "warehouse_pallets", warehouse_fit_day or soak_day)

    if alarm_reason:
        return finish("fail", alarm_reason)

    if judged.status == "fail":
        return finish("fail", judged.reason, judged.max_day)

    if stuck:
        return finish("fail", "stuck")

    if judged.status == "pending":
        return finish("pending", judged.reason, judged.max_day)

    wall = soak.wall_check(parsed, from_checkpoint=bool(from_checkpoint))
    if wall.status == "fail":
        return finish("fail", wall.reason)

    hr_steps = [step for step in steps if step.name in ("hr1", "hr2")]
    if hr_steps and hq_day == 0:
        return finish("fail", "hr_before_hq", hr_steps[0].day)

    if pricing_before_hr:
        pricing_day = next((step.day for step in steps if step.name == "pricing"), soak_day)
        return finish("fail", "pricing_before_hr", pricing_day)

    if duplicate_district:
        return finish("fail", "duplicate_district")

    if hq_day and not stores_after_start:
        return finish("fail", "missing_store", hq_day)

    hunt_ready = (
        any(step.name == "headhunter" for step in steps)
        and hunt_bound
        and unbound_hr == 0
        and unbound_day >= hunt_day
    )
    if hunt_ready and desk_unmet:
        return finish("fail", "desk_unmet", desk_day or soak_day)

    desk_ready = hunt_ready and (desk_met or (not desk_asked and _past_until()))
    hr_insured_ready = hunt_ready and desk_ready and insured and survived
    want_factory = until_reason == "factory_rented"
    if want_factory:
        if factory_h_series:
            return finish("fail", "factory_h_series", factory_day or soak_day)
        if factory_rented and not factory_diploma:
            return finish("fail", "factory_no_diploma", factory_day or soak_day)
        if factory_diploma and factory_rented:
            return finish("pass", "factory_rented", factory_day or soak_day)
        factory_until = until_day if until_day > 40 else 80
        if soak_day > factory_until or finished_day >= factory_until:
            return finish("fail", "missing_factory_rented")
        if judged.status == "pass":
            return finish("pending", "waiting_for_factory_rented")
    want_factory_fit = until_reason == "factory_fitted"
    if want_factory_fit:
        if factory_h_series:
            return finish("fail", "factory_h_series", factory_day or soak_day)
        if factory_rented and not factory_diploma:
            return finish("fail", "factory_no_diploma", factory_day or soak_day)
        if factory_wrong_design:
            return finish("fail", "factory_wrong_design", factory_fit_day or soak_day)
        if factory_short_stamp:
            return finish("fail", "factory_short_stamp", factory_fit_day or soak_day)
        if factory_diploma and factory_rented and factory_fitted and jewelry_raw_bound:
            return finish("pass", "factory_fitted", factory_fit_day or soak_day)
        factory_fit_until = until_day if until_day > 40 else 90
        if soak_day > factory_fit_until or finished_day >= factory_fit_until:
            if factory_fitted and not jewelry_raw_bound:
                return finish("fail", "missing_factory_raw")
            if factory_stamp_cash and not factory_fitted:
                return finish("fail", "factory_stamp_cash", factory_fit_day or soak_day)
            return finish("fail", "missing_factory_fitted")
        if judged.status == "pass":
            return finish("pending", "waiting_for_factory_fitted")
    want_factory_staff = until_reason == "factory_staffed"
    if want_factory_staff:
        if factory_h_series:
            return finish("fail", "factory_h_series", factory_day or soak_day)
        if factory_rented and not factory_diploma:
            return finish("fail", "factory_no_diploma", factory_day or soak_day)
        if factory_wrong_design:
            return finish("fail", "factory_wrong_design", factory_fit_day or soak_day)
        if factory_short_stamp:
            return finish("fail", "factory_short_stamp", factory_fit_day or soak_day)
        if factory_short_cover:
            return finish("fail", "factory_short_cover", factory_staff_day or soak_day)
        if (
            factory_diploma
            and factory_rented
            and factory_fitted
            and jewelry_raw_bound
            and factory_staffed
            and factory_produced
        ):
            return finish("pass", "factory_staffed", factory_produce_day or factory_staff_day or soak_day)
        factory_staff_until = until_day if until_day > 40 else 100
        if soak_day > factory_staff_until or finished_day >= factory_staff_until:
            if factory_staffed and not factory_produced:
                return finish("fail", "missing_factory_produced")
            if factory_fitted and not jewelry_raw_bound:
                return finish("fail", "missing_factory_raw")
            if factory_fitted and jewelry_raw_bound and not factory_staffed:
                return finish("fail", "missing_factory_staffed")
            return finish("fail", "missing_factory_staffed")
        if judged.status == "pass":
            return finish("pending", "waiting_for_factory_staffed")
    if until_reason == "sidecar":
        side = load_sidecar()
        status, reason, at = side.score(body) if side else ("fail", "sidecar_tool_missing", 0)
        if status != "pending":
            return finish(status, reason, at or soak_day)
        side_until = until_day if until_day > 40 else 85
        if soak_day > side_until or finished_day >= side_until:
            return finish("fail", "missing_sidecar")
        return finish("pending", reason)
    if until_reason == "hub_monitor":
        if hub_watch[0] != "pending":
            return finish(hub_watch[0], hub_watch[1], hub_watch[2] or soak_day)
        hub_until = until_day if until_day > 40 else 85
        if soak_day > hub_until or finished_day >= hub_until:
            return finish("fail", "missing_hub_monitor")
        return finish("pending", "waiting_for_hub_monitor")
    if until_reason == "flagship_cashiers":
        # day.rolled names the new day. Seven finished days cross a weekend and a Monday.
        # Holds print at once; the verdict waits so the whole re-check week is observed.
        cashier_until = until_day if until_day > 40 else 90
        week_done = bool(cashier_ready_day) and finished_day >= cashier_ready_day + 7
        expired = soak_day > cashier_until or finished_day >= cashier_until
        if cashier_holds and (week_done or expired):
            return finish("fail", cashier_holds[0].name, cashier_holds[0].day or soak_day)
        if week_done:
            return finish("pass", "flagship_cashiers", cashier_ready_day + 7)
        if expired:
            return finish("fail", "missing_flagship_cashiers")
        return finish("pending", "waiting_for_flagship_cashiers")
    want_flagship_sales = until_reason == "flagship_sales"
    if want_flagship_sales:
        if flagship_sales_hold and judged.status == "pass":
            return finish("fail", "flagship_sales_hold", flagship_sales_hold_day or soak_day)
        flagship_sales_until = 87
        if finished_day >= flagship_sales_until or soak_day >= flagship_sales_until:
            return finish("pass", "flagship_sales", flagship_sales_until)
        if judged.status == "pass":
            return finish("pending", "waiting_for_flagship_sales")
    want_factory_live = until_reason == "factory_live"
    if want_factory_live:
        if factory_live_day and not factory_bound:
            return finish("fail", "missing_factory_bound", factory_live_day)
        if factory_live_day and factory_live_hub <= 0:
            return finish("fail", "missing_factory_hub", factory_live_day)
        if factory_live_day and factory_live_shelf <= 0:
            return finish("fail", "missing_factory_shelf", factory_live_day)
        if (
            factory_diploma
            and factory_rented
            and factory_fitted
            and jewelry_raw_bound
            and factory_staffed
            and factory_produced
            and factory_bound
            and factory_hub
            and factory_live
        ):
            return finish("pass", "factory_live", factory_live_day or soak_day)
        factory_live_until = until_day if until_day > 40 else 100
        if soak_day > factory_live_until or finished_day >= factory_live_until:
            if factory_produced and not factory_bound:
                return finish("fail", "missing_factory_bound")
            if factory_bound and not factory_hub:
                return finish("fail", "missing_factory_hub")
            if factory_hub and factory_live_hub <= 0:
                return finish("fail", "missing_factory_hub")
            if factory_hub and factory_live_shelf <= 0:
                return finish("fail", "missing_factory_shelf")
            return finish("fail", "missing_factory_live")
        if judged.status == "pass":
            return finish("pending", "waiting_for_factory_live")
    want_jewelry_g2 = until_reason == "jewelry_g2"
    if want_jewelry_g2:
        if jewelry_g2:
            return finish("pass", "jewelry_g2", jewelry_g2_day or soak_day)
        jewelry_g2_until = until_day if until_day > 40 else 100
        if soak_day > jewelry_g2_until or finished_day >= jewelry_g2_until:
            return finish("fail", "missing_jewelry_g2")
        if judged.status == "pass":
            return finish("pending", "waiting_for_jewelry_g2")
    want_factory_raw = until_reason == "factory_raw" or want_raw_cap
    if want_factory_raw:
        if hold_fail and judged.status == "pass":
            return finish("fail", hold_fail, hold_fail_day or soak_day)
        if factory_h_series:
            return finish("fail", "factory_h_series", factory_day or soak_day)
        if factory_rented and not factory_diploma:
            return finish("fail", "factory_no_diploma", factory_day or soak_day)
        if factory_wrong_design:
            return finish("fail", "factory_wrong_design", factory_fit_day or soak_day)
        if factory_short_stamp:
            return finish("fail", "factory_short_stamp", factory_fit_day or soak_day)
        if factory_short_cover:
            return finish("fail", "factory_short_cover", factory_staff_day or soak_day)
        if factory_raw_stale:
            return finish("fail", "factory_raw_stale", factory_raw_day or soak_day)
        if factory_raw_overcash:
            return finish("fail", "factory_raw_overcash", factory_raw_day or soak_day)
        if want_raw_cap and raw_cap[0] == "fail":
            return finish("fail", raw_cap[1], raw_cap[2] or soak_day)
        if (not want_raw_cap or raw_cap[0] == "pass") and (
            factory_diploma
            and factory_rented
            and factory_fitted
            and jewelry_raw_bound
            and factory_staffed
            and factory_produced
            and factory_raw_sized
            and factory_raw_stocked
        ):
            if want_raw_cap:
                return finish("pass", "factory_raw_cap", raw_cap[2])
            return finish("pass", "factory_raw", factory_raw_day or factory_produce_day or soak_day)
        factory_raw_until = until_day if until_day > 40 else 100
        if want_raw_cap:
            if soak_day > factory_raw_until or finished_day >= factory_raw_until:
                return finish("fail", "missing_factory_raw_cap")
            return finish("pending", "waiting_for_factory_raw_cap")
        if soak_day > factory_raw_until or finished_day >= factory_raw_until:
            if factory_staffed and not factory_produced:
                return finish("fail", "missing_factory_produced")
            if factory_produced and not factory_raw_sized:
                return finish("fail", "missing_factory_raw_order")
            if factory_raw_sized and not factory_raw_stocked:
                return finish("fail", "missing_factory_raw_stock")
            if factory_fitted and not jewelry_raw_bound:
                return finish("fail", "missing_factory_raw")
            if factory_fitted and jewelry_raw_bound and not factory_staffed:
                return finish("fail", "missing_factory_staffed")
            return finish("fail", "missing_factory_raw")
        if judged.status == "pass":
            return finish("pending", "waiting_for_factory_raw")
    want_warehouse = until_reason == "warehouse_rented"
    if want_warehouse:
        if warehouse_rented:
            return finish("pass", "warehouse_rented", warehouse_day or soak_day)
        if _past_until():
            return finish("fail", "missing_warehouse_rented")
        if judged.status == "pass":
            return finish("pending", "waiting_for_warehouse_rented")
    want_fitted = until_reason == "warehouse_fitted"
    if want_fitted:
        if warehouse_rented and warehouse_fitted:
            return finish("pass", "warehouse_fitted", warehouse_fit_day or soak_day)
        if _past_until():
            return finish("fail", "missing_warehouse_fitted")
        if judged.status == "pass":
            return finish("pending", "waiting_for_warehouse_fitted")
    want_ready = until_reason == "wh_ready"
    if want_ready:
        if warehouse_rented and warehouse_fitted and slot_filled:
            return finish("pass", "wh_ready", slot_fill_day or soak_day)
        if _past_until():
            return finish("fail", "missing_wh_ready")
        if judged.status == "pass":
            return finish("pending", "waiting_for_wh_ready")
    want_driven = until_reason == "wh_driven"
    if want_driven:
        if warehouse_rented and warehouse_fitted and slot_filled and driver_seated:
            return finish("pass", "wh_driven", driver_seat_day or slot_fill_day or soak_day)
        if _past_until():
            return finish("fail", "missing_wh_driven")
        if judged.status == "pass":
            return finish("pending", "waiting_for_wh_driven")
    want_pa = until_reason == "pa_bound"
    if want_pa:
        if pa_missed:
            return finish("fail", "pa_unseated", pa_seat_day or soak_day)
        if (
            warehouse_rented
            and warehouse_fitted
            and slot_filled
            and driver_seated
            and pa_seated
            and importer_bound
            and pa_ready
        ):
            return finish("pass", "pa_bound", importer_bound_day or pa_seat_day or soak_day)
        if _past_until():
            return finish("fail", "missing_pa_bound")
        if judged.status == "pass":
            return finish("pending", "waiting_for_pa_bound")
    want_supplied = until_reason == "wh_supplied"
    if want_supplied:
        if (
            warehouse_rented
            and warehouse_fitted
            and slot_filled
            and driver_seated
            and pa_seated
            and importer_bound
            and pa_ready
            and lm_seated
            and warehouse_bound
            and lm_ready
            and import_delivered
            and store_connected
            and store_dropped
            and warehouse_supplied
        ):
            return finish("pass", "wh_supplied", warehouse_supplied_day or store_connected_day or soak_day)
        if _past_until():
            return finish("fail", "missing_wh_supplied")
        if judged.status == "pass":
            return finish("pending", "waiting_for_wh_supplied")
    want_hub = until_reason == "hub_typed"
    if want_hub:
        if (
            warehouse_rented
            and warehouse_fitted
            and slot_filled
            and driver_seated
            and pa_seated
            and importer_bound
            and pa_ready
            and lm_seated
            and warehouse_bound
            and lm_ready
            and import_delivered
            and store_connected
            and store_dropped
            and warehouse_supplied
            and hub_typed_rented
            and hub_typed_fitted
            and hub_typed_connected
            and soak_day >= (hub_typed_day or warehouse_supplied_day) + 3
        ):
            return finish("pass", "hub_typed", soak_day)
        if _past_until():
            return finish("fail", "missing_hub_typed")
        if judged.status == "pass":
            return finish("pending", "waiting_for_hub_typed")
    want_retail = until_reason == "retail_flagship"
    if want_retail:
        hub_ready = (
            warehouse_rented
            and warehouse_fitted
            and slot_filled
            and driver_seated
            and pa_seated
            and importer_bound
            and pa_ready
            and lm_seated
            and warehouse_bound
            and lm_ready
            and import_delivered
            and store_connected
            and store_dropped
            and warehouse_supplied
            and hub_typed_rented
            and hub_typed_fitted
            and hub_typed_connected
            and soak_day >= (hub_typed_day or warehouse_supplied_day) + 3
        )
        if retail_short:
            return finish("fail", "retail_short", retail_day or soak_day)
        if retail_stamp_cash:
            return finish("fail", "retail_stamp_cash", retail_day or soak_day)
        if retail_inside_load:
            return finish("fail", "retail_inside_load", retail_day or soak_day)
        if hub_ready and retail_rented and retail_fitted:
            return finish("pass", "retail_flagship", retail_day or soak_day)
        if _past_until():
            return finish("fail", "missing_retail_flagship")
        if judged.status == "pass":
            return finish("pending", "waiting_for_retail_flagship")
    want_guard = until_reason == "retail_guarded"
    if want_guard:
        hub_ready = (
            warehouse_rented
            and warehouse_fitted
            and slot_filled
            and driver_seated
            and pa_seated
            and importer_bound
            and pa_ready
            and lm_seated
            and warehouse_bound
            and lm_ready
            and import_delivered
            and store_connected
            and store_dropped
            and warehouse_supplied
            and hub_typed_rented
            and hub_typed_fitted
            and hub_typed_connected
            and soak_day >= (hub_typed_day or warehouse_supplied_day) + 3
        )
        if retail_short:
            return finish("fail", "retail_short", retail_day or soak_day)
        if retail_stamp_cash:
            return finish("fail", "retail_stamp_cash", retail_day or soak_day)
        if retail_inside_load:
            return finish("fail", "retail_inside_load", retail_day or soak_day)
        if hub_ready and retail_rented and retail_fitted and retail_guarded:
            return finish("pass", "retail_guarded", retail_day or soak_day)
        guard_until = until_day if until_day > 40 else 80
        if soak_day > guard_until or finished_day >= guard_until:
            return finish("fail", "missing_retail_guarded")
        if judged.status == "pass":
            return finish("pending", "waiting_for_retail_guarded")
    want_growth = until_reason == "growth_debt"
    if want_growth:
        require_city = from_checkpoint != "cp_04_wh_retail"
        city_ready = (
            warehouse_rented
            and warehouse_fitted
            and slot_filled
            and driver_seated
            and pa_seated
            and importer_bound
            and pa_ready
            and lm_seated
            and warehouse_bound
            and lm_ready
            and import_delivered
            and store_connected
            and store_dropped
            and warehouse_supplied
            and hub_typed_rented
            and hub_typed_fitted
            and hub_typed_connected
            and soak_day >= (hub_typed_day or warehouse_supplied_day) + 3
            and retail_rented
            and retail_fitted
            and retail_named
            and retail_forecast
            and retail_connected
            and retail_g2
            and retail_guarded
            and cp04_saved
        )
        if require_city:
            if retail_short:
                return finish("fail", "retail_short", retail_day or soak_day)
            if retail_stamp_cash:
                return finish("fail", "retail_stamp_cash", retail_day or soak_day)
            if retail_inside_load:
                return finish("fail", "retail_inside_load", retail_day or soak_day)
            if (
                retail_fitted
                and not retail_named
                and retail_fit_day
                and soak_day > retail_fit_day + RetailNamedDays
            ):
                return finish("fail", "missing_retail_named", soak_day)
            if (
                retail_named
                and not retail_forecast
                and retail_named_day
                and soak_day > retail_named_day + RetailForecastDays
            ):
                return finish("fail", "missing_retail_forecast", soak_day)
            connect_from = retail_forecast_day or hub_typed_day or retail_fit_day
            if (
                retail_forecast
                and not retail_connected
                and connect_from
                and soak_day > connect_from + RetailConnectDays
            ):
                return finish("fail", "missing_retail_connected", soak_day)
            if (
                retail_connected
                and not retail_g2
                and retail_connected_day
                and soak_day > retail_connected_day + RetailG2Days
            ):
                return finish("fail", "missing_retail_g2", soak_day)
        growth_loan = loan_taken and (
            not require_city or (cp04_saved and loan_taken_day >= (cp04_day or 0))
        )
        if growth_loan and (city_ready or not require_city):
            return finish("pass", "growth_debt", loan_taken_day or soak_day)
        if capex_denied_day and not capex_retry_day and soak_day > capex_denied_day + 2:
            return finish("fail", "missing_growth_retry", soak_day)
        start_day = (cp04_day if require_city else first_clock_day) or soak_day
        if (
            (city_ready or not require_city)
            and not capex_denied_day
            and start_day
            and soak_day >= start_day + 3
        ):
            return finish("pass", "growth_debt", soak_day)
        if (
            (city_ready or not require_city)
            and capex_denied_day
            and capex_retry_day
        ):
            return finish("pass", "growth_debt", capex_retry_day)
        growth_until = until_day if until_day > 40 else 80
        if soak_day > growth_until or finished_day >= growth_until:
            return finish("fail", "missing_growth_debt")
        if judged.status == "pass":
            return finish("pending", "waiting_for_growth_debt")
    want_wh_retail = until_reason == "wh_retail"
    if want_wh_retail:
        hub_ready = (
            warehouse_rented
            and warehouse_fitted
            and slot_filled
            and driver_seated
            and pa_seated
            and importer_bound
            and pa_ready
            and lm_seated
            and warehouse_bound
            and lm_ready
            and import_delivered
            and store_connected
            and store_dropped
            and warehouse_supplied
            and hub_typed_rented
            and hub_typed_fitted
            and hub_typed_connected
            and soak_day >= (hub_typed_day or warehouse_supplied_day) + 3
        )
        if retail_short:
            return finish("fail", "retail_short", retail_day or soak_day)
        if retail_stamp_cash:
            return finish("fail", "retail_stamp_cash", retail_day or soak_day)
        if retail_inside_load:
            return finish("fail", "retail_inside_load", retail_day or soak_day)
        if (
            retail_fitted
            and not retail_named
            and retail_fit_day
            and soak_day > retail_fit_day + RetailNamedDays
        ):
            return finish("fail", "missing_retail_named", soak_day)
        if (
            retail_named
            and not retail_forecast
            and retail_named_day
            and soak_day > retail_named_day + RetailForecastDays
        ):
            return finish("fail", "missing_retail_forecast", soak_day)
        connect_from = retail_forecast_day or hub_typed_day or retail_fit_day
        if (
            retail_forecast
            and not retail_connected
            and connect_from
            and soak_day > connect_from + RetailConnectDays
        ):
            return finish("fail", "missing_retail_connected", soak_day)
        if (
            retail_connected
            and not retail_g2
            and retail_connected_day
            and soak_day > retail_connected_day + RetailG2Days
        ):
            return finish("fail", "missing_retail_g2", soak_day)
        if (
            hub_ready
            and retail_rented
            and retail_fitted
            and retail_named
            and retail_forecast
            and retail_connected
            and retail_g2
            and retail_guarded
            and cp04_saved
        ):
            return finish("pass", "wh_retail", cp04_day or retail_day or soak_day)
        guard_until = until_day if until_day > 40 else 80
        if soak_day > guard_until or finished_day >= guard_until:
            return finish("fail", "missing_wh_retail")
        if judged.status == "pass":
            return finish("pending", "waiting_for_wh_retail")
    want_import = until_reason == "import_delivered"
    if want_import:
        if (
            warehouse_rented
            and warehouse_fitted
            and slot_filled
            and driver_seated
            and pa_seated
            and importer_bound
            and pa_ready
            and lm_seated
            and warehouse_bound
            and lm_ready
            and import_delivered
        ):
            return finish("pass", "import_delivered", import_delivered_day or soak_day)
        if _past_until():
            return finish("fail", "missing_import_delivered")
        if judged.status == "pass":
            return finish("pending", "waiting_for_import_delivered")
    want_lm = until_reason == "lm_bound"
    if want_lm:
        if lm_missed:
            return finish("fail", "lm_unseated", lm_seat_day or soak_day)
        if (
            warehouse_rented
            and warehouse_fitted
            and slot_filled
            and driver_seated
            and pa_seated
            and importer_bound
            and pa_ready
            and lm_seated
            and warehouse_bound
            and lm_ready
        ):
            return finish("pass", "lm_bound", warehouse_bound_day or lm_seat_day or soak_day)
        if _past_until():
            return finish("fail", "missing_lm_bound")
        if judged.status == "pass":
            return finish("pending", "waiting_for_lm_bound")
    if hr_insured_ready and office_diploma and office_profitable:
        return finish("pass", "office_profitable", office_day or insured_day or desk_day)

    if _past_until():
        if not stores_after_start:
            return finish("fail", "missing_store")
        if not hq_day:
            return finish("fail", "missing_hq")
        if not any(step.name == "hr1" for step in steps):
            return finish("fail", "missing_hr1")
        if not any(step.name == "hr2" for step in steps):
            return finish("fail", "missing_hr2")
        if not hunt_ready:
            return finish("fail", "missing_headhunter")
        if not desk_met and desk_asked and desk_placed:
            return finish("fail", "desk_unmet")
        if not desk_met and desk_asked:
            return finish("fail", "missing_desk_demand")
        if not insured or not survived:
            return finish("fail", "missing_hr_insured")
        if not office_diploma or not office_profitable:
            return finish("fail", "missing_office_profitable")
        return finish("pass", "office_profitable", soak_day)

    if not stores_after_start:
        return finish("pending", "waiting_for_store")
    if not hq_day:
        return finish("pending", "waiting_for_hq")
    if not any(step.name == "hr1" for step in steps):
        return finish("pending", "waiting_for_hr1")
    if not any(step.name == "hr2" for step in steps):
        return finish("pending", "waiting_for_hr2")
    if not hunt_ready:
        return finish("pending", "waiting_for_headhunter")
    if not desk_met and desk_asked:
        return finish("pending", "waiting_for_desk")
    if not desk_met:
        return finish("pending", "waiting_for_desk")
    if not insured or not survived:
        return finish("pending", "waiting_for_hr_insured")
    return finish("pending", "waiting_for_office_profitable")
