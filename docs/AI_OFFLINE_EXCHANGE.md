# 离线 AI 交换 v1 验收

[CLI 与 C# 使用说明](../tools/AiExchange/README.md) · [合成测试摘要与 SHA-256](ai-offline-exchange/summary.json)

云端 Linux，.NET SDK 8.0.428，Release。基线 `2899adfc1c8d65d650cfbfb76583beedf6853039`，工具实现 `4fa6a186e0ead5f72c9a7b24997b4fec7c3d273b`。分支 `codex/external-ai-offline-exchange`。独立工程只向下引用 BattleCore。未修改核心、正式 AI、游戏入口、角色定义、训练场、历史回放器或网络配置。两个新增工程用 .gdignore 隔离。默认启动游戏不记录数据。

## 交换范围

- 只接收公开 Kai、Rei 的标准双席整场。规则、定义摘要、各层版本、输入位和可选 UTC 有效期有明确约束。没有有效期时仍核对版本和定义。代码升级后若回放有差异，拒绝导入。
- [AiInputSource](../core/BattleCore/AI/AiInputSource.cs) 的 History 最多 600 帧。新工具从 [MatchSession](../core/BattleCore/Match/MatchSession.cs) 成功提交的步骤取双席逻辑输入，覆盖换局和终局。可显式绑定本地 IInputSource 或处理已提交的连续记录。此轮全部使用合成输入。
- [训练录像库](../scripts/Game/TrainingRecordings.cs) 继续处理单席陪练动作。[O2](../tools/O2Replay/ReplayV29.cs) 继续核验旧协议。交换文件仅由新工具使用，两种单席投影只用于下游学习。模仿学习读取步进前观察和己方动作，强化学习另取同局后态、双方生命变化、局与场的终止标记和结果。没有奖励策略、模型训练、联网或后台采集。
- 不记录账号、设备、姓名或任意备注。输入习惯仍可能具有辨识性。散列不能认证样本来自某名玩家，导入也无法核实外部采集者的身份和日期。只提交源码、说明与合成结果摘要。样本、逐帧记录、历史二进制均留在提交之外。

## 本轮整场对照

P1 使用 Hard/Offensive，P2 使用 Expert/Defensive。镜像指同角色双席。每组单独运行 generate、verify、import，三次摘要相同，导入后整份文件与原件逐字节相同。表内每场只计一次。

| P1 / P2 | 秒 / 种子 | 比分 | 局 | 帧 | 事件 | 快照恢复次数 | 恢复后逐帧核对 |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: |
| Kai / Kai | 15 / 42 | 0–2 | 2 | 1,576 | 283 | 6 | 1,456 |
| Rei / Rei | 15 / 42 | 0–2 | 2 | 1,499 | 223 | 5 | 1,379 |
| Kai / Rei | 99 / 7 | 0–2 | 2 | 1,543 | 216 | 6 | 1,423 |
| Rei / Kai | 99 / 7 | 2–1 | 3 | 2,872 | 472 | 11 | 2,692 |
| 合计 | | | 9 | 7,490 | 1,194 | 28 | 6,950 |

完整重放逐帧匹配记录输入、独立重算的合成 AI 决策、步进前特征、步进后状态及事件摘要，再核对比分和场结果。恢复分支使用本机生成的检查点和两席策略快照，在下一切点或局末前逐帧比对输入、事件顺序、状态字节和策略状态。每局前 60 帧由完整重放覆盖，合计 540 帧，未计入恢复后帧数。恢复在单局内进行，主 MatchSession 负责跨局计分。

## 可复跑检查

在仓库根目录运行。两个 Python 脚本只用标准库，使用临时目录，退出时清理。

```bash
dotnet build tools/AiExchange -c Release -p:NuGetAudit=false
tool=tools/AiExchange/bin/Release/net8.0/AiExchange.dll
dotnet test tests/AiExchange.Tests -c Release -p:NuGetAudit=false
python3 -B tools/AiExchange/test_matches.py "$tool"
python3 -B tools/AiExchange/test_cli.py "$tool"
```

- 独立 xUnit 5/5，零跳过。覆盖镜像、双席视角及结算、重录、丢帧和尾部多帧、非法输入在提交前被拒绝、过期与规则边界。另用 InputBuffer 跨 5 局重新绑定，1,500 帧中立输入全部超时平局，重放一致。
- 四场对照脚本重新生成文件，用摘要中的整文件 SHA-256、比分和计数作断言。所有输入来自现有 AI 与固定种子。
- CLI 黑盒共 78 次调用。900 帧样本覆盖 8 次正常操作，含同种子重建和双席两类导出。6 次覆盖已有文件均拒绝。31 类异常文件各走 verify 与 import，共 62 次拒绝。另有 64 MiB 加 1 字节文件走 verify 与 export，均拒绝。检查错误码和输出完整性。多项反例重算了外层散列，仍因版本、规则、种子、定义、特征、时序、输入位、状态、事件或比分错误而失败。

## 历史回归

基线与候选分别运行以下定向测试，比较 TRX 中的用例名和结果。AiAudit 比较完整场景、定制场景和汇总，递归剔除波动的 elapsedMs、allocatedBytes、totalAllocatedBytes、allocatedMb、msPer1000Frames 和 kbPer1000Frames。

```bash
out=$(mktemp -d)
filter='FullyQualifiedName~.AiCommandPlannerTests|FullyQualifiedName~.AiControllerTests|FullyQualifiedName~.AiGeneralTests|FullyQualifiedName~.AiInputSourceTests|FullyQualifiedName~.AiIntegrationTests|FullyQualifiedName~.AiMatchDeterminismTests|FullyQualifiedName~.AiProfileTests|FullyQualifiedName~.Training|FullyQualifiedName~.MatchTests|FullyQualifiedName~.Input|FullyQualifiedName~.SnapshotImmutabilityTests|FullyQualifiedName~.Q2ReplayTests|FullyQualifiedName~.DeterminismTests'
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false --filter "$filter" --logger 'trx;LogFileName=core.trx' --results-directory "$out"
dotnet run --project tools/AiAudit -c Release -p:NuGetAudit=false -- --root . --out "$out/audit.json" --suite core
```

- 定向 Core 用例改动前后均 240/240，零跳过，名称和结果逐项一致。构建仍有既有 BattleSimulation.SourceObjects.cs 第 152 行 CS8602 警告。
- AiAudit 两次均完成 60 场、237,028 帧，其中 38 场 KO。另有 29 个定制场景、27,803 帧。剔除上述测量字段后结果相同。原 AI 仍有 58 次 invalidCommands，insufficientSuperAttempts 为 0。
- O2 实际复跑 CombatReplayN2 7,202 帧、CombatReplay 1,466 帧、RosterReplay 316,087 帧，共 324,755 帧。开关双跑只计一次。候选七个文件分别与本轮基线和留存的 Linux 历史参考逐字节相等。历史参考标记为 `eefc11b4f28fbb568abe7f22532ec3ec2baa989e`，roster.bin 对应 record.bin，检查点对照 n2-off.linux-lf。另存 CRLF 检查点比 LF 多 7,202 字节，只在将 CRLF 替换为 LF 后相等，不计作字节一致。
- O2 使用公开 L2 参考 `bed21022a4786cebeaf111be26eba8069a02910b` 的 TerryDemo.cs 等测试依赖。三个历史工程和 AiExchange 用同一个 CoreRoot、L2Root 和 ArtifactsPath 构建，Confirmations=false。对每份 NewKOF.BattleCore.dll 执行 cmp，一致。重新构建的 CLI 再生成 Kai 镜像也与表中原文件逐字节一致。历史测试依赖无需提供给交换工具。

本轮未跑全量 Core、依赖私有材料的冻结回放、Godot、Windows 显示或真人采集，未测训练效果、硬件或网络性能。验证范围仅为这里列出的离线数据通路与回归。
