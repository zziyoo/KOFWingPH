# Q2 默认回放修复与同机差分

**O2 默认配置已通过。** N、N2、K 共 324,755 帧，四份 JSONL、检查点、姿态和 K 录制共七份文件，均与原始历史文件和同机主线逐字节相同。[原始门禁](../feature-o-stage-lighting/results/replay.json)、[对照脚本](../../tests/BalanceO/CompareOffline.ps1)、[Q 证据](../integration-q/README.md)及生产存档格式未改动。

| 用途 | 提交 |
|---|---|
| 同机对照 | `eefc11b4f28fbb568abe7f22532ec3ec2baa989e` |
| 起点与失败复现 | `7ebe88f30f8863104fa1d377f8a895473d0c50c1` |
| 默认输入修复 | `80ff9db0b5885fb27fa811ee817b92f077b6e26b` |
| 离线编码与首轮 O2 通过 | `afcd14faa8b6643fb55265916d8f07cea68907e2` |
| D10 单独派发、原生开场及源模式历史 | `dd1487dd966676bdaeb6293c8189f5427b713f0b` |
| 旧 CoreRoot 构建兼容 | `4ad455d5161e8a7031bdf28f2366abd31fdbac27` |
| 最终代码及独立 K 差分工具 | `2933ab84541df9d9cf28b76e64b5562323ae223e` |

独立分支 `integration/q2-o2-7ebe88f3` 从已核对的远端 Q 头建立。Windows x64，SDK 10.0.403，.NET 8.0.18，Python 3.11.9。复用 D 盘 SDK、缓存、原始输入和本地夹具。未引入 D11、F8、P、L、M，未合入 main，未变更正式角色入口。仓库仅新增代码、断言和文本记录。

## 首差与复查

[失败输出](red.json)和[最终逐字节对照](exact.json)记录了文件长度、SHA-256、原夹具指纹及未变动的 Git 对象。下表按第一处差异列出。帧号从 0 开始。

| 检查 | 起点实测 | 最终实测 |
|---|---|---|
| N | `hit` 初态已变。两路摘要 `6c7ba713…b0ea`，9 个初态与 1,466 帧共 1,475 处版本 29 → 30，另有 16 种新增路径。输入和 40 个事件相同 | 两路还原 `90848509…25b5`，9 个场景全部相同 |
| N2 | 暗巷 default/default 第 1 局首步，CS0436 选中离线夹具。类型遍历在 `Fighters[].HitContext.Contacts` 遇到 UInt64。两路仅各写入 5,535 字节初态，检查点 0 字节 | CS0436 出现 0 次。首个检查点 `82A23E29EB037DC9`，7,202 帧、356 个事件、6 次 KO。两路 `4af9fe34…c538`，检查点 `f56030c5…d5fd`，姿态 `7706fabd…2e06` |
| K 首个字节差异 | 首局 F0，双方输入 0。旧步骤 `d4bee8c5…d578`，原始 Q 字段 `68aafb6b…6ea4`。原断言立即停止，另录完整 162 局后核对全部 316,087 步 | v29 步骤恢复 `d4bee8c5…d578`，原始文件 SHA-256 为 `982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0` |
| K 首个旧状态差异 | 首局 F34，原始 Q 步骤 `396b4ea8…6a31`。两席各有 Buffer[0].Match 和 Last，四处 AirInputUnlocked 从 false 变 null | 两席均保持 false，原始 Q2 步骤 `640043b2…329a`，旧格式步骤 `853466b91ea6b47752ed340fa34a2c3deb76b588f9c6532de36f28ed3ca6070f` |

### 物理按键和恢复

[权限用例](../../tests/BattleCore.Tests/QAirCheckpointTests.cs)先在旧代码上增强现有断言。锁定且容差为 0 时，期望 false，实得 null，四组中仅这一组失败。修复后按键保留和淘汰两种情况下，显式允许和拒绝四组均通过，同时核对能否发动空中攻击。普通输入不再因为物理按键被裁剪就清除拒绝记录。

[真实首局用例](../../tests/BattleCore.Tests/Q2ReplayTests.cs)推进 F0 至 F34，每步读档、重放同一输入、重新捕获，并比较完整步骤与存档字节。两席 F25 的物理按键在 F33 仍在，F34 被淘汰。F33 和 F34 都核对 O2 原带上的步骤摘要。上述状态修复先于全量复跑。

第一轮仅按源对象计划区分历史时，D10 `LiteralRoot0-9` 的旧格式下一帧校验失败。该实验模式显式要求没有源对象计划。修复后由宿主选择源模式的历史规则，单独派发两席第 9 帧均通过[Q 记录中的原摘要](../integration-q/legacy-steps.json)。自动建立空目标集合不会使普通对局切换到源模式。

### 离线校验边界

- [ReplayV29](../../tools/O2Replay/ReplayV29.cs)只供离线回放和回归使用。对照主线 348 个存储字段的所有者、值类型标志、名称和类型，校验布局指纹。扩展字段逐个校验具体值，区分 null、false、零和空列表。普通 Q 只能以版本 30 进入，写旧记录时才编码为 29。N 和 N2 保持公开 JSON 的声明顺序，K 保持私有字段的序数顺序。
- 首次严格写出 K 时，第 31 局 Rugal2002 双席的空目标集合触发拒绝。32 个双方招式无攻击、投技、飞行道具、反转、捕获或源程序的对局均以时间到平局结束。其 190,080 帧必须精确为两个空列表和轮次 1，其余 126,007 帧必须三项均为 null。验证时每步都检查，缺项、非空目标、错误轮次和其他活跃扩展均拒绝。
- N2 的旧写入器按字段类型生成访问器，字段值为 null 时也会访问其类型。[隔离项目](../../tools/O2Replay/Protocol/Protocol.csproj)原样编译 O2 的外置写入器，接收按旧 Core 固定的 41 种传输类型、310 个存储字段。别名隔离同名类型。缺失、未知字段、读写不逐字节相同或版本不符都失败，再调用原始协议计算检查点。离线两份夹具指纹保持不变，未改生产读档器。旧 CoreRoot 仍编译原路径，三个项目在主线构建通过。
- [N 与 N2 私有字段复查](private-n.json)额外在两份临时项目里记录初态、每步已提交状态和完整步骤的 SHA-256。主线使用原 K 存储顺序，候选使用校验后的 v29 存储顺序。N 两路各 9 个初态和 1,466 对状态与步骤，N2 两路各 6 个初态和 7,202 对状态与步骤，合计 34,702 项，差异 0。原公开输出和断言同时执行。
- [K 原始字段差分程序](../../tools/O2Replay/Audit/compare_k.py)在两个隔离的程序集环境用原主线写法分别运行 AI，逐帧核对各自录制。两份完整差分见[起点](raw-k-red.json)和[修复后](raw-k-final.json)。两次原始字段布局均有 316,087 个摘要与 v29 不同。起点有 89,005 帧在版本以外存在旧字段变化，共 12 个索引路径的 107,488 次 false → null。修复后此类变化为 0。版本和 65 个新增索引路径仍逐项列示。原始字段布局的录制摘要由 `60ab353d…eca9` 变为 `767c3eb7…7770`，历史比对始终使用原始 O2 文件。
- K 12,138 个有序事件、逐步输入、血量、事件伤害、血量差及结束原因的差异均为 0。按目标统计的伤害事件合计 76,610 和 72,276，净血量损失 76,889 和 72,717。O2 倍率探针 14 组结果与 12 个拒绝用例均匹配。

## 其余回归与仍未闭合的项目

- [Release Core](regression.json)共 6,752 项通过，0 失败，0 跳过。逐项按测试名与结果的多重集对照 Q 的 TRX，原 6,747 项缺失 0，增加 5 项。
- 快照保留 Q1 的独立标记、组合外层及歧义拒绝。两份原始写入器各自编译。D10 32 例、F7 20 例的推进前、输入和推进后共 156 份文件，全部命中原 Q 摘要。两种标记均经恢复、推进和重捕获。第 1 帧的 10 种 D、6 种 F 和四种新旧版本组合共 240 例，全部命中两个各自独立的原始下一帧。组合仍限两个同步的独立会话。E20 两席共 64 帧和 A2 三组共 111 帧均命中旧摘要。
- [原生对照](native.json)复用 Q 已采的双席输入。D10 重新投影本机 2 条 882 帧和归档 16 条 9,584 帧，逐字节匹配。D10 两席各 441 行，至 t51 各核对 437 拍，另跑历史 13 例。首次探针缺少相对 docs 目录，恢复原目录层级后同一二进制通过。F7 38 局、25,232 拍、52 投、14 次重复捕获，含本机 370 双席和 36 局历史输入。当前写入器也通过这 38 局回滚，38 个原始存档摘要随标记变化。另核对原生 136 对共 77,630 帧。K2 原接口核对 28 组结算、2 组时序和 10 组防护。
- F3 至 F7 和 legacy 的六组旧格式日志与同机原版逐字节相同。保留新标记时，直接让旧 F3、F5 验证器比较新字节仍分别在 `Checkpoint repeat0/0`、`continuous replay authored0/0` 失败，均为帧 1 字节偏移 10 的格式变化。原断言保留。原生对照沿用[上轮的双格式方法](../integration-q/README.md)，没有用新字节覆盖原证据。
- 首轮 O2 通过后，在 `afcd14fa` 的隔离副本运行[完整 Python 套件与矩阵](python.json)。后续提交未改动导入器、原工具测试或矩阵源码。导入器 164 个模块 730 项全过，其他工具 27 个目录共 307 项，305 过、2 跳过。首次执行时两组嵌套目录及 Stage31 输入路径有误，用原目录与已核对的原输入重跑，未修改用例。补跑按测试名替换原跳过结果。
- 本机没有 Windows 目录符号链接创建权限。`R19C_DependencyAudit` 的原编译审计要求指定历史 HEAD。按原脚本从 Git 对象还原策略和域，连同 ZIP 和定义四份输入全部命中原指纹。在指定的 `aa8792bc` 单独执行 17/17 通过。在最终候选提供相同输入，16 过、1 跳过。历史结果单列。
- 5 包 14 行双策略矩阵仍为 5、5、4 行，缺口分别为 3,109、4,493、2,728。CSV 与原 Git 对象相同，14 行全部未闭合。沿用原包禁空防，蹲防没有替代空防。未处理[要求禁空防角色具备空防的历史外接断言](../integration-q/reactions.json)。
- Godot 默认 Debug 和五个验收开关组合构建均为 0 错误。首次编译保留 `BattleSimulation.SourceObjects.cs` 第 152 行已有 CS8602 警告。

## 最小复跑

在 D 盘准备三棵工作树，分别为主线 `$base`、Q `$q` 和当前候选 `$src`。为三者提供相同的本机 Terry 生成夹具。`$fixtures` 指向 O2 原始两份 C# 夹具的根，`$history` 包含原始回放，`$scratch` 为新的私有目录。完整测试还需[原 Q 的本机变量和输入](../integration-q/README.md)。保留原始历史，所有输出路径独立。先在 Q 上按[原始命令](../integration-q/replay.md)逐项复现，再在候选根执行下列检查。

~~~powershell
$proj = 'tests/BattleCore.Tests/BattleCore.Tests.csproj'
dotnet test $proj -c Release --filter "FullyQualifiedName~QAirCheckpointTests|FullyQualifiedName~Q2ReplayTests|FullyQualifiedName~QCheckpointTests"
foreach ($root in $base,$q,$src) {
    dotnet build "$root/core/BattleCore/BattleCore.csproj" -c Release
    if ($LASTEXITCODE) { throw "Core build failed" }
}
python -B tools/O2Replay/Audit/compare_k.py $base $q "$history/record.bin" "$scratch/raw-q"
if ($LASTEXITCODE -ne 2) { throw "Expected the Q state regression" }
python -B tools/O2Replay/Audit/compare_k.py $base $src "$history/record.bin" "$scratch/raw-q2"
if ($LASTEXITCODE) { throw "Raw K comparison failed" }
& ./tests/BalanceO/CompareOffline.ps1 -Source $src -Fixture $fixtures -History $history -Output "$scratch/trace"
dotnet run -c Release --project tools/RosterReplay/RosterReplay.csproj -- $src "$scratch/roster.bin" "$history/record.bin"
if ($LASTEXITCODE) { throw "K replay failed" }
dotnet run -c Release --project tests/BalanceO/BalanceO.csproj -- $src
dotnet test $proj -c Release
python -B tools/Q/compare.py --work "$scratch/wire" --reader core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll --program $env:R19_REAL_PROGRAM
python -B tools/R19E/literal_dispatch/snapshots.py . --a2
dotnet build NewKOF.csproj -c Debug
~~~

K 差分工具固定核对历史录制的 SHA-256。另行录制的原始字节仅用于定位差异。两边分别核对每个步骤哈希和文件尾，逐字段报告增加、删除和值变化。工具退出码 2 标识既有业务字段或对局结果变化。格式本身由原 O2 回放断言另行验证。[第一局输入与步骤摘要](k-first.json)直接摘自四份录制的 F0、F33、F34。
