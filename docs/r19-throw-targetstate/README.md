# R19 任务 F · 投技与自定义受击状态

分支 `audit/r19-throw-targetstate-matrix`，唯一基线 E20 `4e3d684e58e17c00830f6599ea54c7892ab9f1e8`。范围限于审计、原创探针和测试计划。

**优先复现根受方取得、借库和归还，然后把绑定与扣血接入同一条关系。** 五包都有五类操作。若只给现有 Helper 配对开关放行，仍有 80/80 个 TargetState 和 149/149 个 TargetBind 在各自的入口检查被拒绝。反过来，若只补投技属性，普通攻击仍有独立的 p2stateno 阻断。最小区分用例见下表，首条组合回归建议选 CloneZero2000 的 1500 系列。

## 原包证据

[逐点 CSV](sites.csv) 共 427 行数据。同一控制器计一次，p2stateno 按所在控制器分列。计数包括普通打击、飞行道具、全局状态和非投技 SelfState，不能解释成招式数、可达次数或运行通过数。

|E20 caseId|TargetState|HitDef.p2stateno|Projectile.p2stateno|SelfState|TargetBind|TargetLifeAdd|合计|
|---|---:|---:|---:|---:|---:|---:|---:|
|Terry98|12|7|0|25|12|2|58|
|CloneZero2000|18|6|2|14|8|6|54|
|KyoOrochiType|1|2|0|5|10|2|20|
|Rugal2002|44|2|14|25|72|24|181|
|Krizalid|5|26|3|26|47|7|114|
|合计|80|43|19|95|149|41|427|

[扫描器](inventory.py) 逐包匹配 [E20 standard 回执](../r19-e20-five-case/standard-receipt.json) 的 ZIP 和 DEF SHA-256。使用 E20 的 `archive_inputs → build_ir → select_archive_positive_states`，只读 DEF 引用闭包。选择后 StateDef 记录数依表序为 261、133、119、216、153。Terry98 抑制两条跨文件重复定义，保留其余未决定义。KyoOrochiType 和 Krizalid 缺少 stcommon，只统计包内可见部分。未补外部公共库，未证明 Native 编译或可达性。E20 standard 五例均 incomplete，本轮原包整局实测 0。

CSV 的 member 是 `list(src)` 中从 1 开始的序号，line 指控制器节头，order 为本 StateDef 内控制器序号，均从 1 开始。operands 只留数值和形状，`-` 表示缺省，`expr` 表示未折叠为十进制整数，位置用 / 分轴。parsed 只表示触发式有 IR，state_context 仅列同一 StateDef 出现的部分控制器类型。无文件名、路径、脚本文本或资源。

gate 是把每个原始控制器分别交给 E20 的 `source_transfer_graph.prove_root_site` 或 `source_target_bind.prove_root_site` 的实际首个拒绝类别。测试替身仅提供对应功能已开启的标志，未构造配对图，也未断言这些状态都由根执行。F46-selector 74 个非负状态点，F46-global 6 个负状态点，均未给 index，45 个还省略 ID。F48-fields 149 个均省略 ID/index。两类入口均未通过第一道结构检查，`-` 代表不适用。两功能同时开启还会触发独立的组合拒绝。

### 各包应优先重放的链

以下是源内候选路径。A 为施方，B 为受方。位置写作 member/line。箭头只表示条件边，控制器的书写顺序不能推导触发帧。

|包|取得与施方|受方及应观察的分支|
|---|---|---|
|Terry98|800/805 的 NT 通过 p1stateno 进入 810/820。4/2192、2359 才有 TargetState，不能要求首次 HitDef 必带 p2stateno。|815 经 816 归还 5100（4/2340），另测 890 分支。820 分支改送 825，含 Turn、六个位置和一次表达式扣血。另有 7 处直接 p2stateno，不能把两种入口合并成一次触发。|
|CloneZero2000|2/5384 的 1500 配对 A1501、B1502。A 在 2/5442 绑定，元素 17 扣血，元素 29 再送 1406。|B1502 也会在对手离开 1501 时转 1406。区分主动转移与受方自行切换，检查 1406 的 Pause 和落地 SelfState 5100。另测 800→810/820→822 以及 2100 的 Projectile。|
|KyoOrochiType|3/1293 的 800 动态选 A810/B820 或 A830/B840。830 元素 4 转身，元素 4 后第 4 tick 和元素 7 分别写 -50，前者 kill=0，后者缺省。|3/1588 可提前 SelfState 0，另一分支 845→5100。不得把两笔合并。另测 1410→1415/1420 在计时 56–65 内的周期 Pause、再攻击和释放。|
|Rugal2002|2/1979 的 850→851/860。851 元素 3 转身，元素 9 可致死，元素 10 送 861。|861→862 在动画结束先判零血归还 5150，再有 5120 路径（2/2239、2245）。验证首个成功切换终止原列表。另测 1210 等七处 time=-1 和 14 处 Projectile。|
|Krizalid|2/2199 的 800 进入 810，B 随方向选 820/822。810 内有转身、一次扣血、六处绑定和转移 821（2/2304）。|两个起点应能指向同一真实受方的 821→SelfState 5101（2/2388）。不能把 5101 当 5100。用相反起始方向和相同状态号的两套库区分朝向与归属。|

## 运行时契约矩阵

参考为 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。下表行号 C 指该提交 src/char.go，B 指 src/bytecode.go。方法观察、源码分支与 E20 执行分列，不能互相替代。

|操作|最小运行契约与负例|E20 边界和证据|
|---|---|---|
|取得、免疫|先做姿态、HitFlag、链、HitBy/NotHitBy 和接触裁定，再看是否取得目标。C10970–11145、11385–11404、11496–11502。拒绝新接触不可凭 P2 距离造目标。旧关系是否保留另查。|原生探针单测槽匹配、过期和空集合。E20 的普通攻击对照只把 NA 改 NT 即拒绝。F46 空挥无转移，防御可有独立目标关系。|
|p2stateno|HitDef 指定时默认借攻击状态库，显式 p2getp1state=0 用受方库。C11534–11551 的内部分支要求未 override、绝对结果为 1、状态非负、非 KeepState，成功时 H、关 ctrl。防御不走此分支。B8302–8306、9677–9686。|43+19 处都省略 p2getp1state，两处 HitDef 目标动态。E20 普通 HitDef 字段拒绝独立复现。Projectile 须另查碰撞、宿主和归属，未用根攻击结果代替。|
|TargetState|每次按保留列表、HitID、筛后 index 找实例，缺省为全体。无目标或负状态无转移。C8581–8607、8759–8772 与 B10543–10576。通常用正在执行的库，-2/-4 用发起者自己的库。立刻可见新编号、关 ctrl，初始化和状态体分期，停顿中允许请求被后续命中覆盖。|F46 仅证明受控 Helper 转移。32 处 ignorehitpause=1，须分开发令帧与受方首个执行帧。不能以同号本地状态替代借库。|
|SelfState|C7076–7084。默认回实际受方库，借库内 ChangeState 保留当前库。分别追踪实体、执行库、动画库、变量、Time、控制权。readplayerid 属额外分支。|F46 已有同号异库归还对照。根攻击中的 SelfState 0 不复用 ChangeState 的 Standing 终点，即使目标在本库仍有独立控制器阻断。95 处不能全算归还。|
|TargetBind|B10397–10441、C10197–10315、12668–12679、13007–13032。默认 1 拍，当前朝向作用于 X，保留受方朝向。正值按绑定者 pause 决定递减，到零与下次清除分开。-1 不进入正值计时分支，不能套用其受击退出。|142 处缺省，7 处 -1。F48 专用路径要求显式选择、1–60 拍及 Helper 证明。冻结中保留与可发起 SuperPause 的配对准入是两个测试。|
|TargetLifeAdd|B10508–10540、C8672–8703、8910–8978。按实时目标和当前 HP 逐笔结算，默认 kill=true、absolute=false，无攻击倍率，非绝对量受防御影响，按原生顺序限幅、取整。零血再遇 kill=0 有版本分支。|41 处均省略 ID/index，32 处值为表达式，20 处 kill=0，1 处 absolute=1，2 处 ignorehitpause=1。E20 未映射此根控制器。生命变为零、KO 判定、回合回收需分别观测。|

## 确定失败与正控

[原创差分夹具](probe.py) 以统一 registered 编译入口运行，固定 641 和同一份 AIR、输入、策略。对照动作闭合 1 个，以下九变体都生成 0 个。脚本对拒绝原因和状态号断言，返回成功表示重现 E20 边界。源码入口见 [whole_registry.py](../../tools/MugenImporter/mugen_importer/whole_registry.py#L522) 和 [combat_profile.py](../../tools/MugenImporter/mugen_importer/combat_profile.py#L462)。

|变体|触发点|实际首个阻断|
|---|---|---|
|throw|只改 NT|unsupported HitDef attribute|
|p2 / p2-own|普通 HitDef 加目标号，第二例再显式选自库|unmapped controller fields 分别列 p2stateno 和两个字段|
|transfer|仅加 TargetState|targetStateTransfer，受方转移与返回图未链接|
|bind|仅加默认选择的 TargetBind|targetBind，需要配对 root-to-helper 域|
|life / two|一笔非致死或再追加一笔|两例都在第一笔 unmapped body controller: targetlifeadd，第二笔未执行|
|self / self-local|归还 0 或已定义的 641|分别为 missing source state 0、unmapped body controller: selfstate|

这些是编译拒绝，无法据此断言运行中错扣血、串库或回放分叉。完整执行步骤、实测分层和待测切点见[测试计划](PLAN.md)。
