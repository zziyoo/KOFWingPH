# R19T-F — bounded source constant on-hit defense import

Scope: a narrow bridge into the R19T-E receiver HitDef multiplier. This is
not the general State -2 DefenceMulSet interpreter, not an importer for
arbitrary health-dependent defense bands, and not a character release.

## Source anchors (pinned Ikemen-GO 5dac5ca)

- [compiler_functions.go:3986–4020](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler_functions.go#L3986-L4020)
  accepts local value, optional redirect, mulType, and onHit parameters.
- [bytecode.go:11746–11782](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L11746-L11782)
  installs customDefense as the reciprocal of value for mulType=0 and
  records the onHit delay flag. The defaults differ by engine version;
  this adapter requires explicit values and does not infer those defaults.
- [char.go:12443–12465](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12443-L12465)
  normally runs root -2 before its -1/current state when not globally
  paused. [char.go:12934–12938](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12934-L12938)
  uses the installed factor only for the hit move type when onHit is true;
  [char.go:8911–8937](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L8911-L8937)
  uses the resulting defense divisor for ordinary damage.

## Contract

The simple root registry can opt in with `constantOnHitDefense: true`
in its source domain. The entire supplied source corpus must contain exactly
one local DefenceMulSet, as the sole controller of exactly one plain
Statedef -2. Its fields must be unique; trigger1=1, onHit=1, mulType=0,
ignorehitpause=1, and normal persistent=1 (omission of persistent is allowed).
The bracket label number is not the state owner. No redirect, additional
triggers, other parameters, duplicate source writer, orphan state section,
native opening/object/ordered route model, or policy-supplied replacement
ratio is admitted. If a legacy receiver damageRules ratio is configured,
both receiver ratios must be exactly 1/1.

The value is a positive bounded decimal literal with a power-of-two ratio
in 1/16..16. The factor and its reciprocal are exactly representable in
native binary float; other values (including 0.96) are not credited by this
narrow certificate. This does not prove bitwise equivalence of all native
FLOAT damage combinations, fall/super defense or base-defense constants.

Only an entirely linked, nonempty simple root corpus emits
`hitDefOnHitDefenseMultiplier` and the source location receipt.
A later archive or resource dependency failure revokes the ratio as well as
the linked moves and marks the receipt not linked. Invalid global source
blocks the whole set, rather than allowing partially converted actions to
ignore it. Legacy domains do not consume the controller. No existing profile
or real character data is modified.

The local runtime represents a factor already installed after the first
eligible global pass. Native first-frame pauses, custom-state transitions,
cross-actor writes, general global controllers, life-band thresholds and
dynamic writes require their own runtime/trace proof; this stage does not
claim to model the native opening scheduler or any of those mechanisms.
The report leaves native/core/Windows release verification false. The
original fixture, derived from the existing authored whole-import synthetic
CNS, is independently compiled and then loaded by BattleCore.

## Verification

- Python new source tests: valid ratios, strict rejection of the incomplete
  and ambiguous sources, explicit source ownership, complete linkage,
  archive revocation, policy conflict and legacy golden equality. Original
  source tests failed at the previously unsupported domain key.
- C# negative control removed only the generated fixture's emitted ratio:
  both mirror cases failed with HP 975 instead of 987. With the original
  generated ratio restored, actual root hits on standing, hitstun, and
  blockstun states verify HP 975/987/987 respectively, with checkpoints
  reproducing the event and state. Existing R19T-E guard chip tests remain.
- Full verification counts are recorded below.

- Same-host core comparison: base 5631 passing / 100 historical failures /
  5731 total; candidate 5633 passing / the same 100 historical missing
  fixture failures / 5733 total. Failure identity, message and normalized
  stack multisets match; two new cases pass, no test disappears.
- Focused core: 70/70. Final targeted Python: 51 passed, one existing
  optional private-fixture skip (52 collected). An extended registry and
  native-fixture compatibility run also passed 62 with one skip before the
  final stricter input checks; the final targeted rerun includes those checks.
- Godot Mono 4.7.2 SDK Debug build: 0 errors, one pre-existing nullable warning.
  Full public CI remains required. No private source archive or Windows
  release executable was run in this stage.
