# Q359 — 投技释放、独立伤害及原生受投恢复
沿用原包捕获与七处绑定凭证。受投根在实际借用动作元素上执行 Turn、VelSet，随后沿原包 820 → 822 → SelfState 5100 以及本体 5101/5110/5120 恢复自身动作。落地及弹地仅承认有界原生轨迹，版边限制采用现有边缘宽度。下地与起身时间来自实际受投角色配置；不将投技伪装成普通 HitDef。
编译仅在源状态具备 TargetBind、TargetLifeAdd 时开放投技 EnvShake、默认 id/index=-1 的 TargetLifeAdd；非投技作用域仍拒绝。震屏保留真实源控制器参数，不声称渲染完成。发起者先执行，唯一已知目标的扣血在受投根扫描前投影；忽略攻击倍率、按目标 finalDefense 除算、最小正伤害 1、HP 上限和原生四舍五入，记录独立源支付凭证。当前只承认默认 kill/dizzy/redlife/非绝对值的非致死伤害路径，不实现计量、红血或 KO；计量主机仍拒绝进入投技。
检查点保留投技入口及输入；校验完整重放，结束后独立保存完成凭证和付款链。程序内缓存最近已验证的完整字节而非仅信任哈希或外部身份，新主机仍从入口重放。
原包克隆零对古利查力度双席回放：前+Y，810/820 实际入口，七处绑定、释放速度 -10/20、Elem13 震屏（10/3/90）、Elem14 TargetLifeAdd -187，目标 1200→1013，普通 HitDef 支付数仍为 0，双方返回自己的站立状态。测试包含每帧回滚、篡改位置和完成后支付拒绝、独立实例恢复后的继续推进。仍为有界通用候选主机，不代表其他投技、复合碰撞、计量、实机视觉或完整游戏已支持。
验证：
```
PYTHONPATH=tools/MugenImporter python tools/Q359/compile.py <private-data-root>
dotnet run --project tools/Q359/Check -- <private-data-root>
dotnet run --project tools/Q358/Check -- <private-data-root>
dotnet run --project tools/Q357/Check -- <private-data-root>
dotnet run --project tools/Q356/Check -- <private-data-root>/banks
SOURCE_ACTION_ENGINE=<pinned-root> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```
