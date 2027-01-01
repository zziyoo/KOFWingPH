# Q402A — delayed carry source graph and positive edge geometry

The original zero-damage MISS strike names an exact normal target. Only
the authored TargetState on MoveHit=1, followed by an own ChangeState
guarded by MoveHit and P2StateNo matching the foreign target, starts the
additional graph discovery. The own carry must have a literal indefinite
local TargetBind and a FrontEdgeBodyDist<=0 exit into an authored bound
damage body. Receiver states named by that body become source-proved
borrowed reaction candidates. Both speculative compiler discovery and
the loaded C# bank recheck the graph. Mismatched ID or state predicates
do not connect the further receiver states.

The positive phase now reads grounded front edge body distance from
its authenticated stage, current position, facing and edge width, with
native integer truncation. Helper/foreign/airborne reads remain unlinked.
Literal local -1 bind operands are preserved in the compiled bank; the
runtime still refuses their unlinked lifetime. Captured execution, release,
rendered sound and full-route acceptance remain separate.

The checker parses all five rebuilt private banks, verifies the real
delayed carry graph and directional edge arithmetic. Synthetic discovery
tests exercise the exact positive and mismatched negative forms.

```
dotnet run --project tools/Q402/Check -c Release -- <private-data>
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p 'test_q402*.py'
```
