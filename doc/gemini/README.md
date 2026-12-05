# Gemini drop

Transient pack for an external LLM. **Not canonical.** Live source wins.

Tracked: this README only. Pack files, `dropzone/` contents, and `Gemini_Snapshot.txt` are gitignored.

Rules: [.cursor/rules/gemini-handoff.mdc](../../.cursor/rules/gemini-handoff.mdc).

**gemini this:** agents must run `script/Export-ChatTranscript.py` with `--append-context doc/gemini/CONTEXT.md` so the verbatim chat is at the **end** of `CONTEXT.md`. No skip.

Full-repo dump: `script/Export-GeminiSnapshot.ps1` (output is gitignored at the repo root).

Save dump: `python script/Export-SaveGameText.py` when they say **saved game to text**. It runs the ledger through the report for the `.hsg` in `dropzone/`. Output is gitignored `empire_summary.md` in this folder. The file names the bottom business.
