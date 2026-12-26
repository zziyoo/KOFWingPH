# 根投技候选的边界与复验

基线 `ecf3c6893063761512178699d518a9c1244adb7e`。先有 [Ikemen 原包观测](README.md)（a25c7fd），后有候选。原生场景使用真实命令输入。BattleCore 入口使用原创、零初伤的近距离投技，独立构造时必须 `hidden=true`。没有手工 CloneZero 招式、完整角色导入、正式包变更、选人注册、默认开关或主模拟存档格式变更。

## 逐阶段结果

每行列出实际失败数及修复后专项通过数，后续阶段补充了反例和对照。

|失败提交|通过提交|失败 → 通过|证据|
|---|---|---|---|
|b89c4c0|920769a|2 → 2/2|双席已有 ThrowHit，结算后没有根目标关系。|
|ea1055c|4af7750|2 → 6/6|仅保存关系不能还原待初始化的借库状态。|
|5a2ee80|631e82a|6 → 12/12|首次冻结时受方 Time 应保持 2，原先走到了 3。|
|7cedcec|1633b68|2 → 22/22|受方延后出招时，宽泛的可投类别仍登记了目标。收窄为地面待机桶，拒绝别的对局结算。|
|19b2fab|f50dd12|2 → 24/24|延后一帧的实机指令证明偶数 GameTime 也可取得，且受方在转移当拍发出 Pause。|

## 接口与可验证范围

- [入口](../../core/BattleCore/Simulation/SourceRootThrowPair.cs) 只调用现有 1v1 投技结算。双方各一招，只接受此对局当拍的根对根 ThrowHit，按席位、轮次、取得帧及 HitID 建双向关系。空挥、冲突和本夹具的出招中目标均无关系。未把原包 S,ST 当成 S,NT，也未把原生属性免疫解释成统一的出招中无敌。
- [取数](../../tools/R19RootThrow/route.py) 根据 E20 固定 ZIP、DEF 校验控制器条件，按 AIR 时长前缀求得 [数值路线](route.json)。仅测试读取此路线。候选无角色名和招式号码分支，不为其他 CNS 自动开放导入。
- [状态程序](../../core/BattleCore/Simulation/SourceRootThrowExecution.cs) 独立保存接触快照和借库时钟。新关系 B 从施方的 Hold 开始，元素 29 的 TargetState 在同一库转 Fall，当拍执行 Time 0。按调度前 GameTime 和受方 Time 计算下一拍暂停。状态号相同、库不同的测试体会产生不同结果。仅接受下落触地与施方动画结束同时满足的归还，B 解析自己的 OwnHit。此时保留关系，宿主报告退出 H 才调用 ExitHit。
- [对照测试](../../tests/BattleCore.Tests/R19RootThrowTests.cs) 使用 hit、shift、guard、cross、poison、ko、lethal、repeat 两席共 18 段，从取得到归还含首尾 **3,558 帧**。固定距离夹具在对应接触帧前两拍发出指令。输入还包括接触时的引擎 GameTime、宿主回合结束边沿及前两帧 Y 得到的向下触地边沿。独立比对施受状态号、各自 Time、pending、受方库、冻结及全局暂停剩余。另一实例每拍写出、读回、继续，逐拍要求字节相同。篡改库号、待执行暂停、跨库配置、错席和提前触地均有负例。
- repeat 的完整接近、释放、再接近由原生跑通。候选复用同一对局程序，在两次宿主提供的接触窗口分别执行取得，中间没有模拟 5100 之后的起身和走位。候选的普通 BattleState 固定在接触锚点，后续只推进专用状态程序。禁止把锚点当作普通整局继续推进。

## 保持拒绝

1502 主动 ChangeState 在实机中没有发生，施方提前中断拒绝。死亡由宿主判定，仅接收已观测的元素 17 后一拍回合结束边沿，偶数接触致死组合无证据。TargetBind 位移、TargetLifeAdd 公式和防御修正、KO 后续、完整指令解析、普遍免疫与防御裁定均只保留原生证据。未扩展 Helper、Projectile、多目标、其他招式或另一条 State1000 工作线。

## 同机全量

[对照收据](comparison.json) 记录既有用例和故障的归一化摘要。BattleCore 基线 6,001/6,101，候选 6,025/6,125。双方相同的 100 项失败中，42 项缺文件、35 项缺生成配置、23 项缺目录。R19F 既有比较器另核验了全部 100 项的归一化完整调用栈，完全一致。MugenImporter 两侧均为 697 项，650 通过、47 跳过、0 失败。跳过原因相同。这里通过的是无新增回归对照。

[既有回放套件](acceptance-summary.json) 的 R19F 核心 979/979，R19E 工具 7/7，R19F 工具 16 通过、1 跳过。F23、25、26、29–33 的 42 个用例合计 3,166 个恢复帧，双侧收据相同。8 组归档 ZIP 产物逐字节一致，F27 收据和 F10 结果相同，后续配置通过 F41（36/36 战斗、8/8 跨阶段恢复）。这些是旧路径的回归结果，不计入 1500 原生样本。

## 验证方式

在独立检出目录使用相同的 .NET 8 Release、关闭分层编译、Python 3.11 UTF-8 环境。两个目录的 BattleCore 全量分别输出 `core.trx`，MugenImporter 全量用仓库的 capture_python_tests.py 输出 `python.json`。对照按原有 R19F 规则归一目录与源行号，核对失败名、消息、项目栈、Python 失败及跳过原因，并检查全部既有核心测试名及数量。原始 TRX 和私有运行材料留在本机。

```powershell
$env:DOTNET_TieredCompilation = '0'
$env:COMPlus_TieredCompilation = '0'
$env:PYTHONUTF8 = '1'
$env:PYTHONDONTWRITEBYTECODE = '1'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'
$candidate = (Get-Location).Path
foreach ($tag in 'baseline','candidate') {
    $root = if ($tag -eq 'baseline') { $baseline } else { $candidate }
    $env:PYTHONPATH = "$root/tools/MugenImporter"
    $dir = "$out/$tag"
    dotnet test "$root/tests/BattleCore.Tests" -c Release --logger 'trx;LogFileName=core.trx' --results-directory $dir
    python tools/R19F/capture_python_tests.py --root $root --out "$dir/python.json"
}
python tools/R19RootThrow/compare.py $baseline $out
python tools/R19F/acceptance_suite.py --baseline $baseline --out $out --reuse-full-tests
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~R19RootThrowTests
```

`$baseline` 与 `$out` 分别指向基线检出和新建的独立结果目录，均使用绝对路径。原生重新采集见 [复跑说明](README.md)。
