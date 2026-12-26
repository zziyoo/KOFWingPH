# R19 E9 — independently clocked repeat creator

Baseline: E8 `87eb2faa7986f3c0983922aae35bcdd43f558f2a`.
E8 acceptance CI #105 completed all three gates before this change.

## Admitted source and wire

The distinct schema-2 opt-in `repeatOwnedRootCreatorClock: true` requires
both `ownMinusThreeWithRootCreators: true` and `repeatOwnedRootCreator: true`.
Only the prior one direct owned -2 normal inputless helper with mandatory
positive literal `NumHelper(id)=0`, stationary S/I/N local integer body, and
proved root bank/CMD linkage is admitted. Both creation clock fields must be
explicit signed int32 literals at the source. The existing typed wire clock
contains both balances; optionally the individual creator has
`ignorehitpause=1`. No additional controller authority is granted, and
the prior E7/E8 zero-budget, ordinary hitpause scopes remain unchanged.
The same runtime clock transaction and plan validation are reused rather
than creating a second scheduler. False or non-Boolean markers, omitted
dependency markers, invalid wire/body combinations, missing or dynamic source
clock values, overflow, unsupported ownership and body ignorehitpause fail closed.

## Native anchors

Pinned upstream Ikemen-GO commit
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` (static source evidence,
not a new stock-engine replay):

- `src/char.go` blob `82c17cfd35a9a404979b97f0aa708b10a441e837`,
  lines 12215–12234: pause admission depends on the active global pause and
  its pre-step balance; SuperPause wins over ordinary Pause. A newly created
  helper with no command reference is prepared without that freeze gate.
- Lines 7229–7264 and 13034–13045: newborn preparation is immediate; a
  keyctrl=0 helper subsequently shares the root command table (no independent
  synthesized input edges). Lines 12285–12337: the positive active balance
  decrements on an admitted non-hitpaused action preparation; negative
  balances do not decrement. The admitted body has no incoming hitpause.
- Lines 12443–12469: root global/controller phases do not run when globally
  paused. Lines 13948–14027 retain E8 root-before-idle-helper and appended
  newborn ordering.
- `src/bytecode.go` blob `f8e6981c11a59f191220192473ba185c3e5bb9f1`,
  lines 6220–6223: direct signed integer assignment of the two helper
  balances; positive int.MaxValue is finite, not a negative sentinel.
  Lines 5059–5095: ignorehitpause applies to the individual controller,
  not the globally frozen root phase.

The local host's ScriptedPause and SuperPause paths are exercised separately
and in overlap. NewKOF MAX freeze remains the existing local host rule;
no new native analogue is claimed. No running root SuperMoveTime allowance,
helper combat/own hitpause, inherited input, parent writes, state transfers,
presentation or round-result behavior is newly admitted.

## Original fixture and regression

The E8 Lantern fixture is extended by source clock literals only. On a
normal tick at frame 4, helper identity 1 is created and advances to local
time 1; root count observes the reservation in the same pass. For (2,1),
overlapping pause at the following tick consumes Super only (remaining 2,0).
Another overlap freezes it. Two ordinary paused ticks execute local times
2 and 3, retiring it without a root respawn. A further paused step remains
empty; on the next unpaused root step identity 2 is born with fresh (2,1).
With (-2,2147483647) the negative ordinary balance is unchanged; Super
actually debits to 2147483646. Both seats and checkpoint replay are exercised.
Real rival SuperPause input on the birth frame admits the newborn before
the request's first active frame; it does not pre-debit the budget.

An absent helper during root ordinary hitstop stays absent with the ordinary
creator; the explicit ignorehitpause creator births after global pause ends
while root hitstop persists. Surrounding ordinary count writers retain their
old value and only resume independently when hitstop ends. Dual-seat budget
isolation, forged checkpoint balances, strict marker combinations, and source
negative variants are exercised.

The compiler originally rejected the new domain as unsupported; C# loader
originally rejected the new field. The original positive regressions ran red
against E8, then passed using the explicit opt-in. A rebuilt exact E8 source
tree (276 non-UID production files hash-checked) produced 111 old P1/P2/dual
checkpoint digest rows; the candidate rebuilt those same rows byte-for-byte.
Locked digest: `25189339c4a8e0f81208d85f252544528e521ebe6f009f06b781b6f49fd22b4f`.
Existing E4–E7 compatibility checks remain in the focused suite.

Focused C# 177 tests (18 E9) and Python 39 tests (3 new methods, with multiple
source-boundary subcases). These are the local focused suites, not the full
CI run. Existing CS8602 warning remains unchanged.

## Five-case evidence

All five previously authorized archives were reverified by ZIP digest and
complete member inventory (41/45/43/61/41). No additional original
character scope was activated. The existing standard (5), ordered (5) and
neutral (4) audit case rows, totals and gap layers are exactly unchanged
from E8. Compiler fingerprint:
`5b89cbabf467a1ba302150b341df228099227e12d7b6a90311838f5bed180385`.
See [standard](r19-e9-five-case/standard-receipt.json),
[ordered](r19-e9-five-case/ordered-receipt.json), and
[neutral](r19-e9-five-case/neutral-receipt.json).
All modes remain at zero full-character final links, zero full-character
runtime verifications and zero release acceptances. Two cases still lack
their complete common-state source. No original archive, extracted source,
asset, engine binary, roster or formal build is committed.

The scope is source-backed and locally exercised; full CI remains required
before any next production stage. Not a claim of generic MUGEN import
completion or a new playable release.
