# 假零原版取证 | Width 与互击优先级

**结论**　`Width(edge=20,0)` 给朝向前方的屏幕限位和镜头跟踪留出 20 个角色坐标单位。地图硬边、推挤宽度、攻击范围各有独立判定。260 和 265 只在动画第 3 元素写这条 Width，出攻击框时该窗口已过。260 的 `6,Hit` 与 265 的 `5,Hit` 在双方都有有效普通打击时体现为高者单中、同级 Hit 双中。高方打不到或低方免疫时，低方仍可命中。只有两个攻击框相交不会造成伤害。

本报告以 [120f087](https://github.com/zziyoo/KOFWingPH/commit/120f087ac95e19c16d74e102559d17740ad5b4d1) 为仓库基线。范围限于指定 Ikemen-GO 提交、授权包和下列脚本入口。未测试 Godot/C# 内核，也不据此判定移植是否通过。下文带行号的代码结论来自静态核对，带场景名和 `t` 的数字来自本轮运行。

## 证据入口与口径

- [场景索引](width-priority/index.csv) 的 `table`、`line`、`lastLine` 指向每个场景的完整逐帧区间。查看时可用 `line + t` 找到对应 CSV 行。分别有 [Width 基本对照](width-priority/width-core.csv)、[其他状态](width-priority/width-specials.csv)、[260](width-priority/priority-260.csv)、[265](width-priority/priority-265.csv)。[清单](width-priority/manifest.json) 给出每局输入计划、初始条件、原日志与文件 SHA-256。
- **无素材入口实测**。使用本地全包 `V1.3克隆Zero（2000版）.zip`，逐一核对 R17 的 45 个成员。以 `Zero2k0Boss.def` 9–17 为加载依据，仅在临时 DEF 省去 16、18–30 的媒体引用，CMD、CNS、AIR、BossAI 文件原字节不变。复用基线 R19T、前次观测层及空界面。种子 1337，双方 Life 1500，抑制 -3，输入走命令缓冲，未直接写假零状态、坐标、优先级或生命结算。结果仅说明这个入口的逻辑行为。
- `Z` 是被测假零，`O` 是对手。除 `native`、`native_guard`、`w_air` 和 `w1400_mid` 用原包假零作对手，其余均用[原创对照角色](../../tools/CloneZero/duel_control.py)。该角色站立推挤前后各 12，受击框固定，按引擎 HitOver 恢复，不复刻假零的滑退和倒地。下文分开报告原包镜像与量具反应。空场地的坐标系为 320×240，X 正方向向右，位置取引擎世界 X，快照小数保留到 0.001。
- `t=0` 为 before-command 首次 RoundState=2。按键是探针在根角色实际读取到的物理输入，逐帧与计划比对。默认 Z 在 P1，向右。260 在 t5–6 按前+x。265 在 t5–6 按下+x，400 于 t8 命中，t9 扣 56，t10–11 缓冲前+x，t19 进入 265。左右镜像的“前”随初始朝向换向。路径见 `Zero2k0.cmd` 768–798，`Zero2k0.cns` 1518–1525、1559–1589，`Zero2k0.air` 1694–1708。**265 的 90 与前置 56 分账**。索引汇总整局损失，正文优先级表只算焦点交锋。
- 采样顺序为输入、prepare、控制器执行、轨迹跟踪、推挤及重绑定、双向几何快照、逐方向判定、after-collision、globalTick、相机更新与帧末。详见 [system.go 2912–2953](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2912-L2953) 和 [char.go 14890–14952](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14890-L14952)。表内 `tmZ` 在几何快照取值，普通推进帧常比执行控制器时的 Time 大 1。以 `writes`、`zSet` 中的实录 Time 判断触发点。源码行号一律指未打补丁的提交或完整包内原文件。

## Width 的静态归属

[compiler.go 7189–7255](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L7189-L7255) 以 Statedef 组织控制器。邻近控制器的显示标签有 `State -2`，不能单凭标签把本段移到全局。载入的状态文件中共有以下五处 `edge=20,0`。

|所属 Statedef|Zero2k0.cns 行号|条件|Zero2k0.air 动作起行|
|---|---|---|---|
|260|1322、1354–1357|第 3 元素起，严格早于第 4 元素，前 4 段为 1/2/4/6 帧|1574|
|265|1425、1450–1453|同一条件，前 4 段为 1/2/2/2 帧|1634|
|1000|3175、3262–3265|早于第 4 元素|2221|
|1300|4510、4612–4615|本状态每次可执行时|2777|
|1400|4942、4972–4975|本状态每次可执行时|2997|

另有真正的全局规则 `Zero2k0_-2.cns` 672–676。选中的 EnemyNear(var(58)) 非空中且其 BackEdgeBodyDist ≤ 5 时写 **5,0**。引擎在 [char.go 12236、12285、12338–12344、12443–12469](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12236-L12469) 的非暂停且无本体 HitPause 的 prepare 分支清零修正量，随后执行 -2、-1、当前状态。普通控制器还受 [bytecode.go 5070–5075、5199–5208](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5070-L5075) 的 HitPause 规则约束。同帧后写覆盖前写。状态变化本身不等价于清零。

### 三种边界及朝向

1. **屏幕限位**。[bytecode.go 10229–10264](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L10229-L10264) 分别写 `widthEdge` 与 `widthPlayer`。本组无重定向，前后量 F/B 为 20/0。[system.go 2819–2825、2850–2861](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2819-L2861) 由镜头、缩放、屏幕内缩和相机极限得到屏幕活动区间 [L,R]，已换算到角色单位。对可跟踪且开启 ScreenBound 的角色，[char.go 10315–10348](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10315-L10348) 在面右时限于 [L+B,R−F]，面左时限于 [L+F,R−B]。站立 FrontEdgeBodyDist 为朝前屏距减 F，BackEdgeBodyDist 为朝后屏距减 B，兼容模式空中与躺地另有偏移，见 char.go 5642–5661、5781–5799。
2. **地图硬边**。同一函数随后按 StageBound 将 X 限于缩放后的 leftbound/rightbound，未减 F/B。触发器 StageFrontEdgeDist 又有单独的相机极限与地图界限组合公式，见 [char.go 6410–6434](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6410-L6434)。本轮未测试平台或缩放变化。
3. **推挤**。[char.go 10485–10517](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10485-L10517) 由基础尺寸与 `widthPlayer` 构建尺寸框。[14524–14570、14641、14732–14800](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14524-L14800) 检查推挤开关、尺寸及通常的 Clsn2 相交，移动后再次限位。因而屏幕限位能间接影响推开结果。原包 `Zero2k0.cns` 17–25 的地面后/前宽为 16/15，空中为 12/11。

相机另在 [char.go 12752–12795](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12752-L12795) 用插值位置加朝向后的边量更新左右极值，再由 [camera.go 337–375、542–580](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/camera.go#L337-L375) 的 tension 与平滑逻辑处理。由此可以出现 X 不变但镜头移动的情况。

### 实测窗口、清除与换边

|场景|逐帧结果|
|---|---|
|`w260_hit/whiff`|t5 入 260，t8–11 每帧写 20/0，执行 Time=3–6。t12 元素 4，prepare 已清零，未再写 20|
|`w265_hit/whiff`|t19 入 265，t22–23 写 20/0，Time=3–4，t24 清零|
|`w260_wall_r/l` 对 `w_idle`|对手背靠 ±145，关闭其推挤。攻击组 t8 先清旧值 5，-2 写 5，当前状态再写 20，位置 ±135→±125。t12 只剩 5，位置没有弹回。闲置组 t8 只写 5，X=135。[示例行 228](width-priority/width-core.csv?plain=1#L228)|
|`w_other5/other6`、`w_air`|对手地面背距 5 时 t7 写 5，背距 6 时不写。原包对手贴墙 t3 起按上，t8 的顺序是 W5、W20、O50。对手刚在该帧后段起跳，t9 才是只有 W20，t12 为 0，不能用 t8 末的 A 倒推 -2 读到 A|
|`w_pause/super`|O 在 t9 按 y 或 z。t10–14 记录冻结，prepare 保留 20，无 reset、无重写。t15–16 恢复执行并重写 20，t17 回到 5|
|`w_interrupt`|t9 被 O 的 x 打中，帧末 5000 仍留 20。t10 受击震动剩 6，边量已清零，[行 3499–3500](width-priority/width-core.csv?plain=1#L3499-L3500)|
|`w260_corner_r`、`w_guard`|t24 命中或被挡时前量均为 5。t25–34 本体 HitPause 计数从 10 到 1，保留 5，未清零也未执行 Width。t35 才清零重写 5。此处直接测到保留的值是 **5**，260/265 第 8 元素接触不能当作本体 HitPause 保持 20 的实测|

转身条件见 `Zero2k0.cns` 1349–1352、1445–1448，Time=0 且 P2Dist X<0。另见 [bytecode.go 10346–10358](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L10346-L10358)、[char.go 6746–6759、6981–6989](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6981-L6989)。`turn` 列分别记录引擎 autoTurn 和脚本 Turn。

- `w_turn` 让 Z 坐 P2，O 在 t5 用 b 换边。记录为入 260 前的自动转向。`w260_turn` 走下+x 起手，O 在 t7 从 25 越过 Z 到 −75，400 打空，t10 前+x 通过 `Zero2k0.cmd` 809 进 260，捕获 `turn/260/0/-1`。t13–16 以前方在左执行，t29 X=−41 并命中。相同指令的 `w260_cancel` 从 −50、50 起步，未换边，保持面右。
- `w265_turn` 的 O 在 t18 越到 −45，t19 有 `turn/265/0/-1`。`w_swap`、`w265_swap` 改在 t9、t22 越过，均未在 Width 窗口内转身。`w_swap` 中 Z 仍向右走到 141，t45 回到 0 时才自动面左。边量随实际朝向解释。

### 实测距离、位置与镜头

**有效距离**。固定镜头、两侧各内缩 15 时，活动区间是 [−145,145]，地图默认 [−1000,1000]。除明确开启推挤的样本，近距离限位组关闭 O 的 PlayerPush，以便让 Z 进入距边界不足 20 的区域。

|场景|输入或单项变化|测量|
|---|---|---|
|`w_gap19/20/21`|t7 真实前距 19/20/21|t8 X 分别从 126/125/124 到 125/125/124，只有第一组限位。FrontEdgeBodyDist 为 0/0/1。另两组 `gap4/5` 在 t7 都已被全局 5 限至 140，不能当成两个独立的实际起点|
|`w260_tight_r/l`、`w265_tight_r/l`|Z、O 从 ±130、±134 起步，O 背距 11|分别 t8、t22 截至 ±125，无 -2 的 5。同样位置取反，两次 PosAdd 后 X 为 ±141|
|`w_back`、`w_inset`|前者 Z 背靠左边，后者与 wall_r 同坐标但内缩为 0|背靠左边且面右时 t8 仍为 −145。内缩为 0 时右界为 160，t8 的 135 不受 20 限制|
|`w_map`|硬边 ±100，Z=93，O=100|t8 仍为 93，未被挤到 80。t21 的 X 依次为 101、101、100，t23 为 108、108、100，依次取限位前、屏幕后、地图后|
|`w_map100/map1000`|t8 同按 b+s，O 到 86 并启用推挤，Z 正写 20|同样的 21 单位推挤重叠。硬边 100 时 Z 的 [103.5→103.5→100](width-priority/width-core.csv?plain=1#L1972)，O 到 65。硬边 1000 时 Z 到 103.5，O 到 75.5|
|`w_push/push_idle/overlap`|从 0、10 起，前两组 t9–12 按 s 启用推挤|t9 有 20 和没有 20 两组均重叠 17，推至 −8.5、18.5，关闭推挤仍为 0、10。Z 的 player 始终 0/0，地面尺寸 X 为 −16/15|
|`w260_move`、`w265_move` 及 `_l`，对 `w0_move`|镜头行程 ±160，tension=50，Z/O 在 ±102、±108|Z 世界 X 保持 ±102。面右跟踪范围从 102/102 扩至 102/122。260 t8–11 帧末镜头依次 2、3.75、5.25、6.5，265 t22–23 为 2、3.75。面左取负。关闭攻击的两组镜头均为 0。260 在 t12 清除 Width 后仍停在 ±6.5|

**空挥和命中**。`Zero2k0.cns` 1405–1409、1498–1502 分别在第 6、7 元素偏移 1 时 PosAdd 8，按 [char.go 7821–7823](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7821-L7823) 乘朝向。`w260_hit/whiff` 的 t21、23 和 `w265_hit/whiff` 的 t29、31 都测到 Z 从 −25→−17→−9。空挥组只让 O 在接触前一帧后撤到 95。t24 或 t32 的 Z 均为 −9，命中组 O 留在 25。命中给 Z 带来停顿，回状态 0 分别在 t55、63，空挥分别在 t45、53。两步位移均晚于 Width 窗口。

**墙角分解**。下列坐标按右墙给出，左右成对的 `corner_r/l` 与 `wall_r/l` 取反。

- `w260_wall_r` 关闭推挤，t8 退至 125，t21 到 133，t23 加到 141 后由全局 5 限至 140，贴得过近而空挥。`w260_corner_r` 正常推挤，Z 从 105 起，t8 没有截断，t23 从 113 加到 121，再被推挤退至 118，t24 命中 125。[行 352](width-priority/width-core.csv?plain=1#L352) 将加位移和推挤分别列出。
- `w_guard` 与上例同位置，t22 起按后，t24 挡住。t25–35 记录 -2 写 vx=−13.75，t35 从 118 退至 104.25，t54 到 32.119。直接命中组 t35 仍为 118。依据为 `Zero2k0_-2.cns` 517–525 的 MoveGuarded 分支。
- `w265_wall_r` 从 135 起，400 命中后 t9–19 的 -2 写 vx=−5.75，t19 进 265 时到 129.25，t22、23 分别为 116.677、113.675，写 20 时没有限位。t32 在 119.082 命中，t33 起写 −10.35，t43 到 108.732。`w265_corner_r` 从 105 起、正常推挤，t22 已到 86.677，t32 在 89.082 命中。对照 `tight_r` 中 O 背距 11，没有前述退速。可核 `Zero2k0_-2.cns` 488–515 的背距 ≤10、目标、MoveContact 与 ignorehitpause，`Zero2k0.cns` 51、1329、1425–1438 的摩擦及不同初速度处理，以及 [char.go 10107–10133](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10107-L10133)。

### 其他三处的独立实测

三个指令都从 t5 起每步两帧。1000 用下、下前、前、前+x，1300 用前、下、下前、下前+y，1400 用下、下前、前、前+a。见 `Zero2k0.cmd` 260–263、272–275、302–305、557–564、581–588、653–661。各组均在 t11 入招。

|场景|观测和对照|补充源码|
|---|---|---|
|`w1000_far/near`|远处空挥，近处首次接触 t24。均为 t11–15 写 20，t16 第 4 元素开始为 0|CNS 3262–3265、3542–3546|
|`w1300_far/near`|远处空挥，近处首次接触 t26。t11–73 最终前量 20，[t74](width-priority/width-specials.csv?plain=1#L530) 先 1300 写 20，再落地切 1301 写 30。t132 已回 0 仍留 30，t133 清零|CNS 4608–4615、4891–4905、4923–4938|
|`w1400_near/far/mid`|近、远均空挥，t11–99 写 20，t99 切 0 仍留 20，t100 清零。中距原包对手 t47 接触，t74 [先 20 后 50](width-priority/width-specials.csv?plain=1#L1438)，t88 入 1402 仍留 50，t89 清零|AIR 3037–3088 的攻击框在前方 100–139。CNS 4987–5011、5051–5079、5097–5114。后续 1402 的 TargetLifeAdd 在 5152–5170，不算优先级样本|

以上 3 组只用于定位 Width。1000、1300 的近距样本未测到下一帧仍为正的本体 HitPause 与 20 同时存在。

## HitDef 优先级

### 原包与引擎静态核对

|原包位置|写入与命中条件|伤害与防御|停顿与反应参数|
|---|---|---|---|
|`Zero2k0.cns` 1369–1403，优先级在 **1379**|`!var(9)` 且 AnimElem=8，S,NA，MAF，**6,Hit**|向上取整 (18+var(5)) × fvar(1) × 1000/145，guardflag H|命中 11/11，防御 11/9，地面 17，空中 60，地面 Y 速度 20、击倒|
|同文件 1465–1496，优先级在 **1475**|同条件，S,NA，MAF，**5,Hit**|向上取整 (13+var(5)) × fvar(1) × 1000/145，guardflag M|同组停顿和时间参数，地面仅给 X 速度|

`Zero2k0.air` 1603–1608、1663–1668 的第 8 元素各有 3 个正常推进帧的 Clsn1，前后元素没有该攻击框。出招状态、HitDef、实际相交是三件事。解析见 [compiler_functions.go 1877–1901](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler_functions.go#L1877-L1901)、[bytecode.go 8295–8297、8604–8637](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L8295-L8297)。

1. [char.go 14890–14945](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14890-L14945) 先按 ReversalDef、HitDef 等类别与 ID 排序，推挤后逐方向检查。没有把 6 和 5 作为这一步的排序键。
2. [char.go 14147–14180、14216–14217](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14147-L14217) 先看连击许可、已命中目标等，再进 [hittableByChar 11168–11252](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11168-L11252)。该函数的接收者是**被攻击方**，日志统一用进攻方视角。先判属性、已打过该目标、反击 HitDef 是否有效等。属性检查包括 [11038–11142](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11038-L11142) 的 hitflag 和 HitBy/NotHitBy。
3. 本组为地面普通打击。进攻方数值更高，放行这一关。更低，只有对方反向检查成立才拦截。反向检查还要满足目标关系、属性、对方 Clsn1 对本方指定框以及纵深。相等则检查 Hit/Miss/Dodge 等类型。允许通过后仍要查正向纵深、实际框和 hitResult。普通 HitDef 的目标框默认是 Clsn2，见 [char.go 1054–1060](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L1054-L1060)、[10849–10954](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L10849-L10954)。`pass=1` 不能直接读成命中。
4. [char.go 12472–12481、11412–11444](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11412-L11444) 结合实际防御位和 guardflag 分流。待扣伤害在 [11915、11930](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11915-L11930) 累积，受击状态实际扣血见 [12549–12554](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12549-L12554)。未对投技、ReversalDef、飞行道具、随机分支、其他版本作同样断言。

### 同帧互击实测

`p260_*` 和 `p265_*` 的焦点帧 T 分别是 **t24、t32**。对照角色按 x 当帧进入 200，用 S,NA，37 点，5/7 停顿，地面 12。默认初始 X 为 −25、25，焦点位置 −9、25，两个方向都能打中。假零实录 var(9)=0、var(5)=0、fvar(1)=1。表内伤害顺序为 **Z 实扣 / O 实扣**，在 T+1 入账，不含 400。括号为碰撞帧末状态 Z/O。

|后缀|对 260 的对照 priority|对 265 的对照 priority|260 实扣及状态|265 实扣及状态|
|---|---|---|---|---|
|low|5,Hit|4,Hit|0 / 125 (260/5000)|0 / 90 (265/5000)|
|tie|6,Hit|5,Hit|37 / 125 (5000/5000)|37 / 90 (5000/5000)|
|high|7,Hit|6,Hit|37 / 0 (5000/200)|37 / 0 (5000/200)|
|miss|6,Miss|5,Miss|0 / 125 (260/5000)|0 / 90 (265/5000)|
|dodge|6,Dodge|5,Dodge|0 / 0 (260/200)|0 / 0 (265/200)|

`low_swap/tie_swap/high_swap` 只交换玩家席位，保留位置、朝向和相对按键。六组交换后的伤害与上三行相同，实际检查顺序 ZO 变为 OZ。两招都可用 5,Hit 和 6,Hit 横向比较，例如同一个 6,Hit 对手与 260 互中，却能单中 265。`miss` 的对照进攻方向走 equal，反向成立并被挡。`dodge` 两向都如此。

### 几何、免疫与防御实测

以下三位依次为 **Z 的 Clsn1 对 O 的 Clsn2、相反方向、双方 Clsn1 相交**。每行都有 p260 和 p265 两个同名后缀样本。框交叠按推挤和重绑定后的坐标检测，未用攻击框两两相交替代反向资格。不同场景的对照角色框见 `duel_control.py` 59–70。

|后缀|T 的三位|测得的判定与结算|
|---|---|---|
|tie|111|同级 Hit 双方实扣|
|apart / apart_high|110|攻击框上下错开。同级双方实扣，O 高一级时仅 Z 扣 37|
|tips|001|O 在 T−1 用 c 后撤 70，间距 104。两方通过资格判定，正向均打不到，零伤害|
|long|011|同样后撤，换长框。较低的 O 反向检查为假，Z 扣 37|
|short|100|较高的 O 只有短框打空，较低的 Z 反向检查为假，O 扣 125 或 90|
|veil|111|O 同时按 a+x 获得 5 帧 NotHitBy。Z 在 attr 被挡，O 虽低一级仍命中 37|
|immune|100|O 只按 a。Z 被 attr 拦住，双方无焦点伤害|
|back_attack|111|O 后+x 同时出招，防御位为 0，低一级被打中|

`stand/crouch` 从 T−2 连续 8 帧按后或下后，对照角色在 T 的防御位都为 1。站防两招均 result=2，0 伤害，帧末 150。蹲防对 260 为 result=1，扣 125，帧末 5000，对 265 为 result=2，0 伤害，帧末 152。此处 260 的 ground.type 为 Low，能否挡住仍要按 guardflag H 判断。

### 时序和多段实测

- `early` 让较低的 O 在 T−1 出招，Z 先中 37，T 已是 5000，无该次 260/265 HitDef。`late` 让较高的 O 在 T+1 按 x，输入已采到，但 O 在 T 已受击，未进 200。这两例不构成同帧比数值。
- `return1/2/3` 先在 T−1 后撤，分别在 T+1、+2、+3 按 b+x 归位并以低一级出招。前两例仍在第 8 元素，Z 仅在 T 写过一次 HitDef，归位帧反向成立，Z 单中。第三例到第 9 元素，Z 仍有优先级和属性，但几何变为 010，O 的反向检查失败，Z 在 t27 或 t35 中 37。见两张优先级表各自的第 1855、1964、2073 行起。
- `double` 的 O 在 T 以高一级命中 37，Time=3 再写低一级的第二个 HitDef。260 组 t24、32 和 265 组 t32、40 各有两次接触，次帧分别扣 37、19。第二次 Z 正受击，未再次拿原招的优先级抵消。`cut` 对调两段等级，第一段被打断，第二段没有写入。`extend` 在 T−2 用短框先挥空，Time=2 切换长框与高一级的第二段，T 只有新的 ID 202 命中 19。对照代码见 `duel_control.py` 72–99、168–195。样本使用同状态内两次独立 HitDef。

### 停顿、硬直、实际恢复

[char.go 11653–11674、11730–11751](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11653-L11751) 在地面受击存在非零 Y 速度时读取空中 hittime，并对未声明 IkemenVersion 的正命中时间加 1。因而 260 为 60+1，265 为 17+1。防御此处为 17，默认值链见 char.go 936–943。攻击方 HitPause 与受击方 hitshaketime 分列，不能相加当成可行动时间。下表是实录。停顿用“碰撞后→帧末”表示，恢复是从 T 起首次看到帧末 Ctrl=1 的相对帧号。

|单方命中或格挡|攻击方 HP|受方 shake / hittime / ctrltime|Z 恢复 t|O 恢复 t|
|---|---|---|---|---|
|260 对 low|11→10|11 / 61 / 17|54|97|
|265 对 low|11→10|11 / 18 / 17|62|62|
|O 的 high 对 260 或 265|6→5|7 / 13 / 12|45 或 53|32 或 40|
|260 站防成功|11→10|9 / 17 / 17|54|51|
|265 站防、蹲防成功|11→10|9 / 17 / 17|62|59|

**同级互中**。Z 在 P1 时，[260 t24](width-priority/priority-260.csv?plain=1#L135-L136) 与 [265 t32](width-priority/priority-265.csv?plain=1#L143-L144) 均为碰撞后 HP(Z/O)=11/0，交换后为 0/6。帧末双方 HP=0，震动仍为 7/11。下一帧 260 组生命为 1463/1375，265 组为 1463/1354。260 组 Z/O 首次恢复在 t45/97，265 组在 t53/62。静态对应 [char.go 14219–14226、14306–14324](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14306-L14324) 的版本修正和 gethit 检查，以及 [13071–13153](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L13071-L13153) 的受击切换、清零与递减。原 DEF 第 4 行版本未赋值，实际 Z 的 MUGEN 版本数组为 [0,5]，原创 O 为 [1,0]。两者的 Ikemen 数组均为 [0,0,0]。参见 [compiler.go 8540–8549](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/compiler.go#L8540-L8549)。受击计数递减见 char.go 12581–12589、12636–12638，HitOver 见 5849。

**原包镜像复核**。`p260_native` 的 O 在 t24 末进 5000，t36、37、38 依次为 5030、5050、5100，t42 转 5101，t61 转 5110，t91 转 5120，直到 t118 恢复。与对照角色的 t97 有明确差异。`p265_native` 的 O 在 t30 已从起手恢复，t32 再中 90，t44 为 5001，t62 恢复。`native_guard` 两例都以站防进入 150，t34 或 t42 到 151，t51 或 t59 到 140 且 Ctrl=1。原包状态见 `Zero2k0_common.cns` 899、940、998、1251、1332、1565、1709、1929、2028、2074、2200 起。镜像使用原包反应，表中对照角色的恢复时间只适用于该角色。

## 数据字典与复现

共 **113 局、13,310 个双人帧**。四张帧表从各局 t0 起一直到固定终点，覆盖无接触帧。原始 NDJSON、stdout、stderr 留在忽略的 build 目录。本仓库只包含数值观测、配置指纹和原创工具。原始日志哈希标识本次记录，复现时应从固定条件和逐帧语义核对结果。

|字段|读法|
|---|---|
|case / t / frame / zero|场景、相对帧、原日志帧、Z 的实际席位。inZ/inO 为实采按键，按方向及按钮顺序拼接，`-` 为空。O 的 b/c 是相对向前/后步进，s 临时启用推挤，a 为 NotHitBy，x 为出招，y/z 为两种暂停。步长默认 70，特例见清单 control.step|
|st、tm、ae、x、end|前四项为推挤后、首次命中前的状态、计时、元素和坐标。endZ/O 和 endXZ/XO 为帧末状态和坐标。z12/o12/clsn11 只量根角色几何，不含资格检查|
|toZ / toO|按受方记为“攻击状态/结果/新增待扣”，1 命中，2 防御。paid 为 cz_life 实付，life 为帧末生命，TargetLifeAdd 另计。索引 contactsTo 前缀为 t，loss 为整局生命差|
|width 表|edge0、prepared、front/back、edgeEnd 依次为本帧开始前量、准备后前量、几何点前后量、帧末前量。reset 只数旧值非零的清除。flow 中 W 为 Z 写入，Z/O 为变更后的状态。writes 为“执行层/状态/Time/元素/旧前/新前/新后”，层 0 指当前状态。多次事件用竖线分隔|
|位置细节|bodyF/B 和 otherB 为屏幕身体距离，otherB0、Otype0 为帧初。player 为 Width 的推挤修正量，size 为左右局部端点。push 记录“Z 前/后/O 前/后/重叠宽”。setVX 记录“执行层/状态/速度”，add 记录“原 X/参数/新 X”。bound 仅记录改变 X 的调用，依次为原值、屏幕后、地图后。screen/stage 为两套限位区间，track 是推挤前的镜头跟踪区间。cam、camEnd 为镜头移动前后中心|
|priority 表|z/o 前缀为对应角色，Type 拼合 StateType、MoveType。Set 为执行 Time/ID/伤害，Priority 为数值/类型。Atk 是内部 atktmp，Attr 是 HitDef 属性位，不能只看其一。Immune 为 NotHitBy 掩码/剩余时间。order 为实际资格检查顺序，Route 是以进攻者为基准的分支，Reverse 留空表示未调用，Pass 为返回值。Overlap 计入通过候选筛选后引擎真正的正向相交|
|停顿字段|Hp、Shake、Ht、Ct、Slide 取 after-collision 的本体停顿、受击震动、hittime、ctrltime、slidetime。计数可能沿用旧值，按新接触帧解释。HpEnd、CtrlEnd 取帧末。索引 Stop 按 HP/震动/硬直/控制时间/末 HP 排列，Ctrl 是自焦点帧起首个帧末可控的 t，延迟命中样本另看逐帧表|

### 固定运行时

- [Ikemen-GO 原树](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src) `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，Win64，Go 1.27.5、LLVM-MinGW UCRT、SDL2 2.32.10、FFmpeg 7.1.1 shared、libxmp 4.7.4。新编译的 `Ikemen_WP.exe` SHA-256 为 `3e5660fb452da46f0b24078775c8cfd9bc9948e8bed346e276ea917ec664c2b8`。
- 全包 SHA-256 为 `1fa306b8cf7d74721b6ce294f4696a2e25b0fd5ad743d8c479b333b010bfa4e4`。[新增观测补丁](../../tools/CloneZero/probe/width_priority.patch) SHA-256 为 `85000e8bdae858c9bb26488495be8a581641f40631836a368c9844152df2a0da`。清单 runtime 记录插桩后的十个源文件、DLL、原脚本、临时入口和界面哈希。基线 [defence_native.py](../../tools/CloneZero/defence_native.py) 37–58、141–162 负责前两层校验和无素材加载。
- 新补丁在原函数返回处采集实际判定，不重跑反向资格或随机分支。几何旁路在命中前对根角色调用 `clsnCheckSingle(..., false)`，不应用 HitDef 属性过滤。测到的是逻辑框。禁声、缺精灵提示与无素材入口相符。原文件的非标准参数警告保留，例如 1300 的 `guardpausetime`，这组只取 Width，不据此解释其防御停顿。

### 操作步骤

不持有原包也可在仓库根用 Python 3.11+ 执行第一条离线核验。完整复现使用固定提交的干净 LF 工作树，保留 src、data、external、font 和模块文件。Go/CGO、pkg-config、开发库和模块缓存须已就绪，运行 DLL 放临时树的 lib 目录。脚本不下载依赖。以下目录均为新建的本地临时目录。

```powershell
python -B tools/CloneZero/width_priority_evidence.py --verify
python -B tools/CloneZero/width_priority.py --plan
python -B tools/CloneZero/width_priority.py --prepare build/ikemen-clean
Push-Location -LiteralPath build/ikemen-clean
$env:GOPROXY = 'off'
$env:GOTOOLCHAIN = 'local'
go build -mod=readonly -trimpath -buildvcs=false -ldflags '-s -w -X main.Version=5dac5ca-wp' -o Ikemen_WP.exe ./src
Pop-Location
python -B tools/CloneZero/width_priority.py --run build/ikemen-clean --source 'V1.3克隆Zero（2000版）.zip' --output build/wp-run
python -B tools/CloneZero/width_priority_evidence.py --export build/wp-run --output build/wp-tables
python -B tools/CloneZero/width_priority_evidence.py --verify build/wp-tables
```

[采集脚本](../../tools/CloneZero/width_priority.py) 37–135 定义全部输入，支持 `--only w260_wall_r p260_tie p265_tie` 分批运行。[导出工具](../../tools/CloneZero/width_priority_evidence.py) 要求完整矩阵、每例唯一、运行时指纹一致。本次用 `--export build/wp-proof build/wp-extra build/wp-entries`，不含早期校准运行。离线核验覆盖各表哈希、索引、逐帧输入及连续性、对照角色与舞台字节、优先级表接触到实扣的逐帧对应，以及主要正反样本。它不能替代对未随库提交的原始日志重新采集。
