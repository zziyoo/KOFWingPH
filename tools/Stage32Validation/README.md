# Stage 32 dependency evidence

## 2026-12-05 final state: Stage 32 PASS

The strong Tackle is implemented in `terry98-stage32-tackle-r2`; 13 strong Vulkan scenes (7 base + weak/wave/normal/300/310 competition + side-switch), the weak 1200 suite (8 scenes), the 542-pair frozen replay, realtime 30/60, same-seed, 13C, the pixel fixture and the KO graphics fixture all pass on the final build. See [STAGE32_ACCEPTANCE.md](../../docs/STAGE32_ACCEPTANCE.md) and `strong-vulkan-evidence.json`.

```powershell
py -3.11 tools/Stage32Validation/build_strong_tackle.py --output data/imported-characters/terry98-stage32-tackle-r2
py -I tools/Stage32Validation/strong_tackle_duel.py --godot $godot `
  --profile-dir data/imported-characters/terry98-stage32-tackle-r2 --fixed-resolution 320x180 --compare-plain `
  --reference local-mugen/stage32-native-competition-final3/results `
  --reference local-mugen/stage32-native-competition-final/results `
  --reference local-mugen/stage32-native-pilot-r1/results `
  --reference local-mugen/stage32-native-strong-guard-r1/results `
  --reference local-mugen/stage32-native-latch-contact-r1/results `
  --output local-mugen/stage32-vulkan-strong-r13 `
  --scene 1210-whiff --scene 1210-hit --scene 1210-guard --scene 1210-crouch-guard `
  --scene 1210-latched-late-contact --scene 1210-reversal-310 --scene 1210-air-held-back `
  --scene 1210-competition-1200 --scene 1210-competition-wave `
  --scene 1210-competition-1200-normal --scene 1210-competition-300 `
  --scene 1210-competition-1200-310 --scene 1210-side-switch
$env:NEWKOF_TERRY_AUDIT = (Get-Location).Path
py -3.11 -m unittest discover -s tools/Stage32Validation -t tools/Stage32Validation -p 'test_strong_tackle_audit.py'
```

r2 adds `originalPush.height=60`, `movement.velocityBeforeGravity=true` and ground-guard `blockstunFrames=18`; old configs keep D69/D73/D94/D96. Helper var(15) evidence uses the independent engine copy `local-mugen/stage32-native-engine` (`f461cff3…`); the original pinned engine `cc101cd8…` is untouched. `Cases.json` contains the helper-clock schedules, late-310 controls, mirror schedules, same-frame light+heavy, competition/wave/normal/300/310 and side-switch probes. Probe traces live under `local-mugen/stage32-native-helper-probe-r1`, `-reversal-miss-probe-r1`, `-mirror-r1`, `-competition-r1`, `-competition-final` and `-competition-final3`.

The audit requires pinned original assets and covers 13 checks (source identity, retained late contact, Helper write/decay/held/expiry/hitpause, weak/strong independence, late-310 failure, light+heavy competition, and the absence of Helper/Projectile controllers in State 1210). It does not replace the frozen replay, 13C, realtime, pixel or Vulkan gates; those were run separately on the final build.

## Historical 2026-12-02 dependency notes

This directory records dependency research, not a completed strong Tackle importer or acceptance validator. Actual original state numbers are 1210/1215, confirmed by the user. No character preset is emitted.

Run at the repository root in PowerShell 7. `Cases.json` contains all 13 exploratory physical schedules, including negative controls. Original data remains ignored under local-mugen.

```powershell
$names = [string[]](Get-Content tools/Stage32Validation/Cases.json -Raw | ConvertFrom-Json -AsHashtable).Keys
& tools/Stage14Reference/Run-Reference.ps1 -CaptureProfile Stage31 `
  -PreparedEngineDirectory local-mugen/stage31-native-audit/engine `
  -PhysicalCasesPath tools/Stage32Validation/Cases.json `
  -RunDirectory local-mugen/stage32-native-repro -LastFrame 155 -Cases $names
py -3.11 tools/Stage32Validation/strong_tackle_audit.py `
  --reference local-mugen/stage32-native-repro/results `
  --output local-mugen/stage32-dependency-repro.json
```

The Stage31 capture profile deliberately reuses the pinned existing read-only engine; it is provenance, not a claim that these are weak Tackle cases. That binary does not expose dedicated strong-command root/helper fields or strong HitDef event hooks. General before-command/after-collision/end snapshots do expose state, AIR boxes, raw HitDef, variance, divisor and HP, sufficient for the demonstrated late-contact dependency. Dedicated strong input and reversal instrumentation is still needed before 32A acceptance.

Existing batches are `stage32-native-{pilot,late,latch,latch-high,latch-contact}-r1/results`. Pass all five as separate `--reference` arguments to reproduce `local-mugen/stage32-dependency-audit-r3.json`. Each replay uses a new output directory; neither source nor existing evidence may be overwritten. The audit checks pinned EXE/config/source/ZIP, fixture physical inputs against every before-command row, seed, trace digest, completion and continuous F0–155 end snapshots. It does not run NewKOF or judge Vulkan, cancels, FPS or historical compatibility.

```powershell
$env:NEWKOF_TERRY_AUDIT = (Get-Location).Path
py -3.11 -m unittest discover -s tools/Stage32Validation -p test_strong_tackle_audit.py
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter FullyQualifiedName~Stage32DependencyTests
```

The decisive schedule is `default-standing-heavy-kick-1210-latched-late-contact`: F33 first contact, F34 HP−77, original raw HitDef=96 despite current variance=1. The C# test diagnoses 69 from current operands versus 77 from retained operands; it is not a strong-move acceptance test. See [reference and dependency analysis](../../docs/STAGE32_REFERENCE.md) and [unpassed gates](../../docs/STAGE32_ACCEPTANCE.md).

## 2026-12-02 continuation WIP

`continuation-p0-evidence.json` is the fresh index; the previous `evidence-index.json` remains historical. The runtime now supports optional `retainedHitDef` and independent `contactResetTicks`. Run the focused suite with `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter "FullyQualifiedName~PersistentHitDefTests|FullyQualifiedName~OptionalRetainedHitDef"`; the real settlement regression locks 77 while the legacy opt-out yields69. Fresh final C# total1639 includes the separate native flight-boundary diagnosis.

Current blocker: signed native whiff F56 has State1210/time52/Y0/StateTypeA, then F57 enters1215. Existing MoveAirMotion and FighterState reject this boundary. `Stage32DependencyTests.NativeStrongFlightGroundTouchRemainsAnExplicitDependency` proves the rejection, not a fix. No strong preset or full Stage32 acceptance is emitted. See the latest sections of STAGE32_REFERENCE/ACCEPTANCE for exact provenance and commands. New Stage31 Vulkan direct regressions live in `local-mugen/stage32-p0-stage31-direct-20261202` (both sprite/plain variants); these are not the full final frozen/history/realtime gates.
