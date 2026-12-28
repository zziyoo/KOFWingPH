# Q73 — ordered Rugal negative-state quiet execution

Base: Q72 `5fa5061f4a725a7413569e6075fce7c51b3f43c9`. This extends the private source compiler and bounded root/command-helper composition, not the production roster. All three authored negative controller lists are compiled in full and visited in actual -3, -2, -1 order, before Q68's local helper-body phase. The previous two source formats are retained byte-for-byte.

| State | Actual authored controllers |
| --- | ---: |
| -3 | 166 |
| -2 | 249 |
| -1 | 57 |
| Total | 472 |

Only the quiet human, single-owner, initial-round, ground 0/20 scope is admitted. The source AI detection, peer identification and helper-local bank lookup are evaluated, rather than skipping entire controller lists. The peer is a pinned Rugal or Krizalid with explicit quiet observations including enemy var(11)=0. The Q68 State 12000 child only writes its local slots 1 and 2; the admitted child slot 59 remains at its zero initialization. No actual ChangeState out of the quiet scope is implemented. In a fresh quiet frame the FF command reaches -1 ordinal 28 and is explicitly rejected, and AI0 reaches the nonquiet AI latch and is rejected. Nothing from either rejected frame is committed. Existing hitpause gates, group order, persistent HUD, shared RNG and Q68 child identities are retained. Peer geometry and timing remain provided observations, not live BattleSimulation state.

## Verification

* Q73: 16 cases, 640 steps and JSON checkpoint retries, 302080 controller visits, 1920 RNG draws checked with independent Park-Miller arithmetic, 32 helper births, 640 diagnostic requests, 128 rejected calls. Both seats, two seeds, two known peers, two gaps, palettes 1/11.
* Q72: 640 steps, 159360 visits, 1920 RNG, 32 births, 640 diagnostic requests, 80 rejected calls.
* Q71: 480 steps, 73440 visits, 960 RNG, 24 births, 48 HUD creation, 2856 requests, 72 rejected calls.
* Three generated private products for Q73 are byte-identical across the run's default environment and PYTHONHASHSEED 11 and 29. SHA-256 `1c4c9fb6ca80da3390e0fb3dbdf7a238f358ce26489a04c398a51cb33f857780`. Old Q71 and Q72 product hashes unchanged.
* Compile succeeded with existing CS8602 in BattleSimulation.SourceObjects.cs.

Reproduce with authorized private archives and the previously pinned engine checkout:

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 tools/Q67/dynamic_helper_ids.py --archives "$ARCHIVES" --engine "$ENGINE" --out identities.json
python3 tools/Q68/command_slice.py --archives "$ARCHIVES" --engine "$ENGINE" --out slice.json
python3 tools/Q71/global_prefix.py --archives "$ARCHIVES" --engine "$ENGINE" --globals --out globals.json
dotnet run -c Release --project tools/Q73/AllGlobalCheck -- globals.json slice.json identities.json
```

No source archives, generated products, binaries or native traces are committed. No native engine, Godot render or full suite was run for Q73. No new actual whole-character BattleSimulation linkage or formal character visibility. Complete original-package closure remains 0/5. Next: bind this restricted domain to actual actor/command/geometry state and integrate authored root motion, then implement reached human transitions rather than raising the unsupported-route boundary silently.
