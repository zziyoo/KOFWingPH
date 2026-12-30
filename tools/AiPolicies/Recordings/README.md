# 完整录制的离线评价 v1

[多场显式清单与索引](DATASET.md) · [单场实测和限制](../../../docs/AI_RECORDING_EVALUATION.md) · [原录制器](../../../docs/local-match-replay/README.md) · [奖励分项](../Rewards/README.md) · [旧交换 v1](../../AiExchange/README.md)

## 读取一个文件

仅使用自己有权处理的公开合成录制或已授权的脱敏文件。单场命令只读取点名的一个本地文件。工具不列目录、不监听、不保存样本、不上传、不调用模型，也不会接管游戏。请保护标准输出中的摘要和种子，它们可以用于识别相同的录制。下面的 `file` 必须明确指向一份合规的合成比赛文件。

```bash
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
file=/path/to/selected.nkmr
dotnet "$p" read-recording "$file"
dotnet "$p" read-recording "$file" tools/AiPolicies/Rewards/legacy-example.json
```

默认所有分项权重为 0。第二条调用仅演示显式选择已有的实验参数。返回一个 JSON 汇总，不打印目录、文件名、原始输入、逐帧轨迹或模型。参数、版本和复演错误退出 2，文件不可用退出 3，均不输出部分评价。训练库的 P2 片段、O2、网络封包及 AiExchange JSONL 不能送入此命令。旧 AiExchange 文件仍走 `reward-ledger`。

## 可复验的来源

- [文件解码和配置](../../../scripts/Game/LocalMatchFile.cs)与游戏共用。一次打开完成 NKMR v1、Core 23、60 Hz、BattleState 30、命名、长度、位域、连续帧号及尾校验验证。文件 SHA-256 覆盖同次读取的所有字节，含校验尾。配置 SHA-256 绑定规则、伤害种子、缓冲、角色战斗 JSON、受身帧、场地边界与出生位置。
- [public-examples/v1](RecordingProfile.cs) 限定双龙之塔 `wing-twin-dragon-tower`，固定世界边界 ±235，初距 ±70，最小间隔 60。仅接受内置的 SegmentedStrike、ContactGroupExample、R17EditorExample、Kai、Rei 和反射实验 Boost 的 Audit0、Audit1。角色 ID 相同但数据或配置不同也拒绝。不读取外部角色路径，不修改正式名单。非内置档案即使能被原游戏播放也会在此拒绝。
- [public-priority/v1](RecordingProfile.Priority.cs) 限定 [公开合成脚本](../../GodotUiAcceptance/projectile_match_ui.py) 的三组配置。固定顺序 ContactGroupExampleA、ContactGroupExampleB，场地 `compat-arena`，世界边界 ±250，出生 ±30。只允许 3／1、1／3、1／1 优先点，伤害种子 1337，先胜两局、最多五局、99 秒、角色默认输入缓冲。工具用随程序打包的公开定义重建战斗数据，校验完整配置摘要，拒绝同名变体、旁加载定义和其他配置。即使配置相同，也必须验证每一帧和整场。配置摘要不能证明录制来源或授权。详见[联合验证](../../../docs/AI_L8_PRIORITY.md)。
- 重建本地双人 MatchSession。每局从满血、承接上一局能量开始，按规则重新计时和初始化伤害随机状态。开场输入只预置双方的命令历史，不作为战斗步或奖励。KO 演出保留在提交序列内。每步先经 [LocalMatchTimeline](../../../scripts/Game/LocalMatchTimeline.cs) 校验比分、输入、事件和检查点摘要，再从独立状态复演，比较实际输入、事件、命中框、锚点、接触及完整检查点。每局首步、帧号为 300 的倍数及反射实体存续时从本机检查点重建副本。
- 只把校验通过的主序列送入既有信用审计和奖励账本。反射归属、打防、实扣与 KO 沿用原证据要求。无确定来源的扣血保留在 `UnassignedOutgoingDamage`，不能计成发动者的奖励。输入冲突沿用账本对**模拟实际输入**的定义。换局重建信用时钟，双方分开计分，回合内的分项键为逻辑帧号、席位、分项。末局终止和完整帧数均通过后才返回对象。
- NKMR 仅包含已写入本地录制器的双席提交。没有网络确认来源、设备时间、玩家身份、策略种子或动作标注。拒绝重复帧、缺帧、乱序和非完整比赛。若第三方伪造整场并重算全部合法见证，摘要仍不能证明它的作者、网络确认状态或授权。

## 进程内只读数据接口

```csharp
var match = RecordingEvaluation.Open(selectedPath);
RecordingReport summary = match.Evaluate();
foreach (RecordingSample row in match.Samples(0))
{
    var observation = row.Before;
    var submitted = row.Submitted;
    var effective = row.Effective;
    var next = row.After;
    var facts = row.Facts;
    var priority = row.Priority;
    // NKMR v1 没有标注。row.PlayerActionLabel 始终为 null。
}
```

引用 `tools/AiPolicies` 项目及 `NewKOF.AiPolicies` 命名空间。用文件 SHA-256、`Before.Round`（从 1 起）、`Before.Frame`（含开场偏移）和 `Seat`（0 或 1）标识一席的一步。多次读取相同文件或遍历同一序列得到相同键，下游跨文件集合须按键去重。输入为世界坐标方向和按键位，已做游戏映射，没有硬件键码。开场记录在 `OpeningInputs`，不得拼成奖励或训练步。演出时即使按键仍被按住，`Effective` 也可能为空，`InOutro` 取步前状态。

`Before` 和 `After` 复用 AiExchange 的席位视角，位置和速度为 Q16.16。两侧的检查点 SHA-256 及文件帧见证可供审计。终局步的 `After` 仍是该局最后状态，读到 `RoundEnded` 必须断开时序，`MatchEnded` 结束整场。`Facts` 为当前步该席的已证分项，`Ledger` 可复算任意合法实验权重。两个观察状态、引擎招式和物理按键都不能证明玩家意图。接口不向已有的带标签训练器提供样本。


## 优先点的逐席证据

`RecordingSample.Priority` 是另列的只读事实，旧档为空。对撞按两席各给一行，按文件、局号和 `EventId` 合计一次。反射只给接收实体的新主人一行。实体 ID 只在局内有效。用 `DefinitionSeat` 找原定义，用 `PreviousOwner` 找事件前的归属，`Seat` 表示本次对撞一方或成功接手的一方。`PointsBefore` 取实际余额，`PointsAfter` 为 null 代表被抵消。反射保留点数。报告的 `priority` 对象只给版本、对撞及改主次数和摘要，旧报告省略该字段。

[证据检查](../Credit/PriorityEvidence.cs)仅支持这些单段、恒速、每帧至多一对抵消的夹具。它核对真实发动、出生顺序、帧初占用、接触框和锚点、前后实体与余额。改主还要求可证按键消费、反射窗口、翻面和倍率。多配对、同实体改主当拍又对撞、无法证明的改主或分配等情况拒绝整份评价。已证改主只产生 `OwnershipChanges`，对撞不发奖励。单次接触的时间线弹在命中帧仍存在，需核对 `HasContact` 及唯一接触框，只有实扣守恒、归属可证时才计入对应伤害。防御硬直不当作削血，无法拆分的实扣仍计入受伤及未归因项。没有新增权重或玩家标签。
