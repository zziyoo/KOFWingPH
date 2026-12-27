# Q23 — optional owned descending AIR in selected public flight

Base Q22 da7a2a3253a9a93893e36dc5e3db81535ffdfe92. Separate candidate,
no main or formal character changes.

## Real source and compatibility

The selected public Ikemen State50 at pinned source revision
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`, `data/common1.cns.zss`
145–154, executes its original time=0 direction selection and then the
original persistent(0) conjunction: source vertical velocity strictly
greater than const240p(-2), the owner has animation+3, and the current
animation is in 41–43. Its actual ChangeAnim targets animation+3.

Opt-in `controlled-motion-common-run-descent-v1` extends Q22's source
host. At least one optional descending AIR44/45/46 must exist, alongside
all three ascent AIR41–43. Each present descending animation must be
unique, non-attacking, have finite positive prefix durations and an
infinite final held element, and be owned by the same source archive.
Missing optional actions stay absent. The earlier host still rejects
descending AIR; the new host cannot silently supply missing images.
All prior action, run, walk, crouch and return gates are retained. The
actual ordered State50 block digest is unchanged.

The local evaluator accepts the persistent receipt only for the verified
descending AIR/time case; a genuinely satisfied source predicate sets
the bit on the transition. Core executes the selected controller during
actual flight using the already-proved pre-physics native vertical
velocity (reconstructed from the post-gravity fixed-point host). The
animation switches at the strict threshold, never at equality. The
nullable CommonDescentStartTick preserves the exact source change tick,
reconstructs the persistent receipt, and resets the finite prefix clock
only once; the held final element remains held until landing. Snapshot
validation checks owned AIR/clock and cross-checks the receipt's original
threshold crossing against current free-flight velocity and elapsed
source ticks, including when the AIR cursor has saturated on the last
element. The field is absent on old scopes, untouched ascent, and the
public 52/0 landing chain. A second jump executes the descent anew.
This is not a claim about arbitrary AIR timing, air attacks, altered
gravity, flight interruption, a source-specific landing/body without
proof, or full native engine execution.

## Gates

- Python 52/52, including two new descent tests. Against Q22 red was
  unmapped host; the first runtime attempt also failed the old finite
  AIR gate. Final gate admits only the verified owner inventory.
- Two original synthetic source archives (Amber has 44,45,46; Slate
  has 44,46, intentionally missing 45). Real BattleSimulation.Step
  twelve dual-seat combinations, 864 steps and 864 independently
  serialized restores: 264 flight ticks, 10 true descending changes,
  12 exact equality samples that remain ascent, 26 missing-AIR
  post-threshold ticks that remain ascent, 116 held descent ticks,
  12 landings, 12 returns, 12 legal post-landing commands.
- Two more real matches, one per seat, two consecutive neutral flights
  apiece: 192 steps and serialized restores, four fresh flights and four
  fresh persistent transitions. Combined real steps/restores 1,056.
- 45 local controller evaluations/restorations (including a deliberate
  velocity reversal after the one-time change), four malformed owner
  documents and four invalid runtime checkpoint receipts rejected.
  The fourth receipt is forged after the held AIR clock has saturated,
  and cannot pass by matching the final animation index.
- Q22 16 regenerated JSON files byte-identical; 1,248 actual run host
  steps/restores repeat. Q13 public jump check without descent: 1,400
  actual steps/restores, 20 full jump entries/landings/returns repeat.
  Existing CS8602 only.

## Reproduce

```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/descent_archive.py --out /tmp/q23-descent --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/DescendingFlightCheck/DescendingFlightCheck.csproj -c Release -- /tmp/q23-descent
python3 -B tools/Q8/public_run_archive.py --out /tmp/q23-run --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicRunCheck/PublicRunCheck.csproj -c Release -- /tmp/q23-run
python3 -B tools/Q8/public_jump_archive.py --out /tmp/q23-jump --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicJumpCheck/PublicJumpCheck.csproj -c Release -- /tmp/q23-jump
```

No new original authorized character package access in cloud, no native
Ikemen executable, full Core, O2, or Godot run this round. Real whole-package
closure remains 0/5. The restricted new source-backed fixture host is
not release acceptance.
