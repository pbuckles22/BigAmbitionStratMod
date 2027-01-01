# 01 — Cash-first and finance (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. One-sentence locks live in [strategy.md](../strategy.md). Index: [INDEX.md](INDEX.md).

**Stories:** **10.5-cash.1–.11**, **10.5-cash.1a–.1d**, **10.5-cash.13**, **10.5-cash.16–.19**, **10.5-capex.1–.2**, **10.6a.4i**, **10.6a.4d**. Tax-shield timing detail also **14.11**. Fluid pricing detail: [05_pricing_and_monopoly.md](05_pricing_and_monopoly.md). Factory raw cash lock: [04_logistics_and_factories.md](04_logistics_and_factories.md). Cap evidence: [07_analytics_and_monitoring.md](07_analytics_and_monitoring.md).

**Calibration:** Community dollar tables are targets until a story locks them with a Tier 1 test. Per-bank rates, terms, and max-loan dollars stay calibration until a live offer or recorded `BankSettings` read locks them.

**Accepted 2026-12-29** from the transient dropzone notes `loans_working_capital_reserve_roi_strategy.md` and `loan_capital_roi_answers.md`. Those files stay transient. A1-c and B3-a are accepted.

**Accepted 2026-12-31** docs-only fold of dropzone items 4, 6, and 7. Those files stay transient. Lump-sum payoff uses `Available`. The M1 40% cliff row matches the locked 87% formula. Expansion unlocks without waiting on `G5`.

---

## Why capital velocity beats cramped top-line

Early-game acceleration is **Available Capital Velocity**: net daily cash flow minus reserve drag, divided by startup CAPEX. Stacking 15-cap rooms with underpriced cover, dead overnight payroll, and unstaffed billboards inflates the 7-day reserve and locks out HQ.

Forensic anchor (live 1.24.3.12 vs 1.24.3.11): six defects turned gyms into a capital sink — **$8.00** cover, **$0** drink revenue, four **15-cap** rooms, **$500/day** billboards on unstaffed stores, **56-hour** trainer+cleaner blocks, silent `repay` no-op. Daily burn ~**$3,643**; 7-day reserve **$25,502**; HQ not rented by Day 17. Detail and harvest targets: [06_soak_milestones_and_copilot.md](06_soak_milestones_and_copilot.md).

---

## Gym unit economics

1. **Cover charge:** Seed `ba:itemname_gymcovercharge` at **0.95× live district market price**. Never stamp **$8.00**. Climb **+5%/day** (PriceStep) only while **units hold** and satisfaction ≥ **PriceSatisfied** = 75%, and only when the next price is at or under the live acceptable ceiling (`GetHighestAcceptableCents`). On a unit or satisfaction dip, step back to the best sold `(price − cost) × units` trial and lock **CeilingCooldownDays** = 5. ChaoticCEO owns peacetime (`UseNativePricingManager = false`); do not wait on a Pricing Manager. Detail: [05_pricing_and_monopoly.md](05_pricing_and_monopoly.md) / **10.5-cash.1b**.
2. **Drinks:** Gyms sell Energy Drinks and Soda from a self-service fridge without a cashier. Attach a lightweight wholesaler for those SKUs once cash > reserve + **$2,500**.
3. **Capacity ladder:** Prefer **30-cap C1/C2** (and later **75-cap M1**) over stacking **15-cap** A1/A2 rooms once cash or a Full-CAPEX loan covers fit-out. Workout items grant **+2** customer capacity each; boards, lockers, and showers fill fixture capacity.
4. **District spread:** Open Gyms #2 and #3 in **different** districts. ContestedPeaceCap = 2 trading businesses. Safe districts (Lower Manhattan, Industry City, The Hamptons) have no trading cap.

Default-difficulty community cover baselines (calibration only): Garment ~$25.68, Hell's Kitchen ~$28.48, Murray Hill ~$26.84, Midtown ~$33.64, Lower Manhattan ~$25.16, Industry City ~$24.92, Hamptons ~$32.72.

---

## Marketing formula and knapsack

Vanilla 1.0 has two agencies and six campaigns:

| Campaign | Reach (m² equivalent) | Cost/day |
| --- | ---: | ---: |
| Small Internet | 20 | $100 |
| Medium Internet | 40 | $250 |
| Large Internet | 60 | $500 |
| Small Billboard | 100 | $500 |
| Medium Billboard | 250 | $2,500 |
| Large Billboard | 600 | $6,000 |

Promotion efficiency uses live building area and traffic. Prefer lease-hunting (higher traffic) over permanent ad spend.

### Practical cliff table (calibration)

| Building | Traffic | Exact 100% cheapest | Cost/day | Practical cliff (≥97%) | Cliff cost | Savings |
| --- | ---: | --- | ---: | --- | ---: | ---: |
| A1/A2 75 m² 15-cap | 18% | Small Billboard | $500 | Sm + Med Internet (98%) | $350 | $150/d |
| A1/A2 | 50% | Medium Internet | $250 | Same | $250 | — |
| C1/C2 225 m² 30-cap | 18% | Med + Lrg Internet + Small BB | $1,250 | Sm + Lrg Internet + Small BB (98%) | $1,100 | $150/d |
| C1/C2 | 40% | Med Internet + Small BB | $750 | Same | $750 | — |
| C1/C2 | 50% | Small Internet + Small BB | $600 | Same | $600 | — |
| D2 285 m² 40-cap | 40% | Sm + Lrg Internet + Small BB | $1,100 | Same | $1,100 | — |
| D2 | 50% | Sm + Med Internet + Small BB | $850 | Med Internet + Small BB (99.1%) | $750 | $100/d |
| K1 Office 660 m² | 50% | Small BB + Med BB | $3,000 | Sm + Med Internet + Med BB (97%) | $2,850 | $150/d |
| M1 1,000 m² 75-cap | 40% | Large Billboard | $6,000 | Same | $6,000 | — |
| M1 | 50% | Large Billboard | $6,000 | All 3 Internet + Sm/Med BB (97%) | $3,850 | $2,150/d |
| M1 | 60% | Sm+Med Int + Sm+Med BB | $3,350 | Sm Int + Sm+Med BB (97%) | $3,100 | $250/d |

Locked Build 3682 math: 470 reach on a 1,000 m² M1 at 40% traffic is **87%**, not 97%. The cheapest 97%+ mix there is the **$6,000** Large Billboard. The **$3,850** mix reaches **97%** only at **50%** traffic.

### Marketing ROI gates (all required)

1. Store is open and staffed (**G1** and **G3** true).
2. Peak hourly customers sit below **90%** of usable capacity. Usable capacity is live fitted `customerCapacity` unless a store proves register or fixture cap is tighter. Peak is yesterday completed visits from `hourReports`. Spawn demand is legal only when no completed `hourReports` exist, tagged `peakSrc=spawn_fallback`. Hold when `peak >= floor90`. Detail: [07_analytics_and_monitoring.md](07_analytics_and_monitoring.md) / **10.6a.4i**.
3. Projected incremental gross profit exceeds **2 ×** daily campaign cost (**MarketingCover** = 0.50).
4. Pick the cheapest mix that reaches the **97%+** cliff (do not overpay the last 2–3% for exact 100% when a cheaper cliff exists).
5. **Supply runway (10.6a.4j).** Before a new campaign on a goods store with importer-only (non-wholesaler) SKUs, require `storeOnHand + hubOnHand ≥ projectedPostMarketingDaily × daysUntilPostImportTruck` for each such SKU. After today's `02:00` truck, `storeOnHand` alone must also cover today's projected burn. If short, hold with `reason=supply_runway` (logging `onHand`, `need`, `days`, `lift`) and pass the queued `targetPromo` to `DemandProjection`, so the next Monday `08:00` import is pre-sized and the campaign unlocks on the Tuesday `02:00` truck. This is a start gate only. Detail: [04](04_logistics_and_factories.md) Rule 7.

Never launch a campaign on a zero-sales / unstaffed store-day.

---

## Expansion unlock (proven unit ROI)

Do **not** block Store N+1 waiting to force a billboard onto a 15-cap room.

Unlock expansion when Store N has:

- G1–G4 true
- Marginal-profit hours with legal ≤49h shifts ([02_hours_shifts_and_hr.md](02_hours_shifts_and_hr.md))
- Cover near market (not $8.00)
- **2** consecutive profitable open days (**3** on Hard)

Then site-score the next lot ([03_expansion_squatting_rivals.md](03_expansion_squatting_rivals.md)).

`roi.unlocked` (G1–G4 plus 2 consecutive profitable open days, 3 on Hard) unlocks Store N+1 immediately without waiting on `StoreHealth` `G5` (`ProfitProofDays = 3`), matching `06` `ALARM_G5_HOLD`.

---

## Loans (flat interest)

Cash-first means maximize net daily cash velocity. Borrow for proven high-ROI uses. Never borrow for an unfixed loss leak or long-payback real estate.

Build 3682 charges daily interest on the **original** `loan.totalAmount` until the note hits $0. A partial extra repayment cuts `remainingAmount` only. `RecalculateLoanPayments` still uses original principal. Daily cash hit is `dailyInterest + min(dailyPayment, remainingAmount)`. Minimum principal is `Max(5, Floor(50% of standard daily principal))`. There is no live negative-interest charge on idle cash.

- Prefer **Vantander Bank** (lower rate, higher limits after steady income) over **Jensen Capital** after Store #1. Use live `BankLoan.MaxBorrowable`. Community rate tables stay calibration.
- Score the next lot and size **Full-CAPEX Need** = Deposit + FitOut + SeedStock + 3d wages **before** the liquid-cash reject. A 30-cap gym is a choice when cash or a Full-CAPEX loan covers that need, bounded by **LoanCover**.
- Size loans as that Full-CAPEX Need for the next 30-cap gym after Store #1. HQ and the Week-2 Law Firm reuse the same helper in Phase B.
- Stage 1: if **SelfFundDays** = 2 of projected daily profit cover the shortfall, wait. Otherwise take one Full-CAPEX lump.
- Stage 2–3 growth borrowing follows Rules T1–T3 below. A second note is allowed only for a Tier 1–3 shortfall under those gates.
- Take the lump only when cumulative daily loan payments stay ≤ **LoanCover** = 50% of projected daily profit. Do not replace that shipped gate with a stressed DSCR band.
- Take Jensen only when Vantander cannot cover the **full** shortfall. Do not take a partial loan.
- Never borrow to fund an unstaffed store, a severely underpriced SKU (for example `$8.00` gym cover), or a dead billboard.
- A freshly borrowed Full-CAPEX target spend is exempt from **DaySpend** = 25%.
- Keep minimum payments while expansion ROIC beats idle cash. A later optional check of whether live notes already sit at the Build 3682 50% minimum-principal floor stays off **10.6a.4i** and **10.6a.4d**.
- Call `PayOffLoan` only as a **100% lump sum** when `Available` ≥ remaining principal and no higher-ROI store/HQ/warehouse is queued. `Available` is already cash minus the 7-day reserve minus pending imports; do not subtract Reserve a second time. After Rules T1–T3, that queue is Tiers 1–3 with no pending item. Partial extra repayments stay off.
- Refinance a Jensen note once Vantander opens when that is cheaper. **Deferred:** no open story owns this. Do not reopen **10.5-cash.10** or **10.5-cash.11** for it.

`cost.read` must include live loan daily payments (`loan=` must not stay 0 while payments hit cash). `loan.skipped` with `reason=`, live payments, and reserve lands when the loan path is next touched. Until then keep `loan.taken` / `capex.held`.

Payback days in community notes stay calibration until a story locks a number with a Tier 1 test.

---

## Working capital and factory raw

Factory raw buys and Monday **08:00** imports clip on `Money.Available` (cash − 7-day reserve − other pending). They do not use `Money.SpendRoom`. **DaySpend** = 25% stays a discretionary CapEx haircut. Future restock paths stay off that haircut.

Importer cash cancel is Monday **08:00** (`ImportPartnership.DoAllDeliveries` / `ChangeMoneySafe`). **02:00** is factory and warehouse truck dispatch.

**10.6a.4d** keeps that Available cap so Monday **08:00** can pay and cash stays at or above reserve. Live **1.25.27** day 85 Pier 7 invoice `729466` left cash `27667.69`; day 86 `cashBelowReserve=1`. The story logs the clip with `avail`, `need`, `reserve`, and `rawCapBy`. Detail: [04](04_logistics_and_factories.md) and [07](07_analytics_and_monitoring.md).

**Rule T2 stays in force.** Tier 0 continuity spend, including raw buys and Monday **08:00** imports, never borrows. Revisit a working-capital loan only if **10.6a.4d** logs show `rawCapBy=cash_reserve` starving a staffed factory. That later story, if opened, gets a new id, keeps SelfFundDays / LoanCover / Vantander-first / full-shortfall gates, and does not jump ahead of **10.6a.4h** unless that starvation is proven.

---

## Stage 1–2 cash-first sequence (Hard-safe)

1. **Store #1 lean Gym (Days 1–4):** Rent 15-cap A1/A2 (or jump to 30-cap C1/C2 if cash + loan covers fit-out) with Traffic Index ≥ 35% when available. Cheap +2-cap gear + Board, Lockers, Showers, Drinks Fridge. Basic HR path. Market cover. Drinks contract when cash clears reserve + $2,500.
2. **Unlock on unit ROI**, not artificial maxed caps.
3. **Full-CAPEX Vantander leverage** and lump-sum payoff only.
4. **Multi-district ladder, then stop:** Gyms #2–#3 in different districts, at most one gym per district. **Stage1GymCap = 3** (hard max 4). Contested ≤2. Do not open gym #5. The next multiplier is the Week-2 Law Firm / Office leap ([00_northstar.md](00_northstar.md) Phase B).
5. **HQ hire order:** HR → peer HR → Headhunter. FluidPricing owns peacetime (`UseNativePricingManager = false`). A Pricing Manager is not on this ladder ([START_TO_WIN.md](../START_TO_WIN.md) Phase 3, corrected 2026-12-16). HQ starts around Store #2. The shipped `HqGate` still waits until **two** stores are G5 Ready. That gate is closed history; do not reopen Phase A/B to retune it unless a later story is asked.

---

## Adopt vs reject (Peter Hartwieg 1.0)

| Tactic | Verdict | Why |
| --- | --- | --- |
| 3 Gyms in Week 1 across distinct districts | ADOPT | Zero Stage-1 logistics; no self-competition |
| 30-cap / 75-cap over 15-cap A1 stacks | ADOPT | Throughput on fixed management overhead |
| 7h×7d = 49h shifts & demand-planned hours | ADOPT | Zero overtime; lean headcount |
| Cheapest 100% marketing mix (stop at cliff) | ADOPT + ROI gate | Essential when margins tighten |
| 1 Import Hub + 1 Distribution Hub per store type | ADOPT Stage 3–4 | 7 districts fit one Freight Truck at 100% LM |
| 1¢ cinema snacks + 40-day expansion trap | ADOPT | Rival kill path |
| Never exporting factory surplus | REJECT | Custom-hardship quirk; vanilla export is profitable when ExportPrice > Raw + Wage |
| Custom rival-difficulty / luxury villas | REJECT | Entertainment only |

---

## Tax shield pointer

Fixtures, trucks, pallet shelves, and buildings lower taxable profit in the period they are bought. Back taxes first down to **MinSurvivalDays** = 3. In the **TaxShieldWindowDays** = 5 before assessment, planned CAPEX may spend up to **TaxShieldDaySpend** = 60% above operating reserve. Loan principal is not a deduction. Full accrual rules: [1_0_tax_deduction_accrual_reserve_capex_timing_strategy.md](1_0_tax_deduction_accrual_reserve_capex_timing_strategy.md) and story **14.11**.

---

## Capital Allocation Priority Queue & Stage 2–3 Growth Debt

Accepted 2026-12-24 from the transient dropzone notes `treasury_capex_priority_stage_2_3_debt_doctrine.md` and `cursor_prompt_fold_treasury_capex_priority_into_doctrine_pm_plan.md`. Those files stay transient. This section is canon. Code catches up on **10.5-capex.1** and **10.5-capex.2**.

Every CapEx path today checks `cash − reserve` in isolation, and borrowing stops after Stage 1. A pending stamp, a truck upgrade, and a hub rent can spend the same dollar on the same day. Phase D factories inherit this queue.

### Rule T1 — Single Capital Priority Ladder (`CapitalQueue`)

Every non-operating spend competes in one shared priority order. No lower tier may spend cash that a higher-priority pending item needs.

| Tier | Category | Examples | Exempt from `CapExHold`? | Loan-Eligible? |
| :--- | :--- | :--- | :---: | :---: |
| **0** | **Survival & Continuity** | Player needs, payroll/rent, Monday 08:00 import invoices, back taxes, filling an **empty** garage slot (`emptySlots > 0`) on a delivering hub | **Yes** | No |
| **1** | **Finish In-Flight Commitments** | Stamping/fitting out an **already-rented** building (M1 `Competitive` stamp, Warehouse/Hub `Industrial` stamp, Factory blueprint) | No | **Yes** |
| **2** | **Bottleneck Infrastructure** | Required typed hub (`H1`–`H3`) for an active retail type, required HQ desks/seats, required Business School diploma | No | **Yes** |
| **3** | **Primary Growth CapEx** | Next planned Flagship retail store, Law Firm, or Phase D Factory (Jewelry → Electronics → Clothing) | No | **Yes** |
| **4** | **Fleet & Efficiency Upgrades** | Optional truck upgrades (`Dash → Courier → T1` when the slot already has a working vehicle), 2nd register, optional racks | No | No |
| **5** | **Opportunistic & Endgame** | `StrategicReserve` lease squats (≤5% profit cap), Stage 4 real-estate buyouts *(jumps above Tier 4 inside the 5-day Tax Shield Window)* | No | No |
| **6** | **Voluntary Debt Payoff** | 100% lump-sum `PayOffLoan` (only when `Available` covers full principal **and** Tiers 1–3 have no pending item) | No | No |

- **Earmark rule:** When a Tier `K` item is pending with `Cost > 0`, any lower tier (`> K`) can only spend from `Available - TopPending.Cost`.
- **Day 37–38 clash:** If the M1 flagship is queued or already rented and waiting on its stamp (Tier 1/3), optional Dash→Courier truck upgrades (Tier 4) wait until that stamp is paid and fitted.

### Rule T2 — Stage 2–3 Multi-Note Growth Borrowing

Borrowing is no longer restricted to Stage 1, and an earlier loan no longer hard-blocks a later note.

A loan may be requested for a **Tier 1, Tier 2, or Tier 3** shortfall (`Shortfall = TopPending.Cost - Available`) if **all four** gates pass:

1. **Exceeds Self-Fund Patience:** `Shortfall > RollingNetDailyProfit * SelfFundDays` (`SelfFundDays = 2`). If 2 days of organic profit cover it, do not borrow—hold and wait.
2. **Cumulative Debt Service Cap:** `(ExistingDailyLoanPayments + NewLoanDailyPayment) <= RollingNetDailyProfit * LoanCover` (`LoanCover = 0.50m`).
3. **Bank Headroom Exists:** Query Build 3682 bank offers (`BankLoan.MaxBorrowable`): prefer **Vantander Bank** first; use **Jensen Capital** (or a second bank slot if Build 3682 permits multiple active notes) only when Vantander cannot cover the shortfall. **10.5-capex.2** records whether Build 3682 allows a second live note before code lifts `HasLoan()`.
4. **Never Borrow for Operating Loss or Upgrades:** Tier 0 (including raw buys and Monday 08:00 imports), Tier 4 (truck upgrades), Tier 5 (squats/real estate), and Tier 6 never trigger a loan. Never borrow for an unstaffed store, a severely underpriced SKU, or a dead billboard.

### Rule T3 — Clash / Loan-Denied Fallback (`CapExHold`)

When the top-priority pending item (`Top`) cannot be paid right now **and** either:

- `Shortfall <= NetDailyProfit * SelfFundDays` (self-funding in ≤2 days), **or**
- The bank **denies** the loan (no offer covers `Shortfall`, bank cap reached, or `LoanCover` would exceed 50%),

the Treasury enters **`CapExHold`** for `Top`:

1. **Pause all lower-priority expansion & upgrades** (`Tier > Top.Tier`): no new store opens, no new hub rents, no optional truck upgrades, no squats, no lump-sum loan payoffs.
2. **Keep Tier 0 running** (operations, restock, empty-slot emergency trucks, payroll, player needs) so daily profit keeps compounding into cash.
3. **Log once per day:** `capex.held target=<Top> tier=<K> shortfall=<amount> reason=<self_fund|loan_denied>`.
4. **Retry tomorrow on `day.rolled`:** As daily profit accrues (or bank credit limit rises with net worth), either `Available >= Top.Cost` clears the hold or the next day's loan retry succeeds.
