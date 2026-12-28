# Q91 · Integration of Q90 and Q86

Frozen parents:
- Q90 `2e6c59e558bbf4382eb4b8c875f9e57a5fd7b97a` (Rugal authored opening, crouch and contacts)
- Q86 `90fae9c448bf682f0e10f498c1f9c3a4fd8fafea` (authored air contact and bidirectional KO)
- common ancestor Q80 `e9fe3045cc8b1d27b93cd8afb4fed6968a995faa`

Three overlapping modified files, one textual conflict in the shared root schema. Both Q86 MixedPeerVictory/MixedAirContact and all earlier Rugal schema selections including Q90 survive. Both host families remain mutually exclusive; no mixed ownership precedence or relaxed admission. BattleState/FighterState merged without choosing one whole side. Native comparisons in the original Q86 report remain historical evidence, not repeated native execution in Q91.

The two additional authorized Q86 private products were regenerated from the exact original archive and pinned public engine source. Exact approved hashes match; no private document or binary was uploaded.

## Focused combined-tree tests

The explicitly named --core-only path in Q86 ContactCheck/ReverseCheck is analogous to the Q85 integration mode: skips only the external native-log comparer, preserves all source Step, snapshot, route, input refusal, payment, timing and event assertions and adds the exact per-case frame count. Default native-log invocation remains strict.

- Q86 AirContactSession: 16,612 steps/restores, 177 rejects, gaps 70/75 actual contact, 76 clear air attack.
- Q86 PeerVictorySession same air paths: 16,612 steps/restores, 179 rejects (same cases repeated on the second admission mode, not additional distinct routes).
- Q86 reverse KO: 11,588 steps/restores, 73 rejects, two full-health rounds for both seats, 100 hits each match. Total distinct Q86 route frames remain 28,200; total Core rerun frames across both admissions 44,812.
- Q91 cross-host isolation: 32 accepted roundtrip/steps, 80 wrong-host/schema/hybrid refusals covering ordinary/special Q90 and both Q86 admission modes.
- Q85 isolation: 8 legal roundtrips/steps, 16 rejections.
- Q80 original four route suite: 22,656 steps/restores, 223 rejects, original per-route frame counts and payment/event counts maintained.

```sh
dotnet run -c Release --project tools/Q86/ContactCheck -- "$PRIVATE_OUT" --core-only
dotnet run -c Release --project tools/Q86/ContactCheck -- "$PRIVATE_OUT" --core-only --peer-victory
dotnet run -c Release --project tools/Q86/ReverseCheck -- "$PRIVATE_OUT" --core-only
```

Q91/IsolationCheck accepts the Q86 product directory and the 10 private Q90 product paths in their original order. No stage, name, visibility, main, whole package count or previously unproved source scope is changed. Native full/noextra, actual rendered/audio experience, O2 history and full Core suite were not rerun here.

Additional merged-tree regression: Q90 3,296 actual host steps/restores (including 432 crouch, 1,040 configured opening), 32 contacts/payments and 112 rejects; Q74 7,728/5,232 steps/restores and 214/301 rejects; Q69 5,248/4,428 and 30/27 rejects; Q65 canonical and legacy each 5,520 and 18 rejects; Q66 4,192/72, Q63 5,880/64 hits/80 rejects, Q8 82/82 Python. All succeeded. Existing CS8602 is retained. Whole package final links 0/5.
