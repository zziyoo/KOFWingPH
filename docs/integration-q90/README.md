# Q90 · Authored Rugal crouch inside continuous battle

Base Q89 `123b441d9cd83dd83d8a4381d537c2e49936114a`. The explicit optional crouch product enables the Q89 authored stationary human 10/11/12 path in the existing Rugal BattleSimulation. Source products, opening and current motion/bank/RNG are retained. No action replacements or new default character admission.

Native actionPrepare changes StateNo/Time/PrevStateNo before the negative controller pass; the actual StateDef type, physics and animation are applied later by stateChange2 / StateBytecode.init. The preparation receipt preserves the previous posture for -3/-2/-1 (e.g. standing on the first prepared 10, crouching on the first prepared 12). Then the ordered original positive body executes with the bank written on that step, before the selected child body. The actual root observes down/holddown; the independently selected command helper receives its own known command subset and the post-header root posture. Actual source 10/11 vs 12/0 project crouch vs standing; previous 12 is admitted only with the configured source contract. No attack during crouch, no post-hit crouch or unproved mixed inputs. The configured host uses distinct Q90/C/ActualRugalCrouchSession schema and refuses cross-read by the old unconfigured owner host.

## Verification

16 sessions from exact ordinary and special opening factories (both physical seats, two seeds/origins, two wait phases). Four sessions additionally advance the actual configured host from frame 0 through its opening, checking the same handoff. Before contact, each performs an early-release and a longer hold/release. The independently executing Q89 crouch program checks each positive state, AIR/clock, actual pre-header StateNo/Time/PrevStateNo and posture, identity pool, bank stamp, 472 negative-controller visits and 3 RNG draws, immutability and actual checkpoint restore. Physical walking then two original light punches provide real contact/pay/return without reset.

- 2,256 continuation BattleSimulation steps/restores, including 432 crouch steps, 32 starts/returns, 203,904 ordered negative-controller visits.
- 1,040 additional actual configured opening host steps/restores matching the complete factory handoff.
- 32 actual contacts and 32 payments, matching cumulative health and both power meters.
- 112 wrong input, forged cursor, old/new host and schema rejections.
- Source Q89 remains independently tested by its original standalone harness.

```sh
dotnet run -c Release --project tools/Q90/CrouchHostCheck -- opening.json global.json slice.json identity.json motion.json horizontal.json normal.json contact.json peer-idle.json crouch.json
```

Actual scope: stationary controlled 10/11/12 before first contact, then existing regular ground contact route. The peer remains a quiet source anchor; the opening screenpack phases are explicit fixture observations. No native comparison newly run, no all-character conversion, no crouch attack/turn/guard/wall/general post-hit crouch, no rendering/audio. Whole-package links remain 0/5. No private products or assets uploaded, main and roster unchanged.

Legacy focused reruns: Q89 3,480 local source steps/restores and 180 rejects; Q84 3,984 actual host steps/restores and 304 rejects; Q88 8,016 actual host steps/restores and 448 rejects; Q85 8 normal steps/roundtrips plus 16 cross-host/hybrid rejects. Existing CS8602 warning. Full Core/O2/Godot was not rerun.
