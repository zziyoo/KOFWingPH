# Q33: deferred nonzero source guard chip and power

Base Q32 `0678eaf6e859f7af70060533a2d6dd71040e4d58`.
Restricted stationary grounded source guard now commits actual nonlethal
chip and both power gains at their next-action phase. Existing zero
payment loop and older unproved source contact rejection remain.
Original role closure remains 0/5; main unchanged.

## Source phase and ownership

Pinned char.go SHA-256
`57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed`:
CharData.init 327–339 has attack/defence 100, power 3000;
4383–4395 reads the character-owned Data overrides. The importer
now produces a neutralPaymentBase receipt from that exact archive
file+digest (explicit literal 100/100/3000 or proved defaults),
requiring one or no Data table and no competing definition.
It is emitted only for nonzero-payment source definitions.
Nonneutral/ambiguous cases do not gain authorization. Earlier
Q30 receipts without this additional proof remain audits.

At collision, 11928–11931 accumulates guard life damage in
getter.ghv.damage; 12005–12007 accumulates attacker mhv.power and
receiver ghv.power. 12549–12553 performs absolute lifeAdd in MT_H
on the next eligible actionRun, clears the amount; 12655–12664
pays both power accounts independently of hitpause and clears them.
8910–8940 applies native attack/defence scaling and bounds/rounding;
9052–9059 routes power through its owner. Only neutral native and
Core multipliers, exact raw integer chip and nonlethal life, static
explicit powers, cap 3000, no scripted damage, other collision,
movement/KO/pause/root host are admitted. No guard KO, redlife,
guardpoint/dizzy, nonneutral calculations, visuals or native
executable equivalence claimed.

The actual resolved blocked HitDef is checked against the source
controller, attack instance, both source owner proofs, real contact
box and candidate source guard posture **before** the older immediate
settlement mutates accounts. Its deferred receipt suppresses the
legacy life/power writes but retains contact-group deduplication and
BlockConfirm. The actual Blocked event reports 0 applied life on
contact. At the next admitted Q29 source reaction phase, even while
the attacker is frozen, the pending source life and both power
amounts are applied exactly once, with a separate SourceGuardDamage
event for actual chip. The phase-0 receipt binds initial account
values; subsequent cursor phases require already-paid values and
the identical owner-derived amounts. Missing receipt, tampered
values and wrong shape reject. The optional receipt is omitted on
Q31 zero-payment states, while paid checkpoints have a separate
Q33/C/SourceGuardPayment tag. The actual Q32 terminal guard and
neutral return remain in use.

## Acceptance

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
export Q8_IKEMEN=/path/to/pinned/ikemen
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/guard_payment_host_archive.py --out /tmp/q33-paid --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardPaymentHostCheck/GuardPaymentHostCheck.csproj -c Release -- /tmp/q33-paid
python3 -B tools/Q8/guard_reaction_host_archive.py --out /tmp/q33-zero --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardReactionHostCheck/GuardReactionHostCheck.csproj -c Release -- /tmp/q33-zero
python3 -B tools/Q8/guard_contact_owner_archive.py --out /tmp/q33-audit --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardContactOwnerCheck/GuardContactOwnerCheck.csproj -c Release -- /tmp/q33-audit
python3 -B tools/Q8/public_guard_archive.py --out /tmp/q33-old --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicGuardCheck/PublicGuardCheck.csproj -c Release -- /tmp/q33-old
```

- 70/70 Python including default/explicit neutral base and three
  nonneutral Data refusals of payment authorization.
- Two distinct generated actor archives, 8 moves each. Amber
  chip/get/give=1/5/3, native default Data; Slate=3/7/4, explicit
  neutral Data. 12 paid actual contacts, 12 subsequent payments,
  12 full returns, 356 actual steps and canonical restore checks
  including exact event sequence. Twelve frozen attacker gains, four
  cap cases, four life=chip+1 cases, four lethal and four nonneutral
  multiplier contact refusals. 48 malformed/missing payment,
  wrong paid discriminator, and paid-power drift checks.
- Q32 zero-payment regression 24 complete scenarios/580 steps +
  4 same-round double-contact scenarios/202 steps; all restores
  pass. Historical Q30 proof-less receipt simulated by omitting
  only new neutralPaymentBase, 8 actual refusals + 8 restored
  receipts, 80 precontact steps and 8 invalid definitions pass.
- Q27 older guard host 1100 actual steps/restores, 2400 geometry
  tests and prior real contact refusal pass. Existing CS8602 warning.
- No full .NET suite, Godot, native executable or private original
  role matrix rerun in this round. No uploaded binary/asset.

Next: support nonzero but exactly projectable native guard knockback
and independently authored guard slide/ctrl timing without the
existing Core linear knockback shortcut. Use the same source receipt
and zero cornerpush boundary, calculate native per-phase movement,
and prove geometry before widening source contact scope.
