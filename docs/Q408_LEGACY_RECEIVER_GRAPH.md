# Q408: legacy CNS conditional receiver graph (partial)

This scope extends source compilation only. It neither registers a new playable role nor admits a new contact transaction.

- A legacy H StateDef may repeat the same ctrl value; a conflicting repetition remains refused.
- A legacy H StateTypeSet with exactly two type fields, first StateTypeSet and second a, is an inert controller, not an authored statetype assignment. Its condition and position are retained.
- An S,HP HitDef with a finite ifelse(p2statetype != A, literal, literal) destination may establish reachability of both H receiver bodies. Ownership must remain with the issuer. No Helper hit settlement is added here.

Pinned Ikemen source 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0: compiler.go parseSection retains the first duplicate in permissive CNS; compiler_functions.go stateTypeSet consumes statetype/value, movetype and physics; bytecode.go stateTypeSet.Run changes only emitted axes. Strict/nonmatching shapes remain refused.

Verification in the private original-package environment:
- Three Python synthetic tests and nine C# SourceActionBank tests pass.
- Independent additional character: 129 compiled states, 64 funded/direct input cases, 38 complete (12 hits, 26 whiffs), 26 explicit atomic refusal boundaries, 5,364 logic frames and 5,390 rollback/refusal checks. No registration or original assets in the repository.
- Previous five-role quick matrix: 96/96 complete, 48 hit and 48 whiff, 12,264 logic frames, 314 checkpoint checks; same totals as the prior gate. This is not the full 240-route matrix.
- Larger Python suite still reports existing platform-specific URI and EnvShake scope assertions and a missing sparse fixture; the EnvShake assertion reproduces on the unmodified parent.

Remaining work: foreign hold/repeated-hit transactions, Helper conditional receiver transfer, dynamic palette effects and actual client-level validation.
