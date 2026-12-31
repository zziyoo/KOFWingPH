# Q311：Member Helper 正状态与真实单队读值
正状态新增明确的 NumEnemy、TeamSide/TeamMode、Lose、DrawGame 等活体读取。NumEnemy 不由常量默认填充；在明确单队、双方敌根权威的候选边界下接入真实敌根列表，未知列表拒绝。父对象的队伍、胜负读取保持与 Root、Helper 不同的重定向身份。旧式 TeamMode 的枚举比较单独规范化为有限原生模式字面值；DrawGame 在 roundState<3 必为 false，结束阶段需要显式原生结果。传入和宿主冲突的队伍、敌根数量或平局事实不得覆盖。
源触发组按原顺序短路，第二敌人只在 NumEnemy=2 时读取。由于实际 Member 的变量初始化、父写回、原始位置/转向、两次同脚本 ID 的 Explod 以及源动画可由已有有序正状态执行器表示，不创建该人物的特殊跳过路径。后续 9901/9902 也由源动作银行编译；此轮无碰撞，不声称受击分支已取得实战证明。
## 验证
`python tools/Q311/fixtures.py "$PRIVATE/q311" "$PINNED_ENGINE"`
`dotnet run --project tools/Q311/Check -- "$PRIVATE/q311/products"`
合成源验证两队真实父读取、未知敌根/父队伍/胜负/结束阶段平局拒绝、显式结束阶段平局、单队第二敌人短路、父写回、移动、矛盾输入和原子回放。
原包诊断入口：`dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/terry-products" actualhelpers 120 0 member`。每帧验证 Member 真实父根身份、源配置寄存器、双方生命事实、实际出生相对 X/位置 Y/转向、父浮点寄存器写回、左右两份独立的真实动画效果及回滚。此操作仅运行受控候选执行器，不代表五个角色已能完整正式对战，也不进行音频、视觉渲染或接触结算。
五原包正状态总数由 575 增至 579：特瑞 9900/9901/9902、克隆零 30000，未移除原状态；19/25 份 source 元数据字节一致，五份 CMD 银行均不变。旧 Q301–Q310 十组专项通过，Python 54 项通过。历史 C# 46 项：21 通过，25 因既有缺 atlas-000.png 失败。古利查力度的负状态 PlaySnd 及 CNS AnimType HEARD、克隆零重脚的 p2stateno 仍需独立接通；不把这些阻塞误记成成功。
最终特瑞、卢卡尔均为七种输入 × 120 帧 = 840 个受控双根帧，逐帧序列化回放一致。特瑞每条路径保持 14 个真实原包 Helper、20 个 Explod、6 个独立命令 Helper，各命令时钟 119；左右 Member 各两个原包动画效果均逐帧检查。另三包 24 帧探索：古利查力度 69 帧（上述阻塞仍在）、京 168 帧、克隆零 144 帧（重脚拒绝），与已知边界一致。
