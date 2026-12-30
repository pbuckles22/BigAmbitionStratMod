"""10.6d.2 log cleanup: archive first, then compact and clean, sparing protected evidence."""

from __future__ import annotations

import csv
import gzip
import hashlib
import importlib.util
import json
import os
import subprocess
import sys
import time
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
clean = _load("log_cleanup", "log_cleanup.py")
compact_cli = _load("compact_ceolog_cli", "Compact-CeoLog.py")
clean_cli = _load("clean_logs_cli", "Clean-Logs.py")
POLICY = clean.load_policy(DOCTRINE)

V = "1.25.36"
DAY = 86400
HUB = "Import Hub 11 23rd Street, Industry City"
STORE = "ba:street_fifthavenue 57"
BAGS = "ba:itemname_paperbag"
MANIFEST = f"run.manifest version={V} dirty=false checkpoint=cp_04_wh_retail loadDay=68 inherited=none"
CRASH = f"crash.caught version={V} where=CashierBridge.Live.1 type=NullReferenceException slug=UNHANDLED day=69 payload=-"


def _l(event, body=""):
    return f"{event} version={V} {body}".strip()


def _held(day=69, reason="cash", hub=HUB):
    return _l("restock.held", f"day={day} warehouse={hub} reason={reason}")


def _spend(day=69, sales=7675):
    return _l("spend.store", f"day={day} street=ba:street_fifthavenue number=57 kind=retail sales={sales} goods=2483.619 "
              "wages=382.5844 rent=453 marketing=0 theft=670.5665 license=0 ongoing=1506.1509 profit=3685.23 check=3685.2301 gap=-0.0001")


def _move(day=69, amount=-127.7):
    return _l("spend.move", f"day={day} type=ba:transaction_healthinsurance cats=ba:transactioncategory_healthinsuranceexpenses "
              f"street=ba:street_thirdstreet number=37 kind=cost amount={amount}")


def _stock(day=69, amount=5, phase="open"):
    return _l("store.stock", f"day={day} hour=8 phase={phase} store={STORE} item={BAGS} amount={amount}")


def _text(*lines, manifest=MANIFEST):
    head = [_l("mod.loaded", "build=3682")] + ([manifest] if manifest else [])
    return "\r\n".join(head + list(lines)) + "\r\n"


def _body():
    return _text(_spend(), _move(), _move(amount=-3), _held(), _held(), _stock(amount=0), _l("day.rolled", "day=70"),
                  _l("autopilot.day", "day=70 ran=true"))


def _age(path, days):
    when = time.time() - days * DAY
    os.utime(path, (when, when))


def _audit(root):
    audit.write(audit.run_audit(root / "ceo.log", audit.load_doctrine(DOCTRINE)), root / "log_audit.md")


@pytest.fixture
def root(tmp_path):
    folder = tmp_path / "ChaoticCEO"
    (folder / "games").mkdir(parents=True)
    (folder / "ceo.log").write_text(_text(_held(), _held(), _l("day.rolled", "day=70")), encoding="utf-8")
    (folder / "games").joinpath("keep-me").mkdir()
    _audit(folder)
    return folder


def _run(root, n, text=None, days=20):
    folder = root / "games" / str(n)
    folder.mkdir(parents=True, exist_ok=True)
    log = folder / "ceo.log"
    log.write_bytes((text or _body()).encode("utf-8"))
    _age(log, days)
    return log


def _ctx(root, policy=POLICY):
    return clean.open_root(root, policy)


def _index(root):
    return json.loads((root / "games" / "archive_index.json").read_text(encoding="utf-8"))["runs"]


def _sha(data):
    return hashlib.sha256(data).hexdigest()


def _policy(**values):
    text = DOCTRINE.read_text(encoding="utf-8")
    for key, value in values.items():
        old = {"totalDiskCapMB": 500, "runsKeepRealDays": 14, "analyticsCompressDays": 14}[key]
        text = text.replace(f"| `{key}` | {old} |", f"| `{key}` | {value} |")
    return clean.parse_policy(text)


def _noise(n=9000, seed=1):
    """Incompressible kept lines, so an archive stays large."""
    return [_l("note.line", "x=" + _sha(f"{seed}-{i}".encode())) for i in range(n)]


def _tree(root):
    return {str(p.relative_to(root)): p.read_bytes() for p in root.rglob("*") if p.is_file()}


def _compact(*lines):
    return clean.compact_text(_text(*lines), POLICY, run_id="games-1", stamp="2026-12-01T00:00:00Z")


# --- doctrine ---

def test_retention_comes_from_doctrine_07():
    assert (POLICY.keep_days, POLICY.analytics_days, POLICY.cap_mb) == (14, 14, 500)
    assert "held" in POLICY.verdicts and POLICY.join_keys == ("schema", "run_id", "ts_utc")


@pytest.mark.parametrize("phrase", ["Cleanup archives first", "SHA-256 index", "Warn before purge", "an unharvested FAIL",
                                    "an open soak", "a blessed run", "the active run", "`runsKeepRealDays`",
                                    "`analyticsCompressDays`", "Do not migrate or break those folders"])
def test_missing_cleanup_rule_is_doctrine_drift(phrase):
    with pytest.raises(audit.DoctrineError):
        clean.parse_policy(DOCTRINE.read_text(encoding="utf-8").replace(phrase, "gone"))


def test_changed_retention_changes_the_sweep(root):
    log = _run(root, 1, days=10)
    assert clean.sweep(_ctx(root), apply=True).count("compacted") == 0
    assert log.is_file()
    assert clean.sweep(_ctx(root, _policy(runsKeepRealDays=5)), apply=True).count("compacted") == 1


# --- archive first ---

def test_compact_archives_with_sha256_before_removal(root, monkeypatch):
    log = _run(root, 7)
    raw = log.read_bytes()
    seen = []
    real = clean._remove

    def spy(path):
        entry = _index(root)["7"]
        packed = gzip.decompress((log.parent / "ceo.log.gz").read_bytes())
        seen.append((Path(path).name, entry["sha256"], _sha(packed), (log.parent / "ceo.compact.log").is_file()))
        real(path)

    monkeypatch.setattr(clean, "_remove", spy)
    done = clean.compact_run(_ctx(root), log, apply=True)
    assert done.action == "compacted"
    assert seen == [("ceo.log", _sha(raw), _sha(raw), True)]
    assert not log.exists() and log.parent.is_dir()
    entry = _index(root)["7"]
    assert entry["bytes"] == len(raw) and entry["version"] == V and entry["state"] == "archived"
    assert entry["gz_sha256"] == _sha((log.parent / "ceo.log.gz").read_bytes())
    assert entry["checkpoints"] == ["cp_04_wh_retail"]
    assert "decision_dedup" in entry["audit"]["gaps"]


def test_corrupt_archive_write_keeps_the_original(root, monkeypatch):
    log = _run(root, 1)
    raw = log.read_bytes()
    monkeypatch.setattr(clean, "_pack", lambda data: gzip.compress(data[:-5]))
    done = clean.compact_run(_ctx(root), log, apply=True)
    assert (done.action, done.reason) == ("failed", "archive_mismatch")
    assert log.read_bytes() == raw
    assert sorted(p.name for p in log.parent.iterdir()) == ["ceo.log"]


def test_log_changed_during_compaction_is_kept(root, monkeypatch):
    log = _run(root, 1)
    real = clean._save_index

    def grow(ctx):
        real(ctx)
        with log.open("ab") as handle:
            handle.write(b"late.line version=1\r\n")

    monkeypatch.setattr(clean, "_save_index", grow)
    done = clean.compact_run(_ctx(root), log, apply=True)
    assert (done.action, done.reason) == ("failed", "source_changed")
    assert log.read_bytes().endswith(b"late.line version=1\r\n")


def test_lost_evidence_in_the_compact_view_keeps_the_original(root, monkeypatch):
    log = _run(root, 1)
    real = clean.compact_text

    def lossy(*a, **k):
        out = real(*a, **k)
        out.text = "\n".join(ln for ln in out.text.splitlines() if not ln.startswith("spend.store")) + "\n"
        return out

    monkeypatch.setattr(clean, "compact_text", lossy)
    done = clean.compact_run(_ctx(root), log, apply=True)
    assert (done.action, done.reason) == ("failed", "evidence_lost")
    assert log.is_file()


def test_interrupted_compaction_finishes_on_rerun(root, monkeypatch):
    log = _run(root, 1)

    def locked(path):
        raise PermissionError("locked")

    with monkeypatch.context() as m:
        m.setattr(clean, "_remove", locked)
        done = clean.compact_run(_ctx(root), log, apply=True)
    assert (done.action, done.reason) == ("failed", "io_error") and log.is_file()
    assert clean.compact_run(_ctx(root), log, apply=True).action == "compacted"
    assert clean.compact_run(_ctx(root), log, apply=True).action == "already"
    assert list(_index(root)) == ["1"]


def test_a_different_log_never_replaces_an_archive(root):
    log = _run(root, 1)
    clean.compact_run(_ctx(root), log, apply=True)
    packed = (log.parent / "ceo.log.gz").read_bytes()
    _run(root, 1, _text(_spend(sales=1)))
    done = clean.compact_run(_ctx(root), log, apply=True)
    assert (done.action, done.reason) == ("failed", "archive_conflict")
    assert (log.parent / "ceo.log.gz").read_bytes() == packed and log.is_file()


def test_unindexed_archive_is_not_overwritten(root):
    log = _run(root, 1)
    (log.parent / "ceo.log.gz").write_bytes(gzip.compress(b"other"))
    assert clean.compact_run(_ctx(root), log, apply=True).reason == "archive_conflict"


def test_corrupt_index_or_holds_stop_everything(root):
    log = _run(root, 1)
    for name in ("archive_index.json", "log_holds.json"):
        path = root / "games" / name
        path.write_text("{broken", encoding="utf-8")
        with pytest.raises(clean.CleanupError):
            _ctx(root)
        path.unlink()
    assert log.is_file()


def test_restore_returns_the_exact_bytes_and_age(root):
    log = _run(root, 1)
    raw, when = log.read_bytes(), log.stat().st_mtime
    clean.compact_run(_ctx(root), log, apply=True)
    assert clean.restore_run(_ctx(root), log).action == "restored"
    assert log.read_bytes() == raw and abs(log.stat().st_mtime - when) < 2
    assert clean.restore_run(_ctx(root), log).reason == "already_present"


def test_restore_refuses_a_tampered_archive(root):
    log = _run(root, 1)
    clean.compact_run(_ctx(root), log, apply=True)
    (log.parent / "ceo.log.gz").write_bytes(gzip.compress(b"tampered"))
    done = clean.restore_run(_ctx(root), log)
    assert (done.action, done.reason) == ("failed", "archive_mismatch") and not log.exists()


# --- compaction ---

def test_repeated_decisions_collapse_per_day():
    out = _compact(_held(), _held(), _held(), _held(reason="space"), _held(day=70), _held(hub="Gym Hub 51 2nd Street, Garment District"))
    lines = [ln for ln in out.text.splitlines() if ln.startswith("restock.held")]
    assert lines == [_held() + " suppressed=2", _held(reason="space"), _held(day=70),
                     _held(hub="Gym Hub 51 2nd Street, Garment District")]
    assert out.suppressed == 2


def test_existing_suppressed_counts_add_up_and_cycles_stay_apart():
    clip = _l("factory.raw.capped", "day=78 street=ba:street_fourthstreet number=46 item=ba:itemname_uncutgemsexpensive "
              "due=78 avail=1 need=9 reserve=5 rawCapBy=cash_reserve suppressed=3")
    later = clip.replace("due=78", "due=85")
    lines = [ln for ln in _compact(clip, clip, later).text.splitlines() if ln.startswith("factory.raw.capped")]
    assert lines == [clip.replace("suppressed=3", "suppressed=7"), later]


def test_compacted_decisions_pass_the_dedup_audit():
    out = _compact(_held(), _held())
    found = {f.name: f for f in audit.audit_log(audit.parse_run(out.text), audit.load_doctrine(DOCTRINE))}
    assert found["decision_dedup"].status == "pass" and found["unique_keys"].status == "pass"


def test_stock_trace_and_failures_survive_whole():
    keep = [_stock(amount=0), _stock(amount=0), _stock(phase="close"), CRASH, CRASH,
            _l("health.check", "day=69 status=fail reason=empty_slots"), _l("health.check", "day=69 status=fail reason=empty_slots"),
            _l("breaker.tripped", "day=69 slug=bare-open street=ba:street_ninthavenue number=15"),
            _l("cashier.missed", "day=69 reason=exception"), _l("cashier.missed", "day=69 reason=exception"),
            _l("building.skipped", "reason=rented"), _l("building.skipped", "reason=rented"),
            "some unstructured line"]
    lines = _compact(*keep).text.splitlines()
    assert lines[:2 + len(keep)] == [_l("mod.loaded", "build=3682"), MANIFEST, *keep]


def test_bulk_detail_is_tallied_and_left_in_the_archive():
    out = _compact(_l("day.rolled", "day=69"), _move(), _move(amount=-3), _l("contract.cover", f"day=69 street=ba:street_fifthavenue number=57 item={BAGS} onHand=5"))
    lines = out.text.splitlines()
    assert not any(ln.startswith(("spend.move", "contract.cover")) for ln in lines)
    assert "log.moved event=spend.move rows=2" in lines and "log.moved event=contract.cover rows=1" in lines
    assert out.moved == 3
    assert lines[-1].startswith("log.compacted ") and "lines=6 kept=3 suppressed=0 moved=3" in lines[-1]


def test_store_days_become_legacy_csv_rows():
    out = _compact(_spend(), _spend(70, 0))
    rows = list(csv.DictReader(out.csv.splitlines()))
    assert list(rows[0])[:3] == ["schema", "run_id", "ts_utc"]
    assert (rows[0]["schema"], rows[0]["run_id"], rows[0]["ts_utc"]) == ("0", "games-1", "2026-12-01T00:00:00Z")
    assert (rows[0]["day"], rows[0]["node_id"], rows[0]["sales"], rows[0]["profit"]) == ("69", STORE, "7675", "3685.23")
    assert rows[1]["sales"] == "0"
    assert _spend() in out.text.splitlines()


def test_empty_display_evidence_stays():
    good = _l("shelf.box", f"day=69 street=ba:street_fifthavenue number=57 item={BAGS} units=342 displayCap=300")
    bad = good.replace("displayCap=300", "displayCap=0")
    lines = _compact(good, bad).text.splitlines()
    assert good not in lines and bad in lines


def test_day_range_survives_when_only_detail_marks_its_ends():
    # Missing unit: the judge reads the first and last day from any line.
    lines = _compact(_move(60), _spend(69), _move(69), _move(80)).text.splitlines()
    assert _move(60) in lines and _move(80) in lines and _move(69) not in lines


def test_harvest_live_1_21_2_3_staff_held_keeps_the_ghost_staff_verdict():
    """Harvest: games/98, where folding staff.held changed ghost_staff into ops_verify_lost."""
    text = "\r\n".join([
        "mod.loaded version=1.21.2.3 build=3682",
        "staff.held version=1.21.2.3 day=1 employees=0 raised=0 aged=0 complaints=0 poach=0 sick=0",
        "staff.held version=1.21.2.3 day=1 employees=1 raised=0 aged=0 complaints=0 poach=0 sick=1",
        "ops.verified version=1.21.2.3 day=1 street=ba:street_seventhavenue number=15 cleaner=Cleaner shift=false person=false type= uniform=nopreset kept=false",
    ])
    facts = clean.read_facts(text)
    assert facts.failure == "ghost_staff"
    assert clean.evidence_kept(text, clean.compact_text(text, POLICY).text, facts, POLICY)


# --- protection ---

def test_active_run_is_never_touched(root):
    before = (root / "ceo.log").read_bytes()
    done = clean.compact_run(_ctx(root), root / "ceo.log", apply=True)
    assert (done.action, done.reason) == ("kept", "active_run")
    assert (root / "ceo.log").read_bytes() == before


def test_only_numbered_run_logs_are_accepted(root):
    odd = root / "games" / "keep-me" / "ceo.log"
    odd.write_text(_body(), encoding="utf-8")
    other = _run(root, 1).with_name("notes.log")
    other.write_text(_body(), encoding="utf-8")
    for path in (odd, other):
        with pytest.raises(clean.CleanupError):
            clean.compact_run(_ctx(root), path, apply=True)
        assert path.is_file()


@pytest.mark.parametrize("kind", ["open_soak", "unharvested_fail", "blessed"])
def test_held_runs_are_spared_by_both_tools(root, kind):
    log = _run(root, 1)
    ctx = _ctx(root)
    clean.hold(ctx, kind, run="1", note="look later")
    ctx = _ctx(root)
    assert clean.compact_run(ctx, log, apply=True).reason == kind
    assert clean.sweep(ctx, apply=True).reasons() == {"1": kind}
    assert log.is_file()
    clean.release(ctx, kind, run="1")
    assert clean.sweep(_ctx(root), apply=True).count("compacted") == 1


def test_named_checkpoint_investigation_spares_its_runs(root):
    loaded = _run(root, 1)
    minted = _run(root, 2, _text(_l("checkpoint.saved", "name=cp_04_wh_retail day=68 cash=1 elapsedMs=4"), _spend(), manifest=""))
    other = _run(root, 3, _text(_l("checkpoint.skipped", "name=cp_04_wh_retail reason=already_saved"), _spend(),
                                manifest=MANIFEST.replace("cp_04_wh_retail", "cp_03_hq_office")))
    ctx = _ctx(root)
    clean.hold(ctx, "cp_investigation", checkpoint="cp_04_wh_retail")
    assert clean.sweep(_ctx(root), apply=True).reasons() == {"1": "cp_investigation", "2": "cp_investigation", "3": "age"}
    assert loaded.is_file() and minted.is_file() and not other.exists()


def test_bad_holds_are_refused(root):
    _run(root, 1)
    ctx = _ctx(root)
    for args in (("whim", "1", ""), ("blessed", "99", ""), ("cp_investigation", "", "mysave"), ("blessed", "", "")):
        with pytest.raises(clean.CleanupError):
            clean.hold(ctx, args[0], run=args[1], checkpoint=args[2])
    with pytest.raises(clean.CleanupError):
        clean.release(ctx, "blessed", run="1")


def test_soak_marker_protects_its_run(root):
    inside = _run(root, 1)
    clean.soak_harness.arm(inside)
    older = _run(root, 2, days=30)
    watched = _run(root, 3, days=16)
    marker = clean.soak_harness.arm(root / "ceo.log")
    _age(marker, 18)
    assert clean.sweep(_ctx(root), apply=True).reasons() == {"1": "open_soak", "2": "age", "3": "open_soak"}
    assert inside.is_file() and watched.is_file() and not older.exists() and marker.is_file()


def test_failed_soak_waits_until_harvested(root):
    crashed = _run(root, 1, _text(_spend(), CRASH))
    noted = _run(root, 2, _text(_spend(), f"soak.walk status=fail reason=alarm_tick day=92 sales=10 version={V}"))
    ctx = _ctx(root)
    result = clean.sweep(ctx, apply=True)
    assert result.reasons() == {"1": "unharvested_fail", "2": "unharvested_fail"}
    assert result.runs[0].detail == "cashier_exception" and crashed.is_file() and noted.is_file()
    with pytest.raises(clean.CleanupError):
        clean.harvest(ctx, "1", "test_that_does_not_exist_anywhere")
    clean.harvest(ctx, "1", "test_failed_soak_waits_until_harvested")
    clean.harvest(ctx, "2", "special case: machine was busy")
    assert clean.sweep(_ctx(root), apply=True).count("compacted") == 2
    assert _index(root)["1"]["harvest"] == "test_failed_soak_waits_until_harvested"


def test_midgame_load_without_manifest_is_not_a_failure(root):
    _run(root, 1, _text(_spend(400), _l("autopilot.day", "day=401 ran=true"), _l("day.rolled", "day=401"), manifest=""))
    assert clean.sweep(_ctx(root), apply=False).reasons() == {"1": "age"}


def test_strongest_protection_wins(root):
    _run(root, 1, _text(_spend(), CRASH))
    ctx = _ctx(root)
    clean.hold(ctx, "blessed", run="1")
    assert clean.sweep(ctx).reasons() == {"1": "unharvested_fail"}
    clean.hold(ctx, "open_soak", run="1")
    assert clean.sweep(ctx).reasons() == {"1": "open_soak"}


# --- sweep ---

def test_sweep_previews_by_default_and_keeps_the_layout(root):
    old, young = _run(root, 1, days=15), _run(root, 2, days=13)
    (old.parent / "delivery-kept.txt").write_text("kept", encoding="utf-8")
    before = _tree(root)
    plan = clean.sweep(_ctx(root))
    assert plan.reasons() == {"1": "age", "2": "recent"} and plan.runs[0].action == "would_compact"
    assert _tree(root) == before
    clean.sweep(_ctx(root), apply=True)
    assert not old.exists() and young.is_file()
    assert sorted(p.name for p in (root / "games").iterdir() if p.is_dir()) == ["1", "2", "keep-me"]
    assert (old.parent / "delivery-kept.txt").read_text(encoding="utf-8") == "kept"
    assert (root / "ceo.log").read_bytes() == before["ceo.log"]
    assert clean.sweep(_ctx(root), apply=True).reasons() == {"1": "archived", "2": "recent"}


def test_old_analytics_are_gzipped_and_trace_is_left(root):
    log = _run(root, 1)
    (log.parent / "analytics").mkdir()
    (log.parent / "trace").mkdir()
    daily = log.parent / "analytics" / "store_daily.csv"
    daily.write_bytes(b"schema,day\n1,69\n")
    trace = log.parent / "trace" / "day-0069.jsonl"
    trace.write_bytes(b"{}\n")
    _age(daily, 20)
    _age(trace, 20)
    clean.sweep(_ctx(root), apply=True)
    assert not daily.exists() and trace.is_file()
    assert gzip.decompress((daily.parent / "store_daily.csv.gz").read_bytes()) == b"schema,day\n1,69\n"
    assert _index(root)["1"]["analytics"]["store_daily.csv"]["sha256"] == _sha(b"schema,day\n1,69\n")


def test_sweep_leaves_the_view_to_be_rebuilt_on_demand(root):
    log, other = _run(root, 1), _run(root, 2, _text(_held()))
    clean.sweep(_ctx(root), apply=True)
    assert sorted(p.name for p in log.parent.iterdir()) == ["ceo.log.gz", "legacy_store_daily.csv"]
    assert sorted(p.name for p in other.parent.iterdir()) == ["ceo.log.gz"]
    assert _index(root)["1"]["suppressed"] == 1
    assert clean.compact_run(_ctx(root), log).action == "would_compact"
    assert clean.compact_run(_ctx(root), log, apply=True).reason == "rebuilt"
    assert _held() + " suppressed=1" in (log.parent / "ceo.compact.log").read_text(encoding="utf-8")
    third = _run(root, 3)
    clean.sweep(_ctx(root), apply=True, keep_view=True)
    assert (third.parent / "ceo.compact.log").is_file()


def _bulky(n, seed):
    return _text(_spend(), *[_l("spend.move", f"day=69 amount={i} note={'m' * 200}") for i in range(n)],
                 _l("note.line", f"seed={seed}"))


def test_over_cap_warns_first_and_compacts_oldest_recent_runs(root):
    _run(root, 1, _bulky(3000, 1), days=5)
    _run(root, 2, _bulky(3000, 2), days=3)
    _run(root, 3, _bulky(1000, 3), days=1)
    result = clean.sweep(_ctx(root, _policy(totalDiskCapMB=1)), apply=True)
    assert result.warnings[0].startswith("log.warn reason=disk_cap ")
    assert result.reasons() == {"1": "disk_cap", "2": "recent", "3": "recent"}
    assert result.after < result.before and result.status == "done"


def test_purge_needs_consent_and_spares_protected_runs(root):
    _run(root, 1, _text(_spend(), *_noise(10000, 1)), days=40)
    _run(root, 2, _text(_spend(), *_noise(10000, 2)), days=30)
    _run(root, 3, _text(_spend(), *_noise(10000, 3)), days=20)
    policy = _policy(totalDiskCapMB=1)
    ctx = _ctx(root, policy)
    clean.sweep(ctx, apply=True)
    clean.hold(ctx, "blessed", run="1")
    result = clean.sweep(_ctx(root, policy), apply=True)
    assert result.status == "over_cap" and result.actions()["2"] == "would_purge"
    assert (root / "games" / "2" / "ceo.log.gz").is_file()
    result = clean.sweep(_ctx(root, policy), apply=True, purge=True)
    assert result.actions() == {"1": "kept", "2": "purged", "3": "already"}
    assert result.status == "done"
    folder = root / "games" / "2"
    assert sorted(p.name for p in folder.iterdir()) == ["legacy_store_daily.csv"]
    assert _index(root)["2"]["state"] == "purged" and _index(root)["2"]["sha256"]
    assert (root / "games" / "1" / "ceo.log.gz").is_file()
    assert clean.restore_run(_ctx(root, policy), folder / "ceo.log").reason == "purged"


def test_one_failure_does_not_stop_the_sweep(root):
    bad = _run(root, 1)
    (bad.parent / "ceo.log.gz").write_bytes(b"junk")
    _run(root, 2)
    result = clean.sweep(_ctx(root), apply=True)
    assert result.actions() == {"1": "failed", "2": "compacted"} and result.status == "partial"


def test_audit_reports_over_cap_as_a_gap(root):
    text = DOCTRINE.read_text(encoding="utf-8").replace("| `totalDiskCapMB` | 500 |", "| `totalDiskCapMB` | 0 |")
    found = audit.run_audit(root / "ceo.log", audit.parse_doctrine(text)).get("disk_cap")
    assert (found.status, found.owner) == ("gap", "10.6d.2")


# --- CLI ---

def test_cli_requires_an_audit(root, capsys):
    log = _run(root, 1)
    (root / "log_audit.json").write_text('{"findings": 3}', encoding="utf-8")
    assert clean_cli.main(["--root", str(root), "--apply"]) == 2
    assert "log.clean status=bad_audit" in capsys.readouterr().out
    (root / "log_audit.json").unlink()
    assert compact_cli.main(["--log", str(log), "--apply"]) == 2
    assert "log.compact status=missing_audit" in capsys.readouterr().out
    assert log.is_file()


def test_cli_hold_release_and_restore(root, capsys):
    log = _run(root, 1)
    base = ["--root", str(root)]
    assert clean_cli.main(base + ["--hold", "blessed", "--run", "1", "--note", "golden"]) == 0
    assert "log.hold status=held kind=blessed run=1" in capsys.readouterr().out
    assert clean_cli.main(base + ["--holds"]) == 0
    assert "kind=blessed run=1" in capsys.readouterr().out
    assert compact_cli.main(["--log", str(log), "--apply"]) == 0
    assert "log.compact status=kept run=1 reason=blessed" in capsys.readouterr().out
    assert clean_cli.main(base + ["--release", "blessed", "--run", "1"]) == 0
    assert compact_cli.main(["--log", str(log)]) == 0 and log.is_file()
    assert "log.compact status=would_compact run=1" in capsys.readouterr().out
    assert compact_cli.main(["--log", str(log), "--apply"]) == 0 and not log.exists()
    assert compact_cli.main(["--log", str(log), "--restore"]) == 0 and log.is_file()
    assert clean_cli.main(base + ["--purge"]) == 2


def test_cli_on_the_active_log_and_missing_root(root, tmp_path, capsys):
    assert compact_cli.main(["--log", str(root / "ceo.log"), "--apply"]) == 0
    assert "reason=active_run" in capsys.readouterr().out
    assert clean_cli.main(["--root", str(tmp_path / "nowhere")]) == 2
    assert "log.clean status=missing_root" in capsys.readouterr().out


# --- chains ---

def _cli(script, *args):
    done = subprocess.run([sys.executable, str(REPO / "script" / script), *map(str, args)],
                          capture_output=True, text=True, encoding="utf-8")
    assert done.returncode == 0, done.stdout + done.stderr
    return done.stdout


def test_chain_audit_gaps_archive_compact(tmp_path):
    """Chain: cemented 07 → live log audit → audit gaps → archive → compact."""
    # Winner: an expired run under a named cp_* investigation is kept; an expired free run is compacted.
    root = tmp_path / "ChaoticCEO"
    root.mkdir()
    (root / "ceo.log").write_text(_text(_held(), _held(), _l("day.rolled", "day=70")), encoding="utf-8")
    first = _run(root, 1)
    second = _run(root, 2)
    guarded = _run(root, 3, _text(_spend(), manifest=MANIFEST.replace("cp_04_wh_retail", "cp_03_hq_office")))
    raw = first.read_bytes()

    out = _cli("Audit-Logs.py", "--log", root / "ceo.log", "--no-save")
    assert "log.gap name=decision_dedup stage=t1 status=gap owner=unowned count=1" in out

    out = _cli("Compact-CeoLog.py", "--log", first, "--apply")
    assert f"log.compact status=compacted run=1 reason=asked sha256={_sha(raw)}" in out
    assert "suppressed=1 moved=2" in out and "audit_gaps=" in out
    assert gzip.decompress((first.parent / "ceo.log.gz").read_bytes()) == raw
    assert "decision_dedup" in _index(root)["1"]["audit"]["gaps"]
    view = (first.parent / "ceo.compact.log").read_text(encoding="utf-8")
    assert _held() + " suppressed=1" in view and _stock(amount=0) in view

    _cli("Clean-Logs.py", "--root", root, "--hold", "cp_investigation", "--checkpoint", "cp_03_hq_office")
    out = _cli("Clean-Logs.py", "--root", root, "--apply", "--verbose")
    assert out.splitlines()[0].startswith("log.clean status=done compacted=1 planned=0 kept=1 ")
    assert "log.run run=2 action=compacted reason=age" in out
    assert "log.run run=3 action=kept reason=cp_investigation" in out
    assert not second.exists() and guarded.is_file()

    out = _cli("Audit-Logs.py", "--log", first.parent / "ceo.compact.log", "--no-save", "--out", tmp_path / "after.md")
    assert "name=decision_dedup" not in out


def test_chain_over_cap_audit_warns_then_compacts(tmp_path):
    """Chain: cemented 07 → live log audit → audit gaps → archive → compact."""
    # Missing chain. Winner: the disk cap outranks the 14-day window for the oldest recent run.
    doctrine = tmp_path / "07_analytics_and_monitoring.md"
    doctrine.write_text(DOCTRINE.read_text(encoding="utf-8").replace("| `totalDiskCapMB` | 500 |", "| `totalDiskCapMB` | 1 |"), encoding="utf-8")
    root = tmp_path / "ChaoticCEO"
    root.mkdir()
    (root / "ceo.log").write_text(_text(_spend()), encoding="utf-8")
    old, new = _run(root, 1, _bulky(3000, 1), days=5), _run(root, 2, _bulky(3000, 2), days=2)
    assert "log.gap name=disk_cap stage=t1 status=gap owner=10.6d.2 count=1" in _cli(
        "Audit-Logs.py", "--log", root / "ceo.log", "--no-save", "--doctrine", doctrine)
    out = _cli("Clean-Logs.py", "--root", root, "--apply", "--doctrine", doctrine).splitlines()
    assert out[0].startswith("log.clean status=done compacted=1 ") and "audit_disk=gap" in out[0]
    assert out[1].startswith("log.warn reason=disk_cap ") and out[2].startswith("log.run run=1 action=compacted reason=disk_cap ")
    assert not old.exists() and new.is_file()
    assert "log.compact status=restored run=1" in _cli("Compact-CeoLog.py", "--log", old, "--restore", "--doctrine", doctrine)
    assert "name=disk_cap" in _cli("Audit-Logs.py", "--log", root / "ceo.log", "--no-save", "--doctrine", doctrine)
