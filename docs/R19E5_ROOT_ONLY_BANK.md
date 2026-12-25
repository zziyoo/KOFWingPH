# R19-E5: authored root-only integer bank

Baseline: `0d293595e7dcbb30b50a89c1c9201a5d4f8f1761` (E4, CI #101 passed).
Experimental source import only; no roster, formal package, release, main, or
CloneZero implementation-branch change.

## Scope and contract

A genuine source fighter with no own Helpers should not need a fabricated
Helper to supply a program for the existing ordered integer global bank.
The explicit v2 `sourceObjects.rootOnly: true` domain selects this narrow
case. It requires a real authored root neutral program, a declared and
written integer bank, and closed authored root moves. The emitted sidecar
carries `rootOnly: true` with empty definitions, spawn rules and object
command routes. Legacy unmarked v2 still requires an actual supported creator.

The runtime selects the actual seat's authored neutral program for global
operand validation/evaluation; it does not install an invented object.
Only same-seat owned integer cells, basic pure predicates and arithmetic
are admitted in the global bank. The -2 copy order, per-controller HitPause
permission, full-pause clock, command guards and neutral consumers are
unchanged. The marker is omitted when false in the legacy fingerprint.
Two root-only seats, or one root-only seat and a plain opponent, are
supported; mixing this first domain with an object sidecar is rejected.
Native entry/opening/winner adapters, palettes, floating banks, foreign
and object predicates, object effects, target transfers, projectiles,
captures, throws and other unproved action families are not inferred.
The compiler refuses publication on any remaining gap. The loader and
runtime validate the domain independently.

## Original authored fixture and regressions

- `tools/MugenImporter/tests/test_r19e5_root_only.py`: independent original
  Lantern-derived root-only CNS/AIR/CMD fixture, with no Helper creator or
  Helper body, real root state 17, two authored actions 410/411, and integer
  slots 20/30/31/32/33. Copies before/after a real writer feed the real CMD
  guard and dynamic HitDef. The fixture compiles without gaps; this is not
  a claim about an imported proprietary source fighter.
- Negative compiler cases include absent/false marker, actual Helper,
  NumHelper, Explod, PalFX, unowned slot, missing neutral consumer,
  foreign predicate, float/entry/object domain mixtures.
- `tests/BattleCore.Tests/R19E5RootOnlyTests.cs`: 21 cases consume real
  compiler output, not a hand-authored mock sidecar. Both seats, ordered
  copies/command routing, neutral animations, HitPause/SuperPause,
  actual hit/guard/whiff (9/1/0 damage), recovery, no spawned objects or
  allocator advances, checkpoint restoration and byte-identical next
  frame replay, native round retention and rematch reset. Direct
  construction, loader malformed plans, and mixed domain rejection.
- Red evidence: before implementation the actual compiler fixture
  rejected an unsupported domain/no creator; five positive C# cases
  failed with the unsupported marker. The focused tests turned green.
- Broad local regression: 38 Python tests, 107 BattleCore tests, zero
  failures/skips; this subsumes the focused 3 Python methods (including
  negative subcases) and 21 C# cases. The full CI is separate.
- Legacy differential: built baseline and candidate BattleCore from the
  same exact E4 source files (restoring the four changed C# files for
  baseline). Both consumed the same original E4 generated sidecar. Each
  seat executed an approach-free 37-snapshot sequence with a light-punch
  input at frame 4. SHA-256 of each checkpoint was compared, including
  the plan fingerprint. All 74 hashes matched byte-for-byte. The newline
  delimited seat:tick:checkpoint-SHA256 trace SHA-256 was
  `847b0c5fd891950b4b96f5649a2916493eb8c26933ddba0402e0cf9702e77d7e`
  in both builds.

## Actual five-source coverage: no false promotion

Re-ran the registered compile-only matrix against the five authorized
archives, with archive/DEF/policy/domain digest verification. The compiler
fingerprint was
`602eec3128e9ea60da7f441f704602ae70dc18c0aea0b5086113fe981ff4420a`.
All 14 actual case rows (standard 5, ordered 5, neutral 4) are exactly
equal to E4's corresponding rows. No whole-source link, runtime-verified
source fighter or release acceptance is claimed.

| Source case | Standard gaps | Ordered gaps | Neutral gaps | Parsed Helper controller sites |
|---|---:|---:|---:|---:|
| Terry98 | 1084 | 1455 | 1082 | 51 |
| CloneZero2000 | 451 | 671 | 451 | 7 |
| KyoOrochiType | 379 | 535 | not registered | 9 |
| Rugal2002 | 861 | 1238 | 861 | 17 |
| Krizalid | 334 | 594 | 334 | 7 |

The Helper counts are read-only source inventory counts, not executed or
supported sites. All five measured input corpora contain actual Helper
controllers; forcing them into the root-only domain would be wrong.
Protected source content is not included. See the three
[r19-e5-five-case](r19-e5-five-case/) receipts for safe digest and coverage
rows. Future gates include the source -3/-2/-1 ownership and execution
order, broader object semantics, actual state dependencies, native
authoritative runtime verification and presentation/release integration.
