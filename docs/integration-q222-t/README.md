# Q222-T: physical CMD custody for original crouch normals
Parent: `fb7be4f5625b055f8fb89866855783e419b957da` (Q220-T).
This is an opt-in source-host lane, not production BattleSimulation or a complete character import.

## Source authority and custody
* Rebuild Q144 detector and CMD authority, Q145 body, Q146 mode body,
  and the Q147 88-definition physical CMD product using the unchanged generators.
  Final reviewed product SHA-256
  `92c476d9a2ce2cad9a613607a2a0c35946fd0494b650b44eb2adfbf00a522309`.
  The underlying compiler, command and opening pins remain unchanged.
* `SourceCrouchCommandOpening` owns both source input clocks. The input is
  physical held masks, never a caller-selected command name. From F308,
  `SampleOpening` binds the facing and time to the computed Q220 motion cursor;
  at F366, `EnterExchange` consumes the current sample and derives the names.
  The new selector facts intentionally have no command-name field.
* The earlier negative-state prefix, root/helper banks and RNG remain external
  bounded facts. No full negative-state scheduling, general hitpause/device
  input policy, mid-round input recognition or production integration is claimed.
* The independently repeated Q198 raw observations are private. The projector
  confirms compressed source log SHA-256s from the existing manifest, checks
  both repetitions, actual neutral levels during F0–307, fixed native facing
  through F366, then records actual root current/previous seven signed ages and
  active command name sets F308–366. Expected native names are only an oracle.
  Duplicate declarations are compared as distinct names, not command-slot order.
  Projection SHA-256
  `ca95b6d51e8ce6ffcd2a4b99ac18c4eced20b5dce3f3a188667b259cc56c8116`.

## Test scope
32 actual mirrored x/y/a/b near/far/back/downback routes, 11,744 paired
physical samples (23,488 individual-seat samples), every pair JSON-restored and
replayed, 3,776 native root command snapshots, 50,439 comparisons. No
native command snapshots before F308: the neutral raw physical prefix was replayed
and the actual F308 age (-309) checked, not assumed as an initial cursor.
All 32 F366 selections enter the entire bounded Q220 opening/exchange path:
1,856 opening ticks, 3,744 authored bodies, 96 real boundary-free size pushes;
1,290 exchange host ticks, 1,048 attacker ticks, 908 receiver ticks,
666 concurrent ticks, 24 real contacts/payments and 8 whiffs.
A mutation swapping physical X and Y fails on actual route 0-x-near at F366:
native X age 1, Y age -367, mutant X age -367, Y age 1.
Stale sample epochs, wrong last facing and wrong seat clock are refused.
Q220's historical test remains independent and does not require the new clock.

## Reproduction (private inputs only)
Use the authorized original Terry archive, pinned public Ikemen source, private
Q198 raw runs and prior Q220 proof files. The original archive, raw traces and
derived private products must not be added to Git.
```sh
python tools/Q144/products.py "$ZIP" "$ENGINE" "$PRIVATE_CMD_DIR"
python tools/Q146/mode_products.py "$ZIP" "$ENGINE" "$PRIVATE_MODE_BODY"
python tools/Q147/products.py "$ZIP" "$ENGINE" "$PRIVATE_CMD_DIR/command.json" "$PRIVATE_MODE_BODY" "$PRIVATE_PHYSICAL"
python tools/Q222/native_command_cases.py "$Q198_TWO_RUNS" "$PRIVATE_PROJECTION"
dotnet run --project tools/Q222/CommandCheck -- "$PRIVATE_CMD_DIR/detector.json" "$PRIVATE_CMD_DIR/command.json" "$PRIVATE_MODE_BODY" "$PRIVATE_PHYSICAL" "$PRIVATE_PROJECTION"
# The existing Q220 argument list is unchanged; append the five arguments above.
dotnet run --project tools/Q222/ExchangeCheck -- <25-Q220-private-arguments> <5-CMD-private-arguments>
```

Final exchange checks: 42,003; 144 explicit refusals (48 historical
post-contact/receiver omissions and 96 new stale/facing/ownership refusals).
The source motion checks are unchanged (207,272), as are the peer approach checks
(20,183) and continuous receiver checks (19,192).
