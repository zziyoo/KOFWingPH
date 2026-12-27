# Q15 — selected public crouch 10→11→12→0 live host

Parent: `1e0b948ab38f9f1d4670f9a4631c589c81cfa5b5`.
New explicit `controlled-standing-common-crouch-jump-set-v1` scope
composes Q14's public crouch state trees with Q13's public jump and owned
ground entry set. Only an original stationary controlled source host is
admitted. No roster promotion or private original package was used.

## Exact live boundary

Selected source 10, 11 and 12 are a pooled public product whose source
lines and dependencies are individually reported. Source 10→11 and
12→0 are linked in this new scope. Entry 0→10 and release 11→12 are
explicit **NewKOF host** Down decisions, not newly claimed native global
controllers. Source AIR 10/12 finite and 11 held with exact clocks,
source control inheritance and zero movement are verified. The optional
AIR6 branch is still a local Q14 product only; the live host rejects it.
The host must start from a committed stationary source 0. An early Down
release finishes the source 10 AIR, reaches 11 for its first tick and
then enters 12. Attack/Up/horizontal movement cannot steal that locked
path or a 12→0 return. State 10/11 remain crouching; 12 is standing with
the source cursor and restricted host input. All use the actual Q14
ordered program (no fabricated CNS). Source crouch controller passes
and the source binary32 C physics are checked for zero velocity;
non-stationary crouch, guard recovery, low attack entry, incoming
interruption/pause parity and native global scheduling remain outside
this proof.

The existing public jump, authored landing and standing attack links
remain available. Existing source clock format is reused; validation
now requires correct state/posture/clock and ownership in this new
scope, without changing the old schema. Any late archive gap clears
the new pooled product and individual source links.

## Verification

Red: unknown importer scope, then the real host probe exposed a missing
standing source boundary when Down was issued before initialization.
Green: explicit unsupported entry rejection, with valid Down input
after the source standing boundary.

* Q8–Q15 focused Python **31/31**, including source selection,
  pooled closure, local shadows, unproved guard path and gap revocation.
* Actual BattleSimulation, eight original fixture matches (both
  different roles, both seat/roster orders, early release and held
  Down). **800 steps / 800 serialized restores**. Eight 10 entries
  (28 ticks), eight 11 entries (32 ticks), eight 12 entries (28 ticks),
  eight standing returns, eight later actual jumps and landing returns,
  16 later ground-command starts/returns, 60 attempted locked inputs.
  Four bad definitions, four invalid source crouch snapshots and one
  unproved startup Down entry reject. No early release skips State 10.
* Q13's 16 generated public jump JSON documents and Q14 four isolated
  crouch program documents are byte-identical. Q13 actual 1,400 Step/
  restore, all 20 jumps/returns and later commands unchanged; Q14 1,512
  actual local controller passes/cursor restores and 88 transitions
  unchanged. Known CS8602 warning remains.

No native Ikemen execution, Windows/Godot/full O2/Core validation or
private original archives. Actual complete original package closure
remains 0/5; no formal characters opened, no main update. This is an
isolated candidate only. No binary or user asset committed.

```sh
export Q8_IKEMEN=/path/to/pinned-ikemen
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 -B -m unittest discover -s tools/Q8 -p 'test_*.py' -v
python3 -B tools/Q8/public_crouch_archive.py --out /tmp/q15-public --ikemen-root "$Q8_IKEMEN"
dotnet run --project tools/Q8/PublicCrouchCheck/PublicCrouchCheck.csproj -c Release -- /tmp/q15-public
```
