# R19 M2b2 — same-name single-step native button variants

Base: `2a69751c2c7028c7a2e7bd15efb1f6691eb7bffb`. Independent N audit:
`9934d495b3ac5a331b6f9bdf3ce09099f7c94f16`.
N reports 33 referenced command definitions, all single-step single-key,
13 names including two 11-variant names. This stage addresses **only**
same-name grouping within M2b1's normalized physical four-button clock.
No private archive or source excerpts were accessed.

## Native contract

Pinned public Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`,
`input.go` Git blob `68f7f0bed4d277ee790f0c017d225ee7e3309f39`.
Native `CommandList.Add` groups names; `GetState` returns true if any
variant has a positive remaining buffer. `ClearName` calls
`Clear(false)`, preserving completed buffers. A single-step clock has
no unfinished sequence progress to clear. The same-name synthetic probe
adds eight interleaved definitions (four edge, three hold, one separate),
including differing durations, overlapping completions, release and pause
buffer flags. Exact native per-variant timers and union queries are compared
for 117 samples (936 timer/query pairs); the old 1053 observations are
unchanged and independently reproduced byte-for-byte.

## Implementation and validation

- Explicit `allowSameNameVariants` opt-in; the original constructor still
  rejects duplicate names and retains its exact fingerprint. The new profile
  binds variant definition order and capability into its fingerprint.
  Checkpoints cannot be substituted across layouts. Each variant has its
  own buffer, and the query checks the whole name group. No collapsing to a
  single synthetic OR definition with a single buffer.
- RED: missing opt-in API, then two concrete failures from the old
  uniqueness gate. GREEN: native receipt and overlap/expiry/reordered
  checkpoint rejection, 133/133 focused tests, 3/3 Python receipt tests.
  Same-host stable-JIT full baseline 5381 passed +100 historical missing
  private-fixture failures; candidate 5383 passed +100 identical failures.
  Exact case identity/outcome comparison: two added passes; no removals,
  skips, or changes in historical failure message/project stack.
- CI adds only the new pinned native receipt generation, comparison, and
  artifact. No existing acceptance step or threshold is weakened.

## Explicit remaining work

N also identifies `$F/$B/$U/$D` press and slash-held variants, which use
minimum absolute age of all four relative-direction counters when the
intended direction is positive (a change in any direction can retrigger
a held dollar direction). Need live direction/own facing, input SOCD
boundary, Start and other source button mapping (c/z must not be guessed),
Mugen AI-helper eligibility, and exact Pause/HitPause caller semantics.
Finite MaxInt32 source budgets are not proof of infinite time. Then bind
the clock and declared names to actual helper controller/rollback, prove
signed ordered writes and native birth plus -1 root synchronization.
No direct source CMD lowering, actual helper scheduler, full real character
or Windows acceptance claimed. No main, installed package, player settings
or character roster change.
