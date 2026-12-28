# Q139 — original ADV/EX HUD bodies and bounded root allocation order

Exact parent Q136 `b5cd8ffcd670f82cd38a836a794d1681fca6c29b`.
All Q136 files, including opening_tail.py, are unchanged. The privately
authorized original Terry archive provides 7500 (31 controllers) and
7510 (12 controllers). The private source product binds each body
and header, actual creator -2 sites 19/20, exact source hashes, and
the source AIR durations of referenced effects. No source archive,
private AST product, raw media or binary is committed.

## Mode controller behavior

- Source entry is selected by the root's var9 and the actual negative
  creator gates: roundstate >=1, menu count zero, appropriate mode not
  present, and the EX-specific var40 guard.
- **Important correction:** although the actual CNS creator rows contain
  `persistent = 0`, the pinned native CNS compiler applies that field
  only for nonnegative statedefs. The negative creator can retry
  after capacity failure or an absent helper. It is not a spent one-shot.
  The unchanged Q134 tail already emits the right retry/duplicate gates.
- ADV uses Root,Power and plain Power; the pinned native powerOwner and
  getPower confirm the same owner's power for the single-player scope.
  All three thousand-unit boundaries and the subbar fractional scales
  execute from the source expressions, including remove and re-create.
  EX uses Root,fvar(9). At >=1000 the source does **not** modify the
  meter scale, so it retains its prior value (fresh meter starts at zero).
- Both sides' source animation, coordinates, facing/parameters, stable
  effect IDs and source scale requests are retained. Allocation successes
  and denials are explicit logical observations. Newly emitted effect
  requests keep their original birth scale even if a later site modifies
  it on the same source pass. No draw or sprite creation is simulated.
- Root var37 hides the owner effects; source EX var40 removes all and
  DestroySelf is only allowed at source time >1. Same ID on another
  caller is not removed. All owner tokens, source creation sites, ID,
  animation and finite/valid scale are checked at restore.
- First actual root-tail-linked mode body observes var37=1 (hidden).
  The visible-HUD/power/gauge/special-flag sequences are expressly
  isolated source observations and do not claim a proven native fight.

## Capacity and lifecycle composition

New RootSlots starts from the already source-executed Q131 opening
ledger (actual Config setup, both menus destroyed via original trigger
at time 7, referenced command helper and selection). It binds Q134
tail and Q135 detector products to the same archive, prefix and actor
authority. Helper-count facts are derived owner-locally from slots.
Within each root pass the actual source requests are ordered
Reserve 9900, selected ADV/EX, then detector 30000. Allocation uses
the first physically free index, otherwise append within the supplied
limit. The newly allocated detector has a zero CNS bank until the
separate actual source body executes; an absent detector result never
fabricates same-pass -1. Human detection is read on a later root pass,
then the original detector body requests retirement. Marked helpers
are excluded from NumHelper but do **not** free a slot until the
explicit subsequent prune observation; reused indices get new tokens.
The detected root stops recreating 30000. Opposite owner's slots are
unchanged. Stale root source clocks, cross-owner/foreign tokens,
missing detector dispatch, unsupported AI and illegal checkpoint
lifecycles fail closed.

The capacity 3–6 values and physical-prune edges are **logical test
observations**, not a claim to have run the native actor list. Q136
actual first Reserve body runs after successful birth in these
cases, preserves earlier factors and returns parent flags into the
next tail pass. The actual allocated mode token is used for its
first hidden body, and the actual detector body is run between
observed root passes. Root clocks, other root variables and seed
supply remain explicit observations; the complete -3/-2/positive
native schedule and actual shared RNG are not yet implemented.

## Executed gates

- 48 isolated source mode bodies, 1,032 controller visits, 44
  serialized checkpoint replays, 52 logical effect births, four
  explicit denials, 42 removals, 34 scale writes, two retirements.
  Additional same-ID dual-owner removal, EX fresh-full scale=0,
  time0/1 vs time2 retirement and tamper/foreign-clock controls pass.
  Three independent hash seeds produce identical private product
  `1ed909ac1b48ca9d8421c56fdefc8e8bfd4038554b3241754a70492b7d2544a1`.
- Eight owner capacity paths, 28 root passes / 11,508 source visits,
  28 checkpoint comparisons, eight actual first Reserve bodies and
  34 refusals. Both actual selected modes, failed/retried creation,
  mark-before-release vs physical slot reuse, later detector
  -1 readback/retirement and no recreation are covered.
- Pinned isolated Go extracts: eight dual-seat capacity/physical release
  cases across four limits; exact CNS persistence case, native
  powerOwner/getPower, numHelper, first-slot allocation prefix,
  Explod matchId/getMultipleExplods/numExplod/removeExplod/explodPrune.
  The minimal Char/System shell substitutes only unrelated runtime
  setup. Actual CharList.update and DestroySelf marking/release
  anchors were checked. Not a native match or native restore.
- Q136 detector 16 cycles / 23,016 root visits and nine Reserve
  first bodies / 531 visits / eight refusals re-pass; prior Reserve
  product byte-identical. Q8 Python 82 re-pass.
- No C# code changed; Q136 C# gates are not claimed re-run. No full Core,
  Godot, or complete native match run. Five-package final links
  remain 0/5; main, roster and visibility unchanged.

```sh
python tools/Q139/check.py "$PRIVATE_TERRY" "$ENGINE" "$TAIL" /tmp/q139-modes.json
python tools/Q139/slots_check.py "$TAIL" "$COMMAND" "$ACTOR" "$PREFIX" "$MENU" /tmp/q139-modes.json "$RESERVE"
python tools/Q139/native_mode.py "$ENGINE" "$GO"
python tools/Q136/check.py "$TAIL" "$COMMAND"
python tools/Q136/reserve_check.py "$PRIVATE_TERRY" "$ENGINE" "$ACTOR" /tmp/reserve.json "$TAIL"
PYTHONPATH=tools/MugenImporter Q8_IKEMEN="$ENGINE" python -B -m unittest discover -s tools/Q8
```

Next boundary: exact -3/early -2 execution with individual helper and
missing marker observations instead of Q128's all-or-none birth scope;
compose negative and positive 5900→190→191/192/193 through actual
root/helper scheduling without inventing same-tick effects or shared RNG.
