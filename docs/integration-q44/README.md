# Q44 — first actual ordinary hit payment and receiver initialization

Independent hidden continuation of Q43. This is **not** a full original
character conversion or a finished native hit/aftermath implementation.
Main and formal roster remain untouched. No original archive, source body,
AIR boxes, asset, generated private product or native recording is included.

## Source basis and scope

Use the same actual source identity, two stationary controlled roots, real
State 200 CMD/HitDef/AIR collision and original owner, with opt-in
`tools/Q40/product.py --settle200 --archives <private-archives> --engine
<pinned-engine> --out <private-product>`. Product SHA256
6c3dffaedbe335933d68939264f5fdc655bd6d69b28cd2263442074c2e02a188.
Pinned engine char.go hitResultCheck, hitdef defaults, actionRun and tick,
bytecode.go StateBlock.Run, and data/common.const SHA256
bc05f649e5403c28754ad06880c2cae18ba7354063e02f3d1e2b1234c48b5081
(blob 0f71251eb3e1b05e3696408495498b19dc7390e3). Default normal power
multipliers are 0.7/0.6 and actual original data has 100/100 attack/defence
and no Constants override. Proof covers only fresh unguarded, nonfalling
ordinary standing hit in this isolated scope; no custom state, throw,
projectile, competing attack, motion, KO, or external rule overrides.

Q44 advances the real BattleSimulation step across collision instead of
aborting. On contact it stores an owner-qualified pending receipt, selects
receiver state 5000 uninitialized and removes control, with legacy attacker
pause (9 remaining after contact tick), receiver shake 10 and hit time 15.
Life/power stay unchanged on the contact tick. On the next actionRun the
attacker evaluates only ignore-hitpause controller fields (other triggers
not consumed); actual receiver global state controllers execute in seat
order, including the literal random voice request and shared RNG.
Native public ground-hit state body is compiled from the same actual
original owner/AIR. It initializes the first receiver action, advances the
shake clock once and pays life/power exactly once: 30 damage, 21 attacker
power, 18 receiver power. The native source evidence is from pinned code;
no native engine binary was run.

SourceActualHit and ContactFreeze are explicit checkpoint-owned fields;
Q44/C/ActualContactSettlement is separately tagged. Pending source geometry
is reconstructed before debit. Wrong owner/site/damage or nonneutral
continuation is rejected. At the next step after this single payment,
execution intentionally refuses: remaining hitshake, knockback, movecontact
lifetime, further commands and return, target/hit counting, redlife/dizzy,
spark/haptic and audiovisual delivery are not yet a full source host.
This is a bounded life/power+receiver initialization result, not a claim
of full native contact or damage-system parity.

## Tests

`dotnet run --project tools/Q44/ActualSettlementCheck -c Release -- <private-product>`
runs 48 combinations (6 distances, 2 seats, 4 seeds): 24 real source collision
and deferred payments, 24 full whiffs, 528 actual steps and exact checkpoint
replays, 96 refused routes/tampered receipts (including intended aftermath
refusals), 18 actual dynamic receive voice requests. First debit RNG clocks
are checked independently of event counts. Q43 private product regenerates
byte-for-byte; Q43/Q42/Q41 remain separate.
Five-package final closure remains 0/5. Next: advance the actual receiver's
5000 shake, then 5001 and physical motion with full source global order and
accumulated clocks, while allowing the attacker's frozen phase to end.
