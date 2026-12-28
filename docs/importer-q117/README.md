# Q117 — source-owned Rugal 430 Trip settlement

Independent candidate from Q116 `98670ff4ccb1e24b069e21617fa344cb1347031e`. Explicit `ParseWideTrip` / `Q117/C/ActualRugalWideTrip` authority. This is a bounded genuine BattleSimulation route, not a full imported character or a native engine match. Formal characters, normal gameplay routes, and the five-package import matrix are unchanged. Q116 two-hit authority remains separate.

## Source authority
- Authorized original Rugal 430 HitDef site 2, time 12; crouch normal Trip, no fall recovery. Native source 5070/5071/5110/5120/0, recipient data/animations, and host transitions authenticated from original archives and public engine pin `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`. The generator verifies the exact common body, char.go defaults and original negative-state wake immunity request sites.
- Source product SHA-256 `5a72295db5e3ef7e66268d4588f9d1485edeeebf6cccb3dad9c10c6ac7b38201`. Actual source parameters, including binary32 world X/Y, gravity, horizontal damping, floor threshold and wake AIR timing, remain bound to the source product.
- Real host advances the attacker's original positive body and negative prefixes against the observed receiver phases; one payment; actual receiver clock and persistent source cursor. 5070 shake, 5071 flight, 5110 knockdown/ground-feedback request, 5120 getup, then actual recipient State 0. Public Y is clamped at the ground while native down-positive position bits remain authoritative. Ground and immunity source requests are recorded; general future-hit/immunity application and actual audio/visual playback are not proved by this one-contact route.
- No guard, wall, KO, second hit, arbitrary input after recovery, opening path, or combined Q116+Q117 authority is claimed. Unsupported combinations continue to refuse. No raw source, extracted material, or generated original trace is included.

## Focused receipt

Both seats × 2 RNG seeds × 2 starting gaps: 8 cases, 1,120 per-frame checkpoint restores, 8 one-time payments, 8 historical boundary refusals, 48 tampered/foreign-host refusals. Actor returns to crouch at frame 89 and receiver reaches native state 0 at frame 140 in the scoped test; 137 or 138 damage, 100/15 power, all five reaction states reached. Independent Python source-parameter comparison: 712 cursor samples, 9,696 fields. This comparison is separate arithmetic/AIR timing, not a separately played native match.

Private trace SHA-256 `cb256c12ee959729dcb292b97cfcc76218616f14a4c2f2668b4a59f94cf6b494`.

Run with authorized original archives, pinned engine checkout, and the Q114 source products described in the earlier reports:
```sh
PYTHONPATH=tools/MugenImporter python tools/Q117/trip_source.py --archives "$ARCHIVES" --engine "$ENGINE" --normal "$P/normal.json" --out /tmp/trip.json
dotnet run -c Release --project tools/Q117/TripCheck -- "$P/global.json" "$P/slice.json" "$P/identity.json" "$P/motion.json" "$P/horizontal.json" "$P/normal.json" "$P/geometry.json" "$P/contact.json" "$P/crouch.json" "$P/peer.json" /tmp/trip.json /tmp/trip-trace.json
python tools/Q117/verify_trip.py /tmp/trip.json /tmp/trip-trace.json
```
No full Core solution, Godot visual recording, or new native two-player engine duel is asserted.

## Legacy gates
- Q116: 24 routes, 2,264 restores, 48 payments, 168 rejects; exact prior receipt `9737ad0d8bc24cf0bb3df3d53ab643fcd8e6dbeaf117329cd2dd28b8ce00fe11`.
- Q115: 8 routes, 680 restores, 16 payments, 48 rejects; exact prior receipt `9bdc296f1133543cdf7973e13bbe8a9a41113b09b44ee0c0731705db4873c9ee`.
- Q114: 136 routes, 9,472 restores, 136 payments, 120 dual returns, 16 existing refusal boundaries; exact prior receipt `0d864a1721e7254208666b6c5da7bf143fc13a57517e4968f7addbfe3720a1bb`.
- Q112: 16 opening-to-contact routes, 4,160 opening restores, 792 motion restores, 624 combat restores; 4,952 exact legacy comparisons, 160 rejects, 472 source observations; receipt byte-identical to the prior `cfcdd003bcde78e1edd57742edd800ac3421ca08d44666dc2b751f31f38d918e`.
