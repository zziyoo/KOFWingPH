# Q194-T — authored crouching normal positive clock and posture handoff

Parent Q192-T `7648debb2d536dd0321e19a08945b5dfa60f512d`. This isolated component starts from the authenticated controlled crouch selector. It owns the resulting attack state, action, Time, AIR clock, move type, facing and persistent controller cursor across consecutive body ticks. It consumes caller-owned source bank, RNG, peer mode, contact and hitpause as explicit external boundaries. It does not read the native expected state, animation or elapsed time to drive the attack clock. A source body executed in hitpause can run its authored permitted controllers but does not advance either clock.

The real source ChangeState to 11 runs the authenticated posture body on the same tick, without fabricating a second command-phase turn or a neutral return. Existing posture Begin/Step semantics are unchanged. The native source's zero-attribute HitDef is still an ordered clear, not a payable hit.

This is not full negative-state/physical command or collision scheduling: contact, hit/guard, bank and RNG are observed external inputs to the scoped host, and no receiver life, power, physics or settlement is fabricated. Production BattleSession and the roster are untouched. Full character linkage remains 0/5.

## Validation

- Authenticate the two Q192 native runs (42 routes / 24,696 steps / 1,198,202 observations per run, digest `2a8db25523aee4b7ee8008b3ebe0e7aee92f2ddae67f97511ee12b5fbb6528d1`) and both earlier projections. The chronological projection hash is `601891100ec7d3b901294c8bfe8c93f78c02199deb16ff47316f837c6625a9ca`.
- 32 real attack epochs, 1,048 consecutive authored body ticks. 752 active nonterminal ticks advance, 264 native frozen ticks remain at the same clock, and 32 actual terminal ticks hand off to authored state 11 (Time 1, AIR 1). 129,206 assertions, 104,800 bank observations, 1,048 serialized cursor replays, 32 ordered local RNG requests and 28 native zero-attribute clears.
- Missing-clock implementation red; real native gate rejects a deliberately advancing frozen clock at the first frozen frame in the source 400 epoch (native expected Time 4, mutated Time 5). Exact original implementation restored before the final green run. Foreign state, divergent Time/AIR, negative AIR, forged entry move/persistence refused.
- Prior authentic gates rerun: Q189 1,204 posture ticks / 11,996 assertions / 1,194 restores / 22 rejections, Q191 1,048 bodies / 118,183 assertions / 104,800 bank checks / 28 clears, Q192 4,982 native selector decisions / 32 entries / 13,576 assertions. No full repository Core or Godot suite rerun claimed.

## Private reproduction

```sh
python tools/Q194/native_attack_epochs.py "$Q192_NATIVE_PROOF" "$PRIVATE/selector-native.json" "$PRIVATE/q191-cases.json" "$PRIVATE/attack-epochs.json"
dotnet run --project tools/Q194/ClockCheck -c Release -- "$PRIVATE/selector.json" "$PRIVATE/crouch-body.json" "$PRIVATE/posture.json" "$PRIVATE/attack-epochs.json"
```

Do not distribute original archives, native observations, source-derived products or executable files. The private output is an oracle; the evolving action cursor is computed internally from the source selector and body.
