# Q21 — selected native run 100 and release-to-0 local execution

Base: Q20 c730fdaf30b3a514e9996212e0dd3ae6116bf126. Independent,
source-local candidate; no changes to the battle host, formal characters,
assets, or main.

## Source and bounds

Pinned Ikemen public source revision `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`.
The existing archive resolver verifies the same three file digests and file
ownership as Q20. Real selected `data/common1.cns.zss` lines 180–186,
when not shadowed by an authored CNS:

- S/S, AIR 100, sprite priority 1, no explicit Ctrl field.
- 182: set X to the owner's literal `velocity.run.fwd.x`.
- 183: assert noWalk and noAutoTurn in that order.
- 184–185: if command differs from holdfwd, ChangeState 0 (no explicit Ctrl).

Only positive finite grounded owner run speed (up to 32) and an explicit
finite, non-attacking AIR100 loop are admitted. A second explicit inert
Y component is accepted because the positive state uses X only. The
selected public state 0 is mandatory. Duplicate/invalid constants, missing
or nonfinite AIR, shadows, and unowned source files reject rather than
fabricate a replacement. The generic nested parser accepts these two flags
only when parsing this isolated run source. The C# evaluator validates the
exact ordered instruction digest, header, AIR and dependency inventory.

The grounded non-hit local model binds the same-tick release to the actual
selected public 0 body (not an unconditional zero velocity). Pinned
`src/char.go` stateChange1 and changeStateEx (6817,6981–7010) set the
new state/time and immediately execute its body in the positive-state
context; actionRun (12434 onward) performs a single later posUpdate
(12520), then increments time. posUpdate (10081 onward) applies local
velocity before stand friction and the unit-scale absolute cutoff below
1. getStandFriction (9972) selects authored standing friction for the
non-hit case. The model uses the explicit unit origin scale and original
standing threshold, preserves incoming control and sysVar(1), and retains
the two flags across the release tick. Subsequent neutral source ticks
clear them, execute the selected public 0 threshold and time=4 cutoff,
and apply exactly one position-before-friction phase.

Actual hardcoded key entry/exit interactions, autoTurn/facing, run command
recognition and other global controllers (including cut-in, hit, guard and
pause), full native animation clock and sprite-priority host projection,
stage/collision and actual world Z/Y are **not** validated. The run cursor
is the owned AIR timeline index at explicit LoopStart; the stand cursor
is a local finite-loop projection solely for the selected controller.
No native engine executable or BattleSimulation run of State 100 is
claimed. The local Step return contains displacement and continuation
data, not a committed world checkpoint.

## Gates

Two original source fixtures and two variants changing the actual stand
threshold to 7; source import uses real selected public state bodies.
Initially Python tests failed because compile_run did not exist.

- Python Q8–Q21: 48/48.
- Local C# Release: 4,032 controller executions, 3,600 run/432 same-tick
  release/3,024 neutral steps; 7,056 independent serialized cursor
  restorations; 612 explicit AIR loop crossings.
- 216 release ticks move by freshly set run speed before friction, and
  216 higher-threshold variants zero velocity on that same release tick,
  despite the preceding run velocity write. Control true/false, three
  sysVar values and signed prior velocities covered; all neutral suffixes
  stop. Thirteen tampered documents/cursors/scales rejected.
- Q20 regenerated 16 JSON files byte-identical, actual MotionCheck 2,560
  BattleSimulation steps and independent restores repeated (16 motion
  starts, 16 hits, eight genuine matched-but-locked inputs, eight missing
  history inputs). Only existing CS8602 in supporting Core build.

No full Core, O2, Godot, or original authorized archive run this round.
Original five-package closure remains 0/5; this newly generated local
product is explicitly not a linked host route.

## Reproduce

```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/common_run_archive.py --out /tmp/q21-run
dotnet run --project tools/Q8/CommonRunCheck/CommonRunCheck.csproj -c Release -- /tmp/q21-run
python3 -B tools/Q8/motion_archive.py --out /tmp/q21-q20 --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/MotionCheck/MotionCheck.csproj -c Release -- /tmp/q21-q20
```
