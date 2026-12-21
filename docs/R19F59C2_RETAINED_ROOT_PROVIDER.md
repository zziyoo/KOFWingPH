# F59C2: a source-authored retained root bank provider

A selected nonnegative native root integer above or at its DEF-selected
round reset threshold is not intrinsically zero on a continuing round.
Treating it as a new per-round boolean would hide controller-order and seat
bugs. The controlled component here uses two integer writes in their actual
physical root StateDef -2, in this order:

1. An ordinary unconditional VarSet to zero.
2. An ignore-hitpause VarSet to one if the complete source condition is
   the inclusive opening phase interval [0,1]. Both endpoints are preserved
   in a pair of comparisons in the executable tree.

This is **not** a declaration that every retained slot is safe. The helper
must read the same-seat native root slot; all scalar writers are checked,
as are foreign/indirect writer shapes, parent writes, action aliases and
the existing opening-palette ownership/parent-slot gates. A missing clear,
a reordered pair, different clocks, extra disjunct or a sole policy
declaration cannot link. Previously admitted reset-on-round HUD operands
keep their old scope. There is no character/state/slot-specific fallback.

The real root -2 source phases are synchronized before the independently
clocked helper. Only the proved opening sites and these matching two writes
execute in the bounded pre-intro host; other live-only sites remain behind
their own guard. The owned root integer bank and its existing boundary
policy remain authoritative. The same global source expression evaluator and
write function execute the opening and live writes. A paused root is not
equivalent to a hit-stopped root that can run a marked source controller.
An unsupported source opening with already frozen or modified fighters is
not converted into a fake live match.

## Evidence and gates

- `python tools/R19F/reference_retained_root_bar.py /path/to/pinned/src`
  (optional `--go /path/to/go`) checks three pinned public engine blobs.
  The test invokes actual integer access/range reset, controller eligibility
  and owner-filtered effect-count methods; the scenario and outer controller
  dispatch are an adapter, not a full native match.
- The genuine unified importer CLI takes an original generated ZIP with
  independent helper, root-local writers and mode selection. It must produce
  an executable plan with both source clocks; it must not publish a partial
  plan on an unproved extra disjunct, missing or reordered clear, or a
  different hitpause policy. Typed admission verifies source shape, phase
  operands and writer order separately.
- Core tests run both seats, both actual bounded opening phases, first live
  restoration, a live frozen-zero control and snapshot roundtrips. A separate
  live root-cursor test starts with an actual positive bank produced by the
  opening and contrasts ordinary and own-hitstop eligibility; this is not a
  claim that an unmodified player can hit a fighter during pre-intro.
  Fresh-vs-continuing seat birth is compared **before** the next source clear.
- The optional headless Godot HUD test accepts `retained-opening` after its
  original fixture-directory argument to sample the last actual opening
  projection and its restoration, plus the independent banner, pause menu
  and training panel.

The candidate's own focused core cases passed 10/10. The native-method
probe passed 15/15. Official Godot 4.7.2 Mono on Linux, headless, observed
1 actual hidden and 6 restored samples: 8 HUD elements plus 3 unrelated
controls per sample, 77/77. The opening producer is exercised here, not
each of the two separately generated move routes. This is not a Windows,
Vulkan, full native game or performance measurement.

## Actual source boundary, not a character link

The authorized private source uses a persistent root slot, an ordinary
clear and an ignore-hitpause setter containing more disjuncts than this
component. Its own exact-one effect count, round-result and compatibility
branches, other integer providers, physical opponent selection, and
per-action writes in an outro must still be closed with real data. An
unredirected root effect-count query uses that actor's ownership, not its
team's total or its helper's count; the probe checks duplicate and inactive
effects too. This phase explicitly does **not** enable that source OR, nor
does it imply full outro dispatch, whole Terry generation, Windows/Vulkan
acceptance or bulk character import. No original ZIP, private source, art,
official package, user setting or hidden roster is redistributed here.
