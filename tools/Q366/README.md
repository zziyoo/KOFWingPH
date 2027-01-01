# Q366 — 独立角色消波框与道具消波受击框

在现有作者碰撞层 `source-collision-layers-v1` 新增可选 `projectileCancel`（角色对飞行道具的抵消区域）与 `projectileCancelHurt`（飞行道具被角色消波/反射的区域）。未声明时回退原生攻击 Clsn1 / 道具受击 Clsn2；声明空数组明确关闭对应区域。道具之间的互相抵消仍使用 Q352 的 `projectileClash`，普通攻击、受击、GP、投技、推挤仍各用原来的独立框。作者示例：

```json
{"animation":1601,"element":6,"projectileCancel":[[11,-78,150,-32]]}
{"animation":8110,"element":1,"projectileCancelHurt":[[-40,-65,45,0]]}
```

核对固定引擎 char.go 14456 的原生 HF_P 消波：根必须拥有实际 P HitDef 活性与几何相交，取消不伪造命中、伤害或 MoveContact；Q353 双方明确作者反射许可继续生效，并使用相同独立消波几何重核反射凭证。暂停域继续保守拒绝真正接触。新消波凭证同时保存道具出生源、角色实例、两侧实际 AIR 时钟、坐标和朝向，读档时重新验证来源与实际相交；旧无几何消波凭证不作为有效新快照。

真实源卢卡尔出波对草薙京 P HitDef：左右席原生默认 tick31 取消；控制作者宽消波框独立提前至 tick26；显式空角色框或空道具目标框在原生抵消时点不取消。独立反射双许可同样 tick26 真实反射并随后命中原发射方。无几何或伪造位置/反射位置拒绝。受控覆盖相同草薙京真实状态1605 的普通命中不变（tick32支付36点），波对波仍在 tick21 互消，与角色消波目标区域空/宽无关。全部左右席验证及逐帧回滚；尚不代表同时多目标争夺、暂停域真实消波、反复反射、原生二进制或客户端实测完成。无空防。

```
dotnet run --project tools/Q366/Check -- <private-five-banks>
dotnet run --project tools/Q352/Check -- <private-five-banks>
dotnet run --project tools/Q353/Check -- <private-five-banks>
SOURCE_ACTION_ENGINE=<pinned-root> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```
