# R19-F56B1: authored opening helper placement

Timed, control-locked, non-combat palette helpers now use the existing
independent Parent/P1 logic-space contract instead of requiring the special
case offset (0,0). For the already proved source/world scale, a literal X
is facing-relative to the creator at birth and source Y is world-down
(NewKOF Y is world-up). This logic-only position is neither clamped to the
stage nor snapped to ground. It is included in ordinary object
checkpoints, does not move the root, and does not create a hurtbox or
attack body. Unsupported relative bases, unproved coordinate scales,
invalid/inexact or overrange offsets, and unproved relative facing are
still rejected. The unchanged domain uses a nonmoving paired root during
the opening sample, not a late post-movement root estimate.

This matches the parent-relative positioning branch in the
[pinned Ikemen helper implementation](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7266-L7276).
The owned fixtures include mirrored out-of-stage X, 9,999 source units
below ground, same-seed snapshots while offstage, retirement, and the
transition to live clocks. Authored pre-intro RoundState=0,
team-side RoundsExisted, and the broader real opening body are separate
work: this phase does not run the real character.
