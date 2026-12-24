# R19 M2c5 — bound own-root read and conditional retirement

Parent `0259abfe93294e183be2c804d3c76920dd56c8df` (M2c4).
M/N/O independent evidence branches: `0e1558e`, `9934d49`,
`3e23b8f`. M redacted metadata records Helper 30000's earlier
local -1 write, later +1 write guarded by local and root zero values,
and subsequent DestroySelf. This change admits the missing root
integer read and conditional terminal path, not the full source body.

## Native reference

Pinned `5dac5caf`; verify char.go blob
`82c17cfd35a9a404979b97f0aa708b10a441e837`, bytecode.go
`f8e6981c11a59f191220192473ba185c3e5bb9f1`, system.go
`3d1adce48d8ad64babb590fe865af41966612029`.
Char.root (5224) returns the actual playerNo's root, not the helper
or another seat/team. bytecode OC_root (2274) redirects evaluation
to that character. Char.varGet (8253) reads that actor's integer map.
CharList.updateRunOrder (13950ff) selects attacking actor priority 5,
idle root priority 4, ties by ascending ID; action (14004ff) runs
in order after command update. Existing M/M2c1 evidence supplies the
priority and birth constraints. DestroySelf (char.go 7140, bytecode.go
5963) sets the destroy flag and terminates own controller execution;
numHelper (6177) and helperTrigger (5241) immediately exclude destroyed
objects even before physical removal.

Reproducible unmodified-function tests:
```sh
python -B tools/R19M_NativeTailBankProbe/root_read_probe.py --source <pinned-src> --go <go>
```
All eight checks pass: root has no root redirect; same playerNo despite
same helper ID; distinct root and local cells; immediate own root value
visibility; root cannot DestroySelf; direct childless destruction;
same-frame destroyed actor exclusion; foreign helper unaffected.
Minimal test-only structs replace the rest of engine, not full
Char.actionRun, collision, recursive destruction or asset effects.
No source archive or extraction is shipped.

## Narrow implementation

The existing native A local controller validator now collects actual
`rootvar(var, literal slot, literal bounds)` operands. A root read
is licensed only if every creation site binds it to the exact sole
M2c4 native integer cell of that direct own-seat -1 sync site.
A nonnative bank, wrong slot, float, parent redirection or alternate
creation phase fails closed. Other expression, random, action,
space, contact and multi-state restrictions are unchanged; this does
not admit cross-seat or arbitrary root reads. Source machine
and controller serialization already include the expression; no new
snapshot schema or default.

Earlier live A Helper previews use the previous committed own bank,
explicitly bound; the existing late pass uses the bank from the
current global transaction including an already-run -1 sync. On a
global pause, the root pass is skipped; an independently budgeted
helper sees the prior committed bank. Newly reserved zero births
are still only materialized after the root pass. A root read cannot
manufacture a missing or out-of-bounds value. Existing terminal
controller breaks the local pass and removes the object from the
live view, without any new hardcoded destruction.

## Original runtime regression fixtures

Idle: press and slash-hold-like logical keys together write -1
first, preventing the +1 local overwrite; the opposite seat chooses
+1. Both helpers read zero in the earlier pass; root copies signed
values later. Next tick sees the new own root value, retires, and
the nonzero root gate blocks respawn. Checkpoint replay agrees.

Actual authored active A root: earlier successful command on the
first seat blocks sync while the helper writes -1. Next tick the
root's later -1 site reads that existing helper, writes -1, and the
late helper sees it and retires in the same tick. Opposite idle
seat already copied +1 previously. This is actual SourceAction
move-type A plus BattleSimulation, not a mock selector.

Pause: independent helper writes during a scripted root pause,
preserving both zero root/read witness. After thaw the root receives
the local value; subsequent helper tick retires. Five malformed
scope/operand cases reject.

Red: 3 expected failures due to root reads forbidden at native
priority validation; five invalid cases already rejected.
Green focused **94/94**, including 8 new cases, and Python bank,
clock and round-host suite **31/31**. The native probe is separate.

The original 30000's actual SelfState, AssertSpecial, HitBy,
AttackDist, full input mapping, RoundState branch and exact
all-controller chronology are not yet admitted as a real linked
character; no increase in closed original fighter count.

Same-host full Release BattleCore: 5430/5530 baseline ->
**5438/5538** candidate. Exactly eight additional passing test IDs,
zero removed/skipped, 100 historical private-fixture failures with
identical names, errors and stacks (only line numbers normalized).
Both runs exit 1 for these known failures, not an all-green local
suite. No modification to existing assertions, CI, shared importer,
original assets, formal package, main or player settings.

Next narrow steps: prove original state -1 helper's RoundState
predicate binding under the actual match opening phases, then
SelfState/AssertSpecial/HitBy/AttackDist and native logical input
eligibility, including exact absence/visibility through the
complete seven-controller body. Do not infer physical mappings or
treat a state-machine model as a full original engine trace.
