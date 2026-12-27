# Q3 综合共享核心第二轮集成

**供小月复审。** 独立分支 `integration/q3-core-e45d74d6`。未合入 main，未接 P、E5、L、M。角色和包、正式入口、项目配置和旧证据无变化，新增实验入口要求 `hidden=true`。当前没有任何一行矩阵闭合。

## 可复核的提交

| 用途 | SHA |
|---|---|
| 同机主线 | `eefc11b4f28fbb568abe7f22532ec3ec2baa989e` |
| 冻结 Q2，第一笔提交的直接父级 | `e45d74d6ea9ecec22373f71546d50af9dbc39eda` |
| D10 → D12 | `5d3a30836529da271ac2731bc7729cf41654d6f0` → `c2da00f763cdfc2e9eaaa07abccf0972b6a0c456` |
| F7 → F9 | `ae5f12f0718ee05d8f3e398becb83dd914bf4e8f` → `bfd8748047c4a2cccf6a96d1eb0b02ae4a6514af` |
| D 层及原版输入前缀补齐 | `4553cda1d5f3063d1ef3bc4040f5e3e4f0461a94`、`06355671449d6bbc8363ae5bd42576c66bcba216` |
| F 层 | `677c9bd956e4f0cdf67338a7a916110c9f0a450f` |
| 生产 Core 最后一次修改 | `5e4440766662c06e70a39ee1985144106c732cb5` |
| 最后一次 Core 全量测试、原生工具修正 | `ebfccbbe319a7aec29495df008a6394262431b2d` |
| K2 和跑投工具复跑修正 | `92602e35d4df9c2bda3f314c78ac6ac231981fb4` |

[逐文件审计](audit.json)确认 D 和 F 的实际共同祖先分别为 D10、F7。先取 D 路两个提交的净增量，再取 F 路 24 个提交的净增量。Core、测试、工具分别涉及 34 和 41 个文件，其中 25 和 22 个保留源对象，其余适配共享代码和测试。D 的存档变更迁到独立的 RootSchemas。没有合并提交。D11/12 的六份公开输入与摘要直接取自固定源提交。工作树和临时输出在 D 盘，复用现有 SDK 和 NuGet。本轮出现过余量低于 3 GiB，暂停新增大产物并压缩、去重已有临时文件，回升后继续。未提交私有输入、原始带、程序集或其他二进制。

## 失败复现与回归

[分层记录](regression.json)列出失败用例、日志指纹、TRX 指纹和各次构建。Q2 的 6,752 项以冻结结果为起点，按测试全名及结果的多重集检查，前一层缺失均为 0。

| 检查 | 初次实测 | 修复后 |
|---|---|---|
| D11/D12 | 6 例失败。发射和命中仍写 Q1 的 SourceCommands，未拒绝未测倍率 | 63/63，D 层全量 6,784/6,784 |
| F8/F9 | 7 例失败。普通投标记为空、跑投仍是旧 LinkedThrow、v29 布局检查拒绝新增字段 | 112/112，F 层全量 6,841/6,841 |
| D12 接触历史 | 两席 t14 改 Guarded、t15 年龄改 2、t37 改 13，6 个伪造档误过，t38 已拒绝 | 55/55，`84a6c4fb` 全量 6,849/6,849 |
| D12 确认帧 | 双席 F400 的 HitConfirmFrame 从 399 改为 398，新旧格式放行 4/4 | 放行 0/4，终版全量 6,849/6,849，0 跳过。另用新双席投影通过 53/53 |
| 工具 | 矩阵拒绝 F9 编译器，Native 缺 windows.json，候选树 K2 和跑投分别缺 repeat-native、replay、dash | [原生与矩阵](python.json)复跑通过。[K2 和跑投](tool-recheck.json)在候选树重建，4 份输出及 16 份输入和轨迹逐字节相同 |

D 层、F 层、终版 Godot C# 的 Debug 和 Release 均构建成功。F 层验收开关构建通过。终版两种配置均保留已有 `BattleSimulation.SourceObjects.cs:152` 的 CS8602。测试编译另有既有 xUnit2031 警告。

## 协议和字段

- [独立标记](../../core/BattleCore/State/BattleCheckpoint.RootSchemas.cs)沿用负的公共 Format 和独立 RootSchema。Q1 标记及 Q1/Pair 外层保留。Q3/D 分 Launch、Hold、Hold+Launch、Impact、Impact+Launch。Q3/F 分 NormalThrow、NormalThrow+Pursuit、LinkedThrow+Dash。旧偏移仅用于核对历史编码。先检查唯一宿主、合法版本、投技程序及状态，再将完整规范树与输入比较。剥离标记、混合所有权、未知字段及不一致历史均拒绝。
- 对[原 Q 52 个样本](../integration-q/legacy-steps.json)的存档、输入、下一帧共 156 项 SHA，D 层与 F 层均与原记录相同。终版重读 D10 的 32 个、F7 的 20 个及 240 组配对，逐个恢复、推进、重捕获。另在 F445 让 D12 待结算弹与 F9 已付三投同步，两席和四种新旧组合共 8 组。配对仍是两个同帧独立会话。
- [四个独立写入器](branch-steps.json)取 D11、D12、F8、F9 的固定提交直接编译。每步比较输入、前后旧格式存档、接触、获得目标、事件及诊断。四路分别为 888、892、436、2,854 步，共 5,070 步。14、18、18、68 个恢复点合计 118 个，分别用分支原档和 Q 标记档推进并核对两种重捕获。E20 64 帧和 A2 111 帧均命中旧摘要。
- [逐字段清单](fields.json)从 BattleStepResult 和检查点 Wire 递归枚举私有及公开存储。Q2 的 1,089 项至本次 1,218 项，删除 0，新增 129，未受检查 0。RootReversal 下 77 项，RootTraces 下 4 项，RootThrow 下 5 项，普通投内部 41 项及 BattleState、Wire 两个入口。默认回放每个相关父字段必须为 null，子图不能出现。Wire 取自相同状态的字段。活跃扩展在 v29 的公开和私有写法中都被拒绝。
- [离线 v29](../../tools/O2Replay/ReplayV29.cs)仅增加 NormalThrow 的空值校验。原 348 字段布局指纹、N2 的独立旧写入器、版本和被动目标规则不变。对照[冻结 Q2](o2-q2.json)、[D 层](o2-d.json)、[F 层](o2-f.json)、[终版](o2-last.json)，每次 N 1,466、N2 7,202、K 316,087 帧，共 324,755 帧。七份文件均与原件、同机主线和 Q2 逐字节相同。K 162 局 12,138 个事件。倍率探针 14 个结果及 12 项拒绝一致。终版运行期间仅更新投技 Python 工具，395 个回放输入对象一致。
- [N/N2 私有字段](private-n.json)在 F 层另核对 34,702 项，差异为 0。[最终 K 原始字段](raw-k.json)保留全部 316,087 帧的原生摘要差异。首局 F0 历史 D4BEE8C5…，当前 F007F0AB…。与 [Q2 全部 66 条原始差异](../integration-q2/raw-k-final.json)逐条相同，唯一新增为 NormalThrow 从缺省到 null，共 316,087 次。版本以外的旧字段、输入、有序事件、血量、伤害及终止原因的差异帧均为 0。原始 O2 录制 SHA-256 仍为 `982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0`。

## 原生边界

[D 原生记录](d-native.json)包含原生引擎和投影指纹。用原五包重查 D10 归档 16 条，D11 新采 14 条，D12 新采 18 条，双席战斗投影全部匹配。D11 留存全量投影和原始指纹及主场景双席原带，D12 留存 18 条原带。第一次使用 MinGW Python 3.14 时源图不符，改回固定的 3.11.9。缺失的 D11 prefix.json 从原提交恢复，未重新生成期望值。

D12 两席各 446 拍、共享随机 1,698 抽，终值 861281999。前置拳 t14 产生 Hit(0)，t15 实扣 75，没有第二个 Hit。停帧期间接触年龄保持 1，t38 清除有效年龄和确认，保留命中类型与原帧。根弹 t52 锁存倍率 96。弹体回执不刷新根 MoveHit。该路线总失血 182，单独相加事件金额只能得到 107。

| 相对拍 | 受方 HP | 双方气量 | 受方 5000 | 弹体与事件 |
|---|---:|---|---|---|
| t59 | 1125 | 109 / 15 | 待处理，时间 0，震动 12 | 1100 退役，107 待扣，事件为空 |
| t60 | 1018 | 211 / 30 | 时间 1，动画 5012，震动 11 | 仅一个 ProjectileHit(107)，接触时间 1 |

t61 及未实证变体继续拒绝。物理退役时刻相同，绘制资源释放时刻有四处变化，parent2 为 100 → 88，control1 为 82 → 106，control2 为 82 → 114，nearGuard2 为 96 → 64。nearGuard1 同为 64，本轮未额外延伸 600 拍。未认定绘制释放时序一致。

[F 原生及历史投技记录](f-native.json)复用既有私有带，本轮 F 无新增录制。[两次程序集对照](f-delta.json)有 50 份结果逐字节相同，K2 四份候选输出仅程序集修订标识改变。报告中的原始回执 SHA 按 Windows CRLF 计算，仓库文本按 LF 保存。

- F7 复核 136 对、77,630 帧。当前格式回滚 38 局 25,232 拍、52 次投、14 次重复取得。F8 的 22 对中，12 路完整推进 3,180 帧，10 路只接受已证实的 810 帧前缀。
- F9 追投 24 对。原生 11,212 拍，Core 认可 9,652 拍。52 笔付款、52 次恢复重放去重，26 次再取得，4 次跨局取得，原生 6 次 KO、2 次重开。四条提前或长按输入在 215 仍免投，216 转入原生普通攻击状态 215，Core 拒绝继续。其余 20 条在局内 216 取得。正常换局入口检查上局 KO，独立存档只能证明本局输入前缀。
- 跑投 8 对 5,268 拍，12 笔付款及 12 个重复键，4 次在 375 再取得。核对冻结 144 拍、借用受方时钟 3,336 项。F8 普通、F9 追投与跑投的原格式结果全部等于历史字节。当前标记分别改变 22、24、8 个分例摘要，其他输出差异 0。
- 从 `583d2b248b7567d7041994c2c8dd3dab5cbcf887` 干净重建 K2，四份结果逐字节相同。F5 的 28 组结算、2 组时序、10 组拒绝及普通投 12 笔均通过。普通投在原生伤害计算后合乘攻击方输出与受方承伤，再按剩余生命截断。双席验证 `1.25 × 0.5` 得 117，单位倍率得 187，另有低血量截断用例。非单位倍率仅做数值试算，未认定新倍率整局原生等价。D12 仍限制单位倍率，包括乘积恰为 1 的非单位配置也拒绝。

## 未通过、缺料及复跑范围

1. F3–F7、legacy 六组历史格式日志对照通过。保留新标记，直接用旧验证器比字节时 F3 的 `Checkpoint repeat0/0` 和 F5 的 `continuous replay authored0/0` 均失败，首差为第 1 帧第 10 字节的 Format。F4、F6 各运行 38 局 24,068 拍后报 `Cross-process digest mismatch`，各 38 个摘要变化。F7 回滚通过，38 个原始摘要也变化。保留原断言及错误，双格式结果单列。
2. 原 F8/F9 的整支复现脚本依赖各自旧历史、旧目录和私有凭据。`verify_f8.py`、`verify_f9.py`、`verify_normal.ps1` 不作为 Q3 的整支成功项。尤其 F9 要求 F8 是祖先且导入器未改动。Q3 单独执行原生配对、全套测试、双格式投技回放和独立 K2。固定提交的 Git 对象、私有程序、五包及原生带均须在本机可用。
3. [Python](python.json)在 F 层跑全量，修正后重跑两个受影响目录和矩阵，最后单跑修正的跑投桥接。Importer 165 模块 734/734。其他工具 27 组 331 项，329 通过，0 失败，2 跳过。Windows 不允许本机创建目录符号链接。R19C 的历史编译审计固定 HEAD，在 Q3 提供对应输入时 16 过、1 跳过，另在 `aa8792bcbaa07bcc084b9b8e158353cd2332a04e` 上 17/17 通过。
4. [14 行矩阵](../r19-batch-blocker-matrix/matrix.csv)与冻结对象 `b8905dcc1f7a00683f1143580ffe023a6351fbd1` 字节相同。用 Q2 固定编译器和 F7 → F9 三个投技模块、一个 CLI 分支导出允许的精确差量，仍核对原 A2、C2。标准 5 行缺 3,109，有序 5 行缺 4,493，中性 4 行缺 2,728。全为 incomplete、unverified，安装和链接全为 0。
5. [原 G2 外接断言](../integration-q/reactions.json)仍未闭合。Rugal2002 缺空防图，CloneZero2000 空防显式空白，两者原包均禁空防且未证实对应状态。历史 C# 对两者的 AirBlockstun、air_guard 四项及 Python 的两项必备动画断言继续列为阻塞，未用蹲防代替。没有将该外部历史检查计入本轮通过数。

## 最小复跑

使用独立 D 盘工作树和空的私有输出目录。沿用 [Q 的本机输入](../integration-q/README.md)和 [Q2 的 O2 步骤](../integration-q2/README.md)，将候选指向本树。还需 `NEWKOF_D11_ARCHIVES`、`NEWKOF_D11_NATIVE`、`NEWKOF_D11_SLICE`、`NEWKOF_D12_CAPTURE`、`NEWKOF_D12_RANDOM`、`NEWKOF_D12_NATIVE`、`R19_NORMAL_PROGRAM`、`R19_DASH_ROOM` 和 `R19_ROOT_THROW_ARCHIVE`。缺私有输入时应检查实际跳过数。以下变量分别指向 Q2 的 Release Core、私有目录、原生输入根及三份候选回放输出。

~~~powershell
$proj = 'tests/BattleCore.Tests/BattleCore.Tests.csproj'
dotnet test $proj -c Release --filter 'FullyQualifiedName~Q3|FullyQualifiedName~QCheckpointTests|FullyQualifiedName~Q2ReplayTests'
dotnet test $proj -c Release
$dll = 'core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll'
dotnet run -c Release --project tools/Q3/Fields -- $q2dll $dll
python -B tools/Q/compare.py --work "$scratch/old" --reader $dll --program $env:R19_REAL_PROGRAM
python -B tools/Q3/compare.py --work "$scratch/branches" --reader $dll
python -B tools/R19E/literal_dispatch/snapshots.py . --a2
python -B tools/R19E/batch_blocker_matrix.py --archives @archives --output "$scratch/matrix.csv"
python -B tools/R19RootThrowReal/verify_f9_native.py $f8 $f6 $f9
python -B tools/R19RootThrowReal/Native/dash_bridge.py $env:R19_DASH_ROOM $env:R19_ROOT_THROW_ARCHIVE "$scratch/dash"
& ./tools/R19RootThrowImport/K2/run.ps1 -Checkout $k2 -Work "$scratch/k2" -NormalReceipts $normal -RepeatReceipts $repeat -DashReceipts $dash
dotnet build NewKOF.csproj -c Debug
dotnet build NewKOF.csproj -c Release
~~~

要复现旧字节失败，保留旧版验证器和输入，在隔离输出中载入候选 Core，分别运行 F3 LiveReplay 的 `verify <F9树> <final-checkpoints>`、F5 ImportReplay 的 `verify <content> <site.json> <paired>`、F4 ContractReplay 的 `verify <F9树> <final38>` 及 F6 的 `--image <real.json> verify <F9树> <linked>`。历史对照另编译独立测试进程，旧字节比较使用 `WriteHistorical`，每个恢复点另以当前写入器重新读写并推进，保留原始对照文件和断言。
