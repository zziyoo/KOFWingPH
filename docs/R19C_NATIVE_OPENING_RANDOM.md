# R19C — actual initial native opening VarRandom

Parent: `9ae41949c25099f1b2a5f675e318d89e2b69c2b0`.

This stage connects the already-proved literal source VarRandom
controller to the real opening-state execution host. It does
not choose a source action at import time, seed a separate RNG, or
claim the original Terry chooser has completely linked.

## Source and runtime scope

The fixed reference engine is
[Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0).
Existing real function-level evidence in
[R19F59C4C2](R19F59C4C2_NATIVE_RUNTIME.md) validates the pinned
VarRandom.Run and RandI, 102 operand cases/26,112 observations,
including singleton, reversed, signed and zero-origin cases. This
stage reuses that arithmetic and shared stream, rather than
implementing another random generator or claiming a new complete
reference-engine match.

The explicitly owned distinct initial native opening domain may
declare `nativeOpeningOwnRandom: true`. Only exact Time=0 own
integer literal VarRandom with the existing native default/one- or
two-endpoint range semantics, normal persistence and no
ignorehitpause override is admitted. Dynamic indices/ranges,
redirected writes, float slots, nonentry time predicates, and
unproved owners are rejected. The source emits the existing
`varset` with `randomrange` expression, preserving each ordered
controller site, and an explicit `openingOwnRandom` marker only
in the actual initial source body. It never supplies a sampled
integer to the compiler. General standing State 0, ordinary
source actions and the separately proved opening successor keep
their existing execution and admission rules.

The root variable slot and all literal reachable endpoint ranges
are discovered before global/positive-state consumers lower their
bounds. Discovered random ranges are unioned with real birth and
other authored writers in the existing root range inventory.
No arbitrary full-int32 bound, guessed initial value or static
random result is introduced. All other ownership and dependency
checks remain enabled.

At actual native opening entry, the shared transaction-local
`SourceRandomFrame` used by all existing source consumers advances
for each eligible VarRandom in controller order. The initialized
seat's own cloned root-bank transaction receives the resulting
write. Later source ChangeAnim and other already admitted
controllers read that same updated bank during that actor tick.
The two seat banks remain separate. The completed source opening
frame records both actual banks and the shared RNG position; no
caller-visible snapshot is mutated. This is bounded to the admitted
stationary pre-fight lane with no active object births; the underlying
global controller budget also charges the new writes.

Match construction recognizes this consumer even when no explicit
replay seed is supplied. The existing fresh-match entropy-backed
stream and cross-round carry apply; fixed-seed playback can restore
the same committed source state using another simulator with a
different constructor seed. No changes to the wire format were
needed beyond the already existing shared RNG and root-bank
envelopes; the complete source-plan identity binds the new actual
controller program.

## Actual red/green and defect found

The original source hit the missing explicit domain gate. The
unchanged runtime refused the generated actual initial program's new
field. After wiring the shared evaluator, **both actual match
orientations and the actual isolated Godot host failed with the
existing OutOfBounds gate**. The exact generated AST had
var(17) range [0,0], whereas the source VarRandom was a literal
0..2 writer. The existing root range collector had only inventoried
5900 and -2 writes and emitted the wrong bound for later reads.
A new direct AST assertion reproduced that [0,0] output. Moving
the exact source random endpoint proof into pre-lowering range
discovery corrected that bound to [0,2]; the ordinary runtime guard
remains enabled. No test or check was relaxed to accommodate the
new value.

The original source positives use two ordered Time=0 own integer
draws, one choice range 0..2 and one singleton 5..5. Mirrored seats
use the shared sequence from origin 1:

- Round one: four draws; seat 0 choice 0, seat 1 choice 2,
  both singleton values 5, committed seed 984943658. Their actual
  same-tick AIRs differ (9902 and 9900 respectively).
- Round two: cumulative eight draws; seat 0 choice 1, seat 1
  choice 0, committed seed 1457850878. Both immediately present
  9902. No repeated draw occurs in later opening ticks, in the
  actual positive successor or after FIGHT.
- Both mirrored actual rounds individually serialize and replay
  70 first-round and 11 second-round frames byte-for-byte.
  The additional match without an explicit replay seed initializes
  the actual match stream and consumes four draws at first entry.
  Missing marker, invalid owned slot and attempting to put the
  initial-only random controller into the positive successor
  are rejected.

Source negative controls independently reject no opt-in, dynamic
range, dynamic target slot, redirected write, nonentry time guard
and ignorehitpause override. The same root random arithmetic
continues to serve existing ordinary root actions and objects.

Complete same-host core: **5350/5450** passing versus the immediate
parent 5347/5447. Exactly three new passing instances, no removed
tests or skips. All 100 historical missing-generated/private-fixture
failures match their test names, normalized errors and project
stack frames. The native opening/shared RNG focused core regression
is **40/40**. Scoped importer dependency suite **62/62** versus
60/60, two added cases and no skips, errors or removed cases; the
separate original ordinary root and Helper VarRandom/shared RNG
import suite **6/6** is unchanged.

Actual isolated Godot **4.7.2 Mono Linux headless** exercises the real
authored sprite/material/effect path: four root colors, three
independent opening effects, two colored owner effects, 71 restored
presentation steps, GameTime=70 at the second round, initial authored
states 1701/1719, successor transitions to 1733/1747 at 2/6 actual
logic frames and eight committed draws across the two rounds.
The actual two different AIRs due to the same-tick RNG reads and the
second-round owned values were checked in the host. All six earlier
actual modes were rerun successfully: positive successors (71
restores), two animation-end exits (71 restores), Time exits,
distinct and direct native opening (each 66 restores), legacy ctrl=1
(61 restores). Their original zero source-RNG draw counts are
unchanged. These are generated original assets and actual Linux
headless Node/material checks; no physical screen pixel or
Windows/Vulkan claim. Reproduce with the existing isolated build
flag and `tools/R19F/cloud_root_palette_projection.py --native-opening-random`.

## Remaining scope

The first actual opening state can now execute its own source
literal VarRandom and read it in the same actor frame. The
original 190 additionally needs its exact stationary entry
semantics, ordered competing guarded destinations (including
immutable opponent identities), later source-controlled exits,
potential other controllers/state dependencies and an authorized
same-input real corpus recheck. No private original archive or
Windows/Vulkan execution was performed; real-character acceptance
counts are unchanged. No formal package, main, roster or user
settings were modified.
