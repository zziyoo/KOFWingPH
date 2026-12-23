# R19C: proof-bounded equivalent AIR duplicate selection

Baseline: `79cbe79102b1a3c292787ceaa570eec57cdbac08`. This is an importer-only step; it extends no battle logic, formal character data or resource rights.

## Reference and boundary

The pinned public Ikemen GO source `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`, `src/anim.go:1312–1336` (`AnimCompiler.compileAction`), stores the first compiled duplicate and warns on later ones. The function also has recursive handling for empty actions, and the full engine has additional AIR syntax. The existing collector preserved all duplicates and then rejected them as ambiguous; the resource decoder also retained a duplicate diagnostic.

This step deliberately implements a narrower proof. All occurrences must have complete, nonempty, supported and equivalent authored logic rows, including collision declarations, frame times, flips and LoopStart, modulo comments/case/spacing. Matching projected frame lists alone is insufficient. Unknown directives, Copy Action, interpolation, malformed collision declarations, differing frames or collisions, unsupported blending and ambiguous timing remain rejected. The chosen definition is the first physical block. Suppressed rows are blanked only in an internal view, preserving source line positions. Raw emitted IR and original archive AIR SHA-256 retain every original block.

The unified registry and raw-archive resource decoder must agree on the exact source selection receipt. Resource decoding rederives the receipt from the original AIR bytes; a mismatch fails. No resource missing from the source is substituted. The legacy standalone visual path is unchanged unless a proved receipt is supplied; the dependency-closed entry path cannot export if any other existing gap remains.

## Actual cloud verification

Original repository fixtures only, without the private Terry archive. The pre-change synthetic ZIP with duplicate used animation 1810 and 2201 was rejected with eight gaps, including a duplicated object AIR action. With the candidate, the same source-only variation generated the same fighter, binding, sprite/action manifests, atlas page hashes, and closed object component (including real source-object plan) as the single-definition control, with no source/resource diagnostics. The raw IR retains both duplicate actions and original duplicate diagnostics. The three other targeted cases reject conflicting collision rows, malformed/unsupported/empty duplicates, and mismatched receipt.

Same-host exact prior Git blobs and candidate comparison:
- Six existing importer suites: 56 passed, two identical private archive skips on both; candidate adds four targeted tests (60 passed, two skips).
- F23 component closure, F25 creator metadata, F32 terminal AIR, F34 Explod and recent entry-animation: 19/19 on both.
- Combined: baseline 75 passed / 2 private skips; candidate 79 passed / the same 2 skips, no failures.
- Commands: `python -B -m unittest -v tests.test_air tests.test_source_ir tests.test_whole_registry tests.test_def_state_precedence tests.test_action_profile tests.test_action_combat` (+ `tests.test_air_equivalent_first_definition` on the candidate); from `tools/MugenImporter`, `PYTHONPATH=tests:. python -B -m unittest -v test_r19f23_component_closure test_r19f25_creator_metadata test_r19f32_terminal_winner_air test_r19f34_explods test_r19c_entry_animation`.

The older E receipt identifies two historical duplicate action IDs with equal projected frame signatures; those private bodies have not been reread and are **not** claimed equivalent by this code. SFF duplicate-key semantics, actual missing sprites, more general AIR inheritance/interpolation/blending, opening/object dependencies and end-to-end Windows/Vulkan verification remain separate. Synthetic component closure does not imply any new real-character closure. Linux CI full gate must complete on the actual published revision; the same-host importer subset is not its replacement.
