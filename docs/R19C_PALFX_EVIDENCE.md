# R19-C 任务 D：PalFX 原生语义取证

本任务只做只读取证、原创最小夹具与固定参考引擎探针；**未实现或修改任何共享运行时、导入器、战斗核心或正式包**。固定参考为 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`；探针运行前逐一校验 9 个公开源文件的 Git blob SHA-1（`image.go`、`render.go`、`bytecode.go`、`char.go`、`system.go`、`compiler.go`、`compiler_functions.go`、`anim.go`、`common.go`）。原包只读，输出只含元数据；未上传原包、提取素材或原包逐字源码。

**证据等级（逐项记录在 `palfx_reference_evidence.json` 的 `cases[].evidenceGrade`）**：
- `native-function-measured`（20 项）：直接执行从固定源抽取的 `newPalFX/refresh/step/sample/clear/getFinalPalFx` 与原样 `palFX.runSub`，验证默认值、单位、时间/正弦/叠加数学与清除行为。
- `static-source-anchor-plus-model`（15 项）：Helper/Explod `ownpal` 归属、暂停/`tickNextFrame` 门控、回合/匹配重置使用原创手写 Go 投影（模型）；其中只调用的 PalFX 原语是原生执行，**不是完整 Char/Explod/System 生命周期或完整引擎实机实测**。对应源码锚点由 `anchors`（16 项）单独校验。

- 工具/证据：`tools/R19C_PalFxAudit/palfx_reference_probe.py`（固定源码抽取 + Go 探针）、`palfx_corpus_audit.py`（只读语料元数据）、`palfx_reference_evidence.json`、`palfx_corpus_metadata.json`、`test_palfx_audit.py`
- 读取的授权原包：`local-mugen/terry.zip`，SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`

## 1. 参数、单位与默认值

控制器参数由 `compiler_functions.go:1460-1602` 读取，`bytecode.go:6483-6603` 的 `palFX.Run/runSub` 应用；字段/刷新在 `image.go:27-455`。

| 参数 | 语义与单位 | 默认/存储 | 备注 |
|---|---|---|---|
| `time` | int 逻辑 tick 数；`0` 禁用，正数倒计时，负数（如 `-1`）不定长 | 0 | 每次执行控制器先清除旧状态再设置；`refresh` 在扣时器之前 |
| `color` | 浮点颜色系数；写入 `evalF/256` | 1 | 与 `cinvert`/灰度变换相关；`eColor` 可再叠 `sincolor` |
| `hue` | 色相偏移；写入 `evalF/512` | 0 | 触发读取时 `palfxvar2(2)` 返回 `eHue*256` |
| `add` | 3×int 加色 | 0,0,0 | 写入后可直接受 `sinadd` 叠加 |
| `mul` | 3×int 8.8 定点乘色（256=1.0） | 256,256,256 | shader 乘数为 `eMul/256`；`mul` 可超 256 并有 `Clamp` 处 |
| `sinadd` | `r,g,b[,cycle]` 三通道正弦加色 | 0,0,0 | 第 4 参数为负时反号并取绝对值作周期；`cycle<=1` 不生效 |
| `sinmul` | `r,g,b[,cycle]` 三通道正弦乘色 | 0,0,0 | 同上；实际加到有效 `eMul` |
| `sincolor` | `amplitude[,cycle]`；有效颜色加 `sin*(amplitude/256)` | 0 | 同上符号/周期规则；`cycle<=1` 不生效 |
| `sinhue` | `amplitude[,cycle]`；有效色相加 `sin*(amplitude/512)` | 0 | 同上 |
| `invertall` | bool 反相 | false | `invertblend<=-2 && eInvertall` 时有效 `eInvertblend=3` |
| `invertblend` | int，`Clamp(-1,2)` | 0 | MUGEN 1.1 且没有 Ikemen 版本号时缺省为 `-2`（`palFX.Run` 及 `getPalfx`）；AllPalFX 强制 `Clamp(0,1)`，BGPalFX 固定 `-2` 后在应用处设 `-3` |
| `redirectid` | 重定向角色 ID | 省略 | `getRedirectedChar` 解析；仅重定向，不改参数表达式求值者 |

`PalFXDef` 结构还有 `interpolate/iadd/imul/icolor/ihue/itime` 字段，供内部/其他效果使用；固定版本的 `palFXSub` **没有**暴露插值控制器参数，因此不能把它们当作源语言已支持的 PalFX 控制器参数。AllPalFX 无重定向；BGPalFX 保留旧 `id/index` 目标参数（已弃用，作用到背景调色板而非角色）。

## 2. 更新顺序、持续时间与覆盖规则

1. **控制器执行（源顺序）**：`palFX.Run` 先 `getRedirectedChar`；若目标 `!ownpal` 则直接返回（共享父调色板的 Helper 不能自己写 PalFX）。取/建 `crun.palfx` 后无条件 `clearWithNeg(true)`：重置全部 `PalFXDef` 默认值与 `sintime`，`allowNeg=true`；然后按源字段顺序执行 `runSub`。因此一次 PalFX 控制器是**替换**当前局部效果，不在旧效果上叠加；即使只写 `add=0,0,0, time=1`，也会清掉旧效果并产生一个 1-tick 的可见效果。
2. **角色步进**：`char.go:12689-12706` 的 `actionFinish` 仅在 `!c.pauseBool && c.palfx != nil && c.ownpal` 时 `step()`。`step()` 先 `refresh()` 再 `tickTimers()`（`image.go:285-356`）：`refresh` 按 `time!=0` 设 `enable`，计算静态或插值有效值及四项正弦，再规范化 `eInvertblend`；`tickTimers` 把所有大于 0 的 `cycletime` 的 `sintime` 各推进 1（取模），若处于插值且 `eiTime<itime` 则加 1，最后若 `time>0` 则减 1。
3. **Explod 步进**：`char.go:2284-2300` 在 `!e.pauseBool` 且 `sys.tickNextFrame()` 时，若 `palfx != nil && ownpal` 才 `e.palfx.step()`；Explod 自己的 `pauseStatus`（`char.go:2096-2119`）还区分 `supermovetime/pausemovetime` 与 `ignorehitpause` 及父角色 `acttmp`。
4. **全局效果**：`System.action`（`system.go:2830-2908`，`matchPaused` 早退后）在 `tickFrame()` 内先 `charList.action()`，随后无条件 `sys.allPalFX.step()`、`sys.bgPalFX.step()`；不经过角色 `pauseBool` 或 Explod 门控。匹配级 `resetMatchData`（`system.go:2684-2685`）重置两者；回合重置 `resetRound` 不重置这两个全局对象。

**持续时间与叠加口径**（探针 35 项 = 20 原生函数实测 + 15 静态源锚点＋模型，加 16 项源锚点，全部通过；模型项不等于完整引擎实测）：

| 场景 | 行为 |
|---|---|
| `time=1` 设置后当次 `step()` | `refresh` 时仍为启用并计算有效值，`tickTimers` 扣至 0；随后渲染 `sample()` 仍可见该有效值（剩余原始值 0） |
| 下一次 `step()` | `time=0` → `refresh` 设 `enable=false`，`sample()` 回落 identity |
| `time=0` | 下一次 `step()` 立即禁用；有效值不参与渲染 |
| `time<0`（如 `-1`） | `enable=true` 且 `tickTimers` 永不减 `time`；直到被新 PalFX 清除/重置 |
| 连续两个 PalFX 控制器 | 第二个先清空再应用；旧 `add/mul/color/hue/sin` 全部消失 |
| 局部 `PalFX` + `AllPalFX` | 局部 `enable` 时按 `stacked` 叠加（add 相加、mul 按 `/256` 相乘、hue 相加、color 相乘、invertall 异或）；局部禁用时 AllPalFX 直接生效（`TT_sub` 除外）；`ignoreAllPalFX` 可绕过全局 |
| 遮挡/暂停 | 见下表 |

**暂停/时钟矩阵**：

| 载体 | 暂停门控 | 时钟结论 |
|---|---|---|
| 根角色/独立 Helper 的局部 PalFX | `actionFinish` 仅看 `!c.pauseBool`（系统 `pausetime/supertime` 与 `pauseMovetime/superMovetime` 决定），**不检查 `hitPause()`** | 系统暂停且未获 movetime 豁免时冻结；命中停顿期间角色动作虽停，局部 PalFX 计时仍随 `actionFinish` 推进 |
| Explod 自有 PalFX | `!e.pauseBool && sys.tickNextFrame()`；`pauseStatus` 含 `ignorehitpause` 和父角色停顿 | 普通/超级暂停、命中停顿都按各自 `*movetime`/`ignorehitpause` 冻结或推进 |
| AllPalFX / BGPalFX | 无角色 `pauseBool` 门控；`System.action` 每逻辑 tickFrame 步进 | 角色/场景暂停期间仍推进（源码注释明确 BGPalFX 如此） |
| 重置 | 根回合重置：`roundsExisted>0` 时 `c.palfx.clear()`，否则 `newPalFX()`；Helper 重置 `c.palfx=nil`；匹配重置新建 AllPalFX/BGPalFX | `clear()`/`clearWithNeg()` 只重置 `PalFXDef`、`allowNeg`、`sintime`，**不直接写 `enable=false` 或清有效值**；下一次 `refresh` 才按 `time=0` 关掉并让 `sample()` 回落 identity |

> 证据等级提醒：上表中角色/Explod 门控行（`pause_freezes_local_but_global_steps`、`pause_freezes_explod`、`tickNextFrame_gate_freezes_explod`）与重置行（`round_reset_*`、`match_reset_global_inactive`）属**静态源锚点＋模型**，不是完整引擎循环实测；AllPalFX/局部效果的数学叠加（`stack_own_and_all` 等）属原生函数实测。

**重要边界**：`clearWithNeg` 不重置 `enable` 和旧 `e*` 字段，只重置定义；因此接口不能把“已 clear”误当作“立即不可见”，必须在下一次 `step/refresh`（或显式刷新）之后读取 `sample()`。`sample()` 对 nil/disabled 一律返回 identity（`eMul=256, eColor=1`）。

## 3. 对象与根角色调色板关系

PalFX 有两层互相独立的数据：`PalFXDef`/有效颜色数学（`add/mul/color/hue/invert/sin`）与 `PalFX.remap []int`（调色板索引映射）；`RemapPal` 和 `PalFX` 不是同一操作。

| 宿主/选项 | 证据等级与规则（PalFX 原语原生实测；归属/门控关系为静态源锚点＋模型） |
|---|---|
| 根角色 | `getPalfx()` 优先返回自身 `palfx`，否则沿父链取；首建时默认初始化；根 `ownpal` 使 `actionFinish` 与 `palFX.Run` 生效 |
| Helper `ownpal=1` | 新建独立 `PalFX`；出生时深拷贝父 **remap**（再应用本位点 `forceRemapPal`）；**不复制**父当前活跃 `PalFXDef/e*` 效果；父之后修改局部效果或 remap 不影响子 |
| Helper `ownpal=0` | `h.palfx = c.getPalfx()` 指针别名并继承 `ignoreDarkenTime`；父之后写局部效果/步进后子读到新 `e*`；子自身不能运行 PalFX 控制器（`Run` 检查 `!ownpal` 提前返回） |
| Explod `ownpal=1` | 新建 `PalFX`；`PalFXDef` 取创建点 `palfxdef`（含 Explod 插值初始化）；非 commonFX 时复制父 remap 并应用本位点 `remappal`；创建末尾调用 `refresh()` 但**不扣时**；之后在 Explod 更新门控内 `step()`；不复制父当前效果 |
| Explod `ownpal=0` | 沿用父的调色板/局部效果指针；受父效果后续写入影响；不拥有独立计时 |
| 全局 AllPalFX | 独立于角色/对象 `ownpal` 的全局调色效果，经 `getFinalPalFx` 叠加在局部效果之上；ownpal 隔离的是对象的局部 PalFX/remap，不是全局 AllPalFX |

## 4. Terry 语料只读结论与第 746 行阻塞定位

- `var(39)` 归属按共享表达式解析器的真实 AST 作用域遍历（`redirect,target` 只作用于其第二参数），不再按前缀字符猜测：作用域反例 `enemy,life > 0 && var(39) = 1` 中 `var(39)` 是本地读而非 `enemy` 槽；真实语料复核仍为 1 写 / 2 本地读 / 16 重定向读（`enemy(0/1)`）/ 0 未知；解析失败会进入 `unknownReads` 而不是误归本地或敌方。
- 原始语料文本扫描发现 **9** 个 `type=palfx` 块（`palFxSiteCount=9`）；当前统一导入器 IR 只识别 **8** 个，缺少 `Terry-2-3.cns:1909-1910` 的空头 `[state ]` 块（固定参考 `compiler.go:7246-7249` 的 `stateCompile` 只检查前缀 `state `，该块属于 `Statedef -2`；此项为静态对照，不等于已实机运行）。其余 8 个位置与 R19-F28 记录一致（Terry.cns:746 + Terry-2-3.cns:372/1480/1540 + common_kof.cns:2221/2357/2408/3130）。
- 9 个站点参数均为字面值（无动态参数表达式），但触发条件各异：

| 位置（文件:类型行） | 归属状态 | 参数（字面） | 触发类别 | 由 5900 字面转移图可达（忽略条件） |
|---|---:|---|---|---|
| Terry.cns:747 | 189 | `add=0,0,0; time=1` | 仅 `time=0` | 否 |
| Terry-2-3.cns:373 | -2 | `add=60,60,60; time=1` | `gametime`+`var` | 否（全局） |
| Terry-2-3.cns:1481 | -2 | `add=100,0,110; mul=220,220,220; time=5` | `enemy/authorname/fvar` | 否（全局） |
| Terry-2-3.cns:1541 | -2 | `add=-50,150,150; time=1` | `teammode/enemy/name/authorname/fvar/numenemy` | 否（全局） |
| Terry-2-3.cns:1910 | -2 | `add=255,0,0; time=8` | `gametime/enemy/name/authorname/fvar` | 否（全局；IR 未收录） |
| common_kof.cns:2222 | 5120 | `time=1`（add 默认 0） | `time=0` | 是（经 0→5050… 字面边，忽略守卫） |
| common_kof.cns:2358 | 5201 | `time=1` | `time=0` | 是（同上） |
| common_kof.cns:2409 | 5210 | `add=128,128,128; time=3` | `time=0` | 否 |
| common_kof.cns:3131 | 5616 | `time=1` | `time=3` | 否 |

- **开场 5900 自身**有 8 个控制器：`ChangeAnim`(3980)、`Explod`(3986, `anim=8001, ownpal=1, ontop=1, postype=left`)、两个 `VarRangeSet`(4000/4005)、`LifeSet`(4013/4031)、`VarSet`(4019)、`ChangeState → 190`(4038)。字面状态图从 5900 可达 `{0,190,191,192,193,194,195,5050,5100,5101,5110,5120,5150,5201,5900}`；**189 不可达**，189 的字面前驱只有 `{181,182,183,184}`（胜利后续）。
- 因此：“`Terry.cns` 第 746 行阻塞开场 5900 Explod” 的准确含义是：当前导入器 `helper_presentation.py:38-56` 的 `_static_palette_gap` 对整个语料做保守扫描，只要存在任一 `palfx` 控制器，`ownpal` 对象就报 `ownpal requires dynamic palette semantics: palfx at …:746`；**它并非 5900 运行时真正读取第 746 行**，第 746 行属于不可从开场字面图到达的 189，且其参数是 `add=0,time=1` 的字面中性色效果（仍会清除 189 之前的局部效果并持续 1 tick）。这是需要“路径敏感/按站点证明”的门禁问题，不是可在画面上忽略的依赖。
- 同时也**不能**直接删除该门禁：字面图可达的 5120/5201 也有 PalFX；且 189 是胜利路径真实后继。正确收口需要按实际可达站点证明，并具备下述有界接口。

## 5. 现有机制可表达 vs 必须新增

**现有机制可直接表达（无需新增运行时语义）**

- 静态选定的单一 ACT 调色板、DEF `Pal.Defaults` 解析与对象出生调色板身份（R19-F27 静态子域）。
- PalFX 控制器“清除旧效果并换成新字面参数集”的参数解析/默认值（全部为字面值时可在编译期固定）。
- 固定版本的 `time` 正数倒计时、`time=0` 禁用、`time<0` 不定长、Default/字段单位等规则，可作为受控适配器校验条件。

**必须新增公共能力（不能静默删除或硬编码常量）**

1. **每个根/对象的局部 PalFX 状态与快照**：`time/add/mul/color/hue/invertall/invertblend`、四项 `sin` 的 `sintime/cycletime`、`enable`、`allowNeg`、有效值 `e*`；支持控制器清除-替换、`step` 先 `refresh` 后 `tickTimers`、`time=1` 最后一帧可见、回合/匹配重置；快照需保存时钟与配置（否则重放/回滚后颜色漂移）。
2. **三类步进门控**：角色 `!pauseBool && ownpal`（命中停顿不冻结、系统暂停按 movetime 冻结）、Explod `!pauseBool && tickNextFrame && ownpal`（含 `ignorehitpause/pausemove/supermove` 语义）、全局 AllPalFX/BGPalFX 每 `tickFrame` 步进；需要明确检查点回放时的 tickFrame/tickNextFrame 边界。
3. **呈现合成**：局部有效值 + AllPalFX 的 `stacked`（add/mul/color/hue/invertall/invertblend 规则）到 shader/调色变换；`invertblend` 的 MUGEN 1.1 默认与 clamp 差异。
4. **对象/根关系**：Helper 与 Explod 的 `ownpal=0/1` 出生捕获规则（remap 深拷贝 vs 指针别名；局部效果不复制；Aliased 子不能运行自身 PalFX 控制器；Explod 创建 `refresh` 不扣时），以及 `PalFX.remap` 与 `PalFXDef` 分离。
5. **导入门禁的路径/站点证明**：将“语料任意处存在 PalFX 即拒绝所有 `ownpal`”细化为按目标对象/状态可达性与实际观察点证明；至少区分 189（非开场可达）与 5120/5201（可达）以及全局 -2 站点。

**建议接口（本轮只建议，不实现）**

```text
SourceLocalPalFx {
  ownerRef: actor/object instance;  // root/helper/explod identity, not shared tree only
  effect: { time, color, hue, add[3], mul[3], invertall, invertblend,
            sinAdd[3], sinMul[3], sinColor, sinHue, cycle[4], sinTime[4] }
  enabled: bool; allowNeg: bool;
  // step boundary: refresh() then timers(); render samples effective values
}
PaletteRelation {
  remap: [paletteIndex] | null;   // copied vs aliased at birth
  ownpal: bool; sharedOwner: ActorRef | null;
}
```
验收必须覆盖：字面参数、替换清除、1-tick 可见边界、四项正弦的 `refresh→tick` 相位、暂停/命中停顿矩阵、回合/匹配重置、Helper/Explod 独立 vs 共享、AllPalFX 叠加与 `ignoreAllPalFX`，以及上述 Terry 站点中至少 189 与 5120/5201 的路径区分。

## 6. 复跑命令与实测结果

```sh
R19C_PALFX_REF_SOURCE=<pinned Ikemen-GO checkout> R19C_PALFX_GO=<go.exe> \
  python -X utf8 tools/R19C_PalFxAudit/palfx_reference_probe.py \
  --source "$R19C_PALFX_REF_SOURCE" --go "$R19C_PALFX_GO" \
  --out tools/R19C_PalFxAudit/palfx_reference_evidence.json
R19C_TERRY_ZIP="$AUTHORIZED_TERRY_ZIP" R19C_PALFX_REF_SOURCE=<pinned> R19C_PALFX_GO=<go.exe> \
  python -X utf8 -m unittest discover -s tools/R19C_PalFxAudit -p 'test_*.py' -v
python -X utf8 tools/R19C_PalFxAudit/palfx_corpus_audit.py \
  --archive "$AUTHORIZED_TERRY_ZIP" --def-file Terry-KOF98.def \
  --out tools/R19C_PalFxAudit/palfx_corpus_metadata.json
```

本机 Windows 实测：参考探针 **35/35 夹具通过（20 原生函数实测 + 15 静态源锚点＋模型） + 16/16 固定源锚点通过**（9 个 blob 哈希校验）；审计测试 **8/8 通过**（含真实原包 2 项与探针集成 1 项；无环境变量时 5 项自包含测试仍运行，其余 3 项跳过；含 `enemy,life > 0 && var(39) = 1` 作用域反例与逐项证据等级断言）。未运行完整参考引擎或 Godot 渲染，未修改任何共享代码。

## 独立整合复审口径

本收据的原包计数为 DS 已上传的历史资料，云端未读取原包或重新计算。最终树移除了 DEF Info 姓名、作者和显示名等非数值身份字段；开场参数、变量写值及 redirectid 仅保留数值/已知引擎符号，其余记为 dynamic。DEF 相对路径先于同名归档根路径。字面转移图按原始状态体并集统计，只是静态上界，不等于已按选择器闭合的运行图。原始远端 D 分支未经历史重写。
独立云端复跑：9/10 通过，1 项授权私有数据门禁跳过，0 失败/异常。35 源探针案例；20 原生函数实测 / 15 静态锚点模型；16 源锚点。 仅使用固定公开参考源及仓库原创夹具；不等于完整参考引擎或 NewKOF 实机运行。
