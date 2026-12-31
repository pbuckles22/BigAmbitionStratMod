# 06 — Soak milestones and BigCopilot oracle (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file. Day-6 sales PASS doctrine stays in [TEST_PLAN.md](../../../TEST_PLAN.md) and [testing-gates.mdc](../../../.cursor/rules/testing-gates.mdc). Index: [INDEX.md](INDEX.md).

**Stories:** **10.5-cash.12**, **10.5-cash.14–.15**, **21.0.2**. **10.5-judge** folds into **.14**. **10.5-backlog** is replaced by **10.7d.1**.

ChaoticCEO does **not** depend on BigCopilot at runtime. BigCopilot is an optional independent audit oracle beside soaks.

`retail.open` latches only at store open (`hour == openHour`, e.g. `08:00` for flagship retail) after the `02:00` warehouse truck has settled. A load-day `soak.judge` sales line is a checkpoint, not Day 2+ PASS. Observability grain: [07_analytics_and_monitoring.md](07_analytics_and_monitoring.md).

---

## Forensic defect audit (1.24.3.12 vs 1.24.3.11)

Harvest each defect into a named Tier 1 test before the next long run. Default = regression.

| # | Defect | Evidence | Minimal fix | Harvest story |
| ---: | --- | --- | --- | --- |
| 1 | $8.00 Gym Cover | `bill.quoted … gymcovercharge price=8.00` | Seed 0.95× live district market + pre-HQ +5% climb | **10.5-cash.1** |
| 2 | $0 drink revenue | Cover-only sales despite drinks fridge | Wholesaler for Energy Drink + Soda when cash > reserve + $2,500 | **10.5-cash.2** |
| 3 | Unstaffed ad burn + no ROI gate | SmallBillboard $500 on zero-sales store-days | Gate G1∧G3∧ peak < 90% cap ∧ Cost < 0.50× gain; 97%+ knapsack | **10.5-cash.6–.7** |
| 4 | 56h Critical + 3× cleaner | 0–8/8–16/16–24 on trainers and cleaners | Unstaffed gym 24/7 + 1×6h cleaner; staffed 14h 06–20 [7,7] | **10.5-cash.3–.5** |
| 5 | Silent repay no-op + loan=0 | `repay` without PayOffLoan; `cost.read loan=0` | 100% lump-sum PayOffLoan; feed loans into cost.read | **10.5-cash.10–.11** |
| 6 | 15-cap / same-street / self-compete | Four 15-caps; ClusterMin bias | Joint payback; 30-cap; new district; ContestedPeaceCap=2 | **10.5-cash.8–.9** |
| 7 | Reserve inflation HQ lockout | 7-day reserve $25,502 vs $8,821 | Downstream of #3–#4 | Follows cash-first ladder |
| 8 | No unmet-demand monitor + cheats | `unmet=1` unrepaired; needs.held / staff.held | EmployeeNeedsMonitor; strict no-cheats soak | **14.10**, **10.5-cash.15** |
| 9 | Day-1 NRE | `crash.caught … TimeAdvanceBridge.Paused` | Null-guard TimeMachine | **10.5-cash.12** |
| 10 | Bare-lease delay | `breaker.tripped bare-open` + course/agency missed hours | Market-demands before Store #2; school/agency hours | **10.5-cash.13** |

---

## Walk-Soak hard-invariant alarms

Day-6 sales gate stays. Add fail-fast alarms so regressions die the morning they appear (**10.5-cash.14**; **10.5-judge** folds here):

1. **ALARM_OVERTIME** — any maxWeeklyHrs > 49 or overtimeCount > 0
2. **ALARM_UNSTAFFED_MKT** — any store with sales == 0 and marketing > 0
3. **ALARM_UNDERPRICED** — open Gym with sales/customers below Easy floor (~$12) or Hard floor (~$18) — lock floors when shipping
4. **ALARM_REPAY_NOOP** — `repay` two days running without principal clearing to 0
5. **ALARM_CONTESTED_BREACH** — trading stores > 2 in any non-target Special home district
6. **ALARM_CHEAT_ACTIVE** — under `--strict-nocheats`, any `needs.held` or `staff.held` (**10.5-cash.15**)
7. **ALARM_CRASH_OR_CLOCK** — `crash.caught`, rollMs > 2000, or unexplained bizMs jump > 1000ms on a day adding no staff/buildings
8. **ALARM_TICK** — single-tick `topMaxMs` > 1000 warns (`day`, `top`, `topMaxMs`, `scanN`). From **1.25.42**, **FAIL** is `topMaxMs` > **1011.41**, the **10.6e.3** measured post-load max. The load-day intro tick stays out of that FAIL. Older logs keep FAIL at `topMaxMs` > 2500. Epic 20 stays parked unless a realistic 35–45 unit run also crosses this or the day wall. **15.7** retired on **21.1.2**. Day-1 and phase-close keep a **13.0 s** full-window mean. Checkpoint day ceilings stay **13.40952 s** (clock-only **10.732** plus the Day-1 mod budget **2677.52 ms**). The mean is judged once over the full window (Day-1 days 2–6, checkpoint six post-load samples). Two days in a row over **20 s** fail `slow_clock` as a stall. Checkpoint mean `modMs` over **3137.65** fails `slow_mod`. Day-1 and phase-close mean `modMs` over **2677.52** fails `slow_mod`.
9. **ALARM_SELLING_NO_MKT** — after **10.5-cash.16**, an **eligible** staffed selling store with `marketing=0` and no `marketing.held reason=capacity|cliff|cover|supply_runway`. A store held by the 90% capacity gate, the 50% cost gate, or the supply runway gate must keep `marketing=0`.
10. **ALARM_WRONG_STORE_STOP** — after **10.5-cash.17**, `marketing.stopped` on a different store than the one that had the campaign.
11. **ALARM_G5_HOLD** — after **10.5-cash.18**, Store N+1 held only because G5 is false.

Suggested morning audit lines (future): `staff.audit`, `marketing.audit`, `empire.kpi`.

---

## Day-indexed milestone ladder (calibration)

Easy/Hard target days are calibration until a story locks them. Missing a community day window is **not**, by itself, a Walk-Soak FAIL. After Phase 0, individual Phase C–E mini-wins may soak from `cp_*`; phase close and **10.7d.2** stay Day-1. The scorecard is an offline `script/Report-Progress.py` view of `ceo.log` (**10.7d.1**). **10.5-backlog** does not add a second prose runtime log. Machine-readable sidecars stay on [07](07_analytics_and_monitoring.md). **10.5-judge** folds into alarm list above (**10.5-cash.14**).

Dropzone pacing windows (Easy/Normal, calibration only): Gym #1 Ready days 4–6; Gym #2 Ready + HQ course days 8–11; Gym #3 Ready + HQ live days 12–15; Law Firm #1 Ready days 18–22 (live **1.25.2.2** office `g5=true` was day 23); Warehouse + importer + retail days 28–35; Big-3 + war chest days 45–65; four rivals days 90–120 is a hope, while M8–M11 stays ≤140 / ≤180 until a live Day-1 win soak. Around Day 20 the expected count is about 4 trading businesses + HQ + one Law Firm, not a gym swarm.

| ID | Name | Easy day | Hard day | Exit criteria (ceo.log) |
| --- | --- | ---: | ---: | --- |
| M1 | Store #1 live & market-priced | ≤3 | ≤5 | sales > 0; rev/cust above floor; maxWeeklyHrs ≤ 49; crash=0 |
| M2 | 30-cap multi-district | ≤7 | ≤11 | ≥2 stores distinct districts; ≥1 30-cap; unstaffedSpend == 0 |
| M3 | HQ + HR #1 | ≤13 | ≤18 | hq.rented; hr.seated; unboundHr == 0. No `pricing.bound` (FluidPricing owns peacetime) |
| M4 | HR peer-train + Headhunter | ≤18 | ≤25 | hr.peer both ways; 90% HR occupancy trigger; zero unmet hours |
| M5 | First warehouse & retail chain | ≤25 | ≤35 | I1 + Freight Truck + Smart Delivery + ≥1 flagship Clothing/Jewelry |
| M6 | Factory #1 | ≤35 | ≤50 | Jewelry or Clothing factory 24/7; zero Monday 08:00 cancel |
| M7 | First 60-day tax shield | 55–60 | 55–60 | CAPEX inside 5-day pre-tax window; cash above 7-day reserve post-tax |
| M8–M11 | Sequential 4-rival surrender | ≤140 | ≤180 | Ingrid → Thierry → Jessica → Huang; rival.defeated × 4 |

---

## BigCopilot as audit oracle (not a runtime dependency)

[BigCopilot](https://bigcopilot.com/) / [PeterHartwieg/big-copilot](https://github.com/PeterHartwieg/big-copilot) is Build **3682**-checked, read-only save analytics (browser or `python ba_dashboard.py --watch`). Do **not** wire ChaoticCEO to Big Copilot HTTP. Do **not** serialize a live `.hsg` `/save`. Big Copilot stays an optional oracle on ports **8322–8325**. The mod already reads `SaveGameManager.Current` in-process.

## Link and its own Brain (21.0.2)

**21.0.2** locks Option C. This is an architecture lock, not a speed proof. Post-split day time, `modMs`, snapshot cost, and `scanTop=` stay unmeasured until a later runtime story.

Loopback HTTP is allowed only between `ChaoticCEO.Link.dll` and its own `ChaoticCEO.Brain.exe` on `127.0.0.1`, ports **8340–8349**. **21.1.1** shipped authenticated HTTP: a per-boot token, protocol match, and host/origin allowlists.

`OnUnloadAsync` stays bounded: listener `Join(1000)` and Brain shutdown at or under **1000 ms**. The main-thread dispatcher budget is named here and implemented later: start near **2 ms** or **8** actions per frame, tunable up to **8 ms**.

Packaging: one root `ChaoticCEO.Link.dll`. `ChaoticCEO.Core.dll` lives in `Dependencies/`, or Core sources compile into Link. Framework-dependent `ChaoticCEO.Brain.exe` lives in `Brain/`, outside root and `Dependencies/`. A Win32 job object uses `KILL_ON_JOB_CLOSE`. The ~67.5 MB single-file Brain is not the default (scratch `startMs=2522` versus framework-dependent `startMs=121`).

Link cleanups stay on later runtime stories: `TimeAdvanceBridge.Beds()` and `CashierBridge.CachedRegisters()` `NeedSceneFind` gating, the ClockOnly stat cache, and the `PerfProbe` flush-order fix. **10.6e.6** stays parked.

### What to port into C# decisions

| Copilot view | Port into |
| --- | --- |
| Today action feed | Audit.Check + Walk-Soak alarms |
| Expansion › Find Location | Joint Payback Scorer + Full-CAPEX loan sizer |
| Staffing › Demand Plan | ShiftPartitioner + DemandStaffer |
| Staffing › Crew unmet | EmployeeNeedsMonitor |
| Marketing › Cheapest 100% | Marketing knapsack + ROI gates |
| Supply › Plan Imports | Company-wide SKU aggregator + Monday 08:00 reserve |
| Supply › How Goods Move | Peer profit/capacity anomaly flags |

### Oracle-to-mod loop

1. Launch read-only `--watch` beside every soak (0 ms on ChaoticCEO clock).
2. At milestones (Days 7, 17, 30, 60) check Today, Operations Comparison, Crew unmet, Supply Short/no plan.
3. Diff Copilot recommendations against `ceo.log`.
4. Harvest every gap into a red Tier 1 test and a Walk-Soak alarm.
5. When a formula is ambiguous, translate MIT-licensed Build 3682 math from big-copilot into pure C# decisions — cite the source in `game-api.md` / strategy comments.
