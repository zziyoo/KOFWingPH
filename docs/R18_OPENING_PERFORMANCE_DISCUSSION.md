# R18 opening performance: discussion candidate, not accepted

This branch contains the GPT-6.2 Astra Ultra compact manifest v2 experiment.
It replaces long-lived, per-sprite JSON copies with typed render fields in
the presentation layer and preserves the legacy read path for malformed input.
It does not change BattleCore, art, animation timing, simulation rate, or the
official Windows package. ReadyToRun was an additional packaging pilot, not a
source change in this branch.

## Windows results

Same RTX 3060 Laptop GPU, Vulkan Forward+, 60 FPS cap, baseline/candidate
profiles and identical timing probes. Each arm ran three independent process
starts, each with two same-process re-entries. The instrumented Windows
build held the engine, PCK and BattleCore identical between the two arms.
This comparison used the local RB2 + 426 runtime; those gameplay changes
are not introduced by this branch.

| Per-run measure | Baseline | Compact v2 |
| --- | --- | --- |
| Lowest opening FPS | 40, 40, 45 | 40, 41, 41 |
| Lowest playable FPS | 58, 58, 59 | 60, 60, 59 |
| First long Gen1 pause, ms | 35.641, 38.323, 39.193 | 27.348, 27.895, 25.259 |
| First long Gen1 promotion, MB | 11.23–11.27 | 5.28–5.34 |

The first long Gen1 pause moved from playable logic frames 722–732 to opening
logic frame 0. Reducing that pause did not clear the opening FPS threshold.
The extra ReadyToRun pilot, using the .NET 8.0.33 native compiler, shifted a
single compact comparison from 43 to 46 opening FPS, with 59 playable FPS
in both runs. This is not a full acceptance run. Six render-manifest field
checks matched the legacy path in the isolated equivalence run.

## Next checks

- Separate the time before battle presentation starts from the first frames
  actually shown on Windows. Align the phase markers with frame delivery;
  do not equate callback intervals to presented frames.
- Compare first texture upload and pipeline use, remaining first-touch costs,
  and GC overlap in identical cold-start runs. Report P95/P99, maximum frame
  time, frames over budget and actual time until control.
- Keep the 50 opening / 59 playable FPS minimums and re-run cold and warm
  validation before proposing a release. Do not mask the problem by changing
  quality or logic rate, extending the opening, or pushing work into play.
