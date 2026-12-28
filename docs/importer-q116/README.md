# Q116: actual original two-HitDef normal set 215, 230, 235

Base Q115 `24c8a93d727ed1b75230581eb080cbf375669467`. A new explicit `ParseWideTwoHitSet` host and `Q116/C/ActualRugalWideTwoHitSet` checkpoint marker extend the actual standing source path to 230 and 235, keeping the narrow Q115 factory/schema unchanged. The admitted source ranges are gap 40–<56 (215/235) or 60–65 (230); quiet standing original Krizalid, no walls, no extra input after attack, no formal role exposure. Unproved contact/phase still rejects. The normal set's source program, source bank and separate paid first/second epochs are shared rather than duplicated.

| Original state | Actual first/second source activation | At second contact | Finite body duration |
|---|---|---|---|
| 215 | t6/t9, sites 2/3 | attack AIR 6, receiver 5012/1 | 34 |
| 230 | t12/t15, sites 2/3 | attack AIR 7, receiver 5002/1 | 46 |
| 235 | t6/t24, sites 2/3 | attack AIR 11, receiver 5017/2 | 50 |

The added 235 activation arrives later in the first reaction, so the first receiver clock and position are still advanced through its real recovery before the second contact. The first receiver epoch is retained and verified, with the new paid epoch built using the actual shared `fvar(20)` value 0.5 and independent source RNG/latch. The second paid combo count drives the original bank to 1/3. Actual post-contact bank 36 during the second freeze is 16/17/18 for 215/230 and 1/2/18 for 235; Q116 only adds the observed 235-specific values. Source move IDs in both emitted payments correspond to the actual state. The geometry is based on the actual attacker/receiver displayed AIR and position bits, not neutral or a precomputed trace. The source certificate checks pinned authored ground HitDefs and native nonfall/juggle/target reset/hitcount anchors. It does not prove a fresh native whole fight, player rendering, or arbitrary unverified paths.

## Verification

Regenerate the Q114/Q115 original private inputs. `P`, `REF`, `GO`, `ARCHIVES`, and `REACTION` have the same meaning as in `docs/importer-q115/README.md`. No archive, original assets, generated product or raw trace is committed.

```sh
export PYTHONPATH=tools/MugenImporter
python3 tools/Q116/source_certificate.py --archives "$ARCHIVES" --engine "$REF" --normal "$P/normal.json" --global "$P/global.json"
dotnet run -c Release --project tools/Q116/HitSetCheck -- "$P/global.json" "$P/slice.json" "$P/identity.json" "$P/motion.json" "$P/horizontal.json" "$P/normal.json" "$P/geometry.json" "$P/contact.json" "$P/crouch.json" "$P/peer.json" "$REACTION" /tmp/q116-live.json
python3 tools/Q114/native_live_reaction.py --product "$REACTION" --engine "$REF" --go "$GO" --live /tmp/q116-live.json
```

Observed red (Q115 missing broader authority), then green across all three states, both seats, two seeds (1/191702), two initial gaps per state:

- 24 actual two-hit routes, 2,264 deterministic restored `BattleSimulation.Step` updates, 48 independent damage events, 24 actual dual returns, 168 rejected invalid mode/schema/receipt cases, including cross-mode old/narrow host rejection. Every event carries the correct original `source-state-N` identity. The old default wide host rejects these later paths as before.
- Damage pair examples (seeds 1/191702): 215 `93+45` / `89+45`; 230 `149+70` / `146+70`; 235 `98+50` / `94+47`. All have 200 cumulative attacker power and 30 receiver power; no duplicate charge during freeze or return. Actual second activation native extracted animation and AABB comparator matched **24/24**, all hit, three actual receiver action/element combinations; the exact clock and overlap bits matched. Native source anchors for both added authored states match.
- Narrow Q115 old mode: eight routes, 680 restored updates, 16 payments, 48 rejects, original private second-contact receipt byte-identical (SHA-256 `9bdc296f1133543cdf7973e13bbe8a9a41113b09b44ee0c0731705db4873c9ee`).
- Q114: 136 actual routes, 9,472 restored steps, 136 once-only first payments, 120 returns, 16 original later fences, 3,588 geometry observations; original private receipt hash `0d864a1721e7254208666b6c5da7bf143fc13a57517e4968f7addbfe3720a1bb` unchanged.
- Q112 composed opening/walk: 16 routes, 4,160/792/624 restored steps, 4,952 Q90 exact comparisons, 16 payments/dual returns, 160 rejects, 472 actual live geometry observations; original private receipt hash `cfcdd003bcde78e1edd57742edd800ac3421ca08d44666dc2b751f31f38d918e` unchanged.

No full Core suite, Godot or fresh full native duel performed in this sparse cloud run. Trip state 430 is still a contact-boundary-only route, no fall or recovery settlement; arbitrary repeat moves, other hit eligibility and complete character import remain outside this candidate. Whole package final links remain 0/5.
