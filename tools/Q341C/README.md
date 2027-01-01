# Q341C：独立 Helper 的源暂停移动预算

脚本 Pause 冻结根角色和无移动预算的助手，但原包 Helper 的 pausemovetime 独立生效。每次实际允许执行的暂停帧消耗一次助手预算，余量不会在下次全局暂停时重新填满；无预算助手仅推进世界帧和独立命令采样，本地 AIR/状态/MoveContact、随机数及判定计时维持。允许执行的助手走真实正状态，并可写入仍被冻结的父角色变量。快照记录余量与世界时钟，超出出生预算的伪造快照拒绝。

固定引擎源码编译的合成角色预先创建 pausemovetime=0 和 1 两个助手；连续两次两帧 Pause 验证后者只在第一次暂停执行一帧，随后预算耗尽，前者两次均冻结，父变量精确对应。另用合成攻击助手对私有实际古利查力度银行执行一次命中/地防支付、两帧全局暂停、其中一帧允许助手运行以及完整恢复；根计数不冒领、独立 MoveContact 与目标释放、每帧回滚。后段测试并非特瑞原包实测。

```
PYTHONPATH=tools/MugenImporter python tools/Q341C/make_fixture.py <fixture> <engine> 2
dotnet run --project tools/Q341C/Check -- <fixture>
PYTHONPATH=tools/MugenImporter python tools/Q341C/make_paid_fixture.py <fixture> <engine>
dotnet run --project tools/Q341C/Check -- --paid <fixture> <private-banks>/0
dotnet run --project tools/Q341C/Check -- --paid <fixture> <private-banks>/0 --guard
```

本阶段仍拒绝暂停中新生助手、新未消费的攻击、活动特效/道具、借用状态与计量器调度等未接入范围；无空防。实际特瑞慢处理需要原包重新编译与实测，未提供完整客户端。
