# Core-First Codebase Audit

Audit of `src/ChaoticCEO/` against decompiled vanilla game code in `.decompiled/` (Build 3682).
**Guardrail:** Pure decision classes (`Where.cs`, `Rent.cs`, `StoreHealth.cs`, `StoreLot.cs`, etc.) stay 100% Unity-free (Tier 1 headless boundary). All `BigAmbitions.dll` calls stay strictly inside `*Bridge.cs`, `LiveDump.cs`, or an internal `GameApi` adapter.

---

## 1. Inspection & Bridge Layer (`LiveDump.cs`, `*Bridge.cs`) — Story 19.2.1

Audited 25 files (`LiveDump.cs` + 24 `*Bridge.cs`).

### Inventory & Classification

| File | Role | Status | Key Notes |
| --- | --- | --- | --- |
| `LiveDump.cs` | Save/game-state reader → DTOs (~4,100 LOC) | **Partial Duplication** | Cleanly isolates Unity/save reads from Tier 1 pure classes, but manually scans `BuildingRegistrations` where `BuildingHelper.GetPlayerBuildingRegistrations` / `GetBuildingRegistration` exist. |
| `RentBridge.cs` | Rent building | **Thin Wrapper (OK)** | Calls `BuildingCommands.Command_RentBuilding`. |
| `CapacityBridge.cs` | Update customer capacity | **Thin Wrapper (OK)** | Calls `BusinessHelper.UpdateCustomerCapacity`. |
| `CourseBridge.cs` | Diploma check & completion | **Thin Wrapper (OK)** | Calls `EducationHelper.HasCompletedDiploma` and `Command_CompleteCourse`. |
| `CourseRunBridge.cs` | Paid course runner | **Thin Wrapper (OK)** | Calls `EducationHelper.GetDiplomaData`, `GameManager.ChangeMoneySafe`, `CourseBridge.Complete`. |
| `TaxBillBridge.cs` | Tax due & payment | **Thin Wrapper (OK)** | Calls `TaxHelper.HasCurrentTaxesToPay`, `GetCurrentTaxesToPay`, `PayCurrentTaxes`, `PayBackTaxes`. |
| `StaffDemandBridge.cs` | Employee bonus demands | **Thin Wrapper (OK)** | Calls `EmployeeHelper.GetEmployeeInstances`, `GetEmployeeById`, `JobDemandHelper.GetByName`, `GiveBonus`. |
| `StarterBridge.cs` | Layout offers, stamp, load | **Thin Wrapper (OK)** | Calls `BusinessLayoutSetHelper.GetAllBusinessLayoutSets`, `GetOrLoadBusinessLayoutSet`, `LoadBusinessLayoutSet`, `BuildingRegistration.Stamp`. |
| `DeliveryPadBridge.cs` | Blueprint delivery spot & hand truck | **Thin Wrapper (OK)** | Reads `BusinessLayoutSetHelper.GetOrLoadBusinessLayoutSet`, calls `RemoveItemInstanceFromBuilding`. |
| `AgencyHireBridge.cs` | Recruitment campaigns & hiring | **Partial Duplication** | Wraps `CourseRunBridge` + `EmployeeHelper` candidate lookup; contains custom campaign tracking (`Open`/`Left`/`Seen`) alongside game state. |
| `FacilityDemandBridge.cs` | Water cooler placement | **Partial Duplication** | Uses `JobDemandHelper.GetByName` & `GameManager.ChangeMoneySafe`, but has custom `BuildingFor(...)` linear scan instead of `BuildingHelper.GetBuildingRegistration`. |
| `WholesalerBridge.cs` | Wholesale contracts & stock cover (~1,700 LOC) | **Direct Mutation + Duplication** | Manually constructs `DeliveryContract` on `SaveGameManager.Current.DeliveryContracts`; has custom `BuildingFor(...)` and stock-counting loops instead of `BuildingHelper.GetBuildingRegistration` / `CountTotalResourcesInStock`. |
| `HeadcountBridge.cs` | Daily headcount cap | **Partial Duplication** | Manually scans `current.EmployeeInstances` by id instead of `EmployeeHelper.GetEmployeeById`. |
| `StoreWalkBridge.cs` | Post-shelf walk-in check | **Thin Wrapper (OK)** | Telemetry/verification bridge; delegates to `CashierBridge` and `StoreOpsBridge`. |
| `BillBridge.cs` | Retail price write | **Direct Save Mutation** | Mutates `registration.retailPrices` directly + `SaveGameManager.MarkChange()` (bypasses `PricingManagerPlan.SetPrice` for pre-HQ stores). |
| `BankLoanBridge.cs` | Loan offers, take, repay | **Direct Save Mutation** | Uses `LoanHelper.CalculateDailyPayment` / `CalculateDailyInterestPayment` and `BuildingHelper.GetBuildingRegistration`, but constructs `Loan` and adds to `current.Loans` directly instead of `BankDialog.LoanRequest`. |
| `MarketingBridge.cs` | Marketing campaigns | **Direct Save Mutation** | Mutates `registration.marketingCampaigns` directly then calls `BusinessHelper.UpdatePromotion`; has custom `FindStore` scan instead of `BuildingHelper.GetBuildingRegistration`. |
| `RivalTakeoverBridge.cs` | Decline buyout offers | **Direct Save Mutation** | Uses `BuildingHelper.GetBuildingRegistration`, removes from `current.buildingsForSale` directly instead of `RealEstateSettings.CancelForSale`. |
| `StoreOpsBridge.cs` | Remote/local cleaners, guards, uniforms | **Private Reflection** | Reflects private fields on `EmployeeStationController` and `EmployeeInstance`; 17 `"ba:"` literals. |
| `CashierBridge.cs` | Remote/local cashiers & shifts | **Private Reflection** | Reflects private method/fields on `CashRegisterController`, `EmployeeStationController`, and `EmployeeHelper` (4 reflection sites). |
| `IntroBridge.cs` | New-game menu & intro skip | **Private Reflection** | Reflects `StoryPanel.SelectOption`, `StoryPanel.StartGame`, and `IntroToGameTransition.durationBetween`. |
| `StorageShelfBridge.cs` | Storage rack placement & survey | **Private Reflection** | Reflects private static `TryGetColliderSizeAndCenter`; 9 `"ba:"` literals. |
| `RemoteShelfBridge.cs` | Remote shelf & cargo walk | **Private Reflection** | 1 reflection site; walks `nestedCargoInstances`. |
| `TimeAdvanceBridge.cs` | SkipTime driver | **Private Reflection** | Reflects `TimeMachine._timeDistance`. |
| `StaffHoldBridge.cs` | Staff hold (dev/soak helper) | **Private Reflection** | Reflects `EmployeeInstance.poachDeadlineDays`. |

---

### Detailed Findings

#### 1. Duplicate Game-API Lookups (High-ROI, Low-Risk Mini-Wins)
Decompiled `.decompiled/BigAmbitions/Helpers/BuildingHelper.cs` and `EmployeeHelper.cs` already provide indexed/canonical lookups that several bridges reimplement with linear scans:

- **Address → `BuildingRegistration`:**
  - Vanilla API: `BuildingHelper.GetBuildingRegistration(Address address)` (already used in `BankLoanBridge.cs` and `RivalTakeoverBridge.cs`).
  - Duplicated in: `FacilityDemandBridge.BuildingFor` (`src/ChaoticCEO/FacilityDemandBridge.cs:467`), `WholesalerBridge.BuildingFor` (`src/ChaoticCEO/WholesalerBridge.cs:1136`), and `MarketingBridge.FindStore`.
- **Player-owned/rented buildings:**
  - Vanilla API: `BuildingHelper.GetPlayerBuildingRegistrations(filterDelegate, sortDelegate)`.
  - Duplicated in: `LiveDump.cs` (`ReadStores` and portfolio scans iterate all `current.BuildingRegistrations`).
- **Wholesale buildings & closest wholesaler:**
  - Vanilla API: `BuildingHelper.GetWholesaleBuildingRegistrations()` and `BuildingHelper.FindClosestWholesaleStore(Address)`.
- **Stock counting:**
  - Vanilla API: `BuildingHelper.CountTotalResourcesInStock(BuildingRegistration, string, ...)` and `CountTotalResourcesInStockCached(...)`.
  - Duplicated in: `WholesalerBridge.cs` stock-on-hand calculations.
- **Employee by ID:**
  - Vanilla API: `EmployeeHelper.GetEmployeeById(string, bool showError)` (already used in `StaffDemandBridge.cs`).
  - Duplicated in: `HeadcountBridge.Find` (`src/ChaoticCEO/HeadcountBridge.cs:70`).

#### 2. Direct Save-State Mutation vs. UI/Dialog Game APIs
Several bridges mutate `SaveGameManager.Current` lists directly and call `SaveGameManager.MarkChange()` rather than invoking the game's UI/Dialog methods:
- `WholesalerBridge.Live`: adds `new DeliveryContract` to `current.DeliveryContracts` (headless alternative to `WholesaleStoreManagerDialog.StartContract`).
- `BankLoanBridge.Take`: adds `new Loan` to `current.Loans` + `ChangeMoneySafe` (headless alternative to `BankDialog.LoanRequest`).
- `MarketingBridge.Start`: mutates `registration.marketingCampaigns` + calls `BusinessHelper.UpdatePromotion` (headless alternative to `MarketingAgencyDialog.OnMarketingSettingsSet`).
- `BillBridge.Live`: mutates `registration.retailPrices` directly (pre-HQ alternative to `PricingManagerPlan.SetPrice`).
- `RivalTakeoverBridge.Decline`: removes from `current.buildingsForSale` directly (headless alternative to `RealEstateSettings.CancelForSale`).

**Assessment:** These are intentional headless bypasses because the corresponding game methods live on MonoBehaviour UI dialogs (`*Dialog`, `RealEstateSettings`) that are not instantiated when the player is outside/AFK. **Keep** the headless mutations where no static helper exists.

**Read-only side-effect check (2026-12-10, vs. `.decompiled/BigAmbitions/`):**
- `BillBridge.Live` vs. `PricingManagerPlan.SetPrice` (`PricingManagerPlan.cs:570-574`): vanilla writes both `store.retailPrices` and `store.storedRetailPrices`; `BillBridge.Live` writes `retailPrices` only.
- `BankLoanBridge.Take` vs. `BankDialog.LoanRequest` (`BankDialog.cs:231-240`): vanilla invokes `GameEvent.Invoke("ba:gameevent_newloan")` (and checks `GetEconomyMaxLoanAmount` / remaining cap); `BankLoanBridge.Take` skips the `GameEvent`.
- `MarketingBridge.Start` vs. `MarketingAgencyDialog.OnMarketingSettingsSet` (`MarketingAgencyDialog.cs:141-142`): vanilla invokes `GameEvent.Invoke("ba:gameevent_newmarketing")` before `BusinessHelper.UpdatePromotion`; `MarketingBridge.Start` skips the `GameEvent`.
- `RivalTakeoverBridge.Decline` vs. `RealEstateSettings.CancelForSale` (`RealEstateSettings.cs:371-381`): vanilla calls `BuildingManager.RefreshHamptonsHouseBlockerCollider` when `IsHamptonsHouse()`; `RivalTakeoverBridge.Decline` does not (only relevant for Hamptons houses).
- `WholesalerBridge.Live` vs. `WholesaleStoreManagerDialog.OnDeliveryContractSettingsSet` (`WholesaleStoreManagerDialog.cs:88-98`): vanilla sets `deliveryFee = wholesaleStoreSettings.deliveryFee` (mod sets `0f`) and invokes `GameEvent.Invoke("ba:gameevent_newdeliverycontract")`.

#### 3. Private Reflection Surface (6 Bridges)
- `IntroBridge.cs`: `StoryPanel.SelectOption`, `StoryPanel.StartGame`, `IntroToGameTransition.durationBetween` — UI-private; no public API. Keep, but keep isolated in `IntroBridge`.
- `TimeAdvanceBridge.cs`: `TimeMachine._timeDistance` — private field; no public getter. Keep.
- `StaffHoldBridge.cs`: `EmployeeInstance.poachDeadlineDays` — private field; dev/soak helper only. Keep.
- `CashierBridge.cs` & `StoreOpsBridge.cs`: private fields/methods on `EmployeeStationController`, `CashRegisterController`, `EmployeeHelper` — required for Frame-0 / remote station assignment. Keep, and document exact member names in `doc/requirements/game-api.md` if game patches break them.
- `StorageShelfBridge.cs`: private static `TryGetColliderSizeAndCenter` — required for walkable shelf bounds. Keep.

#### 4. Tier 1 Headless Boundary Check
- **Status: INTACT.** All 25 files are properly confined to the Unity/Bridge layer. `LiveDump.cs` translates `GameInstance` / `BuildingRegistration` into plain DTOs (`StoreRecord`, `GoodsNeed`, `SaleTick`, `PlayerNeeds`, etc.) before calling pure decision classes.

### Recommended Phase 3/4 Mini-Wins (from 19.2.1)
1. **Keep (do not swap):** `FacilityDemandBridge.BuildingFor`, `WholesalerBridge.BuildingFor`, and `MarketingBridge.FindStore` stay as direct `SaveGameManager.Current.BuildingRegistrations` scans. Vanilla `BuildingHelper.GetBuildingRegistration` reads static `AllBuildingRegistrationDictionary`, which is only cleared on app boot (`ResetStaticData`), not on a second new game in the same session, and `FindStore` also requires `RentedByPlayer`.
2. **Keep (do not swap):** `HeadcountBridge.Find` stays as a direct `SaveGameManager.Current.EmployeeInstances` scan. Vanilla `EmployeeHelper.GetEmployeeById` reads static `EmployeeInstancesDictionary`, which has the same stale-cache bug across a second new game in one session.
3. Audit `WholesalerBridge.cs` stock counting against `BuildingHelper.CountTotalResourcesInStock` (adopt if semantics match `includeProducers`/`includePallets`/`includeBoxItemInstances`).
   **Audit result (2026-12-10): Keep, do not adopt.** `WholesalerBridge.UnitsOnHand` (`src/ChaoticCEO/WholesalerBridge.cs:1270`) and vanilla `CountTotalResourcesInStock` (`.decompiled/BigAmbitions/Helpers/BuildingHelper.cs:311-360`) read the same dictionary (`ItemHelper.GetItemsByAddress` returns `BuildingRegistration.itemInstances`), but three counting rules differ. A swap would change the on-hand number that feeds `Wholesaler.Cover`:
   - **Fixture filter:** vanilla counts only stock containers, `iswarehousestorage` (pallets, when `includePallets`), and `PointOfSale` / `ShowcaseShelf` (when `includeProducers`) (`ShouldCountResources`, `BuildingHelper.cs:396-411`). `UnitsOnHand(sellingOnly: false)` counts every fixture's top-level boxes.
   - **Nested boxes:** vanilla reads only top-level `cargoInstances`. `UnitsOnHand` also walks `box.nestedCargoInstances` (boxes inside storage shelves, 16.4 / 18.6). Same class as Section 2 Finding 2.
   - **Parked vehicles:** vanilla adds cargo in vehicles parked at the address, excluding the active vehicle (`BuildingHelper.cs:329-358`). `UnitsOnHand` counts no vehicles.
   `sellingOnly: true` is a selling-space count that vanilla cannot express with its flags, so it stays custom too. No code change, no ship, no version bump. **Measured:** none this turn (read-only; `.decompiled/` regenerated with `script/Decompile-GameDll.ps1 -All`, 2,544 files across 17 assemblies).

---

## 2. Location & Property Logic (`Where.cs`, `Rent.cs`, `StoreLot.cs`) — Story 19.2.2

Audited 2 files. **`StoreLot.cs` does not exist** anywhere in the workspace. Its role is covered by `RentLot` in `Rent.cs` (the open-lot row fed into the rent pick), which is what this section audits. `Buy.cs` (`BuildingLot`, `Buy.Lock`) is the adjacent property pick. It is not in this story's scope and is not audited here.

Boundary: `Where.cs` and `Rent.cs` import only `System.*`. No `UnityEngine` or `BigAmbitions` reference. **Tier 1 boundary: INTACT.**

### Inventory & Classification

| File | Role | Status | Key Notes |
| --- | --- | --- | --- |
| `Where.cs` | Pick a site to open: cluster first, then traffic ÷ rent, cost within cash minus reserve | **Pure (OK) / Live input wrong** | Decision shape matches canon. The live feed hardcodes traffic, cluster, and cost, and drops the neighborhood. District caps are never enforced live. |
| `Rent.cs` | Pick the cheapest rentable lot that cash covers; record or miss `building.rented` | **Pure choice (OK) / Live rent call wrong** | Choice rule matches 13.1. The live call (`Command_RentBuilding`) sets rent to 0 and charges nothing. |

### Detailed Findings

#### 1. Live rent is set to $0 and charges nothing (High, verify in save)
- Live path: `RentBridge.Live` calls `BuildingCommands.Command_RentBuilding(number, street)` (`src/ChaoticCEO/RentBridge.cs:16`).
- Vanilla command: `Command_RentBuilding` calls `BuildingHelper.RentBuilding(building, 0f, 0f)` and then `EnterBuilding` (`.decompiled/BigAmbitions/Buildings/BuildingCommands.cs:44-55`). `RentBuilding` writes `RentPerDay = dailyRent` and `lastDeposit = lastDeposit` (`.decompiled/BigAmbitions/Helpers/BuildingHelper.cs:743-748`), so both are 0.
- Vanilla player path `BizManPresentation.RentBuilding` (`.decompiled/BigAmbitions/BizManPresentation.cs:553-592`) charges a deposit (`CalculateDeposit`), the default layout price (`CalculateDefaultLayoutPrice`), and the first day's rent. Then it calls `RentBuilding(building, GetBuildingDailyMarketRent(), deposit)`.
- Vanilla takeover path `BuildingRegistration.AddToPlayer` (`.decompiled/BigAmbitions/BuildingRegistration.cs:359-368`) sets `RentPerDay = GetBuildingDailyMarketRent()` and `lastDeposit = CalculateDeposit(...)`.
- Consistent with the 14.4 evidence line `cost.read cash=15000 daily=0 reserve=0` (day 2, 26 7th Avenue). **Unverified** until `RentPerDay` on the rented registration is read in a new-game save.
- The command also enters the building, which breaks the remote-open design (16.1, 18.2d).
- **Owner decision (2026-12-09): bug.** `Command_RentBuilding` is a dev/console cheat command. Do not patch around it — replace it post-soak with the underlying rental path `BizManPresentation.RentBuilding` uses (minus UI): charge deposit, default layout price, and day-1 market rent, then call `BuildingHelper.RentBuilding(building, marketRent, deposit)` with no `EnterBuilding`. Waits for the PM_PLAN gate (pop 10.4, pass the 1.22.2.4 soak) and needs its own story and soak.
- **Sequencing dependency (with Finding #2):** Fix `cost` in `LiveDump.SiteCandidates` (Finding #2) **before or alongside** Finding #1. Charging real deposit + layout + day-1 rent while `SiteCandidates` still reports `cost = 0` will cause the bot to try renting buildings it cannot afford.

#### 2. Live site picks run on hardcoded inputs (High)
- `LiveDump.SiteCandidates` (`src/ChaoticCEO/LiveDump.cs:3953-3970`) passes `familyOnStreet: 0` (line 3966), `traffic: 20m` (line 3967), and `cost: 0m` (line 3969). It also never sets the neighborhood, so both `Neighborhood` and `BusinessesInNeighborhood` keep their defaults.
- Effects: `ClusterMin` never fires live (`Where.cs:138`), so the cluster rule is dead. `Traffic / DailyRent` becomes `20 / rent`, so the live pick is simply the cheapest rent. The cash check (`site.Cost > room`, `Where.cs:133`) always passes. The district count is always 0.
- Vanilla has the real inputs: `Building.trafficIndex` (`.decompiled/BigAmbitions/Buildings/Building.cs:33`, reached through `BuildingCached`), `Neighbourhood` (used at `.decompiled/BigAmbitions/Helpers/BusinessHelper.cs:1273`), and `BuildingHelper.GetPlayerBuildingRegistrations(filter)` (`BuildingHelper.cs:758`) for the family-on-street count.
- Live caller: `Where.Decide` is reached only from the pending-open branch in `src/ChaoticCEO/WinRun.cs:141`.

#### 3. District caps are not enforced live, and the numbers are superseded (High, canon conflict)
- `Where.Cap` (`Where.cs:73-84`) returns 3 when the importer is not running and 7 before Gold. Unlimited otherwise. `Where.Decide` with `districtCap` (`Where.cs:88-111`) is the only enforcement point.
- No live caller exists. `Cap` and the 4-arg `Decide` are called only from `src/ChaoticCEO.Tests/DistrictPaceTests.cs`.
- START_TO_WIN and 10.4 say: Safe districts are unlimited. Contested districts take at most 2 trading businesses until that rival is the war target, and the war starts on the 3rd. `Where.Cap` matches neither. 14.8 already marks the 3 and 7 numbers superseded.
- `DistrictPaceTests.cs:10-14` locks 3 and 7. Leave alone until 10.4 pops; once 10.4 lands and wires caps into live play, update those tests to the canon spec (no need to preserve stale 3/7 locks).

#### 4. Lot filter misses the vanilla DLC and rival gates (Medium)
- `LiveDump.OpenLots` (`src/ChaoticCEO/LiveDump.cs:2402-2422`) keeps any registration with `AvailableForRent && !RentedByPlayer`.
- Vanilla `BizManPresentation.RentBuilding` (`.decompiled/BigAmbitions/BizManPresentation.cs:530-551`) refuses when `requiredDLC` is not owned, and when the building belongs to an active Special Rival (`RivalsHelper.GetSpecialRival` plus `IsActive`). The mod checks neither. START_TO_WIN treats rival-held buildings as not rentable.
- **Unverified:** whether any rentable lot in a live save has an unowned DLC or an active rival owner. No bad pick is observed yet.

#### 5. Zero rent counts as a valid cheapest lot (Medium)
- `Rent.Choose` skips only `DailyRent < 0m` (`src/ChaoticCEO/Rent.cs:66`). A lot at `DailyRent == 0` then wins as cheapest (`Rent.cs:72`).
- `Where.Decide` skips `DailyRent <= 0m` (`Where.cs:132`). The two files disagree on zero.
- This connects to finding 1. If a vacated lot keeps `RentPerDay = 0`, it becomes the cheapest pick. Whether vacating clears rent is **unverified**: `ShutDownAIBusiness` calls `Reset()` (`.decompiled/BigAmbitions/BuildingRegistration.cs:257`), which clears fields reflectively, and then sets `AvailableForRent = true`.

#### 6. Side effects inside pure files (Low)
- `Rent.Record` (`Rent.cs:86`) and `Rent.Miss` (`Rent.cs:122`) write `ceo.log`. Record re-reads the whole log on each call to dedupe. Both are Unity-free, so the boundary holds, but they are not pure.
- `LiveDump.TryRent` appends `building.skipped` with a raw `File.AppendAllText` (`LiveDump.cs:704`), bypassing the dedupe in `Rent.Record`. Low risk: `watch.Mark` gates it once per save.

### Tier 1 Boundary Check
- `Where.cs` and `Rent.cs`: System-only usings. **Intact.**
- The Tier 1 tests cover the decision rules (`WhereTests.cs`, `DistrictPaceTests.cs`, `RentTests.cs`). They do not cover the live feed, where findings 1, 2, and 4 live. That gap is why this audit is needed.

### Recommended mini-wins (not started; Phase 1 and 3 are gated)
1. **Sequenced pair (Finding #2 `cost` before or alongside Finding #1):** Feed `SiteCandidates` from `BuildingCached.trafficIndex`, `Neighbourhood`, `GetPlayerBuildingRegistrations`-based family count, and real upfront `cost` (deposit + default layout + day-1 rent); then replace `Command_RentBuilding` with the non-UI `BizManPresentation.RentBuilding` flow (`ChangeMoneySafe` + `BuildingHelper.RentBuilding(building, marketRent, deposit)`, no `EnterBuilding`). Changes Money and live picks → soak gate applies. **19.4.13 & 19.4.14 status:** Both shipped (`LiveDump.SiteCandidates` + `Where.UpfrontRentCost` in `1.23.16`; `RentBridge.Live` + `Rent.CanAfford` + `Helpers.BuildingHelper.RentBuilding` in `1.23.17`, Judge-Soak PASS 2026-12-10 with real daily rent `rent=22`).
2. **Next mini-win (queued after 19.4.1):** Add the DLC and active-rival predicates to `OpenLots`, copied from `BizManPresentation.RentBuilding` and cited by class and method (core-first rule). Real safety fix with no static-cache downside.
3. Leave district caps for 10.4; update `DistrictPaceTests` to canon when 10.4 lands.
4. Align `Rent.Choose` to reject `DailyRent <= 0m` (matching `Where.Decide`) and lock with a Tier 1 fixture.

### Owner answers (2026-12-09)
- $0 starter rent is a **bug**; replace `Command_RentBuilding` with the underlying BizMan rental flow (charge deposit, layout price, day-1 rent; no `EnterBuilding`).
- Do **not** allow `Command_RentBuilding` to enter the building (breaks remote-open).
- Fix `cost` in Finding #2 before or alongside Finding #1.
- Finding #4 = Wave 1 mini-win; Finding #5 = align `Rent.Choose` to reject `<= 0`.

**Measured:** none this turn (read-only audit; no runtime session).

---

## 3. Store Operations & Logistics (`StoreHealth.cs`, `Supply.cs`, `Layout.cs`) — Story 19.2.3

Audited 3 files (`StoreHealth.cs`, `Supply.cs`, `Layout.cs`) and their live feed callers in `LiveDump.cs` and `StarterBridge.cs`.

Boundary: all 3 files import only `System.*` (`StoreHealth.cs` and `Supply.cs` use `System.IO`; `Layout.cs` uses only `System` and `System.Collections.Generic`). No `UnityEngine` or `BigAmbitions` reference. **Tier 1 boundary: INTACT.**

### Inventory & Classification

| File | Role | Status | Key Notes |
| --- | --- | --- | --- |
| `StoreHealth.cs` | G1–G5 health gate (`StoreHealth.Assess`), `StoreHeal.Decide`, `StoreHealthGate.ExpansionAllowed` | **Pure (OK) / Live feed fabricates 2 inputs** | Pure gate logic is clean. `LiveDump` hardcodes `scheduledOpen: !bare` and synthesizes `satisfaction` as `100f`/`0f` instead of reading schedule or employee satisfaction. Also has static `_seen` cache and direct `File.AppendAllText`. |
| `Supply.cs` | Stage supply pick (`Supply.Decide`), daily gap/hub forecast (`Supply.List` / `FromDump`), building-to-need extraction | **Pure + Magic Strings / Duplicated Product Lookup** | Hardcodes `"ba:businesstype_hairdresser"` and `"ba:itemname_haircareproduct"` because `LiveDump.ReadStore` reads `retailPrices` instead of `BusinessTypeHelper.GetAllProducts`. `Supply.Collect` is test-only and dumps whole-family item lists. |
| `Layout.cs` | Stage 2+ golden layout pick (`Layout.Decide`), street-cluster clone (`Layout.Lock`), size-to-blueprint table | **Pure / Heavy Metadata Duplication** | Hardcodes 9 business types, 13 blueprint names, and their size-code matrix (`Layout.Names`, `Layout.Fits`) instead of querying `BusinessLayoutSetHelper`. Only called by `StageSim.cs` and tests; live morning fit-out uses `StarterBridge.Offers`. |

### Detailed Findings

#### 1. `LiveDump` fabricates `scheduledOpen` and `StaffSatisfaction` for `StoreHealth` (High)
- **`scheduledOpen` ignores the store's schedule:** `LiveDump.cs:3715` passes `scheduledOpen: !bare` without checking `BuildingHelper.GetTodaySchedule(building)?.isOpen` (used by vanilla `BusinessHelper.IsBusinessOpen` at `.decompiled/BigAmbitions/Helpers/BusinessHelper.cs:1315-1338`). On a scheduled closed day (e.g., Sunday), `g4` (`selling`) is only masked from failing by `CompletedDaySales` falling back to yesterday's orders (`LiveDump.cs:3685-3691`); on day 1 or after two closed days, a closed store falsely fails `g4`.
- **`StaffSatisfaction` is a synthetic boolean:** `LiveDump.SenseStaff` (`LiveDump.cs:3728-3742`) computes `satisfaction = register && cleaner && !building.warnedLastHourAboutNoEmployee ? 100f : 0f;`. It never reads real `EmployeeInstance.satisfaction` (used in vanilla `EmployeeOverlay.cs:89`) or `registration.satisfaction` (`BusinessHelper.cs:859-866`). As a result, `StoreHealthGate.SatisfactionFloor = 50f` (`StoreHealth.cs:504`) cannot detect unhappy staff (e.g., 30% satisfaction still passes `g3=true`).

#### 2. `LiveDump.FixtureCargo` vs. `BuildingHelper.CountTotalResourcesInStock` — Do NOT blindly swap (Medium, guardrail)
- `LiveDump.FixtureCargo` / `CollectCargoAmounts` (`LiveDump.cs:3841-3887`) walks `building.itemInstances.Values` → `cargoInstances` → `nestedCargoInstances` and feeds `StoreHealth.CountCargoAmounts`.
- Vanilla `BuildingHelper.CountTotalResourcesInStock` (`.decompiled/BigAmbitions/Helpers/BuildingHelper.cs:301-345`) does **not** walk `nestedCargoInstances` (boxes inside storage/display shelves), and it **does** add cargo inside parked `VehicleInstances` at that address.
- **Assessment:** Keep `LiveDump.FixtureCargo` for `StoreHealth` G2 checks (remote shelves store boxes in `nestedCargoInstances` per 16.4/18.6, and parked trucks are not shelf stock). Do not replace with `CountTotalResourcesInStock` without verifying nested-box semantics.

#### 3. `Supply.cs` hardcodes product rules that vanilla `BusinessTypeHelper` owns (Medium)
- `Supply.cs:359, 405-408, 492-495` hardcode `"ba:businesstype_hairdresser"` and `"ba:itemname_haircareproduct"` to work around `LiveDump.ReadStore` (`LiveDump.cs:88-97`) reading `building.retailPrices` (which omits service consumables and unpriced items).
- Vanilla `BusinessTypeHelper.GetAllProducts(businessTypeName)`, `GetPrimaryProducts(businessTypeName)`, and `GetPrimaryRetailProducts(businessTypeName)` (`.decompiled/BigAmbitions/Helpers/BusinessTypeHelper.cs:150-163`) provide the authoritative product list per business type.
- `Supply.PlayerStore` (`Supply.cs:308-316`) duplicates player-building filtering because `LiveDump.ReadStores` (`LiveDump.cs:66-77`) scans all `current.BuildingRegistrations` instead of calling `BuildingHelper.GetPlayerBuildingRegistrations`.
- `Supply.Collect` (`Supply.cs:398-421`) maps `StoreFamily.For(businessType)` → `Advisor.Items(family)` (every item in the family, not the store's actual SKUs). It has **no live caller** (`src/ChaoticCEO.Tests/SupplyTests.cs` only).

#### 4. `Layout.cs` duplicates vanilla `BusinessLayoutSetHelper` size/blueprint metadata (Medium)
- `Layout.Names` (`Layout.cs:306-331`) and `Layout.Fits` (`Layout.cs:333-359`) hardcode 9 `"ba:businesstype_*"` strings, 13 blueprint names, and their exact building size-code compatibility (`"A1"`, `"A2"`, `"C1"`, `"C2"`, `"D2"`, `"A3"`, `"J1"`, `"K1"`). Any game patch that adds a layout or building size silently drifts.
- Vanilla `BusinessLayoutSetHelper.GetAllBusinessLayoutSets()` and `GetOrLoadBusinessLayoutSet(businessTypeName, new BuildingSizeInfo(registration), layout, warnIfNotFound: false)` (`.decompiled/BigAmbitions/BusinessLayoutSets/BusinessLayoutSetHelper.cs:59-99`) own this mapping.
- `StarterBridge.Offers` (`StarterBridge.cs:112-130`) already queries `GetOrLoadBusinessLayoutSet` for live fit-out. `Layout.Decide` is only called by `StageSim.cs:542` and tests; `Layout.Lock` and `StoreHeal.Decide` have **no live callers** in `src/ChaoticCEO/` (tests only).
- **Bridge opportunity (Phase 1/3):** The runtime Addressables dumper (**19.1.1**) can export the real `(businessType, size, layout)` table into `runtime-data.json` so even headless `StageSim` / Tier 1 tests stay synced with Build 3682 without hardcoding `Fits(...)`.

#### 5. Static mutable state & file I/O inside pure files (Low)
- `StoreHealth._seen` (`StoreHealth.cs:99`) is a static string cache that is never reset on a second new game in the same boot (same class of SWAT Epic 18 tech debt tracked in `TECH_DEBT.md`).
- `StoreHealth.Record` (`StoreHealth.cs:368-387`) writes `ceo.log` directly with `File.AppendAllText`, and `Supply.ReadStops` / `ReadHolds` (`Supply.cs:787-853`) read CSVs via `File.ReadAllLines`. Both stay Unity-free, so the Tier 1 boundary holds.

### Tier 1 Boundary Check
- `StoreHealth.cs`, `Supply.cs`, `Layout.cs`: System-only usings. **Intact.**
- Same architectural pattern as 19.2.2: the pure decision math is clean and well-tested, while the silent bugs (`scheduledOpen: !bare`, synthetic `100f`/`0f` satisfaction, `retailPrices`-only product reads) sit in the `LiveDump` feed layer.

### Recommended mini-wins (not started; Phase 1 and 3 are gated)
1. **Wave 1 (Low-risk read-only lookup):** In `LiveDump.cs`, feed `scheduledOpen` from `BuildingHelper.GetTodaySchedule(building)?.isOpen ?? false` instead of `!bare`.
2. **Wave 1 (Low-risk read-only lookup):** In `LiveDump.ReadStores`, iterate `BuildingHelper.GetPlayerBuildingRegistrations()` and feed `Supply.FromBuilding` product lists from `BusinessTypeHelper.GetAllProducts(building.businessTypeName)` (removing the need for the hairdresser hardcode in live play). **19.4.4 status:** the product half shipped (`BusinessTypeBridge.Products` → `Supply.FromBuilding(catalog:)`, sold-only). The `ReadStores` half was not adopted: vanilla `GetPlayerBuildingRegistrations()` returns rented buildings only, and `Supply.PlayerStore` also counts owned ones. The `BuildingRegistrations` scan stays.
3. **Wave 3 (Medium-risk behavior change — soak gate):** Replace `LiveDump.SenseStaff`'s synthetic `100f`/`0f` satisfaction with real employee satisfaction readings so `StoreHealthGate.SatisfactionFloor = 50f` actually works. **19.4.5 status:** shipped (`EmployeeHelper.GetEmployeeInstances` → `LiveDump.ReadEmployeeSatisfactions` → pure `StoreStaff.Satisfaction`, version `1.23.8`, Judge-Soak PASS).
4. **Reset static state:** Clear `StoreHealth._seen` on save/session reset alongside the SWAT Epic 18 static-bridge reset debt. **19.4.8 status:** shipped (`StoreHealth.Reset()` in `ChaoticCeoMod.OnLoadAsync` + `StoreHealth.ResetIfNewSave(current)` in `LiveDump.RunAutopilotDay`, version `1.23.11`, Judge-Soak PASS).
5. **Do not swap:** Keep `LiveDump.FixtureCargo` (nested boxes) rather than blindly adopting `BuildingHelper.CountTotalResourcesInStock`.

**Measured:** none this turn (read-only audit; no runtime session).

---

## 4. Magic Strings & Hardcoded Thresholds (`src/ChaoticCEO/`) — Story 19.2.4

Audited all 148 `.cs` files in `src/ChaoticCEO/` for three things: `"ba:..."` game-data literals, `const` thresholds and aliases, and inline comparisons against numbers in the decision files. Read-only; no code changed.

**Scan scope:** about 226 `"ba:"` literal sites across 39 files. About 130 `const` numeric declarations across 60 files. The pure decision files (`Where`, `Money`, `Prices`, `Restock`, `Playbook`) have no inline numeric thresholds beyond `0` and `1` guards. Their thresholds are all named constants.

### Inventory & Classification

| Class | Count | Status | Key Notes |
| --- | --- | --- | --- |
| Duplicate `"ba:"` literals for the same game id | ~12 ids | **Duplicated** | Cleaning station (~10 sites), warehouse type (~9), `"ba:gameevent_itemcargochanged"` (8), gym type, empty type, cleaner skill. |
| Business-type → mode / product / fee switches | 6 files | **Duplicated; vanilla owns it** | `Modes.cs`, `Layout.cs`, `Starter.cs`, `Supply.cs`, `StoreFamily.cs`, `Wholesaler.cs`. Partly covered by 19.2.3. |
| Pure-file constants | ~130 | **OK (named)** | `Stage`, `Money`, `Prices`, `Close`, `TaxPolicy`, `StageThresholds` bundle. |
| Cross-class constant copies that must agree | 7 pairs | **Drift risk** | See Finding 3. |
| Fixture-name substring matches | ~10 | **Fragile** | `Wholesaler.cs` (see Finding 4). |
| Hardcoded prices, addresses, and capacities | ~8 | **Unverified vs game** | Storage shelf and rack price, Hampton address, capacity numbers. |
| Log slugs and evidence strings | many | **Exempt (contract)** | `no-rent`, `cashier.replaced`, `status=pass` etc. are the evidence vocabulary that `script/soak_judge.py` reads. Keep them literal, with a single const per slug as a Wave 2 option. |

### Detailed Findings

#### 1. Win and gate thresholds that canon disowns (High)
- `TopBar.WinNetWorth = 100000000m` (`src/ChaoticCEO/TopBar.cs:10`) feeds `Win.Milestone` (`Win.cs:11`) and both StageSim gates (`StageSim.cs:339-340`).
- PM_PLAN says `$100M` is **not** the win. Product win is the fourth Special Rival surrender (**10.7**), and **10.1** notes `Win.Record` must be retargeted. The number is still live in code and in `StageThresholds.Starting` (`StageThresholds.cs:132`).
- **Action:** Retarget in **10.7**. Do not tune the `$100M` number further.

#### 2. Cluster threshold has three values under similar names (High, intentional but unsafe)
- `Where.ClusterMin = 2` (`Where.cs:67`): the site pick (10.4 spec, `ClusterMin` = 2).
- `Layout.ClusterMinimum = 3` (`Layout.cs:92`): the clone rule (5.4: "a count below 3 does not qualify").
- `Advisor.ClusterMinimum = 3` (`Advisor.cs:89`): advice grouping.
- Only `Where.ClusterMin` is bundled in `StageThresholds`. The other two are not sweepable.
- **Action:** Keep the values, since each matches its spec. Rename to name the rule (`SiteClusterMin`, `CloneClusterMin`, `AdviceClusterMin`) and add one Tier 1 test per value so a future edit cannot merge them silently. **19.4.7 status:** renamed with values unchanged, `ClusterThresholdTests` (6 cases) added, version `1.23.10`. Judge-Soak PASS 2026-12-09 (`sales=1664.0`, `Check-SoakWall` exit 0 `mean=11.28`).

#### 3. Constant copies that must agree (Medium)
| Concept | Copies | Notes |
| --- | --- | --- |
| Reserve days (7) | `Money.cs:31`, `Audit.cs:322` | `StageThresholds` feeds `Money`; `Audit` uses its own copy. |
| Heal cap (10) | `Audit.cs:318`, `SupplyNight.cs:22` | Two independent caps. |
| Heal strike max (3) | `Audit.cs:320`, `RemoteShelf.cs:55` | Two independent caps. |
| Close list limit (10) | `Advisor.cs:87`, `Overlay.cs:34` | Plus `Roadshow.cs:29` `Top = 10`. |
| Payback max (365) | `RealEstate.cs:56`, `RivalTakeover.cs:39` | `Run.cs:94` reads RivalTakeover, `StageThresholds.cs:153` reads RealEstate. Two sources for one concept. |
| Remote hours 8–16 | `RemoteCashier.cs:98-100`, `RemoteOps.cs:46-48` | Same window, two constants. |
| Hampton Supplies address (`ba:street_seventhavenue`, 13) | `StorageShelf.cs:108-110`, `StorageRack.cs:18-20` | Same store, two constants. |
| Cleaner skill | `StoreOps.cs:388` (`CleanerSkill`), `Cleaner.cs:59` (`Skill`) | Same id. |
| Day-2+ wall ceiling (13.0 s) | `TimeAdvance.cs:416`, `script/soak_judge.py:48` | Cross-language mirror. Keep both in step. |

- **Action:** One const per concept in a shared place (`StageThresholds` or a new `GameIds`), and one Tier 1 test that asserts the copies match. **19.4.1 & 19.4.12 status:** Hampton address & cleaner skill moved to `GameIds.cs` in `1.23.4`; the remaining 6 pairs (`ReserveDays`, `HealCap`, `HealStrikeMax`, `CloseLimit`, `PaybackMax`, `StartHour`/`EndHour`) aliased to their canonical owners and locked in `SharedConstantsTests` in `1.23.15` (Judge-Soak PASS 2026-12-09).

#### 4. Fixture-name substring matching (Medium)
- `Wholesaler.cs:192-260` classifies fixtures with `IndexOf("cashregister")`, `"storageshelf"`, `"storagerack"`, `"productpanel"`, `"fridge"`, `"display"`, `"counter"`, and `"rack"` (excluding `"storage"`).
- Any new fixture whose name contains `display` or `counter` will be counted as selling space. The game's own fixture type or the item's `ba:` id is the correct key.
- **Action:** Find the game's fixture classification (candidate: the item's cargo or fixture type on the building) and cite it in `game-api.md`. Until then, lock the current matches with a Tier 1 table test so a rename is caught. **19.4.15 status:** shipped (`ItemTypeBridge` wraps `ItemType.StorageShelf`/`ShowcaseShelf`/`PointOfSale` on `ItemInstance.ItemCached.type` for `WholesalerBridge`, `RemoteShelfBridge`, `StorageShelfBridge`; pure `Wholesaler` flag overrides + 11-row substring lock table in `WholesalerTests`; version `1.23.18`, Judge-Soak PASS 2026-12-10).

#### 5. Business-type lists copied in several places (Medium)
- Goods/gift/florist/fast-food/gym set appears twice: `Open.cs:65-68` and `Starter.cs:457-460`.
- The starter offer table lists giftshop, florist, and fast-food at `Starter.cs:65-67` and again at `Starter.cs:77-79` (the Catalog, with gym added at 76).
- Mode switch (`Modes.cs:31-39`, `106-114`, `249-257`) repeats the same service/office type list.
- `Layout.Names` (`Layout.cs:310-326`) repeats the type list again (19.2.3 finding 4).
- **Action:** One `BusinessTypes` static with `IsSelling`, `IsService`, and `IsOffice` helpers, fed from `BusinessTypeHelper` where the game has it.

#### 6. Warehouse and HQ type literal repeated (Medium)
- `"ba:businesstype_warehouse"`: `LiveDump.cs:2810, 3219, 3608`, `Close.cs:142`, `SpendMath.cs:205`, `RedoPress.cs:353, 448`.
- `"ba:businesstype_headquarters"`: `AgencyHireBridge.cs:535`, `SpendMath.cs:204`, `RedoPress.cs:322`, `Close.cs:137` (also the bare `"hq"` at `Close.cs:137`).
- **Action:** One const each in `BusinessTypes`. Covered by Finding 5's helper.

#### 7. Hardcoded service fee item names and product lists (Medium)
- `Modes.cs:218-227` returns the fee item per business type as a literal (`ba:itemname_haircuttingfee`, `hourlylawyerfee`, `hourlyprogrammerfee`, `hourlygraphicdesignerfee`, `gymcovercharge`).
- `Modes.cs:17-21` and `Supply.cs:359-407, 492-495` hardcode hair-care and styling product ids (19.2.3 finding 3).
- **Action:** Check these against `BusinessTypeHelper.GetAllProducts` and the fee lookup in vanilla before replacing (core-first rule). Do not replace blind.

#### 8. Prices, addresses, and capacities not verified against game (Medium)
- Storage shelf and rack price `1200` in `StorageShelf.cs:59`, `StorageRack.cs:10`, and `GoodsReconcile.cs:80` (`FurniturePrice`). Three copies of one number.
- `StorageShelf.UnitCapacity = 100` (`StorageShelf.cs:68`) is used for buy math (14.9.1). `StorageRack.UnitCap = 200` (`StorageRack.cs:12`) differs. `Wholesaler.StandCap = 100` (`Wholesaler.cs:81`) and `RegisterCap = 1000` (`Wholesaler.cs:88`) are design numbers.
- **Not checked in this pass:** whether any of these match the game's item or fixture data. Use `doc/gemini/cache/runtime-data.json` (19.1.1) before the next buy-math change.
- **Action:** Verify against vanilla item data. Collapse the three `1200` copies into one `StorageItemPrices` const.

#### 9. `TaxPolicy.EstimatedTaxRate = 0.25m` is a guess (Medium)
- `TaxPolicy.cs:29`. The `.decompiled` search for `TaxRate`, `taxRate`, and `TaxPercent` found no vanilla rate constant.
- The live tax path already calls `TaxHelper` (`TaxBillBridge.cs`). The reserve (14.11) should use the real bill when the game has one, and only use the estimate before the first bill.
- **Action:** Locate the vanilla rate in `TaxHelper` or `Tax*` classes. Record the result in `game-api.md`.

#### 10. Hardcoded gate facts in a test-only path (Low, latent)
- `DisplayStock.Assess` (`DisplayStock.cs:150-163`) passes a fixed address `"ba:street_seventhavenue 22"`, `registerStaffed: true`, `cleanerStaffed: true`, `staffSatisfaction: 100f`, and `scheduledOpen: false`.
- Only `DisplayStock.Gate(DisplayMorning)` reaches it, and the only callers are `DisplayStockTests.cs`. The live path (`LiveDump.cs:340`) calls `DisplayStock.Morning` and does not call `Gate`.
- Same class as 19.2.3 finding 1. If `Gate` is wired live, it inherits fabricated staffing.
- **Action:** Keep test-only. Add a comment that the facts are fixed, or pass the real facts in when a live caller appears.

#### 11. Stage numbers and magic counts (Low)
- Stage literals: `Open.cs:162` (`stage <= 1`), `Open.cs:177` (`stage >= 3`), `Layout.cs:109` (`stage >= 2`).
- `Wholesaler.cs:159` uses `item == PaperBag ? 1 : 2` as a sample count, and `Wholesaler.cs:164` uses `stands <= 1`.
- **Action:** Name the stage (`Stage.Starter`, `Stage.Scale`) and the sample count in one place. Behavior unchanged. **19.4.16 status:** shipped (`Stage.Starter`/`Scale`/`Warehouse`/`Endgame` wired into `Stage.Decide`, `Open.cs`, `Layout.cs`; `Wholesaler.PaperBagStands`/`DefaultRetailStands`/`SingleStandCount` wired into `RetailStands`, `StandFloor`; version `1.23.19`, Judge-Soak PASS 2026-12-10).

#### 12. Stage gates not yet re-read against canon (Low, pending)
- `Stage.cs:7-13`: `Stage2Cash = 150000`, `Stage2Stores = 3`, `Stage3Supplied = 5`, `Stage4Cash = 2000000`.
- 14.1 says the named thresholds change only in the story that ships them, so no change now. Re-read against START_TO_WIN in the story that next touches stage gates.

#### 13. Casing and prefix checks disagree (Low)
- `Starter.cs:347` checks `"ba:"` with `Ordinal`. `CourseGate.cs:51` checks it with `OrdinalIgnoreCase`.
- **Action:** Pick one and add a Tier 1 case.

#### 14. Hour and frame windows (Low, spec-sourced)
- Hours: `AgencyHire.cs:81-85` (8, 17, 8), `CourseRun.cs:60-62` (6, 20), `RemoteCashier.cs:98-100` and `RemoteOps.cs:46-48` (8, 16). These match PM_PLAN specs (06:00–20:00 course, 08:00–17:00 agency).
- Vanilla store hours come from `BuildingHelper.GetTodaySchedule` (19.2.3 finding 1). These fixed windows are for the mod's own staffing, not the store schedule.
- Frame counts: `TimeAdvance.cs:65`, `234`, `627` (30), `StoreOps.cs:280` (300). These are timing, not game values. Leave them.

### Tier 1 Boundary Check
- Named constants and the `"ba:"` literals in the pure files (`Modes.cs`, `Layout.cs`, `Starter.cs`, `Supply.cs`, `StoreFamily.cs`, `Wholesaler.cs`, `Advisor.cs`, `StorageShelf.cs`, `GoodsReconcile.cs`) are strings and numbers. None imports `UnityEngine` or `BigAmbitions`. **Boundary: INTACT.**
- No pure file reads a game API. The game ids are copied, not called. That is why Findings 5–7 are duplicated data, not boundary breaks.

### Recommended mini-wins (not started; Phase 1 and 3 are gated)
1. **Wave 2 (constants only):** Create one `BusinessTypes` static (Findings 5–6) and one `GameIds` static (Finding 3, `"ba:gameevent_itemcargochanged"`, cleaning station, cleaner skill). Behavior-neutral. Tier 1 asserts every copy equals its const. **19.4.1 & 19.4.6 status:** shipped (`GameIds.cs` in `1.23.4`, `BusinessTypes.cs` in `1.23.9`, both Judge-Soak PASS).
2. **Wave 2 (constants only):** Collapse the three `1200` prices and the Hampton address into one place (Findings 3 and 8). Keep values.
3. **Wave 2 (naming):** Rename the three cluster thresholds (Finding 2) with one Tier 1 test per value.
4. **Wave 1 (read-only lookup, gated):** Check fee items and product lists against `BusinessTypeHelper` (Finding 7) and the tax rate against `TaxHelper` (Finding 9). Record in `game-api.md` first.
5. **Wave 3 (behavior, soak gate):** Replace the estimated tax rate with the real bill (Finding 9). Retarget `Win.Milestone` off `$100M` in **10.7** (Finding 1).
6. **Do not swap:** Keep `StageSim` and stage gate values until their stories ship (Finding 12).

Each Wave 2 item changes `src/ChaoticCEO/`. Per PM_PLAN 19.4, each mini-win needs one commit, Tier 1, a version bump, and Judge-Soak PASS. The audit itself is docs-only, so no bump.

**Measured:** none this turn (read-only audit; no runtime session).

---

## 5. Audit Close-Out Status (2026-12-10)

- **Closed (Keep):** `Supply.ReadStores` (`LiveDump.ReadStores` keeps its `BuildingRegistrations` scan because `BuildingHelper.GetPlayerBuildingRegistrations()` returns rented-only and excludes owned stores; see 19.4.4). `WholesalerBridge.UnitsOnHand` stays custom (see Section 1 mini-win 3).
- **Read-only ID checks (Findings 5 & 7):** `Open.cs:65` and `Starter.cs:469` already share `BusinessTypes.IsStarter`; `Modes.cs` switches use `BusinessTypes.*` constants with no raw `"ba:businesstype_*"` literals left. `Modes.HairCare` (`"ba:itemname_haircareproduct"`) and `Modes.StylingChair` (`"ba:itemname_hairdresserchairmodern"`) are named constants in `Modes.cs` (`Supply.cs` wired to `Modes.HairCare` in 19.4.9); office seating prefix checks (`"ba:itemname_officechair"`, `"ba:itemname_armchair"`) remain in `Modes.cs:159-160`.
- **Finding 10 (`DisplayStock`):** Added test-only comment on `DisplayStock.Assess` (`src/ChaoticCEO/DisplayStock.cs:150`).
- **Low-priority debt:** Raw `File.AppendAllText` calls (`Rent.cs`, `StoreHealth.cs`, `Modes.cs`, `LiveDump.cs`) logged in `TECH_DEBT.md`.
- **Handed off to owning stories (gated):**
  - District caps (Sec 2 Finding 3) → **10.4**
  - `$100M` `WinNetWorth` (Sec 4 Finding 1) → **10.7**
  - Stage 2–4 gate thresholds (Sec 4 Finding 12) → next story that touches stage gates
  - Price/capacity verification (Sec 4 Finding 8) & `Layout.cs` metadata (Sec 3 Finding 4) → deferred until next **F7** `runtime-data.json` dump in-game.
