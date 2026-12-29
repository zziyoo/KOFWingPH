# 本地训练录制库

## 保存、重新进入和回放

1. 在练习中用 **F7** 开始和停止录制。要录自己操作的 P2，请先将假人动作设为「手动」。其他动作录下的是假人实际执行的输入。
2. 暂停 → 训练设置 → **F11 录制库**。常规页和「帧数与录制」页的顶部标签都可以点击。第一行按 Enter，输入名称后按 Enter 保存。可以直接使用预填的时间名称。Esc 取消命名，返回列表，原录制仍在。
3. 重选角色或重启后，按原来的 P1、P2 顺序和形态进入练习。进入录制库，用 ↑↓ 或滚轮选文件，Enter 或点击该行载入。当前栏位必须为空。如已有片段，返回设置，用 Tab 打开「帧数与录制」，在顶部切换到空栏再按 F11。
4. 退出菜单，**F8** 从头播放一次，**F9** 循环或停止。可在「帧数与录制」中选起点、暂停回放或停止。F3 冻结战斗，F10 逐帧推进。打开设置或命名窗口时 F7 和 F10 都不会改变片段。
5. 暂停页的「重置状态」会停止录制和播放、清零游标，保留八个内存栏位的输入、方向和延时。重录或清除只影响当前内存栏位。离开练习时未另存的片段会释放。重新进入时不会自动载入或播放。

每个名称对应一个本地文件。名称限 1–24 个字符，可用文字、数字、空格、短横线和下划线，忽略首尾空格。禁止路径、设备名和重名。同名损坏档也受保护。需要新版本时请另取名称。目录为 `user://training_recordings/`，与 `user://palettes/v1/` 分开。没有在线上传、下载或删除入口。配色编辑器的 JSON 导出也会拒绝写入录制目录。

## 文件契约

| 字段 | v1 约束 |
| --- | --- |
| format / schemaVersion | `NewKOF.TrainingRecording` / 1。独立 UTF-8 JSON，最大 128 KiB |
| coreVersion / logicFrameRate | 当前 BattleCoreInfo 为 23 / 60，必须精确匹配 |
| playerId / dummyId | 依次匹配实际 P1、P2 的 fighterId。共用图集的模式 2 与 RB2 仍是不同形态 |
| startLogicFrame | 非负的录制起始逻辑帧，仅作来源信息，载入不跳帧 |
| startDelayFrames / directionMode | 0–600 帧 / Relative 或 World。循环只在首次启动前延时 |
| frameCount / frames | 1–3600 帧，数量必须相同。每帧为 [世界输入位, 相对输入位, 当帧朝向]，只允许 0x0FFF 内的输入位，朝右为 1，朝左为 -1。相对位必须与原始位和朝向一致 |

文件名不从 JSON 读取。保存先自检并写同目录临时文件，再以禁止覆盖的方式发布。遇到不支持的版本、缺失或重复字段、额外字段、非法数据及截断文件时拒绝。载入先完整验证并重建独立的 DummyRecorder，成功后才替换选中的空栏。录制、回放或挂起回放期间都拒绝存读。

## 时间与兼容边界

- [InputBuffer](../../core/BattleCore/Input/InputBuffer.cs) 合并同一逻辑帧内的按下边沿与按住状态。[TrainingInputSource](../../scripts/Game/TrainingDirector.cs) 在 Prepare 时选择 P2 回放、AI 或假人动作，缓存本帧输入，在 Commit 后才写入录制。每帧保留组合键、持续与中立输入。文件没有设备事件的墙钟时间或同一逻辑帧内多次按下的先后次序。
- [TrainingRecordings](../../scripts/Game/TrainingRecordings.cs) 沿用普通 DummyRecorder。相对模式按实际回放朝向还原左右，世界模式保留物理方向。载入不启动播放，不修改 P1 输入、训练规则、场地、生命、能量、配色或战斗时钟。两席配色仍按席位、队员和 fighterId 绑定。
- [BattleScene](../../scripts/BattleScene.cs) 重置时重新绑定回合、输入源与配色，重新选人会建立新 TrainingDirector。菜单暂停锁住调度，F10 用现有 StepExact(1) 推进。回放游标、循环次数、预览位置和暂停状态不落盘。
- **这是 P2 输入片段。** 它不包含比赛快照、游戏资源或 P1 时间线。复现整段战斗还要对齐初始状态、场地、规则、构建、角色数据和 P1 输入。相同角色 ID 也不能保证后来修改过的出招数据行为一致。旧工具 ReplayV29 对普通 v30 BattleState 的专用投影保持原样。该库不导入旧回放、不写 BattleState、不改历史哈希，不把跨版本或任意起点的状态等价作为兼容承诺。

## 验收记录

基于 [Task5 的 5564921](https://github.com/zziyoo/KOFWingPH/commit/5564921f656949bc4c8310cadbbca5e57751bb0d)，使用 Linux x64、Godot 4.7.2 Mono 无窗口模式和 .NET SDK 8.0.428。未接入用户 Windows、实体手柄或硬件渲染设备，未导出 Windows 包。构建通过，保留 BattleSimulation.SourceObjects.cs 第 152 行已有的 CS8602 警告。

- [失败与修复日志节选](results/regressions.log)记录基线重新建会话后丢失 3 帧、菜单无法命名 40 帧片段、跨进程探针未找到 100 帧文件。新菜单完成中文命名、取消、重名和已占栏位保护，重选角色后拒绝旧版文件、载入原片段并循环。配色导出另测普通路径和受保护的录制路径，通过 FileDialog 的文件选择信号触发。
- [中英菜单](results/menu.json)每种语言各检查 11 个界面和 438 个标签，保留 15 项旧菜单映射、22 项训练设置。鼠标点击与 F11 均可进入，10 个旧版文件滚动选取后内容不变。
- [原配 00/00](results/stock.json)和[双席 02/08](results/colored.json)各跑 12 个独立进程，覆盖默认、模式 2、RB2 三组镜像和三组交叉对战。每组配色均通过 [3,150 / 3,150 对快照](results/snapshot-pairs.csv)、600 帧存档原始输入和 600 次 F10。双席 02/08 在每个进程入场、两次重置时均重新绑定，12 份预设未改写。
- [两种配色对照](results/stock-vs-custom.json)的 1,050 行 CSV 逐字节相同，6 个录制文件内容一致，含比较窗口前后的 6,174 条逻辑提交也相同。原配组使用干净检出中缺少正式 manifest 时的回退路径。02/08 组使用下述 4×4 测试图，名册、三份战斗 JSON、两份绑定和应用程序集与原配组逐字节一致。未验证正式特瑞像素。
- [Task5 回归](results/history.json)使用未改的脚本。原录制场景 1,575 / 1,575 对通过，525 行 CSV 与 Task5 原文件逐字节一致，三份日志的 2,445 条 TrainingStep 全部匹配。近身取消、蹲防、超必杀和六段命中各 185 帧。连续与单步、单步与 [Task5 对照列 reference](../task5-training/results/frames.csv) 均为 740 / 740，含 520 次 F10。更早的 historical 列仍为 0 / 740，保留历史边界。
- 历史训练设置、八栏录制均通过 36 / 36 个检查点。换边后，相对方向随朝向翻转，世界方向保持原始输入。这两项初跑触发子进程 180 秒超时，复跑由临时启动器将等待上限延至 720 秒。输入、逻辑帧率和断言保持原样。
- 新探针为同帧输入专门增加了 P1 在第 34 帧按下方向的动作。旧的 [Task5 录制用例](../task5-training/results/replay.csv) 同帧 P1 保持中立。三组交叉对战各自前 34 行一致，从输入改变处开始分开核对，两组各自使用对应的实时输入作对照。

### 自动化测试与资源缺口

[Release 测试明细](results/core.json)按 TRX 内的测试名、结果和重复次数核对。训练筛选集保留 Task5 的 155 项，新增录制库 43 项，198 / 198 通过。配色 32 / 32 通过。训练项包含在完整 Core 内。

| 完整 Core | 通过 | 失败 | 跳过 |
| --- | ---: | ---: | ---: |
| Task5 首次执行 | 6,946 | 110 | 26 |
| Task5 补齐历史 Git 对象后，替换受影响的 10 项复测结果 | 6,956 | 100 | 26 |
| 本分支一次完整执行 | 6,999 | 100 | 26 |

**完整 Core 未全绿。** 排除新增 43 项后，原 7,082 项与补测后的 Task5 一致。忽略检出目录前缀，所有失败及跳过项的诊断首行相同。失败中 42 项缺正式特瑞图集 manifest，58 项缺 Stage32、Stage33 或投技的生成数据。跳过的 26 项需要本机私有编译输入。Core 未用几何图或其他角色数据代替缺失输入。

## Linux 云端复测

需要 .NET 8、Godot 4.7.2 Mono、Python 3.11+、Pillow。下例中的 `GD` 为 Godot Mono 可执行文件的绝对路径。使用干净检出和独立用户目录。Core 另需仓库历史的 `fd902324d49f0dffdced7578800fca804f4efe2c` 对象以及 [Q 的两个本地测试图](../integration-q/README.md)。浅克隆可先获取这两个提交，仅将自有测试图放入已忽略目录。没有私有输入时保留原测试的跳过条件。

```bash
out=$(mktemp -d)
export XDG_DATA_HOME="$out/user" XDG_CACHE_HOME="$out/cache" XDG_CONFIG_HOME="$out/config"
export NEWKOF_RECORDING_EVIDENCE="$out"
mkdir -p "$XDG_DATA_HOME"
dotnet build NewKOF.csproj
"$GD" --headless --path . --import
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~Training|FullyQualifiedName~MoveList|FullyQualifiedName~R17CharacterIntegration|FullyQualifiedName~MainCancel|FullyQualifiedName~FrameData'
dotnet test tests/PaletteData.Tests -c Release
dotnet test tests/BattleCore.Tests -c Release --no-build

ui=tools/GodotUiAcceptance
"$GD" --headless --path . --fixed-fps 60 --script res://tests/GodotTrainingAcceptance/recording_library.gd -- --no-preload --frozen-default-bindings
for test in training_library_menu training_library_replay training_menu recording_slots training_replay frame_step
do
    python -B "$ui/$test.py" --godot "$GD" --out "$out/$test" || exit 1
done
```

`training_library_replay.py` 默认在隔离目录写入两份 v1 测试配色，走原配绑定。若缺少对应角色 manifest，严格检查游戏只报告预期的资源缺失。已有对应图集时可加 `--palettes`，验证两席实际选择和绑定 02/08。仅有仓库资源时按下面步骤再跑一次。生成器复制到新目录，沿用真实三形态战斗 JSON、绑定、名册和程序集，用仓库自有 4×4 几何测试图构建独立外观数据。保留原配色校验和缺图集时的起身时钟，结果只覆盖选色、绑定和文件保护，不用于判断正式素材的像素表现。

```bash
python -B "$ui/make_palette_fixture.py" --project "$out/geometry" --godot "$GD"
python -B "$out/geometry/$ui/training_library_replay.py" --palettes --godot "$GD" --out "$out/colored" --compare-stock "$out/training_library_replay"
export XDG_DATA_HOME="$out/protected"
mkdir -p "$XDG_DATA_HOME"
"$GD" --headless --path "$out/geometry" --fixed-fps 60 --script res://tests/GodotTrainingAcceptance/protect_recordings.gd -- --no-preload --frozen-default-bindings
```

跨进程验收对每一组使用新的本地目录。进程一经正常菜单重置、直接输入、再次重置、录制、保存，进程二重新进练习、从空栏载入、重置、回放、再次重置并单步回放。两次回放只注入 P1 战斗键。每组四路从逻辑帧 0 起比较 175 次提交，包含第 34 帧双席同按下、第 37 帧 P2 斜向、第 40 帧 P2 方向和拳同按，以及第 105 帧 P1 出拳。每次比较帧号、两席有效输入、事件顺序和提交后完整 BattleState 序列化的 SHA-256。回放到 20/100 帧时打开暂停菜单，确认 F7、F9、F10 不穿透，再完成 100 次 F10。业务文件本身不含快照哈希。
