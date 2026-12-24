# R19 M2b4 — bound ordinary battle helper command runtime

Base `3c514f8fda54b89e71cc7365047c6b5e6c8ffde3`. This is an actual
BattleSimulation path for an explicitly authored isolated **neutral
noncombat helper**, not the source mode-helper's completed opening chain.

> Subsequent [M2b5](R19M_NATIVE_HELPER_FINITE_PAUSE.md) expands the finite budget gate below; this document preserves M2b4 historical acceptance.

## Authoring and gate

Sidecar v2 `input.nativeCommands` is a separate variant, not the old
positive latch. The exact bounded row forms are:

- `id, press, hold, release, any, bufferFrames, bufferHitPause,
  bufferPauseEnd`: masks 0..15 denote normalized A/B/C/D.
- `id, direction, hold, bufferFrames, bufferHitPause, bufferPauseEnd`:
  cardinal U/D/B/F, one dollar press or slash-held predicate.
- The profile explicitly supplies `allowSameNameVariants` and
  `faceOpponent`. No mixing of legacy button/slot/channel settings, no
  implicit positive latch or generated root command route. Each named
  `helpercommand` AST node must be a declared local normalized name.
  Ordinary/root/global expressions cannot use it, and the old command AST
  cannot be mixed with the native profile.

The audited domain admits direct RoundStart and generic GlobalTick creation
only; every creator must have explicit -1/-1 independent budgets. Finite
budgets (including MaxInt32) are refused, not interpreted as unbounded.
No native opening, native root palette, combat/state-machine, extra
presentation/round-exit phases or nested creation is admitted for this
profile. No original source importer automatically emits this variant.

## Actual input, ordering and lifecycle

Each helper owns its command bank, created empty. It can execute its
newborn controller row on the creation tick, but cannot sample a command
on that tick. From the next admitted tick, it resolves actual recorded
physical input using existing NewKOF SOCD and **its own** facing, not the
root recognizer. The clock is sampled before its own source program runs.
Same-name alternatives keep separate buffers; controller reads use their
name union. Ordered VarSet/VarAdd operations can write signed values,
including the first -1 write blocking a subsequent +1 guard in the same
tick. There are no old positive-latch stamps or root command consumption.

Root hitstop is not the helper's hitstop. In this neutral unbounded
ordinary/global-pause domain the helper is acting and has no own hitpause,
so its clock samples without any pause-end credit. MAX is a NewKOF host
freeze, not a native Pause: the clock observes physical levels but does not
match or decrement timers; held input on thaw is not a synthesized edge.
The exact candidate freeze boundary is determined by the actual battle
step, not only the prior state's root animation label.

## Rollback

The existing pause-clock checkpoint envelope is extended only by optional
`Input.NativeClock`, which has a versioned definition fingerprint and
immutable direction/attack ages and per-variant command timers. Legacy
input profiles omit the new fields and preserve previous fingerprints and
wire shape. Native mode requires its matching bank, no latch stamp,
duplicate physical baseline or opening Start flag, and no pre-sampled
birth; a helper that has executed beyond birth must have a sampled bank.
The linked plan rejects missing, foreign or corrupted clock fields.
Older readers do not silently run this new input schema: they cannot load
its authored profile and strict checkpoint recapture rejects unknown state
fields. No global state version/default is silently changed for the old
profiles.

## Evidence and explicit boundaries

The tests run the actual sidecar loader, BattleSimulation, command query
and source controller evaluator, not an offline signed-variable model.
They cover dual seat fresh held birth, same-frame signed write ordering,
own-relative forward and diagonal changes, mid-command checkpoint
restore, normal/SuperPause and root hitstop, actual MAX with a held key and
a live positive command buffer, conditional global birth, expiration and
recreation with a new identity, malformed/legacy mixed profiles and
forged checkpoints. Red: original parser rejected helpercommand. Initial
MAX test exposed that the prior-state flash label persists on the first
ordinary tick; corrected observation uses the authoritative round timer
and verified no advancing helper on genuinely frozen ticks.

Still blocked: c/z/s source key mapping and native AI-helper eligibility,
finite pause budgets and pause-end caller flags, attacking but noncontact
logic actor scheduling and -1 root creation/same-tick live Helper read
inside the authoritative native opening. Generic GlobalTick here has
existing ordinary battle ordering; it is NOT a native State -1 substitute.
No private archive, Windows or real-character closed-link claim. Formal
package, settings, roster, main and draft PR merge state are unchanged.

## Same-host validation

Core focused **147/147** (including prior input, object and pause tests).
Full stable-JIT baseline **5387/5487** → candidate **5393/5493**:
exact six added passing test identities, zero deleted or skipped rows,
all 100 historical private fixture failures identical by name, error
message and project stack. No altered historical assertion or threshold.
