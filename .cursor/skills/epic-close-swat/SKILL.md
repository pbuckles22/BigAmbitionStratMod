---
name: epic-close-swat
description: Epic close SWAT review swarm, quality gates, status close, and GitHub Release workflow. Use ONLY when the user types SWAT or on the epic's final-story CMPH.
---

# Epic Close — SWAT Protocol

Run **only** when both are true: (1) SWAT work is the job this turn, AND (2) permission was granted this conversation via explicit **SWAT** or a **CMPH** for the epic's last in-scope story. A mid-epic CMPH is never SWAT permission.

## 1. Quality Gates (`handoff-checklist.mdc` → *SWAT / epic close only*)
Do not treat epic close as docs-only and skip review, debt, or tests:
1. Code review (`code-reviewer`)
2. Dead code (`dead-code-remover`, when available) on the epic's new surface
3. Tech debt evaluation (`tech-debt-evaluator`) → update `TECH_DEBT.md` as needed
4. Tests / coverage (merge-ready command from `AGENT_HANDOFF.md` / `TEST_PLAN.md`)
5. Project readiness (optional / N/A)
6. Security review (`security-reviewer`) only if the epic touched credentials, logging, networking, or files
7. Tier 2 when the epic's behavior requires it

## 2. Status Close & Release
Follow `.cursor/skills/pm-governance/SKILL.md` → *Epic close*:
- Mark epic complete in `PM_PLAN.md`, sync `doc/PROJECT_STATUS.md` and `AGENT_HANDOFF.md` → *Current state*, write close note, commit and push the **feature branch**.
- Merge to `main` only with CMPH permission (`ship-workflow.mdc`).
- **After merge to `main`:** If `RELEASE.md` says this product cuts epic releases, cut and tag a **GitHub Release** for the public version without waiting to be asked (do not upload to a store until product docs say distributable; see `doc/VERSIONING.md`).

## 3. Do Not Auto-Do on Close
- Do not start the next epic unless asked or `Next` directs it.
- Do not retire prototypes/deferred debt unless asked or `Next` directs it.
- Do not re-open explicitly cut features.
