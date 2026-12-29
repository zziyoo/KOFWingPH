# 分段接触与完整双席回放联合验收

[保存和播放指南](README.md)与[接触组、分段防御和帧表规则](../CONTACT_GROUPS.md)继续适用。双人对战选场地时按 **F7** 开启本场录制，终局再按 **F7** 保存。主菜单 **F11** 打开本地比赛，训练设置的 **F11** 仍打开 P2 片段库。两次选择都由玩家决定。没有自动保存、上传或修改正式角色名单。

本次以 [b988f8d](https://github.com/zziyoo/KOFWingPH/commit/b988f8d606ec9f049c5f0d5e04c85890f148fbd0) 和 [d296270](https://github.com/zziyoo/KOFWingPH/commit/d29627020ce9a64a9f970f87159e8864f3104a43) 两个父提交合并。共同基线为 `7ccf0d015fb426deb06ccb55397548ef9cfb262f`。仅在联合候选增加配置不符的中英文提示、测试和验收文档。

## 先核对版本

| 层次 | 联合候选的处理 |
| --- | --- |
| 角色数据 v3 | [SegmentedStrike](../examples/SegmentedStrike.fighter.json) 在命中前允许分段防御。v2 [ContactGroupExample](../examples/ContactGroupExample.fighter.json) 沿用接触即锁定的规则 |
| 战斗检查点 | `BattleCheckpoint.Write` 已按两席独立记录段历史。本次保留原编码。无段历史不补零、不猜测已用段 |
| 本地文件 | 仍为 NKMR v1，Core 23，60 Hz，BattleState 30。逐帧摘要包含完整检查点、比赛状态、输入和有序事件。文件不载入外部检查点 |
| 历史 O2 v29 | 沿用分段分支的投影限制，非空段记录不能编码到 v29，直接拒绝。原有飞行道具对近身段号的限制也保持原样 |
| 实际配置 | 先核对角色与场地 ID，再用当前加载的双方战斗 JSON、受身时长、种子、规则、缓冲、场地边界和出生间距重算配置摘要。相同 ID 也可能拒绝播放 |

未加提示时，修改同名角色的一处未命中伤害会触发通用文件错误。现在若实际配置摘要不符，会提示检查录制时的角色数据、场地和规则。文件损坏或版本未知仍走原错误路径。请恢复匹配的配置，原文件会保留。

## 真实输入与逐帧对照

[Godot 验收](../../tools/GodotUiAcceptance/contact_match_replay.py)仅通过临时名单选用上述两个公开合成角色。在游戏菜单选人、选场地、录制并保存，另起进程从列表播放。脚本给两席发送方向和按钮，没有写生命、计时、命中状态或比分。双龙之塔，种子 1337，每局 99 秒，先胜两局。每局有 11 个开场输入和 661 个战斗提交。每场连续按两次保存只得到一个文件。

| 输入组合 | 终局 | 无段历史 60001 | P1 有历史 60021 | P2 有历史 60041 | 两席均有 60061 |
| --- | --- | ---: | ---: | ---: | ---: |
| v3 对 v2 | P1 两胜 | 114 | 0 | 1,208 | 0 |
| v2 对 v3 | P2 两胜 | 114 | 1,208 | 0 | 0 |
| v3 镜像 | P1 两胜 | 114 | 0 | 242 | 966 |

表中数字是本场的检查点格式码。受招席上出现段历史时，P1 偏移 20，P2 偏移 40。两席合计偏移 60。按每局的逻辑帧号检验以下结果。

- 双方走近，第一次 26A 在 68、77、86 帧分别结算防御，已用段掩码依次为 1、3、7。组锁仍为 0，受招席生命从 1000 降到 994。
- 第二次发动在 115 帧仅防第一段。124 帧第二段命中，生命为 975，组 0 的整招锁为 `0x80000000`。133 帧第三段仍锁定，生命与段掩码不变。
- 第三次发动在 161 帧重新命中第一段，生命降到 964。镜像对局 189 帧双方已各中一次当前攻击，双席段掩码均为 1。671 帧确认 KO 和回合结束。下一局首个战斗帧双方生命为 1000，均无旧段记录。
- 暂停后单步跨过首次防御和两帧停顿。局间暂停再单步，第二局仅提交一帧。2 倍速下 14 个渲染周期提交 28 帧，4 倍速下 60 个周期提交 240 帧。终局 Home 重播回到首局 1 倍速，观战中持续按两席战斗键不会接管角色。

[测试场景](../../tools/ContactGroup/ContactMatchProbe.cs)独立观察 HUD 收到的每次提交，计算帧末完整检查点的 SHA-256。事件帧和停顿帧还在内存执行读写往返并逐字节对照。下表给出首局的复核样本，最后一列是包含输入和事件等信息的文件帧摘要前 16 位。实际比对使用完整摘要。

| 场次与逻辑帧 | 格式码 | 检查点 SHA-256 | 文件帧摘要前缀 |
| --- | --- | --- | --- |
| 正席 11 | 60001 | `BCE742F4FEE2B24A69AEB3D888FA067DABCABBEEEDC352695791EA4E036F6B2B` | `16C590237A72F4DC` |
| 正席 68 | 60041 | `A40B1476877EE21E8D4D9BE86CADCA0EF0A761DF3927B2D1BC67E786897CA29D` | `DB56ECC3C6715B8F` |
| 换席 68 | 60021 | `C0C1BE99555AD3EF822494986F3F0002B96273C9C5ED67FEC9261B748263C6DE` | `BA127B8B6985289D` |
| 镜像 189 | 60061 | `E2528C2C5371B834498B5D825F5A36F7A0683C2F25AEECC17B1B6EBDC11BAE51` | `4E630C225D837A29` |

合计 3,966 次实战提交和 66 个开场样本。独立进程首播和 Home 重播的 7,932 次提交均与实战一致。普通构建另复播正席 2,644 帧，逐帧输入、有序事件、文件摘要和终局一致。未开启录制时在结果页按保存、已开启却未选择保存两种情形均无文件。设置和存档原件保持不变。

[独立会话测试](../../tests/BattleCore.Tests/LocalMatchContactTests.cs)另以 0、2、11 个开场样本跑两组各三局，比较 360 帧输入、事件、接触、接触框、完整状态和摘要。从首次防御后检查点另开分支，错误地让第二段被防住，再回退并按存档输入重跑余下 53 帧，全部恢复一致。另拒绝五种矛盾历史。仅替换一帧的段掩码摘要并重算文件校验和，仍在该帧被拒绝。该回退实验仅在测试内进行，不引入网络回滚或文件跳转入口。

## 兼容性边界

[跨版本实验](../../tools/GodotUiAcceptance/local_match_compatibility.py)在两个隔离工程中使用相同的 v2 合成角色副本和空场地，分别加载原版 b988f8d 与联合版的普通程序集。两个方向各重放两局 240 帧，逐帧 480 / 480 一致。两端生成的 v1 文件逐字节相同，SHA-256 为 `347b31c748b9df74a01163072e9541345080ae27989adea7d51bab20a5718971`。另对原分支四份自动化用例的 3,700 行提交做离线解码、文件校验和、输入及摘要对照。这四份没有在本次游戏进程里播放。

- 在文件原样保留、双方 ID 不变的条件下，分别改变 v3 或 v2 角色未命中的伤害值，或只把 v3 的第 3 段改为第 31 段。三种改变都在播放前触发配置提示。只把合成场地的实际左边界移动一个单位也会被拒绝。
- b988f8d 的角色加载器不支持 v3。给旧版配置同名 v2 替身，尝试读取联合版的分段比赛时，旧版回到列表并显示原有通用错误。两端都没有猜测性转换。无分段样本互播不能推导出所有 v1 文件都可跨版本使用。
- [异常样本](../../tools/GodotUiAcceptance/local_match_rejections.py)以本次正席档为底本，原有 14 类拒绝及取消有效文件预检均通过。未改动文件。

## 合并与复测

共同基线到两个父提交分别有 18 和 42 个路径变动。原始三方合并树为 `21cec95dd1b31632aa9664235ff3d7dac8d7aaa7`。13 个回放独有文件、37 个分段独有文件逐字节匹配各自父提交。另 5 个共用文件逐一用 `git merge-file -p` 复算，均无冲突。它们是两份语言表、`BattleScene.cs`、`GameRoot.FlowAudit.cs` 和 `BattleCore.Tests.csproj`。语言表合并后有 700 个英文键和 680 个简中键，各只增加 `replays.configMismatch`。联合版的战斗核心、帧表和导入工具保持 d296270 的实现，回放文件及时间线保持 b988f8d 的实现。

以下命令在联合候选的干净检出根目录执行。云端使用 Linux x64、.NET 8.0.428、Godot 4.7.2 Mono 和 Python 3。将 `GD` 设为引擎绝对路径。三个源码目录独立构建，带观察器的版本只用于测试。测试写入全新临时目录，不传入个人存档。

```bash
set -eu
out=$(mktemp -d)
mkdir -p "$out/user" "$out/old" "$out/probe"
git archive b988f8d606ec9f049c5f0d5e04c85890f148fbd0 | tar -xf - -C "$out/old"
git archive HEAD | tar -xf - -C "$out/probe"
(cd "$out/old" && dotnet build NewKOF.csproj -c Debug)
dotnet build NewKOF.csproj -c Debug
(cd "$out/probe" && dotnet build NewKOF.csproj -c Debug \
    -p:CustomAfterMicrosoftCommonTargets="$out/probe/tools/ContactGroup/Probe.targets")
for dir in "$out/old" "$PWD" "$out/probe"; do
    XDG_DATA_HOME="$out/user" XDG_CACHE_HOME="$out/cache" XDG_CONFIG_HOME="$out/config" \
        "$GD" --headless --path "$dir" --import
done
ui=tools/GodotUiAcceptance
python3 -B "$ui/local_match_compatibility.py" --godot "$GD" \
    --old-project "$out/old" --new-project "$PWD" --out "$out/v1"
python3 -B "$out/probe/$ui/contact_match_replay.py" --godot "$GD" \
    --old-project "$out/old" --regular-project "$PWD" --out "$out/v3"
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~Training|FullyQualifiedName~MoveList|FullyQualifiedName~R17CharacterIntegration|FullyQualifiedName~MainCancel|FullyQualifiedName~FrameData|FullyQualifiedName~LocalMatch|FullyQualifiedName~MatchTests|FullyQualifiedName~MatchDeterminism|FullyQualifiedName~BattleSession|FullyQualifiedName~Q2Replay|FullyQualifiedName~ContactGroup|FullyQualifiedName~ContactSegment|FullyQualifiedName~FighterDataTests|FullyQualifiedName~FighterAuthoringViewTests|FullyQualifiedName~BattleCheckpoint'
dotnet test tests/PaletteData.Tests -c Release
```

可选的 `--history` 只用于第一个 Python 脚本，指向原版 [local_match_replay.py](../../tools/GodotUiAcceptance/local_match_replay.py) 的四组自动化输出。公开样例互播本身不依赖这些文件。历史 Core、O2 和训练探针的准备条件见[旧版复测说明](README.md#linux-复测)和[接触组实验](../CONTACT_GROUPS.md#重现实验)。

### 其他验收结果

- 相关 Release 专项 562 / 562 通过，按测试名称、次数和结果核对，涵盖 b988f8d 的 317 项及本次新增的 5 项。配色 32 / 32 通过。导入工具相关 126 项中 109 通过、17 跳过，接触组合约 7 项全过。
- Godot 接触组及训练控件场景通过。中英文、经典与逐拍两种布局在无头及 Xvfb 软件 OpenGL 下各检查 88 个状态。训练库的取消、中文命名、重名和占用保护、重选、版本拒绝及循环播放通过。中英文训练菜单每种语言核对 15 项旧映射、22 个设置、11 页、447 个标签及 10 份文件保护。
- 简中 960×540 和英文 1280×720 下分别检查回放列表和配置错误提示。使用 Linux 虚拟屏幕与软件渲染。未验证实体手柄、硬件显示、完整角色素材、Windows 或导出包。
- 沿用历史离线回归清单，N 1,466 帧、N2 7,202 帧、K 316,087 帧，共 324,755 帧。BalanceO 为 14 组结果和 12 项拒绝。8 份产物与共同基线在 Linux 下的输出逐字节相同。其中 N2 检查点和 BalanceO 两份文本按历史 Windows CRLF 核对清单长度与摘要。
- 从干净三方候选源码另行构建探针版，复跑完整命令，三份合成比赛均与首次结果逐字节相同。首次 `--import` 在 `scene.glb` 导入进度前显示一次 `file_access_memory.cpp:101` 的 `p_position > length`，旧环境导入日志有相同记录。导入退出码 0，测试进程未出现该错误。保留原素材及导入流程。构建有既有的 `BattleSimulation.SourceObjects.cs` CS8602 与 `ThrowTests.cs` CS8600 提示。

### 完整 Core 的已有缺口

对原始合并树的 4,605 个跟踪文件逐一核对后，在隔离目录运行 Release 全量。7,267 项中 7,141 通过、100 失败、26 跳过。相对共同基线的 7,133 项，增加 47 项本地比赛回放和 87 项分段接触与训练测试，均通过。旧测试的名称、结果、次数以及去除检出路径后的未通过项首行诊断逐项一致。

- 42 个失败项缺少两个特瑞图集的 manifest，各 21 项。
- 58 个失败项缺少 Stage32、Stage33 或投技时间线的生成数据。26 个跳过项依赖未分发的私有输入。
- 本次联合增加的 5 个测试在 562 项最终专项中执行。与完整集重合 557 项，去重后共覆盖 7,272 项，7,146 通过、100 失败、26 跳过。完整集和专项是两次测试运行。
