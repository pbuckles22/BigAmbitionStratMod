"""10.6d.3 offline reader for trace/ and analytics/ sidecars (doctrine 07).

Read-only. `merge` puts trace rows back where their ceo.log marker sits, so the
order-sensitive hub monitor and log audit see the original sequence.
"""

from __future__ import annotations

import csv
import gzip
import io
import json
import re
import zlib
from collections import defaultdict
from pathlib import Path

KEEP_DAYS = 7
MAX_PINNED = 10
BUDGET_KB = 5
JOIN_KEYS = ("schema", "run_id", "ts_utc")
MOVED = ("hub.stock", "store.stock", "store.register", "route.plan", "import.sku",
         "factory.stock", "truck.stock", "store.sold", "stock.delta")
_HIDDEN = {"schema", "run_id", "ts_utc", "event", "snap", "version"}
_TOKEN = re.compile(r"(\w+)=(\S+)")
_DAY_FILE = re.compile(r"^day-(\d+)\.jsonl$")


def fields(line: str) -> dict:
    return dict(_TOKEN.findall(line))


def _int(row, key) -> int:
    try:
        return int(row.get(key, 0))
    except (TypeError, ValueError):
        return 0


def find(path: Path):
    """The file, its gzipped form, or None."""
    for p in (path, path.with_name(path.name + ".gz")):
        if p.is_file():
            return p
    return None


def read_text(path: Path) -> str:
    data = Path(path).read_bytes()
    if Path(path).suffix == ".gz":
        data = gzip.decompress(data)
    return data.decode("utf-8-sig", errors="replace")


def read_jsonl(path: Path, live: bool = False):
    """(rows, broken count). A live reader ignores an unfinished last line."""
    text = read_text(path)
    if live and text and not text.endswith("\n"):
        text = text[:text.rfind("\n") + 1]
    rows, broken = [], 0
    for line in text.split("\n"):
        if not line.strip():
            continue
        try:
            row = json.loads(line)
        except ValueError:
            row = None
        if isinstance(row, dict):
            rows.append(row)
        else:
            broken += 1
    return rows, broken


def read_csv(path: Path, live: bool = False):
    text = read_text(path)
    if live and text and not text.endswith("\n"):
        text = text[:text.rfind("\n") + 1]
    reader = csv.DictReader(io.StringIO(text))
    return list(reader.fieldnames or []), list(reader)


def day_files(folder: Path) -> dict:
    if not folder.is_dir():
        return {}
    found = ((_DAY_FILE.match(p.name), p) for p in folder.iterdir())
    return {int(m.group(1)): p for m, p in found if m}


def _events(text: str):
    """[(event, fields)] from the last sidecar.opened on."""
    at = (text or "").rfind("sidecar.opened ")
    if at < 0:
        return []
    out = []
    for line in text[at:].splitlines():
        line = line.strip()
        if line:
            out.append((line.split(" ", 1)[0], line))
    return out


def _of(events, name) -> list:
    return [fields(line) for e, line in events if e == name]


def _as_line(row: dict) -> str:
    body = " ".join(f"{k}={' '.join(str(v).splitlines())}" for k, v in row.items() if k not in _HIDDEN)
    return f"{row['event']} version={row.get('version', '')} {body}"


def merge(text: str, root) -> str:
    """Replace each sidecar.snapshot marker with its trace rows or a sidecar.lost line."""
    if "sidecar.opened " not in (text or ""):
        return text
    trace = Path(root) / "trace"
    files = {**day_files(trace / "pinned"), **day_files(trace)}
    lines = text.splitlines()
    start = max(i for i, ln in enumerate(lines) if ln.strip().startswith("sidecar.opened "))
    run = fields(lines[start]).get("run_id", "")
    today = max((_int(fields(ln), "day") for ln in lines[start:] if ln.strip().startswith("day.rolled ")), default=0)
    cache: dict = {}

    def snaps(day):
        if day not in cache:
            got = defaultdict(list)
            try:
                rows = read_jsonl(files[day], live=True)[0] if day in files else []
            except OSError:
                rows = []
            for r in rows:
                if r.get("run_id") == run and r.get("event") in MOVED:
                    got[_int(r, "snap")].append(_as_line(r))
            cache[day] = got
        return cache[day]

    out = lines[:start]
    for ln in lines[start:]:
        if not ln.strip().startswith("sidecar.snapshot "):
            out.append(ln)
            continue
        mark = fields(ln)
        day, want = _int(mark, "day"), _int(mark, "rows")
        rows = snaps(day).get(_int(mark, "snap"), [])
        if len(rows) == want:
            out += rows or [ln.replace("sidecar.snapshot", "sidecar.empty", 1)]
        else:
            why = "purged" if day < today - KEEP_DAYS else "missing"
            out.append(ln.replace("sidecar.snapshot", "sidecar.lost", 1) + f" why={why}")
    return "\n".join(out) + ("\n" if text.endswith("\n") else "")


def _keyed(row, run) -> bool:
    return all(row.get(k) not in (None, "") for k in JOIN_KEYS) and row.get("run_id") == run


def check(text: str, root, live: bool = False):
    """None for an unrouted log, else (status, reason, day, detail, facts)."""
    events = _events(text)
    if not events:
        return None
    root = Path(root)
    opened = fields(events[0][1])
    run = opened.get("run_id", "")
    rolls = _of(events, "sidecar.rolled")
    today = max((_int(r, "day") for r in rolls), default=_int(opened, "day"))
    facts = {"trace_days": 0, "pinned": 0, "store_days": 0, "decisions": 0,
             "kb_day": sum(len(ln) + 1 for _, ln in events) / 1024 / len(rolls) if rolls else 0.0}

    def fail(reason, detail, day=today):
        return ("fail", reason, day, detail, facts)

    try:
        daily, dream = (find(root / "analytics" / n) for n in ("store_daily.csv", "dream_decisions.jsonl"))
        if not daily or not dream:
            return fail("sidecar_missing", "dream_decisions.jsonl" if daily else "store_daily.csv")
        kept, pinned = day_files(root / "trace"), day_files(root / "trace" / "pinned")
        facts["trace_days"], facts["pinned"] = len(kept), len(pinned)
        stale = sorted(d for d in kept if d < today - KEEP_DAYS)
        if stale or len(pinned) > MAX_PINNED:
            return fail("sidecar_retention", "trace" if stale else "pinned", stale[0] if stale else today)

        head, table = read_csv(daily, live)
        decisions, broken = read_jsonl(dream, live)
        facts["store_days"], facts["decisions"] = len(table), len(decisions)
        if any(k not in head for k in JOIN_KEYS) or not all(_keyed(r, run) for r in table):
            return fail("sidecar_keys", "store_daily.csv")
        if broken or not all(_keyed(r, run) for r in decisions):
            return fail("sidecar_keys", "dream_decisions.jsonl")
        if len(table) < sum(_int(r, "stores") for r in rolls):
            return fail("sidecar_missing", "store_daily.csv")
        if len(decisions) < sum(_int(r, "decisions") for r in rolls):
            return fail("sidecar_missing", "dream_decisions.jsonl")

        counts = {}
        for day, path in {**pinned, **kept}.items():
            rows, broken = read_jsonl(path, live)
            if broken or not all(_keyed(r, run) for r in rows):
                return fail("sidecar_keys", path.name, day)
            for r in rows:
                if r.get("event") in MOVED:
                    counts[_int(r, "snap")] = counts.get(_int(r, "snap"), 0) + 1
        for mark in _of(events, "sidecar.snapshot"):
            day = _int(mark, "day")
            if day >= today - KEEP_DAYS and counts.get(_int(mark, "snap"), 0) < _int(mark, "rows"):
                return fail("sidecar_missing", f"day-{day:04d}.jsonl", day)
    except (OSError, EOFError, zlib.error, csv.Error) as err:
        return fail("sidecar_missing", type(err).__name__)
    return ("pass", "evidence", today, "none", facts)


def report(soak, text: str, root, live: bool = False):
    """(soak.evidence line, fault or None) for a routed log; ("", None) otherwise."""
    body = soak.session_from_last_boot(text or "")
    if "sidecar.opened " not in body and "sidecar.failed " not in body:
        return "", None
    if live and (text or "").endswith("\n"):
        body += "\n"
    parsed = soak.parse_log(body)
    fault = soak.evidence_fault(parsed, watching=live)
    tail = ""
    if not fault:
        got = check(body, root, live)
        if got and live and got[0] == "fail":
            # The game may have purged a day after this text was read.
            try:
                got = check(soak.session_from_last_boot(read_text(Path(root) / "ceo.log")), root, live) or got
            except OSError:
                pass
        if got:
            status, reason, day, detail, f = got
            fault = (reason, day, detail) if status == "fail" else None
            tail = (f" trace_days={f['trace_days']} pinned={f['pinned']} store_days={f['store_days']}"
                    f" decisions={f['decisions']} kb_day={f['kb_day']:.1f}")
            if f["kb_day"] > BUDGET_KB:
                tail += " warn=log_budget"
    reason, day, detail = fault or ("evidence", parsed.max_day, "none")
    status = "fail" if fault else "pass"
    return f"soak.evidence status={status} reason={reason} day={day} detail={detail} checked={len(parsed.evidence)}{tail}", fault


def score(text: str):
    """Walk-Soak hold: every day routed until the first purge. (status, reason, day)."""
    events = _events(text)
    if not events:
        return ("pending", "waiting_for_sidecar", 0)
    first = _int(fields(events[0][1]), "day")
    verdict = first + KEEP_DAYS + 1
    snapped, pins = set(), set()
    for event, line in events:
        if event not in MOVED and not event.startswith("sidecar."):
            continue
        row = fields(line)
        day = _int(row, "day")
        if event in MOVED:
            return ("fail", "sidecar_leak", day)
        if event == "sidecar.snapshot":
            snapped.add(day)
        elif event == "sidecar.pinned":
            pins.add(day)
        elif event == "sidecar.rolled":
            if day - 1 not in snapped:
                return ("fail", "sidecar_no_snapshot", day - 1)
            if _int(row, "stores") <= 0:
                return ("fail", "sidecar_no_stores", day)
            if any(row.get(k, "na") == "na" for k in ("debt", "dailyInterest", "reserve")):
                return ("fail", "sidecar_no_money", day)
            if day >= verdict:
                gone = first in pins and _int(row, "pinned") > 0
                if _int(row, "purged") <= 0 and not gone:
                    return ("fail", "sidecar_no_purge", day)
                return ("pass", "sidecar", day)
    return ("pending", "waiting_for_sidecar", 0)
