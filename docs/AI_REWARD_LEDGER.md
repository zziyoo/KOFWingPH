# 离线奖励分项账本 v1 验收

[接口、参数与用法](../tools/AiPolicies/Rewards/README.md) · [合成测试摘要](ai-reward-ledger/summary.json) · [归因父提交报告](AI_REFLECTION_CREDIT.md)

唯一父提交 `dafb3bf7ad11ef0be07bea7f5e9d643a673c1232`。本轮在独立离线工具中增加 14 个分项与双席复算接口。正式 AI、核心、角色准入、交换协议和旧训练代码保持原样。没有训练、采集、上传样本或开放新角色。实验参数默认全零，报告中的非零分数只用于核对旧公式或构造能区分错误的测试。

## 账本的证据边界

原有的 Tables、Weights 和 Curriculum 按生命差、回合和比赛结果生成固定奖励，BlockTrace 验证受控策略的动作块。CreditAudit 已有完整交换校验和实扣归因。这里直接复用其重放、接触及返弹核验，在每一帧提交时读取新增的已归因伤害、返弹凭据及各席确认改主次数。既有命令保持旧输出。账本不接受外部事件列表或自行标注的动作编号。

[事实构建](../tools/AiPolicies/Rewards/RewardBuilder.cs)按回合、帧、席位和分项记录非零单位。[评价接口](../tools/AiPolicies/Rewards/RewardLedger.cs)对同一只读账本重复应用权重。每席每个确认帧只计一次时钟，冻结与未冻结互斥。击中、防御、实扣与终局分开统计。未证明来源的生命差保留为受击方损血和未归因金额，不能给进攻动作加分。方向冲突只反映按键电平，无法证明失误。旧文件不提供玩家动作标签，不能用于推断操作意图或分配动作块奖励。

## 受控反例与复算

[内置场景](../tools/AiPolicies/Rewards/RewardStudy.cs)共 17 个，924 个确认帧。沿用 13 个公开 R17 合成场景，新增互中、双 KO、近战防御和方向冲突。逐帧从检查点独立步进，对照状态、实际输入、事件、接触框和锚点。脚本场景没有策略随机种子。终局之外的片段不推断整场胜负。

| 真实核心路径 | 验收结果 |
|---|---|
| 普通互中 | F1 两席分别实扣对方 37、53，F2 至 F5 双方冻结，各有 4 个冻结和 4 个未冻结帧 |
| 低血互中 | 实扣 17、23，双方各记一次双 KO，各自单方 KO 与回合净胜均为 0 |
| 打防 | 近战防御和反射后防御各记一次防住，均无伤害。防御硬直没有记成生命差 |
| 镜像和二次反射 | 增强波和镜像各支付 60，席位互换。二次改主后分别按最后窗口支付 40、50，原发射动作不再计伤害 |
| 反波后 KO | 仅计实际剩余 35 点，胜负和单方 KO 各按真实终局记录 |
| 反射后同帧抵消 | 有反射事件，缺少改主后的在途实体，记录未确认响应，无改主分或伤害分 |
| 独立 Helper 探针 | 另在测试链接中覆盖双席、致死和取消支付。F43 接触，F44 才付 111 或 100。接触即超时的 111 点未付。另一枚波先击倒反射者时，返弹消失，多弹来招的 40 点保留未归因 |
| 无效证据 | 非法位、断帧、重复入账、接触框被删除均拒绝。原始左右或上下冲突各记录一帧，未虚构玩家错误标签 |

[迟到输入测试](../tests/AiPolicies.Tests/LateInputsTests.cs)采用核心实步和最多 8 帧的未确认后缀。预测席用中立输入，收到不同实值时从变更帧前的实际检查点重新模拟。只有确认轨迹通过与直跑逐帧对照后才建账。相同重复确认仅计诊断，已确认冲突、改动本地样本、越窗、跳帧和未决后缀拒绝。额外验证迟到防御撤销预测 KO、提前终局截去未发生的后续帧。

| 迟到组 | 重演步数 | 重复确认 |
|---|---:|---:|
| 反射与镜像 | 8 + 8 | 8 + 8 |
| 双席互中 | 8 | 8 |
| 双 KO | 2 | 2 |
| 持续防御 | 36 | 8 |
| 合计 | 62 | 34 |

持续防御连续修正 8 至 1 帧的剩余预测，故有 36 次重演。五组校正后的事实序列及评价摘要与各自直跑相同。使用当前父提交具备的离线检查点流程，未引入 L8 分支、网络会话或更改输入延迟。

## 历史输入验证

按原公开 SHA-256 核对四份已有合成交换文件，使用[显式对照配置](../tools/AiPolicies/Rewards/legacy-example.json)评价。独立脚本从旧实扣汇总、回合胜场和比赛结果计算预期总分，对所有分项独立复核乘积、求和、损血守恒和时钟分区。以下均为旧合成对局，不作为训练样本或强度评测。

| v1 组合 | 种子 | 帧 | P1 分 | P2 分 |
|---|---:|---:|---:|---:|
| Kai / Kai | 42 | 1,576 | −1,490 | 1,490 |
| Kai / Rei | 7 | 1,543 | −1,920 | 1,920 |
| Rei / Kai | 7 | 2,872 | 60 | −60 |
| Rei / Rei | 42 | 1,499 | −1,610 | 1,610 |

四份共 7,490 帧，原始合成档和临时独立重建档分别运行检查脚本，输出摘要逐字节一致。全部实扣已证实，未归因金额为 0。另以种子 63501 的 5 秒 Kai / Rei 合成对局验证每席每帧的账本分数与既有 Transition 逐项计算一致。使用真实提交格式的中立输入合成五个平局，1,500 帧没有策略种子、角色决策标签或 KO。新 CLI 拒绝 5 个重算摘要的破损文件、5 个非法配置及 2 个错误路径。默认与显式参数得到相同事实摘要，参数与评价摘要分别记录。

## 复跑和历史回归

云端 Linux，.NET SDK 8.0.428，Release。仓库根目录执行以下命令即可复算新验收摘要。旧合成输入在临时目录独立生成并核对已知 SHA-256，输出只包含统计和摘要。

```bash
set -eu
export DOTNET_PROCESSOR_COUNT=2 DOTNET_CLI_TELEMETRY_OPTOUT=1
out=$(mktemp -d)
dotnet test tests/AiPolicies.Tests -c Release -p:NuGetAudit=false
dotnet test tests/AiExchange.Tests -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
x=tools/AiExchange/bin/Release/net8.0/AiExchange.dll
python3 -B tools/AiPolicies/Rewards/check_rewards.py "$p" "$x" > "$out/summary.json"
cmp docs/ai-reward-ledger/summary.json "$out/summary.json"
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false -p:WithCreditAudit=true \
  -p:ArtifactsPath="$out/helper" \
  --filter 'FullyQualifiedName~ProjectileReflectClashTests|FullyQualifiedName~ProjectileMatchReplayTests|FullyQualifiedName~R17ProjectileInteractionTests|FullyQualifiedName~FighterBalanceEntityTests|FullyQualifiedName~ReflectionHelperTests'
```

| 本轮执行 | 结果 |
|---|---|
| AiPolicies.Tests | 96/96，原 72 项保持，新增 24 项 |
| 反波与 Helper | 140/140。为原有 6 条真实路径增加账本断言，未改变正式加载入口 |
| AiExchange 与旧 CLI | 5/5 及 78 次调用通过。旧审计 4 局 2,700 帧共 8 次复算，拒绝 5 个破损文件及 2 个错误路径 |
| 旧审计和模型兼容 | 原 reflection-credit 汇总一致，4 份原 v1 审计、4 组固定策略控制一致。原 v2/v3 开发对局 4 场与旧摘要和 v1 回读字节匹配，7 项非法请求拒绝 |
| MechanicsRollback | 16 场，768 个确认帧，232 个重演帧，两种快照写法通过 |
| Godot 4.7.2 Mono | 从候选暂存树导出独立副本，无头启动对战脚本 8/8，结果与上一轮逐字节一致。首次导入出现一次与上轮相同的 file_access_memory.cpp:101 seek 报错，退出码 0，增量导入未复现 |
| O2 v29 | N 1,466、N2 7,202、K 316,087，共 324,755 帧。七件输出与 eefc11b4、2899adfc、64892707 三套 Linux 留存进行 21 次逐字节比较，全部一致。与旧跨平台记录比较时，N2 检查点仅差 7,202 个 CR 换行字节 |

完整默认 Core 本轮实跑 7,100 项，6,974 通过、100 失败、26 跳过，命令返回 1。与上一轮相同默认核心的联合提交 64892707 留存 TRX 按测试名、结果和归一化工作树根目录后的错误信息组成多重集合比较，零增删。失败仍是八条缺失的 Terry 历史数据路径，跳过仍来自原六个测试类，详见[逐项基线](AI_REFLECTION_CREDIT.md#默认-core-全量差分)。沿用公开 Git 历史的两个忽略目录测试依赖，未提交资源。BattleSimulation.SourceObjects.cs 第 152 行原有 CS8602 警告仍在。

未测真实玩家、私有角色包、Windows、Godot 实屏或跨机器网络。未重开训练或最终留出评估。反射、延迟支付和不确定来源沿用已有证明范围，未证明的收益、玩家意图和长期策略效果均不作结论。
