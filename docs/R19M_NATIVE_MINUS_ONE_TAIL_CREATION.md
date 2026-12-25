# R19M2c2 — isolated root -1 tail creator

Base: `0762954dbaf3386c7132c7108ed37acffc19bbdd` (M2c1, push CI 51640933909 success).

## Fixed source evidence

Reference is Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`. Local public-source Git blob identities were checked against the existing pinned evidence in `tools/R19C_IdentityAudit/identity_reference_evidence.json`:
- char.go `82c17cfd35a9a404979b97f0aa708b10a441e837`: actionRun (12434+) runs -2, then eligible -1, then buffered state change/current state body. CharList.add (13726+) appends new actors; CharList.action (14004+) updates commands before traversing a growable run-order list. Thus a new helper may execute at birth, but does not independently sample input at that birth.
- bytecode.go `f8e6981c11a59f191220192473ba185c3e5bb9f1`: StateBlock.Run (5059+, ordinary controller loop 5200+) skips non-ignorehitpause controllers during hitpause; it terminates the block if a child controller reports a state change. changeState.Run (5716+) stops for a successful self-target ordinary transition unless continue is explicitly enabled.

This is pinned static source evidence plus actual BattleCore regression execution, not a complete upstream engine trace. The prior M audit ([0e1558e](https://github.com/zziyoo/KOFWingPH/blob/0e1558ea04b51eae475db4015e9e27e3b8369f4b/docs/R19M_HELPER30000_AUDIT.md)) measured native function scheduling and established the original source site's location. It did not establish a complete ordered CMD prefix.

## Wire and transaction

Schema 2 permits explicit `RootMinusOneTail`, `order`, `earlierCommandIds`, `condition`, `ignoreHitPause:false`, independent pause credits, and the existing direct definition ID. This is not a different spelling for `GlobalTick`. The ordinary -2 pass never executes this rule; after actual root command-choice resolution, a successful earlier terminating transition prevents reaching the tail for its own seat. Rejected choices do not prevent it. The predicate reads the committed root -2 bank and the prospective already-live A actor view from M2c1. Accepted creation is reserved once, and materialized in the newborn phase of the committed tick, with no late fallback. The new helper inherits pre-body root facing, starts at its genuine age and does not sample commands in the birth tick. MAX activation discards the entire proposal; root hitstop, global pauses and terminal rounds do not spawn via a fallback.

Admission is deliberately narrow: all direct command IDs explicitly declared before the tail, one site per seat, only local noncombat A native-input actors with independent clocks, no mixed creation population, no spatial ownership or native round entry, no root attack/contact/projectile/throw/follow-up/SuperPause modes, no root state-body observer of a not-yet-materialized helper, and a conjunctive own ID absence check. Integer bank operands must have a proved unconditional first initializer in -2, not merely a declared slot. The all-command declaration is an authored contract for a bounded synthetic corpus, not an inferred proof about Terry. Allocation uses plan seat order; native cross-seat numeric ID order is not established by this stage. Legacy rule enum values, serialized null omission and normal GlobalTick behavior are preserved.

## Actual regressions

`R19MNativeMinusOneCreationTests` uses the real sidecar loader, roster validation, simulation and snapshots:
- earlier successful direct action preempts only that seat, opposite seat creates;
- failed command guard reaches tail; no birth sample; held input sampled on first next-tick clock;
- hitstop blocks creation only for frozen root;
- actual MAX cut-in suppresses both speculative births, eventual recovery resumes;
- incomplete/duplicate command coverage, legacy I or a pretend GlobalTick with tail metadata rejected;
- missing integer initializer, foreign ID, absence predicate missing rejected (three cases);
- priority-5 retirement is visible to the root tail and creates a fresh instance on the same tick; no new input sample until following tick;
- current state body observing deferred helper population rejects rather than reading a fabricated value.
Snapshot continuation tested after divergent two-seat births.

## Still blocked

Actual Terry -1 has many earlier and intervening ordered controllers, not this all-command tail corpus. Need exact earlier/later ChangeState partition, true root variable initialization/persistence, root visibility of newly allocated but not-yet-executed helper, and the later original `ignorehitpause=1` root synchronization adapter. Existing first-live native selector and priority proof must be composed without replacing them with unique/max/peer selection. State 30000 SelfState, assertions, hit filters and full opening/physical CMD mapping still need closure. This change does not generate real character data, alter importer rules, publish source assets, test Windows or claim original engine execution.

## Cloud verification

Same isolated cloud checkout and .NET SDK 8.0.419, Release with stable JIT (`COMPlus_TieredCompilation=0`). Full core: **5404/5504 → 5414/5514**, ten additional passing test instances, zero removed/skipped, unchanged 100 historical missing-fixture failures with identical names and normalized exception and stack details (source line numbers only). The first baseline attempt was missing committed synthetic PNG inputs; those four small fixture/art files were restored before the valid baseline and candidate runs. Scoped runtime tests **77/77**. Existing source/importer focus **25/25** (F7 global, F8 bank, F9 independent/boundary, F10 clock); no importer changes. Red: four positive tests originally failed with unsupported phase, three unproved-predicate cases failed because validation incorrectly admitted them in the initial implementation, and a deferred current-state observer failed until explicitly rejected; each is green in the final candidate. No copyrighted originals, binaries, TRX or generated assets are included.
