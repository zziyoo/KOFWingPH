# F29: original winner object owned by the round

Run from the repository root:

    python tools/R19F/winner_outro_acceptance.py --round-end --out /path/to/new/isolated/output

This is an explicit extension of the [F26 settled-winner source contract](../r19-f26/README.md). The source declaration `lifetime=RoundEnd` opts all children of that single winner track in to `WinnerUntilRoundEnd`. The state's time-10 handoff ends its window for new births; visibility/cleanup belong to the authoritative round lifecycle. The body has no `DestroySelf` or other controller. It plays its authored AIR timeline (two ticks, then one tick) and holds the actual last pose until that lifecycle cleans it up. The importer does not extend AIR frame times, add a loop, make a timer, or infer death from the end of AIR. Unmarked F26 continues to require literal `DestroySelf` inside the window.

The first supported F29 corpus is one inert standalone visible S/I/N state per child, normal parent-basis birth, zero pause budgets, a finite nonlooping AIR timeline with a real terminal sprite, and no input, explicit palette/naming override, nested/cross-state execution, or battle selector/creator. No unmarked native MUGEN semantics, Terry state, external palette, or pose choreography is inferred from this original test archive.

The test tool reuses the original F23 LanternPilot attacks, graphics, and DEF archive builder. This fixture supplies real source controls and assets to the ordinary unified importer. It does not patch the output, substitute a native winner ID, or exercise the runtime via a direct event injection.
