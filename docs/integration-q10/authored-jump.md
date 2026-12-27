# Q10 — narrow authored State 40 to external 50, authored 52 and external 0

Parent: `1d28e744e2b360b0485a301dd5bd5d6c39daa995`. Opt-in only, no
roster changes. This is the actual NewKOF BattleSimulation source-host
adapter, not a complete MUGEN -1 scheduler. Two original synthetic archives
are used; the private five real packages were unavailable in the cloud.

## Projection and exclusions

The explicit `controlled-standing-authored-jump-v1` scope admits exactly
one grounded command attack, authored 40, authored 52, external common
0 and 50. State 40 must be S/I/S with ctrl=0, owned finite nonattacking
AIR40, two ordered controllers (literal vertical VelSet followed by
ChangeState to 50 with ctrl=1, both AnimTime=0). Its finite AIR duration
must equal the configured host preparation window (1–30 ticks), no
advanced movement. NewKOF's existing Up entry selects the preparation;
the source-owned clock and literal velocity control departure, rather
than the host's direction or jump height. The public, pinned external
State 50 continues the position-before-gravity and held AIR clock; on
contact the owned 52 returns to external 0. Direction-dependent authored
velocities, common/external 40, descending AIR variants, other controllers,
arbitrary -1 routes, air attacks, and whole packages remain outside this
certificate. Host jump kind is not a newly verified source variable.
The fixture proves uninterrupted flights; incoming interruptions and
pause combinations in the new prep have not received separate native
parity acceptance.

The runtime validates the wire inventory, finite clock, host duration,
vertical velocity, phase countdown and ownership; snapshot clock drift
is rejected. Late archive gaps revoke the route credit. Old scopes keep
their existing generated JSON.

## Verification (Linux cloud; no Windows or Godot run)

* Red: new importer tests initially rejected the unknown host, and real
  runtime fixture load rejected the new fields. Green: focused Python
  Q8–Q10 suite 18/18; all 80 older fixture JSON files byte-identical
  (Root 32, Set 32, Air 16).
* Q10 actual Core: two original archives, Amber 3 prep ticks and launch
  y=-6; Slate 4 prep ticks and launch y=-5; each seat, roster order and
  neutral/forward/back input combination. 720 Step and 720 serialized
  checkpoint restores, 12 preparations / 42 prep ticks, 12 flights /
  264 flight ticks, 12 owned landings, 12 standing returns, 12 subsequent
  command actions. Eight wrong definitions, three invalid prep snapshots
  and three invalid flight snapshots rejected. Fixed vertical source
  velocity is proven against both directional input and different host
  high/short jump choices.
* Legacy probes: RootCheck 464 steps/restores, 16 entries and returns,
  16 freeze ticks, eight hits and four landings; SetCheck 480 + 800
  steps/restores, 48 entries/returns, 24 hits; AirCheck 720 steps/restores,
  12 flights/landings/returns, 288 flight ticks. Exact outputs match Q8/Q9.
  Existing CS8602 warning remains.
* No full Core/Python, O2, Godot, original packages, or native Ikemen
  execution was performed in this Q10 run. Full character closure remains
  0/5; do not merge or expose hidden roles on the basis of this gate.

Reproduction from the checkout with the three pinned public Ikemen files
in an isolated directory (source pin and digests in Q9 report):
```sh
export Q8_IKEMEN=/path/to/pinned-ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/jump_archive.py --out /tmp/q10-jump --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/JumpCheck/JumpCheck.csproj -c Release -- /tmp/q10-jump
```
Older archive generators and RootCheck, SetCheck, AirCheck remain
unchanged in behavior. No binaries, original packages or private assets
are included.
