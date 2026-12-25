# 复跑与读表

[结论](README.md) · [源码语义](ENGINE.md) · [角色路径](ROUTES.md) · [工具](../../tools/R19E/root_schedule/)

## 核对已提交的证据

只需 Python 标准库。在仓库根运行。第一条读回表摘要、恢复逐帧顺序、检查 21+13 条选态与对照、时钟和原创夹具断言。其余为按行查询，`--slot` 看帧末根角色值，`--site` 查本帧各次负状态执行时该控制器的判定。跨回合使用 `--round 2`。开场用 `--absolute` 查看本局的 f。

```sh
python -B tools/R19E/root_schedule/verify.py
python -B tools/R19E/root_schedule/verify.py --run T-buffer --start 29 --stop 32 --site CMD@1601 --slot v2 v59
python -B tools/R19E/root_schedule/verify.py --run Z-cancel --start 11 --stop 23 --site CMD@768 CMD@791
python -B tools/R19E/root_schedule/verify.py --run K-mode --absolute --start 0 --stop 3 --slot v5
python -B tools/R19E/root_schedule/verify.py --run F-order --start 15 --stop 22 --site CMD@47 --slot v0 v1 v10 v11
```

## 从授权输入复现

审计父提交 `2c7fe75091d15c65c2b991f2fad07c35586ed7b7`，实验基线 `4b58c8fc3105006289fe743c54b32a7008195f52`。标准转换器和五包诊断政策沿用[上一轮](../r19-five-case/METHOD.md)。仅用 standard 回执，未请求 ordered、E3 或 neutral。公开数据不含角色程序，复采需要本地已授权的整包。

本次使用 Windows x64、Python 3.14.10、Go 1.27.5、LLVM-MinGW UCRT、pkg-config、SDL2 2.32.10、FFmpeg 7.1.1 shared 和 libxmp 4.7.4。需预先可用的 Go 模块缓存、C 头文件及链接库。脚本按固定提交直接读本机 Git 对象，禁止懒加载，并关闭 Go 联网。Python 需为 3.11 或更新版本，以支持 ZIP 元数据编码参数。每次从新的 `build/` 子目录开始。

下例假定原包在仓库根，固定版 Git 检出在 `build/ikemen-source`，运行依赖 DLL 在 `build/runtime-libs`。把这三处改成本地实际位置。`go`、`clang`、`pkg-config` 已在 PATH，`CGO_CFLAGS`、`CGO_LDFLAGS` 指向 SDL 和 libxmp 的 include、lib，`PKG_CONFIG_PATH` 包含 FFmpeg 和 libxmp 的 pkgconfig。`GOMODCACHE` 应指向已填充的缓存。固定源提交包括 src、data、font、external、go.mod、go.sum。

```powershell
$env:CC = 'clang'
$env:CXX = 'clang++'
$env:GOTOOLCHAIN = 'local'
$env:GOPROXY = 'off'
$env:GOSUMDB = 'off'
python -B tools/R19E/five_case/prepare.py --archives . --work build/root-standard
python -B tools/R19E/batch_import_audit.py --manifest build/root-standard/standard.json --output build/root-standard/standard-receipt.json
python -B tools/R19E/root_schedule/baseline.py --standard build/root-standard --out build/root-baseline.json
python -B tools/R19E/root_schedule/instrument.py --repo build/ikemen-source --libs build/runtime-libs --engine build/root-engine
python -B tools/R19E/root_schedule/sample.py --engine build/root-engine --archives . --out build/root-raw
python -B tools/R19E/root_schedule/export.py --engine build/root-engine --archives . --raw build/root-raw --baseline build/root-baseline.json --target build/root-evidence
python -B tools/R19E/root_schedule/verify.py --bundle build/root-evidence
python -B tools/R19E/root_schedule/compare.py --standard build/root-standard --bundle build/root-evidence --out build/root-registry.csv
```

* 有本地 standard manifest 和对应回执时可直接从 `baseline.py` 开始。该步重放注册表、核验输入、编译器摘要和原回执计数，再按旧筛选器重建候选。21 行按旧格式序列化的 SHA-256 必须为 `26eebec364d4bf3870f136b3553b037a534b7aba39af7077f12f8942e577669f`。
* `compare.py` 从 standard 回执重新读取注册表诊断。按角色包和 DEF 校验身份，再按负状态、成员原字节 SHA-256、块内序号、行号和控制器类型逐项连接原版记录。重算结果见 [registry.csv](registry.csv)，LF 文本 SHA-256 为 `c3db4997f75f7d4f5d0960cf8515fa15cf3013d9c5daddc030df98250cf60d54`。该独立派生表不在原版日志清单内。只在逐位点统计时去重，重叠诊断并列保存。列中的空白表示没有匹配到这里收集的非目标级诊断。
* `sample.py` 首次用 `--archives` 核 ZIP、唯一 DEF、R17 成员清单或特瑞 CRC，并将 DEF 和文件表实际引用的成员按原字节放入临时目录。未改角色脚本、AIR、调色板或指令。保留缺失的 STCOMMON 引用供引擎自行处理。后续用同一临时树增采时省略 `--archives`，加 `--only T-near Z-cancel` 等尚未运行的场景。不会覆盖已有场景。全量导出重新比对归档中的源字节和舞台。
* 公共系统、公共状态、原角色和原创 P2 都在同一个固定版 Ikemen-GO 进程中运行。每局启动新进程，隐藏窗口、禁手柄、禁声，使用空白舞台、简化回合界面和无素材的原创对手。输入按左右物理键进入原生方向转换和命令处理之前。只在首次角色动作设置随机种子 191702。没有通过探针直接改状态、变量、生命、气量、AI、Ctrl、接触或动画。配色用原生 `-p1.color`。换回合用 P2 正常 HitDef 打倒 P1。
* 本次观测版 EXE 的 SHA-256 为 `51ef0e6266836ed678012aa5d997f8acac32a76b000aefb9955b1322641bc782`。[manifest.json](evidence/manifest.json) 固定上游提交、插桩后源码、构建参数、依赖 DLL、公共脚本、原创夹具及表摘要。[instrument.py](../../tools/R19E/root_schedule/instrument.py) 的插入位置按干净上游原行号，另附 [root_probe.go](../../tools/R19E/root_schedule/root_probe.go)。输入与观测只在临时树生效。
* 原始压缩 NDJSON、控制台日志、路径、场景配置和二进制均留在 `build/`。每局的 `sha256` 对应该局压缩日志。编译环境和同序文件键会影响逐字节复现。跨机核对先比输入摘要、实际加载顺序和接受的控制器，再比逐帧选态、时钟和变量。不能只用原始日志哈希判定等价。
* 本机未提供可选的手柄映射库文件，使用 `-nojoy`。部分原包有重复键、输入兼容处理、未知或重复参数和缺精灵警告。[runs.csv](evidence/runs.csv) 保留每局 WARNING 分类计数。未修订资源或消除脚本警告。结论限定于当前引擎实际接受并执行的路径，不包含显示和声音验收。

## 表之间怎样连接

`T/Z/K/R/D/F` 分别代表特瑞、假零、草薙京、卢卡尔、古力查力度和原创 Clock。`CMD@1601` 指真实 DEF 文件表中 CMD 所指成员的第 1601 行，`ST@`、`ST0@`、`STCOMMON@` 等同理。`CNS` 是常量文件的角色键，同一成员兼任 ST 时控制器以 ST 标识。`PEER` 是原创对手。`BASE` 是固定引擎 `data/common1.cns.zss`。源文件和包的完整指纹见 [sources.csv](evidence/sources.csv)。`firstTrialFiles` 是首局次序，每局另有自己的 `load`。

| 文件 | 使用方法 |
|---|---|
| [runs.csv](evidence/runs.csv) | 一行一局，`p1/p2` 计划为起止帧都包含的时间窗，多窗同帧取并集。`gap` 是场景初始轴间距，实际判定距离见 D 事件。`t0` 是每回合首个 RoundState=2 的绝对 f，`last` 为尾回合截止 t |
| `intro-X.csv`、`frames-X.csv` | 先按 runs.intro 取同角色首回合开场，再按实际 run 取其余全部帧。只有除 run 外每列相同的开场才共用。`f` 为本局角色动作帧序号，从 0 开始。`r` 为回合，`t=-1` 表示该回合尚未到首个对战帧，开场按 f 定位。t 起算后连续推进至下一回合，即使暂停或回合结束也继续记帧。所有事件表都按实际 run 和 f 索引 |
| [changes.csv](evidence/changes.csv) | 每次成功进入选态逻辑各一行，包括同号重选、帧内短暂状态、负态选择后来被改写的情况。`ctrlAtSelect` 已可能受控制器参数影响。`evaluated` 只列定位到该位点的命令、变量和距离观测。`prepare` / `engine` 表示无 CNS 执行上下文的准备阶段 / 其他引擎选态，`common` 指运行中没有 CNS 坐标的公共代码 |
| [order.csv](evidence/order.csv)、[patterns.csv](evidence/patterns.csv) | 同角色、同负状态内按 ordinal（1 起算）对应 decisions 中的字符。Y 为条件通过，D 为编译器展开后直接调用，N 为条件未过，H 为 HitPause 拦截，P 为持久计数拦截，R 为 HitPause 同索引抑制，点号为未访问。后者可能是外层停顿或此前选态截断，不能当作条件假。每次负态调用有独立掩码。`calls/hitpause` 为该掩码出现次数及其中调用时处于 HitPause 的次数。`passed/failed/skipped/blocked` 依次汇总 Y+D、N、点号、H+R+P。`hitPass` 是停顿中通过的子集，`selected` 是实际选态次数。均含复用的开场及重复调用 |
| [negative.csv](evidence/negative.csv)、[static-slots.csv](evidence/static-slots.csv) | 最终被接受的 CNS 头和控制器中的词法读写，含行内赋值、父写、系统槽、声明的暂停与持久参数。非负状态用 `状态/角色键@块头行.表达式行`，负态单列 phase。写入常量时附字面量。uses 按出现次数，locations 去重。`prefix` 是可见的紧邻重定向，local 不证明执行者一定是根。跳过注释与 Null 非触发器字段。没有把引擎 ZSS、未采纳块和区间清空展开成逐槽语法 |
| [root-values.csv](evidence/root-values.csv)、[access.csv](evidence/access.csv) | 观测到的根槽汇总及按执行状态、控制器、调用者、实际读写对象分组的明细。包含根角色的访问、对根的外部访问及 P1 Helper 写入。`r` 是 P1 根，`1hN` 是 P1 的 Helper 类型号。聚合时去实例号，单帧证据保留 `#实例`。first 为首个样本 run/f，按计划遍历顺序。缺键读计入 absent，Add 记写后值。同值写也计数。pause、hitpause 用当帧 P1 准备快照归类，不代表 Helper 自己的时钟 |
| [ranges.csv](evidence/ranges.csv)、[reset.csv](evidence/reset.csv) | 前者是动作帧内的区间调用。后者按阶段列出根映射，before / cleared / ready 为持久索引清除前、清除后和可选恢复后，prepared / end 是动作准备后、帧末。保留零值键，缺键不列 |
| `witness-X.csv` | 在标明的窗口保留有序原始事实的子集。P 为调用，I 初始化，S 选态，V 变量，G 判定，Q 命令查询，D 实际 P2BodyDist X。seq 为本帧命令阶段及动作事件合并后的索引，有过滤产生的空号。V 中 `?` 表示读，`~` 为读时键不存在，`=` 表示 Set 或行内赋值，`+` 后是 Add 结果。选择规则在 [record.py](../../tools/R19E/root_schedule/record.py) |
| [commands.csv](evidence/commands.csv)、[candidates.csv](evidence/candidates.csv) | 前者列实际进入过缓冲的命令组的编译定义，保留同名多条，非通用命令名取摘要。后者逐个连接标准筛选诊断、原包坐标、实测样本和反例。literalIn、localOut 只收编译后 CNS 直接 ChangeState / SelfState，星号表示非常量目标。事件链从首次选中目标记到首次受控回 0，给出绝对 f。`first/local/slotStops` 为注册表主因、直接原因集合、涉及该目标的逐槽诊断数。`lastControlledZero/outside/review` 沿用上轮的末尾语法、未见适配分支和表面风险筛查。`returnFrame` 为选回 0 的帧，`controlledFrame` 还要求帧末已有控制 |

### 单帧字段

* `k1/k2` 是实际送入原生输入器的键，U/D/L/R 是物理方向，小写为按键，s 为 Start，空串为释放。`flags` 从左至右是可动、HitPause 缓冲、暂停尾窗、旧版额外缓冲四个布尔位，`-` 表示未观察到该次 Step 后回调。`buf` 取同名命令组最大的正剩余时间。按文本读布尔位，保留前导零。
* `before` 是命令更新前状态。`state/time/ctrl/owner/keyctrl/player/pose` 是 P1 动作运行前。owner 0 为自身代码、1 为对方。pose 拼接姿态和 MoveType。`pause/super` 为帧初全局余量，`paused/hp/shake/moveTime/superMove` 是准备阶段实际冻结标记、HitPause、受击震动、两种可动余量。`contact/hit/guard` 是此时接触时钟。`anim/elem/animTime` 也是准备快照。
* `path` 按顺序列调用状态号，`sN` 选态，`iN` 初始化，`*` 标记对方代码，`?` 表示调用时还挂起初始化。−10 是 +1。`masks` 和 `ihp` 只对其中 −3/−2/−1 逐次对应，后者为合并块的忽略停顿标志。重复调用保留重复项。
* `end/endTime/endCtrl/pending/endHp/endContact`、生命、气量、坐标、朝向及 P2 状态等在 System.action 返回前记录。`atStart` 在上帧末基础上更新至准备快照，`atEnd` 再更新至本帧末。`v/f/s/g` 分别对应整数、浮点、系统整数、系统浮点。`v3=_` 表示删除键。帧末差分无法单独说明同帧多次写入，须结合位点计数和有序事件。
