# 克隆零 S0 · 隐藏的开场入口

冻结父提交 `64eb2b8402fb9f71bef3e5cb84ae16a3cc1c5872`。按 G3 `b3b107bc` 的 S0 路线核对 H `fd902324d49f0dffdced7578800fca804f4efe2c`。实跑 Ikemen `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。结论限于[这份来源收据](source.json)标识的授权输入和下述环境。

## 实际加载和选择

在新进程分别追踪读取、每个候选头和最终安装的对象。角色侧按 DEF@17 读 ANIM（`char.go:4656–4690`），编译器先按 @9 建 CMD 命令表，再编译 ST 和 ST0（@11、12，两者可交换）、ST1@13、ST2@14、CMD 状态、STCOMMON@15，最后按配置读 9 份公共 ZSS。CNS@10 和 ST 引用同一成员，CNS 不额外注册状态。ST2 取 DEF 指定的 BossAI 成员。记录了 98 条命令、200 个动作、133 个原包状态头和 131 个生效定义。

| 状态 | 生效 | 被覆盖 | 实测后继 |
|---|---|---|---|
| 190 | ST@143 | STCOMMON@1223 | 通常由 ST@193 在 AnimTime=0 转 0。特定对手名使 ST@160 转 191 |
| 191 | ST@200 | STCOMMON@1240 | ST@217 转 0 |

普通开场若错取 STCOMMON@1233，将在 Time=0 转 191。24 个进程中 ST 先读 8 次、ST0 先读 16 次。本包两槽无交集。对真的同级冲突拒绝静态选边。[原创夹具与引擎行号](fixtures.md)及[结果](fixtures.json)覆盖跨文件后定义仍须通过编译、同文件重复在默认容错模式跳过正文、严格模式拒绝等 21 例，得到 22 个结果。

## 逐拍证据

H 的原创 Peer，间距 32，人控、色号 1，初始随机种子 191702。帧号 f 从每段重置后的第一次动作起算，t 从首个可控动作起算。采样点为动作前、控制器执行前、帧末，另作原生帧末存读。P1 与 P2 交换角色位置，朝向分别为 +1 和 −1。

| 条件 | 两席共同观测 |
|---|---|
| 普通 f0 | 待初始化 5900，AIR 0 的 AnimTime 为 −103。ST1@743 创建 8000，STCOMMON@2459 创建 20000，@2474、2479 清变量，@2484 进入 190 |
| f29、115、116 | f29 首次进入 RoundState 1。f115 动画元素 11、龄 5、剩余 1。f116 元素已回 1、龄 0，AnimTime 为 0，绘制索引仍为 11。ST@193 请求 0。STCOMMON@5 继承 190，@16 才换 AIR 0。帧末 Time=1，AnimTime=−102 |
| f123 | 首次 Ctrl，状态 0、Time=7，元素 2、龄 2、AnimTime=−96。只改 ctrl.time 从 4 到 5，转 0 仍在 f116，Ctrl 变为 f124 |
| 重开 | f133 帧末起请求引擎 F4 重置，speedtest 在 202 拍后重开。RoundNo 仍为 1，种子续为 899748832，重新走 5900→190→0，首 Ctrl 仍为 f123 |
| 真实 KO 换局 | 绝对帧 537 开始第二局。5900 不再走 @2484，未创建 20000。第 35 拍（绝对 572）宿主请求 0 并开 Ctrl，Time=0，AIR 0 已到元素 8、龄 0、AnimTime=−68。整数留存，浮点清空 |
| 对手名分支 | 只改 Peer 的名字为 Maxima。f0 由 ST1@25 抢先转 190，ST@160 当拍转 191。f1 才出现 8000，未创建 20000。f214 转 0，f221 首 Ctrl |
| 首控后原生对照 | Start 在 t8 进入 195、t35 返回 0。外库在 t8 接管 780、t17 还库。t8 的 v10 分别缺失和 2，t17 为 10 和 11，保留席位执行次序差异 |

[历史核对](history.json)只提供 P1。与新采集共同核对 1,128 帧，Z-round 从绝对帧 580 输入开始分歧（H 按 x 进入 205，本次空输入留在 0）。8 个公共脚本和 H 的文本比对只需统一换行，原始摘要单列。[本次原生证据](native.json)含探针、引擎、载入、每组原始记录与运行摘要。6 个场景 × 双席 × 普通和每拍存读，共 24 次。逐项验证加载前缀后，12 对运行段每侧 3,668 帧、19,484,968 字节逐字节相等，含 6 对次序相反的 ST/ST0。额外 3,668 条恢复观测逐条等于相应帧末。证据范围为观测字段。原引擎仍报告未知参数和 AIR 9999 缺图，未验收像素、音效或引擎存档内存布局。

## 隐藏入口与恢复

[编译器](../../tools/CloneZeroS0/program.py)从授权包生成私有程序，不读取采集文件。[入口](../../core/BattleCore/Simulation/SourceIntroProgram.cs)绑定精确长度与 SHA-256，只接受 `hidden: true`。不改角色表、MatchSession、网络格式或现有 Standing 路线。

```csharp
var program = SourceIntroProgram.Link(File.ReadAllBytes(path), hidden: true);
var run = program.Open(new SourceIntroHost(seat, SourceRandomState.Begin(191702)));
while (!run.Current.Root.Ctrl) run.Step();
var ready = run.Save(); // 首次可控动作之前
var tick = run.Step();  // 仅允许再执行一拍空输入
run.Restore(ready);
```

[执行器](../../core/BattleCore/Simulation/SourceIntroProgram.Execution.cs)逐拍解释源条件、变量写入、状态变更和 AIR 时钟。仅支持限定的空输入前缀。−3 的人控门和 −1 的必要命令门通过时拒绝未链接的正文，−2 按顺序求值，两个纯 PalFX 条件利用为零的计时器排除。ST1@713 的随机条件在伤害判断前消耗随机数，特殊开场首拍提前退出。Helper 只计实例、状态和动画时钟。未实现命令输入、Helper 正文、战斗或整套公共 ZSS。重开和换局后的外部输入由宿主提供，[验证器](../../tools/CloneZeroS0/Replay/Program.cs)分别推进 202、366 次随机游标，第二局另给保留槽和下一实例号。没有用开场逻辑模拟 KO。

[Core 证据](core.json)记录 16 段从 f0 到首控动作结束的计算，含共用开场的对照组。对两组原生记录各核对 2,006 帧、24,058 个根控制器执行前位点。比较根状态、动画归属和时钟、角色朝向、稀疏变量、随机种子、宿主计时、Helper 身份与时钟。按类型区分布尔值、数字、缺键与写零。恢复时按同一初始条件独立重算可达前缀，验证通过后才替换状态。2,022 个切点逐个验证规范字节与可用的下一步，340 个边界继续比较完整后缀。199 次拒绝覆盖可见入口、改动程序、非法宿主、跨席、时钟、随机数、朝向、变量和越界等。

## 冻结回归

BattleCore.Tests Release 全量完成，6,856 项通过，0 失败，0 跳过，含 7 项 SourceIntroProgramTests。首次因空间中断的运行未计入。用同一份 Release 编译结果、Q3 私有输入和本次镜像从头重跑，加 `--no-build --logger "trx;LogFileName=$out/suite2.trx"`。保留本地完整 TRX 的 SHA-256 为 `228aba3c551b784e78c21be6546f103259243d462443e25825ccf80102dede92`。逐条取 UnitTestResult 的 `testName + "\t" + outcome + "\n"`，保留重名，按 Python 字符串排序，再拼接并以 UTF-8 求 SHA-256 得 `8d7ca176f5214c303250493490d0d8c191b060049c8f5f42fe32abb8485af514`。另有来源 5 项、历史对照和原生审计 18 项通过。

## 本机复核

在工作树根目录使用已有 D 盘离线缓存。新采集选不存在的私有输出目录，D 盘可用量低于 3 GiB 停止生成。原包、展开文件、引擎、私有表达式、原始记录与程序镜像均留在忽略目录。重采时 ST 与 ST0 的先后和相关原始摘要可能变化。对同一批留存文件可在 audit_native 命令后加 `--check docs/clone-zero-s0/native.json`。

```powershell
. D:/KOF-D8/env.ps1
$env:GOMAXPROCS='2'
$env:R19_ROOT_THROW_ARCHIVE=(Get-ChildItem D:/KOF-G2/packs/V1*.zip).FullName
$zip=$env:R19_ROOT_THROW_ARCHIVE
$out="$PWD/build/s0-new"
python -B tools/CloneZeroS0/build.py $ik $out
python -B tools/CloneZeroS0/native.py $out $zip
python -B tools/CloneZeroS0/fixtures/run.py "$out/S0.exe" --out "$out/check-fixtures.json"
python -B -m unittest tools.CloneZeroS0.test_source
python -B tools/CloneZeroS0/history.py --check docs/clone-zero-s0/history.json
python -B tools/CloneZeroS0/audit_native.py $out $zip
python -B tools/CloneZeroS0/test_native.py $out $zip
python -B tools/CloneZeroS0/program.py $zip "$out/entry.json"
. D:/KOF-Q/env.ps1
$pr='tools/CloneZeroS0/Replay'
dotnet restore $pr --source D:/KOF-O2/nuget/packages -p:NuGetAudit=false
dotnet build $pr --no-restore -c Release -m:1
dotnet "$pr/bin/Release/net8.0/Replay.dll" "$out/entry.json" "$out/compare.jsonl" > "$out/compare.json"
python -B tools/CloneZeroS0/compare.py $out "$out/compare.jsonl"
python -B tools/CloneZeroS0/compare.py $out "$out/compare.jsonl" --restore 1
. D:/KOF-Q/q3run/inputs.ps1
$env:NEWKOF_S0_PROGRAM="$out/entry.json"
dotnet test $test -c Release --no-restore -m:1
```
