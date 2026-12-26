# R19E13: isolated Helper header defaults and literal sprite priority

Baseline: `f5c4f5467ccb4860d06d2d5da574d4261722e921` (E12). That exact push's independent historical, candidate, and acceptance CI jobs all passed before production edits. E13 is a strictly opt-in extension to the existing isolated repeat-local-store domain; no native character is declared complete.

## Source evidence and scope

Pinned Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`:
- `src/bytecode.go` blob `f8e6981c11a59f191220192473ba185c3e5bb9f1`, lines 16921–16947: newly compiled state defaults S/I/N; explicit U preserves the corresponding axis rather than selecting its default. Lines 5421–5423 and 5438–5444 apply authored priority, animation and control.
- `src/compiler.go` blob `d83faf938e32869c1da03ee37be7405e14140a58`, lines 6947–7010, 7052–7055, 7068–7074: optional axes and only authored priority/animation/control controllers.
- `src/char.go` blob `82c17cfd35a9a404979b97f0aa708b10a441e837`, lines 3810–3835, 7168–7265, 6981–7007: fresh/reset Helper and initial state change with ctrl=1. Omitted ctrl is **not** a proof of ctrl=0. This inputless body scope has no ctrl consumer; explicit ctrl remains blocked.

The authorized Terry98 inventory (archive SHA-256 in the matrix receipt) contains executable state 9900 with explicit S/N, omitted moveType, literal priority -7, animation 9999. Its AIR has one positive-duration visible frame and no authored loop point/hitboxes. Other controllers, including dynamic reads and random endpoints, remain unresolved; this state is not a translated or runtime-verified character. The source archive is not included.

## Implementation

`repeatOwnedLocalHeaderDefaults:true` requires the entire E12 marker chain. A raw isolated body may omit any or all of type/movetype/physics, but authored axes must be S/I/N. An authored animation is mandatory; optional literal sprite priority must be in the existing compiler range [-8,8]. Duplicate, unknown, motion, control, explicit U and dynamic layer entries fail closed. No admission change for legacy markers. The generated wire retains null for omitted axes and explicit strings for authored axes, with the existing resolved program S/I/N; the independent C# scope requires exactly one raw machine entry with only the admitted axes. No scheduler, evaluator, snapshot schema or renderer modifications. Priority is carried by the visual binding, not a core object-state field. The existing shell chooses owner-specific `sourceObject_<animation>` binding and uses its clip layer; the regression loads the actual compiler binding through SpriteBinding.Parse and checks runtime VisualPoses. This is not a bespoke Windows/Godot rendering run.

## Verification

- Reconstructed exact E12 production baseline: 276 non-UID production blobs matched, exactly five production files edited.
- Red before implementation: Python explicit marker rejected by existing source domain; independent C# marker rejected as unsupported. Both turned green. Python tests cover sixteen axis/layer combinations, omitted layer, dependencies, old scope, explicit U, duplicates, nonstationary axes, unknown and ctrl, missing anim, dynamic and out-of-range priority.
- C# tests cover genuine compiled source, both owner seats, ordered late root writes and next-tick observers, actual binding layer and pose, rejected inherited/missing raw header and invalid marker dependencies, serialized checkpoint replay. E12 source corpus executed on exact pre-change and post-change runtime: 111 individual checkpoint hash rows byte-identical; SHA-256 of newline-joined rows `bb37697bc0f03a3963f846647ea074340afb45c79adeab95595e5529471ab172`, locked in the final test.
- Focused local C# suite 288 passed, zero failures/skips; Python 58 passed, zero failures/skips. Only pre-existing nullable warning. Full independent CI is a separate gate after push.
- Authorized five archive matrix exact hashes, 41/45/43/61/41 members verified; standard 5/5, ordered 5/5, neutral 4/4. All 14 case records, totals and commonGapLayers byte-equivalent as parsed JSON to exact E12 receipts. Compiler fingerprint `2f50dff215d1c7d89ebdf668f707184b3459a2585f3507d7ad83606ce90e260e`. No whole linked/runtime-verified/release cases. Receipts are in `docs/r19-e13-five-case`.

## Next boundary

Positive-duration AIR with no explicit LoopStart still loops natively: pinned `src/anim.go` blob `5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6`, lines 915–958 reset the current element at animation end to loopstart. Object lifetime must be independent of animation; do not pad duration, or confuse the held negative-duration case with implicit looping. E14 requires its own test-first proof of persistent state clock, default loop and explicit retirement (or deliberately bounded nonretirement), including pause and checkpoint behavior. Dynamic parent/enemy reads, dynamic VarRandom endpoints, real ctrl, arbitrary state transitions and all whole-character closure remain blocked.
