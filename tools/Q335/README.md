# Q335 — 来源晕值与崩防共通状态

- 来源银行读取角色 CNS 的 Data.dizzypoints 与 Data.guardpoints（未写明则取生命上限），来源 Constants 可以覆盖 pinned common.const 的正常/超杀乘数及启用开关。HitDef 与 Projectile 明确写入的 dizzypoints、guardpoints 按原生参数顺序求值；默认普通命中/防御乘数分别为 1.8/1.5，超杀 0/0.33。扣值使用原始 HitDef 伤害、来源攻防倍率，不受剩余生命截断影响。防御只扣崩防值、真实命中只扣晕值。原包五角色上限分别为 1200/1000/1000/1500/1000。
- `StepMeteredCombat` 是显式来源实战宿主，原有 `StepAirCombat` 不变。次帧实际支付后扣对应点数，受击或防御期间保持相应 60 帧冷却，之后每帧分别回 3 或 2。零点进入待晕眩/待崩防，待受击/防御原始控制器回到中立后切入 NewKOF 共通状态。晕眩最长 180 帧、至少 60 帧，实际按键新边缘每次追加减 3；崩防固定 80 帧。输入丢弃、角色 Ctrl=false、使用原包 AIR 5300（晕眩）及 5002/5012、5007/5017（硬直及恢复）；真实判定框随对应 AIR 更新，仍可被打中。晕眩待进入期间本宿主免疫新的根/飞行道具接触，晕眩或崩防中被命中会中断锁定并补满对应点数；晕眩后的受击连续期间不再次扣晕值。回到中立后可再次操作。空中依旧禁止防御。
- 共通状态及原始物理按同一帧提交，点数、冷却、按键边缘和锁定进度纳入快照。独立 Godot 测试工程默认开启，`--no-meters` 可关闭；HUD 显示两条量表与状态。
- **边界**：不是逐帧复刻 Ikemen 的 dizzy.zss/guardbreak.zss；尚无强制晕眩倒地、命中摇晃期间即时崩防、鸟和玻璃特效，创建此共通状态是在原受击/防御恢复后的中立边界。原生自定义特殊状态、同时命中等仍保守拒绝。本次没有新原生实机对照，不改正式主线。

## 复跑

```
dotnet run --project tools/Q335/Check -- "$PRIVATE/products" --strict
dotnet run --project tools/Q335/Check -- "$PRIVATE/products" --guard --strict
dotnet run --project tools/Q335/Check -- "$PRIVATE/products" --cooldown
dotnet run --project tools/Q335/Check -- "$PRIVATE/products" --interrupt
dotnet run --project tools/Q335/Check -- "$PRIVATE/products" --guard --interrupt
godot --headless --path tools/ImportedRoundLab --fixed-fps 60 -- --data "$PRIVATE/data" --meter-smoke --left 2 --right 0 --spacing 90
godot --headless --path tools/ImportedRoundLab --fixed-fps 60 -- --data "$PRIVATE/data" --meter-guard-smoke --left 2 --right 0 --spacing 90
```

原包卢卡尔 1100 实际输入与真实古利查力度接触，须看见点数扣完、锁定期间原 AIR/控制状态一致、解除后从实际按键重新进入 200 攻击动作。
