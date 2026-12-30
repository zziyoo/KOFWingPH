# 飞行道具消散、L8 确认和完整录像

这条云端候选连接[已审核的单击消散](r17/PROJECTILE_REMOVAL_ANIMATIONS.md)与[完整录像和 L8 优先点](ROLLBACK_L8_PROJECTILE.md)。两边相对共同祖先各涉及 38、176 个路径，只有 `BattleSimulation.cs` 同名。自动合并能生成树，第一次编译报 CS7036。空场快速返回缺少 `ProjectileStep.Removals`。补入空值，保留反射检查及 Active 和 Recovery 两个可发射阶段。`SameIdUntilExit` 的收招补发仍能通过。

| 版本 | Git 对象 |
|---|---|
| 第一父，有限消散 | `76e9c9f235b6052c7ae13cbf81254ffd3325c638` |
| 第二父，录像和 L8 | `33662470f906e2d8c119e13955ca7cf54460f60c` |
| 共同祖先 | `e94c8ed0c61b7f5d1c333a8c74b4c7f12e586b9d` |
| 自动合并后、修复前的树 | `c01062562d7f5fd4dda9fcd80024e4a37a12f7a3` |

## 什么会进入录像

同拍出生并抵消时，两份战斗检查点中都找不到波。实际移除顺序、定义席、动作和最终位置由这一拍的 `BattleStepResult.ProjectileRemovals` 提供。

* 预测后缀可让人物提前进入受击姿势。[预测时钟](../core/BattleCore/Presentation/PredictedPoseTimeline.cs)只将姿势所需事件交给人物。它不会向消散时钟或录像发布预测结果。迟到输入让回滚会话从修正前帧重演，替换含移除提示的整个步骤。
* 按原有 L8 规则，双席输入齐全的连续帧才可提交。已知的对端校验值先比较。尚未抵达的校验可落后于提交，`ConfirmedFrame` 和 `VerifiedFrame` 有区别。后到的校验若冲突会报错，不能收回已显示的历史。独立复算模式在[表现队列排空前](../scripts/Netplay/BattleScene.Network.cs)还核对有序消散提示，空和无集合等价。普通客户端不从网络接收表现指令。
* 每个提交帧依次推进[画面时钟](../core/BattleCore/Presentation/ProjectileRemovalTimeline.cs)。`--projectile-box-audit` 下的 `ProjectileRemovalStep` 逐拍报告当前姿态，`ProjectileRemovalAudit` 只记录实际绘制采样。快进可以一次消费多拍，暂停可以重复绘制同一拍。换局清空时钟，作用域内按实体 ID 区分旧画面和新实体。残留画面不占用战斗实体、不接触、不支付。
* 首次负测删除提示后，[本地录像摘要](../scripts/Game/LocalMatchTimeline.cs)仍相同。现仅有提示时在该拍的 SHA-256 输入末尾加入 `PRM1` 和有序字段，包括 ID、定义席、类型、定点原始坐标、朝向、原因、飞行年龄、冻结标记、四个动作及各自时长。删除、重复、交换、改向、改龄和改时长均有负例。NKMR v1 文件只存原有输入和摘要，不反序列化消散指令。没有提示的帧连标记也不写。
* 网络 wire 3、回滚协议 2、`PRJ1` 的按 ID 非默认反射字段、默认无扩展哈希及战斗快照保持第二父规则。表现不进入网络摘要。恢复画面可从提示前重演，或使用同一历史分支的成对表现快照。单独战斗快照无法恢复已删除的图像。表现快照检查作用域、帧、下一 ID 与活实体冲突，不证明相同计数下的分支身份。F11 和 Home 均从头重演，本次没有新增任意跳转。

## 公开合成双席

[专项](../tests/BattleCore.Tests/RollbackContactTests.Removal.cs)用通用 CLI 编译公开源，经过两个真实 `MatchSession`、D2/W8 回滚会话、`DuelChannels` 和编解码的输入包、副本及校验包，与独立无预测模拟逐拍比对。两局一档，双方确认流分别接到测试录像观察器，保存、读回、重演两档并比较字节。正式房间没有新增录像功能。下表每一行分别由两个席位施放，计数为每档一侧的两局之和，F 从 0 开始。

| 场景 | 帧 | 消散姿态 | 事件 | 关键断言 |
|---|---:|---:|---:|---|
| 等优先抵消和防御修正 | 134 | 94 | 18 | 双方 F2 输入扣至 F10。预测 F8 命中及 F9 的 301 被撤销，实际 F7 出生即消、保留 300，F8、9 为 303。F28 防御延至 F36，预测 KO 撤销，35 血只扣 3，能量 50/28。F54 新 ID 4 存活时旧 ID 3 仍在显示，随后两条消散并存 |
| 2 点对 1 点 | 40 | 12 | 12 | 仅弱波出现 303，强波命中。F19 结束，可靠通道在 F4 起暂扣尾部，F2 输入直到 F10 到达。原件先到 F1，16 个副本核至 F17，最后两帧等可靠原件。完整可靠尾段到达才封局 |
| 寿终 | 124 | 22 | 16 | F31、32 的 ID 3 显示 302，下一拍清空 |
| 出界 | 124 | 10 | 10 | 高波 F36、37 的 ID 1 显示 302，下一拍清空 |

每个确认帧比对输入、实际执行输入、战斗检查点、事件、提示、接触框、锚点、分数、当前姿态及重复观察。每局事件 ID 和移除 ID 各只结算一次。另将 F7 错误哈希提前交给回滚会话，确认停在 F6，录像共 7 帧，消散时钟为空。这个反例与移除提示单独不一致分开检查。

## Godot 4.7.2 .NET 无头实测

[本地菜单](../tools/GodotUiAcceptance/removal_match_ui.py)在隔离的 Debug 副本上使用公开合成源 ZIP 和临时名单，走实际 F7、保存、F11 验证与屏幕回放流程。交换施放席，每档 2 局共 240 个提交帧。F29 双方出生抵消，F56 寿终，F79 命中，F80–82 显示命中消散。每局重置编号。每档录制、带 F3 暂停和 F10 单步的回看、Home 重启后切至 4 倍速，三遍各有 22 个相同逻辑姿态，分别采到 22、26、5 个可见精灵。复看共 960 帧，坐标、朝向、事件、生命、能量和摘要相符。结算时攻守生命 1000/960，能量 140/104。单独把临时角色 JSON 中 301 的时长从 3 改成 4，两席均在进入战斗前被 F11 配置校验拒绝。

| 文件 | 字节 | SHA-256 |
|---|---:|---|
| 首席 NKMR v1 | 9,946 | `3fe9b0da3d53fc8073f5587c2f9d153e45afba554393b055f47bd383176decbb` |
| 换席 NKMR v1 | 9,946 | `0c8d8516aa93e545d6c57316a77f5c0b4d52ca55302792e0fcff46cbabb237bf` |
| 本次本地菜单汇总，含构建摘要 | 1,513 | `42d10affde2a116639cb8177c52fa45b4e4f3c82754f4bfe31a471d4de78156e` |

[回环入口](../tools/GodotUiAcceptance/removal_loopback.py)只在临时工程编入[测试节点](../tools/GodotUiAcceptance/RemovalLoopback.cs)。同一 Godot 进程创建两份 BattleScene，一席走普通提交，另一席独立复算。`DuelPacket.Input/Hash` 经编码解码并在内存投递。两场间重置并交换施放席，F2 输入留至 F10，F32 防御留至 F40，包含重复投递及每拍两次运动绘制。实际只扣 3 血，撤销预测的 40 伤害。共 176 次客户端确认、6 批回滚、48 步重演，36 个逐拍姿态与 36 个实际精灵采样一一对应。两场末帧哈希为 `5E007B56EAE9AE3E` 与 `F8BCDB037F866BFC`。

另取同一段真实确认记录，从头交给刚复位的独立复算席，仅去掉 F7 两条消散。双方战斗哈希与事件相同，复算席能在排空 F7 队列前检出差异，最后展示帧为 F6。该失败实例随即丢弃。

**范围**　回环未连接正式房间，未走套接字、ENet、握手或跨进程。冗余传输、修复包与封局顺序在上面的 Core 用例独立检查。正式房间只准入既有预设，本次没有调整。显示证据是引擎内精灵可见性和图集加载，未采集硬件像素、音频或用户设备。未重跑旧 L8 双进程联线。

## 回归结果

* [离线对照](../tools/rollback_removal_gate.py)要求两个 Release TRX 均全绿，逐名保留第二父 1,026 个用例。候选 1,061 个通过，旧 8 份 NKMR 文件的 SHA-256 全部一致，覆盖收招反复发射、反射、迟到防御及命中组。22 个 L8 矩阵场景各局哈希及计数不变，104,824 次检查、5,184 个事件、3,762 个回滚批次、11,968 步重演。只拿旧报告、修改旧摘要和改动新消散计数的负测都被拒绝。
* 新增 8 档对照共 844 帧、112 个事件、276 个消散姿态，按单侧统计。将门禁输出中 `removal ` 开头的 8 行按 ASCII 排序，每行保留一个 LF，SHA-256 为 `52cb606fde50e19b38e2fa3cc82eee17b5594b3a12394a199d96881674e1c6e1`。各档内的双方文件逐字节相同。
* 导入专项 136 通过，5 个需要私有 D11 环境的用例跳过。`MechanicsRollback` 16 例通过，768 确认帧、232 步重演。N 的 1,466 帧和 N2 的 7,202 帧各自开关演出时钟，与留存 JSONL 逐字节一致。SHA-256 分别为 `90848509c9ad025e86f1398b612bf0a824d637009c6dac5239bf3ef3862625b5` 和 `4af9fe3433b6e8bb8bae7dd8f0dbe6a5ea56820c4e1ed519a475e6cb2333c538`。N2 的姿态文件和额外检查点也逐字节相同。

完整 Core 未全绿。按测试名、结果、重复次数和失败所缺路径对照第一父留存 TRX，原有 7,370 条结果全部保留。第一父缺少 8 份历史角色 JSON 引起的 100 项失败和 26 项跳过完全相同。联合候选多出的 184 项全部通过，其中包含本轮的 10 项新增测试。

| Release | 总计 | 通过 | 失败 | 跳过 |
|---|---:|---:|---:|---:|
| 第一父完整 Core | 7,370 | 7,244 | 100 | 26 |
| 候选完整 Core | 7,554 | 7,428 | 100 | 26 |
| 第二父联合门禁 | 1,026 | 1,026 | 0 | 0 |
| 候选联合门禁 | 1,061 | 1,061 | 0 | 0 |

## 复跑

Linux，.NET SDK 8.0.428，Python 3.10 以上和导入器依赖，Godot 4.7.2 .NET。`BASE` 为第二父干净工作树，当前目录为候选。保留 Q2 所用 `fd902324d49f0dffdced7578800fca804f4efe2c` Git 对象，按[仓库说明](integration-q/README.md)给两边准备同一份已忽略的 R19F 公开测试图，`atlas-000.png` 的 SHA-256 为 `f4486343a6061d19f30dcc7a582599c0bccf8b20bff1049defe2b6d4cdb9d5de`。本次第二父为临时归档，首次缺 Git 历史和测试图导致 3 项失败，提供原仓库 Git 上下文和同一份测试图后重新跑完。`GAME` 指向已构建并导入本候选资源的 Debug 工程，`GODOT` 指向 .NET 可执行文件。为回环临时构建准备好本地 NuGet 包缓存。

```bash
out=$(mktemp -d)
export NEWKOF_ROLLBACK_TRACE=1
cases='(FullyQualifiedName~.Duel|FullyQualifiedName~.Rollback|FullyQualifiedName~.FrozenReplayInput|FullyQualifiedName~Training|FullyQualifiedName~MoveList|FullyQualifiedName~R17CharacterIntegration|FullyQualifiedName~MainCancel|FullyQualifiedName~FrameData|FullyQualifiedName~LocalMatch|FullyQualifiedName~MatchTests|FullyQualifiedName~MatchDeterminism|FullyQualifiedName~BattleSession|FullyQualifiedName~Q2Replay|FullyQualifiedName~ContactGroup|FullyQualifiedName~ContactSegment|FullyQualifiedName~FighterDataTests|FullyQualifiedName~FighterAuthoringViewTests|FullyQualifiedName~BattleCheckpoint|FullyQualifiedName~Projectile|FullyQualifiedName~ReflectionHelper)&FullyQualifiedName!~.Stage33Mode2WaveTests.'
dotnet test "$BASE/tests/BattleCore.Tests" -c Release --filter "$cases" \
  --logger 'trx;LogFileName=parent.trx' --results-directory "$out"
dotnet test tests/BattleCore.Tests -c Release --filter "$cases" \
  --logger 'trx;LogFileName=candidate.trx' --results-directory "$out"
python3 -B tools/rollback_removal_gate.py "$out/parent.trx" "$out/candidate.trx"

PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_source_ir test_expressions test_air test_def_state_precedence test_air_equivalent_first_definition test_batch_import_audit \
  test_projectile_interactions test_projectile_audit test_projectile_timing test_projectile_counts test_projectile_count_history \
  test_projectile_priority test_priority_contact_integration test_projectile_p1 test_projectile_removal test_combat test_command_shot_source
python3 -B tools/GodotUiAcceptance/removal_match_ui.py \
  --godot "$GODOT" --project "$GAME" --out "$out/ui"
python3 -B tools/GodotUiAcceptance/removal_loopback.py \
  --binary "$GODOT" --project "$GAME"
dotnet run --project tests/MechanicsRollback -c Release
unset NEWKOF_ROLLBACK_TRACE
dotnet test tests/BattleCore.Tests -c Release --no-build \
  --logger 'trx;LogFileName=full.trx' --results-directory "$out"
```

N 和 N2 使用[既有流程](r17/PROJECTILE_REFLECT_CLASH.md)及 [L2 的两个编译输入](CONTACT_PROJECTILE_INTEGRATION.md#复跑)，本地副本与 `338caaad3128935817ea2b2597fe750ad1aa7d56` 核对时仅换行符不同。构建中仍可见既有的可空引用警告和 N2 的同名 TerryDemo 编译警告。相对修复前的自动合并树及第二父，`git diff --check` 均干净。相对第一父，第二父沿用 CRLF 的 `scripts/FighterVisual.cs` 有 31 处行尾提示，该文件逐字节保留第二父。

**未扩大导入范围**　未读取私有角色包，未重跑第一父的 76 项原生对照。保留原生寿终后仍可能攻击和维持防御距离的反例，继续要求已审核单击、显式零防御距离、有限且无判定的消散动作。正消散配置仍拒绝反射、普通打击消除、多击、动态参数和不明运动。没有模拟原生视觉残留占满投射物槽的情况。既有反射与优先点测试继续走原有配置。正式角色、名单、网络设置和正式包均未修改。
