# Q206-T — source-authored trip flight after 5070

Parent `cf461a011ff9974a35537a58d487ce03f4226616` (Q204-T). Completes the airborne 5071 flight body for the four authentic trip hit receipts of the earlier Q198/Q200 gates. It begins at the same-tick nested source 5071 entry; the original 440 HitDef expression supplies the velocity vector and air hit clock, the authored 5071 source supplies HitVelSet, VelAdd and ChangeState order, and the original 5070 AIR supplies the infinite terminal animation clock. The source vector is evaluated from the admitted mode var40=0 and attacker direction, not copied from a future trace. Local velocity is then transformed to world position using actual receiver facing. This is the verified quiet, opposite-facing unit-scale motion slice without an outside push or wall correction.

Both original mirrored runs show identical vertical trajectories: the first body sets local X velocity -2 and Y velocity -8 and applies source .5 Y acceleration **before** that tick's position update. The vertical apex is -60, the first zero-height end occurs after 31 motion ticks; the following body applies .5 once more, then requests state 5100 at Y=0 with Vy=+8. The native state-event snapshot captures these pre-nested motion values. The new 5100 body resets Vy; that body and subsequent bounce/getup are not simulated here. The final 5071 tick is a request, not a further 5071 position update.

- Source-private product SHA-256 `8ea4643072635d01584887129056f2bcc38e4585504400ca64ff82eadad544ee`; native projection SHA-256 `20ca847638b40a7043390e97a6c1c21ae7f6c3d878e41b349f03cd7c10b83f17`, linked to Q200 proof `c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f` (Q198 source digest `c06d00a0ff07d91a9a28a430ff9336b695cd01e6366dd314d1aeeb3c809ca897`). Both repetitions of the four routes are identical. 128 native source body ticks, 128 serialized cursor restores, four actual landing requests, 3,466 exact source comparisons. No source-local RNG draws occur in these bodies. Native position/velocity are compared bit-for-bit including both axes, authored AIR, hit-time, order, actual transfer and landing control. Foreign source and foreign previous-state admission refused.
- Test-first missing implementation red. A controlled mutation using pre-controller Y velocity for position update fails the first real route 0-b-near tick 390 (expected Y bits 3236954112, mutated 0); exact original implementation restored. Q204 parent fresh 4,555 assertions, 168 chronological ticks/restores and 12 returns. No full Core or Godot suite claim.

## Private reproduction

```sh
python tools/Q206/trip_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/q206-trip-product.json"
python tools/Q206/native_trip_cases.py "$Q198_NATIVE_PROOF" "$PRIVATE/receiver-cases-v2.json" "$PRIVATE/q206-trip-cases.json"
dotnet run --project tools/Q206/TripCheck -- "$PRIVATE/q206-trip-product.json" "$PRIVATE/q206-trip-cases.json"
```

Private source products, original assets and native logs/binaries are not included. Whole-character closure remains 0/5; no production roster or live-game rule mutation. Q208 next: true source 5100 and 5101 landing/bounce toward 5110, followed by actual down/getup.
