# Q202-T — original 5001 grounded receiver recovery after crouch contact

Parent Q200-T `d22dc11e91ab65ef13480bc0d06801737d3db535`. Q200 proved the authentic 5000 / 150 / 152 / 5070 hitshake bodies and their transfer requests. This candidate continues the eight genuine **non-trip grounded hit** requests into authored state 5001, including its same-tick nested entry at Time 0, finite low/hard reaction AIR (5010 / 5002), held AIR (5015 / 5007), local hit velocity, source friction and slide-time damping, hit-time clock, defense reset and return mask, and real state-0 handoff. It does not model the nested standing state after handoff, the guard/trip recovery bodies, the full negative-state order or production world collision.

The private compiler binds the authorized original common-state owner and source AST; `.85` standing friction comes from that original archive, with cutoff `1` at unit origin scale from the identical native `char.go` files (SHA-256 `2ea6b941de5a477bc1a61657833983bec2a94bbe852796499bb8c2171c349fc6`, native `posUpdate`). The source controller order is not derived from the oracle. Motion and clocks are persisted across consecutive source body ticks; no observed next animation, velocity or position is fed to the cursor. Both raw repetitions agree. Around the eight observed episodes the native pre-collision and end position/velocity are bit-identical, confirming no intervening collision correction in this scope. RNG seed is the actual external negative-scheduler boundary input at each body; eight source-local draws are compared. Dust was not emitted in these eight episodes; the authored request is represented, but effect lifetime/appearance is not claimed.

- Private source product SHA-256 `81fd60df7f22dfd91e25784801d6b75678c2db0114843752324ea6a1b4cb46ee`.
- Private chronological projection SHA-256 `568feeda829b1705e2eca96c78115c82b268c4d44747dd86d474547c4b4285de`, tied to exact Q200 projection `c517ae8f342ae1136c8e80fa6a16bc05dfc5c62884802411ae8fa91c69daad2f` and Q198 native digest `c06d00a0ff07d91a9a28a430ff9336b695cd01e6366dd314d1aeeb3c809ca897`. Six low-reaction and two hard-reaction runs on both seats; 104 ticks, 104 restored cursor steps, eight actual state-0 returns and eight authenticated RNG draws. Light receipts have 11 body ticks; hard receipts 19.
- Missing implementation red. A controlled double-decrement mutation fails native route 0-x-near at tick 383 (expected hit-time 8, mutated 7); exact original implementation restored. The dedicated check passes 2,415 assertions and compares bit-exact X and Vx at entry/host motion boundary, source controller order, source AIR clock, hit timer, RNG draws, and actual return. Mutated source SHA and foreign previous-state admission refused. Q200 parent gate reran unchanged: 5,842 assertions, 312 hitshake ticks/restores, 24 destination requests. No full Core or Godot suite claimed.

## Private reproduction

```sh
python tools/Q202/recovery_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/q202-recovery-product.json"
python tools/Q202/native_recovery_cases.py "$Q198_NATIVE_PROOF" "$PRIVATE/receiver-cases-v2.json" "$PRIVATE/q202-recovery-cases.json"
dotnet run --project tools/Q202/RecoveryCheck -- "$PRIVATE/q202-recovery-product.json" "$PRIVATE/q202-recovery-cases.json"
```

No private source product, original asset, native log or binary is included. Whole-character closure remains 0/5. This is a candidate, not a production roster change.
