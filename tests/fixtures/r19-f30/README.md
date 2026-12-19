# F30: original source-declared winner selection

Run from the repository root to create a fresh isolated archive and call the unified importer:

    python tools/R19F/winner_outro_acceptance.py --branch-selector --out /path/to/new/isolated/output

This example extends the [F26 settled-winner source contract](../r19-f26/README.md) and uses the [F29 RoundEnd object lifetime](../r19-f29/README.md). The separate `NewKOF.WinnerSelector.v1` and following `NewKOF.WinnerSelector.Row.v1` sections are explicit NewKOF source declarations. The selector binds to the same authored CNS member as `NewKOF.WinnerOutro.v1`; the converter does not infer a winner state from a state number, a native `Win` controller, a CMD route, or an import policy. The artifact does not prove native MUGEN winner/Random parity.

The declaration provides recognized finish kinds (Knockout and/or TimeOver), the first readable input tick, the decision tick, and a literal initial branch. It has 1–16 ordered condition rows. Each row uses a physical A/B/C/D button and `Hold` or `Edge`. A row can also supply both literal random fields, expressing a conditional NewKOF draw of 0–999 followed by the declared congruence test. Command is evaluated first (a match needs no draw). Seeing any declared button held suppresses idle random predicates; otherwise the eligible row evaluates its own draw when reached. The parser does not draw, fold, reorder, deduplicate, or change those conditions into a single selection roll.

Each winner Helper explicitly names `winnerBranch`; all branches (including the initial one) must be linked to actual births, strictly after the decision tick and before the existing end of the window. No unrecognized branch, unbounded or dynamic parameter, fallback from an unmatched label, or normal battle entry is installed. The fixture chooses three distinct original animated objects at different parent-relative coordinates. The two existing LanternPilot attacks remain actual neutral CMD actions; the winner-only logic is never reachable from them.

A generated plan is not a runtime pass. The match must actually settle a real win/time-over and sample the winning seat's input on its own phase clock. True inherited source timing, real native MUGEN victory paths, copyrighted Terry data, and Windows rendering are separate concerns.
