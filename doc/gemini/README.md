# Gemini drop

Transient pack for an external LLM. **Not canonical.** Live source wins.

Tracked: this README only. Pack files, `dropzone/` contents, and snapshot chunks are gitignored.

Rules: [.cursor/rules/gemini-handoff.mdc](../../.cursor/rules/gemini-handoff.mdc). Notebook lanes: [.cursor/skills/gemini-handoff/NOTEBOOK.md](../../.cursor/skills/gemini-handoff/NOTEBOOK.md).

**gemini this:** agents must run `script/Export-ChatTranscript.py` with `--append-context doc/gemini/CONTEXT.md` so the verbatim chat is at the **end** of `CONTEXT.md`. No skip.

Repo dump: `script/Export-GeminiSnapshot.ps1` writes **4** files into this folder, each `<= 250 KB`. On a feature branch those are `00_BRANCH_DELTA.diff`, `00_INDEX_AND_STATUS.txt`, `01_PROD_CODE.txt`, and `02_SCRIPTS_AND_DOCS.txt`. On `main`, or for **do only main**, pass `-OnlyMain`.

Save dump: `python script/Export-SaveGameText.py` when they say **saved game to text**. It runs the ledger through the report for the `.hsg` in `dropzone/`. Output is gitignored `empire_summary.md` in this folder. The file names the bottom business.
