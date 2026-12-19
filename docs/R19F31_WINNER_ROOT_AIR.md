# R19-F31：已封闭的胜利根 AIR 与原生命令的小域读取

基线 F30 `ef6a6dc`。本轮首次把明确选择的胜利分支连到实际根角色的源 AIR 动画及它的元素级子对象出生。实现是**受限原创隔离合同**；没有把授权特瑞的任一 180–187 链当作已运行角色。

## 实现与范围

- **真实裁决后调用。** 仅明确声明的胜利分支进入已存在的 MatchSession `WinnerOutro`，选中的是裁决胜方而非普通 CMD 入口。固定选择时钟、胜因、240 帧硬截止、暂停和 F30 计划指纹沿用。旧 F26/F29/F30 不必添加任何字段，不因为研究模式而新开胜利演出；训练不走这一候选功能。
- **源 CMD 小域。** 作者可用唯一解析成功的 DEF `cmd` 成员中已证明的单个 `/$x`、`/$a`、`/$y`、`/$b` 字面 Hold 合同代替手写按钮。需唯一、精确的来源、明写 `time=1`、实际 `buffer.time=1`、无歧义的恒等 Remap 与实际经门禁的刷新；仅同成员唯一且明写 `command.buffer.time=1` 的 Defaults 可作为缓冲来源，普通 CNS 里的同名段及未证明的隐式默认不能代替。后续按脚本原顺序判定，不把从未采样、实际输入 neutral、门禁 reset 合并。只在明确有关闭前奏的 **KO** 域启用源命令。原生默认超时输入不可见，当前不适配；F30 已有的显式 raw TimeOver 不变。原生在动作冻结期间仍可能刷新 CMD，隔离合同不把它转换成 “等恢复后读”；合法 KO 入窗已无战斗冻结，枝内无再开冻结的逻辑，恢复进被外部强制冻结的选择段明示拒绝。
- **根 AIR 与出生同拍。** 每条枝有独立 source StateDef/Action，字面中性表头、真实正帧区间、唯一独立资源、显式单次 `AnimElem` 事件。核心再校验 `winnerTick == decisionTick+1+首 n−1 元素实际时长和`；偏移不从渲染帧数或手填数字推导。分支第一次执行后的呈现根帧是 AIR tick 0，元素零点上的子出生在同一份权威状态可观察。根角色仍按原 BattleState 定位和朝向，此专用视图不改变动作判定、速度、能量或位置。有限 AIR 播完在本原创合同持最后一帧至结算；这与原版正时长 AIR 默认循环不同。循环、零／负帧、缺资源、根副作用及普通战斗调用此域仍拒绝。
- **实际隔离场景。** Linux Godot Mono 在启动绑定检查源 Action、完整正帧区间、未重定时的 clip 与真实 atlas 区域，然后实际 FighterVisual 画胜方根；不借空闲、几何或其他素材假画。渲染重复调用不推时钟，下一轮或结算不会保留根视图／对象。继续使用既有 v40/format11 快照，不新增快照字段；配置指纹迫使同一根方案。

## 固定公开参考

沿用 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`；Go 1.24.4 公共固定源码探针新增 **29／29**、与模板合计 **56／56**。实际调用 parser、commandUpdate、Command.Step/Name、输入门、Win/CMD 和 AIR 方法，外围设备输入用受控桩。同一固定版本额外复跑独立裁决探针 **24／24**，与该微测分开。没有在该探针内运行私有角色或整个参考对局。

- [命令注册与默认值](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L8597-L8729)先取 DEF 的 cmd 文本，再读取该文本中的 Remap／Defaults／Command；不读取任意状态成员中的命令。
- [按钮解析](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/input.go#L2327-L2369)在攻击按钮分支不把 `$` 当方向宽松／通配，四个实际按钮独立映射；这里不从 `$` 推断方向、松开、组合、多按钮或多帧缓存。
- [角色命令刷新](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13861-L13944)：失去采样、真实中性和输入门清缓冲不同。首次重开采到持续物理键时会重建年龄；不能直接把 State 180 的 Time=0 当作输入已开。角色动作暂停不必然关采样；同一参考的 TimeOver 默认持续封门。
- [AnimElem 编译](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L4284-L4304)与 [AnimElemTime](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/anim.go#L619-L632)证明受限正时长表上的 1-based 元素零点。源 State entry 初始化在当前控制器之前，anim.Action 推进其后；不能从图像编号推导，不能把含零时长的歧义帧当作相同模型。

## 私有原包还是哪些阻塞

同一授权原 ZIP、完整 DEF、固定原策略，实际取 DEF 默认 ACT4；原件、报告细节和局部生成物留在私有工作区。**228 根／30 对象**解析、局部生成 **0／1**（187）、**0／23 真实对象图闭合**、**34／35** AIR 源精灵引用匹配。真实可运行的配置、最终链接和运行验收仍是 0。

- 4／4 个真实单键 Hold 的**本地 CMD 声明**通过精确成员及显式默认检查（Terry.cmd:385–407，Defaults 本地及恒等映射均可追溯），不代表 180 或任何原生分支已获准入或实跑。相同策略下 F30 和 F31 的私有覆盖报告逐字节相同。
- 原包 180（Terry.cns:46–148）的有序变量加随机、TimeOver/Helper8100/var(16) 门控、Time=200 兜底，以及保护、胜利延长、根动作、HUD、声音尚无整链。不存在可以直接把原版 180 改叫本轮原创选择器的证明。四个方向均保留为未移植候选。
- 181（:154–294）和 183（:427–567）各含 2 次 VarSet、3 声音、1 子创建、3 AssertSpecial、4 Explod，以及真实后继；并非本轮中性根分支。各源 AIR 元素 5／8 的开头分别是 **32／50**；真实根 AIR 分别有 **36／54** 个正前缀 tick，然后进入 **-1** 最后一帧，不能改成有限 AIR 或人为寿命。真实 185/186 飞行→187、187 的一张正时长帧默认循环及父动态效果边界仍要单独证明。

下一步把根前奏和退出控制器建成可复用的可证入口，保留真实门控、随机顺序及保护义务；再明确 `-1` 终端保持、音/Explod/AssertSpecial 作用域及分支到实际子图。不关闭任一旧门禁换覆盖率。

## 验收与复跑

- BattleCore Release 同云与 F30 对照 **4494／4594** vs **4482／4582**，新增 12 通过、0 跳过；100 项历史夹具缺失逐名同错，差异 0。专项包含 12 项 F31、18 项 F30 与 19 项 F26/F29；Named CMD 错误 Remap、同名对不同按钮、无关闭前奏、未证明冻结、手填错误元素时间等入口不放行。
- Python 同云全量 **311／359** 通过 vs F30 **305／353**，47 个既有缺件跳过与唯一既有 Linux Windows URI 断言逐项同因；F31 **6／6**、累计 F **95／95**、R19-E **7／7**。负例包括异成员寄放、重复 DEF cmd、未知／重复默认或映射，以及未满足真实 AIR 元素的出生。
- 原创统一入口解析／局部生成／依赖闭合／链接均为 2 根战斗动作／6 对象状态（4／4 对象图）；另有 **3 个**显式胜利根呈现方案，不冒充新增战斗动作。一个 atlas 页、14 个 AIR／27 帧。标准 named KO 在真实 MatchSession **6／6、396／396** 帧恢复；开窗 F15、根元素 1 初显 F19、子在 F20 同步根元素 2、F28 结算。与引擎现场从不同起始帧开赛，绝对逻辑号不同。独立四个 dotted name 变体经真实统一入口 **32／32、1296／1296 帧**：每键两席分别验证闭门内按放、跨开门长按、晚按和真正超时不启 named。另用 raw-only 原创 **12／12、738／738 帧**核对 KO 与真实超时可继续走本轮源 AIR（包括标准 named 实验未选中的 fallback 根姿势），不把测试局数算新状态数。
- **实际 Godot Linux Mono 4.7.2 headless 隔离场景 4／4**：两个席位各测源 A Hold、显式 B Edge；实际分别加载 root 3117／3118 的原创图集。每局 9 个根呈现帧、7 个可见子样本，根在逻辑 F34 首帧，F36 根元素 2 与子首帧同拍，F43 结束清空。没有验证屏幕像素、真实 GPU/Vulkan 或 Windows；没有访问用户电脑。程序集按项目精确 Godot.NET.Sdk 4.7.2 构建 0 警告、0 错误。
- 重生成的旧源链对照 F30 raw KO／超时 12／12＋522 帧，F29 2／2＋90，F27 2／2＋80，F26 2／2＋80，F25 4／4＋356，F10 26／26＋554，回执或原始输出逐字节相同。

```sh
git init "$EVIDENCE/reference"
git -C "$EVIDENCE/reference" fetch --depth 1 --filter=blob:none https://github.com/ikemen-engine/Ikemen-GO.git 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0
python tools/R19F/reference_f31_sampling_air.py tools/R19F/reference_winner_branch_lifetime.py "$EVIDENCE/reference" --go "$(command -v go)"
python tools/R19F/winner_outro_acceptance.py --root-animation --out "$EVIDENCE/owned"
dotnet run --project tools/R19F/WinnerRootReplay -c Release -- "$EVIDENCE/owned/generated"
dotnet build NewKOF.csproj -c Debug
# 用匹配版本 Mono 对 scratch 项目完成基础导入，再运行专用隔离显示探针：
"$GODOT_MONO" --headless --editor --import --path "$PWD"
python tools/R19F/cloud_winner_root_presentation.py --godot "$GODOT_MONO" --out "$EVIDENCE/scene"
```

私有复跑仍用 SHA256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`、`Terry-KOF98.def`、策略 `5e87a5dfa07a92119ecf7cff6a8574dce6fe4806ebc9a72b0fa25ef89d091216` 和 `act_request='def-default'`。只提交脱敏聚合和项目原创夹具；不更新 main、正式包、设置、隐藏名册或性能，PR 继续草稿。
