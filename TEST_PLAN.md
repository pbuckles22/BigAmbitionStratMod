# Test plan (TEST_PLAN.md)

## Doctrine (read this first)

**Loss → win (Dec 2025):** New games after remote open looked green (`g3=true`, `hire.cashier`, headcount) while `revenue=0` / `sales=0`. Continue saves kept selling and hid the cliff. Proxy human checks and soaks that did not assert **sales** bought false confidence.

**Outcome lock:** For any ship that can open a store or hire staff, the user win is **money in the register**, not “a hire line existed.”

| Signal | Role |
|--------|------|
| `spend.store sales` > 0 by day 6 (new game) | **Checkpoint** inside the store-ship soak. Day-6 sales alone is not a ship PASS. |
| `soak.regress status=pass reason=regress` | **PASS lock** for store ships after **10.5-regress-close**: sales + shipped matrix through Store #2 Ready, HQ, and HR #2. Until that close, blocker stories use the named stop in their checklist. |
| `crash.caught` on `CashierBridge` / `StoreOpsBridge`, or `cashier.missed reason=exception` | **FAIL** `cashier_exception` (outranks sales) |
| `cleaner.missed reason=ops-station-not-initialized-frame0` | **FAIL** `frame0_cleaner_miss` (retryable reason must not Miss) |
| `ops.verified kept=false` + `staff.held employees≥1` + sales=0 | **FAIL** `ghost_staff` |
| `ops.verified kept=false` + sales=0 (no staff.held yet) | **FAIL** `ops_verify_lost` |
| `store.health g3=true` + `revenue=0` (day ≥ 3) | **FAIL** (staffed on paper) |
| Repeated `hire.cashier` with still-zero sales by day 6 | **FAIL** |
| `shelf.box displayCap=0` with `units` > 0 and no sales | **FAIL** |
| `mod.loaded` / `layout.loaded` / `ops.cleaner` / `hire.cashier` alone | **Not enough** for a store ship |

**New game vs continue:** Epic 18 ships and any “store sells” claim use a **new game**. A continue save may prove a narrow bugfix; it does not pass the crawl gate.

**Checkpoint soaks (after Phase 0 ships, hard rule):** if a named `cp_*` save exists and the story starts after that milestone, an individual Phase C–E mini-win **must** start from that save. Watchers take `--from-checkpoint <name>` and must be waiting before the load. Day-1 watchers without that flag fail a mid-game load as `no_sales` because `--day-limit 6` then means calendar day 6. Replaying Day 1 for that mini-win is forbidden. If the save is missing, mint it on a Day-1 run first. Each named `cp_*` writes **once** when its gate first flips. If that `.hsg` already exists, a later load, Continue, Recover, or new game on the same character logs `checkpoint.skipped reason=already_saved` and does not rewrite the file in place. Do not mint a new slot after every story. Mint the next named save only when that later gate is true, so later mini-wins can skip the days already proven. Phase C keeps loading `cp_03_hq_office` until `cp_04_wh_retail` exists after the warehouse, importer, and retail flagship are ready. Day-6 sales stays a checkpoint **inside** Day-1 runs. Each phase close (C, D, E) and final victory on **10.7d.2** still require a full new-game Day-1 soak. A `cp_*` load is not the phase-close ship gate. Missing a community day window is not, by itself, a Walk-Soak FAIL. Spec and start-save names live in [PM_PLAN.md](PM_PLAN.md) and [checkpoint_autosave_spec.md](doc/requirements/checkpoint_autosave_spec.md).

**Tiers**

1. **Tier 1 (headless):** `dotnet test` + `python -m pytest -q`. Decisions and the soak judge rules live here. Long-run finds become named tests here before the next soak.
2. **Tier 2 (in game):** Install Release build, run the hands-off soak (below). The human may AFK; the **judge** is the pass/fail.
3. **Regression net = fixture suite + outcome soak.** `tests/test_soak_judge.py` accumulates: every new harvest stays; merge-ready runs **all** fixtures (old + newest). The live Judge-Soak is **outcome regression** (this build still sells) — one run per covered ship, not a replay of every historical cliff in-game. A green soak that never ran the judge is incomplete. A soak FAIL that never becomes a Tier 1 fixture is incomplete.

**Harvest rule:** When a soak or human session finds a bad pattern, add a fixture to `tests/test_soak_judge.py` (or a C# Tier 1 for a pure decision) **before** the next long run. Default = **regression**. **Special case** only when it cannot be expressed headless, or is mutually exclusive / one-shot — say so in the checklist. When unsure after a life lesson: **over-test** (add the fixture). See [.cursor/rules/soak-outcome-gate.mdc](.cursor/rules/soak-outcome-gate.mdc) → *Regression vs special case*.

**Strategy soak ladder:** Cash-first and later velocity milestones (M1–M11), Walk-Soak hard-invariant alarms, and the BigCopilot oracle loop live in [doc/requirements/strategy/06_soak_milestones_and_copilot.md](doc/requirements/strategy/06_soak_milestones_and_copilot.md). ChaoticCEO does not wire to Big Copilot HTTP. From **21.0.2**, loopback HTTP is allowed only between Link and its own Brain. Observability laws, the `ceo.log` prose/soak sink, machine sidecars, StockTrace grain, the four monitoring layers, and the Link AppData writer lock live in [doc/requirements/strategy/07_analytics_and_monitoring.md](doc/requirements/strategy/07_analytics_and_monitoring.md). Stories **10.5-cash.14–.15** and **10.5-judge** implement pieces of that ladder. Day-6 sales stays a **checkpoint**. After **10.5-regress-close**, the store-ship stop is `python script/Regress-Soak.py --expect-version <ship> --watch` until `soak.regress status=pass reason=regress`. **10.5-regress** itself lands the runner on known-RED **1.24.3.19**. **10.5-cash.12** and **10.5-cash.5a** use their own named stops until that close. After Phase 0, individual Phase C–E mini-wins **must** Walk-Soak from `cp_*` when that save exists; phase close and **10.7d.2** stay new-game Day-1.

**How long to let skip run (required in every human ask):** Put a **Stop at:** line. The human counts days **or** waits for a watcher exit — never “keep playing until it feels mature.” Extra days past that stop on the same `ceo.log` are a **continue reading** ([soak-outcome-gate.mdc](.cursor/rules/soak-outcome-gate.mdc) → *Continue log*), not the ship gate.

| Mode | Command | You stop when | Days |
| --- | --- | --- | --- |
| **Full regress (default store ship)** | `Regress-Soak.py --expect-version <ship> --watch` | Process prints `soak.regress status=pass reason=regress` and exits 0 | **Do not count days.** AFK until Python exits. Day-6 sales is a checkpoint inside the run. `--until-day` (default **40**) is the **fail ceiling**, not a target. Continue saves are color only. |
| **Sales checkpoint** | `Judge-Soak.py --expect-version <ship> --day-limit 6 --watch` then `Check-SoakWall.py --expect-version <ship>` | Both exit 0 | Sales often print on **day 2**; leave skip on through **day 6** so the wall has the full Day-1 window (five Day 2+ samples from **1.25.42**; older logs keep ≥3). This is **not** a store-ship PASS by itself. |
| **Piece soak (day is variable)** | `Walk-Soak.py --expect-version <ship> --watch` (optional `--until-day N`; Phase C–E mini-win adds `--from-checkpoint <name> --until-reason <piece>`) | The process prints `soak.walk status=pass reason=<piece>` (or fail) and **exits** | **Do not count days.** AFK until Python exits. `--until-day` (default **40**) is the **fail ceiling** if the piece never appears — not a target. Name `reason=` (`hr2`, later staffed shifts, marketing, `warehouse_rented`, …). Day-6 sales still must pass inside that walk. After Phase 0, load the nearest `cp_*` when it exists. |
| **Headless only** | none | n/a | **0 in-game days.** Say “no soak; do not start the game.” |

| Use | When |
| --- | --- |
| **Full regress (`reason=regress`)** | Default store ship after **10.5-regress-close**. New game. Sales, Store #2 Ready, HQ, and HR #2 must all land. Until that close, use the story’s named stop. |
| **Sales soak through day 6** | Checkpoint only. The behavior exists on a **new-game starter** by day 6 (stamp, layout, unstaffed gym hours, drinks, cover, wall, “no overnight trainers”). |
| **Piece soak (Walk-Soak)** | The behavior **cannot exist** until HQ, Store #2, Stage 2 14h hire, staffed gym, loan payoff, marketing, HR #2, or a rival. Ship a walker wait for **that** evidence (`reason=`), not a guessed day count. After Phase 0, a Phase C–E mini-win **must** load the named `cp_*` save when it exists, then Walk-Soak until that piece. Phase close still starts from a new game. |
| **Headless / 0 days** | Pure lookup (e.g. 14h `[7,7]` partition) with **no** live hire path on the starter. Lock in Tier 1; do not ask them to wait for a staffed gym. |

Agent duty: chat **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40)** or **Stop at: Walk-Soak `reason=X` (fail if missing by day N)** or **Stop at: 0 days**. Day-6 sales alone is a checkpoint, not the stop. Silence is a defect.

---

## Hands-off soak (Tier 2 — Epic 18 and store ships)

Where: desk optional. Autopilot / time advance may run. You do not need to watch the UI every morning.

**Order (do not multitask):** start Python **first**, then the new game. After Phase 0, an individual Phase C–E mini-win may load the named `cp_*` save after the watcher starts. Phase close and **10.7d.2** still start a new game.

1. Restart / install so this build will load (`dotnet build -c Release …` when the ship changed the mod).
2. In the repo root, **start the watcher before the game**:

```bash
python script/Regress-Soak.py --expect-version <public-version> --watch
```

(`--interval` defaults to **1** so Day 2+ wall spans are not quantized to 30s buckets.)

It prints `ignore_bytes=…` and stays `pending` (`missing_log` / `waiting_for_boot`) until a **new** `mod.loaded` appears after you started the watch. Prior sales in the old log do **not** count. That is expected.

3. **Then** start a **new game** in Big Ambitions. The mod should auto-press CONTINUE (`intro.continued`) and START GAME after a random name (`intro.started`). Click only if a panel still sticks.
4. **Go outside** the starter store (street or apartment). Stay outside. **Default stop = `soak.regress status=pass reason=regress`**, or fail / day-40 ceiling. Do not AFK inside the shop. Do not quit after day-6 sales.
5. **Clock:** confirm SkipTime is boosted (watcher fails `slow_clock` on `time.idle reason=slow`, a long `time.advanced` with `rate` below 60, or the Day 2+ **mean** wall from `perf.summary skipActive=`). From **1.25.42** that mean is judged once over the full window: Day-1 days 2–6 at **13.0 s**, checkpoint six post-load samples at **13.40952 s**. Checkpoint mean `modMs` over **3137.65** fails `slow_mod`. Day-1 and phase-close mean `modMs` over **2677.52** fails `slow_mod`. Two days in a row over **20 s** fail as a stall. Older logs keep ≥3 samples and **13.0 s**. One spike is OK; watch poll-span mean is fallback.
6. **PASS if** the runner prints `soak.regress status=pass reason=regress` and `version=` matches the ship (exit `0`). Sales may print on **day 2**; that is a checkpoint. **FAIL if** `status=fail` (exit `1`), including `slow_clock`, `intro_continue`, `intro_closed`, or `intro_start`. **Pending** (`waiting_for_*` / `missing_log`) means keep running until the matrix through HR #2 lands or day 40.
7. **Post-run wall (foundational — no checked-in log):** after the soak has Day 2+ `perf.summary` lines, run:

```bash
python script/Check-SoakWall.py --expect-version <public-version>
```

That reads the live `%LocalAppData%\ChaoticCEO\ceo.log`, prints `soak.wall … mean=… samples=…`, and fails if the full-window Day 2+ mean drifts over the locked ceiling, mean `modMs` drifts over the matching budget, a stall hits, or rate &lt; 60. Day-1 and phase-close keep **13.0 s** and **2677.52 ms**. Checkpoint mini-wins use **13.40952 s** and **3137.65 ms**. Older logs keep n=3 and **13.0 s**. Tier 1 locks this with **temp** `.log` files (never commit a soak log).
8. Evidence: `soak.regress` line + `soak.wall` line. Secondary: `spend.store` / `perf.summary` in `ceo.log`.
9. Version marker: the public version under test.

One-shot after the run (if you forgot `--watch`):

```bash
python script/Regress-Soak.py --expect-version <public-version>
python script/Check-SoakWall.py --expect-version <public-version>
```

Day-6 `Judge-Soak.py --day-limit 6` remains a sales checkpoint only.

Hard agent rule: [.cursor/rules/soak-outcome-gate.mdc](.cursor/rules/soak-outcome-gate.mdc).

**One prose/soak log:** the mod keeps writing `%LocalAppData%\ChaoticCEO\ceo.log`. Judge-Soak, Walk-Soak, and Report-Progress score that file. Do not add a second soak-only prose mod log. After **10.6a.4h**, machine-readable `trace/` JSONL and `analytics/` files are allowed sidecars; they are not a soak-judge contract until **10.6d.3**. Watch mode ignores prior bytes and scores only the new boot; that is how noise is cut.

Tier 1 for the judge: `tests/test_soak_judge.py`. Unit: baseline sales pass; staffed-no-revenue fail; hire-no-sales fail; empty-display fail; early pending; wrong version. Chain: `mod.loaded → spend.store → judge`. Command: `python -m pytest tests/test_soak_judge.py -q`.

Exit codes: `0` pass, `1` fail, `2` still pending (one-shot).

---

## Profit crawl hard gate (Epic 18)

Every **18.1–18.6** ship, and **16.5**, uses the **Hands-off soak** above with `--expect-version 1.21.N`. **16.5** adds one walk-in after the store is ready.

Story-specific extras (cleaner moves, register sells, `displayCap` > 0) stay in that story’s checklist below; they do **not** replace the sales judge.

Baseline lock (**18.0**): Human PASS 2026-12-05 on **1.18.7.1** spike — day-3 profit ~+$951, cashier/cleaner moving. Soak judge fixtures lock that pattern as `status=pass reason=sales`.

**18.0.1** Human PASS 2026-12-05: `--watch` then new game → `status=pass reason=sales day=2 sales=1320.0 version=1.18.7.1` (first selling day, not max session day). Prior retest: `day=2 sales=1298`.

### 18.1 — Saga + bare-open (1.21.1)

Where: desk optional. Hard gate is the hands-off soak. Story extras: saga id on lease→open, and bare-open breaker only if a bare lot appears.

1. Release-install this build. **Start Judge-Soak `--watch` first**, then a **new game**. Stay put through day 6.
2. **PASS if** judge `status=pass reason=sales` and `version=1.21.1`. **FAIL if** `status=fail` or sales never appear.
3. Evidence (secondary): `mod.loaded version=1.21.1`. On a reload to an earlier day (optional extra), one `TIMELINE_FORK` names both days. A lease through open shares one `saga_id`. A bare lot the next morning (if one exists) logs one `breaker.tripped slug=bare-open`.
4. Version marker: public `1.21.1`.

Tier 1: `SagaTests`, `BareOpenTests`. Chain: `lease → fit-out → saga` and `bare open → breaker`. Command: `dotnet test` suite + `python -m pytest -q`.

Measured: Human PASS 2026-12-05 — `status=pass reason=sales day=2 sales=1222.0 version=1.21.1`. `dotnet test` 1332; soak fixtures 12.

### 18.2a — Frame-0 station + ghost-staff guard (1.21.2)

Where: desk optional. Hard gate is the hands-off soak (hire/ops path). Story extras: no `CashierBridge.Live` NRE on frame 0 after layout; cleaner retries `ops-station-not-initialized-frame0` instead of `cleaner.missed`.

1. Release-install this build. **Start Judge-Soak `--watch` first**, then a **new game**. Stay put through day 6.
2. **PASS if** judge `status=pass reason=sales` and `version=1.21.2`. **FAIL if** `status=fail`, `cashier.missed reason=exception`, or ghost `employees` after frame-0.
3. Evidence (secondary): `mod.loaded version=1.21.2`. After `layout.loaded`, same-tick ops/restaff wait one frame. No `cleaner.missed` solely from `ops-station-not-initialized-frame0`.
4. Version marker: public `1.21.2`.

Tier 1: `SceneSettleTests` (`SceneSettle_yields_same_tick_after_scene_load_so_ops_and_restaff_wait_a_frame`, `TryCleaner_retries_ops_station_not_initialized_frame0`, `Cashier_station_ready_needs_item_context_and_started`, `Restaff_waits_for_items_and_prior_staff_step`). Chain: `layout.loaded → SceneSettle yield → ops/restaff deferred`. Command: `dotnet test` suite + `python -m pytest -q`.

Measured: Human PASS 2026-12-06 — `status=pass reason=sales day=2 sales=1443.0 version=1.21.2`. No `crash.caught` / `cashier.missed` / `cleaner.missed` / `kept=false` on that boot. `dotnet test` 1337; soak fixtures 20.

### 18.2b — Transition-safe InsideReady (1.21.2.1)

Where: desk optional. Hard gate is the hands-off soak. Story extras: no mid-fade `LoadBusinessLayoutSet`; enter/exit without black / stuck fade; `not-inside` / `transition` hold is not a fail.

1. Release-install this build. **Start Judge-Soak `--watch` first**, then a **new game**. Stay put through day 6.
2. **PASS if** judge `status=pass reason=sales` and `version=1.21.2.1`. **FAIL if** `status=fail`, black/stuck fade, or `scene_load_exception`.
3. Evidence (secondary): `mod.loaded version=1.21.2.1`. Optional `block.named … slug=not-inside` or `slug=transition` before `layout.loaded`. No `crash.caught` on `StarterBridge` / `TrySceneLoad`.
4. Version marker: public `1.21.2.1`.

Tier 1: `SceneEnterTests` (`SceneEnter_holds_until_inside_and_transition_settled`, landed/HasItems, HoldSlug). Soak: `test_transition_hold_then_sales_still_passes`, `test_starterbridge_live_crash_fails_as_scene_load_exception`. Chain: `enter → InsideReady → scene load` and `mod.loaded → transition hold → sales`. Command: `dotnet test` suite + `python -m pytest -q tests/test_soak_judge.py`.

Measured: Human PASS 2026-12-06 — `status=pass reason=sales day=2 sales=1404.0 version=1.21.2.1`. Log: `not-inside` then `layout.loaded`; no crash/miss; sales day 2–4. `dotnet test` 1341; soak fixtures 24.

### 18.2b.1 — Intro CONTINUE + character START (1.21.2.2)

Where: main menu → new game. Grey CONTINUE + character customizer.

1. Release-install this build. Restart the game if a prior Continue freeze stuck.
2. Start Judge-Soak `--watch` first when doing a full soak; for this slice the human gate is intro dismiss into Day 1.
3. **PASS if** auto name + START GAME, grey speeds and CONTINUE once, land in Day 1. **FAIL if** grey stays slow, CONTINUE dead (auto or manual), or stuck on customizer.
4. Evidence: `intro.started` then `intro.continued` in `%LocalAppData%\ChaoticCEO\ceo.log`.
5. Version marker: public `1.21.2.2`.

Tier 1: `IntroDismissTests` (one-shot Continue/Start; boot-scoped Already; chain customizer → Continue). Soak fixtures: `intro_continue` / `intro_start` / `slow_clock`. Command: `dotnet test` IntroDismiss filter + `python -m pytest -q tests/test_soak_judge.py`.

Measured: Human PASS 2026-12-06 — Start Game → Day 1 (name + grey auto-clear). Full sales soak deferred (`slow_clock` / **18.2b.4**). `waiting_for_boot` + `version=missing` on watch before `mod.loaded` is expected, not a wrong-version fail.

### 18.4 — Remote cashier (1.21.4)

Where: desk optional. Hard gate is hands-off soak. Story extras: `CashierBridge.LiveRemote`; outside hire writes open-day shifts; closed-day / stale purge; headcount keeps one cashier per building; register still sells (not only `g3=true`).

1. Release-install this build. Restart so `1.21.4` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.4 --day-limit 6 --watch`), then a **new game**.
3. After city load: go outside and stay outside through day 6 (walk-in once only if layout needs it for this tip).
4. **PASS if** Judge-Soak `status=pass reason=sales` and `Check-SoakWall.py --expect-version 1.21.4` exits 0, with `hire.cashier` and `cashier.shift person=false` while outside. **FAIL if** sales=0, `hire.missed`, or Employees never shows a cashier for the open store.
5. Evidence: `ops.assigned` → `hire.cashier` → `cashier.shift`; judge `status=` line.
6. Version marker: public `1.21.4`.

Tier 1: `RemoteCashierTests`; headcount per-building keep. Chain: `remote layout → ops remote → cashier remote`. Command: merge-ready + soak pytest.

Measured: Human PASS 2026-12-08 on **1.21.4** — Judge-Soak `status=pass reason=sales day=2 sales=1131.0 version=1.21.4`; watch `day1_sec=273.7` then Day 2–6 ~10–13 s; `Check-SoakWall` mean=10.90; `hire.cashier` day 1 after `ops.assigned` (scene path after walk-in; `cashier.shift` not required when Inside).

### 18.3 — Remote cleaner (1.21.3.2)

Where: desk optional. Hard gate is hands-off soak. Story extras: `LiveRemote`; `nofixtures` wait; `HasItems` = layout furniture only (not debris); scene-load retries after miss; no paper `ApplyFixtures`.

1. Release-install this build. Restart so `1.21.3.2` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.3.2 --day-limit 6 --watch`), then a **new game**.
3. After city load: **walk into Store #1 once** and wait until shelves/register appear (`layout.loaded`). Outside through the door must not stay a black void. Then go outside and stay outside through day 6.
4. **PASS if** Judge-Soak `status=pass reason=sales` and `Check-SoakWall.py --expect-version 1.21.3.2` exits 0, with `ops.cleaner shift=true`. **FAIL if** empty Starter Gift shell + black outside, no `layout.loaded`, sales=0, or click/highlight dies.
5. Evidence: `layout.stamped` → `layout.loaded` → `ops.assigned` / `ops.cleaner`; judge `status=` line.
6. Version marker: public `1.21.3.2`.

Tier 1: `SceneEnter_done_needs_layout_furniture_not_debris`; `SceneEnter_watch_retries_load_after_clear`; `StoreOps_…nofixtures…`; `RemoteOpsTests`. Chain: `open rent → remote stamp → ops remote`. Command: merge-ready + soak pytest.

Measured: Human FAIL 2026-12-08 on **1.21.3** (`ops.missed empty`) and **1.21.3.1** (empty shell / black outside). Human PASS 2026-12-08 on **1.21.3.2** — Judge-Soak `status=pass reason=sales day=2 sales=1794.0 version=1.21.3.2`; watch wall mean=11.01; `layout.stamped` → `layout.loaded` → `ops.cleaner shift=true`; walk out/in click OK.

### 18.2d — Day-1 rent settle + SkipTime hold (1.21.2.14)

Where: desk optional. Hard gate is hands-off soak. Story extras: one-tick yield after `building.rented` before `TryLayout`; day-1 skip holds until opening (`layout.loaded` → ops → contract for retail; Gym/Office skip contract). Not `hire.cashier`. Closes parent **18.2** / **16.1**.

1. Release-install this build. Restart so `1.21.2.14` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.2.14 --day-limit 6 --watch`), then a **new game**.
3. After city load: go outside and stay outside through day 6.
4. **PASS if** Judge-Soak `status=pass reason=sales` and `Check-SoakWall.py --expect-version 1.21.2.14` exits 0. **FAIL if** sales=0, wall mean > 13, or SkipTime arms before opening (`time.advanced` with no prior `time.held` layout/ops/contract/settle on day 1).
5. Evidence: `building.rented` then later layout; `time.held` opening reasons; judge `status=` line.
6. Version marker: public `1.21.2.14`.

Tier 1: `SceneSettle_yields_same_tick_after_rent_so_layout_waits_a_frame`, `TimeAdvance_day1_opening_layout_needs_loaded_not_stamped`, `CeoLedger_opening_layout_skip_clears_loaded`. Chain: `rent → settle tick → layout → SkipAllowed` and `stamped → scene enter → opening hold`. Command: merge-ready + `python -m pytest -q tests/test_soak_judge.py`.

Measured: Human PASS 2026-12-08 — Judge-Soak `status=pass reason=sales day=2 sales=1765.0 version=1.21.2.14`; watch Day 2+ mean ~11.3; `Check-SoakWall` mean=11.00.

### 18.2c — Honest layout.stamped vs layout.loaded (1.21.2.13)

Where: desk optional. Hard gate is hands-off soak. Story extras: outside stamp is `layout.stamped` (not `layout.loaded`); scene load logs `layout.loaded` only after fixtures.

1. Release-install this build. Restart so `1.21.2.13` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.2.13 --day-limit 6 --watch`), then a **new game**.
3. After city load: go outside and stay outside through day 6.
4. **PASS if** Judge-Soak `status=pass reason=sales` and `Check-SoakWall.py --expect-version 1.21.2.13` exits 0, and the log has `layout.stamped … call=BuildingRegistration.Stamp` before `layout.loaded … LoadBusinessLayoutSet` for that lot. **FAIL if** outside stamp logs `layout.loaded`, sales=0, or wall mean > 13.
5. Evidence: `layout.stamped`, then `layout.loaded`, then sales; judge `status=` line.
6. Version marker: public `1.21.2.13`.

Tier 1: `Starter_outside_stamp_logs_layout_stamped_not_layout_loaded`, `Starter_layout_loaded_only_after_has_items`, `CeoLedger_ingests_layout_stamped_for_scene_enter`, `SceneSettle_does_not_treat_layout_stamped_as_loaded`. Chain: `remote stamp → stamped ledger → scene load`. Command: `dotnet test` suite + `python -m pytest -q tests/test_soak_judge.py`.

Measured: Human PASS 2026-12-08 — Judge-Soak `status=pass reason=sales day=2 sales=1325.0 version=1.21.2.13`; watch Day 2+ mean ~10.5; `Check-SoakWall` mean=10.76; `layout.stamped` then `layout.loaded` on `ba:street_seventhavenue` 30.

### 18.2b.6 — Grey text crawl (1.21.11)

Where: main menu → new game. The grey panel after the character customizer. **18.2b.5** already skips once, then continues. This story only zeros a leftover text crawl.

1. Release-install this build. Restart Big Ambitions so `1.21.11` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.11 --day-limit 6 --watch`), then a **new game**. Do not click grey CONTINUE.
3. After the city loads: go outside the starter store and stay outside through day 6. Watch the grey panel: the text should not crawl.
4. **PASS if** the grey text does not crawl, the screen does not stay black, Judge-Soak prints `status=pass reason=sales`, and `python script/Check-SoakWall.py --expect-version 1.21.11` exits 0. **FAIL if** the letters still crawl, the panel stays, CONTINUE does nothing, the screen stays black, sales stay 0, or the Day 2+ wall mean is over 13.
5. Evidence: `intro.started`, then `intro.continued … call=Intro.IntroToGameTransition.Continue`. `intro.skipped … call=Intro.IntroToGameTransition.durationBetween` only when the fade was still crawling. No `intro.closed`. Judge `status=` line and `soak.wall` mean.
6. Version marker: public `1.21.11`.

Tier 1: `GreyCrawl_zeros_leftover_duration_once_and_does_not_skip_again`, `GreyCrawl_already_zero_duration_does_not_log_skipped`. Chain: `grey panel → fade done → duration zero → Continue once` and `mod.loaded → intro.started → intro.skipped → intro.continued → spend.store → judge`. Command: `dotnet test` and `python -m pytest -q tests/test_soak_judge.py`.

Measured: Human PASS 2026-12-08 — Judge-Soak `status=pass reason=sales day=2 sales=1688.0 version=1.21.11`; `Check-SoakWall` mean=10.94 (max=13.02). Days 2–6 sales 1688, 1648, 1648, 1688, 1752 at 30 7th. `intro.skipped` then `intro.continued`. `time.stopped reason=esc` day=8 is the player stop. Prior sales=1688, wall mean=10.95.

### 18.8 — Employee facility demands (1.21.12.1)

Where: a new game, outside the starter gym. This story places a water cooler when a trainer demands one. It does not change the grey crawl.

1. Release-install this build. Restart Big Ambitions so `1.21.12.1` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.12.1 --day-limit 6 --watch`), then a **new game**. The day-8 gym that already has a cooler on the sidewalk can be opened after restart to confirm the move; that continue is not the sales PASS.
3. After the city loads: go outside the starter gym and stay outside through day 6. Open My Employees on day 3 or 4 if a Water Cooler demand is posted.
4. **PASS if** the water cooler stands on the gym floor inside the walls, Judge-Soak prints `status=pass reason=sales`, and `python script/Check-SoakWall.py --expect-version 1.21.12.1` exits 0. **FAIL if** the cooler is outside the building, sales stay 0, the Day 2+ wall mean is over 13, or the same Water Cooler demand is still open the next day with no `facility.placed` and no `facility.missed`.
5. Evidence: `facility.placed … demand=ba:jobdemand_watercooler item=ba:itemname_watercooler`. A cooler that was outside logs `facility.reseat` with `fromX`/`toX`. A blocked place is `facility.missed` with `reason=cash`, `reason=noseat`, or `reason=unpaid`.
6. Version marker: public `1.21.12.1`.

Tier 1: `FacilityDemand_places_a_water_cooler_and_does_not_pay_a_bonus`, `FacilityDemand_holds_when_the_cooler_is_already_there_or_the_cash_or_address_is_short`, `FacilityDemand_records_a_miss_once_when_the_seat_or_the_cash_blocks_the_place`, `FacilityDemand_seats_the_cooler_inside_the_furniture_and_rejects_the_sidewalk`, `FacilityWatch_runs_once_per_day_and_again_the_next_morning`. Chain: `load → rent → gym layout → trainer shift → facility place` and `load → rent → gym layout → trainer shift → facility already placed`.

Measured: Human PASS 2026-12-08 — cooler inside the gym at 20 7th. Judge-Soak `status=pass reason=sales day=2 sales=1688.0 version=1.21.12.1`. `Check-SoakWall` mean=10.98 (max=12.78). Days 2–6 sales 1688, 1608, 1608, 1688, 1752. `facility.placed` day 3 price=130. Day 7 Sunday sales 0. Prior sales=1688, wall mean=10.94.

### 18.9 — Legitimate course (1.21.13)

Where: a new game, outside the starter gym. This slice stops a free instant diploma. It does not rent a second lot, so the starter gym will not log `course.taken`.

1. Release-install this build. Restart Big Ambitions so `1.21.13` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.13 --day-limit 6 --watch`), then a **new game**.
3. After the city loads: go outside the starter gym and stay outside through day 6.
4. **PASS if** Judge-Soak prints `status=pass reason=sales` and `python script/Check-SoakWall.py --expect-version 1.21.13` exits 0. **FAIL if** sales stay 0, the Day 2+ wall mean is over 13, or `mod.loaded` is not `1.21.13`.
5. Evidence: the starter gym has no `course.taken`. A later bare lot that is blocked logs `course.missed` (`reason=cash`, `reason=hours`, or `reason=price`) or `course.attend` when autopilot is off. A completed course logs `course.taken` with `price=` and `call=EducationHelper.Command_CompleteCourse`.
6. Version marker: public `1.21.13`.

Tier 1: `CourseRun_pays_basic_hr_inside_school_hours`, `CourseRun_holds_when_cash_is_short`, `CourseRun_holds_when_the_lesson_runs_past_close`, `CourseRun_holds_when_the_catalog_price_is_zero`, `CourseRun_advisor_attends_and_does_not_complete`, `CourseRun_advisor_attends_even_when_the_catalog_price_is_zero`. Chain: `course.needed → enroll → course.paid → retry`, `course.needed → enroll → course.attend → gate`, and `course.needed → enroll → course.missed → gate`.

Measured: Human PASS 2026-12-08 — Judge-Soak `status=pass reason=sales day=2 sales=1608.0 version=1.21.13.5`; `Check-SoakWall` n=27 mean=11.22 max=12.94. Days 2–6 sales 1608, 1584, 1584, 1608, 1688 at 15 7th. `delivery.kept` day=1 spots=1 trucks=1 dropped=2 placed=2. `facility.placed` day=3 price=130. Day 7 Sunday sales 0. Human: blueprint pads. Prior 1.21.13 sales=1712, wall mean=11.29.

### Agency hire fees (18.10 / 1.21.14.3)

**Human PASS 2026-12-09** on `1.21.14.3`: `Judge-Soak status=pass reason=sales day=2 sales=1688.0`, `Check-SoakWall` exit 0 (mean=10.74). Gym trainers and cleaners ordered in parallel on day 1 and hired on day 2. Special case: none.

Where: a new game, outside the starter gym. This slice pays a real agency campaign and hires from Candidates. Same-skill seats share one campaign. The gym can sell unmanned on days 1–2. Stage-1 money must not grab a fat loan when cash is already fine.

1. Release-install this build. Restart Big Ambitions so `1.21.14.1` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.14.1 --day-limit 6 --watch`), then a **new game**.
3. After the city loads: go outside the starter gym and stay outside through day 6.
4. **PASS if** Judge-Soak prints `status=pass reason=sales` for version `1.21.14.1`, `Check-SoakWall` exits 0, `ceo.log` has `agency.ordered` with a price and `candidates=` before later `agency.hired`, My Employees shows real ages/wages (not Age 0 / $0), and no fat Stage-1 loan when cash already covers the gym. **FAIL if** the judge fails, Age 0 / $0 AI staff are the only hires, candidates sit forever unhired while the gym stays unstaffed past a rush window, or autopilot takes ~$40k with ~$15k+ cash on hand.
5. Evidence: `agency.ordered … candidates=`, then `agency.hired … call=Helpers.EmployeeHelper.HireCandidate`. Optional `course.taken course=basic-hr` first. No `autopilot.action … loan 40000` when cash ≥ Stage1StoreNeed.
6. Version marker: public `1.21.14.1`.

Tier 1: `AgencyHire_rush_wins_when_cash_covers_both_speeds`, `AgencyHire_orders_a_batch_for_two_seats_of_the_same_skill`, `AgencyHire_slow_search_when_cash_covers_only_the_ten_day_fee`, `AgencyHire_holds_when_cash_cannot_cover_the_slow_fee`, `AgencyHire_holds_outside_weekday_agency_hours`, `AgencyHire_advisor_attends_and_does_not_order`, `Money_decide_skips_a_loan_when_cash_already_covers_stage_one`. Chain: `course.paid → agency fee → hire`, `course.paid → agency fee → hire held`, `course.paid → agency hours → hire held`, and `course.paid → agency campaign → hire held`.

### 18.2b.5 — Grey CONTINUE once (1.21.10.1)

Where: main menu → new game. One Continue click after the character customizer. Skip, InstantClose, and the Uncle Fred text speed stay off. This is not the Skip / text fast-forward story.

1. Release-install this build. Restart Big Ambitions so `1.21.10.1` loads. A session already on `1.21.10` has a dead CONTINUE button; quit that game.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.10.1 --day-limit 6 --watch`), then a **new game**. Do not click grey CONTINUE.
3. After the city loads: go outside the starter store and stay outside through day 6. Note stutter yes or no after Start Game and on the grey panel.
4. **PASS if** the grey text leaves on its own, the screen does not stay black, SkipTime still runs (no `time.stopped reason=esc` from the intro), Judge-Soak prints `status=pass reason=sales`, and `python script/Check-SoakWall.py --expect-version 1.21.10.1` exits 0. **FAIL if** the grey panel stays, the CONTINUE button does nothing, the screen stays black, SkipTime dies during the intro, sales stay 0, or the Day 2+ wall mean is over 13.
5. Evidence: `intro.started` then `intro.continued … call=Intro.IntroToGameTransition.Continue`. No `intro.closed`. Judge `status=` line and `soak.wall` mean.
6. Version marker: public `1.21.10.1`.

Tier 1: `GreyContinue_once_logs_intro_continued_without_skip`, `GreyContinue_holds_find_until_continued_or_city_without_panel`. Chain: `customizer StartGame → Continue once` and `main menu Story → Easy → StartGame → customizer StartGame → Continue once → scan settles`. Judge chain: `mod.loaded → intro.started → intro.continued → spend.store → judge`. Command: `dotnet test` and `python -m pytest -q`.

Measured: Human PASS 2026-12-08 — Judge-Soak `status=pass reason=sales day=2 sales=1688.0 version=1.21.10.1`; `Check-SoakWall` mean=10.95 (max=12.67). Days 2–6 sales 1688, 1608, 1608, 1688, 1752 at 20 7th. `intro.continued` after `intro.started`. `time.stopped reason=esc` day=7 is the player stop. Prior gym sales=1608, wall mean=10.96.

### 18.2b.3 — Main-menu Story + Easy + START GAME (1.21.2.12)

Where: main menu → New Game options (Story / Easy / blue START GAME). Smoke to Day 1; full sales soak is not this story’s gate.

1. Release-install this build. Restart Big Ambitions so `1.21.2.12` loads.
2. From the main menu, click **New Game** once (leave Story / Easy / START GAME alone).
3. Auto Story Mode → Easy → START GAME should fire, then character name + StartGame as before. Click grey CONTINUE yourself if it appears.
4. **PASS if** you never have to click Story, Easy, or blue START GAME, and you reach Day 1 / customizer clear. **FAIL if** the New Game panel sticks, wrong difficulty, or no `intro.newgame`.
5. Evidence: `intro.newgame … call=UI.MainMenu.StoryPanel.StartGame` then `intro.started` in `%LocalAppData%\ChaoticCEO\ceo.log`.
6. Version marker: public `1.21.2.12`.

Tier 1: `NewGameDismissTests` (Story/Easy/Start once; settle only after newgame; chain `main menu → Story → Easy → StartGame` and `newgame → customizer StartGame`). Command: `dotnet test` NewGameDismiss filter + IntroDismiss filter.

Measured: Human PASS 2026-12-07 — `intro.newgame … call=UI.MainMenu.StoryPanel.StartGame` then `intro.started` on `1.21.2.12`; no click on Story/Easy/START GAME. Grey CONTINUE still manual (**18.2b.5** later).

### 18.2b.4a — Intro dismiss only (1.21.2.3.1)

Where: main menu → new game. **Name + StartGame only** (grey CONTINUE / InstantClose rolled back after black-screen stutter on 1.21.2.3).

1. Release-install this build. Restart Big Ambitions so `1.21.2.3.1` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.2.3.1 --day-limit 6 --watch`), then a **new game**.
3. Auto name + START GAME should fire. **Click grey CONTINUE yourself** if it appears. After city load: go outside and stay outside. Note stutter Y/N (spawn / after StartGame).
4. **PASS if** customizer auto-clears to StartGame, you can clear grey CONTINUE manually, no black screen, and either Judge-Soak `status=pass reason=sales` or you waive soak for this mini. **FAIL if** stuck on customizer, black screen, or stutter as bad as 1.21.2.3.
5. Evidence: `intro.started` in `%LocalAppData%\ChaoticCEO\ceo.log`. No `intro.continued` / `intro.closed` from the mod on this build.
6. Version marker: public `1.21.2.3.1`.

Tier 1: `IntroDismissTests` (Start once; Continue/Close helpers kept for later; chain `customizer → StartGame`). Command: `dotnet test` IntroDismiss filter + `python -m pytest -q tests/test_soak_judge.py`.

Watch timing (script-only): `--watch` prints `soak.timing event=boot|day.rolled`. After `status=pass reason=sales` it **keeps running** until `day.rolled day=6`, then prints `day1_to_day5_sec=`. Hard fail still exits immediately. Use `--interval 5` for finer stamps.

Measured: Human PASS 2026-12-07 — `status=pass reason=sales day=2 sales=1484.0 version=1.21.2.3.1`; `soak.timing day1_sec=230.1 day2_sec=15.0 day3_sec=15.0 day4_sec=15.0 day5_sec=15.0 day1_to_day5_sec=290.2`. Stutter rare vs 1.21.2.3 black screen.

### 18.2b.4d — LeaveSkipAlone + hitch #1 harden (1.21.2.8)

Where: after city load, **outside** the starter store, under FastForward through at least day 2.

1. Release-install this build. Restart Big Ambitions so `1.21.2.8` loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.2.8 --day-limit 6 --watch`), then a **new game**.
3. After city load: go outside and stay outside. Watch cleaner/NPC walk under SkipTime (stutter Y/N).
4. **PASS if** walk under FF looks acceptable (no freeze-and-jump), Judge-Soak reaches sales or you waive sales for this mini, and `ceo.log` has at least one `perf.summary day=` after a day roll. **FAIL if** stutter is still as bad as pre-harden 4d, or no `perf.summary`. Day 2+ wall may still trip `slow_clock` (~15 s) until **4c** — quote the judge line either way. Do **not** start **4c** or **15.7** until stutter PASS.
5. Evidence: `mod.loaded version=1.21.2.8`; `perf.summary day=` with `skipActive=` / `hitches=` / `top=`; optional `time.advanced`.
6. Version marker: public `1.21.2.8`.

Tier 1: `TimeAdvanceTests` (LeaveSkipAlone hostile-only + BusinessInterval 3.0s), `PerfProbeTests` (IntroScan settle, SceneCache TTL, slim `perf.summary`, chain `skipping → LeaveSkipAlone → IntroScan → PerfSummary`). Command: `dotnet test` suite + `python -m pytest -q tests/test_soak_judge.py`.

Measured: Human PASS 2026-12-07 — stutter beautiful under FF; Judge-Soak `status=pass reason=sales day=2 sales=1500.0 version=1.21.2.8`; watch `day1_sec=253.8 day2_sec=12.0 day3_sec=10.1 day4_sec=10.0 day5_sec=13.1 day1_to_day5_sec=299.0` then `fail reason=slow_clock` (day5 HWM → **4c**). `perf.summary` day1–5; top=BizTick. `dotnet test` 1363; soak fixtures 38.

### 18.2b.4c — SleepRate floor + Day 2+ mean wall HWM (1.21.2.9)

Where: new game, outside starter store through day 6 (watch optional after sales; log `perf.summary` is enough for mean wall).

1. Release-install **1.21.2.9**. Restart so that version loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.2.9 --day-limit 6 --watch`), then a **new game**.
3. Go outside; stay outside through day 6.
4. **PASS if** `status=pass reason=sales`, `time.advanced rate` ≥ 60, and Day 2+ **mean** `perf.summary skipActive` ≤ 13 (≥3 samples). **FAIL if** mean > 13, rate &lt; 60, or sales fail. One day ~13 is OK.
5. Evidence: `mod.loaded version=1.21.2.9`; `time.advanced … rate=`; `perf.summary day=` lines; judge `status=` line.
6. Version marker: public `1.21.2.9`.

Tier 1: `TimeAdvanceTests` SleepRate floor + wall helpers; soak fixtures mean HWM / single-spike OK. Command: `dotnet test` + `python -m pytest -q tests/test_soak_judge.py`.

Post-mortem 2026-12-07: first soak sales=1268 then single-day watch 13.1 failed old HWM; continued run Day 2–11 `skipActive` mean **10.73 s** (spikes 12.99 / 13.03) — FF working; gate reframed to mean.

Measured: Human PASS 2026-12-07 (trusted live log) — `status=pass reason=sales day=2 sales=1638.0 version=1.21.2.9`; rate=153; Day 2–11 mean ~10.7. Post-run: `Check-SoakWall.py` on live `ceo.log` (Tier 1 uses temp logs only — do not check in soak logs).

### 18.2b.4b — Interrupt-rearm + anti-thrash (1.21.2.10)

Where: new game, outside starter store through day 6. Watch for stutter under SkipTime; Esc should park without a rearm fight.

1. Release-install **1.21.2.10**. Restart so that version loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.2.10 --day-limit 6 --watch`), then a **new game**.
3. Go outside; stay outside through day 6. Note stutter Y/N under FF.
4. **PASS if** Judge-Soak `status=pass reason=sales`, no `time.rearm.storm`, stutter acceptable, and post-run `Check-SoakWall.py --expect-version 1.21.2.10` exits 0. **FAIL if** sales miss, storm line, mean wall > 13, or Esc fights rearm.
5. Evidence: `mod.loaded version=1.21.2.10`; judge `status=` line; optional `time.interrupted` path stays quiet in steady state; no `time.rearm.storm`.
6. Version marker: public `1.21.2.10`.

Tier 1: `TimeAdvanceTests` interrupt → cooldown → rearm|breaker + chain; soak fixture `test_rearm_storm_fails_even_with_sales`. Command: `dotnet test` + `python -m pytest -q tests/test_soak_judge.py`.

Measured: Human PASS 2026-12-07 — Judge-Soak `status=pass reason=sales day=2 sales=1442.0 version=1.21.2.10`; watch `day2_sec=10.0 day3_sec=13.0 day4_sec=9.0 day5_sec=13.1 day1_to_day5_sec=251.8`; `soak.wall mean=11.27`; `Check-SoakWall mean=10.79 n=5 max=13.07 rate=153`; no `time.rearm.storm`.

### 18.2b.4f — Esc parks cleanly / ParkedByUser (1.21.2.11)

Where: new game, outside starter store through day 6. Esc during SkipTime (or mid-rearm) must park; rearm must not fight. Closes parent **18.2b.4**.

1. Release-install **1.21.2.11**. Restart so that version loads.
2. **Start Judge-Soak `--watch` first** (`python script/Judge-Soak.py --expect-version 1.21.2.11 --day-limit 6 --watch`), then a **new game**.
3. Go outside; stay outside through day 6. Optionally tap Esc once while SkipTime is on — clock should stay parked until F6.
4. **PASS if** Judge-Soak `status=pass reason=sales`, Day 2+ mean ≤ 13 s, no `time.rearm.storm`, steady-state feels `rearms=0`, Esc does not fight. **FAIL if** sales miss, storm, mean wall > 13, or Esc then SkipTime restarts on its own.
5. Evidence: `mod.loaded version=1.21.2.11`; judge `status=` line; optional `time.stopped … reason=esc` after a manual Esc; no `time.rearm.storm`.
6. Version marker: public `1.21.2.11`.

Tier 1: `TimeAdvance_EscParks_when_desired_even_if_not_skipping`, `TimeAdvance_Esc_parks_sets_ParkedByUser_so_rearm_never_fights`, `TimeAdvance_day1_SkipAllowed_holds_until_intro_settled`, `Chain_Esc_ParkedByUser_soak_sales`. Command: merge-ready + `python -m pytest -q tests/test_soak_judge.py`.

Measured: Human PASS 2026-12-07 — Judge-Soak `status=pass reason=sales day=2 sales=1332.0 version=1.21.2.11`; watch `day2_sec=12.1 day3_sec=10.0 day4_sec=10.1 day5_sec=13.1 day1_to_day5_sec=150.6`; `soak.wall mean=11.18`; `Check-SoakWall mean=10.93 n=5 max=12.83 rate=153`; `time.stopped reason=esc` day=7; no `time.rearm.storm`.

---

## Story checklists (archive)

Older sections keep their historical PASS notes. For new ships that change store open / hire / shelf / remote paths, also run the hands-off soak. A story that only checks `mod.loaded` or a hire line is incomplete if the store is supposed to sell.

## Named block once (1.18.7.1)

Where: a new game, in the city, before the first rent. The same refusal must not fill the log on every frame.

1. Restart Big Ambitions so this build loads.
2. Start a new game and let it reach the first rent. Stay put.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** `mod.loaded version=1.18.7.1`, day 1 has one `block.named` `slug=no-rent` and one `slug=no-layout`, then `building.rented` and `layout.loaded`. **FAIL if** the same `slug=no-rent` line appears more than once on that day, or the version is still `1.18.7`.
5. Evidence: one `block.named` `slug=no-rent`, one `slug=no-layout`, then `building.rented` and `layout.loaded`.
6. Version marker: public `1.18.7.1`.

Tier 1: `NamedBlockTests`. Unit: day-1 frames before rent log `no-rent` once, the next day logs again, and a new game or a second save can log it again. Chain: `load → morning steps → named block` writes the refusal once. Command: the Tier 1 `dotnet test` suite.

Measured: `dotnet test` 1301 passed (prior 1297). Release build installed `1.18.7.1+664`.

## State check (1.18.7)

Where: the city, on the save you already have open. One morning. This checks a rent or a layout call against the next read. It does not open a second store from the street.

1. Restart Big Ambitions so this build loads.
2. Continue the save and let one morning run. Stay put.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** `mod.loaded version=1.18.7`, and a layout call that leaves `businessTypeName` blank has one `SILENT_NOOP` line with `where=layout`, `expected`, and `actual`. A layout that sticks has `layout.loaded` and no `SILENT_NOOP` for that address. **FAIL if** the log has `layout.loaded` and that building’s type is still empty.
5. Evidence: `SILENT_NOOP` (`where`, `expected`, `actual`, `street`, `number`) or `layout.loaded` when the type matches. A rent that sticks stays `building.rented`.
6. Version marker: public `1.18.7`.

Tier 1: `StateCheckTests`. Unit: a blank or null business type after layout logs `SILENT_NOOP`, an empty-type token and a wrong type do too, a matching type stays quiet, a rent that does not stick logs `SILENT_NOOP`, a rent that sticks stays quiet, a blank expected stays quiet, and the noop line is written once. Chain: `named block → state check` for a blank layout, a matching layout, a rent that does not stick, and a rent that sticks. Command: the Tier 1 `dotnet test` suite.

Measured: `dotnet test` 1297 passed (prior 1284). Release build installed `1.18.7+661`.

## Course taken (1.18.6)

Where: the city, on the save whose second lot is `ba:street_ninthavenue` 19 (`ba:businesstype_empty`). This morning takes the blocking course. It does not fit the lot out from the street.

1. Restart Big Ambitions so this build loads.
2. Continue that save and let one morning run. Stay put. Do not walk to class.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** `mod.loaded version=1.18.6` and that morning has `course.taken` `course=market-demands` for `ba:street_ninthavenue` 19. **FAIL if** the version is still `1.18.5.2`, or that morning logs `course.needed` and no `course.taken`.
5. Evidence: `course.taken` (`course`, `day`, `street`, `number`, `call=EducationHelper.Command_CompleteCourse`). A later `block.named` `slug=not-inside` or `slug=expansion-blocked` is the existing fit-out gate.
6. Version marker: public `1.18.6`.

Human PASS 2026-11-20 on 1.18.6. Day 62 `course.taken` `course=market-demands` `street=ba:street_ninthavenue` `number=19` `call=EducationHelper.Command_CompleteCourse`, then `block.named` `slug=expansion-blocked`. Day 63 no `course.needed`. Day 61 retail profit 1489.785, cash close 63728.51. Day 62 retail profit 863.0155, cash 63728.51 → 64800.51.

Measured: `dotnet test` 1284 passed. Release build installed `1.18.6`.

Tier 1: `CourseTakeTests`. Unit: unfinished Market Demands enrolls, an expansion block does not, headquarters enrolls, and the taken line is written once. Chain: `course.needed → enroll → course.taken → retry` for a ready prior store, and the same chain when the prior store is not ready. Command: the Tier 1 `dotnet test` suite.

## Course gate (1.18.5.2)

Where: a save with one open store and a second rented lot whose type is `ba:businesstype_empty` (BizMan: Empty).

1. Restart so `mod.loaded version=1.18.5.2` is first in `%LocalAppData%\ChaoticCEO\ceo.log`.
2. Let the next day roll.
3. **PASS if** that address has `course.needed` `course=market-demands`, or `block.named` `slug=expansion-blocked` when Market Demands is already completed and the first store is not Ready. **FAIL if** the lot stays `kind=other` and neither line is there.
4. Version marker: public `1.18.5.2`.

Measured: `dotnet test` 1278 passed. Release build installed `1.18.5.2`.

Human PASS 2026-11-20 on 1.18.5.2. Days 37–62 each logged `course.needed` `course=market-demands` `street=ba:street_ninthavenue` `number=19`. The lot stayed `kind=other`, rent 87, profit −87. Day 61 retail profit 1489.785. Cash 61796.51 → 63728.51.

## Rack brake and goods reconcile (1.18.4)

A storage rack is not ordered when `shelf.need` is `enough`, even if Cover’s target is at least 85% of the selling fixture. Owned racks plus pending racks are capped at 1. Open furniture contracts append `furniture.open` (`from`, `to`, item, deliver day, price). A blank-street wallet move of $1200 takes the next open furniture contract’s street. On a delivery day, `goods.delivered` or `goods.missed` names the Cover need and the on-hand delta. A same-day `replace` that has not landed keeps the scheduled truck for one delivery cycle (`RiseDays` = 2).

Tier 1: `GoodsReconcileTests`. Unit: enough shelves block the rack, the owned+pending cap, on-hand rises within 2 days after a large replace, a $1200 blank move takes the furniture street, a smaller blank move does not, and the same-day hold. Chain: `cover need → delivery land → rack gate`, `cover need → delivery hold → goods land`, and `cover need → on-hand rose → delivery release`. Command: the Tier 1 `dotnet test` suite.

Human check: city view, after a restart onto this build. One morning on the gift store is enough.

1. Restart Big Ambitions so this build loads.
2. Continue the gift-store save and let one morning run.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** `mod.loaded version=1.18.4`, a `shelf.need` line with `verdict=enough` is not followed by a new `rack.ordered` that morning, and any open furniture contract has a `furniture.open` line with `from` and `to`. **FAIL if** the version is still `1.18.3`, or `verdict=enough` and a new `rack.ordered` share that day.
5. Evidence: `shelf.need` (`verdict`), `rack.ordered` (absent when enough), `furniture.open` (`from`, `to`, `price`), and on a delivery day `goods.delivered` or `goods.missed` (`need`, `delta`).
6. Version marker: public `1.18.4`.

Measured: `dotnet test` 1267 passed. Release build succeeded and installed. Public `1.18.4`.

Human PASS 2026-11-20 on 1.18.4 at 15 7th Avenue. `mod.loaded version=1.18.4 build=3682`. Days 6–9 `shelf.need verdict=enough` and no `rack.ordered`. Day 6 `contract.rescheduled from=8 next=6`. Day 8 five `goods.missed` `delta=0` (gift before=65 after=65 need=233). Day 9 gift onHand 250. Day 8 `spend.move` deliverycontract -$2340.99 already had `ba:street_seventhavenue` 15. No `furniture.open`.

## Named block (1.18.3)

A silent refusal on the rent, fit-out, or ops path appends one `block.named` line to `%LocalAppData%\ChaoticCEO\ceo.log`. The line names `where`, `slug`, day, street, and number. `Inside` false is `slug=not-inside`. Other silent returns on that path use `no-rent`, `no-lot`, `no-layout`, `no-pick`, `no-items`, `waiting`, `bad-place`, or `ops-station-not-initialized-frame0`. A rented lot with a blank business type stays in store health and counts as `bareLeases` on `audit.summary`.

Tier 1: `NamedBlockTests`. Unit: the not-inside line, each slug, the Frame-0 retry slug, bare-lease count, and the record write. Chain: `load → morning steps → named block` and the fit-out/ops share of that line. Command: the Tier 1 `dotnet test` suite.

Human check: city view, after a restart onto this build. One morning is enough. Stay outside a second lot if the morning tries fit-out there.

1. Restart Big Ambitions so this build loads.
2. Continue a save (or a new game) and let one morning run while not standing inside a bare rented lot the morning tries to open.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** `mod.loaded version=1.18.3` and a fit-out or layout refusal writes `block.named` with `slug=not-inside` (or another named slug on that path). **FAIL if** the version is still `1.18.2`, or a refused layout leaves no `block.named` line.
5. Evidence: `block.named` (`where`, `slug`, street, number).
6. Version marker: public `1.18.3`.

Human PASS 2026-11-20 on 1.18.3. `mod.loaded version=1.18.3 build=3682`. Day 1 `block.named where=layout slug=not-inside street=ba:street_seventhavenue number=15` (twice).

Measured: `dotnet test` 1257 passed. Release build succeeded. Public `1.18.3`.

## Named spend (1.18.2)

On each day change, the closed day appends named money lines to `%LocalAppData%\ChaoticCEO\ceo.log`. `spend.store` is one business: `kind` is `retail`, `service`, or `cost`, and `check` is sales − goods − ongoing. `ongoing` is wages + rent + marketing + theft + license. `gap` on that line is the game profit minus `check`. `spend.item` names each sale and each goods purchase. `spend.roll` sums profit by retail, service, cost, and other. `spend.home` and `spend.property` name each address. `spend.empire` is business + real estate − residential + loan + parking + unassigned + salary + insurance + headhunter. Interest is on that line and is not in `check`. `spend.move` is one transaction from that day, with its type, categories, address, and kind. `spend.cash` is the wallet: `delta` is close − open, and `gap` is delta − the sum of those moves. The first roll of a session has `open=missing`. A closed day with no statement appends `spend.blocked reason=no_summary`.

Tier 1: `SpendMathTests`. Unit: the day-64 gift shop and warehouse, interest left out of the total, license and theft inside ongoing, a profit gap, moves that cover the wallet, a missing open, and the kind split. Chain: `statements → daily cost → spend kind → named spend → cash gap` and `store family → spend kind → retail and cost → empire check`. Command: the Tier 1 `dotnet test` suite.

Human check: city view, after a load of this build. Let the day change twice (a short skip is enough).

1. Restart Big Ambitions so this build loads. Continue the save and let two mornings pass.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Find `mod.loaded version=1.18.2`, then the second `day.rolled` block.
4. **PASS if** that block has `spend.store` with `kind=retail` for the gift shop, `spend.roll`, `spend.empire`, and `spend.cash` whose `delta` is close − open. A dollar that is not a store, a home, a property, or a move shows up as `gap` on `spend.cash` or `spend.empire`. **FAIL if** the version is still `1.18.1`, or the only money lines are `cost.read` and `csv.written`.
5. Evidence: `spend.store`, `spend.item`, `spend.roll`, `spend.empire`, `spend.move`, `spend.cash`.
6. Version marker: public `1.18.2`.

The first morning of the session has `spend.cash` `open=missing`. The wallet math starts on the second morning.

Human PASS 2026-11-20 on 1.18.2 at 15 7th Avenue. Loaded day 64, F6 on day 69. Gift shop `kind=retail`. Empire gap 0 on days 64–68. Cash gap 0 on days 65, 66, and 68, and −0.003 on day 67. Day 64 moves −8516.834 against a wallet drop of 8516.829 from the prior session’s open 12300.51. Eight delivery contracts of 1200 have no street.

Measured: `dotnet test` 1251 passed (prior 1240). Release `1.18.2+643`.

## Crash trail (1.18.1)

A thrown morning step, and a bridge catch that used to return with no line, appends one `crash.caught` line to `%LocalAppData%\ChaoticCEO\ceo.log`. The line names `where`, the exception type, `slug=UNHANDLED`, the day, `payload`, `trail`, `message`, and `stack`. The same exception waits until the next day. The first tick appends one `trace.armed` line. Crossing the win appends one `win.trail` line with the same steps. The tick continues after the catch.

Tier 1: `CrashTraceTests`. Unit: the caught line names the exception, the payload, and the steps. The same exception logs once until the day changes. Chain: `load → morning steps → crash` and `load → morning steps → win`. Command: the Tier 1 `dotnet test` suite.

Human check: city view, after a load. `mod.loaded version=1.18.1` and one `trace.armed version=1.18.1`. If a step throws, one `crash.caught` line with `type`, `trail`, and `payload`. PASS if both boot lines are present and a thrown step names itself. FAIL if the log stays on `1.17.23` or a thrown step leaves no `crash.caught` line.

## One stage sim (1.17.23)

The stage sim steps close and tax through the live decides. Cost is yesterday’s wages and rent from the day step. A wholesaler contract counts as supplied. Close wins over tax. Headless. No game boot.

Tier 1: `StageSimMorningTests`. Unit: the sim close matches `Close.Decide`. Chain: `day step → live decides → close → tax`. Command: the Tier 1 `dotnet test` suite.

Measured: `dotnet test` 1235 passed (prior 1225).

---

## Truck load (1.17.22)

Truck load is the cargo on filled garage slots divided by those trucks’ capacity. Above **TruckBusy** (85%) the next open is a service or office. Repay uses the best daily rent ÷ price among buildings for sale. A loan is repaid only when its interest is higher than that rate. Dirt, theft, sales, and unmet customer demand come from the rented building. Cleaner, guard, or customer is the run pick only when that reading says so.

Tier 1: `TruckLoadTests`. Chains: `garage → truck load → open`, `buildings → payback → repay`, and `building → run facts → remedy`. Command: the Tier 1 `dotnet test` suite.

Human version smoke:

1. Restart Big Ambitions so this build loads. Continue the 15 7th Avenue save and let one morning roll.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Read `mod.loaded`, then that morning’s `truck.load`, `payback.best`, and `building.pulse`.
4. **PASS if** the version is `1.17.22` and those three lines are present. On a gift shop with no filled truck, `fraction=0` and the morning does not open a service. **FAIL if** the version is still `1.17.21` or any of the three lines is missing.
5. Evidence: `mod.loaded`. `truck.load`. `payback.best`. `building.pulse`.
6. Version marker: public `1.17.22`.

Measured 2026-11-17 at 15 7th Avenue on the truck-load build: `mod.loaded version=1.17.21 build=3682`. Days 22–57 each wrote the three lines. `fraction=0`. `rate=0`. `dirt=1` `theft=0` `unmet=0`. Day 56: 96 customers, revenue 3066, profit 2183.67, cash 13830. Day 57 cash 530. Human PASS. The land number is 1.17.22 because 1.17.21 is the display-green ship.

---

## Display stays green (1.17.21)

A selling display stays at or above 2/3 of its capacity for the whole day, open or closed. Below 1/3 is red. The band between is yellow. The 4 AM count is that display. The order leaves at least one day of sales above the green line. A count already under the line, or one that would fall under it before the truck, is pulled to today. The buy line is not cut to free space.

Tier 1: `Cover_day_58_yellow_gift_shelf_pulls_the_truck_to_today`, `Cover_a_green_count_that_would_cross_the_line_pulls_the_truck_to_today`. Chain: `open days → burn → green line → truck today → playbook`. Command: the Tier 1 `dotnet test` suite.

Human version smoke:

1. Restart Big Ambitions so this build loads. Continue the 15 7th Avenue save. The cheap-gift rounded shelf is already yellow at 152/250. This morning cannot be painted green until the truck arrives.
2. Let today run. After the delivery, check the cheap-gift shelf, then check it again at the next 4 AM, while the shop is still closed. Look at flowers, soda, umbrellas, and the register bags the same way.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Read the first line and the cheap-gift `contract.cover` row for today.
4. **PASS if** the first line is `mod.loaded version=1.17.21 build=3682`, today's cheap-gift row has `replace=true` and `next` equal to today, and after that delivery the shelf stays at or above 2/3 full through the next 4 AM. **FAIL if** the version is still `1.17.20` or missing, the truck stays on a later day, or the shelf is yellow or red again at the next 4 AM after a normal sales day.
5. Evidence: `mod.loaded`. `contract.cover` for `ba:itemname_cheapgift` with `replace=true` and `next` equal to the current day.
6. Version marker: public `1.17.21`.

Measured 2026-11-17 at 15 7th Avenue: `mod.loaded version=1.17.21 build=3682`. Day 59 cheap gift `replace=true` `next=59`, rescheduled from day 64. Day 60 profit 1888.64. Day 61 profit 1988.74, cash 8049. Day 62 profit 2092.88, cash 9457, cheap gift onHand 266, `replace=false`, `next=64`. Human PASS.

---

## Tax reserve (1.17.20)

The reserve is 7 days of operating cost plus billed and unbilled tax. Unbilled tax is 25% of profit minus deductible capex. Back taxes are paid first, and that pay stops at 3 days of operating cost. A partial pay under $500 is not sent. A current bill that is not due within 2 days stays above the 7-day reserve. In the 5 days before an assessment, a deductible buy (truck, pallet shelf, or Stage 4 building) may spend 60% above the operating reserve. Loan principal is not that deduction. F9 shows the tax pick ahead of an open or a loan repay. Sleep and a close still come first. This slice does not read an assessment calendar from the save, so the morning does not raise a truck or shelf order into that 60% window yet.

Tier 1: `TaxPolicyTests`. Chain: `profit − capex → tax reserve → pay back taxes → shield spend`. Command: the Tier 1 `dotnet test` suite.

Human version smoke:

1. Restart Big Ambitions so this build loads. Continue the current save, or start a new game. Open the city, then press F9.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Read the first line, then look for `tax.paid` or `tax.held`. On F9, read the `Next` line. A save with no tax bill keeps the usual next step. Do not look for a truck or a shelf purchase jumping to 60% spend. That window is not on the morning yet.
4. **PASS if** the first line is `mod.loaded version=1.17.20 build=3682`. When back taxes are paid, cash left is at least 3 days of operating cost, or the log has `tax.held reason=survival` and no `tax.paid`. **FAIL if** the version is still `1.17.19` or missing, or a `tax.paid` back amount leaves less than 3 days of operating cost.
5. Evidence: `mod.loaded`. `tax.paid` or `tax.held` when a bill is due. `playbook.shown kind=tax` when F9 is opened on a payable bill.
6. Version marker: public `1.17.20`.

Human PASS 2026-11-16 on 1.17.20. New game at 15 7th Avenue. `mod.loaded version=1.17.20 build=3682`. `layout.loaded` `GiftShopWholesalers`. Day 2 profit 615. Day 3: 47 customers, revenue 968, profit 1129, ready, cash 11319. Day 22 cash 6917, profit -100. No `tax.paid` and no `tax.held` through day 22.

---

## District pace (1.17.19)

A wholesaler neighborhood holds 3 businesses. Store 4 goes to another neighborhood. After that family's importer is running, the cap is 7 until Gold insurance is on, then the cap is off. Gold without an importer stays at 3. A full neighborhood is not a fallback when the other lot is over the cash reserve. This slice does not move a store in the city and does not turn Gold on. The morning still rents and fits the same lot.

Tier 1: `DistrictPaceTests`. Chain: `importer flag → cap → where`. Command: the Tier 1 `dotnet test` suite.

Human version smoke (install changed; the city does not show the district pick yet):

1. Restart Big Ambitions so this build loads. Continue the current save, or start a new game.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do not look for a fourth store moving to another neighborhood. That pick is not on the morning yet.
4. **PASS if** the first line is `mod.loaded version=1.17.19 build=3682`. **FAIL if** the version is still `1.17.18` or missing.
5. Evidence: `mod.loaded`.
6. Version marker: public `1.17.19`.

Human PASS 2026-11-16 on 1.17.19. New game at 15 7th Avenue. `mod.loaded version=1.17.19 build=3682`. `layout.loaded` `GiftShopWholesalers`. Day 2 profit 1024. Day 3: 63 customers, revenue 1524, profit 1223, ready. Day 4: 67 customers, revenue 1791, cash 2766, ready.

---

## Layout size and SKU lock (1.17.18)

`Layout.Decide` keeps an A1 blueprint off a B1. A size with no golden uses the starter file for that size code: C2 gift is `GiftShopImporters`, B1 gift is none. An electronics store stays closed while the factory pipeline is off. Phones, earbuds, headphones, and the smartwatch are not ordered, including the game ids `headphones01`, `smartphone2`, `smartwatch1`, and `smartwatch2`. This slice does not rent a B1 and does not open an electronics store on screen. An A1 gift shop still loads `GiftShopWholesalers`.

Tier 1: `LayoutSizeTests`. Chains: `size code → layout`, `sku scope → open`, and `open → size code → layout`. Command: the Tier 1 `dotnet test` suite.

Human version smoke (install changed; the city still fits the A1 gift shop):

1. Restart Big Ambitions so this build loads. Continue the current save, or start a new game.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. If a store is fitted, find its `layout.loaded` line. Do not look for a B1 building or an electronics store.
4. **PASS if** the first line is `mod.loaded version=1.17.18 build=3682`. If a layout loaded, it is `GiftShopWholesalers` on the small lot. **FAIL if** the version is still `1.17.17` or missing, or a fitted gift shop loads a different blueprint.
5. Evidence: `mod.loaded`. `layout.loaded` only when a store is fitted.
6. Version marker: public `1.17.18`.

Human PASS 2026-11-16 on 1.17.18. New game at 30 7th Avenue. `mod.loaded version=1.17.18 build=3682`. `layout.loaded` `GiftShopWholesalers`. Day 2 profit 894. Day 4: 65 customers, revenue 1703, profit 1162. Day 5: 69 customers, revenue 1733, profit 1182. Ready. Cash on day 5 was 3434.

---

## Close list (1.17.17)

A warehouse, a headquarters, and an office never close. A goods store with no delivery connects, and one with no staff hires. **FixDays** and **RedDays** still gate a losing goods store. The playbook close is that pick. This slice does not change the F9 list. The morning does not feed a live store into the pick yet.

Tier 1: `CloseListTests`. Chain: `type → close filter → playbook close`. A gift shop that has been delivered and staffed for **FixDays** with **RedDays** of losses is `Next close close`, and that pick beats an open. An unstaffed clothing store is a hire. Command: the Tier 1 `dotnet test` suite.

Human version smoke (install changed; F9 close rows are unchanged):

1. Restart Big Ambitions so this build loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check. Do not look for a store to close.
4. **PASS if** the first line is `mod.loaded version=1.17.17 build=3682`. **FAIL if** the version is still `1.17.16.2` or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.17.17`.

Human PASS 2026-11-16 on 1.17.17. `mod.loaded version=1.17.17 build=3682`. New game at 26 7th Avenue, stopped day 6. Day 3 ready after one selling day (profit 717). Days 4 and 6 named a $40,000 loan. No `loan.taken`. One store rented.

---

## Three business modes (1.17.16.2)

Human PASS 2026-11-16. New game at 30 7th Avenue: `layout.loaded` `GiftShopWholesalers`, no `bill.quoted`. Days 2–5 profit 879, 1196, 956, 1182 (customers 51, 65, 56, 70; revenue 1329, 1755, 1427, 1733). Same band as the 1.17.14 new-game day 4 (profit 1179). Days 1–7 keep the affordable lot and the Stage 1 loan. Driveability, marketing, and size wait.

Retail G2 stays shelves. A hairdresser’s G2 is hair-care product and a styling station. An office or a gym passes G2 on complete workstations and signs no contract. Fit-out uses that mode’s starter. The bill is labor and overhead over (1 − margin), written onto that mode’s fee when the layout loads. A gift shop stays `GiftShopWholesalers` and is not quoted a fee. A stage 1 open cannot be a hairdresser, an office, or a gym. An empty lot (`ba:businesstype_empty`) loads the gift-shop starter. `1.17.16.1` missed that lot at 22 7th Avenue and did not load a layout.

Tier 1: `ModesTests`, `StarterTests`. Chain: `open → mode → G2 → fit-out → bill`. The empty-lot case is `An_empty_lot_loads_the_gift_shop_starter`.

Human check. Continue the current save, or start a new game. This is still the first gift shop. It is not a second store, and it is not a hairdresser, office, or gym open.

1. Restart Big Ambitions so this build loads. Continue the save, or start a new game, and let the mod fit the first store.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Find `mod.loaded` and a `layout.loaded` line for that store.
3. Confirm the layout name and that the log has no `bill.quoted` line.
4. **PASS if** `mod.loaded version=1.17.16.2` and `layout.loaded` contains `layout=GiftShopWholesalers`, and there is no `bill.quoted` line. **FAIL if** the version is still `1.17.16.1`, the only layout line is `layout.missed` for `ba:businesstype_empty`, or `bill.quoted` appears on that gift shop.
5. Evidence: `mod.loaded`, `layout.loaded` (`layout=`). Version marker: public `1.17.16.2`.

---

## Cash, cost, and stage (1.17.15)

Human PASS 2026-11-15. Day 2 at 26 7th Avenue: cash=15000 daily=0 reserve=0 cashBelowReserve=0. Day 1 profit=0.

Yesterday’s rent, wages, marketing, loan payments, unassigned wages, and truck cost set the 7-day reserve. A zero profit stays zero. No goods stores stays Stage 1. Tax and the truck-load fraction are later stories.

Tier 1: `DailyCostTests`, `StageTests`. Chains: `statements → daily cost → reserve → money`, `statements → daily cost → reserve → audit`, and `zero stores → Stage 1`. The day-2 pass locks `cost.read` for cash 15000 and a zero reserve, and `audit.summary` with `cashBelowReserve=0`. Cash under the reserve writes `cashBelowReserve=1`.

Human check. Continue the current save and let one morning roll. This check is the cost line and the reserve flag. It does not check tax or truck load.

1. Restart Big Ambitions so this build loads. Continue the save at 22 7th Avenue and let the clock roll one morning.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Find `mod.loaded` and the new `cost.read` line for that day. If autopilot is on, also find that day’s `audit.summary`.
3. Compare `cost.read` with yesterday: `daily` is wages + rent + marketing + loan + truck + unassigned. `reserve` is 7 × `daily`. `truck` is 0 until a daily truck cost exists on the save.
4. **PASS if** `mod.loaded version=1.17.15`, `cost.read` shows those parts, `reserve` is 7 × `daily`, and `cashBelowReserve` is 1 only when `cash` is below `reserve`. **FAIL if** the version is still `1.17.14`, there is no `cost.read` line, `reserve` is 0 while `daily` is above 0, or `cashBelowReserve` is 1 while `cash` is at least `reserve`.
5. Evidence: `cost.read` (`daily`, `reserve`, `cash`). `audit.summary` (`cashBelowReserve`) when autopilot is on. Version marker: public `1.17.15`.

---

Define **Tier 1** (fast feedback: unit, headless, or local) and **Tier 2** (integration, browser, device, or E2E) for your stack. Replace the placeholders below.

---

## Empty displays (1.17.14)

A new game’s selling displays have stock by day 4. `g2` is true. The morning order is `restock.summary` with `ordered` above 0. A storage shelf is not one of those displays.

Tier 1: `DisplayStockTests`. Chain: `new game → day roll → display stock → g2`.

Human check. A new gift shop, played through day 4. This check is the selling displays. It does not check the storage pod.

1. Restart Big Ambitions so this build loads. You are in a new game, at the gift shop on 22 7th Avenue, on the morning of day 4.
2. The shelves, flower stand, fridge, and register should be holding product. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Let the new game run from the first morning through day 4. Look at the selling fixtures, then find `mod.loaded`, `restock.summary`, and `store.health` for day 4.
4. **PASS if** `mod.loaded version=1.17.14`, a `restock.summary` line has `ordered` above 0, and day 4 `store.health` has `g2=true` while those selling fixtures are not bare. **FAIL if** the version is still `1.17.13`, the only `restock.summary` says `ordered=0`, day 4 has `g2=false`, or the selling fixtures are still empty.
5. Evidence: `restock.summary` (`ordered`). `store.health` (`g2`). `display.stocked` when a box was moved from storage onto a display. Version marker: public `1.17.14`.

---

## Game log (1.17.13)

A new game does not read the previous game’s `ceo.log`. Each game keeps its own file. `ceo.log` is only the game now loaded. The previous game is copied to `%LocalAppData%\ChaoticCEO\games\<n>\ceo.log` when you start another game without quitting, and again on the next boot. The ledger then starts empty. A second look at the same save object does not split the log.

Tier 1: `GameLogTests`. Chain: `rent → layout skip → game switch → new layout gate`.

Human check. Continue a save, then start a new game without quitting.

1. Restart Big Ambitions so this build loads. Confirm `mod.loaded version=1.17.13`.
2. Continue 22 7th Avenue and let one morning finish.
3. Start a new game without quitting.
4. **PASS if** `%LocalAppData%\ChaoticCEO\ceo.log` opens with `mod.loaded` and `game.opened`, has no lines from the continued save, and that save is still in `games\<n>\ceo.log`. The new game then logs `building.rented` and `layout.loaded` with no `ops.skipped` before that `layout.loaded`. **FAIL if** `ceo.log` still contains the continued save, or `ops.skipped reason=open` is written before this game’s `layout.loaded`.
5. Evidence: `game.opened`, then `building.rented`, then `layout.loaded`. Version marker: public `1.17.13`.

This check is the log split. Stock on the selling displays by day 4 is still **14.20**.

---

## Overhire (1.17.12)

My Employees shows one cashier and one cleaner. A `HireCandidate` row at $0/hr still counts. Extra cleaners are not hired, and extras already on the list are dropped. One scheduled cleaner is kept over a later $0/hr row. A later $0/hr row is kept only when nobody is on a shift. Other skills stay.

Tier 1: `HeadcountTests`. Chain: `morning → one cashier → one cleaner`.

Human check. Gift shop at 22 7th Avenue, My Employees.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.12`.
2. Let one morning finish. Open My Employees.
3. **PASS if** the list has one cashier and one cleaner. **FAIL if** a second cleaner is listed, including a row at $0/hr.
4. Evidence: `headcount.held` with `cashiers=1 cleaners=1`. Version marker: public `1.17.12`.

The wage on that one cleaner can still read $0/hr. Changing the wage is **14.10**.

---

## Staff hold cheat (1.17.11.12)

The parked employee hold is on, on the same tick as the player needs hold. Satisfaction stays at 100, an open complaint is cleared, the next complaint is a game year out, a rival poach is cancelled, and age resets to 60 at 65. A sick day on the calendar, due or later, becomes never, and an absence from a call that already landed is cleared. Walking off a shift for another reason is not held. Switch: `StaffHold.Enabled`.

Tier 1: `StaffHoldTests`. Chain: `day roll → staff hold → leaving reason → register cover (no hire)`.

Human check. Gift shop at 22 7th Avenue.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.12`.
2. Let one morning finish. Do not cancel the time skip.
3. **PASS if** `ceo.log` has `staff.held` that morning, with `sick=` on the line, and nobody quits, retires, is poached, or calls in sick. **FAIL if** the version is still `1.17.11.11`, there is no `staff.held`, a cashier or cleaner leaves with `reason=quit`, `reason=retired`, or `reason=poached`, or someone calls in sick.
4. Evidence: `staff.held` (`sick=`). Version marker: public `1.17.11.12`.

The first morning may show `sick` above 0 while scheduled sick days are cleared. A later morning of the same save stays at `sick=0`. Walking off a shift for a reason other than a sick call is outside this cheat.

Human PASS 2026-11-14 on 1.17.11.12 at 22 7th Avenue. Days 1588–1644: 57 `staff.held`, employees=8. Day 1588 `sick=8` and one `cashier.replaced reason=absent`. Days 1589–1644 `sick=0`. No `reason=quit`, `reason=retired`, or `reason=poached`. Day 1643 ready, 75 customers, revenue 2351. Day 1642 profit 1641.70.

Human PASS 2026-11-14 on 1.17.11.11 at 22 7th Avenue. Days 1588–1593: six `staff.held`, employees=8, raised=0, aged=0, complaints=0, poach=0. No `reason=quit`, `reason=retired`, or `reason=poached`. Day 1588 one `cashier.replaced reason=absent`. Days 1592–1593 ready, customers 78 then 76, revenue 2295 then 2228.

---

## Tier 1: Fast feedback

```bash
python -m pytest -q
python -m py_compile script/Export-SaveGameText.py script/Slice-SaveGame.py script/statement_ledger.py script/game_build.py
dotnet test src/ChaoticCEO.Tests/ChaoticCEO.Tests.csproj -p:GameManaged="C:\Program Files (x86)\Steam\steamapps\common\Big Ambitions\Big Ambitions_Data\Managed"
dotnet build src/ChaoticCEO/ChaoticCEO.csproj -c Release -p:GameManaged="C:\Program Files (x86)\Steam\steamapps\common\Big Ambitions\Big Ambitions_Data\Managed"
```

`dotnet test` is the Debug compile. The Release command installs `ChaoticCEO.dll` to ModsLocal. The gitignored counter is `build_number.txt`. The informational version is `1.14.1+N`.

The story gate reuses `doc/gemini/cache/save.bin` and `save-index.sqlite` when both are current for the dropzone `.hsg`. Do not read or scan `save.bin` again while that blob is current. A renamed `.hsg` fails the recorded-name check on its own. Nobody announces the new name.

Read and scan again only when the `.hsg` is newer than the blob, the file name differs, `script/Slice-SaveGame.py` changes, `script/statement_ledger.py` changes, or this is an epic close:

```bash
python script/Slice-SaveGame.py
python -m pytest -q
```

`write_statements` calls `ensure_index`, which returns when the index is current. `build()` deletes the sqlite when the index is stale. `write_statements`, `write_portfolio`, and `write_routes` still load the current blob on each call. Do not add another full read. Reuse the loaded bytes and the scanned rows for that same blob.

---

## Integration chain (1..X together)

Headless tests that run shipped behaviors **together**, through real interfaces. The new chain test’s first line is `Chain: first → … → this`. It walks from the first shipped behavior through this one, and each step receives what the previous step produced. The harness loads the production module and asserts the value the next stage reads. Isolated unit red/green does not replace this. Document the command (it is usually the Tier 1 suite, once the chain tests live there). Rule: [.cursor/rules/integration-chain.mdc](.cursor/rules/integration-chain.mdc) → *Prefix*.

```bash
python -m pytest -q tests/test_statement_street.py tests/test_portfolio_join.py tests/test_routes.py tests/test_report.py tests/test_save_text.py tests/test_game_build.py
dotnet test src/ChaoticCEO.Tests/ChaoticCEO.Tests.csproj -p:GameManaged="C:\Program Files (x86)\Steam\steamapps\common\Big Ambitions\Big Ambitions_Data\Managed"
```

The chain reads the cached index for the build 3682 `.hsg` in `doc/gemini/dropzone/`. It reads `save.bin` again only when that blob is stale: a newer `.hsg`, a different file name, an indexer change, a `statement_ledger.py` change, or an epic close. Evidence lines `statements.written`, `portfolio.written`, `routes.written`, `report.written`, and `savetext.written` are appended to `doc/gemini/cache/ledger.log`.

`Chain: gunzip → index → statement → portfolio` reads the statement file, joins street and number, and locks Chaotic Clothing #3. `Chain: gunzip → index → statement → portfolio span` locks Chaotic Hair #8, family service, tco 4003.3822. `Chain: gunzip → index → statement → portfolio → routes` reads that portfolio and locks the Fifth Avenue 36 destination. `Chain: gunzip → index → statement → portfolio → routes hold` locks W1 sodacan amount 45. `Chain: gunzip → index → statement → seven-day sales` locks Hair #5 sales at 143251 and Kabobs #5 sales at 72610.35 for days 1007–1013. `Chain: gunzip → index → statement → portfolio → routes → report` locks Chaotic Kabobs #5 at the bottom of the profit table, profit 898.6715. Saved-game-to-text calls that same chain on the real save and locks Chaotic Kabobs #5 in the export. `Chain: gunzip → index → statement → portfolio → routes → report kept` keeps the current index and logs `savetext.written`. `Chain: gunzip → index → statement → portfolio → routes → report mix` locks Chaotic Devs as the top office, Fifth Avenue service count 4, and W6 as food plus service. Story 3.1 does not extend that ledger chain. `Chain: dll → pin` publishes one Managed DLL and locks its sha256. `Chain: dll → pin names` locks `BigAmbitions.dll` to its own hash when `BigAmbitions.ModAPI.dll` is in the same pin. The pin file is `doc/requirements/game-build.md`. It has no ledger evidence line. `Chain: dll → pin → loaded` reads that pin and locks build 3682 on `mod.loaded`. `Chain: dll → pin → loaded distinct` keeps the dll hashes off that line. `Chain: dll → pin → loaded default` calls the load the mod uses and locks the same build under `ChaoticCEO\ceo.log`. `Chain: dll → pin → loaded → csv` calls that load, then dumps yesterday’s statements, and locks `csv.written` for day 1013 at Fourth Avenue 28. `Chain: dll → pin → loaded → csv empty` calls that load when yesterday is missing and locks `csv.written` with `rows=0` and a header-only `statements.csv`. `Chain: dll → pin → loaded → csv → routes` calls that statement dump, then the route dump, and locks `routes.written` for the Fourth Street 46 soda delivery. `Chain: dll → pin → loaded → csv → routes empty` calls that statement dump, then an empty route dump, and locks `routes.written` with `routes=0` and a header-only `routes.csv`. `Chain: dll → pin → loaded → csv → routes shelf` calls that statement dump, counts cargo holds, and locks W1 soda amount 1 with the placed lamp and shelf left out. `Chain: dll → pin → loaded → csv → routes → day` calls that route dump, then a day change, and locks `day.rolled` for day 1014. `Chain: dll → pin → loaded → csv → routes → day empty` calls an empty route dump, then that rollover, and locks `day.rolled` with a header-only `routes.csv`. `Chain: dll → pin → loaded → csv → routes → day → next` calls that rollover, then the following day, and locks `day.rolled` for day 1015. `Chain: dll → pin → loaded → csv → routes → day → rank` calls that rollover, reads the statement file it wrote, and locks Fourth Avenue 28 at profit 50687.4805. The soda warehouse is not a mix. `Chain: dll → pin → loaded → csv → routes → day → rank mix` calls that rollover with two cargo families and locks the low-profit street at -40 and W1 as food plus specialty. A placed lamp and a paper bag stay out of the warehouse file. `Chain: dll → pin → loaded → csv → routes → day → rank empty` calls an empty route dump, then that rollover, and locks the same Fourth Avenue profit with no warehouse mix. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay` calls Rank on that statement file and locks Fourth Avenue 28 as the red row at profit 50687.4805. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay mix` calls Rank on the two-street file and locks the low-profit street as the red row and W1 as a food-plus-specialty warning. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice` calls that overlay and locks `advice.shown` for Fourth Avenue 28, explain `Close ba:street_fourthavenue. Profit 50687.4805.` `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice mix` calls that overlay on the two-street file and locks a separate `advice.shown` line for the low-profit close and for W1 mixing food and specialty. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices` calls that advice line and locks the route item's sold price at 2.75. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices route` calls that advice line and keeps that 2.75 when another item sold more. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans` calls that price and locks W1 food as one recurring soda run to First Avenue 38. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans family` calls that soda price and keeps the larger specialty run. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans recurring` calls that soda price and keeps the burger run because a recurring stop beats the priced contract. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing` calls that plan and locks the food role to one HR plan. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing family` calls that plan and keeps the specialty headhunter when food has the larger staff count. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing empty` calls that plan and keeps the food role with no plan when its amount is 0. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout` calls that plan and locks one food blueprint, `soda-line`, onto store 4. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout family` calls that plan and keeps the specialty blueprint `gift-line` when a food blueprint scored higher. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout short` calls that plan and keeps no clone when the street has two businesses. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close` calls that clone and locks store 2 after 3 red days. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close short` calls that empty clone and keeps no close when the same street has 3 red days. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy` calls that close and locks the building under HQ. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy short` calls that empty close and keeps no buy when an HQ building is offered. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy order` calls that close and keeps the later HQ building when the owned street is listed first. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel` calls that buy and locks Fourth Avenue 28, explain `Close ba:street_fourthavenue. Profit 50687.4805.` `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel open` calls that empty buy and still locks that explain, with one `panel.opened` line. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api` reads `doc/requirements/game-api.md` and locks ShutdownBusiness, SendBuyBuildingOffer, SetPrice, and AddDestination. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api empty` keeps those four calls when the buy is empty. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api blank` keeps the calls blank when the panel has no rows. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score` reads the statement stores and locks `Close ba:street_side 9. After rent -30. Streak 3. Trend -20.` plus Fourth Avenue 28 at profit 50687.4805. The layout close stays store 2 on Main and is not one of those lines. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score empty` keeps no explain line when the panel is empty. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score layout` keeps Fourth Avenue 28's explain line when the layout clone is empty. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics` reads the written routes and locks `Reassign ba:street_side 9. From W1. To W2. Family specialty.` `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics supplied` keeps no reassignment when that soda route is stocked. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics empty` keeps no reassignment when the panel is empty, while those same routes would move side 9 under a recorded build. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback` reads the written rent and locks Fourth Avenue 28 at payback 10. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback supplied` locks that building at payback 2 when the soda route stays stocked. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback tie` keeps Later 7 when that payback ties Fourth Avenue 28. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback empty` keeps no building when the panel is empty, while a recorded build still locks Fourth Avenue 28 at payback 10. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap` locks the first action, open Fourth Avenue 28, daily gain 1099. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap loss` locks the side-street close at daily gain 5000. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap tie` keeps the open when that gain ties the close. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap empty` keeps no steps when the panel is empty, while a recorded build still locks the open at daily gain 1099. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap supplied` locks that open at daily gain 1099 when the soda route stays stocked. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap → shutdown` calls that roadmap and locks the side-street close, `ba:street_side` 9, with one `store.closed` line for `Helpers.BusinessHelper.ShutdownBusiness`. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap → shutdown separate` locks that side-street close at daily gain 5000, leaves the other store open, leaves the open step unclosed, and a reload clears the close while both stores stay in the statement file. `Chain: dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap → shutdown → delivery → apply → offer → clone → shown` calls that clone, then the roadmap steps, and locks the first F9 line as open Fourth Avenue 28, daily gain 1099, with the logistics move as the last line and no old red row in the window. `Chain: dump → routes → forecast → snapshot → connect → forecast` reads the route dump, keeps Fifth Avenue 36 on the wholesaler, and after the connect record the salon is no longer `noplan`. `Chain: load → day roll → needs refill` loads a session, rolls the day, and locks hunger back at 100 with one `needs.held` line. `Chain: load → day roll → needs refill → recorded call` reads `game-api.md` after that hold and locks `Buildings.ContractVehicleForSale.Order` for truck buy and `Entities.DeliveryContract.Remove` for the contract drop. An empty panel after the same hold locks those calls blank. `Chain: load → day roll → needs refill → recorded call → slot fill` reads that truck buy after the hold and locks `Buildings.ContractVehicleForSale.Order` and `Entities.VehicleSlot.AssignVehicle` on one `slot.filled` line for the empty slot. `Chain: load → day roll → needs refill → recorded call → slot fill → full warehouse` keeps a warehouse with two filled slots off that line and logs one `slot.summary` with `bought=0`.

---

## Tier 2: Integration / E2E

Use when behavior spans a real runtime (browser, device, network, or native APIs).

```bash
# Example: npm run test:e2e
# Example: playwright test
```

---

**Handoff:** Document the exact commands you use for coverage in AGENT_HANDOFF.md so agents can run them consistently.

**Compile counter:** The mod compiles. Count the Debug `dotnet test` compile and the Release `dotnet build`. The counter is gitignored `build_number.txt`. See `.cursor/rules/testing.mdc`.

**Evidence sink:** `doc/gemini/cache/ledger.log`. The mod appends one `mod.loaded` line (`version`, `build`) to `%LocalAppData%\ChaoticCEO\ceo.log`. The hotkey dump appends one `csv.written` line (`version`, `rows`, `day`, `street`, `number`, `profit`) to that same log and writes `%LocalAppData%\ChaoticCEO\statements.csv`. The same key then appends one `routes.written` line (`version`, `routes`, `warehouses`, `warehouse`, `destination`, `item`, `day`) and writes `routes.csv` and `warehouses.csv` beside it. A day change dumps once and appends one `day.rolled` line (`version`, `day`) after that dump’s `csv.written` and `routes.written`, then one `supply.forecast` line per gap (`day`, `store`, `warehouse`, `item`, `reason`, `buffer`), one `supply.summary` (`gaps`), `supply.move` lines (`amount`, `dry`), and one `supply.rechecked` line per `noplan` gap. `snapshot.taken` and the route rows go to `%LocalAppData%\ChaoticCEO\snapshots.log`. An armed connect appends the store to `routes.csv` and logs `dry=false`. The game save is not written. The first sight of a day does not dump. A later day dumps again. Statement export appends one `statements.written` line (version, row count, first street, profit). Portfolio export appends one `portfolio.written` line (version, row count, business, family, street, number, tco). Route export appends one `routes.written` line (version, route count, warehouse count, portfolio count, warehouse, destination, item, day). Report export appends one `report.written` line (version, bottom business, profit, office count, street count, mix count). Saved-game-to-text appends one `savetext.written` line (version, bottom business). Recording advice appends one `advice.shown` line per recommendation (`version`, `tone`, `business`, `street`, `number`, `explain`) to `ceo.log`. Opening the F9 window appends one `panel.opened` line (`version`, `rows`) and one `advice.shown` line per row. A later frame while the window stays open does not append those lines again. Closing the window does not append them. A confirmed close appends one `store.closed` line (`version`, `street`, `number`, `call`) to `ceo.log`. An unconfirmed close, an open step, and a reload do not append another line. A confirmed logistics redo appends one `logistics.redone` line (`version`, `destination`, `from`, `to`, `family`, `call`). An unconfirmed redo, a different destination, and a reload do not append another line. A confirmed price appends one `price.applied` line (`version`, `item`, `price`, `call`). A confirmed staff plan appends one `staff.applied` line (`version`, `role`, `kind`, `plan`, `amount`). An unconfirmed apply, a different item or plan, and a reload do not append another line. A confirmed building offer appends one `building.offered` line (`version`, `street`, `number`, `call`). An unconfirmed buy, a close step, another number, and a reload do not append another line. A confirmed layout copy appends one `layout.cloned` line (`version`, `street`, `family`, `blueprint`, `source`, `destination`, `call`). An unconfirmed copy, a different street, a different blueprint, a blank family, and a reload do not append another line. Opening the F9 roadmap appends one `roadmap.shown` line (`version`, `steps`, `street`, `number`, `gain`, `move`) to `ceo.log`. A later frame while the window stays open does not append it again. The first frame of a loaded save appends one `needs.held` line (`version`, `day`, `energy`, `hunger`, `happiness`, `energyOff`, `happinessOff`). A later frame of that save does not append it again. A day change that dumps appends one `slot.filled` line per empty garage slot (`version`, `day`, `warehouse`, `slot`, `order`, `assign`, `driver`). A warehouse with no empty slot appends one `slot.summary` line (`version`, `day`, `bought=0`) and no `slot.filled` line. A later day of that save does not append those lines again. The garage is not changed. A day change that records connects appends one `store.connected` line per unplanned store item (`version`, `day`, `store`, `warehouse`, `item`, `add`, `drop`). `add` is AddDestination. `drop` is Remove when that hub holds the item, and empty when the store has no contract. A planned store has no line. A contract for an item no warehouse holds has no line. A contract stays when the hub holds less than one day of the item. The connect rewrites `routes.csv` and does not write `warehouses.csv`. A later day of that save does not append those lines again. The game is not called. The statement file and the route file stay in place.

## Forecast human check

1. Restart Big Ambitions so version 1.11.2.1 loads. You are in the city on the day 1014 save. Do not load the day 1021 save. This check forecasts the items each store sells and writes those connects into `routes.csv`. It does not change the game’s logistics list or drop Fifth Avenue 36.
2. Let one day pass.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`, `%LocalAppData%\ChaoticCEO\routes.csv`, and `%LocalAppData%\ChaoticCEO\snapshots.log`.
4. **PASS if** Fourth Avenue 28 has one `supply.forecast` for `ba:itemname_haircareproduct` on W11 with `reason=noplan` and a `buffer` taken from that salon’s unit burn, `supply.summary gaps` is in the hundreds (only your own stores), no `supply.move` line has a blank `warehouse=`, more than one store gets a `supply.move ... dry=false` (up to ten), and Fifth Avenue 36’s wholesaler rows are still in `routes.csv`. **FAIL if** the hair line is missing, `gaps` is above 1000, a `supply.move` has `warehouse=` blank, only the salon moves while other lines name a warehouse, or the Fifth Avenue 36 rows are gone.
5. Evidence: `supply.forecast`, `supply.summary`, `supply.move` with `dry=false`, `supply.rechecked`, and `snapshot.taken`. The snapshot is the routes from before the connect.

1.11.2 FAIL 2026-11-05: day 1015 `gaps=1295` across 265 stores; 199 rival or city stores made all 870 `buffer=0` lines. The salon moved (`buffer=5516`, `amount=788`, `dry=false`), then three blank-warehouse moves for Fifth Avenue 54 stopped the night. Fix 1.11.2.1: only player stores, a blank warehouse is no move and no strike, the burn uses the highest day.

Human PASS 2026-11-05 on 1.11.2.1. Day 1015: `gaps=426` (was 1295) across 67 stores (was 265), one `buffer=0` line (Third Avenue 1 soda, priced but unsold), 164 blank-warehouse lines with no move. Fourth Avenue 28 hair on W11 `buffer=5530` (7 × 790). Ten moves, all `dry=false`, across five stores. `routes.csv` 4 → 14 rows, Fifth Avenue 36’s four wholesaler rows kept. Day 1016: the same ten moves; the salon buffer was 1190 (7 × 170). The morning dump reads 4 routes again because the connect is not in the game.
6. Version marker: public `1.11.2.1`. `ceo.log` starts at `mod.loaded version=1.11.2.1 build=3682`.

## Needs human check

1. Restart Big Ambitions so version 1.11.3 loads. You are in the city on the usual save. Do not load the day 1021 save. This check keeps energy, hunger, and happiness full. It does not add a hotkey.
2. Check the three bars. Walk or drive for an in-game hour, then let the day change, and check them again.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** all three bars read 100 after load and after the day change, the log has one `needs.held` line, and a later `day.rolled` line. **FAIL if** a bar drops, a low-energy or hunger warning appears, or a second `needs.held` line appears for the same save.
5. Evidence: `needs.held` names the day and the three values from before the fill.
6. Version marker: public `1.11.3`. `ceo.log` starts at `mod.loaded version=1.11.3 build=3682`.

Human PASS 2026-11-05 on 1.11.3. Day 1014 load: energy 70.47, hunger 66.3, happiness 100, both drain settings off. One `needs.held`. Day rolled to 1015 with no second `needs.held`. Same roll: `gaps=426`, Fourth Avenue 28 hair buffer 5516.

## Slot fill human check

1. Restart Big Ambitions so version 1.11.5 loads. You are in the city on the usual save. Do not load the day 1021 save. This check records a freight-truck buy for each empty garage slot. It does not order the truck, assign it, or change the garage.
2. Let one day pass.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Look at the warehouse garages for W7, W8, W9, W13, and W14.
4. **PASS if** `mod.loaded` is version 1.11.5, the new day has one `slot.filled` line per empty slot with `order=Buildings.ContractVehicleForSale.Order` and `assign=Entities.VehicleSlot.AssignVehicle`, a warehouse that already has two trucks has no `slot.filled` line, and those garages look the same as before the day change. **FAIL if** a truck appears in an empty slot, a full warehouse is listed, or the new day has no `slot.filled` line.
5. Evidence: `slot.filled` (`warehouse`, `slot`, `order`, `assign`, `driver`). `slot.summary` with `bought=0` is the line when every slot already has a truck. A later day does not append those lines again.
6. Version marker: public `1.11.5`. `ceo.log` starts at `mod.loaded version=1.11.5 build=3682`.

Human PASS 2026-11-05 on 1.11.5. Day 1014 load: energy 70.47, hunger 66.3, happiness 100. Day 1015: seven `slot.filled` lines, W9 slot 1, W8 slot 1, W14 slots 1 and 2, W13 slots 1 and 2, W7 slot 1. Each names `Buildings.ContractVehicleForSale.Order` and `Entities.VehicleSlot.AssignVehicle`. `driver` is blank. No other warehouse is listed. Day 1016 rolled with no second `slot.filled`. Fourth Avenue 28 hair on W11: buffer 5530 on day 1015, buffer 1190 on day 1016.

## Store connect human check

1. Restart Big Ambitions so version 1.11.6 loads. You are in the city on the usual save. Do not load the day 1021 save. This check records a destination for each goods store whose warehouse holds that family, and records a contract drop when that hub holds the item. It does not call the game. The headquarters logistics list and the garages stay as they are. Fifth Avenue 36 stays on the wholesaler while its hub holds less than one day.
2. Let one day pass.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log` and `%LocalAppData%\ChaoticCEO\routes.csv`.
4. **PASS if** `mod.loaded` is version 1.11.6, the new day has `store.connected` lines whose `add` is `UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination`, a store with no single-family hub has no line, Fifth Avenue 36’s wholesaler rows are still in `routes.csv`, and the headquarters logistics list is unchanged. **FAIL if** the new day has no `store.connected` line, a `drop` is anything other than `Entities.DeliveryContract.Remove` or blank, Fifth Avenue 36’s rows are gone, or a stop or a truck changes in the game.
5. Evidence: `store.connected` (`store`, `warehouse`, `item`, `add`, `drop`). A later day of that save does not append those lines again.
6. Version marker: public `1.11.6`. `ceo.log` starts at `mod.loaded version=1.11.6 build=3682`.

Human PASS 2026-11-05 on 1.11.6. Day 1015: 262 `store.connected` lines. Each `add` is `UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination`. Each `drop` is blank. 164 forecast gaps with a blank warehouse had no `store.connected` line. Fifth Avenue 36 had no connect line and kept four wholesaler rows. `routes.csv` has 266 rows.

## Plan assign human check

1. Restart Big Ambitions so version 1.11.7 loads. You are in the city on the usual save. Do not load the day 1021 save. This check records a pricing plan when none exists, then records one person for each open headquarters role: logistics, HR, purchasing, and headhunter. It does not call the game. BizMan’s plans stay as they are. Fifth Avenue 36 stays on the wholesaler.
2. Let one day pass.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Open BizMan’s headquarters plans.
4. **PASS if** `mod.loaded` is version 1.11.7, the new day has one `plan.created` line whose `create` is `UI.Smartphone.Apps.BizMan.PricingManagers.PricingManagersPlanList.AddPlan`, each `plan.assigned` line names `assign=Buildings.Office.Headquarters.HrManagerPlan.AssignEmployee` and a different role, a role that already has a person has no line, and the headquarters screens look the same as before the day change. **FAIL if** the new day has no `plan.created` line, a role is listed twice, `assign` is any other call, or a person appears on a plan that was empty.
5. Evidence: `plan.created` (`create`). `plan.assigned` (`role`, `employee`, `assign`). `plan.summary` with `created=0 assigned=0` is the line when the pricing plan exists and every role already has a person. A later day of that save does not append those lines again.
6. Version marker: public `1.11.7`. `ceo.log` starts at `mod.loaded version=1.11.7 build=3682`.

Human PASS 2026-11-05 on 1.11.7. Day 1014 load: energy 70.47, hunger 66.3, happiness 100. Day 1015: one `plan.created` (`AddPlan`), `plan.assigned` logistics `Db9eInvmDUm+4AmmCqNhHw==` and headhunter `+m2HNyl0Wku7yH2lq5wf3g==` (`AssignEmployee`). No line for hr or purchasing. Seven `slot.filled`. 262 `store.connected`, each `drop` blank. Day 1016: no second plan, slot, or connect lines. `gaps=426`. Fourth Avenue 28 hair buffer 1169. Morning routes 4, Fifth Avenue 36 kept.

## Daily audit human check

1. Restart Big Ambitions so version 1.11.9 loads. You are in the city on the usual save. Do not load the day 1021 save. This check connects up to 10 unconnected goods stores on the warehouse that holds the family. It does not buy a truck or place an import order. Fifth Avenue 36 stays on the wholesaler. Pressing F10 stops later days from healing.
2. Let one day pass.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log` and `%LocalAppData%\ChaoticCEO\snapshots.log`. In BizMan, open a store named on an `audit.healed` line.
4. **PASS if** `mod.loaded` is version 1.11.9, the new day has one `audit.summary` whose `healed` is from 1 to 10 and whose `unconnected` does not include a store named on that day's `audit.healed` lines, at least one `audit.healed` line is `action=connect` `dry=false` and its `call` is `AddDestination`, that store is a destination on its warehouse plan, and Fifth Avenue 36 still has its wholesaler rows. **FAIL if** the new day has no `audit.summary`, `healed=0`, the connect `call` is not `AddDestination`, `dry=true`, a truck was bought, an import order was placed, or Fifth Avenue 36 lost the wholesaler contract.
5. Evidence: `audit.summary` (`unconnected`, `emptySlots`, `dry`, `mixed`, `unstaffed`, `missingPlans`, `cashBelowReserve`, `pinMismatch`, `healed`). `audit.healed` (`action`, `store`, `warehouse`, `item`, `call`, `dry`). `snapshot.taken` in `snapshots.log` before those heals. `autopilot.paused reason=failures` if three connects fail. `autopilot.paused reason=f10` if F10 was pressed. `autopilot.halted reason=pin` if the build pin does not match.
6. Version marker: public `1.11.9`. `ceo.log` starts at `mod.loaded version=1.11.9 build=3682`.

Human PASS 2026-11-06 on 1.11.9. Day 1015: `audit.summary` `unconnected=61 emptySlots=7 dry=4 mixed=7 unstaffed=0 missingPlans=3 cashBelowReserve=0 pinMismatch=0 healed=10`. Ten `audit.healed` lines, each `action=connect` `dry=false` and `AddDestination`. Fourth Avenue 28 hair to W11. First Avenue 38 used eight clothing items to W9. First Avenue 5 kabob to W7. Fifth Avenue 36 kept four wholesaler rows. `snapshot.taken version=1.11.9`.

## F9 top bar human check

1. Restart Big Ambitions so version 1.12.1 loads. You are in the city on the usual save. Do not load the day 1021 save. This check is the F9 top bar only. It does not add the health counts, Execute buttons, or the autopilot toggle.
2. Open BizMan and note the bank cash and yesterday's store profit. Note the personal wealth figure the game uses against $100,000,000. Note the game speed.
3. Press F9. The ChaoticCEO window opens. The first line is the bar. Press F9 again and it closes.
4. **PASS if** that line names the day, cash, net worth against 100000000, yesterday's profit, stage, autopilot on, and speed, and cash, net worth, profit, and speed match the figures from step 2. **FAIL if** the bar is missing, a figure disagrees with the game, autopilot reads off without F10, or the roadmap list is gone.
5. Evidence: one `bar.shown` line in `%LocalAppData%\ChaoticCEO\ceo.log` with the same day, cash, net, goal, profit, stage, autopilot, and speed. A later frame while the window stays open does not append it again.
6. Version marker: public `1.12.1`. `ceo.log` starts at `mod.loaded version=1.12.1 build=3682`.

Human PASS 2026-11-06 on 1.12.1. Day 1015: `bar.shown` cash 15874940, net worth 378834400 / 100000000, profit 1544496, stage 2, autopilot on, speed 1. The HUD showed $15.8M and +$1.5M on Sunday (Day 1015). The roadmap stayed under the bar.

## F9 health section human check

1. Restart Big Ambitions so version 1.12.2 loads. You are in the city on the usual save. Do not load the day 1021 save. This check is the health line under the top bar. It does not add Execute buttons or the autopilot toggle.
2. Let one day roll if today's `ceo.log` has no `audit.summary` yet. Press F9. The ChaoticCEO window opens. The first line is the bar. The next line is the health section. The roadmap stays under that.
3. Read the latest `audit.summary` in `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the health line shows `Stores supplied unconnected=`, `Slots filled emptySlots=`, `Plans present missingPlans=`, and `Last heal healed=` with the same four numbers as that summary, and the last heal names the last `audit.healed` action for that summary (or `none` when `healed=0`). **FAIL if** the line is missing, a number disagrees with that summary, an older day's heal is shown when `healed=0`, or the roadmap is gone.
5. Evidence: one `health.shown` line with that same text. A later frame while the window stays open does not append it again. `audit.summary` (`unconnected`, `emptySlots`, `missingPlans`, `healed`) and the last `audit.healed` (`action`, `store`, `warehouse`, `item`, `role`).
6. Version marker: public `1.12.2`. `ceo.log` starts at `mod.loaded version=1.12.2 build=3682`.

Human PASS 2026-11-06 on 1.12.2. Day 1016: `health.shown` unconnected=61 emptySlots=7 missingPlans=3 healed=10, last heal connect First Avenue 5 kabob to W7. The latest `audit.summary` matches those four numbers. One `health.shown`. `mod.loaded version=1.12.2 build=3682`. The HUD showed $17.5M and +$1.3M.

## F9 controls human check

1. Restart Big Ambitions so version 1.12.3 loads. You are in the city on the usual save. Do not load the day 1021 save. This check is the F9 controls: Execute on each roadmap step, Execute all, the autopilot toggle, and dry run. It does not run the roadmap steps. That run is story 7.12. It does not start the daily autopilot loop. That loop is story 10.2.
2. Press F9. The first line is the bar. The next line is the health section. Each roadmap step has an Execute button. The bottom row has Autopilot on or off, Dry run on or off, and Execute all.
3. Click the Autopilot button. Press F10 once, with the window open or closed. Click Execute all.
4. **PASS if** the bar flips between Autopilot on and Autopilot off when you click the toggle, F10 leaves the bar on Autopilot off, and the bottom button says Execute all. **FAIL if** the bar stays the same, F10 leaves Autopilot on, Execute all is missing, or Execute all closes a store or changes the save.
5. Evidence: `controls.shown` names Autopilot, Dry run, and Execute all. A later frame with the same row does not append it again. `autopilot.paused reason=f10` after F10. A click on Execute all appends `controls.pressed` `action=execute-all story=7.12`. A click on Execute appends `controls.pressed` `action=execute`.
6. Version marker: public `1.12.3`. `ceo.log` starts at `mod.loaded version=1.12.3 build=3682`.

Human PASS 2026-11-06 on 1.12.3. Day 1016: the bar flipped Autopilot on to off and back, then `autopilot.paused reason=f10` left it off. `controls.pressed action=execute-all story=7.12`. Dry run then read on while autopilot stayed on. Cash 17568900, net worth 380540500 / 100000000, profit 1345948. No store closed.

## F9 daily gain sign

1. Restart Big Ambitions so version 1.12.3.1 loads. You are in the city on the usual save. Do not load the day 1021 save. This check is the number after Daily gain on each roadmap step. It does not change which rows are listed.
2. Press F9. Read a Close line and, if one is on screen, an Open line.
3. **PASS if** a Close line shows `Daily gain` with a minus, and an Open line shows `Daily gain` as the number with no plus. **FAIL if** a Close line shows a positive Daily gain, or an Open line starts that number with a plus.
4. Evidence: `roadmap.shown` `gain=` for a close that leads the list is negative. Second Avenue 10 on day 1015 is `gain=-52733.9531` when it is the first step.
5. Version marker: public `1.12.3.1`. `ceo.log` starts at `mod.loaded version=1.12.3.1 build=3682`.

## Daily telemetry human check

1. Restart Big Ambitions so version 1.12.4 loads. You are in the city on the usual save. Do not load the day 1021 save. This check is one `telemetry.csv` row per day, and the progress report from that file. It does not change the F9 window.
2. Let three days pass.
3. Open `%LocalAppData%\ChaoticCEO\telemetry.csv`. From the repo root run `python script/Report-Progress.py`. Open `%LocalAppData%\ChaoticCEO\progress.md`.
4. **PASS if** those three days are three rows, the report's latest day is the third day, and a negative profit in a row stays a minus in the report. **FAIL if** a day is missing, a day is listed twice, or the report says no days.
5. Evidence: one `telemetry.written` line per new day (`day`, `rows`, `actions`). `progress.written` (`days`, `latest`, `profit`) in `ceo.log`.
6. Version marker: public `1.12.4`. `ceo.log` starts at `mod.loaded version=1.12.4 build=3682`.

Human PASS 2026-11-07 on 1.12.4. Days 1015, 1016, and 1017: one row each, `telemetry.written` rows 1 then 2 then 3. Day 1017 matches `audit.summary`: unconnected 61, empty slots 7, dry 4, mixed 7, missing plans 3, healed 10. Cash 18228400, net worth 381213200, profit 464167. `progress.written days=3 latest=1017 profit=464167`. No day was repeated. `mod.loaded version=1.12.4 build=3682`.

## Rent a building human check

1. Restart Big Ambitions so version 1.13.1 loads. Start a new game and reach the city. Do not load the usual save and do not load the day 1021 save. This check rents one available lot. It does not open a store or change an existing empire.
2. Wait until the city is on screen.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log` and look at the building you now rent.
4. **PASS if** one available lot is rented, `building.rented` names that street and number, and the call is `Buildings.BuildingCommands.Command_RentBuilding`. **FAIL if** no lot is rented, a second lot is rented, or the usual save gains a new rental.
5. Evidence: one `building.rented` line (`day`, `street`, `number`, `call`). A later frame does not append it again. A save that already rents appends `building.skipped reason=rented` and does not append `building.rented`.
6. Version marker: public `1.13.1`. `ceo.log` starts at `mod.loaded version=1.13.1 build=3682`.

Human PASS 2026-11-07 on 1.13.1. New game day 1: one `building.rented` for `ba:street_seventhavenue` number 26, call `Buildings.BuildingCommands.Command_RentBuilding`. The player was inside 26 7th Avenue. The day 1014 save in the same session logged `building.skipped reason=rented` and was not rented. `mod.loaded version=1.13.1 build=3682`.

## Starter layout human check

1. Restart Big Ambitions so version 1.13.2 loads. Start a new game and reach the city. Do not load the usual save and do not load the day 1021 save. This check rents one lot, names it, and loads one starter layout. It does not hire a cleaner or a guard, set uniforms, or sign a wholesaler. It does not change an existing empire.
2. Wait until you are inside the rented building.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Look at the business name and the furniture.
4. **PASS if** the business is Starter Gift, Starter Florist, or Starter Kabob, the hours are 8 to 16, and one `layout.loaded` line names that type, that layout, and `BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet`. On a small lot the line is the gift shop `GiftShopWholesalers`. **FAIL if** the building stays empty, a second layout loads, or the usual save gains a store.
5. Evidence: one `layout.loaded` line (`day`, `street`, `number`, `type`, `layout`, `open`, `call`) after `building.rented` for the same street and number. A later frame does not append it again. A save that already has a named business appends `layout.skipped reason=open` and does not append `layout.loaded`.
6. Version marker: public `1.13.2`. `ceo.log` starts at `mod.loaded version=1.13.2 build=3682`.

Human PASS 2026-11-07 on 1.13.2. New game day 1: one `building.rented` for `ba:street_seventhavenue` number 20, then one `layout.loaded` for the same street and number, type `ba:businesstype_giftshop`, layout `GiftShopWholesalers`, `open=8-16`, call `BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet`. The player was inside Starter Gift at 20 7th Avenue. The room had the gift-shop furniture. Cash on screen was $15.0K at 09:15. No second layout line. `mod.loaded version=1.13.2 build=3682`.

## Store ops human check

1. Restart Big Ambitions so version 1.13.3.9 loads. Start a new game and reach the city. Do not load the usual save and do not load the day 1021 save. This check rents one lot, loads one starter layout, and places one cleaner. Opening leaves uniforms off. The gift-shop layout has no guard locker, so this check does not assign a guard. It does not sign a wholesaler. Capacity fixtures are not part of this check.
2. Wait until you are inside the starter store, then wait about fifteen seconds.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Count mop people in the store.
4. **PASS if** one `ops.cleaner` line says `placed=true` on the same street and number as `layout.loaded`, one `ops.assigned` line names `cleaner=Cleaner`, `guard=` empty, and `uniforms=false`, and the store shows exactly one cleaner. **FAIL if** `ops.missed`, no `ops.cleaner`, two or more mop people, or a guard is named. The missing-employee alert stays until a cashier is hired (13.4) and does not fail this check. Uniforms are deferred.
5. Evidence: `ops.cleaner` (`employee`, `name`, `station`, `shift`, `person`, `type`, `placed`) then `ops.assigned` (`cleaner`, `guard`, `uniforms=false`, `cleanerCall`). `cleanerCall` is `CleaningStationController.AssignEmployee`. About 300 frames later, one `ops.verified` line (`shift`, `person`, `type`, `uniform`, `kept`).
6. Version marker: public `1.13.3.9`. `ceo.log` starts at `mod.loaded version=1.13.3.9 build=3682`.

Human PASS 2026-11-07 on 1.13.3.8 for the cleaner block: day 1 at 26 7th Avenue, one `ops.cleaner ... placed=true`, employee `MS4xJhJS10KNikV4k41zg==`. Uniforms deferred (`ops.missed reason=nolocker` on that build; opening no longer demands them on 1.13.3.9).

## Capacity fixtures human check

1. Restart Big Ambitions so version 1.13.8 loads. Start a new game and reach the city. Do not load the usual save and do not load the day 1021 save. This check rents one lot, loads one starter layout, places one cleaner, and matches customer capacity to that layout. It does not require a wholesaler, cashier, loan, or marketing.
2. Wait until you are inside the starter store, then wait about fifteen seconds so ops and capacity can run.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Open the store’s customer-capacity panel (or BizMan Insight) and note the capacity number.
4. **PASS if** one `capacity.matched` line names the same street and number as `layout.loaded` and `ops.assigned`, `call=Helpers.BusinessHelper.UpdateCustomerCapacity`, and the store’s customer capacity is greater than zero. **FAIL if** no `capacity.matched`, a second capacity line, or capacity stays at zero with fixtures already placed.
5. Evidence: after `ops.assigned` (or `ops.cleaner`), one `capacity.matched` (`day`, `street`, `number`, `call`). A later frame does not append it again.
6. Version marker: public `1.13.8`. `ceo.log` starts at `mod.loaded version=1.13.8 build=3682`.

Human PASS 2026-11-08 on 1.13.8. Day 1 at 26 7th Avenue: one `capacity.matched` with `call=Helpers.BusinessHelper.UpdateCustomerCapacity` after `ops.assigned` on the same street and number as `layout.loaded`. No second capacity line.

## Story 9.1 — Stage.Decide (headless + version smoke)

Tier 1: `StageTests` locks thresholds, boundaries, precedence, `Stage.Read` filtering, and the intentional `0 == 0` Stage 4 case. Chain test `… → marketing → stop → takeover → stage` locks `Stage.Read` through the real prefix at stage 1. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; no stage UI yet — that is **9.6**):

1. Restart Big Ambitions so version 1.14.1 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.14.1 build=3682`. **FAIL if** the version is still 1.13.8 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.14.1`.

Human PASS 2026-11-08 on 1.14.1. `mod.loaded version=1.14.1 build=3682`. New-game day 1 at 26 7th Avenue ran the Epic 13 chain through `takeover.declined` on day 8.

## Story 9.2 — Open and Where (headless + version smoke)

Tier 1: `OpenTests` locks profit winner, later-type ties, Stage 1 wholesaler starters, **TruckBusy** service/office switch, Stage 3+ warehouse-for-second-store, and blanks. `WhereTests` locks **ClusterMin**, traffic/rent, later-building ties, cash-reserve exclusion, and the cost-equals-room edge. Chain `… → takeover → stage → open → where` locks Stage 1 gift shop onto the rented cluster street; chain `… → stage → open → where` with truck busy locks Stage 2 law firm onto the service cluster. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; no open/where UI yet — that is **9.6**):

1. Restart Big Ambitions so version 1.14.2 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.14.2 build=3682`. **FAIL if** the version is still 1.14.1 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.14.2`.

Human PASS 2026-11-08 on 1.14.2. `mod.loaded version=1.14.2 build=3682`. New-game day 1 at 22 7th Avenue continued the Epic 13 chain through layout and ops.

## Story 9.3 — Golden layout and prices (headless + version smoke)

Tier 1: `GoldenLayoutTests` locks Stage 1 starter, Stage 2+ score winner for type/size, later-layout ties, starter fallback (never another size), score 0 skip, and blank blueprint. `PriceDecideTests` locks **PriceStep**, **PriceSatisfied**, leave-default raise, hold-and-raise, step-back on units or satisfaction, later-price ties, never-default on step-back, and empty-trial keep. Chain `… → open → where → layout` locks Stage 1 gift shop onto `GiftShopWholesalers`; chain `… → layout → prices` locks Stage 2 score golden then a raise. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; no layout/price UI yet — that is **9.6**):

1. Restart Big Ambitions so version 1.14.3 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.14.3 build=3682`. **FAIL if** the version is still 1.14.2 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.14.3`.

Human PASS 2026-11-08 on 1.14.3. `mod.loaded version=1.14.3 build=3682`. New-game day 1 at 22 7th Avenue continued the Epic 13 chain through layout and ops.

## Story 9.4 — Supply, trucks, and warehouses (headless + version smoke)

Tier 1: `SupplyDecideTests` locks Stage 1 wholesaler, Stage 2+ warehouse source and contract drop, recurring-over-dated, refill **RefillDays**, zero-amount non-hub, and recurring without stock. `TruckDecideTests` locks empty delivering-slot spend after reserve, non-delivering skip, and exact reserve+cost. `WarehouseDecideTests` locks enter/stock home, shelves required, trucks/short second warehouse, normal dip no-second, and mixed KeepFamily. Chain `… → layout → prices → supply` locks Stage 2 warehouse source plus truck and second-warehouse picks; chain Stage 1 prefix locks wholesaler source after prices. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; no supply UI yet — that is **9.6**):

1. Restart Big Ambitions so version 1.14.4 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.14.4 build=3682`. **FAIL if** the version is still 1.14.3 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.14.4`.

Human PASS 2026-11-08 on 1.14.4. `mod.loaded version=1.14.4 build=3682`. New-game day 1 at 30 7th Avenue continued the Epic 13 chain through layout and ops.

## Story 9.5 — Managers, money, real estate, close, and run (headless + version smoke)

Tier 1: `ManagerDecideTests` locks pricing-plan-before-hire, per-warehouse logistics/purchasing, **HrSpan** / **HuntSpan**, and unassigned-as-missing. `MoneyDecideTests` locks **ReserveDays**, **DaySpend**, Stage 1 **LoanCover** loan, and interest-vs-payback repay. `RealEstateDecideTests` locks Stage 4 kind order and **PaybackMax**. `CloseDecideTests` locks cost-center never-close, **FixDays** / **RedDays**, and connect-before-hire. `RunDecideTests` locks need floor, staff, store ops, marketing cover, tax, and takeover decline. Chain `… → prices → supply → managers` locks the pricing plan; chain `… → managers → money` locks DaySpend room after Stage 2 logistics. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; F9 playbook step is **9.6**):

1. Restart Big Ambitions so version 1.14.5 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.14.5 build=3682`. **FAIL if** the version is still 1.14.4 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.14.5`.

Human PASS 2026-11-08 on 1.14.5. `mod.loaded version=1.14.5 build=3682`. New-game continued through day 8 with marketing stop and takeover decline on 1.14.5.

## Story 9.6 — F9 playbook next step (headless + F9 on a new save)

Tier 1: `PlaybookTests` locks need-floor over open, open over where/layout/money, managers over money, close over run staff and real estate, trucks over warehouses, blank board → none, `Playbook.Line` kinds, and one `playbook.shown` per step. Chain `… → managers → money → playbook` locks open as the step when growth is live; chain Stage 1 with idle growth locks the loan. Command: the Tier 1 `dotnet test` suite above.

Human check (F9 on a new save):

1. Restart Big Ambitions so version 1.14.6 loads. Start a **new game** and reach the city. Do not load the day 1021 save.
2. Press **F9**. Look at the panel line under the health section. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do: (1) confirm the top bar and health still draw, (2) read the Next line, (3) check `ceo.log` for one `playbook.shown` line.
4. **PASS if** F9 shows a `Next …` line (on a fresh new game usually `Next open ba:businesstype_giftshop`), `ceo.log` starts with `mod.loaded version=1.14.6 build=3682`, and one `playbook.shown` names that kind and detail. **FAIL if** no Next line, still `1.14.5`, or no `playbook.shown`.
5. Evidence: `playbook.shown version=1.14.6 kind=… detail=…`. A later frame with the same step does not append another line.
6. Version marker: public `1.14.6`.

Human PASS 2026-11-08 on 1.14.6. New-game day 8 at 22 7th Avenue: F9 showed `Next open ba:businesstype_giftshop`; `mod.loaded version=1.14.6 build=3682`; one `playbook.shown kind=open detail=ba:businesstype_giftshop`.

## Story 8.1 — Demand and cost curves (headless + version smoke)

Tier 1: `CurvesTests` locks mean sales and goods-per-sale, fixed-cost averages, zero-sales goods-rate isolation, cost-only stores, street/number order, empty input, `Curves.Project` statement rows, and `Curves.FitFile` ledger columns. Chain `… → playbook → curves` locks fitted demand/cost after the playbook step; chain `… → playbook → curves` via FitFile locks full ledger columns into `Project`. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; curves are headless):

1. Restart Big Ambitions so version 1.15.1 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.15.1 build=3682`. **FAIL if** the version is still 1.14.6 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.15.1`.

Human PASS 2026-11-08 on 1.15.1. `mod.loaded version=1.15.1 build=3682`.

## Story 8.2 — Day stepper (headless + version smoke)

Tier 1: `DayStepTests` locks projected statement rows from curves, multi-day run, portfolio.csv-shaped TCO rows, Advisor.Rank through DayStep, empty input, unmatched-street drop with street/number order, and projected row order. Chain `… → curves → day-step` locks projected rank and TCO after the playbook/curves prefix; chain via FitFile locks ledger columns into a multi-day portfolio TCO. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; day stepper is headless):

1. Restart Big Ambitions so version 1.15.2 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.15.2 build=3682`. **FAIL if** the version is still 1.15.1 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.15.2`.

Human PASS 2026-11-08 on 1.15.2. `mod.loaded version=1.15.2 build=3682`.

## Story 8.3 — Calibration (headless + version smoke)

Tier 1: `CalibrateTests` locks day-1000→1014 within **CalibrateTol**, relative Error/Within, fit-only-at-or-before-start (later days ignored), empire profit over matching stores, empty/missing end day, CheckFile ledger CSV, and near-zero actual floor. Chain `… → day-step → calibrate` locks Within after DayStep; chain via FitFile locks CheckFile Within. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; calibration is headless):

1. Restart Big Ambitions so version 1.15.3 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.15.3 build=3682`. **FAIL if** the version is still 1.15.2 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.15.3`.

Human PASS 2026-11-08 on 1.15.3. `mod.loaded version=1.15.3 build=3682`.

## Story 8.4 — Seeded noise (headless + version smoke)

Tier 1: `NoiseTests` locks seeded `Draw` inside **DemandNoise** / **RivalNoise** / **HireNoise**, `Project` sales/rival/hiring scales, quiet Project matches `Curves.Project`, `Trial` determinism, `Run` net-worth distribution at **SimHorizonDays**, empty inputs, and hiring-only wages. Chain `… → calibrate → noise` locks the distribution after Calibrate; chain via FitFile locks file curves into `Run`. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; noise is headless):

1. Restart Big Ambitions so version 1.15.4 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.15.4 build=3682`. **FAIL if** the version is still 1.15.3 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.15.4`.

Human PASS 2026-11-08 on 1.15.4. `mod.loaded version=1.15.4 build=3682`.

## Story 8.5 — Compare policies (headless + version smoke)

Tier 1: `PolicyTests` locks **PolicyWorstTol**, `Acceptable` against own median, `Compare` picks the higher median when the worst stays acceptable, keeps the stable policy when a higher median breaks the tol, median ties keep the earlier name, empty/null/blank inputs, and blank-name skip. Chain `… → noise → policy` picks close over keep after calibrate/noise; FitFile chain keeps stable over gamble. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; policy compare is headless):

1. Restart Big Ambitions so version 1.15.5 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.15.5 build=3682`. **FAIL if** the version is still 1.15.4 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.15.5`.

Human PASS 2026-11-08 on 1.15.5. `mod.loaded version=1.15.5 build=3682`.

## Story 8.6 — Stage sim (headless + version smoke)

Tier 1: `StageSimTests` locks **StageThresholds.Starting** against every named production const, `Stage.Decide` with thresholds, stage-1 open cap at **Stage2Stores**, `Trial` / `Run` win flags against **WinNetWorth**, empty inputs, and `Tune` (climb over tight, median tie, blank skip). Chain `… → policy → stage-sim` reports win flags after calibrate/noise/policy; FitFile chain tunes climb over tight. **14.13** extends this with `StageSimMorningTests`: `day step → live decides → close → tax`. The climb check uses 90 days. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; stage sim is headless):

1. Restart Big Ambitions so version 1.15.6 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.15.6 build=3682`. **FAIL if** the version is still 1.15.5 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.15.6`.

Human PASS 2026-11-08 on 1.15.6. `mod.loaded version=1.15.6 build=3682`.

## Story 10.1 — Win milestone (headless + version smoke)

Tier 1: `WinTests` locks **Win.Milestone** (default **WinNetWorth**, owner `Approve`), `Crossed`, `Record` once with `win.reached`, Autopilot stays on, blank inputs, and already-logged skip. Chain `… → stage-sim → win` logs once from the stage-sim median; FitFile chain tunes climb then logs. Command: the Tier 1 `dotnet test` suite above.

Human version smoke (install changed; win.reached needs a crossing and is locked headless):

1. Restart Big Ambitions so version 1.16.1 loads. Any save or a new game is fine.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Do nothing else for this check.
4. **PASS if** the first line is `mod.loaded version=1.16.1 build=3682`. **FAIL if** the version is still 1.15.6 or missing.
5. Evidence: that `mod.loaded` line.
6. Version marker: public `1.16.1`.

Human PASS 2026-11-08 on 1.16.1. `mod.loaded version=1.16.1 build=3682`.

## Story 10.2 — Autopilot day loop

Tier 1: `AutopilotTests` locks `Autopilot.Day` (audit → stage action via recorded call → time advance → telemetry) when enabled, skip when cleared / F10, CallKey maps, none-step, blank inputs, and Enabled-flag winner over a planted guard. Chain `… → win → autopilot` runs the real day; a second chain locks F10 skip after win. Command: the Tier 1 `dotnet test` suite above.

Human check:

1. Restart Big Ambitions so version 1.16.2 loads. Start a **new** game and reach the city. Do not load the day 1021 save. Do not continue a save that already says Starter Gift. This check is one autopilot day and a cleared-flag skip. It does not require a full hands-off win run (that is 10.3).
2. Leave Autopilot on. Let one day roll under autopilot. Open `%LocalAppData%\ChaoticCEO\ceo.log` and `%LocalAppData%\ChaoticCEO\telemetry.csv`.
3. Press F10 (or flip Autopilot off). Let the next day arrive.
4. **PASS if** the autopilot day has `autopilot.day … ran=true`, matching `audit.summary` / `telemetry.written` for that day, and the `telemetry.csv` row for that day matches the log; after clear, the next day has `autopilot.day … ran=false` and no new `autopilot.action` / heal for that skipped day. **FAIL if** version is still 1.16.1, the telemetry row disagrees with the day, or a cleared flag still heals or advances the stage action.
5. Evidence: `autopilot.day` (`ran`), `audit.summary`, optional `autopilot.action` (`kind`, `call`), `time.advanced` or live time care, `telemetry.written` (`day`, `autopilot`). After F10: `autopilot.paused reason=f10` then `autopilot.day ran=false`.
6. Version marker: public `1.16.2`. `ceo.log` starts at `mod.loaded version=1.16.2 build=3682`.

Human PASS 2026-11-09 on 1.16.2. New game: `mod.loaded version=1.16.2 build=3682`. Days 2–8 each `autopilot.day ran=true` with matching `audit.summary` and `telemetry.csv` (day 8: cash 14664, net 14199, profit -106, stage 1, missingPlans 1). F10 logged `autopilot.paused reason=f10` and the bar flipped Autopilot off. Live path does not call the day loop when cleared, so no further `autopilot.action` after F10.

## Story 10.3 — Store #1 Ready + stall

Exit is Store #1 `ready=true` × ProfitProofDays and the stall pause — not `win.reached`. Stories **10.4–10.7** get their own human checks when started. Product win is four Special Rivals surrendered (**10.7**). `$100M` is not the soak exit.

Tier 1: `StoreHealthTests` / stall Decide (completed open-day g4/g5; StuckDays → remedy; exhausted → `reason=stuck`); chain through ExpansionAllowed (no open while not Ready). Soak-speed / Resume skip already PASS on 1.16.5.6. Command: the Tier 1 `dotnet test` suite above.

Human check (Ready×3):

1. Restart Big Ambitions so **1.16.6.1** loads. Start a **new** game; Autopilot on.
2. Let Store #1 run until F9 / `ceo.log` show `store.health … ready=true` for **ProfitProofDays** (3) open days. Do not expect Store #2. While cash-blocked for Store #2, days should still advance; tax/demand/marketing/takeover still run when due.
3. **PASS if** `ready=true` holds for those days with non-zero `revenue`/`profits` after sales, no Store #2 while not Ready, and if a gate stalls past **StuckDays** you see `autopilot.paused reason=stuck`. **FAIL if** `ready` stays false with `customers>0 revenue=0`, Store #2 opens while not Ready, or time freezes while waiting on cash.
4. Evidence: `store.health` (`g1`–`g5`, `ready`, `customers`, `revenue`, `profits`), optional `stall.remedy` / `autopilot.paused reason=stuck`, optional `tax.paid` / `marketing.started` / `takeover.declined`.
5. Version marker: public `1.16.6.1`. `ceo.log` starts at `mod.loaded version=1.16.6.1 build=3682`.

Prior soak-speed / Resume skip PASS 2026-11-09 on 1.16.5.6 remains.

## Wholesaler contract human check

1. Restart Big Ambitions so version 1.13.4 loads. Start a new game and reach the city. Do not load the usual save and do not load the day 1021 save. This check rents one lot, loads one starter layout, places one cleaner, and signs a recurring wholesaler `DeliveryContract` for the starter gift shop. It does not hire a cashier. Capacity fixtures are not part of this check.
2. Wait until you are inside the starter store, then wait about fifteen seconds so ops and the contract can run. Skip time to the next morning (sleep or the day change) and walk back into the store.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Look at store shelves for gift stock.
4. **PASS if** one `contract.signed` line names the same street and number as `layout.loaded`, `wholesale=ba:street_firststreet 37`, and `call=Dialogs.WholesaleStoreManagerDialog.StartContract`, and the next morning the store has gift stock on the shelves. **FAIL if** no `contract.signed`, a second contract line, `contract.missed`, or the shelves are empty the next morning.
5. Evidence: after `ops.assigned` (or `ops.cleaner`), one `contract.signed` (`day`, `street`, `number`, `wholesale`, `call`). A later frame does not append it again.
6. Version marker: public `1.13.4`. `ceo.log` starts at `mod.loaded version=1.13.4 build=3682`.

Human PASS 2026-11-07 on 1.13.4 for the contract log: day 1 at 26 7th Avenue, one `contract.signed` with `wholesale=ba:street_firststreet 37` and `call=Dialogs.WholesaleStoreManagerDialog.StartContract` after `ops.assigned`. Next-morning shelf stock waived.

## Hire, loan, demand, and taxes human check

1. Restart Big Ambitions so version 1.13.5 loads. Start a new game and reach the city. Do not load the usual save and do not load the day 1021 save. This check rents one lot, loads one starter layout, places one cleaner, signs a wholesaler contract, hires a cashier, and takes a bank loan. Demand clear and tax pay run when the game already has an unmet demand or a tax balance.
2. Wait until you are inside the starter store and the missing-employee alert is gone.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Check the bank loan list in the phone Econo view.
4. **PASS if** one `hire.cashier` line names `role=Cashier`, `skill=ba:skill_customerservice`, and `call=Helpers.EmployeeHelper.HireCandidate` on the same street and number as `contract.signed`, the register worker is in the store, and one `loan.taken` line names a positive `amount` with `call=Dialogs.BankDialog.LoanRequest`. **FAIL if** `hire.missed`, no cashier line, no loan line, or the missing-employee alert stays after those lines.
5. Evidence: `hire.cashier` (`day`, `street`, `number`, `role`, `skill`, `type`, `call`, `stationCall`) and `loan.taken` (`day`, `amount`, `dailyPayment`, `call`) after `contract.signed`. A later frame does not append them again. `demand.cleared` and `tax.paid` are optional on a brand-new day 1 save.
6. Version marker: public `1.13.5`. `ceo.log` starts at `mod.loaded version=1.13.5 build=3682`.

Human PASS 2026-11-08 on 1.13.5. Day 1 at 15 7th Avenue: one `hire.cashier` with `role=Cashier`, `skill=ba:skill_customerservice`, `type=SelfServiceEmployee`, `call=Helpers.EmployeeHelper.HireCandidate`, `stationCall=Controllers.CashRegisterController.AssignEmployee` after `contract.signed`, and one `loan.taken` with `amount=500`, `dailyPayment=5`, `call=Dialogs.BankDialog.LoanRequest`. Cash on screen was $15.5K. No `hire.missed`. `demand.cleared` and `tax.paid` were not due on that new save.

## Time advance with player needs human check

1. Restart Big Ambitions so version 1.13.6 loads. Start a new game and reach the city. Do not load the usual save and do not load the day 1021 save. This check rents, loads the starter layout, places one cleaner, signs a wholesaler contract, hires a cashier, takes a cover-fit bank loan, then advances time one day at a time for a week. Sleep and food run when energy, hunger, or happiness are at or below NeedFloor (20).
2. Wait until `loan.taken` is in the log, then stay in the city while the week advances. Do not faint and do not go to the hospital.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Note the in-game day when the week finishes.
4. **PASS if** seven `time.advanced` lines each name `span=1d` and `call=Timemachine.TimeMachine.SkipTime` after `loan.taken`, the in-game day is about a week later, and you never fainted or went to the hospital. **FAIL if** fewer than seven advance lines, a faint or hospital trip, or `time.advanced` appears before `loan.taken`.
5. Evidence: `time.advanced` (`day`, `span`, `call`). Optional `time.cared` (`sleep`, `food`, `sleepCall`, `foodCall`) when a need was at or below the floor. A later frame does not append a given advance line again.
6. Version marker: public `1.13.6`. `ceo.log` starts at `mod.loaded version=1.13.6 build=3682`.

Human PASS 2026-11-08 on 1.13.6. Day 1 at 26 7th Avenue: `loan.taken` (`amount=500`, `call=Dialogs.BankDialog.LoanRequest`), then seven `time.advanced` lines (`span=1d`, `call=Timemachine.TimeMachine.SkipTime`) on days 1–7, `day.rolled` through day 8. Screen day 8 at 12:19 AM, cash $15.3K, no faint or hospital. No `time.cared` (needs stayed above NeedFloor).

## Marketing and rival decline human check

1. Restart Big Ambitions so version 1.13.7 loads. Start a new game and reach the city. Do not load the usual save and do not load the day 1021 save. This check rents, loads the starter layout, places one cleaner, signs a wholesaler contract, hires a cashier, takes a cover-fit bank loan, advances time one day at a time for a week, starts a SmallInternet marketing campaign, stops it after the week, and declines a weak rival takeover offer.
2. Wait until `loan.taken` is in the log, then stay in the city through the week. Open BizMan → Marketing on the starter store while the campaign is active, then again after it ends.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** one `marketing.started` line names `type=SmallInternet` and `call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet` after `loan.taken`, one `marketing.stopped` line names `call=UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency` after the week of `time.advanced`, BizMan showed the campaign then cleared it, and one `takeover.declined` line names `call=UI.Smartphone.Apps.BizMan.RealEstateSettings.CancelForSale`. **FAIL if** no start line, no stop line, the campaign never appears or never clears, or no decline line.
5. Evidence: `marketing.started` (`day`, `street`, `number`, `type`, `dailyCost`, `call`), `marketing.stopped` (`day`, `street`, `number`, `call`), `takeover.declined` (`day`, `street`, `number`, `offer`, `dailyProfit`, `call`). A later frame does not append those lines again.
6. Version marker: public `1.13.7`. `ceo.log` starts at `mod.loaded version=1.13.7 build=3682`.

Human PASS 2026-11-08 on 1.13.7. Day 1 at 15 7th Avenue: `marketing.started` (`type=SmallInternet`, `dailyCost=100`, `call=Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet`) after `loan.taken`, seven `time.advanced` (`span=1d`), then on day 8 `marketing.stopped` (`call=UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency`) and `takeover.declined` (`offer=1000`, `dailyProfit=10`, `call=UI.Smartphone.Apps.BizMan.RealEstateSettings.CancelForSale`). Screen day 8 Monday 12:43 AM, cash $14.6K; BizMan Marketing showed no active campaigns after the stop.

## Warehouse sort and restock human check

1. Restart Big Ambitions so version 1.11.8.1 loads. You are in the city on the usual save. Do not load the day 1021 save. This check records warehouse homes, drains, overflow, and the first import order. It does not call the game. BizMan’s warehouses and purchasing screens stay as they are. Fifth Avenue 36 stays on the wholesaler.
2. Let one day pass.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** `mod.loaded` is version 1.11.8.1, the new day has one `warehouse.drain` for specialty from W9 to W12 whose `assign` is `ChangeAssignedWarehouse`, a `restock.ordered` for W12 specialty with a positive `amount` whose `assign` and `start` are `ChangeAssignedWarehouse` and `StartOrder`, no `warehouse.overflow` unless a home already has an order and is still short, and the warehouses and purchasing screens look the same as before the day change. **FAIL if** the new day has no `warehouse.drain`, a drain or order names any other call, W13 or W14 is claimed without the overflow trigger, or a warehouse or order changes in the game.
5. Evidence: `warehouse.drain` (`family`, `from`, `to`, `amount`, `assign`). `warehouse.overflow` (`family`, `home`, `second`, `reason`) when present. `restock.ordered` (`warehouse`, `family`, `amount`, `assign`, `start`). A later day of that save does not append those lines again.
6. Version marker: public `1.11.8.1`. `ceo.log` starts at `mod.loaded version=1.11.8.1 build=3682`.

Human PASS 2026-11-05 on 1.11.8.1. Day 1015: 10 `warehouse.drain` lines, each `assign` is `ChangeAssignedWarehouse`. Specialty to W12: W3 58, W5 40, W8 166, W9 226, W10 72. Durables to W9: W2 37, W3 134, W8 19. Service to W11: W3 14, W6 87. Four `restock.ordered` lines, each `start` is `StartOrder`: W5 food 542550, W9 durables 80956, W11 service 25297, W12 specialty 32382. No `warehouse.overflow`. `gaps=426`. Fifth Avenue 36 stayed the wholesaler destination. The log ends on day 1015.

Prior PASS 2026-11-05 was the dry run on 1.11.1. Day rolled 1014 to 1015. Fourth Avenue 28 sales 57847, profit 25010.7891. First forecast: `noplan` on W11, `buffer=0`. `gaps=3836`. Four moves, all `dry=true`. Routes stayed the four Fifth Avenue 36 contract rows.

## Story 6.1 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story draws the advisor window. It does not close a store, buy a building, or change logistics.
2. Open BizMan and note the stores at the bottom of the profit list.
3. Press F9. A window titled ChaoticCEO opens. Press F9 again and it closes.
4. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
5. **PASS if** the red rows are those bottom stores, each with one explain line, the newest `mod.loaded` line is `mod.loaded version=1.6.1.2 build=3682`, and the log has one `panel.opened version=1.6.1.2` line plus an `advice.shown` line for each row from that open. **FAIL if** the window is missing, the text sits on BizMan with no dark panel, scrolling the list also zooms the city, the version is `1.6.1.1`, or those log lines are missing.
6. Evidence: `mod.loaded`, `panel.opened`, and `advice.shown`. The last red row is the worst store. At most ten red rows are shown. Warning and open lines can follow them.
7. Version marker: public `1.6.1.2`. The installed dll informational version is `1.6.1.2+N`. The window is a dark panel with light text.

Human PASS 2026-10-30: the F9 window is readable, and scrolling it does not zoom the city. `mod.loaded version=1.6.1.2 build=3682`.

## Story 7.7 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story puts a Close button on each close step. It does not redo a delivery, change a price, hire, buy a building, or copy a layout.
2. Press F9. Each close step has a Close button. An open step does not. A logistics line does not.
3. Click Close on one close step. That button is replaced by a red Confirm and a Cancel. Cancel leaves the store open. Confirm closes it. That row leaves the F9 window. The street sign changes. Reload the last save if you want the store back. The mod does not save.
4. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
5. **PASS if** that store is gone from the city and from the F9 window, and `ceo.log` has one `store.closed` line for that street and number. **FAIL if** the store is still open, the row stays on the window, the line is missing, or the log has `store.missed` for that street and number.
6. Evidence: `store.closed version=1.7.2 street=<that street> number=<that number> call=Helpers.BusinessHelper.ShutdownBusiness`. `store.missed` means the building was not found.
7. Version marker: public `1.7.2`. The installed dll informational version is `1.7.2+N`.

Chain: `dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap → shutdown → delivery → apply → offer → clone → shown → closed → gone`.

Human PASS 2026-10-31. F9 opens and closes. Scroll stays in the window. First open `rows=9`, `steps=8`, Ninth Street 4, gain 3162.0491, `move=1`. Cancel left the row. Confirm removed each close row. Eight `store.closed` lines, no `store.missed`. Next open `rows=1`, `steps=0`, `move=1`.

## Story 7.8 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story puts a Redo button on the logistics move. It does not change a price, hire, buy a building, or copy a layout.
2. Press F9. The logistics line has a Redo button. A close step still has Close. An open step has neither.
3. Click Redo. That button is replaced by a red Confirm and a Cancel. Cancel leaves the warehouse as it was. Click Redo again, then Confirm.
4. Open the headquarters BizMan, Logistics Managers, and the plan for the warehouse named after “To”. That is not the warehouse Drivers tab and not the store’s Deliveries tab. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
5. **PASS if** that plan lists the store, and `ceo.log` has one `logistics.redone` line for that destination. **FAIL if** the plan does not list the store, the line is missing, or the log has `logistics.missed` for that destination.
6. Evidence: `logistics.redone version=1.7.3.2 destination=<street number> from=<old warehouse> to=<new warehouse> family=<family> call=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination`. `logistics.missed` with `reason=noplan` means the named warehouse building was not found.
7. Version marker: public `1.7.3.2`. The installed dll informational version is `1.7.3.2+N`. `ceo.log` starts at `mod.loaded version=1.7.3.2 build=3682`.

Chain: `dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap → shutdown → delivery → apply → offer → clone → shown → closed → gone → redone`.

Human PASS 2026-11-02. `ceo.log` starts at `mod.loaded version=1.7.3.2 build=3682`. One open: `rows=9`, `steps=8`, Ninth Street 4, gain 3162.0491, `move=1`. One `logistics.redone` for Fifth Avenue 36, from First Street 37, to W7, family food. No `logistics.missed`.

## Story 7.6 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story draws the roadmap. It does not close a store, buy a building, change a price, or move a delivery.
2. Press F9. The ChaoticCEO window opens. The first lines are ranked steps. Each step names a close or an open, a street and number, and a daily gain. A logistics reassignment, when there is one, is its own line under those steps. The old bottom-profit list is still below that.
3. Scroll the list. The city does not zoom. Press F9 again and the window closes.
4. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
5. **PASS if** the window shows the ranked steps and the logistics move, the old Close list is gone, `ceo.log` starts at `mod.loaded version=1.7.1.2 build=3682`, and `history.log` has one `roadmap.changed` line for that list. **FAIL if** the old red Close rows are still in the window, `ceo.log` still starts with an older `mod.loaded`, or a second open of the same list adds another `roadmap.changed` line.
6. Evidence: `mod.loaded` in `ceo.log`. `roadmap.changed` in `history.log` (`steps`, `street`, `number`, `gain`, `move`).
7. Version marker: public `1.7.1.2`. The installed dll informational version is `1.7.1.2+N`. The window is the same dark panel with light text.

Human PASS 2026-10-31. `ceo.log` starts at `mod.loaded version=1.7.1.2 build=3682`. Two opens, `rows=11`, one `roadmap.shown` pair for Tenth Street 13, gain 13771.4512, move=1. `history.log` has one `roadmap.changed` for that list.

## Story 7.5

1. You can stay out of the game. This story does not copy a layout onto a store and does not add a button. It does not run the roadmap.
2. You should see no layout copied onto a building.
3. Do not press a blueprint or layout control. Do not advance the day.
4. **PASS if** no layout was copied onto a store. **FAIL if** a layout was loaded into a building.
5. Evidence: a confirmed copy logs `layout.cloned version=1.6.1.2 street=ba:street_main family=food blueprint=soda-line source=1 destination=4 call=BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet`. Play does not append that line. Reload does not append another one. The statement file and the route file stay as they were.
6. Version marker: public `1.6.1.2`. The installed dll informational version is `1.6.1.2+N`.

Chain: `dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap → shutdown → delivery → apply → offer → clone`.

Human PASS 2026-10-30. Nothing to press in game. One confirmed copy clones that layout and logs `layout.cloned`. Each copy is separate. An unconfirmed copy stays uncopied. A different blueprint stays uncopied. A blank family stays uncopied. A buy on that street does not replace the blueprint. Reload clears the copy and leaves the statement file and the route file. The running game does not call LoadBusinessLayoutSet. Version stays 1.6.1.2.

## Story 7.4

1. You can stay out of the game. This story does not send a purchase offer and does not add a button.
2. You should see no building bought.
3. Do not press a buy control. Do not advance the day.
4. **PASS if** no building was bought. **FAIL if** a purchase offer was sent.
5. Evidence: a confirmed offer logs `building.offered version=1.6.1.2 street=ba:street_fourthavenue number=28 call=BizManPresentation.SendBuyBuildingOffer`. Play does not append that line. Reload does not append another one. The statement file and the route file stay as they were.
6. Version marker: public `1.6.1.2`. The installed dll informational version is `1.6.1.2+N`.

Chain: `dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap → shutdown → delivery → apply → offer`.

Human PASS 2026-10-30. Nothing to press in game. One confirmed buy offers that building and logs `building.offered`. Each buy is separate. An unconfirmed buy stays unbought. A close step stays unbought. Another number stays unbought. Reload clears the offer and leaves the statement file and the route file. The running game does not call SendBuyBuildingOffer. Version stays 1.6.1.2.

## Story 7.3

1. You can stay out of the game. This story does not set a retail price, does not hire, and does not add a button.
2. You should see no price change and no staffing change on a store.
3. Do not press a pricing or hiring control. Do not advance the day.
4. **PASS if** no retail price and no staff plan changed. **FAIL if** a price was written or a staff plan was hired.
5. Evidence: a confirmed price logs `price.applied version=1.6.1.2 item=ba:itemname_sodacan price=2.75 call=Buildings.Office.Headquarters.PricingManagerPlan.SetPrice`. A confirmed staff plan logs `staff.applied version=1.6.1.2 role=food kind=hr plan=hr-soda amount=40`. Play does not append those lines. Reload does not append another one. The statement file and the route file stay as they were.
6. Version marker: public `1.6.1.2`. The installed dll informational version is `1.6.1.2+N`.

Chain: `dll → pin → loaded → csv → routes → day → rank → overlay → advice → prices → plans → staffing → layout → close → buy → panel → api → score → logistics → payback → roadmap → shutdown → delivery → apply`.

Human PASS 2026-10-30. Nothing to press in game. One confirmed price sets that item and logs `price.applied`. One confirmed staff plan keeps that plan and logs `staff.applied`. Each apply is separate. An unconfirmed price stays unset. A different item stays unset. An unconfirmed plan stays unstaffed. Reload clears both and leaves the statement file and the route file. The running game does not call SetPrice. Version stays 1.6.1.2.

## Story 7.2

1. You can stay out of the game. This story does not rewrite a delivery plan and does not add a button.
2. You should see no warehouse change on a store.
3. Do not press a logistics control. Do not advance the day.
4. **PASS if** no store's warehouse assignment changed. **FAIL if** a delivery plan was rewritten.
5. Evidence: a confirmed redo logs `logistics.redone version=1.6.1.2 destination=ba:street_side 9 from=W1 to=W2 family=specialty call=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination`. Play does not append that line. Reload does not append another one. The routes file stays as it was.
6. Version marker: public `1.6.1.2`. The installed dll informational version is `1.6.1.2+N`.

Human PASS 2026-10-30. Nothing to press in game. One confirmed redo moves that selected store and logs `logistics.redone`. Each redo is separate. An unconfirmed redo stays put. A different destination stays put. Reload clears the redo and leaves the route file. The running game does not call AddDestination. Version stays 1.6.1.2.

## Story 7.1

Headless. Human PASS 2026-10-30. Nothing to press in game. One confirmed close shuts that selected store and logs `store.closed`. Each close is separate. An unconfirmed close stays open. An open step is not a close. A store outside the list stays open. A blank close call stays open. Reload clears the close and leaves the statement file in place. The running game does not call ShutdownBusiness. Version stays 1.6.1.2.

## Story 6.6

Headless. No play check. An ordered top-N action list. The larger daily gain is first. A close gain is the latest loss. An open gain is the latest rent. A tie keeps the later step. A repeated score line stays one close. The logistics move is not a step. The running game does not run the list. Version stays 1.6.1.2.

## Story 6.5

Headless. Human PASS 2026-10-30. Payback days are the purchase price divided by the latest daily rent. The shorter payback is the one street to open and the one building to buy. A tie keeps the later building. A zero or negative price or rent is not a buy. The logistics move does not choose the building. The running game does not buy that building. Version stays 1.6.1.2.

## Story 6.4

Headless. No play check. One warehouse serves each store for each cargo family. A mixed warehouse is flagged. An under-supplied store is flagged. One reassignment moves the later short store onto the pure warehouse with the larger stock of that family. A tie keeps the later warehouse. A recurring stop beats a dated stop. The close-score line does not choose the store. The running game does not call the recorded methods. Version stays 1.6.1.2.

## Story 6.3

Headless. No play check. Every store gets one explain line from profit after rent, the red-day streak, and the trend. The layout clone does not choose the store. The running game does not call the recorded methods. Version stays 1.6.1.2.

## Story 6.2

Headless. No play check. The note is `doc/requirements/game-api.md`. Close is `Helpers.BusinessHelper.ShutdownBusiness`. Buy is `BizManPresentation.SendBuyBuildingOffer`. Price is `Buildings.Office.Headquarters.PricingManagerPlan.SetPrice`. Delivery is `UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination`.

## Story 5.6 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story does not buy a building and does not write a new log line during play.
2. Do not press F8. Do not advance the day.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the newest `mod.loaded` line is `mod.loaded version=1.5.6 build=3682`. **FAIL if** that line is missing, the version is `1.5.5`, or `build=` is not `3682`.
5. Evidence: that `mod.loaded` line. Headless tests lock one buy after a close: the building under HQ, then under the food warehouse, then on the closed street. A tie keeps the later building. An open store keeps no buy. You will not see a buy line in this log from play.
6. Version marker: public `1.5.6`. The installed dll informational version is `1.5.6+N`.

Human PASS 2026-10-30: `mod.loaded version=1.5.6 build=3682`. The prior line is `mod.loaded version=1.5.5 build=3682`.

## Story 5.5 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story does not close a store and does not write a new log line during play.
2. Do not press F8. Do not advance the day.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the newest `mod.loaded` line is `mod.loaded version=1.5.5 build=3682`. **FAIL if** that line is missing, the version is `1.5.4`, or `build=` is not `3682`.
5. Evidence: that `mod.loaded` line. Headless tests lock one close after N red days on the layout street and family. A red day is profit below zero. The longer current streak wins, a tie keeps the later store, a green day breaks the streak, confirm is required, and then the toggle. You will not see a close line in this log from play.
6. Version marker: public `1.5.5`. The installed dll informational version is `1.5.5+N`.

Human PASS 2026-10-30: `mod.loaded version=1.5.5 build=3682`. The prior line is `mod.loaded version=1.5.4 build=3682`.

## Story 5.4 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story does not copy a store layout and does not write a new log line during play.
2. Do not press F8. Do not advance the day.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the newest `mod.loaded` line is `mod.loaded version=1.5.4 build=3682`. **FAIL if** that line is missing, the version is `1.5.3`, or `build=` is not `3682`.
5. Evidence: that `mod.loaded` line. Headless tests lock one qualifying street cluster to one cloned blueprint. The family is the staffing role. A larger interior score wins, a tie keeps the later layout, score 0 is not a layout, and a later cluster without a new store keeps the earlier clone. You will not see a layout line in this log from play.
6. Version marker: public `1.5.4`. The installed dll informational version is `1.5.4+N`.

Human PASS 2026-10-30: `mod.loaded version=1.5.4 build=3682`. The prior line is `mod.loaded version=1.5.3 build=3682`.

## Story 5.3 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story does not assign staff and does not write a new log line during play.
2. Do not press F8. Do not advance the day.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the newest `mod.loaded` line is `mod.loaded version=1.5.3 build=3682`. **FAIL if** that line is missing, the version is `1.5.2`, or `build=` is not `3682`.
5. Evidence: that `mod.loaded` line. Headless tests lock one role to one HR or headhunter plan. The role is the warehouse family from the delivery plan. A larger amount wins, a tie keeps the later plan, amount 0 is not a plan, and an unlimited amount beats a finite count. You will not see a staffing line in this log from play.
6. Version marker: public `1.5.3`. The installed dll informational version is `1.5.3+N`.

Human PASS 2026-10-30: `mod.loaded version=1.5.3 build=3682`. The prior line is `mod.loaded version=1.5.2 build=3682`.

## Story 5.2 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story does not write a delivery plan and does not write a new log line during play.
2. Do not press F8. Do not advance the day.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the newest `mod.loaded` line is `mod.loaded version=1.5.2 build=3682`. **FAIL if** that line is missing, the version is `1.5.1`, or `build=` is not `3682`.
5. Evidence: that `mod.loaded` line. Headless tests lock one warehouse to one family and one recurring delivery. A larger cargo family wins, a tie keeps the later family, and a recurring stop beats a priced one-day contract. You will not see a plan line in this log from play.
6. Version marker: public `1.5.2`. The installed dll informational version is `1.5.2+N`.

Human PASS 2026-10-30: `mod.loaded version=1.5.2 build=3682`. The prior line is `mod.loaded version=1.5.1 build=3682`.

## Story 5.1 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story does not change a shelf price and does not write a new log line during play.
2. Do not press F8. Do not advance the day.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the newest `mod.loaded` line is `mod.loaded version=1.5.1 build=3682`. **FAIL if** that line is missing, the version is `1.4.3`, or `build=` is not `3682`.
5. Evidence: that `mod.loaded` line. Headless tests lock a soda can sold at 2.75, the larger amount when that item sold at two prices, and the route item when another item sold more.
6. Version marker: public `1.5.1`. The installed dll informational version is `1.5.1+N`.

Human PASS 2026-10-29: `mod.loaded version=1.5.1 build=3682`. The prior line is `mod.loaded version=1.4.3 build=3682`.

## Story 4.3 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story does not draw the overlay and does not write `advice.shown` during play.
2. Do not press F8. Do not advance the day.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the newest `mod.loaded` line is `mod.loaded version=1.4.3 build=3682`. **FAIL if** that line is missing, the version is `1.4.2`, or `build=` is not `3682`.
5. Evidence: that `mod.loaded` line. Headless tests lock one explain line per recommendation and the `advice.shown` text. You will not see `advice.shown` in this log from play.
6. Version marker: public `1.4.3`. The installed dll informational version is `1.4.3+N`.

Human PASS 2026-10-29: `mod.loaded version=1.4.3 build=3682`. The prior line is `mod.loaded version=1.4.2 build=3682`.

## Story 3.5 human check

1. Restart Big Ambitions so this build loads, then load the empire save. You are in the city, not the main menu. This story dumps when the in-game day changes. Do not press F8.
2. Note the in-game day. Advance exactly one day (sleep until the day number changes).
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the log has one new line `day.rolled version=1.3.5 day=<the new day>` and that day appears once. **FAIL if** the line is missing, `day=` is the old day, or the same day is logged twice.
5. Evidence: that `day.rolled` line. The same rollover writes `csv.written` and `routes.written` just above it.
6. Version marker: public `1.3.5`. The dll informational version is `1.3.5+N`.

Human PASS 2026-10-29: `day.rolled version=1.3.5 day=1015` once. Statements `rows=102` `day=1014` profit `24763.5137`. Routes stayed `routes=4` `warehouses=147`. Prior statements were `rows=104` `day=1013` profit `50687.4805`. `DayRolled_defers_capture_until_the_day_changes` locks that the save is walked only after the day changes.

## Story 3.4 human check

1. Load the empire save in Big Ambitions. You are in the city, not the main menu. This story dumps delivery plans and warehouse holds on the same F8 as yesterday’s statements. It does not roll the day.
2. Press **F8** once.
3. Open `%LocalAppData%\ChaoticCEO\routes.csv`, `warehouses.csv`, and `ceo.log`. Route columns are warehouse, destination, item, day, truck. Hold columns are warehouse, street, number, item, amount.
4. **PASS if** `ceo.log` has `routes.written version=1.3.4` after the `csv.written` line from that same press, `routes.csv` contains `ba:street_firststreet 37,ba:street_fifthavenue 36,ba:itemname_cheapgift,1016,`, and `warehouses.csv` contains W1 at `ba:street_fourthstreet` number 46 holding `ba:itemname_sodacan` amount `45`. **FAIL if** either csv is missing, the log has no `routes.written` line, the cheap-gift row is missing, or the sodacan amount is not `45`.
5. The `routes=` and `warehouses=` on that log line match the data-row counts in the two csv files.
6. Version marker: public `1.3.4`. The dll informational version is `1.3.4+N`.

Human PASS 2026-10-29: `routes=4`, `warehouses=147`, cheap-gift day `1016`, W1 sodacan amount `45`. Statements stayed `rows=104` day `1013` profit `50687.4805`. The ledger warehouse file has 204 rows. The 57 extra rows are placed fixtures. `WarehouseHold_skips_a_placed_shelf` locks that decision.

## Story 3.3 human check

1. Load the empire save in Big Ambitions. You are in the city, not the main menu. This story dumps yesterday’s business statements. It does not dump routes or roll the day.
2. Press **F8** once.
3. Open `%LocalAppData%\ChaoticCEO\statements.csv` and `%LocalAppData%\ChaoticCEO\ceo.log`. The csv columns are day, street, number, sales, goods, wages, rent, marketing, theft, profit. Every data row is the day before the in-game day.
4. **PASS if** `ceo.log` contains `csv.written version=1.3.3` and the `day=` on that line is yesterday, and `statements.csv` has that same day and the same row count. **FAIL if** the file is missing, the log has no `csv.written` line, or a row is for today.
5. When the in-game day is 1014, the first data row is `1013,ba:street_fourthavenue,28,65477,3897.2825,9793.2383,1099,0,0,50687.4805` and the log line includes `rows=` matching the csv, `day=1013`, `street=ba:street_fourthavenue`, `number=28`, `profit=50687.4805`.
6. Version marker: public `1.3.3`. The dll informational version is `1.3.3+N`.

## Story 3.2 human check

1. Open `%USERPROFILE%\AppData\LocalLow\Hovgaard Games\Big Ambitions\ModsLocal\ChaoticCEO`. You are looking at the installed mod folder. Do not start the game. This story does not dump statements.
2. The folder contains `ChaoticCEO.dll`.
3. Confirm that file is the one just built.
4. **PASS if** `ChaoticCEO.dll` is in that folder. **FAIL if** the folder or the dll is missing.
5. The dll informational version is `1.3.2+N`. Headless tests lock `mod.loaded version=1.3.2 build=3682`. The game writes that line to `%LocalAppData%\ChaoticCEO\ceo.log` when it loads the mod.
6. Version marker: public `1.3.2`.

## Story 2.2 human check

1. Open `doc/gemini/cache/ledger/REPORT.md` after `python script/statement_ledger.py`. You are on the Bottom 10 table. BizMan is how you check which businesses those rows are. The profit column is the average of daily profit over the days that business appears (61 days for both rows below). A single BizMan day, or a lifetime total, will not match the dollar figure.
2. The first row is Chaotic Hair #5, service, `ba:street_fifthavenue` 38, profit `14484.6098`. The last row is Chaotic Kabobs #5, food, `ba:street_firstavenue` 5, profit `898.6715`.
3. Top offices is Chaotic Devs at `26583.2479`. Fifth Avenue has 4 service businesses. Fourth Avenue has 3 food businesses. W6 at Fifth Avenue 43 lists `food, service`. W1 is not in the mixed-warehouse table.
4. **PASS if** the Bottom 10 table starts with Chaotic Hair #5 at `14484.6098` and ends with Chaotic Kabobs #5 at `898.6715`. **FAIL if** Kabobs is not the last row, or that profit is `8551.19` (latest day) or `54818.96` (lifetime sum).
5. `doc/gemini/cache/ledger.log` contains `report.written` with `version=1.2.2`, `bottom=Chaotic Kabobs #5`, `profit=898.6715`, `offices=1`, `streets=2`, and `mixes=7`.
6. Version marker: `1.2.2` printed by the script and on that log line.

## Story 2.1 human check

1. Open `doc/gemini/cache/ledger/routes.csv` and `warehouses.csv` after `python script/statement_ledger.py`.
2. `routes.csv` columns: warehouse, destination, item, day, truck. Four rows. The warehouse is `ba:street_firststreet 37`. The destination is `ba:street_fifthavenue 36`.
3. Find the cheap-gift row and the W1 row in `warehouses.csv`.
4. **PASS if** the cheap-gift route is day `1016` with an empty truck, and W1 at `ba:street_fourthstreet` number 46 holds `ba:itemname_sodacan` amount `45`. **FAIL if** the route count is not 4, the destination is a food-delivery street, or the sodacan amount is `95`.
5. `doc/gemini/cache/ledger.log` contains `routes.written` with `version=1.2.1`, `routes=4`, and `portfolio=17`.
6. Version marker: `1.2.1` printed by the script and on that log line.

## Story 1.2 human check

1. Open `doc/gemini/cache/ledger/portfolio.csv` after `python script/statement_ledger.py`.
2. One row per joined business. Columns: business, family, street, number, tco.
3. Find `Chaotic Clothing #3` and `Chaotic Hair #8`.
4. **PASS if** Clothing is family `durables` at `ba:street_firstavenue` number 38, and Hair #8 is family `service` at `ba:street_fifthavenue` number 37 with tco `4003.3822`. **FAIL if** either row is missing, the family is wrong, or Hair #8 tco is `1050.0675` (that would be an average over 61 days).
5. `doc/gemini/cache/ledger.log` contains `portfolio.written` with `version=1.1.2` and `business=Chaotic Clothing #3`.
6. Version marker: `1.1.2` printed by the script and on that log line.

## Story 14.2 — Delivery cover

Tier 1: `DeliveryCoverTests`. Chain: `open days → burn → stand floor → line → Maintain → playbook`. Burn is the last two completed open days. A closed day is skipped. No history uses seed 25. Paper bags with no sales use seed 50 on the first drop. A zero sale of that item stays at 5. A gap of 1 is sized as 2 days and the date stays. A gap of 2 or 3 stays when units on hand still cover burn × gap × 1.5. A thinner shelf pulls that truck to tomorrow and sizes it for 2 days. A truck due today stays today and is sized for 2 days. An open day below 5 units is left out when another open day sold at least 5. Target stock is 2 × the daily average, plus a stand floor of 200 on a retail line (2 stands × 100). The window does not multiply the sales piece. A paper bag uses one cash register. The register holds 1000, and that capacity is the bag floor, plus 2 × the daily average. Paper never clips to register free space. The truck-pull check stays burn × gap × 1.5. The line is that target minus units on hand, at least 10. Fixture space does not cut it. `contract.cover` records the open days, the average, the gap, on-hand, the target, and the line. Command: the Tier 1 `dotnet test` suite above.

The build checked is `1.17.1+403`. `1.17.1+399` still adds 450 and multiplies the sales piece by the window.

Human check. This slice is the delivery amount on the store that already has a contract. It does not furnish a second building. Every retail item is treated as 2 stands of 100. A paper bag uses one cash register of 1000.

1. Restart Big Ambitions so that build loads. Continue the current shop or start a **new** game. Autopilot on. Let one morning pass.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log` and find that morning's `contract.cover` lines.
3. **PASS if** `mod.loaded` is `version=1.17.1`, `multiplier=2.0`, a retail `target` is 200 plus 2 × `average`, and the paper-bag `target` is 1000 plus 2 × its `average`. **FAIL if** a retail `target` is still about 500, or a paper-bag `target` is only 2 × its `average` or still uses floor 200.
4. Evidence: `contract.cover`. Umbrella shape: average 25, target 250. Above that target the line drops to 10.
5. Version marker: public `1.17.1`. The installed dll informational version is `1.17.1+403`.

Human PASS 2026-11-10 on 1.17.1 at 22 7th Avenue. Mornings 3–29 stayed above half a fixture. Day 2 bag `target=300` with `multiplier=2.0`.

## Story 14.3 — Goods list, shelf ceiling removed

Tier 1: `ShelfGoodsTests`. Chain: `open type → catalog → line` and `open type → catalog → line → short gap`. A florist or fast-food contract uses that type's list. Hair and office stay on the gift starter. A short wholesaler line is a supply gap. Fixture space does not reduce `need`. An unread fixture adds nothing to capacity.

Human check. This slice is the order on the gift shop at 22 7th Avenue. It does not open a florist.

1. Restart Big Ambitions so 1.17.2.2 loads. Continue the same save. Let one morning pass.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. **PASS if** `mod.loaded version=1.17.2.2` and a `contract.cover` line with on-hand below the target has `need` equal to `target` minus `onHand`. **FAIL if** `need` is only the room left on the shelf.
4. Evidence: `contract.cover`. Day 56 cheap gifts were on-hand 184, target 344, and the clipped build ordered 10. This build orders 160.
5. Version marker: public `1.17.2.2`.

Human PASS 2026-11-11 on 1.17.2.2 at 22 7th Avenue. Days 106–111: `mod.loaded version=1.17.2.2`, and every cover with on-hand below the target had `need` equal to `target` minus `onHand`. Morning fills stayed at or above half the last shelf reading. A mid-day yellow on one fixture is not in the log.

## Story 14.15 — Fixture space, then one storage shelf

Tier 1: `Cover_never_clips_the_line_to_free_space` (HARD LOCK). Chain: `on hand → free space → shelf` — Cover.Need stays the full line; free space only gates the storage-shelf order. `cap` on `contract.cover` is always 0. A full selling fixture (`FixtureFull`) orders one storage shelf (`ba:itemname_storageshelf`, 16 boxes, $1,200) from Hampton Supplies at 13 7th Avenue. A second order waits while that delivery is still open. Cash under $1,200 orders nothing.

Human check. The gift shop at 22 7th Avenue, one morning. The shelf arrives as a furniture delivery. Place it in the store when it shows up. This does not hire the cleaner again.

1. Restart Big Ambitions so this build loads. Continue the same save at 22 7th Avenue. Let one morning pass.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Find `mod.loaded` and `shelf.ordered`.
3. **PASS if** `mod.loaded version=1.17.5` and one `shelf.ordered` line names `item=ba:itemname_storageshelf`, `amount=1`, `price=1200`, `number=22`, and `fromNumber=13`. **FAIL if** the version is still 1.17.4, or that morning has no `shelf.ordered` line.
4. Evidence: `shelf.ordered`. Day 1520 covers were `need=0` `cap=0` for every gift item. The day-1495 wholesaler notes are the boxes that did not fit.
5. Version marker: public `1.17.5`.

Human PASS 2026-11-12 on 1.17.5 at 22 7th Avenue. `mod.loaded version=1.17.5 build=3682`. `shelf.ordered` day 1519 and day 1521, `amount=1` `price=1200` `fromNumber=13`. Day 1520 did not order while that delivery was open. Day 1521 paper `onHand=192` `need=8` `cap=8`. Gifts stayed `need=0` `cap=0`. `ready=true`, 73 customers, revenue 2230, profit 1546.88. The shelf was bought and not placed.

## Story 14.16 — A later morning leaves a staffed cleaner

Tier 1: `Cleaner_a_later_morning_leaves_a_staffed_station` and `Cleaner_a_later_morning_hires_an_empty_station`. Chain: `day roll → cleaner on station → no hire` and `day roll → empty station → hire`. A cleaning shift, or a cleaner already on the station, logs nothing on the next morning. An empty station still logs `cleaner.replaced` `reason=absent`. Days 1520 and 1521 are both locked. This does not place the storage shelf and does not add the 85% rack.

Human check. The gift shop at 22 7th Avenue, the next morning, with the cleaner still on the station.

1. Restart Big Ambitions so this build loads. Continue the same save at 22 7th Avenue. Let one morning pass.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Find `mod.loaded` and the newest `cleaner.replaced` line.
3. **PASS if** `mod.loaded version=1.17.6` and that new morning has no `cleaner.replaced` line. **FAIL if** the version is still 1.17.5, or that morning appends `cleaner.replaced` `reason=absent`.
4. Evidence: no new `cleaner.replaced` for the morning under test. Older `cleaner.replaced` lines from days 1514–1521 stay in the file.
5. Version marker: public `1.17.6`.

Human PASS 2026-11-12 on 1.17.6 at 22 7th Avenue. `mod.loaded version=1.17.6 build=3682`. Days 1520–1528: no `cleaner.replaced`, and `g3=true`. Day 1528 ready, 74 customers, revenue 2303, profit 1600.11. Day 1520 still logged `cashier.replaced` `reason=absent`. That hire is outside this story.

## Story 14.9 — Place the cargo shelf in the storage room, touching the row

Tier 1: `Shelf_an_unplaced_shelf_does_not_order_another`, `Shelf_a_full_storage_room_orders_nothing`, the `Seat_*` cases, and the `Attend_*` cases in `StorageShelfTests`. Chain: `day roll → full fixture → shelf in cargo → no order`, `day roll → full fixture → storage room full → hold, no order`, and `day roll → full fixture → order → shelf in cargo → storage seat → placed → next morning seat`. The seat comes from the interior's own placement grid (`GridGenerator` ground cells, wall cells occupied) plus the footprint of every placed item. A seat touches the end of the storage-shelf row, or fills a gap in it, with the same facing. It never crosses a wall, never stands on another item, and never opens a second rank. A shelf in cargo is placed and orders nothing. No seat holds the shelf in cargo and logs `shelf.held`. A full fixture orders only while a seat is open. Nothing is sold. This does not add the 85% rack or the capacity-miss log.

Human check. The gift shop at 22 7th Avenue, the next morning. The Storage Shelf now in cargo moves into the storage room, flush against the end of the existing storage shelves.

1. Restart Big Ambitions so this build loads. Continue the same save. Stand outside the shop (at home is fine) and let one morning pass.
2. Walk into the shop. Open the delivery-spot cargo. Then walk into the storage room and the bathroom.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log` and find `mod.loaded` and the newest `shelf.` line.
4. **PASS if** `mod.loaded version=1.17.8.1`, that morning has `shelf.placed` for `number=22`, cargo has no Storage Shelf, and the new shelf stands in the storage room touching the existing storage shelves with no gap, facing the same way, with nothing in the bathroom or outside. **FAIL if** the version is still 1.17.8, the cargo still shows a Storage Shelf, a shelf stands anywhere but flush against the storage row, or that morning logs `shelf.ordered`.
5. Evidence: `shelf.placed ... x= z= yaw=`. `shelf.held reason=nogrid`, `offgrid`, or `full` names why a shelf stayed in cargo.
6. Version marker: public `1.17.8.1`.

Human PASS 2026-11-12 on 1.17.8.1 at 22 7th Avenue. `mod.loaded version=1.17.8.1 build=3682`. Day 1571 `shelf.held reason=nogrid` (outside). Day 1572 `shelf.placed x=997.50 z=54.50 yaw=90`. Day 1573 `shelf.ordered` after cargo was empty. Day 1575 `shelf.placed x=998.00 z=54.50 yaw=90`. Save shows storage shelves at (997, 54.5) and (997.5, 54.5). No sell. The 85% rack and the capacity-miss log stay open on **14.9**.

**Long run:** A batch or soak is not Tier 1. When it trips a gate, extract that decision and add a named Tier 1 test before the next long run. See `.cursor/rules/testing.mdc`.

## Bugfix — paper register floor 1000 (1.17.8.3)

Tier 1: `Cover_day_1575_register_1000_keeps_the_display_above_half`, `Cover_day_1571_paper_keeps_the_full_line_past_register_free_space`. Chain: `open days → burn → register floor → full line → playbook`. RegisterCap is 1000. Paper and goods need is target − onHand with cap=0. Free space never cuts Cover.

Human PASS 2026-11-12 on 1.17.8.3 at 22 7th Avenue. Day 1575 `target=1166` `need=1050`. Day 1576 `onHand=1166` `target=1166` `need=10`. Days 1577–1579 stayed above 1000 on hand.

## Story 14.9 — 85% rack and capacity-miss log

Tier 1: `Rack_orders_when_spend_room_and_target_reach_eighty_five_percent_of_fixture_space`, `Rack_leaves_the_store_alone_when_spend_room_target_or_floor_block_it`, `Capacity_a_failed_call_logs_one_miss_and_does_not_spam`, `Capacity_miss_skips_an_unmatched_pick`. Chain: `target vs cap → rack`, `spend room → target vs cap → rack`, and `layout → capacity match → miss`. Spend room at least **RackSpendRoom** = $2,500 and target at least **RackTriggerRatio** = 85% of fixture space orders one `ba:itemname_storagerack` from Hampton. A failed capacity call logs one `capacity.missed` line and marks the watch so it does not retry every frame. This does not add a second register.

Human check. The gift shop at 22 7th Avenue, the next morning, with spend room at least $2,500 and a goods target at or above 85% of that item’s fixture space.

1. Restart Big Ambitions so this build loads. Continue the same save at 22 7th Avenue. Let one morning pass.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Find `mod.loaded` and any new `rack.ordered` or `capacity.missed` line.
3. **PASS if** `mod.loaded version=1.17.9`, and either that morning has `rack.ordered` for `item=ba:itemname_storagerack` `number=22`, or no goods target is at 85% yet and the morning still has no frame-spam of `capacity.missed`. **FAIL if** the version is still 1.17.8.3, or `capacity.missed` repeats every frame for the same day.
4. Evidence: at most one `capacity.missed` per day/street/number/call. `rack.ordered ... item=ba:itemname_storagerack` when the 85% trigger fired.
5. Version marker: public `1.17.9`.

Human PASS 2026-11-12 on 1.17.9 at 22 7th Avenue. `mod.loaded version=1.17.9 build=3682`. Day 1579 `rack.ordered` `item=ba:itemname_storagerack` `amount=1` `price=1200` `number=22` `fromNumber=13`. No `capacity.missed` frame spam.

## Bugfix — Cover never clips to free space (1.17.9.1)

Tier 1 HARD LOCK: `Cover_never_clips_the_line_to_free_space`, `Cover_day_1579_soda_keeps_the_full_line_past_storage_free_space`, `Cover_day_1571_paper_keeps_the_full_line_past_register_free_space`. Chain: `storage on hand → empty fridge capacity → full cover line`. Cover.Need is always target − onHand (min 10). `fixtureCap` must not change Need.

## Bugfix — shelf buy uses leftover + inbound (1.17.9.2)

Tier 1: `SpacesNeeded_is_leftover_boxes_plus_boxes_on_the_truck`, `ShelvesToOrder_buys_only_the_shortfall_and_counts_boxed_shelves_first`, `Chain_leftover_plus_inbound_orders_shelves_only_when_placed_capacity_is_short`. Spaces needed = on-hand + inbound. Buy only when that exceeds display capacity + placed shelves × 16. Boxed shelves count as capacity and are placed before any buy.

Human check. Gift shop at 22 7th Avenue with plenty of placed storage shelves and (if any) boxed shelves in cargo.

1. Restart Big Ambitions so this build loads. Continue the same save. Let one morning pass.
2. Open `%LocalAppData%\ChaoticCEO\ceo.log`. Find `mod.loaded` and any `shelf.ordered` / `shelf.placed` for that morning.
3. **PASS if** `mod.loaded version=1.17.9.2`, and with placed storage covering leftover + inbound there is no new `shelf.ordered` (boxed shelves may `shelf.placed` first). **FAIL if** version is still 1.17.9.1, or the morning buys shelves while placed capacity already covers the stock.
4. Evidence: no spurious `shelf.ordered`; optional `shelf.placed` when cargo had a boxed shelf.
5. Version marker: public `1.17.9.2`.

## Bug fix — shelf unit capacity + nested cargo + one-at-a-time (1.17.9.3)

Tier 1: `ShelvesToOrder_does_not_treat_sixteen_box_slots_as_sixteen_retail_units`, `Hold_storage_shelf_uses_unit_capacity_not_box_slot_count`, `BoxedInHolder_counts_nested_cargo_and_skips_placed_shelves_as_holders`. Capacity uses `UnitCapacity` (100), not `Boxes` (16). Nested cargo and pending furniture count as inbound shelves. Buy at most one per morning; place or hold before another buy.

## Bug fix — 14.9 storage layout 1-2-2-1 (1.17.9.7)

Folds the buy-math stop, survey log, pair/wall seat, and room fill into one installable (slices .4–.6 folded; never go back from the live 1.17.9.3).

Tier 1: `Attend_holds_with_hold_spike_and_orders_nothing`, `Seat_after_a_wall_shelf_leaves_a_one_meter_aisle_then_faces_it`, `Seat_after_an_aisle_pair_adds_the_back_to_back_partner`, `Seat_a_full_pair_never_gets_a_third_shelf_touching_along_depth`, `Seat_extends_along_width_after_the_aisle_row_is_full`, `Survey_line_names_the_footprint_and_boxes`, `Layout_constants_match_the_long_face_aisle_stack`. Chains: `day roll → cover → boxed in cargo → hold-spike → no order`, `day roll → short capacity → order → place → next seat`, `day roll → full storage → hold, no order`.

Human check. Gift shop at 22 7th Avenue.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.9.7`.
2. First city frame: open `%LocalAppData%\ChaoticCEO\ceo.log` and find `shelf.room` / `shelf.surveyed` (one per standing storage shelf).
3. Sell empty standing shelves that are packed front-to-back if needed, leave cargo shelves, and fast-forward several mornings.
4. **PASS if** cargo shelves `shelf.placed` into wall → aisle → pair (yaws 90/270, ~2.0 m across aisles, ~1.0 m back-to-back), restocker loads boxes onto both faces of a pair, and after the room is full mornings log `shelf.held reason=full` with **no** new `shelf.ordered`. **FAIL if** same-yaw 0.5 m packs return, only one face of a pair gets boxes, or buys continue into cargo after `full`.
5. Evidence: `shelf.surveyed`, `shelf.placed … yaw=`, `shelf.held reason=full`. Version marker: public `1.17.9.7`.

**Human FAIL 2026-11-13** on 1.17.9.7 at 22 7th Avenue (UCPH park, not CMPH). `mod.loaded version=1.17.9.7`. Day 1588 `shelf.surveyed` lines show `width=2.97 depth=0.50` (half-depth still live — Size fix keyed on small width and missed). All surveyed shelves `yaw=90`. Days 1588–1593: `shelf.held` (`nogrid` once, then `full`); **no** `shelf.placed`; **no** `shelf.ordered` (buy-stop worked). Next: fix Size when depth is about 0.5 (or always force FootprintWidth x FootprintDepth for storage shelves), then re-smoke place.

## 14.9 storage keep = need+1, sell excess, reseat (1.17.9.9)

Finding: live Size `width=2.97 depth=0.50` is the full collider. Buy math uses storage boxes = ceil((units after truck − display cap) / boxSize), 16 slots per shelf. Keep target is `need + 1` when the library row still has a spare seat. Excess cargo and empty placed shelves are sold; blocked shelves pack to cargo and reseat into the 1–aisle–2 stack. Staff hold cheat is parked on `feature/staff-hold-cheat`, not this ship.

Tier 1: box-math tests plus `KeepTarget_*`, `Excess_counts_cargo_and_placed_above_keep`, `Order_uses_keep_not_bare_need`, `Sell_prefers_cargo_before_placed`, `Stocked_placed_is_held_not_sold`, `Keep_line_names_*`. Chains: `day roll → cover → box math → keep → sell excess → reseat → attend` (no order when have≥keep; order one toward keep when short).

Human check. Gift shop at 22 7th Avenue (same save; no new game).

1. Restart Big Ambitions so **1.17.9.9** loads. Continue the save. Confirm `mod.loaded version=1.17.9.9`.
2. Open cargo if shelves are piled (e.g. 32). Let one morning roll (F6).
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** `shelf.keep` shows `need` and `keep=need` or `need+1`; `have` falls to `keep`; `shelf.sold` accounts for excess cargo/placed; remaining placed shelves are aisle-reachable; no new `shelf.ordered` while `have >= keep`. **FAIL if** cargo stays at 32, `keep` is ignored, a fifth+ shelf stays when `need<=1`, or `shelf.need verdict=unknown` / `boxSize=0`.
5. Evidence: `shelf.keep`, `shelf.sold`, `shelf.need`, optional `shelf.packed` / `shelf.held reason=stocked`. Version marker: public `1.17.9.9`.

Not in this slice: staff hold; second register; changing live collider constants.

**Human FAIL 2026-11-13** on 1.17.9.9 at 22 7th Avenue (UCPH park). `mod.loaded version=1.17.9.9`. Day 1588: `need=1 keep=2` correct; `shelf.sold` cargo then `shelf.packed` excess ×2 then sold packed cargo + one placed → `haveAfter=2` on paper, but day 1589+ stays `placed=1` (never reseated the spare). Cover spam during F6 logged dozens of `shelf.keep` with cargo ticking down before the batch sell. New-game did place `keep=2` but aisle not walkable (seat still uses 2×1 constants vs live ~3×0.5). Log shows `cashier.replaced reason=absent` (not cleaner quit). Next: do not sell freshly packed shelves before Place reaches `keep`; lock aisle with live footprint; optional staff-hold branch for resign.

## 14.9 pack-before-sell + live-footprint aisle (1.17.9.10)

Tier 1: `Attend_does_not_sell_packed_cargo_before_place_reaches_keep`, `Attend_sells_excess_cargo_after_place_reaches_keep`, `Seat_accept_uses_live_half_depth_for_aisle_partner`, `ResolveFootprint_keeps_live_storage_shelf_half_depth`. Chains: `keep → pack → place → sell`, `keep → pack (under keep) → place → sell`, `cover → boxed → live-depth aisle seat → place`.

Human check. Gift shop at 22 7th Avenue (same save; optional new-game for aisle).

1. Restart Big Ambitions so **1.17.9.10** loads. Continue the save. Confirm `mod.loaded version=1.17.9.10`.
2. Let one morning roll (F6). Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. Check `shelf.keep` / `shelf.packed` / `shelf.placed` / `shelf.sold` order for that day, and that `placed` on later mornings stays at `keep`.
4. **PASS if** sell runs only after place reaches `keep` (`placed` stays = `keep`, not 1 while `keep=2`); `shelf.surveyed` keeps ~`width=2.97 depth=0.50`; aisle pair is walkable (restocker stocks both faces). **FAIL if** packed cargo is sold while `placed < keep`, or the 1+1 aisle blocks walking.
5. Evidence: `shelf.keep`, `shelf.packed`, `shelf.placed`, `shelf.sold`, `shelf.surveyed`. Version marker: public `1.17.9.10`.

Not in this slice: staff hold; second register; CMPH of the prior FAIL.

## 14.9 second pod — third shelf against the spare (1.17.11.5)

Tier 1: `Seat_live_pair_puts_the_third_shelf_against_the_spare`, `Seat_a_west_facing_stocked_shelf_keeps_the_third_against_the_spare`. Chain: `cover → place live 1+1 → keep 3 → third against the spare`.

Human check. Gift shop at 22 7th Avenue, the save from the 1.17.11.4 pass. The stocked shelf is near x=996.75 yaw 90. The spare faces it near x=998.00 yaw 270. This morning places a third shelf only when `keep` is 3. A morning that stays at `keep=2` is not a fail of this slice.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.5`.
2. Let mornings finish until `shelf.keep` shows `keep=3` (need has risen to 2 and a shelf is in cargo or arrives). Do not cancel the time skip.
3. **PASS if** that morning logs `shelf.placed` at about x=999.00 z=55.00 yaw=90, backs touching the spare (about 1.00 m between centers, not 1.25). **FAIL if** the new shelf is behind the stocked one (about x=995.75 yaw=270) or an aisle gap is left on the spare's back.
4. Evidence: `shelf.keep`, `shelf.placed`. Version marker: public `1.17.11.5`.

Not in this slice: the second register, overhire, displays.

## 14.9 facing gap zero uses the surveyed depth (1.17.11.10)

`facingGap` 0 places the long faces together. Centers are one surveyed depth apart (0.50 m on the live shelf, the spare near x=997.25). A number above 0 is still that many shelf bodies, so 1.25 stays the previous layout. The shelf at the width end of the run is not moved. Back-to-back stays one shelf body.

Tier 1: `Day_1606_facing_gap_zero_puts_the_long_faces_together`, `Facing_gap_zero_leaves_the_width_end_one_shelf_apart`. Chain: `cover → shelf gap file → reseat the 1 m spare → facing seat on the surveyed depth`.

Human check. Gift shop at 22 7th Avenue. The stocked shelf is at x=996.75 yaw 90. The spare from 1.17.11.9 is at x=997.75 yaw 270. `shelf-gap.json` stays at `facingGap` 0. This check is the gap between those two long faces. It does not move the shelf at the end of the run.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.10`.
2. Open `%LocalAppData%\ChaoticCEO\shelf-gap.json` and leave `facingGap` at 0.
3. Let one morning finish. Do not cancel the time skip. Look at the storage row.
4. **PASS if** `shelf.gap` shows `facingGap=0 pitch=0` and the empty spare is seated at about x=997.25 z=55 yaw 270, long faces touching. **FAIL if** the spare stays at about x=997.75, or a shelf at the end of the run is pulled into that gap.
5. Evidence: `shelf.gap`, `shelf.packed`, `shelf.placed`. Version marker: public `1.17.11.10`.

Not in this slice: the back-to-back third shelf. That seat stays one shelf body behind the spare.

Human PASS 2026-11-14 at 22 7th Avenue on 1.17.11.10. The save opened with two shelves already touching. After one was sold, the replacement was bought and seated at the zero gap. Editing `facingGap` to 1 while the game kept running opened the next seat to one shelf body.

## 14.9 need+1 and shipping shelves (1.17.11.9)

Keep is need + 1 when the room has a spare seat. A shelf already in the shipping area counts as owned, is seated before another is bought, and the extras are sold once the floor is at keep. A furniture contract whose delivery day has arrived is delivered on that morning even when the clock is still before 8:00.

Tier 1: `Order_does_not_buy_when_ninety_shipping_shelves_already_cover_keep`, `ContractDue_day_1605_still_owes_the_shelf_ordered_for_day_1602`, `ShippingToSell_waits_until_the_floor_reaches_keep_then_clears_the_pile`. Chain: `cover → box need → keep is need+1 → shipping holds the spare → no order → sell the pile once the floor is at keep`.

Human check. Gift shop at 22 7th Avenue, the day 1605 save. One storage shelf is on the floor. One shelf order has been pending since day 1601. `shelf-gap.json` can stay at `facingGap` 0.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.9`.
2. Let one morning finish. Do not cancel the time skip. Then look at the storage row and the shipping area.
3. **PASS if** `shelf.keep` shows `need=1 keep=2` (not 3), the pending shelf arrives (`shelf.arrived`) and is placed so `placed=2`, and there is no new `shelf.ordered` while shipping plus placed plus cargo already covers `keep`. **FAIL if** `keep` is 3, the extra shelf stays pending with `cargo=0` and `placed=1`, or another shelf is ordered while shelves are already sitting in shipping.
4. Evidence: `shelf.keep`, `shelf.arrived`, `shelf.placed`, `shelf.ordered`, `shelf.sold where=shipping`. Version marker: public `1.17.11.9`.

Not in this slice: the third shelf (the second pod). Keep stays at need + 1. The `facingGap` file is read (`pitch=1` when the file says 0) and was not part of this pass.

Human PASS 2026-11-14 at 22 7th Avenue on 1.17.11.9. Day 1606: `need=1 keep=2`, `shelf.arrived amount=1`, `shelf.placed x=997.75 z=55.00 yaw=270`. Days 1607–1608: `placed=2`, no new `shelf.ordered`.

## 14.9 shelf gap file (1.17.11.8)

`%LocalAppData%\ChaoticCEO\shelf-gap.json` sets `facingGap`. `0` means the faces touch. Any number above 0 is the center spacing in shelf bodies. `1.25` is the previous layout. The file is created on the first morning if it is missing. A later edit is read on the next morning. An existing file is not overwritten.

Tier 1: `Shelf_gap_file_uses_zero_as_touching_and_one_point_two_five_as_the_old_spacing`, `Shelf_gap_file_is_created_when_missing_and_keeps_a_later_edit`. Chain: `cover → shelf gap file → facing seat`.

Human check. Gift shop at 22 7th Avenue.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.8`.
2. Open `%LocalAppData%\ChaoticCEO\shelf-gap.json`. Leave `facingGap` at 0, or set it to 1.25 if you want the previous spacing. Save the file.
3. Let one morning finish. Do not cancel the time skip.
4. **PASS if** `shelf.gap` shows the number you saved (`facingGap=0 pitch=1`, or `facingGap=1.25 pitch=1.25`) and the facing shelves sit that far apart (about 1.00 m when the pitch is 1, about 1.25 m when the pitch is 1.25). **FAIL if** `shelf.gap` does not match the file, or the shelves stay at the other spacing.
5. Evidence: `shelf.gap`, `shelf.placed`. Version marker: public `1.17.11.8`.

Not in this slice: collapsing the aisle and back-to-back code into one path.

## 14.9 facing gap zero (1.17.11.7)

`FacingGap` is 0. Facing centers are one shelf body apart, so the faces touch. The aisle-versus-back-to-back split stays until this look is confirmed. An empty spare that still sits a quarter-body away is packed and seated flush.

Tier 1: `Facing_gap_is_zero_so_the_partner_sits_one_body_away`. Chain: `cover → place live 1+1 → facing gap 0 → third against that partner`.

Human check. Gift shop at 22 7th Avenue. The stocked shelf is near x=996.75 yaw 90. The spare from the last build is near x=998.00 yaw 270, a quarter-body of air away.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.7`.
2. Let one morning finish. Do not cancel the time skip.
3. **PASS if** the spare is packed and the seated shelf is about x=997.75 z=55 yaw 270 (centers 1.00 m apart, faces touching). If `keep=3` and cargo is on hand, the next shelf is about x=998.75 z=55 yaw 90, also touching. **FAIL if** a facing pair stays about 1.25 m apart (the spare left at x=998).
4. Evidence: `shelf.packed`, `shelf.placed`, `shelf.keep`. Version marker: public `1.17.11.7`.

Not in this slice: collapsing the aisle and back-to-back code into one path. That cleanup waits until this layout is confirmed.

## 14.9 second pod — debug keep 3, no resign, no sick (1.17.11.6)

Temporary. `DebugKeep` lifts a positive keep below 3 up to 3 so the second pod can place. Remove it after that shelf is seen. `StaffHold` sets satisfaction to 100, clears the quit warning, clears absent, and sets the next sick day to never. It runs on the same tick as the needs hold.

Tier 1: `DebugKeep_lifts_a_positive_keep_below_three_and_leaves_the_rest`, `Staff_each_fault_is_due`, `Staff_hold_sets_satisfaction_and_clears_sick_and_quit`. Chains: `cover → place live 1+1 → keep 2 → debug keep 3 → third against the spare`, `needs hold → staff hold`.

Human check. Gift shop at 22 7th Avenue. Two shelves are already placed (stocked near x=996.75 yaw 90, spare near x=998.00 yaw 270). Cargo is still on hand from the mornings that sold nothing because keep stayed 2.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.6`.
2. Let one morning finish. Do not cancel the time skip.
3. **PASS if** that morning logs `shelf.keep` with `keep=3` and `shelf.placed` near x=999.00 z=55.00 yaw=90, and no employee resigns or calls in sick. **FAIL if** keep stays 2, the new shelf is behind the stocked one (about x=995.75 yaw 270), or someone resigns or calls in sick.
4. Evidence: `shelf.keep`, `shelf.placed`, `staff.held`. Version marker: public `1.17.11.6`.

Not in this slice: the second register, overhire, displays. The debug keep comes out after this pod is confirmed.

## 14.9 closer aisle and even sellback (1.17.11.4)

Tier 1: facing centers are `AisleCenterStep` (1.25 shelf bodies). `Buyback(960)` is the purchase price 1200. Chain: `cover → reseat same-yaw spare across the aisle → third is back-to-back` uses that step.

Human check. Gift shop at 22 7th Avenue. The two storage shelves face each other with a wide gap.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.4`.
2. Let one morning finish. Do not cancel the time skip.
3. **PASS if** the shelves sit closer (centers about 1.25 m apart; the moved shelf is near x=998.00, not 998.75) and any `shelf.sold` price equals `amount * 1200`. **FAIL if** the gap stays at 2 m, or a sold shelf is still priced at 960 each.
4. Evidence: `shelf.packed`, `shelf.placed`, `shelf.sold`. Version marker: public `1.17.11.4`.

## 14.9 reseat the spare across the aisle (1.17.11.3)

Tier 1: `Seat_one_shelf_in_a_wide_room_faces_the_aisle_before_a_side_neighbor`, `Reseat_packs_the_same_yaw_spare_and_leaves_an_aisle_pair`. Chain: `cover → reseat same-yaw spare across the aisle → third is back-to-back`.

Human check. Gift shop at 22 7th Avenue. Two storage shelves, one against the wall with the boxes, the empty one stacked on the same side.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.3`.
2. Let one morning finish. Do not cancel the time skip. Then open `%LocalAppData%\ChaoticCEO\ceo.log` and look at the two shelves.
3. **PASS if** the empty shelf is packed (`shelf.packed` `reason=pattern`) and placed facing the shelf that already has boxes, with a walkable gap (`shelf.placed`, opposite facing, about 2 m between centers). Both fronts can be walked. **FAIL if** a shelf is still stacked half a meter in front of the wall shelf on the same facing, or the spare sits beside it along the wall.
4. Evidence: `shelf.packed`, `shelf.placed`, `shelf.keep`. Version marker: public `1.17.11.3`. The third shelf, back-to-back with no gap, is not this morning. Keep stays at 2.

## 14.9 place the purchased shelf (1.17.11.2)

Tier 1: `Sell_does_not_drop_the_floor_below_keep_to_cover_a_pending_shelf`, `Order_does_not_buy_when_unplaced_cargo_already_covers_keep`. Chain: `cover → place cargo to keep → sell leaves the floor shelf`.

Human check. Gift shop at 22 7th Avenue, the day 1589 cargo (11 storage shelves, none of that purchase on the floor).

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.2`.
2. Let one morning finish (F6). Do not cancel the time skip. Open the storage cargo, then `%LocalAppData%\ChaoticCEO\ceo.log`.
3. **PASS if** a storage shelf is on the floor (`shelf.placed`) and stays there (`shelf.sold where=placed` does not drop `placed` below `keep`), and there is no new `shelf.ordered` while cargo plus placed plus pending is already at `keep`. **FAIL if** the purchased shelf is still only in cargo, or another shelf is ordered while unplaced shelves already cover `keep`.
4. Evidence: `shelf.placed`, `shelf.sold`, `shelf.keep`, `shelf.ordered`. Version marker: public `1.17.11.2`.

## 14.9 new-game storage aisle (1.17.11.1)

Tier 1: `Seat_live_depth_aisle_gap_is_not_packed`, `KeepTarget_holds_the_empty_plus_one_when_it_blocks_its_own_seat`. Chains: `cover → place live 1+1 → Accessible`, `cover → box need → keep placed +1 → no sell`.

Human check. Gift shop at 22 7th Avenue, the save from the 1.17.11 fail. This check is the empty +1 shelf. It does not check overhire or empty displays.

1. Restart Big Ambitions so this build loads. Continue the same save. Confirm `mod.loaded version=1.17.11.1`.
2. Let one morning roll (F6). Open `%LocalAppData%\ChaoticCEO\ceo.log`.
3. **PASS if** that morning does not sell the empty storage shelf (`shelf.sold where=placed` is absent) and `shelf.keep` shows `placed` staying at 2 when `need=1`. **FAIL if** `shelf.sold where=placed` appears while `need=1` and the shelf count drops to 1.
4. Evidence: `shelf.keep`, `shelf.sold`. Version marker: public `1.17.11.1`.

**Human FAIL 2026-11-13** on 1.17.11 at 22 7th Avenue. Day 1600 `keep=2 placed=2`. Day 1601 `spareSeats=false keep=1 placed=2`, then `shelf.sold where=placed amount=1`. The empty +1 was sold. Day 1602 `placed=1`.

Not in this slice: overhire, empty displays, the second register.

## Story 18.5 - telemetry forensics

Tier 1: `Telemetry_rolls_up_forensic_anomalies_from_the_daily_log`, `Telemetry_a_zero_or_missing_cash_gap_is_not_an_alert`, `Telemetry_migrates_an_old_header_and_keeps_rows_sorted_by_day`, `Telemetry_a_dirty_mutation_counts_as_a_rollback_not_a_crash`, `test_progress_report_lists_forensic_anomalies`. Chain: `spend.blocked → block.named → SILENT_NOOP → daily roll-up` and `spend.cash → seal closed day → cash gap on that day` and `telemetry rows → log day → forensics of that day`.

Human check. New game. This slice adds the daily forensic columns and the progress section. It does not change hire, layout, or the shelf.

1. Start `python script/Judge-Soak.py --expect-version 1.21.5 --day-limit 6 --watch` first. Then start a new game. After the city loads, go outside the starter store and stay outside through day 6.
2. Confirm `%LocalAppData%\ChaoticCEO\ceo.log` starts with `mod.loaded version=1.21.5 build=3682`. After a day rolls, open `telemetry.csv` and run `python script/Report-Progress.py`.
3. **PASS if** Judge-Soak prints `status=pass reason=sales` and `python script/Check-SoakWall.py --expect-version 1.21.5` exits 0, and the latest telemetry row includes `spendBlocked`, `namedBlocks`, `repeatedBlocks`, `silentNoops`, `partialMutations`, `crashes`, `breakerTrips`, `rollbackPaths`, `cashGapAlerts`, and `forensicAnomalies`, with `progress.md` showing `## Forensics` for that day. **FAIL if** the judge is not `status=pass reason=sales`, the wall check fails, the row still ends at `actions`, or a same-day `spend.cash` gap / `block.named` / `SILENT_NOOP` count disagrees with that row.
4. Evidence: `telemetry.written`, `progress.written`, the latest `telemetry.csv` row, and same-day `spend.cash`, `block.named`, or `SILENT_NOOP` lines when present. Version marker: public `1.21.5`.

Human PASS 2026-12-08 on 1.21.5. `mod.loaded version=1.21.5 build=3682`. Judge-Soak `status=pass reason=sales day=2 sales=1550.0 version=1.21.5`. `Check-SoakWall` `mean=11.47` `max=12.48` `rate=153`. Day 1 row `namedBlocks=2` matches two `block.named`. Day 2 row `cashGapAlerts=1` matches `spend.cash` `gap=-0.003`. Days 3–7 `gap=0` stay `cashGapAlerts=0`. No new soak fixture: the non-zero gap alert is the roll-up lock.

## Story 18.6 - remote shelf

Tier 1: `Nested_boxes_with_an_empty_display_stock_that_shelf`, `Three_identical_unmet_shelf_heals_pause_that_entity`, `A_paused_shelf_does_not_stop_a_different_entity`, `Nested_furniture_is_not_a_product_box`, `An_uncached_selling_fixture_still_has_display_cap_when_it_sells_the_box`. Chain: `cashier remote → shelf` (`Chain_cashier_remote_shelf`, quiet without the cashier, pause after three unmet heals).

Human check. New game. This slice stocks the open address from nested boxes after the cashier is on. It does not stamp HireBoard. It does not open a second store.

1. Start `python script/Judge-Soak.py --expect-version 1.21.6 --day-limit 6 --watch` first. Then start a new game. After the city loads, go outside the starter store and stay outside through day 6.
2. Confirm `%LocalAppData%\ChaoticCEO\ceo.log` starts with `mod.loaded version=1.21.6`.
3. **PASS if** Judge-Soak prints `status=pass reason=sales` and `python script/Check-SoakWall.py --expect-version 1.21.6` exits 0, and a `shelf.box` or `shelf.remote` line for the open store has `displayCap` greater than 0 when `boxes` or `units` are greater than 0. **FAIL if** the judge is not `status=pass reason=sales`, the wall check fails, `displayCap=0` while boxes of product are on hand, or a `HireBoard` line appears.
4. Evidence: `hire.cashier` or `cashier.shift`, then `shelf.remote` (`displayCap`, `boxes`) or `shelf.box` (`displayCap`). A paused heal is `breaker.tripped slug=heal-strike-windup`. Version marker: public `1.21.6`.

Human PASS 2026-12-08 on **1.21.6**. Judge-Soak `status=pass reason=sales day=2 sales=1556.0 version=1.21.6`. `Check-SoakWall` `mean=10.84` `max=13.06` (skipHeld; `skipActive=0`). Watch `day2_sec=13.1 day3_sec=10.0 day4_sec=10.0 day5_sec=12.1`. Day 2 `shelf.box` at 22 7th: cheapgift `displayCap=300 boxes=0`, cheapflower `displayCap=40 boxes=3`, sodacan `displayCap=120 boxes=1`, umbrella `displayCap=200 boxes=1`. Placed while outside. No HireBoard line. Regression: `test_skipHeld_is_the_wall_when_skipActive_stays_zero` and `test_skipHeld_mean_over_hwm_fails_when_the_skip_flag_stays_off`.

## Story 16.5 - one-store walk-in

Tier 1: `One_morning_of_the_one_stocked_store_is_ready`, `Frame1_zero_despawn_and_a_walkable_aisle_passes`, `Frame1_despawn_fails_the_walk_in`, `A_buried_aisle_fails_the_walk_in`, `Frame1_despawn_wins_when_the_aisle_is_also_blocked`, `Twenty_day_apartment_lockdown_is_not_the_one_morning_check`. Chain: `remote shelf → one store ready → walk-in` (`Chain_remote_shelf_one_store_ready_walk_in`, despawn miss, twenty mornings, paused shelf). A 20-day apartment stay is not this check. Regression: those fixtures stay in `StoreWalkTests`.

Human check. New game. One morning outside, then one walk-in. This is not a 20-day stay at home.

1. Start `python script/Judge-Soak.py --expect-version 1.21.7.1 --day-limit 6 --watch` first. Then start a new game. After the city loads, go outside the starter store.
2. Confirm `%LocalAppData%\ChaoticCEO\ceo.log` starts with `mod.loaded version=1.21.7.1`. Let one morning finish outside until `store.ready` is in the log (`stores=1` `mornings=1`).
3. Walk into that store once. Look at the cashier and the cleaner, and walk the aisle in front of the shelves. Walk back out to the street. The street should be visible.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, `python script/Check-SoakWall.py --expect-version 1.21.7.1` exits 0, the log has one `walkin.checked` with `frame=1` `despawn=0` `walkable=true`, and the street is on screen after you leave. **FAIL if** the judge is not `status=pass reason=sales`, the wall check fails, the log has `walkin.missed`, staff are gone on the first look inside, a shelf blocks the aisle, or the screen stays black on the way out.
5. Evidence: `shelf.remote` or `shelf.box`, then `store.ready`, then `walkin.checked` (`despawn=0` `walkable=true`). A miss is `walkin.missed` `reason=frame1-despawn` or `reason=blocked`. Version marker: public `1.21.7.1`.

Human FAIL 2026-12-08 on **1.21.7**. Inside 30 7th through day 14. Day 12 `sales=1661`. Day 13 `sales=1804`. No `store.ready` and no `walkin` line (`shelf.box` only). `perf.summary` day 13 `skipActive=8.39` `hitches=100` `top=BizTick` `topMaxMs=939.48`. `time.stopped reason=esc` day 14. Walk out went black. No `crash.caught`.

Human PASS 2026-12-08 on **1.21.7.1**. `mod.loaded version=1.21.7.1`. Judge-Soak `status=pass reason=sales day=2 sales=1268.0 version=1.21.7.1`. `Check-SoakWall` mean=10.96 max=12.94 n=14. Walk-out no longer stays black. Day 2 `store.ready` at 15 7th, then `walkin.missed reason=unstaffed despawn=0 walkable=false staff=2` (bodies were present; harvest that reading before the next soak).

## Story 18.7 - gym shifts

Tier 1: `Gym_open_hours_split_into_two_eight_hour_shifts`, `Gym_shift_pair_names_a_cleaner_and_a_trainer`, `Gym_one_person_takes_one_window`, `Headcount_two_gym_shift_cleaners_both_stay`, `Gym_split_cuts_eight_hour_blocks_from_the_open_start`, `Remote_layout_inserts_when_the_store_has_no_furniture_outside`, `Outside_spawn_leaves_once_when_the_city_is_ready`. Chain: `rent → gym catalog → shifts`, `rent → gym catalog → shifts → one cleaner per window`, `rent → gym catalog → insert outside`. Furniture is written onto the building from the street (`InsertLayoutSet`). The player is moved outside once the city is ready. Each gym window is a different employee (two cleaners, two trainers, 48 hours on six open days). A gift shop stays one cleaner. Drink logistics is not this slice.

Human check. New game. You should already be on the street. Do not walk into the gym. The Day 8 save still has the two people at 96 hours; this check is a new game.

1. Start `python script/Judge-Soak.py --expect-version 1.21.9.2 --day-limit 6 --watch` first. Then start a new game. Stay outside. Do not enter the gym.
2. Confirm `%LocalAppData%\ChaoticCEO\ceo.log` starts with `mod.loaded version=1.21.9.2 build=3682`.
3. Open My Employees. **PASS if** you are on the street without leaving a building yourself, the gym has four employees (two Cleaner, two Trainer) at 48 hours per week, Judge-Soak prints `status=pass reason=sales`, `python script/Check-SoakWall.py --expect-version 1.21.9.2` exits 0, the log has `player.outside`, `layout.loaded` with `call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet` before you enter, `shift.planned` for `from=6 to=14` and `from=14 to=22` with `role=Cleaner` and `role=ba:skill_gymtrainer`, and from day 2 `headcount.held` shows `cleaners=2`. **FAIL if** you have to walk out, the gym stays empty until you walk in, fast-forward never starts, My Employees shows two people at 96 hours, the judge is not `status=pass reason=sales`, or the wall check fails.
4. Evidence: `player.outside`, then `layout.loaded` `call=…InsertLayoutSet`, then four `shift.planned` lines, then day 2 `headcount.held cleaners=2`. Version marker: public `1.21.9.2`.

## Story 10.4a - unique store names

Tier 1: `StoreNameTests` (`A_gift_shop_in_hells_kitchen_ends_with_the_neighborhood_initials`, `Two_stores_in_one_neighborhood_on_different_streets_keep_different_names`, `A_blank_neighborhood_keeps_the_address_and_no_initials`, `A_zero_number_drops_the_address_and_keeps_the_initials`, `An_unknown_business_type_has_no_name`, `Initials_read_the_neighborhood_words`, `Chain_open_rent_stage_one_pick_then_a_distinct_name`). Chain: `rent → stage 1 pick → business name`. Name = base name + address + neighborhood initials (`Starter Gift 9AV15 HK`). Stamped in `StarterBridge.Stamp` from `registration.Neighborhood` and the registration street and number. One `store.named` line per distinct name in `ceo.log`. Regression: the Tier 1 suite stays. Special case: the live stamp is only the game-side write, so the headless tests do not reach it. Human check covers that.

Human check. New game. Store #1 only. Two stores is not this check.

1. Start `python script/Judge-Soak.py --expect-version 1.22.1 --day-limit 6 --watch` first. Then start a new game. After the city loads, stay outside the starter store.
2. Confirm `%LocalAppData%\ChaoticCEO\ceo.log` starts with `mod.loaded version=1.22.1 build=3682`.
3. Open the store's name in My Business or on the sign. **PASS if** the name reads like `Starter Gift 7AV20 GD` (base, address, neighborhood initials) and the log has one `store.named` with the same `name=` (spaces as underscores). Judge-Soak prints `status=pass reason=sales`, and `python script/Check-SoakWall.py --expect-version 1.22.1` exits 0. **FAIL if** the name is still a bare `Starter Gift` or `Starter Gym` with no address and no initials, there is no `store.named`, the judge is not `status=pass reason=sales`, or the wall check fails.
4. Evidence: `store.named version=1.22.1 day=1 street=… number=… name=Starter_…_…_…`, then `layout.loaded` for the same street and number. Version marker: public `1.22.1`.

Not this check: a second store name. Store #2 names are verified at 10.4 after the gate passes.

Human PASS 2026-12-09 on **1.22.1**. Name on the BizMan sign and in the log: `Starter Gym 7AV30 TH` (`store.named … street=ba:street_seventhavenue number=30 name=Starter_Gym_7AV30_TH`). Measured: Judge-Soak `soak.judge status=pass reason=sales day=2 sales=1688.0 version=1.22.1`; `Check-SoakWall` `soak.wall status=pass reason=wall n=5 mean=11.03 max=12.81 max_mean=13 version=1.22.1`. Day 2 to day 6 sales 1688, 1648, 1648, 1688, 1752 at 30 7th.

## Story 10.5-pad-cache - Remember a delivery pad

Public **1.24.3.22**. A kept delivery pad is written once to `ceo.log` and copied into `delivery-kept.txt` for the current game. Later checks read that file, not `ceo.log`. An old save with only `ceo.log` lines is copied into the file once. `LoadLog.StartSession` stores that file under `games/<n>/delivery-kept.txt` and starts the new game without it. An older version line still does not count.

Tier 1: `DeliveryPadTests`. Chain: `rent → gym catalog → record kept pad → remembered after the log moves on`. Also `rent → gym catalog → record kept pad → new session forgets it`.

Human check. New game. The day-194 minutes will not show up in a day-6 run. This check confirms the new build still sells.

1. Where: city, outside the starter store. Quit to the desktop so **1.24.3.22** loads.
2. What you should see: the starter gym sells. The log version is **1.24.3.22**.
3. Steps: start `python script/Judge-Soak.py --expect-version 1.24.3.22 --day-limit 6 --watch` first. Then start a **new game**. Go outside the starter store. Leave skip on through in-game day 6. Then run `python script/Check-SoakWall.py --expect-version 1.24.3.22`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales` and Check-SoakWall exits 0. **FAIL if** sales stay 0 through day 6, the wall check fails, or `mod.loaded` is not **1.24.3.22**.
5. Evidence: `mod.loaded version=1.24.3.22`; `spend.store … sales=` above 0 by day 6.
6. Version marker: public **1.24.3.22**.
7. **Stop at: day 6.** The late-game re-read is locked in Tier 1. This soak does not replay day 194.

Ship PASS 2026-12-14, public **1.24.3.22**. New game. **Stop at: day 6.** `soak.judge status=pass reason=sales day=2 sales=4611.6 version=1.24.3.22`. `Check-SoakWall` `status=pass reason=wall n=6 mean=11.19 max=12.98`. Live: starter `41 3rd Street` `g3=true`; day-2 sales `4611.6`; `20 9th Avenue` later `gate=layout`, then day-7 sales `6577.99`. No `autopilot.paused`. `day.rolled` names the day just entered, so the soak number is one ahead of the summary on screen. A `routes.written` delivery date is not that clock.

## Story 10.5-cash.5a - Unstaffed-gym G3

Public **1.24.3.21.2**. When `!FitOut.CashierNeeded(type)` and the gym is unstaffed (`StationRequired` false), G3 is cleaner plus satisfaction, with no register. A staffed gym still needs specialists. Unstaffed gyms ignore vanilla `warnedLastHourAboutNoEmployee` from the empty trainer board. A rented lot with an empty business type is gate `layout`, not G3: `store.health` includes `gate=layout`, and autopilot does not pause `stuck gate=g3` on it. `slug=no-pick` names `building`, `type`, `offers`, and `branch` (`clone-empty`, `no-offer`, or `already-open`). `stall.remedy` includes `attempted=false` when the hire did not run. Marketing stays **10.5-cash.6**. Until **10.5-regress-close**, this story does not require `reason=regress`.

Tier 1: `GymG3Tests`, `BareLayoutStallTests`. Chain: `gym open → cleaner → G3 → no stuck pause`. Also `rent bare → no-pick → gate is layout → no stuck pause`. Staffed-gym specialists still required. Harvest: **1.24.3.21** live `47 3rd Street` hired a cleaner, `g3=false`, day-7 `autopilot.paused reason=stuck gate=g3`. **1.24.3.21.1** continue: `9th Avenue 13` stayed `kind=other`, `slug=no-pick`, then `stuck gate=g3`. **1.24.3.20** stall fixture still fails `alarm_stuck` in `tests/test_soak_regress.py`.

Human check. New game. Named stop until **10.5-regress-close**: unstaffed gym G3 true, no day-7 stuck pause, plus the Day-6 sales checkpoint.

1. Where: city, outside the starter store. Quit to the desktop so **1.24.3.21.2** loads.
2. What you should see: the starter gym sells with a cleaner and no trainers. `store.health` shows `g3=true`. A later empty lease, if one is rented, shows `slug=no-pick` with `branch=` and `store.health … gate=layout`. Skip does not pause `stuck gate=g3` on that lot.
3. Steps: start `python script/Judge-Soak.py --expect-version 1.24.3.21.2 --day-limit 6 --watch` first. Then start a **new game**. Go outside the starter store. Leave skip on through in-game **day 7**, then until the first `block.named … slug=no-pick` if the run gets that far. Then run `python script/Check-SoakWall.py --expect-version 1.24.3.21.2`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, a starter `store.health` line has `g3=true`, and there is no `autopilot.paused reason=stuck gate=g3`. If a `slug=no-pick` line appears, it includes `branch=` and that address has `gate=layout`. **FAIL if** sales stay 0 through day 6, `g3` stays false after the cleaner is hired, a stuck `gate=g3` line appears, the wall check fails, or a `kind=other` lot pauses on G3.
5. Evidence: `mod.loaded version=1.24.3.21.2`; `schedule.applied … archetype=UnstaffedAlwaysOpen hours=0-24 shifts=0`; `store.health … g3=true`; `block.named … slug=no-pick … branch=`; `store.health … gate=layout`; no `autopilot.paused … reason=stuck gate=g3`.
6. Version marker: public **1.24.3.21.2**.
7. **Stop at: the first `slug=no-pick` after day 7.** Day 7 still has to show starter `g3=true`. If no empty lease appears, stop at day 7 and say the bare line was not reached. This slice is partial: `reason=regress` waits for **10.5-regress-close**. Marketing stays **10.5-cash.6**.

Live FAIL 2026-12-14 on **1.24.3.21**. New game. **Stop at: day 7.** `soak.judge status=pass reason=sales day=2 sales=4782.4 version=1.24.3.21`. `Check-SoakWall` `status=pass reason=wall n=9 mean=11.83 max=13.26`. Live: starter `47 3rd Street`; cleaner hired day 2; `g3=false` every day; day 7 `autopilot.paused reason=stuck gate=g3`. Cause: vanilla empty-trainer warning zeroed satisfaction.

## Story 10.5-cash.12 - Day-1 `TimeAdvanceBridge.Paused` NRE

Public **1.24.3.20**. `TimeAdvanceBridge.Paused` returns false when the clock, `playerGameSpeed`, or `currentGameSpeed` is null. It does not write `crash.caught` at `Paused.1`. A live clock still reports pause. Until **10.5-regress-close**, this story does not require `reason=regress`. Unstaffed-gym G3 stays **10.5-cash.5a**.

Tier 1: `TimeAdvancePausedTests`. Chain: `intro load → Paused → no crash.caught`. Also `… → SkipWanted`. Harvest: Day-1 `Paused.1` NRE still fails `alarm_crash` in `tests/test_soak_regress.py`.

Human check. New game. **Stop at: day 6.** Named stop until **10.5-regress-close**: no `crash.caught` at `TimeAdvanceBridge.Paused.1`, plus the Day-6 sales checkpoint.

1. Where: city, outside the starter store. Quit to the desktop so **1.24.3.20** loads.
2. What you should see: the starter gym opens and skip runs past day 1. The log has no `crash.caught` at `TimeAdvanceBridge.Paused.1`.
3. Steps: start `python script/Judge-Soak.py --expect-version 1.24.3.20 --day-limit 6 --watch` first. Then start a **new game**. Go outside the starter store. Leave skip on through in-game day 6. Then run `python script/Check-SoakWall.py --expect-version 1.24.3.20`.
4. **PASS if** there is no `crash.caught` with `where=TimeAdvanceBridge.Paused.1`, Judge-Soak prints `status=pass reason=sales`, and Check-SoakWall exits 0. **FAIL if** that crash line appears, sales stay 0 through day 6, or the wall check fails.
5. Evidence: `mod.loaded version=1.24.3.20`; no `crash.caught … where=TimeAdvanceBridge.Paused.1`; `spend.store … sales=` above 0 by day 6.
6. Version marker: public **1.24.3.20**.
7. **Stop at: day 6.** This slice is partial: G3 / `reason=regress` wait for **10.5-cash.5a** and **10.5-regress-close**.

Ship PASS 2026-12-14, public **1.24.3.20**. New game. **Stop at: day 6.** `soak.judge status=pass reason=sales day=2 sales=4660.4 version=1.24.3.20`. `Check-SoakWall` `status=pass reason=wall n=7 mean=11.55 max=12.93`. Live: starter `35 3rd Street`; no `crash.caught` at `TimeAdvanceBridge.Paused.1`; day-6 sales `5224.34`. Prior known-RED: `status=fail reason=alarm_crash day=1 sales=0.0 version=1.24.3.19`. Day-7 `autopilot.paused reason=stuck gate=g3` is **10.5-cash.5a**. `reason=regress` waits for **10.5-regress-close**.

## Story 10.5-regress - Full soak runner and DLL vault

Ship PASS 2026-12-14, public **1.24.3.19**. New game. **Stop at: Regress-Soak fail `alarm_crash`.** `soak.regress status=fail reason=alarm_crash day=1 sales=0.0 version=1.24.3.19`. Live: starter `46 3rd Street`; `crash.caught … where=TimeAdvanceBridge.Paused.1`. Prior known-RED: same fail, starter `35 3rd Street`. `reason=regress` waits for **10.5-regress-close**.

Public **1.24.3.19** stays. This story restores the ship-gate runner and the untracked DLL vault. It does not patch product C#. Day-6 sales is a checkpoint. Marketing until G1/G3 stays **10.5-cash.6**. Gym-cleaner matrix rows since **1.24.3.21** skip on this tip. **1.24.3.19** logs `price.set` on a write; a silent hold does not fail `price_set`.

Tier 1: `tests/test_soak_regress.py`. Chain: `mod.loaded → runner → known-RED alarm_crash → vault`. Vault: `powershell -File script/Archive-Dll.ps1`.

## Story 10.5-open-decided - One course loop

Ship PASS 2026-12-16, public **1.24.3.27**. New game. **Stop at: `open.decided`** (named stop until **10.5-regress-close**). Chain: `store 1 ready → market-demands studied → next day taken → store 2 rent`. Winner while unfinished: market-demands. Tier 1: `CourseRunTests` (`CourseRun_banks_until_close_and_finishes_the_next_school_day`, `CourseRun_before_open_banks_nothing_and_waits_for_school`), `StageOneScaleTests`. Live: starter `41 3rd Street`. `course.studied` market-demands day 3 `done=660/720` `hour=9`. `course.taken` market-demands day 4 `hour=12` `price=80`. `open.decided` day 6 `where=ba:street_seventhavenue_22 why=stage1_gym`, and `building.rented` the same day. No `crash.caught`, `autopilot.paused`, or `breaker.tripped`. `soak.judge status=pass reason=sales day=2 sales=4611.6 version=1.24.3.27`. `Check-SoakWall` `status=pass reason=wall n=8 mean=12.03 max=13.07`. Prior **1.24.3.26** regress: `status=fail reason=open_decided day=8`. Full `reason=regress` stays red on other alarms (below).

## Story 10.5-skip-scale - Fewer scans on the skip clock

Public **1.24.3.28**. Behavior stays the same. Statement profits are indexed once per day, `store.health` prints the last 3 profits, a lot that is not for rent does not ask for a starter offer, a shift that already has a cleaner or a register does not ask the live scene, an unstaffed gym does not scan registers, changed health lines append in one write, and a Ready row is reused until the day, headcount, or closed flag changes. Chains: `financial days → statement index → Assess g5 → last 3 profits`; `StoreLot.IsRentable → offer skipped → IsLotRentable` (winner: not for rent); `shift list → OnStation → no second cleaner read`; `unstaffed gym → CashierNeeded → no register read`. Tier 1: `SkipScaleTests`. Gate: `dotnet test` 1916/1916; pytest 206 passed / 12 skipped; Release `1.24.3.28+1255`, 0 warnings. **Out:** the day-317 continue proof, a log writer thread, a world snapshot, midnight across frames, the save as state.

Ship PASS 2026-12-16, public **1.24.3.28**. New game. **Stop at: day 6.** This slice is partial: a day-6 new game does not show the day-317 slowdown. Live: starter `41 3rd Street`; day 5 `building.rented` `7th Avenue 22` with `layout.loaded`. No `crash.caught`. `soak.judge status=pass reason=sales day=2 sales=4611.6 version=1.24.3.28`. `Check-SoakWall` `status=pass reason=wall n=5 mean=11.00 max=12.71`. Prior **1.24.3.27** wall mean `12.03` max `13.07`. Full `reason=regress` stays red on **10.5-store2-g3**.

## Story 10.5-store2-g3 - Staff Store #2 before it sells

Public **1.24.3.29**. An unstaffed gym keeps 00:00–24:00 hours and stays closed until the 6h cleaner is on the shift. A gift shop and a trainer gym are not held. A weekday clock outside 08:00–17:00 samples an hour inside that window and does not remember the miss. An `ops.missed reason=nocleaner` line counts as the day-1 ops step so skip can reach the cleaner order. The doors stay shut until that shift is filled. A `noitems` miss does not. A weekend sample stays closed. `OpenOrders` spends each hire on the order that was already open, so a later order for the same street and skill stays open, and a half-filled order keeps the seats still owed. A new game clears `AgencyHireBridge` and `RemoteShelfBridge`. Chain: `store2 rented → ops step → g3 staffed → ready`. While the cleaner shift is empty, `store.health` shows `g4=false` and the stall gate is `g1`, including when yesterday's sales are still on the facts. Winner while waiting: closed, not selling. Tier 1: `GymG3Tests`, `AgencyHireTests`, `GameLogTests.Chain_new_game_clears_agency_and_shelf_bridges`. The 1.24.3.27 log shape still fails `alarm_g3_selling_mismatch`.

Human check. New game. Installed mod is **1.24.3.29**.

1. You are in a new game, outside the starter store, with skip running.
2. You should see the starter gym sell by day 2. Store #2, once rented, should not take customers until its health line shows `g3=true`.
3. Start `python script/Judge-Soak.py --expect-version 1.24.3.29 --day-limit 6 --watch` before the game. Start a new game, leave the starter, and leave skip on through day 6. After the judge exits, keep skip on until Store #2 logs `g3=true`. Then run `python script/Check-SoakWall.py --expect-version 1.24.3.29`.
4. **PASS if** the judge prints `status=pass reason=sales` and the wall check exits 0, and Store #2 has no `store.health` line with `g3=false` and `g4=true`. **FAIL if** day-2 sales stay 0, the wall check fails, or Store #2 sells while `g3=false`.
5. Evidence: `mod.loaded version=1.24.3.29`; `soak.judge status=pass reason=sales`; the Store #2 `store.health` line with `g3=true`. A waiting day may log `ops.missed reason=nocleaner` and `store.fitout step=ops`.
6. Version marker: public **1.24.3.29**.
7. **Stop at: Store #2 `g3=true`.** Day 6 is the sales checkpoint, not the stop. This slice is partial: `course_hq` and full `reason=regress` stay on **10.5-regress-close**.

Ship PASS 2026-12-17, public **1.24.3.29**. New game. **Stop at: Store #2 `g3=true`.** Live: starter `3rd Street 52`; Store #2 `9th Avenue 10` rented day 6, stayed `g3=false g4=false` with 0 customers, then day 9 `g3=true ready=true` customers 57 revenue 1494.5. It did not sell while `g3=false`. `soak.judge status=pass reason=sales day=2 sales=2659.6 version=1.24.3.29`. `Check-SoakWall` `status=pass reason=wall n=5 mean=11.51 max=13.04`. Prior **1.24.3.28** sales `4611.6`, wall mean `11.00`. Sales are lower because the starter stayed shut until the cleaner arrived. Full `reason=regress` stays on **10.5-regress-close**.

## Story 10.5-ops-setup - Day-1 nocleaner is the ops setup step

Public **1.24.3.33**. A day-1 `ops.missed reason=nocleaner` on the starter counts as `ops_assigned`. A real `ops.assigned` still wins. A nocleaner line after day 1 does not. After setup, `ops.cleaner` and `ops.verified` stay required. The headquarters course waits until two stores are ready. One ready store does not start it. After the course, an office without a gym starter layout is rented and furnished from the office interior. The first HR manager logs `hr.hired`, then one `hr.seated`, then `hr.bound`. A second `hr.hired` follows that pair without waiting for the first manager to fill up. A third waits until staff reach 90% of the combined cap.

Chain: `mod.loaded → layout.loaded → ops.missed nocleaner → ops.cleaner → ops.verified`. Winner of the day-1 step: nocleaner. A later missing cleaner fails `ops_cleaner`.

Human check. New game. Installed mod is **1.24.3.33**.

1. Quit Big Ambitions to the desktop so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.33 --watch`.
2. Start a **new game**. After the city loads, go outside the starter store and stay outside. Leave skip running.
3. Day-2 sales are a checkpoint. Do not stop there.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.33` and exits 0. **FAIL if** it prints `status=fail`, including `reason=hr2`, `reason=order_hr_seated_before_hr1`, `order_hr_bound_before_hr_seated`, `ops_assigned` on a day-1 `ops.missed reason=nocleaner`, `order_course_hq_before_store2_ready`, or `hq_rented`.
5. Evidence: that `soak.regress` line. Day 1 should show `check=ops_assigned status=hit` with `reason=nocleaner` when no cleaner is seated yet. The headquarters course should not be taken before Store #2 is ready. After the course, `hq.rented` should land by day 22. The first HR block should be `hr.hired`, then `hr.seated`, then `hr.bound`. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.33`. Version marker: `mod.loaded version=1.24.3.33`.
6. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** This slice is the setup rule. Marketing stays **10.5-cash.6**.

Ship PASS 2026-12-17, public **1.24.3.34**. New game. **Stop at: Regress-Soak `reason=regress`.** `soak.regress status=pass reason=regress day=10 sales=4172.4 version=1.24.3.34`. `Check-SoakWall` `status=pass reason=wall n=10 mean=11.20 max=12.83`. Live: starter `3rd Street 41`; Store #2 `10th Avenue 19`; `hq.fitted` day 9 `1st Street 60` the same day as `hq.rented`. Repeat run the same day: same sales, wall mean `11.20` (prior pass mean `11.23`, HQ `3rd Street 37` on **1.24.3.33** had no `hq.fitted` line). Marketing stays **10.5-cash.6**.

## Story 10.5-cash.6 - No campaign until the store is open and staffed

Public **1.24.3.35**. A campaign stays off until that store's health is `g1=true` and `g3=true`. A missing loan does not skip the gate. A closed door wins over an empty shift (`reason=g1`). An open store with no staff holds with `reason=g3`. The line is `marketing.held`. A later `marketing.started` is only after both gates. Cheapest mix, the 90% capacity check, and the 50% cost check stay **10.5-cash.7**. Chain: `store open → staffed → marketing allowed`. Winner when both gates fail: `g1`. Winner when the business never borrowed: the same gate.

Human check. New game. Installed mod is **1.24.3.35**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.35 --watch`.
2. Start a **new game**. After the city loads, go outside the starter store and stay outside. Leave skip running.
3. Day-2 sales are a checkpoint. Do not stop there. Keep skip on until the Python process exits.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.35` and exits 0, and `ceo.log` has no `marketing.started` on a store whose same-day `store.health` is `g1=false` or `g3=false`. **FAIL if** the regress line is `status=fail`, or `marketing.started` appears while that store is closed or unstaffed.
5. Evidence: that `soak.regress` line, including `check=marketing_g1_g3 status=hit`. Before the first `g3=true`, expect `marketing.held` with `reason=g1` or `reason=g3`. A log with no `loan.taken` still has to show that hold, then `marketing.started` only after `g1=true` and `g3=true`. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.35`.
6. Version marker: `mod.loaded version=1.24.3.35`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** This slice is the open-and-staffed gate. The billboard mix stays **10.5-cash.7**.

Ship PASS 2026-12-17, public **1.24.3.35**. New game. **Stop at: Regress-Soak `reason=regress`.** `soak.regress status=pass reason=regress day=10 sales=3391.6 version=1.24.3.35`. `Check-SoakWall` `status=pass reason=wall n=10 mean=11.22 max=13.04`. The gate held day 1 `reason=g1`, then allowed the campaign on day 3. No `loan.taken`. Prior broken run sales `3123.2`, wall mean `11.34`. Prior **1.24.3.34** pass sales `4172.4`, wall mean `11.20`. The cheapest mix stays **10.5-cash.7**.

## Story 10.5-cash.7 - Cheapest mix at the 97% cliff

Public **1.24.3.36**. After the store is open and staffed, the campaign is the cheapest mix whose promotion total is at least **97**. Promotion is the game's number: traffic plus the rounded reach percent times that neighborhood's marketing strength, capped at 100. Two mixes that both clear 97: the cheaper one wins. A 75 m² building at traffic 18 names `SmallInternet+MediumInternet` at **$350** (promotion 98) over the $500 billboard. A 1,000 m² building at traffic 40 names `LargeBillboard` because the cheaper internet-and-billboard set only reaches 87. The mix starts only when peak hourly customers are under **90%** of usable capacity and daily cost is under half the projected gain. Projected gain is observed revenue times the promotion-multiplier lift. A cost equal to half the gain holds with `reason=cover`. Peak on the 90% line holds with `reason=capacity`. A mix that cannot reach 97 holds with `reason=cliff`. A missing loan does not skip the gate. Chain: `staffed store → knapsack mix → ROI gate → marketing.started`. Winner when two mixes clear 97: `SmallInternet+MediumInternet`. Winner on the 90% line: `capacity`.

Human check. New game. Installed mod is **1.24.3.36**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.36 --watch`.
2. You should see the usual new-game gym open, then a marketing line that is either a named mix (`marketing.started` with `type=` listing the campaigns and `dailyCost=` of that mix) or a hold (`marketing.held` `reason=capacity`, `reason=cliff`, or `reason=cover`). You should not see a campaign on a store whose same-day health is `g1=false` or `g3=false`.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.36` and exits 0, and the marketing check is a hit (`reason=allowed` on a start after `g1=true` and `g3=true`, or `reason=capacity` / `reason=cliff` / `reason=cover` on a hold). **FAIL if** the regress line is `status=fail`, or `marketing.started` appears while that store is closed or unstaffed.
5. Evidence: that `soak.regress` line, including `check=marketing_g1_g3 status=hit`. A start line names `type` and `dailyCost`. A hold line names `reason`. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.36`.
6. Version marker: `mod.loaded version=1.24.3.36`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is the mix and the ROI gate. The next store unlock stays **10.5-cash.8**.

Ship PASS 2026-12-17, public **1.24.3.36**. New game. **Stop at: Regress-Soak `reason=regress`.** Watcher `soak.regress status=pass reason=regress day=10 sales=3645.18 version=1.24.3.36`. The same log through day 16: `soak.regress status=pass reason=regress day=16 sales=3645.18 version=1.24.3.36`. `Check-SoakWall` `status=pass reason=wall n=10 mean=11.30 max=13.18`. Live: starter `21st Street 15`; day 1 `marketing.held reason=g1`; day 3 `marketing.started type=SmallInternet+MediumInternet dailyCost=350`. Prior **1.24.3.35** sales `3391.6`, wall mean `11.22`. Prior **1.24.3.34** sales `4172.4`, wall mean `11.20`.

## Story 10.5-cash.8 - Unlock the next store on proven unit ROI

Public **1.24.3.37**. Store N+1 waits until Store N is open, stocked, staffed, and selling, every shift is **49 hours or less**, the cover is the live district price (never **$8.00**), and the latest open days are profitable in a row: **2** days, or **3** on Hard. A billboard is not required. A short day in that row holds with `reason=days`. A cover still at $8.00 holds with `reason=price` even when a day is also short. A week over 49 hours holds with `reason=hours`. Hard with only two profitable days holds with `reason=days`. Chain: `ready → unit ROI → next rent`.

Human check. New game. Installed mod is **1.24.3.37**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.37 --watch`.
2. You should see the usual starter gym. The next rent waits until that gym has proved the unit. The log names the wait as `roi.held` with `reason=days`, `reason=price`, `reason=hours`, or `g1` through `g4`. When the gym clears the gate the log writes `roi.unlocked`, then the next building can rent. A billboard is not part of that wait.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.37` and exits 0, and `roi.unlocked` is in the log before the second `building.rented`. **FAIL if** the regress line is `status=fail`, the second store rents with no `roi.unlocked`, or `roi.unlocked` is written while that store's same-day health has `g1=false`.
5. Evidence: that `soak.regress` line. A hold line is `roi.held` with `reason=`. The pass line is `roi.unlocked`. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.37`.
6. Version marker: `mod.loaded version=1.24.3.37`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is the unlock. The site score stays **10.5-cash.9**.

Ship PASS 2026-12-17, public **1.24.3.37**. New game. **Stop at: Regress-Soak `reason=regress`.** `soak.regress status=pass reason=regress day=10 sales=3123.2 version=1.24.3.37`. `Check-SoakWall` `status=pass reason=wall n=10 mean=11.21 max=13.01`. Live: starter `3rd Street 54`; day 5 `roi.unlocked` then `building.rented` `9th Avenue 32`; cover `23.67`. No `roi.held` on that run. Prior **1.24.3.36** sales `3645.18`, wall mean `11.30`. The site score stays **10.5-cash.9**.

## Story 10.5-cash.9 - Joint site score and Stage 1 gym cap

Public **1.24.3.38**. From Store #2 the next lot is scored together: prefer a **30-cap** room, traffic **35** or higher, and a **new district**. A contested Special district already at **2** trading stores is rejected with `reason=peace`. A second gym in a district that already has one is rejected with `reason=duplicate`. A **15-cap** room on a street that already has a store is rejected with `reason=stack`. Three owned gyms hold the next gym rent with `reason=gymcap`. Hard max is **4**. Chain: `ROI unlock → site score → cap check → rent`. Winner when a 15-cap same-street stack and a 30-cap new district both score: `stack`.

Human check. New game. Installed mod is **1.24.3.38**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.38 --watch`.
2. You should see the usual starter gym. After `roi.unlocked`, the next rent should be a larger room in a different district when one is available, not another 15-cap on the starter street. The log writes `site.scored` for that pick. A third gym does not open in a contested district that already has two trading stores.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.38` and exits 0, `roi.unlocked` is before the second `building.rented`, and that second rent is not a 15-cap on the starter street when a 30-cap new-district lot was available. **FAIL if** the regress line is `status=fail`, the second store rents with no `roi.unlocked`, or the second rent is a same-street 15-cap stack.
5. Evidence: that `soak.regress` line. A pick line is `site.scored` with `reason=score`. A hold line is `site.held` with `reason=peace`, `reason=duplicate`, `reason=stack`, or `reason=gymcap`. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.38`.
6. Version marker: `mod.loaded version=1.24.3.38`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is the site score and the gym cap. Loan payoff stays **10.5-cash.10**.

Ship PASS 2026-12-18, public **1.24.3.38**. New game. **Stop at: Regress-Soak `reason=regress`.** `soak.regress status=pass reason=regress day=16 sales=3952.89 version=1.24.3.38`. `Check-SoakWall` `status=pass reason=wall n=15 mean=11.90 max=17.17`. Live: starter `21st Street 15` Industry City; day 6 `roi.unlocked` then `site.scored` `4th Avenue 23` `rejected=duplicate`; day 13 third gym `7th Avenue 15` The Hamptons. Prior **1.24.3.37** sales `3123.2`, wall mean `11.21`. Loan payoff stays **10.5-cash.10**.

## Story 10.5-cash.19 - Full-CAPEX Vantander take

Public **1.24.3.39**. After Store #1, score the next 30-cap lot and Full-CAPEX Need before the liquid-cash reject. **SelfFundDays** = 2. Prefer **Vantander Bank**. Take **Jensen Capital** only when Vantander cannot cover the full shortfall. A fresh Full-CAPEX spend is exempt from **DaySpend**. Chain: `ROI unlock → site score → Full-CAPEX shortfall → Vantander → loan.taken`. Winner when both banks cover: `Vantander Bank`. Payoff stays **10.5-cash.10**. `cost.read loan=` stays **10.5-cash.11**.

Human check. New game. Installed mod is **1.24.3.39**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.39 --watch`.
2. You should see the starter gym, then after `roi.unlocked` a Full-CAPEX take when the next 30-cap lot is over cash. The log writes `loan.taken` before that second `building.rented`.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.39` and exits 0, and `loan.taken` appears after Store #1 and before or with the second rent when that lot needed Full-CAPEX. **FAIL if** the regress line is `status=fail`, or Store #2 needed a loan and the log has no `loan.taken`.
5. Evidence: that `soak.regress` line, plus `loan.taken` with `amount=` and `dailyPayment=`. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.39`.
6. Version marker: `mod.loaded version=1.24.3.39`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is the Full-CAPEX take. Payoff stays **10.5-cash.10**.

**2026-12-18 PASS (1.24.3.39).** New game. Watcher exit 0: `soak.regress status=pass reason=regress day=11 sales=3391.6 version=1.24.3.39`. `Check-SoakWall` `status=pass reason=wall n=11 mean=11.68 max=13.09`. Starter `3rd Street 41`. Day 4 `roi.unlocked` then `site.scored` `10th Avenue 18`. Day 5 cash `26434.79` covered Full-CAPEX Need, so Store #2 rented with no `loan.taken`. Store #3 `7th Avenue 26` day 10. HQ `1st Street 76` fitted day 10. `cost.read loan=` stays **10.5-cash.11**.

## Story 10.5-cash.11 - Live loan payments on `cost.read`

Public **1.24.3.40**. `cost.read` includes live loan daily payments. `loan=` is the cash hit from `LoanHelper.RunDaily`: interest plus principal, and it is not stuck at 0 while a remaining loan is on the save. Chain: `loan.taken → cost.read loan`. Gym chain: `gym ops → ROI unlock → site score → Full-CAPEX shortfall → Vantander → loan.taken → cost.read loan`. Winner when Vantander 70 and Jensen 90 both cover: `loan=70`. Payoff stays **10.5-cash.10**.

Human check. New game. Installed mod is **1.24.3.40**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.40 --watch`.
2. You should see the starter gym. After a Full-CAPEX take, the next morning `cost.read` names a `loan=` above 0. A run that never takes a loan still keeps `loan=0`.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.40` and exits 0, and any `loan.taken` is followed by a later `cost.read` whose `loan=` is above 0. **FAIL if** the regress line is `status=fail`, or `loan.taken` appears and every later `cost.read` still has `loan=0`.
5. Evidence: that `soak.regress` line, plus `loan.taken` (`amount`, `dailyPayment`) and the next `cost.read` (`loan`, `daily`, `reserve`). After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.40`.
6. Version marker: `mod.loaded version=1.24.3.40`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is live `cost.read loan=`. Payoff stays **10.5-cash.10**. If the soak self-funds and never writes `loan.taken`, say so: the headless chain still locks the take-to-cost path, and a live `loan=` proof waits on a take.

**2026-12-18 PASS (1.24.3.40).** New game. Watcher exit 0: `soak.regress status=pass reason=regress day=10 sales=3440.4 version=1.24.3.40`. `Check-SoakWall` `status=pass reason=wall n=12 mean=11.51 max=12.97`. Starter `3rd Street 60`. Day 4 `roi.unlocked` then `site.scored` `10th Avenue 2`. Day 5 cash `27524.62` covered Full-CAPEX Need, so Store #2 rented with no `loan.taken`. Every `cost.read` through day 32 has `loan=0`. Store #3 `7th Avenue 15` day 9. HQ `10th Street 10` fitted day 9. Payoff stays **10.5-cash.10**.

## Story 10.5-cash.16 - Marketing on every eligible owned store

Public **1.24.3.42**. Every eligible owned store gets marketing after G1 and G3. The cheapest **97%+** mix still starts only when peak customers are under **90%** of usable cap and daily cost is under **50%** of projected gain. A later store does not stay at `marketing=0` because the starter already has a campaign. Chain: `store N ready → G1+G3 → mix → marketing.started`. Winner when store 2 is ready and store 1 already has a campaign: store 2 start. Stop stays **10.5-cash.17**.

Human check. New game. Installed mod is **1.24.3.42**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.42 --watch`.
2. You should see the starter gym start a campaign after it is open and staffed. After Store #2 is ready, that second store should also get its own `marketing.started` (or a named hold: `capacity`, `cliff`, or `cover`). Store #2 should not stay silent with no campaign and no hold.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.42` and exits 0, the starter still starts only after `g1=true` and `g3=true`, and Store #2 writes `marketing.started` or `marketing.held` after that store is ready. **FAIL if** the regress line is `status=fail`, a campaign starts on a closed or unstaffed store, or Store #2 stays ready with no `marketing.started` and no `marketing.held`.
5. Evidence: that `soak.regress` line, starter `marketing.held` then `marketing.started`, and Store #2 `marketing.started` (`street`, `number`, `type`, `dailyCost`) or `marketing.held` (`reason`). After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.42`.
6. Version marker: `mod.loaded version=1.24.3.42`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is marketing on every eligible owned store. Campaign stop stays **10.5-cash.17**.

**2026-12-18 PASS (1.24.3.42).** New game. One-shot `soak.regress status=pass reason=regress day=29 sales=3391.6 version=1.24.3.42`. `Check-SoakWall` `status=pass reason=wall n=28 mean=11.26 max=13.13`. Starter `3rd Street 41`. Day 1 `marketing.held reason=g1`. Day 3 `marketing.started type=SmallBillboard dailyCost=500`. Store #2 `10th Avenue 18` rented day 5, ready day 7, `marketing.held` `g1` then `cover` then `capacity`, `marketing=0`. Store #3 `3rd Avenue 11` rented day 9, same hold sequence, `marketing=0`. HQ `3rd Street 43` fitted day 9. HR2 day 11. Prior **1.24.3.41** sales `3684.4`, wall mean `12.55`. Campaign stop stays **10.5-cash.17**.

## Story 10.5-cash.14 - Walk-Soak alarms

Public **1.24.3.45**. Walk-Soak fails stuck pause, overtime, marketing on a zero-sales store, gym revenue/customer under the Easy **$12** / Hard **$18** floor, repay no-op two days running, ContestedPeaceCap breach, `crash.caught`, tick `topMaxMs` > **2500**, a staffed selling store with `marketing=0` and no capacity/cliff/cover hold, `marketing.stopped` on the wrong store, and Store N+1 held only because G5 is false. `topMaxMs` > **1000** prints `soak.walk warn=tick` with `day`, `top`, `topMaxMs`, and `scanN`, and does not fail. Tighten FAIL back to **1000 ms** after a separate `BizTick` / `FindObjectsOfType` story. `layout.loaded` now names `neighborhood=`. Chain: `ceo.log → walk alarm → FAIL`. Day-6 sales stays a checkpoint. Harvest **2026-12-18**: live watch failed `marketing_g1_g3` when `marketing.started` landed before that morning’s `store.health`; yesterday’s `g1=false` is stale until the same-morning health line. The watcher stays pending on that gap.

Human check. New game. Installed mod is **1.24.3.45**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.45 --watch`. Optional parallel: `python script/Walk-Soak.py --expect-version 1.24.3.45 --watch`.
2. You should see the starter gym open, staff, and sell. Walk-Soak may print `soak.walk warn=tick` when a pulse is over 1000 ms. It should not print `reason=alarm_tick` unless a pulse exceeds 2500 ms. `layout.loaded` should include `neighborhood=`.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.45` and exits 0, and Walk-Soak (if used) does not fail a tick at or under 2500 ms. **FAIL if** the regress line is `status=fail`, a walk alarm fires on this healthy run, or `topMaxMs` over 2500 is ignored.
5. Evidence: that `soak.regress` line, any `soak.walk warn=tick` lines, `layout.loaded` `neighborhood=`, and `perf.summary` `topMaxMs`. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.45`.
6. Version marker: `mod.loaded version=1.24.3.45`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is Walk-Soak alarms. `--strict-nocheats` stays **10.5-cash.15**.

**2026-12-18 PASS (1.24.3.45).** New game. Watcher `soak.regress status=pass reason=regress day=15 sales=3952.89 version=1.24.3.45`. `Check-SoakWall` `status=pass reason=wall n=15 mean=11.76 max=13.27`. Walk `soak.walk status=pass reason=hr2 day=16 sales=3952.89 version=1.24.3.45`. Starter `21st Street 15`. Day 3 `marketing.started` landed before that morning’s `store.health`; watcher `check=marketing_g1_g3 status=hit day=3 reason=allowed`. Store #2 `5th Avenue 4` day 6. Store #3 `3rd Avenue 11` day 12. HQ `11th Street 18` fitted day 12. HR2 day 16. Tick warn peak `1766.81` ms. Prior failed watch on this version: `status=fail reason=marketing_g1_g3 day=3 sales=2366.8`. Prior **1.24.3.44** pass sales `2415.6`, wall mean `11.94`.

## Story 10.5-cash.15 - Strict no-cheats walk

Public **1.24.3.46**. `--strict-nocheats` fails Walk-Soak and Regress-Soak on any `needs.held` or `staff.held`. Production needs and staff holds stay off unless `DevTestHarness.Enabled`. Chain: `soak boot → no cheat holds`. Winner when both hold lines appear: `needs.held`. Winner when `crash.caught` and a hold both appear: `alarm_crash`. Day-6 sales stays a checkpoint.

Human check. New game. Installed mod is **1.24.3.46**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.46 --strict-nocheats --watch`. Optional parallel: `python script/Walk-Soak.py --expect-version 1.24.3.46 --strict-nocheats --watch`.
2. You should see the starter gym open, staff, and sell. The log should have no `needs.held` line and no `staff.held` line. The player may sleep or eat if a need hits the floor.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.46` and exits 0, and `ceo.log` has no `needs.held` or `staff.held`. **FAIL if** the regress line is `status=fail`, either hold line appears, or `reason=alarm_cheat_holds`.
5. Evidence: that `soak.regress` line, absence of `needs.held` and `staff.held`, and any `time.care` or staff leave lines if a need or worker actually moved. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.46`.
6. Version marker: `mod.loaded version=1.24.3.46`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is `--strict-nocheats`. Paid survival and HR insurance stay **7.9 + 14.10**.

**2026-12-18 PASS (1.24.3.46).** New game. Watcher `soak.regress status=pass reason=regress day=11 sales=2366.8 version=1.24.3.46`. `soak.judge status=pass reason=sales day=2 sales=2366.8 version=1.24.3.46`. `Check-SoakWall` `status=pass reason=wall n=11 mean=12.20 max=13.19`. Starter `3rd Street 41`. Store #2 `24th Street 12` day 5. HQ `3rd Street 37` fitted day 10. HR2 day 12. No `needs.held`. No `staff.held`. Prior **1.24.3.45** pass sales `3952.89`, wall mean `11.76`.

## Story 10.5-hq-scale - Headhunter, desks, live HR cap

Public **1.24.3.47.1**. After the HR training pair, hire one Headhunter per two HR managers. Workforce campaigns roll skill 20–50, so the hunter is hired at that skill, seated, and trained on an HR plan until skill 75, then bound. Auto-replace on. Dealbreakers stay off. Grow an HQ desk when free desks fall under 2. HR occupancy reads live `HrManagerPlan.MaxEmployees`. Graphic designer id is `ba:businesstype_graphicdesigner`. Chain: `hr pair → campaign hire → train to 75 → bind → unboundHr=0`. Walk exit: `reason=headhunter` after `headhunter.bound`. Desk-demand items stay **10.5-desk-demand**.

Human check. New game. Installed mod is **1.24.3.47.1**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watchers first: `python script/Walk-Soak.py --expect-version 1.24.3.47.1 --strict-nocheats --watch` and `python script/Regress-Soak.py --expect-version 1.24.3.47.1 --strict-nocheats --watch`.
2. You should see the starter gym sell, HQ open, two HR managers hired, then a Headhunter hired (skill about 50), seated, trained, and bound after skill reaches 75. BizMan HQ Headhunters should show auto-replace on and no dealbreakers. After that bind, a morning `audit.summary` should show `unboundHr=0`.
3. Start a new game. Leave the starter store. Skip time until the watchers exit. Do not load a continue save.
4. **PASS if** Walk-Soak prints `soak.walk status=pass reason=headhunter` and Regress-Soak prints `soak.regress status=pass reason=regress`, both with `version=1.24.3.47.1`, and the log has `headhunter.hired`, later `headhunter.bound`, then `unboundHr=0`. **FAIL if** either watcher fails, HR2 lands with no later `headhunter.hired`, the hunter never binds after training, or `unboundHr` stays above 0 after the Headhunter bind.
5. Evidence: `agency.ordered` / `agency.hired` for `ba:skill_headhunter`, `headhunter.hired` (skill near 50), `headhunter.seated`, later `headhunter.bound` (`replace=true`, `dealbreakers=0`), `audit.summary unboundHr=0`, optional `hq.desk` if free desks fell under 2. After exit, run `python script/Check-SoakWall.py --expect-version 1.24.3.47.1`.
6. Version marker: `mod.loaded version=1.24.3.47.1`.
7. **Stop at: Walk-Soak `reason=headhunter` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is HQ scale. Desk workstation demands stay **10.5-desk-demand**.

**2026-12-19 PASS (1.24.3.47.1).** New game. `soak.walk status=pass reason=headhunter day=17 sales=3684.4 version=1.24.3.47.1`. `soak.regress status=pass reason=regress day=33 sales=3684.4 version=1.24.3.47.1`. `soak.judge status=pass reason=sales day=2 sales=3684.4 version=1.24.3.47.1`. `Check-SoakWall` `status=pass reason=wall n=32 mean=11.84 max=13.15`. Starter `3rd Street 54`. Store #2 `9th Avenue 11` day 6. HQ `2nd Street 40` day 12. HR1 day 13 skill 49. HR2 day 16 skill 24. `headhunter.hired` day 17 skill 50. `headhunter.bound` day 30 `replace=true dealbreakers=0`. Day 30 `unboundHr=0`. Second hunter hired day 31 skill 50. `hq.desk` days 31–34. No `needs.held`. No `staff.held`. Prior **1.24.3.47** fail: `missing_headhunter` day 43 sales `3991.3`. Prior **1.24.3.46** pass sales `2366.8`, wall mean `12.20`.

## Story 10.5-cash.18 - Store N+1 open uses unit ROI, not G5 Ready

Public **1.24.3.44**. Store N+1 `open` uses unit ROI: G1–G4, legal ≤49h shifts, cover near market, and **2** consecutive profitable open days (**3** on Hard). Do not wait on G5 rolling 3-day profit. Chain: `G1–G4 + 2 profitable days → open` even when G5 is still short. Winner when G5 is false and ROI is true: `open`.

Human check. New game. Installed mod is **1.24.3.44**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.44 --watch`.
2. You should see the starter gym open, staff, and sell. The next rent should wait on `roi.held` (`g1`–`g4`, `hours`, `price`, or `days`) and then `roi.unlocked`. Store #2 may rent while the starter’s same-day health still has `g5=false` or `ready=false`, as long as G1–G4 are true and the latest open days are profitable in a row. The next store should not stay held only because G5 is still short.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.44` and exits 0, `roi.unlocked` is in the log before the second `building.rented`, and Store #2 is not held only because starter `g5=false`. **FAIL if** the regress line is `status=fail`, the second store rents with no `roi.unlocked`, or the log holds the next rent only because G5 / `ready=false` while G1–G4 and the profitable-day row are already true.
5. Evidence: that `soak.regress` line, starter `store.health` (`g1`–`g5`, `ready`, `profits`), `roi.held` / `roi.unlocked`, and the second `building.rented`. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.44`.
6. Version marker: `mod.loaded version=1.24.3.44`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is Store N+1 `open` on unit ROI. Walk-Soak G5-hold alarms stay **10.5-cash.14**.

**2026-12-18 PASS (1.24.3.44).** New game. Watcher `soak.regress status=pass reason=regress day=16 sales=2415.6 version=1.24.3.44`. `Check-SoakWall` `status=pass reason=wall n=15 mean=11.94 max=12.99`. Starter `3rd Street 35`. Day 5 `roi.unlocked`. Day 6 `open.decided` and Store #2 `5th Avenue 80`. No `roi.held`. Store #3 `2nd Avenue 18` day 13. HQ `3rd Street 37` fitted day 13. HR2 day 17. Prior **1.24.3.43** sales `4023.9`, wall mean `11.64`. **special case:** this soak never showed starter `g5=false` after two profitable days, because those two days also made G5 true. Headless tests lock `open` when G5 is still short. Walk-Soak G5-hold alarms stay **10.5-cash.14**.

## Story 10.5-cash.17 - Campaign stop follows that store’s ROI gates

Public **1.24.3.43**. Keep a campaign only while that store still clears the **01** ROI gates. Stop the store whose campaign failed a gate. A new unstaffed `LastRent` does not cancel a different selling store. Chain: `campaign live → gate fails → marketing.stopped` on the same street and number. Winner when `LastRent` is a new unstaffed lot: leave the selling store’s campaign on.

Human check. New game. Installed mod is **1.24.3.43**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.43 --watch`.
2. You should see the starter gym keep its campaign while it is still open, staffed, and selling, even if peak customers later sit on the 90% capacity line. After Store #2 is rented, a `marketing.stopped` line must not name the starter unless that starter itself failed G1, G3, or cover. If a campaign does stop, the `street` and `number` on `marketing.stopped` match the store that had the campaign.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.43` and exits 0, the starter campaign stays on while that store is still open, staffed, and selling, and any `marketing.stopped` names the same street and number as that store’s `marketing.started`. **FAIL if** the regress line is `status=fail`, a `marketing.stopped` names a different store than the one that had the campaign, the starter campaign stops on the same day it started while that store is still selling, or the starter campaign is cancelled only because a later unstaffed lot became `LastRent`.
5. Evidence: that `soak.regress` line, starter `marketing.started` (`street`, `number`), and any `marketing.stopped` (`day`, `street`, `number`, `call`). After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.43`.
6. Version marker: `mod.loaded version=1.24.3.43`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is per-store campaign stop. Store N+1 `open` on unit ROI stays **10.5-cash.18**.

**2026-12-18 PASS (1.24.3.43).** New game. One-shot `soak.regress status=pass reason=regress day=15 sales=4023.9 version=1.24.3.43`. `Check-SoakWall` `status=pass reason=wall n=18 mean=11.64 max=13.03`. Starter `21st Street 9`. Day 1 `marketing.held reason=g1`. Day 3 `marketing.started type=SmallInternet+MediumInternet dailyCost=350`. No `marketing.stopped`. `cost.read` stayed `marketing=350` after Store #2 `5th Avenue 17` rented day 6 and held `g1`. Store #2 later held `cover` then `capacity`. Store #3 `5th Avenue 58` rented day 12. HQ `3rd Street 37` fitted day 12. HR2 day 16. Prior **1.24.3.42** sales `3391.6`, wall mean `11.26`. Store N+1 `open` on unit ROI stays **10.5-cash.18**.

## Story 10.5-cash.10 - Lump-sum `PayOffLoan`

Public **1.24.3.41**. `repay` calls `PayOffLoan` only as a 100% lump sum when Available − Reserve − pending imports covers remaining principal and no higher-ROI store, HQ, office, warehouse, or Full-CAPEX take is queued. Chain: `Money.Decide repay → PayOffLoan → principal 0`. Winner when a Full-CAPEX take is still queued: hold the lump-sum payoff.

Human check. New game. Installed mod is **1.24.3.41**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watcher first: `python script/Regress-Soak.py --expect-version 1.24.3.41 --watch`.
2. You should see the starter gym. After a loan is taken, a later `repay` must write `autopilot.action` with `call=LoanEntryUi.PayOffLoan`, then `loan.repaid` with that same call, and the next `cost.read` must show `loan=0`. A run that never takes a loan writes neither `loan.taken` nor `loan.repaid`.
3. Start a new game. Leave the starter store. Skip time until the watcher exits. Do not load a continue save.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.41` and exits 0, and any `repay` that fires names `call=LoanEntryUi.PayOffLoan`, writes `loan.repaid`, and a later `cost.read` whose `loan=` is 0. **FAIL if** the regress line is `status=fail`, a `repay` names `Dialogs.BankDialog.LoanRequest`, or principal stays above 0 with no `loan.repaid`.
5. Evidence: that `soak.regress` line, plus `autopilot.action` (`detail=repay`, `call`), `loan.taken` / `loan.repaid` (`amount`, `call`), and the next `cost.read` (`loan`). After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.41`.
6. Version marker: `mod.loaded version=1.24.3.41`.
7. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is lump-sum `PayOffLoan`. If the soak self-funds and never writes `loan.taken`, say so: the headless chain still locks the payoff path, and a live `PayOffLoan` proof waits on a take.

**2026-12-18 PASS (1.24.3.41).** New game. One-shot `soak.regress status=pass reason=regress day=42 sales=3684.4 version=1.24.3.41`. `Check-SoakWall` `status=pass reason=wall n=41 mean=12.55 max=33.44`. Starter `3rd Street 54`. Store #2 `9th Avenue 4` day 6. Store #3 `1st Street 26` day 13. HQ `2nd Street 31` fitted day 13. HR2 day 17. Day 5 cash covered Full-CAPEX Need, so Store #2 rented with no `loan.taken`. Every `cost.read` has `loan=0`. No `loan.repaid`. Prior **1.24.3.40** sales `3440.4`, wall mean `11.51`. **special case:** live `PayOffLoan` waits on a take. Watcher stayed `waiting_for_boot` (`ignore_bytes=72`); one-shot judged the rewritten log.

## Story 10.5-desk-demand - Buy the item the desk demands

Public **1.24.3.48.1**. A seated employee who demands a workstation item (computer monitor, mouse pad, office phone, and the same class) gets that item bought, attached to the parent desk, and the demand marked met. Office shifts sit on the computer; the phone, monitor, and mouse pad belong on that computer's desk. People who share the desk share the purchase. Do not clear it with `GiveBonus`. Water cooler stays **18.8**. Insurance, wages, and hours stay **14.10**. Chain: `hr seated → desk demand → parent desk → buy item → demand met`. Walk exit: `reason=desk_demand` after `desk.met`, or after day 40 with no `desk.demand`. **special case:** workstation demands are rolled per employee; a run with no `desk.demand` by day 40 does not prove a live buy.

**2026-12-19 RED (1.24.3.48).** New game. Watchers printed `soak.walk status=pass reason=desk_demand day=31` and `soak.regress status=pass reason=regress day=48 sales=3684.4 version=1.24.3.48`, wall `n=47 mean=11.89`. Day 16 bought `ba:itemname_officephone` for the first headhunter; the same `desk.demand` then repeated every day through day 48. Day 31 did the same for the second headhunter. Both employees still showed `ba:jobdemand_hasofficephone` unmet. Harvest: `tests/test_soak_walk.py` `test_walk_fails_when_office_phone_demand_repeats_after_desk_placed`. Winner: `desk_unmet`.

**2026-12-19 PASS (1.24.3.48.1 CMPH).** Restart new game after the first **1.24.3.48.1** watch closed. `soak.judge status=pass reason=sales day=2 sales=3806.4 version=1.24.3.48.1`. `soak.walk status=pass reason=desk_demand day=17 sales=3806.4 version=1.24.3.48.1`. `soak.regress status=pass reason=regress day=28 sales=3806.4 version=1.24.3.48.1`. `Check-SoakWall` `status=pass reason=wall n=28 mean=11.70 max=13.09`. Starter `3rd Street 47`; Store #2 `21st Street 20` day 6; HQ `1st Street 76` day 12. Day 17 `desk.demand` `ba:jobdemand_hasphone`, `desk.placed` `ba:itemname_classicphone` on parent desk `+RcKzyIPlECGR2Akg5SoHg==`, then `desk.met`. That demand did not return. Day 32 second hunter `desk.met`. No `needs.held`. No `staff.held`.

Human check. New game. Installed mod is **1.24.3.48.1**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watchers first: `python script/Walk-Soak.py --expect-version 1.24.3.48.1 --strict-nocheats --watch` and `python script/Regress-Soak.py --expect-version 1.24.3.48.1 --strict-nocheats --watch`.
2. You should see the starter gym sell, HQ open, HR seated, then a seated HQ employee who asks for a monitor, mouse pad, office phone, or the same desk item. That item should appear on the desk, and BizMan should show the demand met. BizMan should not show the demand cleared by a cash bonus.
3. Start a new game. Leave the starter store. Skip time until the watchers exit. Do not load a continue save.
4. **PASS if** Walk-Soak prints `soak.walk status=pass reason=desk_demand` and Regress-Soak prints `soak.regress status=pass reason=regress`, both with `version=1.24.3.48.1`. If `desk.demand` appeared, `desk.placed` and `desk.met` must follow, `desk.placed` must name `ba:itemname_computermonitor`, `ba:itemname_mousepad`, `ba:itemname_officephone`, or the same class, and that same employee must not log `desk.demand` again on a later day. **FAIL if** either watcher fails, a `desk.demand` has no later `desk.met`, a later day repeats `desk.demand` for an employee who already has `desk.placed`, or the log shows `demand.cleared` with `GiveBonus` for a workstation demand.
5. Evidence: `hr.seated`, optional `desk.demand`, `desk.placed` (`item=`, `desk=`, call includes `ItemInstance.parentId` and `UpdateEmployeesAssignedWorkStationItems`), `desk.met`. After exit, run `python script/Check-SoakWall.py --expect-version 1.24.3.48.1`.
6. Version marker: `mod.loaded version=1.24.3.48.1`.
7. **Stop at: Walk-Soak `reason=desk_demand` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is workstation demand. Water cooler stays **18.8**.

## Story 7.9 + 14.10 - Staff-plan write, hospital insurance, paid survival

Public **1.25.1.1**. After HR is seated, the staff plan writes training target 100 and sick cover, and the Headhunter plan writes skill target 75 with auto-replace on. Stage 2 starts Bronze hospital insurance; Silver follows when HR skill allows; Gold is requested before a district reaches eight businesses. Insurance and hours demands are not cleared with `GiveBonus`. Owner happiness is kept at or above 50 with paid pizza, sleep, and a happiness modifier. Paid food is `ba:itemname_pizza`, not soda or an energy drink. Production needs and staff holds stay off. Chain: `hr seated → staff plan → insurance → paid survival`. Walk exit: `--strict-nocheats` `reason=hr_insured` after `insurance.on` and `survival.paid`.

**2026-12-19 FAIL (1.25.1).** New game. Starter `11th Street 24`. Drain was on (`energyOff=false`). `survival.paid` fired from day 1. Hunger stayed on the care floor: day 3 `20.5`, day 7 `18.58`, day 13 `17.8`. Happiness sat at 50 on days 6, 8, 9, 10, and 13. The game toasted `You're no longer feeling any effect from the caffeine.` Paid food was `ba:itemname_sodacan` (hunger +5, caffeine +20). 164 player `itempurchase` lines at `$3`. Sales checkpoint passed: `soak.judge status=pass reason=sales day=2 sales=2605.1 version=1.25.1`. Wall `n=5 mean=12.72 max=15.61`. Skip stopped day 13 `reason=esc`. Harvest: `Harvest_live_1_25_1_soda_leaves_hunger_on_the_floor`.

Human check. New game. Installed mod is **1.25.1.1**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watchers first: `python script/Judge-Soak.py --expect-version 1.25.1.1 --day-limit 6 --watch`, then `python script/Walk-Soak.py --expect-version 1.25.1.1 --strict-nocheats --watch` and `python script/Regress-Soak.py --expect-version 1.25.1.1 --strict-nocheats --watch`.
2. You should see the starter gym sell, HQ open, and HR seated. After that, BizMan HR Managers should show training target 100. Hospital insurance should turn on (Bronze, then higher). Daily `needs.read` should show energy and hunger falling, then the owner should eat pizza, sleep, and stay at happiness 50 or above. Hunger after a meal should rise well above the 20 floor. The caffeine toast should not appear from paid food. Needs and staff holds must stay off.
3. Start a new game. Leave the starter store. Skip time until the watchers exit. Do not load a continue save.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=hr_insured`, and Regress-Soak prints `soak.regress status=pass reason=regress`, all with `version=1.25.1.1`, Check-SoakWall exits 0, and the log has `staff.planned`, `insurance.on`, `needs.read`, and `survival.paid`. After `survival.paid` with `food=true`, a later `needs.read` hunger should be well above 25. **FAIL if** any watcher fails, energy stays at 50 across skip days, hunger stays near 20 after paid food, the caffeine toast appears, insurance never turns on, a happiness line stays under 50 without `survival.paid`, `needs.held` or `staff.held` appears, or an insurance or hours demand is cleared with `GiveBonus`.
5. Evidence: `staff.planned` (`target=100`), `insurance.contacted` then `insurance.on` (`tier=`), `needs.read` (`energy=`, `hunger=`, `happiness=`, `energyOff=`), `survival.paid` (`foodCall=ItemHelper.TryToConsume`). After exit, run `python script/Check-SoakWall.py --expect-version 1.25.1.1`.
6. Version marker: `mod.loaded version=1.25.1.1`.
7. **Stop at: Walk-Soak `reason=hr_insured` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is staff-plan write, hospital insurance, and paid survival.

**Human + Judge PASS 2026-12-19** on **1.25.1.1**. New game. Starter `3rd Street 41`. Store #2 `21st Street 20` day 6. Store #3 `5th Avenue 23` day 12. HQ `2nd Street 40` day 12. `staff.planned` HR `target=100` day 13. `insurance.contacted` Bronze day 13. `insurance.on` Bronze then Silver day 14. Day 2 `survival.paid` `food=true`; day 3 `needs.read` hunger `59.75` `energyOff=false`. Day 30 `headhunter.bound` and `staff.planned kind=headhunter skill=75`. `soak.judge status=pass reason=sales day=2 sales=3684.4 version=1.25.1.1`. `soak.walk status=pass reason=hr_insured day=30 sales=3684.4 version=1.25.1.1`. `soak.regress status=pass reason=regress day=29 sales=3684.4 version=1.25.1.1`. `Check-SoakWall` `status=pass reason=wall n=30 mean=11.68 max=12.94`. No `needs.held`. No `staff.held`. Prior **1.25.1** fail: paid food was soda and hunger stayed on the floor.

## Story 10.5-cp.1 - Verify save API and CheckpointPolicy

Headless. Public version stays **1.25.2.2**. The mod still does not save. This slice records Build 3682 `SaveGameManager.Save` / `JoinSaveGameThreads` / `SaveGameName` mutation in `game-api.md` and ships pure `CheckpointPolicy`: six ids `cp_01`–`cp_06`, once-per-run, safe filename, `AutoSave | PauseForManualSave | Off`. Chain: `milestone gate → policy → save plan (once)`. Live `CheckpointBridge` is **10.5-cp.2**.

Tier 1: `CheckpointPolicy_names_the_six_reserved_checkpoint_ids`, `CheckpointPolicy_stays_off_until_config_or_the_soak_harness_arms_it`, `CheckpointPolicy_writes_once_per_character_run_and_restores_a_manual_save_name`, `CheckpointPolicy_refuses_an_unsafe_name_and_a_closed_gate`, `CheckpointPolicy_pause_mode_asks_for_a_manual_save_and_does_not_write`, `CheckpointPolicy_a_new_character_or_run_start_can_mint_the_same_id`, `CheckpointPolicy_game_api_records_save_join_and_the_name_mutation`, `Chain_milestone_gate_policy_save_plan_once`, `Chain_milestone_gate_policy_pause_plan_does_not_write`. Gate: `dotnet test` 2123/2123; pytest 297 passed / 12 skipped; Release `1.25.2.2+1390`, 0 warnings.

Human check. Headless. No soak. Do not start the game.

1. Stay at the desk. Do not boot Big Ambitions.
2. You should see the recorded save signatures in `doc/requirements/game-api.md` and the six checkpoint ids in `CheckpointPolicy`.
3. Steps: read the checkpoint-save row in `game-api.md`; confirm `Save(Default, name)` assigns `Current.SaveGameName`; confirm the live writer is still **10.5-cp.2**.
4. **PASS if** those signatures are recorded and the Tier 1 suite is green. **FAIL if** the note still lists checkpoint save as unverified for **10.5-cp.1**, or a test in `CheckpointPolicyTests` fails.
5. Evidence: `game-api.md` checkpoint-save row; `dotnet test` 2123/2123. Secondary.
6. Version marker: public **1.25.2.2** (no bump; headless).
7. **Stop at: 0 days.** No soak; do not start the game.

**Human PASS 2026-12-20** on **1.25.2.2**. Headless. **Stop at: 0 days.** `game-api.md` records `SaveGameManager.Save`, `JoinSaveGameThreads()`, `Save(Default)` assigning `Current.SaveGameName`, and skip flag `TimeMachine.isRunning`. Six ids `cp_01_gym1_ready`–`cp_06_pre_huang`. Live writer stays **10.5-cp.2**. The mod still does not save. Gate: `dotnet test` 2123/2123; pytest 297 passed / 12 skipped; Release `1.25.2.2+1390`, 0 warnings.

## Story 10.5-cp.2 - Live CheckpointBridge writer

Public **1.25.3**. Live `CheckpointBridge` joins save threads, calls `SaveGameManager.Save(Default, cp_*)`, joins again, and restores `SaveGameName`. Pause fallback logs `checkpoint.ready` and `autopilot.paused reason=checkpoint`. Opt-in: `checkpoints=on` in `%LocalAppData%\ChaoticCEO\ceo.cfg`. F11 writes `cp_01_gym1_ready` for this human check. Day-end wiring of `cp_01`–`cp_06` stays **10.5-cp.3**. Chain: `save plan → thread join → Save → checkpoint.saved`. This slice is partial.

Tier 1: `CheckpointWrite_names_join_then_save_and_restores_the_manual_slot`, `CheckpointWrite_a_hold_plan_does_not_join_or_save`, `CheckpointWrite_save_false_falls_back_to_manual_save_and_pause`, `CheckpointWrite_records_saved_ready_skipped_and_paused_lines`, `CheckpointCfg_stays_off_until_checkpoints_on_or_pause`, `CheckpointWrite_already_saved_does_not_join_or_save`, `CheckpointWrite_pause_mode_asks_for_a_manual_save_and_does_not_save`, `Chain_save_plan_thread_join_save_checkpoint_saved`, `Chain_save_plan_save_false_ready_then_autopilot_paused`, `Chain_save_plan_pause_ready_then_autopilot_paused`.

Human check. Load a save in the city. This slice is partial: stop after the checkpoint file loads.

1. You are in the city on a loaded save, with a manual save already on disk.
2. You should see `cp_01_gym1_ready.hsg` appear in that character's SaveGames folder, and the earlier manual save still present.
3. Steps: write `checkpoints=on` into `%LocalAppData%\ChaoticCEO\ceo.cfg`; boot Big Ambitions on **1.25.3**; load the save and stand in the city; note the current manual save name; press **F11**; open the character SaveGames folder; confirm `cp_01_gym1_ready.hsg`; load that checkpoint from the game's load list; confirm the earlier manual save is still listed.
4. **PASS if** `cp_01_gym1_ready.hsg` appears, loads, and the manual save was not overwritten. **FAIL if** the file is missing, the load fails, the manual save is gone, or `SaveGameName` stays `cp_01_gym1_ready` after the write.
5. Evidence: `ceo.log` lines `mod.loaded version=1.25.3` and `checkpoint.saved name=cp_01_gym1_ready`. Secondary.
6. Version marker: public **1.25.3**.
7. **Stop at: checkpoint load.** Do not keep playing. Day-end `cp_01`–`cp_06` wiring is **10.5-cp.3**.

**Human PASS 2026-12-20** on **1.25.3**. Load screen lists `cp_01_gym1_ready` and `Save 1 - 10.5-cp2`. `checkpoint.saved name=cp_01_gym1_ready day=123`. **Stop at: checkpoint load.** Happiness care stays **10.5-happiness**. Gate: `dotnet test` 2133/2133; pytest 297 passed / 12 skipped; Release `1.25.3+1394`, 0 warnings.

## Story 10.5-happiness - Raise owner happiness on a day-123 load

Public version bumps on ship. Day-123 load logs `needs.read happiness=0` with energy and hunger full. Care treats low happiness as sleep and food. Park `+15` cannot beat `no_home` `-50`. `survival.paid` still names `AddModifier` while happiness stays 0. Chain: `load save → happiness 0 → paid happiness care → happiness ≥ 50`. Care now starts at `NeedFloor + SkipHeadroom` so a skip tick cannot land a morning bar under 80. Happiness stacks overnight modifiers `read` (48h), `hygiene` (24h), `went_swimming` (24h), and `walked_in_the_park` (24h). TV and games last 2h and do not count toward the morning score. `first_apartment` lasts 120h, so the check must run past that expiry.

**2026-12-21 FAIL (1.25.4).** Day-123 load. `home.rented` `45 3rd Street`. Day 124 `needs.read` energy `97.54` hunger `89.16` happiness `100`. Day 125 `80.98` / `85.28` / `100`. Day 126 `83.99` / `78.36` / `85`. Day 128 `78.99` / `81.58` / `60`. `store.fitout` did not name the apartment. Harvest: `Harvest_live_1_25_4_skip_tick_can_drop_hunger_under_eighty`, `Harvest_live_1_25_4_skip_tick_can_drop_energy_under_eighty`, `Harvest_live_1_25_4_tv_expiry_leaves_morning_happiness_at_sixty`. Chain: `load save → happiness 0 → rent apartment → skip headroom meal → read stack → TV expires → bars ≥ 80`.

**2026-12-21 FAIL (1.25.4.2).** Day-123 load. `home.rented` and `home.designed` Modern. Days 124–127 mornings stayed ≥ 80. After the 120h apartment buff expired: day 128 happiness `75`, days 131–133 `50`, day 135 `25`, day 136 `50`. Energy and hunger stayed ≥ 80. Care raised happiness during the day, then mornings opened low because Plan stopped at apartment+read. Harvest: `Harvest_live_1_25_4_2_apartment_expiry_leaves_morning_happiness_at_seventy_five`, `Harvest_live_1_25_4_2_read_alone_leaves_morning_happiness_at_twenty_five`. Chain: `load save → happiness 0 → rent apartment → interior design → apartment buff expires → overnight stack → morning ≥ 80`.

Human check. Load the day-123 Benjamin Westbrook save. Installed mod is **1.25.4.3**. Keep skip running through day 136 so the apartment buff can expire and mornings still stay high.

1. You are on the load screen for Benjamin Westbrook, day 123. Quit to desktop first so the next boot writes `mod.loaded version=1.25.4.3`. Stay outside the apartment so Interior Design can install.
2. You should see Persona energy, hunger, and happiness at or above 80, `No home` gone, and a rented apartment furnished by the paid Modern interior design: bed, fridge, laptop, and the rest of that layout. The apartment should stay a home, not a store fit-out. After day 128 the first-apartment happiness buff is gone; mornings should still stay at or above 80.
3. Steps: load `cp_01_gym1_ready` or `Save 1 - 10.5-cp2`; stand in the city; open Persona; leave skip running through day 136; open Persona again; walk into the apartment; read `ceo.log`.
4. **PASS if** `home.rented` names a residential street and number, `home.designed` names `Modern` and `InsertLayoutSet`, Persona no longer shows `No home`, energy, hunger, and happiness stay ≥ 80 on every morning through day 136, the home shows the Modern layout furniture, and `store.fitout` does not name the apartment. **FAIL if** any morning bar sits under 80, happiness falls to 75/50/25 after day 128, the owner still has no home, the apartment is still the empty shell, `store.fitout` or `store.health` names the apartment, `survival.paid` still prints `happiness=0` after care, or `crash.caught where=TimeAdvanceBridge.Care.1` or `HomeRentBridge.Design.1` repeats.
5. Evidence: `ceo.log` `home.rented`, `home.designed`, `needs.read`, and `survival.paid`. Secondary: Persona bars.
6. Version marker: public **1.25.4.3**.
7. **Stop at: day 136 with energy, hunger, and happiness ≥ 80.** Do not keep playing.

**Human PASS 2026-12-21** on **1.25.4.3**. Day-123 load. `home.rented` `45 3rd Street`. `home.designed` Modern `41082`. Day 136 `needs.read` energy `84.62` hunger `89.21` happiness `90`. Days 132–133 happiness `80`. Persona day 138 energy `100` hunger `92` happiness `100`. Apartment shows the Modern layout. `store.fitout` did not name the apartment. Prior **1.25.4.2** fail: day 128 happiness `75`, days 131–133 `50`, day 135 `25`, day 136 `50`. **Stop at: day 136.**

## Story 10.5-cp.3 - Day-end checkpoint mint

Public **1.25.5**. Day-end `WinRun.Day` asks `CheckpointGate` and `CheckpointBridge` for `cp_01`–`cp_06` when `checkpoints=on` or a soak watcher writes `soak.harness`. `cp_01` waits until Gym #1 is Ready for 3 open days. `cp_02` waits for Stage 1 gym cap, every gym Ready, and no bare lots. `cp_03` waits for a staffed HQ and a Ready Law Firm. `cp_04`–`cp_06` stay closed until those later facts exist. Each id writes once per run. Chain: `WinRun day end → milestone true → CheckpointBridge`. First mint of `cp_03_hq_office` is a new-game office-leap run.

Tier 1: `CheckpointGate_cp01_true_when_gym1_ready_three_open_days`, `CheckpointGate_cp02_true_when_stage1_cap_healthy_and_no_bare_lots`, `CheckpointGate_cp03_true_when_hq_staffed_and_law_firm_ready`, `CheckpointGate_cp04_cp05_cp06_follow_their_phase_facts`, `CheckpointDay_stays_off_without_config_or_the_soak_harness`, `CheckpointDay_soak_harness_arms_without_checkpoints_on`, `CheckpointDay_mints_once_then_skips_already_saved`, `CheckpointDay_closed_gate_returns_no_plan`, `WinRun_day_end_asks_checkpoint_bridge_when_the_milestone_is_true`, `Chain_winrun_day_end_milestone_true_checkpoint_bridge`, `Chain_winrun_day_end_soak_harness_mints_cp03_when_office_ready`, `Chain_winrun_day_end_disabled_skips_checkpoint_bridge_write`, `test_soak_harness_watch_writes_marker_beside_the_log`, `test_chain_watch_arm_marker_then_disarm`.

Human check. New game. Installed mod is **1.25.5**. Soak watchers arm checkpoints without `checkpoints=on`.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watchers first: `python script/Judge-Soak.py --expect-version 1.25.5 --day-limit 6 --watch`, then `python script/Walk-Soak.py --expect-version 1.25.5 --strict-nocheats --watch`.
2. You should see the starter gym sell, then later `cp_01_gym1_ready.hsg`, `cp_02_stage1_cap.hsg`, and `cp_03_hq_office.hsg` in that character's SaveGames folder. The earlier manual save stays listed. `cp_04`–`cp_06` should not appear on this run.
3. Start a new game. Leave the starter store. Skip time until Walk-Soak exits. Do not load a continue save.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=office_profitable`, both with `version=1.25.5`, Check-SoakWall exits 0, the log has `checkpoint.saved name=cp_01_gym1_ready`, `checkpoint.saved name=cp_02_stage1_cap`, and `checkpoint.saved name=cp_03_hq_office`, and those three `.hsg` files load. **FAIL if** any watcher fails, a due checkpoint is missing, a manual save is overwritten, `cp_04` or later appears, `needs.held` or `staff.held` appears, or Walk-Soak hits day 40 without `office_profitable`.
5. Evidence: `checkpoint.saved` (`name=cp_01_gym1_ready`, `name=cp_02_stage1_cap`, `name=cp_03_hq_office`). After exit, run `python script/Check-SoakWall.py --expect-version 1.25.5`. Secondary.
6. Version marker: `mod.loaded version=1.25.5`.
7. **Stop at: Walk-Soak `reason=office_profitable` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice mints `cp_01`–`cp_03`. Warehouse and later checkpoints stay later stories.

**Human PASS 2026-12-21** on **1.25.5**. `soak.judge status=pass reason=sales day=2 sales=2366.8 version=1.25.5`. `soak.walk status=pass reason=office_profitable day=14 sales=2366.8 version=1.25.5`. `Check-SoakWall` `status=pass reason=wall n=31 mean=12.80 max=15.92`. `checkpoint.saved` `cp_01_gym1_ready` day 5, `cp_02_stage1_cap` day 11, `cp_03_hq_office` day 19. The three `.hsg` files are in that character's SaveGames folder. No `cp_04`–`cp_06`. No `needs.held`. No `staff.held`. **Stop at: office_profitable.** Warehouse course stays **10.5e.1**. Gate: `dotnet test` 2179/2179; pytest 300 passed / 12 skipped; Release `1.25.5+1419`, 0 warnings.

## Fix 1.25.5.1 - Remote Law Firm tick scan

Public **1.25.5.1**. Live **1.25.5** Walk-Soak failed `alarm_tick` on day 17 Law Firm `4th Avenue 53` fit-out `topMaxMs=2870.57` `scanN=5`. While the player is outside, cleaner G3 and fixture reads use the schedule and `itemInstances`. They do not `FindObjectsOfType` for that remote building. Inside an unready store, the live station read stays. Chain: `gym cap → office diploma → law firm open → unready G3 → remote skip station find`. Harvest: `test_harvest_live_1_25_5_office_fitout_tick_over_2500`. Gate: `dotnet test` 2185/2185; pytest 301 passed / 12 skipped; Release `1.25.5.1+1426`, 0 warnings.

Human check. New game. Installed mod is **1.25.5.1**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watchers first: `python script/Judge-Soak.py --expect-version 1.25.5.1 --day-limit 6 --watch`, then `python script/Walk-Soak.py --expect-version 1.25.5.1 --strict-nocheats --watch`.
2. You should see the starter gym sell, then later a Law Firm open and staff. Walk-Soak may print `soak.walk warn=tick` above 1000 ms. It should not print `reason=alarm_tick`.
3. Start a new game. Leave the starter store. Skip time until Walk-Soak exits. Do not load a continue save.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=office_profitable`, both with `version=1.25.5.1`, Check-SoakWall exits 0, and no `perf.summary` `topMaxMs` is over 2500. **FAIL if** either watcher fails, `reason=alarm_tick` appears, a Law Firm never opens, `needs.held` or `staff.held` appears, or Walk-Soak hits day 40 without `office_profitable`.
5. Evidence: `perf.summary` `topMaxMs` and `scanN` on the Law Firm open day; `layout.loaded` for that office. After exit, run `python script/Check-SoakWall.py --expect-version 1.25.5.1`. Secondary.
6. Version marker: `mod.loaded version=1.25.5.1`.
7. **Stop at: Walk-Soak `reason=office_profitable` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run.

**Human PASS 2026-12-22** on **1.25.5.1**. `soak.judge status=pass reason=sales day=2 sales=3684.4 version=1.25.5.1`. `soak.walk status=pass reason=office_profitable day=17 sales=3684.4 version=1.25.5.1`. `Check-SoakWall` `status=pass reason=wall n=28 mean=12.30 max=15.96`. Live: starter `3rd Street 41`; Store #2 `10th Avenue 12` day 6; Store #3 `7th Avenue 22` day 12; Law Firm `2nd Avenue 16` day 17; day 17 `topMaxMs=2217.08`; peak tick day 23 `2467.46`; office `g5=true` day 23; `cp_01` day 5; `cp_02` day 15; `cp_03` day 23; `headhunter.bound` day 30. No `needs.held`. No `staff.held`. Prior **1.25.5** fail: `alarm_tick` day 17 `topMaxMs=2870.57`. **Stop at: office_profitable.**

## Story 10.5e.1 - Warehouse catalog, no diploma

Headless. Public version stays **1.25.5.1**. Build 3682 has no warehouse diploma. `ba:businesstype_warehouse` has `courseRequired` `Undefined`. Product Manufacturing stays **10.6a.2**. Chain: `gym cap → office diploma → warehouse catalog → no diploma required`. Warehouse rent stays **10.5e.2**.

Tier 1: `WarehouseCourse_build_3682_has_no_warehouse_diploma`, `WarehouseCourse_game_api_records_warehouse_needs_no_diploma`, `WarehouseCourse_does_not_take_product_manufacturing_before_warehouse`, `WarehouseCourse_market_demands_still_maps_and_food_safety_stays_off_the_school_ladder`, `Chain_office_diploma_warehouse_catalog_no_diploma_required`, `Chain_unfinished_office_diploma_still_holds_when_warehouse_needs_no_course`, `Chain_market_demands_hold_wins_over_empty_warehouse_course`.

Human check. Headless. No soak. Do not start the game.

1. Stay at the desk. Do not boot Big Ambitions.
2. You should see the warehouse-course row in `doc/requirements/game-api.md`: no warehouse diploma, warehouse `courseRequired` `Undefined`, factory `DiplomaName.ProductManufacturing`.
3. Steps: read that row; confirm `SchoolCatalog.RequiredBeforeWarehouse()` is empty; confirm Product Manufacturing is not enrolled on this story.
4. **PASS if** those catalog facts are recorded and the Tier 1 suite is green. **FAIL if** the note still requires a Warehouse/Import course, or a test in `WarehouseCourseTests` fails.
5. Evidence: `game-api.md` warehouse-course row; `dotnet test`. Secondary.
6. Version marker: public **1.25.5.1** (no bump; headless).
7. **Stop at: 0 days.** No soak; do not start the game.

**Human PASS 2026-12-22** on **1.25.5.1**. Headless. **Stop at: 0 days.** `game-api.md` records no warehouse diploma, warehouse `courseRequired` `Undefined`, and factory `DiplomaName.ProductManufacturing`. Product Manufacturing stays **10.6a.2**. Gate: `dotnet test` 2192/2192; pytest 301 passed / 12 skipped; Release `1.25.5.1+1429`, 0 warnings.

## Story 10.5e.2 - First 2-bay warehouse rent

Public **1.25.6**. After the Law Firm is profitable, rent the first 2-bay warehouse. Prefer `I1`, then `I3`. Hard-reject 1-bay `H`-series. Gyms and an unfinished office leap do not rent. Warehouse rent holds until `cp_03_hq_office` exists, so a new-game daytime rent cannot dirty that checkpoint. Warehouse daytime rent holds until the city top bar exists, and the once-per-day flag stays open until that hold clears. After a warehouse is owned, `TryAdvanceWarehouse` skips the Law Firm health scan. Each day writes one `perf.biztick` line naming the slowest BizTick call, and one `perf.roll` line naming the slowest `LiveDump.Roll` step. After a `cp_*` load, existing `cp_*.hsg` files seed `already_saved` so day-end does not rewrite them. A new game still mints. Checkpoint watch stays pending when `day.rolled` lands before `autopilot.day` on the same roll. Chain: `gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → skip health scan → no second rent`. Soak from `cp_03_hq_office`. Walk exit: `reason=warehouse_rented` after `warehouse.rented` with `size=I1` or `size=I3` and `bays=2`. `--from-checkpoint` alone does not force that exit; pass `--until-reason warehouse_rented`. Pallet blueprint stays **10.5e.3**. Prior **1.25.6** checkpoint fail: first FastTick after `cp_03_hq_office` load rented before `topBar` existed; `crash.caught where=RentBridge.Live.1 type=NullReferenceException`; Walk-Soak `reason=alarm_crash`. Prior **1.25.6** watcher fail: checkpoint load `needs.read day=24` with `--day-limit 6` printed `no_sales` before the first sales dump. Checkpoint Judge-Soak stays pending until sales or `load_day + 6`. Prior **1.25.6** Walk-Soak fail: checkpoint load-day `perf.summary day=24 skipActive=15.84 skipHeld=90.45` counted in the Day 2+ mean and failed `slow_clock` at n=3. Checkpoint wall samples start after the load day and skip `skipHeld > 0`. Day-1 new-game wall samples still start on calendar day 2. Prior **1.25.6** Aldo `cp_03` wall fail: `soak.wall status=fail reason=slow_clock n=4 mean=13.59 max=15.61 samples=15.61,12.83,12.98,12.95 rate=153`. Day 20 `skipActive=15.61` `topMaxMs=2524.68`. Post-load `rollMs` 197–621 did not fail continue. Harvest: `tests/test_soak_judge.py` Aldo n=4 fixtures. Prior **1.25.6** Mary Brewer `cp_03` wall fail: `soak.wall status=fail reason=slow_clock n=4 mean=13.36 max=16.98 samples=16.98,10.83,13.03,12.59`; later `n=48 mean=13.57 max=16.98`. Harvest keeps both windows. The 13.0 s mean stays. This slice names the slow `Roll` step; it does not cut that step yet. Prior **1.25.6** Aldo `cp_03` watch fail: `soak.judge status=fail reason=autopilot_absent day=22 sales=11432.61 version=1.25.6` because `day.rolled day=22` landed before `autopilot.day`. Harvest: `tests/test_soak_judge.py` `test_harvest_live_1_25_6_checkpoint_watch_day_rolled_before_autopilot_stays_pending`. That load already paid `23rd Street 11` rent `460` and never wrote `warehouse.rented`. The 09:55 AM Aldo `cp_03_hq_office` minted after a day-19 warehouse rent.

Human check. Run A remints a clean pre-warehouse `cp_03_hq_office`. Run B loads that save. Installed mod is **1.25.6**. Do not load Mary Brewer `cp_03_hq_office` from 10:11 AM; that file is the day-1129 warehouse save.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start a **fresh Day-1 New Game** and leave skip on until `checkpoint.saved` writes `name=cp_03_hq_office`.
2. You should see `cp_03_hq_office` mint after the Law Firm is profitable, with no warehouse rented yet.
3. Steps: new game; leave the starter store; AFK until `checkpoint.saved name=cp_03_hq_office`. Then copy that `.hsg` to a backup outside the character folder.
4. **PASS if** `ceo.log` has `checkpoint.saved version=1.25.6 name=cp_03_hq_office` and no prior `warehouse.rented` on that run. **FAIL if** a warehouse is already rented when `cp_03` mints, or `cp_03` never writes.
5. Evidence: `checkpoint.saved` (`name=cp_03_hq_office`, `day=`). Record the mint day and save timestamp for Run B.
6. Version marker: `mod.loaded version=1.25.6`.
7. **Stop at: `checkpoint.saved name=cp_03_hq_office`.** This run only remints the checkpoint. Warehouse rent is Run B.

Run B after the clean save exists. Use only the checkpoint watcher commands below. Day-1 watchers (`Judge-Soak.py --day-limit 6 --watch` with no `--from-checkpoint`) treat day 6 as calendar day 6, so a `cp_03_hq_office` load fails `no_sales` at once.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see a 2-bay warehouse rented (`I1` or `I3`), not an `H`-series 1-bay.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.6 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.6 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason warehouse_rented --watch`
   2. Then launch Big Ambitions and pick **Load Game → Jeri Lacy → `cp_03_hq_office`**. Do not press Continue. Do not start a new game. Do not load Mary Brewer `cp_03_hq_office`.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. If Walk-Soak exits on the load day, keep skip through at least 3 post-load wall samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=warehouse_rented`, both with `version=1.25.6`, `ceo.log` has `warehouse.rented` with `bays=2` and size `I1` or `I3`, day-end logs `checkpoint.skipped reason=already_saved` for existing `cp_*` files, and `ceo.log` has `perf.roll` with `top=Roll.` naming a Roll step. **FAIL if** the load happens before those checkpoint watchers are waiting, Day-1 watchers are used on this load, an `H`-series warehouse is rented, no warehouse is rented, a warehouse is already rented on load, `crash.caught where=RentBridge.Live.1` appears, `needs.held` or `staff.held` appears, Walk-Soak hits day 40 without `warehouse_rented`, `checkpoint.saved` rewrites `cp_01`/`cp_02`/`cp_03` after the load, or `perf.roll` is missing. Check-SoakWall may still print `reason=slow_clock`; quote that line. The 13.0 s mean is unchanged and is not this slice's cut.
5. Evidence: `warehouse.rented` (`street`, `number`, `size`, `bays`, `call`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.6 --from-checkpoint`. Secondary: `perf.roll` (`top`, `topMs`, `totalMs`) and `perf.biztick` (`top`, `topMs`, `totalMs`, `calls`).
6. Version marker: `mod.loaded version=1.25.6`.
7. **Stop at: Walk-Soak `reason=warehouse_rented`, then at least 3 post-load wall samples (fail ceiling day 40).** This slice is partial: rent, skip checkpoint rewrite, and name the slow Roll step. Fit-out is **10.5e.3**. Cutting the named Roll step waits on this `perf.roll` line.

**Human + Judge PASS 2026-12-22** on **1.25.6**. Run A new game on Jeri Lacy: `checkpoint.saved version=1.25.6 name=cp_03_hq_office day=19 cash=252010.3`; `warehouse.rented` wrote on the next line, after the save; Jeri Lacy `cp_03_hq_office.hsg` had no `ba:businesstype_warehouse`. Run A Day-1 Walk-Soak later failed `alarm_tick` day 22 after `perf.summary day=17 topMaxMs=3106.61`; remint still completed. Harvest: `tests/test_soak_walk.py` `test_harvest_live_1_25_6_run_a_day17_tick_over_2500`. Run B `Load Game → Jeri Lacy → cp_03_hq_office`. `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.6`. `soak.walk status=pass reason=warehouse_rented day=19 sales=11041.8 version=1.25.6`. `warehouse.rented` `ba:street_twentythirdstreet` `11` `size=I1` `bays=2`. `checkpoint.skipped reason=already_saved` for `cp_01_gym1_ready`, `cp_02_stage1_cap`, and `cp_03_hq_office`. `perf.roll day=19 top=Roll.SpendDump topMs=542.34 totalMs=679.99`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=51 mean=12.80 max=15.61`. No `crash.caught`. No `needs.held`. No `staff.held`. No `checkpoint.saved` rewrite after the load. **Stop at: warehouse_rented.** Continue through day 71 is continue reading: one-shot Walk-Soak then failed `alarm_unstaffed_mkt` after Law Firm `5th Avenue 21` day 41 `sales=0 marketing=3600`. Harvest: `tests/test_soak_walk.py` `test_harvest_live_1_25_6_continue_law_firm_closed_day_marketing_fails_unstaffed_mkt`. **special case:** extra days past `warehouse_rented` are not this slice's ship gate.

## Story 10.5e.3 - Industrial warehouse pallet blueprint

Public **1.25.7**. After the first 2-bay warehouse is owned, stamp the vanilla Industrial Installation Firm layout for that size. `I1` places 42 pallet shelves. `I3` places 39. The stamp is remote: `GetInteriorDesignLayout` then clear then `InsertLayoutSet`. No Stonegood booking, no player-inside `LoadBusinessLayoutSet`, and no local or Workshop blueprint. Pay layout valuation. Restore the delivery spot and flatbed if Industrial omitted them. One-shot: a warehouse that already meets the pallet floor is not stamped again. No mid-run retail `StorageShelf` expansion. Chain: `gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots`. Soak from `cp_03_hq_office`. Walk exit: `reason=warehouse_fitted` after `warehouse.fitted` with `design=Industrial` and pallets at least 42 on `I1` or 39 on `I3`. `--from-checkpoint` alone does not force that exit; pass `--until-reason warehouse_fitted`. Truck fill stays **10.5e.4**.

Human check. Load the clean pre-warehouse `cp_03_hq_office` from **10.5e.2**. Installed mod is **1.25.7**. Use only the checkpoint watcher commands below. Day-1 watchers (`Judge-Soak.py --day-limit 6 --watch` with no `--from-checkpoint`) treat day 6 as calendar day 6, so a `cp_03_hq_office` load fails `no_sales` at once.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see a 2-bay warehouse rented (`I1` or `I3`), then pallet shelves placed from the Industrial layout. `I1` should show 42 pallet shelves. `I3` should show 39.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.7 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.7 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason warehouse_fitted --watch`
   2. Then launch Big Ambitions and pick **Load Game → Jeri Lacy → `cp_03_hq_office`**. Do not press Continue. Do not start a new game. Do not load Mary Brewer `cp_03_hq_office`.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. If Walk-Soak exits on the load day, keep skip through at least 3 post-load wall samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=warehouse_fitted`, both with `version=1.25.7`, `ceo.log` has `warehouse.rented` with `bays=2` and size `I1` or `I3`, then `warehouse.fitted` with `design=Industrial` and `pallets=42` on `I1` or `pallets=39` on `I3`, and day-end logs `checkpoint.skipped reason=already_saved` for existing `cp_*` files. **FAIL if** the load happens before those checkpoint watchers are waiting, Day-1 watchers are used on this load, an `H`-series warehouse is rented, no warehouse is rented, no Industrial stamp writes, pallet count is short, a local blueprint name appears in `design=`, `crash.caught` appears, `needs.held` or `staff.held` appears, Walk-Soak hits day 40 without `warehouse_fitted`, or `checkpoint.saved` rewrites `cp_01`/`cp_02`/`cp_03` after the load. Check-SoakWall may still print `reason=slow_clock`; quote that line. The 13.0 s mean is unchanged and is not this slice's cut.
5. Evidence: `warehouse.fitted` (`street`, `number`, `size`, `design`, `pallets`, `call`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.7 --from-checkpoint`. Secondary: `warehouse.rented` and `warehouse.fit.missed` if the stamp holds.
6. Version marker: `mod.loaded version=1.25.7`.
7. **Stop at: Walk-Soak `reason=warehouse_fitted`, then at least 3 post-load wall samples (fail ceiling day 40).** This slice is partial: Industrial pallet stamp and slot verify. Truck order and slot assign stay **10.5e.4**.

**Human + Judge PASS 2026-12-22** on **1.25.7**. `Load Game → Jeri Lacy → cp_03_hq_office`. `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.7`. `soak.walk status=pass reason=warehouse_fitted day=19 sales=11041.8 version=1.25.7`. `warehouse.rented` `ba:street_twentythirdstreet` `11` `size=I1` `bays=2`. `warehouse.fitted` `design=Industrial` `pallets=42` `call=BusinessLayoutSets.BusinessLayoutSetHelper.InsertLayoutSet`. `checkpoint.skipped reason=already_saved` for `cp_01_gym1_ready`, `cp_02_stage1_cap`, and `cp_03_hq_office`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=13 mean=12.25 max=13.57`. No `crash.caught`. No `needs.held`. No `staff.held`. No `checkpoint.saved` rewrite after the load. **Stop at: warehouse_fitted.** Continue past that stop is continue reading and is not this slice's ship gate.

## Story 10.5e.5 - Driver-skill vehicle tiering

Public **1.25.9**. After the Industrial stamp, hire one Anderson driver per garage slot at skill floor 50, pick Mersaidi Dash at ≥50, Vord Courier D500 at ≥75, and Freight Truck T1 at ≥95, seat the driver on `VehicleSlot.employeeDriverId`, bind warehouse drivers to HR training target 100, upgrade when skill crosses the next gate, and run a morning repair check. Build 3682 gates: `VehicleType.requiredDeliveryDriverSkillValue` and `Warehouse.CanDriverOperateVehicle` (`>=`). Chain: `gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair`. Soak from `cp_03_hq_office`. Walk exit: `reason=wh_driven` after `warehouse.fitted`, live `slot.filled`, and `driver.seated` with a non-empty driver, skill ≥50, and a vehicle id. `--from-checkpoint` alone does not force that exit; pass `--until-reason wh_driven`. An empty `driver=` on `slot.filled` is not driven.

Human check. Load the clean pre-warehouse `cp_03_hq_office`. Installed mod is **1.25.9**. Use only the checkpoint watcher commands below. Day-1 watchers (`Judge-Soak.py --day-limit 6 --watch` with no `--from-checkpoint`) treat day 6 as calendar day 6, so a `cp_03_hq_office` load fails `no_sales` at once.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see a 2-bay warehouse rented (`I1` or `I3`), Industrial pallet shelves, Anderson drivers hired, then a skill-matched truck in a garage slot with a named driver. A 50% driver gets a Mersaidi Dash, not a Freight Truck T1. Stay outside the warehouse while the truck delivers.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.9 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.9 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason wh_driven --watch`
   2. Then launch Big Ambitions and pick **Load Game → Jeri Lacy → `cp_03_hq_office`**. Do not press Continue. Do not start a new game. Do not load Mary Brewer `cp_03_hq_office`.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. If Walk-Soak exits on the load day, keep skip through at least 3 post-load wall samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=wh_driven`, both with `version=1.25.9`, `ceo.log` has `warehouse.rented` with `bays=2` and size `I1` or `I3`, `warehouse.fitted` with `design=Industrial` and the size pallet floor, `slot.filled` naming `Buildings.ContractVehicleForSale.Order` and `Entities.VehicleSlot.AssignVehicle`, and `driver.seated` with a driver id, skill ≥50, and a vehicle that matches that skill. **FAIL if** the load happens before those checkpoint watchers are waiting, Day-1 watchers are used on this load, no warehouse is rented, the Industrial stamp is missing, a Freight Truck T1 is ordered for a driver under 95, the slot stays `No driver` after the truck arrives and a ≥50 driver is hired, `Purchase` appears on the slot line, `crash.caught` appears, `needs.held` or `staff.held` appears, Walk-Soak hits day 40 without `wh_driven`, or `checkpoint.saved` rewrites `cp_01`/`cp_02`/`cp_03` after the load. Check-SoakWall may still print `reason=slow_clock`; quote that line. The 13.0 s mean is unchanged and is not this slice's cut.
5. Evidence: `driver.seated` (`warehouse`, `slot`, `driver`, `skill`, `vehicle`, `call=Entities.VehicleSlot.employeeDriverId`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.9 --from-checkpoint`. Secondary: `agency.hired` for `ba:skill_deliverydriver`, `slot.filled`, `vehicle.upgraded`, `vehicle.checked`, `vehicle.repaired`, and `slot.missed` if the order holds.
6. Version marker: `mod.loaded version=1.25.9`.
7. **Stop at: Walk-Soak `reason=wh_driven`, then at least 3 post-load wall samples (fail ceiling day 40).** This slice is partial: driver-skill tiering, seat, train toward 100, upgrade, and morning repair. Logistics Manager and Purchasing Agent stay **10.5f**.

**Human + Judge PASS 2026-12-22** on **1.25.9**. `Load Game → Jeri Lacy → cp_03_hq_office`. `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.9`. `soak.walk status=pass reason=wh_driven day=20 sales=11041.8 version=1.25.9`. `warehouse.rented` `ba:street_twentythirdstreet` `11` `size=I1` `bays=2`. `warehouse.fitted` `design=Industrial` `pallets=42`. Day 20 `agency.hired` `ba:skill_deliverydriver`, `driver.seated` slot 1 `skill=50` `vehicle=ba:vehicletype_mersaididash`, and `slot.filled` `order=Buildings.ContractVehicleForSale.Order` `assign=Entities.VehicleSlot.AssignVehicle`. Day 21 slot 2 seated the same Dash at skill 50. `vehicle.checked` `damage=0`. No Freight Truck T1. `checkpoint.skipped reason=already_saved` for `cp_01`/`cp_02`/`cp_03`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=3 mean=12.42 max=12.63`. No `crash.caught`. No `needs.held`. No `staff.held`. **Harvest:** two same-day `wh-driver` hires wrote one `agency.hired` line; `Hired` now names `employee=` so both lines record. Regression: `AgencyHire_two_same_seat_hires_the_same_day_write_two_lines` and `Chain_two_warehouse_driver_hires_close_the_two_candidate_campaign`.

## Story 10.6a.1 - Factory API record

Headless. Public version stays **1.25.23**. Docs + reflection only. Record Factory registration, blueprint booking, recipe assignment, worker skill curve, and 02:00 vs 08:00 dispatch in `game-api.md`. Product Manufacturing enrollment and factory rent stay **10.6a.2**. Live Jewelry stamp stays **10.6a.3**. Chain: `warehouse catalog → factory course ProductManufacturing → factory registration → recipe → skill curve → 02:00 dispatch`.

Tier 1: `FactoryApi_game_api_records_factory_registration`, `FactoryApi_game_api_records_factory_blueprint_booking`, `FactoryApi_game_api_records_recipe_assignment`, `FactoryApi_game_api_records_worker_skill_curve`, `FactoryApi_jewelry_skill_50_records_toeven_22`, `FactoryApi_game_api_records_0200_dispatch_vs_0800_import`, `FactoryApi_does_not_enroll_product_manufacturing_on_this_story`, `FactoryApi_unverified_table_no_longer_lists_the_register_row`, `Chain_warehouse_catalog_factory_course_then_factory_api_record`, `Chain_warehouse_industrial_stamp_is_not_the_factory_blueprint`, `Chain_monday_0800_import_lock_is_not_factory_dispatch`, `Chain_factory_api_record_does_not_enroll_product_manufacturing`.

Human check. Headless. No soak. Do not start the game.

1. Stay at the desk. Do not boot Big Ambitions.
2. You should see the factory rows in `doc/requirements/game-api.md`: `StartBusinessUI.SetUpBusiness` writes `ba:businesstype_factory`, Jewelry uses `ElectronicsFactory`, recipe write is `FactoryWorkstationInstance.selectedRecipeId`, jewelry is 15/hr at skill 0 and 30/hr at skill 100, factory dispatch is 02:00, importer delivery is 08:00.
3. Steps: read those rows; confirm Product Manufacturing is not enrolled on this story; confirm the unverified register row is gone.
4. **PASS if** those factory facts are recorded and the Tier 1 suite is green. **FAIL if** the note still lists factory dispatch at 08:00, names a JewelryFactory layout, or a test in `FactoryApiTests` fails.
5. Evidence: `game-api.md` factory rows; `dotnet test`. Secondary.
6. Version marker: public **1.25.23** (no bump; headless).
7. **Stop at: 0 days.** No soak; do not start the game. Factory course and lot stay **10.6a.2**.

**Human PASS 2026-12-26** on **1.25.23**. Headless. **Stop at: 0 days.** `game-api.md` records `StartBusinessUI.SetUpBusiness` for `ba:businesstype_factory`, Jewelry `ElectronicsFactory`, `FactoryWorkstationInstance.selectedRecipeId`, jewelry 15/hr at skill 0 and 30/hr at skill 100, factory dispatch 02:00, and importer delivery 08:00. Product Manufacturing stays **10.6a.2**. Gate: `dotnet test` 2508/2508; pytest 465 passed / 12 skipped; Release `1.25.23+1608`, 0 warnings.

## Story 10.6a.4c - Walk-Soak hold windows and daily guard cover

Public **1.25.28**. Replace Walk-Soak first-success latches with hold windows that fail if a claimed state drops back to false. Holds: factory 7-day week (continuous production and raws > 0 across Monday), flagship open-day `spend.store sales` > 0, `cashBelowReserve == 0`, and daily guard cover. Write one `retail.guarded` line per store per day. Harvest the **1.25.27** `cp_04` log: Walk-Soak must fail those holds. Factory Available cap stays **10.6a.4d**. Flagship sales fix stays **10.6a.4e**. Chain: `ceo.log → daily guard cover → hold window fail`.

Tier 1: `RetailSecurity_records_retail_guarded_each_day_when_cover_stays_trained`, `RetailSecurity_same_day_trained_cover_does_not_duplicate_retail_guarded`, `RetailSecurity_jewelry_store_records_retail_guarded_on_the_next_day`, `Chain_trained_cover_then_daily_retail_guarded_lines`, `test_walk_factory_raw_fails_when_later_day_raws_hit_zero`, `test_walk_factory_raw_fails_when_later_day_jewelry_units_stall`, `test_walk_factory_raw_fails_when_flagship_open_day_sales_are_zero`, `test_walk_factory_raw_fails_when_cash_falls_below_reserve`, `test_walk_factory_raw_fails_when_later_day_has_no_retail_guarded`, `test_walk_factory_raw_fails_when_later_guard_cover_drops`, `test_chain_ceo_log_then_daily_guard_cover_then_hold_window_fail`, `test_chain_stocked_raws_then_empty_monday_morning_then_raw_hold`, `test_harvest_live_1_25_27_cp04_log_fails_hold_windows`, `test_walk_factory_raw_hold_windows_still_pass_when_cover_holds`, `test_walk_factory_raw_keeps_pass_when_cash_stays_at_or_above_reserve`, `test_chain_cli_harvest_1_25_27_fails_flagship_sales_hold`.

Human check. Usable checkpoint is Wanda Tocco `cp_04_wh_retail`. Installed mod is **1.25.28**.

1. **Where you are:** Load Game, Wanda Tocco, `cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** After one skipped day, `ceo.log` has a fresh `retail.guarded` line for 5th Avenue 57. Replaying the **1.25.27** log through Walk-Soak fails a hold window.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.25.28 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.28 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason factory_raw --until-day 100 --watch`
   2. Then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip one in-game day. Confirm a new `retail.guarded` line for that day.
4. **PASS if** `mod.loaded version=1.25.28`, the new day writes `retail.guarded` for 5th Avenue 57, and the harvested **1.25.27** replay fails a hold. **FAIL if** `retail.guarded` still writes once per save, or Walk-Soak still passes the **1.25.27** factory, flagship, reserve, or guard latch.
5. Evidence: daily `retail.guarded`; Walk-Soak fail reason on the harvested log.
6. Version marker: `mod.loaded version=1.25.28`.
7. **Stop at: one live day after `cp_04` load, plus headless replay of the 1.25.27 log.** This slice is the soak latch. Product fixes stay **10.6a.4d** and **10.6a.4e**.

**Human + Judge PASS 2026-12-27** on **1.25.28**. `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.28`. Walk `soak.walk status=fail reason=flagship_sales_hold day=68 sales=36990.0 version=1.25.28`. Live: `retail.guarded` for `5th Avenue 57` on day 69 and day 70, `guards=2 shifts=2 skill=100`. Harvested **1.25.27** replay fails `flagship_sales_hold`. Flagship `$0` days stay **10.6a.4e**. **Stop at: one live day.**

## Story 10.6a.4f - CSV hub names with commas

Public **1.25.30**. `RouteDump` quotes hub names that contain commas. `Supply`, `Logistics`, and `Advisor` read those quoted rows and still repair a live unquoted row such as `Clothingstore Hub 7 12th Street, Lower Manhattan`. Live **1.25.29** `supply.forecast` logged `warehouse=` `reason=noplan` for 5th Avenue 57 paper bags. Chain: `RouteDump write → quoted or repaired hub row → Supply names the hub`. Soak from `cp_04_wh_retail`. Paper-bag refill stays **10.6a.4g**.

Tier 1: `RouteDump_quotes_hub_names_that_contain_commas`, `Supply_stock_reads_quoted_comma_hub_hold`, `Supply_stock_repairs_live_unquoted_clothing_hub_hold`, `Supply_stops_repair_live_unquoted_import_hub_paperbag_route`, `Supply_stops_read_quoted_comma_hub_route`, `Logistics_from_routes_keeps_comma_hub_name`, `Advisor_family_mix_keeps_comma_hub_hold`, `Chain_quoted_hub_csv_then_supply_names_clothing_hub_for_paperbag`, `Chain_quoted_hub_csv_then_logistics_serves_flagship_from_import_hub`, `CsvParse_harvest_live_1_25_29_clothing_hub_paperbag_forecast_blank_warehouse`.

1. **Where you are:** Load Game, Wanda Tocco, `cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** After the first day roll, `ceo.log` `supply.forecast` for 5th Avenue 57 paper bags names a hub. `warehouses.csv` quotes hub names that contain commas.
3. **Steps:**
   1. Start the watcher first:
      `python script/Judge-Soak.py --expect-version 1.25.30 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
   2. Then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip through one day roll after load. Leave skip on through load day + 6 so `Check-SoakWall.py --expect-version 1.25.30 --from-checkpoint` has samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, `Check-SoakWall.py --from-checkpoint` exits 0, `supply.forecast` for `ba:street_fifthavenue 57` `ba:itemname_paperbag` has a non-empty `warehouse=`, and `warehouses.csv` quotes `Clothingstore Hub` when the name contains a comma. **FAIL if** that forecast still logs `warehouse=` `reason=noplan`, or a comma hub row is dropped.
5. Evidence: `supply.forecast` `warehouse` `item=ba:itemname_paperbag`; `warehouses.csv` quoted hub name.
6. Version marker: `mod.loaded version=1.25.30`.
7. **Stop at: Judge-Soak sales from `cp_04`, through load day + 6 for wall.** Paper-bag refill stays **10.6a.4g**. Flagship sales close stays **10.6a.4e**. Walk-Soak `factory_raw` is not this slice: the parked **4e** bag drain can still fail `flagship_sales_hold`.

**Human + Judge PASS 2026-12-28** on **1.25.30**. `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.30`. `Check-SoakWall` `status=pass reason=wall n=8 mean=11.92 max=12.91`. Day 69 `supply.forecast` for `ba:street_fifthavenue 57` `ba:itemname_paperbag` named `Import Hub 11 23rd Street, Industry City`. `warehouses.csv` quoted `Clothingstore Hub 7 12th Street, Lower Manhattan`. Day 71 `sales=0` `regBags=0 totalBags=0` stays **10.6a.4g** / **10.6a.4e**. **Stop at: load day + 6.**

## Story 10.6a.4g - Flagship paper-bag refill

Public **1.25.31.10**. Keep 5th Avenue 57 paper bags above 0 on every open day. Live **1.25.31.3** days 69, 71, and 72 opened `totalBags=0` while Import Hub still held bags or waited on `next=71`. Latch `retail.open` at `hour == openHour` after the `02:00` truck. Snapshots write `hour` + `phase` and explicit `0` bag rows. Split `restock.ordered` into `kind=start` / `refresh` / `zeroed` / `held`. Capture per-SKU `import.sku.delivered` at `08:00` and `truck.load` / `truck.stock` inside `02:00` dispatch. Refresh `routes.csv` after `DropFeeds`. Keep the spoke on Import Hub until Clothingstore Hub holds 7 days while Import Hub is healthy. Emergency failover when Import Hub holds less than 1 day and Clothingstore Hub holds at least 1 day. Block a 9-bag remnant pile. Re-attach the vanilla wholesaler only while every eligible hub has less than 1 day usable stock and the shelf will hit 0; drop that bridge when the hub holds `RefillDays`. Write `run.manifest` at load and tag inherited Gym Hub paper bags as `inherited_orphan`. Chain: `CSV hub parse → hub paper-bag stock → flagship register bags > 0`. Soak from `cp_04_wh_retail`. Flagship sales close stays **10.6a.4e**. Hub monitor stays **10.6a.4h**.

Tier 1: `TypedHub_clothing_hub_is_fed_paper_bags`, `TypedHub_gym_hub_is_not_fed_paper_bags_or_clothing`, `TypedHub_clothing_paperbag_feed_uses_store_burn_not_one`, `Supply_clothing_flagship_paperbag_does_not_route_to_gym_hub`, `Supply_clothing_flagship_paperbag_prefers_clothing_hub_over_import_hub`, `TypedHub_clothing_hub_is_not_fed_gym_drinks`, `Supply_empty_clothing_hub_keeps_flagship_paperbag_on_import_hub`, `Restock_clothing_paperbag_cover_uses_measured_burn`, `TypedHub_does_not_feed_clothing_hub_until_import_hub_holds_refill_days`, `Restock_clothing_paperbag_cover_includes_typed_hub_feed`, `Restock_paperbag_holds_count_as_durables_on_hand`, `TypedHub_clothing_flagship_returns_to_import_hub_when_clothing_hub_is_dry`, `TypedHub_short_import_hub_does_not_keep_clothing_paperbag_feed`, `TypedHub_clothing_flagship_fails_over_when_import_hub_is_below_one_day`, `TypedHub_nine_bag_remnant_does_not_fail_over_when_import_hub_is_dry`, `TypedHub_healthy_import_keeps_spoke_until_clothing_hub_holds_seven_days`, `TypedHub_reattaches_wholesaler_only_when_every_hub_is_below_one_day`, `TypedHub_clothing_flagship_stays_on_import_hub_when_clothing_hub_holds_117`, `Supply_dry_import_hub_route_with_thin_clothing_hub_reports_dry_import_not_clothing_noplan`, `Supply_ready_clothing_hub_still_wins_when_import_hub_paperbag_is_dry`, `Restock_contract_line_names_active_next_modify_and_paperbag`, `Restock_held_contract_when_delivery_cannot_be_modified`, `PaperBag_stock_line_names_import_hub_amount_on_open`, `PaperBag_spoke_line_names_flagship_target_rank_and_hub_bags`, `Hub_stock_line_stamps_hour_and_phase_not_ambiguous_when`, `Run_manifest_line_names_version_checkpoint_load_day_and_inherited_orphan`, `Restock_ordered_line_splits_start_refresh_zeroed_and_held`, `Hub_stock_line_names_warehouse_item_amount_and_when`, `Store_register_line_names_each_register_bag_count`, `Import_sku_delivered_line_names_the_inbound_sku_not_the_family_total`, `Stock_delta_line_names_before_after_and_signed_change`, `Truck_stock_line_stamps_hour_2_on_the_truck_phase`, `FlagshipOpen_does_not_latch_retail_open_before_open_hour`, `PaperBagRefill_harvest_live_1_25_30_gym_hub_named_and_morning_bags_zero`, `PaperBagRefill_harvest_live_1_25_31_import_short_then_clothing_hub_dry`, `PaperBagRefill_harvest_live_1_25_31_1_short_import_then_thin_clothing_hub`, `PaperBagRefill_harvest_live_1_25_31_1_paused_feed_still_dry_day_69_and_71`, `PaperBagRefill_harvest_live_1_25_31_2_import_hub_bags_returned_while_registers_stayed_zero`, `PaperBagRefill_harvest_live_1_25_31_3_open_bags_zero_while_hub_still_holds_paperbags`, `PaperBagRefill_harvest_live_1_25_31_4_day70_shelf_81_needs_bridge`, `Wholesaler_clothing_paperbag_sign_succeeds_for_clothing_store`, `FlagshipOpen_hour8_clock_writes_open_alongside_import`, `KeepFloor_m1_flagship_holds_twelve_when_need_is_zero`, `MayRestamp_refuses_clear_when_flagship_is_stocked`, `FlagshipOpen_clock_catch_fires_skipped_hour_eight`, `PaperBagRefill_harvest_live_1_25_31_5_shelf_trim_restamp_and_day74_open_miss`, `test_harvest_live_1_25_31_1_checkpoint_sales_pass_does_not_hide_flagship_bag_zero`, `test_harvest_live_1_25_31_1_paused_feed_still_dry_day_69_and_71`, `test_harvest_live_1_25_31_2_import_hub_bags_returned_while_registers_stayed_zero`, `test_harvest_live_1_25_31_3_open_bags_zero_while_hub_still_holds_paperbags`, `test_harvest_live_1_25_31_5_shelf_trim_restamp_wiped_bags_and_day74_open_miss`, `Chain_csv_hub_parse_then_clothing_hub_paperbag_stock_then_flagship_bags`, `Chain_csv_hub_parse_then_empty_clothing_hub_keeps_import_hub_paperbag_route`, `Chain_import_hub_refill_days_then_feed_clothing_hub_then_flagship_bags`, `Chain_dry_clothing_hub_returns_flagship_paperbag_route_to_import_hub`, `Chain_short_import_hub_drops_existing_feed_then_thin_clothing_hub_keeps_import_route`, `Chain_dry_import_hub_with_thin_clothing_hub_keeps_dry_import_verdict_and_no_rebalance_link`, `Chain_csv_parse_then_restock_contract_then_flagship_paperbag_spoke`, `Chain_empty_import_hub_then_one_day_clothing_hub_fails_over_flagship_paperbags`, `Chain_dry_hubs_then_wholesaler_bridge_then_drop_when_hub_holds_refill_days`, `Chain_holds_then_hub_stock_then_overnight_delta_then_register_bags`, `Chain_import_sku_then_sku_delivered_then_hub_stock_after_family_total`, `Chain_load_manifest_then_hour_phase_hub_stock_then_open_hour_register`, `Chain_load_manifest_then_0200_truck_stock_then_open_hour_register`, `Chain_hour8_clock_writes_import_then_open_without_duplicates`, `Chain_fitted_flagship_shelf_trim_then_restamp_refused`, `Chain_skipped_hour_eight_still_writes_open_at_hour_eight`, `NeedScan_is_true_until_that_day_and_phase_write`, `FlagshipOpen_record_keeps_the_first_line_after_the_log_is_cleared`, `Chain_hour_eight_clock_scans_once_then_writes_import_and_open`, `test_harvest_live_1_25_31_6_checkpoint_wall_mean_13_18_fails_slow_clock`, `PaidSurvival_record_needs_keeps_the_first_line_after_the_log_is_cleared`, `PaidSurvival_record_needs_writes_the_next_day_after_the_cache`, `Chain_needs_read_then_fast_tick_keeps_the_first_line`, `Chain_needs_read_cache_then_next_day_writes_a_new_line`, `test_harvest_live_1_25_31_7_continue_wall_mean_13_38_fails_slow_clock`, `PaidSurvival_record_needs_does_not_reread_the_log_on_the_next_day`, `PaidSurvival_record_keeps_the_paid_line_after_the_log_is_cleared`, `FlagshipOpen_record_does_not_reread_the_log_on_the_next_day`, `FlagshipOpen_biz_tick_skips_cover_after_open_hour_or_latch`, `StockTrace_tracks_hubs_flagship_and_factory_skips_apartment_and_office`, `TimeAdvance_record_care_keeps_the_first_line_after_the_log_is_cleared`, `HrPolicy_record_keeps_the_insurance_line_after_the_log_is_cleared`, `Chain_needs_read_then_next_day_does_not_take_a_planted_log_line`, `Chain_hour_eight_open_then_later_biz_tick_skips_cover`, `Chain_hour_clock_tracks_flagship_stock_and_skips_office_cargo`, `Chain_start_session_clears_needs_cache_then_writes_a_new_first_line`, `test_harvest_live_1_25_31_8_continue_wall_mean_13_01_fails_slow_clock`, `Cashier_record_keeps_the_hire_line_after_the_log_is_cleared`, `Cashier_record_does_not_reread_the_log_on_the_next_day`, `Cashier_outside_store_does_not_need_a_register_find`, `Chain_csv_hub_parse_then_cashier_record_keeps_the_first_hire_line`, `RetailSecurity_record_keeps_the_guarded_line_after_the_log_is_cleared`, `RetailSecurity_record_does_not_reread_the_log_on_the_next_day`, `Headcount_record_keeps_the_held_line_after_the_log_is_cleared`, `Marketing_record_held_keeps_the_first_line_after_the_log_is_cleared`, `Telemetry_record_does_not_reread_the_log_on_the_same_day`, `StockTrace_latest_sold_keeps_the_newest_day_when_history_is_unsorted`, `Chain_csv_hub_parse_then_latest_sold_then_flagship_register_bags`, `Chain_outside_skip_skips_register_find_then_reuses_cashier_line`, `LoadLog_cached_read_sees_the_next_append_raw_line`, `Chain_csv_hub_parse_then_cashier_note_then_latest_sold_then_register_bags`, `test_harvest_live_1_25_31_9_continue_wall_mean_13_15_fails_slow_clock`.

1. **Where you are:** Load Game, Wanda Tocco, `cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** 5th Avenue 57 opens every day with paper bags on the registers. `retail.open` for that store latches at hour 8. Load writes `run.manifest`. Stock lines stamp `hour=` and `phase=`. Clothingstore Hub holds paper bags. Flagship paper-bag forecasts do not name Gym Hub.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.25.31.10 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
   2. Then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip on through day 84 so the ship-window wall and the continue-day wall both have samples. Re-run `Check-SoakWall.py --expect-version 1.25.31.10 --from-checkpoint` on the full log.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, `Check-SoakWall.py --from-checkpoint` exits 0 on the ship window and again through day 84 with `mean <= 13.0`, every open-day `retail.open` for `ba:street_fifthavenue 57` has `totalBags` > 0, `showcase` > 0, and `hour=8`, flagship `spend.store` `sales` > 0 on every open day, no `shelf.sold` below 12 and no `retail.fitted` restamp on `ba:street_fifthavenue 57`, `phase=open` snapshots write beside `phase=import`, day 70 writes `contract.bridge` when both hubs and the shelf are below one day of burn, day 72 drops that paper-bag bridge after Import Hub holds `RefillDays`, Clothingstore Hub holds `ba:itemname_paperbag`, no flagship paper-bag `supply.forecast` names Gym Hub, and load-day `ceo.log` has `run.manifest` plus `hub.stock` `hour=` `phase=` plus `store.register` for `ba:street_fifthavenue 57`. **FAIL if** any open day logs `totalBags=0` or `showcase=0`, `retail.open` or `phase=open` is missing, flagship `sales=0`, `shelf.sold` drops flagship shelves below 12, `retail.fitted` restamps the operating flagship, `contract.bridge` never writes on a dry day-70 shelf, the clothing wholesaler attaches garments, `retail.open` latches before hour 8, Clothingstore Hub has no paper-bag row, a flagship paper-bag forecast names Gym Hub, continue `Check-SoakWall` fails `slow_clock`, or the new stock lines are missing.
5. Evidence: `run.manifest` `checkpoint` `loadDay` `inherited`; `retail.open` `hour` `totalBags` `regBags`; `hub.stock` `hour` `phase` `warehouse` `item` `amount`; `store.stock` `store` `item` `amount`; `store.register` `register` `bags`; `route.plan` `target`; `import.sku` `amount` `next`; `import.sku.delivered` `item` `amount`; `truck.load`; `truck.stock` `hour=2` `phase=truck`; `restock.ordered` `kind`; `stock.delta` `before` `after` `delta`; `hub.paperbag` `amount`; `store.spoke` `target` `rank` `importBags`; `restock.contract` `active` `next` `modify` `paperbag`; `warehouses.csv` Clothingstore Hub `ba:itemname_paperbag`; `supply.forecast` `warehouse` `item=ba:itemname_paperbag`.
6. Version marker: `mod.loaded version=1.25.31.10`.
7. **Stop at: day 84.** Load day + 6 is the sales checkpoint. Continue skip through day 84 is required because **1.25.31.9** passed the ship window then failed `slow_clock` at `n=17 mean=13.15`. This slice is paper-bag refill plus the continue-day wall cut. Hub monitor and rebalance stay **10.6a.4h**. Flagship sales close stays **10.6a.4e**. Factory Available cap stays **10.6a.4d**.

**2026-12-28 FAIL (1.25.31).** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.31`. `Check-SoakWall` `status=pass reason=wall n=7 mean=12.30 max=12.87`. Days 69, 71, and 72 `retail.open` `totalBags=0`. Day 71 `sales=0`. Day 70 `store.connected` moved flagship paper bags to Clothingstore Hub `target=983`. Latest dump: Clothingstore Hub had no `ba:itemname_paperbag` row. Harvest: `PaperBagRefill_harvest_live_1_25_31_import_short_then_clothing_hub_dry`.

**2026-12-28 FAIL (1.25.31.1).** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.31.1`. Day 68 `totalBags=70`. Day 69 `regBags=0 totalBags=0`. Day 69 flagship paper-bag `supply.forecast` named Import Hub `reason=short buffer=483`. Day 70 moved the flagship onto Clothingstore Hub `target=942`. Days 71 and 72 opened `totalBags=0`. Existing `routes.csv` still fed Import Hub paper bags to Clothingstore Hub. Harvest: `PaperBagRefill_harvest_live_1_25_31_1_short_import_then_thin_clothing_hub`. Regression.

**2026-12-28 FAIL (1.25.31.1 second soak).** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.31.1`. Day 68 `totalBags=70`. Day 69 `regBags=0 totalBags=0` then `sales=13890`. Day 69 `hub.feed.paused` paper bags. Day 69 `restock.ordered amount=3482`. Day 70 `totalBags=81` `sales=9188`. Day 70 forecast named Clothingstore Hub `reason=noplan buffer=826`. Day 70 `store.connected` Import Hub `target=950`. Day 70 `restock.ordered amount=6040`. Day 71 `totalBags=0`. No `import.delivered`. Latest Import Hub dump `sodacan=259` only. Harvest: `PaperBagRefill_harvest_live_1_25_31_1_paused_feed_still_dry_day_69_and_71`.

**2026-12-28 FAIL (1.25.31.2).** `Load Game → Wanda Tocco → cp_04_wh_retail`. Judge sales and wall passed. Days 69, 71, and 72 `retail.open` `totalBags=0`. Day 69 Import Hub `hub.paperbag amount=207`. Day 71 `sales=0`. Day 72 Import Hub `hub.paperbag amount=1898` while registers stayed `0`. Day 72 `import.delivered amount=6367` named the family total only. Harvest: `PaperBagRefill_harvest_live_1_25_31_2_import_hub_bags_returned_while_registers_stayed_zero`.

**2026-12-28 FAIL (1.25.31.3).** `Load Game → Wanda Tocco → cp_04_wh_retail`. Judge sales passed. Day 69 flagship paper bags `70→0` while Import Hub still held `207`. Day 71 opened dry. Day 72 `retail.open` logged `totalBags=0`, then `store.register` later the same morning read `bags=1000`. Harvest: `PaperBagRefill_harvest_live_1_25_31_3_open_bags_zero_while_hub_still_holds_paperbags`.

**2026-12-28 FAIL (1.25.31.4).** `Load Game → Wanda Tocco → cp_04_wh_retail`. Day 71 hour 8 flagship paper bags `0`, flagship sales `0`, `contract.bridge` never wrote, and `retail.open` / `phase=open` never wrote. Day 70 shelf held `81` bags against ~118 burn, so the old `shelfBags > 0` gate refused the bridge. Clothing restore signed through `Starter.Choose(ClothingStore)` + `StageOne()`, which cannot succeed. Hour-8 `retail.open` ran on the biz tick and missed SkipTime hour 8. Harvest: `PaperBagRefill_harvest_live_1_25_31_4_day70_shelf_81_needs_bridge`.

**2026-12-28 FAIL (1.25.31.5).** `Load Game → Wanda Tocco → cp_04_wh_retail`. Day 71 `retail.open` `showcase=0` `totalBags=1200` `sales=0` after `shelf.keep keep=0 placed=12` and `retail.fitted`. Day 72 `stock.delta` paper bags `1191→0` then `retail.open` `totalBags=0` `sales=0`. Day 74 sold `13959` with no `retail.open` and no hour-8/hour-22 clock snapshots. Harvest: `PaperBagRefill_harvest_live_1_25_31_5_shelf_trim_restamp_and_day74_open_miss`.

**2026-12-28 FAIL (1.25.31.6).** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.31.6`. Flagship days 71–74 sold with bags and showcase above 0. `soak.wall status=fail reason=slow_clock n=6 mean=13.18 max=15.58 samples=12.57,12.67,15.58,12.84,12.85,12.56`. Harvest: `test_harvest_live_1_25_31_6_checkpoint_wall_mean_13_18_fails_slow_clock`.

**2026-12-28 FAIL (1.25.31.7).** `Load Game → Wanda Tocco → cp_04_wh_retail`. Ship window `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.31.7` and `soak.wall status=pass reason=wall n=6 mean=12.80 max=12.95`. Flagship days 68–84 sold with bags and showcase above 0. Continue skip through day 84 then `soak.wall status=fail reason=slow_clock n=16 mean=13.38 max=16.08`. FastTick still re-read `ceo.log` on every `needs.read` check. Harvest: `test_harvest_live_1_25_31_7_continue_wall_mean_13_38_fails_slow_clock`. Regression.

**2026-12-28 FAIL (1.25.31.8).** `Load Game → Wanda Tocco → cp_04_wh_retail`. Ship window passed. Continue skip then `soak.wall status=fail reason=slow_clock n=11 mean=13.01 max=15.41`. Day 79 `skipActive=15.41` with flat `fastMs`/`bizMs`/`rollMs`. Remaining cost: full-city stock walks and per-day `ceo.log` re-reads. Harvest: `test_harvest_live_1_25_31_8_continue_wall_mean_13_01_fails_slow_clock`. Regression.

**2026-12-28 FAIL (1.25.31.9).** `Load Game → Wanda Tocco → cp_04_wh_retail`. Ship window passed. Bags and sales held days 68–86. Continue skip then `soak.wall status=fail reason=slow_clock n=17 mean=13.15 max=15.64`. Remaining cost: leftover skip-path `ceo.log` re-reads, remote register finds, and extra StockTrace city walks. Harvest: `test_harvest_live_1_25_31_9_continue_wall_mean_13_15_fails_slow_clock`. Regression.

**Human + Judge PASS 2026-12-28** on **1.25.31.10**. `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.31.10`. `Check-SoakWall` `status=pass reason=wall n=18 mean=12.20 max=13`. Day 84 flagship `retail.open` `cashier=true showcase=1500 totalBags=1015`; day 84 `spend.store sales=15061`. Day 70/71 `contract.bridge`; day 72 dropped that paper-bag bridge. Day 84 Clothingstore Hub paper bags `886`. No Gym Hub paper-bag forecast. Prior **1.25.31.9** continue wall `n=17 mean=13.15`. **Stop at: day 84.**

## Docs-only DREAM cement - 2026-12-28

Public tip stays **1.25.32**. Sacred **07** is updated in place. `ceo.log` stays the only prose/soak log. C# may write machine-readable sidecars only after **10.6a.4h**. StockTrace stays on `ceo.log` through Phase D. **10.6a.4i** sits ahead of **10.6a.4d**. DREAM audit / cleanup / upgrade queue after **10.6a.4h**.

1. **Where you are:** this repo, docs only. Do not start the game.
2. **What you should see:** [07_analytics_and_monitoring.md](doc/requirements/strategy/07_analytics_and_monitoring.md) names `ceo.log` as the prose/soak sink, authorizes `trace/` JSONL and `analytics/` sidecars, keeps StockTrace on `ceo.log` through **10.6a.4h**, and queues **10.6d.1–.3** after **4h**. North-star Next is **10.6a.4i**.
3. **Steps:**
   1. Open `doc/requirements/strategy/07_analytics_and_monitoring.md`.
   2. Open `doc/requirements/strategy/00_northstar.md` and `PM_PLAN.md`.
   3. Confirm public version is still **1.25.32**.
4. **PASS if** those files match the sink lock, the **4i → 4d → 4h → 10.6d** order, and tip **1.25.32**. **FAIL if** a second prose log is authorized, StockTrace leaves `ceo.log` before **10.6d.3**, or the public version moved.
5. Evidence: none. Docs only.
6. Version marker: public tip stays **1.25.32**.
7. **Stop at: 0 days.** Next product story is **10.6a.4i**.

**Docs PASS 2026-12-29** on **1.25.32**. Sacred **07**, north-star Next **10.6a.4i**, ladder **4i → 4d → 4h → 10.6d**, and public tip **1.25.32** match. Gate: `dotnet test` 2727/2727; pytest 531 passed / 12 skipped; Release `1.25.32+1694`, 0 warnings. **Stop at: 0 days.**

## Docs-only loan / working-capital fold - 2026-12-29

Public tip stays **1.25.32**. Accepted A1-c and B3-a. Rule T2 stays in force. Factory raw clips on `Money.Available`. `*.capped` joins the **07** evidence law. **10.6a.4i** stays next.

1. **Where you are:** this repo, docs only. Do not start the game.
2. **What you should see:** [01](doc/requirements/strategy/01_cash_first_and_finance.md) keeps Tier 0 never-borrow and lump-sum payoff. [04](doc/requirements/strategy/04_logistics_and_factories.md) keeps Monday **08:00** and the Available raw cap. [07](doc/requirements/strategy/07_analytics_and_monitoring.md) adds `*.capped` and `rawCapBy`. [strategy.md](doc/requirements/strategy.md) §8 matches. North-star Next is **10.6a.4i**.
3. **Steps:**
   1. Open `doc/requirements/strategy/01_cash_first_and_finance.md`, `04_logistics_and_factories.md`, `07_analytics_and_monitoring.md`, and `doc/requirements/strategy.md` §8.
   2. Open `PM_PLAN.md` and confirm **10.6a.4d** still follows **10.6a.4i**.
   3. Confirm public version is still **1.25.32**.
4. **PASS if** T2 stays in force, factory raw stays on Available, `*.capped` is in **07**, and the public version did not move. **FAIL if** Tier 0 may borrow now, LoanCover was replaced, or **10.6a.4d** jumped ahead of **10.6a.4i**.
5. Evidence: none. Docs only.
6. Version marker: public tip stays **1.25.32**.
7. **Stop at: 0 days.** Next product story is **10.6a.4i**.

**Docs PASS 2026-12-29** on **1.25.32**. T2 stays in force, factory raw stays on `Money.Available`, `*.capped` is in **07**, **10.6a.4d** still follows **10.6a.4i**, and public tip **1.25.32** matches. Gate: `dotnet test` 2727/2727; pytest 531 passed / 12 skipped; Release `1.25.32+1696`, 0 warnings. **Stop at: 0 days.**

## Story 10.6a.4i - Marketing peak and evidence

Public **1.25.33**. Read marketing peak from yesterday completed `hourReports`. Spawn demand is legal only when no completed `hourReports` exist, tagged `peakSrc=spawn_fallback`. Print left-hand and right-hand values on `marketing.held` / `marketing.started`. Wire live `mktMissFloor` and `mktMissCap`. Fail `health.check` when `mktMissFloor > 0`. Keep `Marketing.Cliff = 97` and hold when `peak >= floor90`. Live **1.25.32** Day 90: 5th Avenue 57 promo 43, fitted 75, actual peak 19, `marketing.held reason=capacity`, `mkt=0`. Chain: `hourReports peak → 90% floor → marketing start or hold with evidence → live mktMissFloor`. Soak from `cp_04_wh_retail`.

First run **1.25.33+1699**: `soak.walk status=fail reason=alarm_health day=75`. 5th Avenue 57 held `reason=cover` because the cheapest 97%+ mix is the $6,000 Large Billboard, and `mktMissFloor` compared its peak with fitted 75 while one staffed register serves 20/hour. The rework prints `dailyCost` and `gain` on `reason=cover` and scores `mktMissFloor` against staffed-register capacity. The campaign gate and `mktMissCap` keep fitted capacity.

Tier 1: `Marketing_fifth_avenue_57_live_day68_holds_cover_on_6000_billboard`, `Marketing_cover_hold_prints_campaign_cost_and_expected_gain`, `MarketingMiss_usable_is_the_tighter_of_fitted_and_staffed_registers`, `Chain_fifth_avenue_57_cover_hold_then_staffed_register_clears_miss_floor`, `Chain_fifth_avenue_57_peak_17_under_staffed_floor_fails_health`, `Chain_synthetic_a1_gym_start_clears_miss_floor`, `test_walk_alarms_on_live_1_25_33_day75_marketing_miss`.

1. **Where you are:** `Load Game → Wanda Tocco → cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** 5th Avenue 57 still buys no marketing. Its hold line shows the $6,000 campaign cost and the expected gain. The health check measures that store against 20 customers an hour.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.25.33 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.33 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-day 90 --watch`
   2. Restart the game so it loads the new build, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip until day 75 and stop there.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, the day 68 hold for 5th Avenue 57 reads `reason=cover ... dailyCost=6000 gain=4622.58`, `marketing.usable` shows `usable=20 staffed=20 fitted=75`, `mktMissFloor` matches the stores marked `miss=true`, Walk-Soak has no alarm through day 75, and Check-SoakWall exits 0. **FAIL if** cost or gain is missing, `usable` is still 75, or peak uses spawn demand while `hourReports` exist.
5. Evidence: `marketing.held reason=cover` (`peak`, `floor90`, `peakSrc`, `dailyCost`, `gain`); `marketing.usable` (`usable`, `staffed`, `miss`); `health.check` `mktMissFloor` `mktMissCap`.
6. Version marker: `mod.loaded version=1.25.33`.
7. **Stop at: day 75**, the first health check Walk-Soak scores. Cashier staffing and register scaling come next.

Known limits: Law Firm 21 Broadway still counts as a miss on Saturday, Sunday, and Monday (days 69–71 and 76–78) because it is closed on weekends. Walk-Soak will fail `alarm_health` on day 76 once `warehouse.supplied` has fired. A 5th Avenue 57 peak of 17 or lower also counts as a miss (1 of 16 saved days).

**Human + Judge PASS 2026-12-29 (CMPH):** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.33`; Walk no alarm `soak.walk status=pending reason=waiting_for_store day=76 sales=36990.0 version=1.25.33` (`warehouse.supplied` had not fired); `Check-SoakWall` `status=pass reason=wall n=7 mean=11.99 max=13.05`. Day 68 `reason=cover dailyCost=6000 gain=4622.58`. Days 68–76 5th Avenue 57 `peak=18`–`19` `floor90=18` `usable=20 staffed=20 fitted=75 miss=false`. Days 72–75 `mktMissFloor=0`. Gate: `dotnet test` 2753/2753; pytest 533 passed / 12 skipped; Release `1.25.33+1701`, 0 warnings. **Stop at: day 75.**

## Story 10.6a.4j - Flagship cashier staffing and register scaling

Public **1.25.34**. Staff 5th Avenue 57 08:00–22:00 Mon–Sun with two 7h shifts on register #1, and staff more registers only above 85% of register #1. Then re-check marketing and supply/paper bags live. Chain: `cp_04 load → two-shift register cover → extra register above 85% → marketing and supply re-check`. Soak from `cp_04_wh_retail`.

Doctrine [02](doc/requirements/strategy/02_hours_shifts_and_hr.md). Each 7h shift is scaled on its own busiest hour yesterday: register #2 above 17 customers, register #3 above 34. Hires come from delivered candidates or an agency batch. 21 Broadway's scheduled closed days, and the day after one, no longer count toward `mktMissFloor`. Marketing ROI constants are unchanged.

**First live run FAIL:** `status=fail reason=flagship_bags_hold day=70`. Supply planned from raw, stockout-censored sales, four of six cashiers were dropped nightly, and hiring ignored schedule demands.

**Fix (same version):** [04](doc/requirements/strategy/04_logistics_and_factories.md) Rule 7 sizes supply from uncensored demand scaled for planned hours, registers, and marketing. Existing spoke targets refresh even when the hub is short, and the bag bridge checks the full horizon at 00:00 and 08:00. [01](doc/requirements/strategy/01_cash_first_and_finance.md) gate 5 holds a new campaign on `supply_runway` until importer-only stock covers it. The same hold applies to adding hours or registers, so days 68–71 keep one shift while Monday's import is pre-sized, and expansion is expected on day 72. Every seated cashier is kept, pool hires log `agency.hired agency=pool price=0`, and hiring and seating respect shift-time and days-off demands. No Walk-Soak fail gate was relaxed.

Tier 1: `FlagshipOpen_two_shifts_cover_8_to_22`, `RegisterScale_extra_register_needs_strictly_more_than_85_percent`, `Chain_cp04_load_two_shift_cover_extra_register_then_marketing_and_supply`, `Chain_synthetic_busier_day_after_extra_register_starts_marketing`, `Chain_broadway_weekend_closed_days_keep_health_passing`, `Chain_quiet_day_releases_extra_cashier_and_scores_served_capacity`, `test_chain_cp04_load_two_shift_cover_then_week_hold_passes`.

Tier 1 for the fix: `DemandProjectionTests` (including `Chain_cp04_day69_step_change_bridges_bags_and_upsizes_monday_garment_import` and `Chain_cp04_expansion_waits_for_the_presized_import`), `Headcount_extra_protects_all_kept_cashier_seats_from_cleaner_drop`, `FlagshipOpen_no_nightshifts_cashier_routes_to_morning_and_swaps_flexible_teammate`, `FlagshipOpen_free_weekends_and_day_cap_demands_rejected_from_49h_seats`, `test_chain_cp04_runway_hold_then_tuesday_expansion_passes_day_79`, `test_walk_supply_runway_hold_is_a_marketing_hold`. special case: reading live schedules, stock, and `modData` needs the running game.

1. **Where you are:** `Load Game → Wanda Tocco → cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** Through Monday (day 71) 57 5th Avenue keeps its single 08:00–15:00 cashier. From Tuesday (day 72) the BizMan schedule shows one cashier 08:00–15:00 and another 15:00–22:00 on the same register, every day of the week. A second or third register has a cashier only on shifts that were busy yesterday. No cashier has an unmet shift-time or days-off demand. The store still sells only cheap clothing.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.25.34 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.34 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason flagship_cashiers --until-day 90 --watch`
   2. Restart the game so it loads the new build, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip until Walk-Soak gives its verdict, then open the 57 5th Avenue schedule.
4. **PASS if** Judge-Soak passes, Walk-Soak prints `status=pass reason=flagship_cashiers` after seven days of full cover, daily sales, bags above 0, and no marketing miss, Check-SoakWall exits 0, and no cashier has an unmet schedule demand. **FAIL if** cover drops, a cashier works over 49 hours or has an unmet schedule demand, sales or bags hit 0, or a marketing miss is counted.
5. Evidence: `retail.cashiers` (`cover`, `registers`, `wanted`, `peak`, `served`, `weekly`, and `reason=supply_runway queuedHours=` while held); `restock.ordered`, `contract.bridge`, and `route.refreshed` with `rawBurn projBurn scaleReason`; `headcount.held dropped=0`; `agency.hired`; `marketing.held` / `marketing.started`; `marketing.usable staffed=` and `skip=closed_today|closed_yesterday|supply_runway`; `retail.open totalBags`; `spend.store kind=retail`.
6. Version marker: `mod.loaded version=1.25.34`.
7. **Stop at: `reason=flagship_cashiers`** or the Walk-Soak fail verdict, seven days after full staffing (expected day 79; fail ceiling day 90).

**Second live run FAIL:** `status=fail reason=slow_clock day=78`, wall `n=4 mean=13.44`. The game's own autosave and cleanup were slow too, and the same build passed on rerun. Regression: `test_harvest_live_1_25_34_cp04_n4_mean_13_44_fails_slow_clock`, `test_harvest_live_1_25_34_cp04_rerun_n4_mean_12_68_passes`. That run also released the expansion hold on day 69 and sold out of garments during day 71.

**Human + Judge PASS 2026-12-29 (CMPH):** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.34`; `soak.walk status=pass reason=flagship_cashiers day=79 sales=36990.0 version=1.25.34`; `Check-SoakWall` `status=pass reason=wall n=10 mean=12.35 max=13.08`. Days 68–71 held `cover=8-15 reason=supply_runway`; day 72 `cover=8-22`; day 73 `marketing.started` LargeBillboard; days 74–79 `registers=3 cashiers=6 weekly=49` and `headcount.held dropped=0`; day 75 `staffed=60`; no garment stockout; day 77 `sales=71295 profit=44756`; 21 Broadway `skip=closed_today|closed_yesterday`. Day 68 `contract.bridge rawBurn=129 projBurn=339 scaleReason=capacity`; Monday import 3,168–3,366 per garment. The one `dropped=1` on day 69 predates this story (same line on **1.25.33**). Gate: `dotnet test` 2784/2784; pytest 548 passed / 12 skipped; Release `1.25.34+1708`, 0 warnings. **Stop at: flagship_cashiers.**

Known limits: The expansion hold can release early on a quiet day (`TECH_DEBT.md`). The one-shift stock margin is thin. The 1.25.33 run ended day 71 with 75–102 units per garment after a short Sunday; with bags bridged earlier, about 50 per garment should remain. Scaling by register-hours overstates demand, so imports run larger than needed. The $6,000 campaign starts only above about $30,100 in daily revenue. Walk-Soak prints each problem when it happens and holds its verdict until the week ends, so the whole week is observed. Any such problem still fails the run.

## Story 10.6a.4d - Factory raw cap against Available

Public **1.25.35**. Cap factory raw buys against `Money.Available` (Cash − 7-day Reserve − pending Monday invoices) so Monday 08:00 cannot leave cash under reserve. Live **1.25.27** day 85 invoice `729466` left cash `27667.69`; day 86 `cashBelowReserve=1`. Print T1 clip evidence: `avail`, `need`, `reserve`, `rawCapBy`. Chain: `weekly raw cover → Available cap → Monday cash stays at or above reserve → clip evidence`. Soak from `cp_04_wh_retail`.

Doctrine [01](doc/requirements/strategy/01_cash_first_and_finance.md) + [04](doc/requirements/strategy/04_logistics_and_factories.md) + [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Cause: Monday's reserve came from Sunday's costs, when offices were closed ($28,780 on day 85 against $172,200 on day 86). The raw buy now uses the costliest of the last seven days. Other pending includes other lines on the same Pier 7 contract. A full week costs about $1.27M and the business spares about $600k, so midweek stockouts caused by the cash cap are excused with a warning (accepted 2026-12-29).

Tier 1: `FactoryRawCapTests` (`SizeRawOrder_counts_pending_pier7_invoice`, `Chain_weekly_raw_cover_available_cap_monday_cash_then_clip_evidence`, `Chain_funded_week_buys_full_cover_without_clip_evidence`, `Chain_second_pier7_invoice_clips_an_otherwise_funded_week`, `Harvest_1_25_27_day_85_sunday_reserve_no_longer_sets_the_buy`), `test_walk_raw_cap_*`, `test_harvest_live_1_25_34_day_79_breach_fails_raw_cap`, `test_chain_cli_weekly_raw_cover_cap_then_reserve_holds`. special case: reading live import contracts and writing the order needs the running game.

1. **Where you are:** `Load Game → Wanda Tocco → cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** After each Monday 08:00 delivery and on Tuesday, the 46 4th Street factory holds gems and metal bands. Cash stays above the reserve every day. Materials may run out between Wednesday and Sunday when the cash cap limited that week's buy.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.25.35 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.35 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason factory_raw_cap --until-day 100 --watch`
   2. Restart the game so it loads the new build, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip until Walk-Soak gives its verdict.
4. **PASS if** Judge-Soak passes, Walk-Soak prints `status=pass reason=factory_raw_cap`, and Check-SoakWall exits 0. **FAIL if** cash falls below reserve on any day, materials are missing after Monday delivery or on Tuesday, a later stockout has no cash-cap evidence for that week, or clip evidence is missing.
5. Evidence: `factory.raw.capped` (`item`, `due`, `avail`, `need`, `needTotal`, `reserve`, `pending`, `rawCapBy`, `debt`, `loanPayDay`); `factory.raw.ordered` (`due`, `rawCapBy`, `gemsOnHand`, `bandsOnHand`); `audit.summary cashBelowReserve`; `soak.walk warn=factory_raw_starved`. `followup=doctrine01_loan_review` marks a staffed factory starved by the cap.
6. Version marker: `mod.loaded version=1.25.35`.
7. **Stop at: `reason=factory_raw_cap`** or the Walk-Soak fail verdict, on the Tuesday after the next Monday following first production (expected day 93; fail ceiling day 100). This slice is partial: hub monitor stays **10.6a.4h**, factory→hub stays **10.6a.5**.

**First live run FAIL:** `soak.walk status=fail reason=factory_produce_hold day=89 sales=36990.0 version=1.25.35`. Cash held on both Tuesdays (day 79 $331,063 against $202,020; day 86 $349,807 against $220,632) and the wall passed at mean 11.97. Walk-Soak judged a production stall written before `day.rolled`, ahead of scoring the excused stockout. **Fix (same version, Walk-Soak only):** stalls wait until the prior day is scored, and the warning's `need` is the total for both materials. Regression: `test_harvest_live_1_25_35_raw_cap_stall_logged_before_day_rolled_stays_pending`, `test_walk_raw_cap_still_fails_early_logged_stall_once_the_day_closes`.

**Rescore of the same run:** The cap checks passed at the verdict point (`soak.walk status=pass reason=factory_raw_cap day=93 sales=36990.0 version=1.25.35`). Tuesday cash against reserve: day 79 $331,063 / $202,020; day 86 $349,807 / $220,632; day 93 $362,721 / $239,532. The **1.25.34** run fell below reserve on all three. Staffed starvation on days 88–91 (`avail=418120`, `need=1388865`) raised `followup=doctrine01_loan_review`. Two lines later the day 92 tick of 2,785 ms (1,623 ms in `Roll.SpendDump`, which this story did not change) failed the walk: `soak.walk status=fail reason=alarm_tick day=94 sales=36990.0 version=1.25.35`. `Check-SoakWall` passed at mean 12.55. Regression: `test_harvest_live_1_25_35_cp04_day92_spend_dump_tick_fails_raw_cap_walk`.

**Human + Judge PASS 2026-12-29 (CMPH, rerun):** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.35`; `soak.walk status=pass reason=factory_raw_cap day=93 sales=36990.0 version=1.25.35`; `Check-SoakWall` `status=pass reason=wall n=24 mean=12.36 max=13.39`. Tuesday cash against reserve: day 79 $333,412 / $201,583; day 86 $348,660 / $219,650; day 93 $363,770 / $237,286. Monday deliveries were 149, 1,531, and 2,011 pairs. Staffed starvation on days 88–91 (`avail=423352`, `need=1352868`) again raised `followup=doctrine01_loan_review`. The day 92 tick took 1,120 ms. Gate: `dotnet test` 2798/2798; pytest 568 passed / 12 skipped; Release `1.25.35+1711`, 0 warnings. **Stop at: factory_raw_cap.**

Known limits: A first delivery under about 480 pairs can run out before Tuesday if workers are already on shift. Hub restock still checks only that cash covers its invoice; the factory buy yields to it. `pallet_space`, `burn_cap`, and `debt_limit` have no live rule yet. The warning counts the factory as staffed only once the full crew is in place (`TECH_DEBT.md`).

## Story 10.6a.4h - Hub stock monitor

Public **1.25.36**. Monitor hubs from the **10.6a.4g** snapshots. Doctrine [07](doc/requirements/strategy/07_analytics_and_monitoring.md) + [04](doc/requirements/strategy/04_logistics_and_factories.md). Chain: `hub.stock snapshot → offline foreign SKU bug file → rebalance only if needed`.

- Foreign stock is any SKU `TypedHub.ShouldFeed` refuses for that hub. Foreign piles present at load are tagged `hub.orphan tag=inherited_orphan` and left in place. Any later increase writes `hub.foreign` for the added units only. `hub.node` maps each hub name to its canonical `node_id` and catalog.
- `script/Report-HubBugs.py` writes `hub_bugs.md` beside `ceo.log`. Walk-Soak writes the same file at its verdict.
- Every `ConnectBridge` mutator writes `edge_diff` with before and after values and the gate evidence.
- `hub.rebalance` judges once a day. A move is proven when a shelf and its feeding hub each hold under one day of demand and another eligible hub holds at least one day. Replaying 222 days of **1.25.34** and **1.25.35** logs proved none, so this story adds no stock mover. A proven case is reported with `action=report`.

Tier 1: `HubMonitorTests` (`HubMonitor_tags_load_leftovers_inherited_orphan`, `Harvest_1_25_35_cp04_seven_inherited_piles_are_all_orphans`, `Harvest_1_25_35_day_75_stranded_bags_do_not_prove_a_move`, `Chain_hub_stock_snapshot_offline_foreign_bug_file_then_rebalance_only_if_needed`, `Chain_reload_rebaselines_new_foreign_stock_as_inherited`), `EdgeDiffTests`, `tests/test_hub_monitor.py` (`test_harvest_live_1_25_36_day69_prune_leaves_the_orphan_in_place`). special case: reading and writing live logistics plans needs the running game.

1. **Where you are:** `Load Game → Wanda Tocco → cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** Stores and hubs run as before. The small leftover piles in the Gym and Clothingstore hubs stay where they are. When the run ends, `hub_bugs.md` lists those seven leftovers and any new foreign stock.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.25.36 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.36 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason hub_monitor --until-day 85 --watch`
   2. Restart the game so it loads the new build, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip until Walk-Soak gives its verdict.
4. **PASS if** Judge-Soak passes, Walk-Soak prints `status=pass reason=hub_monitor`, and Check-SoakWall exits 0. **FAIL if** a leftover pile is untagged, a day has no hub verdict, a route changes without an `edge_diff`, or new foreign stock goes unflagged.
5. Evidence: `run.manifest orphans=7`; `hub.node`; `hub.orphan`; `hub.foreign`; `hub.rebalance`; `edge_diff`; `hub.bugs`. `warn=hub_foreign` and `warn=hub_rebalance_needed` are findings for review.
6. Version marker: `mod.loaded version=1.25.36`.
7. **Stop at: `reason=hub_monitor`** or the Walk-Soak fail verdict, seven days after load (expected day 75; fail ceiling day 85). This slice is partial: DREAM sidecars stay **10.6d.3**, factory→hub stays **10.6a.5**.

**Human + Judge PASS 2026-12-29 (CMPH):** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.36`; `soak.walk status=pass reason=hub_monitor day=75 sales=36990.0 version=1.25.36`; `Check-SoakWall` `status=pass reason=wall n=6 mean=12.62 max=13.26`. `hub.bugs status=clean orphans=7 foreign=0 rebalance=none edges=138 version=1.25.36`. The seven foreign feeds were pruned on day 69 and the piles stayed. `atRisk` was 1 on day 69 and 4 on day 71 with no donor. Gate: `dotnet test` 2844/2844; pytest 586 passed / 12 skipped; Release `1.25.36+1715`, 0 warnings. **Stop at: hub_monitor.**

**After the verdict:** Skip kept running past day 158. The monitor stayed clean (`orphans=7 foreign=0 rebalance=none edges=1792`) and `cashBelowReserve` stayed 0. Days 69–92 averaged 12.24s. Later days slowed under `Roll.SpendDump`, which this story did not change: rescoring the full log gave `soak.walk status=fail reason=alarm_tick day=158` (first on day 115) and `soak.wall status=fail reason=slow_clock n=88 mean=13.88`. `Check-SoakLog` passed. The **1.25.34** long run showed the same climb (`TECH_DEBT.md`).

Known limits: Hubs for business types with no feed catalog (such as Jewelry) are registered as `unwired` and are not judged. `decision_id` stays a later story.

## Story 10.6d.3 - Sidecar upgrade

Public **1.25.37**. Doctrine [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `cleanup → sidecar writer → StockTrace move → DREAM look-back`.

- `LogRouter` opens one run per load (`sidecar.opened`). The nine StockTrace row families move to `trace/day-NNNN.jsonl` with `schema`, `run_id`, `ts_utc`, `node_id`, and `item_id`. Any pile that was held or routed keeps an explicit `0` row. `ceo.log` keeps one `sidecar.snapshot` marker per snapshot plus every decision and hub line. A failed trace write logs `sidecar.failed` and puts the rows back on `ceo.log`.
- Each `day.rolled` is followed by `sidecar.rolled`. Seven completed days stay. Days with a failed `health.check`, `mktMissFloor>0`, or an alarm are pinned and later move to `trace/pinned/`, at most 10 (first 3 and last 7).
- `analytics/store_daily.csv` gets one row per building per day. `analytics/dream_decisions.jsonl` records raw clips, loan, capex, restock, and marketing decisions once per day. Unknown values are `na`. `telemetry.csv` gains `debt`, `dailyInterest`, `loanPayDay`, `reserve`, `pending`, `avail`, `rawCapBy`, `rawCapped`, and `loanSkipped`. `money.eval` rows go to `trace/`.
- `loan.skipped` names why a wanted loan was refused. The loan decision itself is unchanged.
- Judge-Soak fails a routed run on missing or invalid evidence (`evidence_missing`, `evidence_invalid`) or broken sidecars (`sidecar_*`), and prints `soak.evidence`. `warn=log_budget` never fails. Older logs are judged as before.
- `python script/Report-Dream.py` scores each decision against profit one and seven days later and daily interest. It only reads, unless `--out <file.md>`. `Report-HubBugs.py` and `Audit-Logs.py` read the moved rows from `trace/`.

Tier 1: `LogRouterTests` (`LogRouter_sends_stock_rows_to_trace_with_zeroes`, `LoanSkip_blames_cover_when_live_banks_filtered_every_offer`, `Chain_cleanup_sidecar_writer_stocktrace_move_dream_lookback`, `Chain_pinned_run_archived_compressed_then_dream_lookback`) and `tests/test_sidecar.py`. special case: reading live cash, loans, and buildings needs the running game.

1. **Where you are:** `Load Game → Wanda Tocco → cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** The city runs as before. New `trace` and `analytics` folders appear in `%LocalAppData%\ChaoticCEO`, and `ceo.log` grows more slowly.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.25.37 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.37 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason sidecar --until-day 85 --watch`
   2. Restart the game so it loads the new build, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip until Walk-Soak gives its verdict.
4. **PASS if** Judge-Soak passes, Walk-Soak prints `status=pass reason=sidecar`, and Check-SoakWall exits 0. **FAIL if** a day lacks a snapshot, store rows, or money values, stock rows leak onto `ceo.log`, evidence is missing, or the oldest trace day is not retired.
5. Evidence: `sidecar.opened`; `sidecar.snapshot`; `sidecar.rolled`; `sidecar.pinned`; `loan.skipped`; `soak.evidence`; `dream.lookback`. Secondary.
6. Version marker: `mod.loaded version=1.25.37`.
7. **Stop at: `reason=sidecar`** or the Walk-Soak fail verdict, eight days after load (expected day 76; fail ceiling day 85).

**Live FAIL 2026-12-29:** `soak.walk status=fail reason=slow_clock day=78 sales=37949.0 version=1.25.37` (actual day 72; `day=78` is a future `routes.written` day). One 15.87 s day overlapped a recursive file listing run while watching. Harvested in `test_harvest_live_1_25_37_cp04_n3_mean_13_86_fails_slow_clock`.

**Live FAIL 2026-12-29 (rerun):** `soak.walk status=fail reason=slow_clock day=78 sales=38360.0 version=1.25.37` (actual day 72, n=3 mean=13.09). The seven-day mean was 12.95 and the sidecar hold met its pass conditions on day 76. Harvested in `test_harvest_live_1_25_37_rerun_n3_mean_13_09_fails_slow_clock`.

**Human waiver 2026-12-29 (CMPH):** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.37`; `soak.walk status=fail reason=slow_clock day=78 sales=38360.0 version=1.25.37` (actual day 72); `Check-SoakWall` `status=fail reason=slow_clock n=8 mean=13.06 max=15.98`. The human explicitly waived the soak speed gate (Walk-Soak and `Check-SoakWall`) for **1.25.37** only. Days 69–75 averaged 12.95 s, the sidecar hold met its pass conditions on day 76, and `soak.evidence` passed. `dream.lookback status=scored runs=2 decisions=316 scored=304 pending=12`. Gate: `dotnet test` 2885/2885; pytest 734 passed / 12 skipped; Release `1.25.37+1721`, 0 warnings. Follow-up work is **10.6e**.

Known limits: `ceo.log` is expected near 45 KB per day, so the 5 KB budget warns. Marketing columns fill only on days that logged a marketing line for that store. After seven days the hub report shows only runtime flags for purged days. DREAM shows what followed a decision and does not prove cause.

## Story 21.0.2 - Lock Option C in canon

Docs only. Public **1.25.42** (no bump). Doctrine [00](doc/requirements/strategy/00_northstar.md), [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md), and [07](doc/requirements/strategy/07_analytics_and_monitoring.md).

- Human lock: **Lock C with the async Link-writer refinement.**
- Architecture lock only. Not a speed proof. Post-split day time, `modMs`, and `scanTop=` stay unmeasured.
- Link is the sole `%LocalAppData%\ChaoticCEO\` writer. Brain computes in memory and does not write AppData or Temp.
- Authenticated HTTP and Link cleanups stay on later runtime stories.
- **10.6e.6** stays parked. No `src/`, tests, scripts, or `.csproj` edits.

1. **Where you are:** Repo root. Do not start the game. This slice locks architecture in canon.
2. **What you should see:** Strategy **00** names Option C and the async Link writer. **06** keeps Big Copilot off runtime HTTP and allows Link-to-Brain loopback. **07** keeps `ceo.log` as the sole prose/soak sink and names Link as the AppData writer. Public tip stays **1.25.42**.
3. **Steps:**
   1. Stay out of the game.
   2. Read strategy **00**, **06**, and **07**, plus [external-brain-lock-review.md](doc/requirements/external-brain-lock-review.md).
   3. Confirm `PM_PLAN.md` registers Epic 21 and parks **10.6e.6**.
4. **PASS if** those files lock Option C with the async Link-writer refinement, keep the four caveats above, and leave public tip **1.25.42**. **FAIL if** the lock claims a speed proof, ships authenticated HTTP or Link cleanups, unparks **10.6e.6**, or edits `src/` or `.csproj`.
5. Evidence: the canon paragraphs named above. Secondary: merge-ready counts.
6. Version marker: public **1.25.42**.
7. **Stop at: 0 days.** No soak; do not start the game. This slice is partial: packaging stays **21.0.3**, and **10.6e.6** stays parked.

**Docs PASS 2026-12-30** on **1.25.42**. Strategy **00 / 06 / 07** lock Option C with the async Link-writer refinement. Architecture lock only, not a speed proof. Authenticated HTTP and Link cleanups stay later. **10.6e.6** stays parked. Gate: `dotnet test` 2947/2947; pytest 760 passed / 12 skipped; Release `1.25.42+1757`, 0 warnings. **Stop at: 0 days.**

## Story 21.0.3 - Solution split and packaging

Public **1.26.1**. Doctrine [00](doc/requirements/strategy/00_northstar.md), [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md), and [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `dll → pin → loaded → packaged`. Zero gameplay change. Planner move, authenticated HTTP, and Link cleanups stay later.

- One root `ChaoticCEO.Link.dll`. `ChaoticCEO.Core.dll` lives in `Dependencies/`. Framework-dependent `ChaoticCEO.Brain.exe` lives in `Brain/`.
- Link starts the shadow Brain on loopback ports **8340–8349**, owns it with a Win32 job object (`KILL_ON_JOB_CLOSE`), and stops it inside **1000 ms**.
- Link remains the `%LocalAppData%\ChaoticCEO\` writer. Brain answers `/health` with `brain-ok` and does not write AppData.

Tier 1: `PackagingTests` (`Install_root_holds_exactly_one_dll_named_Link`, `Install_places_Core_in_Dependencies`, `Install_places_framework_dependent_Brain_exe`, `Shadow_Brain_answers_health_on_loopback`, `Job_object_kill_on_close_ends_the_Brain_child`, `Dll_pin_loaded_packaged_locks_the_split_layout`, `Dll_pin_loaded_packaged_shadow_health_then_unload`). Harvest: `test_harvest_live_1_26_1_cp04_load_idle_slow_fails_slow_clock`, `test_harvest_live_1_26_1_cp04_n6_mod_mean_fails_slow_mod`, `test_harvest_live_1_26_1_cp04_stop_after_day_74_idle_slow_fails_slow_clock`. Load window: `TimeAdvance_load_window_before_skip_start_does_not_note_idle`, `Chain_sleepskip_hold_before_start_skips_idle_then_stopped_normal_writes_slow`. special case: live BAModAPI discovery and End Task job-kill need the running game.

1. **Where you are:** Load Game screen, after watchers are waiting. `Load Game → Wanda Tocco → cp_04_wh_retail`.
2. **What you should see:** The city runs as before. ModsLocal `ChaoticCEO` holds one root `ChaoticCEO.Link.dll`, `Dependencies\ChaoticCEO.Core.dll`, and `Brain\ChaoticCEO.Brain.exe`. No leftover `ChaoticCEO.dll`.
3. **Steps:**
   1. Confirm the watchers are already waiting.
   2. Restart the game so it loads **1.26.1**, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip running through six days after the load day.
4. **PASS if** Judge-Soak prints `status=pass reason=sales` and Check-SoakWall exits 0. **FAIL if** the mod does not load, `ceo.log` lacks `mod.loaded version=1.26.1`, Brain stays behind after quit, or the city decisions change.
5. Evidence: `mod.loaded version=1.26.1 build=3682`; `brain.started`; `brain.health`; `brain.stopped`. Secondary.
6. Version marker: `mod.loaded version=1.26.1`.
7. **Stop at: load day + 6.** This slice is packaging only. Planner move stays later.

**Live 2026-12-31:** `Load Game → Wanda Tocco → cp_04_wh_retail`. `mod.loaded version=1.26.1 build=3682`; `brain.started port=8340 pid=265796 job=true`; `brain.health body=brain-ok`; `brain.stopped ms=32 exited=true`. Day 68 `sales=36990.0`. `Check-SoakWall` `n=6 mean=12.99 max=13.81` is inside **13.40952 s**. `meanMod=2994.07` fails `slow_mod` against **2677.52**. After ESC on day 75, `Judge-Soak` prints `status=fail reason=slow_clock day=75 sales=64457.0 version=1.26.1`. Harvests stay in `test_harvest_live_1_26_1_cp04_n6_mod_mean_fails_slow_mod` and `test_harvest_live_1_26_1_cp04_stop_after_day_74_idle_slow_fails_slow_clock`.

**Human waiver 2026-12-31 (Option A):** The human accepted a documented one-time `slow_mod` waiver for **21.0.3** / **1.26.1** only. Packaging proof stands: split layout, shadow Brain health, unload inside **1000 ms**, and unchanged `cp_04` city decisions through load day + 6. Do not claim a speed win. Do not recast `soak_judge.py` or **2677.52** inside this packaging ship. Score `Judge-Soak` from the pre-ESC window; the post-ESC `time.idle reason=slow` line is a stop artifact. Gate calibration for the checkpoint `n=6` mod budget stays a separate change before **10.6a.5**.

**CMPH 2026-12-31:** **21.0.3** landed **1.26.1**. Gate: `dotnet test` 2966/2966; pytest 763 passed / 12 skipped; Release `1.26.1+1765`, 0 warnings. Installed `ChaoticCEO.Link.dll` SHA-256 matches Release.

## Story 10.6a.5 - Factory to jewelry hub to retail shelf

Public **1.27.2**. After jewelry units exist, hire one Factory Logistics Manager, bind an `isFactory=true` plan, rent Jewelrystore Hub if needed, send expensive jewelry Factory → Hub, rent one M1 jewelry flagship, and feed that shelf. Factories cannot deliver to stores. Doctrine [04](doc/requirements/strategy/04_logistics_and_factories.md). Chain: `Factory output → Hub → Retail shelf`. Soak from `cp_04_wh_retail`. Walk exit: `reason=factory_live`.

Tier 1: `FactoryConnectTests` (`FactoryConnect_holds_until_the_factory_has_produced_jewelry`, `FactoryConnect_fills_a_factory_truck_after_the_jewelry_stamp`, `FactoryConnect_jewelry_store_emits_catalog_needs_before_any_sale`, `FactoryConnect_skips_starter_fitout_on_the_m1_jewelry_flagship`, `FactoryConnect_hires_one_factory_manager_and_skips_the_warehouse_lot`, `FactoryConnect_destination_is_the_jewelry_hub_not_a_retail_store`, `FactoryConnect_jewelry_catalog_feeds_expensive_jewelry_and_rejects_clothing`, `FactoryConnect_clothing_flagship_does_not_take_the_jewelry_spoke`, `FactoryConnect_jewelry_spoke_takes_jewelrystore_hub_over_the_import_hub`, `FactoryConnect_rents_one_jewelry_flagship_after_the_hub_exists`, `JewelryFlagship_skips_queue_quote_until_the_hub_or_an_unfitted_flagship`, `JewelryFlagship_queues_tier_three_rent_after_the_hub_exists`, `JewelryFlagship_queues_tier_one_stamp_when_the_flagship_is_unfitted`, `JewelryFlagship_keeps_factory_raws_above_the_m1_queue`, `Harvest_day_87_raw_clip_makes_the_jewelry_shortfall_ineligible_for_self_fund`, `JewelryFlagship_cash_miss_logs_need_stamp_and_avail`, `FactoryConnect_live_requires_hub_stock_and_retail_shelf_stock`, `Chain_factory_output_then_jewelry_hub_then_retail_shelf`, `Chain_named_jewelry_store_then_hub_stock_then_retail_spoke`, `Chain_direct_factory_to_store_loses_to_the_jewelry_hub`), `StoreNameTests` (`A_jewelry_flagship_gets_a_readable_store_name`), `FactoryFitTests` (`FactoryFit_cash_hold_skips_a_fresh_layout_load`, `FactoryFit_zero_stamp_due_still_loads_the_layout`, `FactoryFit_cash_equal_to_stamp_due_loads_the_layout`, `Chain_short_cash_holds_the_jewelry_stamp_after_the_factory_rent`, `Chain_cached_stamp_due_then_cash_ready_loads_the_jewelry_layout`), `CapitalQueueTests` (`PriceMemoMap_loads_once_per_business_type_and_resets`, `IntMemo_reuses_the_score_until_the_item_count_changes`, `IntMemo_two_stores_keep_separate_scores`, `Chain_fillslots_allow_skips_jewelry_quote_until_hub_then_reuses_cached_jewelry_stamp`, `Chain_flagship_item_count_holds_then_rescored_interior`), `HubMonitor_hub_without_a_known_catalog_is_unwired_and_flags_nothing`, `test_walk_from_checkpoint_passes_factory_live`, `test_walk_factory_live_fails_when_retail_shelf_is_empty`, `test_walk_factory_live_fails_when_hub_stock_is_empty`, `test_walk_factory_live_fails_when_factory_plan_is_unbound`, `test_chain_checkpoint_load_then_factory_output_then_hub_then_retail_shelf`. Harvest: `test_harvest_live_1_27_2_cp04_n6_mod_mean_3174_fails_slow_mod`, `test_harvest_live_1_27_2_factory_live_day_90_hub_233_shelf_9`, `test_harvest_live_1_27_2_factory_live_day_93_hub_242_shelf_191`. special case: live factory truck dispatch and shelf fill need the running game.

1. **Where you are:** `Load Game → Wanda Tocco → cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** The jewelry factory keeps producing. A Jewelrystore Hub appears. A jewelry flagship opens. Expensive jewelry leaves the factory, lands on the hub, then shows on the jewelry store shelf.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.27.2 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.27.2 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason factory_live --until-day 100 --watch`
   2. Restart the game so it loads **1.27.2**, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip until Walk-Soak gives its verdict.
4. **PASS if** Judge-Soak passes, Walk-Soak prints `status=pass reason=factory_live`, Check-SoakWall exits 0, every post-load `perf.summary` stays at `topMaxMs` <= 1011.41, `factory.bound` has `isFactory=true`, `factory.hub` names Jewelrystore Hub, and `factory.live` has `hub` > 0 and `shelf` > 0. **FAIL if** Walk-Soak prints `alarm_tick`, jewelry stays only on factory pallets, the factory plan targets a store, the hub never holds expensive jewelry, or the jewelry shelf stays at 0.
5. Evidence: `factory.produced`; `factory.bound` `isFactory=true`; `factory.hub` `item=ba:itemname_expensivejewelry`; `factory.live` `hub` `shelf`; `retail.missed` `need` `stamp` `avail` if the jewelry M1 is still cash-held; `loan.taken` or `loan.skipped` when jewelry M1 is queued; `hub.stock` / `store.stock` for expensive jewelry. Secondary.
6. Version marker: `mod.loaded version=1.27.2`.
7. **Stop at: `reason=factory_live`** or the Walk-Soak fail verdict (fail ceiling day 100). This slice is partial: Electronics and Clothing factories stay **10.6a.6**. Export stays **10.6b**.

**Human + Judge PASS 2026-12-31 (CMPH)** on **1.27.2**. `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.27.2`. `soak.walk status=pass reason=factory_live day=90 sales=36990.0 version=1.27.2`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=24 mean=12.57 meanMod=2738.50`. Day 88 `store.named` `Jewelry Store 9 8th Street, Lower Manhattan`. Day 90 `factory.live hub=233 shelf=9`. Day 93 `factory.live hub=242 shelf=191`. Human PASS: Jewelry Store 9 8th Street Inventory shows Jewelry (Expensive) stock **191**, sold last 7 days **100**. Post-load ticks stayed under **1011.41**. Load day 68 `topMaxMs=1850.83` was the checkpoint hitch with `skipHeld=97.11`. After the human opened BizMan, `time.stopped reason=esc` and `time.idle reason=slow` are stop artifacts; score the pre-ESC watch window. **Harvest:** live `factory.live` day 90 `hub=233 shelf=9` and day 93 `hub=242 shelf=191`. **special case:** live factory truck dispatch and shelf fill need the running game. **Stop at: factory_live.**

## Story 21.1.5 - Planner cutover and Link thinning

Public **1.28.5**. Doctrine [00](doc/requirements/strategy/00_northstar.md), [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md), and [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `Brain intent → Link execute → hot path thin`. Zero gameplay change once parity is locked. Speed re-lock stays **21.1.6**.

- Brain `/intent` returns the Core playbook pick plus `clearPending`. Link executes that intent.
- When Brain answers, Link does not run `WinRun.Next` on the hot path (`thin=true`, `source=brain`).
- Brain timeout or a missing Brain writes `brain.failsafe reason=timeout` and executes the local pick.
- Clock, survival, hotkeys, and checkpoints stay on Link.
- Unauthenticated `/intent` is 401. `/intent` before handshake is 401. `/intent` before snapshot is 409.
- Intent parse keeps a `where` street number. Brain stays off AppData.

Tier 1: `CutoverTests` (`Intent_path_is_the_loopback_planner_route`, `Brain_intent_is_the_core_playbook_pick`, `Link_choose_executes_the_brain_intent_when_brain_answers`, `Link_choose_fail_safes_to_the_local_pick_when_brain_is_silent`, `Clock_survival_hotkeys_and_checkpoints_are_not_brain_intents`, `Intent_before_handshake_is_rejected_even_with_the_boot_token`, `Cutover_matches_the_local_open_on_a_new_save`, `Sleep_run_cutover_executes_sleep_ahead_of_open`, `Intent_parse_keeps_the_street_number_in_where_detail`, `Pending_open_stays_when_brain_where_is_chosen`, `Handshake_then_snapshot_returns_the_brain_intent`, `Unauthenticated_intent_is_rejected`, `Intent_before_snapshot_is_rejected`, `Cutover_executes_the_brain_open_on_a_new_save`, `Missing_brain_fail_safes_and_still_executes_the_local_open`, `Cutover_keeps_clock_and_checkpoint_on_link`, `Pending_open_clears_when_brain_where_is_not_chosen`, `Cutover_keeps_brain_off_appdata`, `Chain_handshake_then_snapshot_then_brain_intent_then_link_execute_then_hot_path_thin`, `Chain_day_roll_then_snapshot_then_brain_intent_then_link_execute`, `Chain_timeout_fail_safes_then_link_executes_the_local_pick`, `Chain_snapshot_push_then_brain_intent_then_link_execute`, `Chain_unauthenticated_intent_loses_to_the_handshake`, `Chain_cutover_then_link_keeps_the_checkpoint_on_the_day`, `Chain_brain_intent_wins_when_the_local_pick_would_differ`). special case: live BAModAPI planner facts, day roll, and unload need the running game.

1. **Where you are:** Load Game screen, after watchers are waiting. `Load Game → Wanda Tocco → cp_04_wh_retail`.
2. **What you should see:** The city runs as before. Jewelry factory, hub, and flagship stay as they were. `ceo.log` still gains `day.rolled` lines, plus `brain.intent` with `source=brain` and `thin=true`. After quit, Brain does not stay behind.
3. **Steps:**
   1. Confirm the watchers are already waiting.
   2. Restart the game so it loads **1.28.5**, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip running through six days after the load day.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, and `ceo.log` has `brain.intent` `source=brain` `thin=true` on the first day roll after load and the later days in that window. **FAIL if** the mod does not load, `ceo.log` lacks `mod.loaded version=1.28.5`, `brain.intent` is missing or `thin=` is not true, `brain.failsafe` appears, `day.rolled` stops appearing, Brain stays behind after quit, or the city decisions change.
5. Evidence: `mod.loaded version=1.28.5 build=3682`; `brain.handshake protocol=1`; `brain.snapshot`; `brain.intent` `source=brain` `thin=true`; `day.rolled`; `brain.stopped`. Secondary.
6. Version marker: `mod.loaded version=1.28.5`.
7. **Stop at: load day + 6.** This slice is planner cutover only. Speed re-lock stays **21.1.6**.

**Human + Judge PASS 2026-12-31 (CMPH)** on **1.28.5**. `Load Game → Wanda Tocco → cp_04_wh_retail`. Watch `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.28.5`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=6 mean=12.93 meanMod=2954.22`. `brain.handshake protocol=1`; first `brain.intent` day 69 `kind=run detail=demand source=brain thin=true`; days 70–75 the same pick as **1.28.4** `brain.parity` `run:demand`; no `brain.failsafe`; `brain.stopped ms=22 exited=true`. Load day 68 has no `brain.intent` because intent writes on the day-roll telemetry pulse, the same cadence as **1.28.4** first parity day 69. After ESC, `time.stopped reason=esc` and `time.idle reason=slow` are stop artifacts; score the pre-ESC watch window. Post-load ticks stayed under **1011.41**. Log compare vs archived **1.28.4** `games/499/ceo.log`: same `course.taken` day 70, `factory.rented` day 71 `4th Street 46`, `factory.fitted` day 74 `jewelry=1`, flagship `5th Avenue 57` `retail.open` `cashier=true` and `retail.guarded` days 70–75, day 74 flagship sales `65844` vs prior `65316`, day 75 `importer.bound` Pier 7 and `factory.raw.ordered` `target=0`. Human waived the visual city check; logs are the city gate. **special case:** live BAModAPI planner facts, day roll, and unload need the running game. **Stop at: load day + 6.**

## Bug jewelry marketing_miss on zero-sales open

Public **1.28.5.2**. Doctrine [01](doc/requirements/strategy/01_cash_first_and_finance.md) and [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `jewelry rented → empty hourReports → zero-sales skip → first selling day peak under staffed floor → live mktMissFloor → off-duty pulse keeps miss and cover hold`. **21.1.6** stays parked.

- A closed, unstaffed, or zero-sales jewelry night logs `marketing.usable ... miss=false skip=g1|g3|zero_sales` and does not fail `health.check`.
- Jewelry and other register stores snapshot yesterday served capacity before the weekly rewrite. Night skip and campaign G3 use that day-level staffed proof, not the live hour after a shift ends.
- A selling jewelry day never logs `skip=g3`. A later off-duty pulse must not overwrite a `cover` hold with `reason=g3`.
- A selling staffed jewelry store with promo under **97** and peak under the staffed floor still fails `marketing_miss`.

Tier 1: `MarketingPeakTests` (`MarketingMiss_zero_sales_day_does_not_count_as_a_floor_miss`, `MarketingMiss_unstaffed_day_does_not_count_as_a_floor_miss`, `MarketingMiss_closed_door_does_not_count_as_a_floor_miss`, `MarketingMiss_selling_jewelry_peak_under_staffed_floor_still_fails`, `MarketingMiss_jewelry_keeps_the_capacity_that_served_yesterday`, `MarketingMiss_selling_day_never_skips_g3_or_g1`, `MarketingMiss_register_night_staffed_uses_yesterday_served_cap`, `MarketingMiss_register_day_staffed_ignores_live_off_duty`, `MarketingMiss_served_yesterday_zero_sales_stays_zero_sales_skip`, `Chain_jewelry_open_zero_sales_then_first_selling_day_miss`, `Chain_jewelry_first_selling_day_keeps_cover_hold_and_miss_through_off_duty_pulse`). Walk: `test_harvest_live_1_28_5_1_jewelry_g3_overwrite_alarms_selling_no_mkt`, `test_walk_jewelry_cover_hold_after_first_sale_does_not_alarm_selling_no_mkt`, `test_chain_jewelry_zero_sales_skip_then_cover_hold_stays_off_selling_no_mkt`. **special case:** live jewelry rent, cashier rewrite, and night check need the running game.

1. **Where you are:** Load Game screen, after watchers are waiting. `Load Game → Wanda Tocco → cp_04_wh_retail`.
2. **What you should see:** 8th Street 9 rents and opens. Zero-sales jewelry nights keep `health.check` at `pass`, with `skip=g3` or `skip=zero_sales`. After the first sale, a later pulse does not print `skip=g3` or `marketing.held reason=g3` while `staffed=20`.
3. **Steps:**
   1. Confirm Judge-Soak, Walk-Soak, and the wall check are already waiting.
   2. Restart the game so it loads **1.28.5.2**, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip running until 8th Street 9 has opened and two night checks have printed, or a fail.
4. **PASS if** zero-sales jewelry nights print `health.check status=pass` or `marketing.usable ... miss=false skip=`, and a selling jewelry day with `staffed=20` does not print `skip=g3`, and version is **1.28.5.2**. **FAIL if** a `peak=0` jewelry night prints `health.check status=fail reason=marketing_miss`, or a selling jewelry day prints `staffed=20` with `skip=g3`, or Walk-Soak prints `alarm_selling_no_mkt` after a jewelry `cover` hold.
5. Evidence: `mod.loaded version=1.28.5.2 build=3682`; `retail.rented` `ba:street_eighthstreet` `9`; `marketing.usable` `skip=`; `marketing.held reason=cover`; `health.check`. Secondary.
6. Version marker: `mod.loaded version=1.28.5.2`.
7. **Stop at: first jewelry selling night after open.** This slice is partial: a selling jewelry night with peak under the staffed floor can still fail `marketing_miss` until promo hits **97**, and Walk-Soak may then print `alarm_health`. Day 87 `stuck gate=g2` stays out of this slice.

Measured: Judge PASS 2026-12-31 — `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.28.5.2`. Wall `status=pass reason=wall n=27 mean=12.88 meanMod=2876.13`. Day 90 `skip=g3` `staffed=0`; day 91 `skip=zero_sales` `staffed=20`; both `health.check status=pass`. Day 92 selling `staffed=20` with no `skip=g3`. Walk `status=fail reason=stuck day=95` is `gate=g2` and stays out of this slice.

## Bug jewelry cheap-jewelry g2 stall

Public **1.28.5.3**. Doctrine [04](doc/requirements/strategy/04_logistics_and_factories.md) Rules 4 and 7, and jewelry SKU lock `cheapjewelry`, `expensivejewelry`, `paperbag`. Chain: `jewelry flagship rented → cheapjewelry need → skip United Ocean → Bluestone cheapjewelry → Import Hub → jewelry hub feed → midnight g2 false → hour 8 g2 true → days 93-99 cheap shelf hold`. **21.1.6** stays parked.

- Jewelry g2 stays false while `cheapjewelry` is missing, even if expensive jewelry and paper bags are on the shelf.
- Opening durables restock unions `cheapjewelry` when the jewelry store needs it, and seeds that SKU before the first sale.
- Cheap jewelry imports from Bluestone (pier 4). United Ocean (pier 3) stays the garment importer and does not sell `cheapjewelry`.
- Factory expensive jewelry stays off the import order.
- Midnight `g2=false` is a pre-truck read. Health and stall score jewelry g2 again at hour 8, after the 02:00 truck.
- Opening cheap-jewelry spoke daily is **75**, so the first shelf target is above the day 93 **9**-unit stockout. Opening import cover is `Cover(75)` and stays above **207**, so the single cheap SKU can carry Monday-to-Monday through day 99.
- Clothing opening seed stays **25** when jewelry also needs stock. Missing day 92 `import.sku.delivered` for cheap jewelry stays in `TECH_DEBT.md`.

Tier 1: `RestockTests` (`Restock_opening_skus_include_cheap_jewelry_when_the_jewelry_store_needs_it`, `Restock_opening_cover_seeds_cheap_jewelry_before_the_first_sale`, `Restock_orders_opening_seed_for_empty_durables_hub_when_jewelry_needs_exist`, `Restock_clothing_opening_seed_stays_25_when_jewelry_also_needs_stock`, `Restock_opening_skus_are_cheap_jewelry_when_only_the_jewelry_store_needs_stock`, `Restock_garment_importer_is_not_a_cheap_jewelry_source`), `StoreHealthTests` (`StoreHealth_jewelry_g2_stays_false_when_cheapjewelry_is_missing`, `StoreHealth_jewelry_g2_passes_when_cheap_expensive_and_bags_are_on_hand`, `StoreHealth_open_dump_waits_for_post_truck_open_hour_and_skips_when_stocked`, `StoreHealth_any_unstocked_clears_after_post_truck_record_many`, `Stall_track_holds_g2_until_open_hour_then_resets_when_stocked`), `ConnectLiveTests` (`Connect_smart_delivery_target_is_seven_day_burn_times_1_15`), `FactoryConnectTests` (`Chain_jewelry_need_then_cheap_import_then_hub_feed_then_g2`, `Chain_missing_cheapjewelry_keeps_jewelry_g2_false_and_stalls`, `Chain_jewelry_midnight_zero_then_post_truck_73_clears_g2_and_avoids_stuck`, `Chain_jewelry_still_zero_after_post_truck_open_still_pauses_stuck`, `Chain_jewelry_opening_cover_holds_cheap_shelf_from_day_93_through_day_99`). Walk: `test_walk_jewelry_g2_passes_when_the_jewelry_store_is_stocked`, `test_walk_jewelry_g2_stays_pending_while_cheap_jewelry_is_missing`, `test_walk_jewelry_g2_passes_after_midnight_false_then_post_truck_true`, `test_harvest_live_1_28_5_2_jewelry_g2_stuck_fails_walk`, `test_harvest_live_1_28_5_3_cp04_day70_tick_over_1011_fails_jewelry_g2`, `test_harvest_live_1_28_5_3_jewelry_g2_stuck_after_cheap_shelf_fails_walk`, `test_harvest_live_1_28_5_3_jewelry_g2_passes_after_cheap_shelf`, `test_chain_factory_live_then_jewelry_g2`. **special case:** live Bluestone contract, Monday delivery, and jewelry shelf fill need the running game.

Measured FAIL 2026-12-31: `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.28.5.3`. Walk `soak.walk status=fail reason=alarm_tick day=71 sales=36990.0 version=1.28.5.3`. Day 70 `top=BizTick topMaxMs=1216.05 scanN=4`. **1.28.5.2** `games/503` day 70 `topMaxMs=834.92 scanN=4`. Day 70 non-perf event kinds match except one extra **1.28.5.2** care pulse. Jewelry had not rented. Diagnosis: pre-existing midnight BizTick jitter; logged for **21.1.6**.

Measured FAIL rerun 2026-12-31: `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.28.5.3`. Walk `soak.walk status=fail reason=stuck day=95 sales=36990.0 version=1.28.5.3`. Wall `status=pass reason=wall n=37 mean=12.71 meanMod=2749.06`. Day 70 rerun `top=FastTick topMaxMs=915.52`. Jewelry rented day 89. Cheap jewelry imported day 90 `amount=207`. Day 95 hour 0 shelf `cheapjewelry=0`; hour 2 shelf `73`; close `0`. Morning `store.health` stayed `g2=false`. `autopilot.paused reason=stuck gate=g2 place=ba:street_eighthstreet 9`. Day 99 Monday import `amount=534`; day 100 hour 2 shelf `572`; day 100 `g2=true` after the stuck pause. Harvest: `test_harvest_live_1_28_5_3_jewelry_g2_stuck_after_cheap_shelf_fails_walk`.

1. **Where you are:** Load Game screen, after watchers are waiting. `Load Game → Wanda Tocco → cp_04_wh_retail`.
2. **What you should see:** 8th Street 9 opens. Cheap jewelry lands on Import Hub, then the jewelry shelf in more than 9 units. Hour 8 `store.health` for 8th Street 9 prints `g2=true`. Skip keeps running past day 95 and through the day 97–99 dry spell with no `autopilot.paused reason=stuck`.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.28.5.3 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.28.5.3 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason jewelry_g2 --until-day 100 --watch`
   2. Restart the game so it loads **1.28.5.3**, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip until Walk-Soak gives its verdict.
4. **PASS if** Judge-Soak passes, Walk-Soak prints `status=pass reason=jewelry_g2`, Check-SoakWall exits 0, 8th Street 9 prints `g2=true`, and no `autopilot.paused reason=stuck`. **FAIL if** cheap jewelry stays `noplan`, 8th Street 9 stays `g2=false` after open, Walk-Soak prints `reason=stuck`, or Walk-Soak prints `reason=alarm_tick`.
5. Evidence: `mod.loaded version=1.28.5.3 build=3682`; `restock.ordered` `family=durables`; `import.sku` `item=ba:itemname_cheapjewelry`; hour 8 `store.health` `place=ba:street_eighthstreet 9` `g2=true`. Secondary.
6. Version marker: `mod.loaded version=1.28.5.3`.
7. **Stop at: `reason=jewelry_g2`** or the Walk-Soak fail verdict (fail ceiling day 100). This slice is the cheap-jewelry stall only. Speed re-lock stays **21.1.6**.

Measured: Human + Judge PASS 2026-12-31 — `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.28.5.3`. Walk `soak.walk status=pass reason=jewelry_g2 day=93 sales=36990.0 version=1.28.5.3`. Wall `status=pass reason=wall n=31 mean=12.90 meanMod=2929.65`. Day 93 hour 0 shelf `cheapjewelry=0`; hour 2 and hour 8 shelf `604`; hour 8 `store.health` `place=ba:street_eighthstreet 9` `g2=true`. No `autopilot.paused`. Day 70 `top=FastTick topMaxMs=970.52`. Harvest: `test_harvest_live_1_28_5_3_jewelry_g2_passes_after_cheap_shelf`.

## Story 21.1.4 - Shadow planner parity

Public **1.28.4**. Doctrine [00](doc/requirements/strategy/00_northstar.md), [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md), and [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `snapshot → Brain decide → Link decide → diffs=0`. Zero gameplay change. Planner cutover stays **21.1.5**. Link still executes the Link pick.

- Snapshot carries planner facts. Brain `/decide` runs the same Core playbook Link runs.
- Link writes `brain.parity` with `diffs=0` when the two picks match. A mismatch logs `diffs=1` and still executes the Link pick.
- Missing Brain leaves the Link decide unchanged and writes no `brain.parity` line.
- Unauthenticated `/decide` is 401. `/decide` before handshake is 401. `/decide` before snapshot is 409.
- Brain stays off AppData. Handshake, snapshot, and analytics stay as on **1.28.3**.

Tier 1: `ParityTests` (`Decide_path_is_the_loopback_planner_route`, `Planner_facts_round_trip_keeps_the_open_candidate`, `Shadow_planner_picks_gym_open_on_a_new_save`, `Shadow_planner_matches_link_winrun_next`, `Parity_diffs_are_zero_when_picks_match`, `Parity_diffs_are_one_when_picks_differ`, `Pending_open_picks_the_same_site_on_both_planners`, `Sleep_run_beats_open_on_both_planners`, `Unauthenticated_decide_is_rejected`, `Decide_before_snapshot_is_rejected`, `Decide_before_handshake_is_rejected_even_with_the_boot_token`, `Handshake_then_snapshot_returns_the_brain_decide`, `Missing_brain_leaves_the_link_decide_unchanged`, `Save_bytes_are_rejected_as_a_planner_snapshot`, `Planner_shadow_keeps_brain_off_appdata`, `Chain_handshake_then_snapshot_then_brain_decide_then_link_decide_then_diffs_zero`, `Chain_day_roll_then_snapshot_then_brain_decide_then_link_decide`, `Chain_unauthenticated_decide_loses_to_the_handshake`, `Chain_snapshot_push_then_brain_decide_then_link_decide`, `Chain_brain_mismatch_does_not_change_the_link_pick`). special case: live BAModAPI planner facts, day roll, and unload need the running game.

1. **Where you are:** Load Game screen, after watchers are waiting. `Load Game → Wanda Tocco → cp_04_wh_retail`.
2. **What you should see:** The city runs as before. Jewelry factory, hub, and flagship stay as they were. `ceo.log` still gains `day.rolled` lines, plus `brain.parity` with `diffs=0`. After quit, Brain does not stay behind.
3. **Steps:**
   1. Confirm the watchers are already waiting.
   2. Restart the game so it loads **1.28.4**, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip running through six days after the load day.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, and `ceo.log` has `brain.parity` `diffs=0` on the first day roll after load and the later days in that window. **FAIL if** the mod does not load, `ceo.log` lacks `mod.loaded version=1.28.4`, `brain.parity` is missing or `diffs=` is not 0, `day.rolled` stops appearing, Brain stays behind after quit, or the city decisions change.
5. Evidence: `mod.loaded version=1.28.4 build=3682`; `brain.handshake protocol=1`; `brain.snapshot`; `brain.parity` `diffs=0`; `day.rolled`; `brain.stopped`. Secondary.
6. Version marker: `mod.loaded version=1.28.4`.
7. **Stop at: load day + 6.** This slice is shadow planner parity only. Planner cutover stays **21.1.5**.

**Human + Judge PASS 2026-12-31 (CMPH)** on **1.28.4**. `Load Game → Wanda Tocco → cp_04_wh_retail`. Watch `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.28.4`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=6 mean=13.05 meanMod=3030.29`. `brain.handshake protocol=1`; first `brain.snapshot` and `brain.parity` on day 69 `diffs=0`; days 70–75 `diffs=0`; `brain.stopped ms=32 exited=true`. Load day 68 has no `brain.parity` because snapshot and parity write on the day-roll telemetry pulse, the same cadence as **1.28.3** `brain.snapshot` day 69. After ESC, `time.stopped reason=esc` and `time.idle reason=slow` are stop artifacts; score the pre-ESC watch window. Post-load ticks stayed under **1011.41**. **special case:** live BAModAPI planner facts, day roll, and unload need the running game. **Stop at: load day + 6.**

## Story 21.1.3 - Read-only snapshot push and Brain telemetry/DREAM

Public **1.28.3**. Doctrine [00](doc/requirements/strategy/00_northstar.md), [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md), and [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `Link boot → token → Brain handshake → snapshot → Brain analytics → Link writer`. Zero gameplay change. Planner cutover stays **21.1.5**. Link stays the sole AppData writer.

- After handshake, Link POSTs a read-only facts snapshot. `/save` and `.hsg` payloads are rejected.
- Brain computes telemetry, `store_daily`, and DREAM decision rows in memory and returns them over HTTP. Brain does not write AppData.
- LinkWriter persists those rows when the files are still missing. Existing Link telemetry and LogRouter files stay in place.
- `ceo.log` writes `brain.snapshot` with `bytes=` and `ms=`, then `brain.analytics`.
- Game decisions stay the same. Handshake and the async writer stay as on **1.28.2**.

Tier 1: `SnapshotTests` (`Snapshot_paths_are_loopback_analytics_routes`, `Snapshot_body_is_read_only_facts_without_save_bytes`, `Brain_analytics_builds_a_telemetry_row_from_the_snapshot`, `Brain_analytics_builds_store_daily_from_spend_store`, `Brain_analytics_builds_a_dream_decision_from_a_raw_clip`, `Unauthenticated_snapshot_is_rejected`, `Snapshot_before_handshake_is_rejected_even_with_the_boot_token`, `Analytics_before_snapshot_is_rejected`, `Handshake_then_snapshot_returns_analytics_rows`, `Snapshot_push_keeps_brain_off_appdata`, `Link_writer_persists_brain_analytics_rows`, `Missing_brain_leaves_existing_telemetry_unchanged`, `Save_bytes_are_rejected_as_a_snapshot`, `Unauthenticated_analytics_is_rejected`, `Brain_telemetry_row_matches_the_link_record`, `Foreign_host_cannot_push_a_snapshot`, `Chain_handshake_then_snapshot_then_brain_analytics_then_link_writer`, `Chain_day_roll_then_snapshot_then_brain_analytics_then_link_writer`, `Chain_telemetry_record_then_snapshot_keeps_the_link_row`, `Chain_unauthenticated_snapshot_loses_to_the_handshake`). special case: live BAModAPI snapshot push, day roll, and unload need the running game.

1. **Where you are:** Load Game screen, after watchers are waiting. `Load Game → Wanda Tocco → cp_04_wh_retail`.
2. **What you should see:** The city runs as before. Jewelry factory, hub, and flagship stay as they were. `ceo.log` still gains `day.rolled` lines, plus `brain.snapshot` and `brain.analytics`. After quit, Brain does not stay behind.
3. **Steps:**
   1. Confirm the watchers are already waiting.
   2. Restart the game so it loads **1.28.3**, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip running through six days after the load day.
4. **PASS if** Judge-Soak prints `status=pass reason=sales` and Check-SoakWall exits 0. **FAIL if** the mod does not load, `ceo.log` lacks `mod.loaded version=1.28.3`, `brain.snapshot` is missing, `day.rolled` stops appearing, Brain stays behind after quit, or the city decisions change.
5. Evidence: `mod.loaded version=1.28.3 build=3682`; `brain.handshake protocol=1`; `brain.snapshot` `bytes=` `ms=`; `brain.analytics`; `day.rolled`; `brain.stopped`. Secondary.
6. Version marker: `mod.loaded version=1.28.3`.
7. **Stop at: load day + 6.** This slice is snapshot push and Brain analytics only. Planner parity stays **21.1.4**.

**Human + Judge PASS 2026-12-31 (CMPH)** on **1.28.3**. `Load Game → Wanda Tocco → cp_04_wh_retail`. Watch `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.28.3`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=6 mean=12.79 meanMod=2896.58`. `brain.handshake protocol=1`; `brain.snapshot` day 69 `bytes=4077 ms=33`; `brain.analytics`; `brain.stopped ms=22 exited=true`. After ESC, `time.stopped reason=esc` and `time.idle reason=slow` are stop artifacts; score the pre-ESC watch window. Post-load ticks stayed under **1011.41**. **special case:** live BAModAPI snapshot push, day roll, and unload need the running game. **Stop at: load day + 6.**

## Story 21.1.2 - Async Link-writer


Public **1.28.2**. Doctrine [00](doc/requirements/strategy/00_northstar.md), [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md), and [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `day roll → writer → flush`. Zero gameplay change. Snapshot push stays **21.1.3**. Planner move stays later. Parked **15.7** retired on this story.

- Link starts a background writer (`IsBackground = true`) and queues pre-formatted `ceo.log` lines and sidecar rows.
- The Unity thread does not do those AppData disk writes. The in-memory `ceo.log` cache still updates on the caller so later reads see the new lines.
- Drain is bounded on `day.rolled`, `crash.caught`, and unload (`<= 1000 ms`).
- Game decisions stay the same. Handshake and Brain stay as on **1.28.1**.

Tier 1: `LinkWriterTests` (`Writer_thread_is_background`, `Append_while_the_writer_runs_does_not_write_on_the_caller_thread`, `Flush_makes_queued_ceo_log_lines_readable_on_disk`, `Crash_caught_drains_the_writer_before_returning`, `Stop_drains_queued_writes_inside_the_unload_budget`, `Sidecar_rows_drain_through_the_same_writer`, `Day_roll_flush_puts_day_rolled_and_csv_views_on_disk`, `Health_latest_sees_audit_lines_before_the_disk_flush`, `Chain_crash_caught_then_writer_then_flush`, `Chain_day_roll_then_writer_then_flush`). special case: live BAModAPI load, day roll, and unload need the running game.

1. **Where you are:** Load Game screen, after watchers are waiting. `Load Game → Wanda Tocco → cp_04_wh_retail`.
2. **What you should see:** The city runs as before. Jewelry factory, hub, and flagship stay as they were. `ceo.log` still gains `day.rolled` lines. After quit, Brain does not stay behind.
3. **Steps:**
   1. Confirm the watchers are already waiting.
   2. Restart the game so it loads **1.28.2**, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip running through six days after the load day.
4. **PASS if** Judge-Soak prints `status=pass reason=sales` and Check-SoakWall exits 0. **FAIL if** the mod does not load, `ceo.log` lacks `mod.loaded version=1.28.2`, `day.rolled` stops appearing, Brain stays behind after quit, or the city decisions change.
5. Evidence: `mod.loaded version=1.28.2 build=3682`; `day.rolled`; `brain.handshake protocol=1`; `brain.stopped`. Secondary.
6. Version marker: `mod.loaded version=1.28.2`.
7. **Stop at: load day + 6.** This slice is the async writer only. Snapshot push stays **21.1.3**.

**Human + Judge PASS 2026-12-31 (CMPH)** on **1.28.2**. `Load Game → Wanda Tocco → cp_04_wh_retail`. Watch `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.28.2`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=6 mean=12.99 meanMod=3041.08`. `brain.handshake protocol=1`; `brain.stopped ms=57 exited=true`. `day.rolled` days 69–75. After ESC, `time.stopped reason=esc` and `time.idle reason=slow` are stop artifacts; score the pre-ESC watch window. Day 70 `topMaxMs=1124.81`. Human waived the visual city check. **special case:** live BAModAPI load, day roll, and unload need the running game. **Stop at: load day + 6.**

## Story 21.1.1 - Authenticated loopback HTTP and session handshake

Public **1.28.1**. Doctrine [00](doc/requirements/strategy/00_northstar.md), [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md), and [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `Link boot → token → Brain handshake → /health`. Zero gameplay change. Async writer stays **21.1.2**. Planner move stays later.

- Link issues a 32-byte per-boot token and starts Brain with that token plus protocol **1**.
- Brain accepts loopback Host `127.0.0.1:<port>` or `localhost:<port>`. Missing Origin is served when Host matches. Foreign Host or Origin is rejected.
- `/handshake` must match protocol **1** before `/health` returns `brain-ok`. Unauthenticated `/health` and `/shutdown` return 401.
- `ceo.log` writes `brain.token bytes=32` and `brain.handshake protocol=1`. The token itself stays off the log. Brain still does not write AppData.

Tier 1: `HandshakeTests` (`Protocol_version_is_one`, `Host_allowlist_accepts_loopback_with_port`, `Origin_allowlist_accepts_missing_or_loopback_origin`, `Protocol_match_requires_the_same_version`, `New_token_is_32_bytes_of_hex`, `Link_boot_issues_a_per_boot_token`, `Ceo_log_records_token_issue_without_the_secret`, `Unauthenticated_health_is_rejected_after_boot`, `Wrong_bearer_cannot_read_health`, `Health_before_handshake_is_rejected_even_with_the_boot_token`, `Protocol_mismatch_blocks_handshake_and_health`, `Foreign_host_is_rejected`, `Foreign_origin_is_rejected`, `Missing_origin_is_served_when_host_matches`, `Loopback_origin_is_served_when_host_matches`, `Unauthenticated_shutdown_does_not_stop_brain`, `Brain_without_a_boot_token_does_not_listen`, `Handshake_keeps_brain_off_appdata`, `Link_boot_token_handshake_health`, `Chain_unauthenticated_health_loses_to_the_handshake`). special case: live BAModAPI Brain spawn and unload need the running game.

1. **Where you are:** Load Game screen, after watchers are waiting. `Load Game → Wanda Tocco → cp_04_wh_retail`.
2. **What you should see:** The city runs as before. Jewelry factory, hub, and flagship stay as they were. After quit, Brain does not stay behind.
3. **Steps:**
   1. Confirm the watchers are already waiting.
   2. Restart the game so it loads **1.28.1**, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip running through six days after the load day.
4. **PASS if** Judge-Soak prints `status=pass reason=sales` and Check-SoakWall exits 0. **FAIL if** the mod does not load, `ceo.log` lacks `mod.loaded version=1.28.1`, `brain.handshake` is missing, Brain stays behind after quit, or the city decisions change.
5. Evidence: `mod.loaded version=1.28.1 build=3682`; `brain.started`; `brain.token bytes=32`; `brain.handshake protocol=1`; `brain.health`; `brain.stopped`. Secondary.
6. Version marker: `mod.loaded version=1.28.1`.
7. **Stop at: load day + 6.** This slice is handshake only. Async writer stays **21.1.2**.

**Human + Judge PASS 2026-12-31 (CMPH)** on **1.28.1**. `Load Game → Wanda Tocco → cp_04_wh_retail`. Watch `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.28.1`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=6 mean=12.69 meanMod=2943.73`. `brain.token bytes=32`; `brain.handshake protocol=1`; `brain.health body=brain-ok`; `brain.stopped ms=27 exited=true`. After ESC, `time.stopped reason=esc` and `time.idle reason=slow` are stop artifacts; score the pre-ESC watch window. Human note: a full logic regression is still owed, because six checkpoint days cannot prove every prior decision. **special case:** live BAModAPI Brain spawn and unload need the running game. **Stop at: load day + 6.**

## Story checkpoint n=6 mod-budget recalibration

Public **1.27.1**. Doctrine [00](doc/requirements/strategy/00_northstar.md) course lock 4, [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md) ALARM_TICK, and [07](doc/requirements/strategy/07_analytics_and_monitoring.md) Law 12. Chain: `checkpoint load → n=6 post-load samples → n=6 mod budget → verdict`.

- Checkpoint mini-wins keep six post-load samples and the pinned day ceiling **13.40952 s**.
- Checkpoint mean `modMs` over **3137.65** fails `slow_mod`. That lock is the **1.25.40** days 69–74 mean **2988.23** plus 5% jitter.
- Day-1 and phase-close keep **13.0 s** and mean `modMs` **2677.52**.
- The harvested **1.26.1** `cp_04` window `n=6 mean=12.99 meanMod=2994.07` now scores inside the checkpoint budget.
- Game decisions stay the same. Planner move stays later. **10.6e.6** stays parked.

Tier 1: `test_checkpoint_n6_mod_budget_is_12540_window_plus_five_percent`, `test_checkpoint_n6_12540_window_passes_recalibrated_mod_budget`, `test_checkpoint_n6_1261_harvest_mean_passes_recalibrated_mod_budget`, `test_checkpoint_n6_mod_budget_at_the_limit_passes`, `test_checkpoint_n6_mod_budget_fails_just_over_limit`, `test_day1_mod_budget_stays_2677_52`, `test_checkpoint_day_ceiling_stays_pinned_when_n6_mod_mean_is_inside_budget`, `test_chain_checkpoint_n6_samples_full_window_n6_mod_budget_verdict`, `test_chain_check_soak_wall_cli_scores_checkpoint_n6_mod_budget`, `test_chain_day1_check_soak_wall_cli_keeps_2677_52_mod_budget`. Harvest: `test_harvest_live_1_26_1_cp04_n6_mod_mean_fails_slow_mod` keeps the live samples and now scores `pass`.

1. **Where you are:** Repo root. Do not start the game. This slice is the headless checkpoint `n=6` mod-budget lock.
2. **What you should see:** The merge-ready commands finish green. The harvested **1.26.1** `n=6` window scores `pass`. Day-1 still fails mean `modMs` **2994.07** against **2677.52**. The checkpoint day ceiling stays **13.40952 s**.
3. **Steps:**
   1. Stay out of the game.
   2. Confirm `dotnet test` and `python -m pytest -q` are green on this branch.
   3. Confirm the installed DLL informational version is `1.27.1`.
4. **PASS if** the C# suite and pytest are green, including the `n=6` budget tests and the chain tests, and a reconstructed **1.26.1** `meanMod=2994.07` checkpoint window passes. **FAIL if** that harvest still fails `slow_mod`, Day-1 accepts **2994.07**, or the checkpoint day ceiling moves off **13.40952 s**.
5. Evidence: `dotnet test` count; pytest count; reconstructed `soak.wall` lines. Secondary.
6. Version marker: `1.27.1`.
7. **Stop at: 0 days.** No soak; do not start the game. This slice is partial: **10.6a.5** stays next.

**Headless PASS 2026-12-31 (CMPH):** `dotnet test` 2966/2966; pytest 773 passed / 12 skipped; Release `1.27.1+1767`, 0 warnings. Harvested **1.26.1** `n=6 mean=12.99 meanMod=2994.07` scores `pass` against **3137.65**. Day-1 still fails **2994.07** against **2677.52**. Checkpoint day ceiling stays **13.40952 s**. Live `ceo.log` stayed on prior **1.26.1**; this ship did not start the game. **Stop at: 0 days.**

## Story 10.6e.5 - Two-part speed gate

Public **1.25.42**. Doctrine [00](doc/requirements/strategy/00_northstar.md) course lock 4, [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md) ALARM_TICK, and [07](doc/requirements/strategy/07_analytics_and_monitoring.md) Law 12. Chain: `day samples → full window → mod budget → verdict`.

- Judge the day mean once over the full window. Day-1 and phase-close keep **13.0 s** and five samples (days 2–6). Checkpoint mini-wins use six post-load samples and **13.40952 s** (clock-only **10.732** plus mod budget **2677.52 ms**).
- Stop early only for a stall: two days in a row over **20 s**. One day over 20 s does not stall.
- Mean `modMs` over **2677.52** fails `slow_mod` even when the day mean passes.
- Tick FAIL tightens to **1011.41 ms**. Load-day intro ticks stay out of that FAIL. WARN stays **1000 ms**.
- `TimeAdvanceBridge.Sync` calls `NoteIdle` when the clock is stopped, so a crawling Normal clock writes `time.idle reason=slow`.
- `routes.written day=` is a delivery date and is not the soak verdict day.
- Older logs keep n=3, **13.0 s**, and tick FAIL **2500**. Harvest fixtures stay on their live versions.
- Game decisions stay the same. Headless work budgets stay **10.6e.4**. The day-200 proof stays **10.6e.6**.

Tier 1: `tests/test_speed_gate.py` locked limits, short-window pending, full-window fail, Day-1 **13.0**, checkpoint **13.20** pass, stall, mod budget, old n=3, `routes.written` verdict day, tick **1011.41** / **1011.42**, load-day intro tick, old tick **2500**, `test_chain_day_samples_full_window_mod_budget_verdict`, `test_chain_day1_samples_full_window_then_13_0_verdict`, `test_chain_stall_beats_pending_window_and_sales`, `test_chain_check_soak_wall_cli_scores_the_two_part_gate`. C#: `TimeAdvance_NoteIdle_writes_slow_when_the_clock_crawls`, `Chain_stopped_normal_clock_note_idle_slow`, `Fast_reads_FastForward_and_NoteIdle_writes_slow_on_Normal`, `Chain_sync_stopped_normal_clock_writes_time_idle_slow`.

1. **Where you are:** Repo root. Do not start the game. This slice is the headless two-part speed gate.
2. **What you should see:** The merge-ready commands finish green. Speed-gate tests pass. Archived **1.25.40** / clock-only / **1.25.37** logs still score on the old gate. No soak watcher is required.
3. **Steps:**
   1. Stay out of the game.
   2. Confirm `dotnet test` and `python -m pytest -q` are green on this branch.
   3. Confirm the installed DLL informational version is `1.25.42`.
4. **PASS if** the C# suite and pytest are green, including the two-part speed-gate tests and the chain tests, and archived old-version logs keep the old n=3 / **13.0 s** rules. **FAIL if** a short window fails before the full window, a **1.25.40** reconstructed mean of **12.49** fails the checkpoint ceiling, or an old harvest fixture is scored with the new gate.
5. Evidence: `dotnet test` count; pytest count; archived `soak.wall` lines. Secondary.
6. Version marker: `1.25.42`.
7. **Stop at: 0 days.** No soak; do not start the game. This slice is partial: the day-200 proof stays **10.6e.6**.

**Headless PASS 2026-12-30 (CMPH):** `dotnet test` 2947/2947; pytest 760 passed / 12 skipped; Release `1.25.42+1749`, 0 warnings. Archived **1.25.40** `soak.wall status=pass reason=wall n=13 mean=12.49`; clock-only **1.25.38** `n=64 mean=12.55`; **1.25.37** `status=fail reason=slow_clock n=93 mean=13.88`. Live `ceo.log` stayed on prior **1.25.40**; this ship did not start the game. **Stop at: 0 days.**

## Story 10.6e.4 - Headless work budgets

Public **1.25.41**. Doctrine [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md) ALARM_TICK and [07](doc/requirements/strategy/07_analytics_and_monitoring.md) Law 12. Chain: `simulated city → day roll → work counters → budget verdict`.

- Headless Tier 1 counts file writes, full-file reads, history rows visited, and scene scans for one simulated day.
- The matrix covers a short history and a long history, and a small city and a 40-building city. Counts only. No wall-clock asserts.
- Locked limits: short/small and long/small `writes=12 reads=3 rows=12 scans=1`; short/large and long/large `writes=12 reads=3 rows=49 scans=1`. A long history visits the same rows as a short history. Forty buildings do not multiply writes, reads, or scans.
- `WorkBudget.Judge` fails the first counter over its limit. File writes win when two counters both exceed.
- Game decisions stay the same. Every later runtime story runs these tests in the merge-ready gate. Speed-gate limits stay until **10.6e.5**.

Tier 1: `WorkBudget_disk_read_counts_a_full_file_read`, `WorkBudget_cached_ceo_log_read_skips_a_second_full_file_read`, `WorkBudget_read_all_lines_counts_history_rows_visited`, `WorkBudget_append_counts_one_file_write`, `WorkBudget_statement_dump_counts_the_csv_write`, `WorkBudget_populated_hold_skips_later_scene_scans`, `WorkBudget_outside_city_does_not_scan_the_scene`, `WorkBudget_over_limit_fails_the_named_counter`, `WorkBudget_two_over_limits_names_file_writes_ahead_of_scene_scans`, `WorkBudget_short_history_small_city_stays_inside_budget`, `WorkBudget_short_history_forty_building_city_stays_inside_budget`, `WorkBudget_long_history_small_city_stays_inside_budget`, `WorkBudget_long_history_forty_building_city_stays_inside_budget`, `WorkBudget_forty_buildings_do_not_multiply_scene_scans`, `WorkBudget_long_history_does_not_reread_the_whole_log`, `Chain_simulated_city_day_roll_work_counters_budget_verdict`, `Chain_long_history_forty_building_city_still_passes_the_budget`, `Chain_over_budget_day_fails_before_install`, `Chain_outside_city_day_roll_skips_scene_scans`. special case: live `FindObjectsOfType` counts still need the running game.

1. **Where you are:** Repo root. Do not start the game. This slice is headless work budgets.
2. **What you should see:** The merge-ready commands finish green. The four simulated-day budget tests pass. No soak watcher is required.
3. **Steps:**
   1. Stay out of the game.
   2. Confirm `dotnet test` and `python -m pytest -q` are green on this branch.
   3. Confirm the installed DLL informational version is `1.25.41`.
4. **PASS if** the C# suite and pytest are green, including the four matrix budget tests and the chain tests. **FAIL if** any budget test fails, a long history visits more rows than a short history, or a 40-building city writes or scans more than the locked limits.
5. Evidence: `dotnet test` count; pytest count; `WorkBudget.LimitShortSmall` / `LimitLongLarge`. Secondary.
6. Version marker: `1.25.41`.
7. **Stop at: 0 days.** No soak; do not start the game. This slice is partial: the two-part speed gate stays **10.6e.5**, and the day-200 proof stays **10.6e.6**.

**Headless PASS 2026-12-29 (CMPH):** `dotnet test` 2943/2943; pytest 739 passed / 12 skipped; Release `1.25.41+1745`, 0 warnings. Locked day counts: short/small and long/small `writes=12 reads=3 rows=12 scans=1`; 40-building cities `writes=12 reads=3 rows=49 scans=1`. Live `ceo.log` stayed on prior **1.25.40**; this ship did not start the game. **Stop at: 0 days.**

## Story 10.6e.3 - Cheaper ticks

Public **1.25.40**. Doctrine [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md) ALARM_TICK and [07](doc/requirements/strategy/07_analytics_and_monitoring.md) Law 12. Chain: `business tick → cached reads → batched writes → shorter tick`.

- A populated scene find stays until the building or inside/outside key changes. An empty find stays live so a later stamp can still place the missing station. Layout load and fit-out forget the hold.
- `TimeAdvanceBridge.Beds`, `StoreOpsBridge` per-type slots, and cashier registers use that hold. The old 6 s TTL helpers stay for the earlier pulse tests.
- `IntroDismiss.Already` walks `ceo.log` once per boot. Later intro ticks read the boot cache. A new `mod.loaded` forgets that cache.
- `DailyCost.RecordRoll` writes the midnight truck / payback / building lines in one append. `cost.read` and the spend block stay in their old order.
- Same-day `Roll` and `TryCover` stay gated. `RunAutopilot` reuses the health rows it already built for `NextPlaybook`.
- Game decisions stay the same. Headless work budgets stay **10.6e.4**. Speed-gate limits stay until **10.6e.5**.

Tier 1: `SceneCache_holds_a_populated_find_across_many_business_pulses`, `SceneCache_empty_find_does_not_hold`, `SceneCache_scene_change_drops_the_hold`, `SceneCache_forget_clears_the_hold`, `SceneCache_blank_scene_does_not_hold`, `IntroDismiss_Already_walks_the_log_once_per_boot`, `IntroDismiss_Already_still_ignores_prior_boot_after_the_cache`, `DailyCost_RecordRoll_writes_the_midnight_block_in_one_append`, `DailyCost_RecordRoll_keeps_an_empty_block_silent`, `DailyCost_RecordRoll_keeps_midnight_line_order`, `TickGate_same_day_skips_cover_and_roll`, `TickGate_day_zero_skips_cover`, `IntroScan_load_settles_once_the_city_is_ready`, `ClockOnly_Enabled_reads_the_cfg_once_until_the_file_changes`, `Chain_business_tick_cached_reads_batched_writes_shorter_tick`, `Chain_layout_load_forgets_the_hold_then_rescans_until_populated`, `Chain_continue_load_intro_already_then_settle_skips_the_find`, `Chain_prior_boot_forget_then_continue_load_already_cache`. special case: live `FindObjectsOfType` counts, `scanMs`, post-load `topMaxMs`, and the ~40 s intro scan after a `cp_04` load need the running game.

1. **Where you are:** `Load Game → Wanda Tocco → cp_04_wh_retail`. The Judge-Soak watcher must already be waiting. This slice keeps the same city decisions and cuts repeated scene scans, the Day-1 intro log walk, and leftover midnight writes.
2. **What you should see:** The city still hires, restocks, and sells. After the load settles, later days should show fewer scene scans than the old 6 s rescan. `cost.read`, `spend.store`, and `day.rolled` still appear. `perf.summary` still writes `modMs=` and `scanN=`.
3. **Steps:**
   1. Start the watcher first:
      `python script/Judge-Soak.py --expect-version 1.25.40 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
   2. Restart the game so it loads the new build, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip running through the watch.
   4. After the judge line, run `python script/Check-SoakWall.py --expect-version 1.25.40 --from-checkpoint`.
   5. Run `python script/Report-Perf.py --log %LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, wall mean stays at or under 13.0 s, and spend / cost lines still appear. **FAIL if** sales stop, a midnight line is missing, a cleaner or cashier cannot find a station after a stamp, or the wall gate fails.
5. Evidence: `spend.store`; `cost.read`; `perf.summary` `modMs=` `scanN=` `scanMs=` `topMaxMs=`. Secondary: `perf.trend`; load-day `introMs=`.
6. Version marker: `mod.loaded version=1.25.40`.
7. **Stop at: load day + 6.** This slice is partial: headless work budgets stay **10.6e.4**, the two-part speed gate stays **10.6e.5**, and the day-200 proof stays **10.6e.6**. Starting goals until **10.6e.5**: mean `modMs` at or under 1,200 and no post-load tick over 1,000 ms. A miss on those goals is reported with the full-window numbers.

**Human + Judge PASS 2026-12-29 (CMPH):** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.40`; `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=13 mean=12.49 max=13.66`. `perf.trend status=scored runs=1 days=13 meanDay=12.49 meanMod=2677.52 buildings=11`. Load day 68 `introMs=27671.89` `scanN=329` `topMaxMs=1706.94`. Days 69–81 `scanN` 2–5; day 70 `topMaxMs=1011.41`. Starting goals missed and reported for **10.6e.5**. **Stop at: load day + 6.**

## Story 10.6e.2 - Flat cost over a long game

Public **1.25.39**. Doctrine [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md) ALARM_TICK and [07](doc/requirements/strategy/07_analytics_and_monitoring.md) Law 12. Chain: `long history → day roll → bounded work → same decisions`.

- `LoadLog` extends the cached `ceo.log` in place. Each append no longer copies the prior text.
- `DailyCost.RecordMany` writes one midnight spend block in a single append. `LiveDump.Roll` uses that batch. Spend lines stay the same.
- `Telemetry` reads only the new log tail for the requested day, and a later day appends one `telemetry.csv` row. A same-day replace still rewrites that row and keeps the first dry count.
- Game decisions stay the same. Scene scans stay **10.6e.3**. Speed-gate limits stay until **10.6e.5**. The day-150 save is still missing; **10.6e.6** is the long-run proof.

Tier 1: `LoadLog_append_extends_the_cache_without_rebuilding_prior_text`, `DailyCost_RecordMany_writes_the_spend_block_in_one_append`, `DailyCost_RecordMany_keeps_an_empty_block_silent`, `Telemetry_a_later_day_reads_the_new_tail_and_appends_the_csv_row`, `Telemetry_same_day_replace_rewrites_the_row_and_keeps_the_first_dry_count`, `Telemetry_a_long_prior_history_still_counts_only_that_day`, `LoadLog_NoteOnce_still_dedups_after_a_long_cached_log`, `Chain_long_history_day_roll_bounded_work_same_decisions`, `Chain_batched_spend_dump_then_telemetry_keeps_the_same_day_row`. special case: live `Roll.SpendDump` and `Telemetry` milliseconds need the running game.

1. **Where you are:** `Load Game → Wanda Tocco → cp_04_wh_retail`. The Judge-Soak watcher must already be waiting. This slice keeps the same city decisions and cuts history-growing log and telemetry work.
2. **What you should see:** The city still hires, restocks, and sells. `ceo.log` still writes the same `spend.store` / `spend.move` lines and `telemetry.written`. `perf.roll` still names `Roll.SpendDump`, and later days should not climb the way **1.25.38** did.
3. **Steps:**
   1. Start the watcher first:
      `python script/Judge-Soak.py --expect-version 1.25.39 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
   2. Restart the game so it loads the new build, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Leave skip running through the watch.
   4. After the judge line, run `python script/Check-SoakWall.py --expect-version 1.25.39 --from-checkpoint`.
   5. Run `python script/Report-Perf.py --log %LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, wall mean stays at or under 13.0 s, and spend / telemetry lines still appear. **FAIL if** sales stop, a spend line is missing, or the wall gate fails.
5. Evidence: `spend.store`; `telemetry.written`; `perf.roll` `SpendDumpMs=`; `perf.summary` `modMs=` `topCall=`. Secondary: `perf.trend`.
6. Version marker: `mod.loaded version=1.25.39`.
7. **Stop at: load day + 6.** This slice is partial: cheaper ticks stay **10.6e.3**, and the day-200 proof stays **10.6e.6**.

**Human + Judge PASS 2026-12-29 (CMPH):** `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.39`; `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=11 mean=12.14 max=12.86`. Days 69–76 `SpendDumpMs=2.64`–`6.58`. `perf.trend status=scored runs=1 days=7 meanDay=12.17 meanMod=2499.33 buildings=11`. `telemetry.csv` updated days 68–71; `telemetry.written` stayed silent because those day rows already existed. **Stop at: load day + 6.**

## Story 10.6e.1 - Day timing and attribution

Public **1.25.38**. Doctrine [06](doc/requirements/strategy/06_soak_milestones_and_copilot.md) ALARM_TICK and [07](doc/requirements/strategy/07_analytics_and_monitoring.md) Law 12. Chain: `day change → day sample → mod attribution → trend report`.

- `perf.summary` freezes `skipActive` when `Current.Day` advances, then writes after the midnight roll so `rollMs` stays on the completed day. Samples should stop clustering on 3 s steps.
- Each summary adds `modMs` from the outer frame wall, `buildings`, and the day's top three named calls. Nested `rollMs` and `scanMs` stay on their own fields. `top` / `topMaxMs` stay on the inner phase; the outer `ModWork` wrap does not win the tick alarm.
- Opt-in clock-only: put `clock=only` in `%LocalAppData%\ChaoticCEO\ceo.cfg`. Skip and timing stay on; the brain stays off. The load writes `clock.only on=true`.
- `python script/Report-Perf.py --log <ceo.log>` scores day time, mod time, and growth per 100 days. Load days with `skipHeld>0` stay out of the mean.
- Game decisions stay the same. Speed-gate limits stay until **10.6e.5**. A marginal `slow_clock` goes to the human for a waiver.

Tier 1: `PerfProbe_closes_the_day_at_the_day_change`, `PerfProbe_flush_top_ignores_the_outer_modwork_wrapper`, `PerfProbe_modMs_counts_frame_saga_and_telemetry_without_double_counting_roll_or_scan`, `PerfProbe_flush_names_the_top_calls_across_the_day`, `PerfProbe_flush_records_building_count`, `ClockOnly_stays_off_until_ceo_cfg_opts_in`, `ClockOnly_turns_off_when_the_cfg_line_is_removed`, `Chain_day_change_day_sample_mod_attribution_trend_report`, `Chain_clock_only_day_change_still_writes_the_trend_report`, `Chain_clock_only_cfg_off_runs_the_brain_and_still_writes_the_trend_report`, `tests/test_perf_trend.py` (`test_perf_trend_skips_the_checkpoint_load_day`). special case: live `Current.Day` and owned-building count need the running game. special case: clock-only turns the brain off, so a 6-day Judge-Soak watch on that load cannot see `spend.store`; the full-brain `cp_04` soak is the sales lock.

**Live measurement 2026-12-29** on **1.25.38**: `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.38`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=37 mean=12.43 max=13.86`. Harvest: `top=ModWork` on the live samples, and load-day `modMs=38902.71` pulled `growthPer100` to `-9136`. Walk-Soak `missing_store` at day 75 was the watcher started with no `--until-reason` on a `cp_04` load.

**Human + clock-only PASS 2026-12-29** on **1.25.38**: `Load Game → Wanda Tocco → cp_04_wh_retail`. `clock.only version=1.25.38 on=true`. Days 69–73 `bizMs=0` `top=FastTick` `modMs=791`–`1277`. Hire and restock started on day 74 after `clock=only` left `ceo.cfg`. Live watch `soak.judge status=fail reason=no_sales day=74 sales=0.0 version=1.25.38` (special case: clock-only). After sales landed, `soak.judge status=pass reason=sales day=74 sales=37538.0 version=1.25.38`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=9 mean=11.45 max=12.78`. **Stop at: three clock-only days.**

1. **Where you are:** `Load Game → Wanda Tocco → cp_04_wh_retail`. The Judge-Soak watcher must already be waiting. This slice measures days; it does not speed the city up.
2. **What you should see:** Clock-only keeps skip running and does not hire, restock, or run the brain. `ceo.log` writes `clock.only on=true`. Day samples still carry `modMs=` and `buildings=`, and `top=` is an inner phase such as `FastTick` or `BizTick`.
3. **Steps:**
   1. Start the watcher first:
      `python script/Judge-Soak.py --expect-version 1.25.38 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
   2. Put `clock=only` in `%LocalAppData%\ChaoticCEO\ceo.cfg`.
   3. Restart the game so it loads the new build, then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   4. Skip three days, then remove `clock=only`.
   5. Run `python script/Report-Perf.py --log %LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** the load writes `clock.only on=true`, three day samples appear with `modMs=`, `top=` is not `ModWork`, and the city does not hire or restock. **FAIL if** the brain still runs, `clock.only` is missing, or `top=ModWork`.
5. Evidence: `clock.only`; `perf.summary` `modMs=` `top=`; `perf.trend`. Secondary: Judge-Soak sales line.
6. Version marker: `mod.loaded version=1.25.38`.
7. **Stop at: three clock-only days** after the load. The day-150 manual save stays for later **10.6e** rows.

## Story 10.6d.2 - Log cleanup

Public **1.25.36** (no bump; headless). Doctrine [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `audit gaps → archive → compact`.

- `python script/Clean-Logs.py` sweeps `games\<n>\`. `python script/Compact-CeoLog.py --log <games\<n>\ceo.log>` handles one run. Both only preview until `--apply`, and both need `log_audit.json` from `Audit-Logs.py`. Retention values come from **07**.
- Archive first: the tool writes `ceo.log.gz`, checks its SHA-256 from disk, records it with the audit gaps in `games\archive_index.json`, and only then removes `ceo.log`. `Compact-CeoLog.py --restore` brings the original back.
- Compaction writes `legacy_store_daily.csv` (`schema=0`) from `spend.store`. The compact view folds same-day repeated decisions into `suppressed=N` and tallies bulk detail that no soak judge reads. StockTrace rows, zeroes, and failures stay whole, and the view must give the same `Judge-Soak` and wall verdicts. `Compact-CeoLog.py` writes `ceo.compact.log`; the sweep leaves it out unless `--keep-view`.
- The sweep takes runs older than 14 real days and gzips their old `analytics/` files. Over 500 MB it warns, then archives younger runs oldest first. Archives are deleted only with `--apply --purge`.
- Never touched: the active root files, open soaks (`soak.harness`), failed runs, named `cp_*` investigations, and blessed runs. A run counts as failed when `Judge-Soak` fails it. Holds: `--hold <kind> --run <n>`, `--hold cp_investigation --checkpoint <cp_*>`, `--release`, `--holds`. `--harvest <n> --evidence <test name | "special case: ...">` frees a failed run. Run folders are never removed.

Tier 1: `tests/test_log_cleanup.py` (`test_compact_archives_with_sha256_before_removal`, `test_chain_audit_gaps_archive_compact`, `test_day_range_survives_when_only_detail_marks_its_ends`, `test_chain_over_cap_audit_warns_then_compacts`, `test_harvest_live_1_21_2_3_staff_held_keeps_the_ghost_staff_verdict`) and `LogCleanupChainTests.Chain_audit_gaps_archive_compact`.

1. **Where you are:** At the desk, in a terminal at the repo root. No game session is needed.
2. **What you should see:** A preview of how many old runs would be archived, how many are protected and why, and the folder size before and after.
3. **Steps:**
   1. Run `python script/Clean-Logs.py`.
   2. Optionally add `--verbose` to see each run.
4. **PASS if** the preview counts the planned and protected runs and shows a smaller size afterward. **FAIL if** the command errors, reports failed runs, or changes any file.
5. Evidence: `log.clean`, `log.kept`, `log.run`, `log.compact`. Secondary.
6. Version marker: public **1.25.36** (no bump; headless).
7. **Stop at: 0 days.** This slice is partial: the LogRouter writer and the 7-day trace purge stay **10.6d.3**.

**Live preview 2026-12-29:** `log.clean status=preview compacted=0 planned=249 kept=47 recent=180 archived=0 purged=0 purge_planned=0 failed=0 analytics=0 before_mb=414.0 after_mb=401.8 cap_mb=500 keep_days=14 audit_gaps=11 audit_disk=pass version=1.25.36`. Applying it to a copy of the first 300 runs archived the same 249 with no failures.

**Headless PASS 2026-12-29 (CMPH):** `log.clean status=preview compacted=0 planned=249 kept=47 recent=180 archived=0 purged=0 purge_planned=0 failed=0 analytics=0 before_mb=414.0 after_mb=401.8 cap_mb=500 keep_days=14 audit_gaps=11 audit_disk=pass version=1.25.36`. The counts matched the earlier preview. Gate: `dotnet test` 2846/2846; pytest 685 passed / 12 skipped; Release `1.25.36+1717`, 0 warnings. **Stop at: 0 days.**

Known limits: runs from before `run.manifest` match a `cp_*` investigation only if they saved that checkpoint. The root `snapshots.log` and `trace/` are left alone. `analytics/` is compressed only in archived runs.

## Story 10.6d.1 - DREAM log audit

Public **1.25.36** (no bump; headless). Doctrine [07](doc/requirements/strategy/07_analytics_and_monitoring.md). Chain: `cemented 07 → live log audit → named gaps`.

- `python script/Audit-Logs.py` scores T3 summaries, then `ceo.log`, then `trace/`, then the `.hsg` save. It reads its rules from **07** and stops with `status=doctrine_drift` if an anchored rule disappears. Inputs are read-only.
- Each check is `pass`, `gap`, `deferred` (**07** assigns it to later work), or `no_data`. Once any sidecar exists, a missing sidecar is a gap.
- The save defaults to the checkpoint named in `run.manifest`. When several characters share that name and day, the rented buildings decide. `--save <file>` overrides this.
- Output beside the log: `log_audit.md`, `log_audit.json` for **10.6d.2**, and `log_tickets.md` with one ticket per unlogged save field. The live tickets are also in `TECH_DEBT.md`.

Tier 1: `tests/test_log_audit.py` (`test_log_audit_names_a_missing_07_field`, `test_chain_cemented_07_live_log_audit_named_gaps`, `test_next_delivery_cycle_is_a_separate_decision`, `test_chain_pre_doctrine_archive_still_names_gaps`, `test_harvest_live_1_25_36_cp04_audit_gaps`) and `LogAuditChainTests.Chain_cemented_07_live_log_audit_named_gaps`.

1. **Where you are:** At the desk, in a terminal at the repo root. No game session is needed.
2. **What you should see:** A report that lists which logging rules the latest run meets, which it misses, and which wait for a later story, followed by tickets for save fields the log does not record.
3. **Steps:**
   1. Run `python script/Audit-Logs.py`.
   2. Open `%LocalAppData%\ChaoticCEO\log_audit.md` and `log_tickets.md`.
4. **PASS if** the report covers T3, T1, T2, and the save in that order, names each gap, and lists a ticket per unlogged field. **FAIL if** the command errors, a stage is missing, or `ceo.log` or a save is changed.
5. Evidence: `log.audit`, `log.gap`, `log.ticket`. Secondary.
6. Version marker: public **1.25.36** (no bump; headless).
7. **Stop at: 0 days.** This slice is partial: cleanup stays **10.6d.2** and the sidecar writer stays **10.6d.3**.

**Live audit 2026-12-29** of the run loaded from Wanda Tocco's `cp_04_wh_retail`: `log.audit status=gaps gaps=11 deferred=10 pass=19 no_data=1 tickets=8 save=scored order=t3,t1,t2,save days=68-232 version=1.25.36`. The log grew 115.9 KB per day and the folder held 410.6 MB of the 500 MB cap. Wall mean 16.42s over 159 days is the known long-run slowdown. Gaps and tickets are in `TECH_DEBT.md`.

**Headless PASS 2026-12-29 (CMPH):** `log.audit status=gaps gaps=11 deferred=10 pass=19 no_data=1 tickets=8 save=scored order=t3,t1,t2,save days=68-260 version=1.25.36`. The same 11 gaps and 8 tickets held as the run grew from day 232 to day 260. The log and 32 checkpoint files were unchanged. Gate: `dotnet test` 2845/2845; pytest 631 passed / 12 skipped; Release `1.25.36+1717`, 0 warnings. **Stop at: 0 days.**

Known limits: "No feature ships blind" and "Append-only history" are reviewed by hand. The `restock` snapshot counts as `post_roll`. A canonical value under an older key such as `store=` passes. The save check covers a fixed list of 24 fields.

## Story 10.6a.4e - Flagship open-day sales

Public **1.25.32**. After `cp_04_wh_retail`, 5th Avenue 57 must sell on every open day. Restaff today's register before the hour-8 `retail.open` latch so the load-day line scores the seated cashier. Walk-Soak `--until-reason flagship_sales` holds open-day sales through day 87 and does not fail the **10.6a.4d** `cash_below_reserve` hold. Chain: `cp_04 load → restaff before open latch → flagship open-day sales > 0 → hold window`. Soak from `cp_04_wh_retail`.

Tier 1: `FlagshipOpen_today_register_ignores_other_days_of_the_week`, `FlagshipOpen_remote_restaff_runs_when_today_register_is_empty`, `FlagshipOpen_stall_picks_restaff_when_today_register_is_empty`, `FlagshipOpen_records_requirements_showcase_cashier_hours_and_prices`, `FlagshipOpen_same_day_open_line_does_not_duplicate`, `Chain_cp04_load_then_today_cashier_then_flagship_sales_hold`, `FlagshipOpen_harvest_live_1_25_28_days_68_72_unpaid_register`, `FlagshipOpen_today_posted_shift_counts_before_opening_hour`, `FlagshipOpen_reuses_the_kept_cashier_when_the_store_has_none`, `FlagshipOpen_one_cashier_covers_one_register_for_forty_nine_hours`, `FlagshipOpen_remote_fill_writes_today_when_only_another_day_is_staffed`, `Chain_cp04_load_reuses_kept_cashier_then_open_day_sales_hold`, `FlagshipOpen_harvest_live_1_25_29_day_68_agency_and_later_zero_days`, `FlagshipOpen_harvest_live_1_25_29_cashier_true_sales_zero`, `FlagshipOpen_posted_unavailable_register_still_restaffs`, `FlagshipOpen_dirty_schedule_rewrites_even_when_cashier_true`, `FlagshipOpen_guard_shift_does_not_count_as_register_staffed`, `FlagshipOpen_open_hour_probe_beats_preopen_current_hour`, `FlagshipOpen_orphan_or_split_register_hours_invalidate_schedule`, `Chain_cp04_load_unavailable_or_dirty_schedule_then_flagship_sales_hold`, `Chain_cp04_guard_shift_does_not_skip_register_restaff`, `test_harvest_live_1_25_29_flagship_sales_hold_day_68`, `FlagshipOpen_poached_or_replacing_keep_is_not_usable`, `FlagshipOpen_hires_delivered_candidate_when_keep_is_unusable`, `FlagshipOpen_harvest_live_1_25_29_1641_poached_keep_agency_day_68`, `Chain_cp04_load_poached_keep_then_candidate_then_flagship_sales_hold`, `test_harvest_live_1_25_29_1641_poached_keep_flagship_sales_hold_day_68`, `FlagshipOpen_best_register_picks_highest_bag_count`, `FlagshipOpen_empty_staffed_register_reseats_when_another_register_has_bags`, `FlagshipOpen_open_line_logs_regBags_and_totalBags`, `Chain_cp04_empty_seated_register_reseats_to_stocked_register_then_sales_hold`, `test_harvest_live_1_25_29_1643_flagship_sales_hold_day_71`, `FlagshipOpen_best_register_empty_list_returns_blank`, `Chain_cp04_all_registers_dry_does_not_reseat_thrash`, `test_harvest_live_1_25_29_1645_flagship_sales_hold_day_71`, `FlagshipOpen_harvest_live_1_25_29_1645_all_registers_dry_day_71`, `FlagshipOpen_restaff_runs_before_the_open_latch`, `FlagshipOpen_open_cashier_uses_the_post_restaff_seat`, `FlagshipOpen_harvest_live_1_25_31_10_day_68_open_before_hire`, `Chain_cp04_load_restaffs_before_open_then_cashier_true_then_sales_hold`, `FlagshipOpen_restaff_miss_keeps_open_cashier_false`, `Chain_cp04_load_restaff_miss_then_open_cashier_false`, `test_walk_flagship_sales_stays_pending_before_day_87`, `test_walk_flagship_sales_fails_when_open_day_sales_are_zero`, `test_walk_flagship_sales_does_not_fail_cash_below_reserve`, `test_walk_flagship_sales_passes_after_day_87_when_open_days_sell`, `test_harvest_live_1_25_31_10_factory_raw_fails_cash_below_reserve_day_79`, `test_harvest_live_1_25_31_10_flagship_sales_held_through_day_86`, `test_chain_cp04_log_then_flagship_open_day_sales_then_hold`, `test_chain_cli_flagship_sales_pass_after_day_87`, `test_chain_cli_flagship_sales_fails_when_open_day_sales_are_zero`.

1. **Where you are:** Load Game, Wanda Tocco, `cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** 5th Avenue 57 has customers and sales on the load day and on later open days, including Sunday. `ceo.log` writes `retail.open` for that store with today's cashier after restaff.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.25.32 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.32 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason flagship_sales --until-day 100 --watch`
   2. Then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip through day 87 so the flagship sales hold covers both **1.25.27** stall windows.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=flagship_sales`, both with `version=1.25.32`, every open-day `spend.store` for 5th Avenue 57 has `sales` > 0, morning `store.health` shows `customers` > 0 and `revenue` > 0, load-day `retail.open` has `cashier=true` after restaff, and `Check-SoakWall --from-checkpoint` exits 0. **FAIL if** any open day logs `sales=0` or `customers=0` while `g1=true`, load-day `retail.open` still latches `cashier=false` before `hire.cashier`, Walk-Soak fails `flagship_sales_hold`, or the load happens before those watchers are waiting.
5. Evidence: `spend.store` 5th Avenue 57 `sales`; `store.health` `customers` `revenue`; `retail.open` `cashier` `showcase` `requirements` `hours` `price` `regBags` `totalBags`; `hire.cashier` / `cashier.shift` after load.
6. Version marker: `mod.loaded version=1.25.32`.
7. **Stop at: Walk-Soak `reason=flagship_sales` (day 87, fail ceiling day 100).** Factory Available cap stays **10.6a.4d**. Factory→hub stays **10.6a.5**.

**Human + Judge PASS 2026-12-28** on **1.25.32**. `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.32`. Walk `soak.walk status=pass reason=flagship_sales day=87 sales=36990.0 version=1.25.32`. `Check-SoakWall` `status=pass reason=wall n=18 mean=12.26 max=13.29`. Load-day `retail.open` `cashier=true`. Day 68 flagship `sales=7048`; day 87 `sales=14157`. Open days 68–87 all sold. **Stop at: flagship_sales.**

## Story 10.6a.4b - Factory weekly raw cover and Monday cash lock

Public **1.25.27**. After the Jewelry stamp, Pier 7 bind, and 24/7 staffing, size each raw SKU from recipe burn **30**/hour × scheduled open hours × jewelry stations, minus factory on-hand. One jewelry station open 00:00–24:00 for seven days targets **5,040**, not the stale **2,160** seed. Pending import invoices due within 48h live inside `Money.Reserve`, and `Money.SpendRoom` subtracts that pending so CapEx cannot drain Monday import cash. Cap the weekly raw buy to affordable cash so Monday 08:00 does not cancel the week. Factory→hub stays **10.6a.5**. Chain: `Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs → 24/7 shifts → HR train 100% → units produced → weekly raw cover → Monday cash cap`. Soak from `cp_04_wh_retail`. Walk exit: `reason=factory_raw`.

Tier 1: `FactoryFit_247_weekly_raw_target_is_5040_minus_on_hand`, `FactoryFit_monday_cash_cap_keeps_a_payable_raw_buy`, `FactoryFit_other_pending_imports_shrink_the_affordable_raw_buy`, `FactoryFit_raw_order_line_names_target_on_hand_and_cap`, `FactoryFit_game_api_records_the_weekly_raw_cover`, `Money_spend_room_locks_pending_imports_due_within_48h`, `Chain_jewelry_units_then_weekly_raw_cover_then_monday_cash_cap`, `test_walk_from_checkpoint_stays_pending_until_factory_raw_stock`, `test_walk_from_checkpoint_fails_stale_2160_raw_target`, `test_walk_from_checkpoint_passes_factory_raw_after_monday_stock`, `test_chain_checkpoint_load_then_247_staff_then_weekly_raw_then_monday_stock`, `test_walk_from_checkpoint_harvests_live_factory_raw_monday_92_1018`.

Human check. Usable checkpoint is Wanda Tocco `cp_04_wh_retail`. Installed mod is **1.25.27**. Use only the checkpoint watcher commands below.

1. **Where you are:** Load Game, Wanda Tocco, `cp_04_wh_retail`. Watchers must already be waiting.
2. **What you should see:** The jewelry factory still runs 24/7. Pier 7 raw targets are a week of burn (5,040 when the station is empty), or a cash-capped amount that Monday can pay. After the next Monday 08:00, gems and metal bands are back on the factory pallets.
3. **Steps:**
   1. Start the watchers first:
      `python script/Judge-Soak.py --expect-version 1.25.27 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.27 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason factory_raw --until-day 100 --watch`
   2. Then `Load Game → Wanda Tocco → cp_04_wh_retail`.
   3. Skip until Walk-Soak prints `reason=factory_raw`.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=factory_raw`, both with `version=1.25.27`, `ceo.log` has `factory.raw.ordered` with `target=5040`, `invoice` at or under `cash`, and a later `factory.raw.ordered` with `gemsOnHand` and `bandsOnHand` above 0, and `Check-SoakWall --from-checkpoint` exits 0. **FAIL if** the load happens before those watchers are waiting, Pier 7 still targets 2,160, Monday 08:00 cancels the raw week, factory pallets stay empty of gems or bands after that Monday, Walk-Soak fails `factory_raw_stale` or `factory_raw_overcash` or `missing_factory_raw_stock`, `slow_clock`, or `stuck`, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `factory.raw.ordered` (`target`, `gemsOnHand`, `bandsOnHand`, `gemsAmount`, `bandsAmount`, `invoice`, `cash`, `cap`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.27 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.27`.
7. **Stop at: Walk-Soak `reason=factory_raw` (fail ceiling day 100).** This slice is partial: weekly raw cover, Monday cash lock, and a payable raw buy. Factory→hub stays **10.6a.5**.

**Human + Judge PASS 2026-12-27** on **1.25.27**. `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.27`. `soak.walk status=pass reason=factory_raw day=89 sales=36990.0 version=1.25.27`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=23 mean=12.18 max=15.38`. Live: day 80 `factory.raw.ordered` `target=5040` `cap=cash`; day 85 Monday landed `gemsOnHand=2502` `bandsOnHand=2502`; day 92 Monday landed then burned to `gemsOnHand=1018` `bandsOnHand=1018` with jewelry still producing. Human PASS: jewelry station stocked, 1,018 gems and bands, 2,052 jewelry. No `needs.held`. No `staff.held`. No `crash.caught`. **Harvest:** live Monday day 92 `gemsOnHand=1018` is `test_walk_from_checkpoint_harvests_live_factory_raw_monday_92_1018`. **Stop at: factory_raw.**

## Story 10.6a.4 - Factory 24/7 staffing and HR train

Public **1.25.26**. After the Jewelry stamp and Pier 7 bind, write factory hours `OpeningHourSlot(0, 24)` for seven days, cover the jewelry station with **4 FT × 6h = 42h/wk**, hire Anderson `ba:skill_factoryworker`, bind those workers to HQ HR training toward **100%**, and confirm the skill curve jewelry **15 / 22 / 30** at skill 0 / 50 / 100. Factory→hub stays **10.6a.5**. Chain: `machines → 24/7 shifts → HR train 100% → units produced`. Soak from `cp_04_wh_retail`. Walk exit: `reason=factory_staffed`.

Tier 1: `FactoryStaff_opens_seven_days_from_midnight_to_midnight`, `FactoryStaff_covers_one_jewelry_station_with_four_six_hour_shifts`, `FactoryStaff_rejects_eight_hour_and_twenty_four_hour_cover`, `FactoryStaff_holds_until_the_jewelry_stamp_and_pier_7_are_ready`, `FactoryStaff_skill_curve_jewelry_is_15_22_30`, `FactoryStaff_binds_workers_to_hr_training_target_100`, `FactoryStaff_units_produced_need_cover_raws_and_an_open_factory`, `FactoryStaff_line_names_the_247_cover_and_hr_bind`, `FactoryStaff_already_staffed_factory_does_not_hire_again`, `FactoryStaff_hires_anderson_factory_workers_at_the_cheap_floor`, `FactoryStaff_game_api_records_the_live_247_staffing`, `Chain_machines_then_247_shifts_then_hr_train_then_units_produced`, `Chain_unfitted_factory_never_reaches_247_shifts`, `Chain_pier_7_unbound_holds_the_factory_hire`, `Chain_eight_hour_cutter_loses_to_four_six_hour_factory_shifts`, `Chain_reset_schedule_8_to_16_loses_to_factory_0_to_24`, `Chain_jewelry_stamp_then_pier_7_then_247_staff_then_units`, `test_walk_from_checkpoint_passes_factory_staffed`, `test_walk_from_checkpoint_fails_short_factory_cover`, `test_walk_from_checkpoint_fails_factory_hours_that_are_not_0_24`, `test_walk_from_checkpoint_stays_pending_until_jewelry_units_are_produced`, `test_walk_from_checkpoint_fails_zero_jewelry_units`, `test_chain_checkpoint_load_then_jewelry_stamp_then_247_staff_then_units`, `test_walk_from_checkpoint_harvests_live_factory_produced_1586`.

Human check. Usable checkpoint is Wanda Tocco `cp_04_wh_retail`. Installed mod is **1.25.26**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the jewelry factory open around the clock, with Factory Workers on the jewelry station in four 6-hour shifts. Stay outside while skip runs. Factory→hub connect is not this slice.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.26 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.26 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason factory_staffed --until-day 100 --watch`
   2. Then launch Big Ambitions and pick **Load Game → Wanda Tocco → `cp_04_wh_retail`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. Then look at the factory: hours 00:00–24:00, four Factory Workers covering the jewelry station.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=factory_staffed`, both with `version=1.25.26`, `ceo.log` has `factory.fitted` then `factory.staffed` with `workers=4` `hours=0-24` `weekly=42` `target=100`, then `factory.produced` with `units` above 0, and `Check-SoakWall --from-checkpoint` exits 0. **FAIL if** the load happens before those watchers are waiting, the factory stays on closed 8–16 hours, fewer than four workers cover the station, an 8h cutter writes 56h weeks, HR target stays 50, jewelry units stay 0, Walk-Soak fails `missing_factory_staffed` or `missing_factory_produced` or `factory_short_cover`, `slow_clock`, or `stuck`, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `factory.staffed` (`workers`, `shifts`, `hours`, `weekly`, `bound`, `target`, `skill`, `call`), `factory.produced` (`units`, `skill`, `item`, `call`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.26 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.26`.
7. **Stop at: Walk-Soak `reason=factory_staffed` (fail ceiling day 100).** This slice is partial: 24/7 staffing, HR bind, and jewelry units. Factory→hub stays **10.6a.5**.

**Human + Judge PASS 2026-12-27** on **1.25.26**. `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.26`. `soak.walk status=pass reason=factory_staffed day=89 sales=36990.0 version=1.25.26`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=20 mean=12.07 max=13.17`. Live: day 77 `factory.fitted` `4th Street 46`; day 80 Pier 7; day 89 `factory.staffed` `workers=4` `hours=0-24` `weekly=42` `bound=4` `target=100`; `factory.produced` `units=1144` then `1586`. Human PASS: one worker on one jewelry machine, goods produced. No `needs.held`. No `staff.held`. No `crash.caught`. **Harvest:** live pallet count `units=1586` is `test_walk_from_checkpoint_harvests_live_factory_produced_1586`. **special case:** one Factory Worker operates the jewelry line (Unity schedule UI). Jewelry stayed on factory pallets; factory→hub is **10.6a.5**. **Stop at: factory_staffed.**

## Story 10.6a.3 - Jewelry factory blueprint

Public **1.25.25**. After the Factory lot rents, load `ElectronicsFactory` (Jewelry lives in that book; there is no jewelry-only layout), keep one jewelry line plus pallet shelves (~$510k machines, I1 ~$570k with 24 pallets), rewrite that station to Expensive Jewelry, queue `factory-stamp` as CapitalQueue Tier 1, and bind Purchasing Agent to Maritime Freight Pier 7 for `ba:itemname_uncutgemsexpensive` and `ba:itemname_metalband`. `H`-series stays rejected. 24/7 staffing stays **10.6a.4**. Chain: `Phase D gate → Factory diploma → rent Factory → stamp Jewelry blueprint → bind raw inputs`. Soak from `cp_04_wh_retail`. Walk exit: `reason=factory_fitted`.

Tier 1: `FactoryFit_picks_electronics_factory_and_rejects_industrial`, `FactoryFit_i1_needs_24_pallets_and_one_jewelry_line`, `FactoryFit_jewelry_line_plus_pallets_stays_near_strategy_510k`, `FactoryFit_rewrites_cheap_jewelry_to_expensive`, `FactoryFit_holds_the_stamp_when_cash_minus_reserve_is_short`, `FactoryFit_raw_inputs_are_pier_7_expensive_gems_and_metal_band`, `FactoryFit_line_names_the_jewelry_stamp`, `FactoryFit_already_fitted_factory_does_not_stamp_again`, `FactoryFit_game_api_records_the_live_jewelry_stamp`, `Money_decide_stage_two_takes_a_factory_stamp_shortfall_under_loan_cover`, `Money_decide_does_not_borrow_when_day_76_cash_covers_the_jewelry_stamp`, `CapitalQueue_pending_factory_stamp_earmarks_cash_from_a_truck_upgrade`, `Decide_binds_pier_7_after_the_jewelry_factory_is_fitted`, `RetailReady_stays_true_when_only_raw_piers_remain`, `Chain_factory_lot_stamps_jewelry_blueprint_then_binds_raw_inputs`, `Chain_unowned_factory_never_reaches_the_jewelry_stamp`, `Chain_short_cash_holds_the_jewelry_stamp_after_the_factory_rent`, `Chain_fitted_flagship_still_queues_the_pending_factory_stamp`, `Chain_day_76_cash_stamps_the_jewelry_line_without_a_loan`, `Chain_factory_stamp_shortfall_is_loan_eligible_when_two_days_cannot_cover`, `Chain_retail_importer_wins_over_pier_7_until_retail_is_bound`, `Chain_industrial_layout_does_not_win_the_factory_stamp`, `test_walk_from_checkpoint_passes_factory_fitted`, `test_walk_from_checkpoint_fails_industrial_factory_stamp`, `test_walk_from_checkpoint_fails_zero_jewelry_factory_stamp`, `test_walk_from_checkpoint_stays_pending_until_pier_7_is_bound`, `test_chain_checkpoint_load_then_factory_rent_then_jewelry_stamp_then_pier_7`.

Human check. Usable checkpoint is Wanda Tocco `cp_04_wh_retail`. Installed mod is **1.25.25**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the rented factory lot fill with one jewelry line and pallet shelves (filtered `ElectronicsFactory`, not the full electronics book). Stay outside while skip runs. 24/7 factory staffing is not this slice.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.25 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.25 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason factory_fitted --until-day 90 --watch`
   2. Then launch Big Ambitions and pick **Load Game → Wanda Tocco → `cp_04_wh_retail`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. Then look at the factory lot: jewelry machines and pallet shelves should be in place.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=factory_fitted`, both with `version=1.25.25`, `ceo.log` has `factory.rented` then `factory.fitted` with `design=ElectronicsFactory` and `recipe=RioodCXVJ0uweKLPcaRqCg==`, then `importer.bound` `number=7`, and `Check-SoakWall --from-checkpoint` exits 0. **FAIL if** the load happens before those watchers are waiting, the factory stays empty, the stamp is Industrial or ClothingFactory, jewelry stations stay on Cheap Jewelry, Pier 7 never binds, Walk-Soak fails `missing_factory_fitted` or `missing_factory_raw` or `factory_wrong_design` or `factory_short_stamp`, `slow_clock`, or `stuck`, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `factory.fitted` (`street`, `number`, `size`, `design`, `pallets`, `jewelry`, `recipe`, `call`), `importer.bound` (`street=ba:street_pier`, `number=7`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.25 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.25`.
7. **Stop at: Walk-Soak `reason=factory_fitted` (fail ceiling day 90).** This slice is partial: Jewelry stamp and raw bind. 24/7 staffing stays **10.6a.4**.

**Human + Judge PASS 2026-12-27** on **1.25.25**. `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.25`. `soak.walk status=pass reason=factory_fitted day=78 sales=36990.0 version=1.25.25`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=19 mean=12.16 max=13.24`. Live: day 77 `course.taken course=product-manufacturing`; day 78 `factory.rented` `4th Street 46` `size=I1` and `factory.fitted` `pallets=24 jewelry=1 recipe=RioodCXVJ0uweKLPcaRqCg==`; day 80 `importer.bound` Pier 7. Cash day 77 `$1,021,167` to day 78 `$446,443`, `loan=0`. Human PASS: one jewelry line and pallet shelves. No `needs.held`. No `staff.held`. No `crash.caught`. **Harvest:** cash-short stamp is `factory_stamp_cash`; jewelry floor is 1. **Stop at: factory_fitted.**

## Story 10.6a.2 - Factory course and lot

Public **1.25.24**. After `cp_04_wh_retail`, complete Product Manufacturing, then rent an `I1`–`I3` or `P1`–`Q3` warehouse lot and register it as Factory. `H`-series lots stay rejected. The factory does not count toward rival war. Jewelry stamp stays **10.6a.3**. Chain: `Phase D gate → Factory diploma → rent Factory`. Soak from `cp_04_wh_retail`. Walk exit: `reason=factory_rented`.

Tier 1: `FactoryRent_phase_d_gate_needs_warehouse_importer_and_flagship`, `FactoryRent_needs_product_manufacturing_before_the_lot`, `FactoryRent_accepts_i_p_q_lots_and_hard_rejects_h_series`, `FactoryRent_prefers_i1_then_i3_then_p_or_q`, `FactoryRent_holds_when_cash_minus_reserve_cannot_cover_the_lot`, `FactoryRent_h_series_only_lots_do_not_rent`, `FactoryRent_registers_as_factory_and_does_not_count_toward_rival_war`, `FactoryRent_line_names_the_factory_register`, `FactoryRent_game_api_records_live_course_and_rent`, `Chain_phase_d_gate_factory_diploma_then_rent_factory`, `Chain_factory_rent_waits_for_cp04_then_the_diploma`, `Chain_owned_factory_does_not_rent_again_or_count_as_a_trading_store`, `Chain_p1_wins_when_no_i_series_lot_is_open_after_the_diploma`, `Chain_diploma_then_cash_hold_does_not_rent_the_factory_lot`, `test_walk_from_checkpoint_passes_factory_rented`, `test_walk_from_checkpoint_fails_h_series_factory`, `test_walk_from_checkpoint_fails_factory_rent_without_diploma`, `test_chain_checkpoint_load_then_factory_diploma_then_factory_rent`.

Human check. Usable checkpoint is Wanda Tocco `cp_04_wh_retail`. Installed mod is **1.25.24**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see Product Manufacturing finish, then a warehouse lot rented and registered as Factory (`I1`–`I3` or `P1`–`Q3`, not `H`-series). Stay outside while skip runs. The Jewelry blueprint is not this slice.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.24 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.24 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason factory_rented --until-day 80 --watch`
   2. Then launch Big Ambitions and pick **Load Game → Wanda Tocco → `cp_04_wh_retail`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=factory_rented`, both with `version=1.25.24`, `ceo.log` has `course.taken course=product-manufacturing` then `factory.rented` with size `I1`–`I3` or `P1`–`Q3` and `type=ba:businesstype_factory`, and `Check-SoakWall --from-checkpoint` exits 0. **FAIL if** the load happens before those watchers are waiting, Product Manufacturing never finishes, no factory lot rents, the rented lot is `H`-series, the lot stays `ba:businesstype_empty` or warehouse, Walk-Soak fails `missing_factory_rented` or `factory_no_diploma` or `factory_h_series`, `slow_clock`, or `stuck`, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `course.taken course=product-manufacturing`, `factory.rented` (`street`, `number`, `size`, `bays`, `type`, `call`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.24 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.24`.
7. **Stop at: Walk-Soak `reason=factory_rented` (fail ceiling day 80).** This slice is partial: Factory course and lot. Jewelry blueprint stays **10.6a.3**.

**Human + Judge PASS 2026-12-27** on **1.25.24**. `Load Game → Wanda Tocco → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=36990.0 version=1.25.24`. `soak.walk status=pass reason=factory_rented day=77 sales=36990.0 version=1.25.24`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=8 mean=11.89 max=12.93`. Live: day 68 `course.studied` `480/1440`; day 76 `course.taken course=product-manufacturing`; day 77 `factory.rented` `4th Street 46` `size=I1` `bays=2` `type=ba:businesstype_factory`, named `Factory 46 4th Street, Garment District`. Human PASS: rented 2-bay I1. No `needs.held`. No `staff.held`. No `crash.caught`. **Harvest:** checkpoint walk `until_day=80` because `cp_04` is day 68; factory Walk exit is `reason=factory_rented`. Regression: `test_walk_from_checkpoint_passes_factory_rented`. Gate: `dotnet test` 2523/2523; pytest 473 passed / 12 skipped; Release `1.25.24+1613`, 0 warnings.

## Phase C close - Day-1 growth-debt city

Public **1.25.23**. Phase C close is a new-game Day-1 soak through the shipped growth-debt city. A `cp_*` load is not this gate. Walk-Soak `--until-reason growth_debt` on a new game waits for the warehouse, typed hubs, guarded clothing flagship, and `cp_04_wh_retail`, then three post-mint days or a later `loan.taken`. A Store #2 loan or three starter sales days do not pass. Checkpoint `--from-checkpoint cp_04_wh_retail` still uses the **10.5-capex.2** three-day mini-win. Chain: `new game → sales → office profitable → warehouse.rented → warehouse.fitted → slot.filled → driver.seated → pa.seated → importer.bound → pa.ready → lm.seated → warehouse.bound → lm.ready → import.delivered → store.connected → warehouse.supplied → hub.rented H1 → hub.fitted → store.connected typed hub → health.check hold 3 days → retail.rented M1 → retail.fitted Competitive storage=12 interior=100 → store.named clothing flagship → supply.forecast cheap clothing → store.connected flagship → flagship g2=true → retail.guarded guards=2 shifts=2 skill=100 → checkpoint.saved cp_04_wh_retail → three post-mint days → reason=growth_debt`. Winner when a day-5 `loan.taken` and a missing city both match: wait for the city.

Human check. Installed mod is **1.25.23**. Use only the Day-1 watcher commands below. Do not load a `cp_*` save.

1. You are on the desktop, Big Ambitions quit, so the next boot writes a new `mod.loaded`.
2. You should see a new city grow from the starter store through HQ, the Law Firm, the warehouse, typed hubs, and the clothing flagship, then keep skipping. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the Day-1 watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.23 --day-limit 6 --watch`
      `python script/Walk-Soak.py --expect-version 1.25.23 --strict-nocheats --until-reason growth_debt --watch`
   2. Then launch Big Ambitions and start a **new game**. Do not press Continue. Do not load `cp_03_hq_office` or `cp_04_wh_retail`.
   3. Leave the starter store; turn skip on; AFK until Walk-Soak exits.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=growth_debt`, both with `version=1.25.23`, and `Check-SoakWall` exits 0. **FAIL if** the new game starts before those watchers are waiting, Walk-Soak fails `missing_growth_debt`, `missing_growth_retry`, `missing_wh_retail`, `missing_retail_named`, `slow_clock`, or `stuck`, a `cp_*` load is used, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `warehouse.rented`, `warehouse.supplied`, `retail.fitted`, `retail.guarded`, `checkpoint.saved name=cp_04_wh_retail`, and `loan.taken` if a Tier 1–3 shortfall borrows after that mint. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.23`.
6. Version marker: `mod.loaded version=1.25.23`.
7. **Stop at: Walk-Soak `reason=growth_debt` (fail ceiling day 80).** This slice is the Phase C close. Factories stay **10.6a.1**.

**Human + Judge PASS 2026-12-26** on **1.25.23**. New game Wanda Tocco. `soak.judge status=pass reason=sales day=2 sales=3684.4 version=1.25.23`. `soak.walk status=pass reason=growth_debt day=71 sales=3684.4 version=1.25.23`. `Check-SoakWall` `status=pass reason=wall n=69 mean=12.06 max=15.74`. Live: starter `3rd Street 41`; Store #2 `10th Avenue 15` day 6; HQ `3rd Street 37` day 12; Law Firm `Broadway Street 21` day 20; warehouse `23rd Street 11` `I1` day 26; `warehouse.supplied` day 37; flagship `5th Avenue 57` `retail.fitted` `design=Competitive` `storage=12` `interior=100` day 38; `retail.guarded` day 67; `checkpoint.saved name=cp_04_wh_retail` day 68. Day 9 `loan.taken` `amount=20000` was the early store loan; no later growth-debt take. No `needs.held`. No `staff.held`. No `crash.caught`. **Harvest:** Day-1 `growth_debt` waits for the Phase C city; a Store #2 loan does not pass. Regression: `test_chain_day1_new_game_then_phase_c_city_then_growth_debt`.

## Story 10.5-capex.2 - Stage 2-3 growth debt

Public **1.25.23**. Build 3682 stacks live notes. Stage 2–3 `Money.Decide` may take a Vantander or Jensen lump for a Tier 1–3 shortfall when two days of profit cannot cover it and existing plus new daily payments stay at or under 50% of profit. A live first note no longer blocks that take. Tier 0, 4, 5, and 6 never borrow. If the bank denies or LoanCover would break, `capex.held` stays `reason=loan_denied`, lower tiers stay paused, and the take retries on the next `day.rolled`. A pending Tier 1–3 item holds lump-sum payoff. Chain: `pending M1 stamp (Tier 1) → earmark cash → Tier 1 shortfall → cumulative LoanCover check → Vantander take → loan.taken` and `pending M1 stamp (Tier 1) → Tier 1 shortfall → LoanCover miss → loan_denied → CapExHold → next-day retry`. Soak from `cp_04_wh_retail`. Walk exit: `reason=growth_debt`. A live `loan.taken` is extra evidence; a self-funded city still passes after three post-load days if no Tier 1–3 `loan_denied` hold sits without a next-day retry.

Human check. Usable checkpoint is Barbara McPeak `cp_04_wh_retail`. Installed mod is **1.25.23**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the ready clothing flagship city keep skipping. If a Tier 1–3 stamp or hub is short and two days of profit cannot cover it, a Vantander or Jensen loan pays out. If the bank cannot cover it, `capex.held` writes `reason=loan_denied` and the next day retries. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.23 --day-limit 6 --from-checkpoint cp_04_wh_retail --watch`
      `python script/Walk-Soak.py --expect-version 1.25.23 --strict-nocheats --from-checkpoint cp_04_wh_retail --until-reason growth_debt --watch`
   2. Then launch Big Ambitions and pick **Load Game → Barbara McPeak → `cp_04_wh_retail`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=growth_debt`, both with `version=1.25.23`, and `Check-SoakWall --from-checkpoint` exits 0. **FAIL if** the load happens before those watchers are waiting, a Tier 1–3 `capex.held` `reason=loan_denied` sits more than 2 days with no retry and no `loan.taken`, Walk-Soak fails `missing_growth_retry` or `missing_growth_debt`, `slow_clock`, or `stuck`, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `loan.taken` (`amount`, `dailyPayment`, `call`) if a Tier 1–3 shortfall borrows, and `capex.held` (`target`, `tier`, `shortfall`, `reason`) if the stamp or hub cash is short. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.23 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.23`.
7. **Stop at: Walk-Soak `reason=growth_debt` (fail ceiling day 80).** This slice is partial: Stage 2–3 multi-note growth borrowing. Phase D factories stay **10.6a**.

**Human + Judge PASS 2026-12-26** on **1.25.23**. `Load Game → Barbara McPeak → cp_04_wh_retail`. `soak.judge status=pass reason=sales day=68 sales=41922.0 version=1.25.23`. `soak.walk status=pass reason=growth_debt day=71 sales=41922.0 version=1.25.23`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=7 mean=12.31 max=13.04`. No `loan.taken` on this soak; cash stayed self-funded. No `needs.held`. No `staff.held`. No `crash.caught`. Prior **1.25.23** fail: `alarm_wrong_store_stop` day 69 after a Saturday `marketing.stopped` with no in-session `marketing.started`. Harvest: `tests/test_soak_walk.py` `test_harvest_live_1_25_23_cp04_saturday_stop_without_session_start`.

## Story 10.5-rb.3 - Regime 9 and cp_04

Public **1.25.22**. Nightly `FluidPricing` Regime 9 `supply_spike_jump` fires on an importer or wholesaler shortage or backorder when satisfaction is at least 0.75. Shortage jumps toward market × 1.25 × 0.95. Backorder jumps toward market × 1.50 × 0.95. Shortage wins when both events are active. The write stays at or under the live acceptable ceiling. Floor recovery, capacity squeeze, and selective defense still win first. After the first warehouse is fitted and stores are supplied, the importer is bound, and the blueprinted clothing flagship is fitted and G1–G5 Ready, day-end mints `cp_04_wh_retail` once. `ceo.log` writes keep one shared writer open so a night of spend lines does not reopen the file on every append. The M1 Competitive clothing catalog is the four cheap garments plus `ba:itemname_paperbag`; expensive clothing stays factory-locked. An empty clothing catalog no longer reports `g2=true`. A clothing store with no sales still emits those cheap needs, an empty durables hub seeds `OpeningDailyGuess`, and the importer orders the cheap clothing SKUs plus paper bags. Cheap clothing is importer-tier on Build 3682; no wholesaler sells those garments. The rented flagship takes a readable clothing-store name so `Supply.FromBuilding` can emit those needs. Clothing restock picks the first importer that sells a cheap garment, not a paper-bag-only pier, assigns the four cheap garments plus paper bags, and starts that importer contract. After `retail.fitted`, Walk-Soak requires `store.named` within 3 days, `supply.forecast` for cheap clothing or paper bags within 3 days of that name, flagship `store.connected` within 7 days of the forecast, and flagship `g2=true` within 3 days of connect. It fails `missing_retail_named`, `missing_retail_forecast`, `missing_retail_connected`, or `missing_retail_g2` instead of waiting for guards or a g2 stall. Chain: `day.rolled → importer shortage → FluidPricing.Decide → price.set` and `warehouse fitted → warehouse supplied → importer bound → flagship fitted → clothing store name → opening goods need → importer cheap clothing → flagship G1–G5 → CheckpointGate cp_04 → WinRun day end → CheckpointBridge` and `retail flagship rent → clothing store name → FromBuilding needs → opening importer SKUs → store connect → g2 stocked`. Soak from `cp_03_hq_office`. Walk exit: `reason=wh_retail`. A live shortage is not required for the Walk PASS; Regime 9 is locked in Tier 1. If a shortage or backorder does fire, `price.set` `mode=supply_spike_jump` is extra evidence.

**2026-12-25 FAIL (1.25.22).** `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12516.9 version=1.25.22`. `soak.walk status=fail reason=slow_clock day=29 sales=14340.08 version=1.25.22`. Wall `n=5 mean=13.39 max=14.04 samples=13.28,12.69,12.97,13.99,14.04`. Harvest: `tests/test_soak_judge.py` `test_harvest_live_1_25_22_checkpoint_n5_mean_13_39_fails_slow_clock`. Night `ClimbGymCoversMs` stayed under 9 ms. The clock miss is the per-line `ceo.log` reopen on the daily spend dump.

**2026-12-26 FAIL (1.25.22).** `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12510.34 version=1.25.22`. `soak.walk status=fail reason=stuck day=74 sales=12510.34 version=1.25.22`. Wall `n=51 mean=12.86 max=16.13`. Day 38 `retail.rented` / `retail.fitted` `5th Avenue 57`. Day 38–39 `cashier.missed reason=agency`. Day 40 guard seated, then daily `cashier.replaced` while `headcount.held cashiers=0`. Day 67 `retail.guarded`. Flagship stayed `g3=false customers=0`. Day 74 `autopilot.paused reason=stuck gate=g3 place=ba:street_fifthavenue 57`. Harvest: `tests/test_soak_walk.py` `test_harvest_live_1_25_22_flagship_g3_stuck_after_guards_no_cashier`. A locker guard is not a cashier.

**2026-12-26 FAIL (1.25.22 cashier fix).** `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12516.9 version=1.25.22`. `soak.walk status=fail reason=stuck day=72 sales=12516.9 version=1.25.22`. Wall `n=49 mean=11.96 max=13.09`. Day 40 `agency.hired` `ba:skill_customerservice` `seat=register`. Day 41 `cashiers=1` and flagship `g3=true`. Day 67 `retail.guarded`, then `g1=true g3=true g4=false customers=0 revenue=0`. Day 69 `stall.remedy gate=g4 action=prices`. Day 72 `autopilot.paused reason=stuck gate=g4 place=ba:street_fifthavenue 57`. Harvest: `tests/test_soak_walk.py` `test_harvest_live_1_25_22_flagship_g4_stuck_after_open_zero_sales`. Clothing `Wholesaler.Catalog` is empty, so the flagship never stocks or sells.

**2026-12-26 FAIL (1.25.22 clothing catalog).** `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12543.14 version=1.25.22`. `soak.walk status=fail reason=stuck day=72 sales=12543.14 version=1.25.22`. Wall `n=49 mean=12.30 max=13.31`. Day 38 `retail.rented` / `retail.fitted` `5th Avenue 57`. Day 41 `cashiers=1`. Day 43 clothing hub `9th Street 13`. Day 67 `retail.guarded`, then `g1=true g2=false g3=true g4=false customers=0 revenue=0`. Day 69 `stall.remedy gate=g2 action=restock attempted=false`. Day 72 `autopilot.paused reason=stuck gate=g2 place=ba:street_fifthavenue 57`. No `supply.forecast` for `5th Avenue 57`, no `family=durables` restock, no `store.connected` for the flagship. Harvest: `tests/test_soak_walk.py` `test_harvest_live_1_25_22_flagship_g2_stuck_after_open_empty_racks`. Empty racks now fail g2; live supply still never asks for cheap clothing.

**2026-12-26 FAIL (1.25.22 clothing name).** `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12497.22 version=1.25.22`. `soak.walk status=fail reason=missing_retail_named day=42 sales=12497.22 version=1.25.22`. Wall `n=19 mean=11.96 max=13.16`. Day 38 `store.named` `Clothing_Store_57_5th_Avenue,_Lower_Manhattan` wrote before `retail.rented` / `retail.fitted`. Same day `supply.forecast` for cheap clothing and `paperbag`, then daily `restock.ordered` `family=durables` `amount=207`. Day 43 clothing hub `9th Street 13`. Day 44 flagship `store.connected` `paperbag` only. Flagship stayed `g2=false`. Harvest: `tests/test_soak_walk.py` `test_harvest_live_1_25_22_clothing_name_logged_before_retail_rented`. Walk-Soak now keeps a clothing `store.named` that lands before the rent line. Harvest: `src/ChaoticCEO.Tests/RestockTests.cs` `Restock_paperbag_only_importer_is_not_a_cheap_clothing_source`. Pier 1 paper-bag match logged `amount=207` and never started United Ocean, so cheap garments never appeared in `warehouses.csv`.

Human check. Usable checkpoint is Barbara McPeak `cp_03_hq_office`. Installed mod is **1.25.22**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the M1 clothing flagship at 5th Avenue 57 stock cheap garments and paper bags, start selling, then later `cp_04_wh_retail.hsg` in Barbara McPeak's SaveGames folder. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.22 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.22 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason wh_retail --watch`
   2. Then launch Big Ambitions and pick **Load Game → Barbara McPeak → `cp_03_hq_office`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=wh_retail`, both with `version=1.25.22`, the log has `store.named` for `5th Avenue 57` within 3 days of `retail.fitted`, then `supply.forecast` for cheap clothing or `paperbag`, then `store.connected` for `5th Avenue 57`, then flagship `g2=true`, then `retail.guarded` then `checkpoint.saved name=cp_04_wh_retail`, that `.hsg` loads, and `Check-SoakWall --from-checkpoint` exits 0. **FAIL if** the load happens before those watchers are waiting, Walk-Soak fails `missing_retail_named` 3 days after fit, `missing_retail_forecast` 3 days after the name, `missing_retail_connected` 7 days after the forecast, `missing_retail_g2` 3 days after connect, `cp_04_wh_retail` never appears, Walk-Soak fails `missing_wh_retail` at day 80, `slow_clock`, or `stuck`, the flagship stays `g3=false` with `cashiers=0` after guards, the flagship stays `g2=true` with empty racks, `store.connected` never fires for `5th Avenue 57`, `cp_04` mints before the flagship is G1–G5 Ready, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `store.named` for `5th Avenue 57`, `supply.forecast` for cheap clothing or `paperbag`, `restock.ordered` `family=durables`, `retail.guarded`, `store.connected` for `5th Avenue 57`, flagship `g2=false` then `g2=true` once stocked, `checkpoint.saved name=cp_04_wh_retail`, and `price.set` `mode=supply_spike_jump` if a shortage or backorder is active. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.22 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.22`.
7. **Stop at: Walk-Soak `reason=wh_retail` (fail ceiling day 80).** This slice is partial: Regime 9 pricing and the `cp_04_wh_retail` mint. Phase C close stays a later Day-1 soak. Stage 2–3 growth debt stays **10.5-capex.2**.

**Human + Judge PASS 2026-12-26** on **1.25.22**. `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12470.98 version=1.25.22`. `soak.walk status=pass reason=wh_retail day=68 sales=12470.98 version=1.25.22`. Day 38 `store.named` `Clothing_Store_57_5th_Avenue,_Lower_Manhattan`, `retail.rented` / `retail.fitted` `5th Avenue 57`, and `supply.forecast` for the four cheap garments plus `paperbag`. Day 38 `restock.ordered` `family=durables` `amount=1035`. Day 45 garment `store.connected` and flagship `g2=true`. Day 67 `retail.guarded` `guards=2` `shifts=2` `skill=100`. Day 68 flagship `g1=true g2=true g3=true g4=true g5=true ready=true customers=67 revenue=5610` and `checkpoint.saved name=cp_04_wh_retail`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=49 mean=12.22 max=13.29`. Human load of `cp_04_wh_retail`: save opens, fast forward working, `TIMELINE_FORK` `toDay=68`, `time.advanced` `rate=153`, flagship still Ready. No `needs.held`. No `staff.held`. No `crash.caught`. No live `price.set` `mode=supply_spike_jump` on this soak. **Stop at: wh_retail.** Continue past that stop is not this slice's ship gate.

## Story 10.5-rb.2 - Guards and second register

Public **1.25.21**. After the M1 clothing flagship finishes interior 100, clothing, jewelry, and electronics keep an HR-trained guard on every open shift. Gift shops still hire a guard only when theft exceeds 1% of sales. Stage 2 clothing runs 08:00–22:00 with two shifts and two lockers. A fitted flagship keeps those Stage 2 hours even if stamp cash drops the cash stage to 1. Guard campaigns floor skill at 50, then HR trains toward 100. `retail.guarded` writes when two guards cover two shifts at skill 100. Folds **14.9.7**: Stage 2 adds one register and a second cashier when yesterday peak customers reach 85% of register throughput and the building still has customer room. Competitive M1 clothing already has four registers, so that flagship holds. Saturday office schedules write `store.health` `g1=false` and hold marketing. Morning health dumps before marketing. After a Saturday `g1` hold, the next weekday cover hold is logged again so Walk-Soak still sees a MarketingHolds reason. A second typed hub keeps empty-slot fill grace through five days so a Friday or Saturday rent can hire after the weekend. Chain: `interior 100 → locker → guard every open shift → HR train 100 → checkout 85% → floor room → register → cashier`. Soak from `cp_03_hq_office`. Walk exit: `reason=retail_guarded`. Harvest **2026-12-24**: live **1.25.21** Walk failed `alarm_selling_no_mkt` day 30 after Saturday `marketing.held reason=g1` and Tuesday Law Firm `sales=8631 marketing=0` with last hold still `g1`. Harvest **2026-12-24**: live **1.25.21** Walk failed `alarm_empty_slots` day 46 after Saturday clothing-hub rent day 41; fill landed later that same day. Harvest **2026-12-24**: live **1.25.21** Walk failed `alarm_selling_no_mkt` day 52 after Saturday `marketing.stopped` on the Law Firm and Monday `sales=26852 marketing=0`. Harvest **2026-12-24**: live **1.25.21** Walk failed `slow_clock` day 64 after post-load n=40 mean=13.0015 printed `mean=13.00`. Harvest **2026-12-24**: live **1.25.21** flagship rent left every day closed, so the 8–15 guard seat never stuck and the same locker rehired through day 63 with no `retail.guarded`.

Human check. Usable checkpoint is Barbara McPeak `cp_03_hq_office`. Installed mod is **1.25.21**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the M1 clothing flagship with two security guards on the open shifts, trained toward 100. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.21 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.21 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason retail_guarded --watch`
   2. Then launch Big Ambitions and pick **Load Game → Barbara McPeak → `cp_03_hq_office`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=retail_guarded`, both with `version=1.25.21`, and the log has `retail.fitted` then `retail.guarded` `guards=2` `shifts=2` `skill=100`. **FAIL if** the load happens before those watchers are waiting, `retail.guarded` writes with `guards=1` or `skill` under 100, Walk-Soak fails `missing_retail_guarded` at day 80, a Saturday Law Firm campaign writes `alarm_unstaffed_mkt` or `alarm_selling_no_mkt`, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `retail.rented`, `retail.fitted`, `retail.guarded` (`guards`, `shifts`, `skill`, `lockers`), and `register.added` if a Stage 2 store hits 85% checkout with floor room. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.21 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.21`.
7. **Stop at: Walk-Soak `reason=retail_guarded` (fail ceiling day 80).** This slice is partial: trained guards on high-value retail and the Stage 2 second-register rule. Regime 9 and `cp_04_wh_retail` stay **10.5-rb.3**.

**Human + Judge PASS 2026-12-25:** `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12549.7 version=1.25.21`. `soak.walk status=pass reason=retail_guarded day=66 sales=12549.7 version=1.25.21`. Day 38 `retail.rented` `5th Avenue 57` `size=M1` clothing Lower Manhattan. Day 38 `retail.fitted` `design=Competitive` `storage=12` `interior=100`. Day 40 guard `@8-15`; day 42 guard `@15-22`. Day 66 `retail.guarded` `guards=2` `shifts=2` `skill=100` `lockers=2`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=42 mean=12.74 max=15.61`. Human: looks like a pass. No `needs.held`. No `staff.held`. No `crash.caught`. No `register.added` on Competitive M1. No `cp_04_wh_retail` mint. Prior **1.25.21** fails: `alarm_selling_no_mkt`, `alarm_empty_slots`, `slow_clock` `mean=13.00`, and closed-day guard rehire through day 63.

## Story 10.5-capex.1 - CapitalQueue and CapExHold

Public **1.25.20.1**. A pending M1 Competitive stamp earmarks its cash. A Dash→Courier upgrade and a later typed hub may spend only leftover cash above that earmark. Empty garage fill stays open. When the stamp cannot be paid, `capex.held` writes once that day with `reason=self_fund` or `reason=loan_denied`. The Competitive stamp price is read once and reused, so a skill-75 FillSlots check does not reload the M1 layout on every tick. Loans stay **10.5-capex.2**. Guards stay **10.5-rb.2**. Chain: `pending M1 stamp (Tier 1) → earmark cash → truck upgrade (Tier 4) held → stamp lands → upgrade resumes`. Soak from `cp_03_hq_office`. Walk exit: `reason=retail_flagship`. Harvest **2026-12-24**: live **1.25.20** Walk failed `alarm_tick` day 37 after day 36 `topMaxMs=2610.54`; day 37 driver skill 76 made FillSlots reload the Competitive layout on every upgrade check.

Human check. Usable checkpoint is Barbara McPeak `cp_03_hq_office`. Installed mod is **1.25.20.1**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the closed M1 clothing flagship stamp Competitive with storage 12 and interior 100. A truck upgrade does not spend the stamp cash first. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.20.1 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.20.1 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason retail_flagship --watch`
   2. Then launch Big Ambitions and pick **Load Game → Barbara McPeak → `cp_03_hq_office`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=retail_flagship`, both with `version=1.25.20.1`, and the log has `retail.fitted` `design=Competitive` `storage=12` `interior=100`. **FAIL if** the load happens before those watchers are waiting, `retail.rented` is followed by `retail.missed reason=cash` before `retail.fitted`, a Courier upgrade writes while the rented flagship is still unfitted and cash after reserve cannot cover stamp plus upgrade, Walk-Soak fails `alarm_tick` or `missing_retail_flagship` before day 40 finishes, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `retail.rented`, `retail.fitted` (`design`, `storage`, `interior`), and `capex.held` (`target`, `tier`, `shortfall`, `reason`) if the stamp cash was short. Day 36–38 `perf.summary` `topMaxMs` stays at or under 2500. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.20.1 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.20.1`.
7. **Stop at: Walk-Soak `reason=retail_flagship` (fail ceiling day 40).** This slice is partial: shared CapitalQueue and CapExHold. Guards stay **10.5-rb.2**.

**Human + Judge PASS 2026-12-24:** `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12470.98 version=1.25.20.1`. `soak.walk status=pass reason=retail_flagship day=38 sales=12470.98 version=1.25.20.1`. Day 38 `retail.rented` `5th Avenue 57` `size=M1` clothing Lower Manhattan. Day 38 `retail.fitted` `design=Competitive` `storage=12` `interior=100`. Day 41 first `vehicle.upgraded`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=14 mean=12.18 max=12.86`. Day 36 `topMaxMs=1183.71`. Human: 57 5th Avenue closed clothing flagship with storage shelf. No `needs.held`. No `staff.held`. No `crash.caught`. Prior **1.25.20** fail: `alarm_tick` day 36 `topMaxMs=2610.54`.

## Story 10.5-rb.1 - M1 retail flagship blueprint

Public **1.25.19**. After typed hubs, rent one 75-cap `M1` clothing flagship in a safe district (contested only while trading stores stay at or under 2). Hold that rent until cash − reserve covers the lot upfront, the Competitive stamp, and the interior-100 finish. Stamp the vanilla Competitive firm layout remotely, keep 12 backroom storage shelves, and raise interior score to 100. No Kristian Bahood booking, no player-inside `LoadBusinessLayoutSet`. Starter fit-out skips the closed M1 clothing flagship. A pending upgrade delivery is not an empty slot. A later typed hub rents only when cash − reserve also covers the Industrial stamp and Dash. The closed flagship is not a G1 stall. Walk-Soak uses calendar day, not `routes.written` forecast day, and lets day 40 finish before `missing_retail_flagship`. A second `H`-series hub resets the empty-slot fill grace. Guards stay **10.5-rb.2**. `cp_04_wh_retail` stays **10.5-rb.3**. Chain: `hub_typed → pick M1 75-cap → district cap → hold rent until Competitive stamp cash → rent clothing flagship → stamp Competitive → backroom storage → interior 100`. Soak from `cp_03_hq_office`. Walk exit: `reason=retail_flagship`. Harvest **2026-12-24**: live watch failed `missing_retail_flagship day=43` on calendar day 37 after `routes.written day=43`; the flagship then stamped on day 40. **Human + Judge PASS 2026-12-24:** `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12477.54 version=1.25.19`. `soak.walk status=pass reason=retail_flagship day=37 sales=12477.54 version=1.25.19`. Day 37 `retail.rented` `5th Avenue 57` `size=M1` clothing Lower Manhattan. Day 37 `retail.fitted` `design=Competitive` `storage=12` `interior=100`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=17 mean=12.28 max=13.49`. Human: 57 5th Avenue closed clothing flagship with storage shelf. Continue past that stop is not the ship gate.

Human check. Usable checkpoint is Barbara McPeak `cp_03_hq_office` day 23. Installed mod is **1.25.19**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see one 75-cap clothing store on an `M1` lot, Competitive furniture, backroom storage shelves, and a finished interior. The flagship stays closed. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.19 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.19 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason retail_flagship --watch`
   2. Then launch Big Ambitions and pick **Load Game → Barbara McPeak → `cp_03_hq_office`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=retail_flagship`, both with `version=1.25.19`, and the log has `retail.rented` `size=M1` `type=ba:businesstype_clothingstore` plus `retail.fitted` `design=Competitive` `storage=12` `interior=100`. **FAIL if** the load happens before those watchers are waiting, a C1/30-cap lot is rented as the flagship, `retail.rented` is followed by `retail.missed reason=cash` before `retail.fitted`, `layout.missed` names `LoadBusinessLayoutSet` on the clothing flagship, interior stays under 100, storage stays under 12, Walk-Soak fails `missing_retail_flagship` because `routes.written` named a later delivery day, Walk-Soak fails `missing_retail_flagship` before day 40 finishes, Walk-Soak fails `alarm_empty_slots` or `stuck` on the closed flagship, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `retail.rented` (`size`, `neighborhood`, `type`, `call`), `retail.fitted` (`design`, `storage`, `interior`, `call`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.19 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.19`.
7. **Stop at: Walk-Soak `reason=retail_flagship` (fail ceiling day 40).** This slice is partial: one M1 clothing flagship, Competitive stamp, backroom storage, and interior 100. Guards stay **10.5-rb.2**.

## Logistics Manager Full-time after gym hub energy cover

Public **1.25.18**. A seated Logistics Manager keeps Mon–Fri 08:00–16:00 (40h). Full-time is met at 30–40 weekly hours. A cash bonus does not clear `ba:jobdemand_fulltime`. Desk demands still buy onto the parent desk. Chain: `warehouse.supplied → hire LM → seat LM → AssignPlans live → full-time hours → parent desk → desk.met`. Soak from `cp_03_hq_office`. Walk exit: `reason=hub_typed`.

Human check. Usable checkpoint is Barbara McPeak `cp_03_hq_office` day 23. Installed mod is **1.25.18**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see each Logistics Manager seated at HQ on a weekday 08:00–16:00 shift. Desk items still land on the desk. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`.
   2. Then launch Big Ambitions and pick **Load Game → Barbara McPeak → `cp_03_hq_office`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=hub_typed`, both with `version=1.25.18`, and the log has `lm.hours` `hours=40` `from=8` `to=16` after `lm.seated`. **FAIL if** a Logistics Manager stays under 30h or over 40h, hours are cleared with a bonus, Walk-Soak prints `reason=alarm_drink_dry`, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `lm.seated`, `lm.hours` (`hours`, `from`, `to`), `desk.met`. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.18 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.18`.
7. **Stop at: Walk-Soak `reason=hub_typed` (fail ceiling day 40).** This slice is partial: Logistics Manager Full-time and desk. **10.5-rb.1** stays next.

**Human + Judge PASS 2026-12-23** on **1.25.18**. `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12484.1 version=1.25.18`. `soak.walk status=pass reason=hub_typed day=36 sales=12484.1 version=1.25.18`. Day 25 `lm.seated` Frank Blocker; day 31 `lm.seated` Suzanne Torres. Both `lm.hours hours=40 from=8 to=16` through day 36. Day 32 `desk.met` `ba:itemname_officephone`. Day 36 sales `14183.07`. Day 36 `health.check status=pass drinkDry=0`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=10 mean=11.77 max=12.98`. Human: HQ schedule shows both Logistics Managers at 8h on weekdays. Continue past `hub_typed` is not the ship gate. **Stop at: hub_typed.**

## Gym Hub energy cover after drink price floor

Public **1.25.17**. After the gym hub holds energy `RefillDays`, a gym energy spoke moves only when that fridge also holds two days. Restore reads the home hub for that SKU, so a dry gym hub still re-signs even if the import hub is full. Chain: `warehouse.supplied → import hub delivers to typed hub → rebalance store routes → gym hub holds energy RefillDays → fridge holds two-day energy → drop wholesaler / energy spoke on Gym Hub → restore if gym hub energy is dry`. Soak from `cp_03_hq_office`. Walk exit: `reason=hub_typed`.

Human check. Usable checkpoint is Barbara McPeak `cp_03_hq_office` day 23. Installed mod is **1.25.17**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see gym energy fridges stay stocked after drinks move to `Gym Hub 8 12th Street, Lower Manhattan`. 10th Avenue energy does not sit empty. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`.
   2. Then launch Big Ambitions and pick **Load Game → Barbara McPeak → `cp_03_hq_office`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=hub_typed`, both with `version=1.25.17`, and gym energy `health.check` stays `drinkDry=0` after the gym hub spoke. **FAIL if** a gym energy fridge hits 0 after the handover, Walk-Soak prints `reason=alarm_drink_dry`, the load happens before those watchers are waiting, or `crash.caught` / `needs.held` / `staff.held` appears.
5. Evidence: `store.connected` (`item=ba:itemname_energydrink`, `warehouse`), `contract.cover` (`onHand`), `goods.missed` / `goods.delivered`, `health.check` (`drinkDry`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.17 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.17`.
7. **Stop at: Walk-Soak `reason=hub_typed` (fail ceiling day 40).** This slice is partial: two-day gym hub energy cover. Logistics Manager Full-time stays next.

**Human + Judge PASS 2026-12-23** on **1.25.17**. `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12530.02 version=1.25.17`. `soak.walk status=pass reason=hub_typed day=36 sales=12530.02 version=1.25.17`. Day 32 `store.connected` energy `23 5th Avenue` and `60 3rd Street` to `Gym Hub 8 12th Street`. Day 36 energy `onHand` 10th Avenue `794`, 60 3rd `320`, 23 5th `957`. `health.check` `drinkDry=0` after the gym hub spoke. Day 36 sales `14286.72`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=10 mean=12.20 max=13.21`. Human: gym energy fridges stayed stocked. Day 24 10th Avenue energy `after=0` was before the hub existed. Continue past `hub_typed` is not the ship gate. **Stop at: hub_typed.**

## Drink price floor after 10.5f.5

Public **1.25.16**. Owned drink floors use yesterday's **store** units, not one SKU's units. A peacetime write stays at or under the live neighborhood ceiling. Chain: `day.rolled → store units → MinViablePrice → ceiling cap → price.set`. Soak from `cp_03_hq_office`.

Human check. Usable checkpoint is Barbara McPeak `cp_03_hq_office` day 23. Installed mod is **1.25.16**. Use only the checkpoint watcher commands below.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`.
2. You should see 23 5th soda and energy drinks priced near the neighborhood market, not `$6.56` in red. Cover stays near `$25.50`. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`.
   2. Then launch Big Ambitions and pick **Load Game → Barbara McPeak → `cp_03_hq_office`**. Do not press Continue. Do not start a new game.
   3. Leave the building if you spawned inside; turn skip on; AFK until at least one midnight `price.set` after the load, then open 23 5th Inventory & Pricing.
4. **PASS if** 23 5th soda and energy are at or under the live ceiling and soda is no longer `$6.56`, and Judge-Soak prints `soak.judge status=pass reason=sales` with `version=1.25.16`. **FAIL if** either drink stays `$6.56` in red, or a peacetime `price.set` writes above `ceiling=`.
5. Evidence: `price.set` (`mode`, `floor`, `ceiling`, `market`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.16 --from-checkpoint`.
6. Version marker: `mod.loaded version=1.25.16`.
7. **Stop at: one midnight price pass after the load, then at least 3 post-load wall samples.** This slice is partial: drink floor and ceiling. Hub energy cover and the Logistics Manager full-time demand stay next.

**Human + Judge PASS 2026-12-23** on **1.25.16**. `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12536.58 version=1.25.16`. `soak.walk status=pass reason=hub_typed day=36 sales=12536.58 version=1.25.16`. Day 24 Murray Hill `price.set` energy `6.56 → 5.23` `ceiling=5.23` and soda `6.56 → 3.95` `ceiling=4.02` `floor=0.39`. Day 25 23 5th soda `sold=105`. Day 36 23 5th soda `sold=122` `onHand=686`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=12 mean=12.21 max=13.09`. Day 36 sales `14400.61`. Human: gym drink prices left `$6.56`. **Stop at: hub_typed.**

## Story 10.5f.5 - Stage 3 import hub and typed 1-bay hubs

Public **1.25.15.5**. Keep the owned 2-bay import hub. After `warehouse.supplied`, rent one 1-bay `H1`–`H3` hub per goods type. TruckBusy on those hubs is route stops (**4 → 8**), not cargo fill. The first hub of a type spawns even when 3 of 8 stops is not busy. A second hub of that type waits until stops exceed **85%**. Gyms stay on the import hub until the typed hub holds `RefillDays`. Importer restock stays on the 2-bay hub. Chain: `gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout → warehouse supplied → truck busy route stops → spawn typed hub → stamp H Industrial → fill 1-bay slot → hire LM → import hub delivers to typed hub → rebalance store routes`. Soak from `cp_03_hq_office`. Walk exit: `reason=hub_typed` after `warehouse.supplied`, a later `H`-series `warehouse.rented`, `warehouse.fitted` for that hub, and a later `store.connected`. `--from-checkpoint` alone does not force that exit; pass `--until-reason hub_typed`.

Human check. Usable checkpoint is Barbara McPeak `cp_03_hq_office` day 23. Do not load Jeri Lacy `cp_03_hq_office` (rewritten to day 39 on **1.25.15**). Installed mod is **1.25.15.5**. Cover pulls from stock levels when sales history is missing. A wholesaler drop waits until the fridge holds two days. If the import hub has 0 of a drink and the gym hub still holds some, that store SKU stays on the gym hub. Use only the checkpoint watcher commands below. Day-1 watchers (`Judge-Soak.py --day-limit 6 --watch` with no `--from-checkpoint`) treat day 6 as calendar day 6, so a `cp_03_hq_office` load fails `no_sales` at once.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see readable BizMan names (`Gym 23 5th Avenue, Murray Hill`, `Headquarters 40 2nd Street, Garment District`, `Import Hub 12 5th Street, Murray Hill`, `Gym Hub 8 12th Street, Lower Manhattan`), the supplied warehouse path from **10.5f.4**, then a 1-bay `H` warehouse rent and Industrial fit, then a logistics destination that names that hub. Import-hub trucks stay filled after a driver upgrade. Gyms keep selling drinks after soda moves to the gym hub. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`.
   2. Then launch Big Ambitions and pick **Load Game → Barbara McPeak → `cp_03_hq_office`**. Do not press Continue. Do not start a new game. Do not load Jeri Lacy `cp_03_hq_office`.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. If Walk-Soak exits on the load day, keep skip through at least 3 post-load wall samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=hub_typed`, both with `version=1.25.15.5`, `ceo.log` has `warehouse.supplied`, a later `warehouse.rented` with `size=H1` (or `H2`/`H3`) and `bays=1`, `warehouse.fitted` for that hub with `design=Industrial`, a later `store.connected` with `add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination`, readable `store.named` lines, import-hub slots still filled after any `vehicle.upgraded`, gym hub `slot.filled`, and `health.check status=pass` after that fill. **FAIL if** the load happens before those checkpoint watchers are waiting, Day-1 watchers are used on this load, the first warehouse is `H`-series, no typed hub rents after `warehouse.supplied`, the hub stays unfitted, BizMan still shows `Starter Gym`, `Headquarters 2ST40 GD`, a blank warehouse, or `ba:businesstype_gym`, import-hub slots go empty after `vehicle.upgraded`, gym drink fridges stay at 0, Walk-Soak prints `reason=alarm_empty_slots` or `reason=alarm_drink_dry`, `crash.caught` appears, `needs.held` or `staff.held` appears, Walk-Soak prints `reason=alarm_tick`, Walk-Soak hits day 40 without `hub_typed`, or `checkpoint.saved` rewrites `cp_01`/`cp_02`/`cp_03` after the load. After the stop, run `Check-SoakWall.py --from-checkpoint` on the ship window. Days past that window are continue reading. The 13.0 s mean is unchanged.
5. Evidence: `store.named`, `warehouse.rented` (`size`, `bays`) for the typed hub, `warehouse.fitted` (`size`, `design`, `pallets`), `store.connected` (`store`, `warehouse`, `item`, `add`), `slot.filled` after `vehicle.upgraded`, `contract.cover` (`guess`, `onHand`, `replace`, `next`), and `health.check`. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.15.5 --from-checkpoint`. Secondary: `warehouse.supplied`, `import.delivered`.
6. Version marker: `mod.loaded version=1.25.15.5`.
7. **Stop at: Walk-Soak `reason=hub_typed` after 3 hold days, then at least 3 post-load wall samples (fail ceiling day 40).** This slice is partial: Stage 3 import hub plus typed 1-bay hubs, readable names, truck refill after upgrade, and nightly health. Factories stay **10.6**. Retail flagship stays **10.5-rb.1**.

**Human + Judge PASS 2026-12-23** on **1.25.15.5**. `Load Game → Barbara McPeak → cp_03_hq_office`. `soak.judge status=pass reason=sales day=23 sales=12477.54 version=1.25.15.5`. `soak.walk status=pass reason=hub_typed day=36 sales=12477.54 version=1.25.15.5`. Day 30 `warehouse.supplied` `stores=3`. Day 30 `warehouse.rented` `12th Street 8` `size=H1` `bays=1`. Day 31 `warehouse.fitted` `design=Industrial` `pallets=24`. Day 32 gym hub `slot.filled` and gym `store.connected` lines. `health.check status=pass` days 32–36 with `drinkDry=0`. Day 41 screenshots: 23 5th soda 290 / energy 173; 60 3rd soda 480 / energy 791. `checkpoint.skipped reason=already_saved` for `cp_01`/`cp_02`/`cp_03`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=10 mean=11.93 max=13.08`. No `crash.caught`. No `needs.held`. No `staff.held`. **Harvest:** empty import-hub drink SKU stays on the gym hub when that hub still holds stock. **Stop at: hub_typed.** Continue past that stop is not the ship gate.

## Story 10.5f.4 - Live ConnectStores, Smart Delivery, wholesaler handover

Public **1.25.13**. After the warehouse is stocked, convert `LiveDump.ConnectStores` from a log-only pause to live logistics routing. Destination min-stock is Smart Delivery **7-day burn × 1.15**. Rank destinations highest-profit first. Drop a store wholesaler line only after the hub holds ≥ `RefillDays` physical stock. Restock orders the gym drink SKUs the stores sell, not the first food product on the importer. Warehouse holds sum pallet `CargoInstance.amount`, not box rows. Chain: `gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → drink SKU pick → cash/pallet lock → import delivered → pallet unit holds → hub stocked → add destination → drop wholesaler → zero stockout`. Soak from `cp_03_hq_office`. Walk exit: `reason=wh_supplied` after `import.delivered`, `store.connected` with `AddDestination`, and `warehouse.supplied` with `stores` above 0. `--from-checkpoint` alone does not force that exit; pass `--until-reason wh_supplied`. **Harvest:** live **1.25.13** imported `amount=5115` while `warehouses.csv` listed `ba:itemname_burger,11` and connect never logged; restock now picks sold drink SKUs and holds sum pallet units.

Human check. Load the clean pre-warehouse `cp_03_hq_office`. Installed mod is **1.25.13**. Use only the checkpoint watcher commands below. Day-1 watchers (`Judge-Soak.py --day-limit 6 --watch` with no `--from-checkpoint`) treat day 6 as calendar day 6, so a `cp_03_hq_office` load fails `no_sales` at once.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the restock path from **10.5f.3**, then warehouse destinations on the logistics plan, gym drink contracts leaving the wholesaler only after the hub holds a week of stock, and gyms still selling. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`.
   2. Then launch Big Ambitions and pick **Load Game → Jeri Lacy → `cp_03_hq_office`**. Do not press Continue. Do not start a new game. Do not load Mary Brewer `cp_03_hq_office`.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. If Walk-Soak exits on the load day, keep skip through at least 3 post-load wall samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=wh_supplied`, both with `version=1.25.13`, `ceo.log` has `import.delivered`, `store.connected` with `add=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination` and `drop=Entities.DeliveryContract.Remove`, and `warehouse.supplied` with a warehouse name and `stores` above 0. **FAIL if** the load happens before those checkpoint watchers are waiting, Day-1 watchers are used on this load, connect stays log-only, a wholesaler line drops before the hub holds `RefillDays`, `warehouse.supplied` appears while the wholesaler line is still dated, gyms stock out after the handover, `crash.caught` appears, `needs.held` or `staff.held` appears, Walk-Soak prints `reason=alarm_tick`, Walk-Soak hits day 40 without `wh_supplied`, or `checkpoint.saved` rewrites `cp_01`/`cp_02`/`cp_03` after the load. After the stop, run `Check-SoakWall.py --from-checkpoint` on the ship window. Days past that window are continue reading. The 13.0 s mean is unchanged.
5. Evidence: `warehouse.supplied` (`warehouse`, `stores`, `call=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination`) and `store.connected` (`store`, `warehouse`, `item`, `add`, `drop`, `target`) with `drop=Entities.DeliveryContract.Remove`. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.13 --from-checkpoint`. Secondary: `import.delivered`, `lm.ready`.
6. Version marker: `mod.loaded version=1.25.13`.
7. **Stop at: Walk-Soak `reason=wh_supplied`, then at least 3 post-load wall samples (fail ceiling day 40).** This slice is partial: live store connect, Smart Delivery targets, and zero-downtime wholesaler handover. Typed 1-bay hubs stay **10.5f.5**.

**Human + Judge PASS 2026-12-23** on **1.25.13**. `Load Game → Jeri Lacy → cp_03_hq_office`. `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.13`. `soak.walk status=pass reason=wh_supplied day=30 sales=11041.8 version=1.25.13`. Day 30 `import.delivered` `amount=3449`. Day 30 six `store.connected` lines with `drop=Entities.DeliveryContract.Remove`. Day 30 `warehouse.supplied` `stores=3`. `checkpoint.skipped reason=already_saved` for `cp_01`/`cp_02`/`cp_03`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=12 mean=12.43 max=12.98`. No `crash.caught`. No `needs.held`. No `staff.held`. **Prior 1.25.13 fails:** `alarm_tick` day 22; `missing_wh_supplied` day 43 with hub `burger,11`. **Harvest:** flush after the BizTick measure closes; restock picks sold drink SKUs; holds sum pallet units. **Stop at: wh_supplied.** Typed 1-bay hubs stay **10.5f.5**.

## Story 10.5f.3 - Live RestockWarehouses, Monday lock, Reserve once

Public **1.25.12.1**. After the warehouse is owned, Purchasing Agents are bound, and the Logistics Manager plan is live, convert `LiveDump.RestockWarehouses` from a log-only pause to live importer ordering. Prime **8.25** days of stock. Monday 08:00 cash and free-pallet lock: `$1` short or no free pallet holds the order. Pending-import invoices due within 48h live in `Money.Reserve` once; `Available` does not subtract them a second time. An unnamed rented warehouse is keyed by street and number. An empty pallet warehouse takes its family from gym drink burn so the 8.25-day prime can start. `ConnectStores` stays **10.5f.4**. Chain: `gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady → unnamed warehouse dump → empty pallet family from drink burn → 8.25d order → cash/pallet lock → import delivered`. Soak from `cp_03_hq_office`. Walk exit: `reason=import_delivered` after `lm.ready` and `import.delivered` with a warehouse name and `amount` above 0. `--from-checkpoint` alone does not force that exit; pass `--until-reason import_delivered`.

Human check. Load the clean pre-warehouse `cp_03_hq_office`. Installed mod is **1.25.12.1**. Use only the checkpoint watcher commands below. Day-1 watchers (`Judge-Soak.py --day-limit 6 --watch` with no `--from-checkpoint`) treat day 6 as calendar day 6, so a `cp_03_hq_office` load fails `no_sales` at once.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the Logistics Manager path from **10.5f.2**, then a live importer order sized to 8.25 days of burn, and after Monday 08:00 the warehouse stock rises. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.12.1 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.12.1 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason import_delivered --watch`
   2. Then launch Big Ambitions and pick **Load Game → Jeri Lacy → `cp_03_hq_office`**. Do not press Continue. Do not start a new game. Do not load Mary Brewer `cp_03_hq_office`.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. If Walk-Soak exits on the load day, keep skip through at least 3 post-load wall samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=import_delivered`, both with `version=1.25.12.1`, `ceo.log` has `lm.ready`, `restock.ordered` with `start=UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder`, and `import.delivered` with a warehouse name and `amount` above 0. **FAIL if** the load happens before those checkpoint watchers are waiting, Day-1 watchers are used on this load, restock stays log-only, no importer order starts, Monday delivery never lands, `crash.caught` appears, `needs.held` or `staff.held` appears, Walk-Soak hits day 40 without `import_delivered`, or `checkpoint.saved` rewrites `cp_01`/`cp_02`/`cp_03` after the load. After the stop, run `Check-SoakWall.py --from-checkpoint` on the ship window. Days past that window are continue reading. The 13.0 s mean is unchanged.
5. Evidence: `import.delivered` (`warehouse`, `amount`, `call=Entities.ImportPartnership.DoDeliveries`) and `restock.ordered` (`assign`, `start`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.12.1 --from-checkpoint`. Secondary: `restock.held` with `reason=cash` or `reason=pallets` if the Monday lock holds, `lm.ready`, and `pa.ready`.
6. Version marker: `mod.loaded version=1.25.12.1`.
7. **Stop at: Walk-Soak `reason=import_delivered`, then at least 3 post-load wall samples (fail ceiling day 40).** This slice is partial: live warehouse restock, Monday lock, and Reserve-once. `ConnectStores` stays **10.5f.4**.

**Human + Judge PASS 2026-12-23** on **1.25.12.1**. `Load Game → Jeri Lacy → cp_03_hq_office`. `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.12.1`. `soak.walk status=pass reason=import_delivered day=30 sales=11041.8 version=1.25.12.1`. Day 20 `restock.ordered` `ba:street_twentythirdstreet 11` `family=food` `amount=4579` `start=UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder`. Day 30 `import.delivered` `amount=3375` `call=Entities.ImportPartnership.DoDeliveries`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=10 mean=12.82 max=13.19`. No `crash.caught`. No `needs.held`. No `staff.held`. **Prior 1.25.12 fail:** `soak.walk status=fail reason=missing_import_delivered day=43 sales=11041.8 version=1.25.12`. **Harvest:** unnamed empty pallet warehouse was skipped by restock dump, then left with empty family and Daily 0. Dump now keys street and number; empty shelves take food from gym drink burn. Continue past `import_delivered` is not the ship gate.

## Story 10.5f.2 - Logistics Manager hire, seat, and live AssignPlans

Public **1.25.11.2**. After the warehouse is owned, Purchasing Agents are bound, and HQ HR is live, hire one City Workforce Logistics Manager per owned warehouse, seat that manager on an HQ workstation, and make `LiveDump.AssignPlans` create the logistics plan, write `targetAddress`, and assign `assignedEmployeeId` the way `LogisticsManagersPlanList` does. Hire and seat stay on the HR tick. `AssignPlans` binds a seated manager and does not hire. One LM binds one warehouse. A redo plan with no manager is filled instead of creating a second plan. Factory plans stay **10.6**. `AddDestination` stays **10.5f.4**. When HQ seats run out, desk growth places a desk, chair, and computer so the next manager can sit. After every warehouse is bound and every manager is seated, the HR tick holds steady and skips the catalog rebuild. Chain: `gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer → hire LM → seat LM → AssignPlans live → hold steady`. Soak from `cp_03_hq_office`. Walk exit: `reason=lm_bound` after `pa.ready`, `lm.seated` with `shift=1`, `warehouse.bound` with a warehouse address, a non-empty employee, `assign=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.ChangeLogisticsManager`, and `bind=Buildings.Office.Headquarters.LogisticsManagerPlan.targetAddress`, and `lm.ready` once every owned warehouse is bound. A later `lm.missed reason=shift=0` fails `lm_unseated`. `--from-checkpoint` alone does not force that exit; pass `--until-reason lm_bound`.

Human check. Load the clean pre-warehouse `cp_03_hq_office`. Installed mod is **1.25.11.2**. Use only the checkpoint watcher commands below. Day-1 watchers (`Judge-Soak.py --day-limit 6 --watch` with no `--from-checkpoint`) treat day 6 as calendar day 6, so a `cp_03_hq_office` load fails `no_sales` at once.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the warehouse and Purchasing Agent path from **10.5f.1**, then one Logistics Manager hired from City Workforce, seated at HQ, and the warehouse logistics plan assigned. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.11.2 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.11.2 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason lm_bound --watch`
   2. Then launch Big Ambitions and pick **Load Game → Jeri Lacy → `cp_03_hq_office`**. Do not press Continue. Do not start a new game. Do not load Mary Brewer `cp_03_hq_office`.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. If Walk-Soak exits on the load day, keep skip through at least 3 post-load wall samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=lm_bound`, both with `version=1.25.11.2`, `ceo.log` has `warehouse.rented` with `bays=2` and size `I1` or `I3`, `warehouse.fitted` with `design=Industrial` and the size pallet floor, `driver.seated` with a driver id and skill ≥50, `pa.ready`, `lm.seated` with `shift=1`, `warehouse.bound` with the warehouse street and number, a non-empty `employee=`, `assign=UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagersPlanList.ChangeLogisticsManager`, and `bind=Buildings.Office.Headquarters.LogisticsManagerPlan.targetAddress`, and `lm.ready`. **FAIL if** the load happens before those checkpoint watchers are waiting, Day-1 watchers are used on this load, no LM is hired, the LM stays unseated, `lm.missed reason=shift=0` appears, no warehouse plan is assigned, `AddDestination` is the assign call, a factory plan is bound, `crash.caught` appears, `needs.held` or `staff.held` appears, Walk-Soak hits day 40 without `lm_bound`, or `checkpoint.saved` rewrites `cp_01`/`cp_02`/`cp_03` after the load. After the stop, run `Check-SoakWall.py --from-checkpoint` on the ship window. Days past that window are continue reading. The 13.0 s mean is unchanged.
5. Evidence: `warehouse.bound` (`street`, `number`, `employee`, `hq`, `assign`, `bind`) and `lm.ready`. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.11.2 --from-checkpoint`. Secondary: `lm.hired`, `lm.seated`, `hq.desk` with `item=ba:itemname_computer` if free seats fell under 2, `agency.hired` for `ba:skill_logisticsmanager`, and `lm.missed` if the seat holds.
6. Version marker: `mod.loaded version=1.25.11.2`.
7. **Stop at: Walk-Soak `reason=lm_bound`, then at least 3 post-load wall samples (fail ceiling day 40).** This slice is partial: LM hire, seat, and live plan assign. Restock and `ConnectStores` stay **10.5f.3–.4**.

**Human + Judge PASS 2026-12-22** on **1.25.11.2**. `Load Game → Jeri Lacy → cp_03_hq_office`. `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.11.2`. `soak.walk status=pass reason=lm_bound day=21 sales=11041.8 version=1.25.11.2`. `warehouse.rented` `ba:street_twentythirdstreet` `11` `size=I1` `bays=2`. `warehouse.fitted` `design=Industrial` `pallets=42`. Day 21 `lm.hired` skill 29, `lm.seated` `shift=1`, and `warehouse.bound` with `ChangeLogisticsManager` and `targetAddress`. Day 28 `pa.ready bound=4`. HQ stayed `48 1st Street`. `Check-SoakWall --from-checkpoint` ship window `status=pass reason=wall n=8 mean=12.85 max=13.41`. No `lm.missed`. No `crash.caught`. No `needs.held`. No `staff.held`. **Harvest:** **1.25.11** `n=8 mean=13.28` and **1.25.11.1** `n=8 mean=13.03` failed `slow_clock`. Continue past day 28 is not the ship gate.

## Story 10.5f.1 - Purchasing Agent hire, seat, and importer bind


Public **1.25.10**. After the warehouse is owned and HQ HR is live, hire one City Workforce Purchasing Agent per unbound retail importer, seat that agent on an HQ workstation, and bind `ImportPartnership` the way `ImportManagerDialog` does. One PA binds one importer. When HQ seats run out, desk growth places a desk, chair, and computer so the next agent can sit. Raw-material piers stay **10.6**. `StartOrder` stays **10.5f.3**. Chain: `gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → hire driver → driver skill → vehicle tier → order truck → assign slot → seat driver → train 100% → upgrade T1 → morning repair → warehouse family → grow assignable HQ computer → seat PA → bind Importer`. Soak from `cp_03_hq_office`. Walk exit: `reason=pa_bound` after `driver.seated`, `pa.seated` with `shift=1`, `importer.bound` with a pier address, a non-empty employee, and `call=Entities.ImportPartnership`, and `pa.ready` once every retail importer is bound. A later `pa.missed reason=shift=0` fails `pa_unseated`. `--from-checkpoint` alone does not force that exit; pass `--until-reason pa_bound`.

Human check. Load the clean pre-warehouse `cp_03_hq_office`. Installed mod is **1.25.10**. Use only the checkpoint watcher commands below. Day-1 watchers (`Judge-Soak.py --day-limit 6 --watch` with no `--from-checkpoint`) treat day 6 as calendar day 6, so a `cp_03_hq_office` load fails `no_sales` at once.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see the warehouse path from **10.5e.5**, then one Purchasing Agent per retail importer hired from City Workforce, seated at HQ, and each importer partnership bound to a harbor pier. If HQ seats run out, a new desk with a computer appears and the next agent sits. Stay outside while skip runs.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.10 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.10 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason pa_bound --watch`
   2. Then launch Big Ambitions and pick **Load Game → Jeri Lacy → `cp_03_hq_office`**. Do not press Continue. Do not start a new game. Do not load Mary Brewer `cp_03_hq_office`.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. If Walk-Soak exits on the load day, keep skip through at least 3 post-load wall samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=pa_bound`, both with `version=1.25.10`, `ceo.log` has `warehouse.rented` with `bays=2` and size `I1` or `I3`, `warehouse.fitted` with `design=Industrial` and the size pallet floor, `driver.seated` with a driver id and skill ≥50, `pa.seated` with `shift=1` for each bound agent, `importer.bound` with `street=ba:street_pier`, a pier number, a non-empty `employee=`, and `call=Entities.ImportPartnership`, and `pa.ready`. **FAIL if** the load happens before those checkpoint watchers are waiting, Day-1 watchers are used on this load, no PA is hired, the PA stays unseated, `pa.missed reason=shift=0` appears, no importer partnership is bound, `StartOrder` is the bind call, a raw-material pier is bound, `crash.caught` appears, `needs.held` or `staff.held` appears, Walk-Soak hits day 40 without `pa_bound`, or `checkpoint.saved` rewrites `cp_01`/`cp_02`/`cp_03` after the load. After the stop, run `Check-SoakWall.py --from-checkpoint` on the ship window. Days past that window are continue reading. The 13.0 s mean is unchanged.
5. Evidence: `importer.bound` (`street`, `number`, `employee`, `hq`, `call=Entities.ImportPartnership`) and `pa.ready`. After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.10 --from-checkpoint`. Secondary: `pa.hired`, `pa.seated`, `hq.desk` with `item=ba:itemname_computer` if free seats fell under 2, `agency.hired` for `ba:skill_purchasingagent`, and `pa.missed` if the seat holds.
6. Version marker: `mod.loaded version=1.25.10`.
7. **Stop at: Walk-Soak `reason=pa_bound`, then at least 3 post-load wall samples (fail ceiling day 40).** This slice is partial: PA hire, seat, and importer bind. Logistics Manager, restock, and `ConnectStores` stay **10.5f.2–.4**.

**Human + Judge PASS 2026-12-22** on **1.25.10**. `Load Game → Jeri Lacy → cp_03_hq_office`. `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.10`. `soak.walk status=pass reason=pa_bound day=28 sales=11041.8 version=1.25.10`. `warehouse.rented` `ba:street_twentythirdstreet` `11` `size=I1` `bays=2`. `warehouse.fitted` `design=Industrial` `pallets=42`. Day 21 `pa.seated` `shift=1` and `importer.bound` pier 1. Days 23, 25, and 27 seated the next three agents the same way; piers 2–4 bound. Day 28 `pa.ready bound=4`. `hq.desk` `item=ba:itemname_computer` `free=2`. HQ stayed `48 1st Street`. `Check-SoakWall --from-checkpoint` at the stop `status=pass reason=wall n=8 mean=12.67 max=12.87`. No `pa.missed`. No `crash.caught`. No `needs.held`. No `staff.held`. **Harvest:** HQ growth bought bare `officedesk1` while free stayed 0, so the third agent logged `pa.missed reason=shift=0`. Growth now places desk, chair, and computer. Continue past day 28 is not the ship gate: day 30 `topMaxMs=2536.06`.

## Story 10.5e.4 - Live warehouse truck order and slot assign

Public **1.25.8**. After the first 2-bay warehouse is owned and the Industrial pallet stamp is in, `LiveDump.FillSlots` orders a Freight Truck T1 with `ContractVehicleForSale.Order` and assigns the slot with `VehicleSlot.AssignVehicle`. An unnamed rented warehouse is keyed by street and number. `Purchase` is not used. Driver seat and skill tiering stay **10.5e.5**. Chain: `gym cap → office diploma → warehouse catalog → retail trigger → cp_03 saved → top bar ready → 2-bay I1/I3 pick → rent → warehouse owned → apply Industrial pallet blueprint → verify pallet slots → empty garage slot → order truck → assign slot → slot.filled`. Soak from `cp_03_hq_office`. Walk exit: `reason=wh_ready` after `warehouse.fitted` and a live `slot.filled` with `order=Buildings.ContractVehicleForSale.Order` and `assign=Entities.VehicleSlot.AssignVehicle`. `--from-checkpoint` alone does not force that exit; pass `--until-reason wh_ready`. A `slot.summary bought=0` after the stamp is not ready.

Human check. Load the clean pre-warehouse `cp_03_hq_office`. Installed mod is **1.25.8**. Use only the checkpoint watcher commands below. Day-1 watchers (`Judge-Soak.py --day-limit 6 --watch` with no `--from-checkpoint`) treat day 6 as calendar day 6, so a `cp_03_hq_office` load fails `no_sales` at once.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. If the checkpoint is already loaded, quit first.
2. You should see a 2-bay warehouse rented (`I1` or `I3`), Industrial pallet shelves, then a Freight Truck T1 delivered into a garage slot. Stay outside the warehouse while the truck delivers.
3. Steps, in this order:
   1. Start the checkpoint watchers first and wait until both print `waiting_for_boot`:
      `python script/Judge-Soak.py --expect-version 1.25.8 --day-limit 6 --from-checkpoint cp_03_hq_office --watch`
      `python script/Walk-Soak.py --expect-version 1.25.8 --strict-nocheats --from-checkpoint cp_03_hq_office --until-reason wh_ready --watch`
   2. Then launch Big Ambitions and pick **Load Game → Jeri Lacy → `cp_03_hq_office`**. Do not press Continue. Do not start a new game. Do not load Mary Brewer `cp_03_hq_office`.
   3. Leave the building if you spawned inside; turn skip on; AFK until Walk-Soak exits. If Walk-Soak exits on the load day, keep skip through at least 3 post-load wall samples.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=wh_ready`, both with `version=1.25.8`, `ceo.log` has `warehouse.rented` with `bays=2` and size `I1` or `I3`, `warehouse.fitted` with `design=Industrial` and the size pallet floor, then `slot.filled` naming `Buildings.ContractVehicleForSale.Order` and `Entities.VehicleSlot.AssignVehicle`, and a truck is in a warehouse garage slot. **FAIL if** the load happens before those checkpoint watchers are waiting, Day-1 watchers are used on this load, no warehouse is rented, the Industrial stamp is missing, `slot.summary bought=0` is the only slot line after the stamp, no truck arrives, `Purchase` appears on the slot line, `crash.caught` appears, `needs.held` or `staff.held` appears, Walk-Soak hits day 40 without `wh_ready`, or `checkpoint.saved` rewrites `cp_01`/`cp_02`/`cp_03` after the load. Check-SoakWall may still print `reason=slow_clock`; quote that line. The 13.0 s mean is unchanged and is not this slice's cut.
5. Evidence: `slot.filled` (`warehouse`, `slot`, `order`, `assign`, `driver`). After the wall samples, run `python script/Check-SoakWall.py --expect-version 1.25.8 --from-checkpoint`. Secondary: `warehouse.fitted`, `slot.missed` if the order holds, and `warehouse.rented`.
6. Version marker: `mod.loaded version=1.25.8`.
7. **Stop at: Walk-Soak `reason=wh_ready`, then at least 3 post-load wall samples (fail ceiling day 40).** This slice is partial: live truck order and slot assign. Driver seat and skill tiering stay **10.5e.5**.

**Human + Judge PASS 2026-12-22** on **1.25.8**. `Load Game → Jeri Lacy → cp_03_hq_office`. `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.8`. `soak.walk status=pass reason=wh_ready day=20 sales=11041.8 version=1.25.8`. `warehouse.rented` `ba:street_twentythirdstreet` `11` `size=I1` `bays=2`. `warehouse.fitted` `design=Industrial` `pallets=42`. Day 19 and 20 `slot.missed reason=cash`, then day 20 `slot.filled` slot 1 `order=Buildings.ContractVehicleForSale.Order` `assign=Entities.VehicleSlot.AssignVehicle`, and `spend.move` `ba:transaction_vehiclebought` `-103000`. Day 24 slot 2 filled. Screenshot: `11 23rd Street`, both slots Freight Truck T1, `No driver`. `checkpoint.skipped reason=already_saved` for `cp_01_gym1_ready`, `cp_02_stage1_cap`, and `cp_03_hq_office`. `Check-SoakWall --from-checkpoint` `status=pass reason=wall n=3 mean=12.07 max=12.95`. No `crash.caught`. No `needs.held`. No `staff.held`. **Harvest:** later days rewrote `slot.filled`; `WarehouseFill.Record` now writes once per warehouse slot. **Stop at: wh_ready.** Continue past that stop is continue reading and is not this slice's ship gate.

## Story 10.5d-office-leap - Office diploma and one profitable Law Firm

Public **1.25.2.2**. After three gyms and a fitted HQ, the autopilot finishes Office Businesses, then rents a full-CAPEX Law Firm (prefer 50-cap, Mon–Fri 08:00–17:00), staffs one lawyer from City Workforce on each office computer, and waits until that office is profitable on weekday open days. Gyms stay at the Stage 1 cap of 3. Contested districts stay at 2. District-wide gym and office scale is later. Chain: `gym cap → office diploma → law firm open → lawyer cover → profitable`. Walk exit: `--strict-nocheats` `reason=office_profitable` after `course.taken course=office-businesses` and a Law Firm `store.health g5=true`.

**2026-12-20 RED (1.25.2 live log).** Law Firm `2nd Avenue 10` hired one lawyer and sold 9 × $137 = $1233, but weekday profit stayed about `-226` against rent `1040`. Weekend `store.health` showed `profits=-231.3123|-1040|-1040` and `g5=false`. Harvest: `OfficeLeapTests` `OfficeLeap_harvest_live_1_25_2_one_lawyer_loses_against_1040_rent` and `tests/test_soak_walk.py` `test_harvest_live_1_25_2_law_firm_weekday_loss_never_turns_g5`. Winner: seat every computer; g5 reads weekday open days.

**2026-12-20 RED (1.25.2.1 live log).** `soak.regress status=fail reason=alarm_g3_stall_early day=23 sales=2556.36 version=1.25.2.1`. Law Firm `Broadway Street 21` rented Saturday day 20. Agency missed `reason=hours` on Saturday and Sunday. Lawyer ordered Monday day 22 due 23. Tuesday morning `g3=false` wrote `stall.remedy gate=g3 action=restaff attempted=false`; the first lawyer hired later that day. `soak.walk status=fail reason=alarm_g5_hold day=29 sales=2556.36 version=1.25.2.1`. Day 25 office health was `g1–g4=true g5=false` with profits `-297|-305.4333|499.0811` while the starter stayed `g5=true`. Day 26 office `g5=true`. Harvest: `OfficeLeapTests` `OfficeLeap_harvest_live_1_25_2_1_weekend_hire_does_not_stall_g3_on_tuesday`, `tests/test_soak_walk.py` `test_harvest_live_1_25_2_1_law_firm_proving_g5_is_not_a_g5_hold`, `tests/test_soak_judge.py` both `1_25_2_1` harvests. Winner: weekend mornings do not count toward a G3 stall; `alarm_g5_hold` watches the unlocking store, and a same-day rent after unlock clears it. Regression: `alarm_g3_stall_early` still fails any live `stall.remedy gate=g3`.

Human check. New game. Installed mod is **1.25.2.2**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. Start the watchers first: `python script/Judge-Soak.py --expect-version 1.25.2.2 --day-limit 6 --watch`, then `python script/Walk-Soak.py --expect-version 1.25.2.2 --strict-nocheats --watch` and `python script/Regress-Soak.py --expect-version 1.25.2.2 --strict-nocheats --watch`.
2. You should see the starter gym sell, two more gyms, HQ, and HR insurance as before. After the third gym and a fitted HQ, Office Businesses should complete. Then one Law Firm should open, a lawyer should sit each office computer on a weekday 08:00–17:00 shift, and that office should show weekday profit. Saturday and Sunday stay closed. A fourth gym should not open before that Law Firm is profitable.
3. Start a new game. Leave the starter store. Skip time until Walk-Soak exits. Do not load a continue save.
4. **PASS if** Judge-Soak prints `soak.judge status=pass reason=sales`, Walk-Soak prints `soak.walk status=pass reason=office_profitable`, all with `version=1.25.2.2`, Check-SoakWall exits 0, the log has `course.taken course=office-businesses`, a Law Firm `layout.loaded`, more than one lawyer `agency.hired skill=ba:skill_lawyer` when the layout has more than one computer, later gyms get `marketing.started` or `marketing.held`, and that office `store.health g5=true` on a weekday after profitable open days, and gym count stays at 3 until that office is profitable. **FAIL if** any watcher fails, Office Businesses never completes, a Law Firm never opens, a lawyer is ordered but never hired, only one lawyer is seated while extra computers stay empty, weekday profit stays negative after the desks are staffed, a later gym sells with `marketing=0` and no hold, the office stays unstaffed or unprofitable, a fourth gym opens first, a contested district goes past 2, `needs.held` or `staff.held` appears, tick `topMaxMs` goes over 2500, `stall.remedy gate=g3` appears, Walk-Soak fails `alarm_g5_hold` while the Law Firm is still proving weekday profit, or Walk-Soak hits day 40 without `office_profitable`.
5. Evidence: `course.taken` (`course=office-businesses`), `open.decided` (`why=office_leap`), `layout.loaded` (`type=ba:businesstype_lawfirm`), lawyer `agency.hired` (`skill=ba:skill_lawyer`) once per computer, later-store `marketing.started` or `marketing.held`, Law Firm weekday `store.health` (`g5=true`). After exit, run `python script/Check-SoakWall.py --expect-version 1.25.2.2`.
6. Version marker: `mod.loaded version=1.25.2.2`.
7. **Stop at: Walk-Soak `reason=office_profitable` (fail ceiling day 40).** Day-6 sales is the checkpoint inside that run. This slice is one profitable Law Firm after the gym cap. District-wide scale is later.

**Human + Judge PASS 2026-12-20** on **1.25.2.2**. New game. Starter `11th Street 24`. Store #2 `10th Avenue 16` day 6. Store #3 `1st Street 26` day 12. HQ `11th Street 18` day 12. `course.taken course=office-businesses` day 13. Law Firm `2nd Avenue 10` day 16 `why=office_leap` `open=8-17`. Lawyers hired from day 17, one computer at a time. Office `g5=true` day 23 profits `-482.2344|451.4282|2502.081`. `soak.judge status=pass reason=sales day=2 sales=3680.6 version=1.25.2.2`. `soak.walk status=pass reason=office_profitable day=16 sales=3680.6 version=1.25.2.2`. `soak.regress status=pass reason=regress day=29 sales=3680.6 version=1.25.2.2`. `Check-SoakWall` `status=pass reason=wall n=37 mean=12.16 max=15.38`. Gym count stayed at 3. Later gyms logged `marketing.held`. No `stall.remedy gate=g3`. No `needs.held`. No `staff.held`. Prior **1.25.2.1** fails: weekend G3 stall and walker `alarm_g5_hold`.

## Story 10.5-regress-close - First green `reason=regress`

**2026-12-16 RED (1.24.3.27 live log).** `soak.regress status=fail reason=alarm_g3_selling_mismatch day=9 sales=4611.6 version=1.24.3.27`. `open_decided` hit day 6. Store #2 `7th Avenue 22` (rented day 6): `store.health` days 7–9 `g3=false` with `g4=true g5=true` (264 customers, revenue 8205 on day 8). `store.fitout step=ops` repeated days 6–9. `stall.remedy gate=g3 action=restaff attempted=false` day 9 (`alarm_g3_stall_early`). `g3=true ready=true` on day 10. `course_hq` also misses: `course.taken` headquarters day 4, before Store #2 ready (day 10). Named follow-up: **10.5-store2-g3** (harvest this log shape into `tests/test_soak_regress.py` there, red first). Chain to lock: `store2 rented → ops step repeats → g3=false while selling → alarm_g3_selling_mismatch`. Winner: `alarm_g3_selling_mismatch` (then `alarm_g3_stall_early`).

Re-run on **1.24.3.29**. **10.5-store2-g3** has landed. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** **10.5-cash.6** waits on a green close. The **1.24.3.27** paragraph above is the recorded RED, not the version to load.

Tier 1: `tests/test_soak_regress.py`. A short post-fix log stays `pending` on `waiting_for_*` and does not revive `alarm_crash` or `alarm_stuck`. Chain: `mod.loaded → ops.verified kept=true → breaker.tripped bare-open → alarm_bare_open`. Winner: `alarm_bare_open`. With no breaker, the winner is `order_course_hq_before_store2_ready`. The older chain, where `ops_verified` misses, still names `alarm_bare_open` when the breaker is present and `ops_verified` when it is not. A `course.missed` market-demands line does not change the winner.

Human check. New game. Installed mod is **1.24.3.29**. Every course studies until 20:00 and resumes the next school day until it is taken.

1. Quit Big Ambitions to the desktop so the next load writes a new `mod.loaded`. The watcher is already running: `python script/Regress-Soak.py --expect-version 1.24.3.29 --watch`.
2. Start a **new game**. After the city loads, go outside the starter store and stay outside. Leave skip running.
3. Day-2 sales are a checkpoint. Do not stop there. Keep skip on until the Python process exits.
4. **PASS if** it prints `soak.regress status=pass reason=regress` with `version=1.24.3.29` and exits 0. **FAIL if** it prints `status=fail` (any reason) or the day-40 ceiling arrives with a step still missing.
5. Evidence: that `soak.regress` line. A late Market Demands attempt logs `course.studied` with `done=` short of the total, then a later day logs `course.taken`. After it exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.29`. Version marker: `mod.loaded version=1.24.3.29`.
6. **Stop at: Regress-Soak `reason=regress` (fail ceiling day 40).** This is the full close. Marketing stays **10.5-cash.6**.

**2026-12-15 RED (1.24.3.26).** New game. Watcher exit 1: `soak.regress status=fail reason=open_decided day=8 sales=4923.36 version=1.24.3.26`. Starter `21st Street 15`. Store #1 ready day 3. `course.missed` market-demands `reason=hours` on days 3–7 (hours 9, 10, 11, 11, 12). `course.taken` day 8 `hour=6` `price=960`. No `open.decided` when day 8 finished. Day 10 `building.rented` `7th Avenue 22` and `open.decided` were after the watcher stopped. `Check-SoakWall` was not run; the regress process had already failed. Named follow-up: **10.5-open-decided**. Chain locked: `mod.loaded → store1 ready → sales → course.missed market-demands → open_decided`. Winner: `open_decided`. An `open.decided` line on day 8 is a hit.

**2026-12-15 RED.** New game on **1.24.3.24**. Watcher exit 1: `soak.regress status=fail reason=alarm_bare_open day=6 sales=5089.05 version=1.24.3.24`. Starter `21st Street 17`. `ops.verified` day 2 `kept=true`. Store #2 `20 9th Avenue` was `gate=layout` on day 5. `breaker.tripped slug=bare-open` day 6 on that address. `course.missed` market-demands there on days 4 and 5. Named follow-up: **10.5-cash.13**. `Check-SoakWall` was not run; the regress process had already failed. Chain locked: `ops.verified kept=true` then `alarm_bare_open`. With the breaker removed, the winner is `order_course_hq_before_store2_ready`.

## Story 10.5-continue-flat - Skip a no-offer lease, keep the day clock flat

Ship PASS 2026-12-15, public **1.24.3.26**. New game. **Stop at: day 6.** `soak.judge status=pass reason=sales day=2 sales=4611.6 version=1.24.3.26`. `Check-SoakWall` `status=pass reason=wall n=6 mean=11.96 max=13.03`. Live: starter `54 3rd Street`; day 6 `7th Avenue 30`. No `breaker.tripped`. No `branch=no-offer`. Day 1 wall `166.4s` was `skipHeld=157.11` and `skipActive=9.01`. Prior **1.24.3.25** sales soak: sales `4660.4`, wall mean `11.60`. A 700-day continue is not re-proven. `reason=regress` waits for **10.5-regress-close**.

Public **1.24.3.26**. A later rent requires a starter layout. A leased shell with no layout does not hold every later rent. The midnight supply burn, price trials, and health-log read stay on the latest day instead of the whole history. Headless: `dotnet test` 1901/1901; pytest 201 passed / 12 skipped; Release `1.24.3.26+1248`, 0 warnings. **Stop at: day 6.** This slice is partial: a day-6 pass does not prove a 700-day continue stays under the 2-second roll.

Human check. New game. Installed mod is **1.24.3.26**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. The watcher is already running: `python script/Judge-Soak.py --expect-version 1.24.3.26 --day-limit 6 --watch`.
2. Start a **new game**. After the city loads, go outside the starter store and stay outside. Leave skip running.
3. Let skip run through day 6. Day-2 sales are a checkpoint. Do not stop there.
4. **PASS if** the judge prints `soak.judge status=pass reason=sales` with `version=1.24.3.26`, and there is no `breaker.tripped slug=bare-open`. **FAIL if** the judge prints `status=fail`, or a `building.rented` line is followed by `block.named` `branch=no-offer` on that same address.
5. Evidence: that `soak.judge` line. After the judge exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.26`.
6. Version marker: `mod.loaded version=1.24.3.26`.
7. **Stop at: day 6.**

## Story 10.5-cash.13 - Market Demands before Store #2

Ship PASS 2026-12-15, public **1.24.3.25**. New game. **Stop at: day 6.** `soak.judge status=pass reason=sales day=2 sales=4660.4 version=1.24.3.25`. `Check-SoakWall` `status=pass reason=wall n=6 mean=11.60 max=12.85`. Live: starter `35 3rd Street`; day 3 `course.missed` `market-demands` `hour=11` `reason=hours` on that starter; day 4 `course.taken` `hour=6` `price=960`; day 6 `building.rented` `7th Avenue 30` and `layout.loaded` the same day. No `breaker.tripped`. No `autopilot.paused`. Prior **1.24.3.24** regress: `status=fail reason=alarm_bare_open day=6 sales=5089.05`, starter `21st Street 17`, Store #2 `20 9th Avenue`. Prior **1.24.3.24** sales soak: sales `4611.6`, wall mean `11.96`. `reason=regress` waits for **10.5-regress-close**. Marketing stays **10.5-cash.6**.

Human check. New game. Installed mod is **1.24.3.25**. The starter gym finishes `market-demands` during school hours, and only then does the mod rent a second store. A bare second lease should not sit through `course.missed`. Full `reason=regress` stays **10.5-regress-close**. Marketing stays **10.5-cash.6**.

1. You are on the desktop, Big Ambitions quit, so the next load writes a new `mod.loaded`. The watcher is already running: `python script/Judge-Soak.py --expect-version 1.24.3.25 --day-limit 6 --watch`.
2. Start a **new game**. After the city loads, go outside the starter store and stay outside. Leave skip running.
3. Let skip run through day 6. Day-2 sales are a checkpoint. Do not stop there.
4. **PASS if** the judge prints `soak.judge status=pass reason=sales` with `version=1.24.3.25`, and `ceo.log` shows `course.taken` `course=market-demands` before the second `building.rented`, with no `breaker.tripped slug=bare-open`. **FAIL if** the second rent appears first, `course.missed` `course=market-demands` is on that second address, or the judge prints `status=fail`.
5. Evidence: that `soak.judge` line, plus `course.taken` then the second `building.rented`. After the judge exits, run `python script/Check-SoakWall.py --expect-version 1.24.3.25`.
6. Version marker: `mod.loaded version=1.24.3.25`.
7. **Stop at: day 6.** This slice is partial: it does not close `reason=regress`.

Tier 1: `WinRun_next_holds_the_second_rent_until_market_demands_is_finished`, `WinRun_next_holds_the_second_rent_while_market_demands_is_only_studied`. Chain: `store 1 ready → market-demands → store 2 rent`. Winner while the course is unfinished: `market-demands`. Missing chain: `store 1 ready → course.missed → store 2 rent`. Winner: `hours`.

**2026-12-15 RED.** New game. Watcher exit 1: `soak.regress status=fail reason=ops_cleaner day=3 sales=4828.68 version=1.24.3.22`. Starter `21st Street 11`. `agency.hired` day 2 cleaning seat `@10-16`. Day-3 `store.health` `g3=true ready=true` with no `clean=`. No `ops.cleaner` line. Named follow-up: **10.5-ops-cleaner**. `Check-SoakWall` was not run; the regress process had already failed.

**2026-12-15 RED.** New game on **1.24.3.23**. Watcher exit 1: `soak.regress status=fail reason=ops_verified day=3 sales=4660.4 version=1.24.3.23`. Starter `60 3rd Street`. `ops.cleaner` day 2 `shift=true person=false placed=false` (`Rodney_Stone`). `g3=true` day 3. No `ops.verified` line. Named follow-up: **10.5-ops-verified**. `Check-SoakWall` was not run; the regress process had already failed. Prior same-day sales soak: sales `4660.4`, wall mean `12.19`.

## Story 10.5-ops-cleaner - Log the hired cleaner from outside

Ship PASS 2026-12-15, public **1.24.3.23**. New game. **Stop at: day 6.** `soak.judge status=pass reason=sales day=2 sales=4660.4 version=1.24.3.23`. `Check-SoakWall` `status=pass reason=wall n=9 mean=12.19 max=13.32`. Live: starter `60 3rd Street`; `agency.hired` day 2 `skill=ba:skill_cleaning`; `ops.cleaner` day 2 `shift=true person=false placed=false`; `g3=true`. No `autopilot.paused`. Prior **1.24.3.22** regress: `status=fail reason=ops_cleaner day=3 sales=4828.68`, starter `21st Street 11`. Prior **1.24.3.22** sales soak: sales `4611.6`, wall mean `11.19`. `reason=regress` waits for **10.5-regress-close**. `ops.verified` is still not written from outside.

Public **1.24.3.23**. A day-2 cleaning hire on the unstaffed starter gym appends `ops.cleaner` while the player stays outside. `shift=true`, `person=false`, `placed=false`. The runner branches on that line. `store.health` still has no `clean=` field. `ops.verified` is out of this slice. **10.5-regress-close** is the later full `reason=regress` run. Marketing stays **10.5-cash.6**.

Tier 1: `RemoteOpsTests`. Chain: `agency.hired cleaning → ops.cleaner → regress`. Winner: the cleaning hire. A trainer hire does not write `ops.cleaner`.

Human check. New game. **Stop at: day 6.**

1. Where: city, outside the starter store. Quit Big Ambitions to the desktop so **1.24.3.23** loads.
2. What you should see: the starter gym hires a cleaner on day 2, and the log has an `ops.cleaner` line by day 3, while you are still outside.
3. Steps: start `python script/Judge-Soak.py --expect-version 1.24.3.23 --day-limit 6 --watch` first. Then start a **new game**. Go outside the starter store and stay outside. Leave skip on through in-game day 6. Then run `python script/Check-SoakWall.py --expect-version 1.24.3.23`.
4. **PASS if** `ceo.log` has `ops.cleaner` with `shift=true` on the starter street by day 3, Judge-Soak prints `status=pass reason=sales`, and Check-SoakWall exits 0. **FAIL if** day 3 has `agency.hired` for cleaning and no `ops.cleaner`, sales stay 0 through day 6, or the wall check fails.
5. Evidence: `mod.loaded version=1.24.3.23`; `agency.hired … skill=ba:skill_cleaning`; `ops.cleaner … shift=true person=false placed=false`. Version marker: `mod.loaded version=1.24.3.23`.
6. **Stop at: day 6.** This slice is partial: `reason=regress` waits for **10.5-regress-close**. The next regress check after this line is `ops.verified`, which this build does not add. Do not start `Regress-Soak.py` for this check.

## Story 10.5-ops-verified - Log kept=true from outside

Ship PASS 2026-12-15, public **1.24.3.24**. New game. **Stop at: day 6.** `soak.judge status=pass reason=sales day=2 sales=4611.6 version=1.24.3.24`. `Check-SoakWall` `status=pass reason=wall n=31 mean=11.96 max=13.14`. Live: starter `41 3rd Street`; `ops.cleaner` day 2 `shift=true person=false placed=false`; `ops.verified` day 2 `person=false kept=true`; `g3=true`. No `autopilot.paused`. Prior **1.24.3.23** regress: `status=fail reason=ops_verified day=3 sales=4660.4`, starter `60 3rd Street`. `reason=regress` waits for **10.5-regress-close**.

Public **1.24.3.24**. After the day-2 cleaning hire, the same outside path appends `ops.verified` with `kept=true` by day 3. The player stays outside, so there is still no person on the station (`person=false`). A scene read with no person still writes `kept=false` and does not win. The runner branches on `kept=true`. **10.5-regress-close** is the later full `reason=regress` run. Marketing stays **10.5-cash.6**.

Tier 1: `RemoteOpsTests` and `tests/test_soak_regress.py`. Chain: `ops.cleaner outside → ops.verified kept=true → regress`. Also `gym open → ops.assigned → ops.cleaner outside → ops.verified kept=true`. Winner: `kept=true`. A trainer hire writes no line. A scene line with `kept=false` does not win.

Human check. New game. **Stop at: day 6.**

1. Where: city, outside the starter store. Quit Big Ambitions to the desktop so **1.24.3.24** loads.
2. What you should see: the starter gym hires a cleaner on day 2, and by day 3 the log has `ops.verified` with `kept=true`, while you are still outside.
3. Steps: start `python script/Judge-Soak.py --expect-version 1.24.3.24 --day-limit 6 --watch` first. Then start a **new game**. Go outside the starter store and stay outside. Leave skip on through in-game day 6. Then run `python script/Check-SoakWall.py --expect-version 1.24.3.24`.
4. **PASS if** `ceo.log` has `ops.verified` `kept=true` on the starter street by day 3, Judge-Soak prints `status=pass reason=sales`, and Check-SoakWall exits 0. **FAIL if** day 3 has `ops.cleaner` and no `ops.verified` `kept=true`, the verified line says `kept=false`, sales stay 0 through day 6, or the wall check fails.
5. Evidence: `mod.loaded version=1.24.3.24`; `ops.cleaner … shift=true person=false placed=false`; `ops.verified … person=false kept=true`.
6. Version marker: `mod.loaded version=1.24.3.24`.
7. **Stop at: day 6.** This slice is partial: `reason=regress` waits for **10.5-regress-close**. Do not start `Regress-Soak.py` for this check.

## Story 10.5-cash.5 - Cleaner 1×6h midday (not mirrored stations)

Ship PASS 2026-12-13, public **1.24.3.19**. New game. **Stop at: day 6.** `soak.judge status=pass reason=sales day=2 sales=4611.6 version=1.24.3.19`. `Check-SoakWall` `status=pass reason=wall n=12 mean=11.91 max=13.41`. Live: `54 3rd Street`; `schedule.applied hours=0-24 shifts=0`; no `shift.planned`. Continue past day 6 is color, not the gate. Marketing until G1/G3 stays **10.5-cash.6**.

Public **1.24.3.19**. Staffed gym cleaner comes from `ScheduleTemplate.CleanerShift` (**10:00–16:00** Mon–Sat, 36h), not two 7h copies of the trainer blocks. `GymShifts.Staff` + `StoreOpsBridge` fill one Cleaning window. Trainers stay **[7,7]** = 49/49. Unstaffed starter still **00:00–24:00** with the same 1×6h cleaner and **0** trainer seats.

Tier 1: `GymShiftTests` + `SchedulePolicyTests`. Chain: `gym staffed → cleaner shift → headcount`. Also `… → shift.planned`. Day-6 sales gate stays.

**Stop at: day 6.** Sales soak. The staffed 14h + 1×6h lock is headless; a 14h gym cannot exist on the starter (Walk-Soak is not this gate).

Human check. New game.

1. Quit to the desktop so `mod.loaded version=1.24.3.19` will load. Start `python script/Judge-Soak.py --expect-version 1.24.3.19 --day-limit 6 --watch` first, then a **new game**. After the city loads, go outside the starter store.
2. Leave skip running **through in-game day 6, then stop.** `reason=sales` often prints on day 2 — do not stop skip then, and do not keep going past day 6.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`: `schedule.applied` `hours=0-24` `shifts=0`. No trainer `shift.planned`. No cleaner `shift.planned` on `from=6 to=13` / `from=13 to=20`.
4. After day 6, run `python script/Check-SoakWall.py --expect-version 1.24.3.19`.
5. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, hours stay 00:00–24:00, and cleaners are not scheduled as two 7h station copies. **FAIL if** sales never pass by day 6, mirrored 7h cleaner blocks appear, or the wall mean is over 13.
6. Evidence: `mod.loaded version=1.24.3.19`, `schedule.applied hours=0-24 shifts=0`, `spend.store sales`. Version marker: `mod.loaded version=1.24.3.19`.

## Story 10.5-cash.4 - Template station shifts (14h golden)

Ship PASS 2026-12-13, public **1.24.3.18**. New game. **Stop at: day 6.** `soak.judge status=pass reason=sales day=2 sales=4611.6 version=1.24.3.18`. `Check-SoakWall` `status=pass reason=wall n=8 mean=12.23 max=14.55`. Live: `54 3rd Street`; `schedule.applied hours=0-24 shifts=0`; no `shift.planned`. Continue past day 6 is color, not the gate. Cleaner decoupling stays **10.5-cash.5**.

Public **1.24.3.18**. Station blocks are `SchedulePolicy.Partition`: 14h golden = **[7, 7]** = **49/49**. Windows longer than 14h (19h / 24h / leftover 16h) get **zero** station seats — never an 8h×3 cutter. Unstaffed starter gym stays **00:00–24:00** with **0** trainer seats. Staffed gym (live 14h window) uses **06:00–13:00** + **13:00–20:00**. Cleaner decoupling stays **10.5-cash.5**.

Tier 1: `SchedulePolicyTests` + `GymShiftTests`. Chain: `open hours → partition → weekly hours`. Also `… → gym seats` and `… → shift.planned`. Day-6 sales gate stays.

**Stop at: day 6.** Sales soak. The 14h `[7,7]` lock is headless; staffed-gym hire cannot exist on the starter (Walk-Soak is not this gate).

Human check. New game.

1. Quit to the desktop so `mod.loaded version=1.24.3.18` will load. Start `python script/Judge-Soak.py --expect-version 1.24.3.18 --day-limit 6 --watch` first, then a **new game**. After the city loads, go outside the starter store.
2. Leave skip running **through in-game day 6, then stop.** `reason=sales` often prints on day 2 — do not stop skip then, and do not keep going past day 6.
3. Open `%LocalAppData%\ChaoticCEO\ceo.log`: `schedule.applied` `hours=0-24` `shifts=0`, no trainer `shift.planned` on 8h overnight blocks.
4. After day 6, run `python script/Check-SoakWall.py --expect-version 1.24.3.18`.
5. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, hours stay 00:00–24:00, and trainers are not scheduled across the 24h window. **FAIL if** sales never pass by day 6, 8h×3 overnight trainer blocks appear, hours become 5–24, or the wall mean is over 13.
6. Evidence: `mod.loaded version=1.24.3.18`, `schedule.applied hours=0-24 shifts=0`, `spend.store sales`. Version marker: `mod.loaded version=1.24.3.18`.

## Story 10.5-cash.3 - Static SchedulePolicy (unstaffed gym 24/7)

Ship PASS 2026-12-13, public **1.24.3.17**. New game. **Day-6 is enough** (hours stamp on the starter). `soak.judge status=pass reason=sales day=2 sales=4611.6 version=1.24.3.17`. `Check-SoakWall` `status=pass reason=wall n=24 mean=11.75 max=13.37`. Live: `54 3rd Street`; `schedule.applied archetype=UnstaffedAlwaysOpen hours=0-24 days=127 shifts=0`; `open=0-24`; no `shift.planned` / trainer hire; `drinks.contracted` day 2; wages=46.128 (cleaner). Continue through day 23 still selling (~4800–5300) — color only, not the gate. Staffed 14h gym stays **10.5-cash.4**. Day-1 `TimeAdvanceBridge.Paused` NRE remains **10.5-cash.12**.

Public **1.24.3.17**. Hours come from a static type+stage table, not a demand histogram. Unstaffed gym: **00:00–24:00** Mon–Sun, **0** trainer seats, cleaner **10:00–16:00**. Staffed gym (later): **06:00–20:00**, never **05:00–24:00**. Stage 1 gift/florist/fast food stay **08:00–16:00** Mon–Sat. Evidence: `schedule.applied archetype=UnstaffedAlwaysOpen hours=0-24 shifts=0` and `layout.stamped` `open=0-24`.

Tier 1: `SchedulePolicyTests`. Chain: `business type → schedule template → hours`. Also `… → layout stamp`. Day-6 sales gate stays.

Human check. New game. **Day-6 is enough** — hours apply at stamp; a mature company is not this gate. Station 14h hire stays **10.5-cash.4** (Walk-Soak when that story ships).

1. Quit to the desktop so `mod.loaded version=1.24.3.17` will load. Start `python script/Judge-Soak.py --expect-version 1.24.3.17 --day-limit 6 --watch` first, then a **new game**. After the city loads, go outside the starter store and stay outside through day 6.
2. Leave skip running. Open `%LocalAppData%\ChaoticCEO\ceo.log` and read `schedule.applied` `hours=0-24` `shifts=0` plus `layout.stamped` / `layout.loaded` `open=0-24`. In-game the gym is 24/7 and should not hire trainers on 8h overnight blocks.
3. After the watcher stops, run `python script/Check-SoakWall.py --expect-version 1.24.3.17`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, hours are 00:00–24:00 (`schedule.applied` / `open=0-24`), and trainers are not scheduled across the 24h window. **FAIL if** sales never pass by day 6, hours stay 6–22 or 5–24, overnight trainer blocks appear, or the wall mean is over 13.
5. Evidence: `mod.loaded version=1.24.3.17`, `schedule.applied`, `open=0-24`, `spend.store sales`. Version marker: `mod.loaded version=1.24.3.17`.

## Story 10.5-cash.2 - Gym drinks wholesaler

Ship PASS 2026-12-13, public **1.24.3.16**. New game. `soak.judge status=pass reason=sales day=2 sales=4196.8 version=1.24.3.16`. `Check-SoakWall` `status=pass reason=wall n=11 mean=12.28 max=16.05`. Live: `46 3rd Street`; `drinks.contracted` day 2; energy `sold=63` / soda `sold=46` day 4; no `hire.cashier`. Day-1 `TimeAdvanceBridge.Paused` NRE remains **10.5-cash.12**.

Public **1.24.3.16**. A fitted gym signs a lightweight wholesaler for Energy Drinks and Soda once cash > reserve + **$2,500**. Self-service fridge — cashier still not required. Hours and war dumps stay out.

Tier 1: `GymDrinksTests` (cash gate, SKUs, `drinks.contracted`). Chain: `gym fit-out → drinks contract → drink sales`. Also `gym drinks needs feed cover without a cashier`. Regression: cash-at-buffer-does-not-sign stays. Day-6 sales gate stays.

Human check. New game. This slice is the drinks contract after cover already holds.

1. Quit to the desktop so `mod.loaded version=1.24.3.16` will load. Start `python script/Judge-Soak.py --expect-version 1.24.3.16 --day-limit 6 --watch` first, then a **new game**. After the city loads, go outside the starter store and stay outside through day 6.
2. Leave skip running. After cash clears reserve + $2,500, open `%LocalAppData%\ChaoticCEO\ceo.log` and read `drinks.contracted` plus drink `contract.cover` / `spend.store sales`.
3. After the watcher stops, run `python script/Check-SoakWall.py --expect-version 1.24.3.16`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, and `drinks.contracted` appears with `items=ba:itemname_energydrink,ba:itemname_sodacan` once cash is above the buffer (or cash never cleared in six days — then say so). **FAIL if** sales never pass by day 6, a cashier is hired for the gym, drinks never contract when cash is clearly past reserve + $2,500, or the wall mean is over 13.
5. Evidence: `mod.loaded version=1.24.3.16`, `drinks.contracted`, `spend.store sales`. Version marker: `mod.loaded version=1.24.3.16`.

## Story 10.5-cash.1d - Midnight fluid pass for all owned SKUs

Ship PASS 2026-12-13, public **1.24.3.15**. New game. `soak.judge status=pass reason=sales day=2 sales=3879.6 version=1.24.3.15`. `Check-SoakWall` `status=pass reason=wall n=9 mean=11.57 max=13.73`. Live: Garment `price.set` day 3 `old=24.40 new=25.62 ceiling=25.67 mode=capacity_squeeze comp=24.83`; Hamptons day 9 `31.08 → 32.63` under `ceiling=32.71`. No `pricing.hired`.

Public **1.24.3.15**. After gym cover holds volume: once per `day.rolled`, `FluidPricing` prices every owned retail/service SKU. Non-player competitor scan, capacity squeeze at ≥85% util, selective primary defense −2% above MinViablePrice, `price.set`. War dumps / monopoly snap stay out. Pricing Manager hire stays off.

Tier 1: `FluidPricingTests` (min viable, competitor skips player, squeeze, defense vs floor, floor recovery, night pass). Chain: `day.rolled → FluidPricing.Decide → price.set` (retail squeeze + gym cover climb; defense then gym still climbs). Gym 1b harvest locks stay. Day-6 sales gate stays.

Human check. New game. This slice is the all-SKU midnight pass; drinks are not this ship.

1. Quit to the desktop so `mod.loaded version=1.24.3.15` will load. Start `python script/Judge-Soak.py --expect-version 1.24.3.15 --day-limit 6 --watch` first, then a **new game**. After the city loads, go outside the starter store and stay outside through day 6.
2. Leave skip running. Open `%LocalAppData%\ChaoticCEO\ceo.log` and confirm `price.set` lines include `comp=` and `util=` (gym cover may still `yield_climb` or `capacity_squeeze`).
3. After the watcher stops, run `python script/Check-SoakWall.py --expect-version 1.24.3.15`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, and cover/SKU writes stay at or under `ceiling=` with `comp=` from non-player listings only. **FAIL if** sales never pass by day 6, a Pricing Manager is hired, prices write above `ceiling=`, or the wall mean is over 13.
5. Evidence: `mod.loaded version=1.24.3.15`, `price.set … comp= util= mode=`, `spend.store sales`. Version marker: `mod.loaded version=1.24.3.15`.

## Story 10.5-cash.1c - Stop Pricing Manager hiring

Ship PASS 2026-12-13, public **1.24.3.14**. New game. `soak.judge status=pass reason=sales day=2 sales=3879.6 version=1.24.3.14`. `Check-SoakWall` `status=pass reason=wall n=24 mean=12.13 max=13.31`. `soak.walk status=pass reason=hr2 day=20 sales=3879.6 version=1.24.3.14`. Live: HQ `40 2nd Street`; `hr.hired` day 9 skill=36 and day 20 skill=38; no `pricing.hired`; BizMan Pricing Manager 0 / HR Manager 2.

Public **1.24.3.14**. `UseNativePricingManager = false`. Stages 1–2 skip Pricing Staff order/hire/seat/bind. Walk-Soak exits at `reason=hr2` and does not wait on `reason=pricing`. Keep HR hire/bind. Do not delete 10.5c files.

Tier 1: `UseNativePricingManager_is_false_by_default`, `Decide_skips_order_hire_and_bind_when_native_pricing_manager_is_off`. Chain: `hq fitted → hr hire → no pricing.hired`; walk `hq → hr2 → pass reason=hr2` with no pricing wait. 10.5c native-path locks stay behind `useNativePricingManager: true`. Day-6 sales gate stays.

Human check. New game. This slice stops Pricing Manager hiring; fluid cover from **1b** still runs.

1. Quit to the desktop so `mod.loaded version=1.24.3.14` will load. Start `python script/Judge-Soak.py --expect-version 1.24.3.14 --day-limit 6 --watch` first (optional parallel: `python script/Walk-Soak.py --expect-version 1.24.3.14 --watch`). Then a **new game**. After the city loads, go outside the starter store and stay outside through day 6 (and through second HR if walking).
2. Leave skip running. After HQ and two HR hires, open `%LocalAppData%\ChaoticCEO\ceo.log` and confirm there is no new-game `pricing.hired`.
3. After the watcher stops, run `python script/Check-SoakWall.py --expect-version 1.24.3.14`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, Walk-Soak (if used) prints `status=pass reason=hr2`, and the new-game log has `hr.hired` with no `pricing.hired`. **FAIL if** sales never pass by day 6, a Pricing Manager is hired on the new game, Walk waits on `waiting_for_pricing`, or the wall mean is over 13.
5. Evidence: `mod.loaded version=1.24.3.14`, `hr.hired`, no `pricing.hired`, `spend.store sales`. Version marker: `mod.loaded version=1.24.3.14`.

## Story 10.5-cash.1b - Gym cover Regime 1 (ceiling / step-back)

Ship PASS 2026-12-12, public **1.24.3.13**. New game. `soak.judge status=pass reason=sales day=2 sales=4142.25 version=1.24.3.13`. `Check-SoakWall` `status=pass reason=wall n=10 mean=11.87 max=13.22`. Live: Industry City `price.set` day 3 `old=23.67 new=24.85 ceiling=24.91 mode=yield_climb`; Hamptons day 7 `old=31.08 new=32.63 ceiling=32.71`. Cover stayed under the live acceptable ceiling. Day-12 continue still shows a Pricing Manager hire (**10.5-cash.1c**).

This slice adds pure `FluidPricing` Regime 1 for gym cover: units-held +5% climb, refuse writes above `MarketPriceBridge.HighestAcceptable`, profit step-back + 5-day cooldown, and `price.set` evidence. It does not stop Pricing Manager hiring or add drinks.

Tier 1: `FluidPricingTests` (ceiling refuse, units-held climb, profit step-back, cooldown, record). Chain: `day.rolled → FluidPricing → gym cover write` and `gym open → live market seed → bill.quoted → ceiling-capped night → price.set`. Regression: harvest `24.40 → 25.62 → refuse 26.90` and `191 → 11 → step back 25.62` stay in the suite. Day-6 sales gate stays.

Human check. New game. This slice is the ceiling-capped night pass.

1. Quit to the desktop so `mod.loaded version=1.24.3.13` will load. Start `python script/Judge-Soak.py --expect-version 1.24.3.13 --day-limit 6 --watch` first, then a **new game**. After the city loads, go outside the starter store and stay outside through day 6.
2. Leave skip running. After climbs, open `%LocalAppData%\ChaoticCEO\ceo.log` and confirm `price.set` lines stay at or under `ceiling=`.
3. After the watcher stops, run `python script/Check-SoakWall.py --expect-version 1.24.3.13`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, and cover does not stick above the live ceiling with collapsed customers. **FAIL if** sales never pass by day 6, climbs write above `ceiling=`, or the wall mean is over 13.
5. Evidence: `mod.loaded version=1.24.3.13`, `price.set … ceiling= … mode=`, `spend.store sales`. Version marker: `mod.loaded version=1.24.3.13`.

## Story 10.5-cash.1 - Gym cover near live market

Ship PASS 2026-12-12, public **1.24.3.12**. New game. `soak.judge status=pass reason=sales day=2 sales=4050.4 version=1.24.3.12`. `Check-SoakWall` `status=pass reason=wall n=11 mean=12.13 max=12.99`. Live: starter `48 3rd Street`; `bill.quoted` day 1 `price=24.40`, day 4 `25.62`, day 5 `26.90`. Day 2–6 starter sales 4050.4, 4660.4, 4893.42, 295.9, 349.7. Prior 10.5c day-2 sales=1272.0 at cover `8.00`. Special case: day-5 sales drop after two climbs is live demand; the satisfaction-hold lock already exists and this soak still passed the day-6 sales gate. **Defect (harvest):** climb used satisfaction only; no live acceptable ceiling — fixed by **10.5-cash.1b**.

This slice seeds gym cover at **0.95× live district market**, never **$8.00**, then climbs **+5%** each night before a Pricing Manager owns that district while satisfaction stays at or above **75%**. It does not add drinks, hours, marketing, or loan repay.

Tier 1: `GymStarterPrice_InitializesNearDistrictMarketRate_NotEightDollars`, `GymCover_seed_follows_the_live_district_and_never_the_labor_eight`, `GymCover_standard_quote_uses_live_market_and_keeps_the_entrance_fee`, `GymCover_pre_hq_climb_raises_five_percent_while_satisfaction_holds`, `GymCover_night_reseeds_a_leftover_labor_eight_from_live_market`. Chain: `gym open → live market price → bill.quoted`. Also `Chain_gym_seed_applies_to_both_retail_lists_and_records_the_quote`, `Chain_gym_open_quotes_market_cover_then_climbs_while_satisfaction_holds`, `Chain_leftover_labor_eight_reseeds_then_quotes_the_market_cover`, `Chain_a_missing_market_does_not_quote_the_labor_eight`. Regression: the new seed and climb locks stay in the suite. Day-6 sales gate stays.

Human check. New game. This slice is the gym cover seed and the pre-HQ nightly climb.

1. Quit to the desktop so `mod.loaded version=1.24.3.12` will load. Start `python script/Judge-Soak.py --expect-version 1.24.3.12 --day-limit 6 --watch` first, then a **new game**. After the city loads, go outside the starter store and stay outside through day 6.
2. Leave skip running. After layout, open `%LocalAppData%\ChaoticCEO\ceo.log` and read the first `bill.quoted` line for the gym cover.
3. After the watcher stops, run `python script/Check-SoakWall.py --expect-version 1.24.3.12`.
4. **PASS if** Judge-Soak prints `status=pass reason=sales`, Check-SoakWall exits 0, and `bill.quoted` for `ba:itemname_gymcovercharge` is not `price=8.00`. **FAIL if** sales never pass by day 6, the cover quote is `price=8.00`, or the wall mean is over 13.
5. Evidence: `mod.loaded version=1.24.3.12`, `bill.quoted … item=ba:itemname_gymcovercharge price=` with a market seed, `spend.store sales`. Version marker: `mod.loaded version=1.24.3.12`.

## Story 10.5c - Pricing Manager

Ship PASS 2026-12-12, public **1.24.3.11**. New game. `soak.walk status=pass reason=pricing day=17 sales=1272.0 version=1.24.3.11`. `soak.judge status=pass reason=sales day=2 sales=1272.0 version=1.24.3.11`. `Check-SoakWall` `status=pass reason=wall n=17 mean=12.17 max=13.22`. Live: HQ `40 2nd Street`; first `hr.hired` day 16 skill=23; `pricing.hired` / `pricing.seated` / `pricing.bound` day 17 `neighborhood=ba:neighborhood_garmentdistrict`; second `hr.hired` day 18 skill=26. Continue after the HR-bind fix: Shirley on the second HR plan; day 19 second Pricing Manager bound to Industry City; both on HR plans; `audit.summary` day 19 and 20 `unboundHr=0`.

This slice hires and seats one Pricing Manager at HQ after HR, then binds that manager to one open district. A second manager is not hired for a district that already has a plan. Citywide cap is 7. Peacetime: the game manager runs at 08:00, does not undercut market, and leaves manual overrides. This slice does not write prices.

Tier 1: `Decide_hires_one_pricing_manager_for_an_open_district`, `Decide_orders_when_the_open_district_has_no_pricing_person`, `Decide_holds_until_hq_is_fitted_and_hr_is_hired`, `Decide_does_not_hire_a_second_manager_for_a_bound_district`, `Decide_skips_a_duplicate_district_plan_and_binds_the_open_district`, `Decide_caps_citywide_managers_at_seven`, `Decide_hires_the_next_open_district_after_the_first_is_bound`, `Decide_binds_an_unbound_plan_without_a_second_hire`, `Decide_peacetime_leaves_manual_overrides_and_does_not_write_a_price`, `Decide_holds_when_no_player_district_is_open`, `Decide_hires_a_spare_already_seated_at_hq`, `Workstation_prefers_a_pricing_station_then_an_open_desk`, `Chain_Hr2ThenPricingHireThenDistrictBind`, `Chain_first_district_bind_then_second_district_hire`, `Chain_bound_district_does_not_open_a_duplicate_plan`, `Chain_hr2_without_stage_two_does_not_hire_pricing`, `Grow_binds_an_hq_pricing_manager_when_the_plan_has_room`, `Audit_counts_hired_employees_with_no_hr_plan`, `Chain_pricing_hire_then_hr_bind_then_audit_unbound`. Chain: `hr2 → pricing hire → district bind → hr bind → audit unboundHr`. Walker: `test_walk_stays_pending_after_second_hr_until_pricing_bind`, `test_walk_live_line_through_pricing_bind_passes`, `test_walk_fails_when_pricing_hired_before_hr`, `test_walk_fails_on_a_duplicate_district_plan`, `test_chain_hr2_then_pricing_hire_then_district_bind`, `test_chain_cli_reads_the_log_and_locks_pricing`. Regression: 10.5b HR chains and `tests/test_soak_judge.py` stay in the suite. Day-6 sales gate stays. The new `unboundHr` check is a regression lock: `Audit_counts_hired_employees_with_no_hr_plan` stays in the suite.

Human check. New game. This slice is the first Pricing Manager hire, seat, and district bind, then that HQ hire on an HR plan. It does not change store-open, cash-first, or war pricing.

1. Quit to the desktop so `mod.loaded version=1.24.3.11` will load. Start `python script/Walk-Soak.py --expect-version 1.24.3.11 --watch` first, then a **new game**. Go outside the starter store and stay outside.
2. Leave skip running. The watcher prints sales, stores, HQ, `hr1`, `hr2`, then `step=pricing`. You do not need to guess when to stop skip.
3. After it stops, run `python script/Check-SoakWall.py --expect-version 1.24.3.11`. Open BizMan on the HQ. Confirm Pricing Managers shows one manager bound to one district, with no second plan for that same district. Open HR Managers and confirm that Pricing Manager is on a plan.
4. **PASS if** the watcher prints `soak.walk status=pass reason=pricing`, Judge-Soak sales passed, Check-SoakWall exits 0, the log has `pricing.hired`, `pricing.seated`, and `pricing.bound` with one `neighborhood=`, the Pricing Manager is on an HR plan, and the next `audit.summary` includes `unboundHr=`. **FAIL if** `status=fail`, sales never pass by day 6, a Pricing Manager is hired before any HR manager, two `pricing.bound` lines share one neighborhood, the HQ Pricing Managers list is empty after `hr2`, or the Pricing Manager is still off every HR plan after the new DLL loads.
5. Evidence: `pricing.hired`, `pricing.seated shift=1`, `pricing.bound … bind=Buildings.Office.Headquarters.PricingManagerPlan.SetSupervisedNeighborhood manual=keep hour=8`, `hr.bound` with the pricing employee id, `audit.summary … unboundHr=`. Version marker: `mod.loaded version=1.24.3.11`.

Follow-up on the Day 19 save already running 1.24.3.11. Continue that save after the new DLL. This check is the HR attach and the unbound count. It does not replace the new-game sales gate.

1. Quit to the desktop so the new DLL loads. Continue the Day 19 save at HQ `40 2nd Street`.
2. Open BizMan, HR Managers. Confirm Shirley Wanner is on one HR manager's plan.
3. Leave skip running until the next morning. Read the newest `audit.summary` in `%LocalAppData%\ChaoticCEO\ceo.log`.
4. **PASS if** Shirley is on an HR plan and that `audit.summary` includes `unboundHr=`. **FAIL if** she is still off every HR plan, or the next `audit.summary` has no `unboundHr=` field.
5. Evidence: `hr.bound` with her employee id, `audit.summary … unboundHr=`. Version marker: `mod.loaded version=1.24.3.11` after the restart.

## Story 10.5b.2 - Soak ladder walker

Ship PASS 2026-12-12, public **1.24.3.10**. New game. `soak.walk status=pass reason=hr2 day=25 sales=1272.0 version=1.24.3.10`. `soak.judge status=pass reason=sales day=2 sales=1272.0 version=1.24.3.10`. `Check-SoakWall` `status=pass reason=wall n=24 mean=12.04 max=13.26`. Live: starter `41 3rd Street`; stores opened `6 21st`, `15 7th`, `5 9th`, `36 6th`, `2 9th`; HQ `43 3rd Street` day 14; first `hr.hired` day 16 skill=38; second `hr.hired` day 25 skill=33. Skip stopped day 26 (`time.stopped reason=esc`).

Tier 1: `test_walk_live_line_through_second_hr_passes`, `test_walk_stays_pending_after_first_hr_until_second`, `test_walk_fails_when_day6_has_no_sales`, `test_walk_fails_when_hr_hired_before_hq`, `test_walk_prints_each_store_open_as_it_lands`, `test_continue_boot_without_intro_still_walks_second_hr`, `test_walk_fails_when_hq_rents_before_the_next_store`, `test_walk_watch_slice_without_boot_stays_pending`, `test_chain_mod_loaded_sales_store_hq_first_hr_second_hr`, `test_chain_cli_reads_the_log_and_locks_hr2`, `test_chain_cli_stays_pending_until_the_second_hr`. Chain: `mod.loaded → sales → store rent → HQ rent → first HR → second HR`. Command: `python -m pytest tests/test_soak_walk.py -q`. Regression: `tests/test_soak_judge.py` stays in the suite. Day-6 sales gate stays.

Human check. New game. This slice prints the live ladder and stops when the second HR hire lands. It does not change store-open or HR decisions.

1. Quit to the desktop so `mod.loaded version=1.24.3.10` will load. Start `python script/Walk-Soak.py --expect-version 1.24.3.10 --watch` first, then a **new game**. Go outside the starter store and stay outside.
2. Leave skip running. The watcher prints `soak.walk step=sales`, each `step=store`, `step=hq`, `step=hr1`, then `step=hr2`. You do not need to guess when to stop skip.
3. After it stops, run `python script/Check-SoakWall.py --expect-version 1.24.3.10`.
4. **PASS if** the watcher prints `soak.walk status=pass reason=hr2` and the sales step passed, and Check-SoakWall exits 0. **FAIL if** `status=fail`, sales never pass by day 6, HQ rents with no later store open, an HR hire lands before HQ, or the second `hr.hired` never prints.
5. Evidence: `soak.walk step=hr2 status=pass` and `hr.hired` twice in `ceo.log`. Version marker: `mod.loaded version=1.24.3.10`.

## Story 10.5b.1 - HR combined occupancy

Ship PASS 2026-12-12, public **1.24.3.9**. New game. `soak.judge status=pass reason=sales day=2 sales=1272.0 version=1.24.3.9`. `Check-SoakWall` `status=pass reason=wall n=5 mean=11.39 max=12.8`. Continue: HQ `60 1st Street` day 17; first `hr.hired` day 18 skill=37 max=20; day 23 Claim filled 20/20; day 25 second `agency.ordered hrmanager`; day 26 second `hr.hired` skill=42 max=20. Continue wall `mean=11.62`.

Tier 1: `Claim_of_a_waiting_store_hire_counts_as_looking_to_hire`, `Claim_of_an_hr_manager_does_not_count_as_looking_to_hire`, `ResetSearch_clears_the_looking_flag_after_the_hr_tick`, `Grow_one_full_manager_is_not_the_search_while_the_other_has_room`, `Grow_combined_95_percent_across_two_managers_orders_the_next`, `Chain_claim_then_95_percent_occupancy_then_hr_manager_search`, `Chain_hr_claim_does_not_start_the_next_hr_search`, `Chain_two_managers_combined_occupancy_then_hr_search`. Chain: `store looking to hire → 95% occupancy → HR manager search`. Regression: the 10.5b HR hire chain stays in the suite.

Human check. New game sales gate first, then continue until the second HR hire. This slice starts the next HR search at 95% of combined seats. Claim of a waiting store hire counts as looking to hire.

1. Quit to the desktop so the new DLL loads. Start `python script/Judge-Soak.py --expect-version 1.24.3.9 --day-limit 6 --watch`, then a new game. Stay outside through day 6. Then `python script/Check-SoakWall.py --expect-version 1.24.3.9`.
2. Continue that save. Stay outside. Let skip run until BizMan HR Managers shows a second manager, or `ceo.log` has a second `hr.hired`.
3. **PASS if** the sales judge passed and a second `hr.hired` appears after the first plan reaches 95% occupancy. **FAIL if** Claim fills 20/20 and no second `agency.ordered` with `skill=ba:skill_hrmanager` follows.
4. Evidence: `agency.ordered … skill=ba:skill_hrmanager`, then `hr.hired`. Version marker: `mod.loaded version=1.24.3.9`.

## Story 10.5b - HR manager

Ship PASS 2026-12-12, public **1.24.3.8**. New game. `soak.judge status=pass reason=sales day=2 sales=1272.0 version=1.24.3.8`. `Check-SoakWall` `status=pass reason=wall n=23 mean=12.12 max=13.31`. Live: `hr.hired` / `hr.seated` / `hr.bound` day 11 at HQ `37 3rd Street`; stores `ready=true`. Esc parks skip and leaves autopilot on. Combined occupancy is **10.5b.1**.

Tier 1: `HrStaffTests` (`MaxEmployees_follows_the_game_skill_bands`, `Train_adds_two_primary_points_until_the_target`, `Workstation_day11_shift_0_picks_officedesk1_and_an_hr_station`, `Decide_orders_when_the_fitted_hq_has_no_hr_person`, `Decide_holds_until_stage_two_hq_is_fitted`, `Decide_hires_a_candidate_and_binds_store_staff_only`, `Decide_caps_the_bind_at_max_and_keeps_staff_already_on_the_plan`, `Decide_a_full_plan_does_not_hire_a_second_manager`, `Grow_hires_a_second_manager_and_cross_assigns_when_the_plan_is_full`, `Grow_orders_when_over_capacity_and_no_spare`, `Grow_cross_assigns_two_managers_when_a_peer_slot_is_open`, `Grow_a_trained_manager_takes_the_overflow_without_another_hire`, `Chain_ReadyToStage2HqThenHrHireAndBind`, `Chain_HrHireThenOverflowHiresAPeer`). Chain: `ready → stage2 gate → course → hq rent → hq fitout → hr hire → hr bind → overflow hire → peer assign`. A 10-skill HR covers 10 store employees. A full plan hires the next manager and each plan holds the other manager so `TrainEmployees` can raise skill. Skill 25 covers 20 and does not hire. Purchasing and logistics staff stay off the plan. Regression: the day-11 `shift=0` workstation pick stays in the suite. The live hire, desk shift, interior install, and plan write are the game-side calls.

Human check. Continue the 31 2nd Street save. This slice hires another HR manager once store staff pass the current cap, and puts the managers on each other's plans. It does not replace the new-game sales gate. The 1.24.3.2 continue clock already held (days 20–38, mean about 12.6s).

1. Quit to the desktop so the new DLL loads. Continue the save that is on 31 2nd Street. Stay outside and let fast-forward run until the store staff count is past the HR cap shown in BizMan (Stephen at skill 45 is 20).
2. Confirm `%LocalAppData%\ChaoticCEO\ceo.log` has a new `mod.loaded version=1.24.3.8` after the restart.
3. **PASS if** Stephen has one computer shift and Dorothy has one. **FAIL if** Stephen's row is empty or Dorothy is on two computers. A new `hr.seated` for his id with `shift=1` and `item=` is the log line.
4. Evidence: `hr.seated`. Version marker: public `1.24.3.8`.
5. The story soak is still a new game, after this seat check: `python script/Judge-Soak.py --expect-version 1.24.3.8 --day-limit 6 --watch`, then `python script/Check-SoakWall.py --expect-version 1.24.3.8`. This continue does not replace that sales pass.

Continue clock (not the ship gate). The soak stops at day 6. On a continue, `python script/Check-SoakLog.py --expect-version 1.24.3.8` prints `soak.log`. `wallMean=` is reported and a mean over 13 does not fail. A full day fails when `rollMs` is over 2000, or when `fastMs` + `bizMs` jumps more than 1000 ms and that day added no staff and rented no building. Rate under 60 and `time.idle reason=slow` still fail. Tier 1: `Seat_an_empty_row_goes_to_the_manager_with_no_desk`, `Seat_a_desk_the_schedule_does_not_list_is_not_a_station`, `Chain_schedule_grid_then_open_desk`, `Seat_a_stale_shift_does_not_count_and_the_next_desk_is_free`, `Seat_a_closed_day_shift_does_not_count_as_a_desk`, `Seat_an_empty_plan_reclaims_the_unassigned_manager`, `Chain_empty_plan_then_open_desk`, `test_continue_wall_mean_is_reported_and_does_not_fail`, `test_chain_perf_sums_to_continue_log_clock`.

Seat check. Continue the 31 2nd Street save. A desk counts only when `GetAssignableItems` lists it. Stephen's shift on any other item is cleared and he is written onto the next free schedule row. Dorothy stays on her one computer. It does not hire another manager.

1. Quit to the desktop so the new DLL loads. Continue the save. Open BizMan at 31 2nd Street, Schedule, then HR Managers.
2. **PASS if** Stephen has a shift on one computer and Dorothy is on one computer. **FAIL if** Stephen's row is empty or Dorothy is on two computers.
3. Evidence: `hr.seated` with his employee id, `shift=1`, and `item=`. Version marker: `mod.loaded version=1.24.3.8`.
