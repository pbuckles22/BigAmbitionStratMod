# 07 — Analytics and monitoring (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. Index: [INDEX.md](INDEX.md). Logistics clocks and cover live in [04_logistics_and_factories.md](04_logistics_and_factories.md). Marketing gates live in [01_cash_first_and_finance.md](01_cash_first_and_finance.md). Soak PASS doctrine stays in [TEST_PLAN.md](../../../TEST_PLAN.md) and [06_soak_milestones_and_copilot.md](06_soak_milestones_and_copilot.md).

**Stories:** **10.6a.4g** (clock, `openHour` latch, StockTrace grain), **10.6a.4i** (marketing peak + evidence), **10.6a.4d** (factory raw Available cap + clip evidence), **10.6a.4h** (hub monitor), **10.6d.1–.3** (DREAM audit, cleanup, upgrade), **21.0.2** (writer lock), **10.7d.1** (offline M1–M11 view). Later stories inherit this file.

**Accepted 2026-12-28** from the dropzone analytics pack, then updated the same day from the DREAM logging answers. **Accepted 2026-12-29** loan / working-capital telemetry answers add `*.capped` evidence. Production `manual_clear` and an extra 28-hour cover multiplier stay rejected. A second prose runtime log stays rejected. Sacred **07** stays this file.

**Accepted 2026-12-31** docs-only fold of dropzone items 8 and 9. Those files stay transient. Plane 5 records the shipped hour-8 `g2` stall latch. Staged rollout lists landed stories through **21.1.5**. Legal `cover` holds still fail `mktMissFloor` until a later `skip=cover` story.

Every autonomous decision is explainable from `%LocalAppData%\ChaoticCEO\ceo.log`. After **10.6d.3**, atomic SKU rows may live in `trace/` while decision lines stay on `ceo.log`. Units and cash stay conserved. Failures are visible before a store opens dry. Capture stays inside the `Check-SoakWall` budget.

---

## Prose sink and machine sidecars

`ceo.log` is the only prose / human-readable runtime event log and the live soak path for `Judge-Soak.py`, `Walk-Soak.py`, and `Report-Progress.py`. Named lines on that file are the narrative audit trail. `routes.csv`, `warehouses.csv`, `statements.csv`, and `telemetry.csv` stay disposable views.

**Writer lock (21.0.2).** Link is the sole writer of `%LocalAppData%\ChaoticCEO\` (`ceo.log`, `trace/`, `analytics/`, `telemetry.csv`, and `crash/`). Brain owns telemetry, analytics, and DREAM compute in memory and returns pre-formatted rows over HTTP. Brain does not write `%LocalAppData%` or `%Temp%`. Optional daemon diagnostics stay beside `Brain.exe` and are not soak evidence.

Steady-state AppData flushes move onto a background writer thread inside Link (`IsBackground = true`, draining a `ConcurrentQueue` of pre-formatted lines and sidecar rows, touching no Unity APIs). The drain is bounded on `day.rolled`, `crash.caught`, and `OnUnloadAsync`. The Unity main thread does not do those disk writes. **21.1.2** shipped that writer on **1.28.2**.

This lock is not a speed proof. Post-split day time and `modMs` stay unmeasured. Schemas above stay the same.

C# may write **machine-readable sidecars only**:

| Tier | Path | Role | Runtime re-read |
| --- | --- | --- | --- |
| T1 | `%LocalAppData%\ChaoticCEO\ceo.log` | Lifetime prose narrative, soak evidence | Never on ticks |
| T2 | `trace/day-NNNN.jsonl` (+ `trace/pinned/`) | Rolling forensic input bags | Never |
| T3 | `analytics/` (`store_daily.csv`, `dream_decisions.jsonl`) plus additive `telemetry.csv` | Compact DREAM summaries | Never |
| T4 | `crash/` flight dump | Failure / alarm flush only | Never |

Keep the existing `%LocalAppData%\ChaoticCEO\games\<n>\` archive layout. Do not migrate or break those folders. Nest `trace/` and `analytics/` beside that run’s log only when the upgrade story lands. Root `ceo.log` and root `telemetry.csv` stay the compat paths.

JSONL is forensic telemetry, not a second prose log. **10.5-backlog** stays an offline `Report-Progress.py` view. A **4h** foreign-SKU bug file stays an offline parse until the sidecar upgrade.

**DREAM** means **Data Rules Everything Around Me**: an offline, read-only look-back pipeline over compact T3 summaries. It scores d+1 / d+7 outcomes. It does not write the Brain. T2 is only for a flagged day still inside the 7-day window, or an auto-pinned day.

Through Phase D, StockTrace grain stays on `ceo.log`. After **10.6a.4h**, the upgrade story may move atomic SKU × hour × phase rows, with explicit zeroes intact, into T2. T1 then keeps evidence-bearing decision lines and compact anomaly summaries. Never drop explicit zeroes.

---

## Twelve laws

1. **No feature ships blind.** Production policy, bridge, planner, or game-state mutation emits boundary state, intent, flow, and failure on `ceo.log`.
2. **Atomic before aggregate.** Log `entity × sku × phase × time`. Family totals and daily rollups are query outputs. Through Phase D those atomic rows stay on `ceo.log`.
3. **Append-only history.** `ceo.log` appends. Overwrite-in-place CSVs are convenience views, never the audit trail.
4. **One canonical identity.** Join on `node_id` / `item_id` (`ba:street_fifthavenue 57`, `ba:itemname_paperbag`). Display names are metadata. A slug alias, if ever needed, is secondary only.
5. **Explicit zeroes.** If a node expects, routes, or previously held a SKU, emit `amount=0`. Missing rows mean the SKU never participated.
6. **Four truths stay separate.** State, intent, flow, and unmet do not share one ambiguous line.
7. **Causal lineage.** **10.6a.4g** may omit `decision_id`. **10.6a.4h** or a later story links forecast to mutation, including explicit no-action.
8. **Provenance.** Each load writes one `run.manifest` line: version, dirty flag, checkpoint, load day, and inherited anomalies.
9. **Post-settlement snapshots.** End-of-phase state and CSV views run after mutations and prunes settle.
10. **Leading runways.** Availability gates have a paired leading indicator (runway days vs lead time) before open hits `0`.
11. **Domain-agnostic names.** Do not invent flagship-only or paper-bag-only log families. New stores, hubs, factories, and contracts reuse the same grain.
12. **Bounded overhead.** Capture at discrete phase boundaries and mutations. No per-frame polling. Stay green on `Check-SoakWall` (Day 2+ mean `<= 13.0s`, no `time.idle reason=slow`). From **1.25.42** that mean is judged once over the full window: Day-1 and phase-close keep days 2–6 at `<= 13.0s`; checkpoint mini-wins use six post-load samples at `<= 13.40952s`. Day-1 and phase-close mean `modMs` stays at or under **2677.52**. Checkpoint mean `modMs` stays at or under **3137.65**. Two days in a row over **20 s** fail as a stall. Older logs keep the n=3 mean over **13.0 s** rule.

---

## Evidence and health laws

1. **No verdict without evidence.** Every `*.held`, `*.skipped`, `*.capped`, `*.denied`, `*.canceled`, or `*.missed` line prints the left-hand and right-hand values of the predicate. Marketing lands first on **10.6a.4i**. Factory raw clip evidence lands on **10.6a.4d**. Other domains follow as they are touched.
2. **No stubbed zero.** An unwired health metric emits `na` or `unwired`. Hardcoded `0` is a defect.
3. **Tag derived vs authoritative sources.** When a proxy sits beside ground truth, log both and tag `peakSrc=`.
4. **Dedup decision lines only.** Within one in-game day, emit `(event, store, reason)` once and count repeats as `suppressed=N`. StockTrace still writes the full phase snapshot, including explicit zeroes.
5. **Do not rewrite every existing `ceo.log` line** on the first marketing story. Add evidence fields on touched lines. Full `schema=` / `run_id=` / `ts_utc=` join keys land on new T2 / T3 files in the upgrade story.
6. Dropzone example rows, including `district=midtown` for Clothing Store 57, placeholder spawn arrays, and illustrative `$510,000` jewelry-machine figures, are schema shapes only. They are not live facts.

---

## Factory raw and loan telemetry

Join keys stay `ba:street_*` and `ba:itemname_*` (`ba:street_fourthstreet 46`, `ba:itemname_uncutgemsexpensive`). Display names are metadata.

**10.6a.4d** writes T1 only. When a factory raw buy is clipped, print `avail`, `need`, `reserve`, and `rawCapBy`, plus live `debt` and `loanPayDay` when those reads exist. `rawCapBy` is one of `none`, `cash_reserve`, `pallet_space`, `burn_cap`, `mov`, `debt_limit`. Map today's `cap=cash` to `cash_reserve` only when reserve / `Money.Available` binds. Leave `debt_limit` unused until a loan path refuses on bank headroom.

`loan.skipped` with `reason=`, live payments, and reserve lands when the loan path is next touched. Until then keep `loan.taken` / `capex.held`.

T2 `money.eval`, additive `telemetry.csv` debt / reserve columns, and `dream_decisions.jsonl` `raw_capped` / `loan_skipped` rows wait for **10.6d.3**. DREAM may later join Day `d` throttles against `d+1` / `d+7` margin vs interest. It does not write the Brain.

---

## Marketing peak and miss counters

Doctrine **01** still owns the campaign gates: G1 and G3, peak strictly below **90%** of usable capacity, daily cost under **50%** of projected gain, cheapest **97%+** mix. Hold when `peak >= floor90`. Law Firm peak **45** on a **50**-cap lot stays a hold.

**10.6a.4i** reads yesterday completed visits from `hourReports`. Spawn demand is legal only when no completed `hourReports` exist, and that fallback is tagged `peakSrc=spawn_fallback`. Confirm Day 1 / reopened / zero-hour `hourReports` in `.decompiled` on that story. Keep live fitted `customerCapacity` unless a store proves register or fixture cap is the tighter bottleneck. On **1.25.33**, `mktMissFloor` uses the lower of fitted and staffed-register capacity (5th Avenue 57: 20 staffed vs 75 fitted). The campaign start gate and `mktMissCap` keep fitted. `reason=cover` prints `dailyCost` and `gain`.

Customer-store health uses two counters. HQ, factory, and hubs are excluded.

- `mktMissFloor`: promotion below the **97%+** cliff **and** actual peak `< ceil(0.90 × usable)`. `health.check` fails when this is `> 0`.
- `mktMissCap`: promotion below the cliff **and** actual peak `< min(fitted, building)`. This is a warning / DREAM field, not the fail gate.
- `skip=supply_runway` (**10.6a.4j**): a store held on `reason=supply_runway` while its pre-sized Monday import is pending logs `marketing.usable ... miss=false skip=supply_runway` and does not count toward `mktMissFloor`. The skip ends on the day that import's Tuesday truck is due. It is fixed when the hold starts and does not extend.
- `skip=g1` / `skip=g3` / `skip=zero_sales`: Doctrine **01** never launches on a closed, unstaffed, or zero-sales store-day. Those nights log `marketing.usable ... miss=false` with that skip and do not count toward `mktMissFloor`. Night skip scores yesterday: a selling store-day never skips `g1` or `g3`, and a register store uses yesterday served-register cap rather than whether a cashier is on duty at the later pulse. Campaign G3 for a register store uses today's posted register cover. A selling staffed store with promo under **97** and peak under the staffed floor still fails, including a legal `cover` hold.
- A **95%** screen may be logged as information. It does not replace `Marketing.Cliff = 97`.

On the **1.25.32** Day 90 audit, `mktMissFloor=1` (5th Avenue 57) and `mktMissCap=3` (5th Avenue 57, 21 Broadway, Gym 15). Gym 15 peak **29** vs floor **27** is not a start miss.

Clothing Store 57 completed visits only in hours 08–14 while `retail.open` reports 8–22 is a separate harvest after the marketing fix (**10.6a.4j**). Re-verify district and hours from the live save on that follow-up.

---

## Six planes on `ceo.log`

| Plane | When | Named-line examples |
| --- | --- | --- |
| 0 Manifest | Once per boot / load | `run.manifest` |
| 1 Registry | Load + topology change | node role, `PaperBagSource`, pallet / stop caps |
| 2 State | `load`, `02:00` truck settled, `openHour` open, `22:00` close, `post_roll` | `hub.stock`, `store.stock`, `store.register` with `hour` + `phase` |
| 3 Intent | Plan write, hold, cap skip, prune | `route.plan`, `restock.ordered` split into start / refresh / zeroed / held |
| 4 Flow | Exact hook preferred | `import.sku.delivered` at `08:00` arrival; `truck.load` / `truck.stock` inside `02:00` `DoAllWarehouseDeliveries` |
| 5 Unmet | Dry open, missed drop, held gate | `retail.open` only at `hour == openHour` (e.g. `08:00` for flagship retail); post-truck `store.health` (`g2` stock proof) and `g2` `Stall` scoring also latch at that hour; a pre-truck midnight `0` is never a `g2` stall strike; foreign-SKU alerts after load |

`basis=hook_exact` beats `inferred_delta`. Judges never treat an estimate as an exact hook.

Every logistics snapshot records `day`, `hour`, and `phase`. `store.stock` and `hub.stock` do not share an ambiguous `when=open` tag across hours.

---

## Four monitoring layers

Evaluate bottom-up. A profit KPI is meaningless if integrity failed.

1. **Integrity.** Per node, SKU, and interval: on-hand after = on-hand before + in − out − sold − consumed. Residual `0` when flow is `hook_exact`. Mass-balance residual checks stay **offline** until **02:00** / **08:00** hooks are exact. They are not a **4g** ship gate.
2. **Availability.** Every open store holds `> 0` of each required SKU at `openHour` (e.g. `08:00` for flagship retail). Gym Hub keeps `PaperBagSource = false`. A load-day `soak.judge` sales line is a checkpoint, not Day 2+ PASS.
3. **Runways.** Warn when cover days are shorter than inbound lead time. Flag hub stock with no outbound route for `>= 2` days unless it is staging toward `RebalanceReady`.
4. **Economics and wall time.** Sales, cash headroom, and `Check-SoakWall`.

**10.6a.4g** keeps current pass/fail exit codes and adds explicit fail reasons only. Five-state `INVALID` / `PENDING` / `WARN` and `Check-SupplyTrace.py` as a blocking **4g** gate stay later.

Load-day sales stay distinct from Day 2+ pass. Missing samples are not PASS.

---

## Cover math

Stage 2–4 store shelf target stays Smart Delivery `ceil(7 × 1.15 × daily)`. Import Hub buy cover stays `ceil(8.25 × daily)`. Do not stack a 28-hour multiplier on those targets. Monday `08:00` inbound is Tuesday `02:00` truck supply; detail lives in **04**.

Demand used for cover skips closed days and tags stockout-censored opens so a dry morning does not shrink the next buy.

**Step-change projection evidence (10.6a.4j).** When `DemandProjection` uncensors or scales burn (`projBurn > rawBurn`), the decision line (`restock.ordered`, `contract.bridge`, `route.refreshed`) carries `rawBurn`, `projBurn`, and `scaleReason=censored|capacity|marketing`. The fields are domain-agnostic. `restock.ordered` sums the rows of its family. `route.refreshed` records an in-place spoke target change (`from`, `target`). The sizing law lives in [04](04_logistics_and_factories.md) Rule 7.

---

## Checkpoint hygiene

Named `cp_*` files write once. Never overwrite a golden checkpoint in place.

At `phase=load`, inherited leftovers such as `cp_04` Gym Hub `paperbag=9` are tagged `inherited_orphan`. Leave that cargo in place. Production `manual_clear` is a No-Cheats violation. Flag only **new** post-load foreign stock. Do not remint `cp_04_wh_retail` to hide the orphan pile or the marketing finding.

A live soak FAIL becomes a named Tier 1 fixture before the next ship.

---

## 4g StockTrace grain

**10.6a.4g** maps this file onto existing StockTrace lines:

- `hour` + `phase` on every snapshot
- explicit `0` rows for expected SKUs
- canonical `node_id` / `item_id` on StockTrace lines; display names stay secondary
- per-SKU `import.sku.delivered` at `08:00` arrival
- in-flight `truck.load` / `truck.stock` inside the `02:00` dispatch
- `restock.ordered` split into start vs refresh vs zeroed vs held
- one `run.manifest` line at load
- refresh `routes.csv` after `DropFeeds`
- targeted pause / failover / wholesaler-bridge lines

Full generic `edge_diff` across every `ConnectBridge` mutator is **10.6a.4h**.

---

## Retention defaults (upgrade / cleanup stories)

These defaults wait for **10.6d.2** / **10.6d.3**. They are not a Phase D ship gate.

| Key | Default | Rule |
| --- | --- | --- |
| `traceKeepDays` | 7 completed in-game days | Purge older `trace/day-NNNN.jsonl` at `day.rolled` |
| `traceMaxPinnedDays` | 10 | Auto-pin on `health.check` fail, alarm, or `mktMissFloor > 0`. Keep first 3 onset days + last 7 |
| `ceoLogDayBudgetKB` | 5 | WARN only after StockTrace detail has moved and a live baseline exists. Never a Judge-Soak FAIL before that |
| `runsKeepRealDays` | 14 | Un-blessed inactive runs |
| `analyticsCompressDays` | 14 | Gzip inactive T3 files |
| `totalDiskCapMB` | 500 | Warn before purge. Never touch the active run, a blessed run, an open soak, an unharvested FAIL, or a named `cp_*` investigation |

Cleanup archives first (`.log.gz` + SHA-256 index). Logging must never crash the simulation.

Audit order after the upgrade: T3 summaries, then T1 `ceo.log`, then T2 trace, then `.hsg` last. A save crack that finds an unlogged field opens a ticket to add that field.

---

## Staged rollout

1. **10.6a.4g** landed: `openHour` latch, hour/zero rows, exact `02:00`/`08:00` hooks, `restock.ordered` split, post-`DropFeeds` `routes.csv` refresh, asymmetric failover, temporary vanilla wholesaler bridge.
2. **10.6a.4e**, **10.6a.4i**, **10.6a.4j**, **10.6a.4d**, and **10.6a.4h** landed. **4h** writes the foreign-SKU bug file offline from `ceo.log` and rebalances only if the data proves a move.
3. **10.6d.1**, **10.6d.2**, and **10.6d.3** landed: live-log audit, archive / compact / clean, LogRouter, 7-day T2 purge, `store_daily.csv`, additive `telemetry.csv` debt / reserve columns, `money.eval`, Judge-Soak evidence gates, and the offline DREAM loader.
4. **10.6a.5** and Epic **21** through **21.1.5** landed. Next is **21.1.6** post-split speed proof. **10.6a.6** stays after that proof.
5. Later: `decision_id`, offline mass-balance residual, five-state judge, `Check-SupplyTrace.py` as a gate.

Do not log per-frame. Do not hardcode flagship paper-bag stream names. Do not remint `cp_04` for the inherited Gym Hub pile. Docs-only cement of this file does not bump the public version.
