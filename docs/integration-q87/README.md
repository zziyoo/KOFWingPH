# Q87 · Original Rugal special opening and sole-owner Pause ledger

Frozen base Q85 `14c9f73ece2942c0b641c98d20beb8feb2100bb5`. Explicit standalone scheduler, not the Q84 active BattleSimulation entry. No formal roster or dependency closure changed.

The original 190 branch selects 192 for palettes 1/2/7/8 (12 is in the authored condition but outside the currently proved global palette domain), and 191 for the ordinary group. StartSpecial is explicit. Existing ordinary Start still rejects the paused route. The private source product from Q82 was regenerated and checked against the exact frozen digest. The separate profile verifier reads the authorized archive and pinned native source: 192 has seven controllers in order, 19 finite AIR elements and 378 ticks; the effect request 193 precedes Pause(120,120) at root time 0, S10,7 fires at time 60, and S0,1 at AIR element 2 time 0 (tick 164), not at initial entry. Both original command-helper and AI-helper creators allow movement during Pause. The effect itself declares pause movement time 99999. No sprite, effect or audio data was copied into the repo.

The owner advances its actual authored body and negative states through the one 120-tick Pause allowance. The optional immutable ledger records the sole-owner request and remaining allowance; the original engine source establishes buffered Pause and equal owner movetime. The companion uses original site 13 rather than normal intro site 12, with the distinct admission verified inside the shared helper scheduler. The actual 192 terminal changes to 0 and runs its owned body on the same step. The phase-2 matched root/child command observation retires the AI helper without resetting two command helpers or the shared random stream.

## Source scheduler verification

32 cases: both seats, mirror/foreign enemy identities, four proved palettes and two explicitly supplied phase observations. The waits 149/154 and first Ctrl observation 385 are bounded fixture observations, **not** native screenpack timing. The source body is executed on every step. All 12,352 source steps independently replay from serialized cursors, including 32 one-time Pause requests, 3,840 owner-authorized steps, 32 effect requests, 64 sounds, 32 special AI births and retirements, 32 same-tick neutral returns, and 166 rejection cases. Q82 product source check is a separate command.

```sh
PYTHONPATH=tools/MugenImporter python3 tools/Q87/special_profile.py --archives "$ARCHIVES" --engine "$IKEMEN"
dotnet run -c Release --project tools/Q87/SpecialOpeningCheck -- opening.json global.json slice.json identity.json motion.json
```

## Boundary

No new native full engine runtime, real screenpack, actual match Pause/peer freeze or presentation acceptance was performed. The ledger is deliberately not a general match Pause implementation; the opponent remains an observed quiet anchor. Unproved palette 12, active Q84 special handoff, other source behaviors remain closed. All five whole-package final links remain 0/5. No main, formal visibility, assets, private products or binaries were changed or uploaded.

Regression on merged tree: Q82 2,144 steps/restores (49 rejects), Q84 continuous ordinary 2,144 + 1,840 steps/restores (32 contacts/payments, 304 rejects), Q80 ground two full matches 5,272 steps/restores (42 rejects; Core only), Q85 8 valid steps/roundtrips and 16 wrong/hybrid host rejects. Existing CS8602 remains. No full Core/O2/Godot rerun.
