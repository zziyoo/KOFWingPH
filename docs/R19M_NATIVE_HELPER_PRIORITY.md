# R19M2c1 — bounded native input helper priority

Base: `5a6aa47862eba17db20d8f28cec949d97dc8fcd2` (M2b6).

## Evidence and boundary

The fixed reference is Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`, char.go Git blob `82c17cfd35a9a404979b97f0aa708b10a441e837`, CharList.updateRunOrder (around line 13949). M audit `0e1558e` independently measured the unmodified function body and modeled the call order; see [R19M_HELPER30000_AUDIT](https://github.com/zziyoo/KOFWingPH/blob/0e1558ea04b51eae475db4015e9e27e3b8369f4b/docs/R19M_HELPER30000_AUDIT.md). A actors have priority 5, idle root 4; equal priority is ordered by native ID. Newborn helpers do not sample commands in the creation tick. These facts are not a full native engine replay.

The authoritative BattleCore path now admits an explicitly authored A header for independent native-command helpers in a bounded isolated, local-only single-state S/N corpus. Existing A helpers advance before the idle root's global pass; same-seat active root moves without a proven idle header retain late visibility conservatively. The early pass samples input and executes once, uses its resulting population for root bank writes and guards, and commits only on a committed tick. No change to the legacy I clock. Same-seat stable selection and independent explicit input labels/clock remain as before. No parent writes, random, cross-object reads, combat body, movement/space, mixed actors, automatic programs, command routes, root native entry/palette/result banks, winner/exit domain or movable root SuperPause. Explicit rejection is preferable to widening this projection beyond evidence.

Regressions use original synthetic programs through actual loader, BattleSimulation and checkpoint:
- birth is A, age one and no command sample; next frame root bank and guarded action see the press in the same frame; separate seat remains unchanged; checkpoint continuation matches;
- active ordinary root sees old own helper while other idle seat sees updated value;
- legacy I remains late, parent write rejected;
- actual MAX freeze must discard speculative early writes, preserve clock/age until thaw and respond to a new press after releasing;
- a move with movable SuperPause is rejected.

The synthetic root -2 observer is not the original Terry State -1 creation/synchronization chain. Actual blocking dependencies remain the ordered -1 prefix and creation site, exact A-vs-A/native move-type scheduling, full pause-transition order (including first unfrozen tick), real helper State 30000 local/root controller adapters, first-live selector and state entry linkage, and original CMD/input mapping integration. No claim of complete character, original engine, importer closure, Windows/Vulkan or real assets. Main/formal package are not involved.

## Cloud verification

Same isolated cloud runner, .NET SDK 8.0.419, Release, stable JIT (`COMPlus_TieredCompilation=0`), baseline/candidate TRX compared by every test name/outcome and historical exception/stack normalized only for source line numbers: **5399/5499 → 5404/5504**, five new passing cases, zero removed or skipped; the same 100 fixture-dependent failures and normalized details, no new failures. The focused native helper/object input/clock/root group is **67/67**. The first two new cases failed before implementation with the original unsupported neutral object header; the legacy/rejection control passed. No private asset fixtures are published.
