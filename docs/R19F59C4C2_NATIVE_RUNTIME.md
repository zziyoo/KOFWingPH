# C4C2 in progress: shared source RNG, not a completed native winner route

This is an intermediate engineering checkpoint toward the first complete real-source character. **C4C2 is not accepted as complete.** No real character or native victory state has become executable through this change.

## Runtime change

Source expression `Random` previously used actor/frame arithmetic. It now consumes the current match-wide `SourceRandomState` through a transaction-local cursor. Root actions, ordinary objects, same-tick source-clocked births, object state transfers, pre-contact activations, pause grants and phase continuations receive that same cursor. No actor, winner, presentation or frame clock seeds a separate stream. The F30 authored presentation selector retains its explicitly different historical contract and is not borrowed for native source execution.

The initial stream comes from the owning session/simulation: an explicit replay seed, or an entropy-generated seed at a fresh match birth when a source program needs Random. The actual origin, current seed and draw count enter the first committed checkpoint. New round/bout construction carries the previously committed stream; a fresh match birth starts anew. A new simulator restoring a complete checkpoint uses its current stream instead of its constructor seed. A failed Step cannot mutate the input snapshot or a cursor held by another Step. Direct expression execution without its required shared provider throws instead of inventing a value.

Arithmetic is the pinned public `Random`/`Rand(0,999)`, including the initially signed and zero seeds. The range mapping uses integer division, not `%1000`. Only evaluated operands draw: grouped trigger conjunction/disjunction short circuits; eager `ifelse` and selective `cond` keep their existing distinct evaluation rules. Ordered writes, unaffected incoming slots, hit-pause eligibility and same-tick object activation reuse remain in the ordinary source executor.

Checkpoints add an optional stream field and an orthogonal format flag. Origin/position/draw count are checked for consistency without iterating through the entire history. Missing, inconsistent or stripped RNG envelopes are rejected. Configurations without source Random keep the historical checkpoint shape. Legacy snapshots of the former frame-hash Random behavior cannot be silently interpreted as a native random stream.

Two compiler issues encountered by a true original ZIP were fixed generically: `v=`/`fv=` write targets now enter the same mutable-slot analysis as direct assignment spelling, and proven object integer slots belong to the instance's shared bank across its reachable source states. Native helper birth zero is distinct from inheriting the actual bank on ChangeState; no guessed incoming root value is supplied. Random-valued object writers retain bounded runtime expressions, never a sampled compile-time constant. Redirected, accumulating and unproved slot envelopes remain gated.

## Evidence at this checkpoint

The shared-stream checkpoint `540929d` passed [cloud run 51020330365](https://github.com/zziyoo/KOFWingPH/actions/runs/51020330365): core 5213/5313 with the same 100 historical failures; Python 442 passed, 47 unchanged skips and the unchanged Linux URI failure (490 total). Exact ZIPs, all new reference/runtime probes and the existing Godot headless regressions passed. The subsequent local full run is 5215/5315, with all 100 historical failure names, exception messages and project frames unchanged. Activation and state-transfer tests bring the local shared-stream class to 14/14; they verify that pre-contact caching does not consume again at commit and that a real state transfer preserves bank/cursor while cutting off the old suffix.

The tests establish the admitted BattleCore execution order. Native referee entry, native actor/global scheduling parity and other native random consumers are still separate obligations; the existing authored presentation selector and legacy damage adapters are not evidence of their closure. Literal own-bank VarRandom now has the additional acceptance below; dynamic/redirected parameters remain gated.

- Unmodified C4C1 reference rerun: **288** native dispatch checks, **7,476** grouped compiler/VM checks, **2,048** actual public CMD transitions. These are reference-method fixtures, not a reference-engine match.
- New pinned Go execution exports **24,576** actual RNG observations across six initial seeds. The C# stream matches every value and internal seed.
- A real original DEF/CNS/AIR/SFF ZIP passes the unified CLI without editing its generated sidecar. Actual MatchSession tests cover either seat/both seats and both spatial orientations: **6/6**, reference-matched root/helper consumption, **234** complete checkpoint replay frames in newly constructed simulations. Source-clocked births execute their admitted time-zero body after older objects; newborn CMD sampling is still separate.
- New core tests **12/12** cover controller order, unaffected incoming values, grouped short circuit, eager/selective conditionals, hit pause, source objects, signed/zero origins, round carry/restart and checkpoint rejection. Full local Windows BattleCore: **5213 passed / 5313**, **100** unchanged historical failures. Names, complete normalized exception messages and project frames match the C4B same-host baseline individually.
- Local Windows Python: **443 passed / 490**, **47** identical historical skips, **0** failures. The historical URI assertion remains Linux-specific; these are not Linux results. New source ZIP tests **2/2**. Eight archived exact ZIP product sets remain byte-identical against the same-host C4B compiler using identical archived inputs.
- No new Windows/Vulkan game or real-character Godot acceptance is claimed. The updated cloud workflow runs the pinned RNG export, the actual ZIP/runtime replay and the unchanged Godot regressions. A cloud run must finish before being counted as accepted.

Raw logs, reference observations, original generated ZIPs, per-failure comparisons and receipts remain under the isolated worktree's `build/validation/`. Only original test generators, general code and metadata documentation are committed.

### Literal native VarRandom on the shared cursor

The unified root/object compiler now preserves an own integer `VarRandom` as an ordinary ordered write with a `randomrange` operand. It accepts every native integer slot, omitted range (0..1000), one literal endpoint (0..endpoint), two literal int32 endpoints, reversed endpoints and singleton ranges. Dynamic indices/ranges, float slots and redirected writes remain explicit gaps. A singleton still advances the shared stream once. The runtime matches pinned `RandI` arithmetic for the full signed endpoint domain, including its int32 width/divisor overflow behavior; modulo or an apparently more uniform replacement would change native results.

The actual pinned `VarRandom.Run` and `RandI` execute inside an authored literal-operand/bank host: **102 parameter cases, 26,112 draws**, across six signed/zero origins. C# matches every value and internal seed. This is a public-method reference probe, not a native-engine match. A new authored DEF/CNS/AIR/SFF ZIP is compiled through the unified entry without editing its output: default and reversed root draws plus a one-argument helper draw share the trigger Random cursor. Actual MatchSession passes **6/6** seat/orientation cases and **234** byte-exact resumed frames. The original Random ZIP still passes its unchanged 6/6 and 234-frame contract. The core RNG class is **17/17**, including mixed consumers, ordered overwrite, preserved incoming values, singleton consumption during hit pause, checkpoint restore, and cached pre-contact activation without a second draw at commit.

Only unsigned decimal digits or a single leading minus for a negative literal are admitted. A leading plus is not certified as a source expression: the native expression tokenizer separates the `+` operator, not the plain signed-decimal conversion helper. Unified root and helper archive regressions require a diagnostic and no final fighter for these spellings. On Linux, the real engine-method vectors and both original ZIP/MatchSession checks above were freshly rerun, alongside all eight exact ZIP product sets and 5,318 BattleCore cases; all 100 historical failures individually match a freshly executed parent `4967564` by name, complete normalized message and project stack. Against archived C4B, all 100 names/messages match; 11 archived traces lacked one inlined test-helper frame. Controlled C4B/candidate reruns with the same fixed JIT settings match all 40 traces in that method, including those 11. No new Windows/Vulkan run or real fighter execution is claimed.

The Windows full core run is **5218/5318**, with all **100** historical failed names, normalized complete messages and project frames identical to the same-host C4B baseline. All eight archived ZIP product sets remain byte-identical against that compiler with the archived policy/domain bytes. Separately, the preceding parser/shared-stream commit `4967564` passed [cloud run 51031783998](https://github.com/zziyoo/KOFWingPH/actions/runs/51031783998): **5215/5315** core; Python **446 passed / 494**, 47 identical skips and the unchanged Linux URI failure; exact ZIPs, semantic probes and existing Godot headless regressions passed. That cloud result does not certify subsequent VarRandom code.

The mandatory same-input whole-character recheck after this batch removes **zero** additional emitted diagnostic groups and closes **zero** states or graphs. Counts remain 260 source heads / 258 distinct headers; 255 condition-parsed unique states; 1 local and complete state-body program, 4 local native controller products; 0 closed states; 0/23 complete graphs; 0 linked / 0 actually run real characters; 73 current diagnostic groups in the same six nonempty categories. [The metadata receipt](r19f59c4c2/source-progress-varrandom.json) records all fingerprints, categories and a zero delta. This dependency was implemented for native random correctness, and is not credited as a whole-character compatibility gain. The native winner writer inventory still names source initialization VarRangeSet, actual entry/owner, effective CMD clocks and the predecessor's non-variable effects as open dependencies.

## Fresh real-source inventory

### Subsequent parser corrections

The whole-source recheck found that Python Unicode `splitlines()` was splitting losslessly decoded legacy byte `0x85` inside quoted CMD names. CNS/CMD/DEF, AIR, route locations and provenance now share physical CR/LF line boundaries. This preserves the complete name and prevents nonphysical separators from inventing sections. The pinned public source's actual line functions pass 37 authored byte/Unicode cases; old physical provenance tests remain unchanged and pass.

The native compiler also accepts an omitted equality operator after the comma in legacy `AnimElem = n, offset`. The parser now preserves that actual comparison instead of refusing it. Twenty-one pinned compiler comparison cases use literal-token hosts; no full reference match is claimed. A true original ZIP combines the legacy name and comma-default animation condition, runs through the unified resource CLI, and passes actual MatchSession 4/4 with 356 byte-identical resumed frames. Eight archived exact ZIP product sets are still byte-identical. No generated sidecar is patched.

Against the same C4C1 compiler and identical audit inputs, these corrections remove 10 condition-parse issue sites and 3 normalized diagnostic groups. Current condition-parsed unique states are **255**, remaining condition-parse sites **5**, and diagnostic groups **73**. The remaining parsed-condition gaps involve native attribute-list/redirect syntax. Full programs, closed states, complete object graphs, linked characters and real-character runs have not increased. The table below includes these subsequent corrections.

The committed [100-name core failure inventory](r19f59c4c1/core-historical-failures.json) and [Python historical outcomes](r19f59c4c1/python-historical-outcomes.json) preserve test IDs and reasons independently of expiring cloud artifacts. Complete raw traces and comparison receipts remain in the local/CI evidence directories.

`source_progress.py` recompiles the whole selected authorized archive with each compiler. It emits metadata only; comparison rejects different archive, selected DEF, policy or source-domain hashes. This comparison uses C4C1 `9812866` and the current compiler, not old prose counts.

Archive SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`; policy `5e87a5dfa07a92119ecf7cff6a8574dce6fe4806ebc9a72b0fa25ef89d091216`; DEF default ACT. The recreated canonical source-domain bytes hash to `4601275c059750abd64a52335fa9f4bbd2086017be4d8c3e9bda75320afaa4f6`. This differs from the historical C4B domain-file hash; both current comparison runs use the identical recreated bytes. This is not claimed as a recheck of that unavailable historical domain file's byte identity.

| Measure | Real source, baseline → current |
|---|---:|
| Nonnegative source heads / distinct IDs | 260 / 258 → unchanged |
| Header-parsed distinct states | 258 → 258 |
| Unique states with all controller conditions parsed, excluding duplicate owners | 254 → 255 |
| Local state programs / local native winner controllers | 1 / 4 → 1 / 4 |
| Complete generated state-body programs, without entry/resource closure | 1 → 1 |
| Dependency-closed states | 0 → 0 |
| Complete object graphs | 0/23 → 0/23 |
| Final real characters linked / actually run | 0 / 0 → 0 / 0 |
| Current normalized diagnostic root groups | 76 → 73 |
| Condition-parse issue sites | 15 → 5 |
| Removed real-source diagnostic groups / newly closed states | 3 / 0 |

The two additional source heads are duplicate IDs 190 and 191, not two new states. Header inventory is not successful expression/controller conversion. The one generated body program is still the old object-local 187 product; the four native controller fragments are not four generated states. The new original RNG configuration is deliberately not credited to these real-source rows.

The 73 current diagnostic groups are classified as parser 5, expression/controller semantics 23, runtime 2, global/cross-object 33, entry/transition 7, resource 3. No group is first reported in the attack/interaction or reference-only buckets. **Zero in such a bucket does not mean support or sufficient reference evidence**: these are current first-failure diagnostics, and earlier blockers prevent examination of many downstream controllers. The full source inventory still contains attacks, borrowed states, throw interactions and unsupported effects. Group IDs and potential affected object graphs give a reproducible triage order, not a promise that one fix closes a group or graph.

The immediate shared dependencies remain native root state entry/ownership and bank lifetime; native effective CMD/inputWait/pause clocks; ordered global and selected-state execution with all pre-transition effects; native successor/resource closure. The shared RNG is a prerequisite, not a replacement for those obligations. Continue along these dependencies toward a full character rather than adding isolated winner-controller samples.
