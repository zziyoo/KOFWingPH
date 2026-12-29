# Q226-T: authored quiet crouch root bank and RNG handoff

**Bounded independent candidate, not whole character closure.** Parent is Q224 `d6389a1ec0d08a90e7b495f3e23b64b06174cd56`. This stage extends the original-source controlled crouch opening lane. It does not change the production roster, modern live battle, or main. The original character archive, source-derived JSON, native raw traces and binaries remain private.

## Source and boundaries

- The original root `-3` (15 controllers) and root `-2` (193 controllers) are authenticated by exact source-product digests. The metadata compiler reads name, author, life, power, attack and acceleration from the archived DEF and constants; it records their hashes. A separate native projector compares both independent Q198 raw runs, verifies per-route compressed trace digests, and extracts the previous committed bank, current `pre-3` root and latest chronological peer facts, observed seed, actual negative-controller events and draws, and observed `pre-1` output. The expected bank and seed are never arguments of the root evaluator.
- The evaluator runs ordered guards and writes with explicit uncertainty. Reached unknown operations cannot conceal assignments or randomness; conditional random draws are refused. Quiet cases admit source-owned `var`, `fvar`, assignments and original random guards. Logical config/helper/effect values elsewhere are not invented. Previous root bank, pre-3 global seed, chronological peer observation, quiet lane flags, helper presence, and round are external boundaries. This is not the complete negative scheduler or an independent implementation of all 208 source controllers.
- The selector consumes only derived integer values marked known. The original first 78 guards do not read unresolved slots 36/37. These two slots are explicitly exterior at the first positive attack-body boundary; extreme placeholders are tested separately and cannot affect the masked selector. All 40 float slots, 58 integer slots and the logical RNG are connected to the first positive body. Power is derived in all samples; life remains exterior when unresolved (all samples). Subsequent positive-body bank/seed are still explicitly supplied exterior facts. A selected fact cannot be requested before the corresponding actual root observation.
- Native first positive body input is compared against the computed initial bank and seed before stepping the existing joint host. The whole opening/exchange/receiver chain retains prior contacts, payments, restoration and guard-distance boundaries.

## Results (cloud, actual native observations)

| Evidence | Count |
|---|---:|
| Controlled crouch root observations and deterministic restore | 640 / 640 |
| Original logical RNG draws, exact before and after | 1,920 |
| Known integer slots, per sample | 58 / 60 |
| Known integer values, all samples | 37,120 / 38,400 |
| Known float values, all samples | 25,600 / 25,600 |
| Known power / life samples | 640 / 0 (of 640) |
| Integrated bank checks | 76,169 |
| Original prefix visits / actual choices / no selection | 49,872 / 32 / 608 |
| Paired physical input samples/restores | 11,744 |
| Shared opening ticks / pushes | 1,856 / 96 |
| First positive handoffs | 32 |
| Continuous exchange ticks/restores | 1,290 / 1,290 |
| Real contacts / once-only payments | 24 / 24 |
| Linked exchange comparisons / domain refusals | 42,163 / 240 |

Native root RNG and all known bits match observed pre-1 snapshots, not synthetic values. The native pre-1 versus first positive input boundary independently matched all 32 actual routes. No full native engine rerun, full suite, or cross-machine rollback is claimed. Previous native recordings are source observations used in differential replay, not new native capture; both original rounds are kept private. Existing CS8602 warning remains.

## Reproduction

Use private authorized products in a separate directory; do not publish them. `tools/Q226/native_bank_cases.py <native-root> <authorized-archive> <private-meta.json> <private-cases.json>` emits the projected metadata and comparison inputs. `tools/Q148/products.py` produces the exact root-2 product from the prior pinned opening/command body and authorized archive; use the unchanged Q224-owned runner arguments for all previous prefix/exchange products.

`dotnet run --project tools/Q226/BankCheck -- <detector> <command> <body> <physical> <physical-cases> <root> <prefix-cases> <root2> <metadata> <bank-cases>` runs the standalone mask and bank gate. `tools/Q226/ExchangeCheck` receives Q224's exact 32 arguments plus three additional files, in order: `<root2> <metadata> <bank-cases>`.

The recovered private projection digest is `c9b0781f2cd71a8ff0a09153f06d53ef17c18014a248d0dd4d0e9c19c5399ac5`, metadata `fdeb4806ed60adf7f6cb35fe31468cf137efd77a9ac0c02128dfe6006bb55b45`, root-2 product `e90ccaa2e1e3672a757b90efddb78544a00834da477cddacecd723abf0f3f83e`. Full raw proof is the same Q198 archive with SHA-256 `3ca989264b8221634c18ef3232301fc5b7c3b2e83e9d67b2c5b900c4f135b43c`. The recovered metadata/projection have distinct serialization/provenance from the uncommitted earlier local draft; this candidate is freshly validated against the exact same pair of native raw sources.

## Failure controls

Skipping source negative site 141 in a temporary copy caused the first actual `0-x-near` frame 347 seat 0 RNG comparison to fail (expected 2032536630, mutant 1514616303). The exact unmodified evaluator was restored before the final runs. Standalone bank and selector gates also passed 71,689 bank comparisons, 39,146 prefix comparisons, three explicit invalid-mask refusals and unchanged selection when the two masked unknown placeholder values were replaced with integer extremes. These are separate from the actual integrated counts above.

Historical Q224 was independently rerun with the compatible optional mask left absent: 42,986 prefix comparisons and 42,003 exchange comparisons, 240 refusals. Opening (207,272), approach (20,183), receiver (19,192), 1,290 exchange ticks/restores and 24 actual contacts/payments remain identical. Standalone, integrated and historical commands all exited zero after the mutation was removed.
