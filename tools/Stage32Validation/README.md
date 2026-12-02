# Stage 32 dependency evidence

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
