# Q43 — actual original normal attack collision boundary

Parent Q42 remains frozen. This is an opt-in hidden Krizalid source-product
extension, not a finished HitDef conversion. No public character, asset, original
CNS/AIR, private product, or native recording is included. Five-package final
closure remains 0/5; main is not changed.

## Native source basis

Pinned Ikemen revision 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0:
`char.go` actionRun commits current animation before collision detection;
`getClsnUnscaled` and `clsnCheckSingle` select the actual final displayed frame
and world boxes; `tick()` advances the animation after collision detection.
`system.go` (SHA256 cf7331b9aacde0bed8c939b2be61b70c251a6e5cbab7bd8efc7fa20451198fc1,
blob 3d1adce48d8ad64babb590fe865af41966612029) clsnOverlap mirrors horizontal
boxes around the facing origin and delegates to common.go RectIntersectAABB,
including touching edges. Unit scale, zero draw offset, untransformed AIR,
stationary controlled roots, one active attack, own state 200 and idle state
0 are checked. Positions are native binary32. The minimum gap 72 is a
conservative selected host scope, not a universal native rule.
No raw rectangles are published. Private product SHA256
fad3cf0cb13e4ea64e1395bd917acb9924c75b95a0c299425762d175e78d413c.

## Verification

`tools/Q40/product.py --contact200 --archives <private-originals> --engine <pinned-engine> --out <private-json>`
requires additional digest-pinned src/system.go. Run
`dotnet run --project tools/Q43/ActualContactCheck -c Release -- <private-json>`.
48 combinations of 6 separations, both seats, 4 seeds: 24 actual source
collision boundaries, 24 full whiffs; 480 successful real BattleSimulation
steps and 504 deterministic checkpoint/retry matches; 6 rejected domain or
tampered/foreign checkpoint/product cases. At the touching-edge sample,
collision succeeds, while the next integer separation whiffs. Before
activation no collision is emitted. The original Q42 product regenerates
byte-for-byte. Contact geometry uses explicit Q43/C/ActualContactGeometry
checkpoint discriminator; old Q41 and Q42 domains remain separate.

At overlap, typed SourceActualContactBoundaryException carries frame,
owner, receiver, source HitDef site and payload digest, AIR elements, box
indices and overlap. This is an intentional **pre-settlement rejection**:
no state, life, power, event or accepted AttackContact leaves the aborted
step. The same prior checkpoint replays the same boundary. A source HitDef
eligibility/priority/contact result, defender state initialization, pause,
payment, movecontact, spark, sound and aftermath are not asserted. No
native binary was executed in this cloud session. The next stage must bind
native HitResult defaults, legacy clock and actual 5000/5001 reaction before
claiming a committed contact. The existing ordinary whiff path remains
unchanged.
