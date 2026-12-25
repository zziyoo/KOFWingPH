# R19C — native root palette immutable identity and ordinary topology

Parent: `f4f624d163925a52e84f0f76056c2a09c9d0b7fc`.

## Source contract and evidence

This is an extension of the independently proved native root/global local
PalFX domain, not general enemy selection, identity strings, team battles,
or positive-state opening control. Fixed reference: Ikemen GO
[`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0).
The reference's char.go blob is `82c17cfd35a9a404979b97f0aa708b10a441e837`,
bytecode.go `f8e6981c11a59f191220192473ba185c3e5bb9f1`, compiler.go
`d83faf938e32869c1da03ee37be7405e14140a58` (locally verified).

- `Char.enemy(n)` and `isEnemyOf` select eligible enemy root players by
  slot, not by geometric nearness ([char.go 5443–5464, 5521–5540](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L5443-L5464)).
  Disabled, neutral/same-team and standby roots are excluded; this test is
  not the separate P2 selection and does not exclude just a KO'd root.
  `numEnemy` uses that same eligible root set ([6017–6028](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6017-L6028)).
- `NumEnemy` is a bare numeric source trigger; `TeamMode` reads the source
  side's actual mode ([bytecode.go 2635, 2702–2717](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L2702-L2717)).
  The fixed compiler accepts direct unquoted mode names single/simul/turns/tag
  ([compiler.go 3406, 4217–4240](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L4217-L4240)).
- The immutable DEF name/author provider uses the previously proved bounded
  case-insensitive source identity predicate, not the display name or
  character ID. Exact local and `Enemy`/`Enemy(0)` name/author comparisons
  may now occur in actual source-native -2 palette conditions. A peer
  identity dependency stays unresolved until roster binding; no standalone
  completed character is claimed. A valid identity literal that does not
  match returns false; a missing actual provider still refuses admission.

`rootteammode` is a typed boolean comparison, not a general string value;
`sourceenemycount` is a typed numeric observation. Only the native palette
condition lowers these exact source shapes. The actual ordinary MatchSession
host supplies authoritative `TeamRoundAges`; it is not inferred from a
standalone round number or from two merely active seats of a team battle.
It supplies the `single` mode and its actual two root slots (enemy count
from the root collection, without a health-based filter). A missing host
refuses the simulation at construction, including after checkpoint restore.
The separate native 5900 P2 lookup still has its own proof; there is no new
P2/EnemyNear/dynamic selector, quoted mode enum, count call syntax, arbitrary
mutable bank identity, team switch, or training license. Other runtime
expression consumers cannot borrow the native palette grammar. No new
snapshot field is needed: the exact guarded scope and identity participate
in the existing plan fingerprint and all evaluation depends on the bound
ordinary host and committed root state.

## Actual acceptance

The original source fixture includes two distinct DEF identity providers,
source-authored color and independent screen effects. No private character
identity values or archive contents are used. Before the change its actual
unified import failed the pre-entry observer gate and TeamMode expression;
two separate diagnostic wire tests failed the old identity and topology
validators. The actual positive import now uses the same pipeline without
wire insertion, and preserves the peer dependency in its report. Eleven
negative source fixtures reject disabled identity opt-in, P2Name,
EnemyNear, second enemy, dynamic string, ambiguous unquoted literal,
NumEnemy(), quoted mode, ordered mode comparison, missing DEF author and a
native mutable bank using the palette mode grammar. Original source tests
**2/2** pass. The separate runtime wire tests verify host and provider
refusals and an invalid mode or native bank use. Actual source-generated
core tests cover both seat orders, true and false same-frame color,
case-insensitive authored identity with a real mismatching peer,
false TeamMode/NumEnemy, independent effect continuity and five consecutive
checkpoint steps. Targeted actual core acceptance **18/18**, including seven
new executions and the prior ordinary/native identity and native palette
controls. No new rendering mechanism was introduced; no Windows/Vulkan
or actual private character closure is claimed.

## Complete same-host core regression

Exact published parent f4f624d versus candidate on the same cloud .NET
8.0.419 host and the same public fixture subset: **5419 collected / 5319
passed / 100 failed → 5426 collected / 5326 passed / 100 failed**. Every
historical failure has exactly the same test name, normalized exception
message, and attributable project stack; they agree with the previously
recorded missing private generated-character profile/manifest set, not new
logic failures. Full test result display-name/outcome multiplicities are
preserved (some existing theory rows share truncated display names). No
removed or skipped tests; precisely the seven new executions passed. This
is not a claim that the 100 unavailable private-asset tests passed. The
unchanged complete CI gate is still needed; no CI threshold or test list
changed.

Exact same-host focused Python suite: **34/34 → 36/36**, identical
old test identities/outcomes, two new source tests, no skips, failures,
errors or expected failures. The temporary cloud attachment loss interrupted
an earlier candidate run; the above results come from the completed reruns,
not the interrupted logs.
