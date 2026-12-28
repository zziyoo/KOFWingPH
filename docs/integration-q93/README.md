# Q93 · Original Rugal grounded normal set

Base Q91 `a80e8f0ccfedb289c96d15b100858cb4a6f75f00`.

The private generator reads all 12 actual normal ChangeState entries from the authored -1 list (ordinals 36–47), with original order, near/far body-distance boundary 23, and original x/y/a/b and hold commands. It compiles the complete positive controller lists, actual headers, HitDef parameter expressions, finite AIR durations and offsets. The private product (73,891 bytes) is reproducible across two hash seeds, SHA-256 `6c4713409ba94e293a6bc39b2b87cf51d7d3c283d1b843f6a411a8529d71a37d`.

| Button | Far | Near | Crouch |
| --- | ---: | ---: | ---: |
| X | 200 | 205 | 400 |
| Y | 210 | 215 | 410 |
| A | 220 | 225 | 420 |
| B | 230 | 235 | 430 |

The human-controlled local body executor evaluates the actual selected route's source conditions and all reached positive triggers in order. It emits authored PlaySnd and HitDef requests (not actual playback, contact or payment), includes the original 210's three position changes with facing, and stops at the exact original terminal ChangeState request (0 or 11, not successor execution). Source 215, 230, 235 issue two HitDefs. Source 430 retains its Trip and low guard contract. Source numerical arithmetic retains integer division at base*var(50)/100 before floating variables and Ceil; this was confirmed against the pinned native BytecodeExp.div and old Q76 assertion. The source Random voice trigger executes even on frames where the later Time gate is false; HitDef samples use the same deterministic ordered cursor.

Source 215 has a degenerate Clsn1 at AIR element 7. This is preserved in the private product and marked unproved for geometry by the older positive-area importer; no rectangle is enlarged or silently dropped, no contact is admitted. The remaining 11 have positive-area boxes under the current parser. The local executor can audit the 215 source controller requests but is not a collision host.

## Focused tests

144 cases (12 original routes, two facings, two seeds, three source var50 scales), **4,440** body steps/restore comparisons, 180 actual HitDef requests, 144 terminal requests, 12 position-add routes, 12 geometry-fenced cases, and 578 explicit refusals. Each case checks raw single-button/Down route, duration and activation frame, source damage/power/hit sound group/sample, position timing, exact RNG, source return and immutable serialized restore. Forged AIR time, positional cursor and random seed, terminal re-step and unsupported combined input are refused.

```sh
PYTHONPATH=tools/MugenImporter python3 tools/Q93/normal_set.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/normal-set.json"
dotnet run -c Release --project tools/Q93/NormalSetCheck -- "$PRIVATE_OUT/normal-set.json"
```

No active BattleSimulation normal-set entry, collision resolution, guard, cancel or receiver settlement claim. No new native executable measurement, no full Core/O2/Godot. Whole package closure remains 0/5; roster/main unchanged. Only text code and sanitized report are committed.

Merged-tree focused regression: Q90 3,296 live steps/restores, 32 contacts/payments and 112 rejects; Q91 isolation 32 accepted roundtrips/steps, 80 wrong-host/hybrid/schema refuses. Existing CS8602 retained.
