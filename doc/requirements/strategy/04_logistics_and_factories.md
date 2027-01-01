# 04 — Logistics and factories (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. Index: [INDEX.md](INDEX.md). Observability grain lives in [07_analytics_and_monitoring.md](07_analytics_and_monitoring.md). Stage 1 burn math is absorbed below; [logistics_stocking_strategy_1_5x_buffer_2_open_day_moving_average.md](logistics_stocking_strategy_1_5x_buffer_2_open_day_moving_average.md) is history.

**Stories:** **10.5e.1–.5**, **10.5f.1–.5**, **10.5-rb.1–.3**, **10.6a–c**. Factory raw Available cap and clip evidence: **10.6a.4d**.

**Accepted 2026-12-29** from the loan / working-capital answers. Dropzone files stay transient.

**Accepted 2026-12-31** docs-only fold of dropzone items 5 and 8. Those files stay transient. Law 4 matches Rules 3 and 7.4. Rule 4 records the shipped hour-8 `g2` stall latch.

---

## Supply-chain evolution

Stage 2 (3–5 stores) can run one warehouse per broad family (food / specialty / durables). That topology hits a hard wall in Stage 3–4: Clothing, Jewelry, and Electronics competing for the same 8-stop Freight Truck and mixing unrelated SKUs.

**Stage 3–4 target:** Peter’s **two-tier hub-and-spoke**:

1. **One Central Import Hub** — large 2-bay Industry City building (P1–P3 ~2,184 m² or Q1–Q3 ~2,610 m²). Every Purchasing Agent points here (**1 PA per Importer**; up to 8 agents across harbor piers).
2. **One Distribution Hub per business type** — cheap 1-bay H1–H3 (~690 m², ~$300/day). One flagship per district × 7 districts = 7 stops; one Freight Truck T1 at 100% Logistics Manager skill reaches **8** stops.

---

## Phased warehouse, fleet, driver, importer

### Stage 1 (Days 1–14)

No warehouses. Zero-logistics Gyms. Optional direct Wholesaler for drinks or a starter goods store only when needed.

Stage 1 wholesaler sizing matches shipped **14.2** / **14.15** and live `Wholesaler.Cover`. The retired `1.5x` note is history and does not override this block.

- Burn is the average units sold on the last **LookbackOpenDays = 2** completed open days. Closed Sundays and `0`-customer days are skipped. No open-day history uses **SeedBurn = 25**, or **PaperBagSeedBurn = 50** for `ba:itemname_paperbag`. An open day that sold none of the item stays at **MinBurnFloor = 5**.
- A gap of 1 is sized as **DefaultGapDays = 2**. A gap of 2 or 3 stays when units on hand still cover burn × gap × **1.5**. A thinner shelf pulls that truck to tomorrow. The truck-pull check stays burn × gap × 1.5. Target stock is the stand floor plus `ceil(burn × SalesWindowMultiplier = 2)`. Retail floor is **RetailStands = 2** × **StandCap = 100**. Paper-bag floor is **RegisterCap = 1000**.
- Order amount is that target minus units on hand, at least **MinReplenishAmount = 10**. **HARD LOCK:** Cover never clips the buy line to free space. Free space only decides `FixtureFull` / ordering a storage shelf. A closed Sunday does not push `nextDeliveryDay` out.
- Never sign a contract on an unfurnished bare lot.

Stage 2–4 cover does **not** use this Stage 1 gap math. Store shelves use Smart Delivery `ceil(7 × 1.15 × daily)`. Import Hub buy cover uses `ceil(8.25 × daily)`.

### Stage 2 (Days 15–25)

- Rent first **2-bay I1/I2/I3** (~1,292 m², ~$700/day) in Garment, Murray Hill, or Industry City. Ignore foot traffic.
- Warehouse rent needs no Business School diploma on Build 3682 (**10.5e.1**). `ba:businesstype_warehouse` has `courseRequired` `Undefined`. Complete **Product Manufacturing** before Factory #1 (**10.6a.2**).
- Stamp a full-capacity pallet blueprint on Day 1 (**10.5e.3**). Do not add dynamic mid-run 10-shelf expansion. Confirm the Build 3682 Installation Firm / blueprint call on that story. Pallet shelves ($2,500; **60 boxes** each vs 16 on Storage Shelf).
- Trigger warehouse only when the first **non-gym retail** path needs it — story **10.5e.2**. Warehouses never count toward rival war triggers.

### Stage 3–4

Split into Import Hub + per-type Distribution Hubs as above. Hire/seat Logistics Manager (**1 per warehouse/factory**) and Purchasing Agent (**1 per importer**) — stories **10.5f.1** and **10.5f.2**.

### Vehicles

| Vehicle | Price (+$5k delivery) | Boxes | Stops (base → 100% LM) | Min driver skill | Use |
| --- | ---: | ---: | --- | ---: | --- |
| Mersaidi Dash | $48,500 | 24 | 2 → 4 | 50% | Temporary Stage 2 bridge only |
| Vord Courier D500 | $72,500 | 40 | 3 → 6 | 75% | Interim while drivers train |
| **Freight Truck T1** | **$98,000** | **60** | **4 → 8** | **95%** | **Standard for every hub & factory** |

Order T1 from General US Trucks (1 7th Ave) with $5,000 warehouse delivery (~2h). Train drivers to **100%** (under ~80% crash risk). Driver schedules overlap store open hours. Train Logistics Managers to 100% (stops 4→8). Train Purchasing Agents to 100% for lower import unit costs.

### Five operational laws

1. **Smart Delivery:** recurring 7-day burn × **1.15** top-ups; order Target − WarehouseOnHand. Do not stack a 28-hour multiplier on top of `7 × 1.15` or Import Hub **8.25**.
2. **Monday 08:00 cash & shelf lock:** Importers charge 100% of invoice and verify free pallet slots at 08:00 on arrival — $1 short cancels the week. That cancel clock is **08:00**, not **02:00**. Pending import invoices due within 48h live inside `Money.Reserve` once; do not subtract them a second time beside Reserve. Factory raw buys and those Monday imports clip on `Money.Available`, not `Money.SpendRoom`. **DaySpend** = 25% stays a CapEx haircut. Tier 0 never borrows for that continuity spend.
3. **Rank destinations highest-profit first:** LM delivers Stop 1→8; Midtown / Hamptons / Lower Manhattan flagships first.
4. **Split high-volume SKUs across importers;** suppress bullwhip via uncensored `DemandProjection` (Rule 7) so dry or hub-lag days never shrink targets, while upward `stockTarget` refreshes still run every cycle per Rule 3.
5. **Zero-downtime handover:** never remove a store’s Wholesaler line until its hub holds ≥ **RefillDays** (**7**) of physical stock on an active truck route. A temporary vanilla wholesaler bridge may re-attach only while every eligible hub has `< 1` day usable stock before the next `02:00` truck and the shelf will hit `0` before the next post-import `02:00` cycle. Drop that bridge again when the assigned hub holds `DropReady` / `RefillDays`.

### Build 3682 clock and hub laws (2026-12-28)

Vanilla clocks stay in engine code. `GetNextDeliveryDay()` returns next Monday. Factory and warehouse dispatch run at **02:00** (`DoAllWarehouseDeliveries`). Importer delivery is **08:00**. Confirm symbols in [game-api.md](../game-api.md).

**Rule 1 — Clock.** `00:00` planner pulse; `02:00` warehouse truck; Monday `08:00` importer arrival; daily `08:00` store open. Only stock physically inside the hub before `02:00` can move that day. Monday `08:00` inbound is Tuesday `02:00` truck supply and Tuesday `08:00` store supply. At Monday `02:00`, usable hub stock is physical on-hand only.

**Rule 2 — Asymmetric hub hysteresis.** Keep a spoke on Import Hub until the typed hub holds `≥ 7 × daily` while Import Hub is healthy. Emergency failover: if `ImportHubOnHand < 1 × daily` **and** `TypedHubOnHand ≥ max(1 × daily, ImportHubOnHand)`, switch the spoke to the typed hub. Still block a remnant pile `< 1 × daily` (the `9`-bag case). Never feed Import Hub → Typed Hub if that transfer would drop Import Hub below Monday `02:00` / active-store cover while those stores still pull from Import Hub. Gym Hub keeps `PaperBagSource = false`.

**Rule 3 — Recovery before `02:00`.** When a live spoke is `reason=short`, still refresh `stockTarget` and re-run `RankPlans`. Then apply Rule 2. Then attach the temporary wholesaler bridge from law 5. No new hub topology.

**Rule 4 — Observation timing.** `retail.open`, post-truck `store.health` (`g2` stock proof), and `g2` `Stall` scoring latch at actual store open (`hour == openHour`, e.g. `08:00` for flagship retail) after `02:00` deliveries settle. A pre-truck midnight `0` read is never the day's open or a `g2` stall strike. Midnight `StoreHealth.DumpDue` still writes morning health before marketing; only the `g2` stall and unstocked refreshes wait for hour 8.

**Rule 5 — Collection gaps.** Emit explicit `0` rows in `hub.stock`. Capture `import.sku.delivered` on the `08:00` arrival hook. Capture `truck.load` / `truck.stock` inside `02:00` dispatch. Stamp `hour` + `phase` on every snapshot. Split `restock.ordered` into start / refresh / zeroed / held. Refresh `routes.csv` after `DropFeeds`. Grain detail: [07](07_analytics_and_monitoring.md).

**Rule 6 — One logistics canon.** Stage 1 formulas above plus Rules 1–5 live in this file. Factory order, hub topology, and story IDs in the sections below stay.

**Rule 7 — Step-change and uncensored demand (10.6a.4j).** Never size supply from raw, stockout-censored, or pre-expansion sales. Every supply consumer (wholesaler bridge, `StoreConnect` spoke targets, `Restock` weekly imports, and hub feeds) reads `DemandProjection.ProjectedDaily(...)` in place of raw single-day `LatestSales`.

1. **Stockout uncensoring.** An open day is censored when it ended at `0` units of the SKU or `0` paper bags, or served fewer hours than scheduled. Extrapolate it as `ceil(sold × scheduledHours / servedHours)` and floor it at the most recent uncensored open day. A dry day never shrinks the next order. `hourReports` omit quiet hours, so served hours end early only on a stockout day.
2. **Schedule and capacity scaling.** When planned open hours or staffed register-hours exceed the baseline day's, scale burn by that ratio, bounded by building and register throughput. The ratio is never below `1`.
3. **Marketing lift.** For an active campaign, or one queued behind `supply_runway`, multiply burn by `(promotionBase + 0.75 × targetPromo / 100) / (promotionBase + 0.75 × baselinePromo / 100)`, never below `1`.
4. **Rule 3 and law 5 every cycle.** Refresh `stockTarget` on existing spokes even when the hub is `reason=short`. Evaluate `TypedHub.NeedWholesalerBridge` over the full horizon to the next post-import `02:00` truck, at `00:00` and again after the truck at `08:00`.

**Expansion waits for stock.** Adding staffed hours or registers uses the same runway test as [01](01_cash_first_and_finance.md) gate 5. When importer-only stock cannot carry the expanded burn to the next post-import truck, keep the current seats, log `reason=supply_runway`, and size the next Monday import for the queued expansion. Expand once the stock is there. After today's `02:00` truck has left, the shelf alone must cover today's expanded burn. The hold never excuses a dry or zero-sales day.

---

## Factory strategy

Complete the **Factory** Business School course (**10.6a.2**) before Factory #1. Stamp a golden factory blueprint on Day 1 (**10.6a.3**); do not procedurally place machines mid-run. Avoid factories in Stage 1. Launch Factory #1 when:

- Liquid cash ~**$1.5M–$2.0M** above 7-day reserve + Monday import obligations
- HQ Purchasing, Logistics, and HR are clean
- Scaling into high-ticket retail (Jewelry, Electronics, Clothing) where manufacturing undercuts rival wholesale floors

### 1.0 corrections vs old EA guides

- Factory Worker skill **does** raise hourly output (e.g. Expensive Jewelry 15→30/hr at 100%). Bind factory workers to HR training.
- Overflow auto-export works by listing the finished-goods Importer as the factory LM’s **last** destination with a huge target.

### Build order

Default order is **Expensive Jewelry → Electronics → Expensive Clothing**. Clothing moves first only when 3+ Clothing flagships are already live.

1. **Factory #1 — Expensive Jewelry:** Uncut Gems + Metal Band (Maritime Freight, Pier 7); ~$510k machines. Highest profit per workstation-hour. Bind workers to HQ HR training toward 100% skill.
2. **Factory #2 — Electronics** (Headphones / ZanaMan Phone / Smartwatch): own dedicated I1/P1/Q1; 8–10 component BOM needs heavy pallet space (~$500k).
3. **Factory #3 — Expensive Clothing:** one raw input, ~$480k per line. Lower retail profit per workstation-hour than jewelry or phones.
4. **Cinema snacks are imported** (Popcorn, Cotton Candy, Slushie) for 1¢ starvation attacks. Manufacture them only if multi-cinema ownership hits importer volume caps. A snack line is not an early factory.

Register each factory warehouse as business type **Factory**. I1–I3 for starters; P/Q Industry City for multi-line. Pack machines densely with clear aisles; amenity corner (fridge, couch, cooler, cleaning). Staff 24/7 with 4 FT × 6h = 42h/wk.

### Factory raw cash lock (**10.6a.4d**)

`FactoryFit.SizeRawOrder` sizes the weekly buy from recipe burn × scheduled open hours minus on-hand, then clips to `Money.Available`. **10.6a.4d** keeps that clip so Monday **08:00** cannot leave cash under reserve. Live **1.25.27** day 85 Pier 7 invoice `729466` left cash `27667.69`; day 86 `cashBelowReserve=1`.

When the buy is clipped, T1 evidence prints `avail`, `need`, `reserve`, and `rawCapBy`. Map today's `cap=cash` to `cash_reserve` only when reserve / `Money.Available` binds. `rawCapBy` values: `none`, `cash_reserve`, `pallet_space`, `burn_cap`, `mov`, `debt_limit`. Leave `debt_limit` unused until a loan path refuses on bank headroom. Join keys stay `ba:street_*` and `ba:itemname_*`. Grain: [07](07_analytics_and_monitoring.md).

Accepted **2026-12-29** for **10.6a.4d**: that breach came from sizing Monday's reserve on Sunday's costs while offices were closed (reserve `28780` on day 85, `172200` on day 86). The raw buy takes the costliest of the last seven completed days as its daily cost. Other pending covers every other import invoice due within 48h, including other lines on the same Pier 7 contract; only the raw lines being resized are left out. A clipped target allows for stock burned before 08:00. Walk-Soak `factory_raw_cap` requires `cashBelowReserve=0` every day and raws > 0 after Monday delivery and on Tuesday. A Wednesday–Sunday stockout is excused only when that week's final buy logged `rawCapBy=cash_reserve` with `avail`, `need`, and `reserve`, and it prints `warn=factory_raw_starved`.

No `LoanPolicy` rewrite and no sidecar files land on **10.6a.4d**. Revisit a working-capital loan only if those logs show `cash_reserve` starving a staffed factory.

### Export guardrails

1. Switch workstations to **Production Cap** when ExportUnitPrice ≤ UnitRaw + UnitWage (ImportExportPriceIndex crash).
2. **Pause heavy exports during active Special wars** — exporting depresses the importer price index and can lower AI rivals’ wholesale costs.

Peter’s “never export surplus” is a **custom-hardship quirk** — reject for vanilla Easy/Normal/Hard.
