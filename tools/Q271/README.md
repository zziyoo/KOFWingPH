# Q271: Zero far standing B, borrowed receiver (source/probe milestone)

The parent is Q270 `27f668b3f0fce4a69d8bbdf2bb7fa1481d1aa8b4`.
This stage prepares the final unlinked ordinary source route of the mixed
Zero/Krizalid session. It does **not** grant runtime admission, pay damage,
or claim the mixed host has 24/24 ordinary moves.

## What was established from the two pinned owner archives

The original CMD chooses Zero 230 for standing B at far distance. This
is not a Trip: its ground reaction is Low but the authored guard flag is
M. Its HitDef requests the original owner's state 231 on hit. State 231
borrows animation 231, and 232 follows after the target reaches the ground.
Both carry source protection. On the alive exit, SelfState transfers
authority to the receiving player's own 5120. Its dead exit 5150 is kept
as an authored dependency, not a verified route.

Borrowed AIR is from Zero while the sprite bank is the receiver's
Krizalid bank. Every referenced target sprite is present and unique.
Offsets and terminal hold are retained. No target sprite from the
attacker's bank is substituted.

## Test and repro

Use the pinned original owner archives and Ikemen checkout, and the
23 Q105 products reproduced as in Q269/Q270. Keep all original files,
generated products and native records outside the public repository.

```sh
export PYTHONPATH="$PWD/tools/MugenImporter"
Q271_PRIVATE="$P" python3 -m unittest discover -s tools/Q271 -p test_borrow.py
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q271/borrow.py --archives "$ARCHIVES" \
    --engine "$ENGINE" --products "$PRODUCTS" --out "$P/borrow-$seed.json"
done
cmp "$P/borrow-0.json" "$P/borrow-123.json"
python3 tools/Q271/native.py --engine "$ENGINE" --archives "$ARCHIVES" --out "$P/observer"
python3 tools/Q271/native.py --engine "$ENGINE" --archives "$ARCHIVES" --out "$P/plain" --plain
python3 - "$P" <<'PY'
from pathlib import Path
import runpy,sys
p=Path(sys.argv[1]).resolve()
print(runpy.run_path("tools/Q271/native.py")["paired"](p/"observer",p/"plain",p/"paired"))
PY
```

The exact source product is 10,426 bytes, SHA-256
`ef1af45bbfcb71790d8331b99db10216806b7e5b400dc93d7d92a64d952b7665`.
Two hash seeds match. Six source/contract tests passed with the private
inputs available. Base Q270 source products were reconstructed byte-for-byte.

## Verified bounded receipt

Two independent native builds each completed 12 physical-input cases and
4,512 frames (normalized digest
`373e4b5388c115e77e7ae5c727bbc3518faf382b7a9170bb1e7e978f99d4019b`).
They include two actual borrowed contacts, standing guard, crouching
avoidance, whiffs, and a renewed X input. Additional matched cases at gaps
62, 70, 76 and 80 for either seat: 8/8 hits and 3,008 frames, digest
`613f43b21e0513faf1e0aa2e5dab93b7872a61a82b7302e40a75021a913e718d`.
Run the same paired command with `extra=True` and a fresh output path.
Two additional gap-58 controls triggered a different near normal and
were not counted in the far-normal gate.

Source-owned reaction example (gap 68): contact t216, one-time damage
and power t217, no receiver contact pause. State 231 actually advances
during the attacker's pause; launch t229, landing 232 t251,
receiver-owned 5120 t280, return t297. The horizontal trajectory
actually meets the stage bound. The source transform and protection
clock, including original getup protection, are independently compared.

The new isolated receiver clock is not a battle entry. Its exact source
and common products are required, and replay from the entry origin
rejects changed cursor fields. The ReceiverCheck runs against each
independent native build:

```sh
dotnet run -c Release --project tools/Q271/ReceiverCheck -- \
  "$P/borrow-0.json" "$P/receiver.json" "$P/paired/observer"
dotnet run -c Release --project tools/Q271/ReceiverCheck -- \
  "$P/borrow-0.json" "$P/receiver.json" "$P/paired/plain"
# Repeat for the two extra directories.
```

Final receiver-only gate per build: 2 hits / 162 steps and restores /
10 authority rejects, and 8 hits / 648 steps and restores /
34 authority rejects. Release build succeeded with an existing CS8602
warning. Q271 6/6, Q270 7/7, Q269 5/5, Q8 82/82. The sparse full Core
suite was not rerun in this isolated source/receiver milestone.

**Remaining runtime gate:** Both actual Q270 mixed host runs refuse
original command 920, target 230, at frame 209. This is the expected red
gate, not a pass. The next step is a distinct opt-in loader, the actual
contact/owner receipt and synchronized attacker/defender payment,
pause, wake and checkpoint authority. Do not count this as the 24th
integrated ordinary move. No lethal, concurrent attack, arbitrary
movement, complete role, graphic or public game admission is claimed.

## Q271B — bounded mixed host

The new opt-in `ParseGroundBorrowedSession` retains Q270's source inputs
and requires the separately pinned borrowed normal and global cue products.
The checkpoint discriminator is `Q271/C/MixedBorrowedNormal`. Older
endpoints reject the new authority; the old checkpoint schema is unchanged.

The state number alone does not identify its owner: the borrowed victim's
231 is not the receiving character's own normal 231. The live receipt
separates state ownership, animation ownership, target bank, fall and
protection clocks. Original inputs select the body, the attacker alone
receives the hit pause, and the receiving seat executes the borrowed
body with its own -2 but without its own -3/-1 until SelfState. The
once-only payment uses the directed contact ledger. Guarding does not
execute the on-hit state transfer; the guard projection keeps the
authored guard pause, slide, flag and energy. The bounded receiver may
reach the stage limit, retains exact binary32 trajectory internally and
clamps its public visible height at the floor during the crossing sample.

The original Zero global slide controller at -2/699 was separately
validated against the exact original archive and normalized root AST.
The source product retains group, sample, channel and low-priority flag;
it emits a typed sound **request**, not an assertion about audio playback.
The caller/receiver wake masks are projected into the contact gate and
validated against both native seats. History and live cursor are replayed
from their entry origin; a different profile, source or fall clock is rejected.

Generate the additional private source product:

```sh
for seed in 0 123; do
  PYTHONHASHSEED="$seed" python3 tools/Q271/borrow_globals.py \
    --archives "$ARCHIVES" --products "$PRODUCTS" --out "$P/borrow-globals-$seed.json"
done
cmp "$P/borrow-globals-0.json" "$P/borrow-globals-123.json"
```

The 645-byte product digest is
`33d5c3c52f2099dc187647c5c52381ac93c1b789f23aaf81c73283b00bb4abc6`.
Run the actual host gate (the physical inputs only are read from the
native records, never their state, hit or position as gameplay inputs):

```sh
for variant in observer plain; do
  dotnet run -c Release --project tools/Q271/HostCheck -- \
    "$PRODUCTS" "$P/exchange.json" "$P/paired/$variant" "$P/attack.json" \
    "$P/receiver.json" "$P/borrow-0.json" "$P/borrow-globals-0.json"
  dotnet run -c Release --project tools/Q271/HostCheck -- \
    "$PRODUCTS" "$P/exchange.json" "$P/extra/$variant" "$P/attack.json" \
    "$P/receiver.json" "$P/borrow-0.json" "$P/borrow-globals-0.json" \
    62-none 70-none 76-none 80-none
done
```

Final new gate: each independent native build matched 12/12 base and 8/8
additional scenarios (7,520 total ticks each, with independently restored
checkpoints and event sequence equality). 800 active protection samples
and 68 invalid-authority rejections per build, plus 290 source slide
requests compared on the observer build. Both sides returned to standing
control and executed the renewed physical action. Includes high guard,
low avoidance, whiff, body-owned hits at five distances, and stage-bound
landing. No other character, unseen state, lethal transfer, simultaneous
attack, unrestricted stage movement, or graphical/audio presentation
is certified. The authored MakeDust cue is retained in the source product but is
not yet connected to a verified presentation request. The old root and prior 23 mixed ordinary routes remain a
separate regression gate. This is not whole-role import.

### Regression receipt

Re-ran the Q270 sweep gate on the same two native executables (Q271
probe extends the Q270 probe only with state/AIR owner observation).
After dropping that additional observer field and the sound fields,
the 24-scenario native history digest equals Q270's prior
`6588ad1076feb8a09f1adbb9d9906f251d1d8b6659c3d27fab66cbd0075786dd`.
Both Q270 host gates pass 24/24, 9,112 ticks/build, 74 authority
rejections/build; the four wake cases pass 1,524 ticks/build, 296
mask checks and 22 authority rejections/build. The observer has 16
and 4 matching landing sound cues respectively. Q8 82/82, Q269
5/5, Q270 7/7, Q271 9/9 (with original source available); both
private source-product hash seeds are identical.

The full BattleCore.Tests **sparse** comparison is not a green release
suite: candidate 3,912 passed / 2,257 failed / 26 skipped; exact Q271A
source baseline with the same tracked subset 3,897 passed / 2,272
failed / 26 skipped (6,195 total each). The failed test-name multisets
contain **zero candidate-only failures** and 15 baseline-only names.
Private historical generated asset/route fixtures are absent and the
baseline ran from a separate directory; the 15 differences are not
credited as fixes. Full fixture-equipped execution and presentation
acceptance remain open.
