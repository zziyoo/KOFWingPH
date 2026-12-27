# Q20 — exact controlled motion entries

Base: e6b14fbd7a22f0757eb7b788e26505e4f16a1826 (Q19). Independent candidate; no roster or main change.

## Scope

An opt-in `controlled-motion-common-crouch-return-v1` contract extends the
existing standing/crouching/public-walk host. It consumes actual original
fixture CMD rows of the form `D,DF,F,x` or `D,DB,B,y` with explicit finite
time (2–120), single mapped attack button, exact edge, zero additional
buffer/tolerance. Each entry records its actual directions and time; the
runtime validates the corresponding CommandDefinition and rejects additional
recognizer behavior. The existing one-command-per-posture/button rule
remains. Motion routes are standing-only; standing and crouching may still
reuse a physical button. No aliases, charge, held/release modifiers, extra
directions, arbitrary buffer, or competing standing routes are admitted.
Standing and crouch-return contracts are otherwise unchanged.

In BattleSimulation only a committed, controllable standing root can start
its owned exact motion on the final directional/button edge. History is
observed during an outgoing original authored attack but the attack cannot
be interrupted; an actually recognized motion during the locked final tick
is discarded. A valid consumed motion beats entering public walk; a missing
motion match follows the previously proved walk route. No synthetic command
result is inserted. This is **not** a full MUGEN CMD interpreter: in particular
an ordinary motion from idle through the public 10/11/12 posture clock may
miss the zero-buffer standing gate. Native CMD retained direction/button
and posture timing, normal/motion sharing a standing button, general
special motions, facing changes, AI, and actual original archive semantics
remain unproved.

## Verification

Pinned public Ikemen source revision 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0;
three source files copied from the pinned reference; original authored
two-role archive fixtures only (Amber/Slate). Python suite: 45/45, including
two new motion tests and invalid source modifiers/time/chord/scope cases.
The positive test initially failed against Q19 with an unmapped terminal
declaration. The final .NET Release checker used real BattleSimulation.Step:

- 32 matches, 2,560 steps and 2,560 independent serialized restore steps.
- 16 motion starts across both seat/facing arrangements, near/far; 16 total
  hits (normal and motion, near only); exact move identities and no
  additional motion starts.
- Eight correct isolated relative motion recognitions; 40 negative traces
  (expiry, reversed intermediate/end directions, wrong button, chord).
- Eight genuine recognized but still-locked final-edge attempts; eight
  missing-history attempts; all sixteen use the walk fallback after return,
  no unauthorized attack. Six tampered owner/command documents rejected.
- Existing Q19 generated 16 JSON files byte-identical to frozen Q19;
  CrouchReturnCheck 2,400 steps/restores unchanged, 64 crouch/16 standing
  starts and 48 crouch returns. Existing CS8602 warning only.

Reproduce from repository root with pinned public engine source installed:
```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/motion_archive.py --out /tmp/q20-motion --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/MotionCheck/MotionCheck.csproj -c Release -- /tmp/q20-motion
python3 -B tools/Q8/crouch_return_archive.py --out /tmp/q20-return --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/CrouchReturnCheck/CrouchReturnCheck.csproj -c Release -- /tmp/q20-return
```

No native Ikemen executable, full Core, O2, Godot, or authorized original
character archive run in this cloud stage. Original whole-package closure
remains 0/5. Source-local command capability is not release acceptance.
