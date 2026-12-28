# Q141 — Q140 Terry source opening + Q138-K real Kyo session

Two ordered parents: Q140 `6eddd357cdefff188642aef2b39d1c6335117c35`
and Q138-K `c2d285b44057bb8eecfcda904edb641d4ccb6f91`.
The combined candidate retains exact Q137-K and Q138-K changes relative
to their common Kyo contribution Q133-K `e8cfd2371c3888181180a5d218afef018b1cd817`.
All 30 increment paths were independently checked against the Q133
old blob (or absence) in the Q140 workspace. All 30 match, so all Q138
blobs transfer without path conflict. Q139/Q140 Python source products,
test code and documentation are retained; no C# or existing source
file is rewritten for the integration.

## Upstream proven runtime and source scope

- [Q138-K](../integration-q138-k/README.md): 16 original native
  Kyo/Kriz matches / 9,600 ticks; Core compare and restore 9,352 ticks,
  16 object and 18 ordinary HitDef payments, four guard and two counter
  cases, 374 refusals. 248 simultaneous-contact suffix ticks are native
  only and still refused in Core. Source Helper remains limited to
  actual initial 1000 power; no fake recharge, no KO/rounds, guard
  recovery only neutral, no whole-role claim. The exact source files
  and original report are included, **not re-run** with the missing
  original Kyo archive in the direct worker.
- [Q140](../importer-q140/README.md): six Terry logical opening paths,
  1,048 root passes, 465,312 negative controller visits, 5,324 positive
  visits and 3,156 root-source draws, all documented child body gates
  and 88 sampled replays. Positive same-pass transitions are implemented
  at the source-observation level, not as native actor allocation or
  full BattleSimulation. Continuing Reserve, cross-owner native shared
  scheduling, source state0 and first Ctrl still need actual proof.

## Executed integration gates

Actual merged-workspace Release builds succeeded for all four exact
Q138 SessionCheck/LegacyBytes and Q133 ChainCheck/DefaultBytes projects.
One existing CS8602 in the Core build, no new build errors.
- Q123 actual mixed whiff: 32 routes, 8,800 steps and checkpoint
  comparisons, 96 actual HitDef activations, 98 refusals; preserved
  1,280 old root/event steps and four ordinary payments.
- Q124 Core-only 668 steps/restores, four hits, four AI fences,
  66 refusals, four Terry motion-only slots. No native runs here.
- Q8 Python 82 tests in the integrated workspace all pass.
- Q140's explicitly scoped composed source gates were rerun against the
  same Python tree while these disjoint C# files were transferred;
  all reported Q140 results passed (see its report).

No full Core suite, Godot frontend, new native Kyo session, native
Terry actor, full five-package matrix, or newly rendered assets were
run. No main, roster, visibility, private packages, raw data or
binary changes. Whole packages finally linked remain **0/5**.
This is an independent combined candidate, not an installed role.

```sh
dotnet build -c Release tools/Q138/SessionCheck
dotnet build -c Release tools/Q138/LegacyBytes
dotnet build -c Release tools/Q133/ChainCheck
dotnet build -c Release tools/Q133/DefaultBytes
dotnet run -c Release --project tools/Q123/WhiffCheck -- "$Q123_PRODUCTS" "$Q123_HOST"
dotnet run -c Release --project tools/Q124/BirthCheck -- "$CLONE_BIRTH" "$Q69_PRODUCT" /tmp "$RUGAL_MOTION" "$TERRY_BIRTH" --core-only
PYTHONPATH=tools/MugenImporter Q8_IKEMEN="$ENGINE" python -B -m unittest discover -s tools/Q8
```
