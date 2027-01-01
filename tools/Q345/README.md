# Q345：倒地恢复的原生标志与起身调色板复位

GetHitVar(fall.recover) 为原生 GetHitVar 中的保存布尔值，不等同于 CanRecover（仍需累计倒地时间达到 recoverTime）；仅在已准入的受击状态编译及执行，缺少 FallFacts 保持拒绝。旧特瑞原包重编译 197 个正状态，仅 5100 的此前拒绝控制器变为有序可执行，其他状态、CMD、负状态、选招产品不变。

实际特瑞镜像弱 Burn Knuckle 原先在 5100 阻塞，修复后抵达 5120 的原包 PalFX。允许该起身状态第 0 帧、I 类自属根、真实 FallFacts、仅 time=1 的中性复位回执，不把它当作已经实现独立调色板表现；其他 5120 颜色变动和缺少受击依据拒绝。合成测试区分 true/false 与 elapsed 阈值、验证错误来源拒绝；实际镜像 Burn Knuckle、Rising Tackle、Power Charge 各轻重命中完整恢复，6 条 902 帧，共 15 次真实支付，每条恰好一次 5120 复位回执。Q343 的真实轻重波 468 帧回归通过。Python 正状态测试 35 项通过。未声称完整可玩或新增原生二进制实测。

```
dotnet run --project tools/Q344/Check -- <private-five-banks> burn hit 35 4 --strict --expect-reset
# route: burn, burns, rise, rises, charge, charges
PYTHONPATH=tools/MugenImporter python tools/Q345/make_fixture.py <fixture> <pinned-engine>
dotnet run --project tools/Q345/Check -- <fixture>
# unsupported-color 变体，追加 --unsupported-color 验证未授权的 PalFX 被拒绝
```

后续实际灌篮第二段借用 5610 的状态所有者和 AIR 所有者需独立，支持源控制器 ChangeAnim2 后再准入支付与后续 5613/5614/5615/5692 的回滚，不能直接把它映射为普通受击。多类型判定和独立消波框计划见 Q344；Clsn2 缺省回退、显式空独立消波框无互消、独立几何覆盖该关系，保留根 hitflag P 和反射归属的不同语义。无空防，主分支不变。
