# R19 M2c4 — native integer birth, latch and round boundary

Parent: `4952543a9af0e41890610519a7d462a64c525771` (M2c3).
Independent M/N/O audits remain `0e1558e`, `9934d49`, `3e23b8f`.
M's redacted original metadata establishes a guarded creation
(!NumHelper(30000) && !var(59)), the later signed nonzero root copy,
no DEF intpersistindex override and first-team-round State 5900
VarRangeSet rows. Do not substitute a repeated -2 zero store for
native initial storage or claim these 5900 rows have been executed.

## Native evidence

Fixed reference `5dac5caf`, checked Git blobs:
- char.go `82c17cfd35a9a404979b97f0aa708b10a441e837`:
  default intpersistindex MaxInt32 (345), initCnsVar (8246), varGet
  (8253), varRangeSetSub (8444), varRangeSet (8490).
- system.go `3d1adce48d8ad64babb590fe865af41966612029`:
  round reset calls varRangeSet(0, intpersistindex-1, 0) at 2538.
- bytecode.go `f8e6981c11a59f191220192473ba185c3e5bb9f1`:
  MaxLoop=2500.

Reproduce the four unmodified extracted native function bodies, with
minimal stub Char, bytecode value and warning sink:

```sh
python -B tools/R19M_NativeTailBankProbe/probe.py --source <pinned-src> --go <go>
```

All positive slots start as readable zero; negative slot is undefined.
Initial (0,58,59) = (11,-7,1). Native function measurements:
| Persist index | values after range clear |
| --- | --- |
| 0 | 11,-7,1 |
| 59 | 0,0,1 |
| 60 | 0,0,0 |
| 2147483647 (default) | 0,0,0 |

This verifies the getter and reset body, plus static caller anchors.
The full reference runtime, actual Terry package, reloadPreserveVars,
first-team-round State 5900, turns/tag and platform rendering were
not executed.

## Narrow runtime domain

Reuse the existing `rootNativeIntegers` storage (single integer slot,
effective persistFrom 0..60 for slots 0..59), now admitting a sole
`RootMinusOneTail.sync` owner independent of SourceNeutral.
The exact sync root cell must be the only declared root slot. No
float cells, root-global writes (including synthetic per-frame zero
initialization), neutral/entry, palette, identity, winner, contact, or
mixed creation programs in this domain. Require the same root cell's
conjunctive zero guard as well as the existing own-helper absence
guard. Both matching unary !var and equality-to-zero are supported.
M2c3 descriptor order, own-first-live and nonzero-copy restrictions
remain. Other root reads still require proved initialization.

The existing BattleSimulation.InitializeNativeRootRound and MatchSession
birth flow establish zero before root -1, including checkpoint
format and per-seat persistence. A same-round nonzero sync survives
helper retirement and blocks replacement. The existing verdict bank
transaction retains already-run native writes, including this -1 site.
At the round boundary, reset below effective persistFrom and retain
only eligible exact same-seat/root-corpus cells; restart clears all.
A changed opponent's corpus cannot erase the unchanged seat's own tail.
The new corpus digest includes original sidecar, fighter ID,
commands, priority and move identities/programs. Old native-neutral
digest shape and old non-native bank contract remain unchanged.

## Tests

Original regression uses actual sidecar loader, BattleSimulation,
MatchSession, checkpoint round trips and frame inputs. Tests include
both signs, both seats, actual boundary/reset and persistent tail,
birth and retirement, last-tick sync during verdict, modified seat
corpus, and rejection of missing sync/zero guard, extra cell, per-tick
writer and wrong sync destination. No changes to existing test
assertions or counting gates.
Red: four runtime scenarios rejected at loader (native integers
required root-neutral owner); five malformed cases rejected.
Initial green harness mixed input-provider and buffered APIs, which
incorrectly skipped buffer frame 1; corrected only the new fixture to
use one continuous provider, not production input behavior.

Final focused: **149/149**, including 10 new tests. Python source
bank/clock/round host suites **31/31**. Full same-host Release:
5420/5520 baseline -> **5430/5530** candidate, exactly ten additional
passes, zero removed/skipped, all 100 historical private-fixture
failures have identical test identities, messages and stacks (only
source line numbers normalized). Both full runs exit 1 for those
same historical failures. No changes to formal package, Windows,
main, imported assets, settings or CI.

Next: authorize own-root integer reads only for the local A Helper
whose typed bank is bound by the creator/sync site, with exact early
vs late view and ordered terminal conditions. Then prove the original
Helper 30000's full SelfState/AssertSpecial/HitBy/AttackDist/VarSet/
DestroySelf chain and CMD slot reachability. Still no increase in
closed original-role count and no claim of a playable imported Terry.
