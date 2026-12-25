# R19 M2c7 — exact root-only escape and Helper identity exit

Parent `d331de5deadefe3ad98e5f431860118c8eccc42f` (M2c6).
Independent M/N/O source audits `0e1558e`, `9934d49`, `3e23b8f`
remain separate.

## Native-source boundary

M redacted State 30000 metadata records the first controller as
SelfState, trigger `!IsHelper`, target 0 (Terry.cns:2717).
Its last controller is DestroySelf, guarded by no-argument IsHelper
and nonzero root var(59) (2762). These conditions describe actual
actor identity; they are not an interchangeable unconditional state
transfer or unconditional destruction. The classified original
state also has other controllers (Invisible, redacted HitBy,
AttackDist); none of those semantics are inferred here.

The public fixed Ikemen reference `5dac5caf`:
- compiler.go blob `d83faf938e32869c1da03ee37be7405e14140a58`,
  line 3208, emits the two MinInt32 defaults for omitted IsHelper
  operands; bytecode.go 2610 calls Char.isHelper with them.
- char.go 5856 first rejects root helperIndex=0; the omitted-argument
  pair then accepts any actual helper. Legacy explicit negative IDs
  are not interchangeable with omitted arguments.
- bytecode.go 5746 SelfState.Run invokes actual selfState and has a
  stop rule for the executing character. That transfer is NOT a
  generic ignored/null operation.

Reproduce the unmodified pinned isHelper function using original
synthetic identities and minimal stubs:

```sh
GOCACHE=/tmp/r19m-go-cache python -B tools/R19M_NativeTailBankProbe/helper_identity_probe.py --source <pinned-src> --go <go>
```

Six observations passed: helperIndex 0, 1, 2 under legacy and
nonlegacy version fields. Root returns false; either helper returns
true, and !IsHelper is false. The probe verifies compiler/bytecode
anchors and pinned blob hashes, not the complete engine or a true
SelfState transition.

## Admitted C# subdomain (fail closed)

Permit exactly the first SelfState controller with the unary
no-argument !IsHelper condition, literal target 0, ordinary
persistence 1 and no ignore-hitpause, inside the already admitted
direct, single-state, non-spatial native-command A Helper.
Also admit the precise ordinary terminal predicate
`IsHelper && root integer cell` (short-circuit group); the existing
root-read validation binds the cell to the creator's own signed
native root sync slot. Every creator of either identity feature must
have the M2c4 sole native -1 sync bank. This includes an escape-only
program with no root reads elsewhere.

The ordinary evaluator observes the actual object context
(ProgramContext._objectLogic), so the escape is evaluated false and
its FiredTicks entry stays -1. No target state 0 is invented in the
local corpus. If a real state transfer were ever reached it would
still require a closed local corpus and transfer callback. Allowing
arbitrary IsHelper expressions, other SelfState targets, reversed
guards, alternate persistence, other phases, machines, or untyped
birth sites is deliberately outside this admission.

M2c6's constraints still apply: native opening host explicitly
rejects active object births; input-only intro is not a real native
round phase. This change does not supply the actual root-only path
for a borrowed root state, native opening order, complete source
state, or playable Terry. No original archive, samples, command
literals, or protected materials are in this change.

## Verification

Original BattleSimulation fixture:
- both seats' independent helpers skip the first escape on every
  observed tick; local signed latch writes still run; typed root
  sync and the exact identity-guarded retirement execute;
- active root's later helper pass and independent paused helper
  preserve actual identity and existing root sync timing;
- checkpoint replay yields identical state; unchanged no-rebirth
  gate after root latch;
- twelve rejected mutations include nonzero target, positive or
  unconditional predicate, first position, persistence/hitpause,
  raw identity in a variable, wrong terminal predicate, inert header,
  wrong creation phase and untyped scope (including escape-only).

Red: both positive cases rejected at unsupported lowered IsHelper;
12 negative cases rejected. Green: 14/14. Public native probe 6/6,
Python targeted bank/clock/round-host suite 31/31.

Focused runtime regression: 177/177 passed (previous 163 plus 14).
Same-host Release BattleCore baseline 5446/5546 passed, candidate
5460/5560 passed. Exactly 14 new passed test identities, no removed
or skipped cases; all 100 historical private-fixture failures
matched test names, exception messages and stacks (only source line
numbers normalized). No new failure or changed historical failure.
No importer, CI or existing test edits.
