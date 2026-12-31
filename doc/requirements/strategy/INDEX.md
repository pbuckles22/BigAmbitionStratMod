# Strategy doctrine index (sacred)

**Role:** Entry point for operating strategy. Stories that change Open, Where, Price, Hours, Marketing, Loans, HR, Logistics, or War cite the numbered file they implement. Code does not invent a conflicting rule. Story **order** is the north-star roadmap.

## Precedence (strict)

1. [START_TO_WIN.md](../START_TO_WIN.md) — product bible (win, districts, Option C, no-cheats, Gym-first path)
2. [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) — engineering redlines
3. [00_northstar.md](00_northstar.md) — **execution bible** (Phases 0–E). Wins on which story is next. Does not override 1–2.
4. **This folder’s numbered docs (`01`–`07`)** — detailed operating doctrine
5. [strategy.md](../strategy.md) — one-sentence testable rules (must not contradict 1–4)
6. Older unnumbered notes in this folder — history only; **SUPERSEDED on conflict** with 1–4

Community dollar tables (district cover prices, marketing knapsack costs, Easy/Hard day targets) are **calibration targets**. A story locks a number only when it ships that number with a Tier 1 test.

Gemini dropzone dumps under `doc/gemini/` are **not** canon. The 2026-12-16 audit was accepted into `00_northstar.md`; the dropzone file is not re-read as canon.

## Roadmap

| File | Domain | Implements via |
| --- | --- | --- |
| [00_northstar.md](00_northstar.md) | Day 0 → four Special Rivals. Phase order, gym cap, office leap, factory order, folded stories | Phases 0–E in [PM_PLAN.md](../../../PM_PLAN.md). **Next:** **21.0.2** |

## Numbered specs

| File | Domain | Implements via |
| --- | --- | --- |
| [01_cash_first_and_finance.md](01_cash_first_and_finance.md) | Capital velocity, gym pricing, drinks, 15→30→75 caps, marketing knapsack + ROI, loans, CapitalQueue T1–T3, working capital, tax shield | **10.5-cash.1–.11**, **10.5-cash.1a–.1d**, **10.5-cash.13**, **10.5-cash.16–.19**, **10.5-capex.1–.2**, **10.6a.4i**, **10.6a.4d**; tax detail also **14.11** |
| [02_hours_shifts_and_hr.md](02_hours_shifts_and_hr.md) | Static `SchedulePolicy` templates (4 archetypes + gym unstaffed/staffed), Monday freeze, cleaner decoupling, employee-needs monitor, HR occupancy | **10.5-cash.3–.5**, **10.5b / 10.5b.1**, **10.5-hq-scale**, **10.5-desk-demand**, **14.10**, **10.6a.4j** |
| [03_expansion_squatting_rivals.md](03_expansion_squatting_rivals.md) | 7-district matrix, joint payback scorer, lease squat, cinema + 4-rival kill order | **10.5-cash.8–.9**, **10.5-cash.18**, **10.5d-office-leap**, **10.7a–d** |
| [04_logistics_and_factories.md](04_logistics_and_factories.md) | Stage 1–4 supply, two-tier hubs, Freight Truck, Monday 08:00 lock, `02:00` truck clock, asymmetric failover, factory order, factory raw Available cap | **10.5e.1–.5**, **10.5f.1–.5**, **10.6**, **10.6a.4d** |
| [05_pricing_and_monopoly.md](05_pricing_and_monopoly.md) | Fluid peacetime engine, live ceiling, MinViablePrice, cooldown, war dump; Pricing Manager hire off | **10.5-cash.1a–.1d**, **10.5-rb.3**, **10.7b** (**14.21–14.23** closed; **14.25** retired; **14.24** / **14.26** folded) |
| [06_soak_milestones_and_copilot.md](06_soak_milestones_and_copilot.md) | 1.24.3.12 defect harvest, M1–M11 ladder, walk alarms, BigCopilot oracle, Link/Brain loopback | **10.5-cash.12**, **10.5-cash.14–.15**, **21.0.2** (**10.5-judge** folded into **.14**; **10.5-backlog** replaced by **10.7d.1**) |
| [07_analytics_and_monitoring.md](07_analytics_and_monitoring.md) | `ceo.log` prose/soak sink, machine sidecars, DREAM look-back, StockTrace grain, marketing evidence, factory raw / loan cap evidence, four monitoring layers, Link AppData writer | **10.6a.4g**, **10.6a.4i**, **10.6a.4d**, **10.6a.4h**, **10.6d.1–.3**, **21.0.2**, **10.7d.1** |

## Contradiction summary (old → new)

| Domain | Old rule | New rule |
| --- | --- | --- |
| Win | `$100M` net worth | Four Special Rivals permanently surrendered |
| Opener | Gift shop / wait until “maxed” with billboard | Gym → 30-cap C1/C2 across districts; market price + drinks |
| Site | ClusterMin = 2 same-family street wins | 1 same type per district until all 7 have a flagship; joint payback |
| Contested | Soft caps 3 / 7 | ContestedPeaceCap = 2 trading stores |
| Hours | Open every hour with demand > 0 (0–24), 8h blocks; gym 05:00–24:00 | Static type+stage templates; gym unstaffed 24/7 then staffed 14h 06:00–20:00; 1×6h cleaner; Monday freeze |
| Marketing | Day-1 Small Billboard regardless | Staffed + capacity + Cost < 0.50 × gain; cheapest 97%+ mix |
| Loans | Chunk + partial surplus repay | Stage 1 Full-CAPEX lump; Stage 2–3 Tier 1–3 notes under cumulative LoanCover; 100% lump-sum payoff only |
| Warehouses | One hub per broad family | Stage 2 I1; Stage 3–4 import hub + distribution hub per business type |
| Rival buyouts | Buy bleeding stores | Never buy bleeders; 1¢ snacks + pre-war cinema or 40-day trap |
| Peacetime prices | Hire district Pricing Manager (**10.5c**) to own peacetime | `FluidPricing` at `day.rolled`; live acceptable ceiling; step-back + 5-day cooldown; **UseNativePricingManager = false** |
| Cheats | needs.held / staff.held in soaks | Off in validation/production |
| Factory skill | Factory Worker skill does nothing; never HR-train | Skill raises output; HR-train toward 100% (**10.6a** confirms the curve) |
| Freight driver | Freight Truck at ≥50% driver skill | Freight Truck T1 at **≥95%**; Mersaidi ≥50% / Vord Courier ≥75% until then |
| Kill order | Thierry or Ingrid first | **Ingrid → Thierry → Jessica → Huang** |
| Gym count | Uncapped Stage-1 gyms | **Stage1GymCap = 3** (hard max 4), then the Law Firm leap |
| Hubs | Every warehouse is 2-bay; 60 boxes/day | 2-bay import hub; **1-bay H1–H3** per type; busy = route stops |
| Second log | **10.5-backlog** writes a second progression log | Offline M1–M11 view in **10.7d.1**. `ceo.log` stays the only prose/soak log. After **10.6a.4h**, C# may write machine-readable `trace/` JSONL and `analytics/` files only |

## Older notes (history)

These stay for archaeology. Numbered docs win on conflict:

- `overall_growth_strategy_stage_1_to_4.md`
- `financial_policy_site_selection_strategy_stage_1_4.md`
- `pricing_profit_margin_neighborhood_competition_strategy.md`
- `rival_district_pacing_clustering_buyout_strategy.md`
- `continuous_monitoring_self_heal_strategy_detailed.md`
- `logistics_stocking_strategy_detailed.md`
- `logistics_stocking_strategy_1_5x_buffer_2_open_day_moving_average.md` — Stage 1 formulas absorbed into [04](04_logistics_and_factories.md); this note is history
- `store_capacity_scaling_golden_layouts_sku_scope_lock.md`
- `hr_plan_health_insurance_tiers_retention_strategy.md`
- `1_0_tax_deduction_accrual_reserve_capex_timing_strategy.md`
- `office_service_fit_out_billing_g2_gate_strategy.md`
- `warehouse_selection_maximum_reachable_pallet_layout_spec.md`
