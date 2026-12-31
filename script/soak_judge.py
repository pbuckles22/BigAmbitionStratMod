"""Judge a ChaoticCEO ceo.log for the Epic 18 new-game sales outcome.

A soak that only checks proxies (g3, hire.cashier, mod.loaded) is not a pass.
Sales by day_limit are the lock. Staffed-with-zero-revenue, endless hire with
no sales, and empty displays with goods are hard fails.

Frame-0 / ghost-staff cliffs (1.21.2.4 harvest) also fail by name:
CashierBridge crash / cashier.missed exception, ops.verified kept=false with
zero sales, staff.held after a lost verify, and cleaner.missed on
ops-station-not-initialized-frame0. Bridge crashes outrank a later sales line.

18.2b: a StarterBridge / TrySceneLoad / TryLayout crash is scene_load_exception.
A layout hold (not-inside / transition) then sales still passes — hold is not a fail.

Clock: time.idle reason=slow, or a soak SkipTime (span ending in d, length >= 7)
with rate below MinSoakRate (60), fails as slow_clock. Day 2+ wall uses the
**mean** of finished-day samples (prefer perf.summary skipActive=; else
day.rolled wallSec=; watch poll spans as a fallback). From 1.25.42 the mean is
judged once over the full window (Day-1 days 2–6, checkpoint load+6). Early
stop is a stall: two days in a row over 20 s. Day-1 and phase-close keep 13.0 s.
Checkpoint day ceilings stay the clock-only baseline plus the Day-1 mod
budget. Checkpoint mean modMs over CheckpointMaxModMs fails slow_mod.
Day-1 mean modMs over MaxModMs fails slow_mod. Older logs keep the n=3
mean over 13.0 rule. A single-day spike over 13 does not. routes.written
day= is a delivery date and is not the soak clock. Player should stay
outside the starter store so layout/skip is not blocked by interior fade.

18.2b.4b: time.rearm.storm (immediate-refusal breaker) fails as rearm_storm even
when sales exist — thrash is not a green soak.

Intro (1.21.2.2+): sales pass requires intro.started (character customizer StartGame).
Missing it fails intro_start. From 1.21.10 (18.2b.5) a sales pass also requires
intro.continued (one Continue). Missing it fails intro_continue.
intro.closed (InstantClose) fails intro_closed.
intro.skipped (18.2b.6, durationBetween=0) does not replace Continue and is not InstantClose.

Watch timing: Judge-Soak --watch stamps wall-clock on mod.loaded and each
day.rolled. day1_to_day5_sec is boot → day.rolled day=6 (days 1–5 finished).
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field

_TOKEN = re.compile(r"(\w+)=(\S+)")

_BRIDGE_CRASH_WHERE = ("CashierBridge", "StoreOpsBridge")
_SCENE_CRASH_WHERE = ("StarterBridge", "LiveDump.TrySceneLoad", "LiveDump.TryLayout")
# Matches TimeAdvance.SleepSkip.FallbackRate — Normal/crawl SkipTime is below this.
MinSoakRate = 60.0
# Vanilla bed SkipTime ≈ 12–13 s/day; Day 2+ *mean* over this mark is slow_clock.
MaxDayWallSec = 13.0
# Need this many Day 2+ wall samples before the average HWM arms (one spike is OK).
MinWallAvgSamples = 3
# 10.6e.5 two-part gate, locked from 10.6e.1 clock-only and 10.6e.3 cp_04.
# Checkpoint n=6 mod budget is the matching 1.25.40 days 69-74 mean plus 5% jitter.
TwoPartSince = (1, 25, 42)
ClockOnlyBaselineSec = 10.732
MaxModMs = 2677.52
CheckpointMaxModMs = 3137.65
# Pin the day ceiling to the original clock-only plus Day-1 mod budget.
CheckpointMaxDayWallSec = ClockOnlyBaselineSec + MaxModMs / 1000.0
StallDaySec = 20.0
FullWindowDay1Samples = 5
FullWindowCheckpointSamples = 6
TickFailMs = 1011.41
# Continue log only. The 6-day new-game soak still fails a mean over MaxDayWallSec.
# A midnight roll over this, or our tick jumping this far with no new staff or building, fails.
MaxRollMs = 2000.0
MaxTickJumpMs = 1000.0


@dataclass
class ParsedLog:
    version: str = ""
    first_day: int = 0
    max_day: int = 0
    max_sales: float = 0.0
    first_sales_day: int = 0
    first_sales: float = 0.0
    spend_days: set[int] = field(default_factory=set)
    health: list[dict[str, str]] = field(default_factory=list)
    hires: list[dict[str, str]] = field(default_factory=list)
    boxes: list[dict[str, str]] = field(default_factory=list)
    crashes: list[dict[str, str]] = field(default_factory=list)
    cashier_misses: list[dict[str, str]] = field(default_factory=list)
    cleaner_misses: list[dict[str, str]] = field(default_factory=list)
    ops_verified: list[dict[str, str]] = field(default_factory=list)
    staff_held: list[dict[str, str]] = field(default_factory=list)
    time_idles: list[dict[str, str]] = field(default_factory=list)
    time_advances: list[dict[str, str]] = field(default_factory=list)
    rearm_storms: list[dict[str, str]] = field(default_factory=list)
    day_rolls: list[dict[str, str]] = field(default_factory=list)
    perf_summaries: list[dict[str, str]] = field(default_factory=list)
    autopilot_days: list[dict[str, str]] = field(default_factory=list)
    rented_days: set[int] = field(default_factory=set)
    intro_continued: bool = False
    intro_started: bool = False
    intro_closed: bool = False
    # 10.6d.3: (event, fields) for gated lines after sidecar.opened.
    evidence: list[tuple[str, dict[str, str]]] = field(default_factory=list)
    evidence_open_tail: bool = False


@dataclass(frozen=True)
class Judgment:
    status: str
    reason: str
    max_day: int = 0
    max_sales: float = 0.0
    version: str = ""


@dataclass
class SoakTiming:
    """Wall-clock marks from Judge-Soak --watch (not stored in ceo.log)."""

    boot_at: float | None = None
    day_at: dict[int, float] = field(default_factory=dict)


def note_watch_marks(text: str, now: float, timing: SoakTiming) -> list[str]:
    """Stamp first sightings of mod.loaded / day.rolled; return new print lines."""
    lines: list[str] = []
    body = text or ""
    if timing.boot_at is None and "mod.loaded " in body:
        timing.boot_at = now
        lines.append("soak.timing event=boot elapsed_sec=0.0")

    if timing.boot_at is None:
        return lines

    for raw in body.splitlines():
        line = raw.strip()
        if not line.startswith("day.rolled "):
            continue
        day = _day(_fields(line))
        if day <= 0 or day in timing.day_at:
            continue
        timing.day_at[day] = now
        elapsed = round(now - timing.boot_at, 1)
        lines.append(
            f"soak.timing event=day.rolled day={day} elapsed_sec={elapsed}"
        )
    return lines


def timing_complete(timing: SoakTiming, through_day: int = 5) -> bool:
    """True when day.rolled day=(through_day+1) was stamped (through_day finished)."""
    return timing.boot_at is not None and (through_day + 1) in timing.day_at


def format_timing(timing: SoakTiming, through_day: int = 5) -> str:
    """Summarize day spans. day1_to_dayN uses day.rolled day=(N+1) (N finished)."""
    if timing.boot_at is None:
        return "soak.timing day1_to_day5_sec=missing"

    parts: list[str] = []
    prev = timing.boot_at
    for day in range(2, through_day + 2):
        stamped = timing.day_at.get(day)
        if stamped is None:
            break
        # day.rolled day=2 finishes day 1 → label day1_sec
        finished = day - 1
        parts.append(f"day{finished}_sec={round(stamped - prev, 1)}")
        prev = stamped

    end = timing.day_at.get(through_day + 1)
    if end is None:
        parts.append(f"day1_to_day{through_day}_sec=missing")
    else:
        parts.append(
            f"day1_to_day{through_day}_sec={round(end - timing.boot_at, 1)}"
        )
    return "soak.timing " + " ".join(parts)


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


def _falsey(value: str) -> bool:
    return value.strip().lower() in ("false", "0", "no")


def session_from_last_boot(text: str) -> str:
    """Keep only the current boot: from the last mod.loaded line to EOF."""
    lines = (text or "").splitlines()
    start = 0
    for index, raw in enumerate(lines):
        if raw.strip().startswith("mod.loaded "):
            start = index
    return "\n".join(lines[start:])


# 10.6d.3 evidence gates. Values mirror doctrine 07; tests hold them equal.
RAW_FIELDS = ("avail", "need", "reserve", "rawCapBy")
RAW_CAPS = ("none", "cash_reserve", "pallet_space", "burn_cap", "mov", "debt_limit")
SCALE_REASONS = ("censored", "capacity", "marketing")
TRACE_KEEP = 7
TRACE_PINS = 10
_PEAK_SOURCES = ("actual_hourReports", "spawn_fallback")
_MKT_FIELDS = ("peak", "floor90", "promo", "fitted")
_MKT_EXTRA = {"cover": ("dailyCost", "gain"), "supply_runway": ("onHand", "need")}
_PROJ_FIELDS = ("rawBurn", "projBurn", "scaleReason")
_GATED = frozenset((
    "marketing.held", "marketing.started", "health.check", "factory.raw.capped", "factory.raw.ordered",
    "loan.skipped", "restock.ordered", "contract.bridge", "route.refreshed",
    "day.rolled", "sidecar.rolled", "sidecar.failed",
))


def _evidence_fault(event: str, row: dict[str, str]) -> tuple[str, str] | None:
    """(reason, detail) for one gated line, or None."""
    def need(names):
        gone = next((n for n in names if not row.get(n)), None)
        return ("evidence_missing", f"{event}.{gone}") if gone else None

    def bad(name):
        return ("evidence_invalid", f"{event}.{name}")

    if event == "sidecar.failed":
        return ("sidecar_failed", row.get("where", "unknown"))
    if event == "sidecar.rolled":
        fault = need(("kept", "purged", "pinned"))
        if fault:
            return fault
        if _num(row, "kept") > TRACE_KEEP:
            return ("sidecar_retention", "kept")
        return ("sidecar_retention", "pinned") if _num(row, "pinned") > TRACE_PINS else None
    if event in ("marketing.held", "marketing.started"):
        fault = need(_MKT_FIELDS + _MKT_EXTRA.get(row.get("reason", ""), ()) + ("peakSrc", "spawnPeak"))
        return fault or (None if row["peakSrc"] in _PEAK_SOURCES else bad("peakSrc"))
    if event == "health.check":
        fault = need(("mktMissFloor", "mktMissCap", "status"))
        return fault or (bad("status") if _num(row, "mktMissFloor") > 0 and row["status"] != "fail" else None)
    if event == "factory.raw.ordered":
        return bad("rawCapBy") if "rawCapBy" in row and row["rawCapBy"] not in RAW_CAPS else None
    if event == "factory.raw.capped":
        fault = need(RAW_FIELDS)
        if fault:
            return fault
        if row["rawCapBy"] not in RAW_CAPS or row["rawCapBy"] == "none":
            return bad("rawCapBy")
        total = _num(row, "needTotal" if "needTotal" in row else "need")
        # Values are rounded to cents, so equality can be a real clip.
        return bad("avail") if row["rawCapBy"] == "cash_reserve" and _num(row, "avail") > total else None
    if event == "loan.skipped":
        return need(("reason", "reserve", "loanPayDay", "avail", "need"))
    if event in ("restock.ordered", "contract.bridge", "route.refreshed"):
        fault = need(("from", "target")) if event == "route.refreshed" else None
        if fault or not any(n in row for n in _PROJ_FIELDS):
            return fault
        fault = need(_PROJ_FIELDS)
        return fault or (None if set(row["scaleReason"].split(",")) <= set(SCALE_REASONS) else bad("scaleReason"))
    return None


def evidence_fault(parsed: ParsedLog, watching: bool = False) -> tuple[str, int, str] | None:
    """First (reason, day, detail) among the gated lines of a routed run."""
    rows = parsed.evidence[:-1] if watching and parsed.evidence_open_tail else parsed.evidence
    rolls = [_day(r) for e, r in parsed.evidence if e == "day.rolled"]
    closed = {_day(r) for e, r in rows if e == "sidecar.rolled"}
    for event, row in rows:
        fault = _evidence_fault(event, row)
        if fault:
            return (fault[0], _day(row) or parsed.max_day, fault[1])
    # A watcher can poll between day.rolled and sidecar.rolled.
    for day in rolls[:-1] if watching else rolls:
        if day not in closed:
            return ("sidecar_gap", day, "sidecar.rolled")
    return None


def parse_log(text: str) -> ParsedLog:
    parsed = ParsedLog()
    routed = False
    for raw in (text or "").splitlines():
        line = raw.strip()
        if not line:
            continue
        fields = _fields(line)
        day = _day(fields)
        parsed.evidence_open_tail = False
        if line.startswith("sidecar.opened "):
            routed = True
            parsed.evidence = []
        elif line.startswith(("sidecar.failed ", "mod.loaded ")):
            routed = routed and not line.startswith("mod.loaded ")
            if line.startswith("sidecar.failed "):
                parsed.evidence.append(("sidecar.failed", fields))
        elif routed:
            event = line.split(" ", 1)[0]
            if event in _GATED:
                parsed.evidence.append((event, fields))
                parsed.evidence_open_tail = True
        clock_line = not line.startswith("routes.written ")
        if clock_line and day > 0 and (parsed.first_day == 0 or day < parsed.first_day):
            parsed.first_day = day
        if clock_line and day > parsed.max_day:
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

        if line.startswith("crash.caught "):
            parsed.crashes.append(fields)
            continue

        if line.startswith("cashier.missed "):
            parsed.cashier_misses.append(fields)
            continue

        if line.startswith("cleaner.missed "):
            parsed.cleaner_misses.append(fields)
            continue

        if line.startswith("ops.verified "):
            parsed.ops_verified.append(fields)
            continue

        if line.startswith("staff.held "):
            parsed.staff_held.append(fields)
            continue

        if line.startswith("time.idle "):
            parsed.time_idles.append(fields)
            continue

        if line.startswith("time.advanced "):
            parsed.time_advances.append(fields)
            continue

        if line.startswith("time.rearm.storm "):
            parsed.rearm_storms.append(fields)
            continue

        if line.startswith("intro.continued "):
            parsed.intro_continued = True
            continue

        if line.startswith("intro.closed "):
            parsed.intro_closed = True
            continue

        if line.startswith("intro.started "):
            parsed.intro_started = True
            continue

        if line.startswith("day.rolled "):
            parsed.day_rolls.append(fields)
            if day > parsed.max_day:
                parsed.max_day = day
            continue

        if line.startswith("perf.summary "):
            parsed.perf_summaries.append(fields)
            continue

        if line.startswith("building.rented "):
            if day:
                parsed.rented_days.add(day)
            continue

        if line.startswith("autopilot.day "):
            parsed.autopilot_days.append(fields)
            continue

    if (text or "").endswith("\n"):
        parsed.evidence_open_tail = False
    return parsed


def _bridge_crash(parsed: ParsedLog) -> bool:
    for crash in parsed.crashes:
        where = crash.get("where", "")
        if any(token in where for token in _BRIDGE_CRASH_WHERE):
            return True
    return False


def _scene_load_crash(parsed: ParsedLog) -> bool:
    for crash in parsed.crashes:
        where = crash.get("where", "")
        if any(token in where for token in _SCENE_CRASH_WHERE):
            return True
    return False


def _cashier_exception_miss(parsed: ParsedLog) -> bool:
    return any(miss.get("reason") == "exception" for miss in parsed.cashier_misses)


def _verify_lost(parsed: ParsedLog) -> bool:
    return any(_falsey(row.get("kept", "")) for row in parsed.ops_verified)


def _frame0_cleaner_miss(parsed: ParsedLog) -> bool:
    return any(
        miss.get("reason") == "ops-station-not-initialized-frame0"
        for miss in parsed.cleaner_misses
    )


def _ghost_headcount(parsed: ParsedLog) -> bool:
    return any(_num(row, "employees") >= 1 for row in parsed.staff_held)


def _span_days(span: str) -> float:
    raw = (span or "").strip().lower()
    if raw.endswith("d"):
        raw = raw[:-1]
    try:
        return float(raw)
    except (TypeError, ValueError):
        return 0.0


def _finished_day_from_roll(row: dict[str, str]) -> int:
    """day.rolled day=N finishes in-game day N-1."""
    return _day(row) - 1


def mean(values: list[float]) -> float:
    if not values:
        return 0.0
    return sum(values) / len(values)


def _wall_sample_day_ok(day: int, parsed: ParsedLog, from_checkpoint: bool) -> bool:
    """Day-1 soaks keep calendar Day 2+. Checkpoint soaks start after the load day."""
    if from_checkpoint and parsed.first_day > 0:
        return day > parsed.first_day
    return day >= 2


def day2_plus_wall_samples(
    parsed: ParsedLog,
    from_checkpoint: bool = False,
) -> list[float]:
    """Day 2+ wall seconds. Prefer skipActive when the skip flag actually armed.

    A day that never sets the skip flag still records its wall in skipHeld.
    All-zero skipActive must not average to a fake 0s pass.
    Checkpoint loads drop the load day and any day with skipHeld > 0.
    """
    skip_active: list[float] = []
    skip_held: list[float] = []
    for row in parsed.perf_summaries:
        day = _day(row)
        if not _wall_sample_day_ok(day, parsed, from_checkpoint):
            continue
        if from_checkpoint and _num(row, "skipHeld") > 0:
            continue
        if "skipActive" in row:
            skip_active.append(_num(row, "skipActive"))
        if "skipHeld" in row:
            skip_held.append(_num(row, "skipHeld"))
    if skip_active and any(sample > 0 for sample in skip_active):
        return skip_active
    if skip_held and any(sample > 0 for sample in skip_held):
        return skip_held
    if skip_active:
        return skip_active

    walls: list[float] = []
    for row in parsed.day_rolls:
        finished = _finished_day_from_roll(row)
        if not _wall_sample_day_ok(finished, parsed, from_checkpoint) or "wallSec" not in row:
            continue
        walls.append(_num(row, "wallSec"))
    return walls


def two_part_gate(version: str) -> bool:
    """Full-window mean, stall, and mod budget start at public 1.25.42."""
    return _version_parts(version) >= TwoPartSince


def wall_limit(parsed: ParsedLog, from_checkpoint: bool = False) -> float:
    if two_part_gate(parsed.version) and from_checkpoint:
        return CheckpointMaxDayWallSec
    return MaxDayWallSec


def mod_budget(from_checkpoint: bool = False) -> float:
    """Day-1 keeps the n=13 lock. Checkpoint mini-wins use the n=6 lock."""
    if from_checkpoint:
        return CheckpointMaxModMs
    return MaxModMs


def wall_min_samples(
    parsed: ParsedLog,
    from_checkpoint: bool = False,
    min_samples: int = MinWallAvgSamples,
) -> int:
    if not two_part_gate(parsed.version):
        return min_samples
    need = FullWindowCheckpointSamples if from_checkpoint else FullWindowDay1Samples
    if min_samples != MinWallAvgSamples:
        return max(min_samples, need)
    return need


def wall_stall(samples: list[float]) -> bool:
    """True when two finished days in a row each take more than 20 s."""
    run = 0
    for sample in samples:
        if sample > StallDaySec:
            run += 1
            if run >= 2:
                return True
        else:
            run = 0
    return False


def day2_plus_mod_samples(
    parsed: ParsedLog,
    from_checkpoint: bool = False,
) -> list[float]:
    """modMs on the same days as the wall samples."""
    mods: list[float] = []
    for row in parsed.perf_summaries:
        day = _day(row)
        if not _wall_sample_day_ok(day, parsed, from_checkpoint):
            continue
        if from_checkpoint and _num(row, "skipHeld") > 0:
            continue
        mods.append(_num(row, "modMs"))
    return mods


def wall_avg_over_hwm(
    samples: list[float],
    max_mean: float = MaxDayWallSec,
    min_samples: int = MinWallAvgSamples,
) -> bool:
    """True when enough Day 2+ samples exist and their mean exceeds max_mean."""
    if len(samples) < min_samples:
        return False
    return mean(samples) > max_mean


def soak_rates(parsed: ParsedLog) -> list[float]:
    """Rates from long soak SkipTime lines (span days >= 7)."""
    rates: list[float] = []
    for row in parsed.time_advances:
        if _span_days(row.get("span", "")) < 7:
            continue
        rates.append(_num(row, "rate"))
    return rates


def wall_check(
    parsed: ParsedLog,
    max_mean: float = MaxDayWallSec,
    min_samples: int = MinWallAvgSamples,
    min_rate: float = MinSoakRate,
    from_checkpoint: bool = False,
) -> Judgment:
    """Post-run foundational clock check against a real ceo.log session.

    Reads perf.summary skipActive (Day 2+) and time.advanced rate. Fails when
    the Day 2+ mean drifts over max_mean, rate is below min_rate, or samples
    are too few to judge. A single-day spike alone does not fail.
    """
    version = parsed.version
    rates = soak_rates(parsed)
    if rates and min(rates) < min_rate:
        return Judgment("fail", "slow_clock", parsed.max_day, parsed.max_sales, version)

    samples = day2_plus_wall_samples(parsed, from_checkpoint=from_checkpoint)
    if two_part_gate(version) and wall_stall(samples):
        return Judgment("fail", "slow_clock", parsed.max_day, parsed.max_sales, version)

    need = wall_min_samples(parsed, from_checkpoint=from_checkpoint, min_samples=min_samples)
    if len(samples) < need:
        return Judgment(
            "pending",
            "wall_samples",
            parsed.max_day,
            parsed.max_sales,
            version,
        )

    limit = max_mean
    if two_part_gate(version) and max_mean == MaxDayWallSec:
        limit = wall_limit(parsed, from_checkpoint=from_checkpoint)
    avg = mean(samples)
    if avg > limit:
        return Judgment("fail", "slow_clock", parsed.max_day, parsed.max_sales, version)

    if two_part_gate(version):
        mods = day2_plus_mod_samples(parsed, from_checkpoint=from_checkpoint)
        if mods and mean(mods) > mod_budget(from_checkpoint):
            return Judgment("fail", "slow_mod", parsed.max_day, parsed.max_sales, version)

    return Judgment("pass", "wall", parsed.max_day, parsed.max_sales, version)


def format_wall_report(parsed: ParsedLog, from_checkpoint: bool = False) -> str:
    """Human/agent line: Day 2+ wall samples from the log (post-run / soak)."""
    samples = day2_plus_wall_samples(parsed, from_checkpoint=from_checkpoint)
    rates = soak_rates(parsed)
    rate_bit = f" rate={min(rates):g}" if rates else " rate=missing"
    limit = wall_limit(parsed, from_checkpoint=from_checkpoint)
    mods = day2_plus_mod_samples(parsed, from_checkpoint=from_checkpoint)
    mod_bit = ""
    if two_part_gate(parsed.version) and mods:
        mod_bit = f" meanMod={mean(mods):.2f} max_mod={mod_budget(from_checkpoint):g}"
    if not samples:
        return (
            f"soak.wall status=pending reason=no_samples n=0 mean=missing"
            f"{rate_bit} max_mean={limit:g}{mod_bit} version={parsed.version or 'missing'}"
        )

    avg = mean(samples)
    status = "pass"
    reason = "wall"
    need = wall_min_samples(parsed, from_checkpoint=from_checkpoint)
    if two_part_gate(parsed.version) and wall_stall(samples):
        status = "fail"
        reason = "slow_clock"
    elif len(samples) < need:
        status = "pending"
        reason = "wall_samples"
    elif avg > limit:
        status = "fail"
        reason = "slow_clock"
    elif rates and min(rates) < MinSoakRate:
        status = "fail"
        reason = "slow_clock"
    elif two_part_gate(parsed.version) and mods and mean(mods) > mod_budget(from_checkpoint):
        status = "fail"
        reason = "slow_mod"

    sample_txt = ",".join(f"{s:g}" for s in samples)
    return (
        f"soak.wall status={status} reason={reason} n={len(samples)} "
        f"mean={avg:.2f} max={max(samples):g} samples={sample_txt}"
        f"{rate_bit} max_mean={limit:g}{mod_bit} "
        f"version={parsed.version or 'missing'}"
    )


@dataclass(frozen=True)
class ContinueClock:
    status: str
    reason: str
    day: int = 0
    n: int = 0
    roll_max: float = 0.0
    tick_max: float = 0.0
    jump: float = 0.0
    wall_mean: float = 0.0
    version: str = ""


def _full_perf_days(parsed: ParsedLog) -> list[dict[str, str]]:
    """Finished fast-forward days that recorded phase sums. A held continue day is not one."""
    rows = []
    for row in parsed.perf_summaries:
        if "bizMs" not in row and "rollMs" not in row:
            continue
        if _num(row, "skipHeld") > 0 or _num(row, "skipActive") <= 0:
            continue
        rows.append(row)
    rows.sort(key=_day)
    return rows


def _tick_ms(row: dict[str, str]) -> float:
    return _num(row, "fastMs") + _num(row, "bizMs")


def _staff_on(parsed: ParsedLog) -> dict[int, int]:
    latest: dict[int, int] = {}
    for row in parsed.staff_held:
        day = _day(row)
        if day <= 0 or "employees" not in row:
            continue
        latest[day] = int(_num(row, "employees"))
    return latest


def _empire_grew(day: int, prev_day: int, staff: dict[int, int], rented: set[int]) -> bool:
    if day in rented:
        return True
    if day not in staff or prev_day not in staff:
        return True
    return staff[day] > staff[prev_day]


def continue_clock(parsed: ParsedLog) -> ContinueClock:
    """Continue clock. Wall mean is reported by format_continue_report and does not fail.

    Rate under MinSoakRate and time.idle reason=slow still fail. A full day whose
    roll exceeds MaxRollMs fails. Our tick (fastMs + bizMs) jumping more than
    MaxTickJumpMs fails when that day added no staff and rented no building.
    """
    version = parsed.version or ""
    rates = soak_rates(parsed)
    if rates and min(rates) < MinSoakRate:
        return ContinueClock("fail", "slow_clock", parsed.max_day, version=version)
    if any(row.get("reason") == "slow" for row in parsed.time_idles):
        return ContinueClock("fail", "slow_clock", parsed.max_day, version=version)

    rows = _full_perf_days(parsed)
    if not rows:
        return ContinueClock("pending", "log_samples", parsed.max_day, version=version)

    staff = _staff_on(parsed)
    roll_max = 0.0
    tick_max = 0.0
    jump = 0.0
    prev_tick = None
    prev_day = 0
    fail_reason = ""
    fail_day = 0
    for row in rows:
        day = _day(row)
        roll = _num(row, "rollMs")
        tick = _tick_ms(row)
        roll_max = max(roll_max, roll)
        tick_max = max(tick_max, tick)
        if prev_tick is not None:
            delta = tick - prev_tick
            if delta > jump:
                jump = delta
            if (
                not fail_reason
                and delta > MaxTickJumpMs
                and not _empire_grew(day, prev_day, staff, parsed.rented_days)
            ):
                fail_reason = "tick_jump"
                fail_day = day
        if not fail_reason and roll > MaxRollMs:
            fail_reason = "roll"
            fail_day = day
        prev_tick = tick
        prev_day = day

    walls = [_num(row, "skipActive") for row in rows]
    wall_mean = mean(walls)
    last = _day(rows[-1])
    if fail_reason:
        return ContinueClock(
            "fail",
            fail_reason,
            fail_day,
            len(rows),
            roll_max,
            tick_max,
            jump,
            wall_mean,
            version,
        )
    return ContinueClock(
        "pass",
        "tick",
        last,
        len(rows),
        roll_max,
        tick_max,
        jump,
        wall_mean,
        version,
    )


def format_continue_report(parsed: ParsedLog) -> str:
    clock = continue_clock(parsed)
    return (
        f"soak.log status={clock.status} reason={clock.reason} "
        f"day={clock.day} n={clock.n} rollMax={clock.roll_max:.0f} "
        f"tickMax={clock.tick_max:.0f} jump={clock.jump:.0f} "
        f"wallMean={clock.wall_mean:.2f} max_roll_ms={MaxRollMs:g} "
        f"max_tick_jump_ms={MaxTickJumpMs:g} "
        f"version={clock.version or 'missing'}"
    )


def watch_day_spans(
    timing: SoakTiming,
    from_checkpoint: bool = False,
    load_day: int = 1,
) -> list[float]:
    """Finished Day 2+ poll spans from --watch stamps."""
    if timing.boot_at is None or not timing.day_at:
        return []
    spans: list[float] = []
    prev = timing.boot_at
    for day in sorted(timing.day_at):
        stamped = timing.day_at[day]
        finished = day - 1
        span = stamped - prev
        prev = stamped
        if from_checkpoint and load_day > 0:
            if finished <= load_day:
                continue
        elif finished < 2:
            continue
        spans.append(span)
    return spans


def watch_day_avg_over_hwm(
    timing: SoakTiming,
    from_checkpoint: bool = False,
    load_day: int = 1,
    version: str = "",
) -> bool:
    """True when Day 2+ watch poll-span mean exceeds the wall ceiling."""
    spans = watch_day_spans(timing, from_checkpoint=from_checkpoint, load_day=load_day)
    if two_part_gate(version):
        if wall_stall(spans):
            return True
        need = FullWindowCheckpointSamples if from_checkpoint else FullWindowDay1Samples
        limit = CheckpointMaxDayWallSec if from_checkpoint else MaxDayWallSec
        return wall_avg_over_hwm(spans, max_mean=limit, min_samples=need)
    return wall_avg_over_hwm(spans)


def watch_day_over_hwm(timing: SoakTiming) -> bool:
    """Compat alias — average HWM, not a single-day spike."""
    return watch_day_avg_over_hwm(timing)


def _slow_clock(parsed: ParsedLog, from_checkpoint: bool = False) -> bool:
    if any(row.get("reason") == "slow" for row in parsed.time_idles):
        return True
    for row in parsed.time_advances:
        if _span_days(row.get("span", "")) < 7:
            continue
        if _num(row, "rate") < MinSoakRate:
            return True
    samples = day2_plus_wall_samples(parsed, from_checkpoint=from_checkpoint)
    if two_part_gate(parsed.version):
        if wall_stall(samples):
            return True
        need = wall_min_samples(parsed, from_checkpoint=from_checkpoint)
        if wall_avg_over_hwm(
            samples,
            max_mean=wall_limit(parsed, from_checkpoint=from_checkpoint),
            min_samples=need,
        ):
            return True
        return False
    if wall_avg_over_hwm(samples):
        return True
    return False


def _roll_closed(parsed: ParsedLog, rolled: int) -> bool:
    """True when perf.summary for the finished day shows the roll completed."""
    finished = rolled - 1
    return any(_day(row) == finished for row in parsed.perf_summaries)


def _autopilot_roll_applies(version: str) -> bool:
    """Roll-time autopilot must run during SkipTime from 1.24.1 (10.4 re-cut).

    Earlier human PASS logs (18.x / 1.22.x / 1.23.x) had no autopilot.day, so the check starts here.
    """
    return _version_parts(version) >= (1, 24, 1)


def _version_parts(version: str) -> tuple[int, ...]:
    parts: list[int] = []
    for piece in (version or "").split("."):
        try:
            parts.append(int(piece))
        except (TypeError, ValueError):
            break
    return tuple(parts)


def _intro_gate_applies(version: str) -> bool:
    """Hands-off intro dismiss ships with public 1.21.2.2+."""
    return _version_parts(version) >= (1, 21, 2, 2)


def _continue_gate_applies(version: str) -> bool:
    """Grey Continue re-landed at public 1.21.10 (18.2b.5)."""
    return _version_parts(version) >= (1, 21, 10)


def _sales_fail_day(parsed: ParsedLog, day_limit: int, from_checkpoint: bool) -> int:
    """Day-1 soaks fail at calendar day_limit. Checkpoint loads fail day_limit days after the load day."""
    if from_checkpoint and parsed.first_day > 0:
        return parsed.first_day + day_limit
    return day_limit


def judge_parsed(
    parsed: ParsedLog,
    day_limit: int = 6,
    expect_version: str | None = None,
    staffed_min_day: int = 3,
    hire_fail_count: int = 3,
    from_checkpoint: bool = False,
    require_boot: bool = False,
) -> Judgment:
    version = parsed.version
    # Watch may start before the game: no mod.loaded yet stays pending, not wrong_version.
    if expect_version and version and version != expect_version:
        return Judgment("fail", "wrong_version", parsed.max_day, parsed.max_sales, version)

    # Hard defects outrank sales — a CashierBridge NRE is never a green soak.
    if _bridge_crash(parsed) or _cashier_exception_miss(parsed):
        return Judgment(
            "fail",
            "cashier_exception",
            parsed.max_day,
            parsed.max_sales,
            version,
        )

    if _scene_load_crash(parsed):
        return Judgment(
            "fail",
            "scene_load_exception",
            parsed.max_day,
            parsed.max_sales,
            version,
        )

    if _slow_clock(parsed, from_checkpoint=from_checkpoint):
        return Judgment(
            "fail",
            "slow_clock",
            parsed.max_day,
            parsed.max_sales,
            version,
        )

    if two_part_gate(version):
        samples = day2_plus_wall_samples(parsed, from_checkpoint=from_checkpoint)
        need = wall_min_samples(parsed, from_checkpoint=from_checkpoint)
        mods = day2_plus_mod_samples(parsed, from_checkpoint=from_checkpoint)
        if len(samples) >= need and mods and mean(mods) > mod_budget(from_checkpoint):
            return Judgment(
                "fail",
                "slow_mod",
                parsed.max_day,
                parsed.max_sales,
                version,
            )

    if parsed.rearm_storms:
        return Judgment(
            "fail",
            "rearm_storm",
            parsed.max_day,
            parsed.max_sales,
            version,
        )

    if _continue_gate_applies(version) and parsed.intro_closed:
        return Judgment(
            "fail",
            "intro_closed",
            parsed.max_day,
            parsed.max_sales,
            version,
        )

    if _frame0_cleaner_miss(parsed):
        return Judgment(
            "fail",
            "frame0_cleaner_miss",
            parsed.max_day,
            parsed.max_sales,
            version,
        )

    # Ghost / verify-lost only when the store never sold (selling store with a
    # later kept=true recovery is not this cliff).
    if parsed.max_sales <= 0 and _verify_lost(parsed) and _ghost_headcount(parsed):
        return Judgment(
            "fail",
            "ghost_staff",
            parsed.max_day,
            parsed.max_sales,
            version,
        )

    if parsed.max_sales <= 0 and _verify_lost(parsed):
        return Judgment(
            "fail",
            "ops_verify_lost",
            parsed.max_day,
            parsed.max_sales,
            version,
        )

    # The playbook (open / where / money) runs only through autopilot.day. A roll past day 2
    # with none means Store #2 can never open, even when Store #1 sells.
    # The clock is day.rolled. routes.written day= is the delivery day and can land
    # before autopilot.day on the same roll.
    rolled = max((_day(row) for row in parsed.day_rolls), default=0)
    if (
        _autopilot_roll_applies(version)
        and rolled >= 3
        and not parsed.autopilot_days
    ):
        # Watch polls mid-roll: day.rolled lands before autopilot.day.
        # Stay pending until perf.summary closes that roll.
        if require_boot and not _roll_closed(parsed, rolled):
            return Judgment(
                "pending",
                "waiting_for_sales",
                rolled,
                parsed.max_sales,
                version,
            )
        return Judgment(
            "fail",
            "autopilot_absent",
            rolled,
            parsed.max_sales,
            version,
        )

    fault = evidence_fault(parsed, watching=require_boot)
    if fault:
        return Judgment("fail", fault[0], fault[1], parsed.max_sales, version)

    if parsed.first_sales_day > 0 and parsed.first_sales > 0:
        if expect_version and not version:
            return Judgment("fail", "wrong_version", parsed.max_day, parsed.max_sales, version)
        if not from_checkpoint and _intro_gate_applies(version) and not parsed.intro_started:
            return Judgment(
                "fail",
                "intro_start",
                parsed.first_sales_day,
                parsed.first_sales,
                version,
            )
        if not from_checkpoint and _continue_gate_applies(version) and not parsed.intro_continued:
            return Judgment(
                "fail",
                "intro_continue",
                parsed.first_sales_day,
                parsed.first_sales,
                version,
            )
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

    sales_fail_day = _sales_fail_day(parsed, day_limit, from_checkpoint)
    hires_after_open = [h for h in parsed.hires if _day(h) >= 2]
    if (
        parsed.max_day >= sales_fail_day
        and parsed.max_sales <= 0
        and len(hires_after_open) >= hire_fail_count
    ):
        return Judgment("fail", "hire_no_sales", parsed.max_day, parsed.max_sales, version)

    if parsed.max_day >= sales_fail_day and parsed.max_sales <= 0:
        return Judgment("fail", "no_sales", parsed.max_day, parsed.max_sales, version)

    return Judgment("pending", "waiting_for_sales", parsed.max_day, parsed.max_sales, version)


def judge_log(
    text: str,
    day_limit: int = 6,
    expect_version: str | None = None,
    staffed_min_day: int = 3,
    hire_fail_count: int = 3,
    require_boot: bool = False,
    from_checkpoint: bool = False,
) -> Judgment:
    """Judge a ceo.log slice.

    require_boot=True (watch mode): stay pending until a mod.loaded appears in
    this slice. That lets --watch start before the game without scoring old sales.
    from_checkpoint=True: a named cp_* load has no new-game intro; sales still lock.
    """
    if require_boot and "mod.loaded " not in (text or ""):
        return Judgment("pending", "waiting_for_boot", 0, 0.0, "")

    body = session_from_last_boot(text) if require_boot else text
    if require_boot and text.endswith("\n"):
        body += "\n"
    return judge_parsed(
        parse_log(body),
        day_limit=day_limit,
        expect_version=expect_version,
        staffed_min_day=staffed_min_day,
        hire_fail_count=hire_fail_count,
        from_checkpoint=from_checkpoint,
        require_boot=require_boot,
    )


def format_judgment(result: Judgment) -> str:
    return (
        f"soak.judge status={result.status} reason={result.reason} "
        f"day={result.max_day} sales={result.max_sales} version={result.version or 'missing'}"
    )
