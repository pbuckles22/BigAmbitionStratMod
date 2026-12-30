"""10.6a.4h offline hub monitor over ceo.log (doctrine 07).

Recomputes inherited orphans and new foreign stock from hub.node catalogs and
hub.stock snapshots, so growth the runtime missed still shows up. Read-only.
"""

from __future__ import annotations

import re
from collections import Counter
from dataclasses import dataclass, field

_KEY = re.compile(r"(?:^| )([A-Za-z_]\w*)=")
_SNAPSHOT = ("hub.stock", "store.stock", "store.register", "route.plan", "import.sku", "factory.stock", "truck.stock", "store.sold")
_EDGE_REQUIRED = ("action", "caller", "entry", "kind", "to_id", "item_id", "from_before", "from_after", "target_before", "target_after", "reason")
_OTHER_MUTATORS = ("audit.healed", "logistics.redone")
HOLD_DAYS = 7
REPORT_NAME = "hub_bugs.md"


def fields(line: str) -> dict[str, str]:
    """Split key=value pairs whose values may contain spaces."""
    marks = list(_KEY.finditer(line))
    out = {}
    for index, mark in enumerate(marks):
        end = marks[index + 1].start() if index + 1 < len(marks) else len(line)
        out[mark.group(1)] = line[mark.end():end].strip()
    return out


def _int(row: dict, key: str) -> int:
    try:
        return int(row.get(key, "0"))
    except ValueError:
        return 0


@dataclass
class Snapshot:
    day: int
    phase: str
    stock: dict = field(default_factory=dict)  # (warehouse, item) -> amount
    routes: dict = field(default_factory=dict)  # (warehouse, to, item) -> target
    edges: list = field(default_factory=list)  # edge_diff rows since the prior snapshot
    excused: bool = False
    lost: str = ""  # why this snapshot's trace rows are gone


@dataclass
class Findings:
    version: str = ""
    checkpoint: str = ""
    nodes: dict = field(default_factory=dict)
    orphans: list = field(default_factory=list)
    untagged: list = field(default_factory=list)
    foreign: list = field(default_factory=list)
    verdicts: dict = field(default_factory=dict)
    cases: list = field(default_factory=list)
    edges: list = field(default_factory=list)
    bad_edges: list = field(default_factory=list)
    silent: list = field(default_factory=list)
    finished: int = 0
    lost: list = field(default_factory=list)  # (day, why)

    @property
    def status(self) -> str:
        if not self.nodes:
            return "no_data"
        return "bugs" if self.foreign else "clean"

    @property
    def rebalance(self) -> str:
        if self.cases or any(v.get("verdict") == "needed" for v in self.verdicts.values()):
            return "needed"
        return "none" if self.verdicts else "unknown"


def _latest_run(text: str) -> list[str]:
    lines = [line.strip() for line in (text or "").splitlines()]
    start = 0
    for index, line in enumerate(lines):
        if line.startswith(("run.manifest ", "mod.loaded ")):
            start = index
    return lines[start:]


def analyze(text: str) -> Findings:
    found = Findings()
    names: dict[str, str] = {}
    tagged: set = set()
    flagged: dict = {}
    snaps: list[Snapshot] = []
    pending: list = []
    excused = False
    open_snap = None
    orphan_rows: list = []

    for line in _latest_run(text):
        event = line.split(" ", 1)[0]
        if event in ("sidecar.snapshot", "sidecar.lost"):
            # An unmerged marker means the caller had no trace to read.
            row = fields(line)
            why = row.get("why", "missing") if _int(row, "rows") or "why" in row else ""
            open_snap = Snapshot(_int(row, "day"), row.get("phase", ""), excused=excused, lost=why)
            snaps.append(open_snap)
            pending, excused = [], False
            if why:
                found.lost.append((open_snap.day, why))
            continue
        if event in _SNAPSHOT or event == "sidecar.empty":
            row = fields(line)
            key = (_int(row, "day"), row.get("phase", ""))
            if open_snap is None or (open_snap.day, open_snap.phase) != key:
                open_snap = Snapshot(key[0], key[1], edges=pending, excused=excused)
                snaps.append(open_snap)
                pending, excused = [], False
            if event == "hub.stock":
                pile = (row.get("warehouse", ""), row.get("item", ""))
                open_snap.stock[pile] = open_snap.stock.get(pile, 0) + _int(row, "amount")
            elif event == "route.plan":
                open_snap.routes[(row.get("warehouse", ""), row.get("destination", ""), row.get("item", ""))] = _int(row, "target")
            continue
        if event == "stock.delta":
            continue
        if event in _OTHER_MUTATORS:
            excused = True
            continue
        if event not in ("run.manifest", "day.rolled", "edge_diff") and not event.startswith("hub."):
            continue
        row = fields(line)
        day = _int(row, "day")
        pile = (row.get("node_id", ""), row.get("item_id", ""))
        if event == "run.manifest":
            found.version, found.checkpoint = row.get("version", ""), row.get("checkpoint", "")
        elif event == "day.rolled":
            found.finished = max(found.finished, day - 1)
        elif event == "hub.node":
            found.version = found.version or row.get("version", "")
            found.nodes[pile[0]] = row
            names[row.get("warehouse", "")] = pile[0]
        elif event == "hub.orphan":
            if row.get("tag") == "inherited_orphan":
                tagged.add(pile)
                orphan_rows.append(row)
        elif event == "hub.foreign":
            flagged[(day, row.get("phase", ""), *pile)] = row
        elif event == "hub.rebalance":
            found.verdicts[day] = row
        elif event == "hub.rebalance.case":
            found.cases.append(row)
        elif event == "edge_diff":
            found.edges.append(row)
            pending.append(row)
            if any(not row.get(name) for name in _EDGE_REQUIRED):
                found.bad_edges.append(row)

    catalogs = {
        node: set(row.get("catalog", "").split(","))
        for node, row in found.nodes.items()
        if row.get("catalogSrc") == "feed"
    }

    def node_of(name: str) -> str:
        return names.get(name, name)

    inherited: dict = {}
    last: dict = {}
    prior: Snapshot | None = None

    def live_flag(key, live):
        day, phase, node, item = key
        trail = [e for e in found.edges if e.get("to_id") == node and e.get("item_id") == item and day - 1 <= _int(e, "day") <= day]
        found.foreign.append({
            "day": day, "phase": phase, "node_id": node, "item_id": item,
            "before": _int(live, "before"), "after": _int(live, "after"), "added": _int(live, "added"),
            "inherited": _int(live, "inherited"), "inbound": live.get("inbound", "none"),
            "source": "runtime", "trail": trail,
        })

    for index, snap in enumerate(snaps):
        if snap.lost:
            # Without trace rows only the runtime's own tags and flags remain.
            if index == 0:
                for r in orphan_rows:
                    orphan = {"node_id": r.get("node_id", ""), "item_id": r.get("item_id", ""),
                              "amount": _int(r, "amount"), "warehouse": r.get("warehouse", "")}
                    found.orphans.append(orphan)
                    inherited[(orphan["node_id"], orphan["item_id"])] = orphan["amount"]
            for key, live in flagged.items():
                if key[:2] == (snap.day, snap.phase):
                    live_flag(key, live)
            prior = snap
            continue
        now = {(node_of(w), item): n for (w, item), n in snap.stock.items() if n > 0}
        if prior is not None and prior.lost:
            # The first snapshot after a gap is a new baseline.
            for key, live in flagged.items():
                if key[:2] == (snap.day, snap.phase):
                    live_flag(key, live)
            inherited = {pile: min(n, now.get(pile, 0)) for pile, n in inherited.items()}
            last, prior = now, snap
            continue
        for (node, item), amount in now.items():
            if node not in catalogs or item in catalogs[node]:
                continue
            pile = (node, item)
            if prior is None:
                inherited[pile] = amount
                orphan = {"node_id": node, "item_id": item, "amount": amount, "warehouse": found.nodes[node].get("warehouse", "")}
                found.orphans.append(orphan)
                if pile not in tagged:
                    found.untagged.append({**orphan, "day": snap.day})
                continue
            before = last.get(pile, 0)
            if amount <= before:
                continue
            live = flagged.get((snap.day, snap.phase, node, item))
            trail = [e for e in found.edges if e.get("to_id") == node and e.get("item_id") == item and snap.day - 1 <= _int(e, "day") <= snap.day]
            inbound = live.get("inbound", "none") if live else "none"
            if inbound == "none":
                feeds = [node_of(w) for (w, to, sku) in [*snap.routes, *prior.routes] if to == node and sku == item]
                feeds += [e.get("from_after", "") for e in trail if e.get("from_after", "none") != "none"]
                inbound = feeds[0] if feeds else "none"
            found.foreign.append({
                "day": snap.day, "phase": snap.phase, "node_id": node, "item_id": item,
                "before": before, "after": amount, "added": amount - before,
                "inherited": inherited.get(pile, 0), "inbound": inbound,
                "source": "runtime" if live else "offline", "trail": trail,
            })
        inherited = {pile: min(n, now.get(pile, 0)) for pile, n in inherited.items()}
        if prior is not None and prior.routes and snap.routes and not snap.excused:
            seen = {(e.get("to_id"), e.get("item_id")) for e in snap.edges if e.get("action") not in ("plan_rank", "route_blocked")}
            for route in set(prior.routes) | set(snap.routes):
                if prior.routes.get(route) != snap.routes.get(route) and route[1:] not in seen:
                    found.silent.append({"day": snap.day, "to_id": route[1], "item_id": route[2]})
                    seen.add(route[1:])
        last, prior = now, snap
    return found


def score(text: str) -> tuple[str, str, int, list[str]]:
    """Walk-Soak hold. Returns (status, reason, day, warnings)."""
    found = analyze(text)
    waiting = ("pending", "waiting_for_hub_monitor", 0, [])
    if not found.nodes or not found.verdicts:
        return waiting
    first = min(found.verdicts)
    verdict = first + HOLD_DAYS
    last = min(found.finished, verdict - 1)
    # The verdict day's own snapshot is scored once it is complete.
    upto = verdict if verdict in found.verdicts else last

    for day, why in found.lost:
        if why == "missing" and day <= upto:
            return "fail", "hub_trace_missing", day, []
    if found.untagged:
        return "fail", "hub_orphan_untagged", found.untagged[0]["day"], []
    for row in found.bad_edges:
        if _int(row, "day") <= upto:
            return "fail", "edge_diff_evidence", _int(row, "day"), []
    for row in found.silent:
        if row["day"] <= upto:
            return "fail", "edge_diff_missing", row["day"], []
    for row in found.foreign:
        if row["source"] == "offline" and row["day"] <= last:
            return "fail", "hub_foreign_unflagged", row["day"], []
    for day in range(first, last + 1):
        if day not in found.verdicts:
            return "fail", "hub_monitor_gap", day, []

    warns = [
        f"soak.walk warn=hub_foreign day={r['day']} node_id={r['node_id']} item_id={r['item_id']} added={r['added']} inbound={r['inbound']}"
        for r in found.foreign if r["source"] == "runtime" and r["day"] <= upto
    ] + [
        f"soak.walk warn=hub_rebalance_needed day={r.get('day')} store_id={r.get('store_id')} item_id={r.get('item_id')} "
        f"donor_id={r.get('donor_id')} feed_id={r.get('feed_id')}"
        for r in found.cases if _int(r, "day") <= upto
    ]
    if verdict in found.verdicts and last >= verdict - 1:
        if not found.edges:
            return "fail", "edge_diff_missing", verdict, warns
        return "pass", "hub_monitor", verdict, warns
    return "pending", "waiting_for_hub_monitor", 0, warns


def summary(found: Findings) -> str:
    return (
        f"hub.bugs status={found.status} orphans={len(found.orphans)} foreign={len(found.foreign)} "
        f"rebalance={found.rebalance} edges={len(found.edges)} version={found.version}"
    )


def _table(header: list[str], rows: list[list]) -> list[str]:
    out = ["| " + " | ".join(header) + " |", "|" + " --- |" * len(header)]
    return out + ["| " + " | ".join(str(cell) for cell in row) + " |" for row in rows]


def _edge_text(e: dict) -> str:
    return (
        f"day {e.get('day')} {e.get('action')} by {e.get('caller')} ({e.get('entry')}): "
        f"{e.get('from_before')} -> {e.get('from_after')}, target {e.get('target_before')} -> {e.get('target_after')}, "
        f"reason {e.get('reason')}"
    )


def render(found: Findings) -> str:
    out = ["# Hub stock bugs", "", f"Version {found.version or 'unknown'}. Checkpoint {found.checkpoint or 'none'}.", ""]
    if found.status == "no_data":
        return "\n".join(out + ["No hub registry in this run, so nothing was checked.", ""])

    if found.lost:
        days = [d for d, _ in found.lost]
        out += [f"Trace rows for days {min(days)}-{max(days)} are gone. Those days show only what the game flagged.", ""]
    out += ["## Hubs", ""]
    out += _table(["node", "role", "family", "catalog", "name"],
                  [[n, r.get("role"), r.get("family"), r.get("catalogSrc"), r.get("warehouse")] for n, r in found.nodes.items()])

    out += ["", "## New foreign stock", ""]
    if found.foreign:
        keys = ("day", "phase", "node_id", "item_id", "before", "after", "added", "inherited", "inbound", "source")
        out += _table(["day", "phase", "node", "item", "before", "after", "added", "inherited", "inbound", "source"],
                      [[r[k] for k in keys] for r in found.foreign])
        out += ["", "### Route changes near each bug", ""]
        for r in found.foreign:
            label = f"- Day {r['day']} {r['node_id']} {r['item_id']}: "
            out += [label + _edge_text(e) for e in r["trail"]] or [label + "no route change recorded."]
    else:
        out.append("No new foreign stock after load.")

    out += ["", "## Inherited orphans (left in place)", ""]
    out += _table(["node", "item", "amount"], [[o["node_id"], o["item_id"], o["amount"]] for o in found.orphans]) if found.orphans else ["None."]

    out += ["", f"## Rebalance: {found.rebalance}", ""]
    out.append("A move is proven when a shelf and its feeding hub each hold under one day of demand and another eligible hub holds at least one day.")
    out.append("")
    if found.cases:
        keys = ("day", "store_id", "item_id", "donor_id", "feed_id", "shelf", "feed", "donor", "daily")
        out += _table(["day", "store", "item", "donor hub", "feeding hub", "shelf", "feed", "donor", "daily"],
                      [[c.get(k, "") for k in keys] for c in found.cases])
        out.append("")
    if found.verdicts:
        out += _table(["day", "verdict", "spokes", "at risk", "needed", "split"],
                      [[d, v.get("verdict"), v.get("spokes"), v.get("atRisk"), v.get("needed"), v.get("split")] for d, v in sorted(found.verdicts.items())])

    out += ["", "## Route changes", ""]
    counts = Counter((e.get("action", ""), e.get("reason", "")) for e in found.edges)
    out += _table(["action", "reason", "count"], [[a, r, n] for (a, r), n in counts.most_common()]) if counts else ["None."]
    if found.silent:
        out += ["", "### Changes with no edge_diff", ""]
        out += _table(["day", "to", "item"], [[s["day"], s["to_id"], s["item_id"]] for s in found.silent])
    return "\n".join(out + [""])


def write_report(text: str, path) -> Findings:
    found = analyze(text)
    path.write_text(render(found), encoding="utf-8")
    return found
