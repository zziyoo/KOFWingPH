# Q163 — the actual first paid attack's pause tail

Parent Q162 `933ce987f9f2958fdc6002b16818f291ff016c87`. This is a separately marked, hidden opt-in **Q163/C/SourceOpeningGraphFreeze** route, not a whole-character import. The Q159 contact and Q160 first-payment lanes keep their original stopping conditions.

The same BattleSimulation/BattleSession graph now executes the next ten actual source ticks after the first payment (native t320 through t329). Each real source root runs its scheduled negative controllers, followed by the native positive body. The attacker stays in State 200 time/AIR 4 while its hitpause falls 10→0. The receiver repeatedly executes authored State 5000's `ChangeAnim anim` row, so its time advances 1→11 and AIR remains 1 at every committed tick. Hitshake falls 12→2; no hit time or physical position changes yet. No further payment or contact is made. The original State 200 once-only persistent row is proved at the first payment and not repeated; its fvar(13) remains 400, 300, or 200 depending on the real source route.

There is an important distinction from the first observed mirror: original root -2 site 25 resets power to 0 only when var(9)=1. Three attacking roots retain 46 after payment, the other three reset it; all six receivers reset 15→0. This is computed by the source row rather than a universal power-reset assignment. Actual receiver -2 site 141 may request a source sound at time 1; the interpreter records its logical source operands, not audio playback. The reserve bodies execute the already pinned authored 9901/9902 rows again instead of rerunning their entry transfer. All compared banks, logical effects and source positions remain native-derived.

The expanded observer logs auxiliary state through t329 (same pinned engine, unchanged original character inputs and code). The existing Q160 observations are exactly equal for 348,997 observation rows; 432 additional observations cover the pause tail after t320. Compiler-warning field order and runtime duration are not observation rows. Every committed spark age and NotHitBy mask during the bounded pause is compared with the new native evidence. See [observer comparison](native-comparison.json).

The lane rejects input while the proved pause tail is running and refuses the next unsupported attack-thaw tick once hitpause reaches zero. Receiver hitshake is still 2; the next phase needs ordinary State 200 progression, MoveContact growth, State 5000→5001 and return, and source effect/defence timing. This does not implement those unproved transitions, render or play sound, or change visible characters. The original five whole-package links remain 0/5.

## Reproduce

Use the exact private archives and source products pinned in Q159/Q160. The native observer now accepts a read-only range expansion:

~~~sh
python tools/Q160/native_root.py --engine /private/ikemen --archives /private/archives --out /private/q163-native --freeze-observation
python tools/Q163/native_compare.py /private/q160-native /private/q163-native
Q163_FREEZE=1 Q160_PAYMENT=1 Q160_RESERVE_PRODUCT=/private/q160-reserve.json Q156_WIN_PRODUCT=/private/q156-win-hud.json Q157_WALK_PRODUCT=/private/q157-walk.json Q158_NORMAL_PRODUCT=/private/q158-normal.json Q159_CONTACT_PRODUCT=/private/q159-contact.json dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q163-native /private/q145/opening.json /private/q152-stand.json
~~~

## Actual source execution receipt

Six native routes each cover 378 ticks; the new Core lane commits the first 330 each, for **1,980 real BattleSimulation/BattleSession steps**, with canonical serialization/restore and deterministic replay at every step. The additional 60 paused steps are not a prerecorded trajectory. The full checked receipt includes 24,099 ordered actor invocations, 3,960 complete root passes (-3/-2/-1 each), 16,173 source helper bodies, 11,712 shared draws, 6 actual HitDefs/contacts/payments, 90 normal passes and 462 refused cases (402 specific to contact). New 60 attacker pauses and 60 receiver advances, and 120 reserve-body continuations, are checked against the expanded native observations. The RED failure was the old Q160 continuation refusal at t320. See [receipt](receipt.json).

## Compatibility

Final full Release Core: 7,076 cases, 6,935 passed, 115 failed, 26 skipped. Compared with Q162, all outcomes by test name, ID and multiplicity are identical; SHA-256 `4a829f5d3d98b0ab59e0222fb646ad84653f5b6e71b439b9725bee65fd6e2423`. There are zero new, repaired or missing outcomes. This is not a green full suite: the same historical failures and skips remain. See [Core comparison](core-comparison.json). The importer and frozen O2 encoder are unchanged; Godot and network were not run.

All eleven final historical receipts (Q160, Q159, Q158, Q157, Q156, Q155, Q154, Q153 expanded/base, Q147 and Q144 default) were rerun and match Q161 byte for byte, including the Q160 first-payment terminal refusal. See [legacy comparison](legacy-comparison.json).
