# Q155: actual BattleSimulation quiet opening graph

Independent candidate based on Q154 `a2dea5f137b5559db2d0b1f6c1c86ec87aac5062`. The new exclusive factory `BattleSimulation.ForSourceOpeningGraph` accepts the independently pinned source products and the explicitly bounded quiet native mirror arena. It is not selected by the ordinary roster and does not alter the existing active-birth fence in `StepNativeOpening`. It remains hidden.

## Runtime contract

The actual public `BattleSimulation.Step` path now advances a graph checkpoint in `BattleState`, with both roots, the owned ordered actor graph, helper body banks, physical CMD clocks, actual source AIR/round timers and a shared `SourceRandomState`. `BattleSession.StepExact` commits the same state and frame counter. No native per-tick observations, replay blobs, dispatch callbacks, precomputed frame outcomes or synthetic standing controller enter this production graph. The test adapter reads the actual native observations **only to compare**; only initial seed/palette and physical input levels enter the simulator.

The bounded fixture starts stationary at -40/+40 with original logical stage ends ±600 and screen left edge -160, 1000 life, 0 power, 30 combined body width. It has no targets, motion, AI, contact, pauses, or damage; the proved screenpack advance gate is always true. Root marker, previous state, attack/defence multiplier, afterimage request time, and logical effects come from prior source results. Root -3/-2/-1 consume the owned clocks and banks; after one positive source execution a same-pass standing transfer uses the computed receipt. Helper bodies see both computed root/peer cursors and actual mirror identity Terry Bogard/ikaruga. Native-width arithmetic is bounded to this stationary arena. Effect capacity uses conservatively bounded live logical entries, not native renderer pool indices/high-water slots; actual effect rendering is not owned.

Actual quiet original 8100 is born and invoked for each root at the first-control-grant tick. Its body is not linked yet. The new host refuses **before** this tick without progressing either battle, source graph, RNG, or session counter. It does not substitute empty body execution, grant false control, or allow play after the boundary. The hidden fighter projection carries positions/life/power/time; the actual source state/AIR is in the source graph, not a visible character package or presentation-ready animation.

## Verification

Six Q154 independently captured native mirror scenes (both seats, palettes 1/4/7/12, six initial seeds, idle/start/grant), each 307 accepted pre-grant steps:

- 1,842 actual BattleSimulation/BattleSession frames, 1,842 canonical battle checkpoint restores + repeated Step through the same production host. Identical schedule and resulting bytes at every cut.
- 22,096 native actor invocations, 3,684 root -3/-2/-1 passes each, 14,724 source helper bodies, 576 authored standing passes. Native root clocks at seven stages per seat (25,788 comparisons); full root banks at finish/tick (7,368 comparisons).
- 11,076 shared native RNG draws. Native ordered source draw receipts, shared battle RNG and native frame seeds agree. Actual root world output (logical marker, attack/defence, life/power), previous-state, and afterimage boundary checks, plus native queue identity/order/prune and helper bodies.
- 60 refusal checks including wrong host, stripped schema/graph, mismatch shared seed, mismatched input frame, synthetic input-only intro, and explicit unlinked 8100 exclusion in three state/session paths per route. All six grant boundary native logs contain two actual 8100 invocations, not a guessed failure.
- New opt-in canonical tagged `Q155/C/SourceOpeningGraph` wire. Historical untagged and default formats are unchanged; no new historical or network binary encoder is claimed.

Prior compatibility: Q154 original mirror 1,848 native frames/restores + 11,112 shared draws and 36 refusals exact. Q153 single-root 36 original scenes (3,032 base + 4,322 expanded) with all route/aggregate digests unchanged. Q147 physical command receipts 226 paths/11,158 samples/repeats/66 names/10 refusals + 3,032 queue restores; Q144 default 1,920 legacy steps/restores digest C8B0758A6A47E3880E6E13DFA0BA0978EEEF577668BB1A32E05C922D9B8CE4A4. No full Core/Godot/network suite. Whole packaged role import/final linking remains 0/5.

Reproduce with private Q154 original observations and exact prior products:

```sh
Q155_GRAPH=1 dotnet run --project tools/Q153/PersistentCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-cmd.json /private/q148-root.json /private/q154-native /private/q145/opening.json /private/q152-stand.json
```

Next: capture and execute the genuine 8100 source body, including its linked command samples, body header and retirement/continuation, then prove first native Ctrl grant and the following genuine human action. No private package/source product/native log is included in this commit.
