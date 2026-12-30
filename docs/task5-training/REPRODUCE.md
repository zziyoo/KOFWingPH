# 复现任务 5

Windows PowerShell，使用 Godot 4.7.2 Mono 控制台程序和对应 Windows 导出模板、.NET 8 目标框架、Python 3.11 和 Pillow。以下在候选项目根目录运行，`$gd` 为控制台程序的完整路径，`$base` 为从 `2899adfc` 独立构建的项目根目录。两份项目需要相同的本地图集、manifest、音频和四名 R17 预览资源。另见[项目资产说明](../../data/characters/README.md)。历史训练筛选会用到本地生成的特瑞数据和 [Q 集成说明](../integration-q/README.md)中的 LanternPilot 测试夹具。

本次目录为 `D:\KOF-T5\src`、`D:\KOF-T5\reference`、`D:\KOF-T5\export-final`。原始运行目录 `D:\KOF-T5\raw` 和清单 `D:\KOF-T5\raw-sha256.csv` 保留了中间失败、重复运行、TRX、截图和测试配置。分支中 [manifest.csv](manifest.csv) 按文件对应原始路径和 SHA-256。只有测试用存档写入这些隔离目录。复测时使用新目录，确保测试脚本不复用旧结果。

## 构建及同版状态比较

```powershell
$out = Join-Path $env:TEMP ("kof-task5-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path "$out/export" | Out-Null
$exe = "$out/export/NewKOF.exe"
$ui = "tools/GodotUiAcceptance"
dotnet build NewKOF.csproj
& $gd --headless --path . --import
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter "FullyQualifiedName~Training|FullyQualifiedName~MoveList|FullyQualifiedName~R17CharacterIntegration|FullyQualifiedName~MainCancel|FullyQualifiedName~FrameData"
dotnet test tests/PaletteData.Tests/PaletteData.Tests.csproj
& $gd --headless --path . --export-release "Windows Desktop" $exe

python -X utf8 "$base/$ui/frame_step.py" --godot $gd --out "$out/reference-frames"
python -X utf8 "$ui/frame_step.py" --godot $gd --out "$out/frames-final" --vulkan
python -X utf8 "$ui/palette_snapshots.py" --reference-logs "$out/reference-frames" --logs "$out/frames-final" --exe $exe --out "$out/compared"
python -X utf8 "$ui/training_replay.py" --godot $gd --out "$out/headless"
python -X utf8 "$ui/training_replay.py" --godot $gd --out "$out/replay" --vulkan --compare "$out/headless"
```

同版比较需要两次独立编译，不能把候选的日志既当基线又当实测。逐帧比较覆盖双席输入、事件类型顺序及提交后的完整 BattleState JSON 哈希。第一次进入战斗会预热输入，从第一次战斗提交起算。四路录制测试用普通按键重置并发出 236A，回放两轮均不注入 P2 指令。物理手柄是否连接以无模拟参数运行的 `[Input] pads=` 为准。

## 操作、编队和布局

```powershell
foreach ($case in "move_table","training_layout","training_menu","recording_slots","training_transport","palette_training") {
    python -X utf8 "$ui/$case.py" --godot $gd --out "$out/$case"
    if ($LASTEXITCODE -ne 0) { throw $case }
}
foreach ($language in "en","zh_CN") {
    python -X utf8 "$ui/palette_menu.py" --godot $gd --language $language --out "$out/menu-$language"
}
python -X utf8 "$ui/lesson_smoke.py" --godot $gd --vulkan --out "$out/lessons"
python -X utf8 "$ui/palette_slots.py" --exe $exe --out "$out/slots"
python -X utf8 tools/Stage31Validation/r15_practice_check.py --package-dir "$out/export" --output "$out/r15"
python -X utf8 tools/R17/pause_move_list_smoke.py --godot $gd --vulkan --out "$out/r17"
python -X utf8 tools/R18F/ui_smoke.py --godot $gd --out "$out/rb2"
python -X utf8 tests/PaletteSelection/team.py --godot $gd --output "$out/team"
python -X utf8 tests/PaletteSelection/team.py --godot $gd --output "$out/shared" --practice
python -X utf8 tests/PaletteSelection/team.py --godot $gd --output "$out/mixed" --mixed
```

## 编辑和旧档保护

配色像素测试的 reference 和 original 以同一项目分别启动，检查原配重复性。另将各组 PNG 文件 SHA-256 与 [I2 像素清单](../movelist-palette-integration/results/pixels.csv) 的同组同帧比较。本机调用 compare.py 时额外对引擎指定最小化与关闭垂直同步。原始导入导出用脚本触发文件选择信号，未操作原生文件选择窗口。

```powershell
python -X utf8 tests/GodotPaletteAcceptance/compare.py --godot $gd --baseline . --out "$out/compare"
$oldApp = $env:APPDATA
$oldLocal = $env:LOCALAPPDATA
$oldEvidence = $env:NEWKOF_PALETTE_EVIDENCE
try {
    $env:NEWKOF_PALETTE_EVIDENCE = "$out/legacy"
    $env:APPDATA = "$out/legacy/user"
    $env:LOCALAPPDATA = "$out/legacy/local"
    New-Item -ItemType Directory -Path $env:APPDATA,$env:LOCALAPPDATA | Out-Null
    & $gd --path . --fixed-fps 60 --disable-vsync --audio-driver Dummy --log-file "$out/legacy/engine.log" --script res://tests/GodotPaletteAcceptance/legacy_slots.gd -- --ui-initial-window=1280x720
    if ($LASTEXITCODE -ne 0) { throw "legacy_slots" }
} finally {
    $env:APPDATA = $oldApp
    $env:LOCALAPPDATA = $oldLocal
    $env:NEWKOF_PALETTE_EVIDENCE = $oldEvidence
}
```

本次测试的无窗口换边和 RB2 用例禁用异步纹理预热，Vulkan 用例保留正常预热。分支内选图保留视口原始像素。历史失败输出和修复后的结果分开存放，复核时可按[报告](README.md)找到对应日志。
