# 离线奖励分项账本 v1

[本轮实测](../../../docs/AI_REWARD_LEDGER.md) · [实扣与返弹证据](../../../docs/AI_REFLECTION_CREDIT.md) · [交换 v1](../../AiExchange/README.md)

账本只消费已验证的双席轨迹。先确定每帧发生的事实，再用同一组显式实验权重分别计算两席分数。**默认所有权重为零。** 工具没有设备监听、联网、模型更新或正式游戏接入。

## 命令行

在仓库根目录用 .NET 8 运行。首条入口使用内置的公开合成角色和固定脚本。第二条只读完整的本地 v1 交换文件。两者均将汇总 JSON 写到标准输出。

```bash
set -eu
export DOTNET_PROCESSOR_COUNT=2 DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
x=tools/AiExchange/bin/Release/net8.0/AiExchange.dll
w=tools/AiPolicies/Rewards/legacy-example.json
dotnet "$p" reward-study
dotnet "$p" reward-study "$w"
out=$(mktemp -d)
dotnet "$x" generate "$out/duel.aix.jsonl" --p1 Kai --p2 Rei --seconds 5 --seed 63501
dotnet "$p" reward-ledger "$out/duel.aix.jsonl"
dotnet "$p" reward-ledger "$out/duel.aix.jsonl" "$w"
```

配置仅支持两个顶层字段。version 必须为整数 1，weights 是区分大小写的分项字典。每项允许 −1000 至 1000 的整数，遗漏项为 0。配置上限 4096 字节。重复项、未定义项、非整数及不支持的版本均拒绝。权重归一到固定分项顺序，JSON 空白和字段顺序不影响配置摘要。参数、格式或重放不合法时退出 2，文件不可用时退出 3，不输出部分评价。

```json
{"version":1,"weights":{"OrdinaryDamage":1,"ReturnDamage":1,"Taken":-1}}
```

[旧式对照配置](legacy-example.json) 额外加入回合和比赛净结果，供验证旧 v3 公式。只有全部实扣都能证明来源时，才可预期与旧公式一致。没有采用旧训练的跨动作块转移。任何分项的单位都可以独立加权，组合命中、伤害、KO、回合和比赛项会叠加。选择系数及其玩法影响留给后续实验。

## 证据与单位

| 项 | 每席计量 |
|---|---|
| OrdinaryDamage | 实际支付帧已绑定发动动作的非返弹损血，包含有证据的削血 |
| ReturnDamage | 已确认的同 ID 反射或独立返弹实扣。只记最后有效反射者，不再计入 OrdinaryDamage |
| Taken | 本席生命减少，包括无法绑定对方发动动作的损血 |
| HitContacts | 本席发出的 Hit、ThrowHit、ProjectileHit 次数。接触可先于支付或因终局未支付 |
| Guards | 本席收到的 Blocked、ProjectileBlocked 事件数。防御硬直帧数不作为伤害 |
| OwnershipChanges | 本席通过完整在途状态确认的同实体改主次数。换 ID 的 Helper、同帧消失均不计 |
| Knockouts、KnockedOut | 本席单方 KO 对手或被 KO 的次数。核对终局状态与事件 |
| DoubleKO | 同帧双倒时双方各 1，两席单方 KO 项均为 0 |
| RoundResult、MatchResult | 只有回合、比赛实际结束才按本席胜负记 +1、−1，平局记 0。超时可胜负，不能充当 KO |
| DirectionConflicts | 原始绝对方向同时出现左右或上下的帧数，两轴同时冲突也只记 1。核心左右归中、上下取上。无法据此判定意图 |
| FrozenFrames、UnfrozenFrames | 步进前本席存在命中停顿、受 SuperPause 冻结或处于全局脚本暂停时记冻结，否则记未冻结。两项之和等于确认逻辑帧数。未冻结不保证可以出招 |

每条线的 points 为 units 乘 weight，score 为逐项求和，使用有溢出检查的 64 位整数。每个受击席独立对账。同帧互中保留两个方向的伤害。对手的 Taken 等于本席两种已归因伤害加 unassignedOutgoingDamage。未归因项保留原值，无法按进攻来源加权。responsesWithoutConfirmedTurn 统计反射事件中未确认原 ID 持续改主的部分，包括单独生成的返弹。diagnostics 沿用原审计的原因计数，一次缺证可能有多个标记。零分不保证证据完备。

交换文件沿用 [Exchange.Import](../../AiExchange/Exchange.cs) 与 [CreditAudit](../Credit/CreditAudit.cs) 的版本、角色、规则、有效期、种子、输入和逐帧核验。种子局允许 0xff 内的位，committed 允许 0x1ff 内的位。非法位、序列缺口、伪造摘要及未完成比赛直接拒绝。合法按键没有起招可能源于缓冲、冻结或输入持续，invalidActionIntent 保持 unknown。playerActionLabels 保持 unavailable。文件不包含玩家意图、动作块或策略决策编号，不生成这些标签，也不把历史输入自动送给模仿学习。

## 离线接口

独立 .NET 项目可引用 AiPolicies.csproj。RewardLedger.ReadExchange 接受 v1 字节，ReadMatch 接受已有 VerifiedMatch 并在评价前重新验证。Facts 为只读的非零分项，Round 从 1 开始，Frame 从 0 开始，Seat 为 0 或 1。每席每帧至少有一个时钟分项。按这些键与既有 ITransitionSource 的 Observation 对齐即可逐帧复算，不会创建新的录像格式或动作标签。

```csharp
var ledger = RewardLedger.ReadMatch(verifiedMatch);
var weights = new RewardWeights((RewardTerm.ReturnDamage, 1), (RewardTerm.Taken, -1));
var zero = ledger.Evaluate();
var experiment = ledger.Evaluate(weights);
var byFrame = ledger.Facts.ToLookup(f => (f.Round, f.Frame, f.Seat));
long points = byFrame[(1, 0, 0)].Sum(f => f.Points(weights));
```

完整交换的 source.sha256 是文件字节摘要，setupSha256 是规范化头部摘要，涵盖定义、规则及版本。保留实际 policySeed 和 damageSeed。committed 没有策略种子。脚本场景不使用随机策略，两个种子为 null，初始随机状态由初态摘要覆盖。场景设置摘要包含版本、场景名、初态检查点摘要与双方角色定义，轨迹摘要依次纳入输入、状态、事件、接触框和事件锚点。evidenceSha256 固定来源、分项序列和未归因信息，weightsSha256 单独固定实验配置，evaluationSha256 绑定前两者及双席结果。比较时使用同一账本、核心与状态版本。这些摘要用于复算一致性检查，不能证明日志由真实玩家产生。
