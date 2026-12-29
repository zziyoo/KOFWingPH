# 本地 AI 对战样本交换

这是独立的 .NET 8 命令行工具和可引用的 C# 接口。只运行公开 Kai、Rei 的普通双席对局。无需 Godot、私有资源、训练录像库或联网服务。游戏没有引用该工具，不启动后台采集。两个学习接口只提供数据，没有训练、模型载入或正式 AI 替换。

[复验结果与限制](../../docs/AI_OFFLINE_EXCHANGE.md) · [数据类型](Samples.cs) · [导入与恢复](Exchange.cs) · [格式检查](Wire.cs)

## 生成、导入和导出

从仓库根目录运行。下面的 Linux 示例使用新的本地私有目录。选择本地磁盘，避免同步目录和网络挂载。输出文件必须不存在。

```bash
dotnet build tools/AiExchange -c Release -p:NuGetAudit=false
tool=tools/AiExchange/bin/Release/net8.0/AiExchange.dll
out=$(mktemp -d)
dotnet "$tool" generate "$out/match.aix.jsonl" --p1 Kai --p2 Kai --seed 42 --seconds 15
dotnet "$tool" verify "$out/match.aix.jsonl"
dotnet "$tool" import "$out/match.aix.jsonl" "$out/verified.aix.jsonl"
cmp "$out/match.aix.jsonl" "$out/verified.aix.jsonl"
dotnet "$tool" export "$out/verified.aix.jsonl" imitation 1 "$out/p1.aisamples.jsonl"
dotnet "$tool" export "$out/verified.aix.jsonl" reinforcement 2 "$out/p2.aisamples.jsonl"
```

- `generate` 默认 Kai 镜像、种子 42、每局 15 秒。可指定 Kai 或 Rei，非零 uint32 种子，5、15 或 99 秒。可选 `--valid-through YYYY-MM-DD` 允许使用到该 UTC 日期当日结束。省略时不设日期期限，版本、规则和定义匹配检查始终生效。
- `verify` 只复验。`import` 从头复验再输出同一规范文件，不注册到游戏。两者都逐帧重演。原件不变，失败不发布目标文件。
- `export` 先整场复验，再将指定席位的样本逐行输出。CLI 席位 1/2 对应 C# 中的 0/1。学习样本只有单席投影，不能反向当成交换文件或训练场槽位。
- 正常退出为 0，标准输出仅有计数与比分摘要。参数或数据拒绝为 2，文件不可用或同名冲突为 3。输出在同目录创建临时文件，完成后以不覆盖方式移动，Linux 新文件仅当前用户可读写。临时文件发生异常时清理。
- 文件无姓名、账号、主机信息、设备按键、文件路径、自由文本或开始时间。只保存逻辑动作和有限对局信息。操作习惯仍可能有辨识性，种子请用实验值。工具不提供身份认证、加密或自动删除。散列可检测内容变化，不能证明来源、授权或采集日期。请只在获授权的本地环境中处理真实记录。建议保留上述两个已忽略的文件后缀。

## 使用已有输入接口

`Exchange.Capture(duel, sourceForRound)` 显式运行离线对局。每回合按 1 起算的局号请求新的两席 `IInputSource`，经核心的 Prepare / Commit 事务读取。下面以每局中立输入演示，不会读取硬件。

```csharp
using NewKOF.AiExchange;
using NewKOF.BattleCore.Input;

var duel = new Duel("Kai", "Rei", Seconds: 5);
var capture = Exchange.Capture(duel, round => new InputBuffer());
var replay = Exchange.Import(capture.Encode());
IImitationSource imitation = replay;
ITransitionSource reinforcement = replay;
var examples = imitation.Imitation(0);
var transitions = reinforcement.Reinforcement(1);
```

已有提交日志可用 `Exchange.Record(duel, IEnumerable<CommittedInput>)`。调用端须逐次取成功步进后的 `CurrentRound.LastCommittedStep.Input` 和实际局号，按 R1 F0 起连续提供到整场终局。接口在指定规则下重新模拟。没有对原采集环境的外部认证。切勿读取 Prepare 候选、AI 替换前的 RoundInputBuffer，或把最近 600 帧的 AiInputSource.History 当整场。训练场 TrainingRecordings 的 8 个槽位由 DummyRecorder 处理单席、朝向、延迟和循环，工具不读写或自动转换它们。O2 ReplayV29 仍只负责历史核验。

## 交换格式 v1

每场一份规范 UTF-8 JSONL，无 BOM，LF 结尾，无空行和多余空白。字段顺序、大小写、转义和数值写法由 C# DTO 与 System.Text.Json 的 camelCase 写端固定。最大 64 MiB，单行 2,048 字节，深度 8。逐行反序列化后要求重编码字节相同，拒绝重复键、未知字段、缺字段或隐式默认值。每场最多 5 × 99 × 60 帧，实际还按选定秒数及终局检查。只允许完整对局。

| 行 | 内容和校验 |
| --- | --- |
| 首行 | 格式 NewKOF.AiExchange、版本 1、Core 23、状态 30、策略快照 2、特征 1、60 Hz、双方定义 ID 与 UTF-8 文本统一 LF 的 SHA-256、规则、采集模式、种子及可选期限。与本地重建的完整头比较。只解析程序内嵌的两份公开定义，不按外部 ID 打开文件。 |
| 逐帧 | round 从 1 开始，input.frame 每局从 0 开始。player1 和 player2 是同一逻辑帧实际提交的世界方向位掩码。before 为步进前观测，events 为本帧事件数。stateSha256 对步进后 BattleCheckpoint.Write 的完整字节取摘要，eventSha256 对该帧顺序事件列表的规范 JSON 取摘要。 |
| 末行 | result 含局数、比分、MatchOutcome、总帧数、事件数、恢复次数和恢复后核对帧数。sha256 覆盖首行及所有逐帧行的原始字节，包括每行 LF。末行的结果单独与重算结果逐项比对。 |

规则使用 MatchSession 标准场地和开局，启用计时，先胜 2 局，最多 5 局。未启用训练、终局演出、特殊恢复规则或源对象扩展。AI 源为 Hard/Offensive 对 Expert/Defensive。每局种子按 `AiRandom.DeriveSeed(seed, 0, round, 0)` 计算，P2 由 AiInputSource 再异或 `0xA511E9B3`。伤害脚本保留默认种子 1337。外部已提交输入标为 committed，AI 种子必须为空。Bits 由低到高依次为上、下、左、右、轻拳、重拳、轻脚、重脚。已有逻辑输入额外允许第 8 位 Taunt。内置策略限低 8 位。拒绝 Start、SourceC、SourceZ 及更高位。

导入的主路径只喂入文件里的双席 FrameInput。内置 AI 对局同时从种子重新做出逐帧决策并校验。每局 F60 和后续正 300 的倍数处从本机重演状态生成可信 BattleCheckpoint，读回并核对字节。独立 BattleSession 以相同的局号和比分上下文推进到下一切点或终局。合成对局还从双方完整的内存 AiPolicyState 恢复计划、观察历史和随机状态，每步比较决策、策略状态、事件序列及权威状态字节。外部来源的恢复分支继续喂入记录动作。跨局计分由主 MatchSession 完成。没有解析外部任意快照，也没有把模型或策略内部状态写入文件。

## 两条数据路径

两者均使用步进前的单席观察，含局号、帧号、剩余帧数和 self/opponent 的角色、胜局、生命、能量、位置、速度、朝向、公开逻辑状态、顿帧和场上飞行道具数。坐标和速度保留 Q16.16 原值，除以 65536 得世界单位，速度单位为每逻辑帧。仅交换己方与对手的视角，左右输入不翻转。不提供对手当帧动作、识别缓冲、蓄力、未来计划、随机流或完整权威快照。

- 模仿学习的 `IImitationSource` 仅输出 observation 与本席 action。禁止把交换文件的双席输入、后态摘要或结果直接拼进特征。
- 强化学习的 `ITransitionSource` 增加同局的下一状态 next、双方生命净减少量 dealt/taken、roundEnded、matchEnded、核心 RoundEndReason、己方视角的局及场结果。胜、负、平分别为 +1、−1、0，未结束时也为 0，必须同时读取边界标志。终局 next 指本局末态，不能跨局拼接。奖励函数与训练策略由后续消费者选择。
