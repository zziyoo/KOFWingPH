# R19C — proved source-authored first-tick AIR reset

Baseline: `7286a9bcc0747a8b6c38cb788321628fb593ecc7`.
A bounded new admission of original root actions; not arbitrary playback-head
inheritance and not a real character coverage receipt.

## Fixed native evidence

Reference is the same pinned Ikemen GO
[`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)
as G and the no-switch stage.

- [StateDef animation](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5438-L5444)
  explicitly distinguishes no-switch -1 from a nonnegative animation reset.
- [ChangeAnim.Run](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L6000-L6044)
  calls the same animation change operation with default player/element
  selection when no other selector is authored.
  [Char.changeAnim](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L5033-L5059)
  resolves the default local sprite and animation owner; negative -2 is an
  invisible-animation sentinel, not source AIR -2.
- [State entry](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6817-L6826)
  resets the state timer, not the old animation clock.
  [State initialization](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6958-L6979)
  gates hitpause and handles state-entry effect/sound cleanup.
  [Action phase](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12443-L12470)
  runs -1 then state init and current-state controllers.

Consequently, only an explicitly proved first local ChangeAnim at exactly
Time=0, following the bounded existing neutral CMD entry, supplies an
authored nonnegative animation reset before later body observations.
This is static source-semantic evidence plus production importer equality tests,
not a new full reference engine execution.

## Capability and boundaries

`_first_entry_animation` in `whole_registry.py` supports only the existing
unordered, no-object, no-source-neutral direct root CMD domain. It requires:

- omitted StateDef anim or literal -1;
- a literal supported StateDef head, no animation-dependent operands;
- a literal native-neutral CMD route with no extra route fields; no other
  literal or unresolved dynamic state-transfer owner that could enter here;
- as the **first** source controller, local ChangeAnim with one literal
  nonnegative value, exactly Time=0, standard pause eligibility, no extra
  selectors/fields and supported persistence.

The actual controller's selected AIR number is carried into a private
adapter input view. Its already-proved first reset is consumed once before
the existing attack/loop/finite adapters process all subsequent controllers.
The raw IR, real source controller and header are **not** replaced in the
source inventory. The report's `entryAnimation` records the source site,
actual action, omitted/-1 field origin and bounded proof rule.

Earlier observations/Null, conditional or later animation changes, custom
element/redirect, hitpause route, other possible source entry, source-neutral
return domain, object or ordered domains, unresolved AIR resources and
negative animation sentinels keep their rejection. The ordinary positive
header path is unchanged. This is not a mechanism that chooses a plausible
default animation or freezes a previous animation head.

## Acceptance

An original four-action fixture goes through the actual unified archive CLI:
two attacking actions, one looping movement and one finite nonattack.
Before this change, omission or -1 created four state-specific gaps. With
each actor's original first authored reset, generated fighter/binding exactly
equal the original four explicit-header actions, including their motion,
frame windows and attack payloads. The output still makes no Core/Windows
runtime claim. The raw source IR keeps the omitted/-1 headers and each actual
first controller. Counterexamples verify refusal before entrusting entry
animation to unproved paths, and refusal of an authored AIR -2 as a normal
executable action.

No resource or source data from the private archive is used. Historical G
metadata identified 39 non-object omitted-header states with some Time=0
ChangeAnim (36 having a static literal candidate); those counts are only
an upper-bound screening indicator, not proof of first-controller semantics,
neutral route eligibility, local generation or linkage. No new real data
coverage count is asserted.

Same-host old/new comparison used the exact registry base blob
`343a1cd3045ba65a3a2b5fd4c9fede697fc49040`: 83 collected in both, 81 passed,
2 historical authorized-real-archive skips, 0 failures/errors, identical test
IDs and outcomes. Five new tests passed. The baseline independently accepted
an authored AIR -2 as a normal action (the specific negative sentinel red
case); the candidate rejects it. Total local verification: **86 passes,
2 unchanged private-data skips**, no new failing or skipped tests.
