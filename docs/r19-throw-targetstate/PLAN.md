# 任务 F · 复验与后续对局计划

对应[五包矩阵](README.md)。按编译、原生方法、E20 对局、待测原包四层分别判定。以下命令从审计工作树根目录运行，PowerShell 示例变量由本地环境提供。Python 3.11.9、Go 1.27.4、.NET SDK 10.0.403，测试目标 net8.0。

## 已运行

```powershell
$env:PYTHONUTF8 = '1'
$dir = 'docs/r19-throw-targetstate'
python "$dir/inventory.py" $terryZip $zeroZip $kyoZip $rugalZip $krizalidZip
python "$dir/probe.py"
python "$dir/reference.py" $ikemenGit $goExe
dotnet test tests/BattleCore.Tests -p:NuGetAudit=false --filter "FullyQualifiedName~R19F46|FullyQualifiedName~R19F48" --logger "console;verbosity=normal"
```

- 五个 ZIP 参数顺序任意。默认逐行复核已提交 CSV，只有 `--write` 重建。二次读取一致，427 个不同的 (case, member, line)，229 次 F46/F48 准入检查按预期拒绝。无原包时其余三个命令仍可独立运行。
- [probe.py](probe.py) 在内存中编译原创单招，1 个正控及 9 个拒绝断言通过。对照用的是仓库通用按钮策略和 whole-import 的 Standing 终点。没有发布角色包。
- [reference.py](reference.py) 接受含固定提交的 Ikemen-GO Git 仓库及 Go 可执行文件。调用 git show 到临时目录，沿用仓库 F46 对三个 blob 的校验、字节码宿主和简化的 stateChange1 查库。在 [cases.go.txt](cases.go.txt) 中用原生方法和两个有界片段测试两席 × 两个初始方向。P2 只执行 C11536–11551 的内部分支，绑定计时只执行 C13007–13032。显式输入已裁定的结果、命中关系、暂停和受击标志。状态库为原创空体，坐标 setter 和生命上限为夹具替身，未跑碰撞、完整调度、公共状态、眩晕、红血、回合判胜或音画。免疫用合成的互斥属性位测槽匹配，未走 CNS 编码。方法探针中的空目标是独立前置条件，不能把它当免疫造成空目标的整链证明。
- 同一批固定源码另跑仓库 [F46 原生探针](../../tools/R19F/reference_f46_target_state.py)，96 个分派组合通过。可将该提交的 src/char.go、bytecode.go、system.go 用 Git 原始字节导出到同一目录，运行 `python tools/R19F/reference_f46_target_state.py $pinDir --go $goExe --out $privateReceipt`。均为方法级，原生整局 0。
- E20 C# **61/61**。其中 [TargetDispatch](../../tests/BattleCore.Tests/R19F46TargetDispatchTests.cs) 4、[UnifiedTransfer](../../tests/BattleCore.Tests/R19F46UnifiedTransferTests.cs) 29、[TargetBind](../../tests/BattleCore.Tests/R19F48TargetBindTests.cs) 28。F46 六条双席线路每条 33 帧，逐帧单步读回，另从借入第一/二状态、归还及有停顿时的待初始化状态共 20 个切点新建模拟器续跑，比较完整检查点、接触、对象接触、取得事实和事件。F48 双席含空挥、打防、再次命中、TargetDrop、受击打断、速度和空中退出，另有混合坐标与中途恢复。冻结测试向已绑定局面注入 3 帧 SuperPause，核对绑定、受方时钟与恢复后递减。真实启动 SuperPause 的配对被拒绝也有负例。上述正控的受方是 Helper，未验证五包根受方。

## 原创方法探针的判据

|准备|断言|
|---|---|
|B 的一条排除槽有效，改用不相交属性，再让槽到期|依次拒绝、通过、通过。无保留关系的扣血不改 B。|
|分别输入防御结果、overridden、KeepState、显式自库、借库|前三者不请求 p2。后两者同号 646 选不同库，借库后 H 且 ctrl 关闭。|
|A 的 X 为 40f，f 为 ±1，绑定偏移 (14,-6)|先得 (54f,-6)。绑定中发 647，受方 hitpause 时编号已换、初始化挂起，解除后初始化。施方暂停不递减。翻转施方后 X 为 26f，B 朝向仍为 -f。|
|只给 A hitPauseTime，直接调用计时段|计至零当拍仍有绑定身份，下一次 updateBinding 清除。此断言仅限计时段被调用的条件。|
|绑定者受击，分别给 -1、2 拍|负时长在该计时段保持，正时长转 B 自库 5050 并解除。另测 exitTarget 清除负时长绑定与双向关系，之后扣血无效。|
|B 生命 12、防御 2，HitID 7|错误 ID 8 不生效。两笔 -13、kill=0 后生命 5、1，末笔 -1 缺省可致死至 0，累计受伤 12。独立把生命置 20 后 absolute=1 的 -13 令生命为 7。|

## 待测根对根矩阵

以下都未计入通过数。先在可记录双方逐帧事实的固定原生对局上取参考，再用相同输入进入 E20 后继版本。遇到编译阻断记最早原因，不能把没有发生的后段标作通过。每行都交换 A/B 席位，再独立翻转世界 X 和初始朝向，方向输入保持相对前后。用不同库同号状态写入两个不同标记，并补双方同包镜像以排除按角色名选错实例。

|优先级与原包锚点|刺激与对照|首个应比对的事实|
|---|---|---|
|P0 取得，Terry98 800、CloneZero2000 1500|命中、空挥、普通防御、NT/ST 免疫前一拍/末拍/后一拍、HitOverride、上一目标仍在|先比接触结果和双向取得列表，再比 p1/p2 入口与 TargetState。免疫不授予新目标，已有关系单列。没有目标时三类 Target 写入都不应污染当前敌人。|
|P0 归属，CloneZero2000 1501/1502、Krizalid 810|同号异库、方向分支、借库内 ChangeState、SelfState、有/无有效返回体、待执行中再中一击|记录请求者、接收实例、库、ctrl、首个执行拍、ChangeAnim2 来源与返回标记。区分无效目标、未解析库及被覆盖的请求。禁止按号或席位兜底。|
|P0 多段与 KO，KyoOrochiType 830、Rugal2002 851|首段前生命设为 1、等于伤害、伤害+1、足够存活，另做高防御与 absolute 对照。把停顿插在两段间。|逐笔比 HP、kill、累计伤害及事件。先保命再致死，观察零血时后续 861/862 与 5150/5120 选择、裁定、回合重置。对照同时致死，不能预设清理早于末段。|
|P0 绑定与换边，Terry98 820、Rugal2002 1210|正负偏移穿越、显式 Turn、墙角、重新绑定、-1 后释放、施方被击、双方互绑|逐帧比绑定身份、剩余拍数、末拍标记、世界位置/速度和双方朝向。明确区分位置越过对方与显式转向。解除不能仅靠计时归零。|
|P1 暂停，KyoOrochiType 1415、CloneZero2000 1406 与 -2|分别插入 hitpause、Pause、SuperPause、可动预算，对比 ignorehitpause=0/1、重复满足的控制器及解除首拍|分别比发令者和受方的 Time、AIR、persistent、挂起初始化、绑定、每笔生命写入。冻结不可自行重发伤害，允许执行的控制器按源条件计次。|
|P1 多对象与中断，Rugal2002 1010、CloneZero2000 2100|Projectile 与本体同帧、同 HitID 的两个目标、错误 ID、筛后越界、目标消失与重新出生|按实际发起实例、库、HitID、筛后顺序及出生身份比对，排除用最后碰到的敌人替代全体。另跑双席互投同帧，记录原生优先裁定，不假定平局。|

### 回放与恢复验收

1. 保存同一对局初始状态、配置指纹、逐帧输入及不间断轨迹。每帧记录实际发生的接触与取得、双方实例和库、状态号/Time/AIR/ctrl、选中目标、绑定、HP、事件和回合。跨引擎只比语义事实。镜像先换席并归一化世界 X、速度与朝向。
2. 分别在接触前一拍、取得后、请求待初始化、换库首拍、绑定首/末/解除拍、转身前后、两段扣血之间、暂停中与恢复首拍、零血判胜前、SelfState 后、次回合首拍切片。额外在同帧多控制器前后记观测点，不假定支持帧内快照。
3. 每个可用帧边界用 BattleCheckpoint.Write/Read 读回，在新 BattleSimulation 用同一输入后缀续跑至尾。每帧严格比对同向基线的检查点字节、Contacts、ObjectContacts、TargetAcquisitions 和 Events（含顺序与次数）。失败报告附最早分叉帧、控制器位置、双方状态库、目标身份、绑定和 HP 差异。
4. 负例分别篡改库归属、回合序号、目标出生身份、绑定发起者、待执行标志或重复扣血记录。要求非法状态拒绝，合法恢复不重放已结算段。跨回合重新取得时验证旧关系不复活。
