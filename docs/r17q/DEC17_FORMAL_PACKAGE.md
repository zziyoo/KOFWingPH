# December 17 NewKOF package validation

This record covers the follow-up to the earlier R17-Q candidate documented in
[R17-Q acceptance](../R17Q_ACCEPTANCE.md). It does not change the earlier R17
performance-gate result.

- Keep the lens fixed and apply Wing-style stage visibility bounds. Render
  compatible running/backdash horizontal motion and the camera on the same timeline.
- On resume, use the direction currently held without generating a synthetic
  double tap or replaying the menu confirm button.
- The move list reports the defender's configured hit/block stun, not the attacker's
  recovery or frame advantage. Launches can read as lasting until landing.
- Limit descent only during the authored air-recovery roll; use normal descent after
  its last frame. In training with knockout prevention, preserve air recovery for
  a hit clamped to 1 HP. Normal match KO rules are unchanged.

Release BattleCore tests: 3,742 passed. The exact Windows Vulkan package replayed
31 airborne normal hits; all 31 entered air recovery, including five at 1 HP.
The preceding package failed the same last five contacts. The pause and camera
regression runs exercised the earlier integrated package, before the narrow
training-only KO correction.

Target: `build/windows`. Local primary executable fingerprints:

| File | SHA-256 |
| --- | --- |
| NewKOF.exe | `3536f30bd2c88886202bbc2d5b487d808d97b9f3d2c05434f357709c18ec234b` |
| NewKOF.pck | `cd5ab1f08bfd28902f0e0799c7cdd760f6110513158eb839fa31c703bccf307f` |
| NewKOF.dll | `be3b9e4c7a774993a05fc5388aab1bb17994d6c6babe38d5fe1f4e5f879d67b5` |
| NewKOF.BattleCore.dll | `0e9e5fd40bcfe684a2ac900ead634e9d20c0b696aec4e9ce239678746b991150` |
