# Q339：原包正状态 Helper 出生与独立碰撞边界

真实特瑞弱、强普通能量波（1000/1010）从原 CMD 输入进入，正状态的 Helper 控制器创建独立 1020 号演员，保留原生编号、创建帧/源状态/控制器位置、世界朝向、初始速度、共享随机流及独立寄存器。IsHelper(ID) 按演员实际脚本 ID 求值，源赋值初始化速度为 2.5/5。

弱、强分别在第 34/38 个输入 tick 到达真实 HitDef（187/266 行）对手判定框接触；明确停在未连通的 Helper 结算边界，整帧回滚、根没有假 HitDef、未付伤害。较远位置打空的两条路径分别经过 71/77 帧，独立 HitDef 被实际初始化后角色动作结束，Helper 按原源 DestroySelf，双方回到站姿。尚未实现 Helper 命中/防御结算、独立目标及后续受击。

用私有五角色银行执行：

`dotnet run --project tools/Q339/Check -- <banks> --warm --strict --spacing 35`

强波：`--warm --strict --strong --spacing 50`；弱打空：`--warm --strict --spacing 100 --whiff`；强打空：`--warm --strict --strong --spacing 115 --whiff`。

独立 Godot 测试：`--helper-wave-smoke --left 4 --right 0`（仅真实接触边界）；另加 `--helper-wave-whiff` 完整打空。不是正式可玩的完整招式或原生引擎逐帧比对。
