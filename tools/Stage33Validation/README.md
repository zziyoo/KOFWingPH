# Stage 33 Mode 2 Power Wave validation

Implements and verifies Terry Mode 2 States 1050/1070 and the standard Projectile created by Helper 1070.

```powershell
py -3.11 tools/Stage33Validation/build_mode2_wave.py --output data/imported-characters/terry98-stage33-wave-r1
$env:NEWKOF_TERRY_AUDIT = (Get-Location).Path
py -3.11 tools/Stage33Validation/audit_mode2_wave.py
```

The default profile is copied byte-for-byte from `terry98-stage32-tackle-r2`; only `mode2.*` changes. The visual alias `data/imported-characters/terry98-stage33-mode2` is a copy of the Stage 32 mode 2 assets with the Stage 33 binding.

## Real Vulkan

```powershell
$godot = 'C:/Users/32360/Desktop/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe'
py -3.11 tools/Stage33Validation/mode2_wave_duel.py --godot $godot `
  --profile-dir data/imported-characters/terry98-stage33-wave-r1 `
  --reference local-mugen/stage33-native-probe-r1 `
  --output local-mugen/stage33-vulkan-final --fixed-resolution 320x180 --compare-plain `
  --scene hit-100 --scene guard-100 --scene crouch-guard-100 --scene hit-150 --scene hit-160 `
  --scene jump-120 --scene interrupt36k
py -3.11 tools/Stage33Validation/mode2_wave_duel.py ... --output local-mugen/stage33-vulkan-cancel --scene cancel205
py -3.11 tools/Stage33Validation/mode2_wave_duel.py ... --output local-mugen/stage33-realtime60-final --fps 60 --realtime-render 300 --scene hit-100
py -3.11 tools/Stage33Validation/mode2_wave_duel.py ... --output local-mugen/stage33-realtime30-final --fps 30 --realtime-render 300 --scene hit-100
```

The driver reuses Stage 19 `run_case`, sprite/plain authority, FramePostDraw captures and Stage 31 options. It replaces only the 1050/1070 entity, contact and render predicates.

Native probes live in `local-mugen/stage33-native-probe-r1` and were produced with the pinned Stage 31 engine (`cc101cd8…`) and palette 7 Grant intro. `tools/Stage33Validation/evidence.json` records the candidate DLL/profile hashes, probe trace hashes, Vulkan row counts and realtime samples.

## Core extensions (opt-in)

- `MoveDefinition.requiresNoActiveProjectiles` (CMD `!NumProj`).
- `ProjectileDefinition.edgeBound` (native stage/camera bound + 40).
- `ProjectileTimeline.contactOnSpawnFrame` (State 1070 hits on its creation tick).
- `ProjectileTimeline.removeAfterFirstContact` (`projremovetime=1`).
- `ProjectileTimeline.projectileClash` (standard Projectile priority clash; State 1020 Helper keeps it off).
- `MatchSession`/`BattleScene` optional `--stage-bounds` for evidence scenes only.

No snapshot fields were added; CoreVersion stays 18.
