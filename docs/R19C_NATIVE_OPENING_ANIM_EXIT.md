# R19C — source animation-end opening exit and actual transfer receipt

Parent: `ab5a8fdc52bc3e723ed34598d2bee6f1ff075e67`.
The prior exact Time-literal opening transfer remains unchanged. This
stage admits the source's own finite-animation-end predicate, not an
invented static duration or a real-character completion.

## Native evidence and admission

Fixed reference
[Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0).
The `anim.go` Git blob is
`5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6`, with the actual native
[AnimTime at 615–617](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/anim.go#L615-L617)
using its current time minus total time, and
[Action at 915–958](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/anim.go#L915-L958)
presenting then advancing/wrapping its actual finite loop. The
[Char.animTime](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L5619-L5624)
call would return zero in the absence of an animation; that situation
is **not** admitted by this source-owned AIR proof. Existing fixed
native-function evidence for animation acquisition, resetting,
looping and timing is preserved in
[R19C implicit animation](R19C_IMPLICIT_ANIM_EVIDENCE.md). Existing
ChangeState sequencing and State 0 transfer anchors remain in
[R19C authored early exit](R19C_NATIVE_OPENING_EXIT.md).
These are fixed source-order anchors and previous native Animation
function tests, not a new full reference-engine match.

The existing explicit distinct source native opening exit domain now
also admits the single actual final controller
`trigger1=AnimTime=0; value=0; ctrl=0` with omitted animation
argument, no extra controller field or trigger clause. Its
independently owned source AIR must be finite and linked; no hold,
missing animation, alternative comparison, dynamic bound or
additional predicate is admitted. The source wire explicitly
sets `openingExitOnAnimEnd: true` and does **not** contain a
fabricated `openingExitTick`. The two exit kinds are mutually
exclusive. The report records the actual predicate and the
required native host; no released character is inferred.

## Runtime: transfer based on the post-controller current AIR

The same existing finite neutral controller evaluator prepares the
actual animation *after* all earlier source ChangeAnim and stationary
controllers in order. The animation-end predicate is evaluated at that
point using the current unadvanced control tick and owned AIR total.
A same-tick explicit ChangeAnim resets this clock; it may therefore
defer an otherwise imminent exit rather than trigger from the old
animation. When no exit occurs, the prepared AIR is advanced in the
shared commit path, without executing the controller body twice.
When exit occurs, its exact prepared animation cursor is transferred
to the actual State 0, whose Time=0 and one resulting draw run in the
same actor tick. State 0's explicit animation resets or its omitted
animation inherits in the same proven way as the previous time exit.

Unlike a Time-literal opening exit, the real frame depends on the
earlier source controller program. The immutable per-round schedule
binds the actual predicate kind for each root. When an animation-end
transfer happens, the target's actual neutral cursor records its
observed original State, transfer frame, original active animation and
control tick. Snapshot verification checks the associated host, seat,
actual State 0 entry, source state identity and bounded time. A restored
host additionally verifies the receipt's exact original AIR end through
the actual admitted opening program (a known non-end control tick is
rejected). A missing receipt before FIGHT cannot stand in for a real
dynamic transfer. The distinct format offset `20971520000` protects
the newly declared schedule kind; previous Time, distinct, direct and
normal snapshots omit the new fields. This is a structural/type/
authority and reproducible-next-step contract, not a claim that every
arbitrarily rewritten snapshot carries cryptographically authentic
history.

If FIGHT occurs before the source's dynamic condition, the existing
authoritative FIGHT transfer takes place, with no fabricated early
receipt. If the source has already reached State 0, the existing
control-restoration boundary does not restart it. The host's existing
stationary/no-source-freeze/no-object/owned-variable restrictions
remain unchanged.

## Actual original evidence

Source red came from the real previous Time-literal-only gate on the
original AnimTime=0 site. After actual source generation, the prior
core refused the actual openingExitOnAnimEnd field on either selected
seat. Positive original source fixtures admit the exact finite
predicate. Negative original controls reject AnimTime=-1, the
inequality comparison, dynamic value, and extra conjunct.

The two mirrored actual match runs use original initial states
1701 and 1719. Both animations are finite with actual loops:
- The first actor changes its AIR at Time=2, reaches the new AIR's
  real end at logic frame 6, then transfers to actual State 0 with
  the first inherited draw at loop element tick 2 (not 1 tick later).
- The other actor changes animation at the old AIR's AnimTime=0,
  immediately before the exit controller. The reset prevents the
  old-clock exit at frame 4; its new AIR instead ends at frame 8,
  with the actual same-tick target draw at tick 2. Neither trigger is
  determined by a stored frame threshold.

Both loops commit 70 first-round and 11 second-round logic frames
and restore each next-step byte-for-byte from the real match.
The source match GameTime is 70 at round two. During the first
ten pre-fight frames the real match timer remains 60. At FIGHT
both actual early entries persist unchanged. One test edits the
observed raw clock from exact end 4 to non-end 3 and the restored
plan refuses it; removing the required actual receipt is also
rejected. Further actual tests exercise a target's explicit AIR
header, a five-tick opening whose FIGHT occurs before either
condition, and contradictory/false typed source wire admission.

Same-host complete core run: **5344/5444 passing**, vs immediate
parent 5340/5440; exactly four new passing theory/test instances,
no removed cases and no skips. All 100 historical failures have
exactly matching test IDs, normalized failure text and project
stack frames; they require absent historical generated/private
fixtures and are not counted as successes. The native-entry,
identity, palette, native opening and authored exit focused core
suite was **18/18**. The real importer dependency suite was
**58/58** vs the same previous 56/56: two new passed tests,
no skips/errors/removed IDs.

Actual isolated **Godot 4.7.2 Mono Linux headless** exercised
its authored root sprite/material/effect path. The new case
reported four root colors, three independent opening effects,
two colored owner effects, 71 byte-identical restored steps,
GameTime=70 at round two, ten opening ticks, initial authored
states 1701/1719 and observed animation-end transitions 6/8.
Four earlier actual controls re-ran successfully: Time-literal
exit (2/0), distinct opening without early exit, direct actual
State 0 opening (all 66 restores, GameTime=65), and legacy
ctrl=1 (61 restores, GameTime=60, no native intro). None of these
headless checks claims physical screen pixels or Windows/Vulkan.

## Remaining scope

The actual time and AnimTime end exits share one existing finite
source controller/runtime. This is still one stationary initial
opening state and literal target 0, rather than a native 190
branch graph. Multiple ordered source state targets, native root
VarRandom/identity decision branches, other presentation/physical
controllers, and real State 0 Turn/death transfer require separate
actual proofs. No private original package or Windows/Vulkan was
run; the last authorized complete real-character dependency counts
remain unchanged. The main branch, formal run package, settings
and hidden roster remain untouched.
