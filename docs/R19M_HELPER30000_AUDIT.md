# R19M: helper 30000 / `var(59)` / root State -1 timing audit

Independent, read-only audit on branch `codex/r19e-m-helper30000-audit`, based on
public baseline `90aa02efdbb877c10e674bb12cedbe7d502c11ff`. No shared importer,
BattleCore, CI, existing tests, settings, formal package, `main` or PR #2 were
modified. No original archive, extracted asset or source excerpt is committed.

## 0. Summary

| Item | Result | Evidence grade |
|---|---|---|
| Helper 30000 creation | 1 site: State -1 `Terry.cmd:1843`; `type=Helper`, `stateno=30000`, `ID=30000`, `keyctrl=1`, `pos=9999,9999`, `pausemovetime=supermovetime=2147483647`; `trigger1` group = `!NumHelper(30000) && !var(59)` | archive metadata |
| Helper definition | `Terry.cns:2712` State 30000, `movetype=A`, `ctrl=0`, `anim=0`; 7 controllers in order: SelfState, AssertSpecial, HitBy, AttackDist, VarSet(-1), VarSet(+1), DestroySelf | archive metadata |
| `var(59)` writes | Exactly 3: helper-local `-1` (`Terry.cns:2738`), helper-local `+1` (`Terry.cns:2754`), root sync (`Terry.cmd:1950`) | archive metadata |
| `var(59)` reads | 341 occurrences / 340 field sites / 30 states: local 305, root 34, `helper(30000)` 2 | archive metadata |
| Root State -1 sync | `!IsHelper && NumHelper(30000) && Helper(30000),var(59)` then `var(59)=Helper(30000),var(59)`; `ignorehitpause=1`; only copies truthy values, never clears | metadata + fixed-source model |
| Missing helper | `NumHelper=0`, `Helper(30000)` is `Undefined` => sync trigger false; root value unchanged. If root var is already truthy, `!var(59)` blocks respawn and old flag remains readable by State 0 | native function + model |
| Multiple helpers | Lookup selects oldest live helper in `creationOrder`; only that helper's value can sync. If oldest is `0`, newer `1` is masked and neither retires; if oldest is truthy, both retire next tick | native function + model |
| Side / teamside | Lookup keys on `playerNo`, not `teamside`; helper copies `teamside` once at birth; root `teamside` change/facing/position swap does not break sync | fixed-source anchors + model |
| Pause / SuperPause | Root is frozen (`pauseBool`), helper keeps running because its `pauseMovetime`/`superMovetime` are `MaxInt32`; helper may write during pause, root sync and State 0 resume after pause | fixed-source anchors + model |
| HitPause | Root creation controller lacks `ignorehitpause` (skipped); root sync has `ignorehitpause=1` (runs); helper itself continues | archive metadata + fixed-source model |
| Full pinned engine / BattleCore | **Not executed** for this task | unproven |

## 1. Evidence grades and fixed reference

Pinned reference: `ikemen-engine/Ikemen-GO` commit
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`; blobs verified by Git blob SHA-1 in
`helper30000_probe.py` (`char.go`, `bytecode.go`, `compiler.go`,
`compiler_functions.go`, `system.go`).

| Grade | Meaning in this audit |
|---|---|
| `native-function-measured` | 46 observations execute unmodified pinned Go function bodies `numHelper`, `helperTrigger`, `isHelper`, `newHelper`, `CharList.add`, `CharList.updateRunOrder` over synthetic in-memory helper worlds. Minimal receiver/method stubs stand in for `Char.init`, `prepareNextRound`, etc. |
| `static-source-anchor-plus-model` | 13 replayable tick scenarios from an explicit scheduling model; 31/31 fixed-source anchor checks passed. This is a projection, not a full engine run. |
| archive metadata | Read-only scan of authorized archive SHA256 `29920333…ff4698`; 2824 controllers, 51 helper controllers, parse errors 0. Outputs counts, redacted ASTs, coordinates and graph only. |
| not executed | Full Ikemen GO binary / display run, original NewKOF BattleCore, real WAV/ACT/SFF/AIR playback, original Windows behavior. |

## 2. Desensitized dependency graph

Machine-readable graph: `docs/r19m/helper30000-dependency-graph.json`
(16 nodes, explicit edges and non-edges). Archive metadata:
`docs/r19m/helper30000-corpus-evidence.json`.

```mermaid
flowchart LR
  clock[Root State -1 clock] --> birth[Helper 30000 birth]
  nh[NumHelper 30000] -->|! gate| birth
  rv[Root var59] -->|! gate| birth
  birth --> pool[Helper slot pool]
  birth --> cmd[Helper own cmd buffer]
  pool --> st[Helper State 30000]
  cmd --> st
  st --> hv[Helper var59]
  hv -->|truthy + first helper| sync[Root State -1 sync]
  nh --> sync
  lookup[Helper 30000 lookup] --> sync
  sync --> rv
  rv -->|truthy| destroy[Helper DestroySelf]
  destroy -->|CSF_destroy excluded| nh
  destroy -->|CSF_destroy excluded| lookup
  rv --> state0[Root State 0 Turn / gates]
  pause[Pause gate] -->|skips| clock
  pause -->|helper not paused| st
```

Key non-edges: there is no direct `helper_var59 -> root_var59` write; copying
occurs only through the State -1 sync controller. `teamside`/facing has no edge
to `root_var59` or helper lookup; lookup filters `playerNo`.

### 2.1 Creation (`Terry.cmd:1843`, State -1)

- One creation site in the whole archive. State -1 has 86 controllers before
  it; the root sync controller is later in the same State -1 (`:1950`).
- Conditions are one `trigger1` group (two lines = AND):
  `!NumHelper(30000) && !var(59)`.
- Fields: `helpertype=Normal`, `stateno=30000`, `ID=30000`, `pos=9999,9999`
  (far offstage), `keyctrl=1`, `pausemovetime=2147483647`,
  `supermovetime=2147483647`, `name=<redacted>`.
- `keyctrl=1` sets `keyctrl[0]=true`: helper allocates its own command buffer
  lazily in `tick()` when `cmd==nil`; on the birth tick `cmd` is still `nil`, so
  `command()` returns false (`!keyctrl[0] || cmd==nil`).
- Helper 30000 State 30000 is `movetype=A` => run-order priority 5; an idle
  root (`move_type=I`, `helperIndex=0`) has priority 4. A newly born helper is
  appended to `runOrder` and the index-based action loop processes it later in
  the same tick.
- State -1 also guards helpers: `Terry.cmd:1922` ChangeState when
  `ishelper(30000) && stateno != 30000` -> value 30000.

### 2.2 Helper-local `var(59)` writes

| Write | Location | Gate (redacted) | Meaning |
|---|---|---|---|
| `-1` | State 30000 `Terry.cns:2738` | 12 OR branches `trigger1..trigger12`; branches 1–11 each two `Command` mentions, branch 12 `(RoundState=0 \|\| RoundState=1) && Command`; total 23 command literals; no `triggerall`, no `!var(59)`/`!root,var(59)` guard | Terminal "disabled" latch; truthy so blocks creation (`!var(59)`) and root `var59=1` branches |
| `+1` | State 30000 `Terry.cns:2754` | `triggerall = !var(59) && !root,var(59)`; `trigger1` 1 command, `trigger2` 5 commands, `trigger3` 7 commands (13 command literals total) | Terminal "enabled" latch; required by State 0 Turn (`var59=1 && ctrl=0 && teammode∈{single,turns} && p2dist x<0`) |

Both writes are in the helper's own `cnsvar`; neither writes root directly.
State 30000 controller order is VarSet(-1), then VarSet(+1), then DestroySelf.
If both command classes match on the same tick, `-1` runs first and makes
`!var(59)` false for `+1`.

### 2.3 Root State -1 sync (`Terry.cmd:1950`)

- Controller: single `VarSet`, `ignorehitpause=1`.
- Trigger (AND): `!IsHelper`, `NumHelper(30000)`, `Helper(30000),var(59)`.
- Assignment: root local `var(59) = Helper(30000),var(59)`.
- Because the RHS truthiness is part of the trigger, the root assignment runs
  only for nonzero helper value (`-1` or `1`). Zero/missing/`Undefined` performs
  no write and, importantly, does **not** clear an existing root value.
- `NumHelper(30000)` counts live 30000 helpers in that root's player slots
  (destroyed `CSF_destroy` skipped). `Helper(30000)` picks the first live
  helper with `helperId=30000` in `creationOrder` (oldest), skipping roots,
  `CSF_destroy` helpers and other `playerNo`. It is not slot-index order and not
  teamside order.
- Native measurements confirm `NumHelper(30000)` / `Helper(30000)` separation:
  oldest live helper id 11 is selected before newer id 12; after oldest is marked
  `CSF_destroy`, selection falls through to id 12; own-ID `isHelper(30000,…)`
  can still be true on a marked helper while indexed `isHelper(30000,0)` skips
  marked entries.
- Round lifecycle metadata: DEF has no `intpersistindex` => engine default
  `MaxInt32`; `resetRound` destroys non-preserve helpers and clears root slots
  `0..intPersistIndex-1`; State 5900 has two `VarRangeSet` (`value=0` and
  `fvalue=0`, default range 0..59) gated by `roundsexisted=0`. In this archive
  State 5900 exits to 190 on `roundno=1` from its first tick; on the birth tick
  root `var(59)` is 0 and helper `cmd` is nil, so this reset does not erase a
  tick-2 sync. Later rounds: `roundsexisted` is nonzero and reset trigger is
  false.

## 3. Fixed-source timing results

### 3.1 Normal idle-root case (native model projection)

| Tick | What runs | Result |
|---|---|---|
| T1 | Root actionPrepare/commandUpdate (root only); root State -1 creates helper; creates helper at end of `runOrder`; helper runs later same tick with `cmd=nil`; root sync in same State -1 sees helper var 0 | helper exists with own `var59=0`; no write even if command input active; end-of-frame `tick()` allocates helper command buffer |
| T2 | `updateRunOrder`: helper State 30000 `move_type=A` priority 5 runs before idle root priority 4; helper State -1 guard no-op; State 30000 VarSet can write `-1` or `+1`; root State -1 sync then reads that new value; root State 0 Turn sees it same tick | write T2, copy T2, root State 0 observes T2 |
| T3 | Helper runs first; root `var(59)` is already truthy, so DestroySelf returns true and marks `CSF_destroy`; helper excluded from live queries immediately | helper retired; root value stays `-1`/`1`; creation gate `!var(59)` blocks respawn |

### 3.2 Root attacking case (priority gate)

If root is `move_type=A` (priority 5) with lower ID than the helper, run order is
root then helper (lower id tie-break). Tick sequence becomes:

- T2: root sync reads helper's old 0 => no copy; helper writes `+1` afterward;
  root State 0 still sees 0.
- T3: root sync reads `+1` => root=1 and State 0 observes 1; helper then sees
  root truthy and marks destroy.
- Net: write T2, sync/visible T3, destroy T3 (one tick later than idle root).

### 3.3 Pause / SuperPause / HitPause

- `actionPrepare` computes `pauseBool` per character: during `supertime>0`,
  `pauseBool = superMovetime==0`; during `pausetime>0`,
  `pauseBool = pauseMovetime==0`. Root defaults 0 => paused. Helper creation
  parameters set both movetimes to `MaxInt32`; `setPauseTime` only clamps the
  caller's own `pauseMovetime`, and helper never calls it, so helper
  `pauseBool=false` throughout Pause/SuperPause and continues State 30000.
- `actionRun` with root `pauseBool=true` skips State -1 and current State 0;
  helper may write `+1` during pause while root remains 0. Helper does not
  destroy itself because `root,var(59)` is still 0.
- On the first unpaused tick, root sync reads persisted helper value, copies it,
  State 0 observes it; helper retires on the following tick. `pause_blocks_creation_until_resume`
  confirms root cannot create a new helper while paused; birth waits for resume.
- HitPause: root State -1 still runs, but creation controller has no
  `ignorehitpause` => skipped; sync has `ignorehitpause=1` => runs and can copy
  during root hitpause. State 0 controller bodies without `ignorehitpause` are
  skipped that tick; helper itself continues.
- Native/static anchors also confirm `commandUpdate` keeps `act=true` for helper
  when `superMovetime!=0` / `pauseMovetime!=0`; helper command input is not
  frozen by root pause.

### 3.4 Side / teamside

- `newHelper` copies `teamside` from parent once at birth; no automatic
  propagation afterward. `ModifyPlayer teamside` mutates only the target
  character (root), not its helpers.
- All helper lookup/count predicates filter `playerNo`, not `teamside`; State
  30000 has no `teamside`, `facing`, `p2dist` or position trigger.
- Therefore left/right position swap, facing flip, and root `teamside` change
  after birth do not break the sync or shadow helper lookup; a helper created
  later copies the new root `teamside`.

### 3.5 Missing / multiple helper behavior

| Case | Observed projection |
|---|---|
| Missing helper, root var 0 | `NumHelper=0`, `Helper(30000)` nil/`Undefined`; sync gate false; root stays 0; State 0 sees 0; if creation enabled, birth is attempted by State -1 |
| Missing helper, root var 1 (or -1) | `!var(59)` false => no respawn; sync gate false; root keeps stale truthy value; State 0 still reads 1 |
| Two helpers A older var0, B newer var1 | Sync reads oldest A => `0` falsy => no copy; B's 1 is masked; neither sees truthy root => both remain; State 0 sees 0 indefinitely while state unchanged |
| Two helpers A older var1, B var0 | Sync reads A => root=1; next tick both A and B trigger DestroySelf because condition is `root,var(59)` truthy; both marked destroy; root stays 1; State 0 sees 1 |
| One helper already `CSF_destroy` | Queries skip it in same frame; `Helper(30000)` falls through to next live helper; slot is freed on next frame's `charList.update` cleanup, so same-tick recreation cannot reuse that slot yet |

## 4. Original fixtures and scenario evidence

Fixtures are original minimal files (synthetic names/commands):
`tools/R19M_Helper30000Audit/fixtures/m_fixture.{def,cmd,cns}` and
`fixtures/scenarios.json`. `helper30000_timing.py` checks 10/10 fixture
properties and emits `docs/r19m/helper-timing-scenarios.json`.

| Scenario | Tick highlights |
|---|---|
| `baseline_minus1_root_idle` | T1 birth, cmd-nil command ignored; T2 helper `-1`, root sync `-1`, State 0 sees `-1`; T3 DestroySelf; T4 no respawn |
| `baseline_plus1_root_idle` | T2 helper `+1`, sync `+1`, State 0 sees `1`; T3 DestroySelf; root stays 1 |
| `plus1_root_attacking_sync_delayed` | Root-first order; T2 write only; T3 sync + State 0 `1` + DestroySelf |
| `creation_tick_command_ignored` | Commands held on birth tick cause no write; helper remains with var 0 when input ends |
| `missing_helper_root_zero` | No helper, root 0 on all ticks, State 0 sees 0 |
| `missing_helper_root_plus1_stale` | No helper, creation blocked by `!var(59)`, root 1 persists and State 0 sees 1 |
| `two_helpers_oldest_zero_blocks_newer` | Oldest A=0 masks newer B=1; no sync, no destroy for 3 ticks |
| `two_helpers_oldest_plus1_destroys_both` | T1 sync from A=1; T2 both helpers DestroySelf; T3 no active helpers, root 1 |
| `side_teamside_facing_change_link_survives` | Helper birth teamside 0; T2 root teamside->1 + facing/position swap; +1 still syncs; helper birth teamside stays 0 |
| `pause_root_frozen_helper_writes_sync_after` | T2/T3 root paused, helper writes +1; T4 root syncs/observes 1; T5 destroy |
| `superpause_root_frozen_helper_writes_sync_after` | Same as Pause under SuperPause |
| `hitpause_sync_runs_creation_skipped` | T2 hitpause: helper writes, root sync copies (ignorehitpause), State 0 skips; T3 helper retires |
| `pause_blocks_creation_until_resume` | T1 paused no birth; T2 birth; T3 write+sync; T4 destroy |

## 5. Reproduction commands and test results

Run from repository root (replace angle-bracket inputs):

```bash
python -B tools/R19M_Helper30000Audit/helper30000_audit.py \
  --archive <authorized-archive.zip> \
  --out docs/r19m/helper30000-corpus-evidence.json \
  --graph-out docs/r19m/helper30000-dependency-graph.json

python -B tools/R19M_Helper30000Audit/helper30000_probe.py \
  --source <pinned-ikemen-go/src> --go <go> \
  --out docs/r19m/helper-native-evidence.json

python -B tools/R19M_Helper30000Audit/helper30000_timing.py \
  --scenarios tools/R19M_Helper30000Audit/fixtures/scenarios.json \
  --fixture-dir tools/R19M_Helper30000Audit/fixtures \
  --out docs/r19m/helper-timing-scenarios.json

R19C_TERRY_ZIP=<authorized-archive.zip> \
R19C_REF_SOURCE=<pinned-ikemen-go/src> R19C_GO=<go> \
python -B -m unittest tools.R19M_Helper30000Audit.test_helper30000_audit -v
```

Observed in this workspace:

- Corpus audit: 2824 controllers; 1 helper 30000 creation; 1 State 30000
  definition; 3 `var(59)` writes; 341 read occurrences / 340 field sites;
  parse errors 0.
- Native probe: 31/31 anchor checks passed; 46 native observations.
- Timing model: 13 scenarios, 10/10 fixture checks passed.
- Test suite with all three inputs: **16/16 OK** (about 3 s). Without archive
  and pinned-source environment variables: 14 OK + 2 skipped (the two
  reproducibility tests), timing/fixture tests still run.

## 6. Limits / still missing shared interfaces

- No full pinned engine or NewKOF BattleCore execution; timing is
  static-source-anchor-plus-model. Native cases use stubs for surrounding
  methods and do not execute `Char.init/actionRun` end-to-end.
- Original archive command literals are counted/redacted only; individual
  command reachability and input-timing probabilities are not evaluated.
- Pause scenarios model the global trap active at actionPrepare; exact pause
  start/duration decrement and rollback/netplay behavior are not simulated.
- Missing public capabilities for a shared runtime implementation:
  1. helper slot allocator with lowest-free reuse, `HelperMax`, unique id and
     creationOrder;
  2. `NumHelper(id)` live-slot count and `Helper(id,idx)` oldest
     creationOrder selection with `CSF_destroy`/`playerNo` filters;
  3. `IsHelper` no-arg / own-ID / indexed semantics;
  4. per-helper `keyctrl` and lazy own command buffer initialized in `tick()`;
  5. State -1 order (creation before sync), helper auto-appended same tick, and
     `ignorehitpause` controller gating;
  6. `DestroySelf` terminal `CSF_destroy` + next-frame slot cleanup;
  7. truthiness/`Undefined` semantics for sync gate and `helper,var` read;
  8. birth-time `teamside` copy plus `playerNo`-keyed lookup (no teamside sync);
  9. per-character `pauseBool` with persistent helper
     `pauseMovetime/superMovetime=MaxInt32`.
