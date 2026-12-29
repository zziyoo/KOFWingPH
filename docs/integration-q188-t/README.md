# Q188-T — Native differential for authored posture bodies

This test-only candidate follows Q178-T `d10173ae7f7811dc63954e52b78072732e6233fb` and consumes the separately verified Q182-T real Terry native trace receipt (`340e51105c0a0c65396bcab8b451329d85f6421f`). It does not change production BattleCore code, link a character, modify a roster, or feed an observation back into a running simulation.

The private projector authenticates all 42 native route logs in both independently built runs against the canonical Q182 receipt. It preserves the immediate positive-state body dispatch sequence, using a per-seat stack for same-tick nested state entries. It passes actual native body inputs and compares the Q178 evaluator's outputs to the real controller ordering, immediate state target, animation target, binary32 horizontal velocity, and control flag. Sprite priority is not present in the Q182 observer and is **not** claimed as verified.

## Gates

- 5,506 native authored body observations per native run; two independently captured runs are byte-identical.
- 27,530 exact evaluator comparisons: ordered sites, state target, animation request, binary32 velocity and immediate control.
- 90 real state transfers and 4 actual turn-animation restores; no synthetic transition timing is substituted.
- Q178 previous source gate: 7,492 assertions and 13 rejection cases.
- A corrupted native projection fails closed. A temporary mutation of actual Q178 state-10 transfer from 11 to 12 fails the native target comparison, then the original source is restored byte-for-byte and the gate passes again.
- The verified projection SHA-256 is `a71d6eca1ec870a8dcd3e1dcd1affa127cb4f17cd4975e83e7ada02459d65bca`; Q182 canonical receipt SHA-256 is `86248d7f070ec07fbbb8553ba8755260e0e696ee776cdbde0aaa58ba4f15e25d`.

## Reproduce privately

```sh
python tools/Q178/posture_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/posture.json"
python tools/Q188/native_body_cases.py "$PRIVATE/verified-q182-native" "$PRIVATE/body-cases.json"
dotnet run --project tools/Q188/NativePostureCheck -c Release -- "$PRIVATE/posture.json" "$PRIVATE/body-cases.json"
dotnet run --project tools/Q178/PostureCheck -c Release -- "$PRIVATE/posture.json"
```

The authenticated native trace and projected private rows are not included in the repository. This does **not** prove a live scheduler, authored AIR clock advancement, preparation/collision/movement scheduling, attack host, native snapshot restore, any formal mode, or a complete character. No full Core suite is claimed for this test-only addition; existing Q178 production source is unchanged. The next dependency is integrating real native preparation and AIR time progression into a closed host, without a trace-fed runtime. Full character linkage stays 0/5.
