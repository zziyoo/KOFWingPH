# R19T-A: exact empty legacy HitBy on an actual owned melee body

Base is experimental M2c11 `9f733748dbd3cdf7e3f9a2b79d4c8f0c9881ea93`,
whose push CI 51738071900 succeeded. This is a deliberately narrower
transferable contact bridge, not a claim that the original Terry helper
30000 opening/ghost corpus is closed.

## Evidence and admitted contract

Independent R19T audit `afaefafd6b08c64e3e94b7dc41ab4a4e0a9a0ac5`,
`docs/R19T_STATE30000_GUARD_AUDIT.md`, pins Ikemen-GO
`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`. Its source anchors prove the
legacy value/value2 empty controller parses positive slot 0 with zero
attribute mask, time 1, no redirection, and normal unstacked slot behavior;
the actual incoming HitBy check rejects every attribute when active.
The native instrumented run measures the slot refreshing in order, never
affecting the root/other helpers. The original fixture remains healthy
while the root is damaged. This was audited independently; private source
archive and native instrumentation were not rerun in the cloud.

Use the existing actual-melee pre-contact bridge (F59, independently owned
body, direct creator without its own pause budget, existing roster/gap
gates). Emit the controller as `hitby`, not `nothitby`, preserving the
empty positive slot meaning. Only the explicit empty legacy pair,
ordinary repeat eligibility, single local slot 0, default/explicit duration
1, and unconditional or bounded local time prefix are admitted. The prefix
is an original regression of the proved one-tick expiration rule, not a
claim that this condition exists in the private archive.

The runtime derives a current slot from the object's actual ordered
controller firing; it denies only that object's real sourced incoming
melee contact before contact ledgers, hitstop, damage, and receipts. The existing ordinary direct-body birth first commits at local tick zero
with no eligible contact pass yet; the slot first appears after its first
actual action pass. This does not model the native appended birth frame. No
fabricated hitbox or root-wide immunity is added. The existing negative
slot remains separate, and all existing F59 limitations remain.

Not admitted: nonempty positive attributes, ignored or nonempty value2,
new slots, stack/redirection, extended time, arbitrary trigger expressions,
protection on a noncontact actor, fully general throws/projectiles/Targets,
or the native independently clocked A/input helper 30000. AttackDist is
separately pending and must affect only guard proximity, not collision
boxes. No claims about stock binary, KO, own independently clocked
hitpause, or full character conversion are made.

## Verification

- Initial core red: 6 positive cases rejected with "Unsupported source
  controller: hitby"; 6 rejection controls passed. Initial Python red:
  both authored empty-positive variants blocked by the object pre-contact
  gate. All five invalid source variants remained rejected.
- Final focused core: 60/60, including 14 new cases (dual seats, sustained
  and finite refresh, positive versus no filter, one real controller pass,
  byte-identical checkpoint replay, root remains damageable, five invalid
  operands, competing writers, no noncontact claim, both independently
  generated source sidecars loaded into a real battle roster).
- Python: 28/28 methods, including two new methods with seven authored
  positive/invalid variants and existing F59, F6, F7, F8 contracts.
- The real guard proximity consumer currently checks root moves and ordinary
  projectiles, not source-object AttackDist. Admit that separately only with
  an actual source actor and a dedicated proximity test.
- Additional Python dynamic actor, object filter and registry suites: 21/21,
  giving 49/49 across all targeted suites.
- Full same-host Release core: 5519/5619 baseline to 5533/5633 candidate.
  Exactly 14 new passing rows, none removed; all 100 historical fixture
  failure identities, messages and normalized stacks unchanged.
