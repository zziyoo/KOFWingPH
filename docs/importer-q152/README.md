# Q152 — authored standing winner and native intro-control clock

Exact continuation of Q151 (`3a6f2e8d714980304d502d3a86e3022177b36b48`).

## Important source-resolution correction

Do **not** substitute the public common ZSS StateDef 0 for this original character. The authorized original DEF resolves an authored CNS state 0 in `common_kof.cns` line 30. The compiler really selects that CNS definition in all 36 observed scenes; the later public common candidate does not win. The existing public common interpreter remains unchanged for its appropriate callers. The private authored product is digest-bound at `021bd7a58b2a89d06f4c3be6d0a7ab07e6300739af6b88518760da97ab902db6`, with source precedence, header, original AIR 0/1/5 durations and six ordered controllers derived from the original archive. It is not a Standing adapter.

Actual original standing semantics preserve Reserve animation 1 (not always animation 0). The reached animation reset, zero velocity and one-tick AfterImage controller requests execute in order; non-quiet death, helper or AI turn paths fail closed. The standing output is computed both at the same-pulse intro-to-0 nested transfer and at direct state-0 passes, from the prior computed root -1 or actual positive source output. The prior authored bank is carried forward; no native standing output is used to drive the result. Header, state/time/anim/AnimTime/element clocks, both banks, position/velocity/orientation, Ctrl, seed and logical AfterImage request/readback are checked. Actual drawing/AfterImage presentation is not claimed.

## Source host round clock

The pinned public native `system.go` intro subsection (`cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1`) is executed on the captured round-animation gate and surrounding state. The real observer calls the screen round animation exactly once, captures before/after that boundary, and records native reset/grant events. The model calculates intro countdown/Intro assertion hold, stage-start position/facing/velocity reset, and alive active root control grant; it rejects unproved non-standing forced transfer. The observed direct root action control input is checked against the computed host grant. The screen animation advance gate and surrounding per-tick world facts (including peer execution) remain explicit external boundaries, not a fully authoritative simulation.

## Actual evidence

36 scenes: original base 12, 20 additional RNG routes, four separate initial-edge scenarios. 1,441,972 previous projection records Q142–Q151 byte-for-byte unchanged.
- 628 actual authored state-0 body passes and deterministic repeats: 592 direct, 36 nested, 108 actual controller requests (32 animation-0 + 4 animation-1 resets, 36 velocity resets, 36 AfterImage time requests).
- 7,354 actual round host passes; 6,726 asserted intro holds, 72 actual position resets and 72 actual initial control grants (both roots in each scenario). The grant occurs with both already state 0, not by faking Ctrl during source execution.
- Full 36-source-chain checkpoint replay, including computed standing boundary: 3,032 base and 4,322 expanded restores, all exact against native. Original Q151 source -1 1,735,544 row visits and 14,740 variable writes preserved; Q150 7,354 -3, 668 Width requests, Q149 6,102 positive passes, 64 RNG draws and 96 nested transfers unchanged. The late stand failure after actual source execution restores the committed checkpoint in both base and expanded runs.
- Additional five synthetic domain refusals and one round-animation-freeze control are explicitly synthetic. All 35 root source pin/transaction refusals from the accumulated checker pass, plus the late standing rollback. Q147 226 physical paths, 11,158 samples/repeats, 66 names, ten rejects and 3,032 old restores. Q144 legacy 1,920 restores with unchanged digest `C8B0758A6A47E3880E6E13DFA0BA0978EEEF577668BB1A32E05C922D9B8CE4A4`; existing CS8602 warning unchanged.

This is an isolated source-ordered opening session and round-clock proof, not the complete BattleSimulation host, full combat, AI, or whole-character import. No active-birth fence, visibility or main change; whole-role links **0/5**. No full Core/Godot suite.

## Re-run (private inputs required)

```sh
python tools/Q152/products.py /private/archives/terry.zip /private/engine /private/q152-stand.json
python tools/Q152/native_root.py --engine /private/engine --archives /private/archives --out /private/q152-native
dotnet run --project tools/Q152/StandingCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q152-native /private/q145/opening.json /private/q152-stand.json
Q152_FOCUS=1 Q152_EXPANDED=1 dotnet run --project tools/Q152/StandingCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q152-native /private/q145/opening.json /private/q152-stand.json
dotnet run --project tools/Q147/InputCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q147-input.json /private/q152-native
dotnet run --project tools/Q144/LegacyCheck -c Release
```

Generated private AST/product, original archives, raw native observations and binaries remain private.
