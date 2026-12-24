# R19O: exact mapping of source c / z / s for helper 30000 mode selection

Independent read-only audit on branch `codex/r19e-o-helper-czs-input`, based on
merge commit `de444843872cbfbbd05f9086e902e732e5951eab` joining latest experiment
branch `d9cb2cb03eb7fa05c0837bddca1c791a6675c3d6` and pushed R19N audit
`9934d495b3ac5a331b6f9bdf3ce09099f7c94f16`.

No shared importer, BattleCore, CI workflow, existing test, setting, formal
package, `main` or PR #2 was modified. No archive, extracted asset, local machine
path, raw private command name (group names or non-ASCII names), raw multi-token
command string or private source excerpt is committed. All evidence JSON and
this report are pure ASCII.

## 0. Executive summary

| Question | Answer | Evidence grade |
|---|---|---|
| Are source `c`, `z`, `s` three command names equal to their strings? | `c` and `z` have single-letter `name` equal to `command` (`Terry.cmd:306`, `321`), but the `command = s` definition at `Terry.cmd:326` has a 5-letter ASCII `name` equal to the public English word `start`. A command literally named `name = "s"` **does not exist** in the archive (`singleLetterSCommandNameExists = false`, 0 `command = "s"` literal queries in triggers). Querying an unregistered command name at runtime returns false via `OC_command` (native-measured); a quoted literal to a non-existent command name fails at **compile time** (`compiler.go:2203-2204`). | archive metadata + native-function-measured + pinned static anchor |
| What real physical keys produce source `c`, `z`, `s` on default original config? | P1 keyboard: physical **C** -> `CK_c`, physical **D** -> `CK_z`, physical **Enter (`RETURN`)** -> `CK_s` (Start button). Physical keyboard **Z** produces engine `CK_a` and physical keyboard **S** produces engine `CK_y` (neither activates the standalone `z` or `s` command). P2 keyboard defaults: physical **H** -> `CK_c`, physical **Y** -> `CK_z`, physical **RSHIFT** -> `CK_s`. Gamepad P1/P2 defaults: **`RT`** (axis 5, threshold > 0.5) -> `CK_c`, **`RB`** (button 10) -> `CK_z`, **`START`** (button 6) -> `CK_s`. | `native-function-measured` (input funcs + LUTs + config) |
| Does pressing `c`/`z`/`s` also hit multi-key group names? | Yes. `ng_press11` (11 same-name press variants including `c`, `z`, `s`) and `ng_hold11` (11 same-name slash-hold variants including `/c`, `/z`, `/s`) are queried in State 30000. Their `name` strings are shared by all 11 variants and are **not** equal to their `command` strings. Single `c` also activates the `x+a+y`+`c` chord group name (`ng_pair_c_chord`), and single `z` also activates the `y+b`+`z` chord group name (`ng_pair_z_chord`), because same-name variants are ORed. | archive metadata + `native-function-measured` |
| How does `ButtonAssist` affect physical taps? | `ButtonAssist = 1` in both pinned `defaultConfig.ini` and local bundled engine `save/config.ini`. During normal match play it **delays** a 1-frame `c` tap by 1 frame (`[False, True, ...]` rather than `[True, ...]`); it does **not** drop it. It is bypassed when paused or outside `middleOfMatch()`. | `native-function-measured` |
| Does helper 30000 read root input or its own buffer? | Creation uses `keyctrl = 1` (`Terry.cmd:1852`), setting `keyctrl[0] = true`. In `Char.tick` (`char.go:13034-13044`) the helper allocates its **own** `cmd` slice copy and its **own** `InputBuffer` (`commandUpdate` runs `InputUpdate` + `Step` on it when `&c.cmd[0] != &root.cmd[0]`, `char.go:13904`). Human seat samples physical keyboard/joystick (with `ButtonAssist`); AI seat (`controller < 0`) samples `sys.aiInput` and ignores physical keys. | `native-function-measured` |
| Can AI mode make helper `command` true without physical input? | Two distinct mechanisms, both measured: (1) AI `InputUpdate` on a helper skips non-slash command steps (`input.go:2599-2608`), so slash-hold groups (`ng_hold11`) can still buffer while `c`/`z`/`s` single press commands do not; (2) `Char.command` AI cheat (`char.go:5686+`, when `!ASF_noaicheat`, `controller < 0`, helper and `i == cpucmd`) returns true even with `curbuftime == 0`. Archive sets `noaicheat` nowhere. | `native-function-measured` + archive metadata |
| What do `-1` and `+1` receive from `c`/`z`/`s`? (model) | Fresh press of physical C / D / Enter in RoundState 2 -> `trigger3` / `trigger6` / `trigger7` of `-1` fires (`-1` wins because `+1` has `triggerall = !var(59) && !root,var(59)`). Continued hold after press buffer expiry in RoundState 2 -> `-1` stops matching and **`+1` (`trigger1`, `ng_hold11`) writes `1`**; in RoundState 0 or 1 `trigger12` of `-1` still writes `-1`. | `static-source-anchor-plus-model` |
| Are physical C / Z / Enter / Start reachable in NewKOF default config? | Default keyboard physical **C** and **Z** are bound to **zero** `FightAction`s (`InputBits` mask **0** for P1 and P2); physical **S** and **D** are `Down(2)` and `Right(8)`; `Enter`/`KpEnter` are `MenuAction.Confirm` only (0 fight bits); gamepad Start is `MenuAction.Pause` only. `ToBits` never emits `InputBits.Start` (512). `SourceNativeButtonCommand` and `Sample` reject `Start`, `Taunt` and direction bits, and have **0** construction sites in `core/`/`scripts/`. The only writer of `InputBits.Start` is `SourceObjectPlan.cs:767`, gated by `openingPhase.HasValue` and `AcceptsOpeningStart`. | `repository-static-source` + `static-source-anchor-plus-model` |

## 1. Scope, evidence grades and artifacts

Fixed public reference: `ikemen-engine/Ikemen-GO` commit
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`. The native probe verifies Git blob
SHA-1 for all 8 source files it extracts code from (16/16 source anchors pass):

| File | Git blob SHA-1 |
|---|---|
| `input.go` | `68f7f0bed4d277ee790f0c017d225ee7e3309f39` |
| `input_sdl.go` | `1b69268879fd3f3a3d6e9518ff7e5ea3f18a23e9` |
| `config.go` | `a898ad1b04ae2e2fc6aa9b45d3bccded8deea882` |
| `char.go` | `82c17cfd35a9a404979b97f0aa708b10a441e837` |
| `bytecode.go` | `f8e6981c11a59f191220192473ba185c3e5bb9f1` |
| `compiler.go` | `d83faf938e32869c1da03ee37be7405e14140a58` |
| `common.go` | `a741eab79603480e04b31b126971a21dcec71e7c` |
| `system.go` | `3d1adce48d8ad64babb590fe865af41966612029` |

| Evidence grade | What was executed or derived | Artifact |
|---|---|---|
| `archive-metadata` | Read-only ZIP/DEF/CNS/CMD parse of authorized archive SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`. CMD member decoded strictly as Shift-JIS (UTF-8 decode fails). Cross-checked against R19N `cmd_02/04/07/08/13` section lines and parameters. Only opaque `ng_*` IDs, lengths, ASCII flags, line numbers and ref counts are emitted. | `docs/r19o/helper-czs-corpus-evidence.json` (`czs_corpus_audit.py`) |
| `native-function-measured` | Generated Go harness extracts **unmodified** functions/types/consts and case bodies (`Char.tick` `if c.cmd == nil` block, `helper_keyctrl` body, `OC_command` body) from the 8 pinned blobs above and compiles/runs them with minimal host stubs and local `sdl` constant package. Exercises `GetKeyboardState`, `GetJoystickState`, `LocalInput`, `ButtonAssistCheck`, `InputUpdate`, `updateInputTime`, `InputBuffer.State`, `Command.Step`, `CommandList.Step`, `Char.command`, `Char.commandByName`, `OC_command` and helper ownership. Uses synthetic labels `G_C`, `G_Z`, `G_S`, `G_P11`, `G_H11`, etc., never private names. | `docs/r19o/helper-czs-native-evidence.json` (`czs_reference_probe.py`) |
| `static-source-anchor-plus-model` | `project_var59_write` pure model of State 30000 `VarSet(-1)` -> `VarSet(+1)` guard ordering (12 scenarios), plus NewKOF physical-key -> `ToBits` mask derivation. Not a full engine or BattleCore run. | same corpus JSON (`modelProjection`) and `helper-czs-newkof-mapping.json` (`crossSystemReachabilityModel`) |
| `repository-static-source` | Read-only extraction of NewKOF C#/Python/Godot anchors, file SHA-256, default binding dictionaries, `InputBits` occurrences across `core/` and `scripts/`. | `docs/r19o/helper-czs-newkof-mapping.json` (`newkof_input_audit.py`) |
| not executed | Full pinned Ikemen GO binary match loop, NewKOF full battle loop, real SDL window device polling, AI `cpucmd` random generator scheduling over full matches, BattleCore integration. | see section 8 |

## 2. Source CMD topology: names, commands and reachability

`Terry.cmd` has 88 `[Command]` sections and 66 distinct `name` strings. `[Remap]`
is a single section at line 65 with 7 explicit identity keys (`a, b, c, s, x, y, z`);
undeclared `d, m, w` fall back to identity in `NewCommandKeyRemap`.

### 2.1 The 17 audited name groups

IDs below are opaque audit labels, not archive names. `var59 refs` counts
`command` expression references inside State 30000's two `VarSet` controllers
(lines 2738-2760).

| Opaque ID | Role / section lines | `name` shape | `command` shape | Total `command` expr refs | State 30000 `var(59)` refs | Reachability summary outside State 30000 |
|---|---|---|---|---:|---:|---|
| `ng_single_c` | `cmd_04` L306 | ASCII len 1, `name == command` (`c`) | press `CK_c` | 3 | 2 (L2742 `-1` trig3; L2759 `+1` trig3) | 1 ref: `Terry-2-3.cns:1051` State -2 **`enemy,command`** (redirects to opponent's command table, not self/helper) |
| `ng_single_z` | `cmd_07` L321 | ASCII len 1, `name == command` (`z`) | press `CK_z` | 3 | 2 (L2745 `-1` trig6; L2759 `+1` trig3) | 1 ref: `Terry-2-3.cns:1052` State -2 `enemy,command` |
| `ng_start_named` | `cmd_08` L326 | ASCII len 5, public word `start`, `name != command` | press `CK_s` | 4 | 2 (L2746 `-1` trig7; L2759 `+1` trig3) | `Helper.cns:1662` (State 7600, `triggerall = RoundState >= 1`, VarSet `var(1) = 1`); `Terry.cmd:1493` State -1 `[State -1, Taunt]` (`ChangeState value = 160`, guard includes `var(59) != 1 && !Ishelper && roundstate = 2 && stateno != 160`) |
| `ng_press11` | `cmd_02` 11 defs L436..476 | 2-char ASCII shared name (redacted), `name != command` | press `a,b,c,x,y,z,s,$F,$B,$U,$D` | 12 | 12 (L2740-2750 `-1` trig1..11; L2758 `+1` trig2) | 0 outside State 30000 |
| `ng_hold11` | `cmd_13` 11 defs L482..522 | 8-char ASCII shared name, `name != command` | slash-hold `/a.. /s, /$F.. /$D` (11 variants) | 2 | 2 (L2751 `-1` trig12; L2757 `+1` trig1) | 0 outside State 30000 |
| `ng_dollar_F` | `cmd_09` L418 | len 1 `F` (`command` is `$F`) | press `$F` | 2 | 2 (L2747, L2758) | none |
| `ng_dollar_B` | `cmd_10` L422 | len 1 `B` | press `$B` | 2 | 2 (L2748, L2758) | none |
| `ng_dollar_U` | `cmd_11` L426 | len 1 `U` | press `$U` | 2 | 2 (L2749 `-1` trig10; L2758 `+1` trig2) | none |
| `ng_dollar_D` | `cmd_12` L430 | len 1 `D` | press `$D` | 2 | 2 (L2750, L2758) | none |
| `ng_holdc_dollar_slash` | `aux_c_hold` L394 | len 5 ASCII | slash-hold `/$c` | 4 | 0 | `Terry.cmd:1310` (State -1 `=`), `Terry.cns:2039` (State 760 `=`), `2060` (State 760 `!=`), `2122` (State 761 `!=`) |
| `ng_holdz_dollar_slash` | `aux_z_hold` L409 | len 5 ASCII | slash-hold `/$z` | **0** | 0 | **Dead definition**: defined but never queried by any `command` expression in the archive |
| `ng_pair_z_chord` | `aux_pair_z` L251 (`y+b`), L256 (`z`) | non-ASCII shared name (redacted), len 7 | 2 variants: 2-button `+` chord `y+b` and single `z` | 4 | 0 | `Helper.cns:2250` (State 99999); `Terry.cmd:1410,1436,1449` (State -1). Corrects any earlier assumption of 0 refs. |
| `ng_pair_c_chord` | `aux_pair_c` L261 (`x+a+y`), L266 (`c`) | non-ASCII shared name (redacted), len 5 | 2 variants: 3-button `+` chord `x+a+y` and single `c` | 2 | 0 | `Helper.cns:2239` (State 99999); `Terry.cmd:1296` (State -1). Corrects any earlier assumption of 0 refs. |
| `ng_single_a` | `cmd_01` L296 | len 1 `a` | press `CK_a` | 10 | 2 (L2740, L2759) | 8 refs across Helper 99999, State -2 `enemy,command`, State -1, State 720, etc. |
| `ng_single_b` | `cmd_03` L301 | len 1 `b` | press `CK_b` | 12 | 2 (L2741, L2759) | 10 refs |
| `ng_single_x` | `cmd_05` L311 | len 1 `x` | press `CK_x` | 12 | 2 (L2743, L2759) | 10 refs |
| `ng_single_y` | `cmd_06` L316 | len 1 `y` | press `CK_y` | 14 | 0 | 14 refs, all outside State 30000 |

For `cmd_09..12` (`ng_dollar_F/B/U/D`) the `name` is the single direction
letter without `$` (`equalsCommandLettersWithoutDollar = True`), and all four
are referenced only at lines 2747-2750 (`-1` `trigger8..11`) and 2758 (`+1`
`trigger2`).

Key consequences for State 30000:

- `VarSet(-1)` (`Terry.cns:2738`, `trigger1..12` at 2740-2751) requires **both**
  the single/direction name **and** `ng_press11` (except `trigger12` which checks
  `ng_hold11` with `RoundState = 0 || RoundState = 1`). So a real press of `c`/`z`/`s`
  activates both names simultaneously and satisfies `trigger3`/`6`/`7`.
- `VarSet(+1)` (`Terry.cns:2754`, guard `!var(59) && !root,var(59)` at 2756) is an
  OR of `ng_hold11` (`trigger1`), `ng_press11` or `$F/$B/$U/$D` (`trigger2`), and
  the seven single press names `a,b,c,x,y,z,start` (`trigger3`, line 2759).
- `ng_holdc_dollar_slash` (`/$c`) and `/c` compile to **identical** `steps`
  (`slashDollarEqualsPlainSlash = True`, native-measured): `ReadCommandSymbols`
  forces `dollar = false, star = false` on button keys (`input.go`, anchor
  `input.button_parse_forces_dollar_star_false`). `$` on a button letter has no
  direction-equivalent meaning here.

### 2.2 State 30000 neighboring controllers (context from archive metadata)

- Helper 30000 creation in root State -1 (`Terry.cmd`): `type = Helper` L1844,
  `trigger1 = !NumHelper(30000)` L1845, `trigger1 = !var(59)` L1846,
  `stateno = 30000` L1849, `keyctrl = 1` L1852, `pausemovetime` / `supermovetime`
  `= 2147483647` L1853-1854.
- Separate helper 30100 creation (L1857): `triggerall = var(59) = 1` L1858,
  `RoundState = 2` L1859, `StateNo = 30100` L1865, `KeyCtrl = 0` L1873.
- State 30000 ends with `DestroySelf` (`triggerall = IsHelper` L2764,
  `trigger1 = root,var(59)` L2765), so once root `var(59)` becomes non-zero the
  helper destroys itself. Helper lifecycle timing was audited in R19M and is not
  re-executed here.

## 3. Original engine: physical input -> engine buttons -> CMD buffer

### 3.1 Three-stage key configuration path (pinned `5dac5caf`)

1. `config.go:230` `loadConfig` loads `defaultConfig.ini` then overlays user
   `config.ini` (user keys win). `[Keys_P1]`/`[Keys_P2]` map symbolic slots
   `a, b, c, x, y, z, start, d, w` to key-name strings.
2. `sysSet()` (`config.go:416-451`) converts keyboard strings via `stoki(...)`
   (`bC = stoki(kc.C)` L422, `bZ = stoki(kc.Z)` L425, `bS = stoki(kc.Start)` L426)
   and joystick strings via `StringToButtonLUT` (`bS` joystick L451).
3. `input_sdl.go:229` `StringToKey` looks up `StringToKeyLUT` (case-sensitive).
   Native measurement: `"c"`, `"d"`, `"s"`, `"RETURN"`, `"RSHIFT"` resolve to
   distinct SDL keycodes; lowercase `"return"` and `"Not used"` return
   `sdl.K_UNKNOWN`. Joystick LUT indices (`input_sdl.go:217-223`): `A=0, B=1, X=2,
   Y=3, START=6, LB=9, RB=10, LT=19, RT=20`.
4. `input.go:169` `GetKeyboardState` / `input.go:199` `GetJoystickState` build the
   14-slot boolean array. `RT` (index 20) is an **axis button**: `handleAxisBtn`
   (`input.go:221-242`) reads axis 5 and compares against
   `XinputTriggerSensitivity` (default `0.5`); native measurement confirms axis 5
   activates `c` (`cb = 1`) while axis 4 control leaves everything false.
5. `input.go:441` `InputReader.LocalInput` merges keyboard and joystick states and
   passes `[9]bool{a,b,c,x,y,z,s,d,w}` to `ButtonAssistCheck`
   (`input.go:635-670`, line 473). `c`, `z`, `s` are all inside the assist mask.

### 3.2 Default physical mapping tables (pinned defaultConfig.ini == local engine save/config.ini)

P1 keyboard defaults (`[Keys_P1]`): `up=UP, down=DOWN, left=LEFT, right=RIGHT,
a=z, b=x, c=c, x=a, y=s, z=d, start=RETURN, d=q, w=w, menu="Not used"`.

| Engine CMD key | Symbolic slot | P1 physical key (default) | P2 physical key (`[Keys_P2]`) | Gamepad P1/P2 default | Native probe result on press tick |
|---|---|---|---|---|---|
| `CK_c` | `bC` (index 6) | **`C`** (`c` -> keycode C) | **`H`** (`h`) | **`RT`** (axis 5) | `cb=1`, `G_C` true, `G_P11` true, `G_H11` true (`/c`), `G_Z`/`G_S` false |
| `CK_z` | `bZ` (index 9) | **`D`** (`d`) | **`Y`** (`y`) | **`RB`** (button 10) | `zb=1`, `G_Z` true, `G_P11`/`G_H11` true, `G_C`/`G_S` false |
| `CK_s` (Start) | `bS` (index 10) | **`Enter` / `RETURN`** | **`RSHIFT`** | **`START`** (button 6) | `sb=1`, `G_S` (`ng_start_named` equivalent) true, `G_P11`/`G_H11` true |
| `CK_a` | `bA` (index 4) | physical `Z` | `F` | `A` | physical `Z` gives `a=1` buffer and activates `G_A`/`ng_press11`/`ng_hold11`, **not** `G_Z` |
| `CK_y` | `bY` (index 8) | physical `S` | `T` | `Y` | physical `S` gives `y=1` buffer and activates `G_Y`/`ng_press11`/`ng_hold11`, **not** `G_S` |
| `CK_b` | `bB` (index 5) | physical `X` | `G` | `B` | physical `X` gives `b=1` buffer |

So on original default settings, pressing keyboard letters `Z` or `S` does
**not** select source mode `z` or `s`; pressing physical `D` selects `z` and
pressing `Enter` presses the `s` (Start) button which activates the `start`-named
command.

### 3.3 `ButtonAssist` measured timing

`ButtonAssistCheck` returns `result[i] = prevBuffer[i] || (current[i] && prevAny)`
under match conditions (one-frame delay/continuation, not a latch). Measured
1-tick `c` tap `G_C` truth sequence over 4 ticks:

| Scenario | Tick 1 | Tick 2 | Tick 3 | Tick 4 |
|---|---|---|---|---|
| `assist_off_1tick_tap` | true | false | false | false |
| `assist_on_1tick_tap` | **false** | **true** | false | false |
| `assist_on_c_then_x` (c then x) | false | `c` true | `x` path | - |
| `assist_paused_1tick_tap` (paused) | true | false | false | false |
| `assist_outside_match_tap` (`!middleOfMatch()`) | true | false | false | false |

### 3.4 Hold vs press, `$`, and chords (native measured)

`holdTrace` input sequence `c,c,c,c,"","",RETURN,RETURN,RETURN,"",""`:

- Tick 0 (`c` press): `cb=1`, `G_C` (single press) true, `G_P11` (11-press group)
  true, `G_H11` (11-hold group, `/c` variant slot 2) true.
- Ticks 1-3 (`c` still held): `cb=2,3,4`, `G_C` and `G_P11` false, `G_H11` stays true
  (`/c` `curbuftime` stays positive while held).
- Ticks 4-5 (released): all false (`cb` negative release counters).
- Tick 6 (`Enter` pressed): `sb=1`, `G_S` true, `G_H11` true via **`/s` variant slot
  6** (`curBuf` slot 6 = 1), and remains held on ticks 7-8 while `G_S` is only true
  on tick 6. So holding Start/Enter also feeds `ng_hold11`.

Chord groups (`chords`):

- Source chord `y+b` (CMD letters `y` and `b`, engine keys `CK_y` and `CK_b`):
  on P1 default keyboard `CK_y` is physical `S` and `CK_b` is physical `X`, so
  physical `S` + `X` (`holdState` keys `s`, `x`) activates `G_CHZ`
  (`ng_pair_z_chord`) and **not** standalone `G_Z` (`phys_s_plus_x_chord_y_b`).
- Source three-key chord `x+a+y` (engine keys `CK_x`, `CK_a`, `CK_y`): on P1
  default keyboard `CK_x` is physical `A`, `CK_a` is physical `Z` and `CK_y` is
  physical `S`, so physical `A` + `Z` + `S` (`holdState` keys `a`, `z`, `s`)
  activates `G_CHC` (`ng_pair_c_chord`) and **not** standalone `G_C`
  (`phys_a_z_s_three_chord_x_a_y`).
- Because same-name command variants union their `curbuftime`, a **single** `c`
  press also satisfies `G_CHC` and a single `z` press also satisfies `G_CHZ`.
- Note: `y+b` and `x+a+y` here are **MUGEN `+` simultaneous button steps** in CMD,
  not NewKOF `Avoid`/`Blowback` macro bindings.

## 4. Helper 30000 input routing and `command` evaluation in fixed source

1. `keyctrl` defaults (`char.go:3861`, `3865`): root `[true, true, true, true]`,
   helper `[false, false, false, true]`. `helper_keyctrl` bytecode
   (`bytecode.go:6201-6206`) sets `keyctrl[m-1] = true` for argument `m`; with
   `keyctrl = 1`, `keyctrl[0]` becomes true (measured; `keyctrl[3]` default true and
   other flags `[false, false]` unchanged).
2. `Char.tick` (`char.go:13034-13044`): when `c.cmd == nil` and `keyctrl[0]` is true,
   helper allocates its **own `cmd` slice** (copied via `CopyList` from root) with
   `BufReset()`, and each `c.cmd[i]` shares the **helper's own new `InputBuffer`**,
   distinct from root's buffer. If `keyctrl[0]` were false, `c.cmd` would point to
   root's slice (both measured in `ownership`).
3. `h.controller = c.controller` (`char.go:7210`) and `h.playerNo` = root
   `playerNo` (anchor `char.newhelper_copies_playerNo_and_controller`).
4. `commandUpdate` (`char.go:13861`, guard `13904`): runs when
   `helperIndex == 0` or (`helperIndex > 0` and `&c.cmd[0] != &root.cmd[0]`),
   calling `InputUpdate` and `CommandList.Step` on the helper's own list with
   `helperbug = helperIndex != 0 && ikemenver == (0,0)` (and `c.helperIndex > 0`
   for AI input sampling). Archive `MugenVersion = 1.0` with no `IkemenVersion`
   means `ikemenver = (0,0)`.
5. `InputUpdate` (`input.go:2770`):
   - For human controller (`controller >= 0`), calls `LocalInput` (physical
     keyboard + joystick + `ButtonAssist`). When `controller < 0`, samples
     `sys.aiInput` and ignores physical keyboard (native measured: physical `c`
     held with `controller = -1` leaves all buffers empty).
   - In AI mode with `isHelper` true (`input.go:2599-2608` inside `Command.Step`),
     if a command step has **no slash (`/`) key** the step returns without
     writing the input buffer. Native measured: on an AI helper with AI button
     `c` active, `G_C` (non-slash single press) and `G_P11` non-slash press variants
     do **not** buffer, while slash-hold `G_H11` and `G_HOLDC` (`/c`) **do** buffer
     (`cb = 1`).
6. `Char.command` (`char.go:5686-5719`) and `OC_command` (`bytecode.go:2524-2543`):
   - `OC_command` checks `c.cmd[redir].Names[name]`; unregistered names return
     false at runtime (`unregisteredNameOC = false` in JSON, i.e. measured false).
     For non-redirected `command = "..."`, `compiler.go:2203-2204` rejects unknown
     literal names at **compile time**, and for redirects wraps `nameExp` in
     `OC_nordrun` so `name` belongs to the caller (`compiler.go:2217-2223`).
   - In `ikemenver = (0,0)` non-recovery mode, `redir = playerNo` of the owner and
     `pno = playerNo` of the current char. `Char.command` first checks
     `!c.keyctrl[0]` -> returns false (measured: even with positive `curbuftime`,
     clearing `keyctrl[0]` makes both `byName` and `OC_command` return false).
   - Otherwise loops same-name variants for `curbuftime > 0`.
   - AI cheat branch: `!c.asf(ASF_noaicheat) && c.controller < 0 &&
     c.helperIndex != 0 && i == c.cpucmd` returns true even with `curbuftime = 0`
     on helper single-key commands (`G_Z` measured true via both `commandByName`
     and `OC_command`; setting `ASF_noaicheat` makes both false; setting human
     `controller = 0` with `cpucmd` set makes it false). Since `ng_press11` and
     `ng_hold11` are each single `Command` entries in the list with 11 variants,
     `i == cpucmd` matches the **whole shared name group index**  -  AI cheat on that
     group index activates `ng_press11` or `ng_hold11` without activating any
     `ng_single_*` name (`otherSingleName = false` for `G_Z`). Our model scenarios
     `ai_cheat_only_press11_group_index_hit` and
     `ai_cheat_only_hold11_group_index_hit_round2` show these yield `+1 -> 1`, not
     `-1`, unless an individual single name is also true.

## 5. `-1` / `+1` model outcomes (`static-source-anchor-plus-model`)

Model rule (`project_var59_write`): controller 1 (`VarSet(-1)`, no `triggerall`)
runs first; then controller 2 evaluates `triggerall = !var(59) && !root,var(59)`
using the **post-write-1** helper `var(59)`. Unary `!` on any nonzero integer is
false in MUGEN/Ikemen expression semantics.

| Scenario (12 in corpus JSON) | Active name groups | RoundState | Initial helper / root `var(59)` | Result |
|---|---|---:|---:|---|
| `fresh_c_press_round2_post_assist` | `ng_single_c`, `ng_press11`, `ng_hold11` | 2 | 0 / 0 | **-1** (`trigger3`) |
| `fresh_z_press_round2_post_assist` | `ng_single_z`, `ng_press11`, `ng_hold11` | 2 | 0 / 0 | **-1** (`trigger6`) |
| `fresh_s_start_press_round2_post_assist` | `ng_start_named`, `ng_press11`, `ng_hold11` | 2 | 0 / 0 | **-1** (`trigger7`) |
| `hold_c_after_press_buffer_expired_round2` | `ng_hold11` only | 2 | 0 / 0 | **1** (`+1` `trigger1`) |
| `hold_c_during_round0_or_1` | `ng_hold11` only | 0 (also 1) | 0 / 0 | **-1** (`trigger12`) |
| `hold_c_when_helper_var_already_minus1` | `ng_hold11` | 2 | -1 / 0 | stays **-1** (`+1` guard false) |
| `hold_c_when_root_var_already_nonzero` | `ng_hold11` | 2 | 0 / -1 | stays **0** (`+1` guard false, minus not matched) |
| `press_z_alone_without_press11_group` | `ng_single_z` only (hypothetical) | 2 | 0 / 0 | **1** (`+1` `trigger3`) |
| `ai_cheat_only_press11_group_index_hit` | `ng_press11` only | 2 | 0 / 0 | **1** (`+1` `trigger2`) |
| `ai_cheat_only_hold11_group_index_hit_round2` | `ng_hold11` only | 2 | 0 / 0 | **1** |
| `wrong_physical_D_gives_z_not_c` | `ng_single_z`, `ng_press11`, `ng_hold11` | 2 | 0 / 0 | **-1** via `z` branch (`trigger6`) |
| `physical_Z_gives_a_group_not_z` | `ng_single_a`, `ng_press11`, `ng_hold11` | 2 | 0 / 0 | **-1** via `a` branch (`trigger1`), not `z` |

Caveat: the model treats `activeNameGroups` as the set of names for which
`Char.command` is true on the helper at evaluation time; mapping physical device
state to that set additionally depends on helper creation tick, `keyctrl[0]`,
`ButtonAssist` phase, pause state and AI `cpucmd` schedule (section 8).

## 6. Local bundled native engine comparison

Local engine directory name only: `engine` (from local native stage directory).
Its `src/input.go` git blob SHA-1 is `ae58f080d45ff379d560f810e150badd2be05cd0`
(different from pin `68f7f0be...`), and the local directory is not a git checkout.

After LF normalization (`czs_corpus_audit.py`):

- `GetKeyboardState`, `GetJoystickState`, `LocalInput`, `ButtonAssistCheck`,
  `updateInputTime`, `InputBuffer.State`, `Command.Step`, `CommandList.Step`:
  **byte-identical** to pinned `input.go`.
- `InputUpdate`: differs by **exactly one added line**
  `buttons = researchInput(char, buttons)` (`onlyInputUpdateDiffIsResearchInputHook = true`).
  That hook is defined at local `src/combat_research.go:941`: when
  `researchCase == ""` it returns `original` unchanged; even when non-empty it
  returns `original` for helpers whose `helperIndex != 0` unless `helperId == 7600`
  (or special 99999 flags). So **helper 30000 always receives original input**
  through this hook, and ordinary non-research play (`researchCase == ""`) is
  unchanged everywhere.
- `bytecode.go` `OC_command` and `helper_keyctrl` slices, `char.go` `command`,
  `commandUpdate` and `tick` slices: **byte-identical** to pin.
- Local `save/config.ini` `c, z, start` keyboard and joystick mappings equal
  pinned defaults for both P1 and P2; local `ButtonAssist` is `1` (pin default `1`).

## 7. NewKOF input configuration, runtime and importer mapping

### 7.1 InputBits and `FightAction` conversion

`InputBits` (`core/BattleCore/Input/FrameInput.cs:8-23`): `Up=1, Down=2, Left=4,
Right=8, LightPunch=16, HeavyPunch=32, LightKick=64, HeavyKick=128, Taunt=256,
Start=512`. `DirectionResolver.AttackButtons` (`DirectionResolver.cs:46`) mask =
**240** (`LP|LK|HP|HK`).

`FightAction` has 12 values and **does not include `Start`**. `InputBindings.ToBits`
(line 491): directions map to 1/2/4/8, LP/LK/HP/HK to 16/32/64/128, `Taunt` to
**256**, and macro actions to OR-combinations of attack buttons:
`Avoid = LP|LK` (**80**), `Blowback = HP|HK` (**160**), `MaxActivate = LP|LK|HP`
(**112**). `startBitProducedByToBits = false`.

Important label trap: `MoveListBuilder.cs:321` and `BattleScene.cs:2145` render
`InputBits.Taunt` as the text `"START"`. That is `Taunt` (256), **not**
`InputBits.Start` (512). Also NewKOF's `A/B/C/D` profile letters mean
`A=LightPunch(16), B=LightKick(64), C=HeavyPunch(32), D=HeavyKick(128)`
(`SourceObjectPlanLoader.cs:185-186`), which does **not** match source MUGEN
button letters (`c` is `CK_c`, `b` is `CK_b`, `y` is `CK_y`, etc.).

### 7.2 Default physical key reachability in NewKOF

Keyboard defaults (`InputBindings.cs` lines ~442-475; `P1Device`/`P2Device`
default `Keyboard` at lines 67-68):

| Physical key | NewKOF P1 `FightAction` (bits) | NewKOF P2 `FightAction` (bits) | Menu binding | Produces `InputBits.Start`? |
|---|---|---|---|---|
| `Key.C` | **none (0)** | **none (0)** | none | No (bitmask 0) |
| `Key.Z` | **none (0)** | **none (0)** | none | No (bitmask 0) |
| `Key.S` | `Down` (2) | none (0) | none | No (direction bit only) |
| `Key.D` | `Right` (8) | none (0) | none | No (direction bit only) |
| `Key.Enter` / `Key.KpEnter` | none (0) | none (0) | `MenuAction.Confirm` | No (menu only) |
| `Key.H` | `MaxActivate` (112 = LP+LK+HP) | none (0) | none | No (macro chord of attack bits) |
| `Key.T` | `Taunt` (256) | none (0) | none | No (`Taunt` != `Start`) |

P1 keyboard attack/macro defaults: `Up=W, Down=S, Left=A, Right=D, LP=J, HP=K,
LK=U, HK=I, Avoid=O, Blowback=P, MaxActivate=H, Taunt=T`.
P2 keyboard defaults: `Up=Up, Down=Down, Left=Left, Right=Right, LP=Kp1/Comma,
HP=Kp2/Period, LK=Kp4/Slash, HK=Kp5/Semicolon, Avoid=L, Blowback=Apostrophe,
MaxActivate=Kp3, Taunt=Y`. P2's physical `H`, `Y` are unbound (`Y` is Taunt on P2,
which gives `Taunt=256` only on P2, not on P1).

Gamepad defaults (`InputBindings.cs:58-65`, `PadDefaults`):

- P1 pad: `LP=A, LK=X, HP=B, HK=Y, Avoid=LeftShoulder, Blowback=RightShoulder,
  MaxActivate=LeftStick, Taunt=Back`. P2 pad: `LP=X, LK=A, HP=Y, HK=B, ... ,
  MaxActivate=RightStick, Taunt=Back`. None includes `JoyButton.Start`
  (`gamepadStartButtonInFightPadDefaults = false`).
- `MenuPad.Pause = [JoyButton.Start]` (line 64), `MenuPad.Confirm = [JoyButton.A]`,
  `MenuPad.Back = [JoyButton.B]`; `MenuKeyboard` Confirm = Enter/KpEnter, Back =
  Escape, Pause = F1.
- `KeyboardInputMap.cs` (`195-231`): fight bits come only from `bindings.TryAction`
  (`FightAction`) -> `ActionBits`. Menu-held keys are additionally masked to
  `DirectionBits` (`1|2|4|8`) in `ActionBits` (line 226). Menu actions never pass
  through `ToBits` into fight input. `project.godot` has **no** `[input]` section
  (`projectGodotInputMapSectionPresent = false`).

### 7.3 NewKOF runtime admission of buttons, `command` and `Start`

- `InputBits.Start` (512) occurs in exactly **3 lines** across all `.cs` files in
  `core/` and `scripts/`:
  - `SourceControllerProgram.cs:747`: `"pressStart" => (_physicalPressed & InputBits.Start) != 0`
  - `SourceObjectPlan.cs:762`: `bool heldStart = openingPalette && AcceptsOpeningStart(item) && (raw & InputBits.Start) != 0;`
  - `SourceObjectPlan.cs:767`: `if (heldStart && !clock.Value.HeldNativeStart) pressed |= InputBits.Start;` (**the only write**).
- `SourceObjectPlan.cs:761` masks `physical = raw & DirectionResolver.AttackButtons`
  (240) before ordinary button edge sampling. Even if a caller somehow supplied
  bit 512 in `raw`, `physical` drops it; it only re-enters `pressed` via line 767.
  `openingPalette` is `openingPhase.HasValue` (line 709), and `AcceptsOpeningStart`
  (`SourceOpeningRetirement.cs:56-58`) requires `_openingProviders` to contain
  `item.OwnerSeat` with non-null `Retirement` **and**
  `i.DefinitionId == info.Rule.TargetDefinitionId`. Whether a given compiled plan
  satisfies this exact predicate for a specific helper definition is a plan-data
  question (not asserted here); it is an opening-phase retirement mechanism, not a
  general in-round `s` button path.
- `SourceNativeButtonCommand` (`SourceNativeButtonCommands.cs`):
  - Constructor line 24 rejects `union == 0 || (union & ~AttackButtons) != 0` -> so
    `Start` (512), `Taunt` (256) and direction bits are rejected outright.
  - `Sample` line 99 rejects `(heldButtons & ~AttackButtons) != 0`.
  - `Buttons` array (line 63) is `[LightPunch, LightKick, HeavyPunch, HeavyKick]`.
  - Construction sites `new SourceNativeButtonCommand(` in `core/` and `scripts/`:
    **0** (`sourceNativeButtonCommandNewSiteCount = 0`; only existing R19M unit
    tests construct it).
- `SourceObjectInput.cs:42` input profile only allows the 4 attack buttons
  (`LightPunch, HeavyPunch, LightKick, HeavyKick`).
- `SourceControllerProgram.cs:527` `command` whitelist accepts only `holdfwd`,
  `holdback`, `holdup`, `holddown` generally, plus (under `_objectProgram`)
  `press`, `pressA..pressD`, `pressStart`, `holdA..holdD`. Arbitrary source CMD
  names such as source `c`/`z` or group names are **not** valid `command` values.
- `FighterDataLoader.cs:386` builds fighter move `requiredButtons` via
  `BuildButtons(..., allowTaunt: true)` (lines 882-895), which parses `InputBits`
  enum names and throws for any button outside `AttackButtons | Taunt`. So even
  `Start` written by hand in a `buttons` list is rejected there; `Taunt` (256) is
  allowed for fighter move commands only.

### 7.4 Importer handling of source `c`/`z`/`s` commands

- `action_profile.py:251` sets `policy['buttons'] = profile['buttonMapping']`.
  `combat.py:75-108` `command(value, mapping)` accepts a button token only if the
  letter is a key of `mapping`; otherwise it raises `ValueError` at line 100
  (`unsupported command modifier/button`). Any `/held` button raises
  `ValueError` at line 97 (`held button needs explicit held-chord mapping`).
- Committed profiles (`committedProfileButtonMappings`):
  - `tools/R19D/human-normal-attack.json` and
    `tests/fixtures/combat-import/generated/real/profile.json`: `{"x": "LightPunch", "y": "HeavyPunch"}`.
  - `tools/R19C/human-active-round-neutral.json`: `{"s": "Taunt"}`  -  maps source
    `s` to `InputBits.Taunt` (256, displayed as `"START"`), **not** `InputBits.Start` (512).
  - None of the committed profiles maps `c` or `z`, and none maps `s` to `Start`.
    Any user-supplied `buttonMapping` (e.g. mapping source `c` to `LightPunch`) is an
    explicit configuration choice, not a source-derived default, and still only
    covers non-held press tokens (`combat.py:97`).
- `object_latch.py`: `_NATIVE_BUTTONS` (L110) maps only `LightPunch -> A`,
  `LightKick -> B`, `HeavyPunch -> C`, `HeavyKick -> D`. Its latch branch (L126)
  requires `policy['buttons'].get(shape)` in those 4 values **and** `held ==
  ['holdfwd']` (`/$F` guard at L131). State 30000's `-1`/`+1` conditions pair
  single buttons with `ng_press11` (a press group), not with `/$F`, so they do not
  match `object_latch` shape.
- `source_cmd_hold.py`: live press edge only accepts `[xyab]` (L30), slash hold
  only accepts `/$[xyab]` (L67). `c`, `z`, `s` are outside both regexes.
- `opening_retirement.py:49-66` specifically locates the unique dedicated
  `command == 's'`, `time == '1'` named command and emits
  `Expr("command", "pressStart")` (L66)  -  an opening-retirement rewrite, not a
  general helper 30000 mode-button mapping.

### 7.5 NewKOF combinations vs source chords

NewKOF macro actions (`Avoid`, `Blowback`, `MaxActivate`) are single physical
keys producing multiple `InputBits` attack flags in one frame. Source
`ng_pair_z_chord` (`y+b` or `z`) and `ng_pair_c_chord` (`x+a+y` or `c`) are CMD
command-name groups with multi-key `+` press steps and same-name union with a
single button variant. Neither maps onto the other by default, and State 30000
does not reference either chord group name anyway.

## 8. Remaining gaps / unproven items

- **No full engine or full BattleCore run**: native evidence compiles unmodified
  extracted function bodies with minimal stubs. Full Ikemen frame loop, SDL event
  pump, SOCD device interaction beyond synthetic ticks, netplay rollback, Lua and
  full MUGEN state scheduler were not executed. `Char.tick` ownership block and
  `commandUpdate` behavior were measured with the probe's harness sequencing
  anchored to `commandUpdate` call patterns, not inside `CharList.commandUpdate`.
- **Model, not engine run, for `-1`/`+1`**: section 5 feeds boolean name-active
  sets into a hand-written projection of controller ordering and `!var(59)`
  semantics. Full controller execution in State 30000 with `DestroySelf` and
  root variable synchronization was not run here (R19M covered creation/root
  sync separately). Multi-tick transitions (e.g. press on tick N writing `-1`
  then destruction on a later tick) are not simulated by the single-evaluation
  projection.
- **AI `cpucmd` random scheduling**: AI cheat branch was measured for a fixed
  `cpucmd` index and `controller < 0`; the full engine's `cpucmd` update frequency
  and random distribution over a match were not run. Archive does not declare
  `noaicheat` anywhere (0 occurrences).
- **`AcceptsOpeningStart` predicate satisfaction**: we did not check whether any
  built helper 30000 plan satisfies `DefinitionId == TargetDefinitionId` under an
  active `Retirement` provider. Regardless, line 762's `openingPalette` gate ties
  `InputBits.Start` merging to opening phase, and default devices produce 0
  `InputBits.Start` bits through `ToBits` anyway.
- **Runtime rebinding**: NewKOF `InputBindings` supports user rebinding; default
  unreachability of physical `C`/`Z` applies to default `P1Keyboard`/`P2Keyboard`
  and committed pad defaults, not to custom user rebinds that map source-relevant
  actions to other physical keys. Even with rebind, `ToBits` still never emits
  `InputBits.Start` and `SourceNativeButtonCommand` still rejects non-attack bits.
- **Private names**: raw group names (the 2-char and 8-char shared names) and the
  non-ASCII chord group names are intentionally redacted; their lengths, ASCII
  flags, definition lines and reference coordinates are reproducible with the
  authorized archive via the environment-gated tests.

## 9. Reproduction and test commands

From repository root (no environment needed for static/model/JSON tests):

```bash
python -B -m unittest tools.R19O_HelperCzsInputAudit.test_czs_input_audit -v
```

Full regeneration of all three committed JSON files (byte-for-byte comparison):

```bash
python -B tools/R19O_HelperCzsInputAudit/newkof_input_audit.py \
  --root . --output docs/r19o/helper-czs-newkof-mapping.json

python -B tools/R19O_HelperCzsInputAudit/czs_corpus_audit.py \
  --archive <authorized-archive.zip> \
  --pinned-default-config <pinned-ikemen-root>/src/resources/defaultConfig.ini \
  --local-engine <local-engine-dir> \
  --n-corpus docs/r19n/helper30000-cmd-corpus-evidence.json \
  --output docs/r19o/helper-czs-corpus-evidence.json

python -B tools/R19O_HelperCzsInputAudit/czs_reference_probe.py \
  --source <pinned-ikemen-root> --go <go-executable> \
  --output docs/r19o/helper-czs-native-evidence.json
```

Environment variables for the two optional regeneration unit tests:
`R19O_TERRY_ZIP` (or `R19C_TERRY_ZIP`), `R19O_REF_SOURCE` (or `R19C_REF_SOURCE`),
`R19O_GO` (or `R19C_GO`), optional `R19O_LOCAL_ENGINE` (defaults to
`stage26-native-engine/engine` next to the archive).

Measured test results on this branch (`de44484` base plus this commit's new files):

| Run | Result |
|---|---|
| With all env vars (`R19O_TERRY_ZIP`, `R19O_REF_SOURCE`, `R19O_GO`; local engine resolved next to archive) | **27/27 tests OK**, 0 skipped (includes byte-identical regeneration of all 3 JSONs and native Go probe 16/16 anchors) |
| Without env vars (all `R19O_*` and `R19C_*` unset) | **25 OK + 2 skipped**, 0 failures/errors (skips only archive corpus regeneration and Go native probe regeneration) |
| Existing `R19MNativeButton` dotnet tests on merged base `de44484` (unmodified tree) | **5 passed, 0 failed, 0 skipped** (side-check only, no BattleCore changes) |
