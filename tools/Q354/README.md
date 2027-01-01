# Q354 — 同帧多类型碰撞层及独立格挡

原包 AIR 的 Clsn1/Clsn2 是攻击与受击基础几何；原生 HitDef attr 决定 NA/SA/HA、NT/ST/HT、Projectile 等类别，不能凭另一种图形凭空生成第二个 HitDef。NewKOF 作者层允许在同一个 AIR 元素同时保留独立投技攻击/投受、手动格挡、GP 检测以及反制矩形；原有 Clsn1/Clsn2、Clsn3/Width 推挤、道具互消与反射数据不被覆盖。原包缺省投技/投受退回 Clsn1/2，反制退回 Clsn1，手动格挡退回受击框；显式空矩形集与不存在不同。GP 不存在时没有附加几何，不推断原生免伤状态为 GP。

实际普通攻击与道具按本身的已捕获激活进行检测。投技 attr NT/ST/HT 只读取投技攻击/投受几何，普通攻击不读投技框；反制使用独立反制框对目标实际攻击类型。手动格挡矩形仅在本体已经进入有效地面格挡时参与；若另有受击框交叠，两个候选同时保留，合法格挡优先，否则按身体候选结算。一份激活即使多框同时相交仍只支付一次。空格挡框不删除受击框，只是不允许独立格挡。真实 GP 矩形与合法来击相交保守报告未链接的 GP 结算边界并整帧不支付；投技移交及同时多激活之间的伤害优先级仍未链接，不把它们当作普通攻击。无空中防御，原生推挤计算不改。实验室调试绘制可区分显式额外层，不宣称已运行 Godot 画面。

作者入口：已有 `--action-bank-engine` 的导入命令可额外使用 `--collision-layers path/to/authoring.json`，与 Q352/Q353 覆盖独立组合。

```json
{
  "schema": "source-collision-layers-v1",
  "archive": "<当前原包 SHA-256>",
  "definitionSource": "<所选 DEF SHA-256>",
  "frames": [
    {
      "animation": 100, "element": 1,
      "throwAttack": [[-5,-70,65,-15]],
      "throwHurt": [],
      "guard": [[-20,-85,45,0]],
      "guardPoint": [[0,-85,40,-20]],
      "reversal": [[10,-65,48,-10]]
    }
  ]
}
```

每个元素只声明要覆盖的层，值必须为有序有界整数矩形列表、每层最多128个矩形。错误来源、未知/重复元素或非法几何拒绝；编译产物清单绑定摘要，原包不修改。正常未覆盖原包产品字节不变。

验证命令：

```
dotnet run --project tools/Q354/Check -- <private-five-banks>
SOURCE_ACTION_ENGINE=<pinned-engine> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```

原卢卡尔实际按键轻波/古利查力度地面防御，两席原框和显式同框均 tick41 磨血10，同一激活双层候选仅1笔；宽格挡框两席 tick25 磨血10，空格挡框 tick41 实际伤害108，未按后时宽格挡框也仍 tick41 伤害108。实际普通拳 tick8 伤害78，覆盖巨大投技框及空投受框不改变普通攻击。GP 候选两席均 tick16 原子拒绝零支付。投技各类的 fallback/显式独立选择单测验证，不算投技实战接通。

最终验证：18 条路径共 1458 帧逐帧回滚通过；Q353 反射回归 872 帧、Q338 原生反制回归 164 帧通过；Python action bank 42 项全部通过。
