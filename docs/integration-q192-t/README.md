# Q192-T — controlled authored crouch selector and first body

Base Q191-T `f3bbca4ddf3eae37d90384fde32f5c9a0fd83349`. The new source-only slice admits the authenticated, ordered four crouching normal selectors for a controlled human state11 during an active round. A previously admitted earlier negative-state prefix is required. The evaluator processes original ordered guards and the actual command-helper variables; command fallback uses the original helper slot order rather than a guessed button index. The earlier prefix, physical input clock and helper scheduler remain external to this slice. Uncontrolled/cancel, hitpause, AI, other posture and foreign source data fail closed.

The selected destination owns the first authored body. This bridge starts state/animation and clocks from selection, and uses the supplied root bank, RNG, facing and configuration after verifying the selector's bank facts. It does not infer target, state or body time from a native expected result. It does not link subsequent attack clock progression, contacts, damage settlement, full negative state, production BattleSession, or full character roster.

## Validation

- Two independent real native runs: 42 routes / 24,696 steps / 1,198,202 observations / 147,604 RNG observations per run, byte-identical digest `2a8db25523aee4b7ee8008b3ebe0e7aee92f2ddae67f97511ee12b5fbb6528d1`; no coverage gaps. Every previous Q191 observation field matched exactly after removing only the new pre--1 keys. Both helpers and the root banks are observed before selection, not inferred from target state.
- 4,982 controlled native selector observations, 32 actual transitions covering four normals, two seats, and four distance/guard contexts, with the other 4,950 observations correctly selecting nothing. No excluded transfers in the supported controlled domain. 4,982 JSON restored input decisions matched; 32 selected first-body links matched the old authenticated Q191 native body entry including 3,200 bank slots. Total 13,576 assertions (including ordered direct and helper synthetic controls, refusal cases and projection pin).
- The exact original Q191 body gate reran: 1,048 native bodies, 118,183 assertions, 104,800 bank comparisons, 1,048 restores, 66 ordinary definitions and 28 actual zero-attribute resets, 32 returns, 342 guard observations and eight refusals. No full repository Core or Godot suite rerun is claimed; this additive slice has no existing caller changes.
- Source product SHA-256 `b119c28fbe508c9301066caafea44c9a60d373ee1c5e6935a704edef3c3c6329`. Private two-run projection SHA-256 `7e64ef6c267a0a74e557fc0bea9219bc7f94f72337e6646a7713c78d189c7ef1` (single-run preview matches exactly except the independent run count). Initial build failed on the missing selector type; synthetic assertions caught a mistaken assumption about helper ordering and were aligned with the authenticated source, with the actual evaluator keeping source order.

## Private reproduction

Authenticate the authorized original and previously verified Q191 extended native proof. In a fresh private copy of the Q182 collector, extend the original observer with `extend_selector_observer.py`. This only adds pre--1 observations, using the same helper identity / creation-order / destruction filter as the source redirection. It does not invoke an absent helper trigger or change simulation state. The previous Q191 fields must be identical after removing only the newly added fields. The source products, original archive and raw observations remain private.

```sh
python tools/Q192/crouch_selector_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/selector.json"
python tools/Q192/extend_selector_observer.py "$FROZEN_Q182/tools/Q182/observe.go.in" "$PRIVATE/observe.go.in"
# Install the observer in the private copy of Q182, leaving its frozen tree untouched.
python "$PRIVATE_Q182_COPY/tools/Q182/collect.py" --engine "$PINNED_ENGINE" --archives "$AUTHORIZED_DIR" --out "$PRIVATE/current"
python tools/Q192/native_selector_cases.py "$Q191_PROOF" "$PRIVATE/current" "$PRIVATE/selector-native.json"
dotnet run --project tools/Q192/SelectorCheck -c Release -- "$PRIVATE/selector.json" "$PRIVATE/selector-native.json" "$PRIVATE/crouch-body.json" "$PRIVATE/q191-cases.json"
dotnet run --project tools/Q191/BodyCheck -c Release -- "$PRIVATE/crouch-body.json" "$PRIVATE/q191-cases.json"
```

Full role linkage remains 0/5. No public character data, original scripts, generated private products, traces, binaries or assets are included.
