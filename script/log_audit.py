"""10.6d.1 offline DREAM log audit against doctrine 07.

Scores T3 summaries, then ceo.log, then trace/, then the .hsg save, and names
each gap. Every rule is anchored to a phrase in 07, and the enumerated values
are read from that file. Inputs are never written.
"""

from __future__ import annotations

import csv
import gzip
import io
import json
import re
import struct
import sys
import zlib
from collections import Counter, defaultdict
from dataclasses import asdict, dataclass, field
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hub_monitor  # noqa: E402
import sidecar  # noqa: E402
import soak_judge  # noqa: E402

DOCTRINE_PATH = Path(__file__).resolve().parents[1] / "doc" / "requirements" / "strategy" / "07_analytics_and_monitoring.md"
REPORT_NAME = "log_audit.md"
DATA_NAME = "log_audit.json"
TICKETS_NAME = "log_tickets.md"
UPGRADE = "10.6d.3"
MAX_SAVE_BYTES = 256 * 1024 * 1024

# rule -> (owner, phrase in 07 that the rule enforces)
RULES = {
    "t3_store_daily": (UPGRADE, "`store_daily.csv`"),
    "t3_dream_decisions": (UPGRADE, "`dream_decisions.jsonl`"),
    "t3_telemetry_columns": (UPGRADE, "additive `telemetry.csv` debt / reserve columns"),
    "run_manifest": ("10.6a.4g", "**Provenance.**"),
    "registry_role": ("10.6a.4h", "node role"),
    "registry_caps": ("unowned", "`PaperBagSource`, pallet / stop caps"),
    "snapshot_grain": ("10.6a.4g", "Every logistics snapshot records"),
    "snapshot_phases": ("10.6a.4g", "`post_roll`"),
    "canonical_identity": ("10.6a.4g", "**One canonical identity.**"),
    "explicit_zeroes": ("10.6a.4g", "**Explicit zeroes.**"),
    "restock_split": ("10.6a.4g", "start vs refresh vs zeroed vs held"),
    "import_flow": ("10.6a.4g", "per-SKU `import.sku.delivered`"),
    "truck_flow": ("10.6a.4g", "in-flight `truck.load` / `truck.stock`"),
    "flow_basis": ("unowned", "`basis=hook_exact` beats `inferred_delta`"),
    "open_hour": ("10.6a.4g", "`retail.open` only at `hour == openHour`"),
    "routes_refresh": ("10.6a.4g", "refresh `routes.csv` after `DropFeeds`"),
    "edge_diff": ("10.6a.4h", "Full generic `edge_diff`"),
    "orphan_tags": ("10.6a.4h", "are tagged `inherited_orphan`"),
    "foreign_flags": ("10.6a.4h", "Flag only **new** post-load foreign stock"),
    "marketing_evidence": ("10.6a.4i", "Marketing lands first"),
    "peak_source": ("10.6a.4i", "**Tag derived vs authoritative sources.**"),
    "health_gate": ("10.6a.4i", "`health.check` fails when this is"),
    "no_stubbed_zero": ("10.6a.4i", "**No stubbed zero.**"),
    "raw_cap_evidence": ("10.6a.4d", "When a factory raw buy is clipped"),
    "raw_cap_value": ("10.6a.4d", "`rawCapBy` is one of"),
    "projection_evidence": ("10.6a.4j", "**Step-change projection evidence"),
    "verdict_evidence": ("next_touch", "Other domains follow as they are touched."),
    "loan_skipped": (UPGRADE, "`loan.skipped` with `reason=`"),
    "decision_dedup": ("unowned", "**Dedup decision lines only.**"),
    "unique_keys": ("unowned", "do not share one ambiguous line"),
    "runway_indicator": ("unowned", "**Leading runways.**"),
    "domain_agnostic_names": ("unowned", "**Domain-agnostic names.**"),
    "decision_id": ("later", "Later: `decision_id`"),
    "mass_balance": ("later", "offline mass-balance residual"),
    "wall_time": ("unowned", "**Bounded overhead.**"),
    "log_day_budget": (UPGRADE, "`ceoLogDayBudgetKB`"),
    "disk_cap": ("10.6d.2", "`totalDiskCapMB`"),
    "t2_trace": (UPGRADE, "`trace/day-NNNN.jsonl`"),
    "t2_money_eval": (UPGRADE, "T2 `money.eval`"),
    "t2_retention": (UPGRADE, "`traceKeepDays`"),
    "save_fields": ("unowned", "opens a ticket to add that field"),
}
MANUAL_LAWS = ("No feature ships blind", "Append-only history")

_KEY = re.compile(r"(?:^| )([A-Za-z_]\w*)=")
_NODE = re.compile(r"^ba:street_\S+ \d+$")
_ITEM = re.compile(r"^ba:itemname_\S+$")
_SNAPSHOTS = {
    "hub.stock": "warehouse", "store.stock": "store", "store.register": "store", "route.plan": "warehouse",
    "import.sku": "warehouse", "factory.stock": "factory", "truck.stock": "truck", "store.sold": "store",
}
_STOCK = ("hub.stock", "store.stock", "factory.stock")
_PHASES = {"post_roll": ("post_roll", "restock"), "truck": ("truck",), "open": ("open",), "close": ("close",)}
_PEAK_SOURCES = ("actual_hourReports", "spawn_fallback")
_MKT_FIELDS = ("peak", "floor90", "promo", "fitted")
_MKT_EXTRA = {"cover": ("dailyCost", "gain"), "supply_runway": ("onHand", "need")}
_NOT_EVIDENCE = {"version", "day", "hour", "number", "due", "next", "tier", "slot", "suppressed"}
_RUNWAY_GATES = ("supply.forecast", "hub.feed.paused", "contract.bridge")


class DoctrineError(ValueError):
    pass


class SaveError(ValueError):
    pass


# ---------------------------------------------------------------- doctrine

@dataclass(frozen=True)
class Doctrine:
    name: str
    order: tuple
    verdicts: tuple
    raw_fields: tuple
    raw_caps: tuple
    scale_reasons: tuple
    join_keys: tuple
    retention: dict
    wall_max: float


def _grab(text: str, pattern: str, what: str) -> str:
    hit = re.search(pattern, text)
    if not hit:
        raise DoctrineError(f"{what}: pattern not found in doctrine")
    return hit.group(1)


def _ticks(text: str) -> tuple:
    return tuple(re.findall(r"`([^`]+)`", text))


def parse_doctrine(text: str, name: str = DOCTRINE_PATH.name) -> Doctrine:
    for rule, (_, anchor) in RULES.items():
        if anchor not in text:
            raise DoctrineError(f"{rule}: '{anchor}' not found in doctrine")
    verdicts = tuple(re.findall(r"`\*\.(\w+)`", _grab(text, r"\*\*No verdict without evidence\.\*\*(.*?) line", "verdicts")))
    raw_fields = _ticks(_grab(text, r"clipped, print (.*?), plus", "raw_fields"))
    raw_caps = _ticks(_grab(text, r"`rawCapBy` is one of (.*?)\. ", "raw_caps"))
    scale = tuple(_grab(text, r"`scaleReason=([\w|]+)`", "scale_reasons").split("|"))
    keys = tuple(re.findall(r"`(\w+)=`", _grab(text, r"Full (.*?) join keys", "join_keys")))
    retention = {k: int(v) for k, v in re.findall(r"^\| `(\w+)` \| (\d+)", text, re.M)}
    wall = float(_grab(text, r"mean `<= ([\d.]+)s`", "wall_max"))
    sentence = _grab(text, r"Audit order[^:]*: (.*?)\. ", "order")
    tokens = {"t3": "T3", "t1": "T1", "t2": "T2", "save": ".hsg"}
    if any(tok not in sentence for tok in tokens.values()) or not (verdicts and raw_fields and raw_caps and keys):
        raise DoctrineError("order or enumerated values missing in doctrine")
    for key in ("traceKeepDays", "traceMaxPinnedDays", "ceoLogDayBudgetKB", "totalDiskCapMB"):
        if key not in retention:
            raise DoctrineError(f"{key} missing in doctrine")
    order = tuple(sorted(tokens, key=lambda s: sentence.index(tokens[s])))
    return Doctrine(name, order, verdicts, raw_fields, raw_caps, scale, keys, retention, wall)


def load_doctrine(path: Path = DOCTRINE_PATH) -> Doctrine:
    path = Path(path)
    if not path.is_file():
        raise DoctrineError(f"doctrine file missing: {path}")
    return parse_doctrine(path.read_text(encoding="utf-8"), path.name)


# ---------------------------------------------------------------- findings

@dataclass
class Finding:
    name: str
    stage: str
    status: str  # pass | gap | deferred | no_data
    owner: str
    count: int
    detail: str
    law: str


def _f(name, status, detail, count=0, stage="t1") -> Finding:
    owner, law = RULES[name]
    return Finding(name, stage, status, owner, count, detail, law)


def _none(name, what, stage="t1") -> Finding:
    return _f(name, "no_data", f"no {what} in this run", stage=stage)


def _tally(items) -> str:
    return ", ".join(f"{k} x{n}" for k, n in Counter(items).most_common(8))


def _judge(name, seen, bad, what, miss="gap", stage="t1") -> Finding:
    if not seen:
        return _none(name, what, stage)
    if not bad:
        return _f(name, "pass", f"{seen} {what} checked", stage=stage)
    return _f(name, miss, _tally(bad), len(bad), stage)


def _num(value, default=None):
    try:
        return float(value)
    except (TypeError, ValueError):
        return default


def _missing(row, names) -> list:
    return [n for n in names if row.get(n, "") == ""]


# ---------------------------------------------------------------- run

@dataclass
class Run:
    text: str = ""
    version: str = ""
    checkpoint: str = ""
    load_day: int = 0
    rows: list = field(default_factory=list)  # (event, fields) in log order
    by: dict = field(default_factory=lambda: defaultdict(list))
    dupes: list = field(default_factory=list)
    log_bytes: int = 0  # size of ceo.log alone when trace rows were merged in

    def of(self, *events) -> list:
        return [row for e in events for row in self.by.get(e, ())]

    def add(self, event, row):
        self.rows.append((event, row))
        self.by[event].append(row)

    @property
    def days(self) -> str:
        days = [int(d) for d in (_num(r.get("day")) for _, r in self.rows) if d]
        first = self.load_day or (min(days) if days else 0)
        return f"{first}-{max(days) if days else first}"


def parse_run(text: str) -> Run:
    lines = [ln.strip() for ln in soak_judge.session_from_last_boot(text or "").splitlines()]
    lines = [ln for ln in lines if ln]
    run = Run()
    if lines and lines[0].startswith("mod.loaded "):
        run.version = hub_monitor.fields(lines[0]).get("version", "")
    starts = [i for i, ln in enumerate(lines) if ln.startswith("run.manifest ")]
    if len(starts) > 1:
        lines = lines[starts[-1]:]
    run.text = "\n".join(lines)
    for line in lines:
        event = line.split(" ", 1)[0]
        row = hub_monitor.fields(line)
        keys = _KEY.findall(line)
        if len(keys) != len(row):
            run.dupes += [f"{event}.{k}" for k, n in Counter(keys).items() if n > 1]
        run.add(event, row)
    manifest = run.of("run.manifest")
    if manifest:
        run.version = manifest[0].get("version") or run.version
        run.checkpoint = manifest[0].get("checkpoint", "")
        run.load_day = int(_num(manifest[0].get("loadDay"), 0))
    return run


def _node(event, row) -> str:
    return row.get("node_id") or row.get(_SNAPSHOTS.get(event, "store"), "")


def _item(row) -> str:
    return row.get("item_id") or row.get("item", "")


def _place(row) -> str:
    if row.get("street"):
        return f"{row['street']} {row.get('number', '')}"
    return next((row[k] for k in ("node_id", "store", "warehouse", "place", "name", "target") if row.get(k)), "")


def _snapshots(run: Run) -> list:
    """[(key, {event: [rows]})] in log order."""
    snaps: dict = {}
    for event, row in run.rows:
        if event in _SNAPSHOTS:
            snaps.setdefault((int(_num(row.get("day"), 0)), row.get("phase", "")), {}).setdefault(event, []).append(row)
    return list(snaps.items())


# ---------------------------------------------------------------- T1 rules

def _manifest(run, doc):
    rows = run.of("run.manifest")
    if len(rows) != 1:
        return _f("run_manifest", "gap", f"{len(rows)} run.manifest lines", 1)
    bad = [n for n in ("version", "dirty", "checkpoint", "loadDay", "inherited") if n not in rows[0]]
    return _judge("run_manifest", 1, bad, "run.manifest")


def _registry(run, doc):
    nodes = run.of("hub.node")
    if not nodes:
        if run.of("hub.stock"):
            return [_f("registry_role", "gap", "hub.stock with no hub.node registry", 1), _none("registry_caps", "registry")]
        return [_none("registry_role", "registry"), _none("registry_caps", "registry")]
    role = _judge("registry_role", len(nodes), ["role" for r in nodes if not r.get("role")], "hub.node")
    wanted = {"PaperBagSource": ("paperbagsource",), "pallet cap": ("palletcap", "pallets", "maxpallets"),
              "stop cap": ("stopcap", "maxstops")}
    bad = []
    for r in nodes:
        have = {k.lower() for k in r}
        bad += [label for label, names in wanted.items() if not have & set(names)]
    return [role, _judge("registry_caps", len(nodes), bad, "hub.node")]


def _grain(run, doc):
    seen, bad, ident_seen, ident_bad = 0, [], 0, []
    for event in _SNAPSHOTS:
        for r in run.of(event):
            seen += 1
            bad += [f"{event}.{n}" for n in _missing(r, ("day", "hour", "phase"))]
            if "when" in r:
                bad.append(f"{event}.when")
            ident_seen += 1
            if event != "truck.stock" and not _NODE.match(_node(event, r)):
                ident_bad.append(f"{event} node")
            if event == "route.plan" and not _NODE.match(r.get("to_id") or r.get("destination", "")):
                ident_bad.append(f"{event} destination")
            if event != "store.register" and not _ITEM.match(_item(r)):
                ident_bad.append(f"{event} item")
    return [_judge("snapshot_grain", seen, bad, "snapshot rows"),
            _judge("canonical_identity", ident_seen, ident_bad, "snapshot rows")]


def _phases(run, doc):
    per_day = defaultdict(set)
    for (day, phase), _ in _snapshots(run):
        per_day[day].add(phase)
    done = {int(_num(r.get("day"), 0)) - 1 for r in run.of("day.rolled")}
    full = sorted(d for d in per_day if d in done and d > max(run.load_day, 0))
    bad = [name for d in full for name, alts in _PHASES.items() if not per_day[d] & set(alts)]
    return _judge("snapshot_phases", len(full), bad, "full days")


def _zeroes(run, doc):
    names = {r.get("warehouse", ""): r.get("node_id", "") for r in run.of("hub.node")}
    hubs = set(names.values())
    factories = {_node("factory.stock", r) for r in run.of("factory.stock")}
    held: set = set()
    missing: dict = {}
    seen = 0
    for (day, _), snap in _snapshots(run):
        now = {(e, names.get(_node(e, r), _node(e, r)), _item(r)) for e in _STOCK for r in snap.get(e, ())}
        if not now:
            continue
        seen += 1
        expected = set(held)
        for r in snap.get("route.plan", ()):
            to = r.get("to_id") or r.get("destination", "")
            to = names.get(to, to)
            kind = "hub.stock" if to in hubs else "factory.stock" if to in factories else "store.stock"
            expected.add((kind, to, _item(r)))
        for pile in sorted(expected - now):
            missing.setdefault(pile, day)
        held |= now
    if not seen:
        return _none("explicit_zeroes", "stock snapshots")
    if not missing:
        return _f("explicit_zeroes", "pass", f"{seen} snapshots checked")
    (e, node, item), day = next(iter(missing.items()))
    kinds = _tally(p[0] for p in missing)
    return _f("explicit_zeroes", "gap", f"{kinds}; first {e} {node} {item} on day {day}", len(missing))


def _flow(run, doc):
    orders = run.of("restock.ordered")
    out = [_judge("restock_split", len(orders),
                  [f"kind={r.get('kind') or 'missing'}" for r in orders if r.get("kind") not in ("start", "refresh", "zeroed", "held")],
                  "restock.ordered")]
    sku, total = run.of("import.sku.delivered"), run.of("import.delivered")
    if sku:
        out.append(_f("import_flow", "pass", f"{len(sku)} import.sku.delivered"))
    elif total:
        out.append(_f("import_flow", "gap", "import.delivered totals with no per-SKU rows", len(total)))
    else:
        out.append(_none("import_flow", "import deliveries"))

    loads, trucks = run.of("truck.load"), run.of("truck.stock")
    if trucks:
        out.append(_f("truck_flow", "pass", f"{len(trucks)} truck.stock"))
    elif loads and run.of("route.plan"):
        idle = sum(1 for r in loads if _num(r.get("carried"), 0) == 0)
        out.append(_f("truck_flow", "gap", f"no truck.stock rows; {idle} of {len(loads)} truck.load read carried=0 while routes exist", len(loads)))
    else:
        out.append(_none("truck_flow", "truck flow"))
    flow = sku + trucks
    out.append(_judge("flow_basis", len(flow),
                      [f"basis={r.get('basis') or 'missing'}" for r in flow if r.get("basis") != "hook_exact"], "flow rows"))
    return out


def _open_hour(run, doc):
    rows = run.of("retail.open")
    bad = []
    for r in rows:
        want = r.get("openHour") or r.get("hours", "").split("-")[0]
        if not want or r.get("hour") != want:
            bad.append(f"hour={r.get('hour')} open={want or 'missing'}")
    return _judge("open_hour", len(rows), bad, "retail.open")


def _hubs(run, doc):
    drops, pending, bad = 0, False, []
    for event, r in run.rows:
        if (event == "edge_diff" and r.get("entry") == "DropFeeds") or event == "hub.feed.paused":
            drops += 1
            pending = True
        elif event == "routes.written":
            pending = False
        elif event == "day.rolled" and pending:
            bad.append("no routes.written after drop")
            pending = False
    if pending:
        bad.append("no routes.written after drop")
    out = [_judge("routes_refresh", drops, bad, "feed drops")]

    if not run.of("hub.node"):
        return out + [_none(n, "hub registry") for n in ("edge_diff", "orphan_tags", "foreign_flags")]
    found = hub_monitor.analyze(run.text)
    edges = ["incomplete edge_diff"] * len(found.bad_edges) + ["route change without edge_diff"] * len(found.silent)
    out.append(_judge("edge_diff", len(found.edges) + len(found.silent), edges, "route changes"))
    out.append(_judge("orphan_tags", len(found.nodes), ["untagged orphan"] * len(found.untagged), "hubs"))
    out.append(_judge("foreign_flags", len(found.nodes),
                      ["unflagged foreign stock" for r in found.foreign if r["source"] == "offline"], "hubs"))
    return out


def _marketing(run, doc):
    rows = run.of("marketing.held", "marketing.started")
    bad, src = [], []
    for r in rows:
        bad += _missing(r, _MKT_FIELDS + _MKT_EXTRA.get(r.get("reason", ""), ()))
        if r.get("peakSrc") not in _PEAK_SOURCES:
            src.append(f"peakSrc={r.get('peakSrc') or 'missing'}")
        elif r.get("spawnPeak", "") == "":
            src.append("spawnPeak missing")
    health = run.of("health.check")
    gate = []
    for r in health:
        gate += _missing(r, ("mktMissFloor", "mktMissCap", "status"))
        if _num(r.get("mktMissFloor"), 0) > 0 and r.get("status") != "fail":
            gate.append("mktMissFloor>0 without fail")
    missed = {r.get("day") for r in run.of("marketing.usable") if r.get("miss") == "true"}
    stub = ["mktMissFloor=0 beside miss=true" for r in health if r.get("day") in missed and _num(r.get("mktMissFloor")) == 0]
    return [_judge("marketing_evidence", len(rows), bad, "marketing decisions"),
            _judge("peak_source", len(rows), src, "marketing decisions"),
            _judge("health_gate", len(health), gate, "health.check"),
            _judge("no_stubbed_zero", len(health), stub, "health.check")]


def _raw(run, doc):
    clips = run.of("factory.raw.capped")
    valued = [r for r in clips + run.of("factory.raw.ordered") if "rawCapBy" in r]
    return [_judge("raw_cap_evidence", len(clips), [n for r in clips for n in _missing(r, doc.raw_fields)], "factory.raw.capped"),
            _judge("raw_cap_value", len(valued),
                   [f"rawCapBy={r['rawCapBy']}" for r in valued if r["rawCapBy"] not in doc.raw_caps], "rawCapBy values")]


def _projection(run, doc):
    seen, bad = 0, []
    for event in ("restock.ordered", "contract.bridge", "route.refreshed"):
        for r in run.of(event):
            names = ("rawBurn", "projBurn", "scaleReason")
            if event == "route.refreshed":
                seen += 1
                bad += [f"{event}.{n}" for n in _missing(r, ("from", "target"))]
            if not any(n in r for n in names):
                continue
            seen += event != "route.refreshed"
            bad += [f"{event}.{n}" for n in _missing(r, names)]
            bad += [f"scaleReason={s}" for s in r.get("scaleReason", "").split(",") if s and s not in doc.scale_reasons]
    return _judge("projection_evidence", seen, bad, "projection rows")


def decision_key(event, r) -> tuple:
    # A clip for the next delivery cycle on the same day is its own decision.
    return (r.get("day"), event, _place(r), _item(r), r.get("due"), r.get("reason") or r.get("rawCapBy", ""))


def _verdicts(run, doc):
    suffixes = tuple("." + v for v in doc.verdicts)
    seen, bare, decided = 0, [], 0
    repeats = Counter()
    for event, r in run.rows:
        if not event.endswith(suffixes):
            continue
        decided += 1
        repeats[decision_key(event, r)] += 1
        if event in ("marketing.held", "factory.raw.capped"):
            continue
        seen += 1
        if sum(1 for k, v in r.items() if k not in _NOT_EVIDENCE and _num(v) is not None) < 2:
            bare.append(event)
    again = [k[1] for k, n in repeats.items() for _ in range(n - 1)]
    loans = run.of("loan.skipped")
    loan = (_judge("loan_skipped", len(loans), [n for r in loans for n in _missing(r, ("reason", "reserve"))], "loan.skipped")
            if loans else _none("loan_skipped", "loan.skipped") if run.of("sidecar.opened")
            else _f("loan_skipped", "deferred", "loan.skipped lands when the loan path is next touched"))
    return [_judge("verdict_evidence", seen, bare, "other verdicts", miss="deferred"),
            _judge("decision_dedup", decided, again, "decision lines"), loan]


def _general(run, doc):
    gates = [(e, r) for e, r in run.rows if e in _RUNWAY_GATES or r.get("reason") == "supply_runway"]
    runway = [e for e, r in gates if _missing(r, ("coverDays", "leadDays"))]
    named = [e for e, _ in run.rows if re.search(r"paperbag|flagship", e, re.I)]
    linked = sum(1 for _, r in run.rows if r.get("decision_id"))
    return [
        _judge("unique_keys", len(run.rows), run.dupes, "lines"),
        _judge("runway_indicator", len(gates), runway, "availability gates"),
        _judge("domain_agnostic_names", len(run.rows), named, "lines"),
        _f("decision_id", "pass", f"{linked} linked lines") if linked else _f("decision_id", "deferred", "no decision_id links"),
        _f("mass_balance", "deferred", "offline residual waits for exact 02:00 and 08:00 hooks"),
    ]


def _wall(run, doc):
    parsed = soak_judge.parse_log(run.text)
    cp = run.load_day > 1
    verdict = soak_judge.wall_check(parsed, max_mean=doc.wall_max, from_checkpoint=cp)
    samples = soak_judge.day2_plus_wall_samples(parsed, from_checkpoint=cp)
    text = f"n={len(samples)} mean={soak_judge.mean(samples):.2f}s limit={doc.wall_max:g}s"
    slow = sum(1 for r in run.of("time.idle") if r.get("reason") == "slow")
    if slow:
        return _f("wall_time", "gap", f"time.idle reason=slow; {text}", slow)
    if verdict.status == "pending":
        return _f("wall_time", "no_data", text)
    return _f("wall_time", "pass" if verdict.status == "pass" else "gap", text, 0 if verdict.status == "pass" else 1)


_T1 = (_manifest, _registry, _grain, _phases, _zeroes, _flow, _open_hour, _hubs, _marketing, _raw,
       _projection, _verdicts, _general, _wall)


def audit_log(run: Run, doc: Doctrine) -> list:
    out = []
    for rule in _T1:
        got = rule(run, doc)
        out += got if isinstance(got, list) else [got]
    return out


def _retention(run, doc, root: Path, upgraded: bool) -> list:
    rolls = len(run.of("day.rolled"))
    budget = doc.retention["ceoLogDayBudgetKB"]
    if rolls:
        kb = (run.log_bytes or len(run.text.encode("utf-8"))) / 1024 / rolls
        status = ("gap" if kb > budget else "pass") if upgraded else "deferred"
        day = _f("log_day_budget", status, f"{kb:.1f} KB per day against {budget} KB", int(kb > budget))
    else:
        day = _none("log_day_budget", "day rolls")
    used = sum(p.stat().st_size for p in root.rglob("*") if p.is_file()) / 1024 / 1024
    cap = doc.retention["totalDiskCapMB"]
    return [day, _f("disk_cap", "gap" if used > cap else "pass", f"{used:.1f} MB of {cap} MB", int(used > cap))]


# ---------------------------------------------------------------- sidecars

def _jsonl(path: Path):
    rows, broken = [], 0
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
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


def _csv(path: Path):
    reader = csv.DictReader(io.StringIO(path.read_text(encoding="utf-8-sig", errors="replace")))
    return list(reader.fieldnames or []), list(reader)


def _absent(name, stage, upgraded, what):
    return _f(name, "gap" if upgraded else "deferred", f"{what} absent", int(upgraded), stage)


def _sidecar_rows(name, stage, rows, broken, doc):
    bad = ["unreadable row"] * broken + [k for r in rows for k in doc.join_keys if r.get(k) in (None, "")]
    return _judge(name, len(rows) + broken, bad, "rows", stage=stage)


def _t3(root: Path, doc, upgraded):
    folder, out, rows = root / "analytics", [], []
    daily, dream, tele = folder / "store_daily.csv", folder / "dream_decisions.jsonl", root / "telemetry.csv"
    if daily.is_file():
        head, got = _csv(daily)
        rows += got
        bad = [k for k in doc.join_keys if k not in head]
        out.append(_judge("t3_store_daily", len(got) or len(bad), bad, "store_daily rows", stage="t3"))
    else:
        out.append(_absent("t3_store_daily", "t3", upgraded, "analytics/store_daily.csv"))
    if dream.is_file():
        got, broken = _jsonl(dream)
        rows += got
        out.append(_sidecar_rows("t3_dream_decisions", "t3", got, broken, doc))
    else:
        out.append(_absent("t3_dream_decisions", "t3", upgraded, "analytics/dream_decisions.jsonl"))
    head = []
    if tele.is_file():
        head, got = _csv(tele)
        rows += got
        bad = [c for c in ("debt", "reserve") if c not in head]
        out.append(_judge("t3_telemetry_columns", 1, bad, "telemetry.csv", "gap" if upgraded else "deferred", "t3"))
    else:
        out.append(_absent("t3_telemetry_columns", "t3", upgraded, "telemetry.csv"))
    return out, rows, ("scored" if folder.is_dir() or tele.is_file() else "absent")


def _trace_files(root: Path):
    folder = root / "trace"
    live = sorted(folder.glob("day-*.jsonl")) if folder.is_dir() else []
    pinned = sorted((folder / "pinned").glob("*.jsonl")) if (folder / "pinned").is_dir() else []
    return live, pinned


def _t2(root: Path, doc, upgraded):
    live, pinned = _trace_files(root)
    if not live and not pinned:
        return [_absent("t2_trace", "t2", upgraded, "trace/day-NNNN.jsonl"),
                _absent("t2_money_eval", "t2", upgraded, "money.eval"),
                _none("t2_retention", "trace files", "t2")], [], "absent"
    rows, broken = [], 0
    for path in live + pinned:
        got, b = _jsonl(path)
        rows += got
        broken += b
    money = sum(1 for r in rows if r.get("event") == "money.eval")
    keep, pins = doc.retention["traceKeepDays"], doc.retention["traceMaxPinnedDays"]
    # The open day sits beside the completed days that are kept.
    over = (["trace days over limit"] if len(live) > keep + 1 else []) + (["pinned days over limit"] if len(pinned) > pins else [])
    return [_sidecar_rows("t2_trace", "t2", rows, broken, doc),
            _f("t2_money_eval", "pass", f"{money} money.eval", stage="t2") if money else _none("t2_money_eval", "money.eval", "t2"),
            _f("t2_retention", "gap" if over else "pass", f"{len(live)} days, {len(pinned)} pinned", len(over), "t2")], rows, "scored"


# ---------------------------------------------------------------- save

# field -> (ticket id, owner, log evidence, mode). Evidence is "event.key", "*.key", or "event".
# mode: always | daily (needs one day roll) | live (only when the value is nonzero) | event (emitter exists but fires on occasion)
SAVE_FIELDS = {
    "Money": ("cash", "unowned", ("cost.read.cash", "spend.cash.close", "*.cash"), "daily"),
    "Energy": ("energy", "unowned", ("needs.read.energy", "needs.held.energy"), "daily"),
    "Hunger": ("hunger", "unowned", ("needs.read.hunger", "needs.held.hunger"), "daily"),
    "Happiness": ("happiness", "unowned", ("needs.read.happiness", "needs.held.happiness"), "daily"),
    "financialSummaries.totalProfit": ("totalProfit", "unowned", ("spend.empire.total",), "daily"),
    "financialSummaries.totalLoanExpenses": ("totalLoanExpenses", "unowned", ("spend.empire.loan",), "daily"),
    "BuildingRegistration.customerCapacity": ("customerCapacity", "unowned", ("*.fitted", "*.customerCapacity"), "event"),
    "promotion.total": ("promotion", "unowned", ("*.promo",), "event"),
    "hourReports.customers": ("hourCustomers", "unowned", ("*.peakSrc",), "event"),
    "satisfaction.overall": ("storeSatisfaction", "unowned", ("price.set.sat", "*.storeSatisfaction"), "event"),
    "promotion.trafficIndex": ("trafficIndex", "unowned", ("*.trafficIndex", "*.traffic"), "always"),
    "cargoInstances.pricePerUnit": ("pricePerUnit", "unowned", ("*.pricePerUnit", "*.unitCost"), "always"),
    "EmployeeInstances.hourlyWage": ("hourlyWage", "unowned", ("*.hourlyWage",), "always"),
    "EmployeeInstances.satisfaction": ("staffSatisfaction", "unowned", ("*.staffSatisfaction", "*.employeeSatisfaction"), "always"),
    "Loans.remainingAmount": ("remainingAmount", UPGRADE, ("*.debt", "*.remainingAmount"), "live"),
    "Loans.dailyInterest": ("dailyInterest", UPGRADE, ("*.dailyInterest", "*.loanInterest"), "live"),
    "Loans.dailyPayment": ("dailyPayment", "unowned", ("cost.read.loan", "*.loanPayDay", "*.dailyPayment"), "live"),
    "gameVariables.taxPercentage": ("taxPercentage", "10.6c.1", ("*.taxRate", "*.taxPercentage", "*.taxPct"), "always"),
    "currentBackTaxes": ("currentBackTaxes", "10.6c.1", ("tax.paid.back", "*.backTaxes"), "live"),
    "currentUnpaidTaxes.totalToPay": ("totalToPay", "10.6c.1", ("tax.paid.current", "*.unpaidTax"), "live"),
    "currentTaxPeriodDeductibleExpenses": ("deductibleExpenses", "10.6c.2", ("*.deductible", "*.taxDeductible"), "live"),
    "rivalStates.weeklyIncomeHistory": ("rivalWeeklyIncome", "10.7c.1", ("*.rivalIncome", "*.rivalWeeklyIncome"), "always"),
    "specialRivalStates.isActive": ("rivalActive", "10.7c.5", ("*.rivalActive", "rival.active", "war.started"), "always"),
    "specialRivalStates.isDefeated": ("rivalDefeated", "10.7d.1", ("rival.defeated",), "live"),
}

# GameInstance members in serialized order; each closes the section before it.
_SECTIONS = {
    "BuildingRegistrations", "JobInstances", "Contacts", "VehicleInstances", "EmployeeInstances",
    "CandidateEmployeeInstances", "Loans", "SaveGameName", "Transactions", "currentTaxPeriodDeductibleExpenses",
    "CurrentTaxPeriodGamblingWinnings", "financialSummaries", "completedPersonalGoals", "currentUnpaidTaxes",
    "currentBackTaxes", "gameVariables", "uiVariables", "specialRivalStates", "rivalStates", "wholesaleRivalIds",
    "importRivalIds", "daysWithComplaints", "playerWeeklyIncomeHistory",
}
_INT, _FLOAT, _BOOL, _STR = 0x17, 0x1F, 0x2B, 0x27
_BUILDING = {"customerCapacity": "BuildingRegistration.customerCapacity", "total": "promotion.total",
             "customers": "hourReports.customers", "overall": "satisfaction.overall",
             "trafficIndex": "promotion.trafficIndex", "pricePerUnit": "cargoInstances.pricePerUnit"}
_SCOPED = {
    "EmployeeInstances": ("hourlyWage", "satisfaction"),
    "Loans": ("remainingAmount", "dailyInterest", "dailyPayment"),
    "financialSummaries": ("totalProfit", "totalLoanExpenses"),
    "currentUnpaidTaxes": ("totalToPay",),
    "gameVariables": ("taxPercentage",),
    "specialRivalStates": ("isActive", "isDefeated"),
}
_SUMMED = {"Loans", "specialRivalStates"}


@dataclass
class Save:
    path: Path
    day: int = 0
    name: str = ""
    who: str = ""
    rented: set = field(default_factory=set)
    values: dict = field(default_factory=dict)


@dataclass
class Ticket:
    id: str
    field: str
    owner: str
    value: str
    expects: str


def _meta(path: Path) -> dict:
    try:
        got = json.loads(Path(str(path) + ".meta").read_text(encoding="utf-8-sig"))
    except (OSError, ValueError):
        return {}
    return got if isinstance(got, dict) else {}


def _inflate(path: Path) -> bytes:
    try:
        with gzip.open(path, "rb") as handle:
            data = handle.read(MAX_SAVE_BYTES + 1)
    except (OSError, EOFError, zlib.error) as err:
        raise SaveError(f"cannot read {path.name}: {err}") from err
    if len(data) > MAX_SAVE_BYTES:
        raise SaveError(f"{path.name} is larger than {MAX_SAVE_BYTES} bytes")
    return data


def _value(data, kind, end, read_string):
    if kind == _INT and end + 4 <= len(data):
        return struct.unpack_from("<i", data, end)[0]
    if kind == _FLOAT and end + 4 <= len(data):
        return round(struct.unpack_from("<f", data, end)[0], 2)
    if kind == _BOOL and end < len(data):
        return int(data[end] != 0)
    if kind == _STR:
        got = read_string(data, end)
        return got[0] if got else None
    return None


def read_save(path: Path) -> Save:
    """Walk the named entries of an .hsg in memory. The shared save cache is left alone."""
    import statement_ledger as ledger

    path = Path(path)
    data = _inflate(path)
    save = Save(path, who=(_meta(path).get("characterData") or {}).get("name", ""))
    vals, section, street, number, mine, income = save.values, "", "", 0, False, False
    for _, kind, key, end in ledger.iter_keys(data, 0, len(data)):
        if kind == 0:
            continue
        if key in _SECTIONS and (section != "BuildingRegistrations" or key in ("JobInstances", "Contacts")):
            section, income = key, False
            if key == "SaveGameName":
                save.name = _value(data, kind, end, ledger.SLICE.read_string) or ""
            if key != "currentBackTaxes":
                continue
        if kind not in (_INT, _FLOAT, _BOOL, _STR):
            if section == "rivalStates" and key in ("weeklyIncomeHistory", "numberOfBusinessesHistory"):
                income = key == "weeklyIncomeHistory"
            continue
        if section == "BuildingRegistrations":
            if key == "StreetName":
                street, mine = _value(data, kind, end, ledger.SLICE.read_string) or "", False
            elif key == "StreetNumber":
                number = _value(data, kind, end, None)
            elif key == "RentedByPlayer":
                mine = _value(data, kind, end, None) == 1
                if mine:
                    save.rented.add(f"{street} {number}")
            elif mine and key in _BUILDING and kind != _STR:
                name = _BUILDING[key]
                vals[name] = max(vals.get(name, 0), _value(data, kind, end, None))
            continue
        if kind == _STR:
            continue
        v = _value(data, kind, end, None)
        if v is None:
            continue
        if section == "":
            if key == "Day" and not save.day:
                save.day = v
            elif key in ("Money", "Energy", "Hunger", "Happiness"):
                vals.setdefault(key, v)
        elif section == "currentBackTaxes" and key == section:
            vals[key] = v
        elif key in _SCOPED.get(section, ()):
            name = f"{section}.{key}"
            vals[name] = round(vals.get(name, 0) + v, 2) if section in _SUMMED else v
        elif section == "currentTaxPeriodDeductibleExpenses" and key == "amount":
            vals[section] = round(vals.get(section, 0) + v, 2)
        elif section == "rivalStates" and income and key == "m_Item2":
            vals["rivalStates.weeklyIncomeHistory"] = max(vals.get("rivalStates.weeklyIncomeHistory", 0), v)
    if not save.day or "Money" not in vals:
        raise SaveError(f"{path.name} has no game day or cash")
    return save


def _logged_places(run: Run) -> set:
    places = set()
    for event, r in run.rows:
        day = _num(r.get("day"))
        if day is not None and day > run.load_day + 1:
            continue
        for spot in (_place(r), r.get("destination", ""), r.get("to_id", "")):
            if _NODE.match(spot or ""):
                places.add(spot)
    return places


def find_save(run: Run, root: Path):
    """Match the loaded checkpoint. Several characters can share a name and day."""
    if not run.checkpoint or root is None or not Path(root).is_dir():
        return None, "not_found"
    places, scored = _logged_places(run), []
    for path in Path(root).rglob("*.hsg"):
        if path.stem != run.checkpoint or _meta(path).get("day") != run.load_day:
            continue
        try:
            save = read_save(path)
        except SaveError:
            continue
        scored.append((len(save.rented & places), save))
    scored.sort(key=lambda s: -s[0])
    if not scored or scored[0][0] == 0:
        return None, "not_found"
    if len(scored) > 1 and scored[1][0] == scored[0][0]:
        return None, "ambiguous"
    return scored[0][1], "scored"


def _save_stage(save: Save, run: Run, extra: list):
    keys = {k for _, r in run.rows for k in r} | {k for r in extra for k in r}
    events = set(run.by) | {str(r.get("event")) for r in extra}

    def logged(spec):
        if spec in events:
            return True
        event, _, key = spec.rpartition(".")
        if event == "*":
            return key in keys
        return any(key in r for r in run.by.get(event, ()))

    tickets, covered, quiet, rolled = [], 0, [], bool(run.of("day.rolled"))
    for name, (tid, owner, specs, mode) in SAVE_FIELDS.items():
        if name not in save.values:
            continue
        if any(logged(s) for s in specs):
            covered += 1
        elif mode == "event" or (mode == "live" and not save.values[name]) or (mode == "daily" and not rolled):
            quiet.append(tid)
        else:
            tickets.append(Ticket(f"LOG-{tid}", name, owner, str(save.values[name]), " | ".join(specs)))
    detail = f"{covered} fields logged, {len(tickets)} unlogged, {len(quiet)} not exercised"
    return [_f("save_fields", "gap" if tickets else "pass", detail, len(tickets), "save")], tickets


# ---------------------------------------------------------------- audit

@dataclass
class Audit:
    doctrine: str
    version: str
    checkpoint: str
    days: str
    stages: list = field(default_factory=list)
    findings: list = field(default_factory=list)
    tickets: list = field(default_factory=list)
    save: Save | None = None

    def get(self, name) -> Finding:
        return next(f for f in self.findings if f.name == name)

    def count(self, status) -> int:
        return sum(1 for f in self.findings if f.status == status)


def run_audit(log: Path, doc: Doctrine, save: Path | None = None, saves_root: Path | None = None) -> Audit:
    log = Path(log)
    root = log.parent
    text = log.read_text(encoding="utf-8", errors="replace")
    if "\n" in text:
        text = text[:text.rfind("\n") + 1]  # a running game may be mid-line
    run = parse_run(text)
    upgraded = (root / "analytics").is_dir() or any(_trace_files(root))
    result = Audit(doc.name, run.version, run.checkpoint, run.days)
    t3, t3_rows, t3_state = _t3(root, doc, upgraded)
    t2, t2_rows, t2_state = _t2(root, doc, upgraded)
    # After the upgrade the atomic rows live in trace/; the same grain rules apply.
    if run.of("sidecar.opened"):
        size = len(run.text.encode("utf-8"))
        run = parse_run(sidecar.merge(text, root))
        run.log_bytes = size
    else:
        for r in t2_rows:
            if r.get("event") in _SNAPSHOTS:
                run.add(r["event"], {k: str(v) for k, v in r.items()})
    for stage in doc.order:
        if stage == "t3":
            found, state = t3, t3_state
        elif stage == "t1":
            found, state = audit_log(run, doc) + _retention(run, doc, root, upgraded), "scored" if run.rows else "absent"
        elif stage == "t2":
            found, state = t2, t2_state
        else:
            found = [_none("save_fields", "matching save", "save")]
            if save is not None:
                result.save, state = read_save(save), "scored"
            elif saves_root is None:
                state = "skipped"
            else:
                result.save, state = find_save(run, saves_root)
            if result.save:
                found, result.tickets = _save_stage(result.save, run, t3_rows + t2_rows)
        result.stages.append((stage, state))
        result.findings += found
    return result


def summary(a: Audit) -> str:
    status = "gaps" if a.count("gap") else "clean"
    return (f"log.audit status={status} gaps={a.count('gap')} deferred={a.count('deferred')} pass={a.count('pass')} "
            f"no_data={a.count('no_data')} tickets={len(a.tickets)} save={dict(a.stages)['save']} "
            f"order={','.join(s for s, _ in a.stages)} days={a.days} version={a.version or 'missing'}")


def lines(a: Audit) -> list:
    out = [f"log.gap name={f.name} stage={f.stage} status={f.status} owner={f.owner} count={f.count} detail={f.detail}"
           for f in a.findings if f.status in ("gap", "deferred")]
    return out + [f"log.ticket id={t.id} field={t.field} owner={t.owner} value={t.value}" for t in a.tickets]


def _table(head, rows):
    return ["| " + " | ".join(head) + " |", "|" + " --- |" * len(head)] + [
        "| " + " | ".join(str(c).replace("|", "/") for c in r) + " |" for r in rows]


_TITLES = {"t3": "T3 summaries", "t1": "T1 ceo.log", "t2": "T2 trace", "save": "Save"}
_RANK = {"gap": 0, "deferred": 1, "no_data": 2, "pass": 3}


def _save_label(a: Audit) -> str:
    return f"{a.save.who or 'unknown character'} / {a.save.path.stem} (day {a.save.day})" if a.save else "none"


def render(a: Audit) -> str:
    out = ["# DREAM log audit", "", f"Doctrine `{a.doctrine}`. Version {a.version or 'unknown'}. "
           f"Checkpoint {a.checkpoint or 'none'}. Days {a.days}.", "",
           f"{a.count('gap')} gaps, {a.count('deferred')} deferred, {a.count('pass')} passing, {a.count('no_data')} without data.", ""]
    for stage, state in a.stages:
        out += [f"## {_TITLES[stage]} ({state})", ""]
        if stage == "save":
            out += [f"Save: {_save_label(a)}.", ""]
        rows = sorted((f for f in a.findings if f.stage == stage), key=lambda f: _RANK[f.status])
        out += _table(["check", "status", "owner", "count", "detail"], [[f.name, f.status, f.owner, f.count, f.detail] for f in rows]) + [""]
        if stage == "save" and a.tickets:
            out += _table(["ticket", "field", "owner", "save value"], [[t.id, t.field, t.owner, t.value] for t in a.tickets]) + [""]
    out += ["## Reviewed by hand", "", "These laws cannot be judged from one log: " + "; ".join(MANUAL_LAWS) + ".", ""]
    return "\n".join(out)


def render_tickets(a: Audit) -> str:
    out = ["# Tickets for unlogged save fields", "", f"Save: {_save_label(a)}. Log version {a.version or 'unknown'}.", ""]
    for t in a.tickets:
        out += [f"## {t.id}", "", f"- Goal: log `{t.field}` (save value {t.value}).", f"- Owner: {t.owner}",
                f"- Acceptance: the log carries one of `{t.expects}`.", ""]
    if not a.tickets:
        out += ["No tickets.", ""]
    return "\n".join(out)


def outputs(out: Path) -> tuple:
    out = Path(out)
    return out, out.with_suffix(".json"), out.with_name(TICKETS_NAME)


def write(a: Audit, out: Path) -> None:
    report, data, tickets = outputs(out)
    body = {"doctrine": a.doctrine, "version": a.version, "checkpoint": a.checkpoint, "days": a.days,
            "stages": [{"stage": s, "state": st} for s, st in a.stages], "save": _save_label(a),
            "findings": [asdict(f) for f in a.findings], "tickets": [asdict(t) for t in a.tickets]}
    report.write_text(render(a), encoding="utf-8")
    data.write_text(json.dumps(body, indent=2) + "\n", encoding="utf-8")
    tickets.write_text(render_tickets(a), encoding="utf-8")
