# Q160 — first native payable tick (restricted source graph)

Parent: Q159 d71cdb59811ad8ec5a1e9db66ed7925bed4872cf. The opt-in checkpoint schema is Q160/C/SourceOpeningGraphPayment; Q159's original contract still refuses continuation. The character remains hidden. No original packages, compiled source products, native traces, audio, sprites, or binaries are included.

The source scheduler resumes the first accepted collision through the actual next BattleSimulation/BattleSession step. Both source roots run their ordered negative controllers, then the authentic receiver State 5000 and the paused State 200 rows. The attacker's state/AIR clock does not advance; the receiver's own AIR advances. Native actionRun settles each root before the later helpers execute (not in the later charUpdate pass). This distinction was discovered by comparing the HUD reserve helper: it already observes the reduced life, and its source-owned 9900 body immediately transfers into 9901/9902, runs their authored entry rows, and updates logical effects and life banks. The successor definitions are read from a separately pinned private source product. No observed native bank or trace is passed into the battle runtime.

| Evidence | Result |
| --- | ---: |
| Six independently collected native mirrors | 6 × 378 ticks |
| Real steps, canonical checkpoint restore and deterministic replay | 1,920 each |
| Ordered actor invocations | 23,229 |
| Root -3/-2/-1 passes | 3,840 each |
| Authored helper bodies | 15,543 |
| Standing / walking / normal passes | 672 / 24 / 30 |
| Source normal HitDefs and accepted first contacts | 6 / 6 |
| Paid next ticks, with 12 reserve successor selections | 6 |
| Global shared RNG draws | 11,532 |
| Refused malformed/unsupported routes | 138, including 78 contact-specific |

At native tick 319 the attacker remains State 200/time 4/AIR 4, hitpause 11→10; the receiver becomes State 5000/time 1/AIR 1, hitshake 13→12, no second hit. Native damage 54/46/38 is paid once, receiver life 946/954/962; attacker/receiver power 46/15. The checkpoint preserves the accepted amounts as history with Paid=true and GetHitPending=false; they are not outstanding debt. The next unsupported tick is deliberately rejected. Native observations also match logical spark ownership/animation/time, disabled red-life display (red-life equals life, staged red request 40/34/29 clears), guard/dizzy totals, afterimage duration, and the attacker's one-tick state-type mask. No renderer, sound playback, arbitrary effect lifetimes or general collision/recovery is implemented. Only the proved idle input during the first pause is admitted; arbitrary buffered buttons remain unproved.

Private reserve product SHA-256: 724477f6dc6ac938dd86e060b3803291ba098190ea82cd7729eef71033b9c4f7. Existing Q159 contact pin remains unchanged. Native probe is observational only; the source compiler and engine version remain Q159's exact inputs. The RED run failed on Q159's pending-contact refusal.

## Reproduction

Use the exact engine and private original archives from Q159.

```sh
python tools/Q160/products.py /private/terry.zip /private/q160-reserve.json
python tools/Q160/native_root.py --engine /private/ikemen --archives /private/archives --out /private/q160-native
Q160_PAYMENT=1 Q160_RESERVE_PRODUCT=/private/q160-reserve.json Q156_WIN_PRODUCT=/private/q156-win-hud.json Q157_WALK_PRODUCT=/private/q157-walk.json Q158_NORMAL_PRODUCT=/private/q158-normal.json Q159_CONTACT_PRODUCT=/private/q159-contact.json dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q160-native /private/q145/opening.json /private/q152-stand.json
```

Whole-package dependency closure remains 0/5. This candidate is not a playable character release. Full subsequent hitshake, repeated paused source rows, receiver State 5001/return, normal collision, guard, networking and Godot integration are separate gates.

## Compatibility gate

All ten historical receipt outputs (Q159, Q158, Q157, Q156, Q155, Q154, Q153 expanded/base, Q147 and Q144 default) were rerun on the final candidate; final receipt lines are byte-identical. The isolated full Release Core gate was also run against the exact parent and candidate using the same materialized repository fixtures, existing local synthetic atlas and private-package availability. Each run completed 7,058 cases: **6,885 passed, 147 failed, 26 skipped**. The test name/outcome multiset is exactly identical (SHA-256 `befcb7f6fe1076e707b50cf6f54458b871f7f3295f489466be8dec1543679e1d`), zero added/removed outcomes or new failures. This is not a green full Core gate: generated historical profile artifacts and selected historical fixture paths are absent; historical O2 reflection layout rejects an array field, and the E3 ordered-neutral compiler currently shadows the route map with a tuple (both parent and candidate reproduce this). The next importer work should repair the latter real compiler defect before generalizing further. Godot/network were not run.
