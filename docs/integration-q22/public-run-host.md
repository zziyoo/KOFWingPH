# Q22 — restricted controlled public run host

Base Q21 bc66b55181006b2f996af3f23250cf706ec227f0. Independent
candidate. Retain the Q21 public source proof and Q20 action routes.

## Contract

Opt-in `controlled-motion-common-run-v1` parses a genuine owned CMD
direction-only `F,F` definition and a literal State -1 S/ctrl/command
transfer to selected public 100. There must be exactly one run route/name,
no additional buffer/timing/transfer modifier, and an explicit bounded
time not exceeding retained motion history. The precise admitted history
is Forward, Neutral, Forward with a new final directional edge and
first-to-last distance within the owner time. No synthetic attack
CommandDefinition or duplicate button binding is installed. The normal
eight standing/crouching/motion commands are unchanged. A shadowed 100,
wrong/competing command, changed destination, unproved route field
or velocity rejects. The actual compiler dispatch cites the source
CMD line and selected public 100 to 0 line 185. A missing dependency
still blocks the full isolated scope.

Core binds the actual run product and its standing program, exact
owned AIR100/loop/element starts, source float bit values and explicit
recognizer window. A distinct nullable CommonRunVelocityBits checkpoint
field preserves the local run and post-release stop trajectory; this is
not the pre-existing walk momentum. Defaults remain absent in old
snapshots. The input must arrive while the previously committed public
0 is controllable with walk momentum cleared. First F uses public walk;
release and stop precede the second F. Held F without a new edge,
intervening wrong direction and expired history do not enter run.

Movement executes Q21's selected source100, then on release source0 on
the same logic tick with a single position-before-friction pass. Local
binary32 displacement/velocity must round-trip exactly through fixed
16.16, with facing already towards the opponent, no stage crossing or
guard entry. The host retains Standing as an explicitly restricted
source-owned movement projection; it does not claim the full native
running FSM or advanced movement profile. Displayed AIR100 follows its
owned loop and source ticks. While source100 or its residual source0
momentum is active, ordinary attacks, crouch/jump transitions and
auto-turn are suppressed rather than claiming unverified cancellation.
This includes the source0 residual interval, a deliberate restriction
relative to arbitrary native running. True native F,F timing and
interactions, guard/HitPause/global controllers, runjump/preState100,
source105 backdash, screen boundaries/push/collision and full original
archive compatibility still need evidence. No official slot is opened.

## Verification

- Python Q8–Q22: 50/50. New tests initially failed against Q21 because
  the host/domain was unmapped. Both actual original synthetic CMD
  archives compile with eight moves and a ninth (run) route; bad route,
  wrong scope and lossy values refuse source admission.
- Actual BattleSimulation.Step: 16 original fixture matches, both
  seat/facing layouts, 1,248 steps and 1,248 independent serialized
  restores. Four genuine entries (44 run ticks, six AIR loops), four
  same-tick releases and twelve residual stop ticks. Twenty attempted
  locked attacks suppressed; four legal attacks after stop. Twelve
  negative match variants (wrong-direction history, held first F and
  expired time) never enter run. Five tampered definitions and three
  invalid run checkpoint variants rejected. Assertions check actual
  world displacement, binary32 velocity, AIR tick, root source and
  complete serialized checkpoint bytes.
- Q20 generated 16 JSON files byte-identical; 2,560 real motion
  steps/restores repeated. Q21 local run gate repeated 7,056
  steps/restores, 432 release cases and 13 rejection cases. Existing
  CS8602 only.

Pinned public Ikemen source revision 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.
No native executable, complete Core, O2, Godot or authorized original
character archive run. The 100 route links within the new opt-in
fixture-backed scope only; original whole package closure remains 0/5.
No main or formal assets changed.

## Reproduce

```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/public_run_archive.py --out /tmp/q22-run --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicRunCheck/PublicRunCheck.csproj -c Release -- /tmp/q22-run
python3 -B tools/Q8/common_run_archive.py --out /tmp/q22-local
dotnet run --project tools/Q8/CommonRunCheck/CommonRunCheck.csproj -c Release -- /tmp/q22-local
python3 -B tools/Q8/motion_archive.py --out /tmp/q22-motion --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/MotionCheck/MotionCheck.csproj -c Release -- /tmp/q22-motion
```
