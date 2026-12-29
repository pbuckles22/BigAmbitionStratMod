# 07 — Analytics and monitoring (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. Index: [INDEX.md](INDEX.md). Logistics clocks and cover live in [04_logistics_and_factories.md](04_logistics_and_factories.md). Soak PASS doctrine stays in [TEST_PLAN.md](../../../TEST_PLAN.md) and [06_soak_milestones_and_copilot.md](06_soak_milestones_and_copilot.md).

**Stories:** **10.6a.4g** (clock, `openHour` latch, StockTrace grain), **10.6a.4h** (hub monitor), **10.7d.1** (offline M1–M11 view). Later stories inherit this file.

**Accepted 2026-12-28** from the dropzone analytics and telemetry pack. Runtime JSONL, a second runtime log, production `manual_clear`, and an extra 28-hour cover multiplier are rejected.

Every autonomous decision is explainable from `%LocalAppData%\ChaoticCEO\ceo.log`. Units and cash stay conserved. Failures are visible before a store opens dry. Capture stays inside the `Check-SoakWall` budget.

---

## One sink

`ceo.log` is the only runtime evidence sink. Named lines on that file are the source of truth. `routes.csv` and `warehouses.csv` are disposable human views written **after** mutators settle.

JSONL streams, `runs/<run_id>/` folders, and a **4h** foreign-SKU bug file are **offline derived views** parsed from `ceo.log`. C# does not write a second runtime log.

---

## Twelve laws

1. **No feature ships blind.** Production policy, bridge, planner, or game-state mutation emits boundary state, intent, flow, and failure on `ceo.log`.
2. **Atomic before aggregate.** Log `entity × sku × phase × time`. Family totals and daily rollups are query outputs.
3. **Append-only history.** `ceo.log` appends. Overwrite-in-place CSVs are convenience views, never the audit trail.
4. **One canonical identity.** Join on `node_id` / `item_id` (`ba:street_fifthavenue 57`, `ba:itemname_paperbag`). Display names are metadata.
5. **Explicit zeroes.** If a node expects, routes, or previously held a SKU, emit `amount=0`. Missing rows mean the SKU never participated.
6. **Four truths stay separate.** State, intent, flow, and unmet do not share one ambiguous line.
7. **Causal lineage.** **10.6a.4g** may omit `decision_id`. **10.6a.4h** or a later story links forecast to mutation, including explicit no-action.
8. **Provenance.** Each load writes one `run.manifest` line: version, dirty flag, checkpoint, load day, and inherited anomalies.
9. **Post-settlement snapshots.** End-of-phase state and CSV views run after mutations and prunes settle.
10. **Leading runways.** Availability gates have a paired leading indicator (runway days vs lead time) before open hits `0`.
11. **Domain-agnostic names.** Do not invent flagship-only or paper-bag-only log families. New stores, hubs, factories, and contracts reuse the same grain.
12. **Bounded overhead.** Capture at discrete phase boundaries and mutations. No per-frame polling. Stay green on `Check-SoakWall` (Day 2+ mean `<= 13.0s`, no `time.idle reason=slow`).

---

## Six planes on `ceo.log`

| Plane | When | Named-line examples |
| --- | --- | --- |
| 0 Manifest | Once per boot / load | `run.manifest` |
| 1 Registry | Load + topology change | node role, `PaperBagSource`, pallet / stop caps |
| 2 State | `load`, `02:00` truck settled, `openHour` open, `22:00` close, `post_roll` | `hub.stock`, `store.stock`, `store.register` with `hour` + `phase` |
| 3 Intent | Plan write, hold, cap skip, prune | `route.plan`, `restock.ordered` split into start / refresh / zeroed / held |
| 4 Flow | Exact hook preferred | `import.sku.delivered` at `08:00` arrival; `truck.load` / `truck.stock` inside `02:00` `DoAllWarehouseDeliveries` |
| 5 Unmet | Dry open, missed drop, held gate | `retail.open` only at `hour == openHour` (e.g. `08:00` for flagship retail); foreign-SKU alerts after load |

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

---

## Checkpoint hygiene

Named `cp_*` files write once. Never overwrite a golden checkpoint in place.

At `phase=load`, inherited leftovers such as `cp_04` Gym Hub `paperbag=9` are tagged `inherited_orphan`. Leave that cargo in place. Production `manual_clear` is a No-Cheats violation. Flag only **new** post-load foreign stock. Do not remint `cp_04_wh_retail` to hide the orphan pile.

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

## Staged rollout

1. **10.6a.4g:** `openHour` latch, hour/zero rows, exact `02:00`/`08:00` hooks, `restock.ordered` split, post-`DropFeeds` `routes.csv` refresh, asymmetric failover, temporary vanilla wholesaler bridge.
2. **10.6a.4e** re-soak, then **10.6a.4d**, then **10.6a.4h** hub monitor. **4h** writes the foreign-SKU bug file offline from `ceo.log` and rebalances only if the data proves a move.
3. Later: `decision_id`, offline mass-balance residual, five-state judge, `Check-SupplyTrace.py` as a gate.

Do not log per-frame. Do not hardcode flagship paper-bag stream names. Do not remint `cp_04` for the inherited Gym Hub pile.
