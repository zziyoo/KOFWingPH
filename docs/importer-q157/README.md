# Q157 – first authored walking action on the actual battle graph

Independent candidate on Q156 (`dc0527198f7bda796d7b42d031d82d7e57a83a98`). No main merge, public character, redistributed assets or whole-package linking. Q156's ready gate is now followed by a real selected movement action, its source body and the return to authored State 0, all owned by the same `BattleSimulation`/`BattleSession` and shared source clocks.

## Native source and state ownership

- The exact original Terry `common_kof.cns` selected State 20 (not the public engine shadow), six ordered controller rows, AIR 20/21, and authored walk forward/back and standing friction constants are compiled into a private pin `7d56863163af7a9927966b7dddc524da7161684ff73bcb47a3fb780e2715aa83`. The source file and product are not committed. Public engine `char.go` movement and friction boundaries are pinned too.
- In the admitted non-contact grounded human domain, the actual `actionPrepare` transfer to 20/break to 0 is evaluated for both roots before any negative controllers, then each root consumes its real `-3/-2/-1` and positive source body in the existing ordered queue. State 20 ordered velocity and animation requests use the owned physical named command clock, not a recorded command truth. Actual authored standing returns retain the old incoming AIR clock and reset velocity/animation by their source rows. Relative float motion is authority in the source graph; the generic standing fighter carrier projects position only and does not drive imported movement.
- The first direction exposed a detector dispatch omission: the existing physical input adapter discarded the source detector's `F/B/U/D` names although its real ordered body tests them. A direction could therefore incorrectly set AI latch `1` and reach an unproved random guard. The adapter now preserves the four reviewed names, and the source human latch `-1`, copy order and retirement match the actual native trace. No substitute random behavior or skipped AI guard was introduced.
- Exact source velocity magnitude `3.16796875`, standing friction `.85`, relative facing, dynamic peer/edge distance and previous-state facts feed the real root/negative/helper calls. The 8100 bind position is committed in the post-body phase, not mistakenly during its controller pass. Other linked helper observations remain checked, but detector physical collision/position is not claimed. The new canonical checkpoint discriminator `Q157/C/SourceOpeningGraphWalk` preserves original Q155/Q156 formats and requires the exact private pin.
- Only one grounded walker and no guard threat, contact, crossing, air, button, screen edge, or simultaneous movement are admitted. The existing twelve-frame post-grant fence remains. This is a narrow proof, not a claim of a complete movement subsystem or character. No new renderer/audio/network path or physical collision integration.

## Native and actual host acceptance

Six original mirror scenes, both seats, four palettes and six seeds, actual first Ctrl at committed 308. Each real session runs 320 ticks; one seat holds a forward/back direction for ticks 309–312 then releases and returns to authored standing. Actual native observations are test-only; runtime inputs are physical levels, initial seed/palette, and reviewed source programs.

| Acceptance | Result |
|---|---:|
| Real BattleSimulation/BattleSession steps and canonical restore/repeat | 1,920 each |
| Native ordered actor invocations | 23,229 |
| Root -3/-2/-1 source passes each | 3,840 |
| Authored stand / walk bodies | 708 / 24 |
| Native walk entries / returns to 0 | 6 / 6 |
| Source helper positive bodies | 15,543 |
| 8100 / quiet 7530 source bodies | 156 / 39 |
| Native shared random draws | 11,544 |
| Ctrl grants / position resets | 12 / 12 |
| Explicit refusal/rollback checks | 66 |

All seven root timing boundaries include exact native float world positions and relative horizontal velocities; body state/time/AIR/velocity, source banks, helper bind timing/position, queue order and shared RNG agree. Every step independently restores canonical state bytes and reproduces the schedule. The 24 walking bodies are actual native source bodies, not a movement animation proxy. Native archive SHA256 `4de8dc6c80e282f20e5230c4b75f4a571ccda982c08761a9231bd6cbd343e2f5`; privately retained.

## Reproduce

Using the same authorized original archive and previously pinned products as Q156:

```sh
python tools/Q157/products.py /private/terry.zip /private/ikemen /private/q157-walk.json
python tools/Q157/native_root.py --engine /private/ikemen --archives /private/archives --out /private/q157-native
Q156_WIN_PRODUCT=/private/q156-win-hud.json Q157_WALK_PRODUCT=/private/q157-walk.json dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q157-native /private/q145/opening.json /private/q152-stand.json
```

Next: link a selected true human attack/crouch source transfer and its positive body in the same graph, or a native guard/contact route, instead of repeating the idle/opening proof.

## Compatibility gate

All seven prior final receipts were compared byte-for-byte against Q156's saved outputs: Q156 1,920-step idle graph, Q155 1,842-step graph, Q154 1,848-frame dual owned graph, Q153 base and expanded (36 scenes, 7,354 restores), Q147 physical input/actor queue, and the Q144 legacy 1,920-step replay/restore (`C8B0758A6A47E3880E6E13DFA0BA0978EEEF577668BB1A32E05C922D9B8CE4A4`). Python source/compiler entry points pass syntax checks. The existing unrelated nullable warning remains. Full Core/Godot/online and whole-package final linking were not run or established (0/5).
