# Q26 — selected public grounded guard state bodies and functions (local)

Base Q25 77d4662aa21ec617d87064eb289c58f956d48a07. Independent local
source product; not a live guard host, no main or formal role changes.

## Source, contract and evidence

Pinned public Ikemen revision `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`.
The existing DEF resolver verifies its three source digests, the new
guard adapter additionally verifies `src/bytecode.go` SHA256
`919cedce3dcd2ca81bdf7da261873ecffecfe7bc2727ed5bb7024fb0d78a25b8`.
The source tree's exact existing functions and positive state bodies
are parsed in order and revalidated by six ordered AST digests:

- Lines 254–261 IkSys_HiToLoAndLoToHi: Down switches S→C,
  no Down switches C→S, and physics follows.
- Lines 264–267 IkSys_StopGuarding: !holdback or !inGuardDist
  requests State140.
- State120 at 271–287: U/U inheritance; call posture function,
  Time0 selects 120/121 for actual posture and matching physics;
  AnimTime=0 transfers to 130/131 before the old tail.
- State130 at 291–299, State131 at 303–311: select their respective
  held AIR if needed; direction may switch the state, then call stop.
- State140 at 334–346: U/U with explicit Ctrl1; call posture function,
  Time0 selects actual 140/141 AIR and matching physics.

The owned physical ground scope excludes A, guard hit/reaction and
actual guard distance geometry. Actual owner AIR120/121/140/141 must
have positive finite durations and no LoopStart, AIR130/131 must have
positive prefix and explicit terminal hold. All must be unique
non-attacking owned animations. No local StateDef shadows or competing
local function declaration. Unknown source instructions are rejected;
the two no-argument function calls and StateTypeSet operands are
opt-in, not a generic function interpreter. Ground cursor models Time,
inherited S/C type and physics, animation control clock and Ctrl;
finite/held clock is a scoped projection, not full native renderer.
No displacement, hit or physics is inferred.

`bytecode.go` lines 5716–5741 show own ChangeState stops the old
controller; StateBlock.Run (5183–5216) propagates that return and
BytecodeFunction.run / CallFunction.Run (4952–5029) propagate across
the actual source function call. `char.go` changeStateEx 6981–7010
initializes and executes the positive destination on the same action
tick. Local Step preserves this order and executes the selected
destination, including two transfers in one tick (e.g. 120→131→140),
without replaying the prior state's remaining instructions. High/low
switching while 120 or 140 runs does not restart that animation;
the 140 return uses current posture, not the original pose. The
pinned `char.go` 12515–12519 actionRun guard-end check occurs after
the state body and before posUpdate: Time>=anim.totaltime requests
0 or 11. The local model reports this separate native host return
receipt and stops; **does not execute** the external neutral
destination or assert a live guard/defense result.

## Verification

- Python Q8–Q26: 59/59, three new source/ownership/bytecode pin tests.
  Against Q25 the requested source adapter was absent. Actual archive
  source parse; malformed/absent/duplicated AIR, state shadow, local
  function shadow and changed bytecode digest reject.
- C# Release local ground scope: 96 original fixture sequences,
  1,256 controller steps and independent serialized cursor restores,
  104 held-pose samples, 112 high and 120 low transitions, 16 direct
  start aborts, 32 two-transfer ticks, 40 late posture/animation
  mismatches explicitly retained, 48 standing and 48 crouching
  native return receipts. Both initial postures, inherited Ctrl
  true/false, Down changes and holdback/distance loss covered.
  Ten invalid documents/cursors rejected.
- Regenerated Q25's 16 JSON files byte-identical; real backdash host
  checker repeats 1,344 steps/restores and its stage, receipt and
  owner rejection checks. Supporting Core build preserves only the
  existing CS8602 warning.

No actual native engine executable, full Core, O2/Godot, direct
BattleSimulation guard host, guard hit or air guard execution this
round. No authorized original character package was accessible.
Original whole-package import remains 0/5; this source-local product
is explicitly unlinked.

## Reproduce

```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/common_guard_archive.py --out /tmp/q26-guard
dotnet run --project tools/Q8/CommonGuardCheck/CommonGuardCheck.csproj -c Release -- /tmp/q26-guard
python3 -B tools/Q8/public_backdash_archive.py --out /tmp/q26-bb --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicBackdashCheck/PublicBackdashCheck.csproj -c Release -- /tmp/q26-bb
```
