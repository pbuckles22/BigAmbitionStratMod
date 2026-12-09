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

**Assessment:** These are intentional headless bypasses because the corresponding game methods live on MonoBehaviour UI dialogs (`*Dialog`, `RealEstateSettings`) that are not instantiated when the player is outside/AFK. **Keep** the headless mutations where no static helper exists, but verify in Phase 3/4 whether `BuildingHelper` / `LoanHelper` / `BusinessHelper` expose any missing side-effects (e.g., notifications, cache invalidation).

#### 3. Private Reflection Surface (6 Bridges)
- `IntroBridge.cs`: `StoryPanel.SelectOption`, `StoryPanel.StartGame`, `IntroToGameTransition.durationBetween` — UI-private; no public API. Keep, but keep isolated in `IntroBridge`.
- `TimeAdvanceBridge.cs`: `TimeMachine._timeDistance` — private field; no public getter. Keep.
- `StaffHoldBridge.cs`: `EmployeeInstance.poachDeadlineDays` — private field; dev/soak helper only. Keep.
- `CashierBridge.cs` & `StoreOpsBridge.cs`: private fields/methods on `EmployeeStationController`, `CashRegisterController`, `EmployeeHelper` — required for Frame-0 / remote station assignment. Keep, and document exact member names in `doc/requirements/game-api.md` if game patches break them.
- `StorageShelfBridge.cs`: private static `TryGetColliderSizeAndCenter` — required for walkable shelf bounds. Keep.

#### 4. Tier 1 Headless Boundary Check
- **Status: INTACT.** All 25 files are properly confined to the Unity/Bridge layer. `LiveDump.cs` translates `GameInstance` / `BuildingRegistration` into plain DTOs (`StoreRecord`, `GoodsNeed`, `SaleTick`, `PlayerNeeds`, etc.) before calling pure decision classes.

### Recommended Phase 3/4 Mini-Wins (from 19.2.1)
1. Replace custom `BuildingFor` / `FindStore` linear scans in `FacilityDemandBridge.cs`, `WholesalerBridge.cs`, and `MarketingBridge.cs` with `BuildingHelper.GetBuildingRegistration(new Address(street, number))`.
2. Replace `HeadcountBridge.Find` linear scan with `EmployeeHelper.GetEmployeeById(role.Keep, showError: false)`.
3. Audit `WholesalerBridge.cs` stock counting against `BuildingHelper.CountTotalResourcesInStock` (adopt if semantics match `includeProducers`/`includePallets`/`includeBoxItemInstances`).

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
1. **Sequenced pair (Finding #2 `cost` before or alongside Finding #1):** Feed `SiteCandidates` from `BuildingCached.trafficIndex`, `Neighbourhood`, `GetPlayerBuildingRegistrations`-based family count, and real upfront `cost` (deposit + default layout + day-1 rent); then replace `Command_RentBuilding` with the non-UI `BizManPresentation.RentBuilding` flow (`ChangeMoneySafe` + `BuildingHelper.RentBuilding(building, marketRent, deposit)`, no `EnterBuilding`). Changes Money and live picks → soak gate applies.
2. **Wave 1 mini-win:** Add the DLC and active-rival predicates to `OpenLots`, copied from `BizManPresentation.RentBuilding` and cited by class and method (core-first rule).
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
2. **Wave 1 (Low-risk read-only lookup):** In `LiveDump.ReadStores`, iterate `BuildingHelper.GetPlayerBuildingRegistrations()` and feed `Supply.FromBuilding` product lists from `BusinessTypeHelper.GetAllProducts(building.businessTypeName)` (removing the need for the hairdresser hardcode in live play).
3. **Wave 3 (Medium-risk behavior change — soak gate):** Replace `LiveDump.SenseStaff`'s synthetic `100f`/`0f` satisfaction with real employee satisfaction readings so `StoreHealthGate.SatisfactionFloor = 50f` actually works.
4. **Reset static state:** Clear `StoreHealth._seen` on save/session reset alongside the SWAT Epic 18 static-bridge reset debt.
5. **Do not swap:** Keep `LiveDump.FixtureCargo` (nested boxes) rather than blindly adopting `BuildingHelper.CountTotalResourcesInStock`.

**Measured:** none this turn (read-only audit; no runtime session).

---

## 4. Magic Strings & Hardcoded Thresholds (`src/ChaoticCEO/`) — Story 19.2.4

*(Pending Story 19.2.4)*
