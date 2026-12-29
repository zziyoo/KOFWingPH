# F26: original settled-winner source contract

This is the source of an opt-in **NewKOF event**, not a claim about native MUGEN victory dispatch. The v2 unified importer discovers `[NewKOF.WinnerOutro.v1]` in a DEF-referenced CNS member. Its sole field names a literal state. A state number, name, a neutral CMD route, or an external domain value does not substitute for this declaration. The state does not become a move or play a root animation. It borrows the settled winner's real pose for births. Only the match owns phase entry.

The anchor is explicitly S/I/N. It may only contain normal noninteractive Helper births at literal local times followed by one final ChangeState at a literal local time to an unshadowed native Standing handoff (ctrl=1). That handoff defines the exclusive end (1–120 ticks), not a reset of the player's combat state. Each birth uses literal Parent-basis coordinates and zero ordinary/super pause budgets. The finite-window target must be a separate S/I/N animation, no input/physics/hitboxes, one literal DestroySelf and no battle route, selector or shared combat identity. The importer validates the source lifetime fits inside the phase and all nonblank sprite keys resolve. Unsupported shapes fail closed. There is no general selector for MUGEN Win, AnimElem-based root choreography, draw/time-over or external palette selection in this adapter.

To generate, from the repo root:

    python tools/R19F/winner_outro_acceptance.py --out /path/to/new/isolated/output

The original F23 LanternPilot DEF, attacks, AIR/SFF artwork and conversion policy are reused, not duplicated. Its DEF adds the original winner.cns; the original winner.air joins the existing AIR. The tool passes that archive to the ordinary unified importer with resource loading; it does not write a sidecar directly or inject the phase. The generated binding includes the source object clip. Both ordinary attacks remain playable; state 731 is an event anchor, **not a third move**. A successful import with resources is not a core/Windows run.
