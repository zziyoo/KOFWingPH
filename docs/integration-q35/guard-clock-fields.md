# Q35: source-owned independent ground guard clocks and defaults

Base Q34 `ce3347992a8856727561ae2bf9de0c53db5dd2f2`.
The actual controlled ground guard contact importer now admits
independently authored guard slide/control time and correct legacy
Mugen 1.0 defaults, including zero shake, hit and slide.
This expands the restricted actual ground guard path, not
the ordinary/air hit, cancellation, guard KO or arbitrary source domain.

## Source semantics

Pinned char.go 925–949 sets undefined guard pause from ordinary pause,
legacy guard hit time from *ground.slidetime* (not ground.hittime),
guard slide from guard hit, guard control from guard slide, guard X
from ground X. Ground slide is zero in its constructor when unset.
The same literal helper validates the archived contact receipt and
the actual move lowering. The new profile flag is derived in
whole_registry from exactly the source guard contact domain, never
external gameplay policy. Other domains still reject independent
guard fields, and independent *ordinary* ground slide != ground hit
remains explicitly refused.

The source guard clock owns the exact hit time even at zero. The
old structural BlockstunFrames carrier must be positive, so it
contains max(1, source hit time), independently verified at load.
Actual source guard velocity can inherit explicit ground.velocity
with the already bounded exact negative integer/zero cornerpush
Q34 contract; no new ordinary-hit motion semantics are inferred.
All timers remain bounded literal integers and unknown, dynamic,
negative or duplicated parameters fail closed.

An archive-bound clockSource receipt preserves presence/absence of
authored ordinary and guard pause, ground slide, guard hit/slide/ctrl,
and ground/guard velocity. Runtime owner validation recomputes
the resolved clock chain and origins, refusing changed resolved
slide/ctrl and missing proof for newly admitted clock shapes.
Old explicit same-clock, zero-motion and exact-motion fixture
outputs do not acquire unrelated fields. Q29 interprets the native
shake/hit counter order and Q28 controllers, so a zero hit with
nonzero shake can execute 151/153 and immediately return on the
same actual actionRun. Early control is retained exactly in the
source cursor; an attempted new cancel during this bounded reaction
continues to fail, rather than silently claiming full native input
behavior. Q33 delayed life/power and Q34 geometry are unchanged.

## Verification

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
export Q8_IKEMEN=/path/to/pinned/ikemen
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/guard_clock_fields_archive.py --out /tmp/q35-clocks --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardClockFieldsCheck/GuardClockFieldsCheck.csproj -c Release -- /tmp/q35-clocks
```

Six independently generated clock variants per two distinct actor
archives (8 selected moves each):

| Case | Hit | Slide | Ctrl | Attacker pause | Shake | Guard velocity |
|---|---:|---:|---:|---:|---:|---:|
| Independent | 6 | 2 | 1 | 1 | 0 | -4 |
| Late control | 4 | 1 | 9 | 3 | 3 | -6 |
| Omitted ground slide | 0 | 0 | 0 | 2 | 3 | -4 inherited |
| Explicit ground slide | 12 | 12 | 12 | 2 | 3 | -4 inherited |
| Zero shake/hit | 0 | 0 | 0 | 0 | 0 | 0 |
| Zero slide | 6 | 0 | 2 | 1 | 2 | -4 |

- 75/75 Python; actual generated structure and receipt agree, old
  scope and bad/dynamic/duplicate/ordinary slide rejected.
- 72 actual paid blocked contacts with both roster orders, both
  seats and three held-posture patterns. 1728 actual logical steps,
  canonical checkpoint and event replays. 72 payments, 72 terminal
  guard and 72 actual neutral returns.
- 116 nonzero displacement steps, 36 receiver early ctrl receipts,
  36 cases without ctrl before terminal forced return, 12 same-tick
  first knockback/terminal returns, 84 actual zero-slide steps,
  12 zero attacker-pause contacts, 36 early unproved cancel refusals,
  12 changed resolved clock proof refusals.
- Regenerated old Q27 and Q34 fighters/bindings: eight files
  byte-identical to prior generated evidence. Q34 740 actual steps/
  restores, Q33 356, Q32 580+202, Q27 1100 and contact refusal
  rerun. Existing CS8602 warning retained.
- No full .NET/Godot/native runtime, authorized private original
  matrix or actual controller hardware rerun. Original full role
  closure 0/5, main unchanged.

Next broad importer frontier: real grounded ordinary hit reaction
5000/5001/5010/5011 (source 464–546) with owned animation selection,
GetHitVar, shake and knockback. The guard path remains guarded by
its explicit restrictions; ordinary legacy hit behavior must not be
mistaken for native common-state closure.
