# Checkpoint Auto-Save Specification (ChaoticCEO)

**Status:** accepted into canon 2026-12-20 from the transient dropzone note. Implementation is **Phase 0** (`10.5-cp.1`–`10.5-cp.3`). **10.5-cp.1** recorded the Build 3682 write path in [game-api.md](game-api.md). **10.5-cp.2** landed **1.25.3** with the live `CheckpointBridge` writer. **10.5-cp.3** landed **1.25.5** and wires day-end `cp_01`–`cp_06`.

**Soak gate (after Phase 0 ships, hard rule):** if the nearest `cp_*` save exists, an individual Phase C–E mini-win **must** start from that save. Watchers take `--from-checkpoint <name>`. Each phase close, and final victory on **10.7d.2**, still requires a full new-game Day-1 soak. Day-6 sales stays a checkpoint inside Day-1 runs. Detail: [TEST_PLAN.md](../../TEST_PLAN.md).

## 1. Purpose

Running a full Day-1-to-late-game soak to test a Factory or Rival War change wastes hours of calendar time. Using the Build 3682 write path recorded on **10.5-cp.1**, ChaoticCEO will write named **milestone checkpoint saves** (`.hsg`) once **10.5-cp.2** ships, as an unattended run crosses each major phase boundary.

When a developer or soak script needs to validate an individual Phase C, D, or E mini-win, it **must** load the nearest checkpoint save instead of replaying Days 1–60, whenever that save exists. Each named save writes once. A later load skips `already_saved` and does not rewrite that file. Mint the next named save only when its later gate first flips, so the next mini-win can start closer to the new work. A full Day-1 soak is reserved for phase closes and final release verification (**10.7d.2**).

## 2. Save API — verify on this repo before any bridge

`SaveGameManager.Current` is already used throughout the mod. **10.5-cp.1** recorded these Build 3682 signatures in [game-api.md](game-api.md):

- `SaveGameManager.JoinSaveGameThreads()` joins the compress thread only. It does not wait for the screenshot. `JoinSaveGameThreadsCoroutine()` waits until `SavingGameInProgress` is false.
- `SaveGameManager.Save(SaveType saveType, string saveGameName = null, string characterFolder = null)` returns `bool` and writes `<name>.hsg` into the character folder.
- `SaveGamePathHelper.GetCharacterFolderPath(string characterName)` resolves the character save folder. Callers pass `Current.characterId`.

### Recorded verification (`10.5-cp.1`)

1. **`Save(Default, checkpointName)` does mutate `SaveGameManager.Current.SaveGameName`.** Capture the original name before saving and restore it immediately after the post-save join so the player's normal manual save slot is never hijacked. `RecoverSave` and `MidnightSave` do not assign that field.
2. **`Save()` does not read TimeMachine.** `TimeMachine.IsSkippingTime` does not exist; the skip flag is `TimeMachine.isRunning`. `CanSave` and `Save` do not check it. **10.5-cp.2** still joins before and after the write. Pause skip only if a live check shows a conflict.

**10.5-cp.2** calls that path from `CheckpointBridge`. Day-end minting of every milestone stays **10.5-cp.3**.

## 3. Safety guardrails and opt-in policy

1. **Opt-in / soak-safe gate (`CheckpointPolicy.Enabled`):**
   Disabled by default for casual Co-Pilot players unless enabled via config (`checkpoints=on` in `%LocalAppData%\ChaoticCEO\ceo.cfg`) or automatically armed when running a soak harness.
2. **Never overwrite manual saves:**
   All checkpoint filenames use a reserved prefix: `cp_<slot>_<slug>` (for example `cp_02_stage1_cap`).
   If `SaveGameName` already equals a non-checkpoint name, the bridge never overwrites that file.
3. **Write-once files, not in-place saves:**
   The first mint writes that `cp_*` `.hsg`. If the file already exists in the character folder, day-end skips `already_saved` and does not call `Save()` on that name. In-memory once-per-run tracking is not enough: Continue, Recover, a manual save name, and a later new game on the same character must also leave the existing file untouched. Remint only after that dirty file is removed.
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
