# Q154 – two owned opening roots and shared RNG

Independent candidate on Q153 (`38671deed789cc637faaefe4ad5937ce2e95a5be`). No main merge or character visibility change. This does not establish whole-package closure or an authoritative BattleSimulation opening.

## Scope

The same authorized Terry package is instantiated twice in the independently pinned native engine (Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`). Both root sources are the original selected definitions; no standing surrogate or replay-driven controller is introduced. Six actual mirror scenarios cover seats 0/1, requested palette slots 1/4/7/12, seeds 1/2/5/8/11/13 and idle/start/grant input routes. Capture stops before post-control input. Native source reports the peer as Terry Bogard / ikaruga, not the external Zero / TightRiam pairing. Mirror first control occurs at 308 on all six harness runs.

The persistent clock now admits exactly two owned roots only with an explicit shared initial seed. Before each source root pass, owned prior state/time/AIR/bank and, in physical actor order, the earlier peer's result plus its action-time increment feed the next pass. The existing actual source -3/-2/-1 and positive/standing programs are retained. Both source-owned Intro assertions drive the shared next round boundary; an external peer assertion in this mode refuses. Source helper bodies receive their corresponding owned root/peer state and peer time. The -3 peer explod marker (read at the following -2 boundary, where -3 cannot write the other actor's marker), geometric facts, effect/physics facts, and screen round gate remain explicit observations, not computed host ownership.

The native observation-only global RNG hook captures every draw after initial seed assignment, including draws outside the expected phases if present. In these six bounded scenes all draws are actual root -2 or positive draws. The engine seeds are not replayed into each new frame: -3 checks the owned seed, -2 and -1 carry the computed seed, positive commits its computed result, and the second root immediately sees the same shared state. The earlier one-root mode retains its optional external-seed contract and old checkpoint shape. Both mirror source banks are verified against native peer full 60/40 variable observations; root -2 peer queries use the owned bank, not an external captured value.

## Native acceptance

- 6 x 308 = 1,848 continuous two-seat frames and 1,848 checkpoint restores/re-executions.
- 3,696 -2 and -1 source root passes each, 872,256 -1 row visits, 7,396 source -1 writes.
- 11,112 native shared draws (11,088 actual -2 and 24 positive); no observed ambient/helper draws after fixture seed assignment. All global transitions, source-site receipts, native final seed and per-frame boundary agree.
- 22,183 ordered actor actions, 75 ordinary source births, 1,224 detector births, 14,772 source helper body passes; zero external actor births.
- 25,872 root clock boundary checks, 7,392 full banks after helpers/tick. 588 authored standing body passes and 36 controller requests. 3,108 actual Intro assertions, twelve position resets and twelve control grants.
- 36 mirror refusal/rollback tests (bad initial/checkpoint seed, foreign Intro, later valid-but-wrong seed rejects against the actual boundary and rollback after first source root result). Both root cursors and shared seed are part of the committed snapshot.

Private original archives, generated source products, and native logs are not part of this commit. World transforms, effect state ownership, screen clock, and the full engine are not closed by this candidate. Active combat, AI branches, other source character combinations, and actual BattleSimulation host integration remain fenced. Whole-package final linking remains 0/5.

## Reproduce

Generate evidence in an outside private directory with the exact existing Q74 engine inventory and authorized original package inputs:
```sh
python tools/Q154/native_root.py --engine /private/ikemen --archives /private/archives --out /private/q154-native
Q154_MIRROR=1 dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q154-native /private/q145/opening.json /private/q152-stand.json
```
Previous single-root checks: run the same checker without Q154_MIRROR against original Q153 observations (base and Q153_EXPANDED=1). The old receipts are compared in full, not merely aggregate.

## Prior compatibility

Q153 single-root native suite base 3,032 frames/restores and expanded 4,322 frames/restores match the saved Q153 route totals and checkpoint digests. Q147 physical named-command 226 paths, 11,158 native ticks and repeats, 66 reached names and 10 invalid cases, plus 3,032 opening restores passed. Q144 default legacy 1,920 steps/restores digest remains `C8B0758A6A47E3880E6E13DFA0BA0978EEEF577668BB1A32E05C922D9B8CE4A4`. Full Core/Godot and live networking were not run. The next step is the bounded authoritative host connection, not a character release.
