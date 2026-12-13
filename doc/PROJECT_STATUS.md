# Project status

**Human-readable current state.** Keep in sync with [AGENT_HANDOFF.md](../AGENT_HANDOFF.md) → *Current state* when milestones ship.

**Last updated:** 2026-12-13 (**10.5-cash.3** CMPH @ `b0ee464`; tip **1.24.3.17**; Next **10.5-cash.4**)

---

## Summary

**BigAmbitionStratMod** — Product canon: [requirements/START_TO_WIN.md](requirements/START_TO_WIN.md) + [requirements/MOD_PLAN_AUDIT.md](requirements/MOD_PLAN_AUDIT.md) + sacred operating doctrine [requirements/strategy/INDEX.md](requirements/strategy/INDEX.md) (`01`–`06`). Special Rival win, Gym-first, Option C hire gate, serial wars. Cash-first ships as mini-wins **10.5-cash.1–.15** (incl. **.1a–.1d** fluid pricing) before **10.5d**. Tip **1.24.3.17** static SchedulePolicy / unstaffed gym 24/7. Epic **19** closed 2026-12-10 at **1.23.23**. Epic **18** closed 2026-12-09 at **1.21.14.3**. One-sentence rules: [requirements/strategy.md](requirements/strategy.md).

---

## Active branch

| Branch | Role |
|--------|------|
| **`feature/10.5-cash.3-gym-hours`** | **10.5-cash.3** static SchedulePolicy, ship **1.24.3.17**. Unstaffed gym 00:00–24:00 / 0 trainer seats; staffed 14h 06:00–20:00 later. Gate: `dotnet test` 1845/1845; pytest 132 passed / 12 skipped; Release `1.24.3.17+1151`, 0 warnings. Human + Judge PASS 2026-12-13: `soak.judge status=pass reason=sales day=2 sales=4611.6 version=1.24.3.17`; `Check-SoakWall` `status=pass reason=wall n=24 mean=11.75 max=13.37`. Live: `54 3rd Street`; `schedule.applied hours=0-24 shifts=0`. Landed on `origin/main` @ `b0ee464`. Feature branch kept after CMPH. Next: **10.5-cash.4**. |
| **`feature/10.5-cash.2-gym-drinks`** | **10.5-cash.2** gym drinks wholesaler, ship **1.24.3.16**. Lightweight contract for `ba:itemname_energydrink` + `ba:itemname_sodacan` when cash > reserve + $2,500. Gate: `dotnet test` 1836/1836; pytest 132 passed / 12 skipped; Release `1.24.3.16+1144`, 0 warnings. Human + Judge PASS 2026-12-13: `soak.judge status=pass reason=sales day=2 sales=4196.8 version=1.24.3.16`; `Check-SoakWall` `status=pass reason=wall n=11 mean=12.28 max=16.05`. Live: `46 3rd Street`; `drinks.contracted` day 2; energy `sold=63` day 4. Landed on `origin/main` @ `fb3cfdc`. Feature branch kept after CMPH. Next: **10.5-cash.3**. |
| **`feature/10.5-cash.1d-midnight-fluid`** | **10.5-cash.1d** midnight fluid pass, ship **1.24.3.15**. `FluidPricing` competitor scan, ≥85% squeeze, −2% defense, `price.set`. Gate: `dotnet test` 1832/1832; pytest 132 passed / 12 skipped; Release `1.24.3.15+1140`, 0 warnings. Human + Judge PASS 2026-12-13: `soak.judge status=pass reason=sales day=2 sales=3879.6 version=1.24.3.15`; `Check-SoakWall` `status=pass reason=wall n=9 mean=11.57 max=13.73`. Live: GD day 3 `24.40 → 25.62` `mode=capacity_squeeze`; Hamptons day 9 `31.08 → 32.63`; no `pricing.hired`. Landed on `origin/main` @ `7db517c`. Feature branch kept after CMPH. Next: **10.5-cash.2**. |
| **`feature/10.5-cash.1c-no-pricing-hire`** | **10.5-cash.1c** stop Pricing Manager hire, ship **1.24.3.14**. `UseNativePricingManager = false`; `PricingStaff` / `PricingStaffBridge` skip order/hire/seat/bind; Walk-Soak `reason=hr2`. Gate: `dotnet test` 1822/1822; pytest 132 passed / 12 skipped; Release `1.24.3.14+1135`, 0 warnings. Human + Judge PASS 2026-12-13: `soak.judge status=pass reason=sales day=2 sales=3879.6 version=1.24.3.14`; `Check-SoakWall` `status=pass reason=wall n=24 mean=12.13 max=13.31`; `soak.walk status=pass reason=hr2 day=20 sales=3879.6`. Live: HQ `40 2nd Street`; two `hr.hired`; no `pricing.hired`. Landed on `origin/main` @ `ab0d358`. Feature branch kept after CMPH. Next: **10.5-cash.1d**. |
| **`feature/10.5-cash.1b-gym-fluid-cover`** | **10.5-cash.1b** gym Regime 1, ship **1.24.3.13**. `FluidPricing` + `GymCover.Night`: units-held +5% climb, refuse above `MarketPriceBridge.HighestAcceptable`, profit step-back + 5-day cooldown, `price.set`. Gate: `dotnet test` 1819/1819; pytest 131 passed / 12 skipped; Release `1.24.3.13+1130`, 0 warnings. Human + Judge PASS 2026-12-12: `soak.judge status=pass reason=sales day=2 sales=4142.25 version=1.24.3.13`; `Check-SoakWall` `status=pass reason=wall n=10 mean=11.87 max=13.22`. Live: IC day 3 `23.67 → 24.85` under `ceiling=24.91`; Hamptons day 7 `31.08 → 32.63` under `ceiling=32.71`. Landed on `origin/main` @ `3b8d0fb`. Feature branch kept after CMPH. Next: **10.5-cash.1c**. |
| **`feature/10.5-cash.1a-fluid-pricing-doctrine`** | **10.5-cash.1a** fluid pricing doctrine (docs only; no version bump). Sacred [05_pricing_and_monopoly.md](requirements/strategy/05_pricing_and_monopoly.md): once-daily `day.rolled`, live acceptable ceiling, MinViablePrice, 4-regime table, `UseNativePricingManager = false`. Synced `01`, `strategy.md`, `INDEX`, PM_PLAN, AGENT_HANDOFF. Landed on `origin/main` @ `54b9e7a`. Feature branch kept after CMPH. |
| **`feature/10.5-cash.1-gym-market-cover`** | **10.5-cash.1** gym cover near live market, ship **1.24.3.12**. Seed `ba:itemname_gymcovercharge` at 0.95× live district market, never `$8.00`. Pre-HQ nightly +5% climb while satisfaction holds. Gate: `dotnet test` 1801/1801; pytest 131 passed / 12 skipped; Release `1.24.3.12+1126`, 0 warnings. Human + Judge PASS 2026-12-12: `soak.judge status=pass reason=sales day=2 sales=4050.4 version=1.24.3.12`; `Check-SoakWall` `status=pass reason=wall n=11 mean=12.13 max=12.99`. Live: starter `48 3rd Street`; `bill.quoted` day 1 `price=24.40`, day 4 `25.62`, day 5 `26.90` (**defect:** stuck above ceiling — **10.5-cash.1b**). Landed on `origin/main` @ `ae95f05`. Feature branch kept after CMPH. |
| **`feature/docs-strategy-canon`** | Docs-only sacred strategy (`INDEX` + `01`–`06`), PM_PLAN **10.5-cash.1–.15**, `sacred-strategy.mdc`. No version bump. CMPH 2026-12-12: landed `origin/main` @ `a523c10`. Feature branch kept. Parked cash-first WIP remains on `feature/10.5-cash-max-open-store` stash (not the target). |
| **`feature/10.5c-pricing-manager`** | **10.5c** Pricing Manager, ship **1.24.3.11**. One Pricing Manager per district at HQ. HQ staff bind onto an HR plan. Morning `audit.summary` includes `unboundHr`. Gate: `dotnet test` 1791/1791; pytest 131 passed / 12 skipped; Release `1.24.3.11+1117`, 0 warnings. Human + Judge PASS 2026-12-12: `soak.walk status=pass reason=pricing day=17 sales=1272.0 version=1.24.3.11`; `soak.judge status=pass reason=sales day=2 sales=1272.0`; `Check-SoakWall` `status=pass reason=wall n=17 mean=12.17 max=13.22`. Live: HQ `40 2nd Street`; `pricing.bound` day 17 Garment District; continue bound Shirley to HR and hired a second manager for Industry City; `unboundHr=0`. Landed on `origin/main` @ `f7b683a`. Feature branch kept after CMPH. |
| **`feature/10.5b.2-soak-ladder`** | **10.5b.2** soak ladder walker, ship **1.24.3.10**. `Walk-Soak.py` walks `ceo.log` with the live game: sales, each store open, HQ, first HR, second HR. Prints each step and stops on PASS or FAIL. Day-6 sales gate stays. Gate: `dotnet test` 1772/1772; pytest 125 passed / 12 skipped; Release `1.24.3.10+1109`, 0 warnings. Human + Judge PASS 2026-12-12: `soak.walk status=pass reason=hr2 day=25 sales=1272.0 version=1.24.3.10`; `soak.judge status=pass reason=sales day=2 sales=1272.0`; `Check-SoakWall` `status=pass reason=wall n=24 mean=12.04 max=13.26`. Live: HQ `43 3rd Street` day 14; first `hr.hired` day 16; second `hr.hired` day 25 skill=33. Landed on `origin/main` @ `afb9b34`. Feature branch kept after CMPH. |
| **`feature/10.5b.1-hr-occupancy`** | **10.5b.1** HR combined occupancy, ship **1.24.3.9**. Claim of a waiting store hire counts as looking to hire. Next HR search starts at 95% of combined seats. Gate: `dotnet test` 1772/1772; pytest 114 passed / 12 skipped; Release `1.24.3.9+1107`, 0 warnings. Human + Judge PASS 2026-12-12: `soak.judge status=pass reason=sales day=2 sales=1272.0 version=1.24.3.9`; `Check-SoakWall` `status=pass reason=wall n=5 mean=11.39 max=12.8`. Live continue: HQ `60 1st Street` day 17; first `hr.hired` day 18; second `agency.ordered hrmanager` day 25; second `hr.hired` day 26 skill=42. Landed on `origin/main` @ `bf50063`. Feature branch kept after CMPH. |
| **`feature/10.5b-hr-manager`** | **10.5b** HR Manager, ship **1.24.3.8**. First HR hired, seated, and bound at HQ. Esc parks skip and leaves autopilot on. F6 toggles skip only. Gate: `dotnet test` 1764/1764; pytest 114 passed / 12 skipped; Release `1.24.3.8+1103`, 0 warnings. Human + Judge PASS 2026-12-12 (CMPH): `soak.judge status=pass reason=sales day=2 sales=1272.0 version=1.24.3.8`; `Check-SoakWall` `status=pass reason=wall n=23 mean=12.12 max=13.31`; live `hr.hired` day 11 at `37 3rd Street`; stores `ready=true`. **Out:** **10.5b.1** combined occupancy. Day 23 filled 20/20 with one manager; Claim of a waiting store hire did not start the next HR search. Landed on `origin/main` @ `aeafcd0`. Feature branch kept after CMPH. |
| **`feature/10.5a.5-bank-loans`** | **10.5a.5** Bank loans pay out, ship **1.24.2.18**. `BankLoan.Fulfill` matches the playbook amount to an open offer; `ExecuteLoan` calls `BankLoanBridge.Take` and writes `loan.taken` only after `ba:transaction_loanpayout`. `Dialogs.BankDialog.LoanRequest` stays a dialog node. Gate: `dotnet test` 1708/1708; pytest 107 passed / 12 skipped; Release `1.24.2.18+1062`, 0 warnings. Human + Judge PASS 2026-12-11 (CMPH): `soak.judge status=pass reason=sales day=2 sales=1328.0 version=1.24.2.18` (`day1_to_day5_sec=174.5`); `Check-SoakWall` `status=pass reason=wall n=6 mean=12.03 max=13.14`; `spend.cash` day 5 `open=12034.09 close=15524.94` with payout `7750`. **Out:** repay still logs without `PayOffLoan`. Landed on `origin/main` @ `3f8e84a`. Kept after CMPH. |
| **`feature/10.5a3-delivery-pad`** | **10.5a.3** Blueprint delivery spot and hand truck, ship **1.24.2.17**. `DeliveryPad.Install` uses the GymWholesalers pose. `DeliveryPad.Accept` rejects a prefab-default pair. Gate: `dotnet test` 1706/1706; pytest 107 passed / 12 skipped; Release `1.24.2.17+1058`. Human + Judge PASS 2026-12-11 (CMPH): `soak.judge status=pass reason=sales day=2 sales=1272.0 version=1.24.2.17`; `soak.wall status=pass mean=12.22 max=13.22 n=21`. Five `delivery.kept` lines. Landed on `origin/main` @ `f9f973d`. Kept after CMPH. |
| **`feature/10.5a2-store3-staff-fitout`** | **10.5a.2** Gym cashier gate, ship **1.24.2.14**. A Gym signs no wholesaler contract, so `Cashier.Hire` never succeeded and the fit-out cashier step blocked `TryFitOut` for every later store. `FitOut.CashierNeeded` and `FitOut.Progress` (cashier only for contract-signing stores), wired in `LiveDump.FitProgress`. Gate: `dotnet test` 1703/1703; pytest 107 passed / 12 skipped; Release 0 warnings, installed `1.24.2.14`. Human + Judge PASS 2026-12-10 (CMPH): `soak.judge status=pass reason=sales day=2 sales=1272.0 version=1.24.2.14`; `soak.wall status=pass mean=12.41 max=13.18 n=19`. Stores 6, 26, 34, 36 fitted and Ready in sequence. The 9th Avenue case from the story was not reproduced in this run. Owner CMPH 2026-12-10. Landed on `origin/main` @ `3810644`. Kept after CMPH. |
| **`feature/10.5a4-f6-timeskip-only`** | **10.5a.4** F6 pauses time skip only; autopilot stays on, ship **1.24.2.13**. `Controls.ToggleSkipOnly` (F6 off keeps `Autopilot.Enabled`), `Controls.AcceptHotkey` 0.25s debounce, InputSystem-only F6, `RecordSynced` appends every transition, `TimeAdvanceBridge.Cancel` clears `_disableCancel`. Root cause of the "F6 does not stop" report was a keybind clash with Chauffeur (`fastforward=on`); config set to `fastforward=off`. Gate: `dotnet test` 1700/1700; pytest 107 passed / 12 skipped; Release 0 warnings, installed `1.24.2.13`. Judge `status=pass reason=sales day=2 sales=1272.0 version=1.24.2.13`; wall `status=pass mean=12.14 max=15.44 n=20` (`day=22 sales=1728.0`); `hq.rented` day 17. Owner CMPH 2026-12-10. Landed on `origin/main` @ `4791792`. Kept after CMPH. |
| **`feature/10.5a1-hq-resume`** | **10.5a.1** HQ course survives a stuck-store pause, ship **1.24.2.7**. `Autopilot.StallPaused` + `Controls.StallPause` (stall pause only); `HqGate.MayAdvance` lets HQ run on stall pause, not on user pause or dry run; `ReleaseCourse` takes the HQ autopilot override. Gate: `dotnet test` 1695/1695; pytest 107 passed / 12 skipped; Release 0 warnings, installed `1.24.2.7`. Live run (CMPH 2026-12-10): `course.studied … headquarters done=840/1080` day 14; `autopilot.paused reason=stuck gate=g3 place=ba:street_ninthavenue 2` day 14; `course.taken … headquarters price=640` day 16; `hq.rented` day 17 at `40 2nd Street`; judge `status=pass reason=sales day=2 sales=1288.0 version=1.24.2.7`; wall `mean=12.53`. Landed on `origin/main` @ `ad98300`. Kept after CMPH. |
| **`feature/10.5a-stage2-hq`** | **10.5a** Stage 2 gate + HQ rent & fit-out ship **1.24.2.4** (multi-day Headquarters course on consecutive school days; ghost-cleaner fix; PruneOrphanShifts). Gate: `dotnet test` 1688/1688; pytest 107 passed / 12 skipped; Release 0 warnings, installed `1.24.2.4`. Human + Judge PASS 2026-12-10: `Judge-Soak` `status=pass reason=sales day=2 sales=1272.0 version=1.24.2.4`; `Check-SoakWall` exit 0 `mean=11.01 max=12.99 n=15` (`day=17 sales=1728.0`); HQ `43 3rd Street` rented day 16. **Caveat:** HQ funded by autopilot bank loans on days 5–6 (`loan 15500`, `loan 16493`) — not organic. Delivery-pad placement still wrong (next story). Landed on `origin/main` @ `edf8d3d`. Kept after CMPH. |
| **`feature/10.4-stage1-scale-2`** | **10.4** Stage 1 scale ship **1.24.1.3**. Re-cut cleanly on `main` @ `1.23.23`: `StoreLot.IsRentable`, `Where.DecideStageOne`, `Open.RecordDecided`, roll-time `RunAutopilot` during SkipTime, daytime `TryFitOutDaytime` (`CourseRun.IsSchoolOpen`), remote layout in `RunFitOutStep`, `MatchCapacityIfNeeded` after `ops.assigned`, and `soak_judge.py` `autopilot_absent` gate. Gate: `dotnet test` 1679/1679; pytest 107 passed / 12 skipped; `py_compile` clean; Release 0 warnings, installed `1.24.1.3`. Human + Judge PASS 2026-12-10: `status=pass reason=sales day=2 sales=1272.0 version=1.24.1.3` (`day1_to_day5_sec=136.4`); `Check-SoakWall` exit 0 `mean=11.70 max=12.94 n=8` (`day=10 sales=1776.0`); Store #2 (`Starter Gym 7AV22 TH`) `ready=true`, `customers=222`, `revenue=1776`, `profit=+$1,469.96`; Store #3 (`2 8th Avenue`) rented day 8. Kept after CMPH. |
| **`feature/19.4.21-static-state-flakes`** | **19.4.21** + Epic **19** SWAT close (tests + docs only; tip stays **1.23.23**). Verified production resets for `CeoLedger`, `StoreHealth._seen`, and `StorageShelf.FacingGap`; serialized all 20 global-singleton test classes under `[Collection(nameof(CeoLedgerState))]`; logged remaining low-priority Epic 19 & SWAT WARN items in `TECH_DEBT.md`. Gate: 3x consecutive green full `dotnet test` (1643/1643 × 3), pytest 104 passed / 12 skipped, `py_compile` clean, Release 0 warnings (`1.23.23`). Kept after CMPH + SWAT. |
| **`feature/19.4.20-loan-cap-and-events`** | **19.4.20** ship **1.23.23**. Wave 3 (Sec 1 Finding 2): pure `BankLoan.MaxBorrowable` wired into `BankLoanBridge.Offers`/`Take` (economy + remaining bank cap) + `GameEvent.Invoke(GameIds.EventNewLoan)` and `MarketingBridge.Start` `GameEvent.Invoke(GameIds.EventNewMarketing)`; logged `RivalTakeoverBridge.Decline` Hamptons collider debt in `TECH_DEBT.md`. Gate: `dotnet test` 1643/1643; pytest 104 passed / 12 skipped; Release 0 warnings, installed `1.23.23`. Human + Judge PASS 2026-12-10: `status=pass reason=sales day=2 sales=1272.0 version=1.23.23` (`day1_to_day5_sec=123.4`); `Check-SoakWall` exit 0 `mean=11.17 max=13.19 n=23` (`day=25 sales=1352.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.19-wholesaler-delivery-fee`** | **19.4.19** ship **1.23.22**. Wave 3 (Sec 1 Finding 2): `WholesalerBridge.Live` reads `WholesaleStoreSettings.deliveryFee` via `BuildingFor` (`Wholesaler.ContractDeliveryFee`) instead of `0f` and invokes `GameEvent.Invoke(GameIds.EventNewDeliveryContract)`. Gate: `dotnet test` 1640/1640; pytest 104 passed / 12 skipped; Release 0 warnings, installed `1.23.22`. Human + Judge PASS 2026-12-10: `status=pass reason=sales day=2 sales=1288.0 version=1.23.22` (`day1_to_day5_sec=352.9`); `Check-SoakWall` exit 0 `mean=11.08 max=12.83 n=7` (`day=9 sales=1352.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.18-bill-stored-prices`** | **19.4.18** ship **1.23.21**. Wave 3 (Sec 1 Finding 2): pure `Prices.ApplyRetailAndStored` wired into `BillBridge.Live` so both `retailPrices` and `storedRetailPrices` update together (mirroring `PricingManagerPlan.SetPrice`); plus read-only audit close-out notes (`doc/audit/core-first-audit.md`, `TECH_DEBT.md`, `DisplayStock.Assess` test-only comment). Gate: `dotnet test` 1637/1637; pytest 104 passed / 12 skipped; Release 0 warnings, installed `1.23.21`. Human + Judge PASS 2026-12-10: `status=pass reason=sales day=2 sales=1312.0 version=1.23.21` (`day1_to_day5_sec=140.4`); `Check-SoakWall` exit 0 `mean=10.97 max=13.05 n=10` (`day=12 sales=1376.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.17-ba-prefix-casing`** | **19.4.17** ship **1.23.20**. Wave 2 (Sec 4 Finding 13) + `OpenLots` starter-building filter: aligned `Starter.DisplayNeighborhood` `"ba:"`/`"neighborhood_"` prefix checks to `StringComparison.OrdinalIgnoreCase` (matching `CourseGate.Slug`); fixed latent `OpenLots` empty-Office rent bug (`Starter.BuildingTypeMatches`, `StarterBridge.Offers` building-type check, `Rent.IsLotRentable(..., hasStarterOffer)` wired in `LiveDump.OpenLots`); harvested `test_empty_office_rent_no_pick_fails_no_sales`. Gate: `dotnet test` 1634/1634; pytest 104 passed / 12 skipped; Release 0 warnings, installed `1.23.20`. Human + Judge PASS 2026-12-10: `status=pass reason=sales day=2 sales=1272.0 version=1.23.20`; `Check-SoakWall` exit 0 `mean=11.13 max=12.73 n=8` (`day=10 sales=1352.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.16-stage-and-stand-constants`** | **19.4.16** ship **1.23.19**. Wave 2 (Sec 4 Finding 11): named `Stage` constants (`Starter`/`Scale`/`Warehouse`/`Endgame`) wired into `Stage.Decide`/`Open.cs`/`Layout.cs` and `Wholesaler` stand constants (`PaperBagStands`/`DefaultRetailStands`/`SingleStandCount`) wired into `RetailStands`/`StandFloor`. Behavior-neutral. Gate: `dotnet test` 1628/1628; pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.19`. Human + Judge PASS 2026-12-10: `status=pass reason=sales day=2 sales=1288.0 version=1.23.19`; `Check-SoakWall` exit 0 `mean=11.26 max=12.96 n=12` (`day=14 sales=1352.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.15-fixture-classification`** | **19.4.15** ship **1.23.18**. Wave 1/3 (Sec 4 Finding 4): `ItemTypeBridge` wraps vanilla `ItemType` flags (`StorageShelf`, `ShowcaseShelf`, `PointOfSale`) on `ItemInstance.ItemCached.type` for `WholesalerBridge`, `RemoteShelfBridge`, and `StorageShelfBridge`; pure `Wholesaler` keeps flag overrides + locked substring fallback. Gate: `dotnet test` 1624/1624; pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.18`. Human + Judge PASS 2026-12-10: `status=pass reason=sales day=2 sales=1288.0 version=1.23.18`; `Check-SoakWall` exit 0 `mean=11.24 max=13.07 n=36` (`day=38 sales=1352.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.14-rent-bridge`** | **19.4.14** ship **1.23.17**. Wave 3 (Sec 2 Finding 1): replaced `Command_RentBuilding` in `RentBridge.Live` with non-UI `BizManPresentation.RentBuilding` flow (`Rent.CanAfford`, `GameManager.ChangeMoneySafe`, `BuildingHelper.RentBuilding`, no `EnterBuilding`). Gate: `dotnet test` 1611/1611; pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.17`. Human + Judge PASS 2026-12-10: `status=pass reason=sales day=2 sales=1376.0 version=1.23.17`; `Check-SoakWall` exit 0 `mean=10.69 max=13.06 n=6` (`day=8 sales=1456.0`); real daily rent `rent=22` confirmed in `ceo.log`; clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.13-site-candidates`** | **19.4.13** ship **1.23.16**. Wave 3 (Sec 2 Finding 2): `LiveDump.SiteCandidates` feeds real `trafficIndex`, `Neighbourhood`, player `familyOnStreet`/`businessesInNeighborhood`, and upfront rent `cost` (`deposit + defaultLayoutPrice + dailyRent` via pure `Where.UpfrontRentCost`). Gate: `dotnet test` 1609/1609; pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.16`. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1272.0 version=1.23.16`; `Check-SoakWall` exit 0 `mean=11.62 max=12.84 n=6` (`day=8 sales=1352.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.12-shared-constants`** | **19.4.12** ship **1.23.15**. Wave 2 (Sec 4 Finding 3): aliased the 6 remaining duplicated cross-class constant pairs to their canonical owners (`ReserveDays`, `HealCap`, `HealStrikeMax`, `CloseLimit`, `PaybackMax`, `StartHour`/`EndHour`). Gate: `dotnet test` 1606/1606 (`StoreHealthTests` parallel flake passed 23/23 on rerun); pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.15`. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1272.0 version=1.23.15`; `Check-SoakWall` exit 0 `mean=11.36 max=13.53 n=7` (`day=9 sales=1352.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.11-rent-zero-reject`** | **19.4.11** ship **1.23.14**. Wave 1/2 (Sec 2 Finding 5): `Rent.Choose` rejects `DailyRent <= 0m` (matching `Where.Decide`); `LiveDump.OpenLots` feeds `def.GetBuildingDailyMarketRent()` instead of `registration.RentPerDay` (which is `0` on unrented buildings). Gate: `dotnet test` 1598/1598; pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.14`. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1400.0 version=1.23.14`; `Check-SoakWall` exit 0 `mean=11.07 max=12.67 n=6` (`day=8 sales=1456.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.10-tax-bill`** | **19.4.10** ship **1.23.13**. Wave 1/3 (Finding 9): `TaxBillBridge.Rate`/`DaysUntilDue`/`CurrentPeriodTax` wrap `gameVariables.taxPercentage`, `TaxHelper.GetCurrentTaxesDueDay`, and `TaxCalculationHelper.CalculateCurrentPeriod`; pure `TaxPolicy.RateFromPercent`, `DaysUntilDue`, `EffectiveUnbilledTax`; live `daysUntilDue` wired in `LiveDump.TryTaxes`/`LivePlaybook`. Gate: `dotnet test` 1596/1596; pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.13`. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1664.0 version=1.23.13`; `Check-SoakWall` exit 0 `mean=11.60 max=13.13 n=6` (`day=8 sales=1728.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.9-fee-items-and-products`** | **19.4.9** ship **1.23.12**. Wave 1/2 (Finding 7): `BusinessTypeBridge.EntranceFee` wraps `BusinessTypeHelper.GetEntranceFeeNameForBusinessType` for `LiveDump.QuoteBill` → `Modes.Standard`; 5 fee IDs centralized in `Modes.cs`; 4 `Supply.cs` haircare literals replaced with `Modes.HairCare`. Gate: `dotnet test` 1592/1592; pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.12`. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1608.0 version=1.23.12`; `Check-SoakWall` exit 0 `mean=11.53 max=12.76 n=6` (`day=8 sales=1688.0`); `bill.quoted` `ba:itemname_gymcovercharge` `8.00`; clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.8-storehealth-seen-reset`** | **19.4.8** ship **1.23.11**. Static-state reset: `StoreHealth.Reset()` in `ChaoticCeoMod.OnLoadAsync` and `StoreHealth.ResetIfNewSave(current)` in `LiveDump.RunAutopilotDay` clear `_seen` across mod reloads and back-to-back new games in one boot. Gate: `dotnet test` 1589/1589; pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.11`. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1664.0 version=1.23.11`; `Check-SoakWall` exit 0 `mean=11.15 max=12.78 n=7` (`day=9 sales=1728.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.7-cluster-thresholds`** | **19.4.7** ship **1.23.10**. Wave 2: renamed the cluster thresholds to name their rule, values unchanged: `Where.SiteClusterMin` (2), `Layout.CloneClusterMin` (3), `Advisor.AdviceClusterMin` (3). Gate: `dotnet test` 1586/1586; pytest 103 passed / 12 skipped; Release 0 warnings, installed `1.23.10`. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1664.0 version=1.23.10`; `Check-SoakWall` exit 0 `mean=11.28 max=12.64 n=5`; no error lines in `ceo.log`. Landed on `main` (see the land sha in the commit log). Kept after CMPH. |
| **`feature/19.4.6-business-types`** | **19.4.6** ship **1.23.9**. Wave 2: centralized all 24 `ba:businesstype_*` literals and `IsStarter` into pure `BusinessTypes.cs` (behavior-neutral; `GraphicsDesignAgency` kept as-is for a single-spot fix later). Gate: `dotnet test` 1580/1580 (`SceneSettleTests` parallel flake passed 8/8 on rerun); pytest 103 passed / 12 skipped; Release 0 warnings. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1712.0 version=1.23.9`; `Check-SoakWall` exit 0 `mean=11.35 max=12.89 n=33` (`day=35 sales=1776.0`); clean `ceo.log`. Kept after CMPH. |
| **`feature/19.4.5-staff-satisfaction`** | **19.4.5** ship **1.23.8**. Wave 3: `LiveDump.SenseStaff` feeds real `EmployeeInstance.satisfaction` readings via `EmployeeHelper.GetEmployeeInstances` and pure `StoreStaff.Satisfaction` so `StoreHealthGate.SatisfactionFloor` (50f) works. Gate: `dotnet test` 1576/1576; pytest 103 passed / 12 skipped; Release 0 warnings. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1608.0 version=1.23.8`; `Check-SoakWall` exit 0 `mean=11.45 max=12.87 n=18`; no error lines in `ceo.log`. Kept after CMPH. |
| **`feature/19.4.4-supply-product-feed`** | **19.4.4** ship **1.23.7**. Wave 1: `Supply.FromBuilding` takes the product catalog from `BusinessTypeHelper.GetAllProducts` (`BusinessTypeBridge.Products`); a catalog product counts only when sold (units > 0). `ReadStores` keeps the `BuildingRegistrations` scan (vanilla `GetPlayerBuildingRegistrations` is rented-only). Gate: `dotnet test` 1572/1572; pytest 103 passed / 12 skipped; Release `1.23.7+964` 0 warnings. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1688.0 version=1.23.7`; `Check-SoakWall` exit 0 `mean=11.46 max=12.97 n=7`; no error lines in `ceo.log`. Land `980bcda` on `main` (feature commit `3dd9469`). Kept after CMPH. |
| **`feature/19.4.3-schedule-open-feed`** | **19.4.3** ship **1.23.6**. Wave 1: `LiveDump` `scheduledOpen` from `BuildingHelper.GetTodaySchedule` via pure `StoreHealth.ScheduledOpenToday`. Gate: `dotnet test` 1569/1569 (one flaky `GameLogTests` run, see TECH_DEBT); pytest 103 passed / 12 skipped; Release `1.23.6+961` 0 warnings. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1688.0 version=1.23.6`; `Check-SoakWall` exit 0 `mean=11.26 max=12.77 n=7`. Caveat: no live `store.health` line in that run (skipped under clock skip). Land `da2e9d5` on `main` (feature commit `d32f8e5`). Kept after CMPH. |
| **`feature/19.4.2-openlots-dlc-rival`** | **19.4.2** ship **1.23.5**. Wave 1 mini-win: added DLC ownership and active Special Rival predicates to `LiveDump.OpenLots` via pure `Rent.IsLotRentable` (mirrors `BizManPresentation.RentBuilding`). Gate: `dotnet test` 1565/1565; pytest 103 passed / 12 skipped; Release 0 warnings. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1664.0 version=1.23.5`; `Check-SoakWall` exit 0 `mean=11.56 max=12.78 n=6`. Kept after CMPH. |
| **`feature/19.4.1-game-ids-constants`** | **19.4.1** ship **1.23.4**. Wave 2 mini-win: centralized copied game IDs & storage prices into pure `GameIds.cs`; marked `HeadcountBridge.Find` & `BuildingFor`/`FindStore` as **Keep** in `doc/audit/core-first-audit.md` (static-cache rationale); queued `OpenLots` DLC + active-rival predicates next. Gate: `dotnet test` 1562/1562; pytest 103 passed / 12 skipped; Release 0 warnings. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1608.0 version=1.23.4`; `Check-SoakWall` exit 0 `mean=11.14 max=12.72 n=5`. Land `c7d4e64` on `main`. Kept after CMPH. |
| **`feature/19.3.2-split-debt-files`** | **19.3.2** ship **1.23.3**. `ClosePress`/`RedoPress`/`SpendDump` game calls moved into `CloseBridge.cs`, `RedoBridge.cs`, `SpendDumpBridge.cs`; `BridgeBoundaryTests.Debt` empty. Gate: `dotnet test` 1558/1558; pytest 103 passed / 12 skipped; Release `1.23.3+955`. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1688.0 version=1.23.3`; `Check-SoakWall` exit 0 mean=11.15. Land `265990b` on `main`. Kept after CMPH. |
| **`feature/19.1.1-runtime-dumper`** | **19.1.1** ship **1.23.1**. Opt-in F7 runtime Addressables dump (`runtime-data.json`, `runtime.dumped`), never on `mod.loaded`. Human PASS 2026-12-09; Judge-Soak `status=pass reason=sales day=2 sales=1688.0 version=1.23.1`; `Check-SoakWall` mean=10.88. Gate: pytest 103 passed / 12 skipped; `dotnet test` 1555/1555; Release build 0 warnings. Land `c77c0aa` on `main`. Kept after CMPH. |
| **`feature/19.3.1-bridge-boundary`** | **19.3.1** ship **1.23.2**. `BusinessTypeBridge` pilot, `BridgeBoundaryTests` guard (red with empty debt, green with 3 named debt files). Gate: `dotnet test` 1558/1558; pytest 103 passed / 12 skipped; Release `1.23.2+953`. Human + Judge PASS 2026-12-09: `status=pass reason=sales day=2 sales=1688.0 version=1.23.2`; `Check-SoakWall` mean=10.98. Land `cb0e3ab` on `main`. Kept after CMPH. |
| **`feature/rules-branch-deletion`** | Rules only, no product change, no version bump, no human check. Removes `CMPHD` and every branch-delete wording from the ship rules and skills. No ship command deletes a branch; delete only on an explicit user “delete”. Mirrored in user-global `git-branch-deletion.mdc`. Gate: pytest 103 passed / 12 skipped; `dotnet test` 1551/1551. Land `2278d0a` on `main`. Kept after CMPH. |
| **`feature/19.2.4-magic-strings-audit`** | **19.2.4** read-only audit of magic strings and hardcoded thresholds across `src/ChaoticCEO/` → `doc/audit/core-first-audit.md` Section 4. Docs only, no version bump, no human check. Gate: pytest 103 passed / 12 skipped; `dotnet test` 1551/1551; Release build 0 warnings. Land `216c2ad` on `main`. Kept after CMPH. |
| **`feature/19.2.3-audit-ops-logistics`** | **19.2.3** read-only audit of `StoreHealth.cs`, `Supply.cs`, `Layout.cs` → `doc/audit/core-first-audit.md` Section 3. Docs only, no version bump, no human check. Gate: pytest 103 passed / 12 skipped. Land `f1c8da5` on `main`. Kept after CMPH. |
| **`feature/19.2.2-audit-where-rent`** | **19.2.2** read-only audit of `Where.cs`, `Rent.cs` (`RentLot`; `StoreLot.cs` absent) → `doc/audit/core-first-audit.md` Section 2. Docs only, no version bump, no human check. Gate: pytest 103 passed / 12 skipped. Land `b7337a6` on `main`. Kept after CMPH. |
| **`feature/19.2.1-audit-bridges`** | **19.2.1** read-only audit of `LiveDump.cs` and `*Bridge.cs` → `doc/audit/core-first-audit.md`. Docs only, no version bump, no human check. Gate: pytest 103 passed / 12 skipped. Land `c8b8e31` on `main`. Kept after CMPH. |
| **`feature/core-first-0.1-decompile-pipeline`** | **Epic 19 Phase 0** (19.0.1 decompile pipeline, 19.0.2 core-first rule and API registry). Docs/tooling only: `.decompiled/` (gitignored, 17 `BigAmbitions*.dll`, 2,544 files), `.rgignore`, `script/Decompile-GameDll.ps1 -All`, `.cursor/rules/core-first.mdc`, `doc/requirements/game-api.md`. No `src/` change, no version bump, no human check. Gate: pytest 103 passed / 12 skipped; `dotnet test` 1551/1551. Land `7f586da` on `main`. Kept after CMPH. |
| **`feature/10.4a-store-names`** | **10.4a** ship **1.22.1**. Unique store names: base + address + neighborhood initials (`Starter Gym 7AV30 TH`), `store.named` in `ceo.log`. Human PASS 2026-12-09; Judge-Soak `status=pass reason=sales` sales=1688. Land `5d20b5a` on `main`. Kept after CMPH. |
| **`feature/18.10-agency-hire-fees`** | **18.10** ship **1.21.14.3**. Agency hire fees, real campaigns, full-time trainers, parallel skills. Human PASS 2026-12-09. Kept after CMPH. |
| **`feature/18.9-legitimate-course`** | **18.9** ship **1.21.13.5**. Paid course gate and blueprint hand truck plus delivery square for every business. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.8-facility-demand`** | **18.8** ship **1.21.12.1**. Water cooler bought and placed inside the gym. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.2b.6-grey-crawl`** | **18.2b.6** ship **1.21.11**. One Skip, then `durationBetween=0` when the fade still crawls. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.2b.5-grey-continue`** | **18.2b.5** ship **1.21.10.1**. Skip finishes the fade, then one Continue. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.7-gym-shifts`** | **18.7** ship **1.21.9.2**. Two shifts, four people at 48 hours, street fit-out and one exit. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.7-gym-opener`** | **18.7** slice **1.21.8**. Store #1 is GymWholesalers. Sales PASS 2026-12-08. Kept after CPP. |
| **`feature/16.5-walk-in`** | **16.5** ship **1.21.7.1**. One-morning ready check and walk-out fade hold. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.6-remote-shelf`** | **18.6** ship **1.21.6**. Remote shelf after the cashier; re-lands **16.4**. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.5-telemetry-forensics`** | **18.5** ship **1.21.5**. Forensic telemetry columns + closed-day seal; re-lands **15.12**. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.4-remote-cashier`** | **18.4** ship **1.21.4**. LiveRemote cashier + per-building headcount; closes **16.3**. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.3-remote-cleaner`** | **18.3** ship **1.21.3.2**. LiveRemote + layout-furniture HasItems; closes **16.2**. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.2d-day1-settle-hold`** | **18.2d** ship **1.21.2.14**. Rent settle + day-1 hold; closes **18.2** / **16.1**. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.2c-layout-stamped`** | **18.2c** ship **1.21.2.13**. Honest stamp vs load. Human PASS 2026-12-08. Kept after CPP. |
| **`feature/18.2b.3-main-menu-newgame`** | **18.2b.3** ship **1.21.2.12**. Story/Easy/START GAME → `intro.newgame`. Human PASS 2026-12-07. Kept after CPP. |
| **`feature/18.2b.4f-esc-parks`** | **18.2b.4f** ship **1.21.2.11**. EscParks / ParkedByUser; closes parent **18.2b.4**. Human PASS 2026-12-07. Kept after CPP. |
| **`feature/18.2b.4b-interrupt-rearm`** | **18.2b.4b** ship **1.21.2.10**. Interrupt-rearm + storm breaker. Human PASS 2026-12-07. Kept after CPP. |
| **`feature/18.2b.4c-wall-post-run`** | **18.2b.4c** post-run `Check-SoakWall.py` on live `ceo.log` (no checked-in soak logs). Kept after CPP. |
| **`feature/18.2b.4c-sleep-rate`** | **18.2b.4c** ship **1.21.2.9**. Mean HWM + SleepRate floor. Trusted-log PASS 2026-12-07. Kept after CPP. |
| **`feature/18.2b.4d-leave-skip-alone`** | **18.2b.4d** ship **1.21.2.8**. Stutter+sales PASS 2026-12-07. Kept after CPP. |
| **`feature/18.2b.4e-day1-hold`** | **18.2b.4e** ship **1.21.2.7**. HWM waived 2026-12-07. Kept after CPP. |
| **`feature/18.2b.4p-day-wall-hwm`** | **18.2b.4p** judge Day 2+ wall HWM **13 s**. Kept after CPP. |
| **`feature/18.2b.4a-intro-dismiss`** | **18.2b.4a** ship **1.21.2.3.1**. Human PASS 2026-12-07. Kept after CPP. |
| **`feature/18.2b-inside-ready`** | Prior product tip @ `948c9ea` / **1.21.2.1**. |
| **`feature/18-soak-outcome-judge`** | Epic **18** parallel tip (**1.21.14.3**, closed 2026-12-09). Reconciled with `origin/main` via `-s ours` Option A and merged to `main`. Kept after CMPH. |
| **`feature/18.2b4-skip-time`** | Abandoned WIP clock branch; ideas in `stash@{0}` — do not pop wholesale. |
| **`feature/18.1-saga-bare-open`** | **18.1** saga + bare-open. Version 1.21.1. Human PASS 2026-12-05. Kept after CPP. |
| **`feature/18.0-profit-baseline`** | Epic 18 docs baseline. Product tip `0f5f9ea` / 1.18.7.1. Kept. |
| **`spike/ghost-hire-new-game`** | Same tip as the profit PASS. Kept. |
| **`main`** | Integration branch. Epic 18 closed at **1.21.14.3** (Option A `-s ours` reconciliation complete). |
| **`feature/15.4-state-check`** | State check. Version 1.18.7.1. Human PASS 2026-11-20. Kept after CMPH. |
| **`feature/15.10-course-taken`** | Course taken. Version 1.18.6. Human PASS 2026-11-20. Kept after CMPH. |
| **`feature/15.9-course-gate`** | Course and expansion gate. Version 1.18.5.2. Human PASS 2026-11-20. Kept after CMPH. |
| **`feature/15.11-rack-goods-reconcile`** | Rack brake and goods reconcile. Version 1.18.4. Human PASS 2026-11-20. Kept after CMPH. |
| **`feature/15.3-named-block`** | Named block. Version 1.18.3. Human PASS 2026-11-20. Kept after CMPH. |
| **`feature/15.1-crash-trace`** | Crash trail and named spend. Version 1.18.2. Human PASS 2026-11-20. Kept after CMPH. |
| **`feature/14.13-stage-sim`** | One stage sim. Version 1.17.23. Headless. Kept after CMPH. |
| **`feature/14.12-truck-load`** | Truck load, payback, and run facts. Version 1.17.22. Human PASS 2026-11-17. Kept after CMPH. |
| **`fix/display-stays-green`** | Display stays green. Version 1.17.21. Human PASS 2026-11-17. Kept after CMPH. |
| **`feature/14.11-tax-reserve`** | Tax reserve. Version 1.17.20. Human PASS 2026-11-16. Kept after CMPH. |
| **`feature/14.8-district-pace`** | District pace. Version 1.17.19. Human PASS 2026-11-16. Kept after CMPH. |
| **`feature/14.7-layout-size`** | Layout size and SKU lock. Version 1.17.18. Human PASS 2026-11-16. Kept after CMPH. |
| **`feature/14.6-close`** | Close list. Version 1.17.17. Human PASS 2026-11-16. Kept after CMPH. |
| **`feature/14.5-modes`** | Three business modes. Version 1.17.16.2. Human PASS 2026-11-16. Kept after CMPH. |
| **`feature/14.4-reserve`** | Yesterday’s cost and the day-2 cost-line locks. Version 1.17.15. Human PASS 2026-11-15. Kept after CMPH. |
| **`feature/14.20-empty-displays`** | Empty selling displays. Version 1.17.14. Human PASS 2026-11-15. Kept after CMPH. |
| **`feature/14.19-overhire`** | Overhire and per-game `ceo.log`. Version 1.17.13. Human PASS 2026-11-15. Kept after CMPH. |
| **`feature/sick-hold`** | Sick hold. Version 1.17.11.12. Human PASS 2026-11-14. Kept after CMPH. |
| **`feature/staff-hold`** | Staff hold cheat, wired. Version 1.17.11.11. Human PASS 2026-11-14. Kept after CMPH. |
| **`feature/14.9-second-pod`** | 14.9 facing gap. Version 1.17.11.10. Human PASS 2026-11-14. Kept after CMPH. |
| **`fix/per-frame-io-throttle`** | Lag fix. Version 1.17.10. Land `89b207e`. Human PASS 2026-11-13. Kept after CMPH. |
| **`bug/soda-display-free-space`** | 14.9 aisle. Version 1.17.11.4. Human PASS 2026-11-13. Kept after CMPH. |
| **`feature/staff-hold-cheat`** | Staff-hold test cheat parked off the shelf branch. Not wired. |
| **`feature/14.9-rack-capacity-miss`** | Story 14.9 rack + capacity-miss. Version 1.17.9. Human PASS 2026-11-12. Kept after CMPH. |
| **`bug/register-display-paper-supply`** | Paper register under-supply fix. Version 1.17.8.3. Human PASS 2026-11-12. Kept after CMPH. |
| **`feature/14.9-place-shelf`** | Story 14.9 place slice. Version 1.17.8.1. Human PASS 2026-11-12. Kept after CMPH. |
| **`feature/14.16-staffed-cleaner`** | Story 14.16. Version 1.17.6. Human PASS 2026-11-12. Kept after CMPH. |
| **`feature/14.15-fixture-space`** | Story 14.15. Version 1.17.5. Human PASS 2026-11-12. Kept after CMPH. |
| **`feature/14.14-staff-watch`** | Story 14.14 cleaner hire and paused bag cover. Version 1.17.3. Human PASS 2026-11-12. Kept after CMPH. |
| **`fix/empty-register`** | Empty register hire. Version 1.17.2.7. Human PASS 2026-11-12. Land `2f81e7e`. Kept after CMPH. |
| **`feature/14.4-cash-stage`** | Sleep skip. Version 1.17.2.6. Human PASS 2026-11-12. Kept after CMPH. Not story 14.4. |
| **`feature/14.3-shelf-goods`** | Story 14.3 goods list. Version 1.17.2.2. Human PASS 2026-11-11. Kept after CMPH. |
| **`feature/14.2-delivery-cover`** | Story 14.2 delivery cover. Version 1.17.1. Human PASS 2026-11-10. Lands with the 14.3 CMPH. |
| **`feature/14.1-rulebook`** | Epic 14 docs. Story 14.1. No mod change. |
| **`feature/10.4-stores-2-3`** | Story 10.4 Stores 2–3. Code is stashed, not on this commit. Installed mod 1.16.7.7. No PASS. |
| **`feature/10.3-store1-ready`** | Story 10.3 Store #1 Ready + stall. Version 1.16.6.1. Human PASS 2026-11-10. Kept after CMPH. |
| **`feature/10.3-hands-off-win`** | Story 10.3 soak-speed slice. Version 1.16.5.6. Soak-speed + Resume skip PASS 2026-11-09. Kept after CMPH. |
| **`feature/10.2-autopilot-loop`** | Story 10.2 autopilot day loop. Version 1.16.2. Human PASS 2026-11-09. Kept after CMPH. |
| **`feature/10.1-win-reached`** | Story 10.1 win milestone. Version 1.16.1. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/8.6-stage-sim`** | Story 8.6 stage sim. Version 1.15.6. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/8.5-compare-policies`** | Story 8.5 policy compare. Version 1.15.5. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/8.4-seeded-noise`** | Story 8.4 seeded noise. Version 1.15.4. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/8.3-calibration`** | Story 8.3 calibration. Version 1.15.3. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/8.2-day-stepper`** | Story 8.2 day stepper. Version 1.15.2. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/8.1-demand-curves`** | Story 8.1 demand and cost curves. Version 1.15.1. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/9.6-playbook-f9`** | Story 9.6 F9 playbook next step. Version 1.14.6. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/9.5-managers-money`** | Story 9.5 managers, money, real estate, close, run. Version 1.14.5. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/9.4-supply-trucks`** | Story 9.4 supply, trucks, warehouses. Version 1.14.4. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/9.3-layout-prices`** | Story 9.3 golden layout and prices. Version 1.14.3. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/9.2-open-where`** | Story 9.2 Open/Where locks. Version 1.14.2. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/9.1-stage-decide`** | Story 9.1 Stage.Decide locks. Version 1.14.1. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/13.2-capacity-fixtures`** | Capacity fixtures (13.2 remainder). Version 1.13.8. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/13.6-marketing-rival`** | Story 13.6 marketing start/stop and rival decline. Version 1.13.7. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/13.5-time-advance`** | Story 13.5 time advance with player needs. Version 1.13.6. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/13.4-hire-loan-taxes`** | Story 13.4 hire, loan, demand, taxes. Version 1.13.5. Human PASS 2026-11-08. Kept after CMPH. |
| **`feature/13.3-wholesaler-contract`** | Story 13.3 wholesaler contract. Version 1.13.4. Human PASS 2026-11-07 (shelf stock waived). Kept after CMPH. |
| **`feature/13.2-store-ops`** | Story 13.2 store ops (cleaner). Version 1.13.3.9. Human PASS 2026-11-07. Kept after CMPH. |
| **`feature/13.2-starter-layout`** | Story 13.2 layout and hours. Version 1.13.2. Human PASS 2026-11-07. Kept after this CMPH. |
| **`feature/13.1-rent-building`** | Story 13.1. Version 1.13.1. Human PASS 2026-11-07. Kept after this CMPH. |
| **`feature/12.4-telemetry`** | Story 12.4. Version 1.12.4. Human PASS 2026-11-07. Kept after this CMPH. |
| **`fix/daily-gain-sign`** | Daily gain sign. Version 1.12.3.1. Human PASS 2026-11-06. Kept after this CMPH. |
| **`feature/12.3-f9-controls`** | Story 12.3. Version 1.12.3. Human PASS 2026-11-06. Kept after this CMPH. |
| **`feature/12.2-f9-health`** | Story 12.2. Version 1.12.2. Human PASS 2026-11-06. Kept after this CMPH. |
| **`feature/12.1-f9-top-bar`** | Story 12.1. Version 1.12.1. Human PASS 2026-11-06. Kept after this CMPH. |
| **`feature/11.5-daily-audit`** | Story 11.5. Version 1.11.9. Human PASS 2026-11-06. Kept after this CMPH. |
| **`feature/11.4-restock-warehouses`** | Story 11.4. Version 1.11.8.1. Human PASS 2026-11-05. |
| **`feature/11.3-assign-plans`** | Story 11.3. Version 1.11.7. Human PASS 2026-11-05. Kept after CMPH. |
| **`feature/11.2-connect-stores`** | Story 11.2. Version 1.11.6. Human PASS 2026-11-05. Kept after this CMPH. |
| **`feature/11.1-fill-slots`** | Story 11.1. Version 1.11.5. Human PASS 2026-11-05. Kept after this CMPH. |
| **`feature/11.0-record-calls`** | Story 11.0. Kept after this CMPH. Version 1.11.4 |
| **`feature/11-needs-held`** | Epic 11 needs hold. Version 1.11.3. Human PASS. Kept after this CMPH. |
| **`feature/11-forecast-burn`** | Epic 11 live burn and armed connect. Version 1.11.2.1. Human PASS. Kept after this CMPH. |
| **`feature/supply-check`** | Epic 11 forecast dry run. Version 1.11.1. Kept after this CMPH. |
| **`feature/7.8-redo-logistics`** | Story 7.8. Kept after this CMPH. Version 1.7.3.2 |
| **`feature/7.7-close-store`** | Story 7.7. Kept after this CMPH. Version 1.7.2 |
| **`feature/7.6-roadmap-panel`** | Story 7.6. Kept after this CMPH. Version 1.7.1.2 |
| **`feature/7.5-clone-layout`** | Story 7.5. Kept after this CMPH |
| **`feature/7.4-buy-building`** | Story 7.4. Kept after this CMPH |
| **`feature/7.3-apply-prices`** | Story 7.3. Kept after this CMPH |
| **`feature/7.2-redo-logistics`** | Story 7.2. Kept after this CMPH |
| **`feature/7.1-close-stores`** | Story 7.1. Kept after this CMPH |
| **`feature/6.6-roadmap`** | Story 6.6. Kept after this CMPH |
| **`feature/6.5-rent-payback`** | Story 6.5. Kept after this CMPH |
| **`feature/6.4-logistics-review`** | Story 6.4. Kept after this CMPH |
| **`feature/6.3-close-score`** | Story 6.3. Kept after this CMPH |
| **`feature/6.2-game-api`** | Story 6.2. Kept after this CMPH |
| **`feature/6.1-f9-panel`** | Story 6.1. Kept after this CMPH |
| **`feature/5.6-buy`** | Story 5.6. Kept after this CMPH |
| **`feature/5.5-close`** | Story 5.5. Kept after this CMPH |
| **`feature/5.4-layout`** | Story 5.4. Kept after this CMPH |
| **`feature/5.3-staffing`** | Story 5.3. Kept after this CMPH |
| **`feature/5.2-delivery-plans`** | Story 5.2. Kept after this CMPH |
| **`feature/5.1-retail-prices`** | Story 5.1. Kept after this CMPH |
| **`feature/4.3-advice-line`** | Story 4.3. Kept after this CMPH |
| **`feature/4.2-advisor-overlay`** | Story 4.2. Kept after this CMPH |
| **`feature/4.1-advisor-library`** | Kept after story 4.1 |
| **`feature/3.5-day-rollover`** | Kept after this CMPH |
| **`feature/save-bin-reuse`** | Kept after the save.bin CMPH |
| **`feature/3.4-route-csvs`** | Kept after the 3.4 CMPH |
| **`feature/3.3-hotkey-statements`** | Kept after the 3.3 CMPH |
| **`feature/3.2-mod-skeleton`** | Kept after the 3.2 CMPH |
| **`feature/3.1-game-build`** | Kept after the 3.1 CMPH |
| **`feature/2.3-save-text`** | Kept after the 2.3 CMPH |
| **`feature/2.2-rank-report`** | Kept after the 2.2 CMPH |
| **`feature/2.1-routes`** | Kept after the 2.1 CMPH |
| **`feature/plan-epic-ladder`** | Kept after the ladder CMPH |
| **`feature/1.2-portfolio-join`** | Kept after the 1.2 CMPH |
| **`feature/1.1-statement-street`** | Kept after the 1.1 CMPH |
| **`feature/standup-save-tools`** | Kept after the standup CMPH |
| **`feature/long-run-harvest`** | Kept after CMPH (template history) |
| **`feature/chain-harness`** | Kept after CMPH (template history) |
| **`feature/chain-prefix`** | Kept after CMPH (template history) |
| **`feature/handoff-receiver-framing`** | Kept after CMPH (template history) |

**Last land:** `7d4ca61` on `main`. Version 1.21.14.3. Branches `feature/18-soak-outcome-judge` and `feature/18.10-agency-hire-fees` kept. Repo: https://github.com/pbuckles22/BigAmbitionStratMod.

---

## Completed (template baseline)

- Agentic rules, skills, handoff protocol
- Governance stubs: PM_PLAN, TEST_PLAN, TECH_DEBT, RISKS, RELEASE, INCIDENTS
- **Contributor onboarding norm:** CONTRIBUTING.md, PROJECT_STATUS, GitHub PR/issue templates
- **Compile counter:** compiling stacks count every merge-ready compile (test/Debug **and** Release) via a local gitignored +BUILD; non-compiling stacks (twitchurl*, DJ tools, docs) skip
- **Evidence sink:** runtimes write named lines to a durable file (TEST_PLAN path); debugger-only Trace is not evidence; this template has no runtime
- **Ship commands:** UCPH parks the feature branch; CMPH lands `main` and keeps the branch; no ship command deletes a branch; SWAT is the only epic-close swarm
- **Human check:** documented install step, then a plain-language ask; runtime ships wait for PASS
- **Versioning:** plan coordinate `MAJOR.EPIC.COUNTER`; counter is not the story id; never backwards ([VERSIONING.md](VERSIONING.md))
- **Gemini packs:** conceptual vs troubleshooting vs repo-to-text; inbound `dropzone/`; `script/Export-GeminiSnapshot.ps1`
- **Leverage log:** [LEVERAGE.md](LEVERAGE.md) and a blank [LEVERAGE_REGISTER.md](LEVERAGE_REGISTER.md)
- **Long-run harvest:** a batch or soak find becomes a named Tier 1 test of the extracted decision before the next long run (`testing.mdc` → *Long run*)
- **Chain harness:** the chain test loads the production module and locks the value the next stage reads (`integration-chain.mdc` → *Harness*). Its first line is `Chain: first → … → this`, and each step receives what the previous step produced (*Prefix*).
- **Receiver framing:** the brief opens with `You are the agent to execute the below hand off.` **Next** names the story. **Acceptance** and **Next steps** list the unit tests and the chain test written red before production code.

---

## Next up (maintainers)

- **10.5-cash.1** landed at **1.24.3.12**. **10.5-cash.1a** fluid doctrine on `main`. **10.5-cash.1b** at **1.24.3.13**. Next code: **10.5-cash.1c** stop Pricing Manager hire.
- Variants: merge upstream when AgenticTemplate skills/rules change
- **Promote life lessons → templates / user-global** (see below) after crawl parity or on a docs-only SWAT slice — do not wait for a perfect BA-specific rewrite

---

## Life lessons → AgenticTemplate (merge-back backlog)

Prove the doctrine here, then lift the portable part into [AgenticTemplate](https://github.com/pbuckles22/AgenticTemplate) (and stack variants / `~/.cursor/rules`) so the next mod or long-run product does not rediscover it. Same class of work for **telemetry**, **forensics**, soak/outcome, and gemini-this. Do not copy ChaoticCEO paths into every project.

| Lesson (complaint) | Portable rule | Where it lands | Keep in *this* repo |
|---|---|---|---|
| Silent runtime / “check the Trace” | **Telemetry / evidence sink:** discrete named events on meaningful transitions; durable file (TEST_PLAN path); debugger-only Trace is not evidence | AgenticTemplate `testing.mdc` + *Completed (template baseline)*. **Verify upstream** still matches; push any drift | BA: `ceo.log`, `telemetry.csv`, `Report-Progress.py`, day-row schema |
| Crash / anomaly with no trail | **Forensics:** named blocks, spend trail, crash boundary, anomaly columns agents can Read; async writer only after stutter proves need | AgenticTemplate / Unity-modding variant (pattern). Epic **15** stories stay product | BA: Epic 15 surfaces, forensics columns, live write order |
| Long run finds a bug, next soak is the only net | **Long-run harvest:** extract the decision → named Tier 1 before the next long run | Already in `testing.mdc` / template baseline — verify upstream | BA fixtures + judge harvest |
| Proxies green, outcome dead (Dec 2025: `g3`/hire/`sales=0`) | Named **outcome gate**; fixtures **accumulate as regression** (old + newest); live soak = outcome regression; special case only when it cannot be a fixture — default over-test | **Principle** → AgenticTemplate. **Pattern** → Unity/modding (or long-run) variant | BA bind: `soak-outcome-gate.mdc`, `Judge-Soak.py`, Epic 18 |
| “gemini this” skipped or summarized | Hard trigger: export chat → append `CONTEXT.md`, then pack | **User-global** + AgenticTemplate `gemini-handoff.mdc` | Paths / scripts already template-shaped |
| Compound shell → allowlist cards | One command per Shell tool call | **Done:** `~/.cursor/rules/shell-one-command.mdc` (+ repo mirror) | Keep mirror in sync |

Chain harness stays in the same promote list (already in template baseline). Merge-back means: confirm AgenticTemplate has the portable text, then variants pull `upstream`.

---

## Reading order for contributors

See [CONTRIBUTING.md](../CONTRIBUTING.md).
