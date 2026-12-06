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

Both-seat probes use `native_dual_probe.py` against `local-mugen/stage33-dual-engine`
(exe `e90a5f60…`), an independent copy of the pinned source with one read-only
extension: `RESEARCH_MODE_ALL_SEATS=1` records `pn/palNo/var10/grantBuffer` for
both seats. The exact diff is `forensic_engine_all_seats.patch`; combat rules are
unchanged. Launch with `-p1.pal 7 -p2.pal 7`; both seats receive the real Grant
intro and reach `var10=2`. New traces are under `local-mugen/stage33-native-dual-r1`.

GPU pixels use the documented fixture command:

```powershell
$godot --path . --rendering-method forward_plus --rendering-driver vulkan `
  res://tests/fixtures/mugen/SpriteSmoke.tscn -- --gpu-pixels
```

Realtime 60 FPS follows the Stage 31 contract (last sample before capture and
last sample after capture >= requested FPS - 5). `--realtime-warmup-frames`
isolates startup shader compilation; the accepted final-build run is
`stage33-realtime60-r17` (`[60,48,60]`, contract samples 60/60) and 30 FPS is
`stage33-realtime30-r14` (`[25,31,30]`). Earlier r14-r16 logs remain in place
as environment-dip evidence.

## Core extensions (opt-in)

- `MoveDefinition.requiresNoActiveProjectiles` (CMD `!NumProj`).
- `ProjectileDefinition.edgeBound` (native stage/camera bound + 40).
- `ProjectileTimeline.contactOnSpawnFrame` (State 1070 hits on its creation tick).
- `ProjectileTimeline.removeAfterFirstContact` (`projremovetime=1`).
- `ProjectileTimeline.projectileClash` (standard Projectile priority clash; State 1020 Helper keeps it off).
- `ProjectileTimeline.latchesDynamicDamageAtSpawn` (State 1070 evaluates its damage expression once at spawn; State 1020 Helper keeps hit-tick evaluation).
- `MatchSession`/`BattleScene` optional `--stage-bounds` for evidence scenes only.

The dual scenes use the native post-clamp start (the probe's first fight tick clamps ±150 to the KFM screen edge ±145); guard scenes widen the static stage bound to the reference root range instead of clamping at ±160. `ProjectileState` gained spawn-latched payload/counter fields; there is no persisted serialization change, so CoreVersion stays 18.
