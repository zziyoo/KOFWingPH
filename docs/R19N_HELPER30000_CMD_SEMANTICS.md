# R19N: helper 30000 CMD semantics for State 30000 `var(59)` writes

Independent read-only audit on branch `codex/r19e-n-helper30000-cmd-semantics`,
based on pushed R19M commit `0e1558ea04b51eae475db4015e9e27e3b8369f4b`.
No shared importer, BattleCore, CI, existing tests, settings, formal package,
`main` or PR #2 was modified. No archive, extracted asset, raw command name,
raw command string or private source excerpt is committed.

## 0. Summary

| Item | Result | Evidence grade |
|---|---|---|
| `var(59)` writes in State 30000 | `-1` at `Terry.cns:2738`, `+1` at `Terry.cns:2754` | archive metadata |
| Command literals in those conditions | 36 occurrences (23 + 13), 13 unique names, 33 referenced definitions | archive metadata |
| Same-name multi-definition | whole CMD file: 88 command-prefixed sections, 66 names, 4 duplicate groups with definition counts `[11,11,2,2]`; referenced names: `cmd_02` and `cmd_13` each have 11 definitions | archive metadata |
| Referenced step shapes | **all 33 definitions are single-step, single-key**; 22 press definitions, 11 slash-hold definitions; 0 release, 0 charge, 0 multi-step, 0 `+`/`|`/`>` steps | archive metadata + native parse |
| Actual timing / buffer parameters | every referenced definition: `time=1`, effective `steptime=1`, `buffer.time=1`, `buffer.hitpause=true`, `buffer.pauseend=true`, `buffer.shared=true`; only `time` is explicit | archive metadata |
| Mugen compatibility mode | `MugenVersion=1.0`, no `IkemenVersion` => `ikemenver=(0,0)` compat applies; on the 33 referenced definitions it changes **0** keys/timers (`cmd_13` is hold-only with buffer time already 1) | archive metadata + native compat |
| Fixed-reference clock verification | unmodified `input.go` / `common.go` functions executed in Go: 15 parse, 5 compat, 5 state, 14 single-step, 5 pause, 3 list cases and 5 multi-step gap sweeps (38 points); 26/26 anchors across 6 pinned blobs | `native-function-measured` |
| Helper-local write replay | 7 static-source-anchor-plus-model scenarios tying CMD pulses to State 30000 `VarSet(-1)` then `VarSet(+1)` | `static-source-anchor-plus-model` |
| Full pinned engine / BattleCore | **not executed**; no full frame scheduler, input device, SOCD, helper creation or root sync run | unproven |

## 1. Evidence grades and artifacts

Pinned public reference: `ikemen-engine/Ikemen-GO` commit
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`. Probe verifies Git blob SHA-1 for
`input.go`, `common.go`, `char.go`, `compiler.go`, `compiler_functions.go`,
`system.go` (`docs/r19n/helper30000-cmd-native-evidence.json`).

| Grade | What was executed / derived |
|---|---|
| archive metadata | Read-only parse of authorized archive SHA-256 `29920333…ff4698` (`Terry-KOF98.def`, `Terry.cmd`). Only opaque `cmd_NN`, coordinates, structure, flags, counts and redacted trigger text are emitted. |
| `native-function-measured` | Generated Go harness extracts **unmodified** function bodies from pinned `input.go` and generic `Min`/`Max`/`Abs` from `common.go`, compiles with minimal stubs, and feeds synthetic commands/input ticks through `ReadCommandSymbols`, `ApplyBackwardCompatibility`, `InputBuffer.updateInputTime/State/StateCharge`, `Command.Step`, `CommandList.Step/ClearName`. 47 named cases + 5 window sweeps. |
| `static-source-anchor-plus-model` | `helper30000_cmd_model.py` applies measured native rules to the desensitized archive structure and replays helper-local `VarSet(-1)` / `VarSet(+1)` ordering. Not a full engine run. |
| not executed | Full pinned engine binary / display run, NewKOF BattleCore, real keyboard/joystick input path (`InputUpdate` SOCD/`fbFlip`/button assist/analog), full frame scheduler around Pause/HitPause, helper creation and root sync (see R19M). |

Artifacts:

- `docs/r19n/helper30000-cmd-corpus-evidence.json`
- `docs/r19n/helper30000-cmd-native-evidence.json`
- `docs/r19n/helper30000-cmd-model-evidence.json`
- `tools/R19N_Helper30000CmdAudit/{helper30000_cmd_audit.py,helper30000_cmd_probe.py,helper30000_cmd_model.py,test_helper30000_cmd_audit.py}`

## 2. Desensitized CMD structure table

IDs are opaque and assigned by first appearance in the two write conditions.
Raw command names and raw command strings are intentionally absent; the
authorized archive is needed to regenerate the table.

### 2.1 Write-condition wiring

| Write | Location | Branch structure | Command occurrences |
|---|---|---|---:|
| `var(59)=-1` | State 30000 `Terry.cns:2738` | OR of 12 `triggerN` groups, each group's lines are AND. `trigger1..11`: `cmd_01+cmd_02`, `cmd_03+cmd_02`, … `cmd_12+cmd_02`; `trigger12`: `cmd_13` with `RoundState=0 || 1` gate. No `triggerall`. | 23 |
| `var(59)=+1` | State 30000 `Terry.cns:2754` | `triggerall = !var(59) && !root,var(59)` AND OR of `trigger1`: `cmd_13`; `trigger2` OR: `cmd_02`, `cmd_09`, `cmd_10`, `cmd_11`, `cmd_12`; `trigger3` OR: `cmd_01`, `cmd_03`…`cmd_08`. | 13 |

Controller order in State 30000 is `VarSet(-1)`, `VarSet(+1)`, `DestroySelf`.
The `-1` write executes before the `+1` guard is evaluated, so on any tick where
both can match, `-1` wins.

### 2.2 Referenced commands

| ID | Definitions | Parsed behavior | Mapped engine keys (all single-step) | In `-1` / `+1` branches |
|---|---:|---|---|---|
| `cmd_01` | 1 | press | `CK_a` | trigger1 / trigger3 |
| `cmd_02` | 11 | press group (OR via same name) | `CK_a,b,c,x,y,z,s`, `$F,$B,$U,$D` | trigger1..11 / trigger2 |
| `cmd_03` | 1 | press | `CK_b` | trigger2 / trigger3 |
| `cmd_04` | 1 | press | `CK_c` | trigger3 / trigger3 |
| `cmd_05` | 1 | press | `CK_x` | trigger4 / trigger3 |
| `cmd_06` | 1 | press | `CK_y` | trigger5 / trigger3 |
| `cmd_07` | 1 | press | `CK_z` | trigger6 / trigger3 |
| `cmd_08` | 1 | press | `CK_s` | trigger7 / trigger3 |
| `cmd_09` | 1 | press, `$` | `$F` | trigger8 / trigger2 |
| `cmd_10` | 1 | press, `$` | `$B` | trigger9 / trigger2 |
| `cmd_11` | 1 | press, `$` | `$U` | trigger10 / trigger2 |
| `cmd_12` | 1 | press, `$` | `$D` | trigger11 / trigger2 |
| `cmd_13` | 11 | slash-hold group (slash=true for every variant; `$` on 4 directions) | same 11 mapped keys as `cmd_02` | trigger12 (`RoundState` gated) / trigger1 |

For every definition: `stepCount=1`, `logic=single-key`, `orLogic=false`,
`greater=false`, `loopOrder=[0]`; key flags are exactly one of press
(`slash=false,tilde=false`) or hold (`slash=true,tilde=false`), with `$` added
on 12 definitions; `tilde=false` and `star=false` everywhere; `chargeTime=0`
everywhere.

### 2.3 Physical / engine input mapping

`[Remap]` at `Terry.cmd:65` declares `x=x, y=y, z=z, a=a, b=b, c=c, s=s`;
`d/w/m` are absent and therefore keep `NewCommandKeyRemap` identity mapping.
So every referenced mapped key equals its command letter in this archive
(`remapped=false`). Mapping is to engine logical slots; the actual keyboard /
joystick binding is runtime configuration and is not stored in the archive.

| Mapped key | Input slot (14-boolean layout) | `InputBuffer` counter | Notes |
|---|---|---|---|
| `CK_a`..`CK_m` | `buttons[4]`..`buttons[13]` | `ab`,`bb`,`cb`,`xb`,`yb`,`zb`,`sb`,`db`,`wb`,`mb` | referenced: a,b,c,x,y,z,s |
| `CK_F` / `CK_B` | `buttons[3]` / `buttons[2]` (`R`/`L` storage) | `Fb` / `Bb` | default `B,F = L,R`; `Char.fbFlip` can swap before buffer update (not executed) |
| `CK_U` / `CK_D` | `buttons[0]` / `buttons[1]` | `Ub` / `Db` | diagonals (none referenced) are derived in `State` |

## 3. Parameters, same-name definitions and compatibility handling

- `[Defaults]` (`Terry.cmd:75`): explicit `command.time=15`,
  `command.buffer.time=1`; unspecified `command.steptime` defaults `-1` and,
  because `steptime<=0`, each command falls back to its own effective `time`;
  `autogreater=true`, `buffer.hitpause=true`, `buffer.pauseend=true`,
  `buffer.shared=true`.
- All 33 referenced definitions explicitly set only `time=1`; no per-command
  `steptime`, `autogreater`, `buffer.time`, `buffer.hitpause`,
  `buffer.pauseend` or `buffer.shared` appears. Effective values are therefore
  `time=1, steptime=1, buffer.time=1` and all three buffer booleans `true`.
- `cmd_02` has 11 same-name definitions: any one buffered variant makes the
  name true (`CommandList.Add` appends to the same name index; `Char.command`
  loops all variants). `cmd_13` is likewise an 11-definition group. Its variants
  are single-step slash-holds, so completion of one variant and
  `ClearName(shared=true)` clears only sibling timer/progress state, not an
  already stored buffer.
- Mugen compatibility (gated in `compiler.go` on `ikemenver=(0,0)`):
  slash propagation on non-OR multi-key steps, hold-only buffer time forced to
  1, and parse-error swallowing only when `sys.ignoreMostErrors` is set. None of
  these changes a referenced definition: all multi-key steps are absent;
  `cmd_13` is already all-slash with buffer time 1; parse errors are 0.
  Separately, native `Step` blocks un-slashed commands when `ai && isHelper`
  (`helperbug` for Mugen helpers), i.e. under Mugen mode an AI-controlled helper
  cannot match `cmd_02`/single-key variants but can match `cmd_13` slash
  variants. Human-controlled helpers (`controller>=0`) are not affected by that
  branch. Archive MugenVersion 1.0 also excludes the WinMugen extra buffer
  frame.

## 4. Fixed-reference measured clock semantics

### 4.1 Single-step and modulators (`native-function-measured`)

| Case | Measured result |
|---|---|
| press `a`, `time=1`, `buffer.time=1` | complete tick1 -> `curbuftime=1`; tick2 even while held -> 0; release tick -> 0; fresh press -> 1 |
| press, `time=15` | identical 1-tick buffer latch: `time` does not lengthen a completed single-step command |
| press, `buffer.time=3` | `curbuftime` 3,2,1,0 on successive ticks; a new press after release gives 3 |
| slash `/a` | complete every held tick (3,3,3 in ticks 1-3); release tick 0; fresh press 1 |
| release `~a` | inactive while held; complete on release tick; note: a fresh buffer fed a blank tick first also yields `State=1` on that first tick (engine counter starts at 0 -> -1 quirk; archive has no `~` definitions) |
| charge `~5a` | held 5 ticks then release completes (`StateCharge=5` at release); release after 4 held ticks fails |
| `$F` direction | sequence F, F, F+B, F+B, blank, F gives `State` 1,2,1,2,0,1: a conflict-entry tick can return 1 again without a fresh F press, so `$` press variants can re-complete on conflict changes |
| same-name variants | pressing either variant makes the group true; `buffer.shared=true` clears a sibling's partial multi-step progress on completion, `false` preserves it (synthetic two-step sibling test) |

### 4.2 Multi-step (synthetic; referenced archive has none)

| Case | Measured result |
|---|---|
| `F,a`, both pressed tick1 | completes same tick (`loopOrder=[0,1]`, dir-to-button forward order) |
| `a,b`, both pressed tick1 | does **not** complete (`loopOrder=[1,0]`); sequential a then b completes on the b tick |
| `F,a` second-step window | 5 sweeps (`time/steptime` = 2/2, 10/2, 5/5, 10/10, 3/10): accepted neutral gaps are 0..min(time,steptime)-1; e.g. time10/step10 accepts 0..9, time3/step10 accepts 0..2 |
| `F,>a` and `F,>a+b` | native `GreaterCheckFail` resets step0 on the F press tick because recent F press is not allowed by step 1; both synthetic sequences fail. Recorded as measured engine behavior, not generalized to an external Mugen claim |
| autogreater `F,F` | with `autogreater=true` expands to 3 steps `F`, `>~F`, `>F`; with `false` remains 2 steps |

### 4.3 Pause/buffer clock semantics

| Case | Measured result (`curbuftime` per tick) |
|---|---|
| hitpause flag true, `hpbuf=true, extratime=1` on press, then 2 more hpbuf ticks, then unpaused | 2,2,2,1,0: completion stores `maxbuftime+extratime`; decrement is frozen while `hpbuf` |
| `buffer.hitpause=false` with same caller flags | 1,0,0: `hpbuf` and `extratime` are discarded by `Command.Step` |
| `pausebuf=true, extratime=1` with `buffer.pauseend=true` | 2,2,1,0; with `buffer.pauseend=false`: 1,0,0 |
| `extratime=2` (WinMugen extra frame + hitpause) | 3,3,2,1,0 |

Caller semantics from fixed-source anchors (model layer, not executed):
`CharList.commandUpdate` sets `hpbuf` when `hitPause()` and
`input.pauseonhitpause!=0`; sets `winbuf` for Mugen `ikemenver=(0,0)` and
`mugenver!=1.0`; sets `pausebuf` only when the character is not acting
(`!act`) and `pausetime <= pauseendcmdbuftime` (or super equivalent), with
`extratime = Btoi(hpbuf || pausebuf) + Btoi(winbuf)`. `Pause`/`SuperPause`
default `endcmdbuftime` to 0 and `setPauseTime` resets out-of-range values, so
default pause buffering occurs only inside an explicit end window. R19M's
helper 30000 has `pausemovetime=supermovetime=MaxInt32`, so under global Pause
it remains acting (`act=true`, `pauseBool=false`): `pausebuf` is false for the
helper and its command clock continues; root-side pause behavior is a separate
caller projection.

## 5. Model: helper-local `var(59)` write projection

The model replays canonical input ticks into `updateInputTime` counters and
applies the measured single-step rules to all 33 definitions, then evaluates
the actual redacted branch wiring above. It does **not** model helper birth,
root sync, cross-seat order or round reset (covered by R19M).

Key observations from the 7 scenarios (final helper-local `var(59)`):

- Fresh press in roundState 0: `cmd_01`, `cmd_02` and `cmd_13` are active on
  the same tick; `-1` runs first, then the `+1` guard reads `var(59)!=0` and
  fails -> final `-1`. `positiveMatchIgnoringGuard=true` documents the
  would-be match.
- Fresh press in roundState 2: branch12 is gated off, but branches1..11 carry
  no roundState gate and `cmd_02` covers the same 11 keys as the paired
  single-key commands, so the fresh press still writes `-1`.
- Pre-held input (`counter>1`, modeled as warmup before State 30000
  evaluation) in roundState 2: only `cmd_13` slash-hold is active; branch12 is
  gated off; positive branch1 sees `cmd_13` and guard holds -> `+1`. Same
  input in roundState 0 or with root `var(59)=1` does not write `+1`.
- Dollar conflict F -> F -> F+B: conflict-entry tick makes `$F` return 1
  again, re-activating both `cmd_09` and `cmd_02`; from a zero helper variable
  the first press already latched `-1`, so later ticks stay `-1` because the
  positive guard fails.

## 6. Reproduction and test results

From repository root:

```bash
python -B tools/R19N_Helper30000CmdAudit/helper30000_cmd_audit.py \
  --archive <authorized-archive.zip> \
  --out docs/r19n/helper30000-cmd-corpus-evidence.json

python -B tools/R19N_Helper30000CmdAudit/helper30000_cmd_probe.py \
  --source <pinned-ikemen-go/src> --go <go-executable> \
  --out docs/r19n/helper30000-cmd-native-evidence.json

python -B tools/R19N_Helper30000CmdAudit/helper30000_cmd_model.py \
  --corpus docs/r19n/helper30000-cmd-corpus-evidence.json \
  --native docs/r19n/helper30000-cmd-native-evidence.json \
  --out docs/r19n/helper30000-cmd-model-evidence.json

python -B -m unittest tools.R19N_Helper30000CmdAudit.test_helper30000_cmd_audit -v
```

| Run | Result |
|---|---|
| With `R19C_TERRY_ZIP` / `R19C_REF_SOURCE` / `R19C_GO` set | **22/22 tests OK** (includes byte-for-byte reproduction of all three JSON evidence files; ~1.5 s) |
| Without archive/source/Go env | **20 OK + 2 skipped** (skips only archive rerun and Go probe rerun; ~0.19 s) |
| Native probe | 26/26 anchors, 15 parse + 5 compat + 5 state + 14 single + 5 pause + 3 list cases, 5 window sweeps (38 points), 0 build errors |
| Corpus audit | 2 writes, 23/13 occurrences, 13 unique names, 33 defs, 0 parse errors, 0 compat transforms changed |

## 7. Remaining gaps / unproven

- No full pinned engine binary or NewKOF BattleCore run; native evidence
  executes extracted unmodified function bodies with minimal stubs, not the
  complete game loop, rendering, Lua, AI, or rollback/netplay stack.
- In native `input.go`, handler types/structs are mirrored in the Go harness
  and anchored at the function-body level; `InputUpdate` (SOCD, `fbFlip`,
  button assist, analog axes, input delay, hardware key configuration) was not
  executed. Archive commands contain no diagonals, `*`, `+`, `|`, `>`, `~` or
  charge modifiers, so those paths were exercised only by synthetic probe cases.
- All referenced definitions are single-step; multi-step window and `>`
  behavior are engine measurements on synthetic commands and do not assert
  full Mugen compatibility. The observed `F,>a` cancellation is reported as
  measured behavior, with root cause in `GreaterCheckFail` not exhaustively
  audited across every `>` syntax variant.
- `cmd_02`/`cmd_13` raw names and per-command strings are redacted; review of
  unreferenced 55 command definitions was limited to section/name-count
  metadata. External shared CMD files/config (`Common.Cmd`, `sys.ignoreMostErrors`)
  were not part of the archive and are not evaluated.
- Pause/HitPause caller timing is a static-anchor projection; full frame
  scheduler interactions (simultaneous pause sources, hitpause ending,
  pauseendcmd window, global root freeze vs helper activity) were not run.
  R19M already covers helper 30000 creation/root sync; this task does not
  re-prove those timings.
- Helper-local model assumes State 30000 is running normally and uses canonical
  logical inputs; it excludes round reset, sync to root `var(59)`, creation
  tick (`cmd=nil`), and helper destruction ordering.
- Archive command names/strings remain private and reproducible only with the
  authorized archive; no source excerpts or assets are uploaded.
