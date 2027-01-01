# Q363 — 普通攻击与普通投技的独立碰撞仲裁

按固定引擎 `Char.hittableByChar` / `countercheck`（char.go 11168–11246）处理首轮两个真实根 HitDef。攻击未激活的出招前摇仍能受投；有已激活普通攻击时，重新核对真实 AIR 攻击/投技/受击框、姿态、hitflag 和 HitBy。原包普通 MISS 投技在双方实际接触时，若普通 HIT 的反向接触合格且优先级相同或更高，普通攻击获胜；反向攻击被排除或投技优先级更高时投技捕获。保留全部几何候选，不能假装失败方不存在。捕获验证从原始实际双方游标及两方向几何重新鉴别反击能力；投技后的普通 HitDef 仍走 Q362 完整路径。

双席草薙京前+Y 对古利查力度 X 真实原包三种时序：在对方前摇未激活 HitDef 时捕获；双实际接触时草薙京原包 NotHitBy 排除普通攻击，完成投技后 100 点伤害。受控变体仅改草薙京原包状态800 的 NotHitBy 姿态掩码，以及相同/更高优先级测试所需的 priority。移除站姿免疫后，低或同优先级投技被 30 点普通攻击打断；高优先级投技获胜。十二条路径共1326帧完整回滚、单次支付及站立恢复。独立程序验证捕获后首帧；篡改原包免疫掩码会被拒绝。

未开放双普通 HIT 同优先级相杀、双方投技或 DODGE/MISS 复杂争夺、护甲/GP、计量投技、既有支付后再投捕或多实体争夺。不等同于新增原生二进制对照或客户端实测。

```
dotnet run --project tools/Q363/Check -- <private-data-root>
dotnet run --project tools/Q362/Check -- <private-data-root>
dotnet run --project tools/Q356/Check -- <private-data-root>/banks
dotnet run --project tools/Q357/Check -- <private-data-root> throw-banks
```
