# Q289 — captured ordinary strike back to living common wake

Q288's actual Kyo → Rugal borrowed state is interrupted by an ordinary HitDef. Q289 now consumes that authenticated terminal cursor directly and executes the receiver-owned fall and get-up without a separate externally supplied native snapshot. It covers 5020 → 5030 → 5035 → 5050 → 5100 → 5101 → 5110 → 5120 → 0 in the original ordered controlled source scope. This includes the final one-tick TargetBind surviving on the hit-reaction tick, source air velocity and gravity, the attacker's three source-ordered pauses, two gravity writes on same-action transitions, stage clamp, impact/PosFreeze, bounce, friction, down time, owner AIR and final independent immunity slots. The active initial bound/reaction pose and every subsequent state are deterministic from the same source-bound capture root.

The compiler validates the ordered own CNS controller bodies by digest and derives source data, AIR clocks, and the native default fall vertical velocity from the pinned engine. It refuses additional or altered receiver branches rather than treating this as a general interpreter. The Core entry rejects a forged old terminal, reconstructs the entire prior capture for cursor validation and replays the owned fall; JSON restoration is compared at every wall tick. There is no command-entry, earlier first collision, arbitrary dynamic modifier, arbitrary pause, power settlement, complete presentation, new input during wake, lethal, actual stage graphics, or whole-role certification claim. The original 1400/1405/1410 physical command and first contact remain the next boundary.

## Reproduction

Private original Kyo and Rugal archives and the existing exact engine source are required. No private archives, generated data, binaries or logs are committed.

```sh
cd tools/MugenImporter
python -m mugen_importer "$KYO" "$PRIVATE/fall-package" --bound-capture 1410 1415 1420 --receiver-archive "$RUGAL" --engine "$ENGINE" --include-fall
Q288_ARCHIVES="$ARCHIVES" Q288_ENGINE="$ENGINE" python -m unittest discover -s tests -p test_bound_capture_package.py
cd ../..
dotnet run -c Release --project tools/Q289/FallCheck -- "$PRIVATE/fall-package/body.json" "$PRIVATE/fall-package/capture.json" "$PRIVATE/fall-package/fall.json" "$PRIVATE/fresh-native"
```

The existing Q288 three-file package is unchanged by default. The optional fourth fall product has SHA-256 `b8e556e647582743370a7ba3d7c24e80dac753337a6362b76dd0628b2b142644`; the v2 manifest SHA-256 is `8cbc9c39b1594604fd07e905885e9bebf038c70e1966c81471fede29444709d7`. Both verified partial flags are true for the exact known source pair, while battleAdmitted/wholeRole/formalRoster remain false. The static profile exposes the separate owned fall stage but does not count it as a certified battle route.

Fresh native proof: recreation of two private role directories and clean pinned engine common data, reusing the already compiled Q288 native executable (not a second independent engine build). Ten fresh physical tapes and ten fixed-tape replays produce 13,840 native frames, with all 20 normalized frame logs and 10 tapes matching Q288. Both seats, four gaps, guard-only controls. New receiver gate: 16 actual capture interruptions, 2,400 subsequent exact receiver wall ticks with JSON restoration, including state, action time, current AIR element, position/velocity binary32, hit/down timers, global pause countdown, life, control, state/AIR ownership and both immunity slots. 16 returns to standing, wrong digest/tampered terminal/tampered cursor/post-return continuation refused. All 16 are joined to the existing post-contact capture, rather than taking a new native fall origin. Existing Q288 capture proof is rerun separately.
