# Q341F：源 Projectile 的独立 Pause 移动预算

固定原生 char.go 的 Projectile 初始化默认 pausemovetime 为 0；bytecode.go 显式非负值出生时加 1（int32 最大值不溢出）；每个真正活跃且无自身 hitpause 的 update 都递减正余量，包括正常帧。暂停时余量为 0 或小于 -1 冻结，-1 无限推进。它不是 Helper 仅暂停时扣预算，也不是 Explod 的效果年龄阈值。源正状态编译保留显式操作数，未写该字段的旧银行和快照保持原样。

在已有根冻结、可追溯道具域中，按各实例预算移动、推进 AIR、消耗寿命或保留冻结位置/寿命，重算地面防御距离；根的 projectile contact history 冻结。可能发生的道具/角色/助手或异方道具接触仍原子拒绝，不虚构支付，暂无暂停中新生 Projectile 与计量器调度、超暂停及空防。

合成角色五个实际源控制器（默认、0、2、-1、-2），16 帧两次 Pause，验证出生、预算、运动、AIR、寿命、防御距离、冻结根及回滚，伪造预算拒绝。另有运动道具第 3 帧接触拒绝测试。不是特瑞原包实测。

```
PYTHONPATH=tools/MugenImporter python tools/Q341F/make_fixture.py <fixture> <pinned-engine>
dotnet run --project tools/Q341F/Check -- <fixture>
PYTHONPATH=tools/MugenImporter python tools/Q341F/make_fixture.py <contact-fixture> <pinned-engine> contact
dotnet run --project tools/Q341F/Check -- <contact-fixture> --contact
```
