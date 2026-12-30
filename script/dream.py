"""10.6d.3 DREAM look-back over T3 summaries (doctrine 07).

Joins each day-d decision to profit on d+1 and d+7 and to daily loan interest.
Read-only: nothing here writes to the game or its Brain.
"""

from __future__ import annotations

import csv
import zlib
from collections import defaultdict
from dataclasses import dataclass, field
from pathlib import Path

import sidecar

EMPIRE = "empire"


@dataclass
class Outcome:
    run_id: str
    day: int
    action: str
    reason: str
    scope: str
    margin: float | None = None
    d1: float | None = None
    d7: float | None = None
    interest: float | None = None

    def _delta(self, later):
        return None if later is None or self.margin is None else later - self.margin

    @property
    def d1_delta(self):
        return self._delta(self.d1)

    @property
    def d7_delta(self):
        return self._delta(self.d7)

    @property
    def d7_net(self):
        return None if self.d7 is None or self.interest is None else self.d7 - self.interest

    @property
    def scored(self) -> bool:
        return self.d1 is not None


@dataclass
class Lookback:
    runs: int = 0
    store_days: int = 0
    skipped: int = 0
    outcomes: list = field(default_factory=list)
    groups: dict = field(default_factory=dict)

    @property
    def scored(self) -> int:
        return sum(1 for o in self.outcomes if o.scored)


def _num(value):
    try:
        n = float(value)
    except (TypeError, ValueError):
        return None
    return n if abs(n) != float("inf") and n == n else None


def _folders(root: Path):
    games = root / "games"
    if games.is_dir():
        yield from sorted((p for p in games.iterdir() if p.is_dir()), key=lambda p: (len(p.name), p.name))
    yield root


def _load(folder: Path, out: Lookback):
    # A compacted upgraded run also has a legacy copy; the T3 file wins.
    daily = sidecar.find(folder / "analytics" / "store_daily.csv") or sidecar.find(folder / "legacy_store_daily.csv")
    dream = sidecar.find(folder / "analytics" / "dream_decisions.jsonl")
    table, decisions = [], []
    try:
        if daily:
            table = sidecar.read_csv(daily)[1]
        if dream:
            decisions, broken = sidecar.read_jsonl(dream)
            out.skipped += broken
    except (OSError, EOFError, zlib.error, csv.Error):
        out.skipped += 1
    return table, decisions


def _mean(values):
    return sum(values) / len(values) if values else None


def lookback(root, run: str = "") -> Lookback:
    out = Lookback()
    profit = defaultdict(dict)  # run -> {(day, node): profit}
    interest = {}
    decisions = []
    for folder in _folders(Path(root)):
        table, made = _load(folder, out)
        for r in table:
            rid, day, value = r.get("run_id"), _num(r.get("day")), _num(r.get("profit"))
            if not rid or day is None or value is None:
                out.skipped += 1
                continue
            if run and rid != run:
                continue
            profit[rid][(int(day), r.get("node_id", ""))] = value
            if _num(r.get("dailyInterest")) is not None:
                interest[(rid, int(day))] = _num(r.get("dailyInterest"))
        decisions += [d for d in made if not run or d.get("run_id") == run]

    out.runs = len(profit)
    out.store_days = sum(len(v) for v in profit.values())
    empire, nodes = defaultdict(float), set()
    for rid, rows in profit.items():
        for (day, node), value in rows.items():
            empire[(rid, day)] += value
            nodes.add((rid, node))

    for d in decisions:
        rid, day, action = d.get("run_id"), _num(d.get("day")), d.get("action")
        if not rid or day is None or not action:
            out.skipped += 1
            continue
        day, node = int(day), d.get("node_id", "")
        own = (rid, node) in nodes

        def at(when):
            return profit[rid].get((when, node)) if own else empire.get((rid, when))

        out.outcomes.append(Outcome(rid, day, str(action), str(d.get("reason", "")), node if own else EMPIRE,
                                    at(day), at(day + 1), at(day + 7), interest.get((rid, day))))

    buckets = defaultdict(list)
    for o in out.outcomes:
        buckets[(o.action, o.reason)].append(o)
    for key in sorted(buckets):
        rows = buckets[key]
        g = {"n": len(rows)}
        for h in ("d1", "d7"):
            deltas = [v for v in (getattr(o, h + "_delta") for o in rows) if v is not None]
            g[h + "_n"], g[h + "_delta"] = len(deltas), _mean(deltas)
        g["interest"] = _mean([o.interest for o in rows if o.interest is not None])
        g["d7_net"] = _mean([o.d7_net for o in rows if o.d7_net is not None])
        out.groups[key] = g
    return out


def fmt(v) -> str:
    if v is None:
        return "na"
    return f"{v:.2f}".rstrip("0").rstrip(".") if isinstance(v, float) else str(v)


_COLS = ("margin", "d1", "d1_delta", "d7", "d7_delta", "interest", "d7_net")


def summary(r: Lookback) -> str:
    status = "no_data" if not r.runs and not r.outcomes else "scored" if r.scored else "pending"
    return (f"dream.lookback status={status} runs={r.runs} decisions={len(r.outcomes)} scored={r.scored} "
            f"pending={len(r.outcomes) - r.scored} store_days={r.store_days} skipped={r.skipped}")


def lines(r: Lookback) -> list:
    out = [summary(r)]
    for (action, reason), g in r.groups.items():
        out.append(f"dream.group action={action} reason={reason} " + " ".join(f"{k}={fmt(v)}" for k, v in g.items()))
    for o in r.outcomes:
        out.append(f"dream.outcome run_id={o.run_id} day={o.day} action={o.action} reason={o.reason} scope={o.scope} "
                   + " ".join(f"{c}={fmt(getattr(o, c))}" for c in _COLS))
    return out


def _table(head, rows):
    return ["| " + " | ".join(head) + " |", "|" + " --- |" * len(head)] + [
        "| " + " | ".join(fmt(c).replace("|", "/") for c in row) + " |" for row in rows]


def render(r: Lookback) -> str:
    out = ["# DREAM look-back", "", f"{r.runs} runs, {r.store_days} store days, {len(r.outcomes)} decisions, {r.scored} scored.", "",
           "Margin is daily profit for the decision's building, or for the whole empire when that building has no rows. "
           "These are observed changes after a decision and do not prove the decision caused them.", ""]
    if r.groups:
        keys = list(next(iter(r.groups.values())))
        out += ["## By decision (averages)", ""] + _table(["action", "reason", *keys], [[a, b, *g.values()] for (a, b), g in r.groups.items()])
        out += ["", "## Decisions", ""] + _table(["run", "day", "action", "reason", "scope", *_COLS],
                                                 [[o.run_id, o.day, o.action, o.reason, o.scope, *(getattr(o, c) for c in _COLS)] for o in r.outcomes])
    else:
        out.append("No decisions recorded.")
    return "\n".join(out + [""])
