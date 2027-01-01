# WingPH 独立通用导入实机测试入口（Q390 实验版）
本独立工程不修改正式 Boot/main 场景或替换正式客户端。Godot 4.7.2 .NET + .NET 8。直接运行最新通用源回合入口，保留真实 AIR/SFF 素材；不承诺所有人物及招式可用。遇到真实未接通控制器或碰撞事务即停止在上一合法帧并显示原因，R 重置。未提供空防、正式地图、音频及完整对局 UI。

**Q390 更新**：最新 Q389 共通回合已接入本独立工程，五角色快测矩阵 96/96（选定指令，双间距和镜像、中立对手，不代表全招式）。新增 `--capture-smoke`，配合 `--capture-heavy` 与 `--capture-guard`，通过真实 Godot 键盘事件复验古利查力度近身轻重 QCF 的实际捕获、磨血及完整回到站立。四条新增场景共 556 逻辑帧逐帧回滚（捕获双方各 207 帧、守备 70/72 帧，生命 905/990）；前置独立工程十场常规冒烟均通过。云端为无头键盘与场景验证，真实窗口、手感、全量招式及音画仍未验收。常规输入与画面入口不变；私有银行和贴图仍只在独立交付包内，绝不写入公共仓库。

**操作**：P1 WASD + JKL/UIO，P2 方向键 + 小键盘 123/456，R 重置，Ctrl 或 F1 判定框，F2 切 P1，F3 切 P2，F4 切换回合模式并重置。默认开计量的 METERED，支持已接通 GP、同优先级双向命中、投技和晕值/崩防。已验收投技可直接在默认模式使用；COMBAT 模式仅作无计量调试对照；切换不自动篡改当前回合。角色编号 0～4 均可现场切换，含较新的 Terry、古利查力度、京、克隆零银行。F2/F3/4 只在显式按键时重开回合。角色素材按原包身份 SHA 绑定、无替换贴图。判定框颜色青受击、红攻击、紫投技、蓝格挡、金 GP、绿反击、橙消波；飞行道具互消紫红。框为当前源 AIR 图层预览，不代表每一帧 HitDef 都已生效。

**Q370 追加验收**：默认计量模式真实投技 124 帧、捕获后真实打击和眩晕 331 帧；无计量调试旧投技及 GP / 同时命中回归通过，共 1039 帧逐帧回滚。

**Q369 云端验收**：真实 Godot 4.7.2 .NET 构建、无头场景 InputEventKey 输入，五角色选择/模式切换，双人移动/蹲姿，普通命中与格挡，卢卡尔飞行道具，古利查力度投技 95 伤害（124 帧逐帧回滚），作者 GP（强制格挡/保留动作）阈值触发崩防 80 帧（99/111 帧逐帧回滚），双方真命中触发眩晕 180 帧（210 帧回滚）。本机虚拟显示器无法启动，尚未验证真实可见窗口、键盘硬件和帧率。测试覆盖路线之外仍可能拒绝。

实验命令（诊断用作者叠加，不改私有源文件）：`--select-smoke`、`--throw-smoke --paired-lock`、`--throw-strike-smoke --paired-lock`、`--gp-smoke --paired-lock`、`--gp-smoke --gp-force --paired-lock`、`--trade-smoke --paired-lock`。
私有包解压后，从 Godot .NET 编辑器打开 tools/ImportedRoundLab/project.godot 并生成 C# 项目（先安装 .NET 8 SDK）。也可双击 start-windows.bat（如 Godot 未加入 PATH，把 Godot .NET exe 拖到 bat 上），脚本先编译再启动。Linux 同理使用 start-linux.sh。下列为旧阶段诊断入口的历史记录，不代表所有旧验收已经在本版本复跑。

运行：在 Godot .NET 编辑器导入该 project.godot 并运行；默认 data 在 private-data，或通过 `-- --data /absolute/path --left 3 --right 0` 指定数据。private-data/banks/<role> 放同一归档生成的五个 source-*.json，art/<role> 放同归档 prepare_visuals.py 生成的 manifest/atlas 文件。真实源包、贴图和编译产品均不得提交公开仓库。编号 0 古利查力度、1 草薙京、2 卢卡尔、3 克隆零、4 特瑞。本入口默认 3 对 0。
P1 WASD + J K L / U I O；P2 方向键 + 数字小键盘 1 2 3 / 4 5 6；F1 判定框；R 重置。键值对应源 CMD a,b,c,x,y,z，不假定 Wing 的 A/B/C/D。
测试：`Godot --headless --path tools/ImportedRoundLab -- --data ... --smoke`，注入真的 InputEventKey 并经过同一 _Input 路径，核查 50 帧移动、近身攻击、一次命中付费、对手恢复、回滚检查点；可见图形仍需有窗口的实机验证。不能将 headless 的绘图调用称作已实机画面验收。另可用 `--startup-smoke` 验证角色原始资源载入和 12 帧中立状态；原生缺失贴图按 anim.go UpdateSprite/isBlank 记为透明空白并报告，不能用其他图替代。

Q325 additional test switches: `--movement-smoke` (both players move, crouch, stand; 34 ticks), `--guard-smoke` optionally `--low` (Kriz A attacking the selected right-side receiver), `--basic-smoke --button a|b|c|x|y|z` (first basic hit and complete recovery). These run actual InputEventKey signals via the same scene input path. Tested all five roles in movement/crouch and basic contact, plus two real guard paths.

Q326：`--jump-smoke` 双方原地跳；`--jump-smoke --forward` 单方前跳；`--jump-attack` 空中 X 挥空；`--jump-hit --spacing 28 --button x` 下降攻击地面角色，验证命中、受击恢复和回滚。未支持的状态仍会原子拒绝。

Q327：`--air-receiver --left 0 --right 1 --spacing 28 --button x` 令 P2 原地跳、P1 在其下降时以地面普通拳脚命中。核查 5020→5030/5035→5040→52→0、单次伤害和完整恢复，每一帧从检查点重执行并逐字节比较。该阶段特瑞自定义受击转移、倒地尚未接入（见后续阶段）。

Q328：`--air-receiver --left 3 --right 4 --anonymous-smoke --spacing 28 --button x` 验证克隆零攻击特瑞并执行其原生状态53匿名落地特效（ID -1，只绑定一帧，不参与 NumExplod/RemoveExplod/ModifyExplod）。`--air-receiver --fall-smoke --left 2 --right 0 --spacing 28 --air-trigger -75` 令卢卡尔使用实际 B+Y 攻击跳跃中的古利查力度，进入 5020→5030/5035→5050→5100→5101→5110→5120→0；右角色改 1 可测试草薙京。逐帧重执行、单次扣血及原包躺地时长均受检。共通落地音效/地面冲击表现仅有回执，尚未显示；倒地追加伤害、自定义借用状态、其余角色倒地路径仍明确未验收。

Q329：`--air-receiver --left 1 --right 0 --ukemi-ground --spacing 28 --attack-frame 15`，改 `--ukemi-air` 测空中受身；右角色 1 加 `--push-smoke` 验证原生地面受身关闭推挤；`--ground-launch --fall-smoke --attack-frame 1` 验证地面击飞；卢卡尔左角色2、右0、`--deny-ukemi --air-trigger -75` 验证不可受身攻击。受身使用原包 X+A 指令。

Q330：不提供空中防御，空中按后仍可受到合法攻击；空中攻击地面仍可防御。
`--air-receiver --air-back-smoke --left 0 --right 1 --spacing 28 --button x` 验证空中按后正常受击；`--air-receiver --borrowed-smoke --left 4 --right 0 --spacing 28 --button x` 验证特瑞原包借用状态，右角色可选0～4。借用状态执行攻击者原始状态代码，受击者保持自身动画身份，SelfState 恢复原属状态。

Q331：`--cross-smoke --left 0 --right 1 --spacing 28` 真实键盘前跳越过对手，下一次中立输入扫描转身并用新方向更新 CMD；加 `--mirror` 测另一座次、`--cross-crouch` 测蹲姿；`--air-push-smoke --spacing 28` 测双空中身体推挤；`--cross-hit`（可加 `--mirror`）验证换边后普通攻击产生一次命中与完整受击恢复。逐帧回滚检查。

Q332：`--special-smoke --left 4 --right 0 --spacing 31` 从真实键盘输入特瑞1300的原包指令并要求三次合法命中、恢复和逐帧回滚；`--special-guard --spacing 20` 验证三次防御磨血且无连击标记。普通非投技 SA 接入通用实战入口，地面连段可击飞进入受击流程；不开放未经验证的 HA 和空中连打。

Q333：卢卡尔原生飞行道具生成、运动、命中/防御、等优先级对消已接入。`--projectile-smoke --left 2 --right 0 --spacing 130`（或 `--projectile-guard --spacing 90`、`--projectile-clash --left 2 --right 2 --spacing 90`）测试。
