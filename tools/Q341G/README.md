# Q341G：暂停期间晕值与崩防值时钟

在 StepMeteredCombat 已使用的 NewKOF 共通状态宿主中接入真实源 Pause。排队的原始输入帧正常扣值和结算，随后整段暂停仅推进世界帧及物理按键采样，两个角色的晕值、崩防值、冷却、共同锁定年龄/剩余、原始动画与控制状态冻结。暂停中首次按下的键不会提前扣晕眩时间，也不会在仍按住的恢复帧被重复计算作新按键。原始受击、助手及道具的各自时钟使用原有受控暂停域，不开放新的支付路线，不改变地防或加入空防。

实际源控制器编译的合成助手向私有原包古利查力度支付一次伤害/磨血，分别验证来源 200/150 点的扣减后冷却与回充，以及明确来源 1500 点达到共同晕眩/崩防待进入和已生效时的两段暂停。四条分别 92、89、114、112 个世界帧，验证两次暂停共四帧、真实支付唯一、实际达成锁定与解除控制、暂停期间按键物理边缘及逐帧回滚。不是特瑞原包实测，也不是 Ikemen 的原生共同视觉状态复刻。

```
PYTHONPATH=tools/MugenImporter python tools/Q341G/make_fixture.py <fixture> <pinned-engine>
PYTHONPATH=tools/MugenImporter python tools/Q341G/make_fixture.py <lock-fixture> <pinned-engine> lock
dotnet run --project tools/Q341G/Check -- <fixture> <private-banks>/0
dotnet run --project tools/Q341G/Check -- <fixture> <private-banks>/0 --guard
dotnet run --project tools/Q341G/Check -- <lock-fixture> <private-banks>/0 --lock
dotnet run --project tools/Q341G/Check -- <lock-fixture> <private-banks>/0 --lock --guard
```
