# 离线策略对照 v2

[实验报告](../../../docs/AI_POLICY_GENERALIZATION.md) · [预先固定的划分](PLAN.md) · [v1 基线](../README.md)

本目录扩展原 AiPolicies 工具。只调用公开 Kai、Rei、原版规则 AI、BattleCore 和匿名交换 v1。训练不接受外部样本。模型只含数值表与格式信息。工具没有后台采集、对外通信或正式游戏接入。

## 从头复跑

在仓库根目录用 .NET 8 执行。Python 3 脚本只用标准库。建议使用本地私有临时目录，避免同步目录。输出需要新文件名。

```bash
set -eu
export DOTNET_PROCESSOR_COUNT=2 DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
x=tools/AiExchange/bin/Release/net8.0/AiExchange.dll
scripts=tools/AiPolicies/Generalization
out=$(mktemp -d)
v1="$out/control.aipolicy.json"
v2="$out/revised.aipolicy.json"
dotnet "$p" train "$v1" > "$out/control.json"
dotnet "$p" train-v2 "$v2" > "$out/train.json"
dotnet "$p" study-v2 "$v1" "$v2" development > "$out/dev.json"
dotnet "$p" study-v2 "$v1" "$v2" final > "$out/final.json"
python3 -B "$scripts/check_study.py" "$out/train.json" "$out/dev.json" "$out/final.json"
dotnet "$p" duel-v2 "$v1" "$v2" development 9 adaptive "$out/game.aix.jsonl"
dotnet "$x" verify "$out/game.aix.jsonl"
python3 -B "$scripts/test_exchange.py" "$p" "$x" "$v1" "$v2" "$out/dev.json"
dotnet test tests/AiPolicies.Tests -c Release -p:NuGetAudit=false
dotnet test tests/AiExchange.Tests -c Release -p:NuGetAudit=false
```

- `train-v2` 使用 v1 的两组训练种子，从头训练时序模仿与按恢复时机选招的 Q 表，保存后重新读取并比对。v1 模型由旧命令 `train` 生成，必须与已发表的 SHA-256 一致。
- `study-v2` 只读两个模型，按既定顺序生成全部老师轨迹和配对实战。先输出到本地文件，等待进程成功退出。检查脚本按键名排序、紧凑 JSON 规范化整份报告后计算摘要，包含每场真实交换文件的散列。检查脚本还核对赛程、各组计数、模型摘要及逐按键指标。
- `duel-v2` 按 `fixtures` 的 **零起算** 索引重跑单场。开发集 0–15，最终集 0–31。策略名依次为 imitation、temporal、reinforcement、adaptive。每份报告内席位从 1 开始。用于历史互通测试时，test_exchange.py 的第二个参数可指向独立旧版 AiExchange.dll。
- 对局仍写入 `committed` 类型的 v1 文件，不嵌入模型、种子或额外特征。复验输入、前态特征、后态及事件摘要、战斗检查点和终局后再比较完整字节。局中恢复使用记录输入。模型决策从场首重跑，未实现任意时刻恢复策略随机流。
- v2 文件上限为 1 MiB，绑定版本、两份公开角色定义、5 秒及 15 秒规则、核心及观察版本、时序分组。校验掩码、Q 值、访问次数、维度、摘要与规范字节。文件校验无法证明训练身份。退出码 2 表示无效请求或数据，3 表示文件不可用或已存在。

## 读结果

每组均保留原始观察与同帧预测的完整掩码相等数。每个方向与按钮分别统计 TP、FP、FN、TN。anyAttack 只要求该帧至少一个攻击位为真，具体按钮可能不一致。precision = TP / (TP + FP)，recall = TP / (TP + FN)，falsePositiveRate = FP / (FP + TN)。没有分母时记为 null。动作指标来自规则老师轨迹上的单席预测，模型只见步进前公开状态与自身预测历史。实战则由模型直接驱动自己的输入。

每组 results 与 fixtures 按序一一对应。outcome 为受测席胜 1、平 0、负 −1，dealt、taken 由每帧对方和己方生命净减少相加。diagnostics.starts 为核心 MoveStarted 按 MoveId 累加，hits 包括 Hit、ProjectileHit，blocked 包括 Blocked、ProjectileBlocked，throws 为 ThrowHit。只计来源是受测席的提交事件。起招不保证发射、命中或造成有效伤害。

Q 组 choices 顺序是中立、前走、后走、蹲防、5C、5D、236A。busyDecisions 记录旧模型在不可决策状态开始六帧动作的次数。extendedFrames 和 lateDamage 记录新模型每个动作从第七帧至下一次决策之间的帧数和造成的伤害。之前发出的飞行道具可能在此时命中，不能把时间归属等同于招式因果。模仿组没有动作块，相关统计保持零。
