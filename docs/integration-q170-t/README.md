# Q170-T — source-selected near and far standing light punches

Parent Q169-T `1795b715a6690f546c8c929fa99a8eda083e7350`. This opt-in
candidate adds the near standing light punch (State 205) to the actual
Q169 State 200 engine host. The source -1 controller at site 66 runs
before site 67; the original P2BodyDist X <= 16 chooses 205, otherwise
the original next guard may choose 200. No trace, fixed test tick, or
test scenario name is read by the runtime. The default Q166 and Q169
lanes still do not admit State 205.

The same original pinned Q167 compiled AST supplies both normal bodies.
The original State 205 AIR geometry is extracted from the pinned product
(including its distinct attack rectangle and all hurt rectangles); the
common 3/4/5 animation clock, source hit pause and ground reaction are
shared only where the original data agrees. The two state headers retain
their own original damage expressions and sounds. No new synthetic
animation or replacement HitDef was introduced. The source clock,
negative controller, helper observers, collision, payment, freeze, thaw,
receiver recovery and source return are wired for the additional state.
A separate `Q170/C/SourceOpeningGraphNearLight` checkpoint discriminator
binds the new geometry and common body together. Changed/missing markers
and incompatible continuation histories refuse.

## Native authority

Two private original near-light routes (one each seat) walk to the real
near-range threshold, select native State 205, collide using its real
AIR rectangle, settle once, freeze, recover both roots and return to
authored idle. Each continues to the end of the original 413-tick
recording. The prior Q169 two-action native fixtures are separately
rerun, with the far-light guard still independent from the near guard.
The original native inputs are used only as physical-input test stimuli;
expected observations are used only by the test verifier.

The near-light input was RED against Q169 at tick 323 due to the previous
far-only range gate; the new lane passes the full original differential
including the actual negative-one source-selected state, damage, movement,
RNG, hit pause and persistent rollback. No change to original actor bank
values, resource data or role visibility.

See [receipt.json](receipt.json) for exact results. Rerun the original
Q169 command and private products (see [Q169-T](../integration-q169-t/README.md)),
using `Q170_NEAR=1` and the Q167 original private near-matrix logs. This
flag is for the verifier to construct/select the opt-in host; the real
runtime accepts its explicit bound program rather than environment flags.
Run again without Q170_NEAR for the prior Q169 frozen receipt.

Scope: first real near-light contact and both returns; far-light
continuous original routes. New near-then-second-contact native capture,
remaining six standing normals, all crouching normals, AI, mixed
characters and whole-package final linkage remain unproved.
Five-pack whole-package closure remains 0/5. No main merge or public
role/assets/compiled private products.

Final gates: 826 actual near frames, 2 payments and 2 authored returns;
828 far frames on the new marker, 3 payments and 4 returns. Q169's
12-route final receipt is byte-identical (4,968 actual frames); two
legacy Q166 route checkpoints match exactly; Q167 isolated eight-body
receipt matches. Core identities/outcomes: 7,076 total, 6,935 pass,
115 historical fixture failures and 26 skipped, zero new failures.
