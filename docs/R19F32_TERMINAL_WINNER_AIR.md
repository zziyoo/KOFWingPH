# R19-F32：胜利根末帧 `-1` 与真正的退出条件

基线 `7ee27a7`（F31）。本轮完成受限胜利根 AIR 的真正末帧保持：**画面停在源末帧，动作年龄仍逐逻辑帧推进**。回合何时结束仍由原有明确指定的胜利阶段负责，不会把 `-1` 变成一帧、把动画末帧当回合终点，或因为末帧不结束而让对局挂住。

## 支持边界

- **源数据决定时间与画面。** 已准入的隔离胜利根接受一个或多个正时长、可见且无碰撞的 AIR 元素，最后可有一个 `-1`。解析保留实际图集和 `-1`。配置只在此情形带 `terminalHold=true`；`totalFrames` 是可校验的最小呈现跨度（正前缀＋末元素第一次可见），不等于实际结束时间。`frameStarts` 仍是每个元素的源帧零点。
- **不停止逻辑年龄。** 从真实胜者和提交后的 `BattleState` 只读推导动画和元素年龄；末元素第一个逻辑 tick 的 `ElementElapsed=0`，随后递增。现有单次 `AnimElem = n` 在其真实元素零点触发，能与末元素第一画面同拍；不能用 `AnimTime=0`、重新采样、循环或另造寿命事件代替。渲染继续用真实 AIR、原图集和 `SpriteTimeline`，不截成 1 或替换成其他素材。旧 F31 的有限 AIR 显示和快照指纹不变；F32 保持 v40/format11，从现有胜利时钟恢复，无新快照状态。
- **权威退出仍独立。** 原创配置由已准入、明确陈述的 anchor `Time` 结束；不等于所有原生 CNS 退出均支持。重复静态呈现不推逻辑，撤出和清场仍由原有真实比赛裁决。在没有真实退出的原包中不得生成临时 State0 或自销毁以通过。中间 `-1`、多负帧、零时长、仅一个 `-1`（参考支持，本小域刻意不开放）、LoopStart、末帧素材不匹配、无法看到末帧的退出、额外源副作用，都不准入。既有每胜方方案最多 120 tick、总体硬上限 240 tick 均未变。

## 固定公开参考

Ikemen GO [`5dac5caf`](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)，Go 1.24.4。直接抽取源码的新增探针 **21／21**，同一 runner 含既有模板 **48／48**；受控状态和输入是原创夹具，不是私有角色整局模拟。

- [`readAnimation` 末尾](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/anim.go#L438-L463)保留 `totaltime=-1`，[`GetLength`](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/anim.go#L679-L696)另外计算最小长度。参考中的 `AnimTime` 不等于长度或退出，并且 -1 末帧不会自然产生 `AnimTime=0`。
- [`Animation.Action`](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/anim.go#L915-L960)在末帧保持元素，却在实际动画步进中继续更新时钟。用真正源控制器顺序证明末元素的首拍只能触发一次、局部 `Time=200` 是另一个独立退出条件。这个公开微测不改变 NewKOF 的 120／240 约束。
- [`WinTime`](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6615-L6627)只表示此次胜利来自超时，不是状态或演出时钟。现有真实 KO 的 named CMD 支持仍不假定原生超时开放输入。F31 的 raw 底层未变。

## 私有同源原包：为何不能把 180–189 标成通过

原包同 DEF、ACT4 和策略的 **F31/F32 覆盖报告逐字节相同**：228 根／30 对象解析、局部产物 0 根／1 对象（187）、对象图 **0／23** 闭合，34／35 源 AIR 引用可解析；真实最终链接、可运行配置及 BattleCore/Windows 运行都为 0。根 AIR181/183 已确认分别在前缀 **36／54** 帧后进 `-1`，子对应真实元素零点 **32／50**；这部分时间/资源事实不等于控制器接通。

1. **现有 helper 是真实节拍的一部分。** 源 -2 在活动回合会按存在数门禁创建 8100（`Terry-2-3.cns:1251`）；其 `WinKO` 成立后转 8101（`Helper.cns:1761`），且需本地 `Time>38` 并且其 Explod 8100 已消失才销毁（`:1910`）。来源同时涉及持续绑定、父变量、本地变量、画面/HUD/音效，不能让 NewKOF 在 KO 随手把它清零；启动时间不是固定32帧。
2. **State 180 真实入口是同拍读写。** 先运行有序持键/随机根变量控制器，再按状态本地时间初始化 var(16)，仅在非超时且没有本席该 helper 时递增；同帧后续 ChangeState 读取真正的计数。分支存在正常满足计数、真正超时且本地时间0，以及本地时间200的兜底（`Terry.cns:120–148`）。F32 不把 helper、输入、随机顺序、WinTime 或这些计数写成常数。
3. **State 181/183 的终端画面不负责结算。** `MatchOver` 时，本地 216（非超时）／376（超时）才去真实 State 189；另有范围至 220／380 的 `AssertSpecial(roundnotover)` 义务，跟场景和结果生命周期交互（`Terry.cns:255–294/528–567`）。还有 `NotHitBy`、位置/根控制权、音效、按团队和胜因判断的 HUD/Explod、189 的新素材与依赖。不可择一忽略或用现有 120／240 提前截断冒充正确。原有 185／186→187 物理与默认循环、防护、调色板门禁均保留。

下一步优先闭合 8100／8101 的跨 KO 生命周期、计数及 Explod 生命周期观测，把 `NumHelper` 接成真实同席条件；随后在实际比赛阶段走有序根状态与显式 `Time`／`WinTime`／`MatchOver` 退出，单独厘清 roundnotover 的裁决续期和安全上限，再逐项给添加声音和 HUD 的范围。不先扩大正式模式，不公开私有输入。

## 验收

- BattleCore Release 同机 **4502／4602** 对 F31 **4494／4594**，8 项新增全通过，0 跳过；100 个历史素材夹具缺件的失败逐名同错，无新增、消失或改因。相关专项 **57／57**。F31 有限 AIR 的标准 6 局／396 帧和 F30 raw KO／超时 12 局／522 帧的回执逐字节对照不变。
- Python 同云全量 **316／364** 对 F31 **311／359**：同 47 个私有夹具跳过、完全同一项既有 Linux Windows URI 失败。F32 正负专项 **5／5**，累计 F **100／100**、R19-E **7／7**；真实 CLI 会拒绝伪造末帧自然退出。
- 原创统一入口继续 **2 根战斗动作／6 对象状态**实际解析、生成、闭合及链接（4／4 图）；另 3 个胜利根呈现，其中 2 个 terminal profile，均非新增战斗动作。14 AIR、27 帧、1 atlas 页。标准真实 MatchSession 双席 Hold／Edge／空手 **6／6、404／404** 帧恢复逐字节一致；标准样本实际选到两种分支。独立原创 source 变体明写 `Time=120`，去掉可选随机条件而不注入种子，真实统一入口覆盖两席三个分支 **6／6、4292／4292** 恢复样本；两种末元素年龄到 114，有限对照仍停在显示 tick 4，真实结束在 F136 并清场。
- 匹配的 **Linux Godot Mono 4.7.2 headless 真对局 4／4**：双席各走 terminal 和有限控制。F34 开画；终端路线 F36 实际切换到不同 atlas 单元并与子首显同拍。终端元素 2 的画面固定、年龄实测 0–6；F43 清场。精确 Godot.NET.Sdk 编译 0 错误、0 警告。没有凭此声称测了屏幕像素。

```sh
python tools/R19F/reference_f32_terminal_air.py tools/R19F/reference_winner_branch_lifetime.py "$EVIDENCE/reference" --go "$(command -v go)"
python tools/R19F/winner_outro_acceptance.py --terminal-root --out "$EVIDENCE/owned"
dotnet run --project tools/R19F/WinnerRootReplay -c Release -- "$EVIDENCE/owned/generated"
dotnet build NewKOF.csproj -c Debug
"$GODOT_MONO" --headless --editor --import --path "$PWD"
python tools/R19F/cloud_winner_root_presentation.py --godot "$GODOT_MONO" --terminal-root --out "$EVIDENCE/scene"
```

公开参考 checkout 固定到上述 pin。私有对照继续 SHA256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`、`Terry-KOF98.def`、策略 `5e87a5dfa07a92119ecf7cff6a8574dce6fe4806ebc9a72b0fa25ef89d091216`、`act_request='def-default'`。只发布脱敏数据和原创代码／夹具。PR 保持草稿，main、正式包、玩家设置、隐藏名册及性能专项不变；没有 Windows 或 GPU/Vulkan 验证。
