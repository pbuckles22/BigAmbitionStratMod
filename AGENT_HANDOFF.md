# Agent handoff — Project

## Purpose

BigAmbitionStratMod is a private decision tool for a Big Ambitions save. It keeps the agentic rules and adds save-to-text tools. **Sync:** `upstream` is [AgenticTemplate](https://github.com/pbuckles22/AgenticTemplate). `origin` is this repo. Pull shared rule updates with `git fetch upstream && git merge upstream/main`.

---

## Creating variant templates (e.g. Flutter, React Native, backend)

Use this pattern when you need a **stack-specific** variant that shares the agentic layer but has its own tooling (e.g. [FlutterAgenticTemplate](https://github.com/pbuckles22/FlutterAgenticTemplate)).

### Initial setup (create the variant)

```bash
# 1. Create your variant repo on GitHub, then clone it
git clone https://github.com/YOUR_ORG/YourVariantTemplate.git
cd YourVariantTemplate

# 2. Add AgenticTemplate as upstream remote
git remote add upstream https://github.com/pbuckles22/AgenticTemplate.git
git fetch upstream

# 3. Merge the base template (first time only)
git merge upstream/main --allow-unrelated-histories
# Resolve any conflicts, keeping your stack-specific files

# 4. Push
git push origin main
```

### Syncing updates from AgenticTemplate

When AgenticTemplate gets new skills or enhancements:

```bash
cd YourVariantTemplate
git fetch upstream
git merge upstream/main
# Resolve conflicts — keep stack-specific overrides in:
#   - DEV_GUIDE.md, TEST_TDD.md, DESIGN_SYSTEM.md
#   - always.mdc (project context)
#   - AGENT_HANDOFF.md (run/test commands)
git push origin main
```

### What stays shared vs stack-specific

| Shared (sync from upstream)                | Stack-specific (keep yours)           |
| ------------------------------------------ | ------------------------------------- |
| Most skills (techwriter, tester, code-reviewer, code-quality-gate, tech-lead, etc.) | `DEV_GUIDE.md` (architecture, tooling) |
| Rules (`one-story-one-ship`, `wrap-on-command`, `no-auto-merge-main`, `human-check`, `pm-versioning`, `no-cursor-commit-attribution`, `testing.mdc`, `integration-chain.mdc`, `handoff-v2`, handoff-checklist, epic-close, gemini-handoff) | `TEST_TDD.md` (commands + evidence names) |
| Handoff v2 note                            | `DESIGN_SYSTEM.md` (UI framework)     |
| Operating model skills (green-and-clean, etc.) | `always.mdc` (5–10 project invariant lines only) |
|                                            | `AGENT_HANDOFF.md` (run/test section) |
|                                            | Optional overlay rules (install/smoke paths) |

### Document the upstream in your variant

Add this to your variant's AGENT_HANDOFF.md under Purpose:

```markdown
**Sync:** This repo tracks **AgenticTemplate** as an **upstream remote** for shared skills/rules.
To pull shared updates: `git fetch upstream && git merge upstream/main` (resolve stack-specific conflicts manually).
```

---

## Source of truth

- **Scope / sprints:** [PM_PLAN.md](PM_PLAN.md)
- **Skills:** [.cursor/skills/](.cursor/skills/) — DEV_GUIDE.md, TEST_TDD.md, DESIGN_SYSTEM.md, techwriter, tester, code-reviewer, **code-quality-gate**, **tech-lead**, tech-debt-evaluator, eval-engineer, risk-manager, release-manager, security-reviewer, incident-triager, green-and-clean, context-bootstrapper, session-summarizer, pm-governance, ui-ux, game-readiness, visual-match, **github-feature-workflow**

## Green and clean operating model (how we work)

This template assumes a strict operating model aimed at **green and clean** delivery:

- **Green**: each change is verifiable against explicit acceptance criteria and validated at the appropriate tier.
- **Clean**: context is curated; durable state lives in tracked docs; handoffs are compressed and decision-first.

Skills that enforce this:

- [.cursor/skills/green-and-clean/SKILL.md](.cursor/skills/green-and-clean/SKILL.md)
- [.cursor/skills/context-bootstrapper/SKILL.md](.cursor/skills/context-bootstrapper/SKILL.md)
- [.cursor/skills/session-summarizer/SKILL.md](.cursor/skills/session-summarizer/SKILL.md)
- [.cursor/skills/eval-engineer/SKILL.md](.cursor/skills/eval-engineer/SKILL.md)

## Context hierarchy (what belongs where)

Contributors and agents use **tracked docs** for product truth. See [CONTRIBUTING.md](CONTRIBUTING.md).

- **Level 1:** [CONTRIBUTING.md](CONTRIBUTING.md), [doc/PROJECT_STATUS.md](doc/PROJECT_STATUS.md), `.cursor/rules/always.mdc`, this file
- **Level 2:** [PM_PLAN.md](PM_PLAN.md), [TEST_PLAN.md](TEST_PLAN.md)
- **Level 3:** current task plan + acceptance criteria
- **Level 4 (local session delta):** `doc/handoff/NNNN-HANDOFF-*.md` — gitignored. Chat names that file. It is not product truth. Older notes stay unread.

Token hygiene: prefer Level 1 + Level 2 + current files over transcript dumps.

## Risk discipline

Keep the top risks explicit and current:

- [RISKS.md](RISKS.md) — top 5 only (impact/likelihood/trigger/mitigation/rollback)

## Release / merge discipline

Keep "ship" criteria explicit and boring:

- [RELEASE.md](RELEASE.md) — merge-ready expectations and rollback posture

## Technical debt discipline

Track debt continuously and evaluate ROI:

- [.cursor/skills/tech-debt-evaluator/SKILL.md](.cursor/skills/tech-debt-evaluator/SKILL.md) — produces "Do first" items during handoff
- [TECH_DEBT.md](TECH_DEBT.md) — durable ranked backlog (promote persistent "Do first" items here)

## Incident / debugging discipline

When something breaks, use evidence-driven triage and keep it bounded:

- [.cursor/skills/incident-triager/SKILL.md](.cursor/skills/incident-triager/SKILL.md)
- [INCIDENTS.md](INCIDENTS.md) — what to capture (minimum) for handoff and prevention

## Pod (agents always working)

- **Techwriter:** Use when editing README, AGENT_HANDOFF, or internal docs.
- **Tester:** Black-box tests; run your **documented** test command after changes; keep the suite green. See [TEST_PLAN.md](TEST_PLAN.md).
- **Handoff:** [handoff-v2.mdc](.cursor/rules/handoff-v2.mdc). Chat names the note. The review swarm runs on **SWAT** only.

## Contributor onboarding (norm)

1. [CONTRIBUTING.md](CONTRIBUTING.md)
2. [doc/PROJECT_STATUS.md](doc/PROJECT_STATUS.md)
3. [PM_PLAN.md](PM_PLAN.md)

When shipping: update **PM_PLAN**, **doc/PROJECT_STATUS.md**, and **Current state** below in the same PR.

## Current state

- **Product:** Version **1.25.10** — **10.5f.1** hires one City Workforce Purchasing Agent per retail importer, seats that agent on an HQ workstation, binds `ImportPartnership`, and grows an HQ computer when free seats fall under 2. Prior **1.25.9** — **10.5e.5** hires Anderson warehouse drivers at skill floor 50, orders Mersaidi Dash at ≥50, Vord Courier at ≥75, and Freight Truck T1 at ≥95, seats the driver on `VehicleSlot.employeeDriverId`, trains warehouse drivers toward 100, and runs a morning repair check. Prior **1.25.8** — **10.5e.4** orders Freight Truck T1 into owned warehouse garage slots after the Industrial stamp, assigns with `VehicleSlot.AssignVehicle`, and writes `slot.filled` once per warehouse slot. Prior **1.25.7** — **10.5e.3** stamps the vanilla Industrial pallet layout after the first 2-bay warehouse is owned (`I1` 42 shelves, `I3` 39), pays layout valuation, and restores the delivery pad Industrial omitted. Prior **1.25.6** — **10.5e.2** rents the first 2-bay `I1`/`I3` warehouse after the Law Firm is profitable and `cp_03_hq_office` exists, hard-rejects `H`-series, and holds that rent until the checkpoint is saved. Prior **1.25.5.1** — **10.5e.1** recorded that Build 3682 has no warehouse diploma; warehouse rent needs no school course, and Product Manufacturing stays the factory course. Prior **1.25.5.1** — while the player is outside, an unready Law Firm reads cleaner G3 and fixtures from the schedule and `itemInstances`, and does not `FindObjectsOfType` for that remote building. Prior **1.25.5** — day-end `WinRun.Day` mints `cp_01_gym1_ready`, `cp_02_stage1_cap`, and `cp_03_hq_office` once per run when `checkpoints=on` or a soak watcher writes `soak.harness`. `cp_04`–`cp_06` stay closed until those later facts exist. Prior **1.25.4.3** — day-123 load rents Uncle Fred's apartment, pays Interior Design for the Modern layout, and keeps owner energy, hunger, and happiness ≥ 80 after the 120h apartment buff expires. Prior **1.25.3** — live `CheckpointBridge` writes `cp_01_gym1_ready` on F11 when `checkpoints=on`, restores the manual `SaveGameName`, and does not overwrite that manual save. Prior **1.25.2.2** — after three gyms and a fitted HQ, finish Office Businesses, rent one Law Firm, seat a lawyer on each office computer, and wait until that office is profitable on weekday open days. Weekend mornings do not count toward a G3 stall. Walk-Soak exits `--strict-nocheats` `reason=office_profitable`. Prior **1.25.1.1** — after HR is seated, staff plans write training target 100 and the Headhunter plan writes skill 75 with auto-replace on. Stage 2 starts Bronze hospital insurance and upgrades to Silver when HR skill allows. Owner energy, hunger, and happiness are kept with paid pizza, sleep, and a happiness modifier. Walk-Soak exits `--strict-nocheats` `reason=hr_insured` after `insurance.on` and `survival.paid`. Prior **1.24.3.48.1** — a seated employee who demands a workstation item gets that item bought on the parent desk, and `desk.met` is written when the game marks the demand met. Office shifts sit on the computer. Walk-Soak waits for `desk.met` and fails `desk_unmet` if the same demand returns. Prior **1.24.3.47.1** — after the HR training pair, hire one Headhunter per two HR managers, train a campaign hire to skill 75, then bind with auto-replace on and dealbreakers off. Grow an HQ desk when free desks fall under 2. HR occupancy reads live `HrManagerPlan.MaxEmployees`. Graphic designer id is `ba:businesstype_graphicdesigner`. Prior **1.24.3.46** — `--strict-nocheats` fails the walk on `needs.held` or `staff.held`. Production needs and staff holds stay off unless `DevTestHarness.Enabled`. Prior **1.24.3.45** — Walk-Soak fails stuck pause, overtime, marketing misses, underpriced gyms, repay no-ops, contested districts, crashes, and tick `topMaxMs` over 2500 ms, and warns when a tick is over 1000 ms. Prior **1.24.3.44** — Store N+1 `open` uses unit ROI G1–G4, legal hours, market cover, and 2 profitable days (3 on Hard), not G5 Ready. Prior **1.24.3.43** — a campaign stops only when that store fails G1, G3, cliff, or cover. Capacity stays a start gate, so a live campaign may raise peak onto the 90% line. Prior **1.24.3.42** — every eligible owned store is asked for marketing after G1 and G3. The cheapest 97%+ mix still starts only when peak customers are under 90% of usable cap and daily cost is under half the projected gain. Prior **1.24.3.41** — `repay` calls `PayOffLoan` only as a 100% lump sum when Available − Reserve − pending imports covers remaining principal and no higher-ROI store, HQ, office, warehouse, or Full-CAPEX take is queued. Prior **1.24.3.40** — `cost.read` names the live loan cash hit: interest plus principal on each remaining loan. Prior **1.24.3.39** — After Store #1 the next 30-cap lot is scored against Full-CAPEX Need. A shortfall takes one Vantander lump unless two days of profit cover it. Prior **1.24.3.38** — From Store #2 the next lot is scored together: prefer a 30-cap room, traffic 35 or higher, and a new district, with ContestedPeaceCap 2 and Stage1GymCap 3. Prior **1.24.3.37** — Store N+1 waits until Store N is open, stocked, staffed, and selling, shifts are 49 hours or less, the cover is the live district price, and the latest open days are profitable in a row (2, or 3 on Hard). Prior **1.24.3.36** — a staffed store buys the cheapest mix at promotion 97 or higher, and only when peak customers are under 90% of usable capacity and daily cost is under half the projected gain. Prior **1.24.3.35** — a campaign stays off until that store is open and staffed, and a missing loan does not skip the gate. A shut door logs `marketing.held reason=g1`. The campaign starts only after `g1=true` and `g3=true`. Prior **1.24.3.34** — day-1 `ops.missed reason=nocleaner` counts as setup, and `hq.fitted` is written when the headquarters blueprint leaves layout furniture. A new HR manager logs `hr.hired`, then one `hr.seated`, then `hr.bound`. The first two HR managers are a training pair. The next search starts at 90% of their combined cap. The headquarters course waits until two stores are ready. An office without a gym starter layout can still be rented, then furnished from the office interior. An unstaffed gym stays closed until the 6h cleaner is on the shift, so Store #2 does not sell while unstaffed. Hours stay 00:00–24:00. A nocleaner miss releases the day-1 skip and the doors stay shut. Sacred operating doctrine: [doc/requirements/strategy/INDEX.md](doc/requirements/strategy/INDEX.md). Execution bible: [doc/requirements/strategy/00_northstar.md](doc/requirements/strategy/00_northstar.md) (Phases 0–E). Cash-first mini-wins **10.5-cash.1–.19** (incl. **.1a–.1d** and **.5a**) in [PM_PLAN.md](PM_PLAN.md). Store-ship stop is `Regress-Soak.py --watch` → `reason=regress` after **10.5-regress-close**. Day-6 sales is a checkpoint. Canon: [START_TO_WIN.md](doc/requirements/START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](doc/requirements/MOD_PLAN_AUDIT.md) + numbered strategy. Doctrine: [TEST_PLAN.md](TEST_PLAN.md). Win = four Special Rivals dead (not `$100M`).
- **On:** `feature/10.5f.1-purchasing-agent` (not merged). Build under test **1.25.10**. Feature branch `feature/10.5f.1-purchasing-agent` kept. Feature branch `feature/10.5e.5-driver-skill` kept. Feature branch `feature/10.5e.4-fill-slots` kept. Feature branch `feature/10.5e.3-pallet-blueprint` kept. Feature branch `feature/10.5e.2-two-bay-rent` kept. Feature branch `feature/10.5e.1-warehouse-course` kept. Feature branch `feature/tick-remote-office-scan` kept. Feature branch `feature/10.5-cp.3-day-end-checkpoints` kept. Feature branch `feature/10.5-happiness` kept. Feature branch `feature/10.5-cp.2-checkpoint-bridge` kept. Feature branch `feature/10.5-cp.1-checkpoint-policy` kept. Feature branch `feature/docs-dropzone-canon-fold` kept. Feature branch `feature/10.5d-office-leap` kept. Feature branch `feature/7.9-14.10-hr-insured` kept. Feature branch `feature/10.5-desk-demand` kept. Feature branch `feature/10.5-hq-scale` kept. Feature branch `feature/10.5-cash.15-nocheats` kept. Feature branch `feature/10.5-cash.14-alarms` kept. Feature branch `feature/10.5-cash.18-open` kept. Feature branch `feature/10.5-cash.17-stop` kept. Feature branch `feature/10.5-cash.16-marketing` kept. Feature branch `feature/10.5-cash.10-payoff` kept. Feature branch `feature/10.5-cash.11-loan-read` kept. Feature branch `feature/10.5-cash.19-fullcapex` kept. Feature branch `feature/10.5-cash.9-site` kept. Feature branch `feature/10.5-cash.8-unlock` kept. Feature branch `feature/10.5-cash.7-mix` kept. Feature branch `feature/10.5-cash.6-marketing` kept. Old dirty soak branch `feature/10.5-regress-full-soak` is kept, not the target. Parked stashes stay parked. https://github.com/pbuckles22/BigAmbitionStratMod
- **Next:** **10.5f.2**. Hire and seat one Logistics Manager per warehouse. **10.5f.1** landed **1.25.10**. Phase 0, Phase A, and Phase B stay closed. Individual Phase C–E mini-wins may soak from `cp_03_hq_office`. Phase close and **10.7d.2** stay new-game Day-1. Spec: [checkpoint_autosave_spec.md](doc/requirements/checkpoint_autosave_spec.md). **2026-12-22 PA soak:** `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.10`. Walk `soak.walk status=pass reason=pa_bound day=28 sales=11041.8 version=1.25.10`. Wall `n=8 mean=12.67 max=12.87`. Load `Jeri Lacy` → `cp_03_hq_office`; four agents seated `shift=1`; piers 1–4 bound; `pa.ready bound=4`; HQ stayed `48 1st Street`. No `pa.missed`. No `needs.held`. No `staff.held`. **Stop at: pa_bound.** **2026-12-22 driver soak:** `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.9`. Walk `soak.walk status=pass reason=wh_driven day=20 sales=11041.8 version=1.25.9`. Wall `n=3 mean=12.42 max=12.63`. Load `Jeri Lacy` → `cp_03_hq_office`; `warehouse.rented` `23rd Street 11` `size=I1` `bays=2`; `warehouse.fitted` `design=Industrial` `pallets=42`; day 20 `driver.seated` slot 1 skill 50 Mersaidi Dash; day 21 slot 2 the same. No `needs.held`. No `staff.held`. **Stop at: wh_driven.** **2026-12-22 truck soak:** `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.8`. Walk `soak.walk status=pass reason=wh_ready day=20 sales=11041.8 version=1.25.8`. Wall `n=3 mean=12.07 max=12.95`. Load `Jeri Lacy` → `cp_03_hq_office`; `warehouse.rented` `23rd Street 11` `size=I1` `bays=2`; `warehouse.fitted` `design=Industrial` `pallets=42`; day 20 `slot.filled` slot 1; day 24 slot 2; both trucks Freight Truck T1, no driver. No `needs.held`. No `staff.held`. **Stop at: wh_ready.** **2026-12-22 pallet soak:** `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.7`. Walk `soak.walk status=pass reason=warehouse_fitted day=19 sales=11041.8 version=1.25.7`. Wall `n=13 mean=12.25 max=13.57`. Load `Jeri Lacy` → `cp_03_hq_office`; `warehouse.rented` `23rd Street 11` `size=I1` `bays=2`; `warehouse.fitted` `design=Industrial` `pallets=42`. No `needs.held`. No `staff.held`. **Stop at: warehouse_fitted.** **2026-12-22 warehouse soak:** `soak.judge status=pass reason=sales day=19 sales=11041.8 version=1.25.6`. Walk `soak.walk status=pass reason=warehouse_rented day=19 sales=11041.8 version=1.25.6`. Wall `n=51 mean=12.80 max=15.61`. Load `Jeri Lacy` → `cp_03_hq_office`; `warehouse.rented` `23rd Street 11` `size=I1` `bays=2`; `perf.roll day=19 top=Roll.SpendDump topMs=542.34`. No `needs.held`. No `staff.held`. **Stop at: warehouse_rented.** **2026-12-22 tick soak:** `soak.judge status=pass reason=sales day=2 sales=3684.4 version=1.25.5.1`. Walk `soak.walk status=pass reason=office_profitable day=17 sales=3684.4 version=1.25.5.1`. Wall `n=28 mean=12.30 max=15.96`. Starter `3rd Street 41`; Law Firm `2nd Avenue 16` day 17; day 17 `topMaxMs=2217.08`; peak tick day 23 `2467.46`. No `needs.held`. No `staff.held`. Prior **1.25.5** fail: `alarm_tick` `topMaxMs=2870.57`. **2026-12-21 checkpoint soak:** `soak.judge status=pass reason=sales day=2 sales=2366.8 version=1.25.5`. Walk `soak.walk status=pass reason=office_profitable day=14 sales=2366.8 version=1.25.5`. Wall `n=31 mean=12.80 max=15.92`. Starter `3rd Street 54`; Store #2 `7th Street 3` day 5; Store #3 `10th Avenue 10` day 9; `cp_01` day 5; `cp_02` day 11; Law Firm `Broadway Street 12` day 14; `cp_03` day 19. No `cp_04`–`cp_06`. No `needs.held`. No `staff.held`. **2026-12-20 regress:** `soak.regress status=pass reason=regress day=29 sales=3680.6 version=1.25.2.2`. Walk `soak.walk status=pass reason=office_profitable day=16 sales=3680.6 version=1.25.2.2`. Wall `n=37 mean=12.16 max=15.38`. Starter `11th Street 24`; Store #2 `10th Avenue 16` day 6; HQ `11th Street 18` day 12; diploma day 13; Law Firm `2nd Avenue 10` day 16; office `g5=true` day 23. No `stall.remedy gate=g3`. No `needs.held`. No `staff.held`. Prior **1.25.2.1** fails: `alarm_g3_stall_early` and `alarm_g5_hold`. Prior **2026-12-19 regress:** `soak.regress status=pass reason=regress day=29 sales=3684.4 version=1.25.1.1`. Walk `soak.walk status=pass reason=hr_insured day=30 sales=3684.4 version=1.25.1.1`. Wall `n=30 mean=11.68 max=12.94`. Starter `3rd Street 41`; Store #2 `21st Street 20` day 6; HQ `2nd Street 40` day 12; Bronze then Silver day 14; day 3 hunger `59.75` after pizza; `headhunter.bound` day 30. No `needs.held`. No `staff.held`. Prior **1.25.1** fail: soda left hunger on the floor. Prior **1.24.3.48.1** regress: `soak.regress status=pass reason=regress day=28 sales=3806.4 version=1.24.3.48.1`. Walk `soak.walk status=pass reason=desk_demand day=17 sales=3806.4 version=1.24.3.48.1`. Wall `n=28 mean=11.70 max=13.09`. Starter `3rd Street 47`; Store #2 `21st Street 20` day 6; HQ `1st Street 76` day 12; `headhunter.hired` day 17; day 17 `desk.met` `ba:itemname_classicphone`; `headhunter.bound` day 30. No `needs.held`. No `staff.held`. Prior **1.24.3.48** fail: office phone attached to the computer, demand repeated. Prior **1.24.3.47.1** regress: `soak.regress status=pass reason=regress day=33 sales=3684.4 version=1.24.3.47.1`. Walk `soak.walk status=pass reason=headhunter day=17 sales=3684.4 version=1.24.3.47.1`. Wall `n=32 mean=11.84 max=13.15`. Starter `3rd Street 54`; Store #2 `9th Avenue 11` day 6; HQ `2nd Street 40` day 12; HR2 day 16; `headhunter.hired` day 17 skill 50; `headhunter.bound` day 30; day 30 `unboundHr=0`; `hq.desk` days 31–34. No `needs.held`. No `staff.held`. Prior **1.24.3.47** fail: `missing_headhunter` day 43 sales `3991.3`. Prior **1.24.3.46** pass sales `2366.8`, wall mean `12.20`. Prior **2026-12-18 regress:** `soak.regress status=pass reason=regress day=11 sales=2366.8 version=1.24.3.46`. Wall `n=11 mean=12.20 max=13.19`. Starter `3rd Street 41`; Store #2 `24th Street 12` day 5; HQ `3rd Street 37` fitted day 10; HR2 day 12. No `needs.held`. No `staff.held`. Prior **1.24.3.45** pass sales `3952.89`, wall mean `11.76`. Prior **2026-12-18** **1.24.3.45** regress: `soak.regress status=pass reason=regress day=15 sales=3952.89 version=1.24.3.45`. Wall `n=15 mean=11.76 max=13.27`. Starter `21st Street 15`; day 3 `marketing.started` before `store.health`; Store #2 `5th Avenue 4` day 6; HQ `11th Street 18` fitted day 12; HR2 day 16. Tick warn peak `1766.81` ms. Prior failed watch: `status=fail reason=marketing_g1_g3 day=3 sales=2366.8`. Prior **1.24.3.44** pass sales `2415.6`, wall mean `11.94`. Prior **1.24.3.43** pass sales `4023.9`, wall mean `11.64`. Prior **1.24.3.42** pass sales `3391.6`, wall mean `11.26`. Prior **1.24.3.41** pass sales `3684.4`, wall mean `12.55`. Prior **1.24.3.40** pass sales `3440.4`, wall mean `11.51`. Prior **1.24.3.39** pass sales `3391.6`, wall mean `11.68`. Prior **1.24.3.38** pass sales `3952.89`, wall mean `11.90`. Prior **1.24.3.37** pass sales `3123.2`, wall mean `11.21`. Prior **1.24.3.36** pass sales `3645.18`, wall mean `11.30`. Prior **1.24.3.35** pass sales `3391.6`, wall mean `11.22`. Prior **1.24.3.34** pass sales `4172.4`, wall mean `11.20`. `hq.fitted` day 9 at `1st Street 60` remains the **1.24.3.34** landmark. Prior fail: `soak.regress status=fail reason=hr2 day=40 sales=3855.2 version=1.24.3.32`. The 95% single-manager gate was legacy; **1.24.3.33** hires the training pair, then searches at 90% combined. Prior: `soak.regress status=fail reason=order_hr_seated_before_hr1 day=10 sales=3538.0 version=1.24.3.31`. Prior: `soak.regress status=fail reason=hq_rented day=22 sales=4172.4 version=1.24.3.30`. Earlier: `soak.regress status=fail reason=ops_assigned day=1 sales=0.0 version=1.24.3.29`. Starter `21st Street 11` logged day-1 `ops.missed reason=nocleaner`. **2026-12-17 judge:** `soak.judge status=pass reason=sales day=2 sales=2659.6 version=1.24.3.29`. Wall `n=5 mean=11.51 max=13.04`. The **1.24.3.41** soak logged no `loan.taken`, so a live `PayOffLoan` proof still waits on a take. HQ expansion landed on **10.5-hq-scale**. A 700-day continue is not re-proven. Graphic designer id is `ba:businesstype_graphicdesigner`.
- **Blockers:** **15.7** still gated. The Day-1 FastTick read of `ceo.log` remains. The day-715 continue on **1.24.3.25** failed `tick_jump` and froze at 9 gyms; this ship is not that re-run. Dirty **4b** stash obsolete — do not pop wholesale. SWAT follow-ups tracked in [TECH_DEBT.md](TECH_DEBT.md). Parked stashes stay parked.

## Run and test

**Document your commands** (examples — replace with yours):

```bash
python -m pytest -q
python -m py_compile script/Export-SaveGameText.py script/Slice-SaveGame.py script/statement_ledger.py script/game_build.py script/Report-Progress.py script/soak_judge.py script/Judge-Soak.py script/soak_walk.py script/Walk-Soak.py script/soak_regress.py script/Regress-Soak.py script/Check-SoakWall.py script/Check-SoakLog.py script/soak_harness.py
dotnet test src/ChaoticCEO.Tests/ChaoticCEO.Tests.csproj -p:GameManaged="C:\Program Files (x86)\Steam\steamapps\common\Big Ambitions\Big Ambitions_Data\Managed"
dotnet build src/ChaoticCEO/ChaoticCEO.csproj -c Release -p:GameManaged="C:\Program Files (x86)\Steam\steamapps\common\Big Ambitions\Big Ambitions_Data\Managed"
```

Run that from the repo root before commit. After a new-game soak (Epic **18** ships and any store-sell claim), start `python script/Regress-Soak.py --expect-version <public-version> --watch` before the game and wait for `soak.regress status=pass reason=regress`. Day-6 `Judge-Soak` sales is a checkpoint. Proxy lines alone (`g3`, `hire.cashier`) are not a PASS — see [TEST_PLAN.md](TEST_PLAN.md) → *Doctrine* and *Hands-off soak*. After Release, `powershell -File script/Archive-Dll.ps1`. `dotnet test` is the Debug compile. The Release command is the production compile and installs `ChaoticCEO.dll` to `%USERPROFILE%\AppData\LocalLow\Hovgaard Games\Big Ambitions\ModsLocal\ChaoticCEO\`. The story gate reuses `doc/gemini/cache/save.bin` and `save-index.sqlite` when both are current for the dropzone `.hsg`. Do not read or scan `save.bin` again while that blob is current. A renamed `.hsg` fails the recorded-name check on its own. Read and scan again only when the `.hsg` is newer than the blob, the file name differs, `script/Slice-SaveGame.py` changes, `script/statement_ledger.py` changes, or this is an epic close. `write_statements` calls `ensure_index`, which returns when the index is current. `build()` deletes the sqlite when the index is stale. `write_statements`, `write_portfolio`, and `write_routes` still load the current blob on each call. Do not add another full read. The save cache under `doc/gemini/cache/` is gitignored. Statement export appends `statements.written` to `doc/gemini/cache/ledger.log`. Portfolio export appends `portfolio.written`. Route export appends `routes.written`. Report export appends `report.written`. Saved-game-to-text appends `savetext.written`.

**Compile counter:** The mod compiles. `dotnet test` and the Release `dotnet build` each count when they compile. The gitignored counter is `build_number.txt` (seed `build_number.txt.example`). The binary informational version is `1.16.2+N`. The public version is `1.16.2`. See `.cursor/rules/testing-gates.mdc` and [TEST_TDD.md](.cursor/skills/TEST_TDD.md).

**Evidence sink:** `doc/gemini/cache/ledger.log`. The mod writes `%LocalAppData%\ChaoticCEO\ceo.log`. The hotkey appends one `csv.written` line and writes `%LocalAppData%\ChaoticCEO\statements.csv`, then appends one `routes.written` line and writes `routes.csv` and `warehouses.csv`. A day change appends one `day.rolled` line (`version`, `day`) after that dump, then one `supply.forecast` line per gap (`day`, `store`, `warehouse`, `item`, `reason`, `buffer`), one `supply.summary` (`gaps`), `supply.move` lines (`amount`, `dry`) up to ten (a gap with a blank warehouse gets no move), and one `supply.rechecked` line per `noplan` gap. Before the moves it appends `snapshot.taken` and the route rows to `%LocalAppData%\ChaoticCEO\snapshots.log`. An armed connect appends the store to `routes.csv` and logs `dry=false`. The game save is not written. Statement export appends one `statements.written` line. Portfolio export appends one `portfolio.written` line. Route export appends one `routes.written` line. Report export appends one `report.written` line. Saved-game-to-text appends one `savetext.written` line. The first frame of a loaded save appends one `needs.held` line (`version`, `day`, `energy`, `hunger`, `happiness`, `energyOff`, `happinessOff`). A later frame of that save does not append it again. The first hour of each day appends one `staff.held` line (`version`, `day`, `employees`, `raised`, `aged`, `complaints`, `poach`, `sick`). A later hour appends it again only when a complaint, a poach, an age, or a sick call was cleared. After the warehouse Industrial stamp, live `FillSlots` hires a driver, orders the skill-matched truck, assigns the garage slot, and seats the driver, then appends one `slot.filled` line (`version`, `day`, `warehouse`, `slot`, `order`, `assign`, `driver`) and one `driver.seated` line (`warehouse`, `slot`, `driver`, `skill`, `vehicle`, `call`). A later day of that save does not append those lines again. A day change that records connects appends one `store.connected` line per unplanned store item (`version`, `day`, `store`, `warehouse`, `item`, `add`, `drop`). `add` is AddDestination. `drop` is Remove when that hub holds the item, and empty when the store has no contract. A planned store has no line. A contract for an item no warehouse holds has no line. A contract stays when the hub holds less than one day of the item. The connect rewrites `routes.csv` and does not write `warehouses.csv`. A later day of that save does not append those lines again. The game is not called. A day change appends one `plan.created` line (`version`, `day`, `create`) when the save has no pricing plan, and one `plan.assigned` line per open headquarters role (`version`, `day`, `role`, `employee`, `assign`). `create` is AddPlan. `assign` is AssignEmployee. A role that already has a person has no line. When the pricing plan exists and every role has a person it appends one `plan.summary` line (`created=0`, `assigned=0`) and no `plan.created` or `plan.assigned` line. A later day of that save does not append those lines again. The game is not called. Opening the F9 window appends one `panel.opened` line (`version`, `rows`) and one `advice.shown` line per row (`version`, `tone`, `business`, `street`, `number`, `explain`). A later frame while it stays open does not append those lines again. A confirmed close appends one `store.closed` line (`version`, `street`, `number`, `call`). A live save with no matching building appends `store.missed` and does not append `store.closed`. Reload does not append another line. A confirmed logistics redo appends one `logistics.redone` line (`version`, `destination`, `from`, `to`, `family`, `call`). A loaded save with no matching plan appends `logistics.missed` and does not append `logistics.redone`. An unconfirmed redo, a different destination, and a reload do not append another line. A confirmed price appends one `price.applied` line (`version`, `item`, `price`, `call`). A confirmed staff plan appends one `staff.applied` line (`version`, `role`, `kind`, `plan`, `amount`). An unconfirmed apply, a different item or plan, and a reload do not append another line. A confirmed building offer appends one `building.offered` line (`version`, `street`, `number`, `call`). An unconfirmed buy, a close step, another number, and a reload do not append another line. A confirmed layout copy appends one `layout.cloned` line (`version`, `street`, `family`, `blueprint`, `source`, `destination`, `call`). An unconfirmed copy, a different street, a different blueprint, a blank family, and a reload do not append another line. Opening the F9 roadmap appends one `roadmap.shown` line (`version`, `steps`, `street`, `number`, `gain`, `move`). A later frame while the window stays open does not append it again. Closing the window does not append it. A day change appends one `audit.summary` (`unconnected`, `emptySlots`, `dry`, `mixed`, `unstaffed`, `missingPlans`, `cashBelowReserve`, `pinMismatch`, `healed`) and one `audit.healed` line per heal (`action`, `store`, `warehouse`, `item`, `call`, `dry`) up to ten. A connect heal calls the logistics destination on the loaded save. A dry run logs `dry=true` and does not call it. F10 appends `autopilot.paused reason=f10` and later days do not heal. Three failed heals append `autopilot.paused reason=failures`. A build pin mismatch appends `autopilot.halted reason=pin` and does not heal. Before the heals it appends `snapshot.taken` to `snapshots.log`. Opening F9 appends one `controls.shown` line (autopilot, dry run, Execute all). A later frame with the same row does not append it again. The autopilot toggle sets `Autopilot.Enabled`, and the next bar line follows. F10 clears that flag from anywhere. Execute all appends `controls.pressed action=execute-all story=7.12` and does not call the game. Execute on a step appends `controls.pressed action=execute`. A day change appends one `telemetry.written` line (`day`, `rows`, `autopilot`, `dry`, `actions`) and upserts one row in `%LocalAppData%\ChaoticCEO\telemetry.csv`. A second write of that day updates the row and does not append another line. `python script/Report-Progress.py` writes `progress.md` in that folder and appends one `progress.written` line (`days`, `latest`, `profit`) to `ceo.log`. The first city frame of a save that has not rented appends one `building.rented` line (`day`, `street`, `number`, `call`) and calls `Buildings.BuildingCommands.Command_RentBuilding`. A save that already rents appends one `building.skipped reason=rented` and does not rent. A failed call appends `building.missed` and does not try again that save. After that rent, the first city frame of a save with no named business appends one `layout.loaded` line (`day`, `street`, `number`, `type`, `layout`, `open`, `call`) and calls `BusinessLayoutSets.BusinessLayoutSetHelper.LoadBusinessLayoutSet`. Hours are 8 to 16. A later frame does not append it again. A save that already has a named business appends `layout.skipped reason=open` and does not append `layout.loaded`. A failed load appends `layout.missed` and does not try again that save. After that layout, the first city frame appends one `ops.assigned` line (`day`, `street`, `number`, `cleaner`, `guard`, `uniforms`, `cleanerCall`, `guardCall`, `uniformsCall`), then one `ops.cleaner` line as soon as the cleaner is placed (`employee`, `name`, `station`, `shift`, `person`, `type`, `placed`), then about 300 frames later one `ops.verified` line (`cleaner`, `shift`, `person`, `type`, `uniform`, `kept`). `cleanerCall` is `CleaningStationController.AssignEmployee`. `guardCall` is `Controllers.SecurityGuardLockerController.AssignEmployee`. `uniformsCall` is `BuildingRegistration.uniformsBySkill`: the first saved preset (a new game has the gift-shop default) is written for the cleaning skill and the business skills, then `onUniformChanged` dresses the cleaner. A store with dirt spots names Cleaner. Theft above 1% of sales names Guard. A uniform demand the store can meet sets `uniforms=true`. The starter opening names all three. A later frame does not append it again. A save that skipped the layout appends `ops.skipped reason=open` and does not append `ops.assigned`. A failed assign appends `ops.missed` and does not try again that save. After that ops line, the first city frame appends one `capacity.matched` line (`day`, `street`, `number`, `call`) and calls `Helpers.BusinessHelper.UpdateCustomerCapacity` so customer capacity matches the layout fixtures. A later frame does not append it again. A save that already logged that street and number does not append another line. Opt-in **F7** in the city writes `%LocalAppData%\ChaoticCEO\runtime-data.json` (business types, building types, neighborhoods from the live game) and appends one `runtime.dumped` line (`version`, `businessTypes`, `buildingTypes`, `neighborhoods`, `path`). It never runs on `mod.loaded` or `day.rolled`. Debugger-only Trace is not evidence.

**Long run:** A batch or soak is not the regression suite. Run `script/Judge-Soak.py` for store outcome. Extract any new fail pattern into `tests/test_soak_judge.py` (or a C# Tier 1) before the next long run (`testing.mdc` → *Long run*).

## Conventions

- Prefer pure functions for business logic where possible.
- **Docs:** Use the **techwriter** skill when editing README, AGENT_HANDOFF, or internal docs.
- **Tests:** Black-box; run your project test command after logic or test changes; keep the suite green (see .cursor/skills/tester/SKILL.md). Prefer writing a failing test before new production code (TDD) where applicable.

---

## Git workflow (how work lands on `main`)

Document **your** team rules here and keep them in sync with what you run locally.

1. **Integration branch:** Usually **`main`**. All shipped product state (PM_PLAN, roadmap checkboxes) should reflect what is merged here.
2. **Feature branches:** One story per branch, `feature/<story-id>-short-topic`. Follow [.cursor/skills/github-feature-workflow/SKILL.md](.cursor/skills/github-feature-workflow/SKILL.md) and [.cursor/rules/wrap-on-command.mdc](.cursor/rules/wrap-on-command.mdc). Push the feature branch after the gate. Merge to `main` only after **CMPH** permission ([.cursor/rules/no-auto-merge-main.mdc](.cursor/rules/no-auto-merge-main.mdc)). **UCPH** does not merge.
3. **Before push / merge-ready:** Run your **full gate** (document it in the **Run and test** section above — e.g. tests + build + integration/E2E). CI should run the headless suite. A build that needs a local device or private binary stays local.
4. **After push — verify CI:** Agents do not get GitHub failure emails. When Actions exist, run `gh run watch --repo OWNER/REPO` (or `gh run list` + `gh run view --log-failed`) before declaring work done on `main`. See [.cursor/skills/github-feature-workflow/SKILL.md](.cursor/skills/github-feature-workflow/SKILL.md).
5. **Pull requests:** **Optional**. Do not invent a PR step.
6. **After merge:** **CMPH** keeps the feature branch. Never delete a branch unless the user explicitly says “delete”. Record the land sha in [doc/PROJECT_STATUS.md](doc/PROJECT_STATUS.md). See [doc/git/Feature_Branch_Archaeology.md](doc/git/Feature_Branch_Archaeology.md).

---

## Handoff protocol

On **UCPH**, **CMPH**, or **SWAT**, follow [handoff-v2.mdc](.cursor/rules/handoff-v2.mdc). Chat is three lines naming the note. The note is the only copy of the session delta.

Sync **On**, version, **Next**, and **Blockers** into *Current state* above. Update **PM_PLAN.md** and **[doc/PROJECT_STATUS.md](doc/PROJECT_STATUS.md)** when shipped scope changed. **SWAT** gates stay in [handoff-checklist.mdc](.cursor/rules/handoff-checklist.mdc). Do not run that swarm on UCPH or CMPH.

## Epic close (SWAT)

Do not close an epic because it looks done. Run [.cursor/rules/epic-close.mdc](.cursor/rules/epic-close.mdc) only when they typed **SWAT**, or this **CMPH** is the epic’s last in-scope story. See [.cursor/skills/pm-governance/SKILL.md](.cursor/skills/pm-governance/SKILL.md).

Anything the team must see on GitHub belongs in **PROJECT_STATUS**, **PM_PLAN**, **README**, or the **PR** — not only gitignored handoff files.
