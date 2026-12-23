# R19-C 任务 F：真实角色依赖收尾计划

本任务只读取现有统一转换诊断表、授权原包与固定版本公开参考源，产出依赖分组、实施顺序、原创回归设计与验收指标；**未修改共享解析器、运行时、战斗核心或正式包**。基线为最新公开实验提交 `aa8792b`（含 B 的 HitDefAttr 解析修正）；输入 72 组脱敏诊断表 `docs/r19c/hitdefattr-dependency-groups.json` 与授权 `terry.zip`（SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`）同指纹。

- 工具/证据：`tools/R19C_DependencyAudit/dependency_audit.py`、`dependency_roadmap_evidence.json`、`test_dependency_audit.py`
- 本报告所有“首失败组/状态数”均为当前统一转换报告的**首个阻断诊断**，不是已实现能力，也不是剩余开发工作量清单；`potentiallyAffectedObjectGraphs` 只是上界关联，不代表修一项即闭合全部图。

## 1. 先校准口径：数字不是工作量

| 指标 | 实测 |
|---|---:|
| 源状态头（非负 + 全局） | 260 + 3 = 263；非负唯一 258；重复头仅 190、191 |
| 条件全解析唯一状态 | 256（B 修正后由 255↑；解析问题站点 5→0） |
| 诊断根组 / 逐次诊断 | **72 组 / 1083 次**（B 修正后 73→72） |
| 当前生成状态程序 / 依赖闭合状态 / 完整对象图 / 最终链接人物 | 1 / 0 / 0/23 / 0 |
| 首个诊断落在非负状态上的状态数 | 201（另有 57 个无首个状态级诊断，不等于已闭合） |
| 仅有一个根组的状态数 | 180（其中 **88** 个仅卡 StateDef 省略 `anim`；**54** 个仅卡 `native adapter would shadow source state 0`） |
| 对象图 / 最终链接真实角色 | 23 / 0 |

因此 **72 个诊断组不是 72 个独立开发任务**：按机制归并为 14 个依赖簇（11 个公共能力簇 + 1 个直接源语义簇 + 1 个上游连带簇 + 1 个明确不支持/非法簇），其中真正可独立拆分的公共机制约 8 类；上游连带项不计独立任务。状态修复收益必须用重新审计后的 `generated/dependencyClosed` 与原创夹具闭合衡量，不能拿“消掉多少个诊断组”当完成度。

## 2. 依赖分组与优先顺序（全部 72 组唯一归属）

| 顺序 | 簇 | 类 | 组数 | 诊断次数 | 非负所有者状态数（首失败上界） | 依赖 |
|---:|---|---|---:|---:|---:|---|
| 0 | **B / HitDefAttr（待最终整合复核）** | pending-review | —（已从组表移除） | — | — | 不列为新任务 |
| 1 | 源顺序/重复定义直接语义（State 190/191 双定义、重复 AIR 动作） | direct-source-semantics | 2 | 4 | 2 | — |
| 2 | StateDef 省略 `anim` 保留当前动画 | public-capability | 1 | 88 | **88** | — |
| 3 | Source State 0 终端/根中立策略（native adapter 遮蔽） | public-capability | 1 | 54 | **54** | 省略 anim |
| 4 | 局部 PalFX 与对象 `ownpal`（D 取证接口） | public-capability | 1 | 25 | 13 | 状态入口、全局执行 |
| 5 | 对象 Helper 字段/多身份（ownpal、sprpriority、size.x/y、ID 共享状态体） | public-capability | 5 | 19 | 11 | PalFX、全局执行 |
| 6 | 对象 TargetState 接收者转移/返回图 | public-capability | 1 | 6 | 6 | 全局、对象字段 |
| 7 | 中立对象攻击/受击框源抑制 | public-capability | 1 | 3 | 2 | 省略 anim |
| 8 | CMD 有序路由/竞争与动态 var 目标 | public-capability | 4 | 308 | 32 | 槽区间证明、全局执行 |
| 9 | 根/对象整数槽区间与变量声明归属 | public-capability | 3 | 250 | 0（全局所有者） | 省略 anim |
| 10 | 全局/状态表达式运行期符号、重定向、区间 | public-capability | 14 | 44 | 0（全局所有者） | 槽证明、全局执行 |
| 11 | 全局 -1/-2/-3 有序执行与通用控制器语义 | public-capability | 25 | 225 | 0（全局所有者） | 槽证明、表达式 |
| 12 | 受击/格挡状态类型组合适配器（S/H/S、A/H/N、C/H/C） | public-capability | 3 | 3 | 3 | 全局、入口 |
| 98 | 明确不支持/非法语义（调试剪贴板、根 CMD→对象/生命周期、非法 keyctrl/锁存/重复字段） | explicitly-unsupported | 9 | 11 | 4 | — |
| 99 | **上游连带项**（对象创建点未 lowering 18；无字面 CMD 入口 25） | upstream-cascade | 2 | 43 | 43 | 上游机制闭合后重审 |

**能解锁最多状态且可独立先做的公共机制**：
1. **StateDef 省略 `anim`**：88 个状态唯一首失败；固定参考 `compiler.go:7069` 编译该属性、`bytecode.go:5438-5446` 仅在显式 `anim != -1` 时 `ChangeAnim`，省略/`-1` 保留当前动画。当前 `whole_registry.py` 直接 `int(header['anim'])` 得到 `'anim'` KeyError。
2. **State 0 终端策略**：54 个状态唯一首失败；`whole_registry.py` 因 `nativeTerminals={"0":"Standing"}` 与源 State 0 定义冲突而报 `native adapter would shadow source state 0`。Source State 0（`common_kof.cns:30`）含 ChangeAnim/VelSet/AfterImage/Turn/DestroySelf/ChangeState 5050，不能直接假定为空站立；需通过 `rootNeutralState` 受限证明或显式终端契约，而不是删诊断。
3. **直接源语义去重**：State 190/191 双定义与 AIR 重复动作是确定的首定义规则，零新运行时能力即可收口，且直接关系开场链。
4. **PalFX/ownpal**：13 个状态/25 个站点（加上开场 5900 的 Explod `ownpal=1`）；详见 `docs/R19C_PALFX_EVIDENCE.md`，需受限运行时与按可达站点证明。

## 3. 两项追加目标的开场证据

### 3.1 开场 5900 第 4019 行控制条件

- `common_kof.cns:3977` 定义 State 5900；共 8 个源控制器：ChangeAnim(3980)、Explod(3986，`anim=8001, id=78000, ownpal=1, ontop=1, postype=left`)、VarRangeSet(4000/4005)、LifeSet(4013/4031)、**VarSet(4019)**、ChangeState(4038，字面目标 190)。
- 第 4019 行控制器的条件结构（由**真实 AST 与作用域**生成脱敏摘要；不按行号硬编码，字符串字面量一律显示 `<redacted>`，无法解析/未支持节点计为 unknown；保留源码行号仅作定位）：
  - guard（`triggerall`，1 项）：`(!var(39)) = 1`（未置位时允许）；
  - 触发组 1（3 个合取）：`roundsexisted = 0`、`time = 0`、`Life = 1`；
  - 触发组 2（2 个合取）：`p2name = <redacted>` + 作用域 `redirect[enemy](authorname) = <redacted>`；
  - 触发组 3（2 个合取）：另一组 `p2name` + `enemy,authorname` 字面量；
  - 写入：根整数槽 `var(39) = 1`；共 4 个字符串字面量、AST 符号集 `{authorname, enemy, life, p2name, roundsexisted, time, var}`、重定向目标 `{enemy}`、未知节点 0。
  - **反例校正**：① 原创夹具即使把控制器头放在第 4019 行但条件只有 `trigger1 = 0`，摘要只反映 `trigger1 = 0`（无生命/时间/身份条件），证明不再按行号填固定文本；② `enemy,life > 0 && var(39) = 1` 中重定向只包裹其第二参数 `life`，`var(39)` 是**本地槽读**，原前缀猜法已改为 AST 作用域遍历；无法解析的表达式进入 `unknownReads` / `status=partial-unknown`，不静默归为本地或敌方。
- **下游数据流（局部槽，不混淆重定向）**：
  - 局部 `var(39)` 仅 1 处写：5900:4019；局部读仅 2 处：4019 自身 guard 与 **全局状态 -2 的 `LifeSet`（`Terry-2-3.cns:42`）**；该 LifeSet 有 `ignorehitpause=1`、`triggerall` 计数 1、`trigger1` 读局部 `var(39)=1`，并写 Life 字段（`value` 为表达式）。即开场 5900 置位后，后续 tick 的全局 -2 会按该标志修改生命。
  - 另外 16 处是 AST 明确处于重定向作用域内的 `Enemy(0/1),var(39)` **对手槽**读取（`Terry-2-3.cns:1592/1611` 的全局 -2 LifeAdd/PowerAdd，用于 PlayerID/距离判断），不是同一个本地标志；Helper 的是 `fvar(39)` 浮点槽。计划不得把它们算作同槽依赖；未知解析计数为 0。
- **当前覆盖缺口**：5900 的首失败是 `adapter 'anim'`（`state5900Gaps = [e46672…, adapter, "'anim'"]`），因此第 4019 的条件从未进入逐控制器诊断。即使补上省略 `anim`，仍缺：
  1. `p2name` / `enemy,authorname` 名称身份谓词不在当前 `combat_profile.RUNTIME_SYMBOLS`，运行期无角色名/作者名字典；
  2. 根槽 `var(39)` 的写入/区间证明及本地持久化（当前 D2/D3 原生主机只覆盖 VarRangeSet/LifeSet/ChangeAnim/Explod 的受限片段）；
  3. 全局 -2 `LifeSet`（当前 25 个全局控制器簇中的 `global_controller_engine` 子项）执行顺序与生命修改；
  4. 开场 Explod `ownpal=1` 仍受 D 的 PalFX/ownpal 站点证明阻塞（语料级门禁当前报 746，但 746 属不可达 189，见 D 文档；这是门禁粒度问题，不是可忽略的渲染依赖）。
- **验收指标**：在原创夹具中，5900 第 4019 控制器只在其 4 个触发组按真值表成立时写 `var(39)=1`；随后全局 -2 LifeSet 在该标志为真时产生正确 Life（无重复扣减）；名称谓词假时不误触发。真实同源至少要求 5900 生成并进入依赖闭合计数，且重跑后逐控制器显示下一层真实缺口，而不是只见 4019 被跳过。

### 3.2 State 190 双定义：归属、实际选择与可达性

| 定义 | 位置 | 内容摘要 | 参考编译结果 |
|---|---|---|---|
| 特瑞专用开场选择 | `Terry.cns:881` | 开场随机写 `var(0)`（0..2），`time=1` 时按对手名称/`var(0)` 分支到 191/192/193/194/195 | **被选中** |
| 通用 PREINTRO | `common_kof.cns:1355` | 按 `SelfAnimExist(190)` 切动画，`Time=0` 转 191 | **被抑制（未选）** |

- **选择规则证据**：固定参考 `compiler.go:8543-8568` 读取 DEF `[Files]` 的 Cmd、`st*`（自然序）与 `StCommon`；`stateCompile` 依次编译 `st`、Cmd、**StCommon 最后**（`compiler.go:8736-8759`）；跨文件重复非负状态仅在 `states` 中尚不存在时写入（`compiler.go:7499-7501`），同文件重复首定义保留并告警。因 Terry 的 DEF 中 `St=Terry.cns`、`StCommon=common_kof.cns`，State 190 与 191 均由 `Terry.cns` 先入表，`common_kof.cns` 的通用 190/191 后来但被跳过；State 191 同样如此（`Terry.cns:930` 胜出，`common_kof.cns:1372` 被抑制）。
- **可达性与链路**：5900 的第 4038 ChangeState 字面目标为 190；从 5900 忽略守卫的字面图可达 `{0,190,191,192,193,194,195,5050,5100,5101,5110,5120,5150,5201,5900}`。选中的 190 字面出口为 `{191,192,193,194,195}`；191–195 均以字面 0 返回；**189 不可达**，其仅由 181–184 进入（属于胜利后续；189 亦不在开场链）。
- **当前诊断**：统一报告把 190、191 各报 `ambiguous duplicate source state #`（根组 `97ede480…`，共 2 个状态），使 190 及依赖它的开场链无法进入；这是**直接源语义**问题。补正应按“DEF 固定编译顺序的首定义生效 + 诊断被抑制定义”处理，而不是把重复当未知并阻断，也不能让 5900 同时被两个定义影响。
- **验收指标**：原创跨 St/StCommon（含 St1…StN 自然顺序）双定义夹具中，190/191 选中 St 定义、抑制 StCommon 定义并保留诊断；5900→190 可进入、190 按其选中体分支 191–195，191–195→0 的后续仍按终端机制验证；真实同源重跑后 `97ede480…` 组消失且 State 190/191 进入下一层审计，而不是只从 72 组里删掉一行。

### 3.3 开场闭环的最小依赖图（编号）

1. **State 5900 的 StateDef/原生主机接入与省略 `anim` 语义**（`e46672ba…`；当前首失败；D2/D3 已覆盖局部 range/life/explod 片段，但尚未成为完整 5900 生成）。
2. **State 190/191 首定义选主**（`97ede480…` + AIR 重复动作 `a43a9601…`，直接源语义；不依赖新运行时）。
3. **名称身份谓词 + 根槽 `var(39)` 证明 + 全局 -2 LifeSet/表达式执行**（`p2name`/`authorname` 运行期支持 + `variable_bank_proof` + `global_controller_engine`；决定 4019 与 190 的 194/195 分支）。
4. **Source State 0 终端策略**（`d853eafd…`；191–195 返回 0 的必经门）。
5. **PalFX/ownpal 路径证明与受限呈现**（`ec1a1b7a…` + D 文档接口；决定 5900 Explod ownpal 与 189 资源族；不得盲删 746 或把 5120/5201 混为一谈）。
6. **资源缺口**（E 文档：10 键/126 帧/113 动作；其中 189 族与 `8210,30`/`8240,99`/`8300,99`/`8220,99` 是相邻工作；不阻塞开场 5900 的 State 变化本身，但阻塞视觉完整）。

## 4. 可独立开发的实施顺序（每项真正闭合标准）

**阶段 0（待最终复核，不做新开发）**：B 已将 5 个解析站点清零、诊断组 73→72、条件解析唯一状态 255→256；保留为 `pending-final-integration-review`，不占开发排期，不改共享解析器。

**阶段 1（可独立并行，先赢取最多首失败状态）**
1. **省略 `anim` 状态入口语义**：按固定参考仅在显式 `anim≠-1` 时 ChangeAnim；原创相邻状态夹具验证保留动画/切换/快照；验收是 88 个状态去除首个状态头失败后重跑显示真实下一层，只有实际 `generated/dependencyClosed` 的夹具计入闭合。
2. **重复定义首定义选主**：按 DEF 编译顺序（St 自然序 → Cmd → StCommon）实现 190/191 以及 AIR 动作 5061/5910 首定义生效 + 抑制诊断；原创跨文件/重复 AIR 夹具；验收 190/191 选主与 5900→190 进入，而不是仅删组。
3. **Source State 0 终端策略**：验证 State 0 作为 `rootNeutralState` 的受限控制器集合，或显式声明受控终端；原创 `A→0` 夹具；验收 0 与 A 闭合且未证 State 0 仍拒绝（不能把 54 个状态直接标绿）。

**阶段 2（公共执行底座，彼此有依赖）**
4. **根/对象整数槽区间与变量归属**（`variable_bank_proof`，3 组/250 次）：先补槽声明/区间证明，作为 4019 的 `var(39)` 与全局控制器前提；夹具覆盖越界拒绝、快照回滚。
5. **全局 -1/-2/-3 有序执行与通用控制器**（`global_controller_engine`，25 组/225 次）：按控制器种类分批（变量/生命/气/声音/位移/断言/Helper/Explod/AfterImage/NotHitBy/PalFX/Width/EnvColor/Pause/RemoveExplod/VarRandom/TargetState/Clipboard 等）；先框架与 `varset/varadd/lifeadd/lifeset` 等影响 4019 与 -2 LifeSet 的最小集；每类做红→绿原创夹具；验收以实际生成/闭合图中涉及的控制器类别 + 重放一致衡量。
6. **CMD 有序路由/竞争与动态 var 目标**（`cmd_route_engine`，4 组/308 次）：先在已闭合变量底座上提供有界竞争与动态目标解析；验收 32 个动态 var 入口状态在原创 CMD 夹具下唯一命中，无界入口继续拒绝。
7. **全局表达式运行期符号/重定向**（`global_expression_runtime`，14 组/44 次）：按符号类别分批实现，名称身份谓词单列公共能力（`p2name/authorname` 等）；每类固定参考微测 + 表达式真值表；未开放符号保持诊断。14 组不按 14 个任务计。

**阶段 3（对象与呈现能力，可与阶段 2 部分并行）**
8. **PalFX/ownpal 受限运行时**：按 D 文档接口实现 `time/参数/step/暂停/重置/ownpal/AllPalFX`，导入门禁改按可达站点证明；原创夹具验收 189 与 5120/5201 区分、5900 Explod 路径证明。
9. **对象 Helper 字段/身份、TargetState 转移/返回、攻击/受击框抑制**：分别做原创对象夹具；验收对象图 `0/23` 中对应图真实闭合（目前 23 个上界关联不能当收益）。
10. **受击/格挡类型组合适配器**（3 组/3 状态）：逐组合验证后再开放，不泛化为全部受击状态支持。

**不排期**：`explicitly_unsupported_or_invalid`（调试剪贴板、根 CMD→对象/生命周期、非法 keyctrl/锁存/重复字段等，保持显式拒绝）；`cascade`（对象创建 cascade 18 状态、无字面 CMD 入口 25 状态）只随上游修复重审，绝不单独计工作量。

## 5. 原创回归设计与每项闭合验收边界

| 机制簇 | 最小原创回归（不读私有素材） | 真正闭合验收（当前门槛之上） |
|---|---|---|
| 省略 `anim` | 状态 A 设动画 → 下一 StateDef 省略 anim / anim=-1 / anim=B；含检查点 | 前两者保持 A；B 切换；真实重跑显示下一层缺口，实际生成/依赖闭合计数只在夹具闭合后增加 |
| 190/191 与重复 AIR | DEF 含 St、St1、StCommon 跨文件重复 190/191/重复动作块 | 首定义选主、后者诊断抑制；5900→190 可进入；不把重复定义都报“歧义” |
| State 0 终端 | 原创 A→0，配受限 rootNeutralState 与未证明 0 的负例 | A/0 依赖闭合、回放一致；未证 0 仍拒绝；不得用空实现替换源 0 |
| 变量槽 | 全区间/单点/越界/双席根与对象槽写读 + 快照 | 每次读写有声明/区间证明，越界拒绝；快照后值/回滚一致 |
| 全局控制器 | -3/-2/-1 顺序、写后读、暂停/命中停顿、每类控制器字段 | 每类控制器通过独立红→绿夹具；真实报告展示生成/闭合变化，不以删 25 个组计完成 |
| CMD 路由 | 无界冲突、有序竞争、var 目标、双席/单席输入 | 单输入唯一路由；动态目标运行期解析；未证明入口仍拒绝 |
| PalFX/ownpal | D 探针 35 夹具 + 原创 ownpal 对象/回放/暂停/重置 | 按 D 接口；路径敏感门禁区分 189 与 5120/5201；路径重放等价 |
| 对象字段/转移/抑制 | 双 Helper 共享状态体、TargetState 目标接收者、Clsn 抑制对象 | 对象图真实闭合且命中/受击结果符合源；不靠静态投影计数 |
| 资源缺口 | E 的 10 键/126 帧/113 动作元数据 + 授权重算 | 补入同包授权资源或保持明确缺失；不跨角色/不造键；blend/held 独立能力验收 |

**总体验收**：每次提交需给出当前 72 组重算差异、`generated/dependencyClosed`、对象图闭合数、原创夹具通过数、固定参考微测（如有）与快照/回放结果；`independentDiagnosticRootGroups` 下降本身不等于闭合，至少要有对应状态/对象真实依赖闭合和原创回归。主程序/正式包/名册不因本计划自动改变。

## 6. 复跑与本轮实测

```sh
python -X utf8 tools/R19C_DependencyAudit/dependency_audit.py \
  --groups docs/r19c/hitdefattr-dependency-groups.json \
  --archive "$AUTHORIZED_TERRY_ZIP" --def-file Terry-KOF98.def \
  --policy "$AUTHORIZED_POLICY_JSON" --domain "$AUTHORIZED_DOMAIN_JSON" \
  --out tools/R19C_DependencyAudit/dependency_roadmap_evidence.json
R19C_TERRY_ZIP="$AUTHORIZED_TERRY_ZIP" \
R19C_DEPENDENCY_POLICY="$AUTHORIZED_POLICY_JSON" \
R19C_DEPENDENCY_DOMAIN="$AUTHORIZED_DOMAIN_JSON" \
  python -X utf8 -m unittest discover -s tools/R19C_DependencyAudit -p 'test_*.py' -v
```

本机 Windows 实测：**13/13 通过**（`Ran 13 tests in 2.412s`，含 7 个合成依赖/AST/CLI 反例测试、4 个提交证据一致性/脱敏测试、真实原包静态重算 1 项、真实统一重编译对照 1 项）。`globalConsumers` 仅采纳 AST 已确认的本地 `var(39)` 触发读取（重定向 `Enemy(0),var(39)` 不算）；无 `--archive` 的 CLI 仍输出 72 组/14 簇公开诊断信息，并将原包开场证据标为 `source=not-generated`。新增反例覆盖“第 4019 行仅有 `trigger1=0` 不产生固定条件摘要”“`enemy,life > 0 && var(39)=1` 的本地槽作用域”“不可解析条件标 unknown”。真实统一重编译得到 `parseIssueSites=0`、72 根组、1083 次诊断、0 上游连带；非负唯一状态 258，首失败状态 201，单根状态 180（88 仅省略 anim、54 仅 State 0 遮蔽）。未运行完整参考引擎/Godot，未改共享代码；未新增整人物依赖闭合，以上为可执行收尾计划与静态证据。

## 独立整合复审口径

72 组、1083 次与各编译覆盖数字均为旧基线历史快照，云端未重跑私有原包。实验分支 b0c7a97 已实现经证明的跨文件非负 StateDef 选择；本表不表示该阶段仍未开发，也不宣告真实语料闭合数提高。审计输出仅保留数值及明确的引擎符号，其余动态参数、redirectid 和不能确认安全的诊断文字不再回显；负状态重复不应用非负首定义规则。DEF 相对路径优先于归档根同名文件。
独立云端复跑：15/17 通过，2 项授权私有数据门禁跳过，0 失败/异常。包括参数脱敏、相对路径、负状态重复门禁；完整旧真包重编译比较仍未在云端执行。 仅使用固定公开参考源及仓库原创夹具；不等于完整参考引擎或 NewKOF 实机运行。
旧全等重编译测试仍保留原断言，但仅在原 aa8792b 源码 HEAD 且导入器无工作区差异时比较历史收据；后续版本应通过 CLI 输出新报告，不把正确的新诊断变化误判为旧快照回归。
