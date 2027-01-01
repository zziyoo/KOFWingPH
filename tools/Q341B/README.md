# Q341B：已支付受击/防御交换的源全局暂停

在 Q341A 默认零移动预算 Pause 上接入已支付普通根攻击的反应时钟。全局帧与输入采样继续；双方 AIR、动作时间、击退位置、受击震停、命中硬直、攻击者独立 hitstop、MoveContact 年龄等保持冻结。已支付回执不重复执行，暂停帧单独计数，反应校验使用实际运行帧数而非世界帧数。

固定原生引擎源码编译的合成攻击角色对私有原包古利查力度，分别在真实伤害/防御已经结算、受击震停尚未结束时执行两帧全局暂停。对照同一源脚本仅移除 Pause 的基线，命中与防御恢复总时长各应增加两帧，伤害与加气只支付一次；逐帧快照回滚和伪造暂停历史拒绝。没有将此合成攻击冒充特瑞原包。

```
PYTHONPATH=tools/MugenImporter python tools/Q341B/make_fixture.py <fixture> <engine>
PYTHONPATH=tools/MugenImporter python tools/Q341B/make_fixture.py <baseline> <engine> baseline
dotnet run --project tools/Q341B/Check -- <fixture> <private-banks>/0
dotnet run --project tools/Q341B/Check -- <fixture> <private-banks>/0 --guard
dotnet run --project tools/Q341B/Check -- <baseline> <private-banks>/0 --baseline
dotnet run --project tools/Q341B/Check -- <baseline> <private-banks>/0 --baseline --guard
```

当前仍拒绝尚未支付的反应、独立助手/道具/活动效果、借用状态、未消费攻击及特殊反制暂停；下一阶段单独接通助手 pausemovetime 与效果时钟。空中防御禁用不变，未经原包重编译和实测不宣称特瑞慢处理完成。
