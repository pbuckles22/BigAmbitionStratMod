# Strategy rulebook

**Canon:** [START_TO_WIN.md](START_TO_WIN.md) (product bible) and [MOD_PLAN_AUDIT.md](MOD_PLAN_AUDIT.md) (engineering redlines) outrank this file on conflict. Numbered operating doctrine lives under [strategy/INDEX.md](strategy/INDEX.md) (`01`–`07`) and outranks this file and older unnumbered notes on conflict. Each rule below is one testable sentence. A named threshold uses bold; a story that changes it locks it with a Tier 1 test. Longer notes live in [strategy/](strategy/) — their sample code is not the mod.

## Win and boundary

- **Win:** all four **Special Rivals** permanently surrendered (weekly income under **RivalSurrenderIncome** = $2,000 during war, or zero trading businesses left). The roster is Ingrid Schneider (Garment District), Jessica Johnson (Hell's Kitchen), Thierry Laurent Moreau (Murray Hill), Huang Guo (Midtown). Log product win once on the fourth surrender; Autopilot may keep running until the human stops.
- **Non-win:** the ~15 respawning minor rivals, Uncle Fred, Richard, and net worth **WinNetWorth** = $100,000,000 are not the product win (WinNetWorth may remain a logged milestone only).
- **Districts:** seven neighborhoods. **Safe** (unlimited trading businesses): Lower Manhattan, Industry City, The Hamptons. **Contested:** the four Special home districts above.
- **Peace cap:** a Contested district holds at most **ContestedPeaceCap** = 2 trading businesses (>=1 sale/day) until that Special is the active war target. The **3rd** trading business starts war. Headquarters, warehouses, factories, and unopened bare leases do not count.
- **War escalation:** **3** = war, **4** = price attacks, **6** = expansion attacks (40-day lock), **8-9** = employee poaching.
- **Serial wars only:** Ingrid -> Thierry -> Jessica -> Huang. Never two Special wars at once.
- **War pricing:** peacetime never prices under **MinViablePrice**; war mode may set targeted SKUs to $0.01–$1 inside an empire war-loss budget, then clear overrides on surrender.
- **War buyouts:** never buy a bleeding rival store (except possibly their last business); cinema/theater business buys are pre-war while still at <=2 in their home district, or use the 40-day expansion trap.
- **Modes:** Fast-Forward Auto, Regular-Speed Auto, and Human + Advisor share one Brain. Clock/needs/Esc stay on the fast tick; business decides run on a **BusinessCadenceSec** = 3.0 real-time cadence.
- **Hire gate (Option C):** Advisor/1x never auto-unlocks contacts or auto-completes courses — emit human tasks. Headless FF uses Custom Unlock All Contacts plus paid/time-gated course completion and fee/delay hiring. A Day 1-2 unmanned starter Gym bridge is allowed.
- **No-Cheats:** production Brain profiles ban Needs Hold, Staff Hold, and Sick Hold (DevTestHarnessOnly only).
- **Horizon:** **SimHorizonDays** = 365 is the Epic 8 scoring window only. It is not an in-game stop.
- **Calibration:** a sim fit at or before day **1000** and stepped to day **1014** stays within **CalibrateTol** = 20% relative empire profit of the real ledger at day 1014.
- **Noise:** seeded **DemandNoise** = 0.10 scales sales, **RivalNoise** = 0.05 is the fraction of sales lost, and **HireNoise** = 0.10 scales wages.
- **Policy:** compare curve sets over **SimHorizonDays**. Keep the best median whose worst stays within **PolicyWorstTol** = 0.98 of that policy's own median.
- **Stage sim:** run the four stages from day 1 over **SimHorizonDays**; report whether the Special-Rival win path is reachable at the median and worst (legacy WinNetWorth reporting is optional).
- **Continuous:** After the fourth Special surrender the autopilot stays in Stage 4 until Autopilot is turned off or F10 is pressed.
- **Boundary:** the mod acts through game-state and command calls only (rent, layout, contracts when needed, hire, train, plans, ops, loan, tax, buy, decline takeover, advance time). It does not walk, drive, or push a hand cart; FF uses Option C abstractions instead of walking.
- **Runtime process:** **21.0.2** locks Link plus a loopback Brain. Link writes `%LocalAppData%\ChaoticCEO\`. Brain computes in memory and does not write AppData. Hire-gate Option C above is a different lock. Detail lives in strategy **00 / 06 / 07**.
- **Calls:** a call the autopilot uses is listed in [game-api.md](game-api.md) as recorded. An unverified call is a discovery story, not code.
- **Game updates:** a game build whose Managed DLL hashes differ from [game-build.md](game-build.md) halts the autopilot with `autopilot.halted reason=pin`.

## Stages

The stage is a pure decision. The autopilot never runs a stage's actions before that stage's gate passes. Gates below supersede the old goods-count / $100M exits (see MOD_PLAN_AUDIT Part C). Zero owned businesses stays Stage 1.

| Stage | Gate in | Supply / engine | Stores and layouts | People and fleet |
| --- | --- | --- | --- | --- |
| 1 Gym foundation | New game + Basic HR path | No mandatory wholesaler for Gym/Office | Starter **15-cap Gym** first; **Stage1GymCap = 3** (hard max 4), one gym per district; <=2 trading per contested | Unstaffed gym **00:00–24:00** with a 6h cleaner. Trainers stay optional. Then the Week-2 Law Firm / Office leap |
| 2 HQ + safe scale | Gym proven + cash for HQ course/lease | HQ automation before mass retail | Gyms + zero-logistics Offices across safe districts | HR, Headhunter, then Logistics/Purchasing as retail starts (`FluidPricing` owns peacetime; Pricing Manager hire off by default) |
| 3 Industrial war chest | HQ live + safe scaling | Import hub + Big-3 factories + nightly factory->importer export; 60-day real-estate tax shelter | Blueprinted retail after logistics; factories/WH/HQ never count toward war trigger | LM per WH/factory; PA per importer; Monday 08:00 import cash protected |
| 4 Special wars | Funded war budget (~$300k–$500k/day safe profit target) | Same | Sequential Special liquidation per START_TO_WIN Phase 6 | Poach defenses before 6-8 contested stores |

## 1. What business to open

- **Stage 1 opener:** a **Gym** (15-cap A1/A2/A3) wins over inventory-heavy goods until HQ automation exists (START_TO_WIN Phase 2).
- After the Gym foundation, the type with the larger expected daily gross profit wins. That profit is the sum over its items of (retail price − wholesale cost) × daily units, minus rent and wages. Ties keep the later type.
- Goods retail (gift, florist, fast food, clothing, etc.) opens only after HQ/logistics can feed it (START_TO_WIN Phases 3–4). An electronics / expensive jewelry / expensive clothing / smartphone line stays closed while the matching factory pipeline is off.
- Offices (law, web, graphics, travel, event) need no warehouse or truck. A hairdresser stocks `ba:itemname_haircareproduct` only. A gym has no delivery contract.
- When filled garage slots carry more than **TruckBusy** = 85% of their daily cargo, prefer service or office openings over more truck-fed goods.
- A new goods family needs a warehouse for that family before Stage 3 opens a second store of it.
- **Store readiness before expansion:** do not emit `open` or `where` while `PendingOpen` is set. Store 1 has no prior store to check. Store N+1 opens on proven unit ROI (G1–G4, legal hours, market cover, and 2 profitable open days, or 3 on Hard), not G5 Ready. Stage promotions still use G1–G5 on every owned goods store.

### Cash-first expansion unlock

- Store N+1 waits on **proven unit ROI**, not a forced billboard on a 15-cap room: G1–G4 true, legal ≤49h hours, cover near live market (never $8.00 for gyms), and **2** consecutive profitable open days (**3** on Hard). Detail: [strategy/01_cash_first_and_finance.md](strategy/01_cash_first_and_finance.md).
- Early gyms prefer a **30-cap C1/C2** over stacking **15-cap** A1/A2 rooms when cash or a Full-CAPEX loan covers fit-out.
- Gym cover seeds at **0.95×** live district market, climbs by **PriceStep** only while units hold and sat ≥ 75%, refuses the live acceptable ceiling, and steps back on a dip (**CeilingCooldownDays** = 5). Fluid engine owns peacetime; Pricing Manager hire is off by default. Detail: [strategy/05_pricing_and_monopoly.md](strategy/05_pricing_and_monopoly.md).
- A gym drinks fridge gets a lightweight wholesaler for Energy Drinks and Soda once cash > reserve + **$2,500**.

### Store Readiness Gate (G1–G5)

Every owned business is scored on all five gates. Expansion uses unit ROI (G1–G4 plus hours, cover, and profitable days). Stage promotion still waits on G1–G5:

| Gate | Name | Condition | If failed |
| --- | --- | --- | --- |
| G1 | Open | Not temporarily closed | Re-open, restaff register, or clear the closure cause |
| G2 | Stocked | Goods: every layout sellable item plus `ba:itemname_paperbag` has supply and morning stock > 0. Hairdresser: hair-care product on hand and a styling station. Office or gym: enough complete workstations, never cargo | Widen the order, or finish the workstation |
| G3 | Staffed | Required stations have an employee on shift | Hire or reassign cashier / cleaner |
| G4 | Selling | On scheduled open days: customers > 0 and revenue > 0 | Fix stock/staff first; then prices or marketing |
| G5 | Profitable | Most recent open day profit > 0, and rolling open-day profit over **ProfitProofDays** = 3 days > 0 | Hold stage promotion; tune contract size and prices |

Stage 1 → 2 is the shipped HQ gate: Basic HR done, **two** stores G5 Ready, and cash above reserve covering the HQ course plus setup budget. Gyms do not need a goods-store count. The HQ course waits on that shipped `HqGate`, even though Store N+1 `open` uses 2 profitable days. Stage 2+ warehouse handover keeps wholesaler contracts live until warehouse stock covers **RefillDays**. Stage-1 gyms stop at **Stage1GymCap = 3**, then the Week-2 Law Firm / Office leap.

### Live stage exits (Epic 10 ships — aligned to START_TO_WIN / MOD_PLAN_AUDIT)

| Story | Done when | Out of scope |
| --- | --- | --- |
| **10.3** | Store #1 is a ready **15-cap Gym** (G1–G5 polymorphic; no wholesaler contract required); `ready=true` for **ProfitProofDays**; stall pause when remedies exhaust | Mass franchise, HQ |
| **10.4** | Safe-district Gym density + ContestedPeaceCap respected. Store N+1 opens on unit ROI, not G5 Ready. Stage1GymCap = 3 | HQ / warehouse until Stage 2 gate |
| **10.5** | HQ live: Headhunter + mutually training HRs; `FluidPricing` peacetime; one Law Firm leap; then Phase C warehouse, logistics, and blueprinted retail | Factories / Special wars |
| **10.6** | Big-3 factory + export path + tax-shelter war chest; funded loss-leader budget | Special wars |
| **10.7** | Sequential Special Rival kills (Ingrid → Thierry → Jessica → Huang); product win on fourth surrender | LLM / RL; `$100M` is not this exit |

### Stall rule

A gate that stays false for **StuckDays** = 3 open days runs that gate’s *If failed* remedy from the G1–G5 table, one remedy at a time, then waits **ProfitProofDays** to measure. When every remedy for that gate has been tried and it is still false, the autopilot logs `autopilot.paused reason=stuck gate=<g> place=<store>` and clears Autopilot. It never holds silently. `store.health` carries the numbers behind g4 and g5 (customers, revenue, recent open-day profits). A stall a human resolves becomes a new remedy line here plus a named Tier 1 test before the next soak.

## 2. Where

- The joint payback scorer picks `(district, business type, building)` together; same-type same-district duplication loses until all **7** districts hold one flagship of that type (1 flagship × 7 = one Freight Truck). Detail: [strategy/03_expansion_squatting_rivals.md](strategy/03_expansion_squatting_rivals.md).
- Legacy **ClusterMin** = 2 same-family street clustering is retired as the winner (it causes self-competition).
- From Store #2, prefer **30-cap C1/C2** with Traffic Index ≥ **35%** in a **new** district over another 15-cap on the same street.
- Otherwise the building with the larger projected net daily profit (capacity × promotion × demand × margin − rent − minimum marketing − wages) wins.
- A tie keeps the later building.
- Score the next lot and its **Full-CAPEX Need** before the liquid-cash reject. A building is a choice when cash above reserve or a Full-CAPEX loan covers that need, bounded by **LoanCover**.
- The next lot waits until Store N clears the cash-first unit-ROI unlock above. If **SelfFundDays** = 2 of profit cover the shortfall, wait. Otherwise Stage 1 takes one **Full-CAPEX** loan covering Deposit + FitOut + SeedStock + 3d wages when daily payment ≤ **LoanCover**. Stage 2–3 growth borrowing follows Section 8 and [strategy/01_cash_first_and_finance.md](strategy/01_cash_first_and_finance.md) Rules T1–T3.
- A Contested Special home district holds at most **ContestedPeaceCap** = 2 trading businesses until that rival is the active war target; the 3rd starts war. Safe districts have no trading cap. (Legacy **WholesalerDistrictMax** = 3 / **PreGoldDistrictMax** = 7 are superseded for Special pacing.)
- Stage 2+ may hold **StrategicReserve** bare leases (zero sales, zero staff, rent in DailyCost) for cinema/theater monopoly locks and pre-war M1/C2 denial; Stage 1 does not squat.

## 3. Which layout

- There is one golden layout per business type and building size.
- In Stage 1 it is the starter layout from story 13.2. That layout works on a fresh profile with zero saved layouts.
- From Stage 2 it is the store of that type and size with the larger interior score (`Layout.Lock`). A tie keeps the later layout.
- A size with no golden layout uses the starter layout for that size. An A1 layout is never loaded onto a B1. The key is the building size code.

## 4. Prices

- No item stays at the default price. Seed at **0.95×** live district market (or default × district index), floored by **MinViablePrice**.
- Raise by **PriceStep** = 5% while daily units hold, satisfaction ≥ **PriceSatisfied** = 75%, not in cooldown, and the next price is at or under the live acceptable ceiling.
- When units drop or satisfaction falls, step back to the price with the larger (price − wholesale cost) × units (`ItemSoldPerPriceEntry`) and lock **CeilingCooldownDays** = 5.
- Cadence is once per `day.rolled`. Competitor scans exclude player-owned stores. `UseNativePricingManager = false` by default.
- Writes go through the live FluidPricing / retail-price path. Do not call `PricingManagerPlan.SetPrice` for peacetime, and do not hire a Pricing Manager (`UseNativePricingManager = false`). Detail: [strategy/05_pricing_and_monopoly.md](strategy/05_pricing_and_monopoly.md).

## 5. Where stock comes from

- **Stage 1:** each goods store has a wholesaler contract for that business type's goods, not the gift-shop starter, when the type is not a gift shop. A short line on that contract is a supply gap. Nothing is hand-carted. Burn is the average units sold on the last **LookbackOpenDays** = 2 completed open days, or **SeedBurn** = 25 when that item has no open day. A closed day is skipped. An open day that sold none of the item stays at **MinBurnFloor** = 5. `ba:itemname_paperbag` with no bag sales uses **PaperBagSeedBurn** = 50 on the first drop, and otherwise the store’s open-day orders. A gap of 1 is sized as **DefaultGapDays** = 2 and the date stays. A gap of 2 or 3 stays when units on hand still cover burn × gap × 1.5. A thinner shelf pulls that truck to tomorrow and sizes it for 2 days. A truck due today stays today and is sized for **DefaultGapDays** = 2. An open day below **MinBurnFloor** is left out when another open day sold at least that many. A missed day is pulled to today. A gap longer than 3 becomes **DefaultGapDays** = 2 and that drop is replaced for the next day. Target stock is the stand floor plus the ceiling of burn × **SalesWindowMultiplier** = 2. The window does not multiply that sales piece. A retail line is **RetailStands** = 2 and **StandCap** = 100, so the floor is 200. One display stand adds no stand floor. A paper bag's stand is one cash register, which holds **RegisterCap** = 1000, and that capacity is the bag floor. **HARD LOCK:** Cover never clips the buy line to free space — not paper, not goods. Stock sits in cargo until the display pulls it. Free space is only for `FixtureFull` / ordering a storage shelf. Do not put a free-space cut back into Cover. A selling display stays at or above **DisplayGreen** = 2/3 of its capacity for the whole day, open or closed. **DisplayRed** = 1/3 is red, and the band between is yellow. The 4 AM count is that display. The line leaves at least one day of burn above the green line. A count under the green line, or one that would fall under it before the truck, is pulled to today. The truck-pull check stays burn × gap × 1.5 when the display capacity is unread. The line is that target minus units on hand, at least **MinReplenishAmount** = 10. A closed day does not push the truck out. The line is logged as `contract.cover`. Detail: [strategy/04_logistics_and_factories.md](strategy/04_logistics_and_factories.md).
- Monday `08:00` importer arrival is Tuesday `02:00` truck supply. At Monday `02:00`, usable hub stock is physical on-hand only.
- Keep a spoke on Import Hub until the typed hub holds `≥ 7 × daily` while Import Hub is healthy. If Import Hub is below `1 × daily` and the typed hub holds at least `max(1 × daily, ImportHubOnHand)`, fail over immediately. Do not switch onto a remnant pile below `1 × daily`.
- **Stage 2 on, downstream:** a warehouse supplies every store of its family through one logistics plan with stock targets.
- **Stage 2 on, upstream:** a purchasing agent orders that family from an importer when warehouse stock falls below **RefillDays** = 7 days of the sales that home will serve.
- The first order of a new home uses the sales of that family’s stores that still sit on a wholesaler. After those stores connect, later orders use their connected burn.
- A wholesaler contract stays only for an item no warehouse holds. The contract for an item a warehouse holds is dropped (story 11.0).
- One store and one family have one supplier. A recurring plan stop beats a dated contract (story 6.4).

## 6. Trucks and warehouses

- Stage 1 avoids warehouses. Stage 2 rents one I1 hub when retail needs supply. Stage 3–4 uses **one Central Import Hub** plus **one Distribution Hub per business type** ([strategy/04_logistics_and_factories.md](strategy/04_logistics_and_factories.md)).
- Prefer **Freight Truck T1** once a driver is at **≥95%** skill. Until then, bridge on Mersaidi Dash (≥50%) or Vord Courier (≥75%). The central import hub is 2-bay (I1/P1/Q1) with a truck and a driver in both garage slots. Each business type's Stage 3–4 distribution hub may be a **1-bay H1–H3**. On those hubs, **TruckBusy** is stops used against the 4-to-8 stop limit, not a 60-box nightly cap.
- An empty slot on a delivering warehouse is the first spend after the cash reserve.
- A Stage 2 warehouse holds one family. Grow one family at a time. A second family stays on the wholesaler until a warehouse the player already owns can be its home. Stage 3+ distribution hubs are per business type, not broad family.
- A mixed warehouse keeps its largest family. The smaller family’s new imports go to that family’s home. Its stores route to that home. The mixed warehouse sells the leftover down and gets no more orders for that family. There is no call that moves boxes between warehouses.
- A family that already has stock and no home takes the next empty warehouse that has pallet shelves. A building with no pallet shelves is not a home. An empty warehouse with nothing to receive stays empty.
- Open a new warehouse for a family when the empire enters that family. A 2-bay import hub that already has a home gets a second warehouse only when both of its trucks carry more than **TruckBusy** = 85% of their cargo, or when that home already has an import order and is still under **RefillDays** of stock. A 1-bay H1–H3 distribution hub uses stops used versus the 4-to-8 stop limit instead of that cargo fraction. A normal refill dip, where the home has no order yet, does not claim a second warehouse.

## 7. Managers

- Hire HQ roles in order: HR → peer HR → Headhunter → Logistics → Purchasing (START_TO_WIN Phase 3). A Pricing Manager is not in that order.
- **Pricing:** `FluidPricing` at `day.rolled` owns peacetime and the post-war snapback (`UseNativePricingManager = false`). Do not hire a native Pricing Manager. War overrides ($0.01–$1) live in **10.7b**.
- **HR Manager:** read live Build 3682 capacity (`CalculateMaxAssignableEmployees()`; reported ~50 staff at 100% skill; +2%/day passive training). Pair at least two HRs so HQ can mutually train. Next search at **90%** combined occupancy. HR-train Factory Workers toward 100% skill (output rises with skill; confirm the curve on **10.6a**).
- **Headhunter:** typically covers **2** HR Managers (read live UI slots). Auto-replace ON for resignations and poaches. Enable demand dealbreakers.
- Logistics: **1 Logistics Manager per warehouse or factory**. Purchasing: **1 Purchasing Agent per importer contract**.
- Hospital Health Insurance (Bronze→Gold) once an HR supervises ≥10 workers; **Gold** before Contested store counts that unlock poaching (**RivalPoachAttackThreshold** = 8).
- Staff plan targets are written through the staff-plan call (story 7.9). A plan without an assigned person counts as missing.
- A manager capacity is read from the game, not hardcoded, once that live read is recorded.

## 8. Money

- Keep a cash reserve of **ReserveDays** = 7 days of total costs, plus billed tax and unbilled tax at **EstimatedTaxRate** = 25% when the save has no brackets, plus pending import invoices due within 48h once importers are live. No ordinary action spends that reserve.
- Fixtures, trucks, pallet shelves, and buildings lower taxable profit in the period they are bought, for the whole game. Back taxes are paid first, down to **MinSurvivalDays** = 3 of operating cost. In the **TaxShieldWindowDays** = 5 before an assessment, those planned buys may spend up to **TaxShieldDaySpend** = 60% above the operating reserve. Loan principal is not a deduction.
- The next location waits until the open stores clear cash-first unit ROI. If **SelfFundDays** = 2 of profit cover the shortfall, wait. Otherwise Stage 1 takes one **Full-CAPEX** loan (Deposit + FitOut + SeedStock + 3d wages) whose daily repayment is at most **LoanCover** = 50% of projected daily profit. Prefer **Vantander Bank** over **Jensen Capital** after Store #1. Take Jensen only when Vantander cannot cover the full shortfall. Do not take the bank's maximum. A freshly borrowed Full-CAPEX target spend is exempt from **DaySpend**.
- **CapitalQueue** earmarks cash for the highest pending non-operating spend. A lower tier may spend only leftover Available after that earmark. Detail: [strategy/01_cash_first_and_finance.md](strategy/01_cash_first_and_finance.md) Rules T1–T3.
- Stage 2–3 may take a further note for a Tier 1–3 shortfall when **SelfFundDays** = 2 of profit cannot cover it and cumulative daily payments stay ≤ **LoanCover** = 50%. Prefer **Vantander Bank**; take **Jensen Capital** only when Vantander cannot cover the full shortfall. Tier 0 (including raw buys and Monday 08:00 imports), Tier 4 truck upgrades, Tier 5, and Tier 6 never borrow. Never borrow to fund an unstaffed store, a severely underpriced SKU, or a dead billboard.
- When the top pending item cannot be paid and either self-funds within **SelfFundDays** or the bank denies the loan, **CapExHold** pauses lower-tier opens and upgrades, keeps Tier 0 running, logs `capex.held` once per day, and retries on the next `day.rolled`.
- Repay a loan only as a **100% lump sum** via `PayOffLoan` when `Available` ≥ remaining principal and no higher-ROI store/HQ/warehouse is queued. `Available` is already cash minus the 7-day reserve minus pending imports; do not subtract Reserve a second time. After Rules T1–T3, that queue is Tiers 1–3 with no pending item. Partial extra payments stay off (1.0 interest is on original principal until $0). A later optional check of the Build 3682 50% minimum-principal floor stays off **10.6a.4i** and **10.6a.4d**.
- `cost.read` includes live loan daily payments.
- Factory raw buys and Monday 08:00 imports clip on `Money.Available`, not `Money.SpendRoom`. Each day the autopilot spends at most **DaySpend** = 25% of cash above the reserve on discretionary CapEx. **10.6a.4d** keeps Monday cash at or above reserve and logs the clip. Revisit a working-capital loan only if those logs show `cash_reserve` starving a staffed factory.
- Community bank-rate dollars and payback tables stay calibration until a live offer or a Tier 1 test locks them.

## 9. Real estate

- Stage 3 tax-shield buys (**10.6c.2**) may purchase deductible buildings inside the 5-day window even when payback exceeds 365 days, because the buy is a tax shelter ahead of the IRS assessment.
- Outside that window, buy by shortest payback (purchase price ÷ daily rent). A building whose payback is longer than **PaybackMax** = 365 days is not bought.
- Headquarters come first, then warehouses, then retail.
- After a building buy, set tenant rent **5–10%** below market so occupancy stays near 100%.

## 10. Closing

- Warehouses, headquarters, and offices are cost centers. They are never close steps (story **14.6**, which folds 7.13).
- A goods store is a close step only after it has been supplied and staffed for **FixDays** = 7 days and its profit is still below zero for **RedDays** = 7 days.
- An unsupplied store gets connected. An unstaffed store gets hired.

## 11. Running the business

**The player.** During time advance the player sleeps, eats, and raises happiness before energy, hunger, or happiness fall below **NeedFloor** = 80%. The first home is Uncle Fred's apartment. After rent, the owner pays Interior Design for that apartment size; the layout furniture is included in that price. F6 and Esc stop a running skip and it stays stopped. While that skip is on screen, the morning does not move a delivery date and does not open a rent or loan dialog.

**Staff.**
- Each morning, an unmet employee demand is logged. One open for **DemandDays** = 3 days is cleared with a bonus when the game allows it (story **14.14**). Insurance, wages, and hours are not cleared with a bonus (story **14.10**). Water coolers (**18.8**) and workstation/office amenities (**10.5-desk-demand**) are bought, not bonused.
- An empty cleaning station is hired again (story **14.14**). A sick, retired, quitting, or poached employee is replaced through the headhunter.
- Training targets full skill (story 11.0).

**Store operation.** Story 13.2 assigns the cleaner, the guard, uniforms, and capacity fixtures.
- A store with dirt spots has a cleaner.
- A store with theft above **TheftMax** = 1% of sales has a guard.
- A customer demand the store can meet (for example uniforms) is met.
- Opening hours use the static **type + stage** table in [strategy/02_hours_shifts_and_hr.md](strategy/02_hours_shifts_and_hr.md), not yesterday histograms. An unstaffed gym is **00:00–24:00**; a staffed gym is **14h 06:00–20:00**, never **05:00–24:00**. Stage 1 retail stays **08:00–16:00** Mon–Sat.
- Station shifts are the template’s blocks so no worker exceeds **49** weekly hours (14h golden = **2 × 7h**). Cleaners are **1×6h** midday per 15–30 cap store, not mirrored station blocks.
- Customer capacity matches the layout. A capacity miss logs one line. It does not retry every frame. Warehouse, factory, and flagship retail fit-out is blueprint-first: stamp full-capacity shelving on Day 1. Do not add new dynamic mid-run shelf expansion. A second register stays a Stage 2 check at 85% of checkout (**10.5-rb.2**).

**Market and money.**
- A marketing campaign runs only when G1 and G3 are true, peak customers from yesterday `hourReports` are below **90%** of usable capacity, and its daily cost is below **MarketingCover** = 50% of the gain it measures; pick the cheapest mix at the **97%+** promotion cliff. Hold when peak is at or above that floor. Detail: [strategy/01_cash_first_and_finance.md](strategy/01_cash_first_and_finance.md) and [strategy/07_analytics_and_monitoring.md](strategy/07_analytics_and_monitoring.md).
- Taxes and back taxes are paid on time (story 13.4).
- A rival takeover offer is logged and declined unless it beats payback (story 13.6).

**Saves.** The game’s autosave keeps the run. **10.5-cp.2** writes a named `cp_*` checkpoint through `CheckpointBridge` when checkpoints are on. Day-end minting of `cp_01`–`cp_06` follows [checkpoint_autosave_spec.md](checkpoint_autosave_spec.md) on **10.5-cp.3**.

## Monitoring and self-healing

**Daily audit.** On `day.rolled`, `Audit.Check` logs one `audit.summary` line with these counts:
- unconnected goods stores
- empty garage slots
- dry warehouses
- mixed warehouses
- unstaffed stores
- missing plans
- cash below reserve
- pin mismatch

Each count is a pure function with a Tier 1 test. An empty cleaning station is hired again (story **14.14**). A paused autopilot still covers the wholesaler contracts that morning. **HARD LOCK:** Cover never clips the buy line to free space. Free space only decides `FixtureFull`. The eight counts stay the audit line.

**Self-heal.** Each finding maps to one action through the existing confirm, bridge, and record pattern:
- connect the store
- buy a truck and hire a driver
- add an import order
- move the minority family
- hire
- assign the plan

**Guardrails:**
- at most **HealCap** = 10 heal actions a day
- spending inside **DaySpend**
- after **HealStrikeMax** = 3 failed actions in a day, the autopilot pauses with `autopilot.paused reason=failures`
- dry-run mode logs the action without calling the game
- F10 stops the autopilot

**Snapshot.** Before a close or a bulk action, `snapshots.log` gets `snapshot.taken` with the affected rows. Undo is a reload of the last save.

**Watch it:**
- The F9 top bar shows day, cash, net worth against **WinNetWorth**, yesterday’s profit, stage, autopilot on or off, and speed. Crossing **WinNetWorth** does not stop the run.
- The middle shows stores supplied, slots filled, plans present, and the last heal.
- The bottom shows roadmap steps with Execute, Execute all, and the autopilot toggle.
- `telemetry.csv` gets one row per day: day, cash, net worth, profit, stage, health counts, and actions. `script/Report-Progress.py` turns that file into the progress report.

**Harvest.** A wrong heal, a wrong stage, or a bad decision found in play becomes a named Tier 1 test before the next run.
