# 2026-12-25 rapid input follow-up

Baseline: main `0abfc95288d62a0ff675f14e63eae12f6bdb5a26`.

## 426B/D

Increasing the previous direction and button windows alone was insufficient. A sampled physical sequence Back, Back+Down, Back+Down+Forward, Down+Forward, Forward may never contain an isolated resolved Down. A kick just before Forward may also start a normal and consume the edge.

The six explicit Wing426 aliases opt into ordered, independently observed Back → Down → Forward key edges (no inferred order within a sample). A real overlapping gesture can use the physical Forward edge or the final clean Forward transition. Each edge gap is bounded to 12 ticks, total gesture to the authored 28 ticks, and the kick can precede Forward by up to two ticks or follow it within the existing five-tick tolerance. An exact single B/D after a real Back→Down prefix briefly defers the bare kick candidate; if no Forward arrives in two ticks, the original edge falls back to the normal. A throw candidate that did not start a move does not prevent that fallback. A move-consumed kick cannot be reused. Original motion definitions, charge rules, movement SOCD and other aliases are not changed.

## 268/248

Releasing horizontal on the PreJump exit tick previously disabled the edge fallback because the preceding sampled horizontal level was still held. Earlier opposite taps could also make both direction timestamps appear recent. Hyperjump now chooses the latest real horizontal edge at or after the down prefix and within the existing buffer window; current horizontal input takes precedence, a current left+right conflict remains neutral, and the non-hyper fallback otherwise retains its existing logic.

## Regression scope

Simulated physical samples use the actual formal fighter profiles, both seats/facings, both strengths, and both horizontal jump directions. Tests cover overlapping direction levels, early/simultaneous kick, incomplete motions, missing Down, both kicks, direction release on liftoff, earlier opposite input, simultaneous down-horizontal and SOCD. Original pre-fix set reproduced 50 failures and six controls succeeded; final focused set: 272/272, including 68 new cases; generator tests 3/3. This is deterministic input sampling, not a human keyboard feel test.

Full BattleCore Release: 4316/4416 passed; all 100 historical failures match the baseline by test identity, message and normalized stack; no removed cases or new failures. Godot project Release build: 0 warnings, 0 errors.
