# Q75 — source-owned Rugal horizontal BattleSimulation entry

Based on Q73 5cd3f701. This is a hidden, already-controlled first-round human entry at an explicit GameTime origin, with one actual Rugal root and a fixed quiet peer anchor (Rugal or Krizalid identity and source life). It is not native opening, two autonomous actors, or a completed role. No public roster or main changes.

Raw horizontal input is mapped from the pinned actual CMD: holdfwd/holdback, forward/back edge; unsupported double tap is refused. Every command row is classified, including button-dependent QFF and AI-only sequences. The ordered 472 negative controllers execute against the actual prepared state/time, exact fractional relative position and source peer facts. State 0/20 then uses Q65's actual authored body, including the current-tick global var30 which suppresses stale immunity. The Q68 selected child pass follows; its creator eligibility is independently cross-checked against the negative-list result (actual identity commit is deferred until after the positive body, which has no helper lookup). The child is never executed twice. The stationary peer is an explicitly limited anchor, not an imported second root. No wall, contact, attack, jump, double tap, KO, intro or draw/audio playback is linked.

A dedicated opt-in BattleSimulation factory and Q75/C/ActualRugalOwned checkpoint discriminator prevent ordinary or unrelated hosts from consuming this state. Fighter projection carries exact position and root time; authoritative velocity, AIR state, command history, bank, RNG, and helper identities live in the source checkpoint. Only the source position is projected to legacy fixed coordinates; legacy ground velocity stays zero. The host validates ownership, peer input, world margin, projection and clock before stepping. No synthetic event is emitted for visual/audio requests.

## Checks

* 16 combinations of seat, seed, peer identity and palette. 1,616 session steps/restores, 1,616 actual BattleSimulation checkpoint round-trips, byte-identical resumed states and diagnostic receipts. 762,752 controller visits, 912 nonzero position movements, 16 helper births, 96 rejections. Independent position, friction, animation/time, actual fractional gap, bank latch and Park-Miller RNG checks.
* Q73: 640 steps, 302,080 visits, 1,920 RNG, 32 births, 640 diagnostics, 128 rejects.
* Q65: 5,520 steps/restores, 92 requests, 18 rejects.
* Q66: 20 sessions, 4,192 steps/restores, 1,628,224 visits, 46,168 effects, 24 births, 72 rejects.
* Three identical horizontal source products: SHA256 b576d1f94d669ddc90af5cff61588c4dd3a4ffa45827cc6bbb84f89968395337. Q65 source motion digest 931eb626e759487fea3afb00f3d747e090c682181af054dbf91627379aad3e34. Existing compiler warning CS8602 retained.

Reproduce from private authorized archives and pinned engine:
```sh
export PYTHONPATH=tools/MugenImporter:tools/Q8
python3 tools/Q67/dynamic_helper_ids.py --archives "$ARCHIVES" --engine "$ENGINE" --out ids.json
python3 tools/Q68/command_slice.py --archives "$ARCHIVES" --engine "$ENGINE" --out slice.json
python3 tools/Q71/global_prefix.py --archives "$ARCHIVES" --engine "$ENGINE" --globals --out global.json
python3 tools/Q64/owned_motion.py --archives "$ARCHIVES" --engine "$ENGINE" --out motion
python3 tools/Q75/horizontal.py --archives "$ARCHIVES" --out horizontal.json
dotnet run -c Release --project tools/Q75/OwnedRugalCheck -- global.json slice.json ids.json motion/Rugal2002.json horizontal.json
```
The repository's earlier Terry canonical/legacy ordering issue can be avoided by generating only Rugal with Q64 compile_owned and q65_bytes. No private product or binary committed. Native engine, Godot, full Core and O2 historical suite not run. Five-package entire-role closure remains 0/5. Next: actual 5900 initialization and native CMD attack transitions, real contact/guard bodies, then shared two-root scheduling.
