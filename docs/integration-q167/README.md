# Q167 — data-driven grounded normal body interpreter

Base: Q166, `967fac9c4e85b84998f7e2aa032c8e8a9cf8bce3`. This is a **body-level** milestone, deliberately not a new BattleSimulation route, whole character import, or role visibility change.

## Scope and source ownership

A single ordered C# interpreter reads reviewed source ASTs, compiled effect operands and AIR durations rather than duplicating one class per attack. The source inventory has 12 grounded normal definitions and 18 AIR actions. This stage links the eight standing normal bodies (200, 205, 210, 215, 230, 235, 240, 245), including low vs high ground hit types, different damage/power/pause/velocity values, sequential bank writes, persistence-zero rows, ChangeAnim, PosAdd, MoveHitReset, and a source-controlled return request. The four crouching bodies are not linked. Untested guard, reversal and foreign input paths refuse rather than claiming support. Alternate animations were checked with two synthetic source-branch cases, not with native alternate-mode matches.

No traces are embedded in the runtime: the private product is derived only from the authorized archive, the pinned source opening product and prior source normal, plus compiled source operands. The runtime clones bank and persistence inputs, evaluates ordered expressions and emits instructions to a future scheduler. It does not perform contact detection, damage payment, reaction selection, automatic state entry or round scheduling. The isolated test passes actual native **body input snapshots** as test inputs and compares independent C# outputs; it is not a full host replay. Q166 and older runtime and tests are untouched. Full Core historical tests, Godot, network and end-to-end multi-normal BattleSession were **not rerun** in Q167. The full role import gate remains 0/5.

## Actual validation

| Check | Result |
| --- | ---: |
| Original native matrix, both seats | 18 scenes, eight standing states |
| C# body invocation comparisons | 664 |
| All int/float bank slots compared | 66,400 |
| Native HitDef payloads | 20 (including two hits in each near heavy punch mirror) |
| Source sound requests | 27 |
| Body return requests | 18 |
| Serialized input replay and non-mutation | 664 |
| Independently advanced no-contact source body | 8 synthetic routes, 192 bodies, 43 HitDefs |
| Alternate animation branch (synthetic) | 2 |
| Unsupported/tampered input refusals | 10 |
| BattleCore Release compile | Passed; existing CS8602 warning |

The near/far native threshold probes are retained (the apparent far-B route at the closer distance selected 245, not 240). Native full-match controls return to State 0 for both fighters. At body level we check all source bank slots, own source time, actual movement/animation when no state transfer, outgoing position writes, body RNG seed, contact reset plus the known host counter increment, sound requests, active HitDef payloads and return requests. Source observations are private and only used as independently captured comparison fixtures.

## Rerun (with authorized private inputs)

```sh
python tools/Q167/products.py "$TERRY_ARCHIVE" "$OPENING_SOURCE_PRODUCT" "$Q158_NORMAL_PRODUCT" /tmp/q167-normal-inventory.json
python tools/Q167/operands.py /tmp/q167-normal-inventory.json /tmp/q167-compiled.json
python tools/Q167/native_body_fixture.py "$Q167_NATIVE_LOG_DIRECTORY" /tmp/q167-fixture.json
dotnet build core/BattleCore/BattleCore.csproj -c Release
dotnet run --project tools/Q167/BodyCheck -c Release -- /tmp/q167-compiled.json /tmp/q167-fixture.json
```

Pinned source-only inventory SHA-256: `ad32524de97d7731e55d750b83b49409df57d253fdb07ef30fade30e7f2e3745`.
Compiled private product SHA-256: `beaf648ee3bb96da6f1eb31b70bce9bc003a0055619ec79b15e26c1f98cf043e`.
Private native matrix archive SHA-256: `bacfb977401ad4ca986466cea16e11e84a623dba3e925198dcc76f05780df10d`.
Extracted fixture SHA-256: `f5462cdbdc4eacbc9270e54a6f642d0658e3212312627e78bd2fb11d7b88f4cf`.
BodyCheck result SHA-256: `ee6f7205fd3a8e64ae58056627ddbc2dc4aa02f9a17ba91328463f31e17ddef6`.

Next: route the original ordered negative-one selection and shared body cursor through the Q166 host; generalize receiver and active geometry from source products; compare complete BattleSession runs for all of these normals. Do not promote this component result as whole-character closure.
