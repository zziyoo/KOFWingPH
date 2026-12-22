# C4C2: own-actor VarRangeSet (bounded source lane)

Behavior reviewed against experiment base `bbad557`; behavior commits `0ac9d85` and `b9304d9`. An executing root action or a supported independent helper state can now apply a typed range write in source-controller order. This is an operator and an isolated actor-bank capability, **not** a native whole-character entry scheduler.

## What executes

* The unified whole-source importer emits one instruction per source controller. Integer and float variables are separate. Omitted first/last means **0..59 for both banks**, inclusive; no truncation at fvar(39). Nonempty writes are limited to 0..59. Negative first or first greater than last is a complete no-op, not a clipped interval. Evaluate the scalar once for the controller, even for an empty interval. In this lane all three operands must be proven integer literals; fvalue must also be exactly representable (magnitude at most 2^24). Native fractional/sparse writes, arbitrary indices and redirects remain unimplemented and are rejected here. Numerical zero reads on **declared** slots are equivalent in this lane; this does not implement native sparse-map identity or infer zero for an unproved read.
* The existing dispatch, condition, pause, source order and own-variable bank implement both root and helper instructions. No global/parent bank was enlarged. A multi-state helper carries upper float slots across state changes only if an admitted sibling state in the same helper machine proves the writer. Other owners or the other seat cannot supply that proof. Explicit old-style padded keys are not silently converted or allowed to alias a range, either within one program or across the same fighter's moves. Old no-range programs and saves retain their spelling.
* An ordinary two-team MatchSession supplies the actual team-side age to the specific own-root range guard `RoundsExisted=0`. It is tested on **each eligible tick** in that state rather than only at birth. No host context means rejection; context mismatch rejects an in-progress saved range action. Checkpoint payload includes the optional age only on guarded actions; unchanged inputs/old no-range programs have no such marker. Use the active round's read-only source context for standalone replays. Native asymmetrical team/special actor ages, arbitrary helper age guards and actual pre-intro root initialization across modes are **not** certified.
* This capability does not change `Time`, positional inputs, hit windows, random streams, reset rules or fighter startup. Unsupported partial products in `localRangeControllers` are source-location diagnostics only; they are not returned to the playable roster.

## Fixed-source and actual runtime

Pinned public upstream: char.go `82c17cfd35a9a404979b97f0aa708b10a441e837`, bytecode.go `f8e6981c11a59f191220192473ba185c3e5bb9f1`, compiler_functions.go `59d2e42218b59e916875348ceba8140f5f42ae17`. The checked controller Run and native typed bank operations agree on the default bounds, the scope and no-op behavior. Native positive sparse intervals outside 59 and fractional float values are tested as reference behavior, **not** advertised as imported. The ordinary side's native age is indexed by playerNo parity, and the exceptional side -1 reads roundNo−1; these are not universally equivalent.

| Evidence | Result |
|---|---|
| Fixed source compiler/typed range writer | 32 programs / 3,968 observations |
| Fixed source Run, exact evaluation order, typed banks and team ages | 56 cases / 3,584 dual-bank observations / 18 actor contexts |
| Original complete source ZIP | 2 root moves + 3 object states; ordinary MatchSession 12/12 (6 seat/mirror combinations × 2 actual rounds) |
| Actual writes and checkpoint continuation | 80 root and 512 helper observations, 192 later-state upper-float observations, 672 frames resumed and compared byte for byte |
| Prior shared-stream/VarRandom original ZIPs | 6/6 + 234 resumed frames **each**; 24,576 base-RNG and 26,112 VarRandom draws checked |
| 8 unchanged original archives from the earlier acceptance set | 8/8 compiled output sets byte-identical |
| Cumulative cloud BattleCore | 5,231 passed / 5,331 total; all 100 existing failures matched base by name, message and normalized project stack |
| Cumulative cloud Python | 454 passed / 502 total; same 47 historical skips and one existing Linux URI assertion as base; all names, reasons and failure record unchanged |
| New Windows/Vulkan / playable original | Not run; none claimed |

Reproduce in a disposable output directory: `python tools/R19F/var_range_set_acceptance.py --out <unused-dir>`; `dotnet run --project tools/R19F/RangeSetReplay -c Release -- <unused-dir>/generated`. The two pinned Go probes are `tools/R19F/reference_native_range_writer.py` and `tools/R19F/reference_var_range_actor.py`, both taking `--source <pinned-Ikemen-src> --go <go>`. The Python and raw BattleCore suites include root/helper sources, no-op/unsupported intervals, nonrepresentable floats, order, failed alias fixtures, resume and missing/wrong round context.

## Same-source audit and next dependency

Source selections were unchanged from the [VarRandom audit](R19F59C4C2_NATIVE_RUNTIME.md), including the archive, DEF, default ACT, source-domain and policy bytes. With the new unified entry, two local operator products are identifiable independently of their unsupported container: root state start line 3977, source controller ordinals 2 and 3, lines 4000 and 4005, own integer and exact-integral float, respectively. Both overwrite 60 slots with zero under team-side `RoundsExisted=0`; neither claims the entry or runtime of that real source state. **Do not add these two rows to the four pre-existing winner fragments**, or count them as two runnable states.

No headline coverage count changed: 260 nonnegative state heads / 258 distinct; 255 uniquely condition-parsed; 1 local/complete state program, 4 winner-controller fragments; 0 dependency-closed states, 0/23 complete object graphs, 0 linked or runtime-verified real characters. All 73 diagnostic root groups and 5 condition parser sites remain. The metadata-only checker does not export original character sources or assets.

**Next:** establish native root round initialization and ordering: which actor banks survive round entry, integer/float persistence indices, the proven host reset/restore order, followed by real root 5900 execution with its remaining controllers, side effects and state transitions. Pinned system.go lines 2531–2574 and char.go persistence defaults are relevant. An action-level write certificate or a simulated ordinary move cannot substitute for this host. No change to main, installation, player settings, hidden roster, or performance work.
