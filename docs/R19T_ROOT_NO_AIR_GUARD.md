# R19T-C — Explicit root fighter airborne guard restriction

Base: `10ca311a0ad8502a5e760533880d30acaa0b7d5e` (R19T-B, push CI #93 passed).

## Source anchor and boundary

At pinned Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`,
[`src/char.go:12471–12481`](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12471-L12481)
clears and recomputes the character's guard flag after current state controllers run. The
state-type alternatives are independent: standing checks `ASF_nostandguard`, crouching
checks `ASF_nocrouchguard`, and airborne checks `!ASF_noairguard`. The command/guard
and control predicates are separate. The source's assertion is character-local, not a
property of incoming HitDef damage or a short-hop-only rule.

The CloneZero audit reports a source `AssertSpecial NoAirGuard` dependency.
No authorized original archive was read or replayed for this stage; the exact private
controller triggers, pause lifetime, inheritance rules and source changes are **not**
claimed translated. This is a deliberately explicit, immutable root-profile option for
the provable all-jump-kind restriction, not a universal runtime AssertSpecial interpreter.
It does not change current fighter data, roster, or import-generated data.

## Interface and consumers

In a profile's existing `movement` object:

```json
{"noAirGuard": true}
```

This is one optional field alongside the existing required movement fields, not a
complete movement object. Omitted or false preserves every historical profile.
Schema v1 and v2 accept a boolean; strings and null are rejected by the strict loader.
The normalized authoring view exposes the true field and omits default false.

- `MovementDefinition.CanAirGuard` composes the opt-in with existing ShortHop/HyperHop
  eligibility. The common root `CanGuard` still requires the correct held direction,
  actual voluntary Airborne state, attack not ground-only, and applicable height.
- Root contact settlement reads the **defender's** policy, for melee, ordinary projectile,
  timeline/span projectile, and independent source-object strikes against a root.
  The source-object actor's own incoming guard path remains unchanged; the owner's
  profile must not be treated as a global flag on its children.
- Ground standing/crouching guard, blockstun continuation, guard height, proximity
  movement, source-object guards, hitbox geometry and incoming damage data remain
  unchanged. Existing already-committed AirBlockstun is not retroactively rewritten.
- AI does not choose a voluntary air-guard reaction for the disabled profile.
  It continues using ordinary input; legacy AI behavior for short-hop-only restrictions is unchanged.
- The presentation resolver suppresses the held-back `air_guard` clip when this policy
  is true. BattleScene passes the currently active roster's per-seat setting to both
  FighterVisual observation and render calls; an actual AirBlockstun still uses its
  committed state mapping. No state/serialization fields are added to battle checkpoints.

## Tests

Original authored JSON and deterministic combat fixtures exercise both seats and all
four jump kinds, existing height/ground-only/short-hop restrictions, identical ground
guard/hitstop, ordinary/timeline projectiles, real source-owned contact receipts,
AI observation and input, held-back presentation, schema v1/v2 authoring validation,
and checkpoint replay. No proprietary assets are included.

- Test-first: the old loader rejects the explicit field; the old presentation API has
  no policy input. New assertions initially fail at those boundaries.
- Focused BattleCore regression: 137/137 passed, including all 30 new test cases.
- Exact Godot 4.7.2 Mono SDK build: 0 errors. The optional headless geometric probe
  builds with `-p:NewKofNoAirGuardAcceptance=true` and runs the actual
  `FighterVisual.ObserveFrame` + `Apply` path with the real roster policy.
  The probe uses only original geometric poses and checks the live body size/color
  and clip clock, not just a string prediction. Fresh headless result:
  `R19T_NO_AIR_GUARD_PASS samples=12 seats=2 policies=2`.

Reproduction (from repository root, Godot 4.7.2 Mono and .NET 8):

```sh
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release --filter FullyQualifiedName~R19TNoAirGuardTests
dotnet build NewKOF.csproj -c Debug -p:NewKofNoAirGuardAcceptance=true
godot --headless --path . res://tests/GodotHudAcceptance/R19TNoAirGuardProbe.tscn
```

Same-host full BattleCore comparison: baseline 5,543 passes / 100 historical
missing-fixture failures / 5,643 total; candidate 5,573 passes / 100 failures /
5,673 total. All 30 added cases passed. No baseline case was removed and all
100 prior failure identities, messages and stack traces (ignoring line offsets)
matched individually. No source archive was fetched for this comparison.
