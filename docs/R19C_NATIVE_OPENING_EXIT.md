# R19C — actual authored early opening exit, preserving one AIR tick

Parent: `347707967017107f2eb73786a060a53df97576bf`.
This stage expands the already proved distinct native opening state, not
the real 190 selector graph.

## Fixed reference and precise source scope

The fixed public reference is still
[Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0).
The relevant original source blobs are `char.go`
`82c17cfd35a9a404979b97f0aa708b10a441e837` and `bytecode.go`
`f8e6981c11a59f191220192473ba185c3e5bb9f1`.
The source-order anchors are static, not a full reference-engine match:

- [ChangeState.Run](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5705-L5743)
  initializes the omitted animation parameter to -1, then requests the
  actual value and ctrl. The current own-actor controller sequence ends
  unless an additional continue behavior was authored.
- [Char.changeStateEx / stateChange2](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6958-L7012)
  applies an explicit animation parameter only when not -1, updates
  control, performs the actual state change and runs the new state
  definition/body in the same current-state action pass. The old
  special autoturn path requires true existing control; this opening
  subset proves ctrl is false. Cleanup of remove-on-state Explods and
  stopped sound channels is not fabricated: the current opening
  effect controller scope rejects remove-on-change flags, and the
  stationary entry/opening source program does not admit sound
  producers or stop-on-state sound behavior.
- [Existing native StateDef/animation proof](R19C_IMPLICIT_ANIM_EVIDENCE.md)
  distinguishes a carried AIR pointer and its time from an explicit
  header assignment restarting even a same-ID animation.
  [Actual FIGHT boundary](R19C_NATIVE_OPENING_STATE.md) already proves
  State 0 should not be forced again if the actor has reached it itself.

The source opt-in `nativeOpeningExit: true` requires an independently
owned distinct native opening state, otherwise the previous strict
gate stays unchanged. The extension admits precisely one final
`ChangeState` in that actual state:
`trigger1=Time=N`, bounded nonnegative integer N (0..3600),
literal `value=0`, `ctrl=0`, no other field or trigger entry.
All preceding actual controller rows are lowered with the existing
finite stationary neutral program, in source order. No intermediate,
multiple, dynamic or ctrl-granting transfers are admitted. The previous
unmarked early-transfer fixture remains rejected. The source plan
records the exact authored time and an actual dependency edge into
State 0. It does not report a standalone complete fighter.

## Actual runtime and clock ownership

The finite native root-neutral controller evaluation now explicitly
separates the prepared current AIR (after the existing ordered
ChangeAnim/zero-motion controllers) from its one actual advancement.
On the declared Time tick, the same existing evaluator runs the prior
source rows before the transfer. A no-switch State 0 receives this
**prepared, not advanced** cursor, including a same-frame fresh AIR
from ChangeAnim. An explicitly assigned State 0 animation restarts.
The real target Time=0 controllers execute in the same logical step
and its one resulting AIR sample advances; there is no extra old-state
draw or lost target tick.

Control remains false while the authoritative opening is still active.
The early arrival runs the actual State 0 on subsequent pre-fight ticks;
at FIGHT it is not re-entered. A later declared Time (outside the
opening) does not run prematurely; the previously validated actual
host then performs the real State 0 control-boundary transition if
the root is still in its distinct opening state. Existing input
recognition and ordinary gameplay still own the post-FIGHT step.

The retained schedule stores each root's actual declared exit time
when present, separate from its initial distinct state number and
host durations. During the opening, the expected state and EntryFrame
are deterministically derived per seat from the authored clock.
The independent long-format offset `10485760000` protects the new
schedule fields. Older direct, distinct without early exit, and
ordinary no-host schedules omit the fields and retain their format.
Invalid timing, missing actual intro owner, forged cursor and
mismatched schedule do not silently map to State 0.

## Actual original red/green evidence

The prior source registry explicitly refused the new domain field.
After the original source plan linked, the old core rejected
`openingExitTick` in both fixture orderings. These are actual
fail-before cases, not a missing-reference simulation.

Source cases: the original positive variants are Time=0, Time=2,
Time=20 (later than the five actual pre-fight ticks), and separate
explicit standing animation. The five negative variants reject
no exit, ctrl=1, dynamic time, dynamic target, or a nonfinal exit
controller. The actual authored prefix is retained in the wire,
not removed by the transfer lowering.

BattleCore original dual mirrored cases commit 65 first-round ticks
and six second-round ticks, compare each independently restored
next-step byte to the actual match (71 per ordering), and distinguish
the two actors' entry frames and authored AIR. One root exits at
Time=0, the other at Time=2 after its actual ChangeAnim to a
different AIR; its State 0 first draw remains element tick 0,
not 1. FIGHT does not restart either root. The separate late/explicit
pair proves an authored later exit is not forced early, the other
root's explicit State 0 header restarts on actual pre-fight exit,
and an actual late buffered input still starts its gameplay move
at the first playable tick. Altered schedule, state and out-of-range
expiry/owner values are rejected by existing structural gates
and the new typed timing check.

Final full cloud BattleCore (same .NET 8.0.419 host and existing public
fixture set): **5440 collected, 5340 passed, 100 historical fixture
failures, zero skipped** against the preceding actual
`347707967017107f2eb73786a060a53df97576bf` full receipt
(5436 / 5336 / 100 / 0). The full multiset of test names/outcomes was
compared; all 100 failure names, normalized error messages and project
stack frames match exactly, four new tests passed and none were removed.
The targeted native matrix is **14/14**. The same-host importer
dependency collection is **54 → 56 passed**, no removed test or skip,
no failure, error, or expected failure. The two added source methods
exercise four positive and five negative authored variants.

Actual pinned Linux Godot Mono 4.7.2 (`ed1daf0bf`, headless) built the
current core and presentation code and ran the two original generated
roots at actual opening states 1701 / 1719, authored exit times 2 / 0:
four root-color samples, three independent screen effect samples
(two overlapping a colored owner), 66 restored presentation samples
and second-round GameTime 65. Actual imported AIR sprites were visible
during the opening and first live tick, and the real shader values and
independent effect nodes were checked. The new assembly also reran all
three previous native visual controls: distinct openings without source
exits (1701/1719), direct State 0 opening (0/0) and immediately playable
legacy entry (17/17) retained their previous 4/3/2 sample counts and
66/66/61 restore counts, GameTime 65/65/60. No pixel-level renderer,
Windows, original engine full match or production menu integration is
claimed.

## Remaining scope

This is the exact time-literal exit to real State 0 for one stationary
opening state per root. The true native 190's ordered VarRandom,
identity predicates and intermediate multiple positive states have not
been opened by this feature. Dynamic exit time/AnimTime and the
whole source graph need their own runtime proof; source state 0 Turn
and death transition also remain actual outstanding behavior.
Continue with proved finite animation-time transitions and ordered
root decision dependency, not by declaring 190 independently linked.
No private input was reread, no Windows/Vulkan or full original
engine was run, and no formal package, main, player setting, or hidden
roster is changed.
