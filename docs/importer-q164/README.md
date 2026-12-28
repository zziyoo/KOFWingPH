# Q164 — independently clocked attacker thaw and end of receiver hitshake

Parent Q163 `77e4fed6a544ff237a4b740c800c1ac703811045`. This branch extends the hidden, explicit source graph lane without opening roles or changing ordinary battle/checkpoint behavior. Old Q163's terminal attacker thaw and old Q160's terminal first payment still refuse continuation.

Q163 ends with attacker hitpause zero while the receiver still has two shake updates left. The new **Q164/C/SourceOpeningGraphThaw** lane separates these clocks and admits the two actual unpaused source ticks (native t330, t331). The source roots now run both full negative passes and positive bodies. The attacker progresses State 200 time/AIR 4→5→6, and MoveContact/MoveHit 1→2→3 while the actual target count stays **one**. The receiver's State 5000 executes its authored repeated ChangeAnim row and reaches time 13/AIR 1; shake 2→1→0, hit time 10→9 only on the last tick. No additional settlement or collision is paid. The attacker immunity request ceases when the attacker thaws, and the native hit spark still exists (age 12/13). The original first-payment persistent row remains spent.

The formerly unvisited root -3 target redirects and -2 inactive projectile-time queries are interpreted only in the bounded real thaw lane: verified owned Target ID 10, living grounded State 5000 peer, no projectile contacts (native projTimeTrigger returns -1). These are not substituted observed controller outcomes.

The next tick requires the actual State 5001 slide body and new ground-motion authority, and remains explicitly refused. This branch does not claim the receiver has returned to standing. Instead, the next receiver product has already been regenerated deterministically from the authorized source archive and pinned engine: `d281d3e6414cd3c91f87e8a642a1f9c0f2c7dca039d9425d6a10ee32e35dcb63` (private, not committed). This contains the selected State 5001 definition at original line 1433, ordered eight rows, original AIR 5000 [1,4] and 5005 [-1], original friction 0.85, engine default configuration threshold 2.0 (distinct from actual posUpdate cutoff 1 at unit origin scale); no runtime proof of 5001 is claimed yet.

The native expanded observer runs the same six 378-tick mirrors; 349,429 previous observation rows match exactly, and 624 auxiliary observations (t330–342) are added. At t332 the original source requests dust (two of the six mirrors, deterministic source RNG); the spark retires at t338 and the receiver returns at t342 with the source mask request. These are **native-only evidence for the next lane**. See [observer comparison](native-comparison.json). Whole-package closure remains 0/5.

## Reproduction

Use exact private source products and engine from Q163:
~~~sh
python tools/Q160/native_root.py --engine /private/ikemen --archives /private/archives --out /private/q164-native --recovery-observation
python tools/Q164/native_compare.py /private/q163-native /private/q164-native
python tools/Q164/products.py /private/terry.zip /private/ikemen /private/q159-contact.json /private/q164-receiver.json
Q164_THAW=1 Q163_FREEZE=1 Q160_PAYMENT=1 Q160_RESERVE_PRODUCT=/private/q160-reserve.json Q156_WIN_PRODUCT=/private/q156-win-hud.json Q157_WALK_PRODUCT=/private/q157-walk.json Q158_NORMAL_PRODUCT=/private/q158-normal.json Q159_CONTACT_PRODUCT=/private/q159-contact.json dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q164-native /private/q145/opening.json /private/q152-stand.json
~~~

## Actual source execution receipt

Final six native mirrors and the actual Core/BattleSimulation/BattleSession host cover **1,992 committed steps** and canonical checkpoint restores/replays at every step. There are 24,273 ordered actors, 3,984 complete root passes (-3/-2/-1 each), 16,299 helper bodies, 11,784 shared RNG draws, 102 normal passes, and six actual contacts and first payments. The twelve new attacker thaw/receiver-shake ticks preserve the actual native clocks, source banks, native target IDs and hit-def target sets; 678 refusals (618 contact-specific) retain the boundaries. The initial RED was the old Q163 continuation refusal at native t330. See [receipt](receipt.json).

The preparation product was independently generated twice (each generation itself verifies deterministic compilation), byte identical. Python source syntax checks passed; no shared importer implementation was changed.

## Full Core compatibility

The actual final Release Core suite ran to completion: 7,076 cases, 6,935 passed, 115 failed, 26 skipped, identical by test name, ID and multiplicity to Q163 (digest `4a829f5d3d98b0ab59e0222fb646ad84653f5b6e71b439b9725bee65fd6e2423`). No new or removed outcomes and no repaired/new failures. The full suite is **not green**; the same historical failures/skips remain. [Exact comparison](core-comparison.json). No Godot or network test was performed.

All twelve old final receipts (Q163, Q160 through Q155, Q154, Q153 expanded/base, Q147 and Q144 default) reran and compare byte for byte with their prior final receipts. See [legacy comparison](legacy-comparison.json).
