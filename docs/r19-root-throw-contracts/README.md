# F4 根投技与独立抓取

从 `5d502a0f89764ec1386a726a113fbcb8151d9657` 开始的独立候选 `audit/r19-root-throw-contracts`。战斗核心和测试到 `7b0163e`。固定 Ikemen 取证用原包，BattleCore 只运行隐藏原创夹具。没有写入角色包、选人入口、State1000 B/E 路线、K2 或导入器。

[原包输入与逐拍观测](native/README.md) · [候选回放摘要](sessions.json) · [抓取框和释放](throw-boxes.md) · [最终伤害接入登记](damage.md) · [同机门禁](gates/README.md)

## 两种取得机制

- 1500 的源属性是 S,ST，800 是 S,NT。F4 的 1500 对照仍用隐藏对局的水平距离参数、站立类别和原有免疫规则。仅实际结算出零初伤 ThrowHit 才创建双向目标。绑定演出、发招、ThrowAttempt 和命令取消均不能代替取得。这里没有复刻原包全部 Clsn 或 800 本体。
- 第 5 章的独立抓取框仅进入另一套内部原创夹具。普通投可拆，指令投按已配置规则取消并重新判断受方资格，空投要求双空中并击飞释放。打击后绑定仍须有打击接触。无身位宽度、关闭推挤、无可被投框分别验证。两类取得路径没有互相替换。

## 入口与状态归属

```csharp
var config = new RootThrowContract("Aster", "Birch");
var match = SourceRootThrowPair.OpenContract(hidden:true, config);
match.StepExact(1, t => FrameInput.Empty(t));
var wire = BattleCheckpoint.Write(match.CurrentState);
var resumed = SourceRootThrowPair.OpenContract(hidden:true, config, BattleCheckpoint.Read(wire));
```

- [OpenContract](../../core/BattleCore/Simulation/BattleSimulation.LiveThrow.cs) 要求显式 hidden。名称只用于本地夹具，可以同名。库归属以根席位决定。两席共享同一实证镜像动作体，没有按别名加载任何角色。恢复必须使用相同配置。旧的 [F3 OpenLive](../r19-root-throw-live/README.md) 继续保留原拒绝条件和原字节格式。
- [RootThrowRoute 和 RootRecovery](../../core/BattleCore/Simulation/RootThrowContract.cs) 声明取得、借库、宽度、绑定、付款边沿、转态、重力、暂停、反弹、起身与死亡释放。预设短开场和增加一拍的开场分别实测首个 GameTime 为 125 和 126，之后只取已提交战斗帧。没有逐拍外部时钟、触地参数或手工状态跳转。
- [执行器](../../core/BattleCore/Simulation/SourceRootThrowExecution.cs) 取得当拍提交 1501 / 施方库 1502 的 pending。下一拍先应用施方 Width，再绑定 (85,0) 一拍。元素 17 在施方 Time 101 付款一次，元素 29 在 Time 151 转入施方库 1406。落地用本体位置和速度判定，SelfState 选择受方自身库 5100。非致死在 5120 退出 H 时释放，致死跳过 Pause，在 5150 释放并提交终局。
- 归还、关系释放和双方能重新行动发生在不同拍。受方仍倒地时，施方已能在普通战斗路径识别指令、走动、再次发招及挥空。施方在墙前追到地面最小间距 30 时受推挤约束。受方须自然起身，提前中断仍拒绝。每个根单独保存收到过的投技次数与最后取得帧。按该根的付款历史重建生命，施受交换后不会把上一任施方的扣款记到另一席。
- [快照](../../core/BattleCore/State/BattleCheckpoint.cs) 在 F4 使用单独格式位。除完整双席状态与识别历史，另存配置、目标、接触镜头、借库、源速度、待暂停、一次性付款和施方恢复行动后的位移记录。位移记录只用来校验短暂的独立恢复窗口，继续执行读取当前状态。校验能拒绝已测的局部篡改，不提供抵抗整份伪造的认证。

## 实测结果

38 场原包对局共 24,114 拍。候选从输入起点比对至站立或 5150 结算，共 24,068 拍，其中 15,734 拍带执行体。跨进程连续回放和逐拍重新加载检查快照字节、输入与事件。58 次取得对应 58 次付款、58 次释放。原生另有 46 拍在终局之后，仅留作观察。

|真实输入|可复核的差异|
|---|---|
|前行 10、11、12、14、15、24 拍|109.1796875、106.09765625 挥空。103.015625、96.8515625、93.76953125、66.03125 取得。夹具以上述最远成功距离作保守上限，未声明中间的精确源边界|
|镜头靠向施方一侧|第 154 拍取得，第 352 拍归还。标准镜头中受方 X 为 22.25，仍贴近镜头边界。若施方同时追近，则释放时 X 为 122.26583|
|相同按键和宽镜头|归还 X 为 184.4735。5100 和 5101 首拍保留速度且不移动，第 357 拍起横移，5110 先乘 0.85 再位移。释放 X 为 375.82343|
|归还即追近或重新出招|第 292 拍前行，第 432 拍再次取得。另一输入第 296 拍再次出招，第 336 拍挥空，第 345 拍旧目标仍准时释放|
|原受方反投|第二次取得在第 516 拍。第 517 拍屏边限制施方位置，受方才绑定。世界坐标的四分之一格中点向负 X 取整，两种朝向第 714 拍分别为 −227.75、+227.5|
|初始 115、116 与偶数 GameTime 致死|前两者同扣 115，分别归零与剩 1。初始 1 生命延后一拍输入，第 95 拍 GameTime 220 取得，第 197 拍归零，第 281 拍归还，第 307 拍释放|
|同一局从满血到 KO|两席各验证连续九次取得，第 3,470 拍最后一次取得，第 3,572 拍归零，第 3,656 拍归还，第 3,682 拍释放。每次请求 −221，按防御和剩余生命实扣 221、221、221、203、186、177、141、115、15|

![三种归还轨迹](motion.svg)

对照逐拍检查双方 X、公开高度、朝向、生命、库、pending、绑定、双向索引、全局暂停和时钟。执行窗口另比对源受方状态和时间、源 Y、两轴速度、付款、防御及受控施方时间。浮点位置和速度误差上限 0.0001。自由行动期间比对是否正在 1500 及动作时间，未声称整个中立动作库或每一个 ctrl 位都已转换。

## 拒绝范围

- 开场参数仅有两套实测预设。起始生命一方必须为 1500，另一方可为 1、115、116、200 或 1500。低血开局仅证明作为受方。镜像防御尚未推广到其他角色。统一最终伤害接口只登记缩放与不可杀验收项。
- 标准视野只覆盖该镜像在固定舞台的接触、飞行、反弹与追近。自由移动超出已测视野宽度 290 拒绝。宽镜头只对满血、短开场及完整飞行滑移均在 ±385 内的组合启用。没有通用镜头实现。
- 不接受未证明的借库中断、受方主动脱出、锁定中追击结算、其他角色状态库、多人、Helper 或 Projectile 取得。独立框的空投只验证当拍释放。完整原生胜负演出和批量角色发布不在本次结论内。

## 失败与修复

|先失败|修复|证据|
|---|---|---|
|0f0bfa2|d8fafc2|偶数帧致死、换席与第三投共六项失败|
|aa09fef|bd8fec7|双方各复现离墙归还和归还当拍行动被拒|
|af3c26c、7e143d3|3094b93|边贴合误抓、双空中漏抓、打击绑定释放残高|
|a467b00|a2b87aa|反投时忽略屏边，施方停在 47.12890625|
|303488f|1cc0cf9|错误镜头和缩短追击启动帧的快照曾被接受|
|dd522cd|ff54dca|宽镜头、不同接触距离和视野越界|
|ff54dca|3369039|反席中点舍入第 698 拍误差 0.25|
|6b34455|59c22b1|低血施方和宽镜头越界组合曾能提前取得|

## 同机验收

[干净检出对照](gates/README.md)有 100 项相同的 Core 失败，错误消息与归一化完整调用栈相同。两个独立检出仅补入同一组 24 个本地生成的 Terry 配置文件后，[基线 6,148 项、候选 6,204 项全部通过](local-profiles.md)。两组结果均保留，仓库未收录这些配置。

- 两侧 Python 各 650 项通过、47 项跳过、0 项失败。Godot Release 非增量构建各 0 错误，保留同一个 CS8602 警告。
- [旧回放](gates/summary.json)的 42 例、3,166 个恢复帧回执一致，扩展配置 11 份运行时文件和 8 组归档重导产物逐字节一致。
- [五包矩阵](gates/matrix.json)的 14 行结果与 F3 及 E20 的对应观测一致。14 行均为 incomplete，整角链接和发布验收仍为 0。

## 复验

先按[原生记录](native/README.md)重采或离线校验。新建空目录作为日志输出。完整快照与原包留在私有 D 盘。以下在检出根执行。

```powershell
$env:PYTHONUTF8='1'
$env:R19_LIVE_OUTPUT='D:/r19-f4/recheck/media'
New-Item -ItemType Directory -Force $env:R19_LIVE_OUTPUT | Out-Null
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~R19LiveSettlement|FullyQualifiedName~R19RootThrowTests|FullyQualifiedName~R19RootContractTests|FullyQualifiedName~R19ThrowBoxFixtureTests'
$old='tools/R19RootThrowLive/Replay'
dotnet run -c Release --project $old -- record "$pwd" D:/r19-f4/recheck/f3
dotnet run -c Release --no-build --project $old -- verify "$pwd" D:/r19-f4/recheck/f3
$project='tools/R19RootThrowContracts/Replay'
$log='D:/r19-f4/recheck/f4'
dotnet run -c Release --project $project -- record "$pwd" $log
dotnet run -c Release --no-build --project $project -- verify "$pwd" $log
dotnet run -c Release --no-build --project $project -- legacy "$pwd" D:/r19-f4/recheck/f3
python tools/R19RootThrowContracts/motion.py $log
```

另直接读取 F3 已保存的 14 场 5,584 拍日志，先用旧入口逐字节复核，再将同样按键交给 F4 入口，每拍保存并恢复。第二次核对双方位置、生命、方向、目标、回合、时钟、全部事件与共享的执行字段。F4 新增的惯性、镜头及追近位移另验。两种格式分别做字节检查。旧 3,380 拍原生交集、16 个短付款探针、摘要及 47 项专项均保留。新增 33 项根对根测试和 23 项独立判定测试，合计 103 项。
