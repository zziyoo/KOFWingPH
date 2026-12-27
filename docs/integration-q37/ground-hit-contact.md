# Q37 — ordinary ground HitDef ownership and actual collision boundary

Base: Q36 `ddbfdf34ab2d24fc9314ac77e9e80fecc6e97faa`. Independent opt-in candidate, not main or roster activation.

The new `controlled-motion-common-ground-combat-v1` domain extends the existing source guard contact scope. The two original test archives each generate eight selected attack programs and independent actual receiver AIR/body receipts. No original proprietary package was accessible in this cloud run. These are authored test archives and pinned public engine source, not real whole-character conversion.

- Pin char.go SHA-256 `57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed`: 11674–11675 ordinary shake from pausetime[1], slide from ground.slidetime (constructor zero); 11730–11752 grounded non-falling hit time +1 for positive legacy Mugen duration; 11772–11776 animation reaction; 12587 and 12636 counters after actionRun; 13078 ordinary receiver HitPause reset, 14308 attacker pause +1 before same-tick decrement. 5848–5853 hitOver is strictly negative, shakeOver nonpositive.
- Source compiler binds actual CNS file, line, digest, unique selected HitDef index and activation timer; independent authored slide and resolved clocks, literal pose/animation type, normal payment (not guard fields), source neutral Data 100/100/3000 proof, and receiver friction provenance. Initial scope only stationary ordinary ground contact, zero ground velocity, no fall/transfer or dynamic operands. Medium structurally uses Heavy carrier while native reaction receipt retains Medium.
- On actual BattleSimulation.Step ordinary contact, verify actual acquisition site, contact box, opponent-facing, stationary owned neutral S/C, nonlethal ordinary no-trade and exact settlement proposal. It throws a typed boundary with bound normal-clock and first 5000/5010 cursor. It **does not return an updated BattleState** or commit life, power, hitpause, or native return. Unsupported normal outcomes involving the new scope refuse rather than silently using legacy Hitstun. Existing guard scope is unchanged.
- Clock executes Q36 actual source controller body using observed source-derived counters. Paused local replay is an explicit observation, not full engine global pause. Local transition/return requests do not prove live host continuation. Real hit damage/payment/animation, nonzero displacement and full return remain future work.

## Reproduction (cloud)

Set Q8_IKEMEN to the pinned public Ikemen source root; PYTHONPATH=tools/MugenImporter:tools/Q8. Run:
```sh
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -q
python3 -B tools/Q8/ground_hit_contact_archive.py --out /tmp/q37-owner --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/GroundHitContactCheck/GroundHitContactCheck.csproj -c Release -- /tmp/q37-owner
dotnet run --project tools/Q8/GuardClockFieldsCheck/GuardClockFieldsCheck.csproj -c Release -- /tmp/q35-clocks-v2
```

82 Python tests passed (includes three new focused tests and inherited/rediscovered fixture tests); 8 actual ordinary boundaries and 8 exact checkpoint rejections, 112 actual precontact steps, 172 local clock steps and JSON restores (44 paused), 8 terminal requests, 18 malformed receipt/clock rejections. Two seats, standing/crouching, distinct literal animation type (Medium/Hard) and 3/0 shake, independent/omitted slide. Failed first red test rejected new scope before implementation. Q35 regression 72 actual guard contacts, 1728 steps and restores, 72 returns/payment, 116 movement, 36 early/36 late ctrl, 12 immediate transfer/return; all passed. BattleCore compiled, existing CS8602 warning remained. Full Core, Godot, and native runtime replays not rerun. Whole-role closure remains 0/5; no original package or binary uploaded.
