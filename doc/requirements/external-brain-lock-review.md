# External brain lock review

**Status:** Human lock 2026-12-30: **Lock C with the async Link-writer refinement.** Docs PASS 2026-12-30. Canon lives in strategy **00 / 06 / 07** on **21.0.2**. This file is the scratch record. `ChaoticCEO.csproj` stays unchanged on this docs story.

**Date:** 2026-12-30  
**Tip:** public **1.25.42** on `main`  
**Stop at:** 0 days. No soak. No version bump.

This note records the scratch result, the Bitdefender write finding, and the Option C lock with the async Link-writer refinement. Prior inspection: [external-brain-audit.md](external-brain-audit.md).

**Caveats kept with the lock**

- Architecture lock only. Not a speed proof. Post-split day time, `modMs`, and the 13.0 s / 2677.52 ms gate stay unmeasured.
- Authenticated HTTP ships on a later runtime story. The scratch did not test tokens.
- Link cleanups (`Beds()`, `CachedRegisters()`, ClockOnly, PerfProbe flush) stay on later runtime stories.
- **10.6e.6** stays parked.

---

## 1. Scratch result

Throwaway mod `ModsLocal\ChaoticCEOScratch\` on Build **3682**. `ModsLocal\ChaoticCEO\` stayed untouched (`SHA256 2ED7E7AF…B71843`). Scratch folder deleted after the run.

| Gate | Result | Measured |
| --- | --- | --- |
| **1. Layout & multi-DLL load** | **PASS** | `rootDlls=1`, `coreDep=True`, `scratch.core token=scratch-core-ok`. Loader ignored `Brain\*.dll`. |
| **2. `Process.Start` & cold start** | **PASS** | No console window. No UAC/firewall prompt. Framework-dependent: `startMs=121`, Brain `ms=183`, Link `waitMs=535`. Single-file (~67.5 MB): `startMs=2522`, Brain `ms=191`, Link `waitMs=2939`. |
| **3. Job Object `KILL_ON_JOB_CLOSE`** | **PASS** | Job assigned. After End Task of Big Ambitions, live `ScratchBrain` PID **189948** was gone. |
| **4. `HttpListener` + clean unload** | **PASS** | `/health` returned `scratch-link-ok`. Clean quit: `scratch.brain exited code=0`, `scratch.unload done ms=132`. Game exited. |
| **5. Cleanup** | **PASS** | `ModsLocal\` back to `ChaoticCEO` + `Chauffeur`. Scratch folders deleted. |

The dropzone rule was: all 5 gates PASS → lock **C**; `Process.Start` or Job Object fail, or an unacceptable Defender stall → fall back to **A**. Spawn, job object, listener, and unload all passed. The 2522 ms single-file cold start is a packaging choice, not a spawn failure. Framework-dependent start was 121 ms.

---

## 2. Bitdefender write finding

On this PC, Bitdefender let the scratch Brain start, answer HTTP, and write beside `Brain\ScratchBrain.exe`. It blocked writes to `%LocalAppData%` and `%Temp%` (`UnauthorizedAccessException`). Link inside the game could still write the scratch log.

That is a design constraint for **C**, not a reason to fall back to **A**.

**Product rule if C is locked**

- HTTP on loopback is the control plane between Link and Brain.
- Link is the only writer of `%LocalAppData%\ChaoticCEO\ceo.log` and the **07** sidecars.
- Brain does not write AppData, Temp, or `ceo.log`.
- Any Brain disk write stays beside `Brain.exe`.

A this-PC Bitdefender Safe Files allow for `Brain.exe` is optional. It is not required for the lock, and it does not travel with the mod.

---

## 3. Second look: lock C or fall back to A

**Locked: Option C**, with the constraints in section 4 and the async Link-writer refinement. The human said **Lock C with the async Link-writer refinement.**

Why C still wins:

- The original C blockers were spawn, job object, listener unload, one-root-DLL layout, and `Brain\` invisibility. The scratch closed those on this Build **3682** machine.
- **A** can move disk I/O off the Unity frame. It still shares the game process and Boehm GC. The parked **10.6e.6** fight was the monolith day-time wall. C is the shape that can take planner and disk work out of that process.
- Big Copilot already proved loopback `HttpListener` on this game. The scratch repeated bind, `/health`, and a 132 ms unload.

What C does **not** yet prove:

- Day time, `modMs`, or the 13.0 s / 2677.52 ms gate after a split. Those stay unmeasured until a later runtime story.
- Snapshot-builder and command-executor main-thread cost. Clock, survival, and checkpoint stay on Link.
- `scanTop=` / `fastCall=` attribution. Still UNKNOWN.
- Portable packaging for a PC without the .NET 8 runtime. This machine has that runtime. Framework-dependent Brain is the fast path here.

Why not A as the lock:

- A is the right fallback if a later real `Brain.exe` fails to start, or if unload hangs. The scratch did not show that failure.
- Choosing A now would skip the process split after the spawn risk was the reason for the pause.

**Shared-source single DLL** stays the fallback if a later `Dependencies/ChaoticCEO.Core.dll` load fails in the real mod. The scratch loaded `Dependencies\ScratchCore.dll` cleanly.

**Option B** (Python) stays rejected.

---

## 4. Lock constraints if the human chooses C

1. One root DLL: `ChaoticCEO.Link.dll`. `ChaoticCEO.Core.dll` lives in `Dependencies/`, or Core sources compile into Link.
2. `ChaoticCEO.Brain.exe` lives in `Brain/`, outside root and `Dependencies/`.
3. Prefer framework-dependent Brain on this machine. Do not ship the 67.5 MB single-file build as the default; its cold `Process.Start` was 2522 ms.
4. Link is the sole writer of `%LocalAppData%\ChaoticCEO\`. Steady-state flushes move onto a background writer thread inside Link (`IsBackground = true`, `ConcurrentQueue`, bounded drain on unload). Brain owns telemetry, analytics, and DREAM compute in memory and uses HTTP only. Brain does not write `%LocalAppData%` or `%Temp%`. Optional Brain diagnostics stay beside `Brain.exe`.
5. Copy Big Copilot marshal, loopback allowlists, and bounded unload. Do not copy `/save`. Do not use ports 8322–8325.
6. `OnUnloadAsync` stays bounded: listener `Join(1000)` and Brain shutdown `<= 1000 ms`.
7. First runtime work after the canon lock is packaging and a shadow Brain, with zero gameplay change. **10.6e.6** stays parked.
8. Fall back to **A** only if a later live Brain fails spawn, job-object kill, or clean unload.

---

## 5. Next decision

The human locked **C** with the async Link-writer refinement. **21.0.2** amends **00 / 06 / 07**. Next runtime story is **21.0.3** packaging and a shadow Brain, public **1.26.1** when it ships. Authenticated HTTP and Link cleanups stay later. **10.6e.6** stays parked.
