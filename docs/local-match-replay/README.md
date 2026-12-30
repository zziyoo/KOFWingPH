# 本地双人对战回放

## 保存一场比赛

1. 在主菜单选双人对战。双方选完角色，到选择地图页，按 **F7** 或点击「本场双席录制」。默认关闭，开战前可以再按一次取消。仅适用于本地 1 对 1、当前已开放的对战角色和场地。
2. 看到「录制中 · 双席」后正常对战。每次换局都接着记。暂停菜单的「重新开始」会丢弃未完成的比赛，从新第一局起记。中途离开会释放未保存的录制。
3. 打完全部回合，在结果页按 **F7** 或点击「保存本地回放」。确认「已保存」后再离开。一个结果只能保存一次。重新选人、返回主菜单或结果页选择再战都会关闭录制。要录下一场，请重新选人，到选择地图页开启。
4. 主菜单按 **F11** 或点击「本地对战回放」。列表显示最近修改的 100 场，每页 7 场。用 ↑↓ 选择，查看存档时间、两席形态、规则、场地、版本和种子。按 Enter 或点击一行，完成全部回合的校验后自动播放。校验期间可按 Esc 取消。

| 回放操作 | 效果 |
| --- | --- |
| F3 | 暂停或继续 |
| F10 | 暂停并推进一个已提交的 60 Hz 逻辑帧。局间按一次会跳过间隔，进入下一局的第一个战斗帧 |
| F5 | 循环切换 1×、2×、4×。单步仍只走一帧 |
| Home | 从首局重建会话，以 1× 播放。终局后也可用 |
| Esc | 退出播放并回到列表。列表中再按一次返回主菜单 |

如果 F7 或 F11 已被玩家绑定，录制、保存、打开列表仍可点按钮。观战时两席战斗按键不接管角色，终局仅提供重播或退出。规则和输入缓冲只在本次播放生效，退出后恢复之前的选人和场地。配色取本机显示设置。开场演出、菜单停留时长、渲染帧率和设备按键时间没有录入。局间默认展示约一秒，随倍速变化。暂不提供任意定位。

文件在 Godot 的 `user://match_replays/`。仅在明确开启后在内存记录，仅在终局选择保存后写文件。文件名由 UTC 时间和随机标识组成，先写同目录临时文件，再以禁止覆盖的方式发布。列表显示本地时间。程序不传输回放，不写玩家姓名、原始按键、设备标识、画面或素材。无自动清理。训练设置的 **F11** 仍打开[原 P2 片段库](../training-record-library/README.md)，两个目录、格式和用途彼此独立。CPU、组队、训练及研究模式不接入本功能。

## 时间线与兼容边界

基线为 [7ccf0d0](https://github.com/zziyoo/KOFWingPH/commit/7ccf0d015fb426deb06ccb55397548ef9cfb262f)。主菜单此前没有完整比赛存取入口。训练库只保存 P2 输入。[O2 ReplayV29](../../tools/O2Replay/ReplayV29.cs) 仅供历史离线比对，拒绝无法投影到 v29 的状态扩展。该工具、历史清单与网络协议均保持原样。新的本地封装复用下列现有契约。

- [MatchSession](../../core/BattleCore/Match/MatchSession.cs) 每局建立独立会话。使用计分后逐个逻辑帧触发的 `framePresented` 观察回调，以及 `RoundInputBuffer.LastInput` 中已提交的双席 `FrameInput`。同帧组合按键保持原有位值。回合编号和帧号共同定位，跨局重复的事件编号不会混用。
- [BattleSession](../../core/BattleCore/Simulation/BattleSession.cs) 的 `PrimeOpeningInputs` 在每局开始前注入最多 11 个开场样本，按 0 起连续编号，不扣时。KO 演出可能屏蔽仍按住的输入。录制保留双方提交值，校验还覆盖模拟实际采用的输入。
- [本地时间线](../../scripts/Game/LocalMatchTimeline.cs) 同时服务录制、预检和播放。每帧用 SHA-256 校验局号、双席输入、含计时和比分的比赛状态、完整有序事件及 [BattleCheckpoint.Write](../../core/BattleCore/State/BattleCheckpoint.cs) 输出的帧末状态。每局首帧另含开场样本和战斗开始状态。文件只保存输入和摘要，始终由本机重新模拟，没有反序列化外部战斗状态的入口。
- [观战会话](../../scripts/BattleScene.LocalMatch.cs) 先分批执行 `StepExact` 完整预检，每批最多 90 帧。校验通过后重建新会话，开场输入、换局能量继承、比分和终局均按实战路径处理。回放以 `IInputSource` 提供输入，正常推进走 `Advance`，暂停单步走 `StepExact(1)`。再逐帧核对摘要。校验失败退回列表，文件和用户设置保持原状。

### 本地文件 v1

[LocalMatchFile](../../scripts/Game/LocalMatchFile.cs) 使用小端二进制，扩展名 `.nkmr`，大小上限 12,961,157 字节。校验和用于发现损坏和行为差异，不能证明作者身份。请使用本人生成的本地文件。

| 内容 | 约束 |
| --- | --- |
| 固定头 | `NKMR`，随后四个 int32 依次为格式 1、Core 23、60 Hz、BattleState 30，全部精确匹配 |
| 角色与场地 | P1、P2、场地 ID，各带 1 字节长度，限 1–64 个 ASCII 字母、数字、下划线或短横线。必须在当前公开可选名单内 |
| 配置 | 64 位大写十六进制 SHA-256 字符串。校验头部配置、两份实际读取的战斗 JSON、受身时长、场地边界、间距及初始位置。即使角色 ID 相同，数据变动也可能拒绝旧文件 |
| 种子与规则 | uint32 伤害种子，随后 5 个字节分别为先胜局数 1–5、最大局数 2×先胜局数−1 至 9、每局秒数 1–99、输入缓冲 0–12 或 255 表示默认、实录局数 1 至最大局数 |
| 每局 | 1 字节开场数 0–11、int32 战斗帧数 1–36,000。开场每帧为 int32 帧号和两席各 uint16 输入。仅接受本地战斗映射可输出的 0x01FF 内位值。随后战斗帧使用相同输入布局并各附 32 字节摘要 |
| 文件尾 | 前面全部字节的 SHA-256，固定 32 字节。拒绝截断、额外数据、帧号不连续及与模拟结束位置不一致的回合 |

菜单列表只预览头部。选中播放时再检查整个文件、当前配置和模拟结果。遇到无法播放的文件，可核对游戏版本、角色形态和场地数据。不同版本不做猜测性迁移。

## Linux 复测

使用 .NET 8、Godot 4.7.2 Mono、Python 3.11+ 和独立用户目录。先将 `GD` 设为引擎可执行文件的绝对路径。两个新探针只使用在临时目录中生成的合成输入与文件，不要传入个人存档目录。带 `--local-match-audit` 的逐帧对照还要求同时指定 UI 审计和脚本按键，正常运行不输出该对照。

```bash
out=$(mktemp -d)
export XDG_DATA_HOME="$out/user" XDG_CACHE_HOME="$out/cache" XDG_CONFIG_HOME="$out/config"
export NEWKOF_RECORDING_EVIDENCE="$out"
mkdir -p "$XDG_DATA_HOME"
dotnet build NewKOF.csproj
"$GD" --headless --path . --import
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~Training|FullyQualifiedName~MoveList|FullyQualifiedName~R17CharacterIntegration|FullyQualifiedName~MainCancel|FullyQualifiedName~FrameData|FullyQualifiedName~LocalMatch|FullyQualifiedName~MatchTests|FullyQualifiedName~MatchDeterminism|FullyQualifiedName~BattleSession|FullyQualifiedName~Q2Replay'
ui=tools/GodotUiAcceptance
python -B "$ui/local_match_replay.py" --godot "$GD" --out "$out/replays"
python -B "$ui/local_match_rejections.py" --godot "$GD" --fixture "$out/replays" --out "$out/rejected"
"$GD" --headless --path . --fixed-fps 60 --script res://tests/GodotTrainingAcceptance/recording_library.gd -- --no-preload --frozen-default-bindings
for test in training_library_menu training_library_replay training_replay training_strips
do
    python -B "$ui/$test.py" --godot "$GD" --out "$out/$test" || exit 1
done
```

完整 Core 另需[历史对象和 Q 测试图片](../training-record-library/README.md#linux-云端复测)。O2 比对使用 [Q3 清单](../integration-q3/o2-last.json)、[场地光效清单](../feature-o-stage-lighting/results/replay.json) 和历史测试提交 `338caaad3128935817ea2b2597fe750ad1aa7d56` 的 TerryDemo.cs、BattleCheckpoint.cs。只在隔离目录运行离线工具，保留原版 O2 的断言与文件格式。

## 验收记录

Linux x64，.NET SDK 8.0.428，Godot 4.7.2 Mono。先在基线上复现选择地图及结果页按 F7 后没有生成回放。另在损坏档实测中复现同一菜单重建后继续遍历旧输入列表的问题，修复后按界面代次停止本次分发。快进在回合末也会按本局剩余帧数限制时间预算。

- [双席实测](../../tools/GodotUiAcceptance/local_match_replay.py) 用真实游戏菜单和开局操作。默认模式与模式 2 在双龙之塔对战，换席后改用地下巫术实验室、指定伤害种子 246801357 和 7 帧输入缓冲。两组使用 2 秒超时规则，覆盖开场按住、同帧组合、飞行道具命中、2∶0 与 0∶2。另以 RB2 对模式 2，在默认 99 秒、先胜两局规则下通过真实投技打出两次 KO，未改生命或判定。
- 加上暂停重开的比赛共 4 份、8 局。独立解码核对 88 个开场输入和 3,700 个战斗提交，包含 KO 演出期间 70 个双方按住且模拟屏蔽输入的帧。另有 45 个未完成的提交在重新开始时丢弃。切到新的 Godot 进程播放，双席按键无法接管。含从头重播及 30、120 FPS 两次独立复播，共 5,020 / 5,020 帧的输入、有序事件和状态摘要匹配。不同渲染节奏下，F10 都只走一个逻辑帧。覆盖暂停跨局单步、1× / 2× / 4×、终局停留、Home 重播及 Esc 退出。
- 关闭录制及开启后未保存均无文件。重复保存只产生一份，结果页再战未继承录制。退出后选人、设置和文件内容保持原状。[异常文件实测](../../tools/GodotUiAcceptance/local_match_rejections.py) 在菜单拒绝 14 种样本，涵盖旧版本、未知角色、配置变动、种子、规则、输入、末帧摘要、缺局、提前结束及追加帧。除文件校验和损坏用例，其余样本都重新计算了外层校验和。取消一份有效档的预检后无战斗提交展示，所有文件原样保留。
- 旧训练菜单中英各 15 项旧映射、22 项设置、11 页、447 个标签及 10 份旧文件保护通过。训练录制库的取消、中文命名、重名和已占栏保护、重选、拒绝旧版及循环播放通过。[任务 5 录放](../task5-training/results/replay.csv) 的 1,575 对快照一致，525 行 CSV 逐字节一致，三形态合计 2,445 条逻辑提交与历史相同。帧表 1,858 条提交与本次基线一致。
- 未改的 O2、N、N2、K 项目在基线上离线复测。N 1,466 帧、N2 7,202 帧、K 316,087 帧，合计 324,755 帧。开关两组离线轨迹逐字节一致，长度和 SHA-256 与历史清单一致。只有 N2 检查点及 BalanceO 两个文本输出需按历史 Windows CRLF 对照。BalanceO 14 组结果、12 项拒绝通过。
- [F11 训练库](../training-record-library/results/snapshot-pairs.csv) 三组交叉、三组镜像，共 12 个独立进程。3,150 / 3,150 对快照一致，600 帧输入、600 次单步通过，1,050 行 CSV 与录制库分支原文件逐字节相同。
- 主程序构建通过。候选分支 Release 专项 317 / 317，包含原有 206 项训练、64 项比赛及会话相关测试、47 项本地回放测试。测试项目保留既有的 ThrowTests.cs 第 284 行 CS8600 警告。
- **完整 Core 未全绿。** 在隔离的精确基线 7ccf0d0 上跑完 7,133 项，7,007 通过、100 失败、26 跳过。候选分支除上述专项外，另复跑全部 126 项已知失败和跳过，测试名、结果、出现次数与去掉检出路径后的首行诊断完全一致。42 项缺特瑞图集 manifest，58 项缺 Stage32、Stage33 或投技生成数据，26 项跳过依赖未分发的私有编译输入。候选未另跑第二次全量，核心项目和 O2 源码无差异。

### 实测范围

双人、按键和鼠标过程均在云端使用脚本操作实际 Godot 游戏界面。无头模式验证战斗提交与菜单状态。另用 Linux Xvfb 和 Mesa 软件 OpenGL 检查英文 1280×720、简中 960×540 的主菜单、选场地、列表分页、观战、暂停及终局。云端缺完整特瑞图集，角色使用回退显示，验证的是实际战斗数据、场景与界面。没有验证完整角色画面、实体手柄、硬件渲染、实屏或 Windows 导出包。
