# R19-E0 跑实机前的反制、取消与换边补验

Input fixture: `tools/R19E/fixtures/owned-supplemental.json`. Both BattleCore and
the Windows runner replay the same down/up edges on both seats from ordinary
neutral positions. No test preloads used contact groups, facing, hit flags or
projectile state. The Windows script regenerates the owned four-action fighter
first, verifies the original goldens, and adds the explicit native reversal and
cancel declarations **only to its temporary rehearsal config**. It never claims
that those declarations were converted from CNS or that E3 is implemented.

| Scenario | Acceptance |
|---|---|
| Active reversal | Both moves begin together; jab at elapsed 2 is reversed, victim/source receive 4/3 independent hitstop, no HP changes. |
| Reversal window already closed | Counter starts 2 frames before jab; valid jab still deals 29 and no reversal is recorded. |
| Hit-confirm cancel | Clipped jab does 29, then actual recovery tick 5–6 starts state 88 at tick 0 directly, with no neutral gap and no inherited hit confirmation. |
| Whiff must not cancel | Jab at wide distance reaches full tick 8. A buffered input may legally begin state 88 after full recovery; starting it earlier would be a failure. |
| Switch sides | A game-input jump crosses the other character, then a real held direction toward the new side sustains the movement state past its early exit gate and release ends it. |

The fresh/already-consumed group and epoch distinction remains verified by
`R19E0StabilityTests` in BattleCore only; these Windows inputs do not inject an
already-consumed history to turn the core test into an apparent runtime reproduction.

```powershell
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release --filter FullyQualifiedName~R19SupplementalReplayTests
python tools/R19E/windows_supplemental_acceptance.py --godot "<Godot Mono console executable>" --output "build/r19e0-supplemental-replay"
```

Use the same authorized locally imported test atlas and existing Debug source
build as `windows_whole_acceptance.py`. The output directory must not exist.
The runner writes one JSON report and actual game log per scenario/seat; no
candidate install or asset copy. The atlas lacks the authored synthetic sprite
`200,2`; the approved preview projection reuses existing `200,1` pixels only.
(The authored group/image, duration, offsets, collision boxes and animation
ID stay unchanged.) `provenance.json` records the complete mapping. This
verifies behavior, not original-art parity. Use `--case` to repeat only a named scenario.
Cloud BattleCore: 10/10. Windows Forward+/Vulkan requires separate evidence.
