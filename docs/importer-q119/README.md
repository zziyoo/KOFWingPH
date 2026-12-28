# Q119 — actual post-return source continuity

Parent Q118 `8e08f67575e8fc03697cd0177f6588e38a3c541b`. The new opt-in `ParseWideContinuousNormals` / `Q119/C/ActualRugalContinuousNormals` preserves the original unified one-action pathway, and continues both real source neutral bodies after their already-paid terminal return. Q118 and all older authority schemas retain the existing terminal fence.

The terminal paid epoch is immutable, including actor/recipient and original receipt identity. A distinct tail cursor advances through the actual Rugal standing (State 0) or crouching (State 11) source body/negative prefix and Krizalid State 0 source AIR/body. The existing source clock advances without restarting either actor, resetting RNG, health, or power, or emitting another payment. Source target expiry is observed as inactive after both return. Native 5120 wake protection requests (3 and 12 ticks at terminal) are aged as an explicit source timing ledger; quiet tail does not claim that the general collision engine has applied them against a future attack. Existing trip source cursor stays terminal, and the actual recipient idle cursor advances separately. There is no broad combat, movement, guard, KO, wall or repeated HitDef authority.

Validation reconstructs the tail from its precise terminal origin and raw neutral input; a restored or modified cursor must match the complete regenerated frame. The terminal origin and each nested reaction authority are consistent with the continuous marker. The scoped neutral tail admits at most 24 ticks; returning to another input currently refuses.

## Actual red/green

Q118 baseline failed because the continuous factory did not exist. Q119 ran all 12 genuine normal actions (single, double and Trip), both seats, 2 seed values, 48 routes.

- 3,880 pre-terminal differential and restored steps against actual Q118, with exact state/events after excluding only the new marker/schema.
- 768 actual post-terminal restored steps (16 per route), preserving life, power, source random progression (3 draws per tick), world positions and original attack identity. Both source neutral bodies/AIR clocks genuinely advance.
- 60 original payments, zero additional payments; 384 authority, terminal fence, wrong input, wake timer and nested origin tamper refusals.
- Private receipt SHA-256 `021cda67a4415b0c7cc37f05649425c8ad1376424d13df209819a78383113e33`.
- Pinned public native source verification: two exact file SHA-256 pins and seven wake/target-expiry anchors. Native `hitby` timer decrement/clear, State5120 wake and target exclusion when no longer hit-type were checked. This is source verification, not a new standalone engine duel.

## Repeat-attack investigation

Using the actual post-return idle cursors, a separate diagnostic tests candidate repeated State 200 geometry after 16 neutral ticks. Initial gap 70 produces actual separation 100.95014 and recipient idle AIR 19; both prospective display-order offsets admit source geometry in both seats/seeds (4 cases). Initial gaps 85 and 104 end at 115.95014/134.95015 and are not candidates. This is a prospective source geometry test, not a dispatched or settled second attack. The same 12 routes each reached the exact 24-tick neutral cap, preserved prior payment, and rejected the 25th tick. Diagnostic receipt SHA-256 `d1cfb86041b7c53e3da3eeb3c0a3a77dc370857387d70dbe4abcfaf00230bd31`. The later scheduler must prove source CMD and negative/positive writes, actual recipient displayed AIR, fresh HitDef identity, cumulative payments, and recipient recovery without a new battle start.

No source archives, binary, private generated data or raw native traces included. Full Core/Godot/native two-player match and complete character import not asserted (five-package closure remains 0/5).

## Reproduce

Use the existing Q114 source products, pinned Q113 reaction geometry and Q117 Trip source. Run:

```sh
python tools/Q119/wake_source.py --engine "$ENGINE"
dotnet run -c Release --project tools/Q119/TailCheck -- "$P/global.json" "$P/slice.json" "$P/identity.json" "$P/motion.json" "$P/horizontal.json" "$P/normal.json" "$P/geometry.json" "$P/contact.json" "$P/crouch.json" "$P/peer.json" /tmp/q113-geometry.json /tmp/q117-trip.json /tmp/q119-tail.json
dotnet run -c Release --project tools/Q119/RepeatProbe -- "$P/global.json" "$P/slice.json" "$P/identity.json" "$P/motion.json" "$P/horizontal.json" "$P/normal.json" "$P/geometry.json" "$P/contact.json" "$P/crouch.json" "$P/peer.json" /tmp/q113-geometry.json /tmp/q117-trip.json /tmp/q119-repeat-probe.json
```

## Legacy gates
- Q118: 96 routes, 7,760 restores, 120 payments, 768 refusals; hash `bb3d519a2c908917a0994a751517fd4fa620eec568b1f8b6bc8f04ca656169ad`.
- Q117: 8 Trip routes, 1,120 restores, 8 payments, 48 tamper refusals; hash `cb256c12ee959729dcb292b97cfcc76218616f14a4c2f2668b4a59f94cf6b494`.
- Q116: 24 two-hit routes, 2,264 restores, 48 payments, 168 refusals, hash `9737ad0d8bc24cf0bb3df3d53ab643fcd8e6dbeaf117329cd2dd28b8ce00fe11`.
- Q115: 8 two-hit routes, 680 restores, 16 payments, 48 refusals, hash `9bdc296f1133543cdf7973e13bbe8a9a41113b09b44ee0c0731705db4873c9ee`.
- Q114: 136 routes, 9,472 restores, 136 payments, 120 dual returns, 16 existing fences, hash `0d864a1721e7254208666b6c5da7bf143fc13a57517e4968f7addbfe3720a1bb`.
- Q112: 16 opening/walk routes, 4,160 opening restores, 792 motion restores, 624 combat restores, 4,952 exact earlier comparisons, 160 refusals, hash `cfcdd003bcde78e1edd57742edd800ac3421ca08d44666dc2b751f31f38d918e`.

All six old receipts are byte-identical to their previous results.
