---
name: debug-triage
description: Keep debugging token-efficient via explore subagent delegation, bounded log reads, and Diagnose-vs-Fix split. Use when investigating bugs, reading .decompiled/, or when a debug thread grows large.
---

# Debug Triage & Split Protocol

Keep the main coding thread clean so multi-step edits and test runs do not pay 170K+ token re-read costs.

## 1. Delegate Codebase & `.decompiled/` Discovery
- Whenever locating a bug requires searching `.decompiled/` or reading more than 3 unfamiliar files, launch the `explore` subagent (use a first-party model if specifying one, e.g., `grok-4.7-medium` or `composer-2.5`—never third-party unless explicitly requested).
- Instruct the subagent to return a concise findings brief only: exact file paths, line numbers, relevant symbols, and suspected root cause.

## 2. Bound Tool & Shell Output
- Use targeted `Read` line ranges (`offset`/`limit`) instead of dumping whole large files.
- Filter test and log commands (`dotnet test --filter ... --verbosity quiet`, `pytest -q -k ...`, targeted `rg` on `ceo.log`) so shell outputs stay under ~100 lines.
- Use `/side` or `/btw` for side questions unrelated to the active fix.

## 3. Split "Diagnose" from "Fix" at ~55% Context
If diagnosis took heavy exploration or the thread is past ~55% context fill before implementation starts:
1. Write `.cursor/tmp/debug-brief.md` (gitignored scratch; create `.cursor/tmp/` if needed) with:
   - **Symptom & Evidence** (exact log line / failing test)
   - **Root Cause** (file, symbol, line numbers)
   - **Fix Plan** (files to touch, Tier 1 + integration chain tests to add)
   - **Verification Command**
2. Tell the user in 2 plain-English lines that diagnosis is captured in `.cursor/tmp/debug-brief.md` and recommend starting a fresh chat pointing to that brief for the Fast Loop fix & ship.
