# R19-F53B: finite root-neutral AIR clock and real mode selection

## Supported isolated source domain

F53B is an opt-in extension to F50–F53A authored, stationary root standing. The unified registry links a finite, positive-duration AIR together with each animation selected by the bounded source controllers; the normal typed loader validates exactly this opt-in. Its narrow conditions are bounded integer comparisons over source State Time, current Anim (including literal intervals), native AnimTime and same-seat integer mode slots. The ChangeAnim value can be a literal action or a source `ifelse` selecting between two literal actions. Both branches must link. The latter is evaluated at the actual controller, not expanded into competing routes or replaced with one fixed mode. An arbitrary computed AIR ID is not admitted.

A mode slot must have an authored unconditional same-seat `-2` VarSet before eligible current-state code. An earlier writer/creation guard cannot read that slot ahead of initialization. Reads use the proved integral range and the live ordered bank. A declared-but-uninitialized slot, `-1` mode copy, foreign bank, invented default or fixed mode flag is not a substitute. The narrow mode-bearing roster excludes movable SuperPause; the normal nonmovable pause path retains the animation phase. Held AIR and unmodeled root controllers still block the domain. Existing no-clock profiles and checkpoint bytes keep their original schema.

## Reference and deterministic phase

Pinned public Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`:
- `anim.go:593–617`: a fresh AIR starts with `curtime=0`, and AnimTime is `curtime-totaltime`.
- `char.go:4993–5030` and `anim.go:1367–1374`: real ChangeAnim obtains a fresh copy even for the same action ID. Controllers later on the same source phase see the new action and reset clock.
- `char.go:12545–12547` reads the collision element before `char.go:12990+` advances the eligible animation tick. `anim.go:915–961` wraps a finite loop after its zero boundary and increments after the wrap.
- For AIR durations 2,2,3 and starting the loop at the second element, renderer/collision ticks after one full iteration use 2 while the source controller first saw AnimTime=0. The control trace is `-7,-6,-5,-4,-3,-2,-1,0,-4,-3,-2,-1,0,…`. Source Time, control AIR time and the committed display/Clsn2 tick are deliberately separate.

`SourceRootNeutralProgram` carries the next raw control clock in the optional checkpoint field. A pause-start return preserves the outgoing AIR and current geometry while waiting for genuine source Time=0 and the ensuing AIR advancement. Exact mode/root configuration identities remain in the root-plan fingerprint. Position, movement, authored normal physics and input order are not changed by the AIR extension.

## Acceptance and limits

Owned fiction/asset data only: the unified CLI generates both mode variants and the corresponding action sheet, both seats run actual source gameplay, geometry uses the generated Clsn2, named selectors and same-ID reset execute in order and checkpoints resume byte-for-byte. Negative cases include actual held last AIR, unavailable/unseeded mode, earlier read before its initializer, unresolved other branch, real Turn, root ChangeState and AfterImage. No Windows rendering or real-character runtime is claimed for this stage.

Real import is not represented by this fixture. The prior same-source audit remained at 228 root / 30 object states, one generated local object, zero linked dependency graphs out of 23, and no real runtime. In particular the actual mode writer chain still has to close under source ordering; real Alive/KO transitions, conditional Turn, and actual AfterImage behavior are not equivalent to an ignored control or a default. Original assets and generated data are not included here.
