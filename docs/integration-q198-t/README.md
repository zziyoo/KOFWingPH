# Q198-T — first native crouch contacts and pending payment

Parent Q196-T `fd80cadd95b365a856eb82eb83e931665fc2f68e`. This source-only slice uses Q194's owned chronological body and Q196's source geometry. The actual ordered HitDef outputs maintain an active definition; repeated whiff definitions reset their target ledger, while the actual empty-attribute reset clears it. A consumed normal does not invent a second contact. The supported first-contact target has a human idle/guard standing or crouching ground context, no active receiver hit processing, no auto-guard/unguardable override, and matching HitFlag. Guard choice uses the real source high/low guard bits against the receiver posture; attempted standing guard does not block a low attack. Frozen/inactive/cleared, nonoverlapping, or already consumed contacts do not create a new receipt.

A first-contact receipt stores the authentic raw source damage/chip, observed external attack multiplier and receiver defense boundary. The source attack base is 100 and the original definition uses MugenVersion 1.0. The scoped engine-equivalent positive damage calculation uses the binary32 effective attack multiplier, float64 defense division and round-half-away-from-zero with minimum positive damage. The real source guard power equals the corresponding source hit power for the admitted definitions. The receipt computes damage and power exactly once, due on the next logical tick, and records the paid values; it does not mutate production fighter state. Native first-frame attacker hitpause is checked with the MugenVersion 1 next-frame offset. KO, simultaneous attacks, reversal, airborne receiver, different source, uncontrolled and repeated-contact re-arm are outside this supported domain. Receiver reaction evolution and full BattleSession integration remain future work.

## Private validation

The new observer extends the already authenticated Q192 read-only native observer with pre/post-collision root attack multiplier/base, source guard/kill flags, source power cap, raw HitDef damage, local scale and actual hitdef-target ledger. It makes no state-changing native calls. Both independent native runs (42 routes / 24,696 steps / 1,198,202 observations / 147,604 RNG observations per run) agree exactly; digest `c06d00a0ff07d91a9a28a430ff9336b695cd01e6366dd314d1aeeb3c809ca897`. All old Q192 observation fields agree after removing only the added contact keys. The parent geometry and new private contact projection SHA-256 are respectively `9572c93f6d7b0d6a5936dce6763b059eaad9b8bd7f25b5c03b9a5b60a637e0f5` and `45e3282abe0814862d17b8c18135203482cbdb4f87fe6a771b49ee79eeed71c5`. Native observations are oracle output, not a supplied hit/guard outcome to the implementation.

- Final 9,333 assertions, 1,016 actual chronological contact observations and serialized ledger replays. The 12 source hits and 12 source guards produce exactly 24 native next-update life/power receipts; all 352 raw overlaps without a native new contact remain unpaid. All 28 actual zero-attribute clears are preserved. Added duplicate-contact, forged-due-tick and repeat-paid-tick refusal checks for each of the 24 genuine contacts. Native example: raw source damage 57 with engine multiplier 0.8 and defense 1 gives pending 46; the next committed receiver life is 954, attacker/receiver power 46/15.
- Initial missing-gate red; deliberately treating any attempted guard as a successful guard fails the actual 430 standing-guard route at tick 369 (expected hit, mutated guard). Exact original restored, final green. Q196 geometry rerun 11,978 checks / 1,016 frames / 3,742 rectangles, Q194 clock rerun 129,206 checks / 32 epochs / 1,048 body ticks, with unchanged authentic outcomes. No whole repository Core or Godot run claimed.

## Reproduction

```sh
python tools/Q198/extend_contact_observer.py "$FROZEN_Q182/tools/Q182/observe.go.in" "$PRIVATE/observe.go.in"
# Install only into a private Q182 collector copy, not the frozen tool tree.
python "$PRIVATE_Q182_COPY/tools/Q182/collect.py" --engine "$PINNED_ENGINE" --archives "$AUTHORIZED_DIR" --out "$PRIVATE/current"
python tools/Q198/native_contact_cases.py "$Q192_NATIVE_PROOF" "$PRIVATE/current" "$PRIVATE/geometry-cases.json" "$PRIVATE/contact-final.json"
dotnet run --project tools/Q198/ContactCheck -c Release -- "$PRIVATE/selector.json" "$PRIVATE/crouch-body.json" "$PRIVATE/posture.json" "$PRIVATE/geometry-product.json" "$PRIVATE/contact-final.json"
```

Do not publish private source products, original archives, raw native observations, or native executable files. Full character linkage remains 0/5; no production BattleSession, roster, or main changes are claimed.
