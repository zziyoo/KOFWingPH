# F59C0: native global HUD assertion clock (reference only)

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

## Current limit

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
