# Q89 · Authored owner crouch lifecycle

Base Q88 `1b3effa206e958533c92661e8bd867e425eb84d1`. This is the next motion dependency, not full character linkage.

The generator reads Rugal's authorized DEF-selected own common library: exact 10/11/12 (3+1+1 controllers), not a generic Standing or public crouch replacement. It verifies the same Q65 standing return product, pinned native source, original Down and HoldDown commands, real AIR 10/12 [1,2,3], and AIR 11's one indefinite element (-1). The original crouch/stand frictions are .82/.85. The private 2,696-byte product was independently regenerated twice with distinct Python hash seeds, byte-identical SHA-256 `6fb654a53c0f0b3c5c86a3a27751213e6588204cb64c8a5416c2cee78d2ba744`. It is never committed.

The stationary human-only executor follows pinned actionPrepare: Down from standing chooses 10 and clears X; releasing from crouching chooses 12; repreparing Down during 12 can re-enter 10. It evaluates actual body triggers/effects in order. State 10 Time=0 fires the source .75 velocity multiplication after native clear; AnimTime=0 enters 11. On release, authored State 12 AnimTime=0 enters actual owned 0, whose original ChangeAnim and NotHitBy body executes in the same step. State 11 keeps the indefinite AIR and independent increasing clock. Control remains inherited in the admitted human route. State 11 turn animation 6 and nonzero AI var(59) change are fenced, not claimed implemented. X remains stationary; no nonzero slide, collisions, opponent or global controller schedule is tested here.

## Focused verification

Both facings, three real control-bank stamps (0/133/385), and five input patterns (normal hold/release, early release from 10, repress mid-rise, 33-tick hold, 400-tick indefinite hold). 30 cases, 3,480 source local Steps/serialized restores; 36 starts/actual VelMul, 24 hold entries, 36 rises, 30 completed neutral returns, 180 rejected input/cursor/control cases. Every step asserts source states, AIR/time, previous state, posture, inherited control, no movement, exact retained control stamp and physical command edge/hold. Return executes actual source 0 immunity where stamp=0. Q65 canonical and legacy motion products both 5,520 Steps/restores and 18 rejects.

```sh
PYTHONPATH=tools/MugenImporter python3 tools/Q89/crouch.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/crouch.json"
dotnet run -c Release --project tools/Q89/CrouchCheck -- "$PRIVATE_OUT/crouch.json" "$PRIVATE_OUT/motion.json"
```

Next is actual global integration: native stateChange1 sets new StateNo/Time while StateType/physics/anim are applied by StateBytecode.init only after -3/-2/-1; the pre-header posture must be retained, not replaced early. The local standalone program does not prove that interaction or active BattleSimulation crouching, attacks, turning or real native engine replay. No new native capture, render/audio or full Core/O2/Godot. Five whole-role links remain 0/5. Only text sources and sanitized evidence, no visibility or main change.

Merged-tree regression: Q84 ordinary 2,144 + 1,840 Steps/restores, 32 contacts/payments and 304 rejects, Q85 8 valid roundtrips/steps and 16 hybrid/wrong-host rejects. Existing CS8602 retained.
