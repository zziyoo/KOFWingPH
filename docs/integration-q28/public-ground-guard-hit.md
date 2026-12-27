# Q28 — selected public grounded guard hit bodies (local)

Base Q27 fc97031d0d6073288324c3bfb38164c4d433e38d. Independent source
candidate. No live contact host, main or formal role changes.

## Source and explicit bounds

Pinned public Ikemen revision 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0,
the same public common source, compiler, char and additional bytecode
digests as Q26/Q27. Actual positive source StateDefs 150 (374),
151 (383), 152 (389), 153 (398) and original functions
IkSys_HiToLoAndLoToHi (254), IkSys_GuardShaking(anim) (349) and
IkSys_GuardKnockedBack(nextState) (357) are parsed as ordered,
parameterized AST; seven controller digests checked by Core.
A same-number local override, competing local function, missing or
ambiguous AIR150/151 or non-held final frame rejects. Current scope
is ground S/C, H movement type and N/S/C physics; no air guard states
154/155.

Shaking selects actual AIR150/151 through the function argument on
each executed body tick, then checks hitShakeOver before the high/low
switch. It chooses 151/153 using the current Down input; a genuine
positive ChangeState executes that selected local destination body
on the same tick and short-circuits the old tail. Thus Time0 feedback
square duration 3 (150) or 4 (152) is requested only if shaking did
not already transfer. The knocked-back body at Time0 selects actual
owner HitVelSet X; at Time=slideTime or hitOver clears velocity, at
Time=ctrlTime gives control, then performs the actual HiToLo function,
and on hitOver requests the fixed target parameter 130/131 with Ctrl1.
The final return is a same-body-tick terminal **request**: the public
130/131 guard host still needs to execute that destination and any
resulting switch/stop, so no live defense result or host link is
claimed.

Pinned char.go 5848–5854 distinguishes hitOver (hittime<0)
and hitShakeOver (hitshaketime<=0); 11653–11666 collects native
guard pause/hit/slide/ctrl/velocity; 12587–12589 and 12636–12637
decrement separate shake/hit fields under the actual update rules.
The local model accepts **explicit external observations** for
Paused, HitShakeOver and HitOver and an immutable contact receipt
for slideTime, ctrlTime, raw ghv.xvel (world sign), facing and
effective S/C friction. It does not synthesize those from an
unproved HitDef or assume shake equals global HitPause. In the
admitted no-ignorehitpause positive bodies, external paused
ticks execute none of these controllers, emit no request and
do not advance the local cursor. Existing bytecode pin
10869–10892 establishes HitVelSet X multiplies ghv.xvel by facing.
Local binary32 projection integrates the pre-friction velocity once
in the unit-scale unbound case; S friction cuts absolute residual
below 1, C friction does not (char.go posUpdate). Effective
hit friction is an explicitly observed input, not an inferred
native default. The animation write receipt preserves every
ChangeAnim/header selection; local held-prefix clock is a scoped
projection rather than proven renderer timing. Feedback is a
deterministic request with state/time/waveform/duration, not actual
controller vibration, audio or rendering.

## Verification

- Python Q8–Q28: 63/63, two new actual source checks. Before the
  adapter existed Q27 failed import of compile_guard_hit. Invalid
  selected source, missing/duplicated AIR and competing function
  cases reject.
- C# Release local test: 144 original fixture sequences over both
  initial guard postures, both facings, shake lengths 0/1/4, slide
  0/2/5, ctrl 0/3, alternating Down, and externally supplied paused
  ticks. 1,616 local steps and independent serialized restores;
  416 frozen samples, 240 executed shake ticks, 816 continuing
  knockback ticks, 96 feedback requests, 48 transitions to 151 and
  96 to 153, 144 return requests including eight in the same tick
  as initial shake transfer, 40 zero-slide entry cases, 144 ctrl
  writes, 824 posture switches. Two additional raw-zero mirror
  HitVelSet cases prove signed zero is preserved by C friction and
  cleared by the S cutoff, with independent serialized restoration.
  Eleven malformed source products/cursors/observations/scales reject.
- Q27 regenerated 16 JSON files byte-identical; real grounded guard
  host checker repeated 1,100 BattleSimulation steps/restores,
  strict source guard range, 12 guard entries/returns and actual
  contact refusal. Supporting Core build retains existing CS8602.

No actual native executable, full Core, O2, Godot, actual contact
settlement or original authorized package run this round. Original
whole-package closure remains 0/5. Q27 actual guard contact refusal
is deliberately unchanged.

## Reproduce

```sh
export Q8_IKEMEN=/path/to/pinned/ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/common_guard_hit_archive.py --out /tmp/q28-hit
dotnet run --project tools/Q8/CommonGuardHitCheck/CommonGuardHitCheck.csproj -c Release -- /tmp/q28-hit
python3 -B tools/Q8/public_guard_archive.py --out /tmp/q28-guard --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicGuardCheck/PublicGuardCheck.csproj -c Release -- /tmp/q28-guard
```
