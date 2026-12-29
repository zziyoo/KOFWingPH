# Q178-T — owner-authored posture-body boundary

Scope: parse the explicitly selected original character CNS states 10, 11 and
12 and four finite AIR actions; execute only their positive-state controller
rows. State/action selection, clock advancement, same-tick state entry,
movement, RNG, opponent and native engine parity are separate dependencies.
No production BattleSimulation path, roster change, or character closure is
claimed.

This component does not reuse the public common crouch AIR clock because the
actual authored standing/crouch cycle has a different animation definition.
A source-product digest binds the narrowly supported table. Entry header
fields are applied separately; unset control and priority are inherited, and
the positive-state table returns an explicit transfer or animation request.
Caller-supplied finite AnimTime is not advanced or independently projected.
Inputs outside the proven source domain reject rather than fall back.

Original user asset and derived private product must not be committed.
Native differential is a separate pending acceptance condition.

## Evidence from this candidate

- Private product SHA-256 `5eb9a66f2a86979eadbb5b0da406dbe3484d60dc87b3eedd4fdca4544d2a2a48`.
- A constructor/body placeholder failed the new test first. The implemented
  source-product evaluator then built and passed **7,492 assertions** and
  **13 rejection cases**. The Release build retains the pre-existing CS8602.
- Full BattleCore test command: 6,950 passed, 100 failed, 26 skipped (7,076
  total). All 7,076 (test name, outcome) multiplicities equal the Q177-T
  run, including all 100 historical failures. No full-suite success claim.
- Q182-T's independent native collector has a successful separate-character
  control, but no original Terry trace yet. This is a component gate, not a
  native crouching host or any full character import.

```bash
python tools/Q178/posture_product.py "$AUTHORIZED_TERRY_ZIP" "$PRIVATE/posture.json"
dotnet run --project tools/Q178/PostureCheck -c Release -- "$PRIVATE/posture.json"
dotnet test tests/BattleCore.Tests -c Release --logger trx
```
