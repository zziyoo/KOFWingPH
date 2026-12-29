# 反波后的离线伤害归因

[合成汇总](ai-reflection-credit/summary.json) · [可复跑场景](../tools/AiPolicies/Reflections/ReflectionStudy.cs) · [原归因审计](AI_CREDIT_AUDIT.md) · [反射与抵消机制](r17/PROJECTILE_REFLECT_CLASH.md)

**两种反波可在有限条件下追到实际发动动作。** 同一弹体改主后，以最后一次通过校验的反射动作记录来源。独立返弹的合成探针须再证明旧弹被消耗、新弹唯一生成、待扣和实扣一一对应。仅靠最后的归属席位、弹种或生命差不能得出结论。两种记录均只说明伤害怎样产生。是否奖励原发射、反射、防守或之后的压制动作，以及如何分配，仍待设计。

联合提交 `6489270737044dba6bb3b59df8aa0c992093cde3` 的父提交依次为 `dde438eb0787c9e49ef7592e15ac6a008ff91973` 与 `5d8613e7709157108644f4542a1d8e57b6972949`。共同基线为 `2899adfc1c8d65d650cfbfb76583beedf6853039`。两个父分支相对基线的文件集合没有交集。联合后的核心、游戏入口、数据及 O2 与反波父提交一致，交换 v1、原策略与训练逻辑与审计父提交一致。未纳入另行开发的 ProjectileCount、Priority 或训练 UI。

## 复跑

在仓库根目录用 .NET 8 执行。新入口只接受固定的合成场景，向标准输出写汇总，不读外部数据。比较器会核验整个 JSON。

```bash
set -eu
export DOTNET_PROCESSOR_COUNT=2 DOTNET_CLI_TELEMETRY_OPTOUT=1
out=$(mktemp -d)
dotnet test tests/AiPolicies.Tests -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
dotnet "$p" reflection-credit > "$out/summary.json"
python3 - "$out/summary.json" <<'PY'
import json, pathlib, sys
def read(path):
    return json.loads(pathlib.Path(path).read_bytes())
assert read(sys.argv[1]) == read('docs/ai-reflection-credit/summary.json')
PY
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false -p:WithCreditAudit=true \
  -p:ArtifactsPath="$out/helper" \
  --filter 'FullyQualifiedName~ProjectileReflectClashTests|FullyQualifiedName~ProjectileMatchReplayTests|FullyQualifiedName~R17ProjectileInteractionTests|FullyQualifiedName~FighterBalanceEntityTests|FullyQualifiedName~ReflectionHelperTests'
```

`WithCreditAudit` 只为专项测试链接已有的合成 Helper 夹具及离线工具。正常 Core 测试不依赖该工具。正式加载器仍拒绝探针，未开放任何角色。新模式拒绝携带策略块追踪器，所有新增样本的 `blockDamage` 均为 0。`audit-credit` 和 `credit-control` 保持原来默认行为。

## 公开 R17 对照

从仓库的 [R17 合成角色](examples/R17EditorExample.fighter.json) 生成两席，调整碰撞框、反射窗口倍率及场景所需的次数上限。初态无弹，按键进入 MatchSession 的 RoundInputBuffer，经每次 1/60 秒的 Advance 提交，实际发动 5C 和 Reflect。KO 场初始生命设为 35。未注入弹体、传感器、命中或反射后的状态。除 KO 外每场观察 72 帧，不把这些片段当作完整胜率评估。

13 个场景共 905 个提交帧。CLI 另外从 195 个检查点恢复，逐帧对照输入、事件、锚点、接触框和状态字节。测试对前 12 个场景另从每帧前状态独立恢复。旧审计和新审计使用同一真实轨迹。34 次起招与 16 个出生均有依据。12 条反射事件中确认 11 次同 ID 改主。3 次抵消中有 2 次可按已提交的归属配对。返击共实扣 **345**，旧审计在这些命中上全部保留未归因，新审计全部关联到反射动作。另有普通来波命中 40，总实扣 385。重复运行及恢复轨迹不重复计入。

| 场景 | 反射事件 / 确认改主 | 实扣来源 | 结果 |
|---|---:|---|---|
| ShortBox | 0 / 0 | P1 Fireball 40 | 原框错过反射窗口 |
| Original | 1 / 1 | P2 Reflect 40 | 独立框在窗口内接触 |
| Boost、Mirror | 各 1 / 1 | P2、P1 Reflect 各 60 | 换席后均由反射者命中 |
| Clash | 0 / 0 | 0 | 对发抵消，锚点配对后撤销两条实体关联 |
| Destroy | 0 / 0 | 0 | 销毁事件终止关联，记录 ProjectileDestroyed |
| Capped | 1 / 1 | P2 Reflect 60 | 达到上限，后续按键不改变归属 |
| Reset、Rally | 各 2 / 2 | P1 第二次反射分别为 40、50 | 最新倍率为 1 或 1.25，未叠乘首次的 1.5 |
| ReturnClash | 1 / 1 | 0 | 改主后再与另一枚波抵消 |
| Guard | 1 / 1 | 0 | 防御硬直不入伤害账 |
| Knockout | 1 / 1 | P2 Reflect 35 | 扣到零，仅一次 KO 和终局 |
| TurnClash | 1 / 0 | 0 | 同帧改主后立即抵消，缺帧末实体，记 turnAndClashSameTick |

**关键反例**　双反后归属席位再次是 P1。测试要求命中对应 P1 在 F25 发动的 Reflect，不能退回 P1 在 F0 的 Fireball 或 P2 在 F15 的 Reflect。TurnClash 使用既有的 maxAlive=2，允许同席第二次实际发射。第一枚反射后才与第二枚成为异主，检测顺序为先反射再抵消。不能用帧前归属否认真实接触，也不能凭一条反射事件认定已提交的在途改主。汇总中 reflect / clashEvents 为事件数，confirmedTurns / clashes 为有后续证据的计数。

## 证明条件和拒绝路径

- [同 ID 改主](../tools/AiPolicies/Reflections/ReflectionEvidence.cs)限制为单一定义、无伤害时间线、单次抵消、保留出生朝向的可反射波。按回合、席位、起招帧和招式区分实例。要求两边的指令消费、按键上升沿及弹体出生证据有效，在途实体逐帧连续。用移动后、翻转前的独立碰撞框重算接触，只接受一个匹配的无停顿反射窗口。复核事件的实体 ID、原主和新主、弹种，再核对整个帧末实体，包括定义来源、方向、速度、位置、寿命、反射次数和最新倍率。
- [实际接触](../tools/AiPolicies/Credit/ProjectileEvidence.cs)中，普通 ProjectileHit 的 ProjectileId 可能为空，事件 MoveId 表示弹种，命中框 MoveId 仍可指向原发射招式。要求唯一命中框、正确席位、实体 ID、来源招式、实际命中框几何、实体离场及按受击席核对的生命差。倍率只核对状态，绝不用它推算扣血。多余接触、失配或缺证不会回退给旧主。
- [反例和回滚](../tests/AiPolicies.Tests/ReflectionCreditTests.cs)只在真实执行后改动审计副本。逐一损坏起招、首次或二次改主、来源席、实体、弹种、命中框数量和几何、命中 ID 或实扣金额。11 项均被恢复比对拒绝，单独送到账本时 60 或 50 点全留未归因。F15 撤销预测中的原波 40 点，重演后仅确认返击 60 点。F25 从已反射的在途状态撤销预测返击 60 点，重演后仅确认反向 50 点。预测分支从未入账，修正时由已提交前缀重建账本。重复提交同一帧拒绝。

### 独立实体与延迟实扣

[Helper 专项](../tests/ReflectionCredit/HelperCreditTests.cs)使用反波父分支已有的双席合成探针和真实按键，从空场推进 BattleSimulation。它与公开 R17 的同 ID 改主分开统计。探针原有的限定定义只在测试程序集内可构造。

[离线核验](../tools/AiPolicies/Reflections/HelperEvidence.cs)依据 [核心调度](../core/BattleCore/Simulation/BattleSimulation.Reflection.cs)、[传感器和待扣状态](../core/BattleCore/State/ReflectionHelperState.cs) 及 StepProjectiles 中唯一的待生成时刻。传感器保留起招帧和被消耗 ID，但新弹没有通用的父弹引用。因此仅接受下列连续且唯一的证据。

1. F12 启动 shield，F19 对席启动 cast。F31 单一传感器与移动后的唯一来波相交。反射事件与 ConsumedProjectileId 均指向 ID 1，它已消失，返回计时刚归零。
2. F32 只分配了 ID 2。核对 IsHelperReturn、来源、归属、出生位置、朝向、速度及寿命。ID 1 不再延续。若缺少这一出生帧，后面出现看似相符的新波也不能补认。
3. F43 ID 2 唯一接触，核对事件、命中框及 PendingReturn，原始生命未减少。F44 待扣消失，只有唯一对应的实际生命差，才归给 F12 的 shield。非致死组继续推进到 F45，没有发生第二笔入账。
4. 正反两席分别验证 111 点及余血 100 的 KO，共 422 点，旧模式均保留未归因。恢复覆盖拦截前、待生成、在途、命中前、实扣前。消费 ID、出生、命中金额、接触框、待扣或实际生命差缺证时拒绝。

**接触不保证支付。** 一场从开局设 44 帧倒计时。F43 返弹实际触发 ProjectileHit，Amount 为 111，同帧超时，待扣被清除，生命值没有变化，返弹归因严格为 0。另一场让反射者以 40 点生命开局，在返弹飞行时被来方的第二枚波击倒。返弹消失、对方未被扣血。该来招有两个弹体定义，不属于本轮单一定义范围，其致死的 40 点保留未归因。两条路径均从每帧前的检查点独立复演。

**边界**　同帧改主即消失、抵消后幸存、动态或多段波、返弹跨暂停、并行传感器或混合支付均未获得通用证明。扩展需要反射事件提供发动实例和窗口编号，返弹出生提供旧 ID 到新 ID 的明确关联，结算事件携带对应接触事件 ID、受击席、结算帧及实扣。策略级奖励另需可复验的策略决策与动作块记录。本轮未改引擎字段、未收集真人输入、未训练模型、未调用正式 AI 对战入口。

## 联合回归

云端 Linux x64，.NET SDK 8.0.428，Release。两次调用新 CLI 输出字节一致。[原审计复跑说明](../tools/AiPolicies/Credit/README.md)与[原反波复跑说明](r17/PROJECTILE_REFLECT_CLASH.md)中的旧入口仍有效。

| 本轮实跑 | 结果 |
|---|---|
| AiPolicies.Tests | 72/72。含审计父分支 46 项及新增 26 项 |
| 反波原专项与 Helper | 合并时 128/128，启用测试链接后 140/140。按 TRX 比较，原项保持，新增 4 个正例、6 个缺证反例及 2 个真实终局反例 |
| MechanicsRollback | 16 场，768 确认帧、232 重演帧，两种检查点写法均通过 |
| AiExchange.Tests 与原 CLI | 5/5，78 次调用。含 31 个无效文件及 6 个防覆盖检查 |
| 审计旧档 | 回读 4 份既有 v1 合成文件，并以 `9c8e99e1` 的原工具独立重建。同一组共 7,490 帧，原件和重建件的文件摘要、审计结果均匹配。旧版 4 组固定策略对照完全相同 |
| 独立 CLI 反例 | 4 场 2,700 帧，8 次审计，拒绝 5 份重封摘要的异常文件及 2 项路径错误 |
| 旧 v2/v3 | 原开发组中 4 场输出与备存摘要、v1 回读字节均相同，7 项非法请求被拒。未重跑训练和最终留出组 |
| Godot 4.7.2 Mono | 独立联合提交副本无头 8/8，覆盖普通、增强、镜像、抵消、上限和二次反射。初次导入出现一次 file_access_memory.cpp:101 seek 报错，退出码 0，增量导入未复现 |
| 历史 O2 v29 | N 1,466 帧、N2 7,202 帧、K 316,087 帧，开关两路只计一次，共 324,755 帧。七个输出均与 Linux 的 `eefc11b4`、`2899adfc` 两套留存逐字节相同 |

Godot 从游戏启动、按键采集和研究对战链路验证核心，F41 发生第一次反射，F59 结算 40 或 60 点。二次反射在 F50，F68 结算 40 或 50 点。它与离线 MatchSession 场景起算时间不同。历史 O2 的七件摘要与[反波父提交记录](r17/PROJECTILE_REFLECT_CLASH.md#历史回放)对应。另与公开跨平台记录比较时，六件字节相同，N2 检查点的 LF 与 CRLF 相差 7,202 字节，仅转换换行后相同。未做 Windows、真人实屏、跨机或私有角色包验证。核心已有的 BattleSimulation.SourceObjects.cs 第 152 行 CS8602 警告仍在。

### 默认 Core 全量差分

在两份云端工作树以 Release 运行完整 BattleCore.Tests，不开启 WithCreditAudit。联合全量测的是双父合并提交，随后仅改离线工具、测试和报告，未改核心。反波父分支的原专项与新增测试另在最终候选启用测试链接复核。依照[仓库复跑条件](integration-q/README.md)，两边在忽略目录提供了 Git 历史中 `5bc102c` 的两项公开测试依赖，具备 `fd902324` Git 对象。未发布任何资源。

| 本轮实跑版本 | 总数 | 通过 | 失败 | 跳过 |
|---|---:|---:|---:|---:|
| 离线审计父提交 dde438eb | 7,058 | 6,932 | 100 | 26 |
| 联合提交 64892707 | 7,100 | 6,974 | 100 | 26 |

两次命令均返回 1。对 TRX 中的测试名、结果、错误消息组成的多重集合仅归一化工作树根路径，保留重复项。原 7,058 项差异为零，增加的 ProjectileReflectClashTests 37 项与 ProjectileMatchReplayTests 5 项全部通过。两边相同的 100 个缺档失败按 data 下相对路径列出。

| 缺失输入 | 数量 |
|---|---:|
| characters/terry98-mvp-d-default/manifest.json | 21 |
| characters/terry98-mvp-d-mode2/manifest.json | 21 |
| characters/terry98-stage32-default/default.fighter.json | 8 |
| imported-characters/terry98-stage32-tackle-r1/default.fighter.json | 21 |
| imported-characters/terry98-stage32-tackle-r1/mode2.fighter.json | 2 |
| imported-characters/terry98-stage33-wave-r1/default.fighter.json | 1 |
| imported-characters/terry98-stage33-wave-r1/mode2.fighter.json | 11 |
| imported-characters/terry98-mvp-d-throws-r1/default.fighter.json | 15 |

两边同名跳过的 26 项分别来自 R19RealThrowTests 11 项、R19NormalPursuitTests 7 项、R19DashThrowTests 4 项、R19CommandBranchTests 2 项、R19RootBindScheduleTests 和 QCheckpointTests 各 1 项。部分旧用例在缺少本地资源时直接返回，以上通过数不能证明私有包或相关实机路径已覆盖。
