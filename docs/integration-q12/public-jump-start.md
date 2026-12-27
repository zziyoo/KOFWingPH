# Q12 — selected public ZSS State 40 nested source program

Parent: `a6a1a7d2d7babf830dcf64697eabcecc54a2126f`. Unlike Q10/Q11,
this is the public external StateDef 40 itself, not a local authored
literal-velocity substitute. It is an **isolated source product and
local Core evaluator**, not a BattleSimulation link or a roster change.

## Source binding

Use Q9's pinned Ikemen source triplet (engine revision
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`), exact resolved library and
archive/air digests, first-winning local definitions. State 40 is at line
92 in `data/common1.cns.zss`; nested blocks 94–116 are parsed with
line anchors, explicit else branches, sysVar assignment, scoped local,
VelSet and ChangeState. A local State 40 shadows the public one and is
rejected by this product generator. AIR40 is unique, finite,
nonattacking. Explicit owner `[Velocity]` values are required:
jump.neu pair, jump.back/fwd scalar, runjump.fwd pair. Unit coordinates
remain the previously admitted MUGEN 320x240. Unsupported implicit
defaults or malformed/duplicate constants remain rejected.

The new nested wire is checked by the C# evaluator against the precise
instruction digest, header and value domains. It executes the parsed
tree: Time=0 resets direction, holdback takes precedence over holdfwd,
release retains sysVar(1), an opposite direction overwrites it, AIR end
selects neutral/back/fwd or runjump.fwd if previous State 100, applies
the chosen x and shared normal jump.y as local binary32, and requests
50 with ctrl=1. The evaluator does not apply faceP2, physical movement,
friction, destination initialization or global scheduling. Those remain
separate host obligations. Source dependency and both closure flags
remain false. The ordinary whole-character importer is unchanged.

## Verification

* Red: importer test could not import the missing source product;
  the local Core check failed to compile without the evaluator. Green:
  focused Q8–Q12 Python 23/23 (new tests cover source selection,
  malformed constants, AIR and actual nested source line inventory).
* Actual C# local-source execution: 2,560 sequences from two original
  fixtures (3/4 prep frames, distinct explicit velocities, prior 0/100).
  Exhaust all four combinations of forward, back, neither and both
  at every controller tick, **including** the AnimTime=0 tick.
  12,288 controller passes and 12,288 serialized local cursor replays,
  2,560 transfers to 50, 426 forward running departures; 10 rejected
  malformed programs/cursors. These are local controller checks, not
  actual native Ikemen or BattleSimulation source 40 runs.
* Existing Q11 real BattleSimulation check rerun: 4,320 Step/restore,
  144 entrances and returns, 72 hits, 24 flights/landings, plus 200
  concurrent Step/restore and four independent postflight actions.
  Output is identical to Q11. Existing CS8602 warning.
* No full Core/O2, Godot, native engine, or private original archive
  test. No new actual links; whole original characters remain 0/5.

```sh
export Q8_IKEMEN=/path/to/pinned-ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/common_jump_start_archive.py --out /tmp/q12-source-products
dotnet run --project tools/Q8/CommonJumpStartCheck/CommonJumpStartCheck.csproj -c Release -- /tmp/q12-source-products
```

Next step: selected common 40 in a controlled host, source direction
checkpoint, explicit facing/entry boundary, source departure on the
final controller tick followed by existing common 50 and owned 52→0.
Running entry is only locally evaluated; do not admit a live running
path before verifying its prior-state and facing rules.
