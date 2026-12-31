---
name: soak-protocol
description: Detailed Tier 2 soak execution, continue-log performance thresholds (Check-SoakLog.py), Walk-Soak watcher rules, and Regression vs Special Case classification.
---

# Soak Protocol — Deep Reference

## Watcher Mechanics (`Judge-Soak.py` & `Walk-Soak.py`)
- `Judge-Soak.py --expect-version <v> --day-limit 6 --watch` (default `--interval 1`) prints `ignore_bytes=…` and stays `pending` (`missing_log` / `waiting_for_boot` / `waiting_for_sales`) until a **new** `mod.loaded` after watch start. Prior sales in old logs never count; instant `pass` on an old log is a bug (restart watch before new game).
- `--day-limit 6` is the fail-by if sales never appear; still leave skip running through day 6 so `Check-SoakWall.py --expect-version <v>` can score the full window. From **1.25.42**, Day-1 and phase-close need five Day 2+ `perf.summary skipActive=` samples (`mean <= 13.0s`); a checkpoint mini-win needs six post-load samples (`mean <= 13.40952s`). Checkpoint mean `modMs` over **3137.65** fails `slow_mod`. Day-1 and phase-close mean `modMs` over **2677.52** fails `slow_mod`. Two days in a row over **20 s** fail `slow_clock` as a stall. A single-day spike is OK. Older logs keep ≥3 samples and `mean <= 13.0s`.
- For features that cannot exist on the starter (HQ, Store #2, staffed 14h, loans, marketing, war), do not guess a day count: run `Walk-Soak.py --watch` until `reason=<piece>` (`--until-day` is fail ceiling, not target). See `TEST_PLAN.md` → *How long to let skip run*.
- **Checkpoint soaks (after Phase 0, hard rule):** if a named `cp_*` save exists and the story starts after that milestone, an individual Phase C–E mini-win **must** load that save. Start watchers with `--from-checkpoint <name>` and wait for `waiting_for_boot`, then load the save, then Walk-Soak until that piece. The load ask names **who** and the save (`Load Game → Aldo Robinson → cp_03_hq_office`). Never a save name alone, and never a placeholder such as `[Run A character]`. Day-1 watchers without `--from-checkpoint` treat `--day-limit 6` as calendar day 6, so a mid-game `cp_*` load fails `no_sales` at once. If the save was loaded first, quit, start the checkpoint watchers, then load again. Checkpoint wall samples start after the load day and skip `skipHeld > 0`; Day-1 new-game samples still start on calendar day 2. Pass `--from-checkpoint` to `Check-SoakWall.py` on those runs. From **1.25.42** that checkpoint wall uses the six-sample full window and the **13.40952 s** ceiling. Checkpoint mean `modMs` over **3137.65** fails `slow_mod`. Do not replay Day 1 to save calendar time later — load now. If the save is missing, mint it on a Day-1 run first. A `cp_*` load is **not** the phase-close ship gate. Phase C, D, and E close, and **10.7d.2**, stay new-game Day-1 soaks. Missing a community day window in `06_soak_milestones_and_copilot.md` is calibration, not a hard Walk-Soak FAIL.

## Continue Log (`Check-SoakLog.py` — Not a Ship Gate)
Continue runs past day 6 do not replace new-game sales PASS or Day 2–6 mean wall. Run:
`python script/Check-SoakLog.py --expect-version <public-version>`
- Prints `wallMean=` and does **not** fail for `wallMean > 13` (late-game days naturally take ~10s).
- **Hard fails on continue:**
  - `time.advanced` rate < 60, or `time.idle reason=slow`
  - `rollMs > 2000` on a full fast-forward day (midnight roll)
  - `fastMs + bizMs` jumping `> 1000` ms from the prior full day when no staff were added and no building was rented
- Days with `skipHeld > 0` are excluded as non-samples. Gradual climbs while staff/buildings grow are reported (`jump=`, `tickMax=`) and do not fail.
- Code: `script/soak_judge.py`. Regression fixtures: `tests/test_soak_judge.py` (`continue_clock`).

## Regression vs. Special Case Classification
Default = **regression** (over-test; duplicate coverage is cheap). Always tell the human which bucket a new check belongs to:
- **Regression (default):** Any fail mode or pass lock that can re-bite later → named fixture in `tests/test_soak_judge.py` (never deleted; full `pytest` suite runs in merge-ready).
- **Outcome regression (Tier 2):** Every covered ship still runs one live `Judge-Soak` sales PASS (re-locks user win; does not replace Tier 1 fixtures).
- **Special case (narrow):** Only if impossible to express without live runtime, mutually exclusive, or a one-shot note → keep in story's `TEST_PLAN` checklist and explicitly label `special case: <reason>` in chat and checklist. Never demote a harvestable bug here.
