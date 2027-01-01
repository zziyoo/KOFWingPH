# Q353 — 作者授权的飞行道具反射与双重归属

固定原生 `bytecode.go` 的 projreflection 只是舞台镜像显示参数（char.go 绘制 ReflectionSprite）；原生 HitDef hitflag P 的精确语义是 Clsn1 对 Projectile Clsn2 后 flagProjCancel，不是战斗所有权转移。本阶段不将任何普通原包消波推断为反射。

作者可显式在根 AIR 元素声明 `projectileReflect`，并在飞行道具 AIR 元素上声明 `projectileReflectable`。二者同时成立、真实敌方 P HitDef 与源道具 Clsn2 接触时，才允许独立的一次反射。保持当前轴点、原动画、原出生回执、剩余寿命、时钟和本地速度，翻转朝向，将战斗座位及所有者转移；以后从不可变出生银行读取 AIR、控制器参数和原攻击/气力默认值，从现战斗所有者取得敌我关系、气力接收、道具历史和 ID 查询。角色命中由真正的当前所有者支付，原发射者成为接收者。独立互消框仍仅用于道具互消；普通 hitflag P 回归不变。反射帧不同时结算该道具的命中。

反射账目保留真实来源控制器、帧、姿态、朝向和几何；其所有者、出生和历史支付凭据在检查点与绑定银行分别验证，拒绝无账目、伪造出生源、伪造接触几何。暂不允许再次反射、非水平或变换过的反射、外国状态反射或暂停域反射，未实现反射专用 Hitstop 或任意原包自定义反射；空中防御仍关闭。

作者入口：在已有 `--action-bank-engine` 时使用 `--projectile-reflection path/to/authoring.json`。另可同时使用 Q352 的独立抵消框文件。作者 JSON 示例：

```json
{
  "schema": "source-projectile-reflection-v1",
  "archive": "<实际原包 SHA-256>",
  "definitionSource": "<实际所选 DEF SHA-256>",
  "frames": [
    {"animation": 1601, "element": 2, "reflect": true},
    {"animation": 8110, "element": 1, "reflectable": true}
  ]
}
```

上述元素号从 1 开始，反射方和可反射道具分别在各自来源的作者文件中声明。只允许两个明确布尔值；错误来源、重复或不存在的元素、非布尔值拒绝。输出重新绑定产品摘要及统一清单，不将覆盖混入原包。用私有银行复核：

```
dotnet run --project tools/Q353/Check -- <private-five-banks>
SOURCE_ACTION_ENGINE=<pinned-engine> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```

真实物理输入驱动源卢卡尔 1100、草薙京 1600→1605，合成显式双方授权：双方换席均 tick31 反射，命中 tick58 伤害56，防御 tick59 磨血6，现所有者加气100、原角色加气15；单边授权保留原生消波、零支付。8条共872帧逐帧还原回放；每条反射验证无账目/伪造源/伪造几何检查点拒绝。41项 Python 编译测试通过。没有新增原生二进制或 Godot 实际渲染验证，只有源码调用入口与独立候选。
