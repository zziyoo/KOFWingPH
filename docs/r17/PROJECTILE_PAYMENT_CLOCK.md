# 单击波接触后的生命与能量时钟

父提交 `d06782698f1a79be60e8bc7b424ab56510fa0038`。本次只加公开合成探针、Core 回归和审计记录。**维持接触当拍支付，未开放延期支付。** [现有计数规则](PROJECTILE_OWNER_ACTIVE.md)能证明何时允许重发。单凭该规则和已审核的发射源，无法判断受方是否应当扣血。

## 决定性对照

两边均使用仓库的[合成单击波](../../tests/ProjectileInteractions/owner_count_fixture.py)。不设时限和全局暂停，双方静止，初始位置 −40、40。F0 为输入命令拍，对应原生 GameTime 5。F5 发射，F9 命中。唯一实验变量是[原生测试环境](../../tests/ProjectileInteractions/reference_p1.py)中受方公共状态 5000 何时执行回到 0 的 ChangeState。这个公共状态由空白角色环境补足，位于导入器审核的发射脚本和 AIR 之外。

| 受方公共状态 5000 | F9 待扣 | F10 受方状态 | F10 待扣 | F10 生命 | F10 攻方、受方能量 | 三次接触后生命 |
|---|---:|---:|---:|---:|---:|---:|
| Time = 0 退出 | 40 | 0 | 0 | 1,000 | 50、12 | 1,000 |
| Time = 1 退出 | 40 | `5000` | 0 | 960 | 50、12 | 880 |

两席都逐项核对从 F0 到 F9 的全部采样相等。F10 两组均重发同一源编号的新波，旧波进入 301。前一组在生命检查前离开受击状态，清除了待扣额。能量照付。两组 F10 都已经没有待扣额，单看清零也无法证明扣过血。

[导入验证](../../tests/ProjectileInteractions/reference_payment.py)检查两组交给编译器的文本完全相同，审核 SHA-256 为 `5ede3c23cc5b1288f9284247c199eb6a22639d6deec8ffcf434f655c6db1506d`。带公共状态的两份完整运行环境不同。当前 `ikemenP1Active` 回执没有受方支付条件。仅增加发射方开关或在实体上记录 F9 的 40 点，仍会对上述至少一组给出错误结果。测试中尝试的 `paymentSource = ikemenDeferred` 只是未知字段反例，源策略拒绝并清空产物，手填角色数据也被加载器拒绝。

## 原生实际执行次序

固定 [Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)，使用完整 `sys.action()`。探针只在初始化设置合成场景，逐拍提供输入。在 action 之后、cueDraw 之前采样。用真实 VarSet 读两席的 `-1` 和正状态发射控制器前后，再去掉观察器从新进程重跑。每对执行除专用观察寄存器外的所有采样字段均须相同。结论限于这份参考构建和合成角色。

1. [回合和动作](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2840-L2926)先推进判局，再按角色执行动作，之后进入投射物更新、碰撞和 tick。入招 `poweradd = 20` 在 F0 生效。本人 `-1` 读 0，正状态发射前后读 20。
2. [接触](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11911-L12010)在 F9 将损伤计入受方 `ghv.damage`，双方待加能量分别进入攻方 `mhv.power` 和受方 `ghv.power`。接触时钟归零，有效计数归零，实体此拍仍显示 300。实际余额未改。
3. [逐人动作](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14003-L14026)中，每人先运行[控制器](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12434-L12470)，再按自身状态[检查生命](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12509-L12554)和[结算能量](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12650-L12664)。普通命中时攻方不论席位都先行动，F10 正状态重发前后读本人能量 20 和受方生命 1,000。接着受方 `-1` 读本人生命 1,000、能量 0，读对方能量已为 50。整拍后为 960、12 和 50。
4. [KO 标志](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12714-L12738)在 actionFinish 检查。[回合判决](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L3559-L3634)还要等下一次回合推进。40 生命挨 40 时，F10 允许重发，本拍末生命为 0、Alive 为假，F11 记录胜方。受方随后仍可在这个空白环境里被第二发触碰，F14 双方有新待加额，F15 清掉，局后余额不再增加。

## 边界实测

| 场景 | 结果 |
|---|---|
| 普通、寿命 5 的末拍命中 | F5、10、15 出生，F9、14、19 接触，F10、15、20 各支付一次。末值生命 880、双方能量 110 和 36 |
| 防御 | 非致命时每次扣 3，能量各加 10 和 8。三次后生命 991、双方能量 50 和 24 |
| 致命防御 | 剩 4 时先挡至 1，再一击转命中。剩 3 或 2 时第一次就置 `guardko`，触发命中时钟、5000 和 30、12 的加能。参见[原生条件](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11428-L11445) |
| 同拍出生抵消、寿终、越界 | 双方 F5–16 逐拍抵消。寿命 4 在 F9 失活，越界在 F34 失活，分别在 F10、35 补发。均无接触挂账或额外支付 |
| 同拍互中和双 KO | 移开两波的抵消框，攻击框保持原位。双方 F9 各记 40，F10 各从 20 加到 62。双方各余 40 时，P2 的 `-1` 同时读到 P1 生命 0、能量 62、Alive 仍为真。F10 拍末双亡，F11 判双 KO |
| `pausetime` 或 `guard.pausetime` 为 0,3 | 受方 hitshaketime 从 3 递减，F10 生命和能量仍支付。这里没有给受方设置角色级 HitPause |
| 两项为 3,0 | 波自身停顿，F10 旧波与新波均显示 300，仅新波有效。旧波 F12 才出现 301。生命和能量已于 F10 支付 |
| F9 调用 Pause 或 SuperPause，时长 3、movetime 为 0 | F10–12 不运行双方普通控制器。F10 已结算能量，生命待扣仍在，F13 恢复并重发、扣血。Pause 致死样本 F14 判胜 |
| 双方初始能量 2,997 | 入招即封顶 3,000。普通接触仍记原始 30、12，最终双方都为 3,000 |
| 剩余时限 | 测试环境启动时限 11、12、13，分别于 F9、10、11 归零。前两组归零时先出现超时平局标记，F10 已扣血但无加能，F11 观察到按血量改判。F9 归零还可能将防御输入变成命中。第三组 F10 正常支付，F11 超时。该顺序只描述本探针的回合配置 |

## Core 的现行边界

[专项用例](../../tests/BattleCore.Tests/ProjectilePaymentBoundaryTests.cs)运行真实合成源生成器、通用 CLI 和 BattleSimulation。56 条双席场景包含无限时、从 F0 起 10、11、12 拍的计时、普通或致命命中、3、4 或 1,000 生命防御、KO 演出开关。分别从 F9 前后恢复检查点，逐步比对事件、消散及回滚哈希，核对最终快照字节。原生守方保持后方向，Core 在 F9 按下后以避免行走，站蹲受击框相同。对照按实际接触类别和计时归零拍对齐。

* [Core 支付](../../core/BattleCore/Simulation/BattleSimulation.cs#L4395-L4609)在 F9 已扣血并加能，F10 补发时不会再次支付。3 点生命防御扣至 0，仍记防御及 10、8 加能。原生致命防御的接触分支也不同。[事件契约](../../core/BattleCore/Simulation/BattleEvent.cs#L76-L85)把命中金额用于生命实扣，防御金额表示硬直。
* [判局及清理](../../core/BattleCore/Simulation/BattleSimulation.cs#L2036-L2074)遵守当前 D108，先结算本拍再按血量裁决。F9 归零或无演出立即 KO 时，当拍清除实体并冻结后续战斗。若在该实体上单独挂账留到 F10，会丢失支付且错误判局。开启 KO 演出时 F9 开始演出，F10 新 ID 仍能出生，不能用实体退出统一代替付款时机。
* [已有专用源支付](../../core/BattleCore/Simulation/RootAction.Impact.cs#L57-L112)绑定到特定命令、反应和队列，明确拒绝未证 KO 与不一致的实际损伤。要开放通用延期支付，需要把受方受击/防御退出与暂停语义纳入审核，明确逐席读取顺序、终局与清局时的承诺，并区分接触事件与支付事实。本次未引入待支付快照、数据字段、网络消息或新的战斗规则。

## 验证与复跑

[Go 只读探针](../../tests/ProjectileInteractions/payment_test.go.in)在 Go 1.27.0、Linux amd64 上运行。每席 14 种条件各覆盖命中与防御，另有末拍命中、寿终、越界和两种受方退出。双方同时发射的抵消、交叉互中、双 KO 各执行一组。合计 69 组，每组观察和对照各一次，138 次独立运行。每次从原生 tick 0 采至 42，F0–37 用于逻辑验证。额外对复测数据在内存中分别改错受方生命、暂停待扣额、致命防御标记和能量，两席 8 项均被拒绝。没有向引擎写入这些改动。

| 证据 | SHA-256 |
|---|---|
| 原生 checkout 98 文件清单 | `6c8a3a28a73f1b2fc3c936e6c830cb4540df8ba1716b71b4de92da38a8753ffa` |
| Q74 Git 内容清单 | `a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb` |
| 拼接后的 Go 探针 | `503d2b2496346897e5dc4195d8c39d21b16bd588d31a6b137ae4e7d4ede41efe` |
| 新矩阵 | `1291d32f3cb2f92c86f2e8daf0d1fe56d9783c167b07f09813d226c1bd827dfc` |
| 新参考命令标准输出，含 LF | `ce8358dd884e1c7cc2b1230109bc330ac5414448b6c5e6508b22e56085a050b9` |
| 重建旧 296 次计数探针的标准输出，与父本留存逐字节一致 | `3d99186873e40916cdacfa4ffb3d341d4b141a8e7efc891d9a5da2fa369af3aa` |

按[父本的复跑步骤](PROJECTILE_OWNER_ACTIVE.md#复跑)准备原生引擎、固定清单、公共构建助手、Go、sysroot 和 .NET 测试环境。下列命令在仓库根目录执行。原生运行只输出汇总。

```bash
out=$(mktemp -d)
for suite in payment owner_counts
do
  python3 -B "tests/ProjectileInteractions/reference_${suite}.py" \
    --engine "$work/engine" --public-native "$native" --go "$GO" \
    --cache "$work/cache" --sysroot "$work/deps" --work "$out/$suite" > "$out/$suite.json"
  sha256sum "$out/$suite.json"
done
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~.ProjectilePaymentBoundaryTests'
```

用父本同一组 Python 和 .NET 过滤条件。Python 141 通过、5 因缺少私有 D11 环境跳过。新专项 5/5，含未知字段拒绝。联合回归 1,078/1,078，直接父本留存的 1,073 项全保留，新增 5 项。通过 `tools/rollback_removal_gate.py --owner-counts` 对照 `e4388ae` 的 1,061 项。直接父本 `d067826` 有 20 个录像摘要，用同一工具的 `read` 比对两份启用 `NEWKOF_ROLLBACK_TRACE=1` 的 TRX。以下 `BASE_TRX` 和 `NEXT_TRX` 分别为这两份结果。

```bash
PYTHONPATH=tools python3 -B - "$BASE_TRX" "$NEXT_TRX" <<'PY'
import sys
from rollback_removal_gate import read
before, old = read(sys.argv[1])
after, new = read(sys.argv[2])
assert not before-after and sum((after-before).values()) == 5
assert all("ProjectilePaymentBoundaryTests" in name for name in after-before)
assert new == old and sum("sha256=" in row for row in old.values()) == 20
PY
```

上述回滚、清局、录像结果只覆盖当前即时支付。未运行完整 Core、Godot、跨进程联网、渲染、AI 或 L9 联验。未访问私有角色包、改动正式人物或发行配置。未验证任意角色公共状态、槽饱和、一般 Helper、反射、多击、跨角色支付规则或实际硬件。
