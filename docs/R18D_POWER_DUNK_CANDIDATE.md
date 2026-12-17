# R18-D 特瑞能量灌篮候选

依赖 R18-C（默认＋MOW 能量冲撞，基线 `4ce50fd8ea3a0a61c2b1af3d64550efe1fbf6f77`）。本批只改云端候选；不包含 Windows 正式包、玩家设置、第三方游戏素材，未推送。

| 模式 | 输入 | 起跳 → 下砸动作 → 落地动作 | 起跳 tick | 下砸有效首 tick | 落地 tick | 动作结束 |
|---|---|---|---:|---:|---:|---:|
| 默认弱 | 623B | 1400 → 1401 → 1405 | 6 | 29 | 43 | 60 |
| 默认强 | 623D | 1410 → 1411 → 1415 | 9 | 34 | 52 | 71 |
| 模式 2 弱 | 623B | 1450 → 1451 → 1405 | 10 | 33 | 47 | 64 |
| 模式 2 强 | 623D | 1460 → 1461 → 1415 | 11 | 36 | 54 | 73 |

按原包 `Terry.cmd` 156/161、1048–1073 配置人类输入，14 tick 指令识别，与入口 5 帧预输入分开。B 与 D 是单键入口，BD 不回落成能量灌篮，保留原 MAX 高轨喷泉的限制。招式表从实际数据读取帧数。默认两强度起手无敌到离地前；模式 2 只有强版有这段无敌。独立的 HitDef 接触组保留前冲/挑起/下砸；默认入口地面/空中第一段有不同击飞纵向速度。下砸能打地面，不把地面目标错误改成空中 5610。

只有模式 2 弱版允许同帧新按 A+B。AIR E4 的 6–9 tick 捕捉，第 7–9 tick 执行 1455；HitStop 只锁存、不跳过冻结。刹车只位移并收招，不生成攻击框，出招表由该段实际配置显示起手 0／有效 0／收招 25 tick。原版 1455 AfterImage 尾影未移植，不改变现有镜头抗抖策略。

下砸命中空中目标才进入 5610 → 5613 → 5614 → 5615 → 5692 → 5693：受击停顿后以 6 横向/12 向下匀速落地；落地保护 5 tick；随后回弹水平 2，源上抛 5，同 tick 重力 0.5，反弹可被追击，正常倒地 18 tick 后用原角色起身。兼容当前引擎不可将脚底位置推进场地以下：接触地面时钳位，下一权威 tick切换状态。特瑞采用自己的 5070、5613、5614 受击 AIR；其他角色没有这些专用绑定时默认自己的受击图像。招末原 1402 特效跟随腿部 9 有效帧后脱离，声音采用同源 SND。源里的环境晃动未引入；原发动者/受击者原字节级动画及共用撞击火花没有宣称完全等同。测试是 NewKOF/Linux，尚未执行固定原版 IKEMEN 或 Windows/Vulkan。发布不是本次操作。

来源：同 SHA 原包的 `Terry-S.cns` 2187–3505、`common_kof.cns` 2837–3154 与 3606–3750；资源未复制进补丁，生成脚本会校验原包 SHA256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698` 与现有两模式图集的来源记录。

在上一批累计补丁和 R18-B 原始生成角色资源齐备后执行：

```
git apply --check newkof-r18d-power-dunk.patch
git apply newkof-r18d-power-dunk.patch
python tools/R18D/build_dunk.py --write --report build/r18d-dunk-source.json
python -m unittest discover -s tools/R18D -p "test_*.py"
dotnet test tests/BattleCore.Tests --filter FullyQualifiedName~R18DPowerDunkTests
python tools/R18D/dunk_client_smoke.py --godot <Godot executable> --out <new folder>
```
