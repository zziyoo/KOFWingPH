# R19-C authoritative source GameTime clock

Parent: f1402904c652c6e45935f85d6f4a436837ce77d6.
This closes a real clock mismatch discovered during preparation for native
5900 local color, rather than extending the opening adapter with an
incorrect frame alias.

## Evidence and contract

Fixed reference: Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0,
src/system.go Git blob 3d1adce48d8ad64babb590fe865af41966612029.
The immutable source sets a pre-match screenpack/UI time offset (with
synchronized replay/network alternatives), reads GameTime as match time
plus that offset (1871–1882), increments the global match clock in
globalTick (3218–3229) and resets match time at runMatch (4025–4034).
Normal frame character logic runs before that global tick (2902–2925).
This is source-order evidence, not a new native engine replay.

The old NewKOF source symbol used the current round's Frame. An actual
original source fixture that requested local color at GameTime=0 therefore
incorrectly reapplied the same color at the first tick of round two.
That is a real regression counterexample (prior **0/1**) in the recently
added source local color scope.

Newly lowered root palette scopes translate source GameTime in their
actual global controllers into `sourcegametime`. Within that scope
global bank, palette and applicable global route/creation predicates use
the same clock. Its actual evaluation is the explicit round clock base
plus the pre-step committed round Frame. The MatchSession supplies the
selected source origin plus earlier rounds' committed frame counts.
The source origin is an explicit host parameter; the default NewKOF
logical match origin is zero, **not** an inference of a private reference
screenpack clock. A reference replay can supply its measured pre-match
origin. A standalone simulation with a newly exact plan must supply its
authoritative SourceMatchContext clock. A legacy generated/manual wire
using the old round-local symbol retains its previous behavior; new
source-generated PalFX no longer uses that approximation. An enabled
but unused palette capability does not change unrelated static source.

Ordinary committed freeze/input-only frames count on the host's elapsed
clock; frozen/source-input-only paths do not spuriously execute global
controllers. Actual native before-FIGHT script execution, screenpack
timing and turns/tag transitions are not newly admitted here. Native
5900 combined scope remains its own proof obligation.

The new optional SourceGameTimeBase is retained through immutable
snapshots and all committed Step returns. Replay with missing/inconsistent
clock ownership, mismatched host base, or nonnegative int32 overflow is
rejected. The checkpoint uses a new independent format offset and an
Int64 JSON Format field; old positive format values and absent-field
snapshots retain their exact prior representation. Its additional offset
can compose with prior state/version and palette/entry formats without
integer overflow in the format key. This does not reinterpret the
legacy frame counter or change the game's logic frame rate.

## Actual scoped regression

- Source-generated two-root original fixtures: actual bank and local
  color read the same source clock. On round one the GameTime=0 global
  bank and color commit; on round two they do not repeat. Explicit
  origin 7 never triggers the two zero/one guards. Round base advances
  from 7 to 67 after sixty committed ticks; RestartMatch resets to the
  supplied host origin. Same-context checkpoint continuation is byte
  identical; missing/mismatched origin, inconsistent format and int32
  overflow fail. Existing script-freeze and ordinary input-only
  pre-fight paths preserve the base but do not replay missed writers.
- Actual finalized focused core acceptance **27/27** (root palette
  source/runtime and checkpoint regression), no skips. Final original
  source-palette Python suites **6/6**, including the independent
  Helper scope and the same clock used in actual global bank predicates.
  Same-host Python parent and candidate selection **26/26 → 26/26**,
  no skips, errors, expected failures or unexpected successes.
- Official Godot.NET.Sdk 4.7.2 Debug build succeeds, zero errors,
  one existing unchanged nullable warning. Actual pinned
  4.7.2.stable.mono.official.ed1daf0bf headless three-mode probes retain
  direct wire 3 active/5 cleared/3 repeated/4 restored, authored source
  4/4/4/4, and independent Helper 64 pose checks, simultaneous 2/1,
  32/19 colored-owner pose samples, 60 restored, retirement verified.
  These are actual material checks, not Windows GPU pixels.
## Full same-cloud comparison

An initial sparse run was stopped rather than treating missing **public**
tracked profiles as real regressions. The exact nine committed character
JSON files (1,561,213 bytes) and one committed original supplemental
fixture (2,681 bytes), all verified by published Git blob SHA, were
materialized into the same cloud fixture workspace. No untracked
generated/private resource, original package or formal installation was
read. The full parent and candidate builds then ran in that identical
environment.

| Full BattleCore | Parent | Candidate |
| --- | ---: | ---: |
| Executions | 5412 | 5415 |
| Passed | 5312 | 5315 |
| Failed | 100 | 100 |
| Skipped | 0 | 0 |

All 100 failure names, normalized exception messages and attributable
project stacks agree; all are the eight already missing untracked
generated profile/manifest targets. Exactly three new clock/restore
executions pass and no previous test is absent. No threshold relaxed,
assertion removed, or private fixture fabricated. This is full
same-environment regression with explicit missing-resource failures,
not a claim that every unavailable private case passed.

No private source archive, formal package, settings, roster or main
changes. No whole-role completion.
