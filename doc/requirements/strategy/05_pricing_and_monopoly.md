# 05 — Pricing and monopoly (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. Index: [INDEX.md](INDEX.md). Longer engineering notes (history): [pricing_profit_margin_neighborhood_competition_strategy.md](pricing_profit_margin_neighborhood_competition_strategy.md).

**Stories:** **10.5c**, **14.21–14.26**, **10.7** (war dumps).

---

## Neighborhood scope

Competition is strictly **Neighborhood × ItemName**. A Garment District pizza price does not fight Hell's Kitchen pizza. Price steps and undercuts are local.

---

## Peacetime rules

1. **No default prices.** Raise by **PriceStep** = 5% while units hold and satisfaction ≥ **PriceSatisfied** = 75%.
2. **MinViablePrice floor** outside war mode — never undercut below viable margin in peacetime (**14.21**).
3. **Ceiling cooldown:** a step-back rejects that price for **CeilingCooldownDays** = 5 open days (**14.22**).
4. **Capacity raise:** at **CapacityPrice** = 85% utilization with PriceSatisfied, raise by PriceStep (**14.23**).
5. **Pricing Manager:** strictly **1 per district** (max **7** citywide). Runs daily at **08:00**. Never undercuts below market. Leaves manual overrides alone. Auto-applies monopoly bonus when trained (**10.5c**, **14.25**).
6. **Monopoly bonus:** when the district has no local competitor on that SKU, trained Pricing Manager may apply up to **+20%** (game UI / plan may show ~+30% at full skill — lock the live read when shipping).
7. **Tactical undercut:** peacetime undercut vs local rivals is at most about **−2%** and still at or above MinViablePrice.

Gym Stage 1 special case before HQ: seed cover at **0.95× live district market**, never **$8.00**, then +5%/day climb — [01_cash_first_and_finance.md](01_cash_first_and_finance.md) / **10.5-cash.1**.

---

## War mode

Authorized only inside an empire **War-Loss Budget** (≤ ~15% daily net profit, ≥ ~15 days reserve — lock numbers in **14.24**):

- Target rival SKUs and cinema snacks may go to **$0.01–$1**.
- Clear manual overrides on surrender.
- Serial wars only: Ingrid → Thierry → Jessica → Huang.
- Never buy bleeding rival stores (except possibly their last business).

Cinema snack starvation and the 40-day expansion trap: [03_expansion_squatting_rivals.md](03_expansion_squatting_rivals.md) / **10.7**.

---

## Stance summary

| Mode | Floor | Ceiling / tactics | Owner |
| --- | --- | --- | --- |
| Peacetime | MinViablePrice | +PriceStep climb; −2% tactical; +monopoly bonus; 5-day cooldown | District Pricing Manager after HQ |
| Pre-HQ gym | 0.95× live market seed | +5%/day while satisfied | Starter / Bill path |
| War | War budget only | $0.01–$1 on target SKUs / cinema snacks | Manual override; clear on surrender |
