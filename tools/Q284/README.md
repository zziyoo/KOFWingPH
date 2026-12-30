# Q284：来源路由接入 BattleSimulation / BattleSession

Q283 的私有来源路由包当前可以通过真实 Core 调度入口使用：

- BattleSimulation.ForAdmittedRoute(program, trustedRoot, attackerSeat)
  安装受认证的包及明确的可信根入口；固定场地和双方席位。
- CreateAdmittedRouteStart 产生独立的 BattleState；普通
  BattleSimulation.Step 与 BattleSession.StepExact 的正式输入帧、
  提交顺序和失败不提交行为被复用。
- 每次 Step 从不可变的来源回执重演，使用双方 FrameInput。
  不保存会修改的内部候选会话，因此相同输入可反复尝试。
- BattleCheckpoint.Write 使用独立 Q284/AdmittedRoute 格式；
  ReadAdmittedRouteCheckpoint 必须携带原有已认证的包、可信根
  及同一席位，完整重演才接受。普通 checkpoint reader、普通
  模拟器和普通回合初始化明确拒绝此域。普通快照编码无修改。

FighterState 仅为现有框架的只读坐标/受击显示兼容投影；实际
原版状态、姿态、动画、速度和二进制浮点位置仍由来源回执掌管。
负方向地下反弹仅在通用投影中钳在地面。通用血量固定为该
验证角色的基础值，并未实现伤害/气量支付，不能用此投影运行
普通对战或计算胜负。当前严格重演所有历史以校验输入和快照，
不是实时性能/正式 Godot 选人证明。

## 验证

用 Q283 CLI 从授权 ZIP 再编译私有路由包，按 Q275/Q280 的
物理原版输入取得原版日志（范围不扩大）：

```sh
dotnet run -c Release --project tools/Q284/BattleSessionCheck -- \
  "$PRIVATE/route-package" "$PRIVATE"/gap-*/native.log
dotnet run -c Release --project tools/Q284/BattleSessionCheck -- \
  "$PRIVATE/route-package" "$PRIVATE"/frozen-gap-*/native.log
```

每组十条连续真实路线 1,510 帧，152 次通过专用 checkpoint
完整重演，20 次相同物理输入的纯重复尝试，242 个错误状态/
席位/输入/回执与错误归属拒绝，10 次归还；双组共 3,020 帧、
304 次 checkpoint 重演、40 次同帧重复尝试、484 个拒绝及
20 次归还。5,206 个原版 Q80 行新鲜与冻结输入复跑一致。

旧 Q283 独立会话 1,510 帧、172 次快照重演仍通过。
BattleSimulationTests、QCheckpointTests、QAirCheckpointTests
专项 19 通过、0 失败、1 历史跳过（第一次稀疏检出缺两条旧
fixture；补入仓库已有 fixture 后复跑通过）。普通默认快照
初始及 120 帧的 SHA-256 与 Q283 基线逐字一致：

- 6FA73C41F1973FDEFEDAC6AAC96A2EAEFDFF30E3265D51F244DD2D2E895FE231
- 948A5997728D54CB362A0017FCC67F38EA2AA789487E553D2AAF3E0E173D3B3D

全量 BattleCore 未运行。其他来源角色的原始包当前无法访问，
未进行多角色实际运行认证，不冒充通用导入已完成。原始素材、
生成包和原版观察日志未入库。
