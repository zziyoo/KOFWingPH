# R19-F33：让已在场的辅助对象跨 KO，再由真实销毁放行胜利动作

基线 `a683bbe`（F32）。F33 首次在真实 `MatchSession` 中保留一个**战斗阶段已经存在**的同席无害逻辑对象：真 KO 后保持原实例，按实际 `WinKO` 进其拥有的后继状态；后继按源 `DestroySelf` 销毁。胜方入口读实际上一逻辑帧提交的对象数量，不猜一个等待时长。随后继续 F32 根 AIR、元素同拍出生和原有显式退出。不等于特瑞整条胜利链已经迁移。

## 运行时合同

- 源明确声明 `waitForHelper`，生成 KO-only 胜利选择器的可选 `winnerWaitFor:{sourceId}`。只接受正 ID、同席一个可证明的本体定义、一个已有且 `NumHelper(id)=0` 的直接根 `GlobalTick` 创建点。0 在参考表示通配，不能以 0 充当精确 ID。没有同 ID 的跨席读写，排除重复创建点、输入、嵌套、接触、状态运动、可见素材及任何外部效果。原有来源未声明则不走这一阶段，也不影响旧对象、普通角色或训练结算。
- 只接受闭合的无害两态：战斗状态的本地变量、准确的 `WinKO`→字面后继，后继本地时钟／持有变量触发实际 `DestroySelf`。源导入器进一步要求两个纯空 AIR、明确零暂停预算和可证明的本地时间；不存在通过 AIR 到期自动删除或从父级变量合成时间。实例编号、创建帧、状态机年龄、局部变量和创建站点不被重建。首个 KO 提交帧仍只消化先前未判定的控制器；实际提交后下一步才观察 `WinKO`。
- 真 KO 的胜席可保留该实例，旧的战斗对象和败席清理不变；不在 KO 阶段扫描新的战斗 `GlobalTick`／动作创建或复活对象。主流程从已提交的自己的 helper 数量看门，晚期对象步进/销毁后，下一个根逻辑步才读到不存在。原有出场稳定条件也必须成立，实名输入门与根 AIR 在其后才开始。真正超时、双 KO、训练不走新增等待。
- 原有 120 帧胜利窗口和从 KO 起总 240 帧截止不改。如果对象仍存活到硬截止，按真实比分结算且清场；如果对象退场但已经没有完整窗口，跳过这次可选演出，绝不缩短播放、伪造无对象或逆改胜者。只增加可选快照标记 `knockoutWaitSourceId`，不改 v40/format11；无标记的旧配置/回执不变。读取快照会校验准确来源、席位、先出生、已有真实 KO 才能进入 release，拒绝凭结构合法的伪状态提前跳转。

## 固定公开参考，不是原包实机

Ikemen GO [`5dac5caf`](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)，Go 1.24.4。用固定源码直接执行控制器、判定和对象维护的原创受控探针：新增 **23／23**，与同 runner 裁决模板共 **47／47**；另独立 **4／4** 确认淡出保持和按键跳过分离。没有使用私有角色，没有把本阶段未支持的裁决延期算作已实现。

- [`WinKO`](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6612-L6627)读组别与真正 KO 胜因，不读 helper 自己体力，也不是 TimeOver。原生不会因为 KO 本身批量清理全部 helper。
- [`NumHelper`](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6177-L6192)遍历同席对象；销毁已标记即不计入后续原生读值。[`updateRunOrder`](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13949-L14029)的普通中性根和普通 helper 顺序能产生“根先读在场、helper 后销、下一帧根读空”；`runfirst` 等会改变观察拍。本阶段只封闭前一种已证明的隔离路径，不声称所有 `NumHelper` 重定向、父存在或同帧删除均可代换。
- [`DestroySelf`](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7140-L7167)的标记不等于父指针立刻消失，也不默认删除 Explod 或子对象。[`roundnotover`/`roundnotskip`](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L3390-L3426)分别影响淡出与跳过，还要考虑原生胜场达到 `MatchOver` 的时间。F33 不提前计分或发结算事件，不映射这些原生副作用。

## 私有同源和下一步

同授权原包、原完整 DEF/ACT4 和原策略对照，**F32/F33 私有报告逐字节一致**：解析 228 根／30 对象，局部 0 根／1 对象（187），真实对象图 0／23 闭合，34／35 AIR 引用解析；真实最终链接和运行都为 0。F33 证明的跨 KO 管理机制不等于已经能安全接入特瑞 8100／8101。真实对象具身在空中姿态、`BindToRoot`、标志、父变量写、声音/背景/HUD，并要按本席 `NumExplod(8100)` 真变空后才能销毁；不属于此只允许静默两态的源子域。真实 180 还在原生状态中累加 var(16)、按 WinTime 分支及 Time=200 退出，181/183 再依真正 MatchOver 及 216/376 去189。禁止把合成的 `Time=24`、可选演出最大帧数或强制清场填给原包。

下一步建议先做可核验的 **Explod 创建／绑定／存活／显式移除与本席 NumExplod 计数**，厘清真正对象顺序及 `DestroySelf` 对其作用域。随后逐项实证 8101 的父写与受控表示事件，再接真正 State180 的计数退出；不得先复制成另一个通用未知计时器。

## 验收

- BattleCore Release 同云 **4515／4615** 对 F32 **4502／4602**：13 个新增全过、0 跳过，100 个历史夹具失败逐名同错，无新增／消失／改因。相关专项 **74／74**。F32 6 局／404、F31 6 局／396、F30 raw 真 KO／超时 12 局／522、F10 26 局／554 的回执或原始输出逐字节与基线一致。
- Python 同云全量 **319／367** vs F32 **316／364**，同 47 个既有缺件跳过及同一个 Linux Windows URI 断言；F33 专项 **3／3**（21 个反例并且真实 CLI 正/负），累计 F **103／103**、R19-E **7／7**。
- 项目原创统一入口解析／局部生成／闭合／链接 2 根战斗动作＋8 对象状态（**5／5** 图），另 3 个只供呈现的胜利根；16 AIR、29 帧、1 atlas 页。真实 MatchSession 标准双席 Hold／Edge／Idle **6／6、962** 帧恢复逐字节一致。以该核心实测时基，KO 提交 F11、原实例 release F12、退场 F36、下一拍 F37 开窗、F42计算子对象出生、F50 唯一结算并清场。额外原创统一源边界样本 **6／6，408** 帧恢复逐字节：双席合法 `Time=120` helper 加 `Time=120` 胜利窗口，总余量不足时真实 KO 到 F133 仅结算一次、不截短演出；真超时 F5 不启动等待；中途重开从 F0 清场，再由正常战斗新建。
- **真 Linux Godot Mono 4.7.2 headless 场景 4／4**。两席各走 Hold 与 Edge：本席第一个逻辑帧已见原实例，F21 入 751，F44 最后一次仍是同一实例且变量未变，F45 实际退场；F50 首次根画，F52 同拍见根元素与子图，F59 清场。另有同期有限控制路不误进 `-1`。精确 Godot.NET.Sdk Debug 构建 **0 错误、0 警告**。未测屏幕像素、GPU/Vulkan 或 Windows。

```sh
python tools/R19F/reference_f33_postko_helper.py tools/R19F/reference_winner_outro.py "$EVIDENCE/reference" --go "$(command -v go)"
python tools/R19F/reference_f33_winner_exit.py tools/R19F/reference_winner_outro.py "$EVIDENCE/reference" --go "$(command -v go)"
python tools/R19F/winner_outro_acceptance.py --wait-helper --out "$EVIDENCE/owned"
dotnet run --project tools/R19F/WinnerRootReplay -c Release -- "$EVIDENCE/owned/generated"
dotnet build NewKOF.csproj -c Debug
"$GODOT_MONO" --headless --editor --import --path "$PWD"
python tools/R19F/cloud_winner_root_presentation.py --godot "$GODOT_MONO" --wait-helper --out "$EVIDENCE/scene"
```

公开参考 checkout 固定到上述 pin。私有原包指纹 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`、`Terry-KOF98.def`、原策略 `5e87a5dfa07a92119ecf7cff6a8574dce6fe4806ebc9a72b0fa25ef89d091216`、`act_request='def-default'`。仅发布脱敏数据和原创代码/夹具。main、正式包、设置、隐藏名册及性能专项未动，PR 仍草稿。
