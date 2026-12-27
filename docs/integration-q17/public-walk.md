# Q17 — selected public walk State 20, with local stand-stop proof

Parent: `977dda66fcd7c79de01ad4adca216a7c51fcbdbb`.
The actual pinned public source StateDef20 (line 73, controller lines
75–88) is generated as an **isolated source product** and executed by
a local Core evaluator. Actual host entry/release/position and original
archive linkage are still closed.

## Source proof

The generator verifies the same Q9 public source pin and archive identity,
first-winning source selection, and owner-only explicit signed
walk.back/fwd values and standing friction. Local State20 shadow,
missing selected public standing program, unproved velocity, ambiguous
or attacking AIR, invalid duration/loop deny the product. The owned
AIR0/5 are finite; AIR20/21 retain the original finite frame durations
and explicit LoopStart metadata (index) without inventing a native
loop phase. The public0 program is included separately for the local
stop experiment.

The C# digest gate validates exact nested source instructions:
holdback before holdfwd overrides local velocity. No input keeps the
current velocity; it is not a zero-velocity command. The sign of the
result selects AIR20/21 except that an unfinished AIR5 delays visual
selection while velocity has already changed. The evaluator consumes
host-supplied local AnimTime rather than guessing animation progression,
preserves ctrl and only changes animation clock when the source body
changes AIR. Local same-tick S physics is separately reproduced at an
explicit unit origin scale: displacement uses the old controller
velocity, then binary32 standing-friction multiplier, then absolute
velocity cutoff below 1 (pinned char.go posUpdate lines 10124–10135).
Non-unit scale, stage clamp, facing, native input/global transitions,
corner push, hit friction or binding are not claimed.

For release, the check **supplies a hypothetical host transfer** to
selected public0 (not claimed by State20). The real State0 controller
body and the separate unit-scale physics are executed on retained
velocity; its threshold/time=4 stop rules are preserved. This reveals
that release is not generally an instantaneous stop.

## Verification

* Red: absent generator and local C# evaluator. Green:
  Q8–Q17 Python **37/37**; two new source tests with source selection,
  loop/velocity/shadow/missing-stand rejection.
* Two original synthetic actors, all admitted animation clocks, five
  signed/zero incoming velocities, four forward/back input combinations
  and both incoming ctrl flags. **1,680** local ordered controller
  passes and 1,680 serialized cursor restores, 1,680 separate physics
  computations; 950 AIR switches, 152 unfinished AIR5 cases, 420 no-input
  retention cases, 11 invalid products/cursors/physics rejects.
* Twelve explicit supplied walk→0 samples, 27 real public0 controller
  passes and 27 serialized cursor restores; **nine** samples retain
  nonzero displacement after the hypothetical release, then reach
  exactly zero. These are local programs/physics computations, not a
  real BattleSimulation walk run.
* Q16 32 generated JSON artifacts byte-identical. Full Q16 targeted
  actual host probes rerun: 2,800 steps/restores, 96 entries/returns
  across both postures, 48 hits, unchanged. Existing CS8602 warning.
* No native Ikemen execution, original five package access, full Core,
  O2, Windows or Godot tests. No actual new links (all new product
  flags false); complete original package closure remains 0/5,
  main and formal characters unchanged.

```sh
export Q8_IKEMEN=/path/to/pinned-ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/common_walk_archive.py --out /tmp/q17-walk
dotnet run --project tools/Q8/CommonWalkCheck/CommonWalkCheck.csproj -c Release -- /tmp/q17-walk
```

Next: a narrow, explicitly admitted actual source0↔20 walk host with
correct source velocity/cursor, source position-before-friction and
residual standing-stop sequence, not a substitution by an instant
stop of the old host. Prove exact fixed-point representability in the
selected domain or use a separately versioned native-precision
checkpoint before accepting nonrepresentable source trajectories.
