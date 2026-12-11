# Game API

Build 3682.

## Core-First Workflow

1. Decompile all game DLLs after a patch: `powershell -File script/Decompile-GameDll.ps1 -All` → `.decompiled/` (gitignored; searchable via `rg <pattern> .decompiled`).
2. Check runtime Addressables data in `doc/gemini/cache/runtime-data.json` (opt-in dumper, Epic 19.1.1).
3. Keep all `BigAmbitions.dll` calls in `*Bridge.cs` / `LiveDump.cs` / `GameApi` adapters; pure decision classes stay Unity-free. `BridgeBoundaryTests` (Epic 19.3.1) enforces this: only `*Bridge.cs`, `LiveDump.cs`, `ChaoticCeoMod.cs`, `GameApi.cs`, and `PanelView.cs` may import game namespaces. The named `Debt` list is empty since 19.3.2: `ClosePress.cs`, `RedoPress.cs`, and `SpendDump` moved their game calls into `CloseBridge.cs`, `RedoBridge.cs`, and `SpendDumpBridge.cs`. Any new violator must move its game calls into a bridge, or be named in `Debt` as a temporary exception.
4. Log every adopted game method below.

| action | call |
| --- | --- |
| suitable building type | Helpers.BusinessTypeHelper.GetSuitableBuildingType(string businessTypeName). Wrapped by `BusinessTypeBridge.SuitableBuildingType` (19.3.1, behavior-neutral; used by the runtime dump). Unknown names return `ba:buildingtype_special`. |
| store product catalog | Helpers.BusinessTypeHelper.GetAllProducts(string businessTypeName) → HashSet of `BusinessType.businessProducts` item names (`.decompiled/BigAmbitions/Helpers/BusinessTypeHelper.cs:155`, `BusinessType.cs:134`). Wrapped by `BusinessTypeBridge.Products` (19.4.4). Feeds `Supply.FromBuilding(catalog:)`; a catalog product joins the need list only when the store sold it (units > 0). Unknown names return an empty set. |
| entrance fee item | `Helpers.BusinessTypeHelper.GetEntranceFeeNameForBusinessType(BusinessType)` (`.decompiled/BigAmbitions/Helpers/BusinessTypeHelper.cs:165`). Returns `defaultEntranceFee` or `weekendOnlyEntranceFee` for entrance-fee businesses (e.g. Gym), or `null` otherwise. Wrapped by `BusinessTypeBridge.EntranceFee` → `LiveDump.QuoteBill` → `Modes.Standard` (19.4.9). Non-entrance-fee service/office fees (`haircuttingfee`, `hourlylawyerfee`, etc.) are `ItemType.ServiceProduct` entries in `BusinessType.GetPrimaryProducts()` (`BusinessHelper.AddServiceProducts`, `.decompiled/BigAmbitions/Helpers/BusinessHelper.cs:1249`) and stay named constants in `Modes.cs` (`HairCuttingFee`, etc.). |
| player buildings (not adopted for supply) | Helpers.BuildingHelper.GetPlayerBuildingRegistrations(filter, sort) returns `RentedByPlayer` only (`.decompiled/BigAmbitions/Helpers/BuildingHelper.cs:758`). It omits owned buildings, which `Supply.PlayerStore` still counts. 19.4.4 keeps the `LiveDump.ReadStores` scan of `BuildingRegistrations` for that reason. |
| open lot DLC + rival gate | `Helpers.BuildingHelper.GetBuilding(Address)` + `SteamAPI.DLC.DlcIsOwned()` + `BigAmbitions.Rivals.RivalsHelper.IsFeatureEnabled` / `GetSpecialRival(string)` / `GetSpecialRivalState(string)`. Wrapped by `LiveDump.OpenLots` → `Rent.IsLotRentable` (19.4.2, mirrors `BizManPresentation.RentBuilding`). |
| store schedule today | `Helpers.BuildingHelper.GetTodaySchedule(BuildingRegistration)` → `ScheduleDay.isOpen`. Wrapped by `LiveDump.ScheduleOpenToday` → pure `StoreHealth.ScheduledOpenToday` (19.4.3). Same day vanilla `BusinessHelper.IsBusinessOpen` reads (`.decompiled/BigAmbitions/Helpers/BusinessHelper.cs:1321-1322`). `temporarilyClosed` stays on G1. |
| staff satisfaction | `Helpers.EmployeeHelper.GetEmployeeInstances(new EmployeeInstancesQueryInfo { withAssignedAddress = building.Address })` → `EmployeeInstance.satisfaction` (`0f..100f`, `.decompiled/BigAmbitions/Helpers/EmployeeHelper.cs:580`). Wrapped by `LiveDump.ReadEmployeeSatisfactions` → pure `StoreStaff.Satisfaction` (19.4.5). Feeds `StoreHealthGate.SatisfactionFloor` (50f). |
| close | Helpers.BusinessHelper.ShutdownBusiness |
| buy | BizManPresentation.SendBuyBuildingOffer |
| price | Buildings.Office.Headquarters.PricingManagerPlan.SetPrice |
| delivery | UI.Smartphone.Apps.BizMan.LogisticsManagers.LogisticsManagerPlanUI.AddDestination |
| clone | BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet |
| stamp | BuildingRegistration.Stamp |
| truck buy | Buildings.ContractVehicleForSale.Order |
| slot assign | Entities.VehicleSlot.AssignVehicle |
| hire | Helpers.EmployeeHelper.HireCandidate |
| cashier | Controllers.CashRegisterController.AssignEmployee |
| plan assign | Buildings.Office.Headquarters.HrManagerPlan.AssignEmployee |
| purchasing plan | UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentProductCellView.ChangeAssignedWarehouse |
| pricing plan create | UI.Smartphone.Apps.BizMan.PricingManagers.PricingManagersPlanList.AddPlan |
| staff train | Buildings.Office.Headquarters.HrManagerPlan.TrainEmployees |
| importer order | UI.Smartphone.Apps.BizMan.PurchasingAgent.PurchasingAgentPlanUI.StartOrder |
| wholesaler contract drop | Entities.DeliveryContract.Remove |
| wholesaler contract | Dialogs.WholesaleStoreManagerDialog.StartContract |
| rent | Helpers.BuildingHelper.RentBuilding |
| cleaner | CleaningStationController.AssignEmployee |
| guard | Controllers.SecurityGuardLockerController.AssignEmployee |
| uniforms | UniformLockerController.AssignUniforms |
| loan | Dialogs.BankDialog.LoanRequest |
| loan repay | LoanEntryUi.PayOffLoan |
| employee demand | Entities.EmployeeInstance.GiveBonus |
| facility place | ItemHelper.InitializeNewInstance+BuildingRegistration.AddItemInstanceToBuilding+GameManager.ChangeMoneySafe |
| taxes pay | Helpers.TaxHelper.PayCurrentTaxes |
| taxes back | Helpers.TaxHelper.PayBackTaxes |
| tax rate / due day / current-period bill | `SaveGameManager.Current.gameVariables.taxPercentage` (int percent, e.g. 25 → 0.25), `Helpers.TaxHelper.GetCurrentTaxesDueDay()` (due day or 0), and `Helpers.TaxCalculationHelper.CalculateCurrentPeriod(periodStartDay, latestRealDay, daysPerYear, taxPercentage).TotalTax` (`.decompiled/BigAmbitions/Helpers/TaxHelper.cs:426`, `TaxCalculationHelper.cs:35`). Wrapped by `TaxBillBridge.Rate`, `TaxBillBridge.DaysUntilDue`, `TaxBillBridge.CurrentPeriodTax` → pure `TaxPolicy.RateFromPercent`, `TaxPolicy.DaysUntilDue`, `TaxPolicy.EffectiveUnbilledTax` (19.4.10). |
| time advance | Timemachine.TimeMachine.SkipTime |
| sleep | BedController.PerformActivity |
| food | ItemHelper.TryToConsume |
| marketing start | Dialogs.MarketingAgencyDialog.OnMarketingSettingsSet |
| marketing stop | UI.Smartphone.Apps.BizMan.BizManMarketing.CancelAllCampaignsFromAgency |
| rival takeover decline | UI.Smartphone.Apps.BizMan.RealEstateSettings.CancelForSale |
| capacity fixtures | Helpers.BusinessHelper.UpdateCustomerCapacity |
| sell shelf cargo | ICargoHolder.RemoveFromCargo + GameManager.ChangeMoneySafe (`ba:transaction_cargoholderinventorysold`) |
| sell shelf placed | BuildingRegistration.RemoveItemInstanceFromBuilding + GameManager.ChangeMoneySafe (`ba:transaction_itemsold`) |
| pack shelf | ItemInstance.ConvertToCargoInstance + ICargoHolder.AddToCargo |
| course completed | EducationHelper.HasCompletedDiploma |
| course take | EducationHelper.Command_CompleteCourse |
| course pay | GameManager.ChangeMoneySafe (`ba:transaction_tuitionfee`) |
| agency pay | GameManager.ChangeMoneySafe (`ba:transaction_recruitmentcampaign`) |
| new-game intro continue | Intro.IntroToGameTransition.Skip once to finish the fade, then Continue once (LoadGame). If that fade still crawls, set durationBetween to 0 once and log intro.skipped. No second Skip. No MonologueUI.InstantClose. Continue while the text is still hidden sets isLoading and the button dies. |
| new-game character start | Intro.IntroCharacterCustomizer.StartGame after NamePicker.SetRandomName |
| new-game Easy start | NewGamePanel.ShowPanel(StoryMode) → StoryPanel.SelectOption(0=Easy) → StoryPanel.StartGame (`intro.newgame`) |
| fixture classification | `BigAmbitions.Items.ItemType` flags (`StorageShelf`, `ShowcaseShelf`, `PointOfSale`) on `ItemInstance.ItemCached.type` (`.decompiled/BigAmbitions.Items/BigAmbitions.Items/ItemType.cs`). Wrapped by `ItemTypeBridge.IsStorage`, `ItemTypeBridge.IsSelling`, `ItemTypeBridge.IsPointOfSale` → pure `Wholesaler.IsStorageFixture`, `IsSellingFixture`, `IsPointOfSaleFixture` with substring fallback when `ItemCached` is null (19.4.15). |

ShutdownBusiness clears the business. SendBuyBuildingOffer records the purchase. SetPrice writes retailPrices. AddDestination on the plan screen appends an empty destination to the open plan. The redo button keeps that call. On a loaded save it moves an existing `LogisticsManagerPlanDestination` onto the plan whose warehouse business name is the new warehouse. A store that is only on a delivery contract is added to that plan. If that warehouse has no plan, the redo creates one: the target is that warehouse, and the headquarters is one that already owns a logistics plan, or the headquarters building. Food items of that family leave the wholesaler contract. Then `SaveGameManager.MarkChange`. It does not call the empty append. LoadBusinessLayoutSet loads that layout into the building. SetBusinessLayout does not. ApplyInteriorDesign does not. Command_CloneItem copies the item in hand. Order creates a vehicle delivery to a warehouse. Purchase pays and spawns the truck in the world. AssignVehicle writes the vehicle onto the slot. The warehouse driver station writes the driver id from its setup and has no method of its own. HireCandidate moves the candidate onto the save. AssignEmployee writes the HR plan's employee. ChangeLogisticsManager, ChangeHeadhunter, and PricingManagerPlan.AssignEmployee write the other plans. ChangeAssignedWarehouse sets the import product's warehouse. AddPlan on the pricing list constructs the plan and adds it. TrainEmployees raises skill toward the plan's training target. StartOrder marks the import partnership active. Remove drops the delivery contract. EndContract only asks. CancelContract clears the enabled flag. StartContract is the wholesale dialog entry that creates a recurring `DeliveryContract`. The mod writes that contract onto the save with the wholesale and store addresses. Command_RentBuilding rents the building at that street and number. AssignEmployee on a cleaning station puts the cleaner on that station. AssignEmployee on a security locker puts the guard on that locker. AssignUniforms writes the store uniform. AssignEmployee on a cash register puts the cashier on that register. An empty register is hired again. The reason is retired when that address is on `EmployeeHelper.RetiredEmployees`, quit when it is on `ResignedEmployeesAndLastRegistrationAssigned`, poached when the building lists a poached employee, and absent when none of those match. Retired wins when more than one is set. `Dialogs.BankDialog.LoanRequest` is a dialog node (`DialogEntry`). It does not create the loan. `BankLoan.Fulfill` matches the playbook detail (`loan 15500`) to an open offer, and `BankLoanBridge.Take` adds the `Loan` and pays `ba:transaction_loanpayout` (10.5a.5). PayOffLoan reduces `remainingAmount` and removes the loan when it hits zero. GiveBonus clears an unmet employee demand complaint for that day. A water-cooler demand (`ba:jobdemand_watercooler`) is not that complaint. `InitializeNewInstance` creates `ba:itemname_watercooler`, `AddItemInstanceToBuilding` puts it in the employee's building, and `ChangeMoneySafe` pays the market price. PayCurrentTaxes and PayBackTaxes pay the IRS balances. SkipTime advances the clock by a span such as `1d` or `7d`. PerformActivity on a player-owned bed starts sleep. TryToConsume eats a held food item and raises hunger (and energy when the item grants it). OnMarketingSettingsSet writes `marketingCampaigns` for the selected business and agency. CancelAllCampaignsFromAgency removes that agency’s campaigns. CancelForSale removes the building from `buildingsForSale`. UpdateCustomerCapacity recalculates `customerCapacity` from the fixtures the layout placed. HasCompletedDiploma reports whether that diploma is done. `DiplomaName.MarketDemands` is the Market Demands course BizMan requires before a second business. Command_CompleteCourse(diploma, true) marks that diploma completed and sets minutes studied to the required minutes. False clears the flag and the minutes. Headless fast-forward pays `ba:transaction_tuitionfee` (`pricePerHour` times `requiredMinutes` / 60) and calls it with true only when the clock is inside 06:00–20:00 and the lesson ends by 20:00. Short cash, a zero catalog price, or a lesson that would run past close logs `course.missed` and does not complete. Advisor mode (autopilot off) logs `course.attend` and does not call it. The player does not walk to class.

## Unverified

The autopilot needs these and build 3682 has not been searched for them. Each is a discovery story (7.9 or Epic 13). A call moves to the table above only after its story records the class and method and a human check shows the change in game. Code does not call a name from this list.

| action | story | what it must do |
| --- | --- | --- |
| staff plan write | 7.9 | Write targets on an `HrManagerPlan` or a `HeadhunterPlan` |
