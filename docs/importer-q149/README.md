# Q149 — actual root-positive opening source

Independent continuation of Q148 at `d77fd24f4d93645804d77362f83f2fea25e09924`. No visibility, active birth, or main-branch change. This adds an opt-in interpreter of the reviewed private opening AST (five positive bodies, 29 rows) with ordered same-pass state transfers, 60/40 variable banks, LifeSet/VarRangeSet/VarRandom, AIR reset and element timing, and logical Intro/NoBarDisplay/sound requests. It returns an explicit public-state-0 boundary, **not** a simulated Ctrl grant. The caller supplies the observed post--1 bank, peer facts, initial clock, and incoming RNG prefix; Q148 -2 and Q147 queue/physical input still actually execute. The computed positive bank is committed through the same transactional opening session, only after -2 was applied. Public state 0 body remains external after transfer (its bank/life/RNG are unchanged in the observed transition passes). Quiet standing tail already in 0 uses the earlier external boundary, not this interpreter.

## Native evidence

Pinned, unmodified source archives and pinned engine input inventory; the observer copy only adds root positive phase readouts, nested transfer readouts, direct actual RNG and LifeSet/assert/sound-controller observations. 12 original scenarios plus 20 separately seeded scenarios, both seats, all three possible intro variants. Alternate initial RNG seeds are explicit harness inputs and do not change engine or source rules. All 399,306 old projection records in the 12 base scenarios compare byte-for-byte to Q148.

- 6,102 actual positive source passes and independent deterministic repeats.
- 30,973 visited source rows, 64 actual RNG transitions, 96 immediate native transfers, 32 actual logical sound requests; before and after source banks, life, power, state, time, animation, all defined element clocks, controller flags and velocity matched.
- By incoming state: 5900 = 32, 190 = 32, 191 = 648, 192 = 1,737, 193 = 3,653. Both seats observed all three actual intro selection outcomes.
- Direct peer name/author readback establishes the actual source opponent as **Zero / TightRiam**, rather than a previously assumed alias. Unproven matchup-specific routes, damage suppression, later rounds and active states are rejected.
- No original audio is rendered or published. Sound observations are request IDs only.
- The source transition into public state 0 does not set Ctrl. Subsequent authoritative standing execution, full -3/-1 source bank, peer and seed prefix, rendering and entire character links remain unresolved.

The 12 base cases re-execute the complete Q148 quiet session with computed positive output in place of the formerly external output for source-owned states. The two executions from each of 3,032 checkpoint boundaries agree including the original Q148 full aggregate, 9,096 -2 RNG transitions and 7,396 physical named observations. 18 source-pin, domain, duplicate and late transactional refusal cases cover both phases.

Q147 physical regression: 226 native paths, 11,158 physical samples and repeats, 66 names, ten rejects and 3,032 quiet checkpoint restores. Q144 legacy check: 1,920 steps and restores, unchanged digest `C8B0758A6A47E3880E6E13DFA0BA0978EEEF577668BB1A32E05C922D9B8CE4A4`. No full Core/Godot suite or full BattleSimulation character import is claimed; whole-package links still **0/5**.

## Re-run (private inputs required)

```sh
python tools/Q149/native_root.py --engine /private/engine --archives /private/archives --out /private/q149-native
dotnet run --project tools/Q149/PositiveCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q149-native /private/q145/opening.json
dotnet run --project tools/Q147/InputCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q147-input.json /private/q149-native
dotnet run --project tools/Q144/LegacyCheck -c Release
```

The private source product is pinned at `1102cdeafaa905b679f0d5cbd1b0cd7fe703e4a80c40c847a326b037b2d0fc14`. Original archives, generated private AST and raw/native observations, and binaries are not included in this repository.
