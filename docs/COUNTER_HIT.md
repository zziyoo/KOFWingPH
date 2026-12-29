# 打康判定与角色数据

## 命中帧

`CounterHitRules.Sample` 读取目标在本次接触结算前的姿态。运动、出招和阶段切换已生效，受击中断尚未写回。近战互中先取双方结果再写回。投射物按原有顺序在自己的接触时取样，先前已经受击的目标不会再次被算作仍在出招。

| 目标状态 | 0 起始的动作帧 | Hit / ProjectileHit 的 CounterPhase |
| --- | --- | --- |
| 起手 | [0, startup) | Startup |
| 有效 | [startup, startup + active) | Active |
| 纯 MAX 发动 | 整个动作，含闪光结束后的可受击帧 | None |
| 收招 | 从 startup + active 起 | None |
| 其余状态 | — | None |

地面按状态机阶段，空中 `AirAttack` 按 `MoveElapsedFrames` 切分。有效阶段内的攻击框间隙仍属有效阶段。实际命中才在既有事件上写入阶段，`CounterHit` 等价于阶段非 None。防御、相杀、投技、返技、未命中与重复接触不会生成打康提示。命中事件的序号、数量和实扣伤害语义保持原样。

有 `maxMode` 且整招都没有打击、投射物或投技配置时，动作时钟仍会经过起手和有效阶段。此时被打断只结算普通命中，不产生即时提示或额外加成。旧伤害脚本仍按原动作时钟取样。这个判定只针对发动动作，爆气后的拳脚照常判定。详见[联合门禁与回放差异](guard-counter-airtech/JOINT_GATE.md)。

HUD 逐个消费已提交的表现帧，按攻击席显示，互中可以同时显示。受击席 HitPause 期间保留提示，恢复后显示 42 个逻辑帧，末段淡出。重置和换局清除。回放通过输入重新计算判定，快照不增加打康计时器。

## 已有伤害和脚本

- 普通静态 `counterDamage` 是替换值。旧规则对空中出招保留目标的 `counterAirAttacks` 开关。分段命中仍按原先的优先级选取 `damageAfterPriorContact`。
- 脚本 `DamageScriptState.CounterAge` 属于攻击方，读取对手帧首攻击状态及同帧新起手。触发时为 1，随后最多保留 `counterGraceTicks` 个脚本更新。比如宽限 2 时依次为 1、2、3、0。收招时可能仍按脚本打康基数计算伤害，HUD 只显示即时打康。
- 保留的 HitDef 在执行时锁存，部分投射物在生成时锁存。旧击飞反应中允许原主追加的权限沿用原有锁存或脚本结果。因此即时打康和旧伤害分支可以不同。
- 原生导入仍以 `tools/MugenImporter/mugen_importer/state_damage.py` 已识别的伤害表达式和清零条件为准。没有从 `var(6)` 等计时器推导额外硬直、定格或击飞，也没有修改角色包。

## 可选配置

近战攻击、普通投射物的 hit 或时间线对应段的 hit 可增加下列字段。省略整个字段或各项加值时均无加成。

```json
{
  "counterHitBonus": {
    "extraDamage": 5,
    "extraHitstunFrames": 3,
    "extraHitstopFrames": 2
  }
}
```

非负整数 `extraDamage` 在原始伤害表达式选定后相加，饱和至 Int32 上限，再统一应用角色倍率和体力上限。硬直加值只适用于地面普通受击。定格加在既有命中定格上，近战保留双方原本的差值，投射物只冻结目标。总定格每席至多 60 帧，越界拒载。

也可以在 `counterHitBonus` 内指定普通抛物线击飞。以下为该对象的示例。

```json
{
  "launch": {
    "velocityX": { "numerator": 5, "denominator": 2 },
    "velocityY": { "numerator": 6, "denominator": 1 },
    "knockdownFrames": 12,
    "wakeupFrames": 4
  }
}
```

水平速度取远离攻击方的方向，大小 0 至 64。向上速度大于 0 且至多 64。倒地至少 1 帧，起身默认 0。显式打康击飞替代该击的普通反应，使用受击者跳跃重力，保留强制倒地标记。它优先于普通拳脚的自动空中受身。空中受击由轨迹和落地状态控制，不向空中状态写地面硬直。
