# R19T-B: a finite root state's zero-front AttackDist

**Scope:** one actual root action and the existing horizontal proximity-guard
consumer. This is not a complete native helper, character import, or a global
change to guard/hit detection. The formal roster and all existing data are
unchanged.

## Source anchors and limits

- Independent R19T audit `afaefafd6b08c64e3e94b7dc41ab4a4e0a9a0ac5`,
  `docs/R19T_STATE30000_GUARD_AUDIT.md`, against pinned Ikemen-GO
  `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`. Native source
  `src/bytecode.go:11674-11675` applies a single X operand to the forward
  guard-distance component alone. `src/char.go:813-815` keeps guard-distance
  axes on HitDef reset; `src/bytecode.go:5417` restores default axes at
  ordinary state entry. `src/char.go:14096-14103` consumes strict directional
  distance for attackers, with additional vertical/depth conditions.
- The independent audit's authored guard-control case observed 12 native
  guard-distance frames at +40 units with default forward 160, versus zero
  with the explicit zero write. That audit also observed both helper facings
  and zero back range. Those are external audit results, not a new archive
  replay in this cloud run.
- In NewKOF, the pre-existing strict horizontal consumer is
  `GuardThreat.FromMove`. Both the movement pass
  (`BattleSimulation.HasForwardGuardThreat`) and presentation
  (`AnimationResolver.ResolveGuardStance`) use it. Movement uses the committed
  prior state; the current action controller executes later. This is why the
  first movement resumption is on the **following** tick, not retroactively
  on the controller's firing tick.

## Narrow admitted contract

A finite grounded root A action with a single source controller
`AttackDist`, `value=0`, ordinary persistence 0 or 1, ordinary non-ignored
hitpause, and either literal true, `Time=N` or `AnimElem=N` equality within
the finite clock. The importer requires an explicitly supplied positive
`fighter.forwardGuardDistance` in the existing source adapter policy; it does
not infer a character's original default distance. It emits a full-state
`guardThreatFrames` and an ordinary ordered controller; explicit HitDef
guard-distance fields and a StateDef hitdefpersist override remain
unsupported. Invalid alternate axes, nonzero/dynamic writes, multiple
controllers, object/neutral/air/loop scopes, redirects, and missing
default or shortened authored windows are rejected.

The usual controller execution stores the actual last firing tick.
`GuardThreat.FromMove` checks this record with the current action's
MoveId, MoveStartedFrame, controller count and exact bounded firing clock.
The forward distance remains zero for the rest of the same state instance;
no new packet field, fabricated collision geometry, additional attack,
damage modifier, or projectile change is introduced. An actual move-type I
record in this opt-in scope also suppresses proximity. Reentry gets a new
source action and restores the authored default. A future or impossible
recorded write is rejected on checkpoint validation.

The existing root horizontal approximation before zero remains exactly as
before (positive forward distance, strict bounds, rear zero). No assertion
of full Y/Z/body-distance semantics, exact native same-frame helper births,
independent input helper 30000 guard proximity, multi-argument AttackDist,
later positive overwrite or explicit HitDef guard distance is made.
Native A/input actors in the current priority plan do not have a proved
world pose, so this is deliberately not an attempt to attach a fake body or
silently close the original helper.

## Verification

- Original fixture: `tests/fixtures/combat-import/owned-a.cns` plus a single
  element-equality zero-distance controller. The exact generated fighter
  JSON is checked at `tests/fixtures/r19t-attack-distance/fighter.json` and
  loaded by BattleSimulation, not only inspected.
- First red: three C# positive cases rejected `Unsupported source controller:
  attackdist` and the Python importer rejected all three positive predicates
  as unmapped. Negative syntaxes remain rejected.
- Runtime tests: both horizontal facings, actual write and subsequent
  movement/presentation, immutable checkpoint replay and new move reentry,
  real root hitstop clock before the write, unrelated projectile guard
  threat, unchanged damage and validation failures. The generated fixture
  has an AIR element 2 at tick 2 and the synthetic hand-authored case uses
  tick 3. No source archive is present or uploaded.
- Focused C#: 55 passing. Scoped importer: 34 passing, one pre-existing
  authorized-archive test skipped.
- Same-host Release full comparison against exact parent:
  **5533/5633 to 5543/5643**, ten added passing cases, zero removed
  results. The 100 historical failures have identical test identities,
  messages and normalized stacks (missing historical fixtures); none was
  changed or skipped. Full archive/visual validation is left to CI.
