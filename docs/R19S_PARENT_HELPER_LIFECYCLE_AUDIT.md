# R19S: parent helper lifecycle audit (helpers 7600 and 99999)

Independent audit on branch `codex/r19s-parent-helper-lifecycle`, based on
pushed R19R commit `0051e53679bf15d5bd89aaa2843335fa6f2054fb` (which already
contains R19M, R19N and R19O audits). No shared importer, BattleCore, CI
workflow, existing test, setting, formal package, `main` or PR #2 was modified.
Only audit tools, original fixtures, two desensitized evidence JSON files and
this report are added.

## 0. Result summary

| Item | Static result | Native live result | Evidence grade |
|---|---|---|---|
| Attachment rule for `[State]` blocks | Pinned `compiler.go:7173,7247,7499` attaches every `[State ...]` to the enclosing `[Statedef ...]`; the numeric label inside the bracket is ignored. Negative states merge across files, positive states keep the first definition. | Controller effects observed on the expected states for roots and helpers. | static-source-anchor |
| Creation points of 40000 / 7600 / 99999 | All ten archive helper creation controllers in `Terry-2-3.cns` Statedef -2 (header line 2) are effective State -2 controllers. Lines 150 (40000), 165 (7600) and 185 (99999) execute in that order; 7600 and 99999 carry a `-3` bracket label despite being State -2 controllers. `Terry.cmd` Statedef -1 (line 589) creates 30000 at line 1843. | Frame 0: per seat helpers born in order 40000 (idx 1) -> 7600 (idx 2) -> 99999 (idx 3) -> 30000 (idx 4). `keyctrl` mask reads 8 for 40000 and 9 for the other three; `pausemovetime=supermovetime=2147483647`. `cmd_init` at frame 0 reports own=false for 40000 and own=true for 7600/99999/30000. | static-source-anchor + native-full-engine-measured |
| Helper 7600 complete state | 29 controllers in `Helper.cns` Statedef 7600 (header 1478). No `ChangeState`; one `SelfState` guarded by `!ishelper`; one `DestroySelf` (order 28, line 1727) triggered by own `var(1) = 1`. Own vars 1 and 2 hold decision and timer; parent writes target root vars 9 and 10. Controller-level `persistent=0` on its creation block (creation line 180). | Baseline: `var(2)` counts 0 during RoundState 0, increments once per RoundState>=1 tick; reaches 301 at frame 303, same frame `var(1)` is set to 1 and DestroySelf accepted and removal occurs (frames 303/303/303). Start-word press destroys it on press frame 8 (P1) and 12 (P2). During Pause at RoundState>=2 it destroys on frame 10 by the RoundState>=2 trigger branch. | native-full-engine-measured for frames/values/destroy; static-source-anchor-plus-model for trigger-branch naming |
| Helper 99999 complete state | 88 controllers in `Helper.cns` Statedef 99999 (header 1911). No `ChangeState`, no `DestroySelf`; one `SelfState` guarded by `!ishelper`. 82 own var/fvar write controllers; 41 controllers query its own command buffer; no parent-var writes; fvars 1..6 written. Its trailing 12 controllers labeled `-2` are effective Statedef 99999 controllers. | Persists through the final frame in all 8 scenarios (no destroy call, no removal). Own command buffer active (own=true). Own var timers respond to inputs independently: `x` at frame 6 sets its own `var(0)` 0->3 then decrements to 2 in frame 6, 1 in frame 7, 0 in frame 8; c at frame 8 similarly drives own var(8) during Pause. | static-source-anchor + native-full-engine-measured |
| Helper 40000 (timer source) | `Config.cns` Statedef 40000 (header 4) has 42 controllers. All 12 blocks labeled `7600`, 6 labeled `-1` and 13 labeled `-2` in that file are effective Statedef 40000 controllers. `var(1)` is set to 5 at line 15 (order 0); `ParentVarSet` writes root var 57=6 (line 59) and var 56=6 (line 69); its DestroySelf block is commented out. | Present through final frames in all scenarios; own `vr = [5,1,0,1]` at frame 1 for var slots 1,3,4,10; root vars 56/57 become 6 at frame 0; root var 9 becomes 1 at frame 1 via 7600's parent write. | static-source-anchor + native-full-engine-measured |
| Shared State -1 and second-generation 30000 | Helper creation is one of 5 Helper controllers in 236 State -1 controllers (`Terry.cmd` lines 1843/1856/1876/1891/1906); only line 1843 applies to generic helpers. Root sync is State -1 line 1950 (`ignorehitpause=1`) copying `Helper(30000),var(59)`. State 30000 (Terry.cns header 2712, 7 controllers) writes var(59) -1 at order 4 (line 2738), +1 at order 5 (line 2754) guarded by `!var(59) && !root,var(59)`, then DestroySelf at order 6 (line 2762) guarded by `IsHelper` and `root,var(59)`. | Root-created primary 30000: 13 births across scenarios, all own buffer (the 8 primary 30000 `var(59)` write events are counted separately in section 6). Ghost 30000 created by a parent helper while root `var(59)` is truthy: 1,258 instances across scenarios; every one destroyed and removed on its birth frame, none received `cmd_init`, at most 1 per seat per frame. Pre-hold scenario parent transitions from 7600 (302 ghosts, frames 2-303) to 99999 (41 ghosts, frames 304-344). | native-full-engine-measured + static-source-anchor-plus-model |
| Root intro chain 5900 -> 190 -> 191/192 -> 0 | `common_kof.cns` Statedef 5900 line 4038 changes to 190. `Terry.cns` 190 (header 881) randomizes var(0) 0..2 and branches to 191/192/193 (plus 194/195 special names). States 191-195 each exit to 0 only with an `AnimElemTime(N) >= 4` gate and `numhelper(7600) = 0` (lines 959, 997, 1035, 1073, 1106). Engine `stepRoundState` also forces roots to state 0 when `sys.intro` reaches 0 (`system.go:3345`), and `roundState()` maps `intro==0` to 2 (`system.go:1895`). | Baseline: P1 5900->190 f0, 190->192 f1; P2 5900->190 f0, 190->191 f1; 7600 destroy/remove f303; both roots 192/191->0 at f304; first RoundState 2 at f311. Start-word scenario: 7600 gone f8/f12; P2 191->0 f163; P1 192->0 f194; RoundState 2 at f201 (110 frames early). | static-source-anchor + native-full-engine-measured |
| Pause / HitPause coverage | 7600 pause/super movement timers max; 99999 and 30000 have max pause/super timers from creation. Root sync has `ignorehitpause=1`. | Pause RS1: pause peak 12 f4-15, roots paused f5-16; c press f8-9 writes primary -1 f8 while root 0; root sync f16; primary destroy f17; 7600 keeps counting during pause and dies at f10 via RoundState>=2 branch; 99999 ghost cycle runs after f17. Pause RS2: pause f316-327; root sync f315; primary destroy f316; 99999 ghosts run every frame f316-343 including pause. HitPause: attacker hitPause f319-329 (11 frames); c press f321 writes helper -1 f321; root sync f322 while root `hitPauseTime=8` and state time 5; primary destroy f322; 22 ghosts f322-343. | native-full-engine-measured |

Total raw live evidence: 8 scenarios, 2,046 logical action frames (sum of
scenario frame counts), 55,494 raw NDJSON records; reduced evidence JSON is 1,267,730 bytes. No scenario used `+1`
writes of root/helper `var(59)`: all measured root and primary
var(59) writes in these scenarios are `-1` (root 8, primary 30000 8, ghost 30000 0). See section 6 for limits
about positive branch reachability.

## 1. Evidence grades, pinned reference and artifacts

Pinned public reference: `ikemen-engine/Ikemen-GO` commit
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`.

| Grade | Used for |
|---|---|
| `native-full-engine-measured` | Windows engine built from the pinned source plus `tools/R19S_ParentHelperLifecycleAudit/instrumentation.patch` (4 files: `char.go`, `bytecode.go`, `input.go`, `system.go`; 48 insertions, 1 deletion) and new observation-only file `r19s_probe.go`. It executes real identity/state/controller/helper-pool/command-buffer logic. Scenario button windows are injected in `CommandList.InputUpdate` after local device sampling; one scenario also uses root `inputFlag` (AssertInput style). Each frame records tracked actors 0/30000/40000/7600/99999, own/parent command buffers, own var slots, timer fields, active state and ordered lifecycle events. |
| `static-source-anchor` | Archive line/topology facts and pinned engine anchor lines (`pinnedEngineBlobs` and 41 `engineAnchors` in corpus JSON; all six pinned blobs match their SHA-1). Used for controller attachment, State -2/-3/-1 execution guards, keyctrl bit meaning, helper buffer allocation, helper trigger skipping `CSF_destroy`, `numHelper` skipping `CSF_destroy`, forced intro exit and roundState mapping. |
| `static-source-anchor-plus-model` | Attribution of a measured write/destroy to a specific archive trigger branch (7600 var(1) branch: Start word vs timer threshold vs RoundState>=2; 30000 DestroySelf branch; root sync branch). Frames, old/new values, active buffers and event order are native-measured, but the engine probe does not hook individual trigger expressions. |
| `unproven` | Stock binary without hooks, multi-round reset/RoundsExisted>0, round end/KO continuation, SuperPause, automatic CPU cheat scheduler, netplay/rollback, tag/team/simul modes, other characters/palettes, and a complete match beyond the tested frames. See section 7. |

Artifacts (all pure ASCII):

- `docs/r19s/parent-helper-corpus-evidence.json` (144,713 bytes)
- `docs/r19s/parent-helper-live-evidence.json` (1,267,730 bytes)
- `tools/R19S_ParentHelperLifecycleAudit/r19s_probe.go`
- `tools/R19S_ParentHelperLifecycleAudit/instrumentation.patch`
- `tools/R19S_ParentHelperLifecycleAudit/parent_helper_corpus_audit.py`
- `tools/R19S_ParentHelperLifecycleAudit/parent_helper_live_replay.py`
- `tools/R19S_ParentHelperLifecycleAudit/scenarios.json`
- `tools/R19S_ParentHelperLifecycleAudit/fixtures/{r19s_def.def,r19s_dummy.cmd,r19s_pause_rs1.cns,r19s_pause_rs2.cns,r19s_passive.cns}`
- `tools/R19S_ParentHelperLifecycleAudit/test_parent_helper_lifecycle_audit.py`

Recorded hashes:

- Authorized archive SHA-256: `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`
- probe source SHA-256: `da7d0dd31d37c8bd654a915887f8cbe81528340ce0ce49527bb42d6bd5905664`
- instrumentation patch SHA-256: `fb7fc5b052bc441eab64a71cae9f3238de49b014904f4e00e0a318d9ce24da79`
- scenarios SHA-256: `e8b3a12c94132fdc6e9b5306039929b3848246723c98a7ad45b79d58e514b5c2`

Pinned engine blobs: `char.go` `82c17cfd35a9a404979b97f0aa708b10a441e837`,
`bytecode.go` `f8e6981c11a59f191220192473ba185c3e5bb9f1`, `compiler.go`
`d83faf938e32869c1da03ee37be7405e14140a58`, `system.go`
`3d1adce48d8ad64babb590fe865af41966612029`, `input.go`
`68f7f0bed4d277ee790f0c017d225ee7e3309f39`, `common.go`
`a741eab79603480e04b31b126971a21dcec71e7c`.

## 2. Harness settings and fixtures

The disposable runtime is a copy of the pinned head-5dac5caf build outside
git. `save/config.ini` sets `ButtonAssist = 0`; `data/fight.def` shortens only
fight-screen display delays (`start.waittime=3`, round displaytime=1,
`fight.sndtime=0`, `callfight.time=2`, `ctrl.time=3`). No archive script,
engine rule or shared project code is altered.

Original fixtures (all authored for R19S in `fixtures/`):

- `r19s_pause_rs1.cns`: waits in intro state 190, enters state 900 once during
  RoundState 1, issues `Pause` time 12/movetime 0/endcmdbuftime 0 at state time
  0, marks var(1)=1 and returns to 190. Its trivial intro lets the engine intro
  clock reach zero quickly (RoundState 2 at f10 during Pause), which exposes the
  RoundState>=2 branch of 7600 while paused.
- `r19s_pause_rs2.cns`: same pause shape triggered from state 0 at RoundState 2
  time 4, mirroring R19R pause timing.
- `r19s_passive.cns`: passive target placed 30 units away so archive Terry's
  normal attack connects and enters attacker HitPause.

CLI: `-p1 <def> -p2 <def> -s stages/kfm.def -time 99 -rounds 1 -windowed
-nojoy -nosound`. Seed 1337 at frame 0. The probe injects scenario button
bits at the single shared sample point for a seat (root and that seat's
helpers), keyed by seat; it never writes archive files.

## 3. Static corpus findings (archive + pinned engine anchors)

### 3.1 Effective state attachment is the enclosing Statedef

The pinned CNS compiler scans `[Statedef N]` headers and treats subsequent
`[State X, label]` blocks as controllers of the current `N`, ignoring `X`
(`compiler.go` anchors `stateCompileCNS` 7173, bracket check 7247). Positive
duplicate statedefs keep the first definition (`positiveStatedefFirstWins`
7499); negative states merge previous content (`negativeStatedefMergesOld`
7230). Consequences measured from the corpus:

- `Terry-2-3.cns` line 2 opens Statedef -2 with 190 controllers. Its state -3
  header does not start until line 1931 (15 controllers). Helper creation
  controllers at lines 150 (40000), 165 (7600), 185 (99999), 213 (9900), 226
  (7500), 242 (7510), 303 (7530), 321 (7540), 439 (6500), 1249 (8100) all
  attach to Statedef -2. Only 7600 and 99999 carry the incorrect `-3` label.
- `Terry.cmd` Statedef -1 starts at line 589 and holds 236 controllers,
  including 5 Helper controllers (lines 1843, 1856, 1876, 1891, 1906). Only
  line 1843 (30000, keyctrl 1) lacks a guard that excludes generic helpers;
  1856-1906 use `!ishelper` or helper-id guards and var(59)=1 conditions.
- Root sync is State -1 line 1950: VarSet var(59) from
  `Helper(30000),var(59)` with `ignorehitpause=1`, guarded by `!IsHelper`,
  `NumHelper(30000)` and truthy `Helper(30000),var(59)`. Four helper redirect
  controllers sit at lines 1922/1928/1935/1941 (State 30000/30100/30200/30250).
- `Config.cns` has a single Statedef 40000 (line 4) with 42 controllers; its
  `[State 7600, ...]` labels (12), `[State -1, ...]` (6) and `[State -2, ...]`
  (13) are all controllers of helper 40000, not of State 7600 or global
  states. `Helper.cns` Statedef 99999 has 88 controllers; its trailing 12
  blocks labeled `-2` also belong to Statedef 99999.
- Statedef 0 (`common_kof.cns` line 30) contains DestroySelf guarded by
  `IsHelper` at line 52, but neither 7600 nor 99999 ever changes to state 0
  because their SelfState-0 controllers are guarded by `!ishelper`.

### 3.2 Why only roots create parents and only keyctrl helpers run State -1

`CharList.actionRun` (`char.go:12434`) runs state -3 only for player-type
chars or `keyctrl[2]` (line 12446), state -2 only for player-type or
`keyctrl[1]` (12453), state -1 only when `ss.sb.playerNo == playerNo` and
`keyctrl[0]` (12460). Roots default `keyctrl = {true,true,true,true}`
(`3861`); helpers default `{false,false,false,true}` (`3865`). The helper
controller's `keyctrl = 1` sets only index 0 (`bytecode.go:6201,6205`), so
helpers 7600/99999/30000 with keyctrl=1 execute shared State -1 but not
State -2 or -3; helper 40000 with keyctrl=0 executes neither, and shares the
root command list (`Char.tick`, `char.go:13036,13044`).

Own-buffer split: `Char.tick` allocates a new `[]CommandList` and a fresh
`InputBuffer` when `keyctrl[0]` is true (`13033-13043`); otherwise it aliases
`sys.chars[playerNo][0].cmd` (13044). `CharList.commandUpdate`
(`char.go:13861`) calls `InputUpdate` only for the root or a helper whose
`&c.cmd[0] != &root.cmd[0]` (`13904-13905`). Sync local input is sampled from
the controller's seat remap (`input.go:2770,2811`); helpers inherit the
controller from their creator (`char.go:7210`), so a seat's buttons reach
both root and keyctrl helpers into independent buffers. AI-controlled
helpers (controller < 0) sample independent AI input instead and skip
command steps without `/` (`input.go:2599-2606`; R19O measured this).

`numHelper` (`char.go:6177,6186`) counts helpers of the current char's seat
and skips entries flagged `CSF_destroy`; `helper[...]` resolution
(`char.go:5252-5253`) also skips them. `CharList.update`
(`char.go:14036-14044`) prunes `CSF_destroy` helpers and calls `destroy()`;
`destroy()` calls `sys.charList.delete(c)` (`char.go:7133`). `globalTick`
runs `charList.tick()` (`system.go:3220`) which allocates buffers for helpers
born earlier in the same action tick.

### 3.3 Helper 7600 controller map and timer

Helper 7600 (`Helper.cns` header 1478, type S, movetype I, physics N, ctrl 0,
anim 9999) has 29 controllers. Key lifecycle entries in order:

| Order | Line | Type | Lifecycle role |
|---:|---:|---|---|
| 0 | 1485 | SelfState 0 | Trigger `!ishelper`; never fires for the helper. |
| 1-5 | 1490-1513 | AssertSpecial / NotHitBy / PosSet / Turn / CtrlSet | Invisible, non-hittable, pinned near root, forced ctrl=0. |
| 6-13 | 1520-1569 | PlaySnd / ParentVarAdd / ParentVarSet | Own buffer command queries at 6,7,10,11; parent writes root var(9)=1 then 0, var(10); own var(3) `:=` edge in triggers at lines 1551/1565. |
| 14-19 | 1576-1657 | Explod / RemoveExplod | Root-var driven UI elements. |
| 20 | 1659 | VarSet var(1)=1 | triggerall RoundState>=1; trigger1 command literal (public start word), trigger2 var(2)>=Helper(40000),var(1)*60+1, trigger3 RoundState>=2. |
| 21 | 1667 | VarSet var(2)=0 | Trigger RoundState=0. |
| 22 | 1672 | VarAdd var(2)=1 | Trigger RoundState>=1. |
| 23-27 | 1677-1725 | PlaySnd / RemoveExplod / Explod | Decision display. |
| 28 | 1727 | DestroySelf | Trigger var(1)=1. |

There is no ChangeState; `hasChangeState=false`, `hasDestroySelf=true`,
`hasSelfState=true`. Controller-level `persistent=0` appears on the creation
block in State -2 (`Terry-2-3.cns:180`), not as a helper parameter. Own vars
written are 1 and 2; parent writes target root vars 9 and 10. With helper
40000's var(1)=5 (`Config.cns:15`), the timeout threshold is
5*60+1 = 301 increments. Because order 20 evaluates before order 22's increment
in the same state tick, reaching the threshold is a one-frame event: the
increment that produces 301 is not seen until the following frame's order 20.

### 3.4 Helper 99999 controller map and ownership

Helper 99999 (`Helper.cns` header 1911, 88 controllers) owns a long hold and
command-latch table:

- Order 0 (line 1918): SelfState 0 guarded by `!ishelper`.
- Order 1-5: AssertSpecial / NotHitBy / PosSet / Turn / CtrlSet.
- Order 6 onward: paired VarSet/VarAdd controllers keyed by command queries
  (41 controllers contain command literals) and own vars; fvars 1..6 are
  written by trailing blocks labeled `-2` (effective Statedef 99999).
- No `DestroySelf` and no `ChangeState` exist in the state; `parentVarWrites`
  is empty. 82 own-var write controllers exist (var and fvar).
- Root-side consumers read helper 99999 vars through redirect:
  `Terry.cmd` has 77 lines of `helper(99999),var(...)` reads (specials, guard,
  neutral holds), `common_kof.cns` has 2 (jump sysvar), and
  `Terry-2-3.cns:406` reads `helper(99999),var(6)` in a root State -2
  controller. Its own buffer is required for its command triggers; keyctrl=1
  gives it own buffer and State -1 execution.

### 3.5 Shared State -1, parents as 30000 creators, and State 30000

`Terry.cmd:1843` creates 30000 when `!NumHelper(30000)` and `!var(59)`, with
name-independent helper parameters: state 30000, keyctrl 1, max pause/super
timers, position 9999,9999. In a helper's State -1 execution, `var(59)` is the
helper's own value (0 for 7600/99999) while `NumHelper(30000)` counts living
30000 helpers of that seat (`char.go:6186`). Therefore a living 7600 or 99999
creates 30000 whenever no living 30000 exists; if root var(59) is truthy the
new helper destroys in the same tick.

State 30000 (`Terry.cns` header 2712, 7 controllers):

| Order | Line | Type | Detail |
|---:|---:|---|---|
| 0 | 2717 | SelfState 0 | Guard `!ishelper`. |
| 1-3 | 2722-2733 | AssertSpecial / HitBy / AttackDist | Invisible, invulnerable, no hit range. |
| 4 | 2738 | VarSet var(59)=-1 | Own var(59) = -1 on press/hold trigger set. |
| 5 | 2754 | VarSet var(59)=1 | Guard `!var(59) && !root,var(59)`; trigger set includes command queries. |
| 6 | 2762 | DestroySelf | `triggerall = IsHelper`, `trigger1 = root,var(59)`. |

Order 4 precedes order 5, so a matching press writes -1 first and the +1
guard then sees truthy own var(59) for the rest of the tick. Across all eight
live scenarios, every measured root/primary write was -1 and no +1 write
occurred.

- Raw trace sequence order for a ghost in prehold f4 (regenerated raw trace):
  helper-create for the 30000 ghost at seq 184 under run label of parent 7600;
  after-actionRun 7600 at seq 186; after-actionRun 99999 at seq 187 (99999 runs
  State -1 but creates nothing because the ghost still counts as a living 30000);
  ghost DestroySelf call at seq 192 under the ghost's own run label with
  self=true, then same-frame removal. These seq numbers come from the raw NDJSON
  run (not embedded in the reduced JSON).

State -1 root sync line 1950 runs for roots (guard `!IsHelper`), and carries
`ignorehitpause=1`; hence it can copy `Helper(30000),var(59)` during HitPause
when other State -1 controllers are skipped.

### 3.6 Root intro chain and helper-7600 dependency

- `common_kof.cns` 5900 (header 3977) has ChangeState value 190 at line 4038
  (round 1 conditions).
- `Terry.cns` 190 (header 881) runs VarRandom v=0 range 0,2 at line 887, then
  ChangeState at time=1: line 893 -> 194 (opponent name guard), 901 -> 195,
  908 -> 191 when var(0)=0, 914 -> 192 when var(0)=1, 920 -> 193 when
  var(0)=2.
- States 191/192/193/194/195 each contain one exit ChangeState to state 0
  requiring both an animation element time threshold and `numhelper(7600)=0`:
  191 line 959 `AnimElemTime(16)>=4`, 192 line 997 `AnimElemTime(21)>=4`,
  193 line 1035 `AnimElemTime(11)>=4`, 194 line 1073 `AnimElemTime(11)>=4`,
  195 line 1106 `AnimElemTime(15)>=4`.
- The engine also has a timer path: when `sys.intro` reaches 0 in
  `System.stepRoundState` (`system.go:3312`), living fighting roots are forced
  to state 0 via `selfState(0,...)` (`system.go:3345`). `roundState()`
  (`system.go:1887`) maps intro > ctrl_time+1 to 0, intro > 0 to 1 and
  intro == 0 to 2 (`1895`).
- Helper 7600 presence gates both the 191-195 exit controllers and downstream
  creation gates: archive `numhelper(7600)` appears at creation line 168 and
  at 228/244 (ADV/EX helper creation), plus the five intro exit triggers.

## 4. Live scenario suite

All scenarios ran on the instrumented pinned engine with the authorized archive
character and original fixtures. Frame numbers are logical action ticks from the
first action frame. "R" = root, "H" = helper; slot index is `helperIndex`.

| Scenario | Setup | Max frames | Key native sequence |
|---|---|---:|---|
| `baseline_no_input_timeout` | Dual archive Terry, no input | 340 | Frame 0 births 40000/7600/99999/30000 idx 1/2/3/4 per seat. RoundState ranges 0: 0-1, 1: 2-310, 2: 311-339. Roots 5900->190 f0, 190->192/191 f1, exit to 0 f304 (after 7600 removal f303). 7600 var(2) reaches 301 f303; var(1)=1 write f303, DestroySelf accepted f303, removed f303. 99999 and 40000 persist. Root vars 56/57=6 f0, var 9=1 at f1; helper 7510 created f304 after 7600 removal; helper 8100 created f311 at RoundState 2; helper 9900 created f1. |
| `dual_start_s_early` | Dual Terry, P1 Start word f8-9, P2 f12-13 | 240 | Both seats' helper 7600 reads its own Stage 7600 buffer: `ks` (c,z,s key counters) equals [-8,-8,1] while input active; var(1) 0->1 f8 (P1) and f12 (P2), DestroySelf accepted and removal same frame. Primary 30000 writes -1 f8/f12, root sync writes -1 same frame f8/f12. Primary 30000 DestroySelf/removal f9/f13. Roots leave intro f163 (P2 state 191) and f194 (P1 state 192); RoundState 2 f201. Ghost 30000: P1 231 (f9-239), P2 227 (f13-239), all parent 99999, same-frame destroy/remove, 0 cmd_init. |
| `prehold_c_f0_p1_long` | Dual Terry, P1 holds c from f0 | 345 | f0 births and own buffers; f1 primary 30000 own var(59) and root var(59) both 0->-1 in same tick (helper 30000 runs before root); root 190->192 f1; RS 0->1 f2. Primary 30000 DestroySelf accepted and removed f2. Ghost 30000 P1 total 343: parent 7600 created 302 ghosts on f2-303, then parent 99999 created 41 ghosts on f304-344. All same-frame destroy/remove, no cmd_init, max 1 per frame. 7600 timeout still f303; P2 stays idle with primary 30000 alive. |
| `prehold_z_f0_p2_long` | Dual Terry, P2 holds z from f0 | 345 | Symmetric seat 2: primary 30000 destroy/removal f2; P2 ghost cycle 343 (7600 302 f2-303, 99999 41 f304-344); P1 untouched. |
| `pause_rs1_press_c` | P1 Terry vs pause-once RS1 fixture; P1 c f8-9 | 70 | 7600 alive while pause peak 12 f4-15; roots pauseBool true f5-16. Primary 30000 var(59) 0->-1 f8 during Pause (helper pauseBool false, own buffer active); root cannot run State -1 while paused, so root var(59) sync occurs only at f16 (first action tick with pausetime 0); primary DestroySelf/removal f17. 7600 keeps its timer during Pause (var(2)=8 at f10) and RoundState 2 already reached f10, so 7600 var(1) 0->1 f10 and DestroySelf/removal f10 while root remains paused. Roots are forced to 0 f9 when intro clock hits zero. 99999 own var(8) latches f8 (0->3->2), f9 2->1, f10 1->0. Ghost 99999 53 f17-69 all same-frame. |
| `pause_rs2_ghost` | P1 Terry vs pause fixture at RS2 time 4; P1 c at RS2+3 (f314-315) | 344 | RS2 f311; P1 c write primary -1 f314; root enters state 760 f314 and syncs var(59)=-1 f315; P2 enters pause state 900 f315; pause peak 12 f316-327; roots pauseBool true f317-328. Primary 30000 DestroySelf accepted and removed f316. Ghost 99999 P1 28 f316-343, all same-frame destroy/remove, 0 cmd_init, including every Pause frame 316-327 while roots paused. Root state 760->762 f328, 762->0 f329. |
| `hitpause_attack_then_c` | P1 Terry vs passive target; root AssertInput a at RS2+3 (f314), shared c at RS2+10 (f321-322) | 344 | Root State 235 attack from f314; P2 enters state 5000 at f318. P1 hitPause frames 319-329 (11 frames). Primary 30000 writes -1 f321 during hitpause. Root var(59) sync writes -1 f322 while root hitPauseTime=8 and state time 5 (ignorehitpause=1 controller). Primary DestroySelf/removal f322. Ghost 99999 22 f322-343, all same-frame during hitpause window too. Root exits 235->0 f341. |
| `press_x_latch` | Dual Terry, P1 taps x at f6 | 18 | 99999 own var(0): set 0->3 f6, add 3->2 f6, 2->1 f7, 1->0 f8 (independent own latch). Helper 30000 writes -1 f6, root sync -1 f6, primary DestroySelf/removal f7. Ghost 11 f7-17 parent 7600 (7600 remains alive through end of 18-frame run). |

### 4.1 Controller order and destroy attribution notes

- Frame snapshots are recorded after `commandUpdate` (`after-command`), before
  `actionPrepare`/`actionRun`. During a frame, events and individual actionRun
  traces show exact ordering. Event ordering in baseline frame 0:
  root State -2 executes 40000 -> 7600 -> 99999, then root State -1 executes
  30000; all four are in the helper pool before the frame's `CharList.update`.
- At f1, run order shows helper 30000 (movetype A, priority 5) before roots
  (priority 4), then idle helpers 40000 (id lowest), 7600, 99999 (priority 2).
  This explains why a primary 30000 write can precede root State -1 sync in
  the same frame, while a parent 7600/99999 ghost creation happens after
  roots and before later helpers.
- Ghost parent transition at prehold f303/f304 matches run order: on f303,
  7600's actionRun executes shared State -1 first (creating a ghost that is
  destroyed in the same frame), then its own State 7600 DestroySelf; 7600 is
  removed in that frame's `charList.update`. On f304, 7600 is absent, so the
  next State -1 helper creator in order (99999) creates the ghost.
- Why ghost 30000 does not survive: it is appended to the helper pool and its
  actionRun runs in the same tick because `CharList.action` uses an index-based
  loop (`char.go:14018`). With cmd nil it writes no var(59); State 30000
  DestroySelf sees truthy root var(59) and marks `CSF_destroy`; `charList.update`
  removes it later in the same logical tick. Since it never reaches
  `globalTick`'s `charList.tick` (`system.go:3220`), no `cmd_init` event exists.
- 7600's f303 destroy in baseline is attributed to the timer branch: var(2)
  was 300 at f303's start (from snapshot) and 301 at f303 after increment;
  at f303 the order-20 VarSet triggers saw 301. Start-word scenarios instead
  destroy 7600 at f8/f12 with var(2) only 6/10, so only the command branch
  (with RoundState>=1) could fire; pause_rs1 destroys at f10 while var(2) is
  small but RoundState switched to 2, matching the RoundState>=2 branch.
  These branch names are `static-source-anchor-plus-model`; frames and values
  are native-measured.

## 5. Variable, input and ownership matrix

| Entity | Command buffer | State -1 execution | Own vars written | Parent/root vars |
|---|---|---|---|---|
| Root | default own buffer (keyctrl 15) | yes | var(59) on sync/command paths; var(57)/var(56) from 40000 | parent of all helpers |
| H40000 | keyctrl 8: keyctrl[0]=false, aliases root cmd list; cmdInit own=false observed | no (keyctrl[0]=false) | var(1)=5, var(3)=1, var(4)=0, var(10)=1 etc | ParentVarSet root var(57)=6, var(56)=6, var(24)=0; var(31)=1 |
| H7600 | keyctrl 9: own buffer, own=true observed f0 | yes | var(1) decision, var(2) timer (var(3) trigger-side edge) | ParentVarAdd/Set root var(9), var(10); reads `Helper(40000),var(1)` and `Root,var(...)` |
| H99999 | keyctrl 9: own buffer, own=true observed f0 | yes | 82 own var/fvar write controllers; fvars 1-6; latches respond to own buffer inputs | none (no parent writes); root reads via `helper(99999),var(...)` -> 77 Terry.cmd + 2 common_kof reads |
| H30000 primary | keyctrl 9: own buffer, own=true observed f0 | yes | var(59) wrote -1 only in measured runs; 0 writes in baseline | DestroySelf reads `root,var(59)`; State -1 read by root sync via `Helper(30000),var(59)` |
| H30000 ghost | no cmd_init ever observed (cmd nil until removal) | runs the same tick via index-based loop (actionRun reaches State -1 then State 30000; event trace confirms destroy) | none observed | DestroySelf reads `root,var(59)`; removed same tick |

## 6. Cross-scenario invariants and coverage

- Two seats are covered simultaneously in `baseline_no_input_timeout`,
  `dual_start_s_early`, the two pre-hold scenarios and `press_x_latch`; seat 2
  ghost/side effects are separately confirmed in the P2 pre-hold scenario.
- Start early end is covered in `dual_start_s_early`; both seats press Start
  separately (P1 f8, P2 f12) and both root intro animations exit on their own
  animation gates (P2 f163, P1 f194), not merely because RoundState changed.
- No-input timeout is covered in baseline and in the pause/hitpause scenarios
  before f303; exact timeout frame 303 is reproduced in every scenario where
  7600 is not destroyed early.
- Pause coverage: `pause_rs1_press_c` keeps 7600 alive during a Pause and shows
  its timer continuing while roots are paused, plus deferred root sync and
  RoundState>=2 self-destroy; `pause_rs2_ghost` shows 99999 ghost creation
  through the whole 12-frame Pause window.
- HitPause coverage: `hitpause_attack_then_c` uses root-only `inputFlag`
  AssertInput to start an attack without helper command buffer involvement,
  then shared c during attacker hitpause; sync executes under
  `ignorehitpause=1`, primary destroy and ghost cycle run during hitpause.
- Ghost lifecycle invariants across all scenarios: 1,258 ghost births (615 by
  parent 7600 and 643 by parent 99999), 1,258 same-frame DestroySelf acceptances,
  1,258 same-frame removals, 0 `cmd_init`
  events, 0 ghost var(59) writes, max 1 ghost birth per seat per frame.
- Primary 30000 invariants across all scenarios: 13 root-created primary births
  (2+2+1+1+1+2+2+2); the 8 primary 30000 `var(59)` write events are the `-1`
  writes on frames 1/8/12/etc., not the birth count.
- Baseline downstream side effects of 7600 removal are visible and consistent
  with archive gates: 7510 created f304 (same seat) and 8100 created f311 at
  RoundState 2; in dual-start these occur at f9/f13 and f201 respectively.
- Archive references in evidence remain structural only; corpus JSON records
  controller types, line numbers, var indices, trigger feature tokens and
  counts, never raw archive command names or source text.

## 7. Limits and unproven items

- Not run: uninstrumented stock binary, SuperPause, automatic CPU cheat
  scheduler, netplay/rollback, tag/team/simul modes, other characters or
  palettes, rounds beyond the first (RoundsExisted>0), round-end/KO continuation
  or next-round reset of persistent helpers 99999/40000.
- The pause_rs1 fixture is original and deliberately tiny; its intro clock
  reached zero at f9/f10 during Pause, which exposed the engine forced
  selfState(0) path. This path is engine-measured for that fixture and should
  not be read as archive intro animation timing. Archive intro timing is
  measured with dual archive Terry in baseline and dual_start scenarios.
- No scenario reached a positive root/helper var(59) write. Absence of +1
  writes in these eight scenarios verifies only measured inputs; it does not
  prove the +1 branch is unreachable under every possible command/hold clock
  (for example AI cheat scheduling or longer command histories were not run).
- HitPause was measured on the attacker side with the passive original fixture
  target (which shows HitPauseTime=0, hitShake=13 at this pin); victim-side
  HitPause behavior for archive Terry was not measured in this round.
- Branch attribution inside State 7600/30000 and State -1 remains
  static-source-anchor-plus-model, not a trigger-expression-level probe.
- Total observation windows end at 344 frames; a full timed match, long
  ghost-cycle counters beyond these windows, and memory/handle effects of
  hundreds of same-frame helper allocations were not profiled.

## 8. Reproduction

From repository root, on an isolated checkout with the built probe runtime
(`build/probe-runtime` from the isolated worktree; not committed):

```bash
# static-only run (no archive or runtime environment)
python -B -m unittest tools.R19S_ParentHelperLifecycleAudit.test_parent_helper_lifecycle_audit -v

# full run with environment-gated regeneration checks
R19S_ARCHIVE=/path/to/authorized-archive \
R19S_REF_SOURCE=/path/to/pinned-ikemen-go/src \
R19S_RUNTIME=/path/to/build/probe-runtime \
R19S_DLL_DIR=/path/to/mingw64/bin \
python -B -m unittest tools.R19S_ParentHelperLifecycleAudit.test_parent_helper_lifecycle_audit -v
```

Direct regeneration commands used for the committed JSON:

```bash
python -B tools/R19S_ParentHelperLifecycleAudit/parent_helper_corpus_audit.py \
  --archive <authorized-archive> --source <pinned-src> \
  --output docs/r19s/parent-helper-corpus-evidence.json

python -B tools/R19S_ParentHelperLifecycleAudit/parent_helper_live_replay.py \
  --runtime <probe-runtime> --archive <authorized-archive> \
  --raw-dir <ignored-raw-dir> --output docs/r19s/parent-helper-live-evidence.json \
  --dll-dir <mingw64-bin> --timeout 90
```

Observed test results (run in this isolated worktree):

- Without environment variables: 24 tests run, 22 passed and 2 skipped
  (`OK (skipped=2)`, about 0.15s). Only the archive/corpus and full-live
  regeneration tests skip; static and evidence-contract tests all run.
- With all four environment variables set (including the archive and
  disposable probe runtime): 24 tests run, 24 passed, 0 skipped
  (`OK`; measured wall times 62.419s and 61.128s on two runs). Both environment tests recompute their JSON from
  scratch and compare bytes against the committed JSON files; the archive
  test also checks non-ASCII private command names do not appear in evidence.
