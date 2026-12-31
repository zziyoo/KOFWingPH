# Q340B：正状态目标重定向与独立助手结算通路

正状态支持 `Target,Alive`、`Target(命中ID),StateNo` 等目标读取，缺省为 native 任意 ID（-1），不是 Enemy 的别名。读取必须有来源明确的实际目标、命中 ID 与原生 actor ID；矛盾、缺失或不匹配的清单明确拒绝。读取 `Enemy,Vel X/Y` 使用目标自己的局部方向速度；正状态 AssertSpecial 的 UNGUARDABLE 保留独立归属。助手在目标脱离受击状态后解除目标清单，独立 MoveContact 时钟不随之清除。

`make_fixture.py` 和 `make_round_fixture.py` 只制作明确标记的合成测试角色；不修改真实角色银行或补写未知原始触发条件。通过原生引擎固定源码编译合成状态和真实导入运行入口，分别验证默认/指定命中 ID、拒绝错误 ID、缺失/矛盾清单、速度与断言、独立 Helper 对原包古利查力度的待支付、实际支付及地面防御回合恢复、目标解除和逐帧回滚。需要私有 Q339 的原包银行作为受击角色。

```
PYTHONPATH=tools/MugenImporter python tools/Q340B/make_fixture.py <fixture> <pinned-engine>
PYTHONPATH=tools/MugenImporter python tools/Q340B/make_round_fixture.py <round-fixture> <pinned-engine>
dotnet run --project tools/Q340B/Check -- <fixture>/source-action-bank.json
dotnet run --project tools/Q340B/Check -- --round <round-fixture> <private-banks>/0
dotnet run --project tools/Q340B/Check -- --round-guard <round-fixture> <private-banks>/0
```

真实特瑞的 Q339 银行仍保留原先未解析的操作数，必须从真实原包重新编译才可验证完整能量波结算。未实现的 TargetState 结算仍保留拒绝条件；没有添加空中防御，不代表新的原生可执行文件或全角色实测。
