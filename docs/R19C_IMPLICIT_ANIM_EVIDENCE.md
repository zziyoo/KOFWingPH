# R19C G：StateDef 省略 `anim` 的继承取证

基线：`eaffc3cb8d4f7afca288c4324a3029ed99113d31`（包含 `aa8792b`；未合并 D/E/F 修订）。
本任务只新增 `tools/R19C_ImplicitAnimAudit/` 与本文件；未修改共享导入器、战斗核心、正式包或设置；原包只读，未上传/提取资源、未抄录源码片段。

固定参考：Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。探针运行前校验 6 个公开源文件 Git blob SHA-1：

| 文件 | blob SHA-1 |
|---|---|
| `anim.go` | `5c9d9c061f2e47d33d06b25bb32fb76bbf4543f6` |
| `char.go` | `82c17cfd35a9a404979b97f0aa708b10a441e837` |
| `bytecode.go` | `f8e6981c11a59f191220192473ba185c3e5bb9f1` |
| `compiler.go` | `d83faf938e32869c1da03ee37be7405e14140a58` |
| `compiler_functions.go` | `59d2e42218b59e916875348ceba8140f5f42ae17` |
| `system.go` | `3d1adce48d8ad64babb590fe865af41966612029` |

## 1. 证据等级与实测结果

| 等级 | 数量 | 含义 |
|---|---:|---|
| `native-function-measured` | 9 | 直接运行固定源中未改写的 `Animation` 方法（`AnimationTable.get`、`Action`、`SetAnimElem`、`Reset`、`AnimTime`、`AnimElemTime`）于原创合成帧表 |
| `static-source-anchor-plus-model` | 15 | 用 21 项固定源锚点核对分支规则后，用原创 Go 投影模型执行状态入口/切换矩阵；仅调用原生 `get`/`Action` 的位置不是完整引擎 |
| 完整引擎/实机 | 0 | 未运行完整引擎、Godot 或 Vulkan；不把模型结果称作实机实测 |

探针：`python tools/R19C_ImplicitAnimAudit/implicit_anim_probe.py --source <pinned-src> --go <go> --out ...`，结果 `24/24`、`failed=0`、`anchors=21/21`（证据见 `implicit_anim_reference_evidence.json`）。
审计测试：`tools/R19C_ImplicitAnimAudit/test_implicit_anim_audit.py` 实测 **8/8 通过**（含真实原包重算与探针一致性；未提供环境变量时测试 2 项跳过）。

## 2. 固定源语义结论

1. **StateDef 缺省 `anim` = 保持当前动画与动画时钟**。`stateDef` 用可选参数 `paramPrefixValue(..., "anim", ...)` 编译；`stateParam` 仅在键存在时回调，因此缺省 `anim` 不生成 `stateDef_anim` 操作。状态入口 `StateBytecode.init` 只执行类型/移动类型/物理和 `stateDef.Run(c)`；缺省该操作时 `c.anim` 指针、`animNo`、元素序号、元素内时间与累计 `curtime` 均不改变。`stateChange1` 只把状态 `time` 置 0，不修改动画。
2. **显式 `anim = N` 总是重新取一份动画，即使 N 等于当前动画号**。`stateDef_anim` 在 `N != -1` 时调用 `changeAnim`；`changeAnimEx` 经 `getAnim`/`AnimationTable.get` 返回浅拷贝 `*ret = *a`，其播放头从 0 开始，然后赋给 `c.anim`，所以“同号切换”会从第 1 元素、时间 0 重新开始，并替换指针。
3. **`anim = -1` 表示不切换**（StateDef 与 ChangeState/SelfState 的 `anim` 参数都以 -1 为默认/无操作值）；ChangeAnim 控制器另有规则：除 `-2`（空动画）外的负数会告警并改为 0。
4. **ChangeState/SelfState 的 `anim` 参数先于目标状态头执行**。`changeStateEx` 先 `if anim != -1 { changeAnim(...) }`，再 `stateChange1(no, pn)`（状态 `time=0`），随后 `stateChange2` → `sb.init`（目标 StateDef）→ `sb.run`（目标控制器）。同一 tick 内目标 `time=0` 控制器会继续运行并可通过 ChangeAnim 再次替换动画。
5. **ChangeAnim 控制器即使指定同号也重启**：`changeAnimEx` 重新从表取副本；不会复用当前播放头。
6. **回合入口不是“省略 anim 进入 State 0”**：`System.resetRound` 在清状态、`prepareNextRound` 后对每名根角色 `selfState(5900, firstAnim, -1, 0, "")`；`firstAnim=0`（若动作 0 不存在则取最小可用动作号），即显式把动画参数传 0，`ctrl=0`。这会让 5900 的 StateDef（若声明 anim）或该显式参数重启动画。
7. **动画时钟只在非冻结路径推进**：`Char.tick` 仅在未设置 `ASF_animfreeze` 且非暂停门控时调用 `c.anim.Action()`；命中停顿/暂停门控另属其他任务。
8. **原生状态入口与控制器顺序**：`Char.actionRun` 依次执行 -4、-3（受 pause 门控）、-2、-1、缓冲状态切换 `stateChange2()`，然后当前状态 `sb.run`，最后才处理硬编码基本指令；目标 StateDef 头及目标控制器位于切换后的当前状态阶段。

### 原创最小夹具矩阵（均使用合成动画/合成状态，不来自原包）

| 场景 | 入口/目标头 | 结果（模型/原生） | 等级 |
|---|---|---|---|
| 省略 anim 进入 | 目标无 `anim` | 保留旧动画指针、元素与 `curtime`；状态 `time=0` | 模型 |
| 显式同号进入 | 目标 `anim = 当前号` | 取新副本，元素 0、`curtime=0` | 模型 + 原生 `get` |
| 显式异号进入 | 目标 `anim = 其他号` | 取新副本并切号，播放头归零 | 模型 + 原生 `get` |
| 头显式 `anim = -1` | 目标 `anim = -1` | 无切换，保留播放头 | 模型 |
| ChangeState 缺省 `anim` | 控制器未给 `anim` | 与 -1 相同；目标无头 anim 时保留 | 模型 |
| ChangeState `anim=同号` | 目标无头 anim 或头 anim 不同 | 切换先发生；目标头随后可再覆盖 | 模型 |
| SelfState | 同 ChangeState 路径 | 同一规则 | 模型 |
| 目标 `Time=0` 控制器 | 目标入口同 tick | 可把同号或异号动画再重启 | 模型 |
| 回合入口 | `firstAnim=0` 显式参数 | 切到 0 号并重启；动作 0 缺失时取最小号 | 模型 |
| 动画基础时钟 | `Action` 推进/循环/保持末帧 | 原生 `Action`/`Reset`/`SetAnimElem` 实测 | 原生函数 |
| 冻结 | `ASF_animfreeze` | 时钟不推进 | 模型（锚点） |

## 3. 真实 Terry 状态头覆盖表

工具：`implicit_anim_corpus.py` 只输出派生元数据（数字、行号、计数、哈希、符号特征）；不输出源文本或资源。原包 SHA-256 `299203…54698`，DEF SHA-256 `eb6507b8…5471d7`。

| 指标 | 数值 |
|---|---:|
| 状态头总数（含全局） | 263 |
| 正状态头 | 260 |
| 全局负状态头 | 3 |
| 正状态唯一编号 | 258（190、191 各 2 个定义） |
| 显式 `anim` 头 | 168（其中 `anim=-1` 为 0） |
| 省略 `anim` 头 | 92 |
| 省略 `anim` 唯一定义（按首定义选择后） | 90 = 88 根状态 + 2 对象体（9901/9902） |
| 被首定义抑制的省略定义 | 190、191（首定义显式 `anim`，被抑制定义省略；首定义规则来自固定编译器） |
| 选中省略状态中含 ChangeAnim 控制器 | 67 |
| 选中省略状态中无 ChangeAnim | 23（其中 9 个仅有 ChangeAnim2，14 个两种都无） |
| 选中省略状态中含动画时钟触发符号 | 53 |
| 选中省略状态被字面 ChangeState/SelfState 指向 | 55 |
| 从未成为字面转移目标 | 35（不等于不可达：可能动态进入、原生入口或对象创建） |

### 3.1 依赖分类（选中 90 个省略头）

| 分类 | 数量 | 状态示例 | 推断/限制 |
|---|---:|---|---|
| `special-state-zero` | 1 | 0 | 省略 `anim`，但有 ChangeAnim/VelSet/ChangeState/DestroySelf/AfterImage/Turn 六个控制器；入口动画取决于前态与时钟（详见 H） |
| `entry-changeanim-controller` | 39 | 50、55、120、140、175、5000、5050、5110、5150 等 | 有 `Time=0` 触发的 ChangeAnim；仍需当前动画与表达式求值，不能直接视为固定动画 |
| `conditional-changeanim-controller` | 4 | 180、5001、5610、5950 | ChangeAnim 存在条件/多值或表达式；180 的值使用模式槽 `var(10)` 在 0/1 间选择 |
| `later-changeanim-controller` | 23 | 19、20、21、22、130、5011、5900 等 | ChangeAnim 不在 `Time=0` 统一触发或只在后续条件触发；进入瞬间继承前态 |
| `no-changeanim-controller` | 21 | 51、291、815、890、5030、5071、5601、5621、9901 等 | 无 ChangeAnim 或只有 ChangeAnim2；完全依赖前态动画或另一动画表 |
| `object-body-omitted-header` | 2 | 9901、9902 | `Member.cns` 对象体，不属于根状态适配组；不计入 88 |

补充：20 个选中省略状态有 `ChangeAnim2`（另一动画表，其中 9 个没有 ChangeAnim）；53 个有动画时钟相关触发符号（`Anim`/`AnimTime`/`AnimElem*` 等）。`ChangeState`/`SelfState` 指向 0 的字面转移共 89 条、来自 87 个不同状态（其中 76 条显式 `ctrl=1`，13 条未给 `ctrl`），这也说明 "88 个仅卡 anim" 是报告的首失败分组，不代表它们都能运行。

### 3.2 不能把 88 个当成可运行的原因

- 88 是“首失败根组为省略 anim 适配器”的状态数；本审计独立得到选中根状态省略头同样为 88。
- 其中 67 个仍有 ChangeAnim/ChangeAnim2 或动画时钟条件，39 个有入口 ChangeAnim，4 个值/条件动态；23 个无 ChangeAnim（9 个仅 ChangeAnim2、14 个两者都无）。
- 状态 0、5900、以及所有继承入场动画的状态都依赖进入前的动画编号、元素、`AnimTime` 与 `Anim`/`AnimTime` 触发求值；需要先知道前态动画才能求值，不能以“静态存在一个 AIR”判定通过。
- 原报告的首失败根组与“是否达到真实转换/渲染验收”是不同口径；本次不宣称任何真实状态已运行。

## 4. 运行时接口建议（仅建议，不改共享运行时）

1. **入口动作类型**：把状态进入分为 `Omitted`（无 `anim`）、`Explicit{action,ffx?}`、`NoChange`（`anim=-1` 默认参数）三类；禁止把 `Omitted` 归一化为动作 0。
2. **动画状态载体**：独立保存 `AnimationCursor{action, table/ffx, elem, elemTime, curtime, totaltime, loopStart, looped}`，提供 `cloneFromTable(action)`（重新取零播放头）与 `keep()`（保留当前指针与时钟）两种操作；`Omitted`/`NoChange` 用 `keep()`，任何显式 ChangeAnim/StateDef anim/ChangeState anim 参数都用 `cloneFromTable()`，即使编号相同。
3. **状态入口顺序**：`ChangeState anim -> state time=0 -> StateDef 头 -> 同 tick 控制器`；StateDef 转化后目标 `Time=0` 控制器必须可再次重置动画。
4. **模式与动画表**：ChangeAnim2 作为独立动画表选择，不与 ChangeAnim 混用同一编号空间；`ifelse(var(10)=2,1,0)` 这类值应由受限表达式求值器执行，不能静态推断。
5. **回合入口**：保留 `firstAnim=0`（或最小可用动作号）的显式选择与 `ctrl=0`，不要把它当作省略 anim 进入状态 0。
6. **门控**：若前态动画未知、动画表缺失、条件未求值或 `Time=0` 控制器未支持，应显式拒绝/保留诊断，禁止默认给动作 0 或复制静态首帧。

## 5. 待补证据与限制

- 本任务未执行完整参考引擎、Godot/Vulkan 或 NewKOF BattleCore 实机；状态入口/切换结论为固定源锚点 + 模型投影，原生函数仅覆盖动画方法。
- 原包只读，输出为元数据；未验证 `ChangeAnim2` 的完整动画表解析、动态 ChangeState、以及真实状态进入后的逐帧像素/碰撞表现。
- 需后续以真实入场动画上下文构建状态图（含动态 ChangeState/SelfState/对象入口）才能判断 88 个中每个状态的可运行性。

## 独立整合复审口径

历史原包派生数字未重算，保留原基线标注。工具提取符号和数字特征前先过滤引号值（包含不闭合引号的剩余部分），因此身份字符串不再被错误计作触发符号或数字；这些特征仍只是静态元数据，不是完整运行验收。
独立云端复跑：8/9 通过，1 项授权私有数据门禁跳过，0 失败/异常。24 固定源探针案例：9 原生函数 / 15 静态锚点模型；21 锚点。 仅使用固定公开参考源及仓库原创夹具；不等于完整参考引擎或 NewKOF 实机运行。
