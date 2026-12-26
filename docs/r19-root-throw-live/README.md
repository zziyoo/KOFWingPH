# F3 · 根投技实时结算

基线 `e9a42a676b6d880361762d7815758580ab3eb172`。唯一入口是隐藏原创双席的 [SourceRootThrowPair.OpenLive](../../core/BattleCore/Simulation/BattleSimulation.LiveThrow.cs)。没有在选人、角色导入器、正式包或常规战斗里注册招式。对局使用 Cobalt 和 Ember，保留 1500 的 S,ST 证据身份。800 的 S,NT 不在实装范围。

## 实际执行

```csharp
var battle = SourceRootThrowPair.OpenLive(hidden:true);
battle.StepExact(1, frame => FrameInput.Empty(frame));
var wire = BattleCheckpoint.Write(battle.CurrentState);
var resumed = SourceRootThrowPair.OpenLive(hidden:true, restore:BattleCheckpoint.Read(wire));
```

受方可指定初始生命 1500、200 或 1，另一方须为 1500。恢复时传入相同的 leftLife / rightLife。两席都可以发招。对局输入原样取自 [F2 按键记录](../r19-root-throw-1500/receipt.json)，4–43 前行，51–54 下、后下、后、轻拳。第二次接近和指令也由原始按键驱动。

1. [BattleSession → BattleSimulation.Step](../../core/BattleCore/Simulation/BattleSimulation.cs) 在该对局走专用入口。自由行动使用普通指令识别、走位、间距、投技范围、免疫和结算。只有命中一条本招的根对根、零初伤 ThrowHit 才创建当轮的双向关系，HitID=1500。没有直接写入命中结果的测试入口。
2. [逐帧状态体](../../core/BattleCore/Simulation/SourceRootThrowExecution.cs) 先提交施方 1501 与受方借施方库 1502 的待初始化状态。下一拍施方 Width 向前留 90，受方按施方面向绑定 (85,0) 一拍。普通位置上施方不动。右墙第二投两人由 (265,295) 调整到 (205,290)，左墙对称。下拍解除，冻结不延长或重建已结束的绑定。另测了调度器显式暂停时绑定快照不动。原包未证明绑定与新 Pause 同拍重叠。
3. 施方时间取自 [原动画时长累计](../r19-root-throw-1500/route.json)。元素 17 和 29 分别以 Time 101 和 151 的进入边沿触发。伤害只支付一次，受方同拍执行借库的 1406。动作推进使用每拍真实输入和当前 BattleState，锁定期间双方指令识别仍连续采样。固定局前调度的首个有效 GameTime 是 125，之后取战斗帧号加偏移。没有外部 GameTime、暂停序列、触地或回合结束参数。
4. 1406 以源坐标正 Y 向下积分，首速 −8.4，进入 Time>4 后每拍加 0.66，水平沿施方朝向每拍 10.8。仍在战斗时，前十二拍遇偶数 GameTime 发出暂停，下一拍开始冻结两拍。落地由上一拍 Y 与向下速度判定。仅允许与施方自然结束同拍归还，SelfState 选受方库 5100。5101 的反弹、5110 倒地、5120 起身和 5150 终局使用镜像自身的有限状态体。普通 FighterState 的高度按向上为正投影，地下部分裁至地面，源坐标 Y 保存在执行状态中。
5. [BattleCheckpoint](../../core/BattleCore/State/BattleCheckpoint.cs) 仅在启用时扩展格式，保存双席真实战斗状态、轮次、目标、状态库、初始化、源运动、付款和暂停。每次恢复按接触事实校验有限状态的可达性，继续执行用的是当前快照。错误配置、跨席、改 HitID 或库、删指令时钟、重复扣血、早归还、早释放均有拒绝测试。快照用于同配置的可信本地回放，未提供防恶意整体重制的认证功能。

F2 旧的独立投影程序移到 [测试工程](../../tests/BattleCore.Tests/F2RootThrowProjection.cs)，原有 24 项仍单独运行。生产核心不再提供 F2 以冻结接触快照和外部边沿推进的 Link/Advance 入口。

## 实测时间线

|场景|取得 / 扣血|转移 / 归还|释放与后续|
|---|---|---|---|
|镜像首投|94 / 196，1500→1279|246 / 292，冻结 12 拍|345 进入 5120 时退出 H，372 站立|
|延迟一拍|95 / 197|247 / 293，1406 的 Time 0 已发 Pause|346 释放|
|低血非致死|94 / 196，200→85|246 / 292，冻结 12 拍|345 释放，372 恢复|
|低血致死|94 / 196，1→0|246 / 280，无 Pause|306 进入 5150，仍为 H 也释放，提交胜负|
|同一局墙角再投|516 / 618，1279→1058|668 / 714，冻结 12 拍|767 释放，794 恢复站立|

[原生付款与速度记录](native/README.md) 解释了请求值和实扣值。元素 17 当拍 var(5)=0，fvar(1)=1。请求为 −ceil(32×1000÷145)=−221。当前生命 200 的防御系数为 0.52，除数约 1.923077。221÷1.923077 约 114.92，最近整数为 115。生命 1 的系数为 0.24，实扣按 kill=true 限到 1。付款后按剩余生命重算的倍率不能回用于本拍。见 [额外档位](payments.json)。这些短探针只验证付款算法，不开放更多实战初始生命。

额外 16 档的实扣与单精度防御除数均与原包一致。尤其初始 110 的系数为 0.48，扣 106 后剩 4。初始 111 跨入 0.52 档，扣到零。不能把致死条件简化为单一生命阈值。

## 覆盖和边界

- 固定 Ikemen 原包 24 场景是独立对照层。[候选回执](live.json) 和 [按帧数值及快照摘要](live.jsonl) 为双席 hit、shift、guard、ko、lethal、repeat、whiff 共 14 条真实输入的连续对局。5,584 拍全部从第 0 帧录制和恢复，含接触前后及恢复行动。双方状态号、时间、库、pending、位置、生命、暂停、绑定和关系在有原生交集的投技窗口核验 3,380 拍。世界坐标允许 0.0001 的投影误差，候选回放字节及事件无容差。窗口外的候选延长段不计为原生对齐。自由行动画面中的状态号是原创夹具逻辑状态的展示映射。
- 普通后拉可被投。另在两席重放 immune 的首次拒绝窗口、nt 和 block 的输入，确保没有错误开启 1500。原生反投、800 本体、普通拳防御裁定、KFM 与同号陷阱库仍属原生对照。没有把本夹具的站立可投类别当作原包通用免疫算法。
- 一轮最多同一施方两次取得，第二次要求首投后镜像生命。只支持规定动作体和自然恢复。归还后的受方起身窗口仍由本状态程序管理，不支持此间施方追击或新动作，主动中断、偶数接触致死等未证组合拒绝。生命归零立即锁定致死后续，终局事件延至 5150 释放，未实现整个原生 RoundState 3 或胜负演出。没有通用 CNS 执行器、Helper/Projectile 扩展、手工 CloneZero2000 或整角自动导入承诺。
- [双席原始失败](../../tests/BattleCore.Tests/R19LiveSettlementTests.cs) 在 3733739 两次实际 ThrowHit 均已发生，但目标集合为空。0050ac6 通过完整连投。34a38d8 又证实暂停中删掉任一指令历史可漏过恢复校验，7e81936 校验双方 LastObservedFrame 后通过。[逐帧和负例](../../tests/BattleCore.Tests/R19LiveSettlementReplayTests.cs) 也包含暂停帧错误、绑定篡改和错误配置。

另有两席主动改变站位的负例。9a9f904 让双方先朝施方背墙走 70 拍，正常指令仍能命中，但按实测飞行速度无法到对侧墙。原生 5100 仍有向墙的局部水平速度 −8.1，现有样本中墙把横移约束为零。d169532 在提交取得前用同样的 Width、绑定及水平积分检查是否能到墙，归还时再核对实际位置。离墙后的惯性未证明，拒绝此组合。候选没有复现撞墙后被抵消的内部水平速度及后续防御变化。收窄后 47 项专项均通过，14 条对局的全部快照摘要不变。

## 同机准入

最终核心提交 d169532。Core 从 6,125 项增至 6,148 项，新增 23 项全部通过，候选通过 6,048 项。双方仍各有 100 项既有失败，归一化名称、消息和完整栈相同。Godot 项目非增量 Release 重建双方均为 0 错误、1 个相同的 CS8602（未动的 BattleSimulation.SourceObjects.cs 第 152 行）。[五包 14 行](gates/matrix.json) 保留原有 incomplete 结果，整包链接、运行验证、发布放行均为 0。

## 复跑

在 D 盘检出目录执行。指定新输出目录，避免覆盖之前的采集。先运行 [原生采证](native/README.md)，图像输出按 [原创诊断回看](reel/README.md) 操作。完整同机对照见 [验收](gates/README.md)。

```powershell
$env:R19_LIVE_OUTPUT = 'D:/r19-f3/recheck/media'
New-Item -Type Directory -Force $env:R19_LIVE_OUTPUT | Out-Null
$env:PYTHONUTF8 = '1'
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~R19LiveSettlement|FullyQualifiedName~R19RootThrowTests'
python tools/R19RootThrowLive/compare_live.py $env:R19_LIVE_OUTPUT
python tools/R19RootThrowLive/check_payments.py $env:R19_LIVE_OUTPUT
$project = 'tools/R19RootThrowLive/Replay'
$archive = 'D:/r19-f3/recheck/checkpoints'
dotnet run -c Release --project $project -- record "$pwd" $archive
dotnet run -c Release --no-build --project $project -- verify "$pwd" $archive
```

record 与 verify 是独立进程。前者只接受未存在的日志文件，逐帧落盘原始输入、事件和完整快照。后者同时从初始状态连续重放、从上一份落盘状态恢复后推进，并与逐帧摘要比对。完整日志、GIF 和逐帧 PNG 均在 D 盘，提交中仅含文本。
