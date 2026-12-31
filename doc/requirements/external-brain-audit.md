# External Brain local audit

**Status:** Docs-only findings. Historical inspection. **21.0.2** locks Option C in strategy **00 / 06 / 07**. This file does not restate that lock.

**Date:** 2026-12-30  
**Branch:** `feature/docs-external-brain-audit`  
**Tip audited:** public **1.25.42** on `main` (`f0579a6`)  
**Game pin:** Build **3682**  
**Stop at:** 0 days. No soak. No version bump.

This report records a local inspection. It did **not** amend strategy at audit time. **21.0.2** later locked Option C in [strategy/00_northstar.md](strategy/00_northstar.md), [strategy/06_soak_milestones_and_copilot.md](strategy/06_soak_milestones_and_copilot.md), and [strategy/07_analytics_and_monitoring.md](strategy/07_analytics_and_monitoring.md). Scratch results and the lock live in [external-brain-lock-review.md](external-brain-lock-review.md). `ChaoticCEO.csproj` stays unchanged on **21.0.2**.

---

## 1. Park note

**10.6e.6** is parked, not shipped. The monolithic 13.0 s / 2677.52 ms day-200 proof is sunset for this overhaul path.

| Item | Fact |
| --- | --- |
| Dirty WIP | Stashed as `park 10.6e.6 long-run-proof WIP` (`stash@{0}`), including untracked `tests/test_perf_endurance.py` |
| Branch kept | `feature/10.6e.6-long-run-proof` |
| Returned to | `main` at **1.25.42**, then this docs branch |
| Installed DLL | Left alone. Live `%LocalAppData%\ChaoticCEO\ceo.log` still opens `mod.loaded version=1.25.43 build=3682` from the earlier dirty install |

Do not pop that stash onto this audit branch. Do not treat **1.25.43** as a landed tip.

---

## 2. `scanTop=` / `fastCall=` verdict

**UNKNOWN.**

Live `ceo.log` is the failed **1.25.43** run. Every `perf.summary` line ends at `call3Ms=`. Days 69–81 keep `scanN=4` and `scanMs` near 920–1267 ms. None of those lines carry `scanTop=`, `scan2=`, `fastCall=`, or `fast2=`.

The same grep across `%LocalAppData%\ChaoticCEO\games\*\ceo.log` found no archive with those fields.

Public **1.25.42** `PerfProbe` does not emit them. The parked **10.6e.6** stash does (`scanTop=` and `fastCall=` in `PerfProbe.FlushDaySummary`), and that WIP was never soaked.

Do **not** name `BedController` as 100% of the four daily scans. The current DLL still has four scene-scan sites (section 3). Which of those four accounts for `scanN=4` stays unmeasured.

Quoted live lines (no attribution fields):

```
perf.summary day=69 ... scanMs=1039.28 scanN=4 modMs=4391.28 ... call3=RunAutopilot call3Ms=229.22
perf.summary day=70 ... scanMs=1266.71 scanN=4 modMs=3579.64 ... call3=Telemetry call3Ms=218.31
perf.summary day=81 ... scanMs=1002.85 scanN=4 modMs=2560.76 ... call3=TryCover call3Ms=204.6
```

---

## 3. 59-bridge inventory

Count: **59** files matching `src/ChaoticCEO/*Bridge.cs`. None live outside that folder.

### Scene scans

Only four bridges call `FindObjectOfType` / `FindObjectsOfType`:

| File | Call | Cache |
| --- | --- | --- |
| `TimeAdvanceBridge.cs` | `FindObjectOfType<GameSpeedController>` in `Clock()` line 582 | None. Binds once via `_clockBound` / `_clock` |
| `TimeAdvanceBridge.cs` | `FindObjectsOfType<BedController>` in `Beds()` line 656 | `SceneCache.HoldFind` + `Remember`. **Skips `NeedSceneFind`** |
| `CashierBridge.cs` | `FindObjectsOfType<CashRegisterController>` in `CachedRegisters()` line 425 | `HoldFind` + `Remember`. **Skips `NeedSceneFind`** |
| `StoreOpsBridge.cs` | generic `FindObjectsOfType<T>` in `CachedFind<T>()` line 693 | `HoldFind` + `Remember`. Inside-only reads also call `NeedSceneFind` at lines 269, 393, 588 |
| `IntroBridge.cs` | four `FindObjectOfType` calls (customizer, transition, new-game panel, story panel) | No `SceneCache`. Intro skip flags only |

`SceneCache.NeedSceneFind(playerInside)` is the inside-building gate. `HoldFind` only keeps a **populated** find while the scene key is unchanged. An empty bed or register find outside a building therefore rescans. That is a current-DLL fact. This story does not fix it.

`NeedSceneFind` appears in the 59 bridges only in `StoreOpsBridge.cs`.

No `*Bridge.cs` file starts `Task`, `Thread`, `async`, `HttpListener`, `Process.Start`, or `CreateJobObject`.

### Disk I/O

Direct `File.` / `Directory.` in a bridge file:

- `AgencyHireBridge.cs` `File.Exists`
- `CapacityBridge.cs` `File.Exists`
- `CloseBridge.cs`, `RedoBridge.cs`, `RemoteShelfBridge.cs`, `RestockBridge.cs`, `RetailSecurityBridge.cs`, `StockTraceBridge.cs`, `WholesalerBridge.cs` `Directory.CreateDirectory`

`RuntimeDataBridge.Dump` calls `RuntimeDataDump.Write`, which does `File.WriteAllText`.

Most mutators also write evidence through helper `Record` methods that call `LoadLog`. Twelve bridges call `LoadLog` directly. `StreamWriter` / `StreamReader` are not in the 59 files; `LoadLog` owns those.

A thin Unity Link would still own these writes until a later Brain owns `ceo.log`. Strategy **07** still requires `ceo.log` as the only prose/soak sink.

### Reflection

Private-member reflection lives in:

- `TimeAdvanceBridge.cs` (`_timeDistance`, `_disableCancel`, `currentGameSpeed`)
- `CashierBridge.cs` (`SetEmployeeType`, `employeeType`, `RetiredEmployees`)
- `StoreOpsBridge.cs` (`employeeType`, employee fields)
- `IntroBridge.cs` (`SelectOption`, `StartGame`, `durationBetween`)
- `StaffHoldBridge.cs` (`poachDeadlineDays`)
- `StorageShelfBridge.cs` (`MovingServiceHelper.TryGetColliderSizeAndCenter`)

`CourseBridge.cs` uses `Enum.Parse`. No Harmony / `AccessTools` in the 59 files.

### Main-thread rule

Every one of the 59 bridges still needs a thin Unity Link on the main thread. They touch live `SaveGameManager` state, Unity scene objects, or game helpers that are not thread-safe. Catalog-only readers (`BusinessTypeBridge`, `ItemTypeBridge`, `MarketPriceBridge`, `SupplySpikeBridge`) still call live game helpers.

Clock / survival reflexes that must stay local: `TimeAdvanceBridge`, `PaidSurvivalBridge`, `IntroBridge`. Save barrier: `CheckpointBridge` (`JoinSaveGameThreads` + `Save`).

### Full table

Class is the dominant role. **Link** means a thin Unity link must still own the call on the main thread.

| # | File | Class | Scan | Disk | Reflect | Mutates live state | Link |
| ---: | --- | --- | --- | --- | --- | --- | --- |
| 1 | `AgencyHireBridge.cs` | mutate | no | `File.Exists` + log read | no | hire / roster | yes |
| 2 | `BankLoanBridge.cs` | mixed | no | no | no | loans / cash | yes |
| 3 | `BillBridge.cs` | mutate | no | no | no | retail prices | yes |
| 4 | `BusinessTypeBridge.cs` | read | no | no | no | no | yes |
| 5 | `CapacityBridge.cs` | mixed | no | `File.Exists` + log read | no | customer capacity | yes |
| 6 | `CapitalQueueBridge.cs` | read | no | via `NoteOnce` | no | no | yes |
| 7 | `CashierBridge.cs` | mixed | registers | via cashier record | yes | cashier hire / schedule | yes |
| 8 | `CheckpointBridge.cs` | mutate | no | cfg / `.hsg` / `Save` | no | save + pause | yes |
| 9 | `CloseBridge.cs` | mutate | no | dir + log | no | shutdown | yes |
| 10 | `ConnectBridge.cs` | mutate | no | log | no | logistics plans | yes |
| 11 | `CourseBridge.cs` | mixed | no | no | `Enum.Parse` | complete course | yes |
| 12 | `CourseRunBridge.cs` | mutate | no | via record | no | tuition / course | yes |
| 13 | `DeliveryPadBridge.cs` | mixed | no | pad file copy | no | place / destroy pad | yes |
| 14 | `DemandBridge.cs` | mixed | no | `modData` | no | save `modData` | yes |
| 15 | `DeskDemandBridge.cs` | mutate | no | via record | no | desks / pay | yes |
| 16 | `EdgeDiffBridge.cs` | read | no | log flush | no | no | yes |
| 17 | `FacilityDemandBridge.cs` | mutate | no | via record | no | place facilities | yes |
| 18 | `FactoryFitBridge.cs` | mixed | no | via record | no | factory stamp / raw | yes |
| 19 | `FactoryStaffBridge.cs` | mutate | no | via record | no | factory hours | yes |
| 20 | `FlagshipCashierBridge.cs` | mutate | no | via record | no | flagship registers | yes |
| 21 | `FlagshipOpenBridge.cs` | mutate | no | via record | no | flagship open / staff | yes |
| 22 | `HeadcountBridge.cs` | mixed | no | log | no | remove extras | yes |
| 23 | `HeadhunterStaffBridge.cs` | mutate | no | via record | no | HQ headhunter | yes |
| 24 | `HomeRentBridge.cs` | mutate | no | via record | no | rent / cash | yes |
| 25 | `HrPlanWriteBridge.cs` | mutate | no | via record | no | HR plans | yes |
| 26 | `HrStaffBridge.cs` | mutate | no | via record | no | seat HR | yes |
| 27 | `InsuranceBridge.cs` | mixed | no | via record | no | insurance offers | yes |
| 28 | `IntroBridge.cs` | clock/survival | intro UI | log read/write | yes | start / skip intro | yes |
| 29 | `ItemTypeBridge.cs` | read | no | no | no | no | yes |
| 30 | `LogisticsStaffBridge.cs` | mutate | no | via record | no | HQ logistics | yes |
| 31 | `MarketingBridge.cs` | mixed | no | via record | no | campaigns | yes |
| 32 | `MarketPriceBridge.cs` | read | no | no | no | no | yes |
| 33 | `PaidSurvivalBridge.cs` | clock/survival | no | via record | no | sleep / eat / happy | yes |
| 34 | `PricingStaffBridge.cs` | mutate | no | via record | no | pricing manager bind | yes |
| 35 | `PurchasingStaffBridge.cs` | mutate | no | via record | no | importer bind | yes |
| 36 | `RedoBridge.cs` | mutate | no | dir + log | no | logistics destinations | yes |
| 37 | `RegisterScaleBridge.cs` | mixed | no | via record | no | place register | yes |
| 38 | `RemoteShelfBridge.cs` | mutate | no | dir + log | no | restock cargo | yes |
| 39 | `RentBridge.cs` | mutate | no | no | no | rent building | yes |
| 40 | `RestockBridge.cs` | mixed | no | dir + log | no | import / restock | yes |
| 41 | `RetailFlagshipBridge.cs` | mixed | no | no | no | flagship stamp | yes |
| 42 | `RetailSecurityBridge.cs` | mutate | no | dir + log | no | guards / lockers | yes |
| 43 | `RivalTakeoverBridge.cs` | mixed | no | no | no | buildings-for-sale list | yes |
| 44 | `RuntimeDataBridge.cs` | read | no | `File.WriteAllText` via dump | no | no | yes |
| 45 | `SpendDumpBridge.cs` | read | no | no | no | no | yes |
| 46 | `StaffDemandBridge.cs` | mixed | no | no | no | bonus | yes |
| 47 | `StaffHoldBridge.cs` | mutate | no | via record | yes | satisfaction / poach | yes |
| 48 | `StarterBridge.cs` | mixed | no | via record | no | layout / name | yes |
| 49 | `StockTraceBridge.cs` | read | no | dir + log | no | no | yes |
| 50 | `StorageShelfBridge.cs` | mixed | no | via record | yes | shelves | yes |
| 51 | `StoreOpsBridge.cs` | mixed | generic `T` | via record | yes | cleaner / guard | yes |
| 52 | `StoreWalkBridge.cs` | read | via cashier/ops | via walk append | no | no | yes |
| 53 | `SupplySpikeBridge.cs` | read | no | no | no | no | yes |
| 54 | `TaxBillBridge.cs` | mixed | no | no | no | pay taxes | yes |
| 55 | `TimeAdvanceBridge.cs` | clock/survival + mutate | clock + beds | via record | yes | clock / skip / sleep | yes |
| 56 | `VehicleTierBridge.cs` | mixed | no | via record | no | drivers / trucks | yes |
| 57 | `WarehouseFillBridge.cs` | mixed | no | no | no | order truck | yes |
| 58 | `WarehouseFitBridge.cs` | mixed | no | no | no | warehouse stamp | yes |
| 59 | `WholesalerBridge.cs` | mixed | no | dir + log | no | contracts / displays | yes |

---

## 4. Big Copilot `LinkMod.cs`

Inspected from a temp clone of [PeterHartwieg/big-copilot](https://github.com/PeterHartwieg/big-copilot) at `%TEMP%\big-copilot-audit` (Link **0.9.0**, schema **5**). Not copied into this repo. Strategy **06** still forbids wiring ChaoticCEO to Big Copilot HTTP at runtime.

### Copy

| Pattern | Evidence |
| --- | --- |
| Loopback bind | `LinkHttpServer.Url` is `http://127.0.0.1:<port>/`. Ports **8322–8325** |
| Host allowlist | `IsAllowedHost` accepts only `127.0.0.1:<port>` or `localhost:<port>` |
| Origin allowlist | Browser origins: bigcopilot.com plus loopback. Missing `Origin` (CLI) is served when Host matches |
| Main-thread marshal | HTTP threads never touch Unity. `MainThreadDispatcher.RunOnMainThread` queues work. `Update` runs at most **8** actions or **2 ms** per frame |
| Bounded queues | External capacity 32. Read workers 2. Busy returns 503 + `Retry-After` |
| Unload | `OnUnloadAsync` stops the listener (`Stop`/`Close`, acceptor `Join(1000)`), uninstalls the dispatcher, clears services |
| Token shape | Pairing issues a 32-byte CSPRNG token, stored as SHA-256. Bearer header on later writes |
| Background threads are background | Acceptor and readers use `IsBackground = true` |

Big Copilot Link is live proof that a ModsLocal BAModAPI mod **can** start `HttpListener` on `127.0.0.1` under Build 3682. That is third-party runtime evidence, not a ChaoticCEO scratch.

### Do not copy

| Pattern | Why |
| --- | --- |
| `/save` Odin serialize of `GameInstance` | `SaveService.SerializeToBytes` walks the live save. Documented 45 s poll / large-save stall. ChaoticCEO already reads `SaveGameManager.Current` in-process |
| Background serialize of the live instance | Worker thread calls `SerializeToBytes(instance)` on the live `GameInstance`. Unsafe for a planner that also mutates |
| Browser pairing popup | Human-in-the-loop. Autopilot needs a local managed daemon, not a browser confirm |
| Write endpoints that mutate the city from HTTP | `/write/hire`, `/write/schedule`, and the rest are board-confirmed player tools, not an unattended brain |
| Serving the whole company save on loopback | Any local process can read `/save` |
| Ports 8322–8325 | Those belong to Big Copilot. A ChaoticCEO daemon needs a different loopback range |
| Runtime dependency on Big Copilot | **06** keeps Copilot as an optional offline oracle |

`/facts` is a smaller snapshot beside `/save`. Copy the idea of a stamped facts read. Do not copy `/save` as the facts transport.

---

## 5. BAModAPI verdict

Read from decompiled Build **3682** loader source. Game was not started. No scratch DLL was installed.

### One root DLL — confirmed

`ModDiscoveryRegistry.TryGetRootDllPath` counts `*.dll` in the mod root only (`SearchOption.TopDirectoryOnly`):

- 0 DLLs: `Mod not discovered. No DLL file was found in the mod root folder.`
- more than 1: `Mod not discovered. Multiple DLL files were found in the mod root folder. Expected exactly one mod DLL.`

Local folders are listed only when that count is exactly 1 (`IsModFolder`).

**`Link.dll` + `Core.dll` in the mod root is illegal.** Discovery never loads that folder.

ChaoticCEO today installs one file: `ModsLocal\ChaoticCEO\ChaoticCEO.dll`.

### `Dependencies/` — confirmed

`ModAssemblyLoader.TryLoadDependenciesAsync` loads every `*.dll` under `<mod>/Dependencies/` (recursive) with `Assembly.LoadFrom` **before** the root DLL. Those assemblies are not scanned for `[RegisterModClass]`. Only the single root DLL is the entrypoint.

Live proof of the layout: `ModsLocal\Chauffeur\Chauffeur.dll` plus `ModsLocal\Chauffeur\Dependencies\0Harmony.dll`.

**`Core.dll` belongs in `Dependencies/`, not in the root.** Late `AssemblyResolve` looks beside the requesting assembly, then in each known mod **root**. After a successful `Dependencies/` load, resolve-by-simple-name can return the already loaded `Core`. Putting `Core.dll` only in the root still fails the one-DLL rule.

A failed dependency fails the whole mod.

### Shared-source fallback — safer until a load test

If `Dependencies/Core.dll` fails to load, or Unity/Mono resolve order bites, compile the shared Core `.cs` files into both Link and Brain, or ILRepack, so BAModAPI still sees one root DLL. That fallback does not need a second DLL at all.

### `Process.Start` — UNKNOWN

Decompiled loader has **no** sandbox, permission set, or isolated AppDomain. Mods load into `AppDomain.CurrentDomain`. The game itself calls `Process.GetProcesses()`, not `Process.Start`. Absence of a ban is not proof that a mod may spawn `Brain.exe`.

This audit did **not** run the throwaway scratch. `Process.Start` from a ModsLocal mod stays UNKNOWN.

### `CreateJobObject` / `KILL_ON_JOB_CLOSE` — UNKNOWN

No job-object API appears in decompiled game or mod-loader source. Win32 P/Invoke from a mod is untested here.

### `HttpListener` — source UNKNOWN, third-party proven

Decompiled loader never mentions `HttpListener`. Unload awaits `OnUnloadAsync` with **no timeout**. If unload never returns, quit blocks (`OnApplicationQuitting` waits on unload). Assemblies are not unloaded from the AppDomain.

Big Copilot Link already binds loopback `HttpListener` on this game and stops it in `OnUnloadAsync`. ChaoticCEO has not repeated that test. Treat ChaoticCEO `HttpListener` unload as **likely feasible, locally unproven**.

### Current ChaoticCEO unload

`ChaoticCeoMod.OnUnloadAsync` unhooks `OnUpdate` and releases the panel. There is no listener to stop today.

---

## 6. Recommended architecture (still unlocked)

Do **not** lock Option C, Option A, or a `.csproj` split from this report.

| Option | Audit reading |
| --- | --- |
| **C** — `ChaoticCEO.Link.dll` + Core + `.NET 8 Brain.exe` | Still the strongest external shape **if** spawn works. Packaging must be one root `Link.dll`. `Core.dll` may sit in `Dependencies/`, or Core sources may compile into Link. Copy Big Copilot marshal / loopback / unload. Do not copy `/save`. Process spawn is still UNKNOWN |
| **A** — in-process background C# thread, still one DLL | Viable fallback. Keeps current **06** runtime shape. Moves disk I/O off the Unity frame. Does not isolate Boehm GC. No BAModAPI spawn risk |
| **Shared-source single DLL** | Required fallback if multi-DLL Core load fails. Also the conservative first split if spawn stays unproven |
| **B** — external Python brain forked from big-copilot | Reject. Throws away the Unity-free C# core and the headless tests |

Suggested order if the human later chooses external:

1. Throwaway scratch: `Process.Start`, job object, ChaoticCEO `HttpListener` unload. Clean ModsLocal afterward.
2. Canon amendment of **00 / 06 / 07** only after that scratch.
3. Solution split with zero gameplay change. Prefer one root DLL until Dependencies load is proven in this mod.
4. Shadow mode before any live Brain write.

Until then, keep the current single `ChaoticCEO.dll`.

---

## 7. What remains unknown

1. `scanTop=` / `fastCall=` attribution on the live **1.25.43** log.
2. Whether `BedController` is all four daily `scanN=4` finds.
3. `Process.Start` from a ChaoticCEO ModsLocal DLL.
4. `CreateJobObject` / `KILL_ON_JOB_CLOSE` from that DLL.
5. ChaoticCEO `HttpListener` bind and `OnUnloadAsync` teardown (Big Copilot proves the loader allows a listener; this mod has not).
6. Whether `Dependencies/ChaoticCEO.Core.dll` loads cleanly beside a future `Link.dll` on Build 3682.
7. Windows Defender first-launch delay for an unsigned `.NET 8` daemon.
8. Measured main-thread cost of a snapshot builder and command executor. PDF savings near 810 ms/day and a 275 ms `modMs` floor stay estimates.
9. Day-200 monolithic scaling. That proof was sunset with **10.6e.6**.

---

## 8. Next decision for the human

Read this report, then choose one:

1. **Lock architecture later.** First authorize a throwaway BAModAPI scratch (`Process.Start`, job object, `HttpListener` unload), then a docs-only canon amendment.
2. **Stay on one in-process DLL.** Reject the external process. Keep **06** as written. Resume North Star work without Epic 21.
3. **Ask for more measurement.** Restore `scanTop=` on a later runtime story before any split. That is a new story, not this audit.

Until that choice, strategy **00 / 06 / 07** and `ChaoticCEO.csproj` stay unchanged.

---

## Draft canon diffs (for later sign-off only)

These drafts are **not** applied.

### If Option C is locked after the scratch

**00:** keep Build 3682, four-rival win, and write-once `cp_*`. Add that runtime may be a thin `Link.dll` plus a managed local `Brain.exe` sharing Unity-free Core.

**06:** keep “do not wire ChaoticCEO to Big Copilot HTTP.” Replace a blanket no-runtime-HTTP reading with: loopback IPC is allowed only between Link and its own Brain. No `.hsg` `/save` serialize. Copilot stays an optional oracle on 8322–8325.

**07:** `ceo.log` stays the only prose/soak sink. Name one writer. Link keeps an emergency crash line if Brain fails to start.

### If Option A or single-DLL is locked

Leave **06** runtime text unchanged. A later story may still move disk I/O off the Unity frame inside the current DLL.
