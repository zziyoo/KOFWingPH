# Q24 — selected public backward hop and ground recovery (local)

Base Q23 569af281447569acec193d82b353615e4cd93a02. Independent source
candidate. No BB entry host, formal roster or main change.

## Source contract

Pinned public Ikemen revision 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0,
the same three source digests verified by the archive resolver. Actual
selected `data/common1.cns.zss` State105 at 190–199 and State106 at
203–215, no local replacement or earlier shadow:

- 105: A/A, Ctrl=0, owned AIR105; at Time=0 set literal owner's
  run.back.x/y, at Time=2 set Ctrl=1; separately, when vel y>0 and
  pos y>=0, ChangeState106.
- 106: S/S, Ctrl=0, owned AIR47; first apply standing friction
  threshold to X. At Time=0 zero Y velocity and Y position; else
  at Time=2 makeDust pos=(0,0), spacing=1; else at Time=7
  ChangeState0 Ctrl=1.

The nested parser has an isolated opt-in for the actual CtrlSet, PosSet
and MakeDust operands, binds original AST line anchors and ordered
instructions, and both bodies have exact digest validation in Core.
Constants are explicit same-owner negative X/Y bounded vectors,
positive bounded native gravity, authored standing friction and
standing threshold. The public 0 destination and movement inventory
must match the verified owner's standing program. AIR105 and AIR47
must be unique and non-attacking finite-duration authored actions with
an optional explicit LoopStart. The local AIR index is a finite loop
projection (not a claim about native renderer clocks); it does not
alter the source Time-driven controllers. The local entry is supplied
explicitly, with no host motion recognition.

The local binary32 physics uses native negative-Y-up, unit origin/local
scale and no hit/collision/bind/cornerpush. Pinned `char.go` 9968
applies gravity; 10081 onward applies displacement before friction;
12520–12528 specifically excludes State105 from generic aerial
landing after posUpdate. Accordingly, the first after-physics floor
contact or overshoot stays State105, and the following actual
positive-state body changes to 106. Source `changeStateEx`
6981–7010 executes the destination on the same positive-state tick.
106 sets Y position and velocity to zero before the one later S
physics phase; 106 Time=7 similarly executes real source 0 on that
tick, with ctrl1 and eventual threshold/time4 stop. The model
exposes displacement separately from the Y position correction;
it does not pretend to commit world position. The program validates
reachable committed local velocity/position, source Time/control and
AIR index, including the last valid 105 contact cursor.

MakeDust is an explicit source request (state/time, coordinates, spacing)
returned at 106 Time=2. A restored cursor creates exactly the
same request on re-execution; advancing past that cursor does not
request again. World event identity/presentation deduplication and
actual particles, audio, renderer and native engine scheduling are
not validated. No claim of a playable backdash or original character
conversion.

## Verification

- Python Q8–Q24: 54/54, including two new source checks; red against
  Q23 had no compile_backdash adapter. Negative cases include owner
  vector/sign/arity/gravity, selected state shadows, and required AIR.
- Four original source fixture variants (Amber/Slate, alternate
  gravity .75/.375 and launch Y, one threshold=7 variant); three
  preserved sysVar(1) values each. C# Release: 12 local hops, 300
  steps and 300 serialized restorations, 132 A physics ticks, 12
  first floor contacts (three overshoots), 12 following-tick 106
  entries, 84 restricted ground recovery ticks, 12 full returns,
  and 72 subsequent public0 neutral ticks. Twelve source Time=2
  ctrl transitions, twelve Time=2 dust requests, 24 AIR loop
  crossings, three threshold-zero landings. Thirteen malformed
  owner/cursor/scale cases reject.
- Q23 regenerated 16 JSON files byte-identical; actual descent checker
  repeated 1,056 BattleSimulation steps and independent recovery
  steps, 14 descent switches including repeated jumps. Supporting
  Core build retains existing CS8602 only.

No original authorized character archive access, actual native
Ikemen executable, complete Core, Godot, O2 or live State105 host
run. Whole-package import closure remains 0/5.

## Reproduce

```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/common_backdash_archive.py --out /tmp/q24-backdash
dotnet run --project tools/Q8/CommonBackdashCheck/CommonBackdashCheck.csproj -c Release -- /tmp/q24-backdash
python3 -B tools/Q8/descent_archive.py --out /tmp/q24-descent --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/DescendingFlightCheck/DescendingFlightCheck.csproj -c Release -- /tmp/q24-descent
```
