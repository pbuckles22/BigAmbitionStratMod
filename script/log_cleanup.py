"""10.6d.2 offline log cleanup under doctrine 07.

Each inactive run in games/<n>/ is archived to ceo.log.gz and indexed by
SHA-256 before its ceo.log is removed. The daily CSV and, on request, a
compact view sit beside the archive. Run folders and the active root files are never removed.
"""

from __future__ import annotations

import csv
import gzip
import hashlib
import io
import json
import os
import re
import sys
import time
import zlib
from collections import Counter
from dataclasses import dataclass, field
from datetime import datetime, timezone
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hub_monitor  # noqa: E402
import log_audit  # noqa: E402
import soak_harness  # noqa: E402
import soak_judge  # noqa: E402

REPO = Path(__file__).resolve().parents[1]
LOG, GZ, VIEW, DAILY = "ceo.log", "ceo.log.gz", "ceo.compact.log", "legacy_store_daily.csv"
INDEX_NAME, HOLDS_NAME = "archive_index.json", "log_holds.json"
DAY = 86400
MB = 1024 * 1024

ANCHORS = ("Cleanup archives first", "`.log.gz` + SHA-256 index", "Warn before purge", "the active run", "a blessed run",
           "an open soak", "an unharvested FAIL", "a named `cp_*` investigation", "Do not migrate or break those folders",
           "Un-blessed inactive runs", "Gzip inactive T3 files")
HOLDS = ("open_soak", "unharvested_fail", "cp_investigation", "blessed")  # strongest first

# Bulk per-day detail that no soak judge reads. It stays whole in the archive.
DETAIL = {"spend.move", "spend.item", "contract.cover", "contract.short", "shelf.box", "shelf.keep", "shelf.need",
          "shelf.gap", "building.pulse", "csv.written", "hr.kept", "staff.planned", "time.cared"}
# Decision lines the soak judge counts one by one.
JUDGED = {"cashier.missed", "cleaner.missed", "staff.held"}
MONEY = ("sales", "goods", "wages", "rent", "marketing", "theft", "license", "ongoing", "profit")
_FAILURE = re.compile(r"crash|alarm|error|exception|breaker\.tripped|autopilot\.(paused|halted)|SILENT_NOOP|PARTIAL_MUTATION")
_FAIL_MARK = re.compile(r" status=fail\b| mutation=(rolled_back|dirty)\b")
_SOAK_FAIL = re.compile(r"^soak\.[\w.]+ status=fail(?: reason=(\S+))?", re.M)
_CP = re.compile(r"^cp_\w+$")
_SUPPRESSED = re.compile(r" suppressed=(\d+)")


class CleanupError(ValueError):
    def __init__(self, status, detail=""):
        super().__init__(f"{status}: {detail}")
        self.status, self.detail = status, detail


# ---------------------------------------------------------------- doctrine

@dataclass(frozen=True)
class Policy:
    keep_days: int
    analytics_days: int
    cap_mb: int
    verdicts: tuple
    join_keys: tuple
    wall_max: float


def parse_policy(text: str) -> Policy:
    doc = log_audit.parse_doctrine(text)
    for anchor in ANCHORS:
        if anchor not in text:
            raise log_audit.DoctrineError(f"cleanup: '{anchor}' not found in doctrine")
    for key in ("runsKeepRealDays", "analyticsCompressDays"):
        if key not in doc.retention:
            raise log_audit.DoctrineError(f"{key} missing in doctrine")
    r = doc.retention
    return Policy(r["runsKeepRealDays"], r["analyticsCompressDays"], r["totalDiskCapMB"], doc.verdicts, doc.join_keys, doc.wall_max)


def load_policy(path: Path = log_audit.DOCTRINE_PATH) -> Policy:
    path = Path(path)
    if not path.is_file():
        raise log_audit.DoctrineError(f"doctrine file missing: {path}")
    return parse_policy(path.read_text(encoding="utf-8"))


# ---------------------------------------------------------------- files

def _sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def _stamp(when: float) -> str:
    return datetime.fromtimestamp(when, timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def _pack(data: bytes) -> bytes:
    return gzip.compress(data, compresslevel=6, mtime=0)


def _unpack(data: bytes):
    try:
        return gzip.decompress(data)
    except (OSError, EOFError, zlib.error):
        return None


def _put(path: Path, data: bytes, durable: bool = True) -> None:
    tmp = path.with_name(path.name + ".tmp")
    try:
        with tmp.open("wb") as handle:
            handle.write(data)
            if durable:
                handle.flush()
                os.fsync(handle.fileno())
        os.replace(tmp, path)
    finally:
        if tmp.exists():
            tmp.unlink()


def _remove(path: Path) -> None:
    Path(path).unlink()


def _linked(path: Path) -> bool:
    return path.is_symlink() or (hasattr(os.path, "isjunction") and os.path.isjunction(path))


def _read_json(path: Path, status: str, default):
    if not path.exists():
        return default
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError) as err:
        raise CleanupError(status, f"{path.name}: {err}") from err


def _write_json(path: Path, body) -> None:
    _put(path, (json.dumps(body, indent=1) + "\n").encode("utf-8"))


def used_bytes(root: Path) -> int:
    total = 0
    for folder, _, names in os.walk(root):
        for name in names:
            try:
                total += os.path.getsize(os.path.join(folder, name))
            except OSError:
                pass
    return total


# ---------------------------------------------------------------- context

@dataclass
class Context:
    root: Path
    policy: Policy
    audit: dict
    index: dict
    holds: dict
    now: float

    @property
    def games(self) -> Path:
        return self.root / "games"


def read_audit(path: Path) -> dict:
    path = Path(path)
    if not path.is_file():
        raise CleanupError("missing_audit", f"run script/Audit-Logs.py first; {path} is absent")
    body = _read_json(path, "bad_audit", None)
    findings = body.get("findings") if isinstance(body, dict) else None
    if not isinstance(findings, list) or not findings or not all(isinstance(f, dict) and "name" in f and "status" in f for f in findings):
        raise CleanupError("bad_audit", f"{path.name} has no findings")
    disk = next((f["status"] for f in findings if f["name"] == "disk_cap"), "missing")
    return {"version": str(body.get("version", "")), "checkpoint": str(body.get("checkpoint", "")),
            "days": str(body.get("days", "")), "disk_cap": disk,
            "gaps": [f["name"] for f in findings if f["status"] == "gap"]}


def open_root(root: Path, policy: Policy, audit_path: Path | None = None, now: float | None = None) -> Context:
    root = Path(root)
    if not root.is_dir():
        raise CleanupError("missing_root", str(root))
    found = read_audit(audit_path or root / log_audit.DATA_NAME)
    games = root / "games"
    if _linked(games):
        raise CleanupError("bad_root", "games is a link")
    index = _read_json(games / INDEX_NAME, "bad_index", {"runs": {}})
    if not isinstance(index, dict) or not isinstance(index.get("runs"), dict) or not all(
            isinstance(e, dict) and {"sha256", "state", "mtime"} <= set(e) for e in index["runs"].values()):
        raise CleanupError("bad_index", f"{INDEX_NAME} is malformed")
    holds = _read_json(games / HOLDS_NAME, "bad_holds", {"holds": [], "harvested": {}})
    if not isinstance(holds, dict) or not isinstance(holds.get("holds"), list) or not isinstance(holds.get("harvested"), dict) or not all(
            isinstance(h, dict) and h.get("kind") in HOLDS for h in holds["holds"]):
        raise CleanupError("bad_holds", f"{HOLDS_NAME} is malformed")
    return Context(root, policy, found, index["runs"], holds, time.time() if now is None else now)


def _save_index(ctx: Context) -> None:
    _write_json(ctx.games / INDEX_NAME, {"runs": ctx.index})


def _save_holds(ctx: Context) -> None:
    _write_json(ctx.games / HOLDS_NAME, ctx.holds)


def run_folders(ctx: Context) -> list:
    if not ctx.games.is_dir():
        return []
    return sorted((p for p in ctx.games.iterdir() if p.name.isascii() and p.name.isdigit() and p.is_dir() and not _linked(p)),
                  key=lambda p: int(p.name))


def locate(log: Path):
    """(root, run id) for a ceo.log path. The run id is empty for the active log."""
    log = Path(os.path.abspath(log))
    if log.name != LOG:
        raise CleanupError("bad_log", f"{log.name} is not {LOG}")
    folder = log.parent
    if folder.parent.name == "games":
        if not (folder.name.isascii() and folder.name.isdigit()) or not folder.is_dir() or _linked(folder) or _linked(log):
            raise CleanupError("bad_log", f"{folder} is not a numbered run folder")
        return folder.parent.parent, folder.name
    return folder, ""


# ---------------------------------------------------------------- holds

def _target(ctx, kind, run, checkpoint, must_exist=True):
    run, checkpoint = str(run or ""), str(checkpoint or "")
    if kind not in HOLDS:
        raise CleanupError("bad_hold", f"kind must be one of {', '.join(HOLDS)}")
    if kind == "cp_investigation":
        if run or not _CP.match(checkpoint):
            raise CleanupError("bad_hold", "cp_investigation takes one cp_* checkpoint")
    elif checkpoint or not run:
        raise CleanupError("bad_hold", f"{kind} takes one run number")
    elif must_exist and run not in {p.name for p in run_folders(ctx)}:
        raise CleanupError("bad_hold", f"no run {run}")
    return run, checkpoint


def _find_hold(ctx, kind, run, checkpoint):
    return next((h for h in ctx.holds["holds"] if (h["kind"], h.get("run", ""), h.get("checkpoint", "")) == (kind, run, checkpoint)), None)


def hold(ctx: Context, kind: str, run: str = "", checkpoint: str = "", note: str = "") -> None:
    run, checkpoint = _target(ctx, kind, run, checkpoint)
    if _find_hold(ctx, kind, run, checkpoint):
        return
    ctx.holds["holds"].append({"kind": kind, "run": run, "checkpoint": checkpoint, "note": note, "since": _stamp(ctx.now)})
    _save_holds(ctx)


def release(ctx: Context, kind: str, run: str = "", checkpoint: str = "") -> None:
    found = _find_hold(ctx, kind, *_target(ctx, kind, run, checkpoint, must_exist=False))
    if not found:
        raise CleanupError("bad_hold", "no such hold")
    ctx.holds["holds"].remove(found)
    _save_holds(ctx)


def _known_test(name: str) -> bool:
    if not re.fullmatch(r"\w{4,}", name):
        return False
    needle = re.compile(rf"\b(def|void|Task)\s+{name}\s*\(")
    for folder, pattern in ((REPO / "tests", "*.py"), (REPO / "src" / "ChaoticCEO.Tests", "*.cs")):
        for path in folder.glob(pattern):
            if needle.search(path.read_text(encoding="utf-8", errors="replace")):
                return True
    return False


def harvest(ctx: Context, run: str, evidence: str) -> None:
    """Release a failed run once a named Tier 1 test or a special case covers it."""
    run, _ = _target(ctx, "unharvested_fail", run, "")
    evidence = (evidence or "").strip()
    special = evidence.startswith("special case:") and evidence[len("special case:"):].strip()
    if not special and not _known_test(evidence):
        raise CleanupError("bad_hold", f"'{evidence}' is neither a test in this repo nor 'special case: <reason>'")
    ctx.holds["harvested"][run] = evidence
    found = _find_hold(ctx, "unharvested_fail", run, "")
    if found:
        ctx.holds["holds"].remove(found)
    _save_holds(ctx)


# ---------------------------------------------------------------- run facts

@dataclass
class Facts:
    version: str = ""
    checkpoints: list = field(default_factory=list)
    failure: str = ""
    midgame: bool = False
    parsed: object = None


def _checkpoints(text: str) -> list:
    found = []
    for hit in re.finditer(r"^(?:run\.manifest .*?\bcheckpoint=|checkpoint\.saved .*?\bname=)(cp_\w+)", text, re.M):
        if hit.group(1) not in found:
            found.append(hit.group(1))
    return found


def _first_day(text: str) -> int:
    for line in text.splitlines():
        if line.startswith("routes.written "):
            continue
        hit = re.search(r" day=(\d+)", line)
        if hit and int(hit.group(1)) > 0:
            return int(hit.group(1))
    return 0


def read_facts(text: str) -> Facts:
    parsed = soak_judge.parse_log(text)
    # A run that opens mid-game was loaded from a save and has no new-game intro.
    midgame = _first_day(text) > 1
    verdict = soak_judge.judge_parsed(parsed, from_checkpoint=midgame)
    noted = _SOAK_FAIL.search(text)
    failure = (noted.group(1) or "soak_fail") if noted else (verdict.reason if verdict.status == "fail" else "")
    return Facts(parsed.version, _checkpoints(text), failure, midgame, parsed)


def protection(ctx: Context, run: str, mtime: float, checkpoints, failure: str):
    """(reason, detail) for the strongest protection, or ('', '')."""
    mine = {h["kind"]: h.get("note", "") for h in ctx.holds["holds"] if h.get("run") == run}
    if "open_soak" in mine:
        return "open_soak", mine["open_soak"]
    if soak_harness.marker_path(ctx.games / run / LOG).is_file():
        return "open_soak", soak_harness.MARKER_NAME
    marker = soak_harness.marker_path(ctx.root / LOG)
    # A run archived after the watcher armed may be the run it watched.
    if marker.is_file() and mtime >= marker.stat().st_mtime:
        return "open_soak", soak_harness.MARKER_NAME
    if "unharvested_fail" in mine:
        return "unharvested_fail", mine["unharvested_fail"]
    if failure and run not in ctx.holds["harvested"]:
        return "unharvested_fail", failure
    for h in ctx.holds["holds"]:
        if h["kind"] == "cp_investigation" and h.get("checkpoint") in checkpoints:
            return "cp_investigation", h["checkpoint"]
    if "blessed" in mine:
        return "blessed", mine["blessed"]
    return "", ""


# ---------------------------------------------------------------- compaction

@dataclass
class Compacted:
    text: str
    csv: str
    lines: int = 0
    kept: int = 0
    suppressed: int = 0
    moved: int = 0
    daily: int = 0


def _event(line: str) -> str:
    return line.split(" ", 1)[0]


def _is_failure(event: str, line: str) -> bool:
    return bool(_FAILURE.search(event) or _FAIL_MARK.search(line))


def _is_detail(event: str, line: str) -> bool:
    if event not in DETAIL or _FAIL_MARK.search(line):
        return False
    if event == "shelf.box":
        row = soak_judge._fields(line)
        return not (soak_judge._num(row, "displayCap") <= 0 and soak_judge._num(row, "units") > 0)
    return True


def _count(row) -> int:
    raw = row.get("suppressed", "0")
    return int(raw) if raw.isdigit() else 0


def compact_text(text: str, policy: Policy, run_id: str = "", stamp: str = "", sha: str = "") -> Compacted:
    lines = [ln.strip() for ln in text.splitlines() if ln.strip()]
    suffixes = tuple("." + v for v in policy.verdicts)
    days = [soak_judge._day(soak_judge._fields(ln)) if "day=" in ln else 0 for ln in lines]
    detail = [_is_detail(_event(ln), ln) for ln in lines]
    positive = [d for d in days if d > 0]
    # One row at each end of the day range stays, so the judge sees the same range.
    edges = set()
    if positive:
        stays = {d for d, gone in zip(days, detail) if not gone}
        edges = {days.index(d) for d in (min(positive), max(positive)) if d not in stays}

    out, first, extra, moved, daily = [], {}, Counter(), Counter(), []
    for i, line in enumerate(lines):
        event = _event(line)
        if event == "spend.store":
            daily.append(hub_monitor.fields(line))
        if detail[i] and i not in edges:
            moved[event] += 1
            continue
        if event.endswith(suffixes) and event not in JUDGED and days[i] > 0 and not _is_failure(event, line):
            row = hub_monitor.fields(line)
            key = log_audit.decision_key(event, row)
            if key in first:
                extra[first[key]] += 1 + _count(row)
                continue
            first[key] = len(out)
        out.append(line)
    for at, n in extra.items():
        total = n + _count(hub_monitor.fields(out[at]))
        if _SUPPRESSED.search(out[at]):
            out[at] = _SUPPRESSED.sub(f" suppressed={total}", out[at], count=1)
        else:
            out[at] += f" suppressed={total}"

    kept, gone = len(out), sum(moved.values())
    folded = len(lines) - kept - gone
    out += [f"log.moved event={e} rows={n}" for e, n in sorted(moved.items())]
    out.append(f"log.compacted lines={len(lines)} kept={kept} suppressed={folded} moved={gone} archive={GZ} sha256={sha or 'none'}")

    buf = io.StringIO()
    writer = csv.writer(buf, lineterminator="\n")
    writer.writerow([*policy.join_keys, "version", "day", "node_id", "kind", *MONEY])
    keys = {"schema": "0", "run_id": run_id, "ts_utc": stamp}
    for row in daily:
        writer.writerow([*(keys.get(k, "") for k in policy.join_keys), row.get("version", ""), row.get("day", ""),
                         f"{row.get('street', '')} {row.get('number', '')}".strip(), row.get("kind", ""),
                         *(row.get(m, "") for m in MONEY)])
    return Compacted("\n".join(out) + "\n", buf.getvalue(), len(lines), kept, folded, gone, len(daily))


def evidence_kept(text: str, view: str, facts: Facts, policy: Policy) -> bool:
    """The compact view must give the same soak verdicts and keep every failure and zero row."""
    after = soak_judge.parse_log(view)
    for judge in (lambda p: soak_judge.judge_parsed(p, from_checkpoint=facts.midgame),
                  lambda p: soak_judge.wall_check(p, max_mean=policy.wall_max, from_checkpoint=facts.midgame)):
        if judge(facts.parsed) != judge(after):
            return False

    def vital(body):
        rows = Counter()
        for ln in body.splitlines():
            ln = ln.strip()
            event = _event(ln)
            if event in ("mod.loaded", "run.manifest") or event in log_audit._SNAPSHOTS or _is_failure(event, ln):
                rows[ln] += 1
        return rows

    return vital(text) == vital(view)


# ---------------------------------------------------------------- one run

@dataclass
class Outcome:
    run: str
    action: str
    reason: str
    detail: str = ""
    sha256: str = ""
    before: int = 0
    after: int = 0
    suppressed: int = 0
    moved: int = 0
    analytics: int = 0


def _decode(data: bytes) -> str:
    return data.decode("utf-8", errors="replace")


def _archive_bytes(ctx: Context, run: str):
    """The verified original bytes of an archived run, or None."""
    path = ctx.games / run / GZ
    if not path.is_file():
        return None
    data = _unpack(path.read_bytes())
    return data if data is not None and _sha(data) == ctx.index[run]["sha256"] else None


def compact_run(ctx: Context, log: Path, apply: bool = False, reason: str = "asked", keep_view: bool = True) -> Outcome:
    root, run = locate(log)
    if os.path.normcase(os.path.abspath(root)) != os.path.normcase(os.path.abspath(ctx.root)):
        raise CleanupError("bad_log", f"{log} is outside {ctx.root}")
    if not run:
        return Outcome("active", "kept", "active_run")
    try:
        return _compact_run(ctx, run, apply, reason, keep_view)
    except OSError as err:
        return Outcome(run, "failed", "io_error", str(err))


def _rebuild_view(ctx: Context, run: str, apply: bool) -> Outcome:
    entry, target = ctx.index[run], ctx.games / run / VIEW
    if target.is_file():
        return Outcome(run, "already", "archived", sha256=entry["sha256"])
    why, detail = protection(ctx, run, entry["mtime"], entry.get("checkpoints", []), entry.get("failure", ""))
    if why:
        return Outcome(run, "kept", why, detail)
    raw = _archive_bytes(ctx, run)
    if raw is None:
        return Outcome(run, "failed", "archive_mismatch")
    text = _decode(raw)
    view = compact_text(text, ctx.policy, run_id=f"games-{run}", stamp=_stamp(entry["mtime"]), sha=entry["sha256"])
    if not evidence_kept(text, view.text, read_facts(text), ctx.policy):
        return Outcome(run, "failed", "evidence_lost")
    body = view.text.encode("utf-8")
    if apply:
        _put(target, body, durable=False)
    return Outcome(run, "compacted" if apply else "would_compact", "rebuilt", sha256=entry["sha256"], after=len(body),
                   suppressed=view.suppressed, moved=view.moved)


def _compact_run(ctx: Context, run: str, apply: bool, reason: str, keep_view: bool) -> Outcome:
    folder = ctx.games / run
    log, packed_path = folder / LOG, folder / GZ
    entry = ctx.index.get(run)
    if not log.is_file():
        if entry and entry["state"] == "archived":
            return _rebuild_view(ctx, run, apply)
        return Outcome(run, "failed", "purged" if entry else "missing_log")

    raw, mtime = log.read_bytes(), log.stat().st_mtime
    sha, text = _sha(raw), _decode(raw)
    facts = read_facts(text)
    why, detail = protection(ctx, run, mtime, facts.checkpoints, facts.failure)
    if why:
        return Outcome(run, "kept", why, detail, before=len(raw), after=len(raw))
    if (entry and (entry["sha256"] != sha or entry["state"] != "archived")) or (
            packed_path.exists() and _unpack(packed_path.read_bytes()) != raw):
        return Outcome(run, "failed", "archive_conflict", before=len(raw), after=len(raw))

    view = compact_text(text, ctx.policy, run_id=f"games-{run}", stamp=_stamp(mtime), sha=sha)
    if not evidence_kept(text, view.text, facts, ctx.policy):
        return Outcome(run, "failed", "evidence_lost", before=len(raw), after=len(raw))
    packed = _pack(raw)
    body = view.text.encode("utf-8") if keep_view else b""
    table = view.csv.encode("utf-8") if view.daily else b""
    done = Outcome(run, "would_compact", reason, sha256=sha, before=len(raw), after=len(packed) + len(body) + len(table),
                   suppressed=view.suppressed, moved=view.moved)
    if not apply:
        return done

    # 1. Archive and prove it from disk. 2. Index. 3. Remove the original.
    _put(packed_path, packed)
    stored = packed_path.read_bytes()
    back = _unpack(stored)
    if back is None or _sha(back) != sha:
        if not entry:
            packed_path.unlink()
        return Outcome(run, "failed", "archive_mismatch", before=len(raw), after=len(raw))
    if body:
        _put(folder / VIEW, body, durable=False)
    if table:
        _put(folder / DAILY, table, durable=False)
    ctx.index[run] = {
        "state": "archived", "sha256": sha, "bytes": len(raw), "gz_sha256": _sha(stored), "gz_bytes": len(stored),
        "compact_bytes": len(body), "mtime": mtime, "logged": _stamp(mtime), "archived": _stamp(ctx.now),
        "version": facts.version, "checkpoints": facts.checkpoints, "failure": facts.failure,
        "harvest": ctx.holds["harvested"].get(run, ""), "reason": reason,
        "lines": view.lines, "suppressed": view.suppressed, "moved": view.moved, "daily_rows": view.daily,
        "audit": ctx.audit, "analytics": (entry or {}).get("analytics", {}),
    }
    try:
        _save_index(ctx)
    except OSError:
        ctx.index.pop(run)
        if entry:
            ctx.index[run] = entry
        raise
    if _archive_bytes(ctx, run) is None:
        return Outcome(run, "failed", "archive_mismatch", before=len(raw), after=len(raw))
    if _sha(log.read_bytes()) != sha:
        return Outcome(run, "failed", "source_changed", before=len(raw), after=len(raw))
    _remove(log)
    done.action = "compacted"
    return done


def restore_run(ctx: Context, log: Path) -> Outcome:
    _, run = locate(log)
    if not run:
        return Outcome("active", "kept", "active_run")
    entry = ctx.index.get(run)
    if not entry:
        return Outcome(run, "failed", "not_archived")
    if entry["state"] != "archived":
        return Outcome(run, "failed", entry["state"])
    target = ctx.games / run / LOG
    if target.exists():
        return Outcome(run, "kept", "already_present")
    try:
        data = _archive_bytes(ctx, run)
        if data is None:
            return Outcome(run, "failed", "archive_mismatch")
        _put(target, data)
        os.utime(target, (entry["mtime"], entry["mtime"]))
    except OSError as err:
        return Outcome(run, "failed", "io_error", str(err))
    return Outcome(run, "restored", "asked", sha256=entry["sha256"], after=len(data))


# ---------------------------------------------------------------- sweep

def _compress_analytics(ctx: Context, run: str, apply: bool) -> int:
    folder = ctx.games / run / "analytics"
    if not folder.is_dir() or _linked(folder):
        return 0
    count = 0
    for path in sorted(folder.iterdir()):
        if path.suffix not in (".csv", ".jsonl") or not path.is_file() or _linked(path):
            continue
        if ctx.now - path.stat().st_mtime <= ctx.policy.analytics_days * DAY:
            continue
        target = path.with_name(path.name + ".gz")
        raw = path.read_bytes()
        if target.exists() and _unpack(target.read_bytes()) != raw:
            raise OSError(f"{target.name} already holds other data")
        count += 1
        if not apply:
            continue
        _put(target, _pack(raw))
        if _unpack(target.read_bytes()) != raw:
            raise OSError(f"{target.name} failed verification")
        ctx.index[run].setdefault("analytics", {})[path.name] = {"sha256": _sha(raw), "bytes": len(raw)}
        _save_index(ctx)
        _remove(path)
    return count


def _purge_size(folder: Path) -> int:
    return sum((folder / n).stat().st_size for n in (GZ, VIEW) if (folder / n).is_file())


def _purge(ctx: Context, run: str) -> None:
    entry = ctx.index[run]
    entry["state"], entry["purged"] = "purged", _stamp(ctx.now)
    _save_index(ctx)
    for name in (GZ, VIEW):
        if (ctx.games / run / name).is_file():
            _remove(ctx.games / run / name)


@dataclass
class Sweep:
    status: str = "done"
    runs: list = field(default_factory=list)
    warnings: list = field(default_factory=list)
    before: int = 0
    after: int = 0

    def count(self, action) -> int:
        return sum(1 for r in self.runs if r.action == action)

    def reasons(self) -> dict:
        return {r.run: r.reason for r in self.runs}

    def actions(self) -> dict:
        return {r.run: r.action for r in self.runs}


def _mb(n) -> str:
    return f"{n / MB:.1f}"


def sweep(ctx: Context, apply: bool = False, purge: bool = False, keep_view: bool = False) -> Sweep:
    cap = ctx.policy.cap_mb * MB
    result = Sweep(before=used_bytes(ctx.root))
    used = result.before
    if used > cap:
        result.warnings.append(f"log.warn reason=disk_cap used_mb={_mb(used)} cap_mb={ctx.policy.cap_mb} audit_disk={ctx.audit['disk_cap']}")

    done, ages = {}, {}

    def take(outcome):
        nonlocal used
        if outcome.action in ("would_compact", "compacted"):
            used += outcome.after - outcome.before
        done[outcome.run] = outcome

    recent = []
    for folder in run_folders(ctx):
        run, log, entry = folder.name, folder / LOG, ctx.index.get(folder.name)
        if log.is_file() and not _linked(log):
            ages[run] = log.stat().st_mtime
            if ctx.now - ages[run] > ctx.policy.keep_days * DAY:
                take(compact_run(ctx, log, apply, "age", keep_view))
            else:
                done[run] = Outcome(run, "skipped", "recent")
                recent.append(run)
        elif entry:
            ages[run] = entry["mtime"]
            why, detail = protection(ctx, run, entry["mtime"], entry.get("checkpoints", []), entry.get("failure", ""))
            if entry["state"] != "archived":
                done[run] = Outcome(run, "skipped", entry["state"])
            else:
                done[run] = Outcome(run, "kept", why, detail) if why else Outcome(run, "already", "archived", sha256=entry["sha256"])

    # Over the cap: archive younger runs, oldest first. This loses nothing.
    for run in sorted(recent, key=lambda r: (ages[r], int(r))):
        if used <= cap:
            break
        take(compact_run(ctx, ctx.games / run / LOG, apply, "disk_cap", keep_view))

    for run, outcome in done.items():
        if outcome.action in ("compacted", "would_compact", "already"):
            try:
                outcome.analytics = _compress_analytics(ctx, run, apply)
            except OSError as err:
                outcome.action, outcome.reason, outcome.detail = "failed", "io_error", str(err)
    if apply:
        used = used_bytes(ctx.root)

    # Still over: only now may archives be deleted, and only with consent.
    if used > cap:
        victims = sorted((r for r, o in done.items() if o.action in ("compacted", "would_compact", "already")),
                         key=lambda r: (ages[r], int(r)))
        result.warnings.append(f"log.warn reason=purge_needed used_mb={_mb(used)} cap_mb={ctx.policy.cap_mb} candidates={len(victims)}")
        left = used
        for run in victims:
            if left <= cap:
                break
            folder = ctx.games / run
            size = _purge_size(folder) if done[run].action != "would_compact" else done[run].after
            if apply and purge:
                try:
                    _purge(ctx, run)
                except OSError as err:
                    done[run] = Outcome(run, "failed", "io_error", str(err))
                    continue
                done[run] = Outcome(run, "purged", "disk_cap", before=size)
            else:
                done[run] = Outcome(run, "would_purge", "disk_cap", before=size)
            left -= size
        if apply:
            used = used_bytes(ctx.root)

    result.runs = [done[r] for r in sorted(done, key=int)]
    result.after = used
    if result.count("failed"):
        result.status = "partial"
    elif used > cap:
        result.status = "over_cap"
    else:
        result.status = "done" if apply else "preview"
    return result


# ---------------------------------------------------------------- output

def _tail(o: Outcome) -> str:
    return f" detail={o.detail}" if o.detail else ""


def _sizes(o: Outcome) -> str:
    sha = f" sha256={o.sha256}" if o.sha256 else ""
    return f"{sha} before={o.before} after={o.after} suppressed={o.suppressed} moved={o.moved}"


def audit_fields(ctx: Context) -> str:
    return f"audit_gaps={len(ctx.audit['gaps'])} audit_disk={ctx.audit['disk_cap']} version={ctx.audit['version'] or 'missing'}"


def compact_line(ctx: Context, o: Outcome) -> str:
    return f"log.compact status={o.action} run={o.run} reason={o.reason}{_sizes(o)} {audit_fields(ctx)}{_tail(o)}"


def sweep_lines(ctx: Context, s: Sweep, verbose: bool = False) -> list:
    head = (f"log.clean status={s.status} compacted={s.count('compacted')} planned={s.count('would_compact')} "
            f"kept={s.count('kept')} recent={sum(1 for r in s.runs if r.reason == 'recent')} archived={s.count('already')} "
            f"purged={s.count('purged')} purge_planned={s.count('would_purge')} failed={s.count('failed')} "
            f"analytics={sum(r.analytics for r in s.runs)} before_mb={_mb(s.before)} after_mb={_mb(s.after)} "
            f"cap_mb={ctx.policy.cap_mb} keep_days={ctx.policy.keep_days} {audit_fields(ctx)}")
    out = [head, *s.warnings]
    tally = Counter(r.reason for r in s.runs if r.action == "kept")
    out += [f"log.kept reason={k} runs={n}" for k, n in sorted(tally.items())]
    for r in s.runs:
        if verbose or r.action in ("failed", "purged", "would_purge") or r.reason == "disk_cap":
            out.append(f"log.run run={r.run} action={r.action} reason={r.reason}{_sizes(r)}{_tail(r)}")
    return out
