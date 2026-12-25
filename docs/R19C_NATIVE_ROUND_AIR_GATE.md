# R19C: restore the native round full-AIR-table gate

The equivalent-AIR normalization commit `1f314ef6b2947881b8e14f5f366d76813e4071f8` caused a regression in the separate native round-entry contract: its normalization happened before the whole-table validator. The original accepted source-proof region was too broad. Native round selection has its own, stronger contract requiring an unambiguous full authored AIR declaration table, not just equivalence of ordinary resource consumers. It must continue to see the original table.

This correction excludes explicit `nativeRoundEntry` domains from equivalent-AIR normalization. It changes no test assertion, threshold, or unrelated resource rule. Ordinary proven equivalent AIR definitions and unreferenced SFF key receipts remain supported; duplicate native round AIR stays rejected even when its two bodies are equal.

Evidence:
- Full CI #39 was green before the equivalent-AIR change. CI #40 (`529e27a9`, which contains it) had a real candidate failure at same-host regression comparison, `changed Python failures`, not a timeout.
- Local expanded F59 regression reproduced one newly failing historical test, `test_r19f59_native_round_animation.NativeRootAnimation.test_no_unsafe_provider_or_unproved_expression`, subcase `duplicate`: a source intentionally carrying two identical selected opening animations wrongly generated a sidecar.
- After this correction, the exact original duplicate fixture reports the existing full-table gap (22 explicit gaps including downstream diagnostics) and produces no source-object plan.
- The unchanged full original `test_r19f59_native_round_animation` matrix: 2/2 test methods, all 15 positive/negative subcases passed. The existing ordinary equivalent AIR and SFF suites: 9/9 passed on the same cloud. No assertion was changed.
- Full corrected-tree CI remains the acceptance authority. No private archive or actual Windows test was accessed.
