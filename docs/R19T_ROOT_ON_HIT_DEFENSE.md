# R19T-E: constant root HitDef on-hit defense

## Source contract and deliberate limits

Pinned Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`:
- [src/bytecode.go:11746–11782](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L11746-L11782): Mugen chars default to `onHit=true, mulType=0`; the controller sets the receiver's customDefense to 1/value and sets defenseMulDelay.
- [src/char.go:12935–12938](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12935-L12938): custom defense participates in finalDefense only when !defenseMulDelay or that character is in MT_H; super/fall/base defense are separately composed. [src/char.go:8911–8937](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8911-L8937): nonabsolute damage is divided by finalDefense, positive damage is raised to at least one and the result is rounded after scaling and life bounds.
- [src/system.go:2902–2925](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2902-L2925): char action and update precede global collision, so the effective multiplier is already determined before player/projectile contacts.

A separately delivered native trace (`df23378:docs/clone-zero-import/native-probe.json`, case defense_5a_chain) has contact at source f9, life 1050 and fd=1; f10 life=994 and fd=1; f11 fd=1.042. Next contact f18/f19 applies 54 rather than raw 56, and f30 leaves H and fd returns to 1. This is evidence for ordering, not the complete source health-band table, nor equivalence between NewKOF's immediate health deduction and Ikemen's delayed life application. Other falling/throw cases show fd=1.75, which is not evidence for a particular life threshold. No private archive was rerun here.

This stage exposes **one explicitly configured constant** receiver-side damage factor for the bounded, already-installed `onHit=true,mulType=0` case. It does not implement the arbitrary DefenceMulSet controller, conditional/life-based source assignments, source hitpause write clocks, absolute life operations, base/super/fall defense, or the whole character. The constant is present before combat and does not require an additional mutable latch.

## Runtime and authoring

Optional top-level fighter JSON:
```json
"hitDefOnHitDefenseMultiplier": { "numerator": 1, "denominator": 2 }
```

This original test value means a factor of 1/2 of incoming HitDef damage while the receiver is already in a hit/guard reaction; it is *not* a CloneZero parameter. Omitted/null keeps legacy behavior. The ratio must be positive, and both existing legacy dynamic defense ratios must be unity if damageRules is specified, preventing ambiguous double application. The authoring view returns the exact ratio; existing documents are unchanged.

The frame captures the two root samples after pre-contact action/movement resolution and before ApplyCombatSettlement. Same-frame melee/owned-to-root and projectile/timeline contacts reuse that immutable sample rather than reading a target's newly written hit reaction. The next independent logic frame samples its current reaction again. Sample computation uses the existing HasHitMoveType contract (hit reaction or ground/air blockstun); the constant remains available through a frozen hit reaction. No snapshot/wire field is added.

Fixed and source-evaluated raw root HitDef damage, ordinary projectile hit, and owned-source attacks against a root use the factor exactly once before nearest rounding. Dynamic melee/hit/guard and timeline projectile (including retained/latched payload) fold it into the existing rational calculation before the final nearest rounding. Timeline chip uses the same receiver sample. Existing ordinary projectile zero-chip behavior stays unchanged, as do the existing dynamic base-scale flooring and pre-contact legacy calculation modes. Positive damage has a minimum of one, zero remains zero, normal health/KO bounds still apply. Throw/TargetLifeAdd and independently owned actor receivers are outside this adapter; no authored action, move type, geometry, source character data, music, roster or release package changes.

## Original executable regressions

Tests exercise left/right seats, ordinary and timeline projectiles, source-evaluated payload instead of static placeholder, actual owned-to-root attack, both contacts in the same frame with neutral or H defender, exact ratio and joint fractional rounding, dynamic/latched timeline hits, guard chip, actual hitstop, hit reaction exit before collision, ordinary throws unchanged, positive minimum/zero/KO and typed v1/v2 authoring. Each core stepping helper performs checkpoint write/read and replays the same frame to compare committed state and event/receipt data.

Initial schema-negative run: 22 failures because the property was unknown, one illegal-value control passed. With the actual property and calculations installed, disabling only pre-contact sample selection while retaining the data plumbing makes 24 of 33 cases fail with the expected original unscaled damage; 9 independent controls pass. This isolates the runtime behavior from parsing.

A second negative control leaves the multiplier active but resamples after melee for the projectile path: both mirrored same-frame tests fail, losing 38 instead of 50 health on a neutral target (962 instead of 950). Restoring the actual pre-contact frame sample passes all 33 cases.

Same-host acceptance at base 5e37a43:
- Targeted BattleCore priority, defense, source combat, authoring and existing cancellation/hitdef tests: 208/208.
- Full BattleCore baseline 5,598 pass / 100 historical missing-input failures; candidate 5,631 pass / 100 identical failures (5,731 total). Every baseline test result plus normalized failure identity/message/stack matches; 33 new passing tests.
- Previous focused Python source compiler controls: 20 pass and one existing private-fixture skip.
- Exact Godot Mono 4.7.2 SDK Debug build: exit 0, zero errors, one existing nullable warning.
