# R19R: live frame-by-frame replay of Terry helper 30000

Independent verification on branch `codex/r19r-helper30000-live-replay`, based
on pushed R19O audit `3e23b8f8b66e83141855db55c8d9a251f4f8dc0f` (which already
contains R19M and R19N). No shared importer, BattleCore, CI workflow, existing
test, setting, formal package, `main` or PR #2 was modified. Only audit tools,
original fixtures, one desensitized evidence JSON and this report are added.

## 0. Summary

| Item | Native result | Evidence grade |
|---|---|---|
| Engine actually executed | Disposable Windows runtime built from pinned `Ikemen-GO` `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` plus observation-only hooks; 9 scenarios with real authorized archive character and original Kugi/KFM-based fixtures | `native-full-engine-measured` |
| Baseline RoundState 0/1/2 | RoundState 0 frames 0-1; 1 frames 2-310; 2 first frame 311. Helper 30000 and helper 7600 born frame 0, command buffer initialized at end of frame 0; helper 7600 self-destroys/removes frame 303; RoundState 2 follows after roots leave intro states | `native-full-engine-measured` |
| Helper 30000 creation | One primary helper per seat created by root State -1, engine `helperId=30000`, slot index 4, `keyctrl` mask 9 (bits 0 and 3), `pauseMovetime=superMovetime=2147483647`; own command slice and own `InputBuffer` observed from frame 0 end | `native-full-engine-measured` |
| c/z/s logical input and -1 writes | Pressing logical `c`/`z` or Start `s` in RoundState 2 writes helper `var(59) = -1` on the input frame; holding `c`/`z` from frame 0 writes `-1` at frame 1 during RoundState 0 and rewrites `-1` at frame 2 during RoundState 1; pressing Start `s` during RoundState 1 writes `-1` at the press frame and destroys intro helper 7600 | `native-full-engine-measured` |
| Root sync (`var(59)`) timing | Root State -1 `VarSet` copies `-1` either on the same tick as the helper write (when the root runs after the helper and State -1 is not interrupted) or one tick later (when the same press triggered an earlier State -1 ChangeState into a move state); under Pause the root sync waits until the first unpaused tick; under root attacker HitPause the `ignorehitpause=1` sync copies `-1` during hitpause | `native-full-engine-measured` |
| DestroySelf and removal | `DestroySelf` marks `CSF_destroy` in the helper actionRun; `CharList.update` removes it later in the same logical tick. After primary removal while root `var(59)` is truthy, surviving helpers 7600 or 99999 execute the shared State -1 helper-creation controller and spawn a short-lived second generation helper 30000 every tick; each such helper is marked and removed in the same tick | `native-full-engine-measured` |
| Positive (`+1`) writes | Zero `var(59) = 1` writes were observed for any primary helper or root in all 9 scenarios. Every measured press/hold that can satisfy a `+1` branch also activated a `-1` branch on the same press edge; `-1` runs first and latches | `native-full-engine-measured` for write values; `static-source-anchor-plus-model` for trigger-branch naming |
| Pause SCTRL | Root paused for 12 ticks (Pause peak 12, frames 316-327); root State -1/current state skipped; helper 30000 `pauseBool=false` and its `pauseMovetime` counts down; `c` during pause wrote helper `-1` at frame 317, helper stayed alive with `-1`, root synced at frame 328 and helper DestroySelf/removal happened at frame 329 | `native-full-engine-measured` |
| HitPause | Root attacker hitpause 11 ticks (frames 319-329); helper continued; `c` during hitpause wrote helper `-1` at frame 321; root sync copied `-1` at frame 322 while root `hitPauseTime` was still 8 and root state time was frozen; helper was destroyed and removed at frame 322 | `native-full-engine-measured` |
| Fixed-source attribution | Control flow of command update, action phases, State -1 stop on ChangeState, helper buffer ownership, `CSF_destroy` removal and `ignorehitpause` was anchored in pinned source lines, but branch selection inside State 30000 is projected from measured active command groups plus R19O archive conditions, not from a line-level controller hook | `static-source-anchor-plus-model` |
| Stock binary / other modes | Not run: stock uninstrumented binary, SuperPause, built-in automatic cheat scheduler, multi-round reset, rollback/netplay, tag/team or more than two seats | unproven |

## 1. Evidence grades and artifacts

Pinned public reference: `ikemen-engine/Ikemen-GO` commit
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`. The instrumented runtime source is
that commit plus `tools/R19R_Helper30000LiveAudit/instrumentation.patch`
(4 files, 39 inserted lines, 1 replaced line) and new file `r19q_probe.go`.
Patch old blob prefixes match the pinned blobs: `char.go` `82c17cfd`,
`bytecode.go` `f8e6981c`, `input.go` `68f7f0be`, `system.go` `3d1adce4`.

| Grade | What was executed / derived |
|---|---|
| `native-full-engine-measured` | Real Windows `Ikemen_GO.exe` built from the pinned source with observation-only hooks ran complete logical frames, collisions, helper pool, command buffers, Pause and HitPause. Scripted physical-style button windows were injected in `CommandList.InputUpdate` after local sampling and before AssertInput, ShiftInput and command stepping; the same vector was applied to root and helper characters of that seat. One scenario used the native root `inputFlag` channel (AssertInput-style, root-only) to start an attack without the helper seeing the button. Each frame recorded roots, helpers 30000/7600, key buffers `c`/`z`/`s`, active command group counters, timers, states and ordered events. |
| `static-source-anchor-plus-model` | Attribution of a measured `-1` write to State 30000 trigger branches (`trigger3`/`trigger6`/`trigger7` in RoundState 2, `trigger12` for hold during RoundState 0/1) combines measured active groups and RoundState with the R19O archive condition table. The explanation that a State -1 ChangeState suppresses later State -1 controllers uses `src/bytecode.go:5059-5215,16966-16985`. |
| `unproven` | No stock binary run without hooks; no full match beyond the bounded frames; no SuperPause, automatic CPU cheat scheduler, rollback/netplay, tag/team mode, multi-round reset or KO flow; no human keyboard hardware polling (device layer bypassed by post-sampling injection). |

Artifacts:

- `docs/r19r/helper30000-live-evidence.json` (pure ASCII, 480,348 bytes)
- `tools/R19R_Helper30000LiveAudit/r19q_probe.go`
- `tools/R19R_Helper30000LiveAudit/instrumentation.patch`
- `tools/R19R_Helper30000LiveAudit/helper30000_live_replay.py`
- `tools/R19R_Helper30000LiveAudit/helper30000_trace_analysis.py`
- `tools/R19R_Helper30000LiveAudit/scenarios.json`
- `tools/R19R_Helper30000LiveAudit/fixtures/{r19q_def.def,r19q_dummy.cmd,r19q_pause.cns,r19q_passive.cns}`
- `tools/R19R_Helper30000LiveAudit/test_helper30000_live_audit.py`

Hashes recorded in the evidence JSON: instrumentation patch
`bc2bfd240fffa68747a65c92814d971fbfea481109ea471f0204d5ffb47fb529`,
probe source `2b9afb0030708d3c022d73c19bd59df41f95e6f67fcac21c12c2bfd019d387a2`,
scenario file `1523a2c6475a47af8fee240b952f6b60406dbb6093f11df5be36b81107192702`.
Authorized archive SHA-256 is
`299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`.

## 2. Harness settings

The disposable runtime copy (outside git) was prepared as follows:

- Runtime `save/config.ini`: `ButtonAssist = 0` so the injected button vector is
  directly comparable to an assist-free device state.
- Runtime `data/fight.def`: display delays shortened to
  `start.waittime=3`, `round.default.displaytime=1`,
  `round.single.displaytime=1`, `round.final.displaytime=1`,
  `fight.sndtime=0`, `callfight.time=2`, `ctrl.time=3`. Gameplay scripts,
  character files and engine logic were not modified by this step. This only
  shortens the fight-screen announcements; character intro state durations
  (`191`/`192`) still run their original archive animation and wait conditions.
- Command line: `-time 99 -rounds 1 -windowed -nojoy -nosound`;
  Probe environment variables: `R19Q_TRACE`, `R19Q_SCENARIO`,
  `R19Q_NAME_MAP`.
- Seed set to `1337` at the first logical action frame; no position reset was
  applied by the probe, so original start positions and facing remained.
- Scenario schema supports `inputs` (shared seat device vector applied to root
  and helpers) and `assertInputs` (root `inputFlag` only). `startRS2` offsets are
  relative to the first frame whose RoundState is 2; absolute `startFrame`/
  `endFrame` are used for intro pre-hold cases.

Instrumentation scope (observation only):

- `char.go`: frame begin/trace hooks after command update, after prepare, after
  each tracked character actionRun/actionFinish, after `charUpdate`; helper
  command init event; `var(59)` set/add and range logging; removal event.
- `bytecode.go`: helper creation event after `helperInit`; DestroySelf result
  event.
- `input.go`: replace sampled buttons with the scenario vector at the existing
  pre-unpack point.
- `system.go`: end-of-tick trace and deferred scenario termination.
- No engine decision branch was altered. `PatchIntegrityTests` checks the four
  pinned old blob prefixes, the allowed line patterns and the absence of other
  source edits.

## 3. Scenario suite and key timelines

Evidence frame indices are logical action ticks starting at 0 when the match
first runs character action code. `R` = root, `H` = helper.

| Scenario | Setup | Max frames | Key native sequence |
|---|---|---:|---|
| `baseline_idle` | both seats archive Terry, no input | 330 | helper 7600 and 30000 born f0 (root State -1, State 5900 current); helper command buffers initialized f0; RS 0->1 at f2; helper 7600 timeout DestroySelf f303 and removal f303; roots leave states 191/192 and enter state 0; RoundState 2 at f311; helper 30000 remains with var 0, no writes |
| `press_c_rs2_p1` | dual Terry; P1 logical `c` at RS2+3 for 2 frames (f314-315) | 326 | f314 H writes `-1` (old 0), root state 760 entered, root sync not executed that tick; f315 root sync writes `-1` (old 0); H still alive at f314/315; f316 H DestroySelf accepted, primary removed f316; ghost cycle starts f316 with parent helper 99999 |
| `press_z_rs2_p2` | dual Terry; P2 logical `z` at RS2+3 for 2 frames (f314-315) | 326 | f314 P2 H writes `-1`; f315 P2 root state 250 and sync writes `-1`; f315 same tick H DestroySelf accepted and primary removed (root ran before helper in tracked order); ghost cycle starts f315 with parent 99999; P1 untouched |
| `both_press_s_intro` | dual Terry; P1 Start `s` f8-9, P2 Start `s` f12-13 | 206 | f8 P1 helper7600 DestroySelf/removal and helper30000 write `-1` + root sync same tick; f9 helper30000 rewrite `-1`, DestroySelf and removal; f12/13 same for P2; P2 state 191 exits f164, P1 state 192 exits f195; RoundState 2 first at f201 (110 frames earlier than baseline); ghost cycle 390 spawns f9-205, parent 99999 |
| `prehold_c_from_frame0_p1` | dual Terry; P1 holds logical `c` from f0 | 12 | f0 root press buffer updates, H still cmd nil at before-command; H cmd slice/buffer created f0 end; f1 H first input writes `-1`, root sync same tick; f2 RoundState 1, H rewrites `-1` via RoundState 0/1 hold branch, DestroySelf accepted and removed f2; ghost cycle starts f2 with parent 7600 |
| `prehold_z_from_frame0_p2` | dual Terry; P2 holds logical `z` from f0 | 12 | symmetric seat-2 pre-hold: f1 H writes `-1` and root sync; f2 rewrite `-1`, DestroySelf/removal; ghost parent 7600 |
| `hold_c_from_frame5_p1` | dual Terry; P1 holds `c` from f5 during RoundState 1 | 16 | f5 H already owns cmd buffer; `c` press writes `-1` and root sync same tick; f6 rewrite `-1` and DestroySelf/removal; ghost parent 7600; RoundState 2 not reached in 16 frames |
| `pause_press_c` | P1 Terry vs original passive fixture with Pause SCTRL; P1 `c` at RS2+6 for 2 frames (f317-318) | 344 | f316 pausetime peak 12, roots pause true; H 30000 pause false, `pauseMovetime` starts 2147483647 and decrements; f317 H writes `-1` while root remains 0 and paused; f328 pausetime 0, first unpaused actionPrepare, root sync writes `-1`; f329 H DestroySelf/removal; ghost cycle starts f329 parent 99999 |
| `hitpause_attack_then_c` | P1 Terry vs original passive target fixture; root-only AssertInput `a` f314 (RS2+3), then shared logical `c` f321-322 (RS2+10) | 344 | f314 assert channel shows P1 `a`, root starts attack state 235 at f315; f319 hit connects: P1 attacker hitPause 11, state time frozen at 5; P2 target state 5000, hitPauseTime 0, hitShake 13; f321 `c` input, H writes `-1` while P1 hitPause=9; f322 root sync writes `-1` while P1 hitPause=8 and state time still 5, then H DestroySelf/removal same tick; P1 time resumes f330/331; ghost cycle starts f322 parent 99999 |

RoundState ranges observed in baseline:
`{0: f0-1 (2 frames), 1: f2-310 (309 frames), 2: f311-329 (19 frames)}`.
In `both_press_s_intro`: `{0: f0-1, 1: f2-200, 2: f201-205}`.

## 4. Observed ordering and timing semantics

### 4.1 Frame pipeline ordering

The native trace records, in sequence, `before-command`, `after-command`,
`after-prepare`, each tracked `after-actionRun`, each tracked
`after-actionFinish`, `after-charUpdate`, `after-collision`, `after-globalTick`,
`end`. Event sequence numbers show exact insertion points:

- `commandUpdate` runs at the start of the action tick. A root press and helper
  press are stepped in the same `commandUpdate`; helper `c`/`z`/`s` key
  counters first change on the tick after helper command allocation.
- `actionPrepare` sets `pauseBool`; during Pause the root `pauseBool=true` while
  helper 30000 `pauseBool=false` because `pauseMovetime > 0`.
- Tracked `actionRun` order is visible in each evidence frame. Examples:
  - baseline / press_c at RS2: `p1/h30000#61`, `p2/h30000#65`, `p1/root#56`,
    `p2/root#57`; helper acts before root.
  - press_z at f315: `p2/root#57` before `p2/h30000#65`, so root sync and
    helper DestroySelf both complete on f315.
  - pause at f316-328: `p1/h30000#61`, `p1/root#56`, `p2/root#57`.
- `CharList.update` after `actionRun/actionFinish` removes helpers marked
  `CSF_destroy` in the same logical tick. In evidence, a DestroySelf event and
  its `char_remove` event share a frame number; the preceding frame snapshot
  still shows the helper and the following frame snapshot does not.

### 4.2 Root sync same-tick vs next-tick

`press_c_rs2_p1`:

- f314: helper write event `varset59` old 0 -> new -1, state 30000, minus 0.
  Root before-command value is 0. Root enters move state 760.
- f315: before-command root still 0, helper -1; event root `varset59` old 0 ->
  -1 runs in State -1 (minus -1) while root is in state 760. The earlier State
  -1 ChangeState that entered state 760 on f314 stopped later State -1
  controllers (pinned `StateBlock.Run` returns true after a controller result
  true), so root sync did not run on f314 even though helper had already
  written -1.
- f316: helper DestroySelf accepted; root current state 762; helper and ghost
  helper removed at `charUpdate`.

`press_z_rs2_p2`:

- f314: P2 helper write `-1`; root enters state 250.
- f315: P2 root runs before helper in tracked order; root sync writes `-1`;
  later in the same tick helper runs and sees root `var(59) = -1`, so
  DestroySelf is accepted and removal occurs at f315.

Pre-held and intro press scenarios have no root move ChangeState on the press
tick; because helper runs before root, helper write and root sync both happen
on the press frame (f1 for prehold, f5 for mid-intro hold, f8/f12 for Start).

### 4.3 Helper command ownership and branch attribution

- Every primary helper 30000 is born with `cmd=false` and `keyctrl` mask 9
  (slot 0 plus default slot 3 true). At the end of frame 0, `Char.tick`
  allocates its own `[]CommandList` and `NewInputBuffer`, copies root lists and
  resets buffers; evidence shows `cmdInitFrame=0`, `cmdInitOwn=true`,
  `ownBufferObserved=true` for both seats in every scenario.
- On its first input frame, a held button creates a press edge (`c`/`z`/`s`
  key counter becomes 1) and activates `single_*`, `press_group`,
  `hold_group`, and the matching auxiliary slash group. State 30000 order in
  the archive is `VarSet(-1)` then `VarSet(+1)` then `DestroySelf`; therefore a
  measured active press/hold that matches a negative branch produces `-1`
  before the positive guard is evaluated.
- In prehold scenarios frame 2 (RoundState 1) rewrites `-1` without a new press
  edge. Measured active groups at f2 still include `hold_group`; the archive
  RoundState 0/1 hold branch (`trigger12`) explains the second `-1` write;
  branch naming is a static-anchor-plus-model projection, while frame, old/new
  value and active group counts are native measurements.
- `+1` write count is zero in every scenario. On any measured first press edge,
  the corresponding negative single/direction or press-group branch is active
  at the same tick; no human-input case in this suite produced hold-only
  activity with helper and root `var(59)` both zero while negative branches were
  inactive.

### 4.4 Intro helper 7600 and Start press

- Helper 7600 is born at f0 with `keyctrl` mask 9, own buffer, state 7600,
  `pauseMovetime=superMovetime=2147483647`. In baseline it self-destroys and is
  removed at f303 when its counter reaches the configured mode-select timeout
  (5 seconds, 301 frames after RoundState 1 starts). RoundState 2 at f311
  follows the root intro states leaving state 191/192.
- In `both_press_s_intro`, pressing physical-style `s` during RoundState 1
  destroys helper 7600 on the same frame (f8 P1, f12 P2) because its
  State 7600 command trigger matches the mapped command name. Helper 30000
  simultaneously writes `-1` and root syncs on the same frame.
- Helper 7600 removal alone is not sufficient for RoundState 2: root states
  191/192 still require their animation element condition. P2 (state 191)
  leaves intro at f164, P1 (state 192, longer animation) at f195, and
  RoundState 2 starts at f201.

### 4.5 Pause SCTRL

`pause_press_c` native values:

| Frame | pausetime | Root P1 pause | H30000 pause | H30000 pauseMovetime | Event |
|---:|---:|---|---|---:|---|
| 315 | 0 | false | false | 2147483647 | dummy state 0 time 4 |
| 316 | 12 | false (pre-action snapshot) | false | 2147483647 | dummy enters state 900, Pause starts |
| 317 | 11 | true | false | 2147483646 | c injected; H writes `-1` |
| 318 | 10 | true | false | 2147483645 | H active groups include single_c, press_group, hold_group, aux_c_slash |
| 327 | 1 | true | false | 2147483636 | last frame with pausetime > 0 |
| 328 | 0 | true (prior pauseBool) | false | 2147483635 | actionPrepare updates pauseBool; root sync writes `-1` |
| 329 | 0 | false | - | 2147483635 | H DestroySelf accepted, primary removed; ghost cycle starts |

Root State -1 and current state do not run while root `pauseBool=true`; the
helper has `pauseBool=false` because its creation parameters set
`pauseMovetime=2147483647`, which is decremented once per pause tick by
`actionPrepare`. The root sync therefore waits until the first unpaused tick;
helper `-1` persists in the helper meanwhile.

### 4.6 Root attacker HitPause

`hitpause_attack_then_c` separates two input channels:

- f314: evidence frame has `assert.p1="a"` and `inj.p1=""`. Native root
  `inputFlag` starts attack state 235 at f315 without giving the helper an `a`
  press. Helper `var(59)` remains 0.
- f319: hit connects. P1 attacker root `hitPauseTime=11`, state 235 time frozen
  at 5. Target fixture enters state 5000 with `hitPauseTime=0` and
  `hitshaketime=13` (native behavior of this pinned build; not generalized).
- f321: injected `c` (both root and helper) makes helper write `-1` while root
  `hitPauseTime=9`.
- f322: root has `hitPauseTime=8`, state 235 time still 5; retained events show
  root `varset59` old 0 -> -1 at f322 (minus -1, state 235), followed by helper
  DestroySelf accepted and removal at f322. Root sync controller has
  `ignorehitpause=1` in the archive and therefore executes despite root
  hitpause.
- f330: root `hitPauseTime=0`; f331 state 235 time increments from 5 to 6.
  The helper was already gone while root was still in hitpause.

### 4.7 DestroySelf removal and second-generation helpers

Native events show a behavior not represented in the earlier single-helper
model:

1. When primary helper 30000 is marked `CSF_destroy`, `NumHelper(30000)`
   excludes it immediately even before `charUpdate` removes it.
2. Root State -1 creation is blocked by root `var(59)` being `-1`.
3. Every other helper in the player slot still executes the shared State -1
   helper-creation controller. Its own local `var(59)` is still 0 and
   `NumHelper(30000)` is now 0, so the first such helper in run order passes
   both conditions and spawns a new helper with `helperId=30000` (new engine
   id, reused free slot, `cmd=false` at birth).
4. That second-generation helper runs later in the same tick, evaluates State
   30000 with `cmd=nil`, and its `DestroySelf` trigger `root,var(59)` sees the
   root's `-1`, so it is marked `CSF_destroy` immediately. `charUpdate` removes
   it in the same frame. The cycle repeats on every following frame.

Measured ghost-cycle summary:

| Scenario | Primary removal frame | First ghost spawn | Last ghost spawn | Spawns | Removes | Parent helper id(s) | Same-frame removal all |
|---|---:|---:|---:|---:|---:|---|---|
| `press_c_rs2_p1` | 316 | 316 | 325 | 10 | 10 | 99999 | true |
| `press_z_rs2_p2` | 315 | 315 | 325 | 11 | 11 | 99999 | true |
| `both_press_s_intro` | 9 (P1), 13 (P2) | 9 | 205 | 390 | 390 | 99999 | true |
| `prehold_c_from_frame0_p1` | 2 | 2 | 11 | 10 | 10 | 7600 | true |
| `prehold_z_from_frame0_p2` | 2 | 2 | 11 | 10 | 10 | 7600 | true |
| `hold_c_from_frame5_p1` | 6 | 6 | 15 | 10 | 10 | 7600 | true |
| `pause_press_c` | 329 | 329 | 343 | 15 | 15 | 99999 | true |
| `hitpause_attack_then_c` | 322 | 322 | 343 | 22 | 22 | 99999 | true |

The parent differs by which surviving helper runs State -1 first: helper 7600
while it remains alive (prehold/mid-intro hold), otherwise helper 99999. In
scenarios where helper 7600 was removed at f303 (press/pause/hitpause) the
ghost parent is 99999. `baseline_idle` has no ghost cycle because root and
helper `var(59)` remain 0 and primary helper 30000 is never destroyed.

### 4.8 `var(59)` write totals

| Scenario | Primary helper writes: -1 / +1 / 0 / other | Root writes: -1 / +1 / 0 / other | Positive observed |
|---|---|---|---|
| baseline_idle | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 | false |
| press_c_rs2_p1 | 1 / 0 / 0 / 0 | 1 / 0 / 0 / 0 | false |
| press_z_rs2_p2 | 1 / 0 / 0 / 0 | 1 / 0 / 0 / 0 | false |
| both_press_s_intro | 4 / 0 / 0 / 0 | 2 / 0 / 0 / 0 | false |
| prehold_c_from_frame0_p1 | 2 / 0 / 0 / 0 | 1 / 0 / 0 / 0 | false |
| prehold_z_from_frame0_p2 | 2 / 0 / 0 / 0 | 1 / 0 / 0 / 0 | false |
| hold_c_from_frame5_p1 | 2 / 0 / 0 / 0 | 1 / 0 / 0 / 0 | false |
| pause_press_c | 1 / 0 / 0 / 0 | 1 / 0 / 0 / 0 | false |
| hitpause_attack_then_c | 1 / 0 / 0 / 0 | 1 / 0 / 0 / 0 | false |

Additionally, root `VarRangeSet` events at frame 0 (old 0 -> new 0) appear in
every scenario when archive State 5900 runs its range reset; these are recorded
in the evidence events list.

## 5. Reproduction and test results

### 5.1 Build the probe runtime

From a disposable copy of a working pinned `Ikemen-GO` `5dac5caf` runtime
(source + data/chars/stages/font assets), in its root:

```bash
git apply <tools>/R19R_Helper30000LiveAudit/instrumentation.patch
cp <tools>/R19R_Helper30000LiveAudit/r19q_probe.go src/r19q_probe.go
# MSYS2 MINGW64 shell with Go and MINGW64 bin on PATH; module/build caches set:
BUILD_FFMPEG=no DEBUG_BUILD=1 bash build/build.sh Win64
```

Also copy DLLs needed by the Windows build (SDL2/FFmpeg etc.) onto the process
PATH or pass their directory via `--dll-dir`.

### 5.2 Run the live suite

```bash
python -B tools/R19R_Helper30000LiveAudit/helper30000_live_replay.py \
  --runtime <probe-runtime> \
  --archive <authorized-archive.zip> \
  --raw-dir <temp-raw-dir> \
  --output docs/r19r/helper30000-live-evidence.json \
  --dll-dir <msys64-mingw64-bin> --timeout 90
```

The driver unpacks the archive only into the disposable runtime, installs the
original fixtures from `tools/R19R_Helper30000LiveAudit/fixtures`, sets
`ButtonAssist=0` and the documented fight-screen display overrides, derives the
opaque label name map directly from the archive in memory/temp file, runs all 9
scenarios, then writes the desensitized evidence JSON. Observed run timings:
about 64-75 s for the whole suite on the audit machine.

### 5.3 Tests

```bash
python -B -m unittest tools.R19R_Helper30000LiveAudit.test_helper30000_live_audit -v
```

| Run | Result |
|---|---|
| No environment variables | **14 OK + 2 skipped, 0 failures** (16 tests; skips only archive name-map contract and full regeneration) |
| With `R19R_ARCHIVE`, `R19R_RUNTIME`, `R19R_DLL_DIR` set | **16/16 OK** (includes archive private-name leak scan and full 9-scenario byte-identical regeneration against committed evidence JSON) |
| Driver full suite | 9/9 scenarios marked `R19Q_PROBE_DONE`, evidence 480,348 bytes, sanitization scan clean |

The regeneration test compares regenerated evidence bytes (LF-normalized) with
the committed file. Digest metadata in the evidence covers the patch, probe
source and scenario file; raw NDJSON traces stay in the temporary/ignored raw
directory and are not committed.

## 6. Limits and unproven items

- **No stock uninstrumented binary**: the measured engine is pinned source plus
  observation hooks and input injection. Hook logic is checked to be
  observation-only by patch integrity tests and source review, but it is still
  a custom build rather than the unmodified release executable.
- **Device layer not exercised**: physical SDL keyboard/joystick polling,
  ButtonAssist, SOCD and analog axes are bypassed by post-sampling injection;
  `ButtonAssist=0` was used for deterministic vectors. Root `inputFlag` was used
  for the hitpause attack start and is explicitly separated from shared `c`
  injection in evidence frames (`assert` vs `inj`).
- **Intro display timing is harness-shortened**: character intro animation
  durations (states 191/192 and helper 7600 timeout) are original, but
  fight-screen display delays were shortened in `data/fight.def`, so absolute
  frame numbers are specific to this documented harness configuration.
- **`+1` branch not reached**: no native `var(59)=1` write was observed. The
  static explanation is that every measured human-input press/hold activating a
  positive branch also activates a negative branch on the same tick; this does
  not prove impossibility under automatic CPU cheat commands, script mutation,
  rollback restore, or other engine states not exercised here.
- **HitPause scope**: only attacker-side root hitpause was tested. In this
  pinned build, the normal-hit target fixture showed `hitPauseTime=0` with
  `hitshaketime` counting down; that observation is reported as measured
  behavior, not generalized as MUGEN specification.
- **Not covered**: SuperPause, engine menu/match pause (`matchPaused`),
  multi-round transitions and reset of root variables/helpers, tag/turns/team
  modes, more than two seats, KO/outro, jitter/rollback/netplay, real hardware
  input timing. The ghost-helper second-generation cycle is specific to the
  presence of surviving helpers running the shared State -1 controller in this
  archive; other helper configurations may differ.
