# R19 M2c3 — bounded native -1 Helper-to-root nonzero copy

## Evidence and scope

Parent: `5d945dad346a60fddeab1ac7d830664468722dc5` (M2c2). M audit
`0e1558ea04b51eae475db4015e9e27e3b8369f4b`, N audit
`9934d495b3ac5a331b6f9bdf3ce09099f7c94f16`, O audit
`3e23b8f8b66e83141855db55c8d9a251f4f8dc0f` remain separate.
The M redacted metadata establishes one Helper 30000 creation at
Terry.cmd:1843 and a later root synchronization at :1950: own live
Helper, nonzero local integer, assignment to root, ignorehitpause=1.
The M native-function measurements and static order model distinguish
idle-root earlier visibility, active-root late visibility, and a newborn
with a zero slot before subsequent helper execution. N and O do not
authorize guessing a physical button or remapping the helper input.

Rechecked the pinned reference `5dac5caf` bytes:
`char.go` blob `82c17cfd35a9a404979b97f0aa708b10a441e837`,
`bytecode.go` blob `f8e6981c11a59f191220192473ba185c3e5bb9f1`.
`Char.actionRun` 12434ff runs -2, -1 and current state inside
!pauseBool. `StateBlock.Run` 5059ff independently gates hitpause on
ignorehitpause; ordered blocks propagate the terminating state change.
This is source anchoring plus an original BattleSimulation regression,
not full reference-engine or original Terry execution.

## Design

Extend only the existing explicit schema-2 `RootMinusOneTail` rule
with optional `sync` descriptor:
```json
{"order":30,"helperSlot":"var(0)","rootSlot":"var(2)","ignoreHitPause":true}
```
The numbers are synthetic. The descriptor means later -1 controller,
same owning seat and positive literal source ID as the sole creator,
read oldest live own helper integer and copy iff nonzero. Require
strictly later order, integer slots, declared root storage without a
-2 writer to that slot, an explicitly authored helper initial zero.
All M2c2 population / command / state-body observer restrictions remain.
No generic global writer or inferred -1 interleaving. Omission keeps
the previous serialization shape and fingerprint.

The root's actual earlier command transition preempts both sites.
Creation skips hitstop; synchronization may ignore root hitstop only
as authored, not a throw/global pause/MAX activation. Earlier
priority actors are the same authoritative preview used for root
guards. Reserved birth cannot be read as a body result: initialized
zero cannot trigger copy, so skip it. Missing or foreign or zero
preserves existing root storage, uninitialized is an error, signed
nonzero copies verbatim. Copy only a fresh transactional bank, retaining
controller budget, accepted reservations and priority actor map; commit
before the current state body (still cannot observe a deferred birth).
No root var(59) initialization is manufactured.

## Validation

Original wire fixtures exercise BattleSimulation, not a mocked evaluator:
positive and negative same-tick copies, distinct seat isolation,
birth-zero, retirement/newborn preserving copied root value, earlier
successful command preemption and delayed copy, hitstop copy, malformed
order/nonzero birth/wrong or already-written root slot, checkpoint replay.
Red: 5 expected failures because sync was an unsupported field; one
invalid-descriptor test already rejected it. Green focused 83/83,
including all six new cases, prior priority/creation/selector/input/
pause/bank regressions. Python F7/F8/F9/F10 25/25.

Same-host full Release BattleCore: 5414/5514 baseline -> 5420/5520
candidate (6 added passes, no removed test IDs, 0 skip). All 100
historical private-fixture failures have identical names, error messages
and stacks after normalizing source line numbers only. Both full runs
exit 1 for those historical failures; no claim of an all-green local
suite. No changes to existing assertions, CI, importer, original archive,
formal package or Windows settings.

## Next gate

Original root variable initialization and round reset/persistence must
be proved and integrated before admitting the original guard against
the synchronized slot. A newborn is still physically materialized in
the later phase; only zero-copy suppression is established, not general
newborn visibility. Native active-root ordering, later #30000 local
SelfState/DestroySelf/control flow, real logical CMD slot mapping and
full original-role linkage remain independent work. This does not
increase the count of closed original fighters.
