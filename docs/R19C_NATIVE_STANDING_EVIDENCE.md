# R19C H：真实 State 0 与原生 Standing 适配器边界

基线：`eaffc3cb8d4f7afca288c4324a3029ed99113d31`（含 `aa8792b`；未合并 D/E/F 修订）。
只新增 `tools/R19C_NativeStandingAudit/` 与本文件；未修改共享导入器、BattleCore、正式包或设置；原包只读，未上传/提取素材、未抄录源码片段/角色名作者名。

## 1. 证据等级与实测

固定参考：Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`；探针校验 5 个公开源文件 blob SHA-1：`char.go 82c17cfd…e837`、`bytecode.go f8e6981c…b9f1`、`compiler.go d83faf93…0a58`、`compiler_functions.go 59d2e422…ae17`、`system.go 3d1adce4…2029`。

| 等级 | 数量 | 内容 |
|---|---:|---|
| `native-function-measured` | 9 | 未改写的固定源 `stateDef.Run` 在原创合成 StateDef 参数上执行（anim/velset/ctrl/sprpriority/poweradd/facep2） |
| `static-source-anchor-plus-model` | 13 | 原创 Go 投影：State 0 控制器体、回合重置/开场结束入口、全局/CMD 顺序、原生 Standing 边界 |
| 完整引擎 / NewKOF 实机 / 原生 Standing 运行 | 0 | 未运行完整参考引擎、Godot/Vulkan 或 NewKOF BattleCore；原生 Standing 只做静态语义对照 |

探针 `native_standing_probe.py`：**22/22 通过**（`failed=0`，`anchors=16/16`），证据 `native_standing_reference_evidence.json`。
审计测试 `test_native_standing_audit.py`：**8/8 通过**（含原包重算、报告组定位、脱敏、探针一致性）。

## 2. 真实源 State 0 归属与生命周期（固定源 + 原包只读元数据）

真实 State 0 位于 DEF 选中的 `StCommon` 文件（`common_kof.cns:30`），是**正状态 0 的源码体**，不是空占位：

- 头字段：`type=S`、`physics=S`、`sprpriority=0`；**省略 `anim` 与 `ctrl`**。按压实测/固定源：省略 `anim` 不改变当前动画；省略 `ctrl` 不自动授予或清除控制，控制权沿用前态或由 ChangeState 的 `ctrl` 参数决定。
- 6 个控制器（顺序）：ChangeAnim → VelSet → ChangeState（条件 `!alive` 时转向 5050）→ DestroySelf（条件 `IsHelper` 时）→ AfterImage（`time=1`，条件 `time=0`）→ Turn（`var(59)=1 && ctrl=0 && teammode∈{single,turns} && p2dist x<0`）。
  - ChangeAnim 的条件依赖**入场继承的 Anim/AnimTime**（当前为 5 且 AnimTime=0，或当前不在 0/1/5 范围），值由模式变量 `var(10)` 决定：等于 2 取 1，否则取 0。
  - AfterImage 与 VelSet 在 `time=0` 每回合进入都会尝试执行；AfterImage `time=1` 不能静态证明为无副作用。
- **入口**：
  1. 回合重置：`resetRound` 对根角色 `clearState` → `prepareNextRound`，随后 `selfState(5900, firstAnim, -1, 0, "")`：进入的是 **5900**（不是 0），显式动画参数为 0（若动作 0 缺失取最小可用动作号），`ctrl=0`；`clearState` 先把状态号/时间清 0。
  2. 开场结束：`stepRoundState` 在 `intro` 归零时对 `alive` 且 `activelyFighting` 的根角色 `setCtrl(true)`，且若当前状态号不是 0，则 `selfState(0, -1, -1, 1, "")`：`anim=-1` 保持当前动画，`ctrl=1` 显式授予控制。若已在状态 0，只授予控制而不重新进入。
  3. 普通战斗入口：87 个正状态有到 0 的字面 ChangeState/SelfState（89 条正状态边；另有 3 条来自全局负状态 -3/-1）。54 个报告“仅卡原生适配器遮蔽”的状态各含 1 条到 0 的字面边：49 条显式 `ctrl=1`，5 条未给 `ctrl`（状态 12、192、193、194、195）。
- **执行顺序与控制**：`Char.actionRun` 顺序为 -4 → -3（受 pause 门控）→ -2 → -1 → 缓冲状态切换 `stateChange2()` → 当前状态控制器 → 之后才处理硬编码基本指令（含某些退回状态 0 的制动路径）。因此状态 0 的 `time=0` 控制器在全局控制器之后、硬编码基本动作之前运行。
- **控制权**：State 0 不声明 `ctrl=1`，若进入边不写 `ctrl`（上述 5 个状态），控制权保持前态值；原生 Standing 却默认处于可输入站立，这正是不能直接替换的一处差异。
- **模式区别**：ChangeAnim 值由 `var(10)` 选择动作 1 或 0；Turn 仅在单打/换人模式（`teammode` 为 single 或 turns）下可能触发，且还依赖 `var(59)`、`ctrl=0` 与 `p2dist x<0`。
- **受击恢复/开场**：受击状态通过各自源 ChangeState 回到 0（受击分支由其他任务覆盖）；开场结束的 `selfState(0,-1,-1,1)` 是另一入口，不经过 5900 的延迟。

## 3. 与现有原生 Standing 适配器的语义差集

现有仓库中的“原生 Standing 适配器”有两层：

1. 导入策略的终端映射：域/策略把终端目标 0 标为 `Standing`（`nativeTerminals: {"0": "Standing"}`），共享导入器在目标 0 也是真实源状态时按遮蔽检查拒绝（`whole_registry.py` 的 `native adapter would shadow source state 0`）。
2. BattleCore 原生站立：`FighterLogicState.Standing` 由 `FighterStateMachine` 与 `BattleSimulation` 推进，承载输入、待机/蹲/跳/移动与原生动画解析；它**不执行源 State 0 控制器体**，也没有源状态号 0 的 StateDef 参数、源 `AnimTime` 继承、AfterImage/Turn 等控制器语义。

| 维度 | 真实源 State 0 | 原生 Standing | 判定 |
|---|---|---|---|
| 归属 | 正状态 0 的 DEF 选定源码体，6 个控制器 | `FighterLogicState.Standing` 逻辑状态，无源控制器执行 | 不可等价 |
| 头字段 | `type=S`、`physics=S`、`sprpriority=0`；默认移动类型 I；省略 anim/ctrl | 固定站立姿态/物理与输入可用；无源头执行概念 | 仅头字段可映射，整体不可替代 |
| 动画 | 继承入场动画与时钟，再按条件/`var(10)` 选择 0/1 | 由动画解析器选择 Standing/idle 剪辑，无源继承时钟 | **必须真实状态** |
| 控制权 | 继承前态或 ChangeState ctrl 参数；开场结束显式 `ctrl=1` | Standing 默认可输入 | **不可静默替换** |
| 入口 | 回合重置进 5900；开场结束才 `selfState(0,-1,-1,1)`；87 个正状态字面入边 | 原生回合入口/自动返回直接置 Standing | 生命期不同 |
| 状态/动画时钟 | 进入置 `state time=0` 但不重置继承动画；控制器同 tick 可再改动画 | 原生 `LogicStateTicks` 与表现时间线独立 | 需独立承载 |
| 失活/受击 | `!alive` 时 State 0 → 5050；受击状态各自回 0 | 原生受击/KO 状态机自有逻辑 | **必须真实状态或显式拒绝** |
| Helper | `IsHelper` 时 State 0 销毁自身（对象体入口可能被遮蔽） | Standing 不表达 DestroySelf | **必须显式拒绝** |
| 特效/朝向 | `time=0` AfterImage(time=1)；条件 Turn | 无 AfterImage/Turn 控制器语义 | **必须真实状态** |
| 模式 | `var(10)=2` 选动作 1 否则 0 | 无模式变量选择 | **必须真实状态** |
| 快照/取消 | 需携带状态时间、动画游标、继承 ctrl、AfterImage/Turn 等副作用与待处理切换 | 只有原生动作/识别/计时字段 | 需扩展验收 |

### 3.1 分类边界

- **可直接复用（仅限不涉及 State 0 语义的部分）**：站立姿态事实（`type=S`、`physics=S`、`sprpriority=0`、默认 `movetype=I`）、站立动画剪辑/资源解析、原生输入与蹲/跳/走路由、原生地面推挤/物理与快照基础字段；复用前提是由**真实 State 0 执行结果**提供动画游标与 `ctrl`。
- **必须运行真实状态**：所有进入源状态 0 的路径（54 个报告遮蔽状态、全部 87 个正状态字面入边，以及未来动态/对象入口）。原因是 State 0 是具体非空控制器体：即使进入瞬间看似只是站立，`time=0` AfterImage 仍会触发、ChangeAnim 可能因继承动画/模式改变结果、VelSet 可能清零速度、`!alive` 会改道 5050。
- **必须显式拒绝（当前不得静默替换为空的原生 Standing）**：
  1. 任何 `nativeTerminals[0]=Standing` 与真实源 State 0 共存而尚未运行真实 State 0 的路径；当前导入器对 54 个状态的遮蔽拒绝方向正确，应保持。
  2. 依赖继承动画/时钟却未提供入场动画游标的入口。
  3. 依赖 `ctrl` 继承（5 条未给 ctrl 的边）却由 Standing 自动授予输入的情形。
  4. 依赖 KO→5050、Helper DestroySelf、AfterImage、Turn、模式变量 `var(10)` 的情形。
  5. 尚未证明的全局/表达式依赖（例如 54 个状态触发组中：47 个仅 `AnimTime`，4 个 `AnimElemTime+numhelper`，1 个 `Anim+AnimTime`，1 个 `AnimTime+Time`，1 个 `Time+var(57)+var(59)`）——这些是独立入口条件，不能因 State 0 证据而视为已闭合。

### 3.2 54 个遮蔽状态覆盖摘要

| 维度 | 结果 |
|---|---:|
| 报告仅卡 State 0 遮蔽的状态 | 54 |
| 每条到 0 的字面边数 | 1 |
| 来源状态头显式 anim | 54（root 强制；目标 State 0 本身省略 anim） |
| 入边显式 `ctrl=1` | 49 |
| 入边未给 `ctrl`（继承） | 5（12、192、193、194、195） |
| 原生 Standing 替换判定 | 54 全部 `reject` |
| 必需体 | 54 全部 `real-source-state-0` |
| 共同阻塞原因 | State 0 体执行、ChangeAnim 继承动画/时钟、VelSet、AfterImage、KO 条件、Helper 条件、Turn 条件、模式动画（各 54）；ctrl 继承 5 |

完整逐状态行（状态号、头/边文件行号、触发符号组、ctrl 参数、阻塞原因）见 `native_standing_corpus_evidence.json` 的 `shadowStates.rows`；不声称这些状态已运行。

## 4. 依赖闭合前置条件

1. 运行真实源 State 0（或等价原生状态机）的 6 个控制器语义与顺序：ChangeAnim（Anim/AnimTime 条件 + `var(10)`）、VelSet、ChangeState（`!alive`→5050）、DestroySelf（`IsHelper`）、AfterImage、Turn。
2. 动画游标继承与状态时间独立；显式 `anim=-1` 不重置，显式同号重启动画。
3. `ctrl` 继承与 ChangeState ctrl 参数、开场结束显式授予控制。
4. 回合/开场生命周期：resetRound 进 5900 且 `firstAnim`/`ctrl=0`；intro 结束 `selfState(0,-1,-1,1)`；不把原生 Standing 出生当成真实 State 0 入口。
5. 全局 -4/-3/-2/-1 与当前状态、硬编码基本动作的执行顺序；对象（Helper）入口与 `DestroySelf` 归属。
6. 变量槽/表达式运行期（`var(10)`、`var(57)`、`var(59)`、`p2dist x`、`teammode`、`alive`、`IsHelper`）与相应全局控制器支持。
7. 表现层 AfterImage/Turn 的状态效果与快照表示（若证明无表现影响，也需独立证据，不能默认忽略）。

## 5. 验收设计（双席 / 换边 / 快照 / 取消）

- **双席**：两个席位分别从各自 54 状态子集进入 State 0，验证：各自动画游标/状态时间独立；显式 ctrl=1 与 5 条继承 ctrl 路径不同；`!alive` 只重定向失活席位到 5050；模式 `var(10)` 各自读取本席变量；AfterImage/Turn 不串席。
- **换边**：左右换边后验证 facing、`p2dist x<0` 与 Turn 条件只在 `var(59)=1 && ctrl=0 && teammode∈{single,turns}` 且对手位于背后时触发；换边不得自动授予/清除 ctrl。
- **快照**：在进入 State 0 前后、State 0 控制器执行中、AfterImage/Turn 已触发后保存/恢复，必须携带状态号 0、状态时间、动画游标、继承 ctrl、速度与副作用状态；恢复后逐帧重放与未中断路径一致。
- **取消/中断**：在 ChangeState 缓冲、`stateChange2` init 前后、命中停顿期间取消/打断，确认不会泄漏部分 State 0 副作用（尤其 AfterImage、VelSet、5050 重定向），且不把未执行的 State 0 标成已运行；命中停顿期间缓冲切换的结算需与固定源 `stateChange2` 门控一致。
- **禁止项**：不得用空 Standing 状态作为 State 0 的替代通过项；不得把 54 个状态或 72 组诊断数当作剩余开发工作量。

## 6. 限制与尚需证据

- 本任务未运行固定参考完整引擎、NewKOF BattleCore 或 Godot/Vulkan；模型投影只覆盖所列控制器与入口，不覆盖 AfterImage/Turn 渲染细节、受击状态链或对象入口具体路径。
- 54 个状态仅来自已提交 72 组报告的分类组（按 category/field/controllerKinds 动态定位，不硬编码状态清单），不是全人物依赖闭合；87 个正状态字面入边只是静态转移元数据，不等于运行可达性。
- 当前政策/域的 `nativeTerminals[0]=Standing` 与真实源 State 0 冲突未在共享代码中修改，按任务要求仅提供证据与接口边界。

## 独立整合复审口径

历史原包派生数字未重算，保留原基线标注。工具提取符号和数字特征前先过滤引号值（包含不闭合引号的剩余部分），因此身份字符串不再被错误计作触发符号或数字；这些特征仍只是静态元数据，不是完整运行验收。
独立云端复跑：8/9 通过，1 项授权私有数据门禁跳过，0 失败/异常。22 固定源探针案例：9 原生函数 / 13 静态锚点模型；16 锚点。 仅使用固定公开参考源及仓库原创夹具；不等于完整参考引擎或 NewKOF 实机运行。
