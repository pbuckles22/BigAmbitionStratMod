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

- **Do first (SWAT Epic 18, 2026-12-09):** static bridge state is never reset. `AgencyHireBridge` keeps `Open`/`Left`/`Seen` and `RemoteShelfBridge` keeps `Unmet`/`Finished` across a second new game in the same boot, so the second game can skip hires or shelf stocking. Add `Reset()` on load and save change, and a Tier 1 chain test that runs two new games in one process.
- **Do first (SWAT):** `AgencyHire.OpenOrders` compares cumulative `hired[key]` to each order, so a repeat order for the same street/number/skill counts earlier hires as filled. Decrement per satisfied order and lock it with a Tier 1 test.
- **Do first (SWAT):** `src/ChaoticCEO/LiveDump.cs` is 4,127 lines with 126 static methods. `TryFitOut` (219 lines) and `RunFitOutStep` (204 lines) are the worst. Split by stage in the next epic. Also `*Bridge.cs` is 24 files and 9,589 lines, with 83 `catch` blocks repeating the same lookup/swallow pattern.
- **SWAT should-fix:** main-thread `File.ReadAllLines(ceo.log)` on every FastTick during the Day-1 opening (`LiveDump.ReadyToSkip` → `TimeAdvance.RecordHeld`). The business-tick `DeliveryPad.Kept` re-read is now one read per log, remembered until the next session. The Day-1 read remains, before **15.7**.
- **SWAT should-fix:** `FindObjectsOfType` single-slot `CachedFind` thrashes between locker, cleaning station, and guard locker in `StoreOpsBridge`. Use per-type slots.
- **SWAT should-fix:** silent `catch (Exception)` in `AgencyHireBridge.Root`/`Day`/`Hour` and `ChaoticCeoMod` (no `CrashTrace.Seen`). `RemoteShelfBridge.Promote` mutates cargo before `TryToAddToCargo` can fail, leaving partial state.
- **SWAT dead-code follow-up:** 29 tests-only exports remain (for example `TimeAdvance.Engaged`, `HandsOff`, `TimeSkipSync`, `LoadLog.RecordPinned`, `AgencyHire.AgencyBusy`). Triage with their tests next time those files change. Seven zero-caller symbols were removed on 2026-12-09.
- **SWAT security (low, local tooling):** `Export-ChatTranscript.py` accepts `--out` and `--append-context` outside `doc/gemini` and copies the raw `C:\Users\<name>` path into external-upload exports; `Export-GeminiSnapshot.ps1` takes rooted `-OutputFileName` and embeds the full local root path; the PowerShell reflection helpers `LoadFrom` a CLI-supplied DLL without a leaf-name check; `Slice-SaveGame.py` gunzips a `.hsg` with no size cap; `Bump-TestVersion.ps1` rewrites any `-Root`.
- **Flaky (fixed 19.4.21, 2026-12-10):** Parallel xUnit races on global singletons (`CeoLedger`, `StoreHealth._seen`, `StorageShelf.FacingGap`) across uncollected/cross-collection test classes (`ModLoadedTests`, `GreyContinueTests`, `NewGameDismissTests`, `IntroDismissTests`, `WholesalerTests`, `BareOpenTests`, `HeadcountTests`, `StoreOpsTests`, `CashierTests`, `SagaTests`, `StoreHealthTests`, `StorageShelfTests`, `StateCheckTests`, `AuditTests`). Production resets verified (`CeoLedger.Clear` in `LoadLog.Record`/`GameLog.Open`, `StoreHealth.Reset`/`ResetIfNewSave` in `19.4.8`, `StorageShelf.LoadGap` in `WholesalerBridge.cs:275`); serialized all global-singleton test classes under `[Collection(nameof(CeoLedgerState))]`.
- **Audit (low, Epic 19):** Raw `File.AppendAllText` calls in `Rent.cs` (lines 162, 181), `StoreHealth.cs` (414), `Modes.cs` (313), and `LiveDump.cs` (706, 1803, 4171) bypass a shared log sink. Tier 1 boundary stays intact; consolidate if/when log routing changes.
- **Audit (low, Epic 19):** `RivalTakeoverBridge.Decline` removes from `buildingsForSale` without calling `BuildingManager.RefreshHamptonsHouseBlockerCollider` (only relevant for Hamptons houses). Revisit if real-estate decline ever targets Hamptons houses.
- **Audit (low, Epic 19):** Business-type helper consolidation (`IsSelling`/`IsService`/`IsOffice` + `Starter.cs` offer table repetition, Sec 4 Finding 5), live `scheduledOpen` evidence log line (19.4.3 caveat, not gated by skip), and F7 `runtime-data.json` verification of prices/capacities & `Layout.cs` metadata (Sec 3 Finding 4, Sec 4 Finding 8). Revisit opportunistically or after next F7 dump.
- **SWAT Epic 19 (WARN, 2026-12-10, non-blocking):**
  - Staged 19.4.10 tax helpers (`TaxBillBridge.Rate`, `TaxBillBridge.CurrentPeriodTax`, `TaxPolicy.EffectiveUnbilledTax`, `TaxPolicy.RateFromPercent`) have Tier 1 coverage and zero live callers yet — wire into tax-reserve / spendable-cash or prune when revisiting tax policy.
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

- **Canon docs (2026-12-07):** Product win and progression live in [doc/requirements/START_TO_WIN.md](doc/requirements/START_TO_WIN.md) + [doc/requirements/MOD_PLAN_AUDIT.md](doc/requirements/MOD_PLAN_AUDIT.md). Older `strategy/` specs that still say gift-first / `$100M` / war MinViablePrice forever / buy bleeding rivals are **superseded** until rewritten page-by-page.
- **Option C hire gate:** The paid course runner shipped on **18.9** / **1.21.13.5**. Advisor/1x still does not auto-complete. **18.10** / **1.21.14** charges the recruitment-screen fee and waits out the search. Story Mode still does not visit the agency in person.
- **Needs / Staff / Sick holds in production:** Forbidden by No-Cheats (MOD_PLAN_AUDIT). Quarantine DevTestHarnessOnly; replace with HR/Headhunter/paid survival. Revisit with **14.10**.
- **Grey text crawl:** Closed **18.2b.6** / **1.21.11**. One Skip, then `durationBetween=0` logged `intro.skipped`, then one Continue. Sales PASS 2026-12-08. InstantClose stays out.
- CreateAI starter shells still sell with My Employees showing role stubs `Cashier`/`Cleaner`, age **0**, and wage **$0.00**. That is unpaid labor: `spend.store` often shows `wages=0` while the store profits. Prefer job-board candidates or a safe Stamp (`CalculateHourlyWageForSkill`, `ageInDays` ≥ one year). Do not invent a second cashier/cleaner. **Revisit after crawl parity (**18.5**) and further main-branch progress** — not during **18.1–18.6**. Unfinished HireBoard WIP in `stash@{0}` is reference only; rewrite against the green tip later (small **18.7** or a later owner story). Real HR wage policy stays **14.10** / **7.9**. Confirmed again on **1.21.2** soak (screenshot + `wages=0` through day 7).
- `Telemetry.Record` reads the whole `ceo.log` on each day roll to find that day's summary and heals. Revisit when a day roll gets slow.
- The Epic 3 header says the mod CSV is diffed against the ledger CSV for the same day. Stories 3.3–3.5 lock the mod dump. The human check compared counts. Revisit if a later epic needs that diff as a test.
- `Close.Lock` only scores the layout street and family. `Buy.Lock` only runs after a close. Leave both locks. The close score, the payback, and the roadmap are separate decisions. The roadmap does not call them.
- Store opening does not seed `uniformsBySkill` or wait on `UniformLockerController`. The seed helpers stay in `StoreOps` / `StoreOpsBridge.Uniforms`. Revisit when a story needs customer uniform demand or a cashier in uniform.
- The eleven files in `doc/requirements/strategy/` are rules. Do not copy their sample C# into `src/`. `strategy.md` is the sentence that ships.

---

## ROI rubric (quick)

Score each: Impact (0–2) + Frequency (0–2) + RiskReduction (0–2) + Effort (0–2, reverse scale). Sort descending.

