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

*(Pending Story 19.2.2)*

---

## 3. Store Operations & Logistics (`StoreHealth.cs`, `Supply.cs`, `Layout.cs`) — Story 19.2.3

*(Pending Story 19.2.3)*

---

## 4. Magic Strings & Hardcoded Thresholds (`src/ChaoticCEO/`) — Story 19.2.4

*(Pending Story 19.2.4)*
