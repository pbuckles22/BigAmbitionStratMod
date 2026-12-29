"""10.6a.4h hub stock monitor: offline bug file and Walk-Soak hold."""

from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]


def _load(name: str, file: str):
    spec = importlib.util.spec_from_file_location(name, REPO / "script" / file)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


hub = _load("hub_monitor", "hub_monitor.py")
report = _load("report_hub_bugs_cli", "Report-HubBugs.py")
walk = _load("soak_walk", "soak_walk.py")
cli = _load("walk_soak_cli", "Walk-Soak.py")

VERSION = "1.25.36"
GYM = "Gym Hub 51 2nd Street, Garment District"
IMP = "Import Hub 11 23rd Street, Industry City"
CLO = "Clothingstore Hub 7 12th Street, Lower Manhattan"
GYM_ID = "ba:street_secondstreet 51"
IMP_ID = "ba:street_twentythirdstreet 11"
CLO_ID = "ba:street_twelfthstreet 7"
STORE = "ba:street_fifthavenue 57"
BAGS = "ba:itemname_paperbag"
SODA = "ba:itemname_sodacan"


def _head(event, day, phase="restock", hour=0):
    return f"{event} version={VERSION} day={day} hour={hour} phase={phase} "


def _stock(day, warehouse, item, amount, phase="restock"):
    return _head("hub.stock", day, phase) + f"warehouse={warehouse} item={item} amount={amount}"


def _route(day, warehouse, to=STORE, item=BAGS, target=805, phase="restock"):
    return _head("route.plan", day, phase) + f"warehouse={warehouse} destination={to} item={item} target={target}"


def _nodes(day=68):
    head = _head("hub.node", day, "load")
    return [
        head + f"node_id={GYM_ID} role=typed family=ba:businesstype_gym catalogSrc=feed catalog=ba:itemname_energydrink,{SODA} warehouse={GYM}",
        head + f"node_id={IMP_ID} role=import family=none catalogSrc=any catalog=all warehouse={IMP}",
        head + f"node_id={CLO_ID} role=typed family=ba:businesstype_clothingstore catalogSrc=feed catalog={BAGS} warehouse={CLO}",
    ]


def _orphan(day=68):
    return _head("hub.orphan", day, "load") + f"node_id={GYM_ID} item_id={BAGS} family=ba:businesstype_gym amount=9 tag=inherited_orphan action=leave warehouse={GYM}"


def _foreign(day, before=9, after=40):
    return _head("hub.foreign", day) + f"node_id={GYM_ID} item_id={BAGS} family=ba:businesstype_gym before={before} after={after} added={after - before} inherited=9 inbound={IMP_ID} warehouse={GYM}"


def _verdict(day, phase="restock", verdict="none"):
    reason = "no_stranded_stock" if verdict == "none" else "stranded_stock"
    return _head("hub.rebalance", day, phase) + f"verdict={verdict} reason={reason} spokes=1 atRisk=0 needed=0 split=1 action=none"


def _case(day):
    return _head("hub.rebalance.case", day) + f"store_id={STORE} item_id={BAGS} donor_id={CLO_ID} feed_id={IMP_ID} shelf=10 feed=0 donor=900 daily=100 reason=stranded_stock"


def _edge(day, action="route_move", before=IMP_ID, after=CLO_ID, to=STORE, item=BAGS):
    return _head("edge_diff", day) + (
        f"action={action} caller=ConnectBridge.MoveFromOtherPlans entry=Live kind=hub_to_store to_id={to} "
        f"item_id={item} from_before={before} from_after={after} target_before=805 target_after=805 "
        f"rank_before=1 rank_after=1 reason=rebalance_ready importOnHand=100 typedOnHand=900 daily=100 need=700"
    )


def _boot():
    return [
        f"mod.loaded version={VERSION} build=3682",
        f"run.manifest version={VERSION} dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9 orphans=1",
    ]


def _sales():
    return f"spend.store version={VERSION} day=68 street=ba:street_seventhavenue number=20 kind=service sales=3684.4 goods=0 wages=0 rent=0 marketing=500 theft=0 license=0 ongoing=0 profit=900 check=900 gap=0\nautopilot.day version={VERSION} day=68 ran=true"


def _load_snapshot():
    return [_stock(68, GYM, BAGS, 9, "load"), _stock(68, IMP, BAGS, 900, "load"), _route(68, IMP, phase="load"), *_nodes(), _orphan(), _verdict(68, "load")]


def _week(end=76, extra=None):
    rows = [*_boot(), *_load_snapshot(), _sales()]
    for day in range(69, end + 1):
        if day == 70:
            rows.append(_edge(70))
        rows.append(_stock(day, GYM, BAGS, 9))
        rows.append(_route(day, IMP if day < 70 else CLO))
        rows.append(_verdict(day))
        rows.extend((extra or {}).get(day, []))
        rows.append(f"day.rolled version={VERSION} day={day}")
    return rows


def _walk(rows):
    return walk.walk_log("\n".join(rows), expect_version=VERSION, from_checkpoint="cp_04_wh_retail", until_reason="hub_monitor", until_day=85)


def test_fields_keep_spaces_in_ids_and_names():
    fields = hub.fields(_edge(70))
    assert (fields["to_id"], fields["from_before"], fields["need"]) == (STORE, IMP_ID, "700")
    assert hub.fields(_stock(70, GYM, BAGS, 9))["warehouse"] == GYM


def test_inherited_orphans_alone_are_clean():
    found = hub.analyze("\n".join(_week()))
    assert found.status == "clean"
    assert [(o["node_id"], o["item_id"], o["amount"]) for o in found.orphans] == [(GYM_ID, BAGS, 9)]
    assert found.foreign == []
    assert found.rebalance == "none"


def test_growth_after_load_is_one_bug_even_when_logged_twice_over():
    rows = [*_boot(), *_load_snapshot(), _stock(69, GYM, BAGS, 40), _foreign(69), _stock(70, GYM, BAGS, 40)]
    found = hub.analyze("\n".join(rows))
    assert found.status == "bugs"
    assert [(f["day"], f["before"], f["after"], f["added"], f["inherited"], f["inbound"]) for f in found.foreign] == [(69, 9, 40, 31, 9, IMP_ID)]


def test_offline_parse_catches_growth_the_runtime_did_not_flag():
    rows = [*_boot(), *_load_snapshot(), _stock(69, GYM, BAGS, 4), _stock(70, IMP, BAGS, 5), _stock(71, GYM, BAGS, 6)]
    found = hub.analyze("\n".join(rows))
    assert [(f["before"], f["after"], f["inherited"], f["source"]) for f in found.foreign] == [(0, 6, 0, "offline")]


def test_only_the_latest_load_counts():
    rows = [*_boot(), *_load_snapshot(), _stock(69, GYM, BAGS, 40), *_boot(), *_load_snapshot()]
    assert hub.analyze("\n".join(rows)).foreign == []


def test_harvest_live_1_25_35_log_without_registry_is_not_clean():
    """Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.35. No hub registry, so nothing can be judged."""
    rows = [
        "mod.loaded version=1.25.35 build=3682",
        "run.manifest version=1.25.35 dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9",
        "hub.stock version=1.25.35 day=68 hour=3 phase=load warehouse=Gym Hub 51 2nd Street, Garment District item=ba:itemname_paperbag amount=9",
    ]
    found = hub.analyze("\n".join(rows))
    assert found.status == "no_data"
    assert found.rebalance == "unknown"


def test_report_writes_beside_the_log_and_leaves_the_log_alone(tmp_path, capsys):
    log = tmp_path / "ceo.log"
    text = "\n".join([*_boot(), *_load_snapshot(), _edge(69, "route_add", "none", IMP_ID, GYM_ID), _stock(69, GYM, BAGS, 40), _foreign(69), _case(69), _verdict(69, verdict="needed")])
    log.write_text(text, encoding="utf-8")
    assert report.main(["--log", str(log)]) == 0
    assert "hub.bugs status=bugs orphans=1 foreign=1 rebalance=needed" in capsys.readouterr().out
    body = (tmp_path / "hub_bugs.md").read_text(encoding="utf-8")
    assert f"| 69 | restock | {GYM_ID} | {BAGS} | 9 | 40 | 31 | 9 | {IMP_ID} |" in body
    assert "route_add" in body
    assert f"| 69 | {STORE} | {BAGS} | {CLO_ID} | {IMP_ID} | 10 | 0 | 900 | 100 |" in body
    assert log.read_text(encoding="utf-8") == text
    assert report.main(["--log", str(tmp_path / "none.log")]) == 2


def test_walk_hub_monitor_waits_a_full_week_then_passes():
    assert (_walk(_week(end=74)).status, _walk(_week(end=74)).reason) == ("pending", "waiting_for_hub_monitor")
    result = _walk(_week())
    assert (result.status, result.reason, result.day) == ("pass", "hub_monitor", 75)


def test_walk_hub_monitor_fails_untagged_orphan():
    rows = [r for r in _week() if not r.startswith("hub.orphan ")]
    assert (_walk(rows).status, _walk(rows).reason) == ("fail", "hub_orphan_untagged")


def test_walk_hub_monitor_fails_a_missing_day():
    rows = [r for r in _week() if not (r.startswith("hub.rebalance ") and "day=72 " in r)]
    result = _walk(rows)
    assert (result.status, result.reason, result.day) == ("fail", "hub_monitor_gap", 72)


def test_walk_hub_monitor_fails_a_silent_route_change():
    rows = [r for r in _week() if not r.startswith("edge_diff ")]
    result = _walk(rows)
    assert (result.status, result.reason, result.day) == ("fail", "edge_diff_missing", 70)


def test_walk_hub_monitor_excuses_an_audit_heal():
    rows = [f"audit.healed version={VERSION} day=70 action=connect" if r.startswith("edge_diff ") else r for r in _week()]
    rows.insert(rows.index(f"day.rolled version={VERSION} day=71"), _edge(71, "plan_rank", CLO_ID, CLO_ID, item="all"))
    assert _walk(rows).status == "pass"


def test_walk_hub_monitor_fails_malformed_edge():
    rows = [r.replace(" caller=ConnectBridge.MoveFromOtherPlans", "") for r in _week()]
    assert _walk(rows).reason == "edge_diff_evidence"


def test_walk_hub_monitor_fails_unflagged_foreign_growth():
    rows = [r.replace("amount=9", "amount=40") if r.startswith("hub.stock ") and "day=71 " in r else r for r in _week()]
    result = _walk(rows)
    assert (result.status, result.reason, result.day) == ("fail", "hub_foreign_unflagged", 71)


def test_walk_hub_monitor_warns_on_foreign_stock_and_proven_moves():
    rows = [r.replace("amount=9", "amount=40") if r.startswith("hub.stock ") and "day=71 " in r else r for r in _week(extra={71: [_foreign(71)], 72: [_case(72)]})]
    result = _walk(rows)
    assert result.status == "pass"
    assert f"soak.walk warn=hub_foreign day=71 node_id={GYM_ID} item_id={BAGS} added=31 inbound={IMP_ID}" in result.lines
    assert f"soak.walk warn=hub_rebalance_needed day=72 store_id={STORE} item_id={BAGS} donor_id={CLO_ID} feed_id={IMP_ID}" in result.lines


def test_walk_hub_monitor_expires_without_data():
    rows = [*_boot(), _sales(), f"day.rolled version={VERSION} day=85"]
    assert (_walk(rows).status, _walk(rows).reason) == ("fail", "missing_hub_monitor")


def test_chain_cli_snapshot_then_bug_file_then_rebalance_verdict(tmp_path):
    """Chain: hub.stock snapshot → offline foreign SKU bug file → rebalance only if needed."""
    log = tmp_path / "ceo.log"
    log.write_text("\n".join(_week()) + "\n", encoding="utf-8")
    code = cli.main(["--log", str(log), "--expect-version", VERSION, "--from-checkpoint", "cp_04_wh_retail", "--until-reason", "hub_monitor", "--until-day", "85"])
    assert code == 0
    body = (tmp_path / "hub_bugs.md").read_text(encoding="utf-8")
    assert "No new foreign stock" in body
    assert "Rebalance: none" in body


def test_harvest_live_1_25_36_day69_prune_leaves_the_orphan_in_place():
    """Harvest: 2026-12-29 Wanda Tocco cp_04 1.25.36. The day 69 prune drops the foreign feed; the pile stays and no move is proven."""
    rows = [
        "run.manifest version=1.25.36 dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=inherited_orphan gym_hub_paperbag=9 orphans=7",
        "hub.stock version=1.25.36 day=68 hour=3 phase=load warehouse=Gym Hub 51 2nd Street, Garment District item=ba:itemname_paperbag amount=9",
        "hub.stock version=1.25.36 day=68 hour=3 phase=load warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag amount=9",
        "hub.stock version=1.25.36 day=68 hour=3 phase=load warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag amount=207",
        "route.plan version=1.25.36 day=68 hour=3 phase=load warehouse=Import Hub 11 23rd Street, Industry City destination=ba:street_fifthavenue 57 item=ba:itemname_paperbag target=1039",
        "route.plan version=1.25.36 day=68 hour=3 phase=load warehouse=Import Hub 11 23rd Street, Industry City destination=ba:street_twelfthstreet 7 item=ba:itemname_paperbag target=1039",
        "route.plan version=1.25.36 day=68 hour=3 phase=load warehouse=Import Hub 11 23rd Street, Industry City destination=ba:street_secondstreet 51 item=ba:itemname_paperbag target=9",
        "hub.node version=1.25.36 day=68 hour=3 phase=load node_id=ba:street_secondstreet 51 role=typed family=ba:businesstype_gym catalogSrc=feed catalog=ba:itemname_energydrink,ba:itemname_sodacan warehouse=Gym Hub 51 2nd Street, Garment District",
        "hub.node version=1.25.36 day=68 hour=3 phase=load node_id=ba:street_twelfthstreet 7 role=typed family=ba:businesstype_clothingstore catalogSrc=feed catalog=ba:itemname_classiccheapfemaleclothing,ba:itemname_classiccheapmaleclothing,ba:itemname_moderncheapfemaleclothing,ba:itemname_moderncheapmaleclothing,ba:itemname_paperbag warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan",
        "hub.node version=1.25.36 day=68 hour=3 phase=load node_id=ba:street_twentythirdstreet 11 role=import family=none catalogSrc=any catalog=all warehouse=Import Hub 11 23rd Street, Industry City",
        "hub.orphan version=1.25.36 day=68 hour=3 phase=load node_id=ba:street_secondstreet 51 item_id=ba:itemname_paperbag family=ba:businesstype_gym amount=9 tag=inherited_orphan action=leave warehouse=Gym Hub 51 2nd Street, Garment District",
        "hub.rebalance version=1.25.36 day=68 hour=3 phase=load verdict=none reason=no_stranded_stock spokes=11 atRisk=0 needed=0 split=0 action=none",
        "edge_diff version=1.25.36 day=69 hour=0 phase=restock action=route_target_change caller=ConnectBridge.WriteTarget entry=Refresh kind=hub_to_store to_id=ba:street_fifthavenue 57 item_id=ba:itemname_paperbag from_before=ba:street_twentythirdstreet 11 from_after=ba:street_twentythirdstreet 11 target_before=1039 target_after=2729 rank_before=1 rank_after=1 reason=refresh rawBurn=69 projBurn=339 scaleReason=censored,capacity",
        "edge_diff version=1.25.36 day=69 hour=1 phase=restock action=route_pause caller=ConnectBridge.DropFeed entry=DropFeeds kind=hub_to_hub to_id=ba:street_twelfthstreet 7 item_id=ba:itemname_paperbag from_before=ba:street_twentythirdstreet 11 from_after=none target_before=1039 target_after=0 rank_before=2 rank_after=0 reason=short importOnHand=207 daily=339 need=2373",
        "edge_diff version=1.25.36 day=69 hour=1 phase=restock action=route_prune caller=ConnectBridge.PruneForeignFeeds entry=DropFeeds kind=hub_to_hub to_id=ba:street_secondstreet 51 item_id=ba:itemname_paperbag from_before=ba:street_twentythirdstreet 11 from_after=none target_before=9 target_after=0 rank_before=3 rank_after=0 reason=foreign_sku",
        "hub.stock version=1.25.36 day=69 hour=1 phase=restock warehouse=Gym Hub 51 2nd Street, Garment District item=ba:itemname_paperbag amount=9",
        "hub.stock version=1.25.36 day=69 hour=1 phase=restock warehouse=Clothingstore Hub 7 12th Street, Lower Manhattan item=ba:itemname_paperbag amount=9",
        "hub.stock version=1.25.36 day=69 hour=1 phase=restock warehouse=Import Hub 11 23rd Street, Industry City item=ba:itemname_paperbag amount=207",
        "route.plan version=1.25.36 day=69 hour=1 phase=restock warehouse=Import Hub 11 23rd Street, Industry City destination=ba:street_fifthavenue 57 item=ba:itemname_paperbag target=2729",
        "hub.rebalance version=1.25.36 day=69 hour=1 phase=restock verdict=none reason=no_stranded_stock spokes=11 atRisk=1 needed=0 split=0 action=none",
    ]
    found = hub.analyze("\n".join(rows))
    assert hub.summary(found) == "hub.bugs status=clean orphans=1 foreign=0 rebalance=none edges=3 version=1.25.36"
    assert [(o["node_id"], o["item_id"], o["amount"]) for o in found.orphans] == [(GYM_ID, BAGS, 9)]
    assert (found.untagged, found.bad_edges, found.silent) == ([], [], [])
    assert [(e["to_id"], e["from_after"], e["reason"]) for e in found.edges if e["action"] == "route_prune"] == [(GYM_ID, "none", "foreign_sku")]
    assert (found.verdicts[69]["atRisk"], found.verdicts[69]["needed"], found.verdicts[69]["action"]) == ("1", "0", "none")
