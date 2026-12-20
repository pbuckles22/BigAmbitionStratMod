# Checkpoint Auto-Save Specification (ChaoticCEO)

**Status:** accepted into canon 2026-12-20 from the transient dropzone note. Implementation is **Phase 0** (`10.5-cp.1`–`10.5-cp.3`). The save write path is **not yet recorded** in [game-api.md](game-api.md). BigAmbTaxi (`Chauffeur`) is a hint, not a ChaoticCEO verification.

**Soak gate (after Phase 0 ships):** an individual Phase C–E mini-win may start from the nearest `cp_*` save. Each phase close, and final victory on **10.7d.2**, still requires a full new-game Day-1 soak. Day-6 sales stays a checkpoint inside Day-1 runs. Detail: [TEST_PLAN.md](../../TEST_PLAN.md).

## 1. Purpose

Running a full Day-1-to-late-game soak to test a Factory or Rival War change wastes hours of calendar time. After **10.5-cp.1** confirms the Build 3682 write path, ChaoticCEO will write named **milestone checkpoint saves** (`.hsg`) as an unattended run crosses each major phase boundary.

When a developer or soak script needs to validate an individual Phase C, D, or E mini-win, it loads the nearest checkpoint save instead of replaying Days 1–60. A full Day-1 soak is reserved for phase closes and final release verification (**10.7d.2**).

## 2. Save API — verify on this repo before any bridge

`SaveGameManager.Current` is already used throughout the mod. The write calls below are **unverified in ChaoticCEO**. **10.5-cp.1** inspects `.decompiled/` and records exact signatures in [game-api.md](game-api.md). Do not treat a sibling-mod citation as a recorded call.

Candidate calls to inspect:

- `SaveGameManager.JoinSaveGameThreads()` — claimed to block until any in-flight async save thread finishes. If confirmed, call it before and after every mod-initiated save.
- `SaveGameManager.Save(SaveGameManager.SaveType.Default, name)` — claimed to write `<name>.hsg` into the active character's save folder and return `bool`.
- `SaveGamePathHelper.GetCharacterFolderPath(save.characterId)` — claimed to resolve the character save folder.

### Pre-code verification check (`10.5-cp.1`)

Before writing `CheckpointBridge.cs`, inspect `SaveGameManager.Save` in `.decompiled/` for two behaviors:

1. **Does `Save(Default, checkpointName)` mutate `SaveGameManager.Current.SaveGameName`?**
   If yes, capture the original name before saving and restore it immediately after the post-save join so the player's normal manual save slot is never hijacked.
2. **Is `Save()` safe to call at the end of `day.rolled` while `TimeMachine` is active?**
   If `TimeMachine.IsSkippingTime` conflicts with `Save()`, pause the skip for 1 tick, join → save → join, and let `TimeAdvanceBridge.Sync` resume on the next tick.

Until those reads are recorded, the mod still does not save. [strategy.md](strategy.md) keeps that sentence until Phase 0 ships.

## 3. Safety guardrails and opt-in policy

1. **Opt-in / soak-safe gate (`CheckpointPolicy.Enabled`):**
   Disabled by default for casual Co-Pilot players unless enabled via config (`checkpoints=on` in `%LocalAppData%\ChaoticCEO\ceo.cfg`) or automatically armed when running a soak harness.
2. **Never overwrite manual saves:**
   All checkpoint filenames use a reserved prefix: `cp_<slot>_<slug>` (for example `cp_02_stage1_cap`).
   If `SaveGameName` already equals a non-checkpoint name, the bridge never overwrites that file.
3. **Once-per-run idempotency:**
   Track triggered milestone IDs in memory per `(characterId, runStartDay)` so each checkpoint writes **once** when its gate first flips true.
4. **Thread and crash isolation:**
   Wrap `Save()` in `try/catch` emitting `crash.caught where=checkpoint-save` on failure. Never abort the daily loop if a checkpoint write fails.
5. **Graceful fallback ("Stop, Save Here" mode):**
   If `CheckpointPolicy.Mode == PauseForManualSave` (or if `Save()` returns `false` on a future game patch), the mod logs:
   `checkpoint.ready name=<id> day=<d> action=manual_save_required`
   and pauses fast-forward (`autopilot.paused reason=checkpoint name=<id>`) so the human can save and continue.

## 4. Standard milestone checkpoints

Every checkpoint captures the clean handoff state needed to develop and soak the *next* phase. Phase A and Phase B are already shipped; `cp_01` and `cp_02` still mint on a Day-1 run so later remints stay honest.

| Slot | Save Name | Trigger Gate (Fires Once) | Used to Develop / Soak |
| --- | --- | --- | --- |
| **CP-01** | `cp_01_gym1_ready` | Gym #1 passes G1–G5 (`Ready == true` for 3 consecutive open days) | Phase A remints and Day-1 proofs |
| **CP-02** | `cp_02_stage1_cap` | `Stage1GymCap` reached, all gyms healthy, `bareLots == 0` | Phase B remints |
| **CP-03** | `cp_03_hq_office` | HQ staffed + first Office (`Law Firm`) weekday profitable / G1–G5 ready, `--strict-nocheats` clean | Phase C (2-bay Warehouse, trucks, Importers, Blueprinted Retail) |
| **CP-04** | `cp_04_wh_retail` | First Warehouse + Importer + Blueprinted Retail flagship all G1–G5 ready | Phase D (Big-3 Factories, Auto-Export, Tax-Shield Real Estate) |
| **CP-05** | `cp_05_warchest` | Big-3 Factories running + Gold Insurance armed + War Chest ready (safe-district profit target in [06](strategy/06_soak_milestones_and_copilot.md)) | Phase E (Lease Squatting, War Pricing, Serial Rival Wars #1–#3) |
| **CP-06** | `cp_06_pre_huang` | Rivals #1–#3 surrendered (`rival.defeated == 3`), parked at ≤2 Midtown stores | Phase E final boss (Huang Guo) |

First mint of `cp_03_hq_office` is a **new-game** run through the shipped office-leap exit.

## 5. Telemetry and soak runner integration

- **Log events (`ceo.log` — single-log lock preserved):**
  - `checkpoint.saved name=<id> day=<d> cash=<c> elapsedMs=<ms>`
  - `checkpoint.skipped name=<id> reason=disabled|already_saved`
  - `checkpoint.ready name=<id> day=<d> action=manual_save_required` (fallback mode)
- **Soak runner usage:**
  - Copy validated `cp_*.hsg` files into gitignored `doc/checkpoints/` or keep them in the test character's `SaveGames` folder.
  - Every Phase C–E mini-win names its starting checkpoint in [PM_PLAN.md](../../PM_PLAN.md) (for example *Soak from:* `cp_03_hq_office` → *Stop:* `reason=wh_ready`).
  - A checkpoint load is **not** the phase-close ship gate. Phase C close, Phase D close, Phase E close, and **10.7d.2** remain new-game Day-1 soaks.

Milestone **day windows** in [06](strategy/06_soak_milestones_and_copilot.md) are calibration. Missing a community day target is not, by itself, a Walk-Soak FAIL.
