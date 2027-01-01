"""10.6d.3 sidecars: trace merge, Judge-Soak evidence gates, Walk-Soak hold, DREAM look-back."""

from __future__ import annotations

import gzip
import importlib.util
import json
import sys
from pathlib import Path

import pytest

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "script"))


def _load(name: str, file: str):
    spec = importlib.util.spec_from_file_location(name, REPO / "script" / file)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


side = _load("sidecar", "sidecar.py")
dream = _load("dream", "dream.py")
dream_cli = _load("report_dream_cli", "Report-Dream.py")
hub = _load("hub_monitor", "hub_monitor.py")
audit = _load("log_audit", "log_audit.py")
walk = _load("soak_walk", "soak_walk.py")
judge = walk.soak
judge_cli = _load("judge_soak_cli_side", "Judge-Soak.py")
walk_cli = _load("walk_soak_cli_side", "Walk-Soak.py")
bugs_cli = _load("report_hub_bugs_cli_side", "Report-HubBugs.py")

V = "1.28.5.2"
RUN = "20261229T120000Z-abcd1234"
KEYS = {"schema": 1, "run_id": RUN, "ts_utc": "2026-12-29T12:00:00Z"}
GYM, GYM_ID = "Gym Hub 51 2nd Street, Garment District", "ba:street_secondstreet 51"
IMP, IMP_ID = "Import Hub 11 23rd Street, Industry City", "ba:street_twentythirdstreet 11"
STORE = "ba:street_fifthavenue 57"
BAGS, SODA = "ba:itemname_paperbag", "ba:itemname_sodacan"


def L(event, rest=""):
    return f"{event} version={V} {rest}".strip()


def boot():
    return [L("mod.loaded", "build=3682"), L("run.manifest", "dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited="),
            L("sidecar.opened", f"day=68 run_id={RUN} schema=1 keepDays=7 maxPinned=10")]


def sales(day=68):
    return [L("spend.store", f"day={day} street=ba:street_fifthavenue number=57 kind=retail sales=7000 goods=0 wages=0 rent=0 marketing=500 theft=0 license=0 ongoing=500 profit=6500"),
            L("autopilot.day", f"day={day} ran=true")]


def rolled(day, kept=None, purged=None, pinned=0, stores=1, decisions=0):
    kept = min(day - 68, 7) if kept is None else kept
    purged = (1 if day > 75 else 0) if purged is None else purged
    return L("sidecar.rolled", f"day={day} kept={kept} purged={purged} pinned={pinned} stores={stores} decisions={decisions} "
             "debt=0 dailyInterest=0 loanPayDay=0 reserve=7000 avail=100 rawCapBy=none")


def held(extra=""):
    return L("marketing.held", "day=69 street=ba:street_fifthavenue number=57 reason=cover peak=30 floor90=27 "
             "peakSrc=actual_hourReports spawnPeak=30 promo=47 fitted=30 dailyCost=500 gain=600" + extra)


CLIP = L("factory.raw.capped", "day=69 street=ba:street_fourthstreet number=46 item=ba:itemname_metalband due=71 avail=100 need=500 "
         "needTotal=900 reserve=7000 pending=0 rawCapBy=cash_reserve needUnits=5 buy=1 invoice=100 suppressed=0")
HEALTH = L("health.check", "day=69 emptySlots=0 drinkDry=0 salesZero=0 marketingMiss=0 mktMissFloor=0 mktMissCap=2 status=pass reason=ok")
SKIP = L("loan.skipped", "day=69 reason=no_offer target=store-3 avail=100 need=900 shortfall=800 reserve=7000 profit=500 loanPayDay=0 cover=250")
PROJ = L("restock.ordered", f"day=69 warehouse={IMP} family=durables amount=400 kind=refresh rawBurn=10 projBurn=20 scaleReason=censored,capacity")


def verdict(*extra):
    return judge.judge_log("\n".join([*boot(), *sales(), *extra]), from_checkpoint=True)


# ---------------------------------------------------------------- evidence gates

def test_gate_passes_complete_evidence():
    assert (verdict(held(), CLIP, HEALTH, SKIP, PROJ).status, verdict(held()).reason) == ("pass", "sales")


@pytest.mark.parametrize("line,reason", [
    (held().replace(" promo=47", ""), "evidence_missing"),
    (held().replace(" gain=600", ""), "evidence_missing"),
    (held().replace("reason=cover", "reason=supply_runway"), "evidence_missing"),
    (held().replace("actual_hourReports", "guess"), "evidence_invalid"),
    (CLIP.replace(" reserve=7000", ""), "evidence_missing"),
    (CLIP.replace("cash_reserve", "cash"), "evidence_invalid"),
    (CLIP.replace("avail=100", "avail=5000"), "evidence_invalid"),
    (HEALTH.replace(" mktMissCap=2", ""), "evidence_missing"),
    (HEALTH.replace("mktMissFloor=0", "mktMissFloor=1"), "evidence_invalid"),
    (SKIP.replace(" reserve=7000", ""), "evidence_missing"),
    (PROJ.replace(" projBurn=20", ""), "evidence_missing"),
    (PROJ.replace("censored,capacity", "magic"), "evidence_invalid"),
    (L("route.refreshed", f"day=69 store={STORE} target=5"), "evidence_missing"),
    (L("sidecar.failed", "day=69 where=snapshot type=IOException"), "sidecar_failed"),
    (rolled(69, kept=9), "sidecar_retention"),
    (rolled(69, pinned=11), "sidecar_retention"),
])
def test_gate_fails_bad_evidence(line, reason):
    got = verdict(line)
    assert (got.status, got.reason, got.max_day) == ("fail", reason, 69)


def test_gate_leaves_untouched_domains_and_unrouted_logs_alone():
    assert verdict(L("restock.held", f"day=69 warehouse={IMP} reason=contract")).status == "pass"
    bare = held().replace(" promo=47", "")
    assert judge.judge_log("\n".join([*boot()[:2], *sales(), bare]), from_checkpoint=True).status == "pass"


def test_gate_needs_a_sidecar_roll_for_each_day_roll():
    text = "\n".join([*boot(), *sales(), L("day.rolled", "day=69")])
    assert judge.judge_log(text, from_checkpoint=True).reason == "sidecar_gap"
    # Watch mode can poll between the two lines.
    assert judge.judge_log(text, from_checkpoint=True, require_boot=True).status == "pass"
    assert judge.judge_log(text + "\n" + L("day.rolled", "day=70"), from_checkpoint=True, require_boot=True).reason == "sidecar_gap"


def test_gate_ignores_a_partial_last_line_in_watch():
    text = "\n".join([*boot(), *sales(), held()[:90]])
    assert judge.judge_log(text, from_checkpoint=True, require_boot=True).status == "pass"


def test_gate_values_match_doctrine():
    doc = audit.load_doctrine()
    assert set(judge.RAW_CAPS) == set(doc.raw_caps)
    assert tuple(judge.RAW_FIELDS) == tuple(doc.raw_fields)
    assert set(judge.SCALE_REASONS) == set(doc.scale_reasons)
    assert (judge.TRACE_KEEP, judge.TRACE_PINS, side.BUDGET_KB) == tuple(doc.retention[k] for k in ("traceKeepDays", "traceMaxPinnedDays", "ceoLogDayBudgetKB"))


# ---------------------------------------------------------------- files

def row(event, day, snap, phase="restock", **kw):
    return {**KEYS, "version": V, "event": event, "day": day, "hour": 0, "phase": phase, "snap": snap, **kw}


def stock(day, snap, name, node, item, amount, phase="restock"):
    return row("hub.stock", day, snap, phase, node_id=node, item_id=item, warehouse=name, item=item, amount=amount)


def route(day, snap, target=805, phase="restock"):
    return row("route.plan", day, snap, phase, node_id=IMP_ID, to_id=STORE, item_id=BAGS, warehouse=IMP, destination=STORE, item=BAGS, target=target)


def marker(day, snap, n, phase="restock"):
    return L("sidecar.snapshot", f"day={day} hour=0 phase={phase} snap={snap} rows={n} zeroes=0")


def put(path: Path, rows):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("".join((r if isinstance(r, str) else json.dumps(r)) + "\n" for r in rows), encoding="utf-8")
    return path


def daily(day, node=STORE, profit=100, interest=0, run=RUN):
    return f"1,{run},2026-12-29T12:00:00Z,{V},{day},{node},retail,1000,400,100,50,0,0,0,150,{profit},na,na,na,na,na,0,pass,0,0,{interest},7000"


HEAD = "schema,run_id,ts_utc,version,day,node_id,kind,sales,goods,wages,rent,marketing,theft,license,ongoing,profit,promo,peak,floor90,fitted,mktMiss,mktMissCap,health,drySkus,debt,dailyInterest,reserve"


def decision(day, action="raw_capped", node=STORE, reason="cash_reserve", run=RUN):
    return {**KEYS, "run_id": run, "version": V, "day": day, "domain": "factory", "action": action, "reason": reason,
            "node_id": node, "item_id": "", "target": "", "state": {"avail": 10}}


def build(root: Path, end=76, decisions=()):
    lines = [*boot(), *sales()]
    table = [HEAD]
    for day in range(68, end + 1):
        if day > 68:
            lines += [L("day.rolled", f"day={day}"), rolled(day, decisions=sum(1 for d in decisions if d["day"] == day - 1))]
            table.append(daily(day - 1))
        lines.append(marker(day, day, 1))
        if day >= end - 7:
            put(root / "trace" / f"day-{day:04d}.jsonl", [stock(day, day, IMP, IMP_ID, BAGS, 50), {**KEYS, "event": "money.eval", "day": day}])
    put(root / "analytics" / "store_daily.csv", table)
    put(root / "analytics" / "dream_decisions.jsonl", decisions)
    return put(root / "ceo.log", lines)


def _merge_case(tmp_path):
    put(tmp_path / "trace" / "day-0070.jsonl", [stock(70, 2, IMP, IMP_ID, BAGS, 0), {**stock(70, 2, IMP, IMP_ID, SODA, 9), "run_id": "other"}])
    return "\n".join([*boot(), marker(68, 1, 1), L("day.rolled", "day=70"), marker(70, 2, 1), L("day.rolled", "day=76")])


def test_merge_restores_order_and_ignores_other_runs(tmp_path):
    out = side.merge(_merge_case(tmp_path), tmp_path).splitlines()
    assert out[3].startswith("sidecar.lost ") and "why=purged" in out[3]
    assert out[4] == L("day.rolled", "day=70")
    assert hub.fields(out[5])["warehouse"] == IMP and hub.fields(out[5])["amount"] == "0"
    assert SODA not in "\n".join(out)


def test_merge_marks_a_hole_inside_the_window_missing(tmp_path):
    text = "\n".join([*boot(), marker(70, 1, 2)])
    put(tmp_path / "trace" / "day-0070.jsonl", [stock(70, 1, IMP, IMP_ID, BAGS, 1)])
    assert "why=missing" in side.merge(text, tmp_path)
    assert side.merge("mod.loaded version=1\n", tmp_path) == "mod.loaded version=1\n"


def _judge_cli(log, capsys):
    code = judge_cli.main(["--log", str(log), "--from-checkpoint", "cp_04_wh_retail"])
    return code, capsys.readouterr().out


def test_cli_checks_files_and_warns_on_budget(tmp_path, capsys):
    log = build(tmp_path)
    with log.open("a", encoding="utf-8") as f:
        f.write(L("filler", "x=" + "y" * 60000) + "\n")
    code, out = _judge_cli(log, capsys)
    assert code == 0 and "soak.evidence status=pass" in out and "warn=log_budget" in out


@pytest.mark.parametrize("damage,reason", [
    (lambda r: (r / "analytics" / "store_daily.csv").unlink(), "sidecar_missing"),
    (lambda r: (r / "trace" / "day-0072.jsonl").unlink(), "sidecar_missing"),
    (lambda r: put(r / "trace" / "day-0060.jsonl", [KEYS]), "sidecar_retention"),
    (lambda r: put(r / "analytics" / "dream_decisions.jsonl", [{"day": 70}]), "sidecar_keys"),
    (lambda r: put(r / "trace" / "day-0072.jsonl", ["{broken"]), "sidecar_keys"),
])
def test_cli_fails_damaged_sidecars(tmp_path, capsys, damage, reason):
    log = build(tmp_path)
    damage(tmp_path)
    code, out = _judge_cli(log, capsys)
    assert code == 1 and f"soak.judge status=fail reason={reason}" in out


def test_cli_names_the_missing_field(tmp_path, capsys):
    log = put(tmp_path / "ceo.log", [*boot(), *sales(), held().replace(" promo=47", "")])
    code, out = _judge_cli(log, capsys)
    assert code == 1 and "soak.evidence status=fail reason=evidence_missing day=69 detail=marketing.held.promo" in out


# ---------------------------------------------------------------- hub monitor

def _nodes():
    head = "day=68 hour=0 phase=load "
    return [L("hub.node", head + f"node_id={GYM_ID} role=typed family=ba:businesstype_gym catalogSrc=feed catalog={SODA} warehouse={GYM}"),
            L("hub.node", head + f"node_id={IMP_ID} role=import family=none catalogSrc=any catalog=all warehouse={IMP}"),
            L("hub.orphan", head + f"node_id={GYM_ID} item_id={BAGS} family=ba:businesstype_gym amount=9 tag=inherited_orphan action=leave warehouse={GYM}")]


def _edge(day):
    return L("edge_diff", f"day={day} hour=0 phase=restock action=route_target_change caller=C entry=E kind=hub_to_store to_id={STORE} "
             f"item_id={BAGS} from_before={IMP_ID} from_after={IMP_ID} target_before=805 target_after=900 reason=refresh")


def _hub_week(root, end=75, keep_from=68, extra=None):
    lines = [*boot(), *sales()]
    for day in range(68, end + 1):
        phase = "load" if day == 68 else "restock"
        if day > 68:
            lines += [L("day.rolled", f"day={day}"), rolled(day)]
        if day == 70:
            lines.append(_edge(70))
        amount, more = (extra or {}).get(day, (9, []))
        rows = [stock(day, day, GYM, GYM_ID, BAGS, amount, phase),
                row("store.stock", day, day, phase, node_id=STORE, item_id=BAGS, store=STORE, item=BAGS, amount=0),
                route(day, day, 805 if day < 70 else 900, phase)]
        lines.append(marker(day, day, 3, phase))
        lines += (_nodes() if day == 68 else []) + more
        lines.append(L("hub.rebalance", f"day={day} hour=0 phase={phase} verdict=none reason=no_stranded_stock spokes=1 atRisk=0 needed=0 split=0 action=none"))
        if day >= keep_from:
            put(root / "trace" / f"day-{day:04d}.jsonl", rows)
    put(root / "analytics" / "store_daily.csv", [HEAD, *(daily(d) for d in range(68, end))])
    put(root / "analytics" / "dream_decisions.jsonl", [])
    return put(root / "ceo.log", lines)


def _foreign(day, before, after):
    return L("hub.foreign", f"day={day} hour=0 phase=restock node_id={GYM_ID} item_id={BAGS} family=g before={before} after={after} "
             f"added={after - before} inherited=9 inbound={IMP_ID} warehouse={GYM}")


def test_hub_walk_reads_trace(tmp_path, capsys):
    log = _hub_week(tmp_path)
    args = ["--log", str(log), "--from-checkpoint", "cp_04_wh_retail", "--until-reason", "hub_monitor"]
    assert walk_cli.main(args) == 0
    assert "hub.bugs status=clean orphans=1" in capsys.readouterr().out
    log.write_text("\n".join(l for l in log.read_text().splitlines() if not l.startswith("edge_diff")), encoding="utf-8")
    assert walk_cli.main(args) == 1
    assert "reason=edge_diff_missing day=70" in capsys.readouterr().out


def test_hub_walk_refuses_missing_trace(tmp_path):
    log = _hub_week(tmp_path)
    assert hub.score(log.read_text())[:2] == ("fail", "hub_trace_missing")


def test_hub_report_after_purge_keeps_orphans_and_runtime_flags(tmp_path, capsys):
    extra = {70: (20, [_foreign(70, 9, 20)]), **{d: (20, []) for d in range(71, 80)}, 80: (30, [])}
    log = _hub_week(tmp_path, end=80, keep_from=73, extra=extra)
    found = hub.analyze(side.merge(log.read_text(), tmp_path))
    assert [(o["node_id"], o["amount"]) for o in found.orphans] == [(GYM_ID, 9)]
    assert [(f["day"], f["added"], f["source"]) for f in found.foreign] == [(70, 11, "runtime"), (80, 10, "offline")]
    assert (found.untagged, found.silent) == ([], [])
    bugs_cli.main(["--log", str(log)])
    assert "hub.bugs status=bugs orphans=1 foreign=2" in capsys.readouterr().out


def test_audit_reads_routed_trace_in_order(tmp_path):
    log = _hub_week(tmp_path, extra={72: (30, [])})
    put(tmp_path / "trace" / "pinned" / "day-0067.jsonl", [stock(67, 1, GYM, GYM_ID, SODA, 5)])
    result = audit.run_audit(log, audit.load_doctrine())
    assert result.get("foreign_flags").status == "gap"
    assert result.get("orphan_tags").status == "pass"
    assert result.get("explicit_zeroes").status == "pass"


def test_audit_zeroes_accept_a_routed_factory():
    f = "ba:street_fourthstreet 46"
    text = "\n".join([L("factory.stock", f"day=70 hour=0 phase=restock factory={f} item={SODA} amount=0"),
                      L("route.plan", f"day=70 hour=0 phase=restock warehouse={IMP_ID} destination={f} item={SODA} target=5")])
    got = {x.name: x for x in audit.audit_log(audit.parse_run(text), audit.load_doctrine())}
    assert got["explicit_zeroes"].status == "pass"


# ---------------------------------------------------------------- walk hold

def _walk(log):
    return walk.walk_log(log.read_text(), from_checkpoint="cp_04_wh_retail", until_reason="sidecar")


def test_walk_waits_for_the_first_purge(tmp_path):
    assert _walk(build(tmp_path / "a", end=75)).reason == "waiting_for_sidecar"
    got = _walk(build(tmp_path / "b", end=76))
    assert (got.status, got.reason, got.day) == ("pass", "sidecar", 76)


@pytest.mark.parametrize("old,new,reason", [
    (rolled(72), rolled(72, stores=0), "sidecar_no_stores"),
    (rolled(76), rolled(76, purged=0), "sidecar_no_purge"),
    (rolled(72), rolled(72).replace("debt=0", "debt=na"), "sidecar_no_money"),
    (marker(72, 72, 1), "", "sidecar_no_snapshot"),
    (marker(72, 72, 1), marker(72, 72, 1) + "\n" + L("store.stock", f"day=72 hour=0 phase=open store={STORE} item={BAGS} amount=1"), "sidecar_leak"),
])
def test_walk_fails_broken_days(tmp_path, old, new, reason):
    log = build(tmp_path)
    log.write_text(log.read_text().replace(old, new), encoding="utf-8")
    assert (_walk(log).status, _walk(log).reason) == ("fail", reason)


def test_walk_cli_fails_damaged_files(tmp_path, capsys):
    log = build(tmp_path)
    (tmp_path / "analytics" / "dream_decisions.jsonl").unlink()
    assert walk_cli.main(["--log", str(log), "--from-checkpoint", "cp_04_wh_retail", "--until-reason", "sidecar"]) == 1
    assert "soak.walk status=fail reason=sidecar_missing" in capsys.readouterr().out


# ---------------------------------------------------------------- DREAM

def _dream_run(root):
    other = "ba:street_broadwaystreet 21"
    rows = [HEAD]
    for d in range(70, 79):
        rows += [daily(d, STORE, 100 + (d - 70) * 10, 25), daily(d, other, -20, 25)]
    put(root / "analytics" / "store_daily.csv", rows)
    put(root / "analytics" / "dream_decisions.jsonl", [
        decision(70), decision(70, "loan_skipped", "empire", "no_offer"), decision(75, "marketing_held", STORE, "cover"), decision(78)])


def test_dream_scores_d1_and_d7(tmp_path):
    _dream_run(tmp_path)
    got = dream.lookback(tmp_path)
    a, b, c, d = got.outcomes
    assert (a.scope, a.margin, a.d1, a.d1_delta, a.d7, a.d7_delta, a.interest, a.d7_net) == (STORE, 100, 110, 10, 170, 70, 25, 145)
    assert (b.scope, b.margin, b.d1) == ("empire", 80, 90)
    assert (c.d1, c.d7, c.d7_delta) == (160, None, None)
    assert (d.d1, d.scored) == (None, False)
    group = got.groups[("raw_capped", "cash_reserve")]
    assert (group["n"], group["d1_n"], group["d1_delta"], group["d7_n"]) == (2, 1, 10, 1)


def test_dream_reads_gzip_and_legacy_runs(tmp_path):
    old = tmp_path / "games" / "3"
    _dream_run(old)
    for p in (old / "analytics").iterdir():
        p.with_name(p.name + ".gz").write_bytes(gzip.compress(p.read_bytes()))
        p.unlink()
    put(tmp_path / "games" / "2" / "legacy_store_daily.csv",
        ["schema,run_id,ts_utc,version,day,node_id,kind,sales,goods,wages,rent,marketing,theft,license,ongoing,profit",
         f"0,games-2,t,1.25.30,5,{STORE},retail,10,0,0,0,0,0,0,0,10"])
    got = dream.lookback(tmp_path)
    assert (got.runs, got.store_days, len(got.outcomes)) == (2, 19, 4)
    assert dream.lookback(tmp_path, run="games-2").runs == 1


def test_dream_cli_is_read_only_unless_asked(tmp_path, capsys):
    _dream_run(tmp_path)
    with (tmp_path / "analytics" / "dream_decisions.jsonl").open("a") as f:
        f.write("{broken\n")
    before = {p: p.read_bytes() for p in tmp_path.rglob("*") if p.is_file()}
    assert dream_cli.main(["--root", str(tmp_path)]) == 0
    out = capsys.readouterr().out
    assert "dream.lookback status=scored runs=1 decisions=4 scored=3 pending=1 store_days=18 skipped=1" in out
    assert "dream.group action=raw_capped reason=cash_reserve n=2 d1_n=1 d1_delta=10 d7_n=1 d7_delta=70" in out
    assert before == {p: p.read_bytes() for p in tmp_path.rglob("*") if p.is_file()}
    assert dream_cli.main(["--root", str(tmp_path), "--out", str(tmp_path / "dream.md")]) == 0
    assert "| raw_capped | cash_reserve |" in (tmp_path / "dream.md").read_text(encoding="utf-8")
    assert dream_cli.main(["--root", str(tmp_path), "--out", str(tmp_path / "analytics" / "x.md")]) == 2


def test_dream_without_data(tmp_path, capsys):
    assert dream_cli.main(["--root", str(tmp_path)]) == 0
    assert "dream.lookback status=no_data runs=0" in capsys.readouterr().out
