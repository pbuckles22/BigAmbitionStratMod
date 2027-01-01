## Technical debt (tracked backlog)

This is the durable home for technical debt across sessions. Handoff notes can mention debt, but anything that persists should be recorded here.

### Cadence

- **Every handoff**: run the tech-debt-evaluator skill and record “Do first” items in the handoff note.
- **Promote persistent debt**: if a “Do first” item persists across 2+ handoffs (or blocks work), add it here and rank it.

---

## Fix now

(Blocking, unsafe, or no-rollback debt.)

- (none)

## Fix soon

(High ROI; frequent pain; not blocking.)

- **Full logic regression (found in 21.1.1, 2026-12-31):** The human passed the **1.28.1** `cp_04` handshake soak and noted that six checkpoint days cannot prove every prior city decision still holds. A full logic regression is still owed. No story owns that run yet.

- **Missing Day 92 cheap jewelry delivery line (found in 1.28.5.3, 2026-12-31):** `Load Game → Wanda Tocco → cp_04_wh_retail` imported cheap jewelry on day 90 `amount=207`. Day 93 Import Hub on-hand was **207**, but day 92 wrote no `import.sku.delivered` row for `ba:itemname_cheapjewelry`. Rule 5 still wants that Monday `08:00` arrival line. This stall slice does not add the missing SKU delivery event. No story owns it yet.

- **Midnight BizTick headroom (found in 1.28.5.3, 2026-12-31):** `Load Game → Wanda Tocco → cp_04_wh_retail` Walk-Soak failed `alarm_tick` at day 71 after day 70 `topMaxMs=1216.05`. Day 70 on **1.28.5.2** `games/503` was the same `top=BizTick` `scanN=4` work at `topMaxMs=834.92`. Non-perf day 70 event kinds match except one extra owner-care pulse on **1.28.5.2**. The **1.28.5.3** diff did not touch `RunAutopilot`, `WriteTelemetry`, or `TryCover`. Brain snapshot on that day was `ms=7` with `thin=true`. Day 70 normally sits near **835 ms**, under **180 ms** from the **1011.41** tick FAIL, so one GC pause or extra midnight hitch trips the gate. Harvest: `test_harvest_live_1_28_5_3_cp04_day70_tick_over_1011_fails_jewelry_g2`. Owned by **21.1.6**.

- **Sidecar follow-ups (found in 10.6d.3, 2026-12-29):** Neither live run took a loan, so `debt` and `dailyInterest` above 0 have Tier 1 cover only; check them on the next run with a loan. `ceo.log` is about 44 KB per day against the 5 KB warning, mostly `spend.move` and `edge_diff`. `store_days` in `soak.evidence` counts rows. `marketing.started` / `marketing.stopped` reach DREAM as `reason=none`. No story owns these yet.
- **Log cleanup follow-ups (found in 10.6d.2, 2026-12-29):** `Clean-Logs.py` treats every run that fails `Judge-Soak` as an unharvested FAIL, which held 47 of the 296 runs older than 14 days. Each needs `--harvest` by hand; a batch release or a recorded soak verdict would help. The root `snapshots.log` (34 MB) grows without limit and nothing reads it. Runs from before `run.manifest` cannot be tied to the `cp_*` they loaded. No story owns these yet.
- **Marketing calibration (found in 10.6a.4i, 2026-12-29):** The M1 1,000 m² / 40% traffic row of the practical cliff table in `doc/requirements/strategy/01_cash_first_and_finance.md` says all three Internet campaigns plus Small and Medium Billboard ($3,850/day) reach **97%**. The game formula gives **87%** (470 reach / 1,000 m² = 47, plus 40 traffic, at retail reach 1.0 and strength 1.0). The cheapest 97%+ mix is the $6,000 Large Billboard, so the listed $2,150/day saving does not exist. `Marketing.Cheapest` already follows the game; `Marketing_m1_3850_mix_reaches_87_not_the_97_in_the_strategy_table` locks 87. Correct the table, and recheck its other rows, on the next marketing pass.
- **DREAM log audit gaps (found in 10.6d.1, 2026-12-29):** `script/Audit-Logs.py` on the **1.25.36** `cp_04_wh_retail` run (days 68–232) named these open gaps against **07**. `canonical_identity` and `explicit_zeroes` were addressed for `trace/` rows in **10.6d.3**. `canonical_identity`: hub and factory StockTrace rows carry display names only. `explicit_zeroes`: `StockTrace.Keep` drops zero rows for every SKU except paper bags (13 piles vanished). `truck_flow`: no `truck.stock` rows and every `truck.load` read `carried=0`, while vehicle cargo is sampled outside the 02:00 dispatch. `flow_basis`: `import.sku.delivered` is an inferred stock rise with no `basis=`. `registry_caps`: `hub.node` lacks `PaperBagSource` and pallet / stop caps. `runway_indicator`: availability gates print no cover days against lead time. `domain_agnostic_names`: `hub.paperbag`. `unique_keys`: `retail.cashiers` prints `days=` twice. `decision_dedup`: `capex.held` repeats within a day. By hand: `run.manifest dirty=false` is hardcoded in `StockTraceBridge.WriteManifest`, and `TimeAdvance.RecordIdle` has no caller, so `time.idle reason=slow` cannot appear. No story owns these yet.
- **Unlogged save fields (found in 10.6d.1, 2026-12-29):** Tickets `LOG-trafficIndex` (`promotion.trafficIndex`), `LOG-pricePerUnit` (`cargoInstances.pricePerUnit`), `LOG-hourlyWage` (`EmployeeInstances.hourlyWage`), and `LOG-staffSatisfaction` (`EmployeeInstances.satisfaction`). Add each field to the log. No story owns these yet.
- **Hub monitor follow-ups (found in 10.6a.4h, 2026-12-29):** Hubs for business types with no feed catalog, such as Jewelry, are registered `catalogSrc=unwired` and are not judged; wire the catalog with **10.6a.5**. `HubMonitor` only reports a proven rebalance (`action=report`); no mover exists. `edge_diff` shows spokes switching hubs about three times a day (285 moves on days 68–158, mostly `typed_short` and `rebalance_ready`). On day 74 a `typed_short` move sent 5th Avenue 57 to Import Hub with 295 units while the typed hub held 584, following **04** Rule 2. No stockout followed. No story owns a review.
- **Factory working-capital gap (found in 10.6a.4d, 2026-12-29):** Both live `cp_04` runs raised `followup=doctrine01_loan_review`. On day 85 the factory had about $420k for a $1.35M week, then sat staffed and idle on days 88–91 with no debt. Review whether a Doctrine 01 working-capital loan should fund the gap. No story owns this yet.
- **Partial crew reads as unstaffed (found in 10.6a.4d, 2026-12-29):** `score_raw_cap` sets `staffed` on `warn=factory_raw_starved` only after `factory.staffed`, which waits for the full crew (day 87). A worker hired on day 80 made 94 jewelry before running dry, so days 80–84 printed `staffed=false followup=none`. The verdict is unaffected. Fix by also counting an earlier factory-worker hire or jewelry output for that label only.
- **Early expansion release (found in 10.6a.4j, 2026-12-29):** The `supply_runway` hold on hours and registers is recomputed on every plan. In one `cp_04_wh_retail` run a `peak=17` day dropped the extra register, the 8h baseline cut the lift to 1.75×, and about 294 needed against 306 on hand released the hold on day 69. Garments ran out during day 71 and recovered on day 72. Days 69–71 still earned about $40,100 against $22,900 when held. If this should be strict, latch the hold until the post-import truck. The same day also logged one `mktMissFloor` miss, because `skip=supply_runway` covers only a held campaign. The marketing side of the gate has Tier 1 cover only; neither live run needed it.
- **Thin wall margin (found in 10.6a.4j, 2026-12-29):** A normal `cp_04` day takes about 12.7–12.8s against the 13.0s limit. One run failed at mean 13.44 while the game's own autosave and cleanup were also slow; the rerun passed at 12.35. **1.25.39** appends the cached log in place and writes the midnight spend block once. **1.25.40** holds a populated scene find until the scene key changes. Live **1.25.40** `cp_04` still showed `scanN` 2–5, `scanMs` about 0.8–1.3 s, mean `modMs` 2677.52, and load-day `introMs=27671.89`. **10.6e.5** locks the measured limits from that run. In 10.6a.4d a 1,623 ms `SpendDump` helped push the day 92 tick to 2,785 ms and failed one walk with `alarm_tick`; the rerun took 1,120 ms. Long runs slow down after about day 100: in **1.25.36** `Roll.SpendDump` averaged 301 ms on days 69–92 and 2,074 ms on days 141–156, the first tick over 2,500 ms came on day 115, and the running wall mean crossed 13.0s on day 125. **1.25.34** showed the same climb (first tick over 2,500 ms on day 106). **10.6d.3** failed twice at n=3 (13.86, 13.09) and shipped on a waiver. `perf.summary` closes on the 3 s business tick, so samples jump in 3 s steps. Owned by **10.6e**.
- **Weekend office miss (found in 10.6a.4i, 2026-12-29; settled in 10.6a.4j, 1.25.34):** Closed days and the day after now log `skip=closed_today` / `skip=closed_yesterday`. Original note: Law Firm 21 Broadway counts toward `mktMissFloor` on Saturday, Sunday, and Monday (days 69–71 and 76 on `cp_04_wh_retail`). Saturday and Sunday are closed days, and Monday reads Sunday's `peak=0`. Once `warehouse.supplied` has fired, a Walk-Soak that crosses one of those days fails `alarm_health`. A 5th Avenue 57 peak of 17 or lower also misses while one register is staffed. Settle this in the **10.6a.4j** marketing re-check, before the **10.6a.4d** walk.
- **Do first (SWAT):** `src/ChaoticCEO/LiveDump.cs` is 4,127 lines with 126 static methods. `TryFitOut` (219 lines) and `RunFitOutStep` (204 lines) are the worst. Split by stage in the next epic. Also `*Bridge.cs` is 24 files and 9,589 lines, with 83 `catch` blocks repeating the same lookup/swallow pattern.
- **SWAT should-fix:** main-thread `File.ReadAllLines(ceo.log)` on every FastTick during the Day-1 opening (`LiveDump.ReadyToSkip` → `TimeAdvance.RecordHeld`). The business-tick `DeliveryPad.Kept` re-read is now one read per log, remembered until the next session. The Day-1 read remains, before **15.7**.
- **SWAT should-fix (settled in 10.6e.3, 1.25.40):** `StoreOpsBridge` now holds per-type scene finds until the scene key changes. Live `scanN` 2–5 remains for **10.6e.5**.
- **SWAT should-fix:** silent `catch (Exception)` in `AgencyHireBridge.Root`/`Day`/`Hour` and `ChaoticCeoMod` (no `CrashTrace.Seen`). `RemoteShelfBridge.Promote` mutates cargo before `TryToAddToCargo` can fail, leaving partial state.
- **SWAT dead-code follow-up:** 29 tests-only exports remain (for example `TimeAdvance.Engaged`, `HandsOff`, `TimeSkipSync`, `LoadLog.RecordPinned`, `AgencyHire.AgencyBusy`). Triage with their tests next time those files change. Seven zero-caller symbols were removed on 2026-12-09.
- **SWAT security (low, local tooling):** `Export-ChatTranscript.py` accepts `--out` and `--append-context` outside `doc/gemini` and copies the raw `C:\Users\<name>` path into external-upload exports; `Export-GeminiSnapshot.ps1` takes rooted `-OutputFileName` and embeds the full local root path; the PowerShell reflection helpers `LoadFrom` a CLI-supplied DLL without a leaf-name check; `Slice-SaveGame.py` gunzips a `.hsg` with no size cap; `Bump-TestVersion.ps1` rewrites any `-Root`.
- **Flaky (fixed 19.4.21, 2026-12-10):** Parallel xUnit races on global singletons (`CeoLedger`, `StoreHealth._seen`, `StorageShelf.FacingGap`) across uncollected/cross-collection test classes (`ModLoadedTests`, `GreyContinueTests`, `NewGameDismissTests`, `IntroDismissTests`, `WholesalerTests`, `BareOpenTests`, `HeadcountTests`, `StoreOpsTests`, `CashierTests`, `SagaTests`, `StoreHealthTests`, `StorageShelfTests`, `StateCheckTests`, `AuditTests`). Production resets verified (`CeoLedger.Clear` in `LoadLog.Record`/`GameLog.Open`, `StoreHealth.Reset`/`ResetIfNewSave` in `19.4.8`, `StorageShelf.LoadGap` in `WholesalerBridge.cs:275`); serialized all global-singleton test classes under `[Collection(nameof(CeoLedgerState))]`.
- **Audit (low, Epic 19):** Raw `File.AppendAllText` calls in `Rent.cs` (lines 162, 181), `StoreHealth.cs` (414), `Modes.cs` (313), and `LiveDump.cs` (706, 1803, 4171) bypass a shared log sink. Tier 1 boundary stays intact; consolidate if/when log routing changes.
- **Audit (low, Epic 19):** `RivalTakeoverBridge.Decline` removes from `buildingsForSale` without calling `BuildingManager.RefreshHamptonsHouseBlockerCollider` (only relevant for Hamptons houses). Revisit if real-estate decline ever targets Hamptons houses.
- **Audit (low, Epic 19):** Business-type helper consolidation (`IsSelling`/`IsService`/`IsOffice` + `Starter.cs` offer table repetition, Sec 4 Finding 5), live `scheduledOpen` evidence log line (19.4.3 caveat, not gated by skip), and F7 `runtime-data.json` verification of prices/capacities & `Layout.cs` metadata (Sec 3 Finding 4, Sec 4 Finding 8). Revisit opportunistically or after next F7 dump.
- **SWAT Epic 19 (WARN, 2026-12-10, non-blocking):**
  - `WholesalerBridge.cs:69-79`: add `BuildingHelper.GetBuilding(wholesaleBuilding.Address)` fallback if `BuildingCached` is null.
  - `LiveDump.cs`: deduplicate DLC/rival/`IsLotRentable` screening loop shared by `OpenLots` (`2405-2454`) and `SiteCandidates` (`4020-4120`).
  - `RuntimeDataBridge.cs:51-56`: null-coalesce `GetPrimaryProducts`/`GetAllProducts` before `.OrderBy(...)`.
  - `ChaoticCEO.csproj`: add `BusinessTypes.cs`, `GameIds.cs`, and `ItemTypeBridge.cs` to the `StampCompile` `_NeedsBump` list.
- **Repo hygiene:** 31 local and 29 remote `feature/18*` branches remain after the epic. Branches are not pruned by agents. Delete only when the user explicitly says “delete”.
- **Template merge-back (life lessons):** Promote / verify upstream for **telemetry (evidence sink)**, **forensics**, **long-run harvest**, soak **outcome-gate**, and **gemini this** — portable doctrine only. Detail and split table: [doc/PROJECT_STATUS.md](doc/PROJECT_STATUS.md) → *Life lessons → AgenticTemplate*. Do not push BA-only paths (`ceo.log`, Epic 15/18 binds) upstream. Revisit after crawl parity (**18.5**) or on a docs-only slice.
- **Aisle (1) is 14.9.3 / 14.9.5**, human PASS 2026-11-13 and 2026-11-14. **14.19** overhire is closed on 1.17.13. A `$0/hr` row still counts as a person; the wage is **14.10**. **14.20** remains: `restock.summary ordered` was still 0 on the new game. The inherited `ops.skipped` is closed. **14.9.6** is closed.
- Day-roll blip: `store.health` can briefly show `customers=0 revenue=0 ready=false` (and a trailing `-100` profit) even after Ready days, then recover. The open **10.4** tree harvests this. Drop this line when that tree commits. It is not an Epic 14 story.
- Morning `g3` stays false after `cashier.replaced`. Day 1497 at 7th Avenue 22 served 82 customers and `g3` was still false. Sales do not flip the register flag. The live shift read is what misses the hired person.
- Day 1 `ops.verified` on **1.16.7.7** logged cleaner `shift=false person=false uniform=nopreset`. Uniforms stay accepted below. The missing cleaner shift belongs to the **10.4** fit-out, not Epic 14.
- Age 0 / $0 wage stays the CreateAI line under Accept.

## Owned by a story

These left the backlog because a story now has the exit.

- **Unlogged save fields with an owner (found in 10.6d.1, 2026-12-29):** `LOG-dailyInterest` (`Loans.dailyInterest`) closed in **10.6d.3**, **1.25.37**; `LOG-taxPercentage` **10.6c.1**; `LOG-deductibleExpenses` **10.6c.2**; `LOG-rivalWeeklyIncome` **10.7c.1**; `LOG-rivalActive` **10.7c.5**. Each closes when the log carries a key listed in `SAVE_FIELDS` of `script/log_audit.py`.

- Static bridge reset and cumulative hire counting: **10.5-store2-g3**. `AgencyHireBridge` keeps `Open`/`Left`/`Seen` and `RemoteShelfBridge` keeps `Unmet`/`Finished` across a second new game in the same boot. `AgencyHire.OpenOrders` counts earlier hires against a repeat order for the same street, number, and skill. Add `Reset()` on load and save change, decrement per satisfied order, and lock both with Tier 1 tests.
- Tax helpers with tests and no live caller (`TaxBillBridge.Rate`, `TaxBillBridge.CurrentPeriodTax`, `TaxPolicy.EffectiveUnbilledTax`, `TaxPolicy.RateFromPercent`): **10.6c** wires them into `Money.Reserve`. Do not prune.
- Tune scores **Stage2Cash** only: **14.1** narrows the rulebook. No tune-every-number story.
- Audit cash and daily cost stay 0: **14.4**.
- Skipped warehouse heals (slot, order, drain, plan): **10.5**.
- Playbook only sees open, money, and run: **14.2**, then each later story adds its own pick.
- Zero stores counts as Stage 4: **14.4**.
- Staff-plan write still unverified: **7.9**, and it blocks **14.10**.
- Water cooler demand: closed **18.8** / **1.21.12.1**. The morning buys and places it inside the furniture box. A bonus is not the clear.
- Close list still has warehouses: **14.6** (folds **7.13**).
- Capacity retries with no log line: **14.9**.
- Live contract burn is a planted number: **14.2**. Real fixture cap and the goods list: **14.3**.

## Accept for now

(Isolated + workaround + revisit trigger. No story.)

- **Canon docs (2026-12-16; `07` added 2026-12-28):** Numbered strategy `01`–`07` and [00_northstar.md](doc/requirements/strategy/00_northstar.md) are the operating doctrine. Product win stays four Special Rivals in [START_TO_WIN.md](doc/requirements/START_TO_WIN.md). The unnumbered notes under `doc/requirements/strategy/` stay as history. They are not open rewrite work.
- **Option C hire gate:** The paid course runner shipped on **18.9** / **1.21.13.5**. Advisor/1x still does not auto-complete. **18.10** / **1.21.14** charges the recruitment-screen fee and waits out the search. Story Mode still does not visit the agency in person.
- **Needs / Staff / Sick holds in production:** Quarantined on **10.5-cash.15** / **1.24.3.46** behind `DevTestHarness.Enabled`. `--strict-nocheats` fails the walk on `needs.held` or `staff.held`. Paid survival and HR insurance stay **7.9 + 14.10**.
- **Grey text crawl:** Closed **18.2b.6** / **1.21.11**. One Skip, then `durationBetween=0` logged `intro.skipped`, then one Continue. Sales PASS 2026-12-08. InstantClose stays out.
- CreateAI starter shells still sell with My Employees showing role stubs `Cashier`/`Cleaner`, age **0**, and wage **$0.00**. That is unpaid labor: `spend.store` often shows `wages=0` while the store profits. Prefer job-board candidates or a safe Stamp (`CalculateHourlyWageForSkill`, `ageInDays` ≥ one year). Do not invent a second cashier/cleaner. **Revisit after crawl parity (**18.5**) and further main-branch progress** — not during **18.1–18.6**. Unfinished HireBoard WIP in `stash@{0}` is reference only; rewrite against the green tip later (small **18.7** or a later owner story). Real HR wage policy stays **14.10** / **7.9**. Confirmed again on **1.21.2** soak (screenshot + `wages=0` through day 7).
- `Telemetry.Record` reads the whole `ceo.log` on each day roll to find that day's summary and heals. Revisit when a day roll gets slow.
- The Epic 3 header says the mod CSV is diffed against the ledger CSV for the same day. Stories 3.3–3.5 lock the mod dump. The human check compared counts. Revisit if a later epic needs that diff as a test.
- `Close.Lock` only scores the layout street and family. `Buy.Lock` only runs after a close. Leave both locks. The close score, the payback, and the roadmap are separate decisions. The roadmap does not call them.
- Store opening does not seed `uniformsBySkill` or wait on `UniformLockerController`. The seed helpers stay in `StoreOps` / `StoreOpsBridge.Uniforms`. Revisit when a story needs customer uniform demand or a cashier in uniform.
- Numbered files `00`–`06` in `doc/requirements/strategy/` are the rules. Unnumbered notes in that folder are history. Do not copy sample C# from either into `src/`. `strategy.md` is the sentence that ships.

---

## ROI rubric (quick)

Score each: Impact (0–2) + Frequency (0–2) + RiskReduction (0–2) + Effort (0–2, reverse scale). Sort descending.

