# C4C2 D3: creator-owned screen effects at ordinary round entry

Base: `e44ba4f1309d7c9d4acaab4df074f26e473f7361`. This is a bounded shared runtime change, **not a successful Terry conversion**.

## What can now execute

The whole-character importer can lower a left-screen, foreground `Explod` in the native 5900 opening prefix. Its predicate can read the executing root's actual round number, rounds existed, Time (zero on this entry), and current owned Explod count. It does not read the opponent's count. Opening effects interleave with existing range writes, animation changes and life instructions in source order. A second controller at the same insertion position observes the first creation in the same transaction. Paired owners can use the same source ID without suppressing each other. No extra random draw, per-character branch or renderer-derived count was introduced.

The scope reuses C3B1 count and C3B2 screen projection; it does not add generic world-space opening effects, arbitrary redirects, dynamic palettes, or a new camera. Uncertified operands, resources, predicates, persistence, coordinate models and oversized programs are refused. The ordinary action namespace must not alias the native entry state if this feature is enabled. Checkpoints with a nonexistent native creator site, mismatched operands/projection, or non-opening creation frame are rejected. This is a structure/provenance check, not a claim that all possible forged histories can be detected.

Two independent review failures were reproduced before repair: the whole-character dependency graph emitted a placeholder owner instead of the actual opening state, and an unsupported dynamic or multiple-argument NumExplod selector aborted the import. The lowering call now carries the declaring state number. Both edges target the same AIR with separate source sites. Unsupported selectors now return a localized blocking diagnostic and suppress the final runtime configuration without preventing other states from being checked.

## Evidence and limits

- Two ordered creators, both seat orders, first/later rounds after a draw, same-ID independent owners, no RNG draws, real expiration and checkpoint round trips on five consecutive steps per seat order are exercised through BattleCore/MatchSession. The fixture is original; it is not Terry. Forged sidecars and changed snapshot birth coordinates are negative tests.
- On Windows, the cumulative BattleCore suite passed **5,288 of 5,388** (D2: 5,278/5,378). All 100 existing failure IDs, messages and call stacks were equal to the D2 run. Ten new test cases passed. Godot SDK Debug build succeeded with zero errors and the single baseline nullable warning. No new Vulkan or in-game visual acceptance is claimed.
- Full Windows importer regression (D2 capture runner): **468/516 passed**, 47 identical skips, one unchanged GBK failure (identical traceback); its UTF-8 control was 2/2. Final native entry/life focus with the reviewed importer: 27/27; opening importer focus: 3/3. [Machine-readable receipt](r19f59c4c2d3/validation-summary.json).
- The eight archived original fixture ZIP hashes and all eight generated file hashes per case matched the D2 receipt. Public reference microchecks were rerun from pinned Ikemen `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`: 14/14 owner count/removal assertions; 36/36 screen pose and three emission-order assertions. These are native function checks, not GPU or whole-match tests.
- The local probe computes and reports ZIP/DEF hashes in memory; the separate same-source audit compares them, together with policy and domain fingerprints, against the D2 baseline. The native opening's foreground effect (source ordinal 1, line 3986) still fails the common `ownpal` proof because the full corpus contains dynamic PalFX at line 746. Removing or cropping that source to pass is not allowed.
- Re-running the whole-character audit with the same ZIP, DEF, policy and source-domain fingerprints produced **no change in any counter or diagnostic group**. 260 nonnegative state heads / 258 distinct; 255 condition-parsed; **one** local state program, four local native controllers, **zero** dependency-closed states, **0/23** closed object graphs, **zero** finally linked or runtime-verified real characters; 73 independent diagnostic groups and five parse issue sites. The latter are not repaired by D3.

## Reproduce

1. `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release --filter FullyQualifiedName~R19F59EntryEffectTests`; drop the filter for the full suite. Retain the original Windows encoding when comparing against the D2 Python baseline.
2. `python -B -m unittest discover -s tools/MugenImporter/tests -p test_r19f59_native_entry_effect.py -v`; for the full comparison use the D2 entry point: `python -B tools/R19F/capture_python_tests.py --root . --out build/validation/d3-effect/final-cumulative-python.json`. It sets the importer search path before discovery.
3. `python -B tools/R19F/native_entry_effect_probe.py --archive <local-zip> --def-file <def>` exposes only sanitized row and provenance metadata. `tools/R19F/source_progress.py` still checks all four fingerprints against `docs/r19f59c4c2d2/source-progress.json` before comparing the whole character.
4. With the authorized pinned public sources, run `reference_owned_effect_count.py` and `reference_screen_explods.py` in `tools/R19F`, providing their `--source` and `--go` arguments. No private original files or generated art accompany this change.

Next: prove the actual dynamic palette behavior or leave it blocked; independent root-entry variable and downstream 190 dependencies remain. Do not promote the opening, the character or the formal package on the basis of this stage.
