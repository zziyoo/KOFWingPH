# R19-F29：胜利根分流与回合所有的非战斗道具

基线 F28 `b9e301a`。本轮实现的是 **显式 NewKOF 胜利道具寿命**，不是特瑞的胜利链移植。调色门禁未放宽，未启用动态 PalFX。

## 固定参考与私有同源证据

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。对 7 个固定 Git blob 取得原函数与受控桩，Go 1.24.4 实跑 **27／27**：命令关闭／重开与长按、分支中 RNG、控制器顺序与终止、AIR 默认循环、普通回合／终局／强制清理。没有在这个微测内运行私有 Terry，未运行参考引擎渲染器。

- [胜方入口](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L3448-L3517)：裁判在角色行动前推进结果与控制权；活着且不在自身 hitpause 的胜方进入源 180（活着的败方／平局另有入口）。[输入等待与刷新](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13904-L13936)会清命令缓冲，不能把任意时刻的宿主按键当作已刷新的 CMD；关闭后重新打开的第一个按住样本可能再次产生按下边沿，后续持续按住才与普通边沿区分。
- **实际私有 180 根入口**（Terry.cns:46–148；Terry.cmd:385–407）：四个 `/$键` 声明是长按，按源码列表为 x→0、a→1、y→2、b→3，分别对应 NewKOF A、B、C、D 的源按钮映射。当多键都满足时，后执行的 VarSet 覆盖前一个。在这些选择器内，四个攻击键均未形成对应的长按命令时，四个控制器各自在合格的短路分支求 `Random % 4`；既可能多次写，也可能一次不写并保留旧槽。固定 [Random 每次求值推进共享流](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L2675-L2676)，不是一次均匀四选一，也不能为复跑重抽随机。此处只证明控制流，不声明原角色某次实机的滚动结果、种子或分布。
- 真实 180 的末尾才选择 `181 + var(0)`。固定 [WinTime](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6618-L6625) 是**赢于 Time Over**而非胜利计时。非 Time Over 走 var(16) ≥ 32 门槛；该槽在 180 起始清零，递增受 Helper8100 不存在门控；Time Over 胜方能在本地 Time=0 走另一组，另有 Time=200 兜底。源 180 同时含根状态保护、胜利不结束标志、动画、按席 HUD 特效与声音。不能拿固定时钟、单次抽签、中立 CMD、略去的效果或空的 State 180 代替。181／182／183／184 都保留为候选，不能强制选 181／183。
- **实际私有两个出生与落地**（Terry.cns:165／170、438／443、689–734）：181、183 各在自己的 AIR 元素 5／8 触发生命期，局部累计 32／50，不是 KO 的绝对帧；然后 185／186 用各自速度和显式逐帧增速，在有效着地条件下切至 **187**。187 自己归零速度／Y，不包含 DestroySelf 或其他状态出口。AIR186 是 **一个 duration=1 正帧**，不是 -1；参考 [Animation.Action](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/anim.go#L915-L959) 在默认循环返回同一索引，画面一样，时间和循环计数却还在走，不会销毁 Helper。本轮的有限多帧 hold-last 不能替换原版默认循环语义。
- 两个创建点不使用跨回合 preserve。[下一回合普通清理](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2367-L2383)与[终局清理](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L4447-L4452)才删除普通 nonpreserve；不能用 AIR 结束或直接补一个 DestroySelf 来提前删除。呈现与计时看上去相同不等于生命周期完整。

## 已实现的原创合同

原 F26 计时、KO 结算与 240 帧硬截止不变。对明确声明 `[NewKOF.WinnerOutro.v1]`、`lifetime=RoundEnd` 的原创来源，独立控制器通过既有真实 KO／胜方交接创建道具，sidecar 写 `WinnerUntilRoundEnd`。道具是一个可显示、无运动、无变量／控制器／输入／判定且带源坐标的 S/I/N 状态；必须有完整有限非循环 AIR、末帧不是空精灵。无标记、修改了默认语义的 Helper、LoopStart、源自销毁或跨战斗／嵌套复用不能冒领该合同；F26 原有的按源 DestroySelf 路径不变。

AIR 播放结束后只夹住**表现时钟**，仍使用同一实例、同一世界位姿，内部状态时钟按合格胜利 tick 递增。当前回合最后一个活帧仍可观察，**原子清理发生在 NewKOF 的 RoundEnded 权威结算提交**；不保留在回合之间的静态结果画面，也不跨终局、下一回合或重开。不是修改原版轮末帧数或延长 NewKOF 结算；超时／平局／无终局演出不进入。复用已有 v39／format10，没加快照字段；同一计划指纹与准确出生年龄才能恢复。这一小域不承诺 187 的真实空中前驱、落地复位和动画循环。

## 验收

- 公共固定参考 **27／27**。新核心专项红→绿；总胜利专项 **19／19**（11 新例），覆盖换席、胜利对象／旧销毁对象共用不同受限模型、逐帧持末姿态、终局／下一回合／提前重开、篡改年龄／不同计划指纹、拒绝普通／混用／运动／循环／自销毁。旧 F26 胜利回放原始回执逐字节一致。
- 原创统一入口实际解析 DEF／CNS／AIR／SFF，生成一份隔离配置和一个解码 atlas 页（9 个 AIR、17 个帧引用）；2 个根攻击／4 个对象状态的局部生成、依赖闭合和最终链接各为 2／4，共闭合 2／2 图。新胜利 prop 为其中 1 个对象，核心回放只对本轮胜利链取证。双席真实 MatchSession **2／2**，每席 F15 开窗、F17 出生、F26 结算，连续 8 个有效表现取样（其中 5 帧已跨完 AIR），时钟读出 `0,1,2,2,2,2,2,2`。KO、开窗、出生、跨完 AIR 四处恢复合计 **90／90 帧**逐字节一致。新回执 SHA256 `a2ef102fecc6184741d8174a6324509109bdc38d1c7f2a651939161d7b1ea040`。这不是 Godot 实际贴图或 Windows 成绩。
- Python 新专项 **4／4**，F 系 **83／83**、R19E **7／7**。全量 **299／347** 对照 **295／343**，同 47 项历史私有夹具跳过、同一项 Linux 下 Windows URI 的断言失败。
- BattleCore 同机 Release **4464／4564** 对照 F28 **4453／4553**，新增 11 个通过、0 跳过。100 个历史缺失夹具失败同名同错，归一化差异为零。旧 F27 的两席 ACT4／ACT2 回放 **2／2 + 80 帧**、F25 **4／4 + 356 帧**、F10 **26／26 + 554 帧**均与对应历史回执一致。
- 同一授权 ZIP（SHA256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`）、完整 DEF、原策略复核。实际选中 DEF 默认 ACT4；对象图、局部产物、缺项与 F28 一致。**228 根／30 对象**解析、**0／1** 局部生成（187）、真实图 **0／23** 闭合、**34／35** AIR 源精灵引用匹配、最终链接／真实配置／解码／核心／Windows 皆未达成。不是特瑞已经原版实跑；未公开私有源或其衍生物。

下一步先证明可复用的胜利根入口计划：区分 KO／超时与命令可见时点，保留有序变量赋值和统一 RNG / 回滚；再逐项连上 181／183 的实际动画、源创建时机、移动→187 的有状态图和过镜呈现义务。未实现的 HUD／声音、父 PalFX 和其他根后续状态不得静默删除来提高闭合率。草稿 PR 不合并；main、正式包、设置、隐藏名册、性能专项均不动。

## 复跑

```sh
python tools/R19F/reference_winner_branch_lifetime.py "$PINNED_IKEMEN_CHECKOUT"
python tools/R19F/winner_outro_acceptance.py --round-end --out "$EVIDENCE/lantern"
dotnet run --project tools/R19F/WinnerOutroReplay -c Release -- "$EVIDENCE/lantern/generated"
dotnet test tests/BattleCore.Tests -c Release
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests
PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/R19E
```

私有同源审计沿用 F24 的完整 DEF 和固定策略（SHA256 `5e87a5dfa07a92119ecf7cff6a8574dce6fe4806ebc9a72b0fa25ef89d091216`）、F27 的 `act_request='def-default'`；详细报告与局部产物留在授权工作区。
