# R19C — actual ordered competing native opening state branches

Parent: `6de26c7376e56a10c0834022f91c2b397129a880`.

This stage runs an actual final source-ordered ChangeState sequence
with several independently linked positive destinations, in the
same native opening host as prior single-successor and shared RNG
work. It does not collapse source states into placeholders,
choose their first branch at import time, or mark a private
real character complete.

## Fixed reference and admitted source shape

Pinned reference
[Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0).
The exact `bytecode.go` Git blob
`f8e6981c11a59f191220192473ba185c3e5bb9f1`,
[changeState.Run](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5716-L5744),
defaults stop to the same actor and ctrl to -1; a successful
ordinary own ChangeState stops subsequent controller evaluation.
The exact `char.go` Git blob
`82c17cfd35a9a404979b97f0aa708b10a441e837`,
[changeStateEx](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6981-L7016),
changes ctrl only when nonnegative and executes the owned
target state entry within the same actor phase. The initial
actual opening retains ctrl=0, therefore omitted ctrl or
explicit -1 retains that state; explicit 0 also does. The
source target bodies cannot introduce a competing ctrl header.
Earlier fixed-state and AIR evidence remains in
[R19C native opening](R19C_NATIVE_OPENING_STATE.md). These
are checked source-function anchors, not a claim of a full
reference-engine match.

An explicit `nativeOpeningBranches: true` opt-in admits a
distinct initial state with a final contiguous sequence of
2–16 ordinary own stopping ChangeState controllers, all with
the same mandatory literal Time, additional already proved
same-seat integer predicates, and 2–8 actual distinct positive
destination bodies. Earlier nonterminal source controllers
run in their real order. Redirected destinations, continue,
nonliteral or cyclic targets, missing/ambiguous bodies,
external incoming owners, nonentry control changes, different
branch times, unknown predicates and trailing controls remain
rejected. No fallback is inserted when every condition is
false. All target bodies and combined finite authored AIR
must close successfully before the complete branch table enters
the isolated config. The domain is mutually exclusive with the
previous single-exit policy. Source coverage lists actual
locally generated state IDs and ordered target IDs, while retaining
the required native host and non-release gates.

## Runtime and snapshot proof

At the actual initial Time boundary the host prepares the
existing controller body, including its actual same-tick native
VarRandom and AIR writes. It then uses the existing typed
expression evaluator over the same own root bank. Branch rows
are charged to the existing controller budget and evaluated in
their authored order; the first true row is the only transfer.
Its actual independently owned target executes Time=0 before
the one AIR draw. An omitted target anim inherits the exact
unadvanced prepared AIR and an explicit target header restarts
it. If every branch is false, the prepared original state
advances normally and its later actual controls continue to run.
Subsequent state ticks do not re-evaluate the initial branch
boundary or redraw random choice. FIGHT enters actual State 0
from whichever positive state is active; the normal bank,
input, timer and presentation paths remain in place.

The authoritative timeline records each branch table's bounded
clock/count under a distinct additive checkpoint-format flag
`83886080000`; old schedules with no branch table omit these.
The observation stores actual initial/selected state, entry
frame, first eligible branch index (or -1 for no match) and the
precise immutable same-seat integer operands. A restore verifies
the source plan, exact clock, owned targets and first eligible
branch in the actual ordered table; missing/competing receipts,
unproved values and substituted targets are rejected.

A strengthened actual red showed that changing a recorded 2 to
1 would still choose the same first branch and was therefore
accepted by a choice-only check. On the immediate committed
frame the new invariant additionally verifies the observation
against that seat's actual committed bank before later source
globals can write it. Both mirrored red tests now reject this
substitution. Later frames still validate the observed decision
and exact source table without claiming cryptographically
authenticated history. Positive target bodies in this scope
cannot write root integers, so the immediate comparison follows
the actual controller domain rather than imposing false state.

## Original red and green

The preceding source compiler rejected the new explicit domain;
the unchanged runtime rejected actual generated branch configs
with the unsupported openingBranches field on the two mirrored
and no-match match paths. Original source positive cases
generate three actual state bodies for each initial/alternative
pair; the no-match fixture generates the same complete
alternatives without pretending a branch was selected. Seven
independent source negatives cover missing opt-in, different
times, dynamic target, later controller, ctrl=1, missing
target, and extra incoming owner.

- Amber initial state 1701 chooses at Time 0. Its earlier
  source VarRandom has already written the own-bank value;
  targets are 1733 (inherited AIR) and 1751 (explicit AIR).
- Cobalt initial state 1719 chooses at Time 1. Its targets are
  1747 and 1767 (distinct explicit target AIR). In both tables
  the two guards overlap for 1 and 2; first site must win.
- Origin-1 actual match gives seat values 0 and 2 on round one,
  1 and 0 on round two. Mirroring the source actors changes
  their actual target states without altering the shared
  draw sequence. The two seat-order tests replay 70 first-round
  and 11 second-round frames byte-for-byte; 4 then 8 total
  draws, no repeat during intermediate ticks, and FIGHT exactly
  at frame 10. Real no-match remains in its original state
  through the full opening, runs its real Time=2 ChangeAnim,
  and survives 11 restored steps; earlier FIGHT does not
  fabricate an untriggered successor.
- The actual higher-priority branch, wrong bank/target,
  same-branch-but-different immediate bank, out-of-range bank,
  missing receipt, changed native clock and invalid source wire
  are covered by the new tests. No controller or assertion
  is relaxed to accept an incorrect result.

Complete same-host core: **5354/5454** passing versus 5350/5450
in the immediate parent. Four new passing instances, no removed
tests or skips. All 100 historical missing-generated/private-fixture
failures match test names, normalized messages and project
stack frames. The complete native opening/shared RNG targeted
suite is **44/44**. Scoped same-host importer regression:
**64/64** versus 62/62, two new passing test IDs, no skipped,
removed or failed cases.

Actual isolated **Godot 4.7.2 Mono Linux headless** verifies the
authored root sprite/material and independent source effect path:
four root-color samples, three independent opening effects, two
colored-owner effect samples, 71 restored presentation steps,
ten actual opening ticks and second-round GameTime=70. The
actual states 1701/1719 choose 1751/1747 at logic 0/1, observed
branch indices 1/0 and eight cross-round RNG draws. The exact
actual selected AIR is verified, not inferred from the branch
ID. The seven historical actual modes were separately rerun
and all passed: prior initial RNG, positive successor and two
AnimTime exits (each 71 restores), literal Time exit, distinct
and direct native opening (each 66 restores), and legacy ctrl=1
(61 restores). The previous native opening RNG path again
consumes eight draws; the no-RNG paths consume zero. The runtime
probe uses the existing isolated Godot build flag and
`tools/R19F/cloud_root_palette_projection.py --native-opening-branches`.
No physical screen pixels or Windows/Vulkan behavior are claimed.

## Remaining scope

This table intentionally excludes identity predicates, independent
target-state source returns to State 0, unproved implicit/active
motion, additional source side effects, and general multi-state
graphs/cycles. The actual original 190/191–195 remains unclaimed
without the remaining mechanisms and an authorized same-input
causal recheck. No private original archive or Windows/Vulkan
was used. Main, formal package, settings and hidden roster remain
unchanged.
