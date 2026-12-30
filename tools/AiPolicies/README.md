# 两种离线策略基线

[数据集清单与分组](Recordings/DATASET.md) · [完整录制只读评价](Recordings/README.md) · [离线奖励分项账本](Rewards/README.md) · [伤害归因审计](Credit/README.md) · [v3 指令与课程](Edges/README.md) · [v2 泛化对照](Generalization/README.md) · [实验结果](../../docs/AI_POLICY_BASELINES.md) · [固定种子与测量](Experiment.cs) · [表学习与动作](Tables.cs) · [交换 v1](../AiExchange/README.md)

策略基线使用 .NET 8 和仓库内公开的 Kai、Rei。工具是独立进程，引用离线 AiExchange 与真实 BattleCore。完整录制评价另有公开示例白名单，只读指定文件或显式清单中的本地文件。没有模型下载、GPU 依赖、后台采集或正式 AI 接入。训练入口不接受文件作为训练集。

## 复跑

在仓库根目录运行。选择未同步的本地私有目录。已有模型及对局文件不会覆盖。训练、评估和单场命令的标准输出都是 JSON 摘要，命令行席位从 1 开始。

```bash
export DOTNET_PROCESSOR_COUNT=2 DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
x=tools/AiExchange/bin/Release/net8.0/AiExchange.dll
out=$(mktemp -d)
model="$out/local.aipolicy.json"
dotnet "$p" train "$model" > "$out/train.json"
dotnet "$p" evaluate "$model" > "$out/evaluate.json"
dotnet "$p" duration "$model" > "$out/duration.json"
dotnet "$p" duel "$model" reinforcement Kai 2 18001 "$out/duel.aix.jsonl"
dotnet "$x" verify "$out/duel.aix.jsonl"
dotnet "$x" export "$out/duel.aix.jsonl" reinforcement 2 "$out/rl.aisamples.jsonl"
python3 -B tools/AiPolicies/check_results.py "$model" "$out/train.json" "$out/evaluate.json" "$out/duration.json"
```

- `train NEW_MODEL` 使用内置训练划分，保存后从磁盘重新加载、规范化并比对模型字节。运行两次请使用不同的输出路径。
- `evaluate MODEL` 仅用留出种子。可用 `development MODEL` 对开发种子复跑相同流程。两者都检查模型在评估前后逐字节不变。评估会生成合成老师轨迹用于动作符合率，另外独立运行冻结策略的完整对战。
- `duration MODEL` 以种子 18001 和同一模型对照 5 秒与 15 秒局时，复跑原规则、模仿、强化三组各两个角色和两席。这是观察短局表现后增加的诊断，未计入留出评估。
- `duel MODEL MODE Kai|Rei 1|2 SEED NEW_EXCHANGE` 在指定席位运行所选策略，双方使用同一个角色。种子范围为 1 至 4294967295。除 head-to-head 外，对手均为原版 Expert/Defensive。模式见下表。
- 输入参数、模型或数据无效时退出 2，文件不可用或冲突时退出 3。工具复用 AiExchange 的本地路径检查和同目录临时文件写入逻辑。输出文件后缀已在 .gitignore 中排除。不要将模型、样本或逐帧记录加入版本库。

| MODE | 选定席位 |
| --- | --- |
| rules | 原版 Hard/Offensive |
| untrained | 全零 Q 表，取并列首项，始终中立 |
| random | 在七个动作中按固定伪随机流抽取，探索率 100% |
| majority | 模仿学习的未加权多数票对照 |
| imitation | 平衡攻击按键类别的模仿策略 |
| reinforcement | 训练后 Q 表，探索率 0 |
| head-to-head | 训练后 Q 表，另一席为平衡模仿策略 |

## 共享观测与约束

每场均为 60 Hz 标准 MatchSession，训练及常规评估为 5 秒一局，先胜两局或打满五局。决策只使用交换 v1 在步进前提供的观察。特征索引共有 144 格，依次区分己方角色、世界水平距离（分界 70、110、180，按 Q16.16 原值比较）、自身状态三类、对手状态三类和对手场上是否有飞行道具。具体枚举映射见 Features.Key。没有同帧对手输入、未来事件或奖励。规则 AI 仍使用自己的原始观察与策略。

[Arena](Arena.cs) 通过 AiInputSource 的 Prepare / Commit 事务写入低八位世界方向与按钮。每局的主随机流为 AiRandom.DeriveSeed(seed, 0, round, 0)，对手随机流再异或 0xA511E9B3。交换席位时补偿 AiInputSource 的 P2 异或，使随机流跟随角色职责。每场完整对局都必须通过交换格式的逐帧输入重放、事件与检查点摘要核验、比分结算及再编码字节比较。

内置老师用 Exchange.Generate。实验策略用内部 Exchange.Play，文件标记为 committed，v1 的 seed 为 null。记录只能说明双席提交了这些动作。复跑策略须另保留本地模型、模式、角色、席位与种子。恢复支路以本机生成的战斗快照重放提交动作，学习器与对手的决策状态没有中途存档。模型恢复和局中战斗恢复分开验证。

## 算法与限制

**模仿学习**使用两席 ImitationExample，将左朝向水平输入镜像归一为向右。每个特征格分别统计完整合法按键掩码的频率。未加权模型取众数。平衡模型将含攻击位的掩码计数乘以训练集中非攻击帧总数，其余乘以攻击帧总数。两者平票取数值最小掩码，未见状态输出中立。预测按实际朝向映射回世界坐标。连续保持按键可能不产生新的按下边沿，动作符合率按整帧掩码完全一致统计。

**强化学习**使用七个六帧动作，中立、前进、后退、蹲防、5C、5D 和 236A。5C 是 LightKick，5D 是 HeavyKick，236A 为下、下前、前加 LightPunch，随后松键。相对方向逐帧由 AiCommandPlanner.ToInput 解析。合法输入不保证动作能发动，硬直和指令识别仍由核心裁决。七个首帧掩码各异，可从提交轨迹还原所选动作，并逐帧核对整个动作块。

每轮训练先冻结表采集同角色双席对照。每场结束并通过导入核验后，从该席的 Reinforcement 投影按回合切分，每六帧一块，局末允许不足六帧。按整场逆序做一次离策略 Q 更新。每局终止均停止自举，平局亦同。规则如下。

```text
r = 造成的生命净减少量 − 己方生命净减少量 + 100 × 局结果 + 200 × 场结果
R = 当前块逐帧 r 之和
T = 1000 × R + (局末 ? 0 : trunc(9 × max Q(下一格, ·) / 10))
Q(当前格, 动作) += trunc((T − Q(当前格, 动作)) / 4)
```

结果从本席观察，胜为 1，负为 −1，平局或未结束为 0。Q 为千倍整数，除法向零截断，按动作块折扣 0.9，学习率 0.25。初始全零，取最大值时平票选首项。训练时用候选 AiPolicyState 携带探索随机数和块内动作编号。评估冻结已训练表。特征压缩、六帧粒度、固定对手和较短局时均限制结论外推。

[模型 v1](Model.cs) 只含两张输入掩码表与一张 Q 表，外层绑定版本和交换上下文摘要（两份定义、规则、核心与特征版本）。最大 1 MiB，读取时验证规范编码、维度、数值范围、合法动作、摘要和完整字节。更改特征、动作、奖励或训练约定须提升模型版本。散列不能证明来源或训练过程。命令只处理数据，不执行文件里的代码。
