# NewKOF O 综合候选

Windows x64 本机内测。分支 `audit/feature-integration-o`，运行代码 `d346685f881bb7c9655ca9e1460e779d7ca45297`，后续提交仅含验收工具和证据。实测环境为 Godot 4.7.2 .NET、RTX 3060 Laptop、Vulkan Forward+ 和 OpenGL 3.3 Compatibility。使用固定帧率驱动与 Dummy 音频，本次没有评测音质或实时帧率。

## 变更范围

| 来源 | 候选提交 | 内容 |
|---|---|---|
| [N2](https://github.com/zziyoo/KOFWingPH/commit/c407970fa8376ba390a126870b113a3560230a4a) | 分支起点 | 保留已有 I2、H2、配色、训练和表现逻辑。F3 停帧继续保留 3D 视口，F10 单步更新。 |
| [H3](https://github.com/zziyoo/KOFWingPH/commit/99842ecd44835f5a83c5059d2985ec03af761d25) | `dbb070a1` | 只取 H2 `4b083407` 后的一个提交。加入离线转换、混合图层、模型循环动画、投影和回退校验。 |
| [K2](https://github.com/zziyoo/KOFWingPH/commit/583d2b248b7567d7041994c2c8dd3dab5cbcf887) | `11dbb904`、`d346685f` | 依次取 `26c50df` 和 `583d2b2`。近战、投技、飞行道具等六条路径在原生伤害算完后统一结算倍率，校验精度和上限。 |

与 N2 相比，`data/`、角色可见性、正式角色参数和导出预设无改动。运行脚本只改动六个舞台相关文件（含 UID）。没有合入 R19 实验、假零、联机或 AI 分支。历史回放使用已有测试输入，原有隐藏条目仍隐藏。未改动 main 或正式包。

- [Third Heights](results/stage-import.json) 使用 SuperFromND 明示为 MIT 的三份本地输入，逐一对照[许可与摘要](../../tools/Stage3D/ikemen/third-heights.json)。转换报告与 H3 的 Git 文件字节一致，9 个网格、6 组动画，17 个转换测试通过。[许可](../../THIRD_PARTY_NOTICES.txt)随包。地图只在隔离工程和本机测试包中生成。
- Wheel 2 未获授权、未实测，未打包。Git 中的 H3 历史文档与本目录的 O 实测数据分开保存。原始地图、角色图集、私有原包、PNG、回放原文、程序和 ZIP 均未随 O 提交。

## 结果

| 检查 | 本次结果 |
|---|---|
| [训练与出招表](results/training.json) | 21 项训练菜单、8 个滚动位置。默认双席与 RB2 共量测 2,668 个标签，覆盖 1280×720、1920×1080、960×540，检查切席、展开、翻页和返回。 |
| [逐帧与录制](results/training.json) | 取消、防御、超必杀、多段各比 185 帧。连续、F10 逐帧和带 02/08 配色的导出包与旧 CSV 的输入、状态和事件全部一致。合计 740 对，含 520 次手动步进。解压包的普通训练图和 Third Heights 各填满并复读 8 栏，1 至 8 帧逐栏保留，36 步录制、9 步回放，再恢复运行。3D 组另确认能量波命中和 PalFX。 |
| [配色与换人](results/matches.json) | 导出包训练、重选和重启共 122 张图、12 组能量波，存档未变。OpenGL 石坪 3v3 用一秒限时触发两次交接，双席依次为 02/08、08/02、原配/原配。雨巷受击时 F3 保持整帧，两次 F10 提交第 44、45 步，随后重选石坪。 |
| [完整实战](results/stages.json) | 双龙之塔、雨夜暗巷、翠径石坪和 Third Heights 在两端各跑两局。8 场每场 2,455 步，加两次开局共 2,457 个采样，各 4,914 行输入和状态与历史档逐行相同。首局第 1,592 帧 KO，第二局第 15 帧双方均为 1,000 HP，第 887 帧再次 KO。最大投影误差小于 0.00014 个逻辑像素。 |
| [导出包实战组合](results/matches.json) | 28 场共 331 张截图。两端四图及两端各七种混合的 22 场标准发波，200 条战斗摘要逐场相同，单次伤害 92。Third Heights 第 40 帧每端 21 组两两比较，能量波区域至少 9,259 个像素有差异，顶部 136 行不变。 |
| [慢放](results/matches.json) | Third Heights 两端各测原速与慢放，专用 1 HP 对局各两次 KO。四路 122 条战斗记录相同。原速姿态滞后 0，慢放最多 6 帧并追齐，换局清空。默认关闭，未改逻辑时钟。 |
| [GPU](results/gpu.json) | 七种模式每端各 316 个样本，失败 0，最大通道误差 1/255。实测本体、能量波、透明区、外焰和残影。Third Heights 六个节点循环 249 拍，暂停 30 拍、重复和重建均通过。 |

**画面差异**　同一后端用双龙之塔做底图对照，每张 3D 图的双方人物、血条和能量条合计 45,545 个采样点均一致。OpenGL 的雨巷和石坪背景比 Vulkan 暗，中心整图每通道平均绝对差分别为 19.602、33.717（范围 0 至 255）。Third Heights 为 0.700，双龙之塔为 0.042。保留原有渲染设置。Forward+ 的透明离屏目标缺少前一层时仍有[目标 alpha 限制](../combat-visuals/blend.md)，负例会按设计告警，实战没有混合回退。

## 默认倍率与边界

[逐帧和专项记录](results/replay.json)包含完整摘要与拒载字段。BattleCore Release 4,584 项全部通过，其中倍率专项 82 项。测试编译保留两条既有警告 `CS8600`、`xUnit2029`，Godot 调试构建无警告或错误。

| 1.0 倍率历史档 | 覆盖 | 对照 |
|---|---|---|
| N | 9 场景、1,466 帧、40 个事件 | 表现关、开均逐字节匹配 |
| N2 | 7,202 帧、356 个事件、6 次 KO | 表现关、开均逐字节匹配，检查点与姿态时间轴匹配 |
| K | 9×9 配对、两套规则、162 局、316,087 帧 | 逐帧输入、状态与事件摘要匹配，完整二进制相同 |

[倍率实测](../../tests/BalanceO/Program.cs)只在内存为默认特瑞注入字段，两席轮换攻守，14 组命中、12 组拒载通过。第 18 帧能量波默认扣 92，1.1 × 0.9 扣 91，剩 909 HP。0.1 × 10 与 10 × 0.1 仍扣 92，0.1 × 0.1 保底 1，10 × 10 最多实扣 1,000。两个字段均只收 0.1 至 10（含端点），最多六位有效小数。负数、零、0.099999、10.000001、1.0000001、2147.483647 均拒载。[配置和结算规则](../FIGHTER_BALANCE_MULTIPLIERS.md)

## 独立测试包与截图

- [包摘要](results/bundle.json)和[资源目录检查](results/export.json)对应 `NewKOF-O-Windows-x64.zip`。解压后逐文件核对 221 项，验证 PCK 的 537 条目录记录、29 个舞台描述、3D 导入目标、许可、名册与三份可见角色数据。导出副本剔除测试、工具、文档、私有原包与调试符号。保留 N2 内置表现回退。
- 解压后双击 `Play-O.cmd`，把存档和临时目录隔离在同级 `profile`。`Visuals-O.cmd` 可选 Vulkan 或 OpenGL、暖橙或紫焰、七种能量波混合与 KO 姿态慢放。28 份外置预设，菜单的 58 条参数路径单独核对。实战使用上表列出的组合。直接运行 EXE 会使用系统默认用户目录。
- 本机 `D:\KOF-O\Review\index.html` 可并排查看 44 张原始图。见[截图尺寸、来源及 SHA-256](results/captures.json)。实战、录制和双席图均由游戏输出。测试包只限本机内测。

## 复跑

先在 D 盘独立工程按[导入说明](../../tools/Stage3D/ikemen/README.md)准备授权的本地图集、声音与第三张地图。保持完整选图列表，原始 CSV 位于 `docs/movelist-training/results/snapshot-pairs.csv`。用 PowerShell 7、Python 3.11、Pillow、NumPy 和 Godot .NET 控制台。令 `$gd`、`$exe` 指向程序绝对路径，`$out` 是项目外的新目录。按顺序执行，避免其他按键抢占焦点。

~~~powershell
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
dotnet run --project tests/BalanceO/BalanceO.csproj -c Release -- $PWD
python -m unittest discover -s tools/Stage3D/ikemen -p "test_*.py"
$targets = "$out/Probe.targets"
New-Item -ItemType Directory -Force $out | Out-Null
"<Project><Import Project='$PWD/tests/CombatVisuals/Probe.targets'/><Import Project='$PWD/tests/CombatBlend/Probe.targets'/></Project>" | Set-Content $targets
dotnet build NewKOF.csproj -p:NewKofStage3DAcceptance=true "-p:CustomAfterMicrosoftCommonTargets=$targets"
& $gd --headless --path . --import --quit
& ./tests/Stage3D/run_matrix.ps1 -Godot $gd -Output $out
python tests/Stage3D/verify_matrix.py $out $towerTrace --output "$out/stages.json"
$ui = 'tools/GodotUiAcceptance'
foreach ($name in 'training_menu','move_table','frame_step') {
    python "$ui/$name.py" --godot $gd --out "$out/$name"
}
python "$ui/palette_snapshots.py" --logs "$out/frame_step" --exe $exe --out "$out/history"
python "$ui/palette_slots.py" --exe $exe --out "$out/slots"
python "$ui/palette_slots.py" --exe $exe --third-heights --out "$out/slots3d"
python "$ui/palette_training.py" --exe $exe --out "$out/palettes"
python tests/CombatVisuals/feature_o.py $exe "$out/combo"
python tests/Stage3D/verify_o_pack.py (Split-Path $exe) $conversion --output "$out/export.json"
~~~

`$towerTrace` 指向历史塔图 `trace.ndjson.gz`，省略时仅核对历史摘要与里程碑。`$conversion` 为转换报告。收集 UI 前请在独立发布副本导出 Windows Release，去掉调试探针，保留地图、许可和运行时 JSON。完整测试还需要已有本地历史夹具。[离线复比](../../tests/BalanceO/CompareOffline.ps1)以 `-Source`、`-Fixture`、`-History`、`-Output` 指定代码、旧输入与摘要夹具、历史档和外部输出目录，固定关闭联机确认测试。K 的 `RosterReplay` 用历史 `record.bin` 作第三个参数。
