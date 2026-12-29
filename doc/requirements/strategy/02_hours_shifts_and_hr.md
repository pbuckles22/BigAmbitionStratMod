# 02 — Hours, shifts, and HR ops (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. Index: [INDEX.md](INDEX.md).

**Stories:** **10.5-cash.3–.5**, **10.5b / 10.5b.1**, **10.5-hq-scale**, **10.5-desk-demand**, **14.10**, **10.6a.4j**.

Folded from dropzone `operating_hours_shift_schedule_strategy.md` (2026-12-13). That dump is not canon; this file is.

---

## Static schedule templates (not demand histograms)

Do **not** build a per-building foot-traffic evaluator. Hourly demand curves are static by **business type**. Yesterday histograms rediscover those constants and, if applied live, open dead hours, fragment peaks into split-shifts, and mutate remembered hours mid-week (G3 risk).

**Rule:** `BusinessType` + empire **stage** + (gym only) **staffed?** → one contiguous `ScheduleTemplate`. No “open every hour with demand > 0.”

The only wage leaks that matter:

- Offices on weekends or nights (0% demand)
- Retail staff in the **00:00–05:00** dead zone
- Mature stores stuck on Stage 1 **08:00–16:00** missing the evening peak

Paying a shoulder hour at 20–30% demand is cheaper than splitting the day.

### Named constants

| Name | Value | Contract |
| --- | ---: | --- |
| `FtMinHours` | 30 | FT weekly floor |
| `FtNoOvertimeMax` | 40 | FT with ≤40h / no-overtime demand |
| `FtUnrestrictedMax` | 50 | Unrestricted FT cap (hire to **49** on 7h×7d) |
| `PtMinHours` | 15 | PT weekly floor |
| `PtSafeMaxHours` | 25 | PT safe ceiling |
| `GoldenDailyHours` | 14 | Mature 2-shift day |
| `SupportDailyHours` | 6 | Cleaner day length |
| `MinShiftHour` | 0 | Inclusive `startingHour` floor |
| `MaxShiftHour` | 24 | Inclusive `endingHour` ceiling |

Every `WorkShift` must satisfy `0 ≤ startingHour < endingHour ≤ 24`. Nightclub never wraps `21–4` on one day; split across two day records or clamp to 24.

Mutate a **staffed** store’s template only on **Monday 00:00** (or at initial fit-out). Mid-week edits double-count remembered hours.

---

## Four archetypes + gym special case

| Archetype | Days | Daily window | Per-station staff |
| --- | --- | --- | --- |
| **A. Weekday office** | Mon–Fri | 08:00–17:00 (9h, 45h) | 1 FT; trim to 08:00–16:00 if ≤40h demand |
| **B. 1-shift retail (Stage 1)** | Mon–Sat | 08:00–16:00 (8h, 48h) unless coffee 06–14 or liquor 14–22 | 1 FT |
| **C. 2-shift extended (Stage 2+)** | Mon–Sun | **14h** type-specific start | 2 FT back-to-back, **7h × 7d = 49h** each |
| **D. Evening / specialist** | Cinema Mon–Sun 14:00–21:00; nightclub Thu–Sun 17:00–24:00 | 7h or 6–7h | 1 FT or 1 PT; never wrap midnight |

Stage 1 retail **keeps** Mon–Sat 08:00–16:00 so early cash and existing Stage 1 tests stay deterministic. Stage 2+ upgrades to the 14h golden ratio (coffee/supermarket 06–20, fast food 07–21, liquor 09–23, gift/florist/hair/clothing/electronics/jewelry/bookstore 08–22).

### Gym (`ba:businesstype_gym`) — not a normal retail window

Gyms do not need cashiers. Stage 1 gyms stay **unstaffed** (0 trainers) with one 6h cleaner. Trainers are optional later uplift. One trainer can cover a 15-cap gym; a **single** trainer throttles a **75-cap** gym.

- **Unstaffed bootstrap (0 trainers):** **00:00–24:00 Mon–Sun**. Rent is fixed; a 02:00 customer is 100% incremental margin. Do **not** staff this window with 8h trainer blocks.
- **Staffed (≥1 trainer):** **Do not use 05:00–24:00.** A 19h station is 133h/wk and three awkward shifts. Switch to **14h golden 06:00–20:00**, 2 FT at 49h (`06–13` + `13–20`).
- **Cleaner:** still **1×6h** midday (e.g. 10:00–16:00 Mon–Sat), not mirrored to 24h or 14h.

A rigid 8-hour cutter on a 19h or 24h **staffed** window produces **56h Critical** overtime. That is a defect. Unstaffed 24/7 has **zero** station shifts.

---

## Support staff

1. **Cleaners:** one contiguous **6h** (up to 8h) inside the open block, Mon–Sat typical. Add a second cleaner only if DirtSpots > 0 two mornings running.
2. **Guards:** when theft > **TheftMax** (1% of sales), match the **station** window (1 FT on 1-shift; 2 FT on 14h), not the cleaner window.
3. **Multi-station:** cover register #1 all open hours; staff #2/#3 only when yesterday customers(h) > 0.85 × Register1Cap.
4. **Supply runway:** add hours or registers on an importer-supplied store only when stock covers the expanded burn to the next post-import truck. Otherwise keep current seats and pre-size the import. Detail: [04](04_logistics_and_factories.md) Rule 7.

---

## Continuous employee-needs monitor

Production and validation soaks run with **needs.held** and **staff.held** OFF ([MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) No-Cheats). On `day.rolled`, heal unmet demands with legitimate systems:

| Signal | Detect | Heal | Forbidden |
| --- | --- | --- | --- |
| Hours / FT Critical | WeeklyHours > 49 or < 30 (FT), or > 29 (PT) | Repair onto legal [5,6,7] blocks; recruit if needed | Never clear hours with a cash bonus |
| Shift-time / days-off | Unmet morning/evening or max-5-days trait | Swap compatible teammate; 100% Headhunter filters traits | Never leave permanently dissatisfied |
| Health insurance | Bronze/Silver/Gold ask, or district near RivalPoachAttackThreshold (8) | Upgrade tier; Gold before store #8 in rival district | Never delay Gold in Stage 3–4 wars |
| Wage / poach | DemandedWage > Current, or 2-day poach alert | Raise up to 1.20×; queue Headhunter on 2-day warning | Never leave core station unmanned |
| Office / factory amenity | Desk, chair, fridge, couch, cooler, uniform | Buy amenity or toggle uniform; full-amenity blueprints | Never ignore factory break-room needs |
| HR coverage overflow | TotalStaff / Sum(HrCaps) ≥ **0.90**, or unboundHr > 0 | Order next HR; peer-bind HRs; every HR on a workstation row | Never evaluate one HR cap in isolation |

Prefer FT hires **without** Free Weekends / 4-Day Week / 5-Day Week / Max 40 Hours on 48h and 49h slots. On seven-day 49h flagship cashier seats (**10.6a.4j**) these demands are rejected in both hiring and scheduling. A sole cashier with one of them works only their allowed days until replaced. Shift-time demands go to a fitting window, swapping a flexible teammate when needed. Build 3682 windows: mornings 6–10, afternoons 14–16, evenings 18–22, nights 22–04. Combined HR occupancy stays **0.90**. **10.5b.1** shipped a 95% trigger; the live search is already 90% on the current tip. **10.5-hq-scale** reads `CalculateMaxAssignableEmployees()` instead of a hardcoded HrSpan of 25, and ships Headhunter and extra desks. HrPolicy write path: **14.10** (blocked by **7.9**).
