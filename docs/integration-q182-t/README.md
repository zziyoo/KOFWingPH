# Q182-T 蹲姿原生采集器

**实际 Terry 样本 0。** 本次采集环境没有指定的授权 ZIP，未能从已授权的保存文件取到字节。下列 SHA-256 是准入值，本次无法复核 Terry 实物。已用另一份授权原包 CloneZero2000 运行完整的采集器对照。该对照的状态、帧数、源序号、速度、按键映射、HitDef 与伤害均不得用作 Terry 的事实。

本分支单独从 Q177-T `666d67b8703ce19fb2f3931d1fa582e3058e1098` 派生，只包含原生观察与检查工具和说明。无 C#、角色产品或正式名册变更，五包完整闭合仍为 **0/5**。

## 复跑与交接

使用干净 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，Go 1.27、CGO 和 [Q74](../../tools/Q74/native/check.py) 所需依赖。Q74 的源码、模块、公共数据与渲染资源清单摘要为 `a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb`。E 为固定引擎根目录，A 为含原始 ZIP 的授权目录，P 为仓库外私有目录。每次采集指定新输出目录。

```sh
set -eu
umask 077
export PYTHONDONTWRITEBYTECODE=1
python3 tools/Q182/collect.py --engine "$E" --archives "$A" --out "$P/terry182"
python3 tools/Q182/compare.py "$P/terry182"
python3 tools/Q182/check_rejection.py "$P/terry182"
sha256sum "$P/terry182"/{source,manifest,matrix,receipt}.json
```

默认要求 Terry SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`，缺失或重复时先拒绝。仅在显式使用 `--control` 时选择另一角色。工具用两份干净的引擎副本分别构建，每场开启新的 Go 测试进程。只在副本中增加观察，未修改角色资源、命令、控制器表达式或触发值。沿用 [Q124](../../tools/Q124/native.py) 单局无头入口，真实角色加载、编译、调色、5900 和双方开场，关闭画面与音频输出。

- `source.json` 记录原包身份、DEF 依赖、源控制器行号与零基序号、负状态直接选择条件及 AIR 各元素时长。原生 `definition` 行依据最终状态字节码指针查回编译文件。Terry 两席的 10、11、12 都必须来自自有 `common_kof.cns`，不准替入公共 11。
- `run1/`、`run2/` 内的 `{seat}-{route}.log.gz` 保留实际输出与诊断。逐行比较只取 `BIRTH`、`Q182`，保留原始事件顺序、数值和全部观察字段，排除测试耗时与引擎诊断。两轮每场规范字节必须一致。汇总 SHA-256 按脚本路线顺序及席位 0、1 依次写入日志文件名、换行、归一化数据。
- `manifest.json` 含两轮逐文件压缩日志及规范数据摘要。`matrix.json` 含每场源状态、身体和防御变化、选择、碰撞、结算、回到可控 11 与返回 0 的摘要。`receipt.json` 报告角色、拍数、精确覆盖缺口及总摘要。输出目录含私有源数据和引擎构建物，禁止提交或公开分享。覆盖不足时检查器在写入缺口后退出失败。
- 仅复跑既有检查可使用 `compare.py` 和 `check_rejection.py`。本次没有运行 Core、读档、实际画面和声音对照。日志只用于差分。

## 输入与顺序

双方真实同角色、槽 1、种子 1、出生间距 80。输入经原生 InputBits 通道，禁止在出生后改写状态、位置、速度、变量、气量或生命。等待两个根都进入 0、Ctrl 为真且 RoundState 为 2 后，以该拍为偏移 0，再观察 280 拍。输入中第一项为操作方，第二项为对手，`seat` 始终为实际席位。

每席 21 条路线。静止长按、轻点、前走转蹲、对手前跳及短按前跳越身共五条。另以 X、Y、A、B 分别尝试近身、超距、对方后防与下后防共十六条。近身先前走 19 拍，超距先退 28 拍。偏移 34 按下，轻点在 35 松开，其他路线在 178 松开。攻击键只在偏移 58 按一拍。防御输入覆盖偏移 56 至 144。转身用对手真实前走与斜上跳触发，检查在 11 内是否改变朝向、进入 AIR 6 并回 AIR 11。按实际执行的正状态分类，不把按钮预先等同于某一招。

原生在 `char.go` 14003 起先排序、更新命令，再 prepare、run、finish。12215 起的 prepare 执行基础蹲下及起立判定，12434 起处理负状态、当前正文、+1 和后继。检查每拍输入、命令、准备结束、动作结束、finish、碰撞前、碰撞后及全局 tick 结束的顺序。Ctrl 同时记录原始标志和 `c.ctrl()`。前后两组输入计数按 D、B、F、X、Y、A、B 键排列，第二和第三项为相对方向，末两项为攻击键。实际控制器、状态写入、动画切换、Ctrl 写入、转向、生命及气量事件共享递增序号。记录共享随机每次调用前后种子与累计次数。

AIR 的 `cur`、`draw` 是零基当前和显示索引。`elem` 是 AnimElemNo(0)。`elemTime` 为元素内部时钟，`triggerTime` 为 AnimElemTime(cur+1)，`animTime` 为引擎 AnimTime()。`loopStart/loopTime/loopCount/loopEnd` 和 State Time 独立记录。检查有限 AIR 11 到达 AnimTime 0 前后四拍，不能把动作末帧、显示帧和永久保持混为一谈。

## 固定引擎的标志映射

| 字段 | 源枚举及数值 |
|---|---|
| StateType、Physics | S 1、C 2、A 4、L 8、N 16、U 32。U 表示继承 |
| MoveType | I 32768、H 65536、A 131072、U 262144 |
| HitFlag、GuardFlag | H 1、L 2、A 4、D 8、F 16、P 32、减号 64、加号 128。M 为 H 与 L 的并集 |
| HitType | None 0、High 1、Low 2、Trip 3、Unknown −1 |
| Reaction | Light 0、Medium 1、Hard 2、Back 3、Up 4、Diagup 5、Unknown −1 |
| HitResult | 常规 1 命中、2 防住。0 未接受，负值保留原值另判 |
| InputBits | 上 1、下 2、左 4、右 8、A 16、B 32、X 128、Y 256 |

映射来自 `src/bytecode.go` 18、230、251 行，`src/char.go` 559、568、11434 行及 `src/input.go` 358 行。Low 描述受击反应。是否能站防或蹲防另外检查 GuardFlag、当拍姿态、真实重叠与 HitResult。Trip 同时检查受方真实 fall 位。

CNS 编译时在常量触发器优化前保留原始序号，将实际插入的控制器位置对应到源序号。运行时在触发和暂停判断之后记录 dispatch，区分负状态与当前状态。HitDef 依次记录 `controller` 的原 attr、`resetHD`、实际执行时才有的 `attrHD`、`parsedHD`、最终 `hitdef`。另在碰撞前记录双方世界框、var(12)、attr、atktmp、hitonce、hitdefContact 和目标，并跟踪实际伤害、气量及停顿。只看源码有空 attr 不足以推断运行结果。未触发的 site 3 不得据此移除或视为空操作。未写入 var(12) 来制造该条件。

## 已执行的独立对照

```sh
python3 tools/Q182/collect.py --control --engine "$E" --archives "$A" --out "$P/control182"
python3 tools/Q182/check_rejection.py "$P/control182"
```

**下列数字仅属于 CloneZero2000。** 两轮独立构建，每轮 42 场、16,842 拍、698,370 条观察、34,218 次随机调用。规范摘要均为 `8181b837c94b29b0f323d5de6a2e92c01e85786434d4202577842ccf6127df81`。加入 CNS 序号和 HitDef 分阶段记录前后，42 场共有的输入、状态、正文、随机与接触投影共 108,636 行逐项相同。

双席长按在 155、156、299、300 拍分别进入 10、11、12、0。258 拍有限 AIR 11 的 AnimTime 为 0、当前元素索引 0、显示索引 14，259 拍 State Time 104、动画时间 1、AnimTime −102，Ctrl 仍真。对手越身时 203 拍进入 AIR 6，207 拍回 AIR 11。X 近身实际选 400，182 拍命中，183 拍扣 56，222 拍回可控 11。后防仍命中，下后防成功，超距落空。另有真实 Trip 并出现 fall。活动窗口所见 var(12) 均为 0，无目标 site 3 发出。该对照缺 440，明确拒绝套入 Terry 覆盖。

拒绝了错误归档、随机前值、HitDef 序号、重复事件序号和累计调用数。**尚无 Terry 自有蹲姿、四招实测、var(12)>0 或空 attr 运行证据。** 必须取得原始授权 ZIP 后执行默认入口，逐场检查实际结果和拒绝项。
