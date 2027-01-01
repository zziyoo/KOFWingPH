# Q344：正状态特效有限绑定与特瑞特殊技实战覆盖

原生 char.go Explod.update 先检查暂停，在未暂停时把特效绑定到角色实际位置，随后推进时间及正 bindtime。扩展正状态自属 P1 世界特效的有限绑定 2～3600 帧；保留初始预算、每次活跃帧消耗一次、暂停冻结、最后一帧跟随宿主最终位置，解绑后留在原地。旧无限绑定、单帧绑定和屏幕特效快照不变；其他有限 P2/Helper/屏幕绑定继续拒绝。不改变招式伤害及判定框。

真实原包特瑞与古利查力度：五种轻重特殊技分别经原始物理输入测试，无直接设状态。8 条命中、10 条地防、10 条空挥完整恢复，2710 帧逐帧回滚，33 次命中/防御支付（空挥零伤害）。轻重灌篮的防御及空挥均执行完整 9 帧源特效绑定并在解绑后保持位置；命中第二段仍在 tick 58/63 到达借用状态 5610 的确定边界：115 伤害只是候选，未提交。另对京、卢卡尔、克隆零的轻 Burn Knuckle 命中分别 172、163、148 帧完整恢复，特瑞镜像则停在 5100 的 GetHitVar fall.recover。总计 31 条完整路径、3193 帧。Q343 的 468 帧轻重波回归通过；合成 3 帧绑定在 2 帧 Pause 下冻结并精确恢复，拒绝超长、P2、伪造余量。未声称新的原生二进制实测或完整可玩。

```
dotnet run --project tools/Q344/Check -- <private-five-banks> burn hit 35 --strict
# route: burn/burns, crack/cracks, rise/rises, dunk/dunks, charge/charges
# guard 35 或 whiff 220；可选第 5 个参数为对手银行编号 0..4
dotnet run --project tools/Q344/Check -- <private-five-banks> dunk hit 35 --strict --expect-borrowed
PYTHONPATH=tools/MugenImporter python tools/Q344/make_fixture.py <fixture> <pinned-engine>
dotnet run --project tools/Q344/Binding -- <fixture>
# overflow、peer 变体配合 --refuse
```

后续计划：通用借用受击状态、GetHitVar 及原包多类型框。攻击、受击、推挤、投技、独立格挡/GP、飞行道具抵消框应分别保留几何、时间窗和属性；候选同帧并存、结算按原生优先级确定，不因重叠重复支付。既有 Clsn2 对消与 hitflag P 消波保留；拓展可独立编辑的抵消框、反射后道具真实归属及回滚。禁止空防。原包及生成银行私有，main 不变。
