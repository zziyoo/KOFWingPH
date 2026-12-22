# C4C2 in progress: shared source RNG, not a completed native winner route

This is an intermediate engineering checkpoint toward the first complete real-source character. **C4C2 is not accepted as complete.** No real character or native victory state has become executable through this change.

## Runtime change

Source expression `Random` previously used actor/frame arithmetic. It now consumes the current match-wide `SourceRandomState` through a transaction-local cursor. Root actions, ordinary objects, same-tick source-clocked births, object state transfers, pre-contact activations, pause grants and phase continuations receive that same cursor. No actor, winner, presentation or frame clock seeds a separate stream. The F30 authored presentation selector retains its explicitly different historical contract and is not borrowed for native source execution.

The initial stream comes from the owning session/simulation: an explicit replay seed, or an entropy-generated seed at a fresh match birth when a source program needs Random. The actual origin, current seed and draw count enter the first committed checkpoint. New round/bout construction carries the previously committed stream; a fresh match birth starts anew. A new simulator restoring a complete checkpoint uses its current stream instead of its constructor seed. A failed Step cannot mutate the input snapshot or a cursor held by another Step. Direct expression execution without its required shared provider throws instead of inventing a value.

Arithmetic is the pinned public `Random`/`Rand(0,999)`, including the initially signed and zero seeds. The range mapping uses integer division, not `%1000`. Only evaluated operands draw: grouped trigger conjunction/disjunction short circuits; eager `ifelse` and selective `cond` keep their existing distinct evaluation rules. Ordered writes, unaffected incoming slots, hit-pause eligibility and same-tick object activation reuse remain in the ordinary source executor.

Checkpoints add an optional stream field and an orthogonal format flag. Origin/position/draw count are checked for consistency without iterating through the entire history. Missing, inconsistent or stripped RNG envelopes are rejected. Configurations without source Random keep the historical checkpoint shape. Legacy snapshots of the former frame-hash Random behavior cannot be silently interpreted as a native random stream.

Two compiler issues encountered by a true original ZIP were fixed generically: `v=`/`fv=` write targets now enter the same mutable-slot analysis as direct assignment spelling, and proven object integer slots belong to the instance's shared bank across its reachable source states. Native helper birth zero is distinct from inheriting the actual bank on ChangeState; no guessed incoming root value is supplied. Random-valued object writers retain bounded runtime expressions, never a sampled compile-time constant. Redirected, accumulating and unproved slot envelopes remain gated.

## Evidence at this checkpoint

- Unmodified C4C1 reference rerun: **288** native dispatch checks, **7,476** grouped compiler/VM checks, **2,048** actual public CMD transitions. These are reference-method fixtures, not a reference-engine match.
- New pinned Go execution exports **24,576** actual RNG observations across six initial seeds. The C# stream matches every value and internal seed.
- A real original DEF/CNS/AIR/SFF ZIP passes the unified CLI without editing its generated sidecar. Actual MatchSession tests cover either seat/both seats and both spatial orientations: **6/6**, reference-matched root/helper consumption, **234** complete checkpoint replay frames in newly constructed simulations. Source-clocked births execute their admitted time-zero body after older objects; newborn CMD sampling is still separate.
- New core tests **12/12** cover controller order, unaffected incoming values, grouped short circuit, eager/selective conditionals, hit pause, source objects, signed/zero origins, round carry/restart and checkpoint rejection. Full local Windows BattleCore: **5213 passed / 5313**, **100** unchanged historical failures. Names, complete normalized exception messages and project frames match the C4B same-host baseline individually.
- Local Windows Python: **443 passed / 490**, **47** identical historical skips, **0** failures. The historical URI assertion remains Linux-specific; these are not Linux results. New source ZIP tests **2/2**. Eight archived exact ZIP product sets remain byte-identical against the same-host C4B compiler using identical archived inputs.
- No new Windows/Vulkan game or real-character Godot acceptance is claimed. The updated cloud workflow runs the pinned RNG export, the actual ZIP/runtime replay and the unchanged Godot regressions. A cloud run must finish before being counted as accepted.

Raw logs, reference observations, original generated ZIPs, per-failure comparisons and receipts remain under the isolated worktree's `build/validation/`. Only original test generators, general code and metadata documentation are committed.

## Fresh real-source inventory

`source_progress.py` recompiles the whole selected authorized archive with each compiler. It emits metadata only; comparison rejects different archive, selected DEF, policy or source-domain hashes. This comparison uses C4C1 `9812866` and the current compiler, not old prose counts.

Archive SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`; policy `5e87a5dfa07a92119ecf7cff6a8574dce6fe4806ebc9a72b0fa25ef89d091216`; DEF default ACT. The recreated canonical source-domain bytes hash to `4601275c059750abd64a52335fa9f4bbd2086017be4d8c3e9bda75320afaa4f6`. This differs from the historical C4B domain-file hash; both current comparison runs use the identical recreated bytes. This is not claimed as a recheck of that unavailable historical domain file's byte identity.

| Measure | Real source, baseline → current |
|---|---:|
| Nonnegative source heads / distinct IDs | 260 / 258 → unchanged |
| Header-parsed distinct states | 258 → 258 |
| Unique states with all controller conditions parsed, excluding duplicate owners | 254 → 254 |
| Local state programs / local native winner controllers | 1 / 4 → 1 / 4 |
| Complete generated state-body programs, without entry/resource closure | 1 → 1 |
| Dependency-closed states | 0 → 0 |
| Complete object graphs | 0/23 → 0/23 |
| Final real characters linked / actually run | 0 / 0 → 0 / 0 |
| Current normalized diagnostic root groups | 76 → 76 |
| Removed real-source diagnostic groups / newly closed states | 0 / 0 |

The two additional source heads are duplicate IDs 190 and 191, not two new states. Fifteen condition-parse issue sites belong to global states or two object owners. Header inventory is not successful expression/controller conversion. The one generated body program is still the old object-local 187 product; the four native controller fragments are not four generated states. The new original RNG configuration is deliberately not credited to these real-source rows.

The 76 current diagnostic groups are classified as parser 7, expression/controller semantics 25, runtime 3, global/cross-object 31, entry/transition 7, resource 3. No group is first reported in the attack/interaction or reference-only buckets. **Zero in such a bucket does not mean support or sufficient reference evidence**: these are current first-failure diagnostics, and earlier blockers prevent examination of many downstream controllers. The full source inventory still contains attacks, borrowed states, throw interactions and unsupported effects. Group IDs and potential affected object graphs give a reproducible triage order, not a promise that one fix closes a group or graph.

The immediate shared dependencies remain native root state entry/ownership and bank lifetime; native effective CMD/inputWait/pause clocks; ordered global and selected-state execution with all pre-transition effects; native successor/resource closure. The shared RNG is a prerequisite, not a replacement for those obligations. Continue along these dependencies toward a full character rather than adding isolated winner-controller samples.
