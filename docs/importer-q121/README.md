# Q121 — generalized real two-action source matrix

Parent Q120 `5461eee145a7589325cb850f1eb4a4273eea97a4`. New explicit `ParseWideRepeatMatrix` / `Q121/C/ActualRugalRepeatMatrix` authority. Q120 remains the previously admitted single repeated jab. Q119 and earlier retain their own boundaries.

The previous paid source episode can be a stationary or moving single ground normal, a double-HitDef normal, or the actual 430 Trip and wakeup route. After both actors return and the real 16-tick neutral tail, physical input schedules the new original normal in the same battle; standing/crouch posture and source CMD select the candidate body. This is not a fresh match or a second independently initialized source fixture. The next actual positive body may move (210) and must use the real source root coordinates; a new collision uses the actual recipient State0 displayed AIR, with the fresh HitDef identity, payment clock, and actual source damage factor reset. New paid health and both power start from the exact previous terminal ledger (single, double, or Trip). All actual runtime steps replay deterministically from that entry. Prior Trip wake duration banks 15/17 are admitted only when the actual archived first Trip epoch proves them, without pretending the *new* receiver is in Trip.

The matrix is additionally restricted by the source geometry witness, not claimed as all possible commands or all distances. First410 has no candidate at this tested gap; wrong posture, early action, dual/Trip second action and unsupported distances refuse. No third action, guard, active opponent, walk transition, KO/walls, full native duel, realtime frame budget or whole-role import is claimed.

## Candidate generation and live receipt

The independently generated source scan uses 24 actual first anchors, both seats, seed1, actual idle AIR and both adjacent native display clock offsets. Its 52 geometry candidates represent 26 distinct first/second pairs:

| First source state | Actual supported second source states |
|---|---|
| 200 | 200, 210, 220 |
| 205 | 200, 210, 220 |
| 210 | 200, 210 |
| 215 (two hits) | 200, 210 |
| 220 | 200, 210, 220 |
| 225 | 200, 210, 220 |
| 230 (two hits) | 210 |
| 235 (two hits) | 210 |
| 400 (crouch) | 400, 410, 420 |
| 420 (crouch) | 400, 410, 420 |
| 430 (Trip + wake) | 410, 420 |

Candidate SHA-256 `fdfbe01f4eb9a2227e7684a9b2d99acf41e5cad3dd9c5d6f772bebe157ec8bdc` reproduced byte-identically.

Unlike the candidate scan, actual host red/green ran every pair, both seats and seed1 plus seed191702, **104 complete source two-action routes**:

- 9,428 pre-second exact Q119 differential/restore steps (only explicit new schema/authority markers stripped); 4,432 actual second-episode checkpoint restores (state/events identical).
- 120 prior paid hits preserved, 104 fresh payments, no duplicate previous settlement; all 104 routes returned both actual source bodies. Cumulative health, both powers and actual source RNG/position retained.
- 104 actual contact-time/AIR-element/same-source geometry checks with freshly reset source damage factor. Independent receipt verification: 96 same-element collision bit pairs equal the earlier prospective source scan; the other 8 use different adjacent AIR elements and are checked against the precise actual element in the live test.
- 728 selected wrong-host, nested origin, schema, cursor, clock and terminal continuation refusals. Another 14 actual unsupported matrix-scope refusals (early input, far separation, wrong posture, rejected first410, unproved second multi-hit/Trip).
- All four suites: 26 routes each, 2,357 prior and 1,108 second restores each, 26 new payments and 182 selected refusals each. Zero unresolved candidates.
- No original files, generated private source products, or raw traces committed.

Private receipt hashes:
```
seat0 seed1       8727607a73e81db2c1d62153deadfc6dbb86504a928ee1f43117a6a5f11c9505
seat1 seed1       b26055ed4f6b02135881e4896283edf23329463b0d9751f4e1710b5aa7c2386b
seat0 seed191702  8802958522b26b5670086ef7e63d04627af7e502ce3c1cdd3e16d2ae4184359a
seat1 seed191702  d580d036ec305e5fbbbcdc5e259ff18e0dca4c38e823a11adeff30e1e2ba9241
```

## Run
Using the same authorized Q114 inputs plus Q113 geometry and Q117 Trip product:
```sh
args=("$P/global.json" "$P/slice.json" "$P/identity.json" "$P/motion.json" "$P/horizontal.json" "$P/normal.json" "$P/geometry.json" "$P/contact.json" "$P/crouch.json" "$P/peer.json" /tmp/q113-geometry.json /tmp/q117-trip.json)
dotnet run -c Release --project tools/Q121/CandidateScan -- "${args[@]}" /tmp/q121-candidates.json
for seed in 1 191702; do
  for seat in 0 1; do
    dotnet run -c Release --project tools/Q121/MatrixCheck -- "${args[@]}" /tmp/q121-candidates.json "/tmp/matrix-$seat-$seed.json" "$seat" "$seed"
  done
done
dotnet run -c Release --project tools/Q121/MatrixFence -- "${args[@]}"
python tools/Q121/verify_matrix.py /tmp/q121-candidates.json /tmp/matrix-0-1.json /tmp/matrix-1-1.json /tmp/matrix-0-191702.json /tmp/matrix-1-191702.json
```

## Legacy gates
- Q120: 4 complete repeated routes, 924 prior differential and 124 second restores, 16 total source events including far controls, 56 refusal gates; receipt `b59b9c4434c298361722ee3ca05755f8440f7f25421fbb404213d67ee4b6d84b`.
- Q119: 48 actual first routes, 3,880 prior differential and 768 tail restores, 60 original payments, 384 refusals; receipt `021cda67a4415b0c7cc37f05649425c8ad1376424d13df209819a78383113e33`; 12-anchor prospective geometry / cap probe `d1cfb86041b7c53e3da3eeb3c0a3a77dc370857387d70dbe4abcfaf00230bd31`.
- Q118: 96 routes, 7,760 restores, 120 payments, 768 refusals; receipt `bb3d519a2c908917a0994a751517fd4fa620eec568b1f8b6bc8f04ca656169ad`.
- Q117: 8 Trip routes, 1,120 restores, 8 payments, 48 tamper refusals; receipt `cb256c12ee959729dcb292b97cfcc76218616f14a4c2f2668b4a59f94cf6b494`.
- Q116: 24 dual routes, 2,264 restores, 48 payments, 168 refusals; receipt `9737ad0d8bc24cf0bb3df3d53ab643fcd8e6dbeaf117329cd2dd28b8ce00fe11`.
- Q115: 8 dual routes, 680 restores, 16 payments, 48 refusals; receipt `9bdc296f1133543cdf7973e13bbe8a9a41113b09b44ee0c0731705db4873c9ee`.
- Q114: 136 routes, 9,472 restores, 136 payments, 120 dual returns and 16 existing fences; receipt `0d864a1721e7254208666b6c5da7bf143fc13a57517e4968f7addbfe3720a1bb`.
- Q112: 16 composed opening/walk cases, 4,160 opening restores, 792 motion restores, 624 combat restores, 4,952 exact Q90 comparisons, 16 payments, 16 dual returns, 160 refusals and 472 reaction observations; receipt `cfcdd003bcde78e1edd57742edd800ac3421ca08d44666dc2b751f31f38d918e`.

All nine legacy receipts and the prospective candidate scan reproduced byte-for-byte.
