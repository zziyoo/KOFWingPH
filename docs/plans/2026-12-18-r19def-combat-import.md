# R19-D/E/F combat import execution record

Spec: user's current R19-D/E/F request. Existing branch `codex/r19-c-real-action`, baseline `236a74e`; main `ee001ba`. Keep PR #2 draft. No full export, production roster/player changes, performance work, or cleanup of unrelated files.

Architecture: one lossless source IR frontend; selected actions lower into native MoveDefinition geometry/damage and a bounded optional controller program. Real combat conditions execute against immutable per-actor state inside the existing BattleSimulation. Native collision, hitstop, guard, damage, power and input remain authoritative. Unsupported source semantics prevent complete status.

Tasks and interfaces:

1. IR → selected action: preserve source order/duplicates/AST and retain R19-C output. RED: new IR serialization/selection test; GREEN: importer tests.
2. Optional source program → BattleCore: bounded integer expressions, variables, controller ordering, pause/persistent semantics and native hitbox gating. RED: runtime behavior tests; GREEN: focused core tests. Dynamic float expressions remain unsupported unless exact translation is proved.
3. Real ordinary attack and a differently structured owned source → formal generated config: derive AIR boxes, damage, stun, terminal and preinput, with explicit environment/public mechanics adaptations. RED: source lowering tests; GREEN: formal loader and both-seat hit/guard/whiff tests. Actual source parameters must never be copied from an existing authored move.
4. Native Vulkan and cumulative verification → R19-D commit/push: actual inputs, animation, settlement, facing, pause and ending; rerun all core/Python tests. Count attack/non-attack/source bodies/terminal adapters/partial and unresolved diagnostic groups separately.
5. R19-E follows only a complete attack loop: movement/air/dynamic/cancel dependency closures, each guarded by behavioral tests. R19-F follows only complete D/E; otherwise record concrete unresolved semantics. Separate stage commits.

Shared interface preflight: Task 1 owns inert AST/source order; Task 2 accepts only validated lowered AST, never raw scripts; Task 3 must reject AST outside Task 2's execution subset. Source profile declarations may constrain an isolated environment but cannot claim global/whole-character support. Runtime conditions cannot be replaced by sampled outcomes. Native terminal adaptation must be counted separately from a compiled source body.

Progress:
- Baseline remote verified; reused existing worktree and ~7.8 GiB free disk.
- R19-A/B/C records and current importer/native combat paths read.
- Unified IR frontend consumed by both old non-attack lowering and new attack lowering; R19-C regression 36/36 initially green.
- R19-D source program and three generated attacks pass formal loader and 36 core hit/guard/whiff × seats × orientations cases. Optional controller program reuses native collision/settlement, live contact conditions, bounded variables and native phase ending.
- Vulkan first complete run 18/18; initial cumulative core 4310/4310, Python 209/209. Subsequent counter-state/snapshot boundary fixes require final cumulative/native reruns before stage acceptance.
- Real State200 scope declares fresh human neutral environment, readonly source mode/variance values and external helper constants; these are explicit assumptions, not compiled globals/helpers. Source sound gate caught missing 10,10 and 0,0; original SND samples exported to a hash-named isolated resource namespace and imported, no fallback voice.
- State snapshot version 30 introduced for new immutable controller/variable state; version29 rejects populated source state and native simulation promotes when source state appears. Old runtime has no controller execution allocation when no optional programs exist.
- R19-E/F not yet accepted. Movement, air and CMD/cancel dependency closures remain separate gates; positive persistence >1, dynamic float reads/arithmetic and paused sound-event replay deliberately unsupported.
- D implementation ec580d4 and reviewed correction 4f9b765 complete. Six Important review findings plus arithmetic-range follow-up fixed with failing regressions; final core 4317/4317, Python 214/214, Vulkan attacks18 + retainedC4 + R18FG32 =54/54, original Stage32 audit13/13.
- Single-payload/no-rearm admission gate and boolean-only reversal flag prevent unsupported contact epochs or reversal ages silently becoming complete. These import-only gates leave all three verified fighter/binding outputs unchanged after a fresh source regeneration comparison.
- Independent review Minor retained: generator itself trusts baseline sound identities; source SND-byte gate validates all referenced sounds before native acceptance. Standalone generation remains pending resource acceptance.
- E/F actual refusal probes recorded for100/600/205/300/1000, no source body claimed compiled for those. See docs/R19E_F_REMAINING.md. No extra full package, production install, main merge or cleanup.
