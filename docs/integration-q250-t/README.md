# Q250-T: original forward normal/short flight and the pre-header floor event

Exact parent: `e5504e6843e71b89a265ead91c3175ac2ab4ab87` (Q248). This candidate extends a separately admitted source-only Runtime gate, not the current roster or live BattleSession. The original archives and actual native trace projections remain private. Authoritative full-character closure is still 0/5.

## Scope and source

The two independently captured Q198 native runs contain four mirrored routes. First obtain the actual F371 airborne result by **executing Q248** from the F366 prepared frontier using the actual physical inputs, not by assigning the future raw F371 pose. The resulting launch enters 50/42 (normal hold) or 55/49 (short tap).

- Time-positive source 50/55: evaluate the pinned ordered trigger AST. The only potential late normal-jump body site tests `vel y > -2` and whether `Anim+3` exists. The complete original action inventory has 854 distinct IDs and no action 45; no later positive site fires for the four routes. The short route's sites are time-zero only. The original binary32 X/Y integration and gravity .56 are applied before checking ground entry.
- **Do not assume free horizontal motion for every subsequent tick.** The earlier actual traces show three initial air-ground push updates per normal route and four per short route. The native equal-priority, unit-scale size-box test requires Clsn2 intersection too. Use the exact original air and ground size constants, static AIR Clsn2 and the reviewed equal-weight/factor defaults from Q220. A separately pinned projection provides only the other crouching actor's **pre-collision pose** as the external collision input; both actors' post-collision positions are *observations*, never input. Compute overlap, split it, apply opposite displacements, then tick the jumper animation. The admitted quiet peer stays on the ground, no hit or freeze, scale 1, no stage clamp or corner redistribution. The native draw indices and both collision boxes are checked against the source products.
- At native `actionRun`, the ground test uses vertical velocity after `posUpdate` and ground/platform height zero. If the positive airborne position reaches or crosses this floor, return an entry to state 52 **before** its body/header, preserving X, Y overshoot, old animation and velocity. No later landing action or received frame is used. The first ground entry is F407 for the normal hold and F400 for the short tap, on both physical seats.
- The peer body/turn, other negative-state banks and global schedule, actual hit/cancel/AI, nonunit zoom, different ground/platform, corner and full landing/return are not admitted. The scoped positive source body's RNG does not consume a draw; no claim about global RNG advancement by the other actor.

Engine basis: [official pinned character integration and floor check](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12508-L12537) and [push detection, size overlap, Clsn2, equal-priority weighted displacement](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14524-L14750) at Git blob `82c17cfd35a9a404979b97f0aa708b10a441e837`. Existing Q220 grounded defaults and exact unit geometry are cross-checked. This does not claim general engine equivalence or newly run private native captures.

## Reproduction

Use the exact authorized original ZIP, the authenticated paired Q198 capture directory (private), and the parent Q248/Q222/Q220 private source products. Keep all generated JSON outside the repository. These four generators produce fixed private byte streams; both independent old native captures agree.

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter"
python3 tools/Q250/flight_product.py "$TERRY_ZIP" "$P/flight.json"
python3 tools/Q250/push_product.py "$TERRY_ZIP" "$P/push.json"
python3 tools/Q250/native_flight_cases.py "$Q198_PAIR" "$P/native-flight.json"
python3 tools/Q250/native_push_cases.py "$Q198_PAIR" "$P/native-push.json"
dotnet run --project tools/Q250/FlightCheck -- \
  "$P/flight.json" "$P/push.json" "$P/native-flight.json" "$P/native-push.json" \
  "$Q248_JUMP_SOURCE" "$Q248_NATIVE_PREP" "$Q222_DETECTOR" "$Q222_COMMAND" \
  "$Q222_BODY_MODE" "$Q222_PHYSICAL" "$Q220_OPENING"
```

The source generator pins the actual original archive, full AIR action inventory, ordered source body and constants. The collision generator fixes original size and AIR Clsn2; it refuses size/scale or weight overrides rather than silently assuming equivalent defaults. Native generation checks each raw trace against the existing manifest before comparing two runs. Products are separately fingerprinted and must not enter Git.

## Acceptance

| Evidence | Result |
|---|---:|
| Computed Q248 preparation ticks | 24 |
| Later airborne/ground-entry updates and serialized restores | 130 / 130 |
| Original air-ground push updates | 14 (6 normal, 8 short) |
| Pre-header floor entries | 4 (two mirrored normal, two mirrored short) |
| Positive and boundary checks | 10,155 |
| Expected refusals | 917 |
| Exact prior gate invocations | 9 / 9 |

The normal floor entry has X = ±139.595703125, Y = 2.960026741027832, vx = 3.5, vy = 10.720002174377441; short entry X = ±113.345703125, Y = 3.5999770164489746, vx = 3.5, vy = 8.799999237060547. X is reflected by physical side; source-local vx stays positive. These are calculated independently from the Q248 launch and collision frontiers; the native state-52 pre-header transition is the oracle.

Red against the exact parent: the new source-owned flight API is absent (compiler CS0103/CS0246). Final independent build and real check exit zero. All four original-derived private products were regenerated and compared byte-for-byte. Deliberately altered source bytes, unproved launch bank/velocity, incorrect cursor clock/gravity/X carry, unsupported physical/AI input, missing/airborne peer, and attempted after-floor collision authority all refuse. All eight previous Q246 invocations (fulltail, tail, return, recovery, thawed, frozen, due, linked) and the Q248 preparation probe were rerun. Every scoped PASS line matched its existing Q248 receipt. No full repository or Godot regression was run in this bounded source-only slice. Existing CS8602 in BattleSimulation.SourceObjects.cs remains.

No source raw archive, projection, actual assets, or user data is published. No live scene, Windows, multiplayer, fresh original-source engine run or release acceptance was claimed. Next scope is positive state 52→53/turn and landing return.
