"""10.6d.1 DREAM log audit: score live logs against doctrine 07 and name the gaps."""

from __future__ import annotations

import gzip
import importlib.util
import json
import struct
import subprocess
import sys
from pathlib import Path

import pytest

REPO = Path(__file__).resolve().parents[1]
DOCTRINE = REPO / "doc" / "requirements" / "strategy" / "07_analytics_and_monitoring.md"


def _load(name: str, file: str):
    spec = importlib.util.spec_from_file_location(name, REPO / "script" / file)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


audit = _load("log_audit", "log_audit.py")
cli = _load("audit_logs_cli", "Audit-Logs.py")
RULES = audit.load_doctrine(DOCTRINE)

V = "1.25.36"
GYM = "Gym Hub 51 2nd Street, Garment District"
IMP = "Import Hub 11 23rd Street, Industry City"
GYM_ID = "ba:street_secondstreet 51"
IMP_ID = "ba:street_twentythirdstreet 11"
STORE = "ba:street_fifthavenue 57"
BAGS = "ba:itemname_paperbag"
SODA = "ba:itemname_sodacan"
MANIFEST = f"run.manifest version={V} dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9 orphans=7"


def _l(event, body=""):
    return f"{event} version={V} {body}".strip()


def _g(event, day, body, phase="open", hour=8):
    return _l(event, f"day={day} hour={hour} phase={phase} {body}")


def _held(day=68, reason="capacity", extra=""):
    return _l("marketing.held", f"day={day} street=ba:street_thirdavenue number=11 reason={reason} "
              f"peak=30 floor90=27 peakSrc=actual_hourReports spawnPeak=30 promo=47 fitted=30{extra}")


def _capped(day=76, by="cash_reserve"):
    return _l("factory.raw.capped", f"day={day} street=ba:street_fourthstreet number=46 item=ba:itemname_uncutgemsexpensive "
              f"due=78 avail=-103749.87 need=1412964 needTotal=1414847.95 reserve=218557.98 pending=275870.09 "
              f"rawCapBy={by} needUnits=5040 buy=0 invoice=0 debt=0 loanPayDay=0 suppressed=0")


def _health(day=68, floor=0, status="pass"):
    return _l("health.check", f"day={day} emptySlots=0 drinkDry=0 salesZero=0 marketingMiss={floor} "
              f"mktMissFloor={floor} mktMissCap=2 status={status} reason=ok")


def _nodes():
    return [
        _g("hub.node", 68, f"node_id={GYM_ID} role=typed family=ba:businesstype_gym catalogSrc=feed catalog={SODA} warehouse={GYM}", "load", 3),
        _g("hub.node", 68, f"node_id={IMP_ID} role=import family=none catalogSrc=any catalog=all warehouse={IMP}", "load", 3),
    ]


def _t1(*lines, head=True):
    text = "\n".join(([_l("mod.loaded", "build=3682"), MANIFEST] if head else []) + list(lines))
    return {f.name: f for f in audit.audit_log(audit.parse_run(text), RULES)}


def _write(tmp_path, *lines):
    log = tmp_path / "ceo.log"
    log.write_text("\n".join([_l("mod.loaded", "build=3682"), MANIFEST, *lines]) + "\n", encoding="utf-8")
    return log


def _run(log, **kw):
    return audit.run_audit(log, RULES, **kw)


# --- save fixture in the game's Odin binary layout, gzip wrapped ---

def _s(text):
    return b"\x01" + struct.pack("<i", len(text)) + text.encode("utf-16le")


def _k(kind, name):
    return bytes([kind]) + _s(name)


def _i(name, v):
    return _k(0x17, name) + struct.pack("<i", v)


def _f(name, v):
    return _k(0x1F, name) + struct.pack("<f", v)


def _b(name, v):
    return _k(0x2B, name) + bytes([int(v)])


def _t(name, v):
    return _k(0x27, name) + _s(v)


def _o(name):
    return _k(0x01, name) + struct.pack("<i", 1)


def _building(street, number, rented=True):
    return b"".join([
        _t("StreetName", street), _i("StreetNumber", number), _b("RentedByPlayer", rented),
        _t("businessTypeName", "ba:businesstype_clothingstore"),
        _o("cargoInstances"), _t("itemName", SODA), _i("amount", 120), _f("pricePerUnit", 0.5),
        _i("totalCustomers", 40), _o("hourReports"), _i("hour", 9), _i("customers", 12),
        _o("satisfaction"), _i("overall", 80), _o("promotion"), _i("trafficIndex", 40), _i("total", 97),
        _i("customerCapacity", 75),
    ])


def _save(folder, name="cp_04_wh_retail", day=68, who="Wanda Tocco", street="ba:street_fifthavenue", number=57,
          debt=0.0, defeated=False, back=0.0):
    folder.mkdir(parents=True, exist_ok=True)
    loans = b"".join([_f("totalAmount", 1000000), _f("remainingAmount", debt), _i("dailyInterest", 1400),
                      _i("dailyPayment", 4166)]) if debt else b""
    blob = b"".join([
        b"\x02" + _s("GameInstance, BigAmbitions"),
        _i("Day", day), _i("Hour", 3), _f("Money", 661649.5), _f("Energy", 86), _f("Hunger", 96), _f("Happiness", 100),
        _o("nextRainStartTime"), _i("Day", 99), _t("characterId", "abc=="),
        _o("BuildingRegistrations"), _building("ba:street_ninthstreet", 2, rented=False), _building(street, number),
        _o("JobInstances"), _o("Contacts"), _o("taxes"), _i("taxPercentage", 9), _f("totalToPay", 500),
        _o("EmployeeInstances"), _f("hourlyWage", 11.5), _f("satisfaction", 90),
        _o("CandidateEmployeeInstances"), _f("hourlyWage", 99),
        _o("Loans"), loans, _t("SaveGameName", name),
        _o("currentTaxPeriodDeductibleExpenses"), _t("key", "econoview_row_salaries"), _f("amount", 900),
        _f("CurrentTaxPeriodGamblingWinnings", 0),
        _o("financialSummaries"), _i("dayNumber", day - 1), _f("totalLoanExpenses", 0), _f("totalProfit", 51849),
        _k(0x2D, "currentUnpaidTaxes"), _f("currentBackTaxes", back),
        _o("gameVariables"), _i("taxPercentage", 2),
        _o("specialRivalStates"), _t("rivalId", "r1"), _b("isActive", False), _b("isDefeated", defeated),
        _o("rivalStates"), _t("rivalId", "r1"), _o("weeklyIncomeHistory"), _i("m_Item1", 67), _f("m_Item2", 7600000),
        _o("numberOfBusinessesHistory"), _i("m_Item1", 67), _i("m_Item2", 12),
        _o("wholesaleRivalIds"),
    ])
    path = folder / f"{name}.hsg"
    path.write_bytes(gzip.compress(blob))
    (folder / f"{name}.hsg.meta").write_text(json.dumps({"name": name, "day": day, "characterData": {"name": who}}), encoding="utf-8")
    return path


# --- doctrine ---

def test_doctrine_values_come_from_the_cemented_file():
    assert RULES.verdicts == ("held", "skipped", "capped", "denied", "canceled", "missed")
    assert RULES.raw_fields == ("avail", "need", "reserve", "rawCapBy")
    assert "debt_limit" in RULES.raw_caps and len(RULES.raw_caps) == 6
    assert RULES.scale_reasons == ("censored", "capacity", "marketing")
    assert RULES.join_keys == ("schema", "run_id", "ts_utc")
    assert RULES.retention["traceKeepDays"] == 7 and RULES.retention["totalDiskCapMB"] == 500
    assert RULES.wall_max == 13.0
    assert RULES.order == ("t3", "t1", "t2", "save")


def test_changed_doctrine_changes_the_verdict():
    text = DOCTRINE.read_text(encoding="utf-8").replace("`burn_cap`, `mov`", "`burn_cap`, `new_cap`, `mov`")
    rules = audit.parse_doctrine(text)
    found = {f.name: f for f in audit.audit_log(audit.parse_run(_capped(by="new_cap")), rules)}
    assert found["raw_cap_value"].status == "pass"
    assert _t1(_capped(by="new_cap"))["raw_cap_value"].status == "gap"


def test_doctrine_drift_is_refused():
    text = DOCTRINE.read_text(encoding="utf-8").replace("**Explicit zeroes.**", "**Something else.**")
    with pytest.raises(audit.DoctrineError, match="explicit_zeroes"):
        audit.parse_doctrine(text)


# --- T1 ---

def test_log_audit_names_a_missing_07_field():
    found = _t1(_capped().replace(" reserve=218557.98", ""))["raw_cap_evidence"]
    assert (found.status, found.count, found.owner) == ("gap", 1, "10.6a.4d")
    assert "reserve" in found.detail
    assert _t1(_capped())["raw_cap_evidence"].status == "pass"


def test_missing_samples_are_not_pass():
    found = _t1()
    for name in ("raw_cap_evidence", "marketing_evidence", "snapshot_grain", "explicit_zeroes", "wall_time"):
        assert found[name].status == "no_data", name


def test_manifest_rules():
    assert _t1()["run_manifest"].status == "pass"
    assert _t1(MANIFEST.replace(" inherited=inherited_orphan gym_hub_paperbag=9 orphans=7", " inherited="), head=False)["run_manifest"].status == "pass"
    assert _t1(_l("mod.loaded", "build=3682"), head=False)["run_manifest"].status == "gap"
    assert _t1(MANIFEST.replace(" dirty=false", ""), head=False)["run_manifest"].status == "gap"


def test_only_the_latest_run_is_scored():
    text = "\n".join([_l("mod.loaded", "build=3682"), MANIFEST, _capped(by="bogus"), MANIFEST.replace("loadDay=68", "loadDay=80")])
    run = audit.parse_run(text)
    assert run.load_day == 80 and run.version == V
    assert {f.name: f for f in audit.audit_log(run, RULES)}["raw_cap_value"].status == "no_data"


def test_snapshot_grain_and_ambiguous_when():
    assert _t1(_g("store.stock", 69, f"store={STORE} item={BAGS} amount=5"))["snapshot_grain"].status == "pass"
    old = _l("store.stock", f"day=69 store={STORE} item={BAGS} amount=5 when=open")
    found = _t1(old)["snapshot_grain"]
    assert found.status == "gap" and "hour" in found.detail


def test_canonical_identity():
    assert _t1(_g("store.stock", 69, f"store={STORE} item={BAGS} amount=5"))["canonical_identity"].status == "pass"
    found = _t1(_g("hub.stock", 69, f"warehouse={GYM} item={BAGS} amount=5"))["canonical_identity"]
    assert found.status == "gap" and "hub.stock" in found.detail
    assert _t1(_g("hub.stock", 69, f"node_id={GYM_ID} warehouse={GYM} item={BAGS} amount=5"))["canonical_identity"].status == "pass"


def test_dropped_zero_row_is_a_gap():
    keep = f"store={STORE} item={BAGS} amount=5"
    first = [_g("store.stock", 69, keep), _g("store.stock", 69, f"store={STORE} item={SODA} amount=5")]
    found = _t1(*first, _g("store.stock", 70, keep))["explicit_zeroes"]
    assert found.status == "gap" and found.count == 1 and SODA in found.detail
    assert _t1(*first, _g("store.stock", 70, keep), _g("store.stock", 70, f"store={STORE} item={SODA} amount=0"))["explicit_zeroes"].status == "pass"


def test_routed_sku_without_a_row_is_a_gap():
    rows = [*_nodes(), _g("hub.stock", 69, f"warehouse={IMP} item={SODA} amount=5"),
            _g("store.stock", 69, f"store={STORE} item={BAGS} amount=5")]
    assert _t1(*rows, _g("route.plan", 69, f"warehouse={IMP} destination={STORE} item={SODA} target=9"))["explicit_zeroes"].status == "gap"
    assert _t1(*rows, _g("route.plan", 69, f"warehouse={IMP} destination={GYM_ID} item={SODA} target=9"))["explicit_zeroes"].status == "gap"
    assert _t1(*rows, _g("route.plan", 69, f"warehouse={IMP} destination={STORE} item={BAGS} target=9"))["explicit_zeroes"].status == "pass"


def test_snapshot_phases_on_full_days():
    def day(phases):
        return [_g("store.stock", 69, f"store={STORE} item={BAGS} amount=5", p) for p in phases] + [_l("day.rolled", "day=70")]
    assert _t1(*day(["restock", "truck", "open", "close"]))["snapshot_phases"].status == "pass"
    found = _t1(*day(["restock", "open", "close"]))["snapshot_phases"]
    assert found.status == "gap" and "truck" in found.detail


def test_flow_basis_and_truck_flow():
    delivered = _l("import.sku.delivered", f"day=71 warehouse={IMP} item={SODA} amount=2588 call=Entities.ImportPartnership.DoDeliveries")
    assert _t1(delivered)["flow_basis"].status == "gap"
    assert _t1(delivered + " basis=hook_exact")["flow_basis"].status == "pass"
    assert _t1(delivered + " basis=inferred_delta")["flow_basis"].status == "gap"
    route = _g("route.plan", 69, f"warehouse={IMP} destination={STORE} item={SODA} target=9", "truck", 2)
    load = _l("truck.load", "day=69 carried=0 capacity=220 fraction=0")
    assert _t1(route, load)["truck_flow"].status == "gap"
    assert _t1(route, load, _g("truck.stock", 69, f"truck=abc item={SODA} amount=4", "truck", 2))["truck_flow"].status == "pass"
    assert _t1(delivered)["import_flow"].status == "pass"
    assert _t1(_l("import.delivered", f"day=72 warehouse={IMP} amount=16738"))["import_flow"].status == "gap"


def test_restock_split_and_projection():
    order = _l("restock.ordered", f"day=69 warehouse={IMP} family=durables amount=4992 kind=refresh")
    assert _t1(order)["restock_split"].status == "pass"
    assert _t1(order.replace(" kind=refresh", ""))["restock_split"].status == "gap"
    good = order + " rawBurn=201 projBurn=944 scaleReason=censored,capacity"
    assert _t1(good)["projection_evidence"].status == "pass"
    assert _t1(good.replace("censored,capacity", "magic"))["projection_evidence"].status == "gap"
    assert _t1(order + " rawBurn=201 projBurn=944")["projection_evidence"].status == "gap"
    refresh = _l("route.refreshed", f"day=69 hour=0 store={STORE} warehouse={IMP} item={SODA} target=10")
    assert _t1(refresh)["projection_evidence"].status == "gap"


def test_marketing_evidence_and_source():
    assert _t1(_held())["marketing_evidence"].status == "pass"
    assert "gain" in _t1(_held(reason="cover", extra=" dailyCost=6000"))["marketing_evidence"].detail
    assert _t1(_held(reason="cover", extra=" dailyCost=6000 gain=4622"))["marketing_evidence"].status == "pass"
    assert _t1(_held())["peak_source"].status == "pass"
    assert _t1(_held().replace("actual_hourReports", "guess"))["peak_source"].status == "gap"
    assert _t1(_held().replace(" spawnPeak=30", ""))["peak_source"].status == "gap"


def test_health_gate_and_stubbed_zero():
    assert _t1(_health())["health_gate"].status == "pass"
    assert _t1(_health(floor=1))["health_gate"].status == "gap"
    assert _t1(_health(floor=1, status="fail"))["health_gate"].status == "pass"
    assert _t1(_health().replace(" mktMissCap=2", ""))["health_gate"].status == "gap"
    miss = _l("marketing.usable", "day=68 street=ba:street_fifthavenue number=57 promo=43 peak=10 floor90=18 usable=20 staffed=20 fitted=75 miss=true")
    assert _t1(miss, _health())["no_stubbed_zero"].status == "gap"
    assert _t1(miss, _health(floor=1, status="fail"))["no_stubbed_zero"].status == "pass"
    assert _t1(_health().replace("mktMissCap=2", "mktMissCap=unwired"))["health_gate"].status == "pass"


def test_other_verdicts_wait_for_the_next_touch():
    found = _t1(_l("restock.held", f"day=71 warehouse={IMP} reason=contract"),
                _l("goods.missed", "day=71 street=ba:street_thirdstreet number=41 item=x need=10 before=732 after=700"))["verdict_evidence"]
    assert (found.status, found.owner, found.count) == ("deferred", "next_touch", 1)
    assert "restock.held" in found.detail


def test_dedup_counts_same_day_repeats():
    held = _l("restock.held", f"day=71 warehouse={IMP} reason=contract")
    assert _t1(held)["decision_dedup"].status == "pass"
    found = _t1(held, held)
    assert found["decision_dedup"].status == "gap" and found["decision_dedup"].count == 1
    assert _t1(_capped(), _capped())["decision_dedup"].status == "gap"


def test_next_delivery_cycle_is_a_separate_decision():
    # Missing unit: the shipped clip writer re-emits once when Monday moves the due day.
    assert _t1(_capped(78), _capped(78).replace("due=78", "due=85"))["decision_dedup"].status == "pass"


def test_daily_fields_wait_for_a_day_roll(tmp_path):
    save = _save(tmp_path / "s")
    assert "Money" not in {t.field for t in _run(_write(tmp_path), save=save).tickets}
    assert "Money" in {t.field for t in _run(_write(tmp_path, _l("day.rolled", "day=69")), save=save).tickets}


def test_duplicate_keys_are_named():
    line = _l("retail.cashiers", "day=68 hour=8 street=ba:street_fifthavenue number=57 days=7 cover=8-15 reason=supply_runway onHand=348 need=588 days=4")
    found = _t1(line)["unique_keys"]
    assert found.status == "gap" and "retail.cashiers.days" in found.detail


def test_retail_open_hour():
    line = _l("retail.open", "day=68 hour=8 street=ba:street_fifthavenue number=57 requirements=true hours=8-22 totalBags=70")
    assert _t1(line)["open_hour"].status == "pass"
    assert _t1(line.replace("hour=8", "hour=9"))["open_hour"].status == "gap"


def test_registry_and_domain_names():
    found = _t1(*_nodes(), _g("hub.paperbag", 69, f"warehouse={IMP} amount=207"))
    assert found["registry_role"].status == "pass"
    assert found["registry_caps"].status == "gap"
    assert found["domain_agnostic_names"].status == "gap"
    full = _g("hub.node", 68, f"node_id={GYM_ID} role=typed paperBagSource=false palletCap=24 stopCap=8 warehouse={GYM}", "load", 3)
    assert _t1(full)["registry_caps"].status == "pass"


def test_hub_monitor_rules_reuse_the_monitor():
    pile = _g("hub.stock", 68, f"warehouse={GYM} item={BAGS} amount=9", "load", 3)
    orphan = _g("hub.orphan", 68, f"node_id={GYM_ID} item_id={BAGS} family=ba:businesstype_gym amount=9 tag=inherited_orphan action=leave warehouse={GYM}", "load", 3)
    assert _t1(pile, *_nodes())["orphan_tags"].status == "gap"
    assert _t1(pile, *_nodes(), orphan)["orphan_tags"].status == "pass"
    grown = _g("hub.stock", 69, f"warehouse={GYM} item={BAGS} amount=40", "restock", 0)
    assert _t1(pile, *_nodes(), orphan, grown)["foreign_flags"].status == "gap"
    a = _g("route.plan", 69, f"warehouse={IMP} destination={STORE} item={SODA} target=9", "restock", 0)
    b = a.replace("day=69", "day=70").replace("target=9", "target=20")
    assert _t1(*_nodes(), a, b)["edge_diff"].status == "gap"


def test_routes_refresh_after_a_drop():
    drop = _g("edge_diff", 69, f"action=route_pause caller=ConnectBridge.DropFeeds entry=DropFeeds kind=hub_to_store to_id={STORE} "
              f"item_id={SODA} from_before={IMP_ID} from_after=none target_before=9 target_after=0 reason=short", "restock", 0)
    wrote = _l("routes.written", "routes=30 warehouses=20 day=69")
    assert _t1(wrote, drop)["routes_refresh"].status == "gap"
    assert _t1(drop, wrote)["routes_refresh"].status == "pass"


def test_deferred_later_laws():
    found = _t1(_held())
    assert (found["decision_id"].status, found["decision_id"].owner) == ("deferred", "later")
    assert found["mass_balance"].status == "deferred"
    assert found["loan_skipped"].status == "deferred"
    assert _t1(_held(extra=" decision_id=7"))["decision_id"].status == "pass"


def test_runway_indicator():
    assert _t1(_held())["runway_indicator"].status == "no_data"
    gate = _l("supply.forecast", f"day=69 store={STORE} warehouse={GYM} item={SODA} reason=short buffer=1155")
    assert _t1(gate)["runway_indicator"].status == "gap"
    assert _t1(gate + " coverDays=1 leadDays=3")["runway_indicator"].status == "pass"


def test_wall_time_uses_the_soak_wall():
    perf = [f"perf.summary day={d} skipActive=12 skipHeld=0 toggles=0" for d in range(68, 74)]
    assert _t1(*perf)["wall_time"].status == "pass"
    assert _t1(*[p.replace("=12", "=14") for p in perf])["wall_time"].status == "gap"
    assert _t1(*perf, _l("time.idle", "day=70 reason=slow"))["wall_time"].status == "gap"


# --- T3 and T2 ---

def test_absent_sidecars_are_deferred_to_the_upgrade(tmp_path):
    log = _write(tmp_path)
    (tmp_path / "telemetry.csv").write_text("day,cash,profit\n68,10,1\n", encoding="utf-8")
    result = _run(log)
    for name in ("t3_store_daily", "t3_dream_decisions", "t3_telemetry_columns", "t2_trace", "t2_money_eval"):
        assert (result.get(name).status, result.get(name).owner) == ("deferred", "10.6d.3"), name


def _sidecar(folder, name, rows):
    folder.mkdir(parents=True, exist_ok=True)
    (folder / name).write_text("\n".join(r if isinstance(r, str) else json.dumps(r) for r in rows) + "\n", encoding="utf-8")


KEYS = {"schema": 1, "run_id": "r", "ts_utc": "2026-12-29T00:00:00Z"}


def test_present_sidecars_need_join_keys(tmp_path):
    log = _write(tmp_path)
    _sidecar(tmp_path / "analytics", "store_daily.csv", ["schema,run_id,ts_utc,day", "1,r,t,68"])
    _sidecar(tmp_path / "analytics", "dream_decisions.jsonl", [{"schema": 1}])
    _sidecar(tmp_path / "trace", "day-0068.jsonl", [{**KEYS, "event": "money.eval"}])
    (tmp_path / "telemetry.csv").write_text("day,cash,debt,reserve\n68,10,0,5\n", encoding="utf-8")
    result = _run(log)
    assert result.get("t3_store_daily").status == "pass"
    assert result.get("t3_dream_decisions").status == "gap" and "run_id" in result.get("t3_dream_decisions").detail
    assert result.get("t3_telemetry_columns").status == "pass"
    assert result.get("t2_trace").status == "pass" and result.get("t2_money_eval").status == "pass"


def test_after_the_upgrade_a_missing_sidecar_is_a_gap(tmp_path):
    log = _write(tmp_path)
    _sidecar(tmp_path / "analytics", "store_daily.csv", ["schema,run_id,ts_utc,day", "1,r,t,68"])
    assert _run(log).get("t3_dream_decisions").status == "gap"


def test_trace_retention_and_bad_rows(tmp_path):
    log = _write(tmp_path)
    for day in range(60, 70):
        _sidecar(tmp_path / "trace", f"day-{day:04d}.jsonl", [KEYS])
    _sidecar(tmp_path / "trace" / "pinned", "day-0050.jsonl", ["{broken"])
    result = _run(log)
    assert result.get("t2_retention").status == "gap"
    assert result.get("t2_trace").status == "gap"


def test_moved_trace_rows_are_scored_for_grain(tmp_path):
    log = _write(tmp_path)
    _sidecar(tmp_path / "trace", "day-0069.jsonl", [{**KEYS, "event": "store.stock", "day": 69, "node_id": STORE, "item_id": BAGS, "amount": 0}])
    assert _run(log).get("snapshot_grain").status == "gap"


def test_retention_measures_are_deferred_before_cleanup(tmp_path):
    log = _write(tmp_path, _l("day.rolled", "day=69"), _l("filler.line", "x=" + "y" * 9000), _l("day.rolled", "day=70"))
    found = _run(log).get("log_day_budget")
    assert found.status == "deferred" and "KB" in found.detail


# --- save ---

def _read(path):
    return audit.read_save(path)


def test_save_reader_reads_scoped_fields(tmp_path):
    save = _read(_save(tmp_path, debt=979170))
    assert (save.day, save.name, save.who) == (68, "cp_04_wh_retail", "Wanda Tocco")
    assert save.rented == {STORE}
    assert save.values["gameVariables.taxPercentage"] == 2
    assert save.values["EmployeeInstances.hourlyWage"] == 11.5
    assert save.values["Loans.dailyInterest"] == 1400
    assert save.values["rivalStates.weeklyIncomeHistory"] == 7600000
    assert "currentUnpaidTaxes.totalToPay" not in save.values


def test_unlogged_save_field_opens_a_ticket(tmp_path):
    log = _write(tmp_path, _l("cost.read", "day=69 cash=715125.6 loan=0 reserve=1"))
    result = _run(log, save=_save(tmp_path / "s"))
    tickets = {t.field: t for t in result.tickets}
    assert "Money" not in tickets
    assert tickets["gameVariables.taxPercentage"].owner == "10.6c.1"
    assert tickets["gameVariables.taxPercentage"].id == "LOG-taxPercentage"
    assert "Loans.dailyInterest" not in tickets
    assert "specialRivalStates.isDefeated" not in tickets


def test_logged_field_closes_the_ticket(tmp_path):
    log = _write(tmp_path, _l("tax.read", "day=69 taxRate=2"))
    assert "gameVariables.taxPercentage" not in {t.field for t in _run(log, save=_save(tmp_path / "s")).tickets}


def test_conditional_fields_ticket_only_when_live(tmp_path):
    log = _write(tmp_path)
    fields = {t.field for t in _run(log, save=_save(tmp_path / "s", debt=500, defeated=True, back=10)).tickets}
    assert {"Loans.remainingAmount", "Loans.dailyInterest", "specialRivalStates.isDefeated", "currentBackTaxes"} <= fields


def test_save_is_found_by_checkpoint_and_rented_buildings(tmp_path):
    root = tmp_path / "saves"
    _save(root / "a", who="Barbara McPeak", street="ba:street_firststreet", number=1)
    mine = _save(root / "b")
    _save(root / "c", day=70)
    log = _write(tmp_path, _g("store.stock", 68, f"store={STORE} item={BAGS} amount=5", "load", 3))
    result = _run(log, saves_root=root)
    assert result.save.path == mine and result.stages[-1] == ("save", "scored")


def test_ambiguous_save_is_skipped(tmp_path):
    root = tmp_path / "saves"
    _save(root / "a")
    _save(root / "b", who="Other")
    log = _write(tmp_path, _g("store.stock", 68, f"store={STORE} item={BAGS} amount=5", "load", 3))
    result = _run(log, saves_root=root)
    assert result.stages[-1] == ("save", "ambiguous") and result.tickets == []


# --- CLI and chains ---

def test_cli_missing_inputs(tmp_path, capsys):
    assert cli.main(["--log", str(tmp_path / "none.log")]) == 2
    assert "log.audit status=missing_log" in capsys.readouterr().out
    log = _write(tmp_path)
    bad = tmp_path / "bad.hsg"
    bad.write_bytes(b"nope")
    assert cli.main(["--log", str(log), "--save", str(bad)]) == 2
    assert "log.audit status=bad_save" in capsys.readouterr().out
    drift = tmp_path / "07.md"
    drift.write_text("# nothing", encoding="utf-8")
    assert cli.main(["--log", str(log), "--doctrine", str(drift)]) == 2
    assert "log.audit status=doctrine_drift" in capsys.readouterr().out


def test_cli_never_writes_inputs_and_strict_fails_on_gaps(tmp_path, capsys):
    log = _write(tmp_path, _capped(by="bogus"))
    save = _save(tmp_path / "s")
    before = (log.read_bytes(), save.read_bytes())
    assert cli.main(["--log", str(log), "--save", str(save), "--strict"]) == 1
    assert (log.read_bytes(), save.read_bytes()) == before
    assert cli.main(["--log", str(log), "--no-save", "--out", str(log)]) == 2
    assert log.read_bytes() == before[0]


def test_chain_cemented_07_live_log_audit_named_gaps(tmp_path):
    """Chain: cemented 07 → live log audit → named gaps."""
    # Winner: a factory clip with no evidence is a due gap; a restock hold with none waits for the next touch.
    log = _write(tmp_path, _capped().replace(" avail=-103749.87", ""),
                 _l("restock.held", f"day=71 warehouse={IMP} reason=contract"), _held())
    save = _save(tmp_path / "s")
    done = subprocess.run([sys.executable, str(REPO / "script" / "Audit-Logs.py"), "--log", str(log), "--save", str(save)],
                          capture_output=True, text=True, encoding="utf-8")
    assert done.returncode == 0, done.stderr
    head = done.stdout.splitlines()[0]
    assert head.startswith("log.audit status=gaps ") and "order=t3,t1,t2,save" in head and f"version={V}" in head
    assert "log.gap name=raw_cap_evidence stage=t1 status=gap owner=10.6a.4d count=1" in done.stdout
    assert "log.gap name=verdict_evidence stage=t1 status=deferred owner=next_touch count=1" in done.stdout
    assert "log.ticket id=LOG-taxPercentage field=gameVariables.taxPercentage owner=10.6c.1" in done.stdout
    data = json.loads((tmp_path / "log_audit.json").read_text(encoding="utf-8"))
    assert [s["stage"] for s in data["stages"]] == ["t3", "t1", "t2", "save"]
    assert data["doctrine"] == "07_analytics_and_monitoring.md"
    assert {"name": "raw_cap_evidence", "status": "gap"}.items() <= next(f for f in data["findings"] if f["name"] == "raw_cap_evidence").items()
    report = (tmp_path / "log_audit.md").read_text(encoding="utf-8")
    assert report.index("## T3") < report.index("## T1") < report.index("## T2") < report.index("## Save")
    assert "LOG-taxPercentage" in (tmp_path / "log_tickets.md").read_text(encoding="utf-8")


def test_chain_pre_doctrine_archive_still_names_gaps(tmp_path, capsys):
    """Chain: cemented 07 → live log audit → named gaps."""
    # Missing chain: an archived run from before 07 has no manifest and a half-written tail.
    folder = tmp_path / "games" / "3"
    folder.mkdir(parents=True)
    log = folder / "ceo.log"
    log.write_text("mod.loaded version=1.25.27 build=3682\n"
                   "store.stock version=1.25.27 day=70 store=ba:street_fifthavenue 57 item=ba:itemname_paperbag amount=5 when=open\n"
                   "store.stock version=1.25.27 da", encoding="utf-8")
    assert cli.main(["--log", str(log), "--saves", str(tmp_path / "saves")]) == 0
    out = capsys.readouterr().out
    assert "save=not_found" in out and "version=1.25.27" in out
    assert "log.gap name=run_manifest stage=t1 status=gap" in out
    assert "log.gap name=snapshot_grain stage=t1 status=gap owner=10.6a.4g count=3" in out
    assert (folder / "log_audit.json").is_file()


def test_harvest_live_1_25_36_cp04_audit_gaps():
    """Harvest: live 1.25.36 cp_04_wh_retail lines, 2026-12-29."""
    found = _t1(
        "hub.stock version=1.25.36 day=68 hour=3 phase=load warehouse=Gym Hub 51 2nd Street, Garment District item=ba:itemname_paperbag amount=9",
        "hub.node version=1.25.36 day=68 hour=3 phase=load node_id=ba:street_secondstreet 51 role=typed family=ba:businesstype_gym catalogSrc=feed catalog=ba:itemname_energydrink,ba:itemname_sodacan warehouse=Gym Hub 51 2nd Street, Garment District",
        "hub.orphan version=1.25.36 day=68 hour=3 phase=load node_id=ba:street_secondstreet 51 item_id=ba:itemname_paperbag family=ba:businesstype_gym amount=9 tag=inherited_orphan action=leave warehouse=Gym Hub 51 2nd Street, Garment District",
        "hub.paperbag version=1.25.36 day=68 hour=8 phase=open warehouse=Import Hub 11 23rd Street, Industry City amount=207",
        "import.sku.delivered version=1.25.36 day=71 warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_sodacan amount=2588 call=Entities.ImportPartnership.DoDeliveries",
        "health.check version=1.25.36 day=68 emptySlots=0 drinkDry=0 salesZero=0 marketingMiss=0 mktMissFloor=0 mktMissCap=2 status=pass reason=ok",
    )
    gaps = sorted(n for n, f in found.items() if f.status == "gap")
    assert gaps == ["canonical_identity", "domain_agnostic_names", "flow_basis", "registry_caps"]
