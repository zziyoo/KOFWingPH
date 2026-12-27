# 克隆零 S1 · 人控移动与 Helper

父提交为已推送的 S0 `6aa8552ea2650828e04bed246a41889156f668cd`，其父为冻结基线 `64eb2b8402fb9f71bef3e5cb84ae16a3cc1c5872`。S1 仅增添隐藏入口、验证工具和报告，沿用 [S0 的来源约束](../clone-zero-s0/README.md)。原包、镜像、引擎、解压目录、命令记录和 TRX 均留在本机。

## 验收结果

- [原生实验](native.md)和[收据](native.json)覆盖 17 组物理输入 × 两席 × 普通或每拍存读。两组各 6,124 拍，包括 4,182 拍重复开场和 1,942 拍人控动作。普通组与存读组的共同字段逐拍逐字节相同，恢复字段等于对应帧末。
- [Core 复算](core.json)对两组各核对 6,124 拍，含 290 次状态请求、65,904 个根控制器和 194,452 个子控制器执行前位点。共同投影摘要为 `88aafb8ca057d8d82e67bb785a748fb881aa869d086c5e30481b65b2335f7e6a`。原生插桩和 Core 计算分进程执行。Core 的外部输入只有私有 S0、S1 程序和按键。采集结果仅供事后核对。
- 从首控前到末尾的 1,976 个 Core 切点全部恢复，逐个重算完整剩余输入，共 87,234 次动作。每步核对序列化动作、控制器顺序和下一份存档的字节，并核对最后一个空后缀的存档。开场根逻辑另有 [S0 的恢复证据](../clone-zero-s0/core.json)。
- [回归收据](regression.json)保留 TRX 和按显示名、结果排序的摘要，重名按次数计。S0 全量 6,856 项通过。S1 定向 42 项通过，含 S0 的 7 项和 S1 的 35 项。另有 6 项原生观察器及 3 项比较器反例通过。

**S1 冻结**　代码基线为 `17784d671ab818b47595d0e64998bc080a5a3be1`。保留原 `rest.trx` 的 5,262 项，按原过滤器补跑 R19E/F 1,497 项和 R19C 132 项。三组汇总通过 6,891 项，失败、跳过、缺项均为 0。旧 6,856 项按显示名和结果保留重数，摘要与 S0 一致。另有 35 项 S1 新增测试。此前因空间中断的运行及重叠的定向运行均未重复计入。冻结提交只更新本文和回归收据。

## 运行边界与入口

[程序生成](../../tools/CloneZeroS1/program.py)复查源包、DEF 和成员，读取全部三层负状态条件、动作正文、常量和 AIR。人控域中有 12 个可达命令名。其余变体要求攻击按钮或在零时间内完成多步。程序按长度 1,205,660 字节和 SHA-256 绑定，`hidden: false` 拒绝。无选角登记，无 Standing 适配调用，无轨迹读取。

```csharp
var intro = SourceIntroProgram.Link(File.ReadAllBytes(s0), hidden: true);
var motion = SourceMotionProgram.Link(File.ReadAllBytes(s1), intro, hidden: true);
var run = motion.Open(seat); // 0 为 P1，1 为 P2。当前在首个可控动作之前
int forward = seat == 0 ? 8 : 4;
run.Step(forward);
run.Step(0);
var cut = run.Save();
var dash = run.Step(forward); // 同拍先请求 20，再请求 100
run.Restore(cut);
var crouch = run.Step(2);     // 同一份存档改按下，进入 10
```

[Open](../../core/BattleCore/Simulation/SourceMotionProgram.cs)从真实 S0 开场起算，可选回调逐拍观察。双方在空白场地从 −95 和 +95 出发，间距 190，以便无接触观察完整前跳。原包角色人控、色号 1、首局、零气，原创 Peer 静止，首控前无输入。t0 为 f123。每拍按世界方向输入 U/D/L/R 和 Start，掩码为 1、2、4、8、1024。左右由朝向转换。验证脚本给 P2 镜像物理按键。

本次只验收人控中立、移动、Start 和两个相关 Helper 的逻辑。AI、攻击键、碰撞、防御受击、外库接管、穿越转身、其他场地和完整公共 ZSS 不在 Core 覆盖范围。相距不足 30 或超过 290 时拒绝继续，以免越过当前物理模型。音效、残影记控制器事件，未验收呈现。原生观测覆盖引擎公共状态进入及更多命令内部字段，跨实现只比较下述投影。

## 逐拍如何执行

1. [命令时钟](../../core/BattleCore/Simulation/SourceMotionCommands.cs)按物理键、朝向和上拍状态采样。严格单方向边沿与按住方向分开。FF、BB 需要按下、释放、再按下，窗口 10 拍。长跳从纯下到含上的方向，窗口 18 拍。首控前根有 123 次空采样，20000 有 122 次。
2. [执行器](../../core/BattleCore/Simulation/SourceMotionProgram.Execution.cs)按 Ikemen `char.go:12238–12284` 处理基础动作请求。先更新状态号、前态、时间和待初始化位，暂留原类型、Ctrl 和动画。接着按 −3、−2、−1 顺序执行，再初始化正状态，处理同拍转态、位置、物理和落地。AIR 区分当前元素、绘制元素、龄、AnimTime、LoopStart 和末帧无限时长。AIR 47 四个元素共五拍。AIR 100、105 回到第二元素，41、44 末帧持续。
3. [条件执行](../../core/BattleCore/Simulation/SourceMotionProgram.Conditions.cs)保留短路和稀疏变量，根在每一可控拍扫描 117、88 条，再扫描 42 条命令至首个选中项。ST2@4 读取实际子 v59、AI 命令和配色。人控时根 v59 不打开，−3 无通过位点。−2 仍由 ST1@56 禁空防，@241 写 v8，@713 在伤害判断前消耗随机数。v2 保持缺键，v12、13、14 是已写零。两个纯 PalFX 条件在零计时器时排除。镜头双侧张力生效时按可用宽度与间距计算 Peer 背后距离并截断，后撤 t28 和后跳 t46 实测通过 ST1@672。只核对终态会漏掉这个事件。
4. [Helper 链接](../../tools/CloneZeroS1/helpers.py)和[执行](../../core/BattleCore/Simulation/SourceMotionProgram.Helpers.cs)在 f0 按 S0 的创建结果分配实例，出生当拍执行正文。8000 每拍执行源气槽控制器，按席位生成两个归实例 58 的效果。20000 从次拍起独立采样，执行自己的 −1 和正文。根子同拍出现严格方向或 Start 时，ST0@1414 写子 v59 为 −1，@1429 在当拍销毁。斜向保持不会销毁。未见父子槽合并或人控下的 +1 分支。
5. [比较器](../../tools/CloneZeroS1/compare.py)检查文件身份、场景、帧次、输入、有效命令名、八个有符号键龄、FF/BB 剩余窗口和完成步、长跳剩余窗口、状态请求顺序、每个通过位点的实体、槽行号、状态、时间和 v59。动作前后比较根及子状态、归属、朝向、Ctrl、AIR、变量、随机种子、位置速度的 float32 原位和气槽归属、缩放、计时。区分缺键与零、布尔值与数字、正负零。存档为带摘要的本地快照，检查程序、席位、随机游标、类型、时钟、变量和 Helper 约束。摘要仅用于检错，不保证任意重算摘要的外来存档可信。

## 正例与反例

| 输入或修改 | 验证结果 |
|---|---|
| 同局 sequence | t8 前走，t23 后走，t36 蹲，t46 起身，t59 跑，t72 刹停，t85 后撤，t101 进入 106，t116 跳，t153 落地，t167 进入 195，t194 回 0 |
| 第二次前按在 t18 或 t19，首次均在 t8 | 前者经 CMD@678 进 100，后者只进 20。中间插入下也取消 FF |
| 跑中上前、下后上前、上点按或持续 | CMD@688 跑跳，longjump 普通起跳分支，短跳 AIR 44 在 t37 落地，持续 AIR 41 在 t45 落地。落地由位置更新后进入 52 |
| t0 按下，或先斜向再单按前 | 前者首控当拍进 10 并销毁 20000。后者先保留子，t52 单向才销毁 |
| 调换席位、改程序、伪造存档、删除零键、改变时钟、子实例或效果所有者 | [入口测试](../../tests/BattleCore.Tests/SourceMotionProgramTests.cs)、[命令测试](../../tests/BattleCore.Tests/SourceMotionCommandsTests.cs)、[Helper 测试](../../tests/BattleCore.Tests/SourceMotionHelpersTests.cs)及[比较反例](../../tools/CloneZeroS1/test_compare.py)覆盖拒绝与失败后状态不变 |

## 复核

使用已有 D 盘工具链。先按[原生说明](native.md)取得两组独立记录。留存记录可直接使用本目录的 native.json。新采集需换成本次生成的收据，ST 与 ST0 的先后会影响整文件摘要。生成私有程序时目标文件必须不存在。D 盘可用空间低于 3 GiB 时停止生成大型产物。

```powershell
. D:/KOF-D8/env.ps1
$d="$PWD/build/s1"
$s0="$PWD/build/s0-final"
$archive=(Get-ChildItem D:/KOF-G2/packs/V1*.zip).FullName
python -B tools/CloneZeroS1/program.py $archive "$d/entry.json"
. D:/KOF-Q/env.ps1
$pr='tools/CloneZeroS1/Replay'
dotnet restore $pr --source D:/KOF-O2/nuget/packages -p:NuGetAudit=false
dotnet build $pr -c Release --no-restore -m:1
dotnet "$pr/bin/Release/net8.0/Replay.dll" "$s0/entry.json" "$d/entry.json" tools/CloneZeroS1/cases.json "$d/core.gz" > "$d/core.json"
python -B tools/CloneZeroS1/compare.py $d docs/clone-zero-s1/native.json --check docs/clone-zero-s1/core.json
python -B tools/CloneZeroS1/test_compare.py
. D:/KOF-Q/q3run/inputs.ps1
$env:NEWKOF_S0_PROGRAM="$s0/entry.json"
$env:NEWKOF_S1_PROGRAM="$d/entry.json"
dotnet test $test -c Release --no-restore -m:1 --filter "FullyQualifiedName~SourceMotion|FullyQualifiedName~SourceIntroProgramTests"
```

在冻结代码上按下列过滤器互斥划分。已有 `rest.trx` 时用第二行复核已完成组。最后一条要求完整覆盖 S0 的 6,856 条结果及 35 项新增结果，漏项、重跑计入两次、跳过或中断均拒绝。新运行的 TRX 自带时间和实例 ID，复核应比较结果摘要。

```powershell
dotnet test $test -c Release --no-build --no-restore -m:1 --filter 'FullyQualifiedName!~R19F&FullyQualifiedName!~R19E&FullyQualifiedName!~R19C' --logger "trx;LogFileName=$d/rest.trx"
python -B tools/CloneZeroS1/regression.py "$d/rest.trx" --rest-only "$s0/suite2.trx"
dotnet test $test -c Release --no-build --no-restore -m:1 --filter 'FullyQualifiedName~R19E|FullyQualifiedName~R19F' --logger "trx;LogFileName=$d/ef.trx"
dotnet test $test -c Release --no-build --no-restore -m:1 --filter 'FullyQualifiedName~R19C&FullyQualifiedName!~R19E&FullyQualifiedName!~R19F' --logger "trx;LogFileName=$d/c.trx"
python -B tools/CloneZeroS1/regression.py "$d/rest.trx" "$d/ef.trx" "$d/c.trx"
```
