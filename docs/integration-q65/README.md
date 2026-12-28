# Q65 — Owner-authored common motion body execution

Baseline: Q64 `ca4759a82e7e7f09a93945b9e67975d5547730b3`. This is an isolated, fail-closed proof for the three exact privately regenerated Q64 products. It does not certify a playable role or call BattleSimulation. No assets or generated private products are included.

The common evaluator reads source AST fields in their original controller order (triggerall, then alternative trigger groups, eager boolean expression evaluation). The host supplies an already proven human/root-only, alive, round-2 standing/walking direction and a fixed facing. It selects state 0/20 before running the body, applies source header velocity resets at transition, preserves animation until ChangeAnim runs, advances finite AIR loop clocks and binary32 local motion and standing friction. Initial Terry idle selection is explicit; the source's own choice is evaluated when returning from walking. Source AfterImage and NotHitBy are typed one-tick request receipts only; no actual visual or collision effect is asserted. AI, negative states, hitpause, death, helpers, global turning, collision, rendering and full native engine comparison are outside this proof. Exact product digest admission prevents silently substituting a foreign owner.

## Verification

- Three Q64 originals generated with the exact Q64 hashes; 3 regenerated, 3 wrong-owner rejected.
- All three owned motion bodies execute across both facings, Terry mode slots and Rugal immunity slots, with independent expected float32 position/velocity, animation IDs/timing, time reset and source request counts. 24 scenarios, 5,520 ticks, 5,520 JSON restore/step comparisons, 92 one-tick requests, 18 malformed input/product/frame rejects.
- Red: the entry-point test hit the intentionally unimplemented method and failed. Green: tested actual evaluator, including direct direction reversal without leaving walking and AIR loop boundaries.
- Q63 mixed original session regression: exact private products regenerated, 16 sessions, 5,880 steps/restores, 64 contacts, 64 returns, 432 walking ticks, 80 rejects. Core builds in Release with the existing CS8602 warning. No claim of whole-suite, native or Godot validation.
- Actual five original whole-role packages remain **0/5**, dependency closure and final link unchanged. All original role visibility remains unchanged.

```sh
python3 tools/Q64/owned_motion.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT"
python3 tools/Q64/test_owned_motion.py --archives "$ARCHIVES" --engine "$IKEMEN"
dotnet run --project tools/Q65/OwnedMotionCheck -c Release -- "$PRIVATE_OUT"
```

Next: reuse the owned-body product from an owner-bound actual global root scheduler, starting with a third original role, proving source global order and no-contact input/effect/clock boundaries instead of equating body-level success with role closure.
