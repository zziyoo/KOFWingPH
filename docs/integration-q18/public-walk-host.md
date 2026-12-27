# Q18 — selected public walk 20 and standing-stop live host

Parent: `92b4fb6e4a276c3df1138d567b673a164cfc0800`.
New explicit `controlled-posture-common-walk-crouch-jump-set-v1`
combines Q17's real walk program with the earlier public stance,
jump and posture-specific entry set. Only the controlled isolated
actor host is admitted. Public State20 has no authored ChangeState
edge; the 0→20 and 20→0 edges are explicitly host input decisions.

## Exact controlled path

The compiler generates selected public 20 only for this new scope,
requires owned walk AIR20/21 (durations + loop anchor), preserves
the selected public0/5, verifies source signed velocity and friction,
and rejects a nonrepresentable fixed-point step or stop trajectory.
The local binary32 Q17 evaluator remains available even for other
friction values; those values are deliberately not installed here.

Source20 executes the actual nested program in the movement phase,
with previous owned AIR cursor, current resolved horizontal levels,
and source local velocity. Apply local displacement through the
existing actor position pipeline, before multiplying source S friction
and unit-origin cutoff. The exact binary32 **source** post-friction
velocity lives in the optional source-neutral checkpoint field
`CommonWalkVelocityBits`; the host's ordinary standing velocity
remains zero. The movement-stage prepared source cursor is carried
through the source tick phase without a duplicate controller pass.
Walking uses finite AIR loops, with direction-dependent switches.
On release, enter real selected public0 at its Time=0 and execute
the actual standing threshold/time=4 rules with retained source
velocity. The source stop tail is persisted until exact zero; only
then is a new command accepted. Valid committed walk/stop velocity
must equal one of the admitted source velocity trajectories; the
older snapshot format omits the new nullable field.

The path requires a committed stationary source root on entry, a
currently-facing opponent, and no requested crossing or guard entry.
Stage collision/push, corner, facing transitions, live native
global scheduling, non-unit origin scale, nonrepresentable velocity,
incoming interruptions and pause parity are **not** certified. No
new walking cancel into a jump/attack/crouch is granted.

## Verification (cloud only)

* 40/40 focused Q8–Q18 Python. New tests cover selected source20
  closure, exact velocity gate and late-gap revocation.
* Actual BattleSimulation: 16 original-fixture matches (both
  different roles/seats/roster orders; forward/backward and both
  reversal directions). **800 steps / 800 serialized restores**;
  16 walks / 192 walk ticks, 20 stop ticks including four matches
  with real residual displacement, eight reversals, 24 loop wraps,
  16 following ground actions and returns. Exact world displacement
  and source-local velocity checked every admitted tick, including
  suppression of attack at walking/release. Four malformed
  definitions and four invalid walk checkpoint cases reject.
* Q16's 32 generated JSON artifacts and Q17's two local walk
  artifacts byte-identical. Q16 actual 2,800 steps/restores and
  all 96 posture entries/returns unchanged. Q17 local 1,680 source
  passes/restores and 27 actual public0 stop passes/restores unchanged.
  Known CS8602 warning remains.
* No true Ikemen runtime, private original packages, Godot/Windows,
  full Core or O2 execution. Whole original package closure is
  still 0/5, formal roster and main untouched. No original assets,
  generated ZIP or binary committed.

```sh
export Q8_IKEMEN=/path/to/pinned-ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/public_walk_archive.py --out /tmp/q18-walk --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicWalkCheck/PublicWalkCheck.csproj -c Release -- /tmp/q18-walk
```
