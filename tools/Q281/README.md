# Q281 — bounded source pair: standing, grounded hit and shared push

This is a source-only independent candidate, not a whole-role or general
importer completion claim. The earlier Q280 free-motion proof refused
near-range pair positions because the original fighter push was not linked.
Here the original standing receiver's AIR, own common states 0/5000/5001,
first HitDef geometry/velocity/shake, and pinned native order (push before
hit detection) are compiled and checked with the Q280 input/motion chain.
The receiver uses its authored common CNS, not the public ZSS ground-hit
implementation. The supported projection is quiet mode-0 standing, facing
its attacker, unit-scale geometry and nonlaunching first hit with the
normal multiplier/zero extra pause. Stand friction and both AIR clocks
are accounted for, and the initial root positions/receiver clock are
trusted inputs. No observed subsequent location enters the computation.

The first collision is computed independently from attack window and
transformed AIR rectangles after shared push. Supplied contact witnesses
are optional assertions, not a substitute for the geometric decision.
Second-stage contact geometry is checked and launch encounters refused
before settlement; entry to the third state is refused. A same-frame
attack by the receiver, guard, air/fall, corner priority/edge behavior,
other global controller effects, life/power accounting, full input root
and return to standing are not certified by this candidate. Pair receipts
are verified by replay from the original trusted entry; structural restore
alone is not authorization.

## Reproduction

Use the authorized source archive and frozen physical traces outside
the repository. Pin the engine per Q272; create the Q280 chain product
as described in its README. Generate the pair product independently:

```sh
python tools/Q281/ground_pair.py --archive "$TERRY" --engine "$ENGINE" --out "$PRIVATE/groundpair.json"
dotnet run -c Release --project tools/Q281/PairCheck -- "$PRIVATE/chain.json" "$PRIVATE/groundpair.json" "$PRIVATE"/gap-*/native.log
dotnet run -c Release --project tools/Q281/PairCheck -- "$PRIVATE/chain.json" "$PRIVATE/groundpair.json" "$PRIVATE"/frozen-gap-*/native.log
```

The private pair product SHA-256 is
`7b9962b83c8768b91b2e1455797959ac0f14d0504b6e361dcdaeb430d2010b24`.
The matrix uses native physical gaps 50/75/100/125/150 from both seats.
Each run verifies 10 prefixes, 258 paired exact position/state/AIR/velocity
and clock frames with restore/replay, 10 actual push steps (five on each
near path), six nonlaunching first contacts, four first-whiff paths,
44 ground recovery frames, and 34 refusal/mutation checks. Near cases
are certified through the first ground recovery, not through the second
launch and final borrowed-state entrance. The eight second-launch
boundaries are fail-closed. Fresh and frozen original traces match
5,206 Q80 rows. Earlier free-motion Q280 has its own separate gate.

No private products, native trace logs, source archives, or binaries
are included in this branch.
