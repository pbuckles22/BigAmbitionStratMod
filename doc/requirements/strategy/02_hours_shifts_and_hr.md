# 02 — Hours, shifts, and HR ops (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. Index: [INDEX.md](INDEX.md).

**Stories:** **10.5-cash.3–.5**, **10.5b / 10.5b.1**, **14.10**.

---

## Marginal-profit hour selection

Do **not** open every hour with a non-zero demand multiplier. Live gym evidence (64 3rd Street): hours 00:00–04:00 draw ~2 customers/hour; 05:00–23:00 sustain ~14–15/hour (~96.6% of daily traffic). At $8/cover those overnight hours lose money after wages; even at market cover they often fail a headcount-step test.

### Two-phase rule

1. **Seed** opening hours from the business-type prior table below (or a 24-hour discovery probe: one weekday + one weekend Yesterday histogram).
2. **Keep** a contiguous window only if every boundary hour has positive marginal profit **and** crossing any headcount step boundary (extra FT worker) covers at least **2×** that worker’s daily wage, insurance, and amortized recruitment.

Gym default: **05:00–24:00** (19h) with **3 FT trainers** at **[7, 6, 6]** — not 00:00–24:00 with 8h×3 blocks.

Note: community heatmaps that label hours 1–24 sit one hour behind the game’s 0:00–23:00 checkboxes.

---

## Opening-hour priors (21 types)

| Business | Open days | Core window | Peak notes | Staffing nuance |
| --- | --- | --- | --- | --- |
| Gym | Mon–Sun | **05:00–24:00** (19h) | 05–23 verified | 3 FT [7,6,6]; **1×6h cleaner**; 0 trainers viable Day 1 bridge |
| Fast Food | Mon–Sun | 05:00–21:00 (16h) | 05–08, 11–13, 17–20 | Mid-afternoon dip; scale registers to peak |
| Coffee Shop | Mon–Sun | 06:00–20:00 (14h prior) | 07–09 rush; refine tail | 2 FT × 7h = 49h |
| Supermarket | Mon–Sun | 06:00–20:00 or 06:00–24:00 | 07–11, 17–20 | 2×7h or 3×6h |
| Gift Shop | Mon–Sun | 08:00–18:00 (10h) | Daytime | 2 FT × 5h = 35h |
| Bookstore | Mon–Sun | 09:00–18:00 (9h) | Daytime | 2 FT × 5h |
| Florist / Fruit-Veg | Mon–Sun | 08:00–18:00 (10h prior) | Refine via probe | 2 FT × 5h |
| Clothing | Mon–Sun | 08:00–20:00 (12h) | Daytime | 2 FT × 6h per register |
| Jewelry | Mon–Sun | 08:00–21:00 (13h) | Daytime | 2 FT [7,6]; security required |
| Electronics | Mon–Sun | 08:00–22:00 (14h prior) | Refine via probe | 2×7h or 3 FT; security |
| Hairdresser | Mon–Sun | 09:00–21:00 (12h) | Daytime | 2 FT × 6h per chair |
| Liquor | Mon–Sun | 09:00–23:00 (14h) | 16–20 Fri–Sun | 2 FT × 7h |
| Nightclub | **Thu–Mon** | 20:00–05:00 (9h) | 22–04; closed Tue–Wed | 1 FT × 9h × 5d = 45h |
| Offices | **Mon–Fri** | 08:00–17:00 (9h) or 08:00–19:00 (11h) | Weekdays; weekends ~0 | 9h = 1 FT; 11h = 2 FT × 6h |
| Cinema / Theater | Demand-scaled | 14:00–21:00 (7h) | Wed & Fri–Sun peak | Cut daytime dead shifts |
| Factories | Mon–Sun | 00:00–24:00 | Constant | 4 FT × 6h = 42h/wk per station |

Settled flagship 24/7 is a later optimization pause habit ([START_TO_WIN.md](../START_TO_WIN.md)), not the Stage 1 gym default.

---

## Integer shift partitioner (≤49h guaranteed)

Constraints:

- Full-Time weekly hours **30–49** (use 49, not the raw 50 UI ceiling, to avoid edge overtime)
- Part-Time **10–29**
- Daily shift ≤ **12h**

For contiguous open hours `H` across `D` days, solve balanced integer blocks of 5–7h so no worker exceeds 49h/wk.

| H (h/day) | D | Staff/station | Daily lengths | Weekly h | Status |
| ---: | ---: | ---: | --- | --- | --- |
| 7 | 7 | 1 FT | [7] | [49] | Legal |
| 9 | 5 | 1 FT | [9] | [45] | Legal |
| 10 | 7 | 2 FT | [5, 5] | [35, 35] | Legal |
| 11 | 5 | 2 FT | [6, 6] (1h overlap) | [30, 30] | Legal |
| 12 | 7 | 2 FT | [6, 6] | [42, 42] | Legal |
| 13 | 7 | 2 FT | [7, 6] | [49, 42] | Legal |
| 14 | 7 | 2 FT | [7, 7] | [49, 49] | Legal |
| 16 | 7 | 3 FT | [6, 5, 5] | [42, 35, 35] | Legal |
| 18 | 7 | 3 FT | [6, 6, 6] | [42, 42, 42] | Legal |
| **19 (Gym)** | 7 | 3 FT | **[7, 6, 6]** (05–12, 12–18, 18–24) | **[49, 42, 42]** | **Legal** |
| 20 | 7 | 3 FT | [7, 7, 6] | [49, 49, 42] | Legal |
| 21 | 7 | 3 FT | [7, 7, 7] | [49, 49, 49] | Legal |
| 24 | 7 | 4 FT | [6, 6, 6, 6] | [42×4] | Legal |

A rigid 8-hour cutter on a 19h or 24h window produces **56h Critical** overtime. That is a defect.

### Operational rules on top of the partitioner

1. **Decouple cleaners from opening hours.** Cleaners do not need 24/7 presence. Assign **1 cleaner** on a single **4–6h** midday shift (28–42h/wk) per 15–30 cap store. Add a second cleaner only if DirtSpots > 0 persists across two consecutive mornings.
2. **Demand-weighted multi-station staffing.** Cover Register #1 all open hours; staff #2/#3 only when YesterdayCustomers(h) > 0.85 × Register1Cap.
3. **Mutate routine schedules on Monday 00:00 only.** Mid-week day edits can double-count worked hours and false-trigger overtime. Mid-week edits only shorten an over-scheduled worker or fill an empty station.

---

## Continuous employee-needs monitor

Production and validation soaks run with **needs.held** and **staff.held** OFF ([MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) No-Cheats). On `day.rolled`, heal unmet demands with legitimate systems:

| Signal | Detect | Heal | Forbidden |
| --- | --- | --- | --- |
| Hours / FT Critical | WeeklyHours > 49 or < 30 (FT), or > 29 (PT) | `ShiftPartitioner.Repair` onto legal [5,6,7] blocks; recruit if needed | Never clear hours with a cash bonus |
| Shift-time / days-off | Unmet morning/evening or max-5-days trait | Swap compatible teammate; 100% Headhunter filters traits | Never leave permanently dissatisfied |
| Health insurance | Bronze/Silver/Gold ask, or district near RivalPoachAttackThreshold (8) | Upgrade tier; Gold before store #8 in rival district | Never delay Gold in Stage 3–4 wars |
| Wage / poach | DemandedWage > Current, or 2-day poach alert | Raise up to 1.20×; queue Headhunter on 2-day warning | Never leave core station unmanned |
| Office / factory amenity | Desk, chair, fridge, couch, cooler, uniform | Buy amenity or toggle uniform; full-amenity blueprints | Never ignore factory break-room needs |
| HR coverage overflow | TotalStaff / Sum(HrCaps) ≥ **0.90**, or unboundHr > 0 | Order next HR; peer-bind HRs; every HR on a workstation row | Never evaluate one HR cap in isolation |

Combined HR occupancy and peer training: stories **10.5b / 10.5b.1**. Full HrPolicy write path: **14.10** (blocked by **7.9** for plan write).
