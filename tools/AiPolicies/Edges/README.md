# 完整指令模仿与多对手课程

[实验报告](../../../docs/AI_POLICY_EDGES.md) · [预先冻结的赛程](PLAN.md) · [v2 说明](../Generalization/README.md) · [交换 v1](../../AiExchange/README.md)

这个入口只在离线工具里使用公开 Kai、Rei 与 BattleCore。训练只接受新模型的保存路径，老师和对手由原版规则 AI 在进程内生成。没有真人采集、上传或游戏接入。模型和交换文件请保存在未同步的私有临时目录。

## 复跑

在仓库根目录使用 .NET 8 和 Python 3 标准库。模型和交换文件要求使用新文件名。最终留出复跑只用于核对公开结果，以后调参需要另设留出组。

```bash
set -eu
export DOTNET_PROCESSOR_COUNT=2 DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
x=tools/AiExchange/bin/Release/net8.0/AiExchange.dll
scripts=tools/AiPolicies/Generalization
out=$(mktemp -d)
v2="$out/control.aipolicy.json"
v3="$out/new.aipolicy.json"
dotnet "$p" train-v2 "$v2" > "$out/control.json"
dotnet "$p" train-v3 "$v3" > "$out/train.json"
dotnet "$p" study-v3 "$v2" "$v3" development > "$out/dev.json"
dotnet "$p" study-v3 "$v2" "$v3" final > "$out/final.json"
python3 -B "$scripts/check_study.py" --v3 "$out/train.json" "$out/dev.json" "$out/final.json"
python3 -B "$scripts/test_exchange.py" --v3 "$p" "$x" "$v2" "$v3" "$out/dev.json"
dotnet "$p" duel-v3 "$v2" "$v3" development 3 curriculum "$out/game.aix.jsonl"
dotnet "$x" verify "$out/game.aix.jsonl"
dotnet test tests/AiPolicies.Tests -c Release -p:NuGetAudit=false
dotnet test tests/AiExchange.Tests -c Release -p:NuGetAudit=false
```

- `train-v3` 依次运行 16 场合成老师和 32 场 Q 训练。文件保存后重读，核对规范字节。v3 文件上限 1 MiB，绑定规则、公开定义、观察版本、动作顺序与策略版本。拒绝维度、范围、摘要或规范字节不符的文件。摘要只能核对内容。实验还会核对固定 v2 对照文件的 SHA-256。
- `study-v3` 加载两代模型，按赛程对照 temporal 与 commands、adaptive 与 curriculum。结果不参与学习，结束时核对模型未变化。检查脚本验证分组、配对席位、训练与决策计数，再与已发布汇总比较。完整本地报告的规范摘要覆盖所有对局结果及对应交换文件摘要。
- `duel-v3` 用上列任一策略和 fixtures 的零起算索引重建一场。开发组 0–15，最终组 0–31。报告内席位从 1 开始。输出仍是 v1 committed 对局。检查脚本的 reader 可替换为独立旧版本 AiExchange.dll。旧命令和脚本默认参数保留。退出码 2 表示参数或内容不合法，3 表示文件不可用或目标已存在。
- 快照恢复检验的是核心状态和已提交输入的重演。策略的随机流和动作记忆从场首重建。尚不支持在任意核心快照上直接恢复策略决策。

## 读数

`agreement` 使用老师轨迹上的步进前观察。levels 比较完整按键，edges 只比较四个攻击键的上升沿。anyAttack 只表示同帧有攻击，具体键可能不同。按键的精确率、召回率、误报率分别为 TP/(TP+FP)、TP/(TP+FN)、FP/(FP+TN)，分母为零时为 null。presses 的 heldFrames 表示有攻击键且没有新攻击边沿的帧，multiButtonFrames 表示同时有多个攻击键，shortGapFrames 表示同席同局相邻攻击上升沿相隔不足 6 帧。跨键也计，和弦只算一个边沿帧。换局重置。

实战结果按模型所在席计算。diagnostics.starts 是真实 MoveStarted 事件。hits 计 Hit 和 ProjectileHit，throws 单列 ThrowHit。实际伤害取每帧生命减少量。旧 Q 的七项动作和延长帧诊断在 diagnostics 中，新 Q 的十项动作与延迟诊断在 coverage 中，顺序见训练报告 actions。support 按各自实战轨迹列出训练已访问的不同状态动作格、评估可选格、交集、决策总数、未见状态及未见选中格的决策次数。不同表的行定义和轨迹均有差异。

在 Q 训练时才更新参数。评估的 coverage 复算同一归因规则用于统计，transferred 表示假如训练时会移交的奖励。pastSixFrames 按当前动作块经过的时间统计，acrossBlocks 按发射块和命中块是否不同统计，二者可能重叠。火球只在发射、数量变化与命中伤害均可核对时关联，延迟从首次观察到生成的那一步起算。
