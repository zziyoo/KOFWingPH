# Q31: committed zero-payment ground guard reaction

Base Q30 `b9a5e4499543e27641711b02bfe90729c87135d3`.
The existing opt-in `controlled-motion-common-ground-guard-contact-v1`
can now commit one immobile, grounded, isolated **zero-payment** blocked
HitDef and execute the source 150–153 reaction on subsequent genuine
BattleSimulation.Step calls. This is not a complete character, payment
implementation, general guard link, or Godot presentation claim.

## Entry and clocks

Q30's actual collision ownership and both source receipts are retained.
The generated source must explicitly request zero guard life cost,
zero attacker power, and zero receiver power, and actual settlement
must agree. Nonzero payment retains the Q30 typed rejection. Only
one opposed ground contact, no displacement, no competing pause,
throw, projectile, object, root host, training, or KO is admitted.
The ordinary combat resolver really records the attack identity,
contact group, block event and block confirmation. No artificial
pre-recorded contact is supplied. The old general Blockstun timer is
only a projection (2 + shake + max(0, hit)); it cannot release the
source reaction or permit a cancel.

For the pinned `char.go`, 11584–11669 selects native ground guard
parameters, 13096–13112 changes to the receiver's 150/152 in the
contact tick, 14320 sets the attacker's pause to max(1, authored+1),
and the same tick's Char.tick decrements its positive pause at 13152.
Accordingly the following action freeze count in Core is
max(1, authored+1)-1. This is a source-derived phase contract, not a
new native executable measurement. The receiver installs no legacy
HitPause: its separate source shake/hit clocks advance on each
admitted subsequent actionRun. Q29 computes the exact ordered 150–153
body and source clock, including the shake-to-hit transition and
same-phase decrement when shake reaches zero. The host verifies
zero local displacement, only held Down/back input on receiver and
no attacker input, valid matching attack instance, no extra outcome
or position/health/power change. Presentation is not verified.

The new optional SourceGuardReaction state carries source owner
fingerprint, move/site/attack-start/contact frame and Q29 cursor.
Null fields remain omitted; active snapshots have a separate tagged
Q31/C/SourceGuardReaction checkpoint shape. Restore rebinds both
actual definitions, validates seat, source state, activation site,
contact identity, fingerprint, clock relation and exact projected
attacker pause. Stripped schema, missing owner, invalid fingerprint
and unproved cancel are refused. On a genuine HitOver return request
the host still explicitly rejects before submitting that frame;
130/131 and later body execution are Q32 work. No native feedback
delivery or full public HIT library closure is asserted.

## Gates

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
export Q8_IKEMEN=/path/to/pinned/ikemen
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/guard_reaction_host_archive.py --out /tmp/q31-host --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardReactionHostCheck/GuardReactionHostCheck.csproj -c Release -- /tmp/q31-host
python3 -B tools/Q8/guard_contact_owner_archive.py --out /tmp/q31-nonzero --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardContactOwnerCheck/GuardContactOwnerCheck.csproj -c Release -- /tmp/q31-nonzero
python3 -B tools/Q8/public_guard_archive.py --out /tmp/q31-old --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicGuardCheck/PublicGuardCheck.csproj -c Release -- /tmp/q31-old
```

- 69/69 Python. Two separately generated actor definitions (8 moves
  each) with explicit zero guard damage and powers. No new compiler gaps.
- 12 actual committed blocked contacts across roster order, seat,
  standing/crouching and alternating held Down. 210 real steps with
  210 canonical checkpoint replays; 78 actual source reaction
  continuation steps, 12 first knockback entries, 24 attacker
  frozen actions, 12 exactly-once block events, no additional hit/block
  event during any continuation. Twelve terminal requests/replays
  correctly refused; 48 snapshot/input negative checks.
- Q30 nonzero-payment scope: eight real blocked collision boundary
  refusals, eight restore checks, 80 preceding steps, eight invalid
  definition tests. Q27 unchanged: 1100 actual steps/restores, twelve
  entries/returns, 2400 range geometry probes, previous near-contact
  refusal and bad-definition/cursor checks.
- Existing CS8602 warning retained. Native engine execution, full
  Core/Godot suite, original authorized package matrix not run here.
  Source 150–153 execution is restricted to the zero-payment host;
  general dependency/final-link coverage unchanged. Original full
  character closure 0/5 and main unchanged.

Next: execute the exact returned 130/131 with inherited control and
ordered same-tick body; then move to actual source 0/11. The second
independent task is delayed nonzero guard damage/power using the
native actionRun payment phase, never double-applying the old
immediate settlement. Proof of native actual round clocks and
additional original-package source closure remains mandatory.
