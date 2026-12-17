# R18-C candidate: default Power Charge

The private R18 Terry archive is pinned (SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`). No source assets or proprietary generated files are distributed in this patch. Use the existing R18-B player data and original atlases, place the authorized archive at `local-mugen/terry.zip`, then run:

    python tools/R18C/build_charges.py --report build/r18c-source.json
    python tools/R18C/build_charges.py --write --report build/r18c-applied.json
    python -m unittest discover -s tools/R18C -p "test_*.py"
    dotnet test tests/BattleCore.Tests --filter "FullyQualifiedName~R18CChargeTests|FullyQualifiedName~MoveListPageTests"

**Default only**: original CMD 137/142, 961/975; weak/strong 41236 B/D, 20-tick command recognition (distinct from five-tick player move buffer). Both are ground specials. AIR 1500/1510 gives 11/4/19 and 16/4/24. The single E6 Clsn1 is (27,-76) to (59,-28). E2 adds 8 and forward velocity 7.5/10; each next active tick multiplies by 0.9 until reset at E7. Movement is converted once per source tick to deterministic Q16.16. Weak and strong share source damage 9 (counter 13, chip 1), use the existing player damage formula, and lift eligible ground/air targets with horizontal/vertical speed 2/12 and gravity 0.55. MAX adds 0.5 to source launch and guard push magnitudes. Air guard and falling/lying hits are excluded (guard M, hit MA). On E6 after its first tick and before E7, both strengths can cancel without hit confirmation into either Rising Tackle by the corresponding input. Source: Terry-S.cns 3510–3697, Terry.cmd 1089–90 / 1105–06. Own action, voice and movement sound are bound from Terry.air and Terry.snd; shared hit presentation remains the existing engine's (original-versus-target impact visuals/audio not play-captured).

**Remaining unresolved, do not enable via this patch:** mode 2 has its own Power Charge 1550/1560 with different motion, manual follow-ups and forced target states 5620/5621/5622. Source state 5622 is a decelerating ground slide: no wall rebound. Independent formula target in Terry.cmd 1048–1073 gives Power Dunk 1400/1410 (default) or 1450/1460 (mode 2), not an AI-only move. Fire Kick, Double Kong and Dunk Geyser are not new two-mode player slots merely because their states are present. Final Godot/Vulkan, original runtime traces, and public release are separate acceptance steps.

Linux Godot 4.7.2 .NET headless, fixed 60: 12/12 two-strength, two-seat, hit/guard/whiff client tests passed. This is not the original engine or a Windows/Vulkan pass.
