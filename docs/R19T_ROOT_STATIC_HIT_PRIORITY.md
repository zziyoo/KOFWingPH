# R19T-D: bounded static root strike priority

## Source and scope

Pinned reference: Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`, [src/char.go lines 11168–11247](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11168-L11247), and the default HitDef at [753–754](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L753-L754). The reference rejects an incompatible incoming attribute first; a prior successful hit or an invalid opponent HitDef cannot suppress the incoming hit. Higher priority suppresses a lower eligible opposing strike only if the higher strike can actually contact the opponent; equal Hit/Hit generally trades. Reversals, Dodge/Miss and special throw trade branches are distinct.

NewKOF implements a **deliberately bounded** adaptation, not every branch of this function:
- Optional per-attack JSON `hitPriority`: integer 0–7 (an explicit supported range, not a claim about the entire source integer domain). Omitted/null keeps existing Wing behavior. The typed authoring view exposes it, including zero.
- On a root melee-to-root melee frame, `HitDetection.Detect` produces geometric candidates. `ResolveSettlement` first selects the actual eligible attack, after source-controller lifetime/retained HitDef/contact-group eligibility. Each outcome carries its selected attack's priority, not the maximum priority of all boxes or an assumed default for the opponent.
- After both roots are resolved but before any authoritative hit/guard state, confirm, power, HitPause, contact box, target acquisition or damage is committed, suppress the lower-priority outcome only when both are actual unblocked root strikes and both opt in. Equal or mixed legacy priority trades as before. The losing raw geometric candidate remains visible in `BattleStepResult.Contacts` (by existing contract); the actual receipts and state correctly omit its contact.
- No change to the separate no-body-contact Wing strike clash, projectile arbitration, throw/reversal handling, ordinary guard, object hit rules or the existing selected contact ledger. Root priority does not globally disable a HitDef or an independently owned actor's attack. No new state/snapshot/wire field.
- `ProjectileDefinition`, `ProjectileHitSpan` and `SourceObjectCombatPhase` reject an explicit priority rather than silently pretending to implement it.

## Import contract

For bounded source root action compilation, set `emitStaticHitPriority: true` on the source profile. Literal `0..7,Hit` is imported onto each attack box for the corresponding source HitDef; omitted source priority becomes 4,Hit (reference default). Negative/out-of-domain, expression, unsupported trade type, malformed tuple or a non-boolean opt-in fails closed; priority may not be invented as a generic policy.attack fallback. Existing profiles do not opt in and preserve the prior generated output and report behavior for 4,Hit. The source fixture is generated from the repository's own original public `owned-a.cns/.air`, with a literal 2,Hit insertion; no archive, protected sprite or private character/move material is needed.

## Original executable tests

`R19THitPriorityTests` exercises both seats and facings, real commands and frame advances, same-priority and mixed/default trade, geometric high-priority miss, prior contact ledger, selected attack vs a later stronger box, invulnerability, independent strike clash, typed v1/v2 authoring, invalid values, rejection in unsupported entity definitions, and actual generated source-controller execution with target-acquisition receipts. Checkpoint write/read and replay must reproduce events and committed state. The initial schema-negative run rejected unknown hitPriority. A second semantic negative control retained the typed field but disabled only arbitration: all 9 priority-dependent cases failed with two actual hits instead of one, while the other 16 controls passed. Arbitration restored: all 25 new tests pass.

Python `test_r19t_hit_priority` checks real source compilation, explicit values and omitted default, legacy behavior and exact generated fixture, and rejects all unsupported forms. This stage does not claim native private-character replay, native HitDef priority types other than Hit, attribute/depth parity outside the existing 2D eligibility model, exact repeated HitDef handling beyond the existing contact ledger, or whole-character completion. It does not modify actual character data, assets, roster, release package, main or the CloneZero branch.

## Same-host acceptance

- BattleCore baseline 5,573 pass / 100 historical missing-input failures; candidate 5,598 pass / 100 identical failures (5,698 total). Every historical failed test identity, message and stack with line numbers normalized matches; 25 added tests all pass. Focused priority/clash/source-contact/authoring/previous R19T regression: 155/155.
- Python focused source compiler, previous action and AttackDist tests: 20 pass, 1 existing private-fixture skip.
- Exact Godot Mono 4.7.2 SDK Debug build: exit 0, zero errors, one existing nullable warning. No native private character replay performed.
