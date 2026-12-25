# R19T: Terry State 30000 HitBy and AttackDist(0) audit

Independent audit on branch `codex/r19t-state30000-guard-audit`, based on
R19S commit `4f7216a` (which contains R19M/R19N/R19O/R19R/R19S). No shared
importer, BattleCore, CI workflow, existing test, setting, formal package,
`main` or PR was modified. This branch adds only audit tools, original
fixtures, two desensitized evidence JSON files and this report, plus the
R19S report front-page count correction described in section 9.

## 0. Result summary

| Item | Static result | Native live result | Evidence grade |
|---|---|---|---|
| HitBy controller in State 30000 | Order 2, header line 2727, `type = hitby`, single `trigger1 = 1` (always true, no `triggerall`). Legacy keys `value` and `value2` are both present and empty. INI parsing preserves the empty `value` key; the legacy `value` branch sets slot 0 and parses the empty attr string to mask 0. `value2` is skipped because the legacy `value` branch already set `any=true`. Defaults: `time=1`, `not=false`, raw `playerno=-1` stored as `-2`, `playerid=-1`, `stack=false`, `clsn.group/index=-1`. | Applied on both seats' primary 30000 on birth frame 0 and on every subsequent frame while State 30000 runs: `hitby_apply` slot 0, applied true, attr 0, time 1, playerno -1, playerid -1, stack false, clsn -1, not false, previous slot inactive. `hitby` snapshot slot 0 is `[i=0, flag=0, time=1, not=false, pno=-2, pid=-1, stack=false, cgrp=-1, cidx=-1]`. | static-source-anchor + native-full-engine-measured |
| HitBy mask semantics and scope | `checkHitBySlot` for `not=false` and flag 0: `attrCheck = flag >= 0` is true, `scaMatch = flag&attrsca != 0` is false, `atkMatch = flag&ghdattr&^ST_MASK != 0` is false, so `allMatch` is false. The non-stack slot makes `nonStackHit=false`; `checkHitByAllSlots` returns false for every attack attribute, so the helper is immune to all HitBy-checked attacks while the slot is active. `c.hitby[8]` is per character. | Root and other archive helpers never receive a `not=false` HitBy slot from State 30000; their own NotHitBy slots remain unchanged. The helper 30000 itself is the only archive actor with an active `not=false` flag-0 slot. An original fixture running the same empty HitBy survived an archive attack for 344 frames with life 1000. | static-source-anchor + native-full-engine-measured |
| HitBy duration and refresh | Default `time=1`; `actionPrepare` decrements active `hitby[i].time` when not paused and not in HitPause and clears the slot at 0. State 30000 runs `trigger1 = 1` every action tick and resets slot 0 to time 1. | Primary 30000: after-prepare snapshot shows the slot cleared on every frame after birth (329/329 frames in the 330-frame pause run, 322/322 in the hitpause run), then after-actionRun shows slot 0 time 1 again. Every `hitby_apply` event has `prevActive=false`, proving clear-then-refresh rather than timer accumulation. Slot stays active on all 8 birth/baseline frames, all 330 pause-run frames and all 323 actionRun frames in the hitpause run. | native-full-engine-measured + static-source-anchor |
| HitBy birth frame and second-generation ghost | `helperInit` calls `actionPrepare` on the new helper before the appended helper's `actionRun`; State 30000 then applies HitBy/AttackDist in the same tick. Command allocation happens later in `Char.tick` during `globalTick`; a ghost destroyed in the same tick is removed by `charList.update` before `globalTick`. | Primary 30000 on frame 0: `helper_create` snapshot has `cmd=false`, `hitby=[]`, guard distance all zero; its own `after-actionRun` snapshot has `cmd=false`, `mt=A`, slot 0 active time 1, guard distance `[0,0,1000,1000,4,4]`; `cmd_init` own=true occurs later on frame 0. Ghost 30000: `helper_create` snapshot `cmd=false`, `hitby=[]`, guard distance zeros; same frame events in order `state_change` 0->30000, `helper_create`, `hitby_apply`, `attackdist_apply`, `destroyself_call` accepted, `char_remove`; zero `cmd_init` events; birth `after-actionRun` snapshot has `cmd=false`, slot 0 active and guard distance `[0,0,1000,1000,4,4]`. | native-full-engine-measured + static-source-anchor |
| AttackDist(0) controller | Order 3, header line 2733, `type = AttackDist`, single `trigger1 = 1`, only `value = 0` (single argument); no `width`, `height`, `depth` or `redirectid`. Compiler maps `value`/`width` to axis x, `height` to y, `depth` to z. Single-argument x sets only `guard_dist_x[0] = Max(0, 0 * redirscale) = 0`; `guard_dist_x[1]`, y and z are untouched. | `attackdist_apply` events for primary and ghost 30000: axes `["x"]`, argCounts `[1]`, after always `[0,0,1000,1000,4,4]`. On state entry the first event is before `[230,0,1000,1000,4,4]` -> after `[0,0,1000,1000,4,4]`; on later frames before is already `[0,0,1000,1000,4,4]` -> after unchanged. | static-source-anchor + native-full-engine-measured |
| AttackDist default and persistence | StateDef 30000 has no `hitdefpersist` parameter, so state entry resets `guard_dist_x/y/z` from `size.attack.dist`: archive `Constants.cns` line 32 sets `attack.dist=230`; engine defaults are width back 0, height `[1000,1000]`, depth `[4,4]`, giving `[230,0,1000,1000,4,4]` before AttackDist. AttackDist has no timer: it writes the HitDef fields, and State 30000 reapplies it every tick. | Primary 30000 guard distance is `[0,0,1000,1000,4,4]` on every actionRun and end snapshot (8/8 birth, 330/330 pause, 323/323 hitpause actionRun frames). Archive root and other helpers keep `[230,0,1000,1000,4,4]` on every frame. | static-source-anchor + native-full-engine-measured |
| AttackDist facing and range scope | Guard distance is consumed only in `hitDetectionPlayer`: when the target is not already in `inguarddist` and the attacker has `ss.moveType == MT_A`, `distX = c.distX(getter,c) * c.facing`, front check is `distX < guard_dist_x[0]`, back check is `distX > -guard_dist_x[1]`; y/z use their own ranges. With x0=0 and archive default x1=0, `distX < 0 && distX > 0` is impossible for either facing. StateDef 30000 sets `movetype=A`, so `atktmp` becomes 1 and the helper enters this attacker path, but zero x range prevents it marking any target `inguarddist`. It does not change Clsn boxes, HitDef attr, damage or actual hit range. | P1 helper facing +1 and P2 helper facing -1 both measure guard distance `[0,0,1000,1000,4,4]`. Original fixture control at 40 units in front with facing -1: default `[160,0,1000,1000,4,4]` sets P1 `inguarddist=true` on frames 312-323 (12 frames); fixture with AttackDist(0) measures `[0,0,1000,1000,4,4]` and P1 `inguarddist` is never true. Archive root's `[230,0,1000,1000,4,4]` remains unchanged and still sets target proximity guard. | native-full-engine-measured + static-source-anchor |
| Pause and HitPause | Helper 30000 has `pauseMovetime=supermovetime=2147483647`; its `pauseBool` stays false during system Pause. `StateBlock` skips controllers only when `c.hitPause()` is true and `ignorehitpause` is false; helper 30000 `hitPauseTime` stays 0, so State 30000 runs during root Pause and root HitPause. | Pause run: Pause frames 315-324 (10), root pauseBool true frames 316-325; primary 30000 alive all 330 frames, `pauseBool=false`, slot 0 active on all 10 pause actionRun frames and all 10 pause end frames; after-prepare clears and after-actionRun reapplies on each pause frame. Pause-ghost run: primary destroyed frame 314; helper 99999 spawns 16 ghosts frames 314-329, including all 10 pause frames 315-324. HitPause run: P1 attacker hitPauseTime positive frames 319-329 (11); primary active at actionRun on 4 hitpause frames (319-322) and at end on 3 frames (319-321; destroyed on 322); c press frame 321 writes helper -1, root sync frame 322, primary destroy/remove frame 322; 22 ghosts frames 322-343, including 8 ghosts during hitpause frames 322-329. | native-full-engine-measured |
| Impact on root, self and other helpers | HitBy writes `c.hitby` of the executing char; AttackDist writes `c.hitdef.guard_dist_*` of the executing char. Neither controller uses redirect, parent writes or shared buffers. | Archive helper 30000 self: active slot 0 flag 0, guard distance `[0,0,1000,1000,4,4]`, movetype A, atktmp 1 at end/globalTick. Archive root and helpers 40000/7600/99999/9900/7510/8100 on both seats: guard distance stays `[230,0,1000,1000,4,4]`, zero `not=false` HitBy frames; 40000/7600/99999 keep only their own NotHitBy slots (`not=true`, flags 32711/7/7). In the fixture-attack scenario, helper 30000 stayed active/invulnerable on all 344 frames while P1 root was hit (state 0->5000 at frame 315, 5000->5001 at 324, 5001->0 at 336, life 1000->990). | native-full-engine-measured |

Total raw live evidence: 9 scenarios, 2,364 logical action frames (sum of
scenario frame counts), 62,781 raw NDJSON records; reduced evidence JSON is
4,623,214 bytes. Across all scenarios there are 48 second-generation ghost
30000 births (10 by parent 7600, 38 by parent 99999); all 48 apply HitBy and
AttackDist on their birth frame and are destroyed and removed on that frame
before any `cmd_init`.

## 1. Evidence grades, pinned reference and artifacts

Pinned public reference: `ikemen-engine/Ikemen-GO` commit
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`.

| Grade | Used for |
|---|---|
| `native-full-engine-measured` | Windows engine built from the pinned source plus `tools/R19T_State30000GuardAudit/instrumentation.patch` (4 files: `bytecode.go`, `char.go`, `input.go`, `system.go`; 78 insertions, 1 deletion) and new observation-only file `r19t_probe.go`. It executes real identity/state/controller/helper-pool/command-buffer/hit-detection logic. The probe adds observation hooks for HitBy/AttackDist parameter application and snapshots per-character HitBy slots, HitDef guard distance, facing, movetype/statetype, atktmp, inguarddist, pause/hitpause fields, command state and life. Scenario button windows are injected at the shared seat sample point. |
| `static-source-anchor` | Archive State 30000 topology and pinned engine anchor lines (`pinnedEngineBlobs` and 78 `engineAnchors` in corpus JSON; all seven pinned blobs match their git blob SHA-1). Used for controller attachment, compiler legacy/new syntax branches, attr mask parsing, HitBy slot checks, timer decrement, StateBlock hitpause gate, AttackDist parameter mapping, HitDef guard distance reset and guard-distance consumer. |
| `static-source-anchor-plus-model` | Compiler/engine semantic model for legacy HitBy value/value2 resolution, empty attr mask 0, single-argument AttackDist x0-only write, and branch attribution inside State 30000. Frames, values, applied parameters and event order are native-measured; individual trigger expressions are not hooked. |
| `unproven` | Stock uninstrumented binary, SuperPause, automatic CPU cheat scheduler, netplay/rollback, tag/team/simul modes, other characters or palettes, rounds beyond the first, round-end/KO continuation, state re-entry reset timing, multi-argument AttackDist height/depth, new-syntax HitBy attr/playerno/playerid/slot/stack/clsn, helper 30000 own `hitPauseTime>0` (cannot be hit while HitBy slot is active), long match/memory/handle behavior beyond tested windows. |

Artifacts (all pure ASCII):

- `docs/r19t/state30000-guard-corpus-evidence.json` (18,624 bytes)
- `docs/r19t/state30000-guard-live-evidence.json` (4,623,214 bytes)
- `tools/R19T_State30000GuardAudit/r19t_probe.go`
- `tools/R19T_State30000GuardAudit/instrumentation.patch`
- `tools/R19T_State30000GuardAudit/state30000_guard_corpus_audit.py`
- `tools/R19T_State30000GuardAudit/state30000_guard_live_replay.py`
- `tools/R19T_State30000GuardAudit/scenarios.json`
- `tools/R19T_State30000GuardAudit/fixtures/{r19t_def.def,r19t_dummy.cmd,r19t_pause_rs2.cns,r19t_passive.cns,r19t_hitby_probe.cns,r19t_guard_probe.cns}`
- `tools/R19T_State30000GuardAudit/test_state30000_guard_audit.py`

Recorded hashes:

- Authorized archive SHA-256: `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`
- Corpus evidence SHA-256: `32b72eec22e73427382ad5377bf3b3e20e5ae132a96e5058ff20aa1cd73a81b2`
- Live evidence SHA-256: `fe0960893049811b1326914598a2c80d8558d2f0fefc1d5c5c26c88b22f3a3d4`
- Probe source SHA-256: `a5947ceea8550faea9816969386889db58041b136ff4aa4bce4de82f5438d273`
- Instrumentation patch SHA-256: `e48d984e300968f456562bcc7e4f3059995381bf81f43e5c3871f69ef3ad4a30`
- Scenarios SHA-256: `62819cff11f807848d2fd9a1e819ffede05c661a8dc7d4b74850274f0e27538e`

Pinned engine blobs: `char.go` `82c17cfd35a9a404979b97f0aa708b10a441e837`,
`bytecode.go` `f8e6981c11a59f191220192473ba185c3e5bb9f1`, `compiler.go`
`d83faf938e32869c1da03ee37be7405e14140a58`, `compiler_functions.go`
`59d2e42218b59e916875348ceba8140f5f42ae17`, `system.go`
`3d1adce48d8ad64babb590fe865af41966612029`, `input.go`
`68f7f0bed4d277ee790f0c017d225ee7e3309f39`, `common.go`
`a741eab79603480e04b31b126971a21dcec71e7c`.

## 2. Harness settings and fixtures

The disposable runtime is a copy of the pinned head-5dac5caf build outside
git. `save/config.ini` sets `ButtonAssist = 0`; `data/fight.def` shortens only
fight-screen display delays (`start.waittime=3`, round displaytime=1,
`fight.sndtime=0`, `callfight.time=2`, `ctrl.time=3`). No archive script,
engine rule or shared project code is altered. The probe runtime is built
only from the pinned commit plus the committed observation patch and probe.

Original fixtures (all authored for R19T in `fixtures/`):

- `r19t_pause_rs2.cns`: original intro-to-idle fixture that enters state 900
  from state 0 at RoundState 2 time 3 and issues `Pause` time 10 / movetime 0
  / endcmdbuftime 0 at state time 0, returning to 0 at state time 22.
- `r19t_passive.cns`: passive target placed at x=-30 so archive Terry's normal
  attack connects and produces attacker HitPause (control for hit-by-fixture).
- `r19t_hitby_probe.cns`: original fixture that enters state 0 immediately,
  places itself at x=-30, and runs the exact legacy `HitBy` form
  (`trigger1 = 1`, empty `value`, empty `value2`) for the whole run.
- `r19t_guard_probe.cns`: original fixture placed at x=-30 with command-driven
  states: state 1100 (movetype A, no AttackDist), state 1101 (movetype A with
  `AttackDist value = 0 trigger1 = 1`) and state 1200 (simple HitDef attack
  using kfm animation 200). Its commands `a`/`b`/`c` are original fixture
  commands and are not archive command names.

CLI: `-p1 <def> -p2 <def> -s stages/kfm.def -time 99 -rounds 1 -windowed
-nojoy -nosound`. Seed 1337 at frame 0. The probe injects scenario button bits
at the single shared sample point for a seat (root and that seat's helpers),
keyed by seat; it never writes archive files.

## 3. Static corpus findings (archive + pinned engine anchors)

### 3.1 HitBy controller resolution

State 30000 (`Terry.cns` header 2712) has seven controllers. The HitBy block
is order 2 at line 2727:

- `type = hitby`, `trigger1 = 1`, `value =`, `value2=`. There is no
  `triggerall`, no `time`, no `redirectid`, no `ignorehitpause`, and no
  new-syntax parameter (`attr`, `playerno`, `playerid`, `slot`, `stack`,
  `clsn.group`, `clsn.index`).
- INI parsing stores the empty `value` key as an empty string
  (`common.go:1071,1087`). `hitBySub` sees the legacy `value` key
  (`compiler_functions.go:75`), adds `slot = 0` (line 77), and parses the
  empty string as an attr expression (line 78). `attrMask` over an empty
  string returns 0 (`compiler.go:734,737`). Because `any` is now true, the
  `value2` branch is skipped (line 82), so `value2` has no effect. The
  "at least one parameter" check (line 106) is satisfied by the presence of
  the legacy `value` key.
- Runtime defaults in `hitBy.runSub` (`bytecode.go:5468`) are slot -1
  (line 5469), attr -1, time 1 (line 5471), raw playerno -1, playerid -1,
  stack false, clsn group/index -1. The legacy value branch sets slot 0 and
  attr 0, so the final call is `set(0, 0, 1, -1, -1, false, -1, -1)`. `set`
  stores `playerno = pno - 1 = -2` (line 5487); `not` is false for HitBy.
- In `checkHitBySlot` (`char.go:10970`), for `not=false` and flag 0:
  `attrCheck = hb.flag >= 0` is true (line 10973), `scaMatch` is false
  (line 10974), `atkMatch` is false (line 10975), so `allMatch` is false
  (line 10992). `checkHitByAllSlots` (`char.go:10998`) treats the slot as
  non-stack and sets `nonStackHit=false` (line 11023); the result is false
  for every attack attribute. The empty `value=` is therefore an active
  universal invulnerability slot, not a no-op.
- Duration/refresh: `actionPrepare` (`char.go:12215`) decrements active
  HitBy timers only when `!pauseBool && !hitPause()` (`char.go:12285,12302`)
  and clears the slot at 0 (`char.go:12304,12306`). `actionRun`
  (`char.go:12434`) executes State 30000 every action tick because
  `trigger1 = 1`; the HitBy controller rewrites slot 0 time 1 each tick.
- HitPause interaction: `StateBlock.Run` (`bytecode.go:5059`) skips
  controllers when `c.hitPause()` is true and the block does not have
  `ignorehitpause` (`bytecode.go:5070,5072`). Helper 30000 has no
  `ignorehitpause`, but its own `hitPauseTime` stays 0 because its active
  HitBy slot prevents it from being hit; it therefore continues running
  during a root HitPause. During system Pause its `pauseMovetime` and
  `supermovetime` are max, so `pauseBool` stays false.
- Birth/ghost ordering: `helperInit` (`char.go:7229`) calls `actionPrepare`
  (`char.go:7263`) on the new helper before the appended helper is reached by
  the index-based `actionRun` loop (`char.go:14003,14018`). Command buffers
  are allocated in `Char.tick` when `c.cmd == nil` (`char.go:13034,13036,
  13044`), which runs in `globalTick`; a ghost marked `CSF_destroy` is removed
  earlier by `charList.update` (`char.go:14036`) and never reaches command
  allocation.

### 3.2 AttackDist(0) resolution and guard-distance consumer

The AttackDist block is order 3 at line 2733:

- `type = AttackDist`, `trigger1 = 1`, `value = 0`. No `width`, `height`,
  `depth` or `redirectid`.
- The compiler (`compiler_functions.go:3914`) maps `value` and `width` to
  `attackDist_x` (lines 3920-3926), `height` to `attackDist_y`, `depth` to
  `attackDist_z`. `attackDist.Run` (`bytecode.go:11664`) evaluates x first
  (line 11674), sets `guard_dist_x[0] = Max(0, value * redirscale)`
  (line 11675), and only writes `guard_dist_x[1]` when a second argument is
  present. A single `value = 0` therefore writes only x0=0; x1, y0/y1 and
  z0/z1 are untouched.
- On state entry, `StateDef.run` (`bytecode.go:5401`) has default
  `hitdefpersist = 0`, so it resets `guard_dist_x/y/z` from
  `size.attack.dist` (`bytecode.go:5417`). Engine defaults are width `[160,0]`,
  height `[1000,1000]`, depth `[4,4]` (`char.go:397-399`). The archive
  `Constants.cns` line 32 overrides `attack.dist=230`, so the state-entry
  default is `[230,0,1000,1000,4,4]`; the first AttackDist then writes x0=0
  giving `[0,0,1000,1000,4,4]`. `HitDef.reset` preserves existing guard
  distance fields (`char.go:728,813`) except for projectiles; the StateDef
  reset is the explicit state-entry restore. AttackDist has no duration
  timer: the zero persists on the character's HitDef until overwritten or
  reset, and State 30000 reapplies it every tick.
- Consumer: `hitDetectionPlayer` (`char.go:14059`) updates target
  `inguarddist` only when `!getter.inguarddist && c.ss.moveType == MT_A`
  (`char.go:14096`). It computes `distX = c.distX(getter,c) * c.facing`
  (`char.go:14098`) and checks `distX < guard_dist_x[0]` for front and
  `distX > -guard_dist_x[1]` for back (`char.go:14103`); y/z are checked
  separately. With x0=0 and archive default x1=0, the X condition is
  impossible for either facing.
- `atktmp` is set from `ss.moveType != MT_I || reversal_attr > 0`
  (`char.go:12921`). StateDef 30000 sets `movetype = A`, so the helper has
  atktmp 1 and enters the attacker guard-distance path, but its zero x range
  prevents it from setting any target's `inguarddist`. AttackDist does not
  alter Clsn boxes, HitDef attr, damage or actual hit detection; it only
  changes the proximity guard distance stored in that character's HitDef.

## 4. Live scenario suite

All scenarios ran on the instrumented pinned engine with the authorized
archive character and original fixtures. Frame numbers are logical action
ticks from the first action frame.

| Scenario | Setup | Max frames | Key native sequence |
|---|---|---:|---|
| `birth_dual_no_input` | Dual archive Terry, no input | 8 | Frame 0 births 40000/7600/99999/30000 idx 1/2/3/4 per seat. Primary 30000 `helper_create` snapshot `cmd=false`, `hitby=[]`, guard distance zeros; its own `after-actionRun` snapshot `cmd=false`, `mt=A`, slot 0 active time 1, guard distance `[0,0,1000,1000,4,4]`, atktmp 0; `cmd_init` own=true later on frame 0; end/globalTick atktmp 1. P1/P2 helper facing +1/-1. Root and other helpers keep `[230,0,1000,1000,4,4]`; 40000/7600/99999 only NotHitBy slots. |
| `ghost_prehold_c_p1` | Dual archive Terry, P1 holds c from frame 0 | 12 | Primary P1 writes -1 frame 1, root sync frame 1, primary destroy/remove frame 2. Ghost 30000 from parent 7600: 10 ghosts frames 2-11, max 1 per frame; each birth snapshot `cmd=false`, slot 0 active time 1, guard distance `[0,0,1000,1000,4,4]`; same-frame events `helper_create -> hitby_apply -> attackdist_apply -> destroyself_call accepted -> char_remove`; zero `cmd_init`. P2 primary remains active all 12 frames; root/other helpers untouched. |
| `pause_primary_rs2` | P1 archive Terry vs original RS2 pause fixture, no input | 330 | RoundState 2 at frame 311; Pause frames 315-324 (10), root pauseBool true frames 316-325. Primary 30000 alive all 330 frames; helper `pauseBool=false`, `hitPauseTime=0`. Each pause frame after-prepare clears HitBy slot, after-actionRun reapplies slot 0 time 1; guard distance zero on all frames; pause end frames all active. Root/other helpers unchanged. |
| `pause_ghost_rs2` | P1 archive Terry vs same pause fixture, c at RS2+1 (frames 312-313) | 330 | Primary writes -1 frame 313, root sync frame 313, primary destroy/remove frame 314. Ghost 30000 from parent 99999: 16 ghosts frames 314-329, including all 10 Pause frames 315-324; every ghost applies HitBy/AttackDist then destroys and removes same frame before command init. Root/other helpers unchanged. |
| `hitpause_attack_c` | P1 archive Terry vs original passive target, AssertInput a at RS2+3, c at RS2+10 (frames 321-322) | 344 | P1 enters attack state 235 frame 315; passive target enters state 5000 frame 319 and loses 22 life (1000->978). P1 attacker hitPauseTime positive frames 319-329 (11). Primary 30000 active at actionRun on hitpause frames 319-322 (4 frames; destroyed on 322) and at end on 319-321; after-prepare clears, actionRun reapplies. Helper -1 write frame 321, root sync frame 322, primary destroy/remove frame 322. Ghost 99999: 22 ghosts frames 322-343, including 8 during hitpause frames 322-329; all same-frame destroy/remove, zero `cmd_init`. Root has only its own NotHitBy state slot; helper 30000 remains the only not=false HitBy. |
| `hitby_fixture_empty` | P1 archive Terry vs original empty-HitBy fixture, AssertInput a at RS2+3 | 344 | Fixture runs legacy empty HitBy from frame 0; 344 `hitby_apply` events frames 0-343, params slot 0 attr 0 time 1, prevActive false; snapshot hitby slot 0 active on all 344 frames. P1 attack state 230 runs frames 314-332; attack misses: fixture stays state 0, life 1000, no P1 hitPause, no state 5000. Fixture inguarddist is true frames 314-321 from P1's proximity guard, but HitBy still blocks the hit. |
| `guard_default_control` | P1 archive Terry vs original guard fixture, P2 command b at RS2+1 | 326 | Fixture enters state 1100 (movetype A, no AttackDist) frames 312-323; guard distance `[160,0,1000,1000,4,4]`. P1 root `inguarddist=true` on all 12 frames 312-323. Archive root/other helpers keep `[230,0,1000,1000,4,4]`; helper 30000 zero range. |
| `guard_zero_attackdist` | P1 archive Terry vs original guard fixture, P2 command a at RS2+1 | 326 | Fixture enters state 1101 (movetype A + AttackDist value 0) frames 312-323; 13 AttackDist applies (entry before `[160,0,1000,1000,4,4]` -> after `[0,0,1000,1000,4,4]`, later before/after `[0,0,1000,1000,4,4]`). P1 root `inguarddist` is never true. Fixture guard distance values `[160,0,...]` and `[0,0,...]`; archive root/other helpers unchanged. |
| `guard_fixture_attack` | P1 archive Terry vs original guard fixture, P2 command c at RS2+1 | 344 | Fixture enters state 1200 attack frames 312-331; P1 root hit state 0->5000 frame 315, 5000->5001 frame 324, 5001->0 frame 336, life 1000->990. P2 attacker hitPause frames 316-323 (8). Helper 30000 stays active/invulnerable on all 344 frames (`not=false` slot 0, guard distance zero) yet P1 root is hit, proving helper HitBy does not protect root. P1 root victim `hitPauseTime` measured 0 while hitshaketime is 8 then 7; its own state controllers ran. Root's own HitBy `not=false` frames are zero. |

### 4.1 Frame phase evidence

- Birth frame 0: `helper_create` for primary 30000 occurs during root State -1
  actionRun before the helper's own actionRun. Its own `after-actionRun`
  snapshot has command nil, movetype A, HitBy slot 0 active time 1 and guard
  distance `[0,0,1000,1000,4,4]`; `atktmp` is still 0 at that phase and reads
  1 at `after-globalTick`/end because it is assigned in the update/tick path.
  `cmd_init` own=true occurs in `globalTick` after the helper actionRun.
- Every subsequent frame: `after-prepare` snapshot for helper 30000 has
  `hitby=[]` because the timer decremented 1->0 and cleared; its
  `after-actionRun` snapshot has slot 0 active time 1 again. This is also
  visible in the controller event stream as `hitby_apply` with
  `prevActive=false`, `prevTime=0`, `prevFlag=0` on every frame. AttackDist
  events show before `[0,0,1000,1000,4,4]` -> after the same value on every
  frame after the state-entry reset.
- Ghost birth frame: `helper_create` snapshot has command nil, empty HitBy
  and zero guard distance; after its own actionRun (same tick) it has slot 0
  active time 1 and guard distance `[0,0,1000,1000,4,4]`; DestroySelf marks
  `CSF_destroy` and `charList.update` removes it before `globalTick`, so no
  `cmd_init` event exists and no end snapshot contains the ghost.

## 5. Scope and ownership matrix

| Entity | HitBy state | Guard distance | Commands | Effect of State 30000 controllers |
|---|---|---|---|---|
| Root (archive) | no `not=false` slot; own state NotHitBy only when present | `[230,0,1000,1000,4,4]` all frames | own root buffer | none from helper 30000 |
| H40000 | own NotHitBy `not=true flag=32711 time=1` | `[230,0,1000,1000,4,4]` | keyctrl mask 8, shares root cmd | none from helper 30000 |
| H7600 | own NotHitBy `not=true flag=7 time=1` | `[230,0,1000,1000,4,4]` | keyctrl mask 9, own buffer | none from helper 30000 |
| H99999 | own NotHitBy `not=true flag=7 time=1` | `[230,0,1000,1000,4,4]` | keyctrl mask 9, own buffer | none from helper 30000 |
| H9900 / H7510 / H8100 | empty | `[230,0,1000,1000,4,4]` | as created | none from helper 30000 |
| H30000 primary | slot 0 `not=false flag=0 time=1 pno=-2 pid=-1 stack=false clsn=-1` | `[0,0,1000,1000,4,4]` | cmd nil on birth frame, own buffer from frame 0 `cmd_init`; `cmd_init` own=true | self only; HitBy blocks all attacks, AttackDist zeros x0 and prevents helper marking target inguarddist |
| H30000 ghost | same slot 0 active on birth frame | `[0,0,1000,1000,4,4]` on birth frame | cmd nil, zero `cmd_init`, removed same tick | self only; applied before same-tick DestroySelf |

## 6. Cross-scenario invariants

- All 9 scenarios: every primary 30000 actionRun frame has active slot 0
  time 1, guard distance `[0,0,1000,1000,4,4]` and movetype A; every
  after-prepare frame after birth has HitBy cleared; every `hitby_apply`
  event for helper 30000 has attr 0, time 1, slot 0, not false,
  `prevActive=false`.
- All 48 ghosts: same-frame destroy accepted, same-frame removal, zero
  `cmd_init`, controller order `hitby_apply < attackdist_apply <
  destroyself_call < char_remove` on the birth frame, birth `cmd=false`,
  birth snapshot slot 0 active and guard distance zero, max 1 ghost per seat
  per frame.
- Pause coverage: primary alive through 10 Pause frames with refresh on every
  pause frame; ghost cycle runs through all 10 Pause frames from parent 99999.
- HitPause coverage: primary runs/refreshes on 4 attacker HitPause actionRun
  frames before destroy; 8 ghosts spawn and complete on HitPause frames
  322-329; passive target hit confirms control attack connectivity.
- Fixture controls: empty HitBy blocks an archive attack for 344 frames
  despite time=1 refresh; AttackDist(0) flips a 40-unit front proximity guard
  from true (12/12 frames default) to false (0 frames zero range); archive
  helper 30000 remains invulnerable while root is hit and loses life.

## 7. Limits and unproven items

- Not run: stock uninstrumented binary, SuperPause, automatic CPU cheat
  scheduler, netplay/rollback, tag/team/simul modes, other characters or
  palettes, rounds beyond the first (`RoundsExisted>0`), round-end/KO
  continuation or next-round reset.
- Trigger-expression branch attribution inside State 30000 remains
  static-source-anchor-plus-model; frames, applied controller parameters,
  slot state and event order are native-measured.
- Helper 30000 cannot be hit while its HitBy slot is active, so its own
  `hitPauseTime>0` path (which would make StateBlock skip its controllers)
  was not reachable; only root HitPause with helper hitPauseTime 0 was
  measured. Victim root in the fixture attack showed `hitPauseTime=0` with
  hitshaketime 8->7 in this pin/fixture.
- No State 30000 re-entry was exercised (State 30000 has no ChangeState and
  primary/ghost lifecycle ends in DestroySelf); the state-entry guard
  distance reset was observed only on initial entry.
- HitBy new syntax (attr/playerno/playerid/slot/stack/clsn) and AttackDist
  multi-argument width/height/depth are not used by State 30000 and were not
  exercised live.
- Observation windows end at 344 frames; long-run memory/handle behavior of
  repeated ghost allocation was not profiled.

## 8. Reproduction

From repository root, on an isolated checkout with the built probe runtime
(not committed):

```bash
# static-only run (no archive or runtime environment)
python -B -m unittest tools.R19T_State30000GuardAudit.test_state30000_guard_audit -v

# full run with environment-gated regeneration checks
R19T_ARCHIVE=/path/to/authorized-archive \
R19T_REF_SOURCE=/path/to/pinned-ikemen-go/src \
R19T_RUNTIME=/path/to/probe-runtime \
R19T_DLL_DIR=/path/to/mingw64/bin \
python -B -m unittest tools.R19T_State30000GuardAudit.test_state30000_guard_audit -v
```

Direct regeneration commands used for the committed JSON:

```bash
python -B tools/R19T_State30000GuardAudit/state30000_guard_corpus_audit.py \
  --archive <authorized-archive> --source <pinned-src> \
  --output docs/r19t/state30000-guard-corpus-evidence.json

python -B tools/R19T_State30000GuardAudit/state30000_guard_live_replay.py \
  --runtime <probe-runtime> --archive <authorized-archive> \
  --raw-dir <ignored-raw-dir> --output docs/r19t/state30000-guard-live-evidence.json \
  --dll-dir <mingw64-bin> --timeout 120
```

Observed test results (run in this isolated worktree):

- Without environment variables: 20 tests run, 18 passed and 2 skipped
  (`OK (skipped=2)`, about 0.9s). Only the archive/corpus and full-live
  regeneration tests skip; static, corpus, live-evidence and sanitization
  tests all run.
- With all four environment variables set (including the authorized archive
  and disposable probe runtime): 20 tests run, 20 passed, 0 skipped (`OK`).
  Both environment tests recompute their JSON from scratch and compare bytes
  against the committed JSON files; the archive test also checks non-ASCII
  private command names do not appear in committed files.

## 9. R19S report correction

The R19S report front-page row for shared State -1 and second-generation
30000 previously stated "Root-created primary 30000: 8 instances" and "Ghost
30000 ... 1,216 instances". The committed R19S live JSON actually contains
13 root-created primary 30000 births (2+2+1+1+1+2+2+2 across the eight
scenarios) and 1,258 ghost births (615 by parent 7600, 643 by parent 99999).
The value 8 is the count of primary 30000 `var(59)` write events (all -1),
not the birth count. `docs/R19S_PARENT_HELPER_LIFECYCLE_AUDIT.md` now states
13 primary births, 1,258 ghosts, and clarifies the 8 write-event count in
both the summary table and section 6 invariants. No R19S evidence or test
data was changed.
