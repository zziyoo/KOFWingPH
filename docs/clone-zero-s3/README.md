# 假零 S3 双人战斗

基线是已冻结的 S2 `4c140e8669bbbc1086361f01780474a0c3dad4e2`。本分支保持 `hidden=true`，只接受指定的同角色、色号 1、两个人类席位与固定 320 单位空场。没有修改公共选人名单。这里的“脱离”指这一范围内的战斗执行。S2 的图形启动器仍是旧工具。

## 入口和依赖

[统一入口](../../core/BattleCore/Simulation/BattleSimulation.SourceDuel.cs)只在显式创建隐藏宿主时接入。每次推进都调用同一个 `BattleSimulation.Step(BattleState, FrameInput)`。命令行使用的 [Session](../../core/BattleCore/Simulation/SourceDuelProgram.Snapshot.cs) 负责物理按键转换、保存和取回这个入口返回的状态。

正式入口只读取三个固定 SHA-256 的私有转换结果。S0 与 S1 提供既有的来源约束和 S2 命令、接触与反应逻辑。S3 从授权原包重新提取 71 个状态体、601 个控制器、94 个 AIR 动作、47 条人类指令变体。转换过程不读采证记录。

[命令行进程](../../tools/CloneZeroS3/Run/Program.cs) 只引用 BattleCore。它不启动 Ikemen，不接受对手事实、目标状态、判定结果或预录帧。外面可以送入两席世界坐标按键和本局存档槽号。比较器[检查 .NET 清单并以硬链接临时装配](../../tools/CloneZeroS3/pipe.py)两个程序集、运行配置和三个私有程序，使用空工作目录与仅含 .NET 路径的 PATH。此项验证的是实际依赖，不构成操作系统安全沙箱。执行期间没有 Standing 适配器，也没有 S2 Live 或 Go 回退。

在已有三个转换文件的内存字节时可以直接使用以下接口。

```csharp
var intro = SourceIntroProgram.Link(s0Bytes, hidden: true);
var motion = SourceMotionProgram.Link(s1Bytes, intro, hidden: true);
var program = SourceDuelProgram.Link(s3Bytes, motion, hidden: true);
var sim = BattleSimulation.CreateSourceDuel(program, hidden: true);
BattleState state = sim.BeginSourceDuel();
BattleStepResult first = sim.Step(state, FrameInput.Empty(state.Frame));
var root = first.State.Fighter(0).SourceDuel;
var scene = first.State.SourceDuel!.Scene;
```

状态版本 43 保留两席的实际状态号、未初始化请求、状态和动画归属、元素时钟、生命与判碰上下文。两席均为 `SourceControlled`。只读的定点视图使用 Y 轴向上和世界速度，源状态按原方向和单精度继续积分。接触时的框、命中或格挡、KO 及局终事件通过 `BattleStepResult` 提供，源程序事件保留单独的有序列表。KO 后仍执行胜利姿态，最后一拍才提交局终。每个切点可以重新分叉，跨宿主、篡改状态、错帧输入、普通模拟器和旧序列化入口一律拒绝。

| 路径 | 正式执行 | 验证范围 |
| --- | --- | --- |
| 开场与指令 | 纯 BattleCore | 5900、190、可控、两套独立按键龄、命令缓冲、普通移动、双击、原 CMD 首个获胜行和停止条件 |
| 普通攻击 | 纯 BattleCore | 远近 200/205、210/215、220/225、230/235，蹲 400/410/420/430，垂直及斜跳 600/605 至 630/635，方向 260 与取消 265 |
| 判碰与结算 | 纯 BattleCore | 当前 AIR 绘制元素的攻击框和受击框、推挤、优先级、同拍互击、站蹲防、抢断、停顿、待扣血和双方待加气分拍 |
| 受击与恢复 | 纯 BattleCore | 150–153、5000/5001、5010/5011、5020、5030、5035、5040、5050、5070/5071、5100/5101、5110、5120、5150，230 借对方 231/232 状态与动画后归还 |
| 局间 | 纯 BattleCore | 双席各自以 2∶0 胜出，致命一击、归零、KO、记胜、胜利姿态、第二局补血和继承气量、终局拒绝 |
| 源数据与差分 | 原包只用于转换，Ikemen 只用于离线采证 | 冻结 S2 参考程序及补充镜头位观察程序均与正式进程分离。参考记录留在本机忽略目录 |
| 未开放 | 拒绝或无入口 | CMD@653、708、755 的 1000、800、700，其他未链接的状态、助手及指令，AI、异角色、不同舞台、换边、跳过演出、超时、双 KO，E5 的 1000、9000、9001 |

比较范围由[固定字段表](../../tools/CloneZeroS3/projection.py)定义。逐拍核验双方根和存活助手、控制器行号与操作顺序、归属、状态、动画元素与绘制元素、坐标速度浮点位、变量、指令名及全部活跃变体计时、受击与判定字段、回合和随机种子。ChangeAnim2 的状态及动画所有权单独比较，保持原生观察器没有独立 ChangeAnim 回调的语义。镜头补充比较横坐标、缩放、左右边界四个原始浮点位，包含负零。加入补充位后必须能剥除该字段并逐字节还原原始 S2 记录。

当前判碰按 S2 的固定镜头和 100 倍采证时钟约束，镜头速度并未证明适用于其他速度。声音、渲染、图形与素材输出不在此范围。部分非战斗效果只保留控制器派发与状态触发需要的计数。S2 观察器中未投影的表现层和内部字段不计为已验证。存档是同一会话内的不可写切点，不支持跨版本或跨进程读档。

## 冻结与新边界

[收据](receipt.json)只给出覆盖数、输入与输出摘要、里程碑和门禁结果。[整场和专项](../../tools/CloneZeroS3/verify.py)逐帧重新产生物理输入。整场 f470 起从当前战斗场景的间距、控制权、生命和阶段决定走近或出拳，恢复后重新决策。原始参考摘要必须与 S2 完全相同。支持的按键位为上 1、下 2、左 4、右 8、轻脚 16、重脚 32、轻拳 128、重拳 256、开始 1024。座位映射只翻转左右方向。

- 双席整场共 6,956 拍。每场自 f263、1471、1473、1979、3005、3477 恢复至终局，完整输出后缀共 18,388 拍，另有 6,428 次逐拍即时存读。f1471 命中，f1472 归零，f1473 KO，f1482 记胜，f1567 进入 5150。f1944 第二局重置，双方气量 1770 和 405。f3477 终局。
- 共享开场 130 拍。原 40 组专项左右各一，共 8,620 拍、924 个即时存读点、5,868 拍恢复后缀。六条未开放指令检查准确的席位、状态与声明行号、拒绝前后指纹一致和后续 18 拍无泄漏。另拒绝七类坏包或读档请求。
- [新增 22 组](../../tools/CloneZeroS3/edges.py)左右各一，共 4,200 拍、140 个切点、10,042 拍恢复后缀。包括远近阈值相邻两个走位时长、攻击框可达与后退一步挥空、轻重攻击同拍相交、上下段防御、临界松防与迟防、停顿末拍取消、十拍双击临界值、后跃、挑衅、反向同按和持续推挤。
- 初版红例包含助手出生少一次动画事件、首个可控拍倒计时少扣一拍、旧版纵向距离触发提前、反击标记未过期、固定镜头的四分之一单位取整和跟随速度。局部测试另验证短跳未换边、长跳越界拒绝、外部改写返回值不污染会话和存档。

统一入口接入前，反射红测缺少两处宿主调用、战斗状态、角色状态和事件列表。接入后五项均可用。双席直接入口测试覆盖同一帧分支出拳与出脚、命中确认前后的状态头、站防、非法输入与宿主、按当前状态决策的完整比赛、事件编号和换局恢复。统一入口与首版 S3 的整场、专项和补充边界输出摘要一致。

首轮接入发现旧版 v29 回放布局的九个失败和既有非法状态号 20 的一个失败。把三项属性按既有规则登记为必须为空的历史扩展，保留原布局摘要，活动的 S3 字段两种编码都拒绝。导入动作占用独立枚举区间 `0x100`。未更新任何旧测试预期。对照首轮失败列表，十项均在 186 项兼容复验中通过。

本轮完整回归 6,984 项通过，失败和跳过均为零。旧 6,943 项按显示名、结果、重复次数计算的摘要与 S2 一致，S3 新增 41 项。另有 S2 的 13 项与 S3 的 12 项 Python 测试。

## 本地复核

在已有 D 盘环境和授权数据上执行，保留 S0、S1 和 S2 冻结构建。采证命令需要全新输出目录。已有完整证据时可直接从 `verify.py`、`edges.py` 和回归部分复核。运行前确认 L6 没有严格性能采样。D 盘不足 3 GiB 时停止新增大型产物。

```powershell
Set-Location D:/KOF-Q/q3
. D:/KOF-D8/env.ps1
. D:/KOF-Q/env.ps1
. D:/KOF-Q/q3run/inputs.ps1
$t = 'tools/CloneZeroS3'
$d = "$PWD/build/s3"
[void][IO.Directory]::CreateDirectory($d)
$archive = (Get-ChildItem D:/KOF-G2/packs/V1*.zip).FullName
$env:NEWKOF_S0_PROGRAM = "$PWD/build/s0-final/entry.json"
$env:NEWKOF_S1_PROGRAM = "$PWD/build/s1/entry.json"
$env:NEWKOF_S3_PROGRAM = "$d/entry.json"
$env:PYTHONPATH = "$PWD/tools;$PWD/tools/MugenImporter;$PWD/tools/CloneZeroS2;$PWD/tools/CloneZeroS3"
$env:DOTNET_PROCESSOR_COUNT = '2'
python -B tools/CloneZeroS2/freeze.py build/s2
python -B "$t/program.py" $archive "$d/entry.json"
dotnet restore "$t/Run" --source D:/KOF-O2/nuget/packages -p:NuGetAudit=false
dotnet build "$t/Run" -c Release --no-restore -m:1
dotnet "$t/Run/bin/Release/net8.0/Run.dll" $env:NEWKOF_S0_PROGRAM $env:NEWKOF_S1_PROGRAM $env:NEWKOF_S3_PROGRAM --check
# 仅下列三条使用离线参考程序
python -B "$t/capture.py" build/s2 "$d/reference"
python -B "$t/edges.py" $d --capture "$PWD/build/s2"
python -B "$t/optics.py" $d
python -B "$t/verify.py" $d
python -B "$t/edges.py" $d
python -B tools/CloneZeroS2/e5.py $archive
python -B -m unittest tools.CloneZeroS2.test_e5 tools.CloneZeroS2.test_duel
python -B -m unittest discover -s $t -p 'test_*.py'
dotnet test $test -c Release --no-restore -m:1 --logger "trx;LogFileName=$d/full.trx"
python -B "$t/receipt.py" $d
```

省略 `--check` 时，命令行进程从标准输入逐行读 `step 0 0`、`save 0`、`load 0`、`status`、`reset`、`quit`。没有原包、图片、音频、完整私有轨迹或编译二进制进入提交。

## 余项

下一小步是把接触当拍标志、反向目标列表、可回复生命和连击数也纳入双向逐拍比较，随后核验时钟细节及表现对象生命周期。未开放的投、特殊技与气功仍需各自的状态体、助手和命中合同，不能从普通拳脚的结果推断。
