# Q159 — actual human first contact and native pending-hit frontier

Independent candidate on Q158 (`ae1c8add8d9c6d357f2682e7712a5b0e42e5ece5`). This is the actual first contact of the original Terry far standing light punch through the same hidden `BattleSimulation`/`BattleSession` source graph, **not a complete payment/recovery lane**. No merge to main, character visibility, original content redistribution, or whole-package linking.

## Source and native phase authority

The new private product pin is `1ff6238c97972895456b1cfd58598eb722c64b1c067614ac7bf55d4e375d5627`. It links Q158's exact authored HitDef product, original 0/1/200 AIR geometry, original attack/defense/juggle constants, the original 320-localcoord Mugen 1.0 definition, selected authored receiver State 5000 (common_kof.cns, line 1383), and pinned native collision, damage and tick implementation. The original source, compiled source product and native traces remain private.

Q158 continues to refuse any contact-capable input. In the separately tagged `Q159/C/SourceOpeningGraphContact` lane, one human moves **forward** four ticks after first Ctrl, returns to State 0, then actually presses X. Native original far state 200 wins as before. The graph evaluates its source body, dynamic HitDef and original source AIR. Collision uses the **pre-animation committed collision frame**, not the next draw frame: mirror-facing relative rectangles transformed into world space and checked for actual overlap. Source 200 attack extent at the active element is `[4,-88,59,-73]`; the original standing receiver has two actual hurt boxes. Both tested mirror orientations have real 67.328125 separation and original ground hit; the admitted far-contact range deliberately excludes near-state 205, exact edge contact, contact with a moving/guarding receiver, competing hits, projectiles and other motions.

Native `charUpdate` applies final defense using the delayed-custom-defense rule: the source receiver's custom defense is already 1.0309278 but its delay is active and its MoveType is I before the collision, so native effective defense is **1.0**, not 1.0309278. The initial wrong arithmetic reproduced a 52 vs 54 staged damage difference; the source phase rule corrects it. With source attack multiplier 0.8, live native HitDef damage 67/57/48 produces rounded pending damage 54/46/38. The same evaluated source payload supplies pending power 46/15; no oracle is supplied to the host.

The native collision accepts attacker/receiver identities and ID 10 once, sets target and HitDef target buffer, stages damage and power, sets receiver hitshake 13/hittime 10/slide 9/HitVelX ±6, and sets source hitpause 12 before tick (Mugen 1.0 compatibility). Native tick advances the old AIR first, commits attacker hit count/contact 1 and attacker hitpause 11, transfers the standing receiver to original State 5000/MoveType H/time 0/Ctrl false, with receiver hitpause 0 and the old standing animation retained. The final graph checkpoint owns these source root/actor states and pending target/damage/energy ledger. Source root action/AIR observations remain distinct from the post-tick receiver transition. Each step is deterministic and checkpoint-recoverable; the next input step is refused without changing state.

**Payment boundary:** native actual next `charUpdate` (tick 319) pays the staged 54/46/38 damage and 46/15 power and clears the pending amounts. This is separately observed and compared to the pending ledger in each of the six native scenes, **not executed by the Q159 C# graph**. The host deliberately stops after committed frame 319 before the next source hitpause/5000 body/payment tick. The target's life and both power values are still unchanged in the authoritative Q159 checkpoint; `Paid=false`. Full HitDef side effects (e.g. native spark, red life and dizziness), authored receiver body, post-contact source controller bank writes, native hitpause/receiver animation clocks, actual payment and recovery are not yet linked. The pending ledger is not a claim of a complete native game state or renderer.

## Actual evidence

Six original mirror sessions with four original palettes and six seeds, actual native full traces retained for the following pause/payment/recovery analysis; each instrumented harness keeps true action, charUpdate, globalCollision and globalTick. The C# graph starts from only physical input, seed/palette and exact private source products, not native per-tick observations. Each scene commits 319 steps. Actual Ctrl at 308, forward 309–312, release 313, physical X 315, real first HitDef/contact 318, pending-state frontier at committed 319.

| Acceptance | Result |
|---|---:|
| Actual BattleSimulation/BattleSession steps and canonical restores/replays | 1,914 each |
| Native ordered actor invocations | 23,142 |
| Actual root -3/-2/-1 passes each | 3,828 |
| Source helper positive bodies | 15,480 |
| Authored standing/walk bodies | 672 / 24 |
| Authored normal bodies / entries / native accepted finalized HitDef | 24 / 6 / 6 |
| Actual contact and receiver-state transitions | 6 |
| Source proximity guard ticks | 24 |
| Actual shared RNG draws | 11,514 |
| Logical source sound requests / positive source RNG draws | 10 / 6 |
| Actual 8100 / quiet 7530 bodies | 144 / 36 |
| Native-only next update payment matches pending amount | 6 |
| Atomic refusal/tamper checks (incl. 42 terminal checks) | 102 |

All six committed contact ledgers match native actual hit-result identity, exact original box coordinates and collision frame, attack/defense multiplier, damage/power, hit pause and reaction fields, target ownership/juggle, MoveType and receiver state entry. Native next update pays observed values exactly. Full native logs privately retained SHA256 `d11cc48623a5d1086865fdeea61f12f674b552ce47e8cbbfb662f53ebb7dfae8`.

## Reproduce

Using the previously pinned original archive, engine and private source products:

```sh
python tools/Q159/products.py /private/terry.zip /private/ikemen /private/q158-normal.json /private/q159-contact.json
python tools/Q159/native_root.py --engine /private/ikemen --archives /private/archives --out /private/q159-native
Q156_WIN_PRODUCT=/private/q156-win-hud.json Q157_WALK_PRODUCT=/private/q157-walk.json Q158_NORMAL_PRODUCT=/private/q158-normal.json Q159_CONTACT_PRODUCT=/private/q159-contact.json dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q159-native /private/q145/opening.json /private/q152-stand.json
```

Next: execute the authentic next payment tick from this restorable boundary: recipient State5000 source header/positive body, attacker frozen source body's ignorehitpause rows, exact root and helper negative/positive controller order, real source hit effects and one-time life/power payment. Do not simulate a payment-only frame that bypasses the source scheduler. Then prove subsequent hitpause/5001 recovery/return. Whole-role final link remains 0/5.

## Compatibility

All nine previous final receipts remain byte-exact against the Q158 private baseline: Q158 actual normal (2,028), Q157 actual walk (1,920), Q156 idle graph (1,920), Q155 real graph (1,842), Q154 dual mirror (1,848), Q153 base/expanded (7,354 restores), Q147 physical input/actor queue and Q144 legacy replay (1,920). Q158 still refuses at actual forward/attack tick 315 in a source contact-capable distance; Q159 accepts and proves the subsequent native hit at 318. Final Q159 refusal/tamper checks cover both directly committed and restored terminal checkpoints, paid-state tampering, wrong staged damage, dropped contact marker, wrong geometry frame and altered HitDef. Original unrelated nullable warning remains; no full Core/Godot/network/frontend tests were run.
