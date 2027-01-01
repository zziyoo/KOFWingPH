# Q365 — 独立 GP 格挡框与显式自动格挡规则

原生引擎的 HitOverride 有 forceguard 与 keepState 等独立选项（char.go 11526 及 13071 后的受击移交）；不能把所有 GP 当成相同受击或霸体。这里开放 WingPH 明确配置的 `forceGuard` 模式：在相应 AIR 元素添加独立 GP 矩形及其规则（来攻姿态、攻击种类），只有合格的真实 HitDef/飞行道具攻击与 GP 矩形相交、通过 HitBy/hitflag 和有效 guardflag，且不是 unguardable，才自动结算源格挡，无需按后。被排除的 GP 不吞掉同帧的普通受击/格挡候选。没有规则的旧 GP 框仍显式拒绝，不推测效果。

```json
{"animation":200,"element":1,"guardPoint":[[-30,-60,30,0]],"guardPointRule":{"mode":"forceGuard","postures":"SCA","classes":"NA,SA,HA,SP"}}
```

沿用 source-collision-layers-v1 原包绑定验证，保留原 Clsn1/2 和已有独立框。源动画时钟、元素、矩形索引及世界几何重新核对；首次 GP 使用正常源 guard 伤害、加气、暂停、150/152 移交与恢复。若处于攻击且实际反向攻击框未命中，保留独立攻击/受击/GP 框并按明确 forceGuard 策略进入格挡，而不是隐式霸体。实际 GP 付款凭证绑定原始检查点、输入和源重放，丢失/篡改凭证拒绝。

受控原包 AIR 规则：古利查力度 X 对草薙京，静止 GP 自动格挡0磨血；攻击、受击、GP三种同帧共存且实际反向攻击框未相交时自动格挡0磨血；GP排除NA仍通过原受击框扣30；卢卡尔原包飞行道具对草薙京自动格挡11磨血。均以真实源输入/HitDef运行、双方互换，8条路径共284帧回滚通过。独立主机重建待支付及完毕检查点、伪造付款拒绝。不是通过修改原包自带规则宣称原角色实际拥有 GP。

不支持尚未明确定义的 keepState/霸体 GP、GP方与对手双向真实攻击同时命中的复杂争夺、GP与其他辅助对象重叠、计量GP或原生二进制实测；不加入空防。现阶段仍为核心导入候选。

```
dotnet run --project tools/Q365/Check -- <private-data-root>
dotnet run --project tools/Q354/Check -- <private-data-root>/banks
dotnet run --project tools/Q364/Check -- <private-data-root>
SOURCE_ACTION_ENGINE=<pinned-root> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```
