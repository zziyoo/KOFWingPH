# F59C: native global HUD assertion clock and opt-in game presentation

A source label is not a state owner. The current research row is a
controller of a helper's own enclosing Statedef, guarded by a same-seat
root integer. It asserts a **global** fight-display bit, not a property of
the helper's body, a property of the root fighter, or an instruction to
hide the entire HUD. In particular the already admitted own invisible /
noshadow pair survives a complete actor freeze; this global bit does not.

## Reproducible contract

Pass the public pinned Ikemen GO source directory to
`python3 tools/R19F/reference_global_bar_assertion.py /path/to/src`;
optional `--go /path/to/go`. It checks all five source blob identities
against commit `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` and executes
the upstream bit setter, getter, global reset, controller dispatch,
controller hitstop eligibility and object budget checks with an original
two-seat fixture. The host supplies the guard result and step schedule.
It is **not** a full engine or a measurement of Windows/Godot visuals.

- The compiler maps this flag to the global channel. The system clears
  it **before** ordinary actor actions on every simulation tick, even in
  ordinary pause or superpause. TimerFreeze/NoKOSlow have different rules.
  Two positive assertions combine with OR. A subsequent false *guard*
  does not clear a previous assertion. Explicit enabled=0 differs; do
  not lower it as a false guard.
- Sample the actual guard **at the executable controller's source order**.
  A later same-tick root write does not change a bit already set.
  IgnoreHitPause applies to the executing helper's own hold, not the root's.
  It does not grant an independent ordinary/superpause activity budget.
  In overlaps the helper's superpause budget controls its eligibility.
- The fight renderer gates both sides' bars, names, portraits, clock,
  win indicators and counters; combo, action notifications, game-mode
  overlays and round calls are outside that block. Only opt-in elements
  use shouldHideWithBars. Do not hide an entire UI tree, all Explods, the
  training/debug display or pause menu.
- A runtime implementation needs to distinguish an allowed active source
  program, a tick with no firing, and a stale previous-tick observation.
  Unsupported redirected/enabled/compound cases must not silently link.

## Historical F59C0 evidence boundary

14/14 reference probe checks. The root integer bank in this original
fixture is a harness input, **not proof that any real character's root
providers are representable**. It is used to distinguish seat ownership
and source order. The native UI coverage check inspects the pinned
drawing gates; no original game binaries, player resources or renderer
capture are included. No change to BattleCore, player HUD, importer
acceptance or the set of linked real characters in this checkpoint.
The next gate is an original ZIP with actual provider writes, a
source loader and drawable HUD projection using the same accepted plan;
real multi-site writers and their upstream dependencies stay open.

## F59C1 controlled original data

A genuine ZIP fixture uses different helper/slot numbers and a deliberately
misleading controller label. Two real source-global writes drive the same-seat
native integer to one and back to zero. The unified converter emits a root
read at the helper controller, not a constant or a move-entry event.
Only the normal positive single-flag assertion, exact own root integer == 1,
and the separately proved direct neutral configuration helper with an explicit
clock, freshly reset round integer and binary, live-phase global writers are in this gate. A retained integer or an unmodeled writer in an intro, root action, or parent-slot program cannot be assumed zero. Unknown/extra flags, scope
substitutions, unproven writers and unrelated helper programs cannot link.
Neither all source assertions nor actual private root-slot providers are closed.

BattleCore commits a one-tick global observation with an actual executing
instance as witness. Each emitting instance records the actual world tick as well as the existing local source-controller clock. The observed first emitter must match the source row, local execution and this committed world tick. Freezing a local clock does not permit reattaching its last event to another world tick. Removing the aggregate observation from a firing frame is also rejected. Snapshots carrying instance evidence use an orthogonal +5120000 format; old plans without an emitter retain their previous envelopes. The world never advances a held neutral helper
just because IgnoreHitPause was present. This neutral body cannot *acquire*
its own contact hitstop; tests of its root's hitstop are not evidence that an
attacking/hittable producer is supported. Combo, banners, pause and training
stay outside the visual bar group; scores, bars and their own child visibility
are restored without re-creating the nodes.

To perform an actual Godot node projection check, generate the original fixture
with `python tools/R19F/root_palette_bootstrap_acceptance.py --out <new-dir> --case input-preintro-config-global-bars-owned`.
In an isolated source checkout using Godot 4.7.2 Mono, run
`dotnet build NewKOF.csproj -p:NewKofHudAcceptance=true` (Debug), then
`godot --headless --path . res://tests/GodotHudAcceptance/F59HudProbe.tscn -- <new-dir>/generated`.
The probe drives real MatchSession, compiled source controllers and GameHud;
no configuration is installed. It exits nonzero on a wrong draw eligibility
and prints `F59_GLOBAL_BARS_HUD_PASS` on success. Headless node checks are
not physical GPU/Vulkan image acceptance.


The official Linux Godot 4.7.2 stable Mono headless engine (ed1daf0bf)
ran the generated original configuration through a real scheduled match and the
existing HUD. Across 28 live ticks the actual visibility of eight fight-screen
nodes and three independent overlays passed 308/308 checks, including six hidden
ticks followed by 18 visible ticks. This is not a private character, a physical
Vulkan screenshot, a Windows acceptance result or a fully closed real provider.

The additional genuine archive with the same assertion in two controllers
exposed a source-vs-loader mismatch: before the source identity check the
converter emitted a plan with zero gaps although the typed loader rejects the
second writer. Both layers now refuse the duplicate and the source CLI keeps
the blocking controller's location. Two different **seats/instances** remain
legal and are covered by the runtime OR test.

Private, read-only source metadata: the actual integer slot is at or beyond
the DEF-selected CNS persistence threshold, and must **not** be reset by this
gate. Its reset-to-zero source controller and conditional write-one controller
are ordered but have different hitpause eligibility. Opening/round result,
owner-scoped effect counts, other root variables, opponent selection, and
local action writers are live dependencies. Same-number helper-local integers
do not provide the root slot. The controlled fixture intentionally does not
claim this more general writer corpus or the following audio controller.


A whole-suite red exposed a separate construction-order regression: the generic
one-state/no-machine constructor examined its not-yet-assigned Program property
even without a bar row. The check now uses the already validated constructor
argument and optional state machine. A minimal legacy program is covered
separately from the multi-state import fixture.

The checkpoint consistency test begins with a real firing frame, then holds its
source clock through ordinary, super and overlapping pause, on both seats. The
held frame must not accept the old emitter relabeled to the new world tick; the
firing frame cannot drop its observation, even with a downgraded wire tag.
This checks actual source/clock consistency and replay, not tamper-proof storage.
