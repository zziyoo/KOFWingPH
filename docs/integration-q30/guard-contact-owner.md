# Q30: archive-owned ground guard contact boundary

Base Q29 `d811c90d0359eb3af457ce56d886e2804bcf7974`.

The new opt-in source domain
`controlled-motion-common-ground-guard-contact-v1` extends Q27's
ordinary ground guard host with Q28/Q29 metadata. The old domain is
unchanged. The collision still fails closed; no partial BattleStepResult,
native guard payment, or completed 150–153 runtime is claimed.

## Actual importer and collision integration

For each selected and successfully lowered root move, the importer
compiles its source-owned literal guard receipt from the archive. It
records the actual CNS SHA-256, file, line, controller index, trigger
time, guard timers and static chip/power fields. The receiver's own
CNS Movement fallback values and selected public 150–153 AIR/controller
program are a separate owner, not a policy or a preselected opponent.
Only zero effective horizontal guard velocity/cornerpush and positive
hit duration are admitted here. Q29's broader local product is unchanged.

FighterDataLoader and the common owner validation check the selected
source guard inventory, actual HitDef controller slot, single activation
predicate Time=n, attack-owner indices, one contact group, literal
lowered guard damage, attacker/receiver power, blockstun and pause.
The receiver's friction must agree with the actual standing/crouch
Movement constants. Same-file source digests and fallback values must
agree. Binding at actual contact combines the attacker's receipt with
the other definition's receiver friction and guard-hit program; an
attacker HitDef override retains its own value. Snapshot fingerprints
include both source owners.

The existing actual BattleSimulation.Step guard-contact rejection now
emits a typed boundary exception only in the new scope when a real
blocked root melee settlement has a contact box, one admitted
attacker/receiver, active source action/HitDef acquisition site, opposed
facing, grounded living receiver, zero knockback, and source guard
candidate. Its initial 150 or 152 cursor uses the actual source
candidate posture (legacy GroundGuardCrouching can be null).
This is a real overlap and actual selected contact/settlement receipt,
not an artificial direct call to the source model. Proposed damage and
power are observations of the rejected step; the caller's checkpoint
remains unchanged. The reaction phase starts at 0 and the two clock
values remain independent. The exception is an explicit host boundary,
not a workaround permitting input or payment.

The ordinary source guard contact exception remains for older domains,
unproved non-guard contacts and unadmitted combinations. Neither the
new public hit body nor its pending phase is registered as final linked.

## Gates

```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
export Q8_IKEMEN=/path/to/pinned/ikemen
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/guard_contact_owner_archive.py --out /tmp/q30-owner --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GuardContactOwnerCheck/GuardContactOwnerCheck.csproj -c Release -- /tmp/q30-owner
python3 -B tools/Q8/public_guard_archive.py --out /tmp/q30-old --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicGuardCheck/PublicGuardCheck.csproj -c Release -- /tmp/q30-old
```

- 69/69 Python; two independently generated 8-move actor definitions
  (16 selected sites), no compiler gaps in the opt-in controlled domain.
  Invalid velocity, zero duration, dynamic/duplicate parameters fail.
- Eight actual near grounded guard collisions across both roster orders,
  both seats, and standing/crouching; 80 genuine preceding steps.
  All eight restored checkpoints reached exactly the same source site
  and initial reaction cursor. Different source pause/hit values and
  other actor's friction asserted; chip/power receipt checked (not
  paid in a returned state). Eight malformed owner definitions rejected.
- Q27 real far-guard regression: 1100 steps/restores, 12 entries/returns,
  8 negative-distance cases, 2400 strict distance tests; original
  contact refused, old four definition/two cursor negatives retained.
- Existing CS8602 warning retained. No actual native engine/Godot/full
  Core suite or original five-package regression in this round.

Next: commit a real first collision state (under the new opt-in domain)
with owner-bound pending reaction cursor and separate attacker pause,
defer payment if native phase requires it, and drive the next active
receiver state through Q29. Then release into actual 130/131, including
same-tick guard followup only when proved. Preserve old null-field
snapshots and reject other contacts during the isolated reaction.
The full original-package closure still remains 0/5. Main unchanged.
