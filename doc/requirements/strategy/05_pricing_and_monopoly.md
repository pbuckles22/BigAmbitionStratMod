# 05 — Fluid pricing, margin floors, and monopoly (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. Index: [INDEX.md](INDEX.md). Longer engineering notes (history): [pricing_profit_margin_neighborhood_competition_strategy.md](pricing_profit_margin_neighborhood_competition_strategy.md).

**Status:** Go-forward fluid engine. Supersedes Stage 1–2 “hire a Pricing Manager to own peacetime” from **10.5c**. Live gym overshoot on **1.24.3.12** (`$26.90`, customers 191→11) is the harvest that forced this rewrite.

**Stories:** **10.5-cash.1a–.1d**, **14.21–14.23** (closed 2026-12-20), **10.5-rb.3** (Regime 9), **10.7b** (war dumps). Optional Stage 3+ native handoff stays gated behind `UseNativePricingManager`.

**Target code (by story):** `FluidPricing.cs`, `Prices.cs` (legacy parity), `MarketPriceBridge` / `PricingBridge`, `LiveDump` midnight pass, `GymCover` Regime 1, `PricingStaff` hire gate, `FluidPricingTests`.

---

## Go-forward locks

1. **Never stamp `$8.00` gym cover.** Seed every new SKU at `InitialSeedPrice` = max(`MinViablePrice`, `EffectiveMarketPrice` × **0.95**).
2. **Once per `day.rolled` (00:00), never a half-day timer.** Rivals reprice at midnight; unit and satisfaction evidence is only valid across a full open day. Intraday reprice only in an **active war** district when a watched rival drops an overlapping SKU by **≥ 5%**.
3. **Scope is Neighborhood × Item.** Never one price list across districts.
4. **CompetitorLowestPrice excludes player-owned stores.** Self-undercut loops are forbidden.
5. **`UseNativePricingManager = false` by default.** Stage 1–2 do not hire, seat, or bind HQ Pricing Managers (**10.5-cash.1c**). Optional Stage 3+ handoff only when a Headhunter can recruit **≥ 90%** skill and the flag is on.
6. **Ratios in pure C# are 0.0–1.0** (`PriceSatisfied` = 0.75). Bridge code converts Unity 0–100 UI values.
7. **Keep legacy `Prices.Decide` / margin contracts green** while `FluidPricing` rolls out.
8. **Live acceptable ceiling.** Every peacetime write is capped at `PricingManagerHelper.GetHighestAcceptableCents` → `ItemHelper.CalculateMaxAcceptablePriceByNeighborhood`. A climb that would exceed that ceiling is refused.

---

## Cadence

| Trigger | Scope | Action |
| --- | --- | --- |
| `day.rolled` (00:00) | All owned retail/service SKUs, grouped by (Neighborhood, Item) | Primary fluid pass: floor, non-player competitors, regimes, cooldown, write before open |
| Rival drop ≥ 5% | Active war districts only | One-shot retaliation on that SKU |
| 08:00 native tick | Stage 3+ only if `UseNativePricingManager` and skill ≥ 0.90 | Optional; off by default |

Hourly customers (`OrderHistoryEntry.hourReports` / live unprocessed orders) are **evidence** for audits and soaks. They are not a second reprice clock.

---

## Neighborhood scope

Competition is strictly **Neighborhood × ItemName**. A Garment District pizza price does not fight Hell's Kitchen pizza. Price steps and undercuts are local.

---

## MinViablePrice (hard floor outside predatory war)

```text
MinViablePrice(s, i) = max(
  UnitCost / (1 - MinMargin),
  UnitCost + (DailyRent(s) + DailyWages(s)) / max(30, DailyStoreUnits(s)) * 1.10
)
```

Round to 2 decimals (`MidpointRounding.AwayFromZero`).

| Symbol | Meaning |
| --- | --- |
| `UnitCost` | Wholesale (Stage 1), importer/factory unit cost (Stage 2+), **$0** for pure services (gym cover) |
| `MinMargin` | Stage/family floor, clamped to [0.00, 0.95] |
| `DailyRent` / `DailyWages` | Yesterday’s store rent and wages (0 on the margin-only overload) |
| `DailyStoreUnits` | Yesterday’s total units; denominator floored at **30** |

### Stage / family MinMargin

| Family | Stage 1 (Wholesaler) | Stage 2+ (Importer / Factory) |
| --- | ---: | ---: |
| food | 0.35 | 0.50 |
| specialty | 0.40 | 0.55 |
| durables | 0.30 | 0.45 |
| service | 0.40 | 0.50 |

### Seed, market, utilization

```text
EffectiveMarketPrice(d, i) =
  LiveDistrictMarketPrice(d, i)   if > 0
  else DefaultPrice(i) × DistrictMultiplier(d)

InitialSeedPrice(d, s, i) = max(MinViablePrice(s, i), EffectiveMarketPrice(d, i) × 0.95)

CapacityUtilization(s) =
  PeakHourlyCustomers(s) / max(1, min(BuildingCapacity(s), RegisterThroughputCap(s)))
```

Register throughput: **20**/hour small register, **30**/hour large counter; cashier-less gyms use building capacity.

Default-difficulty gym cover baselines (calibration until a story locks live reads): Industry City ~$24.92, Lower Manhattan ~$25.16, Garment ~$25.68, Murray Hill ~$26.84, Hell's Kitchen ~$28.48, Hamptons ~$32.72, Midtown ~$33.64.

---

## Regime priority (nightly)

Evaluate every (District, Store, Item) in order. First match wins.

| Pri | Mode | When | Action |
| ---: | --- | --- | --- |
| 1 | `war_dump_1c` | Active war + cinema snack / expansion-trap SKU + within war-loss budget | Set **$0.01** (manual override) |
| 2 | `war_undercut` / `war_floor_hold` | Active war + Stage ≥ 2 + non-player competitor > 0 | `round(CompetitorLowest × 0.98, 2)` if ≥ floor (or predatory budget); else hold floor |
| 3 | `monopoly_snapback` | Peace, no non-player competitor, was war override or price lagging market | Snap to max(floor, EffectiveMarket × **1.25**), or native handoff if enabled |
| 4 | `seed_market` | Price ≤ 0, still default, or unopened under 0.85× market | `InitialSeedPrice` |
| 5 | `floor_recovery` | Peace and price < MinViablePrice | Snap to floor |
| 6 | `capacity_squeeze` | Utilization ≥ **0.85**, sat ≥ **0.75**, not in cooldown | **+5%** even if rivals are cheaper |
| 7 | `selective_defense` | Peace, primary traffic SKU, util < **0.80**, rival cheaper, units or sat dipped | **−2%** vs non-player lowest if ≥ floor; else floor + cooldown |
| 8 | `native_manager_handoff` | Flag on, Stage ≥ 3, skill ≥ 0.90, peace | Clear override; defer to native 08:00 |
| 9 | `supply_spike_jump` | Shortage / backorder + sat ≥ 0.75 | Jump toward market × 1.25 / 1.50 × 0.95 |
| 10 | `yield_climb` / `profit_stepback` / `hold_optimal` | Default peacetime | Climb **+5%** while units hold, sat ≥ 0.75, and not in cooldown **and** next price ≤ live acceptable ceiling. On unit/sat dip: step back to best `(price − unitCost) × units` trial ≥ floor and lock **CeilingCooldownDays = 5**. Else hold. |

**War-loss budget:** daily war losses ≤ **15%** of empire daily net profit and cash ≥ **15** days of operating reserve. Lock exact reads in **10.7b.1**. Regime 9 `supply_spike_jump` ships on **10.5-rb.3**.

---

## Gym Stage 1 (before HQ)

Special case of Regime 4 + 10 for `ba:itemname_gymcovercharge` (**10.5-cash.1** seed, **10.5-cash.1b** fix):

1. Seed at **0.95×** live district market. Never `$8.00`.
2. Nightly on `day.rolled`: climb **+5%** only while **units hold**, satisfaction ≥ **75%**, and not in cooldown.
3. Refuse any write above the live acceptable ceiling (`GetHighestAcceptableCents`).
4. On unit or satisfaction dip: step back to the best sold trial and start **5** open-day cooldown.
5. ChaoticCEO owns this path. Do not wait for a Pricing Manager.

Harvest lock (live **1.24.3.12** Garment): seed `$24.40` → climb `$25.62` allowed → next `$26.90` refused when above ceiling → after `191 → 11` customers, step back to `$25.62`.

---

## Why not hire Pricing Managers early

Low-skill native managers undershoot ceilings, burn HQ desks / HR slots / wages, never undercut below market (so no war), and do not run capacity squeezes. At 100% skill they can read monopoly / shortage ceilings on day one — ChaoticCEO can read the same helpers without the hire. **10.5c** files stay in the tree; **10.5-cash.1c** gates the hire off.

---

## War mode

Authorized only inside the empire war-loss budget (**10.7b.1**):

- Target rival SKUs and cinema snacks may go to **$0.01–$1**.
- Clear manual overrides on surrender.
- Serial wars only: Ingrid → Thierry → Jessica → Huang.
- Never buy bleeding rival stores (except possibly their last business).

Cinema snack starvation and the 40-day expansion trap: [03_expansion_squatting_rivals.md](03_expansion_squatting_rivals.md).

---

## Stance summary

| Mode | Floor | Ceiling / tactics | Owner |
| --- | --- | --- | --- |
| Peacetime | MinViablePrice | +PriceStep climb (units hold); live acceptable ceiling; −2% selective defense; capacity squeeze; 5-day cooldown | `FluidPricing` at `day.rolled` |
| Pre-HQ gym | 0.95× live market seed | Ceiling-capped climb + profit step-back | `GymCover` / Bill path (**10.5-cash.1b**) |
| Optional Stage 3+ | Same floors | Native 08:00 on non-overridden SKUs | Only if `UseNativePricingManager` |
| War | War budget only | $0.01–$1 / −2% attrition | Manual override; clear on surrender |

---

## Telemetry

Every accepted mutation logs:

```text
price.set version= day= district= item= old= new= floor= market= ceiling= comp= util= sat= mode= override= cooldown=
```

`bill.quoted` remains the seed/open quote line.
