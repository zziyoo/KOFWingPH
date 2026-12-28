# Q136 — composed Q135/Q133-K source candidate, quiet human detector and Reserve
Parents, in order: Q135 `cbd3023606bc04a41644cac7e34925fa9ad5da58` and
Q133-K `e8cfd2371c3888181180a5d218afef018b1cd817`. All 19 paths in
the Q129-K→Q133-K increment have identical old bytes (or absence) on
Q135 and Q129-K; their exact Q133-K blobs are retained, with no overlap
with the new Terry importer changes. The original Q133 report is
carried unchanged. No Kyo package is present in this root worker:
the Q133 C# harnesses were built, **not** executed with Kyo or re-run in
native. Q137-K is a separate later candidate, not included here.

## Source behavior
The Q134 quiet root tail now has explicit, independent opt-ins for
an observed human detector and observed initialized Reserve flags.
Legacy calls still refuse -1 or new float flags. The root may request
30000 at -1 site86 and observe success/failure, but a new allocation
must read zero in the current pass. Q135's original detector body writes
-1 on observed human commands; a later root pass reads it through actual
site95. The detector's original DestroySelf request then occurs when
root var59 is nonzero. A detected root with an absent detector does
not create a new one. AI (+1), other root phases and contradictory count
observations remain refused. The test composes the original root and
detector bodies with explicit ordered observations; this is not a
native actor allocation/scheduler or a new C# gameplay host.

The actual Member.cns Reserve 9900 body is privately compiled with
its original header, creator site18, and 59 source controller sites.
Only the first quiet body is admitted: a living single opponent, intro,
fresh source-local vars, explicit prior quiet parent factors, and no
Reserve flags. Both teams' original member-slot projections are
executed. Sites12–19 do not consume RNG: the actual initial sites
0/1 set their respective guards to zero. Sites30/31 write parent
fvar38/39=1, without overwriting existing factors. Both original
Explod requests (same ID, separate requests) with the actual animation
and position values, position and turn requests, and life baselines
are computed. No drawable, allocation or rendered effect is invented.
An actual root-tail→Reserve→root-tail test passes the original factors
and seed, sees both flags and prevents a second creator request.
Future Reserve bodies, ADV/EX, shared native actor scheduling,
capacity with all mandatory objects and complete native root
negative/positive opening remain open.

## Executed checks
- 16 logical detection cycles, 23,016 ordered root sites, with failed
  allocation/retry, later readback, retirement, no recreate, deterministic
  JSON observation round-trip; explicit legacy and contradiction refusals.
- Nine actual first Reserve bodies, 531 source sites, 18 parent flag
  writes, 18 effect requests, zero RNG draws, eight refusals. Two hash
  seeds give identical source product SHA-256
  `a43dbe88cc0a093dcae1c9f32dd1e1bbdb5c4fc5b6436a66287fb72c0bbe65f3`.
- Q134 324 quiet cases / 133,164 sites / 972 draws / four refusals
  and Q135 130 owner steps / 11,440 sites / six detector cases / six
  refusals, both regenerated products byte-identical to frozen parents.
- Exact Q133 ChainCheck and DefaultBytes projects compile. Q123 legacy
  actual Core 1,280 default root/events and four payments; 32 whiff routes
  8,800 steps/restores, 96 activations, 98 refusals. Q124 Core-only
  668 steps/restores, four hits, four AI boundaries, 66 refusals and
  four Terry isolated-motion slots. No native Kyo/Q124 rerun.
- Q8 Python 82 tests all pass after restoring the missing unchanged
  Q8 test files and policy from Q135 into the sparse local workspace.
  Initial discovery failed due absent directory, then 99 errors due absent
  policy fixture; final run passes all 82. Core build has the existing
  CS8602 warning; no new build errors. Full Core suite, full five-package
  matrix, Godot build, and native actor runs were not executed.
- No main, character roster, visibility or private asset changes;
  whole-package final linking remains 0/5, not a release.

## Re-run
Generate Q134/Q135 products and Q131 actor product from the authorized
Terry ZIP and pinned Ikemen source using their own report commands.
Then:
```sh
python tools/Q136/check.py "$TAIL" "$COMMAND"
python tools/Q136/reserve_check.py "$PRIVATE_TERRY" "$ENGINE" "$ACTOR" /tmp/reserve.json "$TAIL"
dotnet build -c Release tools/Q133/ChainCheck
dotnet build -c Release tools/Q133/DefaultBytes
dotnet run -c Release --project tools/Q123/WhiffCheck -- "$Q123_PRODUCTS" "$Q123_HOST"
dotnet run -c Release --project tools/Q124/BirthCheck -- "$CLONE_BIRTH" "$Q69_PRODUCT" /tmp "$RUGAL_MOTION" "$TERRY_BIRTH" --core-only
PYTHONPATH=tools/MugenImporter Q8_IKEMEN="$ENGINE" python -B -m unittest discover -s tools/Q8
```
