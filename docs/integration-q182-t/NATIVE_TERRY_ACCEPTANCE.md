# Q182-T — Terry 原生蹲姿采集验收补充

This is a native observation gate, not a BattleCore host or a complete character import. It follows the collector-only commit `3e5ae6f7859957f7bc019c1adcbe8e5facfb70b1`. The earlier README's zero Terry samples describe that prior run, not this verified follow-up.

## Reproduction

The authorized Terry archive was matched by SHA-256:
`299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`.
A clean public Ikemen GO commit `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` was rebuilt with official Go 1.27.0, CGO and Debian trixie development libraries. The exact 98-file reference inventory compared equal to `a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb`; the raw Git blob for common.cmd was used rather than a line-ending-converted checkout. The Q182 collector and instrumentation were not modified. Native tests were run in two independently built engine copies, with headless audio and rendering disabled.

Run the existing commands in [README](README.md) using the exact authorized archive and pinned engine inventory, then run `check_rejection.py`. The collector genuinely loads both Terry actors; no state injection or variable override after birth.

| Gate | Result |
|---|---:|
| Mirror routes per run | 42/42 |
| Real steps per run | 24,696 |
| Observations per run | 1,198,202 |
| Native RNG calls per run | 147,604 |
| Exact normalized comparison | All 42 routes match |
| Coverage gaps | 0 |
| Mutated-input rejection | 4/4 |
| Hit / guarded contact per run | 12 / 12 |

Real Terry evidence confirms the owner-authored crouch transition, holding, turning back to the finite crouch animation, returning to neutral, four crouching attacks including paid contact and clean whiff, and low/trip reaction distinctions. Real contact exercised the previously unobserved State 440 HitDef site 3 **28 times per run** on both seats. The observed controller dispatch had the condition satisfied; all three ordered attr phases and the final attr were zero. Final damage was zero for this site. This is an observed execution, not permission to omit or silently replace the controller; future host logic must preserve the ordered reset and actual eligibility/settlement.

Four mutation controls independently rejected discontinuous random state, wrong HitDef identity/order, duplicate native observation sequence, and inconsistent draw count.

Normalized digest:
`86248d7f070ec07fbbb8553ba8755260e0e696ee776cdbde0aaa58ba4f15e25d`.

Private evidence receipt hashes:
- source: `ebf79d55eb5b9ec6541579dfca6e1d80de34841136b3c95f95de587bc15dfbfc`
- manifest: `7b76c0df851e26ed3148c8efd543e48abf90c4f82c601fdd971609fcd9e4cd19`
- matrix: `16868d53e55d3fe96c7a3267866e4a12d08273487014534be45a0333ea1bb3c9`
- receipt: `091915b5e5b26f7e51273bb4f7f64e61f499dfc64d616afdc8e361373832c2d9`.

The full source inventory, both raw trace sets, rejection log, original source archive and binaries remain outside the repository. No asset, raw trace, source script, runtime binary or production data is published by this receipt. No BattleCore run, native snapshot restore, graphics test, or complete character closure is claimed in this follow-up. Q178's separate owner-body component can now be tested directly against these real native rows next; complete character links remain 0/5. Main and official roster are unchanged.
