# Gemini notebook context

Operator guidance for Gemini notebooks and chat lanes. Not an agent rule. Live repo source wins.

## Why notebooks truncate sooner

A notebook such as **Big Ambitions Modding** can accumulate old chat threads, unrelated snapshots, YouTube transcripts, and superseded plans. Inside that notebook, Gemini shares one context window across:

1. Retrieved chunks from those notebook sources
2. The current chat history
3. The files and screenshots uploaded in the current prompt

Large uploads hit the ceiling faster there than in a clean standalone chat.

## Two-lane setup

1. **Fresh standalone chat, no notebook attached, for day-to-day debugging and branch reviews**
   - The Git repo is the source of truth. Old story chats are not required to debug the current story.
   - Start a new chat per story or bug.
   - Attach a lean pack: `CONTEXT.md` + `00_BRANCH_DELTA.diff` + the relevant `.cs` / test files + screenshots.
   - Stay inside the upload budget in `.cursor/rules/gemini-handoff.mdc` (`<= 10` files, each `<= 250 KB`, combined text `<= 1,000 KB`).
   - Close the thread when the story lands.

2. **One clean living-canon notebook for strategy, architecture, roadmap planning, and podcasts**
   - Remove or leave behind: old chat threads, unrelated project snapshots, raw transcripts no longer needed.
   - Keep a short refreshed set of current canon, for example `PM_PLAN.md`, `doc/PROJECT_STATUS.md`, `doc/requirements/START_TO_WIN.md`, strategy docs, `doc/requirements/game-api.md`, and the latest production-code chunks.
   - Replace the previous production-code upload when refreshing. Do not stack duplicate snapshots.

## Rule of thumb

- **Fixing a bug / reviewing a branch (`gemini this`):** fresh standalone chat + troubleshooting pack within the upload budget.
- **Big-picture planning / rival strategy / podcasting:** clean notebook with only current canonical docs.
- **Never stack old snapshots** in a notebook.
