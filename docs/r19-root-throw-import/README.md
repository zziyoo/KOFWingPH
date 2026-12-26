# F5 可导入的双根投技契约

独立分支 `audit/r19-root-throw-import-contracts` 从 F4 `80c3fa843285ab4f9c6552115d23309b18775e8e` 开始。核心和专项测试对应 `ce368ed69f7379e5be3e832eb068866e470cffcd`。新增入口需要包内 Hidden 和调用方 hidden 同时为真。正式数据、选人、State1000 B/E 与常规批量导入的准入条件不变。

[原创输入图](../../tools/R19RootThrowImport/fixtures/pair.json) · [编译产物](../../tools/R19RootThrowImport/fixtures/linked.json) · [真实位点](site.md) · [逐拍证据](sessions.json) · [K2 隔离实验](k2.md) · [F3/F4 对照](legacy.md) · [同机验收](acceptance.json)

## 生成和装载

[转换模块](../../tools/MugenImporter/mugen_importer/root_throw.py)消费一份由两个独立状态库构成的规范化投技图。示例为手写的原创输入，图中每条引用都有符号名称。编译器分别解析两库的入口、施方动作、受方借用体、转移体、落地、起身和死亡状态。只允许完整闭合的七状态图。根数、构造类型、字段、符号、局部编号唯一性、时序、方向距离、伤害类型及不可杀标识均须明确。未消费的状态和控制器也会拒绝。导出的 SelfState 槽由对方库提供，可在两库映射到不同编号。

[RootThrowPackage](../../core/BattleCore/Simulation/RootThrowPackage.cs)按相同边界重验生成物。Key 是库标签，不用于查找角色或硬盘文件。局内地址由席位、局部状态号、状态时间构成。轮次、两侧生命上限及初值、受方防御、出生位置、场地边界和最小间距随包给定。执行不接收外部时钟、镜头、触地信号或状态跳转。包格式 1 目前只有一种地面指令投输入，按下重脚后按各库给出的启动、距离和恢复参数求解。

```csharp
var pair = RootThrowPackage.Read(File.ReadAllBytes(compiledPath));
var battle = pair.Open(hidden: true);
battle.StepExact(1, t => new FrameInput(t, InputBits.HeavyKick, InputBits.None));
var snapshot = BattleCheckpoint.Write(battle.CurrentState);
var resumed = pair.Open(hidden: true, restore: BattleCheckpoint.Read(snapshot));
```

## 双库状态和时间

[实际接触与逐帧推进](../../core/BattleCore/Simulation/BattleSimulation.ImportedThrow.cs)复用普通识别、移动、水平投技和 [SettleRoots](../../core/BattleCore/Simulation/SourceRootThrowPair.cs)。[受控执行体](../../core/BattleCore/Simulation/ImportedThrowRound.cs)只在当帧真实 ThrowHit、零初伤、唯一根施受、站立受方、正确 Move 和可容纳绑定的舞台上取得。输入、启动、空挥、片段或缺失的选择器都没有独立取得权限。

|阶段|读哪个库|取得与释放约束|
|---|---|---|
|实际结算|施方 Entry 决定 HitID、P1 和 P2|保存轮次、取得帧、启动帧、施受席、HitID、该受方第几次被投、初始位置和生命。正反索引各一条，P1/P2 待初始化|
|绑定|施方动作本地时间|下一拍本地时间 0。按朝向给 X 加有符号的偏移，Y 只在绑定有效时保持。窗口结束保留横坐标，落回零高度。越过物理边界的绑定在取得时拒绝|
|付款|施方时间线和受方防御参数|每次取得只有一笔负请求。按受方百分数除数计算整数原生伤害，中点上取整且正伤至少 1，再按生命或保留 1 HP 限幅。付款键包含取得凭据及付款序号 0。存活时从下一拍冻结两个本地时钟和绑定倒计时，致死不暂停|
|TargetState|施方 Transfer|受方切到施方库的转移状态，局部时间从 0 开始，施方动作时钟继续|
|SelfState|受方 Own|达到转移体给出的返回时间后，施方结束动作，受方回自身落地体。双向目标仍存在|
|退出 H|受方 Own|存活进入起身首拍释放，起身走完才回地面站立。致死进入自身 KO 状态、释放并结算终局|

实测帧从首个按键 t0 开始。表内 `席/号` 表示当前受方执行的库地址。首席为 0，反席为 1。

|输入|取得并借库|第一拍绑定|扣血|转移|归还|释放|站立|
|---|---|---|---|---|---|---|---|
|reed 投 quill|t2 · 0/412|t3 · (+36,14)|t4 · 431→381|t9 · 0/703|t11 · 1/205|t16 · 1/412|t19|
|quill 投 reed|t4 · 1/333|t5 · (−42,0)|t8 · 736→663|t11 · 1/511|t14 · 0/19|t17 · 0/333|t19|

412 和 333 分别同时表示一库的借用体与另一库的起身体。两席均用 t0、30、60 的按键互换施受再换回。未按名称选库。开放的是本图的地面演出，受控窗口只接受中立输入，起身完成后再接受行动。F4 的镜头运动、追近和原生防御公式继续由 F4 专用入口处理。

## 回滚与拒绝

[快照](../../core/BattleCore/State/BattleCheckpoint.cs)给新域单独的格式位。保存不可变的完整包、按席计数、凭据、两个状态地址、绑定、暂停、已付款记录、双方识别状态和目标索引。恢复要求包与轮次相同。按取得帧重算本地时钟与应付边沿，重建各席余额和已完成演出的最短时长，核对出生位置、方向、目标身份、生命、投技姿势与终局。快照属于本地可信回放，校验没有提供抵抗整份重写的认证。

[专项测试](../../tests/BattleCore.Tests/R19ImportedThrowTests.cs)覆盖从真实按键到回归、先挥空再走近、同号异库、编号与标签重排、两侧交替、越墙拒绝、低血不可杀与 KO、提前归还、清除付款、伪造席位及 HitID 等。负例只对已取得的状态副本作破坏性修改。所有可达性正例都从开局输入推进。

|先失败|修复|观测|
|---|---|---|
|b96a14c|ed41567|新增转换模块前，输入图测试无法导入。实现后 5 项通过|
|f698253|beeafd4|双席真实 ThrowHit 后都因没有借库执行器而失败，远距空挥通过。接入后首轮 17 项通过|
|d5851de|ce368ed|替换出生距离、删除起身阶段、预定越墙绑定三项伪造快照曾被接受。补校验后 24 项通过|

## 来源和集成边界

原包只封闭一个初始化 TargetBind。它经过私有 ZIP、现有 IR、唯一位点、固定原生对照、数值片段、C# 链接和双席真实投技执行。其余部分由原创库提供。[真实位点记录](site.md)列出来源和下一缺口。完整的源 HitDef 及 p2stateno、前序 Width、1501/1502 与 1406 的控制器依赖、原生付款表达式和其他受方返回库仍须逐项证明。不会把保守的水平接触模型推广到所有 S,ST 或 800 S,NT。

主动脱出、受控阶段追击、多人、Helper、Projectile、连续多个付款控制器和任意 CNS 路径均未开放。K2 只在单独检出中测试，以数值记录对接，未引入其代码或倍率开关。五包 14 行继续为 incomplete，整角链接、运行验收和发布均为 0。

## 复验

本机工作目录 `D:/KOF-F5`。基线在 base，候选在 live，精确 K2 在 k2。使用 D 盘 Python 3.11 和 Pillow、本地 NuGet 与 .NET SDK。环境脚本将临时目录和各类缓存指向该目录。原包、生成数据、可执行文件、原始检查点和 TRX 只保存在本地。

```powershell
Set-Location D:/KOF-F5/live
. ./tools/R19RootThrowImport/environment.ps1
& ./tools/R19RootThrowImport/verify.ps1 -Archive "$w/private/site/input.zip"
& ./tools/R19RootThrowImport/K2/run.ps1
```

无原包时可省略 Archive，仅复验已发布片段、历史数字和原创路径。验证脚本重新编译输入图，字节核对规范化的链接产物，再以独立进程记录和重放。完整同机验证另见[执行步骤](checks.md)。
