# Q147: original opening commands and private actor clocks

Exact Q146 parent `01d81e8502886776a3b4d808a3f96eb16269fbdd`.
This opt-in source session compiles the 88 original character CMD
declarations (66 distinct names), including the exact Q144 71-row
projection and Q145 menu definitions. The private product SHA-256 is
`92c476d9a2ce2cad9a613607a2a0c35946fd0494b650b44eb2adfbf00a522309`.
It requires the exact source archive and Q144/Q146 authorities.
No original CMD definitions, names from the actual character archive,
private extracted products, raw traces, or binaries are published.

## Actual timing and ownership correction

A keyctrl Helper has its **own** native command buffer/list.
`Char.actionPrepare` copies list definitions with `CopyList`,
creates an independent InputBuffer, and calls `BufReset`.
`CharList.action` runs commandUpdate before actionPrepare/actionRun;
a child allocated during the action pass therefore starts with zero
samples and can read only an empty command truth on its birth tick.
The former assumption that every new detector sees the owner's
already-computed active names fails the actual native Grant and
Start routes (for example, a start pulse reaches the old command
and menu helpers while the new detector reports no commands).

The new session consumes one explicit physical level sample per
owned root, advances each existing linked keyctrl actor's separate
clock with its own facing, then runs the actual ordered body queue.
New source actors begin fresh and first sample next tick.
Source body callers cannot supply named CMD truth; the session
derives it for menu, command and detector. Non-keyctrl actors read
no command truth. Unproved other keyctrl actors are not silently
connected. It snapshots actor ID, owner seat, first sample tick,
age vectors, completed steps, per-step and global timers, buffered
variants and facing alongside the Q146 source body/queue snapshot.
Retirement discards the actor clock; physical slot reuse cannot
inherit command history. Failed source callbacks restore both
the clock and session, not an external caller's world.

The executable recognizer is restricted to the reviewed declaration
syntax and normal unpaused human samples: simple and dollar-cardinal
directions, diagonals, holds/releases, 30-tick dollar-down charge,
multi-step commands, chords and duplicate name variants. It preserves
native greater expansion/validation, reverse/forward evaluation
ordering, per-step and overall windows, and slash propagation.
It consumes already-resolved digital levels and facing: neither
SOCD device policy, actual auto-turn/flip decisions, AI cheats,
pause/hitpause buffering nor arbitrary engine command grammar are
established. The full shared physical sample path is not a full
BattleSimulation integration.

## Executed gates

The official native input kernel is extracted by Q135 from the
pinned input.go/compiler/common.go source (the existing Q135
202-frame/17,776 row gate re-executes). The Q147 expanded independent
native Go kernel corpus uses all 88 actual declarations, both
absolute facings, source-derived physical stimuli, mixed levels,
Grant/Kain, expired/interfering sequences and facing changes.
The C# recognizer computes every named set independently.

- 226 paths, **11,158 / 11,158 physical samples**, each restored and
  recomputed from its serialized checkpoint. All 66 source names
  activated somewhere in these independent native paths.
- The privately preserved real Q146 full-engine corpus is reused,
  not regenerated. Native kernel per-actor input replay independently
  matches 6,048 existing-helper named observations. Fresh actor
  birth commands are empty in the original native observations.
- The combined physical session drives the real queue/body comparison:
  12 original scenes including four idle tails, **3,032** ticks and
  serialized restores, 27,974 ordered actor invocations, 12,116
  source body comparisons, 1,708 mode comparisons and 4,540 logical
  HUD effect comparisons. All 7,396 linked keyctrl actor named
  observations match, including **1,348 birth-tick zero-sample
  observations**. The caller never injects these names.
- Ten refusal cases: modified-source rehash, unsupported level,
  invalid facing, stale standalone state, foreign root input,
  injected name, raw detector bypass, failure after a real source
  body callback, query outside actor pass and stale birth clock.
  Two independent actor-session ticks prove birth/reset and
  next-frame sample, restore and replay.
- Prior Q146 independently re-executes its real 2,584 + 448 quiet
  ticks and restores, 46 mode body fixture/80 checkpoints.
  Ordinary BattleSimulation Q144 LegacyCheck retains 1,920 steps/
  restores and digest
  `C8B0758A6A47E3880E6E13DFA0BA0978EEEF577668BB1A32E05C922D9B8CE4A4`.
  No full Core or Godot run is claimed.

## Re-run

From an exact Q147 source checkout, the private products and
Q146 raw native logs live outside the repository:

```sh
python tools/Q147/products.py /private/terry.zip /private/engine /private/q144/command.json /private/q146-bodies.json /private/q147-command.json
python tools/Q147/native_inputs.py /private/terry.zip /private/q144/command.json /private/q147-command.json /private/engine /path/to/go /private/q146-native /private/q147-input.json
dotnet run --project tools/Q147/InputCheck -c Release -- /private/q144/detector.json /private/q144/command.json /private/q146-bodies.json /private/q147-command.json /private/q147-input.json /private/q146-native
```

The original root negative/positive body executor, true shared RNG,
additional Helper bodies and authoritative BattleSimulation
integration remain outstanding. Existing active-object fence and
role visibility are unchanged. Whole-role final links remain 0/5.
