---
name: gemini-handoff
description: Manage transient doc/gemini/ external-LLM upload packs, mandatory clean wipes, verbatim chat export ("gemini this"), repo-to-text, saved-game-to-text, and save map lookups.
---

# Gemini Handoff Folder (`doc/gemini/`)

`doc/gemini/` is a transient scratch drop (not canonical). Keep `README.md` tracked and `dropzone/` (plus `.gitkeep`) preserved.

## Hard Trigger: `gemini this`
Execute immediately in the same turn without asking:
1. **Mandatory clean wipe first:**
   - **Never use `Glob`** to inspect `doc/gemini/` or `doc/gemini/dropzone/` (`Glob` hides gitignored files). Always list with `Get-ChildItem` or `ls -la`.
   - Delete every file at `doc/gemini/` root except `README.md` (keep `dropzone/` and `cache/` folders).
   - Delete every file inside `doc/gemini/dropzone/` except `.gitkeep` (and any `.hsg` only when running *Saved-game-to-text*). Never delete the `dropzone/` folder itself.
2. **Export verbatim chat** (when `script/Export-ChatTranscript.py` exists):
   - Resolve the current chat `.jsonl` under the project's `agent-transcripts` folder (stop and report if not found; never fabricate).
   - Create `doc/gemini/CONTEXT.md` first if needed, then run:
     `python script/Export-ChatTranscript.py --src "<transcript.jsonl>" --out doc/gemini/CHAT-verbatim.md --append-context doc/gemini/CONTEXT.md`
   - Must write `CHAT-verbatim.md` and append verbatim chat under `## Verbatim chat (auto-appended by gemini this)` at the end of `CONTEXT.md`. Forbidden: summarizing instead of exporting, skipping `CONTEXT.md`, or telling the user to upload before wiping + exporting.
3. **Assemble the requested pack** (below). If a wipe+reload ran after export, re-run export+append so `CONTEXT.md` ends with this chat.
4. **Verify clean state** via `Get-ChildItem` before replying (exact intended upload files + tracked `README.md`; clean `dropzone/`).

## Pack Modes (Pick One, Do Not Mix; Upload Limit = 10 Flat Root Files)
- **Conceptual** (design/policy, no source needed): Wipe clean → write `CONTEXT.md` (question, locks, reply shape) → upload `README.md` + `CONTEXT.md` only.
- **Troubleshooting (default):** Wipe clean → copy source + locking tests flat to `doc/gemini/` by base filename (prefix collisions) → fill all **10 code files** (do not spend slots on `README.md`, `CONTEXT.md`, or `Gemini_Snapshot.txt`; add short header comment on file 1 if needed). Upload only the 10 code files.
- **More than 10 files:** Group related files into logical clusters ("sides": caller, policy, lock tests) until root = 10 files. Each combined file (`Policy.md`, `LockTests.md`, not `CONTEXT.md`) starts with brief side context (live paths, decisions, invariants) followed by filename-headed source blocks.
- **Repo-to-text** ("repo to text", "full dump", "snapshot", "upload the repo"): Run `script/Export-GeminiSnapshot.ps1` → wipe clean → copy `Gemini_Snapshot.txt` (1 file) + write `CONTEXT.md` (review ask) → do not copy individual source files.
- **Saved-game-to-text** ("saved game to text" / "save game to text"): Run `python script/Export-SaveGameText.py` (reads `.hsg` in `dropzone/`, writes `doc/gemini/empire_summary.md`). Leave `.hsg` in `dropzone/`; do not start an upload pack unless asked.
- **Save map:** Run `python script/Slice-SaveGame.py` once, read `doc/gemini/cache/MAP.md` and TSVs under `by-region/` or `by-topic/` (lookup via `--name Money` or `--region financials`; do not re-gunzip `.hsg`).

## After Folding a Reply
Fold accepted results into canonical code/docs, then clear all files inside `doc/gemini/dropzone/` except `.gitkeep` (keep the folder).
