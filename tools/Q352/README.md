# Q352 — 独立飞行道具抵消框

导入路线新增每个 AIR 元素的可选 `projectileClash` 矩形列表。未声明时严格保留原生 Clsn2 对消行为；声明空列表时本帧不参与飞行道具互相抵消；声明非空时仅使用该几何进行道具之间的对消。攻击 Clsn1、受击 Clsn2、根 HitDef hitflag P 消波、助手碰撞、角色推挤及命中/防御结算均不读取这个覆盖。坐标与原 AIR 盒一致，经过当前来源比例和朝向映射；双方按现有 priorityPoints 结算。暂停域继续保守拒绝接触，检测采用相同互消几何而非误用受击框。没有新增空中防御、反射归属或同时多目标支付。

## 作者入口

在通用导入命令已有 `--action-bank-engine` 的前提下，可额外指定：

```
--projectile-clash-boxes path/to/authoring.json
```

作者文件必须绑定当前原包 SHA-256 和所选 DEF SHA-256，元素编号从 1 起。每个元素最多 128 个有序整数矩形 `[left, top, right, bottom]`，仅给需要的元素写覆盖。示例（哈希取实际来源）：

```json
{
  "schema": "source-projectile-clash-v1",
  "archive": "<选中原包 SHA-256>",
  "definitionSource": "<选中 DEF SHA-256>",
  "frames": [
    {"animation": 8110, "element": 1, "boxes": [[-40, -60, 10, 0]]},
    {"animation": 8110, "element": 2, "boxes": []}
  ]
}
```

错误来源、重复/缺失元素、越界、乱序和非整数矩形均拒绝。覆盖进入独立产品的 SHA-256 和统一清单，不修改原包或直接认定为原生属性。原包无覆盖时编译格式不变。编译后的原包产品和角色素材不提交。

## 验证

```
dotnet run --project tools/Q352/Check -- <private-five-banks>
SOURCE_ACTION_ENGINE=<pinned-engine> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```

原包卢卡尔物理指令出波，测试用显式的作者覆盖单独验证新语义，并对照无覆盖的原包互消、角色命中、原包京 hitflag P 消波；逐帧快照恢复重放。非原生改造数据不冒充原生实机验证。

七条对消窗口路径：原 Clsn2 对消在 tick 21；延展作者框在两席均提前至 tick 16；空框两席均穿过原互消窗口保持两个有效道具；不同优先级在两席均正确保留高优先级道具并扣 1 点优先级。十二条单道具完整路线验证原框/空框/延展框的角色实际支付均为 108、tick 41；原包根消波两席均 tick 31、零支付。共 1122 帧逐帧还原重放；40 项 Python action bank 测试通过。
