# Q189-T — Stationary owner-authored posture scheduling

Q189 follows Q188-T (`4741de16e10187d32eeaad81ed3993c9b7a81377`). This is an explicitly scoped, local BattleCore component: it schedules the authenticated Terry-authored body and finite AIR progression without feeding native state or time into the component. It does **not** bind that component to production `BattleSimulation`, implement an opponent, or declare a complete role.

The input is ordinary physical down plus the two actors' external world-X positions at command phase. Entry is limited to controllable states 0/20; entry zeroes horizontal velocity. Releasing during either 10 or 11 enters 12 immediately, and down in 12 is allowed to restart 10. Expiration of 10 enters and executes 11 in the same tick; exactly one destination AIR tick is committed. Finite 11 stays at its end, not an infinite public common AIR clock. State 11 auto-turn uses the existing binary32 relative-distance epsilon, including signed-zero inversion in horizontal velocity. Standing physics canonicalizes stationary negative zero after the authored rise body, while crouch physics preserves it. State 12 requesting 0 returns an explicit handoff and does not run the neutral owner. A serialized cursor must satisfy the actual reachable local clock/velocity domain before being resumed. Unsupported motion, pauses, attack selection, negative-state dispatch, real opponent movement, collision and neutral destination scheduling remain separate.

## Actual gates

The unchanged Q182 private native manifest is `7b76c0df851e26ed3148c8efd543e48abf90c4f82c601fdd971609fcd9e4cd19`. Both runs' raw and normalized logs are checked before projecting 10 mirrored routes (hold, tap, walk, crossing/turn, short crossing/turn), 1,204 observed posture ticks. Input and geometry are separated from expected outputs. No source state or animation cursor is passed to the host after entry. The projected data SHA-256 is `2075b836d8c1b80e6ec67ef645716c661b2e7f82c00f48fa6897b9911af0cd4e`.

Before implementation, the opening and immediate early-release test failed on the unimplemented host. Actual native replay then exposed two independent binary32 signed-zero discrepancies: auto-turn must flip velocity's sign bit and S physics must normalize stationary rise negative zero. The fixed host compares all native endpoints, and serialized/restored continuation is compared on every non-entry tick. The test also rejects impossible negative-zero entry and rise snapshots and checks the source distance epsilon against nearby and truly behind opponent positions.

Final results: 1,204 hosted posture ticks, 1,194 serialized cursor restores with identical next-step results, 10 neutral-boundary returns, 11,996 assertions and 22 rejection cases. Q188 native body comparisons 27,530 and Q178 source gate 7,492/13 both passed again. The sparse-cloud full Core candidate and exact parent baseline each reported 5,607 passed, 1,434 failed, 26 skipped (7,067 outcomes), with the complete test-name/outcome multiset identical. Many source-fixture and history dependencies are unavailable in this checkout; this is no-new-failure evidence under the same sparse inputs, not a claim of a complete green suite or of the prior fully provisioned 7,076-case environment.

Commands (all input/evidence remains private):

```sh
python tools/Q178/posture_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/posture.json"
python tools/Q188/native_body_cases.py "$PRIVATE/verified-q182-native" "$PRIVATE/body-cases.json"
python tools/Q189/native_host_cases.py "$PRIVATE/verified-q182-native" "$PRIVATE/host-cases.json"
dotnet run --project tools/Q189/HostCheck -c Release -- "$PRIVATE/posture.json" "$PRIVATE/host-cases.json"
dotnet run --project tools/Q188/NativePostureCheck -c Release -- "$PRIVATE/posture.json" "$PRIVATE/body-cases.json"
dotnet run --project tools/Q178/PostureCheck -c Release -- "$PRIVATE/posture.json"
```

The next boundary is integration of this scheduler with actual source-selected crouching attacks and `BattleSession` ownership. The genuine Q182 state440 site3 zero-attribute dispatched HitDef must execute in source order and retain adjacent real contact/payment. No trace-fed runtime, roster/visibility change, original pack, private projection, raw traces or binary is committed.
