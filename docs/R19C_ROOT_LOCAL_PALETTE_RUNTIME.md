# R19-C bounded static root local PalFX runtime

Base: 9189583c8189140af3944ce61d831f8596e81abc.

Fixed native reference 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0:
image.go PalFX.refresh, tickTimers, and getFinalPalFx; bytecode.go PalFX.Run
clears then sets the current definition; char.go actionFinish advances local
ownpal only if ordinary/system pause allows, independently of hitPause.
D's source anchor/model ownership evidence is not a whole original engine run.

This first **actual BattleSimulation** runtime subset provides a root-owned
static add/mul/time effect in the ordinary isolated source global writer
scope. Literal time is -1 (indefinite) or 0..3600; add lanes -255..255 and
mul lanes 0..256. Arbitrary negative duration spellings, larger multipliers,
hue, color, invert, sine, interpolation, global, object/Explod alias and
remap are not admitted. A source site is a complete replacement, not
incremental composition, and is ordered with the existing own -2 writes.
The last eligible site in the frame wins; current local root values and
bound immutable identity may appear in the checked guard, not dynamic P2,
unproved roots or object inputs.

A committed optional local sample has a remaining count and exact integer
add/mul lanes. Null is disabled; remaining zero still denotes the last
visible frame because refresh occurs before timer decrement. A paused copy
does not reapply the definition or advance its clock. Ordinary hitstop does
not stop the color clock; writer eligibility keeps its explicit ignoreHitPause
flag. Scripted/MAX and opponent SuperPause freeze it; a source actor with
movable own SuperPause or an unproved opening/neutral/winner host is rejected
rather than pretending the existing ordinary global phase has native timing.
A new round is a new sample. Existing plan fingerprints omit the optional
scope when absent; checkpoint format has a separate presence bit/offset,
with strict sample validation and a required bound root provider.

## Actual core verification
- Prior loader fails both newly introduced actual battle tests at the new
  rootPaletteControllers field. Five final runtime test methods pass:
  same-frame writer replacement, one-frame visible boundary, indefinite and
  explicit disable, local own and off-seat timing, hitstop vs ignoreHitPause,
  scripted and opponent SuperPause, true match reset, checkpoint restore,
  malformed/missing checkpoint data and unproved operand/ordering rejection.
- Exact published prior and candidate, same public cloud checkout and official
  pinned .NET 8.0.419: **317/317 to 322/322**, zero failures/skips.
  Original R19F59, R19F50RootNeutral, R19CRootIdentity, R19CNativeEntryIdentity,
  SourceObjectPlan, R19E0Checkpoint and SnapshotImmutability filters retained;
  candidate adds five root PalFX cases. No old test assertion changed.
- This phase is the authoritative color state/clock, not final source
  importer admission or a Godot rendered color result. The companion visual
  projection and source admission must be verified separately. Native opening
  -2 PalFX, other effect ownership and the wider pause domain remain blocked.
  No private character source, formal package, roster or player settings
  modified.
