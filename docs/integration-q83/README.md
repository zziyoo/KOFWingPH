# Q83 — authored ordinary opening to live Rugal continuation

Base: Q82 `9052faa08e71e86b43a878a786bd57b89bdffc0c`. No formal character is enabled.

The explicit hidden Q83 factory re-executes the digest-bound Q82 opening from the original initial bank and RNG through 5900 → 190 → 191 → 0. It does not accept an arbitrary supplied transition cursor. At absolute frame 134 it transfers the actual neutral State 0 time/AIR (8/8), PrevStateNo 191, initial and current RNG, draw count 402, both surviving command helper IDs and ages, their non-reused next identity (4), integer/float banks and HUD receipts. GameTime origin 0 or 50 remains unchanged; var(30) contains the actual Ctrl stamp origin+133. The contact host starts at a 200-unit gap, matching the Q82 geometry, then uses physical direction input to walk into range, and two physical x presses to perform and settle two source-owned 200 attacks. No life/power, root bank or helper restart is inserted. BattleCheckpoint distinguishes Q83 from obsolete post-opening-only Q81; the exact first transfer is recomputed and checked by Step.

Focused test: 16 combinations (both seats, seeds 1/191702, palettes 3/11, phase1 waits 29/34), 2,144 independently replayed opening steps, 1,840 real host Steps plus independent serialized restore continuations, 32 contacts / 32 payments, 800 walk ticks, 48 initial handoff tamper rejections. The test compares the entire global transfer against the independent source opening, actual absolute frame and GameTime, stable handoff stamp, retained helper ID generation, cumulative health and both power meters, exact receipt and full checkpoint bytes. It asserts both original attack returns per session.

Run from repo with local authorized private products:
```sh
dotnet run -c Release --project tools/Q83/HandoffCheck -- opening.json global.json slice.json identity.json motion.json horizontal.json normal.json contact.json peer-idle.json
```

Limits: Q82's bounded opening scheduler still executes separately inside the factory, not as visible BattleSimulation steps from 5900. RoundState phase inputs and the matched fwd observations at Ctrl are supplied fixture observations; not raw screenpack input. The quiet peer is initialized as a standing source anchor, not an independently executed opening. No new native engine trace has been collected in Q83. Special intro 192, actual live round transitions, further second-seat moves, KO, wall interactions, audio/graphics, and unsupported paths remain outside this candidate. This is not whole-character import (0/5). Only source and sanitized report are committed.

Legacy reruns: Q82 2,144 source steps/restores, 16 starts/returns, 16 switch births/retirements, 16 AI vetoes, 49 rejects; Q81 24 sessions, 2,400 host steps/restores, 48 contacts/payments/returns, 272 walking ticks, 96 rejects. Build succeeded (existing CS8602 warning). Full Core and Godot rendering were not rerun.
