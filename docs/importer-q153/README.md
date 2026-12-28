# Q153 — persistent source-owned opening root and round clock

Exact continuation of Q152 (`d947d81d2748982f87682a99b92300da42ad3674`). New opt-in persistent clock within the existing ordered opening input session. Legacy callers and serialized legacy checkpoint shape are unchanged.

Root state 5900, Time/AIR 0, initial intro clock and the original source banks seed the session once. On each frame the **previous computed** root bank (including linked Helper writes) drives -3; the computed -3 bank feeds -2, then -1, then the actual authored positive or standing body. The persistent root cursor supplies state/time/animation/element clocks/Ctrl (computed from the prior body and round gate). Native observations are comparisons, not replayed outputs. The actual source body result drives the next frame: same-pulse state transition and AIR reset first, then action Time +1, then native finite-loop or held-last-frame AIR progression. Persistent snapshot contains cursor(s), intro countdown, initial/target intro configuration and prior owned Intro assertion. The prior computed owned Intro request combines with the explicitly external peer Intro flag, and the actual screen animation advance gate is an external protocol input. The host clock grants Ctrl using the computed countdown, not a predetermined frame index.

Round position reset and direct control grants are verified as in Q152; surrounding collision/world facts and global shared seed prefix are still explicit boundaries. Authored state 0 remains correct, including Reserve animation 1, and the existing source/helper/physical command programs stay in the same actual order. This is one persistent source-owned root plus its linked helpers; the other root and its helpers remain an external participant.

## Actual differential evidence

36 native scenes (12 base, 20 RNG variants, four front/back edge cases). Added native action-end, before/after animation tick, final post-helper bank and full actual Intro assertion observations only; 1,534,268 previous Q142–Q152 projection records byte-identical over all 36 scenes.

- **7,354** continuous source-owned frames and **7,354** checkpoint restorations with persistent round and source cursor, from one initial state to complete observed quiet boundary; 3,032 base + 4,322 expanded. No recorded root bank or source cursor fed into the next frame.
- 51,478 actual root clock boundary checks (seven per frame: action, finish, tickPre, airPre, airPost, tickPost, tick), all actual native animation gates pass. 14,708 final full 60/40-bank comparisons after helper execution and after animation tick match.
- 6,726 actual owned source Intro assertions and 4,212 native peer Intro assertions; persistent round output reproduces all holds and 72 native position resets/72 first-control grants across both seats and 36 cases.
- 36 prior Q152 complete inner-session aggregates and final legacy checkpoint digests reproduced exactly; new checkpoints additionally carry the actual computed persistent root/round clock.
- Seven earlier persistent refusal controls plus the initial-intro identity mismatch control (eight per integrated run), including malformed cursor/tick/configuration, invalid committed-state clocks, missing persistent snapshot, wrong peer assertion with unchanged checkpoint. Late actual authored stand failure rolls back the persistent clock and inner state in each suite. All previous 35 root pin/phase/transaction rejects, five standing/round synthetic rejects and independent freeze/threshold controls remain green.

Q152’s 628 authored standing passes, 108 source requests; Q151’s 1,735,544 -1 row visits/14,740 writes; Q150’s 7,354 -3 passes/668 width; Q149’s 6,102 positive passes/64 RNG draws/96 transfers all remain verified. Q147 226 physical paths/11,158 samples and repeats/66 names/ten rejects/3,032 previous quiet restores. Q144 legacy 1,920 steps/restores digest unchanged `C8B0758A6A47E3880E6E13DFA0BA0978EEEF577668BB1A32E05C922D9B8CE4A4`; existing CS8602 warning unchanged.

This proves persistent quiet source execution, not an authoritative full BattleSimulation opening. External peer facts and shared RNG/event prefix, stage collision and active/AI/death paths remain explicit fences. No full Core/Godot suite, no whole character closure (0/5), and no main or visibility change.

## Re-run (private inputs required)

```sh
python tools/Q153/native_root.py --engine /private/engine --archives /private/archives --out /private/q153-native
dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q153-native /private/q145/opening.json /private/q152-stand.json
Q153_FOCUS=1 Q153_EXPANDED=1 dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q153-native /private/q145/opening.json /private/q152-stand.json
dotnet run --project tools/Q147/InputCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q147-input.json /private/q153-native
dotnet run --project tools/Q144/LegacyCheck -c Release
```

Private source products, original packages, raw native traces and binaries are not published.
