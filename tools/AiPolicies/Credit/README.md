# 离线伤害归因审计

[结论和证据边界](../../../docs/AI_CREDIT_AUDIT.md) · [合成统计](../../../docs/ai-credit-audit/summary.json) · [v1 交换](../../AiExchange/README.md) · [v3 实验](../Edges/README.md)

另有独立的 [reflection-credit 合成反波审计](../../../docs/AI_REFLECTION_CREDIT.md)，不读取交换文件，也不运行策略。

下列入口仅需 .NET 8。两条命令都只向标准输出写一份汇总 JSON，无模型文件、帧序列、原始输入或个人标识。没有监听或录制设备的入口。公开角色只支持交换 v1 内置的 Kai 和 Rei。

```bash
set -eu
export DOTNET_PROCESSOR_COUNT=2 DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
x=tools/AiExchange/bin/Release/net8.0/AiExchange.dll
out=$(mktemp -d)
dotnet "$x" generate "$out/synthetic.aix.jsonl" --p1 Kai --p2 Rei --seconds 5 --seed 63501
dotnet "$p" audit-credit "$out/synthetic.aix.jsonl"
dotnet "$p" credit-control
```

- `audit-credit FILE` 只读一个本地的完整 v1 对局。支持规则 AI 生成文件和 committed 文件。沿用 64 MiB 上限、定义和规则校验、有效期、完整顺序、状态及事件摘要与终局重放。拒绝 URL、过期数据、旧版本或破损文件。无效数据退出 2，文件不可用退出 3，不写部分结果。正常退出 0 仍需要查看归因字段和 flags。
- `credit-control` 固定 52101、普通进攻对手、5 秒局时、空 v3 表、45% 探索参数和两种镜像角色换席。真实核心步进，不更新参数。只有这个入口能核对受测席的决策和动作块。其余席位以及外部交换文件一律没有可验证的策略块。
- `seats` 依次为 P1、P2。dealt 为对方实际扣血量。moveDamage、commandDamage、blockDamage 是依次收紧的子集，分别绑定到起招、已消费的按键、受控决策。projectileDamage 是可绑定起招的投射物伤害子集。unresolvedDamage 与 unassignedBlockDamage 分别是无法绑定到起招或策略块的扣血量。不要将这些相互重叠的字段相加。
- `flags` 按原因累计诊断出现次数，同一次缺证可触发多项。unprovenCommand 表示起招没有唯一按键证据。unprovenBirth、untrustedEntity、unprovenProjectileContact、missingClashPair 或反射等事件表示实体关联不足。unreconciledHealthOrContacts 表示同目标同帧扣血或接触冲突。unboundDamage 表示已知伤害没有可信起招。未知部分保留原始生命差，禁止将它算成已核实的延迟奖励。
- `replacements` 计一次同席旧实体离场同时新实体出生。expired 和 outOfBounds 分别计寿命耗尽及出界，liveAtEnd 为局末尚存。clashes 计可配对的对撞事件。restores 和 inFlightRestores 只计本次审计的额外检查点恢复，后者为恢复时存在投射物的子集。
- 对照中 exactDamage 只计跨块的已核实投射物伤害，exactTransfer 为按 v3 规则向发起块移回的金额，differentBlocks 为与旧法逐块比较的差异数。保留旧法用于比较。精确性只涉及伤害来源，50% 的分配比例属于实验选择。

## 从仓库根目录复验

延用上面的 DLL 路径。Python 3 仅用标准库。第二个参数可以指向旧版 AiExchange.dll。脚本只在私有临时目录生成合成对局，退出后清理。

```bash
dotnet test tests/AiPolicies.Tests -c Release -p:NuGetAudit=false
dotnet test tests/AiExchange.Tests -c Release -p:NuGetAudit=false
python3 -B tools/AiPolicies/Credit/test_cli.py "$p" "$x"
python3 -B tools/AiPolicies/Credit/check_credit.py "$p" "$x"
```

第一个脚本验证确定性、文件只读及异常拒绝。第二个脚本从冻结的 v1 规则、种子和阵容重新生成四个合成文件，先与历史 SHA-256 核对，再复算全部汇总和固定对照。历史统计不作为战斗输入。
