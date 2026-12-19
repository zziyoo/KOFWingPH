# F32: original winner root terminal AIR sample

    python tools/R19F/winner_outro_acceptance.py --terminal-root --out /path/to/new/output

This original variant reuses the existing F31 DEF-authoritative CMD source, three winner root states, and explicit winner anchor exit (Time=12). Only its authored winner AIR changes. In two root tracks, a positive two-tick prefix precedes a literal final -1 element. The third track remains finite and unchanged. The actual decoded AIR manifest retains -1, and a strict positive prefix with one terminal sentinel emits an explicit terminal mode; an ordinary finite track does not. The root sidecar's totalFrames is the minimum addressable extent including the **first** sample of the terminal pose, not an expiry, invented hold duration, or loop count.

The branch decision is at tick 2, the root begins at tick 3, and the terminal element is first visible at tick 5. Its actual source AnimElem = 2 creates exactly one prop at that onset. If the preceding AIR duration changes, the birth changes with it. The independent authored Time condition, not AIR expiry, ends the winner phase. The importer rejects a final element that cannot show before that exit, a blank or unresolvable terminal sprite, explicit LoopStart, a zero duration, a negative other than -1, no positive prefix, or any nonterminal indefinite element.

The explicit NewKOF lifecycle envelope remains mandatory. This does not infer native WinTime, AnimTime, conditional Helper variables, arbitrary referee exits, or a real Terry victory state. No native source outside the bounded original fixture is substituted or converted by this sample.
