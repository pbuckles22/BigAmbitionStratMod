# 01 — Cash-first and finance (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. One-sentence locks live in [strategy.md](../strategy.md). Index: [INDEX.md](INDEX.md).

**Stories:** **10.5-cash.1–.11**, **10.5-cash.1a–.1d**, **10.5-cash.13**, **10.5-cash.16–.19**. Tax-shield timing detail also **14.11**. Fluid pricing detail: [05_pricing_and_monopoly.md](05_pricing_and_monopoly.md).

**Calibration:** Community dollar tables are targets until a story locks them with a Tier 1 test.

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
| K1 Office 660 m² | 50% | Small BB + Med BB | $3,000 | Same | $3,000 | — |
| M1 1,000 m² 75-cap | 40% | Large Billboard | $6,000 | All 3 Internet + Sm/Med BB (97%) | $3,850 | $2,150/d |
| M1 | 50% | Large Billboard | $6,000 | (same cliff family) | — | — |
| M1 | 60% | Sm+Med Int + Sm+Med BB | $3,350 | Sm Int + Sm+Med BB (97%) | $3,100 | $250/d |

### Marketing ROI gates (all required)

1. Store is open and staffed (**G1** and **G3** true).
2. Peak hourly customers sit below **90%** of usable capacity (`min(BuildingCap, FixtureCap, RegisterCap)`).
3. Projected incremental gross profit exceeds **2 ×** daily campaign cost (**MarketingCover** = 0.50).
4. Pick the cheapest mix that reaches the **97%+** cliff (do not overpay the last 2–3% for exact 100% when a cheaper cliff exists).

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

---

## Loans (flat interest)

1.0 charges daily interest on the **original principal** until the note hits $0. Partial extra repayments burn liquidity without cutting daily interest.

- Prefer **Vantander Bank** (lower rate, higher limits after steady income) over **Jensen Capital** after Store #1.
- Score the next lot and size **Full-CAPEX Need** = Deposit + FitOut + SeedStock + 3d wages **before** the liquid-cash reject. A 30-cap gym is a choice when cash or a Full-CAPEX loan covers that need, bounded by **LoanCover**.
- Size loans as that Full-CAPEX Need for the next 30-cap gym after Store #1. HQ and the Week-2 Law Firm reuse the same helper in Phase B.
- If **SelfFundDays** = 2 of projected daily profit cover the shortfall, wait. Otherwise take one lump.
- Take the lump only when cumulative daily loan payments stay ≤ **LoanCover** = 50% of projected daily profit.
- Take Jensen only when Vantander cannot cover the **full** shortfall. Do not take a partial loan.
- A freshly borrowed Full-CAPEX target spend is exempt from **DaySpend** = 25%.
- Keep minimum payments while expansion ROIC beats idle cash.
- Call `PayOffLoan` only as a **100% lump sum** when Available − Reserve ≥ remaining principal and no higher-ROI store/HQ/warehouse is queued. Pending import invoices live inside Reserve once; do not subtract them beside Reserve.
- Refinance a Jensen note once Vantander opens when that is cheaper. **Deferred:** no open story owns this. Do not reopen **10.5-cash.10** for it.

`cost.read` must include live loan daily payments (`loan=` must not stay 0 while payments hit cash).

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
