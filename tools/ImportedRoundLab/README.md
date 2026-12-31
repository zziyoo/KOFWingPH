# 独立通用导入实机测试入口（实验版）
不修改正式 Boot/main 场景，不替换正式客户端。Godot 4.7.2 .NET + .NET 8。该入口直接运行 SourceImportedRoundProgram.StepAirCombat；键盘事件进入原始 CMD 通用执行路径，真实源 AIR/SFF 动画通过单独私有素材目录显示。尚非完整对战：地面及已验证普通跳跃、空中攻击地面路径可推进，已验证普通空中受击、倒地弹地起身及部分地面/空中受身路径可推进；复杂背后接触、飞行道具、KO、复杂状态等遇到未支持条件时停止（R 重置）。没有音频、完整 HUD 或正式地图；画面使用源坐标、原始贴图和临时画布。部分原包存在未解析的其他 AIR/SFF 引用，测试到时按原生缺失贴图行为显示为空白并记录来源；其余角色不承诺全招式可用。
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
