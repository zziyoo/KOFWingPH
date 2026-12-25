# R19C — one authored positive opening-to-opening transfer

Parent: `2f44e09eaaeffa8de1a9062161ded9747f408350`.

The previous host had only the distinct initial state and target State 0.
This stage proves the source's own stationary positive successor, executed
inside the real pre-fight scheduler. It is not a new synthetic opening
script, an alias for State 0, or a claim that the original Terry has
linked. The selector's range of possible destinations and later
source-controlled State 0 exits remain separate future work.

## Source admission and references

The fixed reference engine is
[Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0).
Retain the same actual state transition/state time and animation order
anchors described in
[R19C authored early exit](R19C_NATIVE_OPENING_EXIT.md),
[implicit animation](R19C_IMPLICIT_ANIM_EVIDENCE.md), and
[animation end](R19C_NATIVE_OPENING_ANIM_EXIT.md). The actual native
ChangeState target is a state owned by that actor; its omitted AIR
inherits and explicit AIR restarts. The existing native FIGHT control
boundary executes the real State 0 for a root still in a different state.
These are fixed source anchors and prior function-level clock tests;
we have not run a complete reference-engine match.

The domain can explicitly request `nativeOpeningSuccessor: true`
only with the existing authored opening exit mechanism. The exact
final source controller's literal target, not a policy-supplied
number, discovers the successor. The target is a distinct positive,
non-bootstrap authored root StateDef with one source owner, not a
Helper/object, duplicate, recursive cycle or other incoming
transfer. Both independently lowered bodies use the existing
stationary neutral controller program and exact finite owned AIR.
The second body may retain the predecessor's actual AIR; the combined
AIR closure is checked and packed through the same source asset path.
No active control effect is thrown away. The successor may not have
other input/control, unproved motion, extra presentation behavior or
a further source transition in this stage.

The resulting source wire contains the actual `openingSuccessor`
program, separate from the initial program. The coverage report
records both locally generated state IDs, an intra-archive
dependency assessment and its still-required actual opening host.
It does not label either a released or a final linked character.

## Runtime and replay boundary

The authoritative host uses the same existing finite controller
preparation, literal Time or post-controller AnimTime=0 transfer,
shared AIR advance, and root-owned variable bank. After successful
transfer the target's own Time=0 controls execute before the one AIR
draw, and the target body is advanced on following ticks rather than
repeating the predecessor's exit condition. For an explicit target
header the new animation begins at tick 0. For an omitted header,
the exact current post-controller AIR clock is transferred. Two
different actual source states can coexist across seats.

The snapshot schedule includes the independently bound positive
destination; old State 0-only schedules omit this field. Its distinct
format offset is `41943040000`. Static Time exits have an immutable
expected state and entry frame; dynamic exits require the same
actual predecessor AIR-end receipt (now attached to the actual
positive target). The source plan validates the linked target's
finite source AIR, integer-bank ownership and distinct identity.
The schedule and actual current state are checked against the same
authoritative round and seat. Non-end receipts are rejected by the
restored plan, and missing dynamic receipts are rejected before
FIGHT. FIGHT still enters actual State 0, retiring the nonzero cursor
and its early-transfer receipt. If it happens before the source
predicate, it transfers directly from the original state instead
of executing a fabricated successor.

## Original test evidence

The previous source compiler refused the new explicit domain.
After independently generating the original source pair, the
unchanged runtime failed on all three new test instances with
`Unsupported field: openingSuccessor`. No runtime stub was added to
make the red path pass.

- Amber chooses 1701 at native opening, executes its own earlier
  ChangeAnim and actual Time=2 transfer to 1733. The target has no
  explicit anim in its header. Its first visible animation is therefore
  9902/tick 0; its own Time=1 later assigns 9901/tick 0.
- Cobalt chooses 1719 and executes a different exact AnimTime=0
  transfer at logic frame 6 to 1747. Its target header explicitly
  selects 9900 and the first draw is tick 0; its Time=1 assigns
  9901. The observed predecessor AIR is 9902, raw end 4.
- Across both mirrored seat orderings, 70 first-round and 11 second
  round steps are individually serialized and replayed byte-for-byte.
  The pre-FIGHT timer stays 60, first playable entry to State 0 is
  at frame 10 and second-round match GameTime is 70. A forged non-end
  receipt and missing required receipt are rejected. A shorter two-tick
  opening bypasses both untriggered source successors at FIGHT.
- Original source negative matrices reject unasserted successorship,
  missing target, cycle, independent incoming owner, movement,
  and ctrl=1 headers. Both positive source cases have actual generated
  second bodies and no explicit gaps.

Complete same-host core: **5347/5447** passing, versus 5344/5444
in the immediate parent. Three new passing instances, zero removed
tests or skips. All 100 historical missing-generated/private-fixture
failures match name, normalized error and project stack. Native
opening/identity focused regression: **27/27**. Scoped importer
dependency regression: **60/60** versus 58/58 with two new passing
test identities, no skips/errors or removed cases.

Actual isolated **Godot 4.7.2 Mono Linux headless** exercised the
authored root sprite/material and independent source effect path:
initial states 1701/1719, target states 1733/1747, transfer frames
2 and 6 (the second was animation-end), four root-color samples,
three independent opening-effect samples, two colored-owner
effect samples, 71 checkpoint-restored presentation steps,
ten actual opening ticks and GameTime=70 at the second round.
Five earlier original controls all reran successfully: both
AnimTime=0 exits (6/8, 71 restores), static Time exits (2/0),
distinct opening without early exit, direct actual State 0
opening (each 66 restores), and legacy ctrl=1 (61 restores).
No screen pixels or Windows/Vulkan behavior are inferred.

## Remaining bounds

Only one closed positive successor is admitted per initial state,
with one final literal Time/AnimTime predicate. True initial-state
own VarRandom/identity/ordered competing destinations, bounded
multi-state continuation with a source-authored return to State 0,
and other proven source controllers still require runtime work.
The original 190/191–195 are not counted as eligible/linked from
these original fixtures. No private source package, Windows/Vulkan,
formal package, roster, user settings or main were touched.
