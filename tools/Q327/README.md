# Q327 原生非倒地空中受击
五个私有原包均重编，增加原生 common1 5020、5030、5035、5040；原生 AIR 受击选择、air.type/animtype/velocity/hittime、落地阈值 25 的来源读取，直接执行原角色的 AIR 和状态控制器，单次伤害、加气、碰撞、受击及恢复均沿用实际回合宿主。仅允许未倒地、无空防、同轴方向不变的普通拳脚接触；特瑞借用受击状态、倒地、空防和重叠推挤仍拒绝。
修复卢卡尔 Helper -1 的 AIR 读取：局部已知动作与全 AIR 清单完整性分离，越界元素按 native Char.animElemTime 的 undefined 传入（而非伪造时间）。
`Godot --headless --path tools/ImportedRoundLab -- --data <private-data> --left 0 --right 1 --air-receiver --spacing 28 --button x`，以下四个 X 组合及卢卡尔 Y 额外一条均直接由实际键盘事件输入、逐帧检查点恢复并重执行验证：0→1、1→2、2→3、3→0。另以 2→3、spacing22、Y 验证 78 帧，合计384帧。特瑞对古利查力度三个拳脚命中后均原子拒绝于 -3 TargetState (ID10 目标 5020→290)，而克隆零攻击特瑞在 5040 后拒绝于特瑞自定义状态53 的匿名 Explod。卢卡尔空中 X 挥空恢复通过，下降 X/Y/A/B 暂未产生接触，不能视为对地命中通过。尚未进行实时窗口及新的 native trace 对齐测试。
