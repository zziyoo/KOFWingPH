# R19-C native opening root identity guard

Base: `35f9fb33e7e0ee8997799c246e61dd1278a262ea`. This completes a bounded
runtime dependency, not the general cross-actor expression system or a real
character's whole opening.

Pinned source reference: Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`
`system.go` resetRound (around 2473), `char.go` fresh character flags, P2
candidate filtering and Enemy selector (around 4026, 14985, 5443),
`bytecode.go` distinct P2Name and identity comparison (3076–3093).
The selected actual native first root host has exactly two live roots, no
early object creation, no prior objects, no outgoing round or pause. Its
native positive entry requires a fresh frame and authoritative team-side age.
P2's eligible candidate therefore has exactly one corresponding opposing
root. The general P2 selector is **not** Enemy, and this implementation
does not admit that substitution in any ordinary guard, command, object,
team or later frame.

A native entry write optionally carries a complete typed identity condition.
Only an own, literal integer single-slot VarSet is admitted under this
condition. Existing native range stores, animation, LifeSet and effects
remain ordered; no optional field changes the old serialized identity when
absent. The complete guard operates on current owned integer slots, actual
entry Life, native state time zero, authoritative RoundsExisted, boolean
comparisons and immutable bound identity. It specifically denies arbitrary
object reads, mutable peer banks, input, arithmetic, floats, general P2,
or an unowned target. Both native root identity providers must be bound before
execution. Current local life comes from the already committed entry
LifeSet sequence, not the preceding battle tick. No new checkpoint fields.

## Actual verification

- Original fixture: actual source-generated native entry and root-neutral
  program with an existing zero/restore LifeSet sequence; add a controlled
  identity-conditioned write and a later read in its emitted sidecar.
- Prior code: two actual seat-order regression cases failed at
  "Unsupported field: identityCondition". Candidate: four tests passed,
  covering seat reversal, current restored life (initial health differs),
  same-pass local write followed by read, case folding, wrong peer,
  second-round guard, saved birth and post-entry checkpoints, and refusal
  for missing/non-native peer, unsupported selector/unguarded writer,
  wider range, unproved slot and ordinary root-global P2.
- Exact published baseline vs candidate, same cloud checkout and official
  pinned .NET SDK 8.0.419: **291/291 then 295/295**, zero failures/skips.
  Filter: R19F59, R19F50RootNeutral, R19CRootIdentity, SourceObjectPlan;
  candidate adds R19CNativeEntryIdentityTests. No prior assertions weakened.
- Source importer support for this particular native guard is a separate
  stage; no private source character, complete real-character link,
  Windows/Godot run, formal install, roster or setting change is claimed.
