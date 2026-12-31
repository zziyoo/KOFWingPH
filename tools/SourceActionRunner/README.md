# 通用正状态运行器

`SourceActionBank` 只执行自己的根角色在选招之后的正状态阶段。每个 DEF 编译一次。同一个 `BeginSelected` 和 `Step` 入口接收任意已绑定的非负状态号。入口不选择招式，不装入全局角色表。现有认证路由仍按原有入口运行。

## 从授权包导入

使用 Python 3.11 或更新版本、.NET 8 和 Ikemen GO 源码 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。`PRIVATE` 必须在仓库之外。原包、导入产品、原生编译目录和比较报告都留在私有目录中。

```sh
cd tools/MugenImporter
python3 -m mugen_importer "$ARCHIVE" "$PRIVATE/actions.json" --engine "$ENGINE" --action-bank
python3 -m mugen_importer.combat --archive "$ARCHIVE" --source-domain "$DOMAIN" --policy "$POLICY" \
  --fighter-id Role --visual-id role --output "$PRIVATE/ordinary" \
  --command-bank-engine "$ENGINE" --command-bank-common --action-bank-engine "$ENGINE"
SOURCE_ACTION_ENGINE="$ENGINE" python3 -m unittest discover -s tests -p test_action_bank.py
cd ../..
```

多 DEF 的包使用 `--def-file` 选择。独立导入会输出摘要和 SHA-256。常规导入写出相同的 `source-action-bank.json`，并在 `import-report.json` 的 `sourceActionBank` 下记录 DEF 成员路径和摘要。保留导入器输出的原始字节和可信摘要。参数字典使用原生编译器的求值顺序，重排 JSON 键可能改变随机数或赋值的顺序。

导入器按 DEF 读取 CNS 常量、AIR 和指令文件。状态源按自然数顺序编译 `st/stN`、`cmd`、`stcommon`。仅作为 `cns` 引入的文件不提供可执行状态。跨文件的同号状态按有证据的首定义优先处理，同一文件的重复状态拒绝。外部 `common1.cns` 仅在未被遮蔽时使用固定版本的 `data/common1.cns.zss`，当前支持其中的 0、10、11、12、20、52、100、105、106。原包自带的自定义正状态优先。

## 调用边界

宿主先检查控制权、状态所有权、全局暂停以及选招返回状态。针对 Q293 的 `Selected` 结果，可使用以下调用形式。示例中的 `commands` 是选招器所绑定的指令库，`choice` 是它实际返回的成功结果。这一分支不包含或修改 Q293 选择器。

```csharp
var actions = SourceActionBank.Parse(bankBytes, expectedSha256);
var selected = new SourceActionSelection(commands.Archive, commands.CommandSource,
    choice.State!.Value, choice.Animation, choice.Control, choice.VariableWrites,
    selectedDefMember, selectedDefSha256);
var tick = actions.BeginSelected(selected, origin, facts);
var next = actions.Step(tick.After, nextFacts);
var interrupted = actions.Step(next.After, laterFacts, laterSelection);
```

- 每个角色保留独立的动作库、指令时钟和正状态游标。宿主从本次选定角色的导入记录提供对应的 `selectedDefMember` 和 `selectedDefSha256`。同包的同名 DEF 及 CMD 内容都相同时，相对路径仍可能绑定到不同 CNS。仅单 DEF 包可以同时省略这两个参数。跨包、跨 DEF 或跨 CMD 的选择、跨库恢复均拒绝。
- `origin` 是正状态入口前的真实根角色，含绝对帧、前状态、姿态、朝向、坐标、速度、能量、整数与浮点寄存器、可继承的 AIR 和共享随机数游标。初始寄存器缺项只在读取时拒绝。静态 `Profile` 来自 DEF 指向的 CNS，含生命、能量上限、尺寸、缩放与攻击距离。
- 每帧由 `SourceActionFacts` 提供本帧的实际指令名、接触计时、命中暂停、对手、可见主体及其他依赖。观察到的空集合和未提供的集合含义不同。先应用 `PriorWrites`，再应用胜出选招的 `VariableWrites`。无新选招时，宿主可通过 `PriorWrites` 提供先前阶段产生的增量。
- 宿主在外部裁决改变命中次数时传入 `HitCounts`。没有新裁决时沿用游标，入口尚无计数且保留旧值时不会猜测零值。`HitCountPersist` 先决定是否重置三项计数，`MoveHitPersist` 再决定是否保留接触计时，`HitDefPersist` 最后决定是否保留生效中的判定与攻击距离。每项表达式都能读取前面已更新的计数和计时。
- `After.CurrentHit` 为当前生效的伤害及暂停参数，`After.ActiveHit` 记录原状态、控制器、源行和完整参数。跨状态保留时，先前控制器的结果保存在 `After.InheritedHit`，不会占用新状态中的同号控制器，也不会重新求值。连续 `Step` 自动携带这些信息。重新从宿主进入且需要继承时，向 `origin.HitState` 传入该角色的 `After.HitState`。确认当前没有判定时可以传入 `new SourceActionHitState(actions.Identity, null, null, currentAttackDistance)`。若前一判定未知却需要继承，入口拒绝。
- `BeginSelected` 已执行目标的第一帧。后续每帧只调用一次 `Step`。同帧的 `ChangeState` 或 `SelfState` 放弃旧状态剩余控制器，并立即执行目标入口和控制器。一个阶段最多访问 64 个状态，每帧仅积分一次。空中落地进入 52。
- `Transfers` 按实际顺序列出选招、动作内转移和落地。动作内转移附源控制器序号与行号。`Contact` 是执行完所有重置和转移后的接触计时，不含后续碰撞裁决。
- `Display` 是本阶段结束、推进 AIR 之前的源元素，含源组号、图号、偏移、翻转、混合、缩放、角度和原始局部碰撞框。`After` 保存供下一帧读取的状态与 AIR 时钟。`After.Execution` 使用已有的 `SourceActionState`，包含触发记录、寄存器和已求值的伤害与停顿参数。`SourceControllerProgram` 的共用判断、整数运算、变量写入和命中参数捕获保持既有认证接口。
- `AirTime` 与从 1 开始的 `AirElement` 共同确定帧。零时长元素可能在首次进入、循环边界和直接定位时与另一元素共用同一时钟。若入口继承了显式定位的动画，应同时传入元素号。未指定时按自然播放解析。无穷保持只允许末元素为 -1，有限循环必须至少有一个正时长元素。
- `ReadAir(animation, clock, element)` 给出该时刻的元素、原始时长序列、总时长和循环起点。存在被拒绝的 AIR 时，`OwnActions` 返回空引用，宿主不能用残缺列表判断动画不存在。
- `Local.Attack` 和 `Local.Hurt` 是按角色尺寸缩放后的局部 Clsn1 和 Clsn2，`Local.Player` 是按姿态与 Width 计算的局部 Clsn3。它们未作世界坐标或屏幕转换。`PlayerBox` 可以在宿主指定的时序边界重新计算身体框。Clsn3 的 `Left` 和 `Right` 是有符号边界，构造 `SourceActionOpponent` 时用 `Front = box.Right` 和 `Back = -box.Left`。
- 命中暂停时不推进动作时钟或物理，只允许 `ignorehitpause` 控制器运行。普通控制器和位移控制器各自保留触发索引及周期计数。全局暂停、借用状态以及命中暂停中需要延迟初始化的新转移，交还宿主处理。
- `Effects` 按触发顺序记录本帧请求。命中参数只在激活时求值一次。Width 和 AttackDist 的局部数值可随游标恢复。支付伤害、守卫、击退、接收者状态、碰撞裁决、生成对象、播放声音与绘制仍由宿主负责。

## 拒绝与诊断

`Rejected` 为无法安全编译的状态，`RejectedAnimations` 为无法执行的动画，`Guarded` 列出可能触发的未实现控制器、参数或后续条件。`ExternalControllers` 列出本阶段之外的源控制器，包含选招、负状态和 `+1`。常规报告的 `compiled` 包含有条件拒绝的状态。任何计数都不表示角色获准上场。

导入摘要分别给出有条件拒绝的控制器类型和数量 `guardedControllers`、拒绝位置的类型和数量 `rejectedSites`、选招控制器数 `selectionControllers` 与其他阶段未执行的控制器 `externalControllers`。最后一项按状态号和类型分组，`+1` 沿用原生编译器内部编号 `-10`。详细源行保留在私有动作库。

`triggerall`、同编号的多行、各编号间的备选保留各自的短路边界。单行旧 CNS 中的布尔运算按原生顺序求值。只有前面的条件确实跳过了未知行时才可继续。命中屏障、读不到所需实时事实、缺少目标或动画、循环超限时抛出 `SourceActionRefusedException`。其 `Issue` 含状态、源文件、行号、控制器类型和原因。未成功返回时不发布局部写入、随机数、位移和效果。

已覆盖传统 CNS 的自有根状态、320 × 240 坐标、有限与末帧保持 AIR、循环、零时长元素、动作转移、常用地面及空中位移与控制、变量更新、部分只读重定向和常用命中参数。外部动画表、未知方言、任意 ZSS、复杂插值、跨角色写入、Helper / Projectile / Explod 的生命周期、负状态调度、推挤和战场边界等仍不闭合。`GlobalEffectsLinked` 与 `BattleAdmitted` 始终为假。

## 私有原生回归

常规 Core 测试不需要原包或原生引擎。可单独运行 `dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~SourceActionBankTests`。

```sh
python3 tools/SourceActionRunner/check.py --engine "$ENGINE" --out "$PRIVATE/check"
python3 tools/SourceActionRunner/check.py --engine "$ENGINE" --out "$PRIVATE/selected" \
  --archives "$ARCHIVES" --selections "$PRIVATE/selections.json" --strict
python3 tools/SourceActionRunner/check.py --engine "$ENGINE" --out "$PRIVATE/live" \
  --live-source "$Q294_CHECKOUT"
python3 tools/SourceActionRunner/check.py --engine "$ENGINE" --out "$PRIVATE/physical" \
  --live-source "$Q294_CHECKOUT" --archives "$ARCHIVES" --physical "$PRIVATE/physical.json" --strict
python3 tools/SourceActionRunner/check.py --engine "$ENGINE" --out "$PRIVATE/ground" \
  --live-source "$Q294_CHECKOUT" --archives "$ARCHIVES" --ground-matrix --strict
```

需要 Go 1.27 及该引擎的 Linux 原生构建依赖。脚本核验 98 份源码、配置和着色器输入，在新的私有目录用 `raw` 标签构建测试进程。仅补齐平台日志和未使用的渲染入口。原生一侧实际加载 DEF、编译 CNS、执行选中正状态、更新物理和 AIR。两侧都从初始条件和外部事件独立推进。原生轨迹和静态属性只用于比较，不输入 Core。

默认样例来自仓库自有的四组源文件、额外自编的测试角色及其旧版本变体。每条轨迹逐帧比较状态、前状态、控制权、姿态、当前及下个元素、碰撞框、二进制浮点位移与宽度、能量、60 个整数及 40 个浮点寄存器、随机种子、接触与命中计数、当前 HitDef 的伤害和停顿。游标逐帧序列化后重新执行。这里测的是静止对手条件下的正状态阶段，不包含完整战斗调度。

外部选招文件为数组，每项需要 `archive`、`commandSource` 两个小写 SHA-256 及非空 `cases`。多 DEF 时同时提供 `definition` 和 `definitionSource`。每个 case 至少含 `name` 与实际选中的 `state`，可携带 `animation`、`control`、`variableWrites`，以及 `previous`（0 或 11）、`facing`（1 或 -1）、`gap`、`ticks`、`seed`、`power`、初速度、初始高度、初始完整寄存器和 `tape`。具体字段见 [cases.py](cases.py)。测试默认起点为零寄存器、静止站立、20 帧，使用原包时应按实际选招前提提供输入。事件只允许按 `tickNo` 递增的接触、命中计数、命中暂停和命令名，不接受逐帧目标状态或坐标。

可选的物理输入测试从 Q294 工作区 `a774f135707c0dbfbdc6f5b344a719d89db9f9dc` 读取并核验四份源码，在私有目录构建临时项目。该项目使用 Q292 指令时钟、Q293 有序选招、Q294 的实时事实和本分支的执行器。每一帧都用自己当前的正状态游标构造双方事实。原生一侧用同样的初始条件和物理掩码独立推进指令时钟，执行原包 `-1` 和正状态。两边逐帧比较指令名集合、实际胜出状态和动作输出。每次选中时还比较 `BeginSelected` 与从同一现场调用 `Step` 的完整结果。正式 Core 和普通导入不依赖这个临时项目。

`--physical` 与 `--selections` 互斥，使用相同的文件归属字段。每项 case 要求 `name` 与 `keys`，可指定 `seat`（0 或 1）、`previous`（0 或 11）、`facing`、`gap`、`power`、`variables`、`floats`、`seed`、`ticks`。不接受目标、选招写入或命令名。`keys` 的每一项是按 `SourceCommandKeys` 编码的世界方向和按钮电平。样例 `[2,10,8,136]` 表示下、右下、右、右加 X。两侧先各执行一帧初始正状态。首个选招必须恰好出现在最后一项物理输入上，之后按键全部释放，仍继续检查选招竞争。`ticks` 包含选中当帧。重复选招、未证明的读写或不支持的执行路径均导致本项测试报错。当前限于可控站姿或蹲姿，静止同角色对手，不含自动方向准备、其他全局阶段、碰撞和伤害裁决。

`--ground-matrix` 对同一私有目录下各个不同摘要的 ZIP 运行相同的 32 组物理输入。每个席位测试 A、B、X、Y 的近身（40）、远身（120）和蹲姿（55），另测三种向前的方向指令和 A 与 X 同按。每项观察 90 帧，默认零寄存器，蹲姿从 11 开始，其他从 0 开始。这是统一初始条件下的测试集。若授权包依赖先前的全局初始化，应改用 `--physical` 提供已知初始条件。多 DEF 时也需使用显式文件归属。输入没有对应招式、出现提前或额外选招、缺少条件等均记为拒绝，不会填入期望状态。无法导入或运行的包单独列出，后续包继续执行。

私有 `summary.json` 分开列出内置样例、同包双 DEF、可选物理输入和外部选招。只有完整比较的轨迹计入 `matched`。拒绝前成功执行的前缀仍逐帧比较，另记 `refused` 和 `issues`。加 `--strict` 时，任何外部选招拒绝也导致非零退出。物理模式额外记录 `choices` 和含选招前输入帧的 `liveContexts`。物理用例的 `prefix` 含胜出前输入，`positivePrefix` 单列从选中起的帧数。`observedNeutral` 仅表示观察到 0 或 11 且可控。

## 已验证范围

| 输入 | 原生逐帧一致 | 比较帧 | 观察到可控的 0 或 11 |
| --- | ---: | ---: | ---: |
| 六份自有样例包，包含旧版本变体 | 208 / 208 | 3,696 | 194 |
| 另一个自有包，两个同名 DEF 共用相同指令 | 8 / 8 | 160 | 8 |
| 同一批样例，双席位、双朝向物理选招后执行 20 帧 | 116 / 116 | 2,320 | 112 |

第三行含 2,376 次原生与 Core 独立选招比较，其中 56 帧在胜出前。覆盖近远分界、蹲姿、同时按键、多段方向、先前选招写入与胜出覆盖。四条轨迹在观察期内进入 0 时仍不可控，符合源行为。以上均不涉及用户原包。全局副作用、完整对局及角色准入仍待单独验证。

另对六份自有单 DEF 样例逐一运行 `--ground-matrix`，不与上表重复累计。192 条中有 98 条完整执行 90 帧，8,820 帧逐帧一致。其余 94 条均拒绝，包含 88 条在最后一个物理采样上未选中状态，以及 6 条由固定版本选择器报告不支持 `size.ground.front`。这些项目只比较拒绝前已成功执行的部分，严格模式返回非零状态。

### 真实旧版 DEF 的引用顺序兼容

固定版本 `compareNatural` 把 `st` 与 `st0`（或 `st1` 与 `st01`）视为同一个排序键，Go map 的同键先后不确定。因此正状态导入只在同排序键不同成员的完整 StateDef 编号集合互不相交时使用确定的规范顺序；有任何竞争定义则拒绝，不猜赢家。旧版 CNS 重复引用同一个成员时只保留首读；不同成员、不同状态以及正状态原有首定义优先规则不变。这里不宣称负状态已经执行。

这项兼容测试验证了五份授权旧版源包可用同一导入入口产生动作库，普通导入与独立导入逐字节一致：519 个正状态编译成功（其中 305 个包含运行时条件障碍），352 个正状态明确拒绝，3 个 AIR 动作明确拒绝。源包及产物不随仓库发布。以固定共享场景、原生先前证实的选中状态进行 Core 独立入口与逐帧保存恢复检查，72 个方向用例中 34 个完整执行 20 帧，合计成功执行前缀 758 帧。其余实际缺口包括 `playerpush`、`afterimage`、`win`、目标转移和真实 Helper 读取；这些不计作完整战斗或原包原生一致性验收。本次独立环境的原生重建缺少 GL、SDL2 和 FFmpeg 开发依赖，未运行上述原包的原生对照。
