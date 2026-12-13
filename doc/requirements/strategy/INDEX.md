# Strategy doctrine index (sacred)

**Role:** Entry point for operating strategy. Stories that change Open, Where, Price, Hours, Marketing, Loans, HR, Logistics, or War cite the numbered file they implement. Code does not invent a conflicting rule.

## Precedence (strict)

1. [START_TO_WIN.md](../START_TO_WIN.md) — product bible (win, districts, Option C, no-cheats, Gym-first path)
2. [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) — engineering redlines
3. **This folder’s numbered docs (`01`–`06`)** — detailed operating doctrine
4. [strategy.md](../strategy.md) — one-sentence testable rules (must not contradict 1–3)
5. Older unnumbered notes in this folder — history only; **SUPERSEDED on conflict** with 1–3

Community dollar tables (district cover prices, marketing knapsack costs, Easy/Hard day targets) are **calibration targets**. A story locks a number only when it ships that number with a Tier 1 test.

Gemini dropzone dumps under `doc/gemini/` are **not** canon. Agents read these numbered files.

## Numbered specs

| File | Domain | Implements via |
| --- | --- | --- |
| [01_cash_first_and_finance.md](01_cash_first_and_finance.md) | Capital velocity, gym pricing, drinks, 15→30→75 caps, marketing knapsack + ROI, loans, tax shield | **10.5-cash.1–.11**, **10.5-cash.1a–.1d**, **10.5-cash.13**; tax detail also **14.11** |
| [02_hours_shifts_and_hr.md](02_hours_shifts_and_hr.md) | Static `SchedulePolicy` templates (4 archetypes + gym unstaffed/staffed), Monday freeze, cleaner decoupling, employee-needs monitor, HR occupancy | **10.5-cash.3–.5**, **10.5b / 10.5b.1**, **14.10** |
| [03_expansion_squatting_rivals.md](03_expansion_squatting_rivals.md) | 7-district matrix, joint payback scorer, lease squat, cinema + 4-rival kill order | **10.5-cash.8–.9**, **10.5d**, **10.7** |
| [04_logistics_and_factories.md](04_logistics_and_factories.md) | Stage 1–4 supply, two-tier hubs, Freight Truck, Monday 08:00 lock, factory order | **10.5e**, **10.5f**, **10.6** |
| [05_pricing_and_monopoly.md](05_pricing_and_monopoly.md) | Fluid peacetime engine, live ceiling, MinViablePrice, cooldown, war dump; Pricing Manager hire off by default | **10.5-cash.1a–.1d**, **14.21–14.26**, **10.7** (**10.5c** hire gated off by **.1c**) |
| [06_soak_milestones_and_copilot.md](06_soak_milestones_and_copilot.md) | 1.24.3.12 defect harvest, M1–M11 ladder, walk alarms, BigCopilot oracle | **10.5-cash.12**, **10.5-cash.14–.15**, **10.5-judge**, **10.5-backlog** |

## Contradiction summary (old → new)

| Domain | Old rule | New rule |
| --- | --- | --- |
| Win | `$100M` net worth | Four Special Rivals permanently surrendered |
| Opener | Gift shop / wait until “maxed” with billboard | Gym → 30-cap C1/C2 across districts; market price + drinks |
| Site | ClusterMin = 2 same-family street wins | 1 same type per district until all 7 have a flagship; joint payback |
| Contested | Soft caps 3 / 7 | ContestedPeaceCap = 2 trading stores |
| Hours | Open every hour with demand > 0 (0–24), 8h blocks; gym 05:00–24:00 | Static type+stage templates; gym unstaffed 24/7 then staffed 14h 06:00–20:00; 1×6h cleaner; Monday freeze |
| Marketing | Day-1 Small Billboard regardless | Staffed + capacity + Cost < 0.50 × gain; cheapest 97%+ mix |
| Loans | Chunk + partial surplus repay | Full-CAPEX lump; 100% lump-sum payoff only |
| Warehouses | One hub per broad family | Stage 2 I1; Stage 3–4 import hub + distribution hub per business type |
| Rival buyouts | Buy bleeding stores | Never buy bleeders; 1¢ snacks + pre-war cinema or 40-day trap |
| Peacetime prices | Hire district Pricing Manager (**10.5c**) to own peacetime | `FluidPricing` at `day.rolled`; live acceptable ceiling; step-back + 5-day cooldown; **UseNativePricingManager = false** |
| Cheats | needs.held / staff.held in soaks | Off in validation/production |

## Older notes (history)

These stay for archaeology. Numbered docs win on conflict:

- `overall_growth_strategy_stage_1_to_4.md`
- `financial_policy_site_selection_strategy_stage_1_4.md`
- `pricing_profit_margin_neighborhood_competition_strategy.md`
- `rival_district_pacing_clustering_buyout_strategy.md`
- `continuous_monitoring_self_heal_strategy_detailed.md`
- `logistics_stocking_strategy_detailed.md`
- `logistics_stocking_strategy_1_5x_buffer_2_open_day_moving_average.md`
- `store_capacity_scaling_golden_layouts_sku_scope_lock.md`
- `hr_plan_health_insurance_tiers_retention_strategy.md`
- `1_0_tax_deduction_accrual_reserve_capex_timing_strategy.md`
- `office_service_fit_out_billing_g2_gate_strategy.md`
- `warehouse_selection_maximum_reachable_pallet_layout_spec.md`
