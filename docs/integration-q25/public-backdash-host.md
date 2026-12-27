# Q25 — restricted source-owned BB backward hop host

Base Q24 08aecc6f1e656317132b6e590dfb3da4b85cf139. Independent candidate;
no main or released assets/roles changed.

## Admission and execution

Opt-in `controlled-motion-common-run-backdash-v1` inherits Q23. A genuine
authored CMD B,B direction-only definition and sole literal State -1
S/ctrl/command transfer to selected 105 are required, alongside the
existing FF and eight owned attack routes. The explicit local recognizer
contract admits only relative Back, Neutral, Back with a new edge on
the last Back and within the original bounded time (not beyond retained
motion history). The first Back enters existing public20, release and
zero residual precede the second Back. No fabricated attack
CommandDefinition. Wrong direction, alias/duplicate name, other state
destination/transfer operands, unknown states and old scope reject.
The source report includes actual CMD entry line and selected public
105→106→0 controller edges.

The existing Q24 local source program is bound to the same owner
standing source, exact original AIR105 and AIR47 (the shared landing AIR
for these fixtures), and exact native binary32 trajectory that round-trips
to 16.16. BattleSimulation bypasses the unrelated advanced movement FSM
only for this admitted BB owner/entry. It runs that source controller
once in the motion phase, commits the source's native cursor, and projects
world X using facing; world height is max(0,-nativeY), retaining the
native below-floor overshoot in the cursor until the next 105
controller. Source 105 uses BackDash, 106 BackDashLanding with its
own remaining 8-Time lock count, and 0 Standing. Generic host velocities
are zero while the source owns the movement to prevent double advance.
Source 106 executes at Time0 on the following action tick, snaps Y to
zero and applies threshold and friction once. Source0 executes on
106 Time7 with ctrl1, and residual stop remains owned until settled.
There is no early generic aerial landing or duplicate gravity.

The nullable `CommonBackdashCursor` and `CommonBackdashDust` serialize
only in this scope. The latter is the actual Q24 MakeDust request
receipt at committed State106 Time3 (source controller Time2). It is
validated against the cursor and disappears the next tick; restoring
a preceding checkpoint deterministically repeats the same request.
No actual particles/audio/render or event-stream delivery is claimed.
Facing already toward opponent and no stage clamp are required.
While the source owns motion/ground recovery even after native
Ctrl becomes true, unproved attacks, jumps, crouch and other
cancellation remain locked by this restricted host; full MUGEN BB
command timing and arbitrary native interruption, active collision,
guarding and stage boundaries remain unproved.

## Gates

- Python Q8–Q25: 56/56, including two new actual archive route tests.
  New scope initially red against Q24; the first host fixture also
  correctly rejected mismatched host gravity until explicit owner
  gravity was configured. Final fixtures use alternate .75 and
  .375 native gravity, distinct backward launch vectors and threshold.
- Actual BattleSimulation.Step: 16 original synthetic matches,
  both actor/seat/facing combinations, 1,344 steps and 1,344
  independently serialized restore steps. Four BB entries, 44 air
  ticks, two below-floor native overshoots projected to world Y=0,
  four following-tick landings, 28 recovery ticks, four returns,
  four residual steps, four actual dust receipts, 36 locked attack
  attempts, four legal attacks after stop; 12 held/expired/intervening
  direction traces never enter BB. Four invalid definition and four
  tampered checkpoint/receipt variants reject. Separate near-stage
  scenario rejects the unproved stage clamp.
- Q23 generated 16 JSON files byte-identical; 1,056 original
  fixture-backed descent host steps/restores repeated (14 switch
  events). Q24 local backdash checker repeated 300 steps/restores,
  including 12 distinct dust requests and 13 rejection cases.
  Supporting Core build keeps existing CS8602 only.

Pinned public Ikemen revision 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0.
No full Core, O2, Godot or native engine executable, or original
authorized package runs this round. Whole five-package import closure
still 0/5; new linkage is confined to this opt-in fixture-backed scope.

## Reproduce

```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/public_backdash_archive.py --out /tmp/q25-bb --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicBackdashCheck/PublicBackdashCheck.csproj -c Release -- /tmp/q25-bb
python3 -B tools/Q8/descent_archive.py --out /tmp/q25-descent --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/DescendingFlightCheck/DescendingFlightCheck.csproj -c Release -- /tmp/q25-descent
python3 -B tools/Q8/common_backdash_archive.py --out /tmp/q25-local
dotnet run --project tools/Q8/CommonBackdashCheck/CommonBackdashCheck.csproj -c Release -- /tmp/q25-local
```
