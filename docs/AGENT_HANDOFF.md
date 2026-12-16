> 2026-12-16 R16：完整流程闭环与名册扩展。修复 3v3 暂停/结算重新选人及选图取消误入 CharacterSelect，统一退出清理与重赛菜单边沿；选人支持双席独立分页，1/3/41 人名册、镜像及合法重复组队；VS 使用首发并显示完整顺序，补中文结算/组队说明。C# 3566/3566，Python 162/162，R14 AI 60+29 场景稳定字段完全一致；最终导出包流程 19/19、导航 2/2、KO 4/4、R15 回归 16/16，键位自检 failures=0，用户设置不变。正式包 build/windows 联合指纹 6ed5ae1e…，活动回退 windows-rollback 为 R15；旧 R14 因删除被策略阻止保留为历史归档。首批性能原门禁有失败样本，R15 对照亦复现；R16 热复测进战 83.3/83.8 ms、积压/卡顿 0。同进程跨模式 1/1；持续资源观察 603.5 秒/12 循环通过，积压/卡顿/错误 0，私有内存中位数 1557.0→1555.8 MiB；不宣称多小时测试已通过。详见 [R16_ACCEPTANCE.md](R16_ACCEPTANCE.md)。

> 2026-12-16 R15：**练习模式与通用出招表**。新增假人 AI（R14 通用 AI 经普通输入驱动）、站/蹲/首次受击后/智能防御、能量回复、重置直接续练；新增逻辑帧录制/单次/循环回放/清除（相对/世界方向，F7/F8/F9）；重写动态出招表（普通技/特殊技/必杀技/超必杀技/投技/派生/爆气状态，P1/P2 独立分类翻页，基础操作不列、拳脚与 AB/CD 保留，帧数显示为起手/有效/收招，通用 MAX 术语改为爆气/爆气状态、招式名保留 MAX）；训练面板显示实际命中/防御帧优势、伤害修正与结果。C# 3566/3566、Python 141/141；导出包练习验收 16/16、AI 审计与 R14 一致、进战热测 86.2 ms；正式包 `build/windows` 联合指纹 `5c3504d9…`，回退 `build/windows-rollback`。详见 [R15_ACCEPTANCE.md](R15_ACCEPTANCE.md)。

# AGENT_HANDOFF.md — Agent 交接说明

## R14 交接（2026-12-16）
## R15 交接（2026-12-16）

- 练习模式、假人录制回放、动态出招表、训练统计/实际帧优势、菜单体验已完成；导出包验收脚本 `tools/Stage31Validation/r15_practice_check.py` 16/16。正式包 `build/windows` 联合指纹 `5c3504d9…`，回退 `build/windows-rollback`（R14 包）。
- 口径：出招表不列基础操作；拳脚与 AB/CD 组合键保留并显示帧数；中文通用 MAX 改为“爆气/爆气状态”，招式名（MAX 能量喷泉等）保留 MAX；帧数显示为“起手/有效/收招”。
- 测试门禁：C# `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Debug`（3566）；Python `NEWKOF_TERRY_AUDIT=<repo> PYTHONPATH=tools/MugenImporter py -3.11 -m unittest discover -s tools/MugenImporter/tests -p "test_*.py"`（141）；包验收 `py -3.11 tools/Stage31Validation/r15_practice_check.py --package-dir build/windows --output <新目录>`；性能 `performance_first_entry.py`。
- 已知遗留：首进战冷启动有磁盘/安全扫描波动（热测 86.2 ms）；录制上限 3600 逻辑帧；出招表条件详情最多两行。



- 通用战斗 AI 已完成并推送：`AiMoveCatalog` + `AiController` 重写、`AiPolicyState` v2、难度新增资源纪律/连招能力、`schemaVersion: 2` 可选 `ai` 提示和 `FighterAuthoringView.AiHints`。
- 验收：审计 60 场匹配 + 29 场满气/合成场景（`docs/r14/ai-audit-*.json`）；C# 3550/3550、Python 141/141；R13 进战性能复验无回退；正式包 `build/windows`，回退 `build/windows-rollback`。详见 `docs/R14_ACCEPTANCE.md`。
- 本工程不再排期 EX 技/EX 机制或独立角色编辑器 UI；外部编辑器只通过已有 `schemaVersion: 2` 和只读视图对接。下一阶段为练习模式、动态出招表及游戏体验完善。
- 测试/交接门禁：`dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Debug`、`NEWKOF_TERRY_AUDIT=<repo> PYTHONPATH=tools/MugenImporter py -3.11 -m unittest discover -s tools/MugenImporter/tests -p "test_*.py"`、`dotnet run --project tools/AiAudit -c Release -- --root . --out build/ai-audit.json --suite core`。

> 2026-12-12 MVP-E5-r10：**实机反馈修订**。`RecognitionState` 在 ←+→ 同时按住（SOCD 中立）时，仅为指令匹配追加当帧 Forward 视图，真实方向历史/移动/防御不变，246 不再强制松开 ←。`BattleSimulation` 对定点 timeline 投射物（速度 0）在角色与墙空间不足时按整组最大 `offsetForward` 等比压缩，离墙比例恒 1；模式 2 `TerryPowerWave1070` timeline 判定后缘 -76，贴墙/近身波不再越过对手消失。`StageCatalog` 可走边界改为摄像机画面边缘，去掉 `[Bound]` screenLeft/Right 内缩。Buster Wolf：3200 移除 tick38→3205 视觉切换与 tick34 burst/命中爆炸语音，3205/3255 在 tick0/2 播 s10,50/s12,10；挥空只有 s9,0/s10,49。正式配置 `damageRules.varianceMaximum=0` 固定伤害。对战 BGM 统一循环 `data/audio/bgm/battle-dawn.mp3`，选人 `select.mp3` loop=False。回归 C# 1918/1918、Python 141/141、键位自检 14/14、13C 323+69；生成器连续两次 0 changes；Stage14–26 共 542 对/65,069 帧/528,586 行全部 Matched（零关闭重试，`local-mugen/r10-final.log`）。交付：包 `build/windows-mvp-e`（EXE `3536F30B…`、PCK 154,147,132 B `7938EAE4…`、DLL 662,528 B `FA5A5117…`，总 344,933,117 B；headless exit=0），上一版 `build/windows-mvp-e-e5-r9`；bundle `build/NewKOF-mvp-e-e5-r10.bundle`（252,978,582 B `7FB58A55…`，complete history，verify okay，含提交 `2e2ef25`）。已推送 `2f2d649..c77fdff` 到 origin/main（r10 bundle HEAD `2e2ef25`）。未开启 MVP-F/阶段34。

> 2026-12-12 MVP-E5-r9：**战斗细节修复与超必杀补全**。（1）音效根因：`HandleEvent` 的 `MoveStarted` 对 Heavy/Blowback/Rising/PowerWave 子串统一播放 `terry-attack.wav`，该文件是 `Terry.snd(9,0)` 超必杀闪光；删除启发式，新增 `SpriteBinding.moveSounds`（tick/sound/original）与 `EffectVisualLayer` tick 播放；`extract_terry_voice_r9.py` 提取原版采样；CD/JCD snd(10,11)，MAX snd(10,13)+snd(8,1)。（2）5C 追地：正式配置全部 attacks/projectile spans `rejectsLyingTargets=true`，公共 `HitDetection.CanHitTarget` 过滤；Knockdown/Wakeup 拒绝，空中/下落保留；单测无 Hit/Block/扣血/连击/hitstop。（3）HUD：P2 PowerBar 镜像分段右向左填充，1943 实测 P1 100/94.3/0%、P2 0/94.3/100%；MaxBar `Visible=frames>0`，未激活无黑槽。（4）超必杀：新增普通 High Angle 3100/3110、普通 Buster Wolf 3200/3205；指令 Power 246+A/C、HighAngle 236236+B/D、Buster 236236+A/C，MAX 246+AC/236236+BD/236236+AC；`MoveDefinition.maxModeCommandIds` 让 MAX 内单键自动选 MAX 变体，非 MAX 不参与；全部超必杀入口 `exactButtons`，满气时普通单键与 AC/BD 互不遮蔽。普通 1000；MAX 非 MAX 3000、MAX 中 1000 并清 MAX。取消合同保持 r8。（5）生成器幂等（连续两次 0 changes）。回归 C# 1909/1909、Python 141/141、键位自检 14/14；真实 Vulkan 8 场景 + HUD + 包内 high-b exit=0。Stage13C 323+69 帧与 Stage14–26 全 542 对/65,069 帧/528,586 行 Matched（Stage24–26 用 `--strip-command-audit-dirs` 兼容 E4a 前的归档格式，归档未改）；headless `_ExitTree` finalizer drain 缓解关闭竞态，Stage15 重试 2 次后 Matched。交付：包 `build/windows-mvp-e`（EXE `3536F30B…`、PCK 152,183,532 B `AB945BE9…`、BattleCore DLL `743335AD…`，总计 342,967,369 B；包内 `high-b` 真实 Vulkan exit=0），上一版 `build/windows-mvp-e-e5-r8`；bundle `build/NewKOF-mvp-e-e5-r9.bundle`（`1D322908…`，249,008,939 B，complete history，verify okay，含提交 `3e587ab`）。推送因 GitHub `Recv failure: Connection was reset` 暂未完成。未开启 MVP-F/阶段34。

> 2026-12-12 MVP-E5-r8：**超必杀取消合同与稳定性收口**。最终规则：普通拳脚/特殊技可取消超必杀，普通必杀（能量波 1000/1050、Rising Tackle 1200/1210）与超必杀来源禁止；`apply_e5_player_controls.py` 会删除旧非法关系并幂等重建允许规则（四份配置连续两次哈希不变），别名首次生成即带完整容错/缓冲。`BufferedResult.InputAge` 在 HitStop 冻结，取消 `maximumInputAge` 使用该年龄；识别候选不再中途修改按键集合，消费在仲裁后统一提交。新增权威 `BattleState.RoundOutro`（StateVersion 24），KO 演出年龄由帧号推导、快照跨模拟器实例同帧结束；KO 后残留飞行道具只表现不结算伤害；投技 KO 保留 ThrowLock 至收尾完成。ABC 快捷键取 4 帧组合等待（真实 Vulkan 按键后下一帧发动），普通拳脚保留 2 帧让路窗口。回归 C# 1883/1883、Python 141/141、键位自检 14/14、P6 专项 70/70；真实 Vulkan 5A→3000 取消、能量波→超必杀不取消、PvP KO 终局均通过。Stage14 冻结回放 8 对/640 帧/2,560 行 Matched；Stage15 headless 完整日志后遭遇 Godot Mono 关闭竞态 `0xC0000005`（重试两次），Stage16–26 未完成，未记为战斗不一致。交付：提交 `d9f3225`（合同/权威状态）与 `d72b979`（投技收尾）；包 `build/windows-mvp-e`（EXE `3536F30B…`、PCK 152,014,740 B `9BC0B6B9…`、`NewKOF.BattleCore.dll` `B0188E9B…`，总 342,787,405 B，冒烟 exit=0），上一版 `windows-mvp-e-e5-r7`；bundle `build/NewKOF-mvp-e-e5-r8.bundle`（`18A90633…`，complete history，verify okay）。磁盘清理释放约 3.7 GB。未开启 MVP-F/阶段34。

> 2026-12-11 MVP-E5-r7：**KO、能量槽与防御姿态修正**。KO 后死者不再起身：终局演出期间 `ForceKnockoutFall` 每帧重置倒地计时并把 `Wakeup/Landing` 转回 `Knockdown`，长收招/残留实体也不会让死者提前起身（真实 PvP hp=20：同一回合内始终 `state=Knockdown clip=launch_Lying`；单测 `KnockoutOutro_DeadFighterDoesNotGetUpBeforeRoundEnds`）。移除结算帧延迟出现的红色 `Knockout` 火花（音效/播报保留）。`GameHud._Process` 补 `_p1Power/_p2Power.QueueRedraw()`，修复 PvP 气条不变与练习模式设置能量后需重进菜单才显示；PvP 命中后 `[PowerAudit] 0→93` 且截图可见填充。新增 `AnimationResolver.ResolveGuardStance`：拉后且走位被非普通拳脚招式/前向范围飞行道具冻结时播 `guard`，普通拳脚与仍能实际后退时保持 walk/walk_back；真实 Vulkan logic 54 行走、logic 68 Power Wave 威胁下防御。回归 C# 1870/1870、Python 141/141；证据 `docs/mvp-e/e5/r7/`。交付：提交 `edb5235` 已推送 `9d8ec44..edb5235 main -> main`；包 `build/windows-mvp-e`（EXE `3536F30B…`、PCK 152,021,588 B `B66A4C04…`、`NewKOF.BattleCore.dll` `6D161A8F…`，总 342,788,317 B，包内冒烟 exit=0 进入训练战斗），上一版备份 `build/windows-mvp-e-e5-r6`；bundle `build/NewKOF-mvp-e-e5-r7.bundle`（`F5B481C2…`，complete history，verify okay）。下一阶段仍为 E6（需确认），未开启 MVP-F/阶段34。

> 2026-12-11 MVP-E5-r6：**流程与表现修正**。输入测试面板加高，键位列表完整入框；`BattleSimulation` 新增可选 `playRoundEndOutro`（MatchSession/TeamMatchSession 由玩家对局启用，历史默认 false）：KO 后回合保持进行中、锁输入并禁用新命中/投技/相杀，当前动作/击飞/倒地/实体播完才结算并进入胜利播报（时长不变）；体力归零的地面角色强制 Knockdown（空中击飞落地后倒地）。普通 Power Geyser 3000/3010 增加 `sdm_flash_a/b` 起手闪光，SDM 闪光改 additive。集气按原版 getpower/givepower 生效（PvP 审计 +93/+15），无随时间/空挥自动集气。回归 C# 1867/1867、Python 141/141；证据 `docs/mvp-e/e5/r6/`。交付：提交 `53732aa` 已推送 `99db26f..53732aa main -> main`；包 `build/windows-mvp-e`（EXE `3536F30B…`、PCK 152,021,588 B `466A46…`、`NewKOF.BattleCore.dll` `80471E…`，包内冒烟 exit=0），上一版备份 `build/windows-mvp-e-e5-r5`；bundle `build/NewKOF-mvp-e-e5-r6.bundle`（`3951F1…`，complete history，verify okay）。下一阶段仍为 E6（需确认），未开启 MVP-F/阶段34。

> 2026-12-11 MVP-E5-r5：**手动 ABC 滚动组合**。真实键盘无法同时保持三键时，第三键边沿不满足 `Held` 三键快照；`CommandDefinition` 新增 `rollingChordFrames`（窗口内按下边沿合并覆盖所需按键即可，不要求同时按住），`MaxActivate` 用 4 帧，A/B/C 与 AB 等待 4 帧让路；`KeyboardInputMap` 的 `Keycode` 为空时回退 `PhysicalKeycode`。真实 Vulkan `abc-rolling`（A→B→松开 A→C）发动 750，同帧三键与 A+B→+C 仍发动，AB 仍闪避；回归 C# 1864/1864、Python 141/141；证据 `docs/mvp-e/e5/r5/traces/`。若键盘硬件完全不发送第三键，请用 A+B→C、A→B→C 快速点按或 ABC 快捷键（默认 P1 O / P2 小键盘 3）。交付：提交 `d8a28ad` 已推送 `72cf99c..d8a28ad main -> main`；包 `build/windows-mvp-e`（EXE `3536F30B…`、PCK 152,019,556 B `EAD70A…`、`NewKOF.BattleCore.dll` `78D757…`，包内冒烟 exit=0 并进入训练战斗），上一版备份 `build/windows-mvp-e-e5-r4`；bundle `build/NewKOF-mvp-e-e5-r5.bundle`（`4082004E…`，complete history，verify okay）。下一阶段仍为 E6（需确认），未开启 MVP-F/阶段34。

> 2026-12-11 MVP-E5-r4：**第三轮实机反馈修正**。（1）站 B 无动作：旧地面命令按 MUGEN 顺序把 `5B` 绑重拳、`5C/2C` 都绑轻脚，按 B 时 `2C` 先匹配并删除边沿、站立又拒绝蹲姿招式。正式配置统一 `5A=LP、5B=LK、5C=HP、5D=HK`，蹲姿变体并入 5A–5D 并删除 2C/2D；真实 Vulkan I→`TerryStandLightKick230`，站/蹲/空矩阵正确。（2）ABC：`FindChordEdge` 增加当前按住集合检查，按住更长组合时子集组合（AB）不得由旧边沿成立；物理三键、A+B→+C、O 快捷键均出 750，0 气不再出 AB。（3）246 恢复必须输入下方向（Down→Back→Forward），保留 Neutral/过渡容错，`simple-c` 实测 3050。（4）推挤步态只看前后输入：推进方 walk、被推方 idle、双方前进则双方 walk；删除被动位移/贴墙推断。（5）删除贴墙抖动，新增 `originalPush.wallKnockbackTransfer`（历史缺省 false）：板边普通拳脚把被墙钳制掉的击退位移转给攻击方，实测 P1 从 x≈130 后退到 x≈66。回归 C# 1860/1860、Python 141/141；证据 `docs/mvp-e/e5/r4/traces/`。交付：提交 `8679a7d` 已推送 `9c3415c..8679a7d main -> main`；包 `build/windows-mvp-e`（EXE `3536F30B…`、PCK 152,019,492 B `FC1EB904…`、`NewKOF.BattleCore.dll` `177F3804…`，包内冒烟 exit=0 并进入训练战斗），上一版备份 `build/windows-mvp-e-e5-r3-supercancel`；bundle `build/NewKOF-mvp-e-e5-r4.bundle`（`8A446911…`，complete history，verify okay）。下一阶段仍为 E6（需确认），未开启 MVP-F/阶段34。

> 2026-12-11 MVP-E5-r3：**第二轮实机反馈修正**。（1）AB 快捷键/手动 AB 失效：保留占位先消费边沿、窗口结束时已松开；`PressRecord` 新增 `Held`（边沿时按住集合），窗口命令可复用已消费边沿并按命令去重；真实 Vulkan 按 L 后 logic=111 发动 DodgeForward700N。（2）手动 ABC：地面 A/B/C 与 AB 等待 2 帧，组合用 `Held` 判断；同帧三键、A+B→+C、A→B→C 每帧一键均出 750；空中单键保持 0 帧，避免 HPThrow 抢边沿。（3）246 系列正式配置只要求后→前（Down 可选），容差 8 帧、窗口 48 帧；246+C 实测 3050。（4）推挤视觉：无输入被动位移播放 walk/walk_back，贴墙被挤保持 walk_back。（5）板边受击：纯表现贴墙抖动 ±2px，不改变权威坐标/击退规则。回归 C# 1850/1850、Python 141/141、键位自检 14/14；证据 `docs/mvp-e/e5/r3/`。另新增超必杀取消：地面拳脚/特殊技/普通必杀命中或防御确认后可取消成 3000/3010/3050/3150/3250（含 MAX 内 3050Weak/Strong）；取消目标共用 `CanStartTarget` 能量/MAX 门禁，别名按招式表匹配，Hitstop 中输入用 `bufferPolicy.preserveDuringHitPause` 保留。交付：提交 `c6d3554` 已推送；包 `build/windows-mvp-e`（PCK `13B84006…`，含超必杀取消），上一版备份 `build/windows-mvp-e-e5-r3`；bundle `build/NewKOF-mvp-e-e5-r3.bundle`（`701D81A0…`，verify okay）；包内可进战并恢复能量，自动输入驱动未在包内完成，输入验收以开发树 Vulkan 为准。历史 Stage32/33 配置不变；下一阶段仍为 E6（需确认），未开启 MVP-F/阶段34。

> 2026-12-11 MVP-E5-r2：**玩家实机反馈 6 项修正完成**。（1）空中 JB 播 JC 动作根因为 binding.moves 610/630 图集交叉，生成器 `fix_air_moves` 已按按键语义显式校正（AirB→air_light_kick、AirC→air_heavy_punch）；（2）跳跃不推挤对手根因为 clearance 单方面钳位，已改为等权推挤分离（真实 Vulkan P2 x 35.20→75.50，仍不越身）；（3）246+C 失败根因为 DownBack 过渡方向，新增按命令 `transitionGapFrames/transitionGapEntries`，A/C 双键真实 Vulkan 均出 3050；（4）ABC 快捷键退化成 AB 闪避/单键，新增 `exactButtons`、`matchHeldChord`、`chordWindowFrames` 与组合独占过滤，O、同帧三键、A+B 后 +C 三种输入均实测 750（3000→2000 / MAX 0→1200），条件不足时不再回退；（5）菜单确认纳入 KpEnter（默认 Enter/KpEnter，旧配置迁移），键位自检 14/14；（6）键位界面恢复默认/返回改为左右对称（x=24/834）。回归 C# 1836/1836、Python 141/141；证据 `docs/mvp-e/e5/r2/` 与 `evidence.json` 的 `feedback_r2`。新增命令字段默认关闭，历史 Stage32/33 合同不变。交付：提交 `4173df7`（代码）与 `528a657`（交付记录）已推送 `6478be7..528a657`；包 `build/windows-mvp-e`（PCK `6839AD09…`），上一版备份 `build/windows-mvp-e-e5-r1`；bundle `build/NewKOF-mvp-e-e5-r2.bundle`（`8FF0C329…`，verify okay）。下一阶段仍为 E6（需用户确认），未开启 MVP-F/阶段34。

> 2026-12-10 MVP-E5：**实机操作修复、简化超必杀、MAX 反馈与表现收口**。P0-1：A=LP/B=LK/C=HP/D=HK 全链路统一，训练/出招表显示修正；空中映射改为 AirB=630（轻脚）、AirC=610（重拳），生成脚本 `import_air_moves.py` 同步。P0-2：`originalPush.airCrossoverClearance=64`（仅正式配置）阻止低空小影跳越身，扫掠判定防高速穿透；真实 Vulkan 小影跳 x 被夹住。P0-3：按命令 Neutral 间隔容错（正式超必杀 12 帧/2 段，历史 0），真实输入含 Neutral 仍发动 3150。P0-4：`FightAction.MaxActivate`（ABC，默认 P1 H / P2 Kp3 / 手柄摇杆按下），schema 6 迁移，快捷键与物理 ABC 均实测 MAX 1000→1200。P0-5：指令别名复用招式，246+A/C→3050、236236+B/D→3150；MAX Buster Wolf 保留 AC 以避免遮蔽 Power Geyser。P1-6：HUD MAX 秒数/剩余条/MAX! 闪光/音效/训练 POWER-MAX-COST-GAIN。P1-7：效果精灵高调色板区按 act03 只重解码黑剪影（Geyser 白/橙），数据驱动 Explod + max-burst/super-flash/explosion 音效。P1-8：3250 `movecontact` → 3255 follow-up，挥空不爆炸。P1-9：动态伤害基数/倍率合同不变。验收：C# 1824/1824、Python 141/141（0 跳过）；Stage31 6/8（2 个外部目录缺失）、Stage32 13 跳过；13C/542 冻结回放等外部归档缺失项未执行，已如实记录。证据 `docs/mvp-e/e5/evidence.json`、`traces/`、`screenshots/`；报告 `docs/MVP_E_REPORT.md`。交付：提交 `177c226` 已推送 `origin/main`（`fca21f9..177c226`），`checkpoint/mvp-e-e0` 已推送；包 `build/windows-mvp-e`（exe `3536F30B…` / pck `E0DF7FD3…`），bundle `build/NewKOF-mvp-e-e5.bundle`（`BF335366…`）。

> 2026-12-10 MVP-E E4 完成：**3050/3150/3250 MAX 超必杀全部落地；3300/3350 记录为 var(10) 风格边界**。E4d：原版 3300/3350 要求 `var(10)=1`（隐藏风格选择器），本项目按 `MVP_E_DEPENDENCIES.md` 固定 `var(10)=0`，因此不新增非原版指令；本风格 MAX 超必杀 3050（三发弹幕）/3150（上升 + 五发 Geyser）/3250（冲撞 + 3255 爆炸）已全部实现并有真实 Vulkan 证据。E4 累计：C# 1813/1813；E4 专项 12/12；证据 `docs/mvp-e/e4/evidence.json` 与 `screenshots/e4-3050|e4-3150|e4-3250`；日志 `build/mvp-e/e4-{max-super,high-angle,buster-wolf}`。已知：3255 为固定 tick 追打（挥空也播放爆炸姿态）；Geyser 精灵黑色剪影（E3 起既有）；Explod/音效/震动/contact divisor/MAX 伤害缩放归 E5。下一步 E5；网络恢复后推送 `015a594` 及更早提交、`4772d2a`/`6b1e8f3`/`67f6a9c` 与 checkpoint 分支。

> 2026-12-10 MVP-E E4c：**3250 MAX Buster Wolf 完成，仅剩抓取型 3300/3350（E4d）**。单招编码 3250→3255：startup 35 / active 67 / recovery 1 = 103 tick；冲撞 tick 35..46（伤害 42、停顿 32/34、击飞 4.5/6.5），tick 36 单步 15 后停止；追击爆炸 tick 44（伤害 34、停顿 11/32）；视觉 `moveTimelines` 3250(0)→3205(38)。能量 3000/1000、清 MAX、SuperPause 28/28、免疫 0..36。数据补丁 `tools/MvpEValidation/apply_e4c_buster_wolf.py`；驱动 `--ui-max-buster`（QCFx2 + 轻拳重拳）。验收：C# 1813/1813（新增 3 项）；真实 Vulkan logic 115 发动、power 3000→0、SuperPause 28/28；150 冲撞 1000→685（攻方停顿 32）；191 爆炸 685→447；255 倒地、275 起身、300 站立，合计 553 伤害；视觉 state3250 70 行 → state3205 76 行。证据 `docs/mvp-e/e4/evidence.json`、`docs/mvp-e/screenshots/e4-3250/`、`build/mvp-e/e4-buster-wolf/run.log`。已知：3255 为固定 tick 追打（挥空也会播放爆炸姿态），条件状态分支留待后续；3300/3350（E4d）、E5 Explod/音效/震动/Geyser 调色板未做；网络恢复后推送 `015a594` 及更早提交与 checkpoint 分支。

> 2026-12-10 MVP-E E4b：**3150 MAX High Angle Geyser 完成，3250 与抓取型尚未开始**。原版 3150→3151→3152 以**单招**编码：startup 35 / active 112 / recovery 1 = 148 tick，`airMotion` takeoff 51 / landing 81（前进 3、上升 6、重力 0.4），3150 冲刺 `12.5×0.86^k` 用 tick 31..47 的 17 个 positionSteps；5 个接触组（tick 35 伤害 13 停顿 44/46；tick 48/51/55/59 伤害 11 停顿 11/13 与 3/5）；tick 81/86/91/96/101 在偏移 16/32/48/64/80 生成 5 发 State 3160 弹幕（伤害 16、命中 age 2..10）；视觉 `moveTimelines` 3150(0)→3101(48)→3152(81)。`MaxHitstopFrames` 30→60（原版 pausetime 44,46）。数据补丁 `tools/MvpEValidation/apply_e4b_high_angle.py`；驱动 `--ui-max-high`（QCFx2 + 轻脚重脚）。验收：C# 1810/1810（新增 3 项）；真实 Vulkan logic 115 发动、power 3000→0、SuperPause 28/28；150 首击 1000→908（停顿 46）；207/221/228/235 上升连段 841→760→686→605；261..281 五发同屏峰值 5；263/268/273 命中 493→374→262；312 倒地、332 起身、357 站立，合计 738 伤害。证据 `docs/mvp-e/e4/evidence.json`、`docs/mvp-e/screenshots/e4-3150/`、`build/mvp-e/e4-high-angle/run.log`。待办：E4c 3250 Buster Wolf、E4d 3300/3350 抓取、E5 Explod/音效/震动/Geyser 调色板；网络恢复后推送 `015a594` 及更早提交与 checkpoint 分支。

> 2026-12-10 MVP-E E4a：**3050 MAX Power Geyser 完成，3150/3250 与抓取型尚未开始**。`MoveDefinition` 新增可选 `powerCostInMaxMode` / `clearsMaxMode` / `requiresMaxMode`：非 MAX 3000 气、MAX 内 1000 气并在同 tick 清除 MAX；同一指令可按 MAX 门禁挂互斥变体（`FighterDefinition` 距离变体校验先按模式分组）。3050 数据 startup 43 / active 101 / recovery 1（145 tick）、SuperPause 28/28、免疫 0..42，AnimElem 7/15/25（tick 43/64/89）在 16/80/144 生成 `TerryMaxGeyser3000A/B/3001`（伤害基数 32；A/B 击飞 4.5/6.5 重力 .45，C 击飞 6.0/9.0 重力 .5）；binding `state3050 → action 3050` 与三个 `projectile_* → action 3020`。数据补丁 `tools/MvpEValidation/apply_e4_max_supers.py`（default + mode2）。验收：C# 1807/1807（新增 6 项）；真实 Vulkan logic 113 发动、power 3000→0、SuperPause 28/28，157/178/203 三弹生成，158/179/205 命中 1000→754→531→308（第三发 vx/vy=6.0/9.0），263 倒地、283 起身。证据 `docs/mvp-e/e4/evidence.json`、`docs/mvp-e/screenshots/e4-3050/`、`build/mvp-e/e4-max-super/run.log`。新增 `--ui-max-super` 开发驱动（训练菜单恢复能量后真实 ↓←→+A+C）。**输入经验**：识别器要求方向历史逐条相邻，驱动切方向必须同帧松开上一方向，否则历史插入 Neutral 导致 `~D,B,F` 不匹配。已知：Geyser 精灵黑色剪影（E3 已存在，E5 修）；3150/3250（E4b/E4c）、3300/3350（E4d）、Explod/音效/震动（E5）未做；网络恢复后推送 `015a594` 及更早提交与 checkpoint 分支。

> 2026-12-10 MVP-E E3：**Power Geyser 定点多段 Helper 完成，3050/3150/3250 MAX 超必杀与完整演出尚未开始**。`ProjectileDefinition.SpeedX` 允许 0（原版 State 3020 无速度），3000/3010 在 Active tick 0 生成 `TerryPowerGeyser3020`：24 tick 生命、无速度、命中 age 2..2/3..3/4..10、Clsn1 X28..107/99、Y1..40/96/136、动态伤害基数 48、17 帧硬直、击飞 2/12.5、重力 0.55；binding 新增 `projectile_TerryPowerGeyser3020 → action 3020`。`FighterVisual` 在 MAX 期间按 PalFX add=60 近似隔帧 +0.22 RGB 提亮（只读表现）。数据补丁 `tools/MvpEValidation/apply_e3_geyser.py`（本地 mvp-d 两 profile）。验收：C# 1801/1801（新增 2 项）；真实 Vulkan logic 147 实体生成、action 3020，logic 148 P2 AirHitstun、health 1000→631、vx/vy 击飞，logic 151 hitbox 升至 Y136。证据 `docs/mvp-e/e3/evidence.json`、`docs/mvp-e/screenshots/e3-geyser/`、`build/mvp-e/e3-geyser/run.log`。历史投射物 `speedX>0` 路径不变；`ProjectileTests` 的非法配置样本改为负速度。待办：E4 3050/3150/3250 多弹 SDM 与 3300/3350 抓取；E5 伤害细化/Explod/音效/震动；网络恢复后推送 `447435f` 及更早提交。

> 2026-12-10 MVP-E E2：**SuperPause 与 NotHitBy SCA 完成，Power Geyser 3000/3010 已可发动；E3 尚未开始**。新增 `BattleState.SuperPause`（发起席/剩余冻结帧/可动帧，快照版本 23）、`MoveDefinition.powerCost/powerCostFrame/requiresNoMaxMode/superPause/invulnerabilityWindows`、`HitImmunity` 与 `MoveInvulnerabilityWindow`。原版依据：`Terry-H.cns` 3000/3010（time=0 扣 1000、清 var(40)、NotHitBy SCA 到 AnimElem 7 前、SuperPause 28/28）；`Terry.air` Action 3000/3010（98/103 tick，elem7 tick 39/40）。对手冻结 28 帧、发起方按 movetime 推进；对手识别帧号连续但不消费输入，视觉时钟同步冻结（`FighterVisual` 读取 `StateBefore.SuperPause`）。数据补丁 `tools/MvpEValidation/apply_e2_super_pause.py` 只改本地 mvp-d 两 profile 并新增 state3000/3010 binding。验收：C# 1799/1799（新增 9 项）；真实 Vulkan 双击 QCF+J：logic 107 发动、power 1000→0、SuperPause 28/28；logic 108-135 对手 Running 冻结 28 帧，P1 动作 tick 1..28；logic 136 恢复。训练/重开清零由 `RestartMatch` 测试覆盖。证据 `docs/mvp-e/e2/evidence.json`、`docs/mvp-e/screenshots/e2-super/`、`build/mvp-e/e2-super/run.log`。未跑 13C/Stage14–17（最终锁定构建统一复跑）。待办：网络恢复后推送 `dede1d8` 及 E1/E0 提交；下一步 E3 Helper/Explod 多实体与弹幕/演出。

> 2026-12-10 MVP-E E1：**MAX 模式资源与状态完成，E2 SuperPause 尚未开始**。新增可选数据 `MoveDto.maxMode { powerCost, powerCostFrame, durationFrames }`、权威字段 `FighterState.MaxModeRemainingFrames`，`CurrentStateVersion`/`CoreVersion` 21→22（旧版本快照携带 MAX 被拒绝）。原版依据：`Terry.cmd:261-269/1290-1300`（`x+a+y`、`power>=1000 && var(40)=0`）、`Terry.cns:1958-2007`（AnimElem 3 → PowerAdd -1000 + var(40)=1200）、`Terry.air` Action 750（4/2/14/3/4 = 27 tick，第三元素从 tick 6 开始）。触发为 A+B+C；tick 6 原子扣 1000 并置 1200，此前中断不扣不进入 MAX，此后中断保留 MAX；计时每个已提交战斗逻辑帧 −1（含 Hitstop/ScriptedPause），整场暂停不推进；新回合/重开/训练重置归零。数据补丁 `tools/MvpEValidation/apply_e1_max_mode.py` 只改本地 `data/characters/terry98-mvp-d-{default,mode2}`（Git 忽略），冻结 stage32/33 不动；binding 新增 `state750 → action 750`；HUD 能量槽右侧显示 `MAX 19.9`。验收：C# 1790/1790（新增 9 项）；真实 Vulkan P1 默认 Terry 同帧 J+U+K：logic 102 发动、107 仍 1000/0、108 `power=0 max=1200`、109 `1199`、110 `1198`；训练暂停→重置后新会话 `power=1000 max=0`。证据 `docs/mvp-e/e1/evidence.json`、`docs/mvp-e/screenshots/e1-max/`、`e1-max-reset/`，日志 `build/mvp-e/e1-max{,-reset}/run.log`。未跑 13C/Stage14–17（E1 只新增可选字段，按最终锁定构建统一复跑）。待办：网络恢复后推送 `2560b4d` 与 `checkpoint/mvp-e-e0`；下一步 E2 SuperPause + NotHitBy SCA。

> 2026-12-10 MVP-E E0：**Patch2 试玩反馈的 8 项前置修复完成**（E0-4 至 E0-11），MAX/超必杀（E1–E11）尚未开始。键位/手柄设置改为 P1/P2 双列 + MENU + 底部“恢复默认/返回”按钮，`NavigateBind` 按屏幕二维位置导航并记忆列；输入测试只接受 Esc（`MenuInput.FromEscape`），拳脚/AB/CD 只显示；选人删除底部大提示，双方就绪后 `ConfirmSeat/ConfirmTeamSlot` 自动 `Go(StageSelect)`，并用界面 epoch 帧门禁防止确认键穿透；练习模式 P1 确认自己后焦点自动转假人，PvC 由 P1 完成全部选择；暂停提示改读 `pause.hint`，输入测试标题/死区接入 L10n；`StartBattle` 重置 `_introRound` 修复二次进入练习永久暂停；训练重置不再 `ResetBattlePresentation`，直接解除暂停并跳过开场；`AdvancedMovementDefinition.jumpDirectionBufferFrames`（玩家配置 10，缺省 0）让快速 268/248 保留水平意图。验收：C# 1781/1781；真实 Vulkan 键盘/手柄键位导航 `final=24`、输入测试 12 键不退出、练习/PvP 自动选图、暂停中文截图、连续 10 次进出练习 `running=True`、重置 `10→50`、268 `vx=+5.25`/248 `-5.25`/垂直 0。证据 `docs/mvp-e/`。E0 检查点：提交 `df0e4fd`，分支 `checkpoint/mvp-e-e0`，bundle `build/NewKOF-mvp-e-e0-checkpoint.bundle`（verify okay，SHA-256 `05D21A5D…`）。回归：13C 323+69、Stage14–17 139 对/13,273 帧/51,586 行 Matched、Patch2 移动 24/24。未连接真实手柄；E1–E11 未开始。

> 2026-12-10 MVP-D-Patch 2：**奔跑（66）、急退（44）、四种跳跃（普通/小/小影/大影）进入共享 BattleCore 移动内核**。新增 `Running/RunStop/BackDash/BackDashLanding`、`MovementInputState`、`JumpHyper`、`JumpKind.HyperHop/SuperJump`；`MovementDefinition.advancedMovement` 为**可选**对象，缺失时历史配置逐位保持；`CurrentStateVersion/CoreVersion` 20→21。原版数据来自 `local-mugen/terry98-source`：`run.fwd=6.14453125`、`run.back=-10,-4.2`、`yaccel=.56`、`jump.neu=-10`、`jump.fwd=3.5`、小跳 `-8`、影跳水平 ×1.5、`FF/BB time=10`、`jump D,$U time=12`。真实 Vulkan 物理按键证据 24 场景 PASS（`tools/MvpDPatchValidation/patch2_movement_evidence.py` → `docs/mvp-d/patch2/evidence.json` + `docs/mvp-d/screenshots/patch2/`）；`[MoveAudit]` 历史格式保持不变，Patch2 字段单独输出 `[MovementAudit]`，以免改写 Stage13C–26 冻结权威行。开发树 `--bindings-selftest` 12/12、Patch1 JCD 20/20、D0 空中 20/20、D0 持续跳跃全 PASS、Mugen 导入器 141/141、13C 323+69、Stage14–17 无头冻结回放（见下方结果）。**未完成/阻塞**：Stage18–26 的 542 冻结归档 `NewKOF-stage26-*` 在本机缺失，无法以当前构建复跑；Stage31/32 已用当前构建重跑通过。交付：最终提交 `3fdf080` 已推送 `origin/main`（`f768ac8..3fdf080`，无 force push）；bundle `build/NewKOF-mvp-d-patch2.bundle`（complete history 至 `3fdf080`，verify okay）；导出 `build/windows-mvp-d-patch2`（`NewKOF.exe` `3536F30B…`、`NewKOF.pck` `A99561D4…`、`NewKOF.dll` `73083B9A…`），包内自检 12/12、duel/PvC/3v3 均进入 Battle 且 `errors=0`。注意 `data/characters/**` 被 `.gitignore` 忽略，`movement.advancedMovement` 与新增 binding 属于本地配置，只随导出 PCK 打包。未开启 MVP-E 的 E1–E11，未恢复阶段 34。

> 2026-12-09 MVP-D-Patch 1：**键位冲突自动交换、统一 P1/P2 菜单方向、四种拳脚确认、JCD 倒地动画修复**。仅改表现/输入层（`scripts/Game/*`、`scripts/FighterVisual.cs`、本地化），**BattleCore 与角色战斗配置未改动**，因此未重跑 542 对冻结回放。新增 `InputBindings.RebindKey/RebindMenuKey/RebindPad/RebindMenuPad`（交换 + 原子写盘 + 失败回滚，schema 5）、`MenuInputRouter`（双方方向键/四拳脚/边沿/重复/SOCD/双席隔离）、`--bindings-selftest`（12 项）、`FighterVisual.KnockdownClip`（AirHitstun→launch_Fall、Knockdown→launch_Impact→launch_Lying、Wakeup→launch_Wakeup）。证据：`dotnet test` 1760/1760、自检 12/12（开发树与导出包）、真实 Vulkan 菜单流程、`docs/mvp-d/patch1/`、`docs/mvp-d/screenshots/patch1-*`。新包 `build/windows-mvp-d-patch1`（旧 `build/windows-mvp-d` 保留）。**未完成**：P8 奔跑/急退、P9 影跳（需要新的移动内核状态），未开启 MVP-E，未恢复阶段 34。

> 2026-12-07 MVP-C：**实机反馈修复、空中普通技、CD/AB、中文化与 Wing 风格界面完成**。换边斜跳根因为起跳水平速度未乘 Facing；已修为世界方向并加 P1/P2 朝左测试。新增 AirAttack/Landing 状态与 Terry State 600/610/630/640/650（JA/JB/JC/JD/JCD），落 5 帧；地面 CD 修复输入映射并新增 CD 快捷键；AB State 700/710（8/17/8、25 帧打击无敌、投技仍可抓）；A/B/C/D/AB/CD 与 schema 3。战斗视野 290（站立约 38%），玩家边界按 camera+localCoord+screen edge 推导（stage1 ±270）。选图居中轮播；默认简体中文 L10n + Noto Sans SC；标题/菜单/选人/选图/HUD/结算使用 Wing 位图背景；新增星河竞技场/紫电机关城与 Wing 真实 BGM。最终 Debug `NewKOF.dll 4ea69209…` / `BattleCore.dll 7fbf966a…`；Release `b99848a9…` / `b77d5c55…`；包 `NewKOF.exe 3536f30b…` / `NewKOF.pck d1d659b6…`。C# 1719/1719、Python 141/141（NEWKOF_TERRY_AUDIT 下 0 skipped）、13C 323+69、13 个 Stage **542 对 / 65,069 帧 / 538,586 行**全部 Matched（14–26 无头固定输入）、Stage33 审计 exit 0、cancel205 1198 行；UI smoke、60/30 backlog 0、语言持久化、独立目录包内练习/PvC/选图均通过。详见 MVP_C_ACCEPTANCE.md 与 `docs/mvp-c/evidence.json`。无真实手柄；Wing 素材为 SWF 位图；授权未确认，包仅内部。未开启阶段34。

> 2026-12-07 MVP-A 收口 / MVP-B：**MVP-A 历史门禁闭环 + MVP-B1–B5 完成**。最终 Debug `NewKOF.dll da322743…` / `BattleCore.dll 69de6e36…`；Windows 包 `NewKOF.exe 3536f30b…` / `NewKOF.pck 0712a555…` / Release DLL `41b27a81…` / `64594d79…`。恢复只读归档后在最终构建完成 **542 对 / 65,069 帧 / 538,586 行** 全部 Matched（13C 323+69）；Stage33 审计 exit 0、cancel205 1198 行；C# 1705/1705、Python 141/141。练习模式（动作/防御/回血/无限时间/重置/训练数据/出招表）、GUID 键盘/手柄分配、输入测试、真实 AIR 图层地图、真实命中/格挡/KO/语音采样、960/1280/1600/1920 缩放、真实窗口 60/30 backlog 0、独立导出包练习与 PvC 结算均通过。无真实手柄/Hitbox，模拟通过；BGCtrl/Video 与原始 BG 多帧 AIR 不支持；第三方授权未确认，包仅内部体验。未开启阶段34。详见 MVP_A_ACCEPTANCE.md、MVP_B_ACCEPTANCE.md、MVP_B_REFERENCE.md。

> 2026-12-06 阶段33最终：**阶段33 PASS，33A–33G 全部通过**。最终候选 `NewKOF.dll f97145d7…` / `NewKOF.BattleCore.dll ed1f27fb…` / `project.godot 2f4d1c2c…`。解决双席 5 单位（原版首 tick 屏幕边界 ±150→±145）与 300 格挡 3 tick（夹具 ±160 截断、按参考范围放宽并加位置断言）；1070 标准 Projectile 新增 opt-in `latchesDynamicDamageAtSpawn`，Helper 1020 保持命中帧语义。最终构建真实 Vulkan：核心 7 场、双席 4 场、300/310 取消 3 场、cancel205、阶段32 强 13/13、弱 8/8、镜像 2/2 全部通过；冻结回放 13 个 Stage 全部 Matched，**542 对／65,069 帧／538,586 行**（`stage33-frozen-542-r7`，新构建 1,084 变体；r7 复用 997+新跑 87，旧构建 r1/r2/r3 未复用）；实时 60 `[60,48,60]`、30 `[25,31,30]`，13C 323+69，像素 `MUGEN_GPU_PIXELS_PASS`，C# 1701/1701、Python 141/141、审计 exit 0。未开启阶段34。详见 STAGE33_ACCEPTANCE.md 顶部与 `tools/Stage33Validation/evidence.json`。

> 2026-12-05 阶段32最终：**阶段32 PASS，32A–32G 7/7 全部通过**。最终候选 `NewKOF.dll 98c3d095…` / `NewKOF.BattleCore.dll 85872bf8…` / `project.godot 2f4d1c2c…`。强版 13/13 Vulkan（7 基础 + 弱/波/普通技/300/310 竞争 + 换边）、弱版 8/8、14–26 冻结回放 542 对/65,069 帧/538,586 行、实时 30/60、同种子、13C、像素夹具与 KO 图形夹具全部通过；C# 1689/1689、Python 141/141、审计 13/13。旧配置保持 D69/D73/D94/D96，黄金数据未改；未开启阶段33。先读 STAGE32_ACCEPTANCE.md 顶部、STAGE32_REFERENCE.md 末节与 `tools/Stage32Validation/strong-vulkan-evidence.json`。

> 2026-12-02 接续WIP：持久HitDef已进入BattleCore权威状态及JSON加载，真实晚接触专项77/69修复；Core/StateVersion18，旧配置缺省兼容。阶段32仍未PASS，未生成强版本体。新阻塞为1210最终tick51到Y=0但仍StateType=A，现有AirMotion/角色校验拒绝，不能提前转1215。下一步先解决该运动/姿态合同，再接入1210/1215及强版动态输入取消证据；仅32A–32G全过才能正式推送，停止于阶段32。当前结果和命令见STAGE32_ACCEPTANCE.md顶部、STAGE32_REFERENCE.md末节及tools/Stage32Validation/continuation-p0-evidence.json；下方12-01数据为历史。

> 2026-12-01 阶段32交接：用户确认真实强版编号1210→1215；原包无State1201。目前为依赖审计，**尚未PASS，未提交/未推送**。先读STAGE32_REFERENCE.md、STAGE32_ACCEPTANCE.md。13场新原版探针及索引见tools/Stage32Validation；latched-late-contact在F33首次碰撞、F34扣77，现有接触时计算API得69。须先设计并验证通用持久HitDef快照与目标去重生命周期；不能删除第14元素、修正原脚本恒假条件或虚构第七个独立HitDef。救援父级terry98-stage31-recovery-r2已核验且未覆写。本轮三个工程构建、C#1607/1607、导入器Python141/141、旧验证器8/8通过；未跑本轮NewKOF强版Vulkan、历史冻结及实时门禁。不要把诊断测试或旧日志计成阶段32通过。

> 2026-11-23 当前正式状态：阶段31 PASS，31A–31G 7/7。69/69 Vulkan、完整审计30/60、最终542对/65069帧/538586行及全部相关门禁通过；阶段32未开始。代码修复83d7066，最终交付SHA见main HEAD。详见 STAGE31_ACCEPTANCE.md 顶部；以下旧阶段条目按历史记录保留。

> **每一位 Agent 在修改代码前必须先读本文件，并核对文档与实际代码是否一致。**
> 最后更新：2026-11-15（阶段 30 Terry State 310，见文末交接）

> 2026-11-10 阶段补记：13C-A 动作审查/浏览器交互预览通过（Python30项、独立有窗口Edge35项），详见 PROGRESS.md 最终13C-A记录及 MUGEN_IMPORT.md。13C-B/C和完整13C尚未通过，不沿用浏览器验收当作Godot战斗图形验收。
>
> 2026-11-13 更新：13C-B 真实 Godot 验收 9/9 PASS，专项 58 项、全量 1195 项、Debug 与 Vulkan 像素夹具通过。完整 13C 尚需 13C-C 与最终跨阶段门禁。
>
> 2026-11-13 最终更新：13C-C 和 13C 门禁已通过，专项 152 项，全量 1204 项，证据见 STAGE13C_C_ACCEPTANCE.md。
>
> 2026-11-14 最终更新：阶段 27 正式 PASS（27A–27G 7/7）。最终候选构建冻结回放阶段 14–26 共 542 对、65,069 逻辑帧、538,586 条权威记录逐条一致，13C Vulkan 复验通过，证据见 STAGE27_ACCEPTANCE.md 与 STAGE27_HANDOFF.md。

---

## 1. 当前项目绝对路径

```
C:\Users\32360\Desktop\NewKOF
```

**远程仓库**：https://github.com/zziyoo/KOFWingPH

| 工程 | 路径 |
|---|---|
| Godot 工程文件 | `C:\Users\32360\Desktop\NewKOF\project.godot` |
| 表现层工程 | `C:\Users\32360\Desktop\NewKOF\NewKOF.csproj` |
| 核心工程 | `C:\Users\32360\Desktop\NewKOF\core\BattleCore\BattleCore.csproj` |
| 测试工程 | `C:\Users\32360\Desktop\NewKOF\tests\BattleCore.Tests\BattleCore.Tests.csproj` |

无 `.sln` 文件，按工程分开构建。

---

## 2. Godot 和 .NET 版本

| 项 | 值 |
|---|---|
| Godot | `4.7.2.stable.mono.official.ed1daf0bf` |
| Godot 控制台版 | `C:\Users\32360\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe` |
| Godot 图形版 | `C:\Users\32360\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe` |
| .NET SDK | `10.0.403` |
| 目标框架 | `net8.0` |
| 渲染器 | Forward+ (Vulkan)，实测 `Vulkan 1.4.325` / `NVIDIA GeForce RTX 3060 Laptop GPU` |
| Git | `C:\Users\32360\AppData\Local\GitHubDesktop\app-3.7.2\resources\app\git\cmd\git.exe`（**不在 PATH**） |

> ⚠️ **必须使用 mono/.NET 版 Godot。** 本机桌面另有 `Godot_v4.7.2-stable_win64.exe\`
> （标准版 `4.7.2.stable.official`），**无法编译 C#**。
> 该名称带 `.exe` 后缀但它是**文件夹**，属历史遗留。

> ⚠️ **Git 不在系统 PATH。** 需使用上面的完整路径，或先
> `set PATH=%PATH%;C:\Users\32360\AppData\Local\GitHubDesktop\app-3.7.2\resources\app\git\cmd`

---

## 3. 工程启动及测试命令

### 3.1 编译（核心 + 表现层）

```bat
cd /d C:\Users\32360\Desktop\NewKOF
dotnet build
```
期望：`0 个警告 0 个错误`

### 3.2 运行单元测试（无 GUI 需求）

```bat
cd /d C:\Users\32360\Desktop\NewKOF\tests\BattleCore.Tests
dotnet test
```
期望：`失败: 0，通过: 1031，已跳过: 0，总计: 1031`

### 3.3 仅编译核心模块（验证核心独立可构建）

```bat
cd /d C:\Users\32360\Desktop\NewKOF\core\BattleCore
dotnet build
```

### 3.4 用 Godot 打开工程（编辑器）

```bat
"C:\Users\32360\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe" --path "C:\Users\32360\Desktop\NewKOF" --editor
```

### 3.5 导入资源（首次或资源变动后）

```bat
cd /d C:\Users\32360\Desktop\NewKOF
"C:\Users\32360\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe" --headless --path . --import
```

### 3.6 实际运行游戏（图形窗口）

```bat
cd /d C:\Users\32360\Desktop\NewKOF
"C:\Users\32360\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe" --path . --quit-after 400
```

### 3.7 无窗口冒烟运行

```bat
cd /d C:\Users\32360\Desktop\NewKOF
"C:\Users\32360\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe" --headless --path . --quit-after 900
```

### 3.8 自动截图验收

```bat
cd /d C:\Users\32360\Desktop\NewKOF
if not exist shots mkdir shots
"C:\Users\32360\Desktop\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe" --path . -- --shot=C:/Users/32360/Desktop/NewKOF/shots/check.png --shotframes=150
```
输出 `[CaptureHelper] 截图已保存：...` 即成功。路径用正斜杠，参数须放在 `--` 之后。

### 3.9 Git 操作

```bat
set GIT=C:\Users\32360\AppData\Local\GitHubDesktop\app-3.6.10\resources\app\git\cmd\git.exe
cd /d C:\Users\32360\Desktop\NewKOF
%GIT% status
%GIT% log --oneline -5
```

---

### 阶段 07B（2026-11-07）连段统计与招式取消（D90/D91）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/State/ComboState.cs` | **新增**：`Count` + `AttackerId` 的记录类型，`AfterHit` 纯函数（延续或重开连段），`Validate`（攻击者 ≠ 自己） |
| `core/BattleCore/Combat/CancelDefinition.cs` | **新增**：目标招式 / 窗口 `[First,Last]`（自发动帧起算） / 阶段过滤 / 命中·防御确认·空挥；构造期校验 |
| `core/BattleCore/Combat/MoveDefinition.cs` | 新增 `Cancels`（默认空 = 不可取消） |
| `core/BattleCore/Combat/FighterDefinition.cs` | 构造期校验：取消目标必须存在且不是自身 |
| `core/BattleCore/Combat/FighterStateMachine.cs` | **取消路径**：阶段推进前判定窗口+阶段+确认+缓冲，消费一次并进入目标 Startup（新实例）；新增只读 `IsInCancelWindow`（HUD 与内核共用窗口谓词） |
| `core/BattleCore/Combat/FighterLogicState.cs` | 新增 `IsHitReaction` / `IsInMove` 扩展（连段连续性判定） |
| `core/BattleCore/State/FighterState.cs` | 新增 `ComboRecord` / `HitConfirmFrame` / `BlockConfirmFrame` + 不变式（确认只在当前实例有效） |
| `core/BattleCore/Simulation/BattleSimulation.cs` | 结算写入攻击者确认帧；连段更新与帧末重置；`NormalizeConfirms` |
| `core/BattleCore/Combat/DemoRoster.cs` | Kai 5A 增加「命中确认 → 236A」取消规则（演示数据，窗口 3..10） |
| `core/BattleCore/BattleCoreInfo.cs` / `State/BattleState.cs` | StateVersion/CoreVersion 7 → 8 |
| `scripts/BattleScene.cs` / `scenes/Battle.tscn` | HUD 增加 `Combo:` 与两人 `Cancel:`（招式 @经过帧 WINDOW/closed hit@/blk@） |
| `tests/BattleCore.Tests/ComboCancelTests.cs` | **新增 22 项** |

**验收**：605/605；四构建 0/0；图形 `shots/p07b_cancel_window.png`（WINDOW + hit@）
与 `shots/p07b_cancel_combo.png`（取消成 236A + Combo 2 + HP 920）。
**注意**：取消确认必须来自<b>更早帧</b>（同帧确认不能同帧取消）；确认帧在换招/中断后自动清空。

### 阶段 07C（2026-11-07）击退、击飞、空中受击、倒地与起身（D92/D93）—— 阶段 07 结项

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/AttackDefinition.cs` | **D92/D93**：新增 `GroundKnockback` / `GroundKnockbackFriction` / `BlockKnockback` / `LaunchVelocityX` / `LaunchVelocityY` / `KnockdownFrames` / `WakeupFrames`；构造期校验（非负、击退必须有摩擦、击飞必须 ≥ 1 倒地帧） |
| `core/BattleCore/Combat/FighterLogicState.cs` | 新增 `AirHitstun(9)` / `Knockdown(10)` / `Wakeup(11)`；`IsHitReaction` 扩展到空中受击与倒地/起身 |
| `core/BattleCore/State/FighterState.cs` | 新增 `KnockbackFriction` / `LandingKnockdownFrames` / `LandingWakeupFrames`；`Validate` 重写空中/地面分支（击飞首帧 Y=0+vy>0 例外、倒地计划归属、击退速度与摩擦成对） |
| `core/BattleCore/Combat/FighterStateMachine.cs` | 空中受击原样保持；倒地/起身倒计时（倒地归零 → 起身或同帧回待机） |
| `core/BattleCore/Simulation/BattleSimulation.cs` | 运动阶段：地面击退逐帧位移+摩擦、空中受击积分与落地转倒地/起身/站立；结算：空中目标不再跳过、击飞/击退/倒地计划写入；`NormalizeLandingPlan` |
| `core/BattleCore/Combat/HitDetection.cs` | 倒地时受击框降为蹲下高度（贴地） |
| `core/BattleCore/Combat/DemoRoster.cs` | 演示数据：5A 击退 2/摩擦 0.5/防御击退 1.5；623A 升龙击飞（6/1.5，倒地 12/起身 8）；BackDraft 击退 3；214B 扫腿改为扫倒（2.5，倒地 12/起身 8） |
| `core/BattleCore/BattleCoreInfo.cs` / `State/BattleState.cs` | StateVersion/CoreVersion 8 → 9 |
| `scripts/BattleScene.cs` | HUD 状态行对 Knockdown/Wakeup 显示剩余帧 |
| `tests/BattleCore.Tests/KnockbackLaunchTests.cs` | **新增 16 项** |
| `tests/BattleCore.Tests/CombatSettlementTests.cs` | 空中被击用例按 D93 新契约更新（原「跳过」→「进入 AirHitstun」） |
| `tests/BattleCore.Tests/FighterStateValidationTests.cs` | 未定义枚举取样值 9 → 12（0..11 已合法） |

**验收**：621/621；四构建 0/0；图形 `shots/p07c_knockback.png` / `p07c_airhitstun.png` /
`p07c_knockdown.png` / `p07c_wakeup.png`（P1 被扫倒的完整链路）。
**注意**：击飞当帧位置仍为 0（速度已设置），下一帧才离地——这是 D93 的显式语义，别当成 bug；
623A 的三段方向无法用注入构造（K20 的严格连续规则），图形验收用 P2 的 214B。

## 4. 最近完成的修改

### 阶段 10D（2026-11-08）打击反馈（D126）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Presentation/CombatFeedback.cs` | **新增**：`FeedbackKind` / `FeedbackCue` / `FeedbackDirector`（映射 + 去重）/ `HitShake` |
| `scripts/CombatFeedbackLayer.cs` | **新增**：短命几何火花层（渲染帧衰减、QueueFree） |
| `scripts/FighterVisual.cs` | `FlashUntil(logicFrame)` 受击闪白（叠加在姿态上） |
| `scripts/BattleScene.cs` | 消费事件生成反馈、抖动偏移、F4 关闭特效、重开时清空去重 |
| `tests/BattleCore.Tests/FeedbackTests.cs` | **新增 26 项** |

**验收**：1004/1004（Debug）、表现层 0 警告 0 错误、`p10d_hit_18.png` / `p10d_doubleko_fx.png`。
**StateVersion 13 / CoreVersion 14 不变**。

### 阶段 10C（2026-11-08）状态驱动动画管线（D125）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Presentation/AnimationSet.cs` | **新增**：`PoseFrame` / `AnimationClip` / `AnimationSet` / `MoveAnimation` |
| `core/BattleCore/Presentation/AnimationResolver.cs` | **新增**：`FighterVisualClock` + `AnimationResolver`（状态→动画→姿态） |
| `core/BattleCore/Data/PresentationDataLoader.cs` | **新增**：表现配置严格加载器（schema v1，未知字段拒绝，错误带路径） |
| `data/presentation/Kai.json` / `Rei.json` | **新增**：各 15 段姿态动画（idle/walk/crouch/jump/三段攻击/受击/防御/击飞/倒地/起身） |
| `scripts/FighterVisual.cs` | **新增**：把 `ResolvedPose` 应用到 `ColorRect`（尺寸/偏移/旋转/颜色/镜像） |
| `scripts/BattleScene.cs` | 加载 `res://data/presentation/*.json`；选人/换人/每回合绑定动画集合并重置时钟 |
| `tests/BattleCore.Tests/AnimationTests.cs` | **新增 27 项** |
| `tests/BattleCore.Tests/BattleCore.Tests.csproj` | 复制 `data/presentation` 到测试输出 |

**验收**：978/978（Debug）、表现层 0 警告 0 错误、`p10c_attack.png` / `p10c_hurt.png` 显示姿态随状态变化。
**StateVersion 13 / CoreVersion 14 不变**（动画完全在快照之外）。

### 阶段 10B（2026-11-08）选队、接替流程与输入诊断（D123–D124）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Presentation/TeamSelectionModel.cs` | **新增**：纯 C# 选队模型（槽位游标/换人/确认/建队） |
| `core/BattleCore/Presentation/InputTrace.cs` | **新增**：`InputTrace` + `TracingInputSource`（只读探针） |
| `scripts/BattleScene.cs` | 重写为「模式选择 → 选人/选队 → 1v1/3v3 战斗」；队伍 HUD；`--inputdiag` |
| `scripts/KeyboardInputMap.cs` | 增加 `HeldMask` / `HeldKeys` 只读诊断视图（不改映射逻辑） |
| `tests/BattleCore.Tests/TeamSelectionTests.cs` | **新增 13 项** |
| `core/BattleCore/Team/TeamDefinition.cs` | 人数不再硬绑 3（只要求非空），算法一律读 `Count` |

**DoubleKO 诊断结论**：输入链路健康（`sample: P1=A P2=A` → 双方同帧 Startup → 同帧 0 HP）；
上一轮失败的真因是 **Rei 的 JSON 没有裸 5A**。**未修改** `KeyboardInputMap` / `InputBuffer`。

**验收**：951/951（Debug）、表现层 0 警告 0 错误、6 张 Godot 图形实证。**StateVersion 13 / CoreVersion 14 不变**。

### 阶段 10A（2026-11-08）3v3 队伍赛核心（D120–D122）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Team/TeamDefinition.cs` | **新增**：`TeamMemberDefinition` / `TeamDefinition`（有序三人、满血值）/ `TeamSlot` |
| `core/BattleCore/Team/TeamMatchRules.cs` | **新增**：交锋计时规则（默认 99 秒，可关闭） |
| `core/BattleCore/Team/TeamMatchState.cs` | **新增**：`TeamSideState`（独立淘汰判据 + 逐槽体力）与队伍赛权威状态 |
| `core/BattleCore/Team/TeamMatchEvent.cs` | **新增**：`(BoutNumber, EventId)` 组合身份 |
| `core/BattleCore/Team/TeamMatchSession.cs` | **新增**：每场交锋一个 `BattleSession`，接替/终局/重开 |
| `core/BattleCore/Match/FighterCatalog.cs` | `FighterCatalogEntry.MaxHealth` + `CreateTeam(teamId, ids)` |
| `tests/BattleCore.Tests/TeamMatchTests.cs` | **新增 30 项** |

**验收**：938/938（Debug）、表现层 0 警告 0 错误。**StateVersion 13 / CoreVersion 14 不变**。

### 阶段 09 最终专项补修（2026-11-08）批量推进 / 事件时序 / 结果原因一致性（D117–D119）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Simulation/BattleSession.cs` | `Advance` 新增可选 `stopAfterCommit`：整帧（状态/输入/记账/观察者）落定后判定是否停止本批次；未用整帧预算记 `RecordDroppedSteps` |
| `core/BattleCore/Match/MatchSession.cs` | `Advance` 传 `() => !State.IsRoundLive`；`OnFrameCommitted` 改为「计时投影 → 计分 → Validate → 发布事件」；新增 `_publishing` 重入拒绝 |
| `core/BattleCore/Match/MatchState.cs` | `RecordRoundResult` 与 `Validate` 共用 `RoundState.ValidateOutcomeReasonPair`（D119） |
| `core/BattleCore/State/RoundState.cs` | 抽出公开谓词 `IsValidOutcomeReasonPair` + `internal ValidateOutcomeReasonPair`（纯提取，行为不变） |
| `tests/BattleCore.Tests/Stage09EdgeCaseTests.cs` | **新增 52 项**：P1-A 12 / P1-B 8 / P2-A 22 / 跨系统场景 |

**修复前实测**：5 帧预算下 KO 于第 2 帧 → `Advance` 返回 **5**（应 2）；`RoundEnded` 观察者读到
`RoundInProgress`、`P1Wins = 0`；观察者抛异常时计分完全丢失（`P1Wins = 0`）；
9 种非法结果/原因组合被 `RecordRoundResult` 接受。

**验收**：**908/908**（Debug/Release）、四构建 0 警告 0 错误、Godot 无头导入 `[ DONE ]`、
图形实测 `p09fix_round1_win.png` / `p09fix_match_win.png` / `p09fix_time_over.png`。
变异验证 **3/3 捕获**、`RESTORED=True`。**StateVersion 13 / CoreVersion 14 不变**。

**未完成（如实记录）**：图形层未构造出真 DoubleKO 截图（同渲染帧双按会被 `InputBuffer` 合并为一次采样），
该项由单元测试覆盖；导出模板仍未安装。

### 阶段 09D（2026-11-08）角色与招式 JSON 数据外置（D113–D116）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Data/FighterDataDtos.cs` | **新增**：Schema v1 DTO（fighter / movement / command / move / attack / cancel / throw / projectile / fraction） |
| `core/BattleCore/Data/FighterDataException.cs` | **新增**：带 `SourcePath` / `FieldPath` / `Reason` 的加载错误 |
| `core/BattleCore/Data/FighterDataLoader.cs` | **新增**：纯 C# 加载器（字符串/Stream → 严格校验 → `FighterDefinition` / `FighterCatalog`），不依赖 Godot |
| `data/fighters/Kai.json` / `Rei.json` | **新增**：与 `DemoRoster` 逐字段等价的招式数据（含取消/投技/飞行道具） |
| `scripts/BattleScene.cs` | 开赛前经 `FileAccess` 一次性加载 `res://data/fighters/*.json` 构建目录（失败即明确报错） |
| `export_presets.cfg` / `.gitignore` | 导出预设加入 `*.json` 过滤器；预设文件纳入版本管理 |
| `tests/BattleCore.Tests/FighterDataTests.cs` | **新增 27 项**：加载、等价性、战斗行为、错误处理 |
| `tests/BattleCore.Tests/Stage09AcceptanceTests.cs` | **新增 8 项**：阶段 09 场景 A–E、10000 帧确定性、30/60/144fps、StepExact/Advance |

**验收**：856/856 Debug/Release、四构建 0 错误、Godot 无头导入 `[ DONE ]`、图形运行
`p09d_json_loaded.png` / `p09d_json_fight.png`（P2 970/1000、Hitstun、Combo 1）。
**StateVersion 13 / CoreVersion 14 不变**。**导出模板未安装**，未做真实导出包实测（已配置 `include_filter=*.json`）。

### 阶段 09C（2026-11-08）选人、回合过渡与完整比赛流程（D110–D112）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Match/FighterCatalog.cs` | **新增**：数据驱动角色目录（ID 唯一、镜像合法、按 ID 生成 `FightRoster`）；09C 由 `DemoRoster` 构建 |
| `scripts/BattleScene.cs` | 重写：持有 `MatchSession` + `FighterCatalog`；选人界面 / 过渡 / 终局 / 重开 / 返回选人；比赛 HUD 全只读；界面按键拦截与每回合输入映射重建；`--hp` / `--match-time` / `--duel` 仅命令行调试参数 |
| `tests/BattleCore.Tests/FighterCatalogTests.cs` | **新增 14 项** |

**键位**：A/D = P1 切换、←/→ = P2 切换、J / `,` = 双方确认、Enter = 开赛、Space = 下一回合、
F5 = 重开、ESC = 返回选人、F1 暂停、F2 判定框（全部显示在画面上）。
**验收**：821/821 Debug/Release、四构建 0 错误；Godot 图形实测 7 张截图（选人 / Round1 / KO 过渡 /
P1 MATCH WIN / 镜像 Kai vs Kai / 重开改选 Rei vs Kai / Time Over DRAW）。
**StateVersion 13 / CoreVersion 14 不变**（09C 只新增独立类型与表现层）。

### 阶段 09B（2026-11-08）回合计时与 Time Over（D107–D109）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/State/BattleState.cs` | 新增 `int? RoundTimerRemainingFrames`（默认 null = 旧 API 兼容）+ 构造期范围校验；`CreateDefault` 版本 13 |
| `core/BattleCore/State/RoundState.cs` | `RoundOutcome.Draw = 4`；新增 `Reason` 与结果-原因自洽校验；`ForOutcome(outcome, reason)` / `Finish(outcome, reason)` 重载；旧单参数签名保留 |
| `core/BattleCore/Simulation/TimeOverResolver.cs` | **新增**：`checked long` 交叉相乘比例裁决 |
| `core/BattleCore/Simulation/BattleSimulation.cs` | `Step` 第 7b 阶段递减权威时钟并按比例裁决 Time Over（KO 优先）；终局冻结保留时钟；`CollectEvents` 发 `TimeOver` |
| `core/BattleCore/Simulation/BattleEvent.cs` | 新增 `TimeOver = 16` |
| `core/BattleCore/Match/MatchSession.cs` | 初始状态注入 `rules.RoundTimerFrames`；`OnFrameCommitted` 改为只读投影内核时钟，计分原因取 `RoundState.Reason` |
| `core/BattleCore/BattleCoreInfo.cs` | StateVersion 12 → 13、CoreVersion 13 → 14；`MaxRoundTimerFrames` |
| `tests/BattleCore.Tests/RoundTimerTests.cs` | **新增 24 项** |

**验收**：Debug/Release 807/807、四构建 0 错误；783 项既有测试零改动。
**注意**：`StateVersion` 已升到 13 / `CoreVersion` 14（格式边界，项目仍无序列化快照，无迁移负担）。

### 阶段 09A（2026-11-08）多回合比赛（D104–D106）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Match/MatchRules.cs` | **新增**：比赛规则（2 胜 / 5 回合 / 99 秒 / 超时开关）+ 构造期校验 |
| `core/BattleCore/Match/MatchState.cs` | **新增**：不可变比赛状态、四阶段、计分唯一入口、`Validate` 全部不变式 |
| `core/BattleCore/Match/MatchEvent.cs` | **新增**：`MatchEvent` / `MatchEventId` 组合身份 `(RoundNumber, EventId)` |
| `core/BattleCore/Match/MatchSession.cs` | **新增**：每回合独立 `BattleSession` + `InputBuffer` + 初始状态；开赛/下一回合/重开/返回选人/逐帧提交回调 |
| `core/BattleCore/State/RoundEndReason.cs` | **新增**：结束原因枚举（KO / DoubleKO / TimeOver / TimeOverDraw），09B 接入内核 |
| `tests/BattleCore.Tests/MatchTests.cs` | **新增 20 项** |

**方案选择**：方案一（多 BattleSession），**方案二被否决**（会破坏帧同步契约与 D89）。
**跨帧身份**：裸 `EventId` 只在单回合内唯一，跨回合用 `(RoundNumber, EventId)`。
**验收**：783/783；Godot 表现层构建 0/0；StateVersion 12 / CoreVersion 13 不变。
**边界**：09A 计时尚未接入内核时钟与 Time Over（09B），暂只能由 KO/DoubleKO 结束比赛。

### 阶段 08 最终专项补修（2026-11-08）跨系统边界（D100–D103）—— 阶段 08 最终结项

基线 `6396cf2b83328c720493fcd441c6ed101d8b84d0`（HEAD = origin/main，工作区干净，722 项）。
四项疑点**全部真实复现**：P1-A 三条中断路径均抛 `角色 0 处于非动作状态 Hitstun / AirHitstun /
Knockdown 但携带投掷物生成掩码 1`；P1-B 冻结方 0→−2 / 镜像 0→+2 / 墙角 580→578；
P2-A 首帧相杀 `AttackActive` 期望 2 实际 0；P2-B 防御 `HitstopRemainingFrames` 期望 3 实际 0、
Blockstun 提前 3 帧结束。修复前 38 项专项测试 **21 失败 / 17 通过**。

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Simulation/BattleSimulation.cs` | **D100** 新增 `NormalizeSpawnMask`（结算末端按攻击实例核账）；**D101** `ApplySeparation` 增加 `frozenThisFrame` 固定锚点分支；**D102** 两份结算前快照移到 `ApplyStrikeClash` 之前；**D103** 新增 `ApplyRemoteHitstop`，命中/防御分支共用 |
| `tests/BattleCore.Tests/Stage08EdgeCaseTests.cs` | **新增 16 项**：P1-A 三条中断 / 实例生命周期 / 实体独立存活 / 重放；P1-B 冻结与 D73 的 8 个场景 |
| `tests/BattleCore.Tests/Stage08EventTests.cs` | **新增 22 项**（含 0/1/3/8 帧 Theory）：P2-A 相杀事件、P2-B 防御停顿、场景 A–F |
| `tests/BattleCore.Tests/Stage08AcceptanceTests.cs` | **新增 3 项**：不同渲染帧率、`StepExact`/`Advance`、10000 帧确定性长跑 |
| `docs/ARCHITECTURE.md` / `PROGRESS.md` / `AGENT_HANDOFF.md` | 新增 D100–D103、K60–K63、本轮验收记录 |

**StateVersion 12 / CoreVersion 13 不变**（快照格式未变）。**变异验证 4/4 捕获**，恢复后逐字节
校验 `RESTORED=True`。**验收**：Debug/Release **763/763**、四构建 0/0、Godot 无头导入 `[ DONE ]`、
Godot 图形运行 `shots/p08fix_projectile_block.png` / `p08fix_block_hitstop.png`（启动期 1 条帧积压
警告，非错误）。原有 722 项零改动零跳过，无重大回归。**阶段 08 正式结项，阶段 09 可启动
（须主人另下指令）**。

### 阶段 08D（2026-11-08）飞行道具（D99）—— 阶段 08 结项

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/ProjectileDefinition.cs` | **新增**：类型 ID / 命中载荷（复用 `AttackDefinition`）/ 速度 / 寿命 / 同类型上限 / 出生帧 |
| `core/BattleCore/State/ProjectileState.cs` | **新增**：权威实体（Id/Owner/Type/SourceMove/位置/速度/寿命）+ `Validate` |
| `core/BattleCore/State/BattleState.cs` | 新增 `Projectiles`（只读复制）与 `NextProjectileId`（单调分配、越界拒绝） |
| `core/BattleCore/Combat/MoveDefinition.cs` | 新增 `Projectiles`（出生帧须在 Active 内、类型 ID 唯一） |
| `core/BattleCore/State/FighterState.cs` | 新增 `ProjectileSpawnMask`（每次发动只生成一次；非动作状态必须为 0） |
| `core/BattleCore/Simulation/BattleEvent.cs` | 新增 `ProjectileHit`(13) / `ProjectileBlocked`(14) / `ProjectileClash`(15) |
| `core/BattleCore/Simulation/BattleSimulation.cs` | `StepProjectiles`：运动/寿命/越界 → P×P 对撞 → P×F 命中/防御 → 生成；终局冻结保留实体 |
| `core/BattleCore/Combat/DemoRoster.cs` | 双方新增 `5C`（轻脚键 → Fireball：速度 6 / 寿命 90 / 伤害 40 / 停顿 4） |
| `core/BattleCore/BattleCoreInfo.cs` / `State/BattleState.cs` | StateVersion 11 → 12、CoreVersion 12 → 13 |
| `scripts/DebugBoxDrawer.cs` / `BattleScene.cs` | 绘制投掷物碰撞盒（橙色）+ HUD `Projectiles:` 行 |
| `tests/BattleCore.Tests/ProjectileTests.cs` | **新增 24 项** |

**验收**：722/722；四构建 0/0；图形 `shots/p08d_projectile_flight.png` / `p08d_projectile_hit.png` /
`p08d_projectile_clash.png`；10000 帧确定性长跑与中间快照重放均通过。

### 阶段 08C（2026-11-08）攻击相杀（D98）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/HitDetection.cs` | `FighterBoxes.HitboxesOverlap`：两侧攻击框逐对正面积重叠判定（D76） |
| `core/BattleCore/Simulation/BattleEvent.cs` | 新增 `StrikeClash`(12) |
| `core/BattleCore/Simulation/BattleSimulation.cs` | 第 6a 阶段相杀判定（重叠 + 双方都没命中）；`ApplyStrikeClash` 让双方进入本招式 Recovery 并施加停顿；相杀同时打断投技；事件发射 |
| `core/BattleCore/BattleCoreInfo.cs` | CoreVersion 11 → 12（**StateVersion 不变**：快照格式未变） |
| `tests/BattleCore.Tests/StrikeClashTests.cs` | **新增 15 项** |

**验收**：698/698；四构建 0/0；图形 `shots/p08c_strike_clash.png`。
**变异验证**：去掉「双方都没命中」条件 → 2 项失败（已恢复）。

### 阶段 08B（2026-11-08）地面投技（D97）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/ThrowDefinition.cs` | **新增**：投技数据（范围 / 生效窗口 / 伤害 / 倒地·起身 / 平移 / 停顿 / 可投类别）+ `AllowsTarget` 状态归类 |
| `core/BattleCore/Combat/MoveDefinition.cs` | 新增 `Throws`（窗口须在 Active 内、同一招式内 ThrowId 唯一） |
| `core/BattleCore/State/FighterState.cs` | 新增 `LastThrowStartFrame`（被投实例去重记录） |
| `core/BattleCore/Simulation/BattleEvent.cs` | 新增 `ThrowAttempt`(9) / `ThrowHit`(10) / `ThrowClash`(11) |
| `core/BattleCore/Simulation/BattleSimulation.cs` | 结算前采集投技尝试；第 6b 阶段仲裁（打击打断投技 / 互投冲突 / 成功）；成功后扣血 + Knockdown + 位移钳制 + 停顿；事件发射 |
| `core/BattleCore/Combat/DemoRoster.cs` | 双方新增 `5D`（重脚键 → StandingThrow，范围 70 / 伤害 60 / 倒地 12 / 起身 8 / 平移 20 / 停顿 6） |
| `core/BattleCore/BattleCoreInfo.cs` / `State/BattleState.cs` | CoreVersion/StateVersion 10 → 11 |
| `tests/BattleCore.Tests/ThrowTests.cs` | **新增 20 项** |

**验收**：683/683；四构建 0/0；图形 `shots/p08b_throw_hit.png` / `p08b_throw_clash.png`。
**变异验证**：互投改成「P1 固定胜出」→ `MutualThrows_SameFrame_ClashWithoutDamage` 失败（已恢复）。

### 阶段 08A（2026-11-08）命中停顿 Hitstop 与动作有效时间（D96）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/AttackDefinition.cs` | 新增 `HitstopFrames`（0..`MaxHitstopFrames`=30，构造期校验） |
| `core/BattleCore/State/FighterState.cs` | 新增 `MoveElapsedFrames`（动作有效经过帧数）与 `HitstopRemainingFrames`，含不变式 |
| `core/BattleCore/Combat/FighterStateMachine.cs` | `Tick`/`FighterActionTick` 携带并返回动作经过帧数；取消窗口改用它；`IsInCancelWindow` 去掉 frame 参数 |
| `core/BattleCore/Simulation/BattleSimulation.cs` | 冻结分支（只推进识别）；`frozenThisFrame` 让 `AttackActive` 快照跳过冻结帧；结算写入双方停顿（取最大值）；中断/换招清空动作时间 |
| `core/BattleCore/Combat/DemoRoster.cs` | 演示 5A 配置 `hitstopFrames: 4` |
| `core/BattleCore/BattleCoreInfo.cs` / `State/BattleState.cs` | CoreVersion/StateVersion 9 → 10 |
| `scripts/BattleScene.cs` | HUD 显示 `HITSTOP(n)`；取消行改用 `MoveElapsedFrames` |
| `tests/BattleCore.Tests/HitstopTests.cs` | **新增 17 项** |
| `tests/BattleCore.Tests/HitDetectionTests.cs`、`CombatEventTests.cs` | 4 条时序断言按新规则更新（详见 PROGRESS 08A 表格） |

**验收**：663/663；四构建 0/0；图形 `shots/p08a_hitstop_hit.png` / `p08a_hitstop_block.png`。
**变异验证**：把取消窗口改回 `frame − moveStartedFrame` → `CancelWindow_SurvivesHitstop` 失败（已恢复）。

### 阶段 07 最终专项补修（2026-11-07）空中受击推挤 / 防御击退摩擦（D94/D95）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/FighterLogicState.cs` | **新增 `IsAirborneLike()`**（= `Airborne \| AirHitstun`）：空中/地面资格的唯一判定；XML 文档明确「不能改用 PositionY 判断」 |
| `core/BattleCore/Simulation/BattleSimulation.cs` | `bothGroundAtFrameStart` 与 `ApplySeparation` 早退改用 `IsAirborneLike()`；`ResolveSettlement` 的 `defenderAirborne` 复用同一判定（消除重复状态列表）；`ApplySeparation` 文档补充 D94 |
| `core/BattleCore/Combat/AttackDefinition.cs` | 构造期校验改为「命中击退 **或** 防御击退 > 0 就必须有正摩擦」；`groundKnockbackFriction` / `GroundKnockbackFriction` 文档明确为**通用**摩擦（D95） |
| `tests/BattleCore.Tests/AirSeparationTests.cs` | **新增 12 项** |
| `tests/BattleCore.Tests/BlockKnockbackTests.cs` | **新增 13 项** |

**修复前实测**：AirHitstun 与地面角色重叠会被推成 −15/45（期望 0/30）；越身候选 15 被回投成 −22.5
（镜像 22.5）；落地建序 35/−25 变成 −25/35。`groundKnockback:0, blockKnockback:4, friction:0`
构造通过，真实 `Step` 抛 `角色 1 处于 Blockstun，击退速度 4 与摩擦 0 必须同时为零或同时非零`。

**验收**：646/646（Debug/Release）；四构建 0/0；无头导入 `[ DONE ]`；
图形 `shots/p07fix_air_cross.png` / `p07fix_air_landing.png` / `p07fix_block_knockback.png` /
`p07fix_block_decay_done.png` / `p07fix_wall_corner.png` / `p07fix_jump.png`。
**变异验证**：回退两处判断 → 7 项失败；回退构造校验 → 1 项失败（均已恢复）。
**无 StateVersion/CoreVersion 变更**（只是判定与构造校验，快照格式不变）。

### 阶段 07A（2026-11-07）KO 裁决与基础回合终局（D89）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/State/RoundState.cs` | **新增**：`RoundPhase` / `RoundOutcome` / `RoundState`（Phase+Outcome+Winner，`Validate` 三字段自洽、`FromFinalHealth` 唯一判定入口、`Finish` 只允许一次） |
| `core/BattleCore/State/BattleState.cs` | 新增 `Round`（构造参数可选，默认 InProgress）；`StateVersion` 默认 6 → 7 |
| `core/BattleCore/Simulation/BattleSimulation.cs` | **终局冻结分支**（帧号前进、角色/回合/事件不变）；结算后 `RoundState.FromFinalHealth`；事件增加 KO/RoundEnded；流水线文档更新 |
| `core/BattleCore/Simulation/BattleEvent.cs` | 新增 `Knockout`(6) / `DoubleKnockout`(7) / `RoundEnded`(8) 及语义文档 |
| `core/BattleCore/BattleCoreInfo.cs` | `CoreVersion` 6 → 7 |
| `scripts/BattleScene.cs` | 终局横幅 `Result`（P1 WIN / P2 WIN / DOUBLE KO，只读 `RoundState`）、HUD `Round:` 行、F5 重开（重建会话+输入缓冲）、`--hp=` 调试验收参数 |
| `scenes/Battle.tscn` | 新增 `Result` 横幅 Label；HUD 模板加 `Round:` 行 |
| `tests/BattleCore.Tests/RoundResolutionTests.cs` | **新增 17 项** |

**验收**：583/583；四构建 0/0；图形运行三张终局横幅（P1 WIN / P2 WIN / DOUBLE KO）。
**注意**：终局后 `Step` 仍推进帧号（冻结语义），不要据此认为回合可继续；重开必须新建 `BattleSession`。

### 阶段 06 最终收尾（2026-11-07）AttackActive 负载完整性 / 攻击框只读封装（D87–D88）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Simulation/BattleSimulation.cs` | **D87**：`CollectAttackActive` 返回 `AttackActiveSnapshot(bool IsActive, string? MoveId)[]`（结算前快照，含招式身份）；`CollectEvents` 改读快照而非 `fighters[i].MoveId`；`Add()` 增加不变式「AttackActive 必须有非空 MoveId」 |
| `core/BattleCore/Combat/HitDetection.cs` | **D88**：`GetActiveHitboxesWithIndex` 非空结果改 `boxes.AsReadOnly()`（此前直接返回 `List`，可强转后 `Clear()`）；空结果仍共享 `Array.Empty` |
| `tests/BattleCore.Tests/CombatEventTests.cs` | **新增 5 项**（双方不同招式互中保留各自 MoveId、单方生效被打断仍保留、未被打断仍保留、第 2 个 Active 帧不重复、重放逐位一致）+ 2 处既有测试补负载断言（AttackActive / Blocked / BlockstunStarted 的 MoveId） |
| `tests/BattleCore.Tests/HitDetectionTests.cs` | **新增 3 项**（非空结果只读：强转/泛型与非泛型写操作全部拒绝且内容逐位不变；空结果共享实例；多框顺序 + 原始 AttackIndex + 与几何视图一致） |
| `tests/BattleCore.Tests/MultiAttackContactTests.cs` | 错开窗口用例补 AttackActive MoveId 断言 |

**复现**：双方不同招式同帧互中时两个 AttackActive 的 MoveId 均为 **null**（修复前）；
`GetActiveHitboxesWithIndex` 非空结果可强转 `List<ActiveHitbox>` 并 `Clear()` 成功（修复前）。
**验收**：566/566（Debug/Release）；四构建 0/0；无头导入 `[ DONE ]`；图形截图
`shots/p06final_hit_verify.png` 与上一轮 **md5 逐位相同**（逻辑 119 / HP 970 / Hitstun(12) / id=1890）。
既有 558 项无一删除或削弱。

### 阶段 06 专项补修（2026-11-07）多攻击框序号 / 实扣伤害 / 事件契约（D84–D86）

**这一轮是「独立交接复核」**：新 Agent 不采信 06A–06C 报告，先跑基线（540/540 属实），
再逐文件审查并在**先写失败复现**后修复。缺陷与复现见 `PROGRESS.md` 同名章节。

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/HitDetection.cs` | **D84**：新增 `ActiveHitbox(FixedRect Box, int AttackIndex)` + `FighterBoxes.GetActiveHitboxesWithIndex`；`GetActiveHitboxes` 退化为几何视图（调试绘制 API 不变）；`HitDetection.Collect` 改用<b>原始序号</b>（此前用过滤后下标） |
| `core/BattleCore/Simulation/BattleSimulation.cs` | **D85**：结算用 `Health前 − Health后` 覆盖 `CombatSettlement.Damage`，`Hit.Amount` 直接取该值。**D86**：新增 `CollectAttackActive`，在 `ApplyCombatSettlement` **之前**取结算前视图（该函数原地改写数组）；`CollectEvents` 改为消费布尔标记；`Add` 增加帧号上限检查 |
| `core/BattleCore/Simulation/BattleEvent.cs` | **D86**：新增 `MaxFrameForEventIds = int.MaxValue / MaxEventsPerFrame`（134,217,727）；AttackActive 文档改为「本帧曾进入生效状态、每次发动一次」 |
| `tests/BattleCore.Tests/MultiAttackContactTests.cs` | **新增 8 项**（原始序号、两帧各自结算、镜像、Low/High 防御表、同帧双框优先级、错开窗口只发一次 AttackActive） |
| `tests/BattleCore.Tests/CombatEventTests.cs` | **新增 10 项**（实扣伤害 5 组 Theory、防御无 Hit、互中各自实扣、同帧互中两个 AttackActive、Step 失败零事件、EventId 越界显式失败） |

**验收**：558/558（Debug/Release）；四构建 0/0；无头导入 `[ DONE ]`；图形运行
`shots/p06fix_hit_verify.png`（`HP 970` + `Hitstun(12)` + `Event ... (id=1890)` = 118×16+2）。
**未改**：EventId 仍 `int`（25.9 天余量，升级 long 需整体评估）；D83 提交时序本来就对，
只补测试固定。既有 540 项无一删除或削弱。

### 阶段 06C（2026-11-07）攻击实例去重、确定性事件流（D81–D83）—— 阶段 06 结项

| 文件 | 变更 |
|---|---|
| `core/BattleCore/State/FighterState.cs` | **D81**：新增 `MoveStartedFrame`（动作实例身份，消费同帧赋值）+ `LastHitAttackStartFrame`（被击者已结算记录）；Validate：动作中 ≥ 0、非动作 −1 |
| `core/BattleCore/Combat/FighterStateMachine.cs` | 消费同帧赋发动帧；动作阶段间携带；`FighterActionTick.MoveStartedFrame` |
| `core/BattleCore/Simulation/BattleSimulation.cs` | **D81 去重**：结算前比对「攻击者发动帧 vs 被击者记录」，同实例跳过（被防御也算已结算）；命中/防御写入记录、中断清空发动帧。**D82 事件**：`CollectEvents`（MoveStarted → AttackActive → 逐被击者 Hit/Blocked + 硬直开始，EventId = Frame×16+序号，上限 16 显式失败） |
| `core/BattleCore/Simulation/BattleEvent.cs` | **新增**：`BattleEventType` + `BattleEvent`（不可变值类型） |
| `core/BattleCore/Simulation/BattleStepResult.cs` | 新增 `Events`（只读包装） |
| `core/BattleCore/Simulation/BattleSession.cs` | **D83**：新增 `eventsCommitted` 观察者（frameCommitted 后、同一 try/catch，Faulted 语义一致）；Advance/StepExact 捕获 Step 结果投递事件 |
| `core/BattleCore/Combat/HitDetection.cs` | Contacts 只读包装（D61 先例） |
| `core/BattleCore/State/BattleState.cs` / `BattleCoreInfo.cs` | StateVersion/CoreVersion 5 → 6 |
| `scripts/BattleScene.cs` + `Battle.tscn` | HUD 事件行（最近一帧事件：类型/双方/招式/数值/EventId） |
| `tests/BattleCore.Tests/CombatEventTests.cs` | **新增 12 项**（去重 4、事件 4、会话 3、长跑 1） |

**验收**：540/540；四构建 0/0；无头导入 `[ DONE ]`；图形运行命中帧事件行
（`Event: HitstunStarted P1→P2 StandLightPunch 12 (id=1730)`，EventId 公式一致）、
单次命中（970）、防御不掉血（1000 + Blockstun）。
**注意**：多帧攻击的重复结算由 D81 去重消除——06B 时代的「Blockstun 穿透」与「多帧双扣」已不复存在。

### 阶段 06B（2026-11-07）命中、伤害、防御与硬直（D77–D80）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/FighterLogicState.cs` | 新增 `Hitstun=7`/`Blockstun=8` + 转换图 |
| `core/BattleCore/State/FighterState.cs` | 新增 `StunRemainingFrames`；Validate：硬直状态必须 ≥ 1、其他状态必须 0 |
| `core/BattleCore/Combat/AttackDefinition.cs` | 新增 `Damage`/`HitstunFrames`/`BlockstunFrames`（构造期校验） |
| `core/BattleCore/Combat/FighterStateMachine.cs` | 硬直倒计时分支（归零同帧回待机更新与消费；剩余 < 1 拒绝）；`FighterActionTick.StunRemainingFrames` |
| `core/BattleCore/Simulation/BattleSimulation.cs` | **D78/D79/D80 结算**：候选 → 结算前视图 → 接触检测 → 双方并行解析（防御表 + max(0, HP−Damage)）→ 统一应用 → 朝向（硬直冻结）→ 快照；`StateVersion`/`CoreVersion` 4→5 |
| `core/BattleCore/Combat/DemoRoster.cs` | 演示招式接入伤害（5A 30/12/8 Mid、236A 50/16/10、623A 60/18/12 High、BackDraft 45/15/10、Sweep 40/14/10 Low） |
| `scripts/BattleScene.cs` + `Battle.tscn` | HUD 增加 `HP: x/y` 行与硬直剩余帧显示（`Hitstun(n)`），面板 400 高 |
| `tests/BattleCore.Tests/CombatSettlementTests.cs` | **新增 19 项**（命中/防御/高度表/互中/中断/边界/完整链路） |

**验收**：528/528；四构建 0/0；图形运行命中（940 + Hitstun）与防御（1000 + Blockstun(8)）截图命中。
**注意**：Blockstun 中不能再防御（既有设计）→ 多帧攻击在 06B 会穿透防御/重复扣血——**06C 攻击实例去重消除**。

### 阶段 06A（2026-11-07）确定性 AABB 攻击判定（D76）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/FixedRect.cs` | **新增**：AABB（MinX/MaxX/MinY/MaxY 全定点），构造期拒绝零/负宽高；`Overlaps` = 正面积重叠（边接触不算，无 epsilon） |
| `core/BattleCore/Combat/AttackHeight.cs` | **新增**：High/Mid/Low（06B 防御表；数据显式配置，不由 Hitbox Y 推断） |
| `core/BattleCore/Combat/AttackDefinition.cs` | **新增**：攻击框几何（前向/向上偏移 + 半宽高）+ Active 内生效帧范围（`int.MaxValue` 哨兵 = 至末帧）+ 高度 |
| `core/BattleCore/Combat/MoveDefinition.cs` | 新增 `Attacks` 列表（可空 = 无攻击招式）；范围超出 ActiveFrames 构造期失败 |
| `core/BattleCore/Combat/HitDetection.cs` | **新增**：`FighterBoxes`（Hurtbox 姿态查询 / Pushbox 查询 / Active 攻击框查询）+ `HitDetection.Detect`（确定性接触候选；不结算） |
| `core/BattleCore/Simulation/BattleStepResult.cs` | 新增 `Contacts`（只读接触候选） |
| `core/BattleCore/Simulation/BattleSimulation.cs` | Step 末尾基于最终候选位置做接触检测 |
| `core/BattleCore/Combat/DemoRoster.cs` | 演示招式接入攻击框（5A/236A/623A/BackDraft/Sweep，Mid/High/Low 齐备） |
| `scripts/DebugBoxDrawer.cs` | **新增**：顶层判定框调试节点（Hitbox 红/Hurtbox 蓝/Pushbox 绿轮廓；几何全部来自权威查询） |
| `scripts/BattleScene.cs` | F2 调试开关；刷新转发给 DebugBoxDrawer |
| `tests/BattleCore.Tests/FixedRectTests.cs` 等 | **新增 24 项**（几何 6 + 判定框 18） |

**验收**：509/509；四构建 0/0；无头导入 `[ DONE ]`；图形运行攻击框 Active 可见、
Recovery 无框（`shots/p06a_hitbox_active.png` / `shots/p06a_recovery_nobox.png`）。
**注意**：BattleScene 自身 `_Draw` 会被不透明 Background 子节点遮挡——调试绘制必须在
顶层子节点（`DebugBoxDrawer`）进行。

### 阶段 05 最终专项补修（2026-11-07）推挤统一求解 / 防穿越 / GroundY / JumpKind（D73–D75）—— 阶段 05 结项

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Simulation/BattleSimulation.cs` | **D73**：`ApplySeparation` 重写为统一求解——① 帧开始双方都在地面 → 以帧开始顺序为约束（**禁止地面角色单帧交换左右**；高速相向不再穿越）；涉及空中（越身/落地帧）以候选顺序为准（越身合法，新地面顺序落地帧建立）；② 对称分配缺口 + **墙角残差再分配**（触墙方无法承担的份额由仍有墙余量的一方承担：贴墙 640 时对方收敛到 **580**，废除旧 582/640 残留）；③ 奇数原始单位余数显式归 P1；闭式求解无迭代无震荡 |
| `core/BattleCore/Simulation/StageDefinition.cs` | **D74**：构造期拒绝任何非零 `GroundY`（当前场地模型只支持 Y=0 平地；正/负/分数全部 `ArgumentException`） |
| `core/BattleCore/State/FighterState.cs` | **D75**：`Validate` 增加 `Enum.IsDefined(JumpKind)`——未定义跳跃类型（如 999/-1）任何状态拒绝，消息含具体非法值 |
| `tests/BattleCore.Tests/GroundCrossingTests.cs` | **新增 9 项**：32/32 相向不穿越（回投到 ∓30）、32 冲静止者、32v1 精确对半、镜像、百帧无震荡、动作中被冲不穿越、越身合法且落地建序保持、贴墙高速单帧求解、双跑一致 |
| `tests/BattleCore.Tests/StageBoundaryTests.cs` | **新增 9 项 / 更正 1 项**：右墙 580/640（旧断言 582/640 是把求解缺陷固定为预期，已更正）、左墙镜像、双方同推右/左墙、精确间距不动、1 raw 缺口精确消除、贴墙落地残差归落地者、GroundY 拒绝（10/−10/0.5）与默认合法 |
| `tests/BattleCore.Tests/JumpTests.cs` | **新增 7 项**：JumpKind 未定义值（Airborne+999/−1、地面三态+999）Validate 拒绝、BattleState 构造门拒绝 |

**复现证据（修复前实测 22 项失败）**：墙角 582/640（7 项）、高速穿越（6 项）、GroundY 接受非零（3 项）、
JumpKind 999 入快照（5 项）+ 1 项测试自身预期修正。
**变异验证（已还原）**：禁用墙角残差再分配 → 4/5 墙角测试失败；取消帧开始顺序约束 → 5/9 穿越测试失败。
**验收**：485/485；四构建 0 警告 0 错误；无头导入 `[ DONE ]`；图形运行六张截图
（右墙 580/640、左墙 −640/−580 ×2、相向不穿越、大跳空中 37.5、落地不连跳）全部命中。

### 阶段 05B（2026-11-07）跳跃、落地、场地边界、推挤与自动朝向（D66–D72）—— 阶段 05 结项

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Combat/JumpKind.cs` | **新增（D68）**：`JumpKind`（None/ShortHop/HighJump）+ `JumpLaunch`（起跳参数） |
| `core/BattleCore/Combat/AirborneMovement.cs` | **新增（D69）**：空中定点积分纯函数 `Integrate`（固定顺序：vy−g → 坐标 → 触地修正），落地返回 `Landed` |
| `core/BattleCore/Simulation/StageDefinition.cs` | **新增（D70）**：场地配置（MinX/MaxX/GroundY/最小间距 + `ClampX`），构造期校验 |
| `core/BattleCore/Combat/FighterLogicState.cs` | 新增 `PreJump`/`Airborne` 枚举值 + 转换图文档 |
| `core/BattleCore/Combat/MovementDefinition.cs` | **D66**：扩展预备窗口/小跳/大跳初速/重力/水平跳速；校验「大跳 > 小跳」与上限 |
| `core/BattleCore/Combat/FighterStateMachine.cs` | **D67/D68**：起跳边沿（`upHeldLastFrame` 参数）→ PreJump；窗口归零按当帧输入锁定类型/水平方向 → Airborne + `Launch`；Airborne 原样保持；`FighterActionTick.Launch` 字段 |
| `core/BattleCore/State/FighterState.cs` | **D68/D69**：新增 `VelocityX/VelocityY/JumpKind/UpHeldLastFrame`；Validate 新不变式（空中 Y>0 + 跳跃类型；地面贴地零速无类型；PreJump 剩余 ≥ 1） |
| `core/BattleCore/Simulation/BattleSimulation.cs` | 权威流水线重构：逐角色候选（识别→状态机→运动）→ 边界钳制 → 双人推挤（D71：对称分配/平局 P1 左 P2 右/墙优先）→ 帧末自动朝向（D72）→ 全新快照；接受 `StageDefinition` |
| `core/BattleCore/State/BattleState.cs` / `BattleCoreInfo.cs` | StateVersion / CoreVersion 3 → 4 |
| `core/BattleCore/Combat/DemoRoster.cs` | Kai/Rei 各自跳跃参数（预备 3/4 帧，初速 4.0/3.5 与 6.5/6.0 等） |
| `scripts/BattleScene.cs` | HUD 增加双人 `Vel (vx, vy) Jump: <类型>` 行（只读权威数据） |
| `scenes/Battle.tscn` | HUD 面板 300 → 350 高，初始文本 13 行 |
| `tests/BattleCore.Tests/JumpTests.cs` | **新增 23 项**：PreJump 逐帧、小跳/大跳轨迹逐值（14/39 最高点、17/27 落地帧）、分类边界、四向跳、空中无控制、防连跳、再起跳、动作期间不起跳、空中不消费/次帧消费、Validate 不变量、配置校验 |
| `tests/BattleCore.Tests/StageBoundaryTests.cs` | **新增 12 项**：左右墙、空中钳制、相向推挤蠕动、靠墙收敛（582/640）、同位平局、落地冲突、越身朝向、等距不抖动、镜像对称 |
| `tests/BattleCore.Tests/MovementDeterminismTests.cs` | **新增 8 项**：双跑一致、中间快照续跑（含速度/跳跃字段）、Advance vs StepExact、60/144/240 FPS 一致、暂停冻结、10000 帧长跑、推挤顺序公平性 |
| 既有测试更新（5 处，均为 05B 语义变化的合理结果） | `GroundMovementTests`：长跑改宽场地+背向行走（原前提「无边界」已不成立）、镜像相遇 ±30（推挤截停）、MovementDefinition 构造补参；`FighterStateValidationTests`：`(5)`→`(7)`（PreJump=5 已合法）；`FighterStateMachineTests`：Up+Down → 「边沿起跳 / 持住站立」双断言 |

**验收**：460/460（418 基线全部保留）；四构建 0 警告 0 错误；无头导入 `[ DONE ]`；
图形运行四张截图全部命中解析值（小跳 13.5 / 大跳 37.5 / 落地防连跳 / 推挤 582+640）。

### 阶段 05A（2026-11-07）Q16.16 定点数与确定性地面运动（D63–D65）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Numerics/FixedPoint.cs` | **新增（D63）**：Q16.16 定点数（`long` 原始值，Scale = 65536）。加减 `checked`、乘除 `Int128` 中间结果、取整统一向零截断、溢出抛 `OverflowException`、除零抛 `DivideByZeroException`；`int` 隐式转换 = 世界单位；`ToIntTruncated` 只读整数视图；`ToDouble` 仅供显示 |
| `core/BattleCore/Combat/MovementDefinition.cs` | **新增（D64）**：角色运动配置（前/后步行速度大小，> 0 且 ≤ 32 单位/帧校验；默认 2.0/1.5） |
| `core/BattleCore/Combat/GroundMovement.cs` | **新增（D65）**：地面运动纯函数 `StepX`——仅站立待机移动，前后 → 世界 ±，收招同帧恢复步行 |
| `core/BattleCore/State/FighterState.cs` | **D63**：`PositionX/PositionY` 升级为 `FixedPoint` 世界坐标；新增 `PositionXUnits/PositionYUnits` 整数视图；旧命名参数调用点语义不变 |
| `core/BattleCore/Combat/FighterDefinition.cs` | **D64**：新增可选 `movement` 参数（null → 默认配置），`Movement` 恒非 null |
| `core/BattleCore/Combat/DemoRoster.cs` | Kai 前 2.0/后 1.5、Rei 前 1.75/后 1.25 单位/帧（双人数据刻意不同） |
| `core/BattleCore/Simulation/BattleSimulation.cs` | Step 内第 3 步接入地面运动（按 tick 后状态门槛），位置写入新快照 |
| `core/BattleCore/State/BattleState.cs` / `BattleCoreInfo.cs` | StateVersion / CoreVersion 2 → 3（格式边界标记） |
| `scripts/BattleScene.cs` | 显示转换改为定点 → 浮点 + 世界 Y 翻转（`groundY - worldY`）；HUD 新增 P1/P2 Pos 两行（只读权威坐标） |
| `scenes/Battle.tscn` | HUD 面板 264 → 300 高，初始文本 11 行 |
| `tests/BattleCore.Tests/FixedPointTests.cs` | **新增 44 项**：正负转换、分数精确表示、向零截断 pinned、checked 溢出、128 位乘除、舍入边界确定性、累计无漂移、哈希/相等 |
| `tests/BattleCore.Tests/GroundMovementTests.cs` | **新增 31 项**：前后 1/10/60 帧 pinned、镜像反对称、SOCD、蹲下/动作阻挡与恢复、暂停/丢弃预算无位移、Advance vs StepExact、中间快照续跑、3600 帧长跑、配置校验 |

**验收**：418/418（343 基线全部保留）；双构建 0 警告 0 错误；无头导入 `[ DONE ]`；
图形运行三张截图：前进 `(138, 0)`、后退 `(-313.5, 0)`（定点小数逐位命中）、
蹲下 `(-120, 0)` 冻结。**注意（K32）**：Godot 运行时直接加载 `.godot/mono/temp/bin/Debug`
的旧程序集——改代码后必须先 `dotnet build NewKOF.csproj`（Debug）再截图验收，
否则会看到旧行为。

### 阶段 04 最终补修（2026-11-07）快照不可变性 / 非法状态校验（D61/D62）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Commands/RecognitionState.cs` | **D61**：五个公开集合（Directions/Presses/Buffer/ConsumedEndFrames/ChargePendings）在构造点包装为单实例 `ReadOnlyCollection<T>`——修复「`IReadOnlyList` 只是接口视图、底层 List/数组可被强转修改」的权威快照完整性缺陷；内部可变 List 构造流程保留，只在快照落定点包装一次；`Empty` 同样包装（共享安全） |
| `core/BattleCore/State/FighterState.cs` | **D62**：`Validate` 首项用 `Enum.IsDefined` 拒绝未定义 `FighterLogicState`（错误消息含具体非法值），无论其他字段是什么 |
| `core/BattleCore/Combat/FighterStateMachine.cs` | **D62**：`Tick` 入口独立校验未定义状态（不依赖构造代为校验，不被静默「修正」为待机） |
| `tests/BattleCore.Tests/SnapshotImmutabilityTests.cs` | **新增 6 项**：五集合强转/只读接口/内容保持断言、Empty 共享安全、WithResultConsumed 新旧互不污染、旧快照修改尝试后重放仍确定、1000 帧双人隔离、哈希一致且稳定 |
| `tests/BattleCore.Tests/FighterStateValidationTests.cs` | **新增 11 项**：`(999)/(-1)/(5)/(100)` 拒绝含具体值、带 MoveId 字段仍拒绝、BattleState 构造期拒绝、Tick 直接拒绝且不静默修正、合法五态校验与推进、负帧数保持 |

**修复前失败复现**：17 项新测试中 **15 项失败**（P1 五项：Directions 可强转 `List` 被
`Clear()` 等；P2 十项：`(999)` 静默通过构造与推进）。修复后 **343/343 通过**。

### 阶段 04（2026-11-07）角色状态机与招式系统 —— 结项

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Commands/RecognitionState.cs` | **新增（D55）**：不可变的单玩家识别快照（方向历史/按键边沿/蓄力挂起/结果缓冲/消费标记）+ 纯函数 `Advance`——识别规则与 03B 完全一致（含 D54 下界），数据结构改为写时复制；结构化相等支撑跨实例确定性比较 |
| `core/BattleCore/Commands/CommandRecognizer.cs` | 重写为 `RecognitionState` 的双玩家门面（公共 API 不变，267 项既有测试不动地通过） |
| `core/BattleCore/Commands/CommandDefinition.cs` | **D56**：空方向序列 + 攻击键 = 裸按键指令（仅边沿当帧触发）；空 + 无按键仍拒绝 |
| `core/BattleCore/Combat/FighterLogicState.cs` | **新增（D58）**：Standing/Crouching/Startup/Active/Recovery 枚举 + `MoveAllowedStates` |
| `core/BattleCore/Combat/MoveDefinition.cs` | **新增（D59）**：招式定义（MoveId/CommandId/三阶段帧数/允许发动状态），阶段帧数 ≥ 1 校验 |
| `core/BattleCore/Combat/FighterDefinition.cs` | **新增（D59）**：角色专属指令表 + 招式表，构造期校验（重复 ID/未知指令）+ 防御复制 |
| `core/BattleCore/Combat/FightRoster.cs` | **新增（D59）**：双方角色配置（`CreateEmpty` 保持 01–03 默认行为） |
| `core/BattleCore/Combat/DemoRoster.cs` | **新增**：演示角色 Kai/Rei（同 236A 指令 → 不同招式不同帧数；Kai 有裸按键 5A） |
| `core/BattleCore/Combat/FighterStateMachine.cs` | **新增（D58/D60）**：集中纯函数 `Tick`：阶段推进 → 待机更新（B9）→ 消费（FIFO、每结果一次、失败保留） |
| `core/BattleCore/State/FighterState.cs` | **D57**：新增 LogicState/MoveId/PhaseRemainingFrames/Recognition；Validate 强制不变式 |
| `core/BattleCore/State/BattleState.cs` | `CreateDefault` 版本默认 2（D57） |
| `core/BattleCore/Simulation/BattleSimulation.cs` | **D55/D58**：Step 内完成「识别 → 消费 → 状态机推进」（零帧延迟）；接受 `FightRoster` |
| `core/BattleCore/Simulation/BattleSession.cs` | 新增可选 `simulation` 参数（观察者与 Faulted 机制不变） |
| `core/BattleCore/BattleCoreInfo.cs` | CoreVersion 1 → 2 |
| `scripts/BattleScene.cs` | 移除表现层识别器；HUD 九行只读权威状态（State/Move 行新增）；会话改传演示配置 |
| `scenes/Battle.tscn` | HUD 面板扩到 330×264 容纳九行 |
| `tests/BattleCore.Tests/…` | 新增 4 个测试文件 59 项（配置 19/状态机 13/消费 15/集成 12）；`BattleSimulationTests` 反修改断言按 D55 语义更新；`CommandRecognitionTests` 空序列校验按 D56 细化 |

**验收**：326/326；双工程 0 警告 0 错误；无头导入 `[ DONE ]`；图形运行六张截图
（Standing / Crouching+独立 / 5A Startup→Recovery→按住不重复回 Standing / 236A→FireballPrototype），
HUD 全部只读权威状态且与注入日志的推演时间线逐帧吻合。

### 03B 蓄力边界最终补修（2026-11-07）释放后旧方向借用（D54）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Commands/CommandRecognizer.cs` | 蓄力匹配补下界约束 `endFrame < ReleasedAtFrame → continue`（D54）：尾段必须属于本次释放之后，释放前的旧方向条目不得被借用 |
| `tests/BattleCore.Tests/ChargeStaleTailTests.cs` | **新增 10 项**：最小复现（修复前失败）、不足不补、迟按不复活、同帧完成、窗口 1/2/3/4 边界（含旧条目历史）、P1/P2 独立、换边尾段归属 |

**复现证据**：修复前 10 项中 2 项失败（旧 Forward(0) 满足 `0−2=−2 ≤ 窗口` + 按键容差恰好
够到旧条目 → 幽灵完成 46A）；修复后 267/267 通过。

### 阶段 03B-2 最终补修（2026-11-07）长蓄力失效 / 释放窗口 / 双重超时边界 —— 结项

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Commands/CommandRecognizer.cs` | **D51**：每条蓄力指令一个 `ChargePendingState`「释放挂起」槽位（离开蓄力方向时快照蓄力量与释放帧，与历史条目解耦）；蓄力匹配改读挂起状态（历史只需容纳尾段），`MaxSequenceFrames` 不再约束蓄力。**D52**：释放窗口检查（中立/尾段容忍、无关方向立即失效）。**D53**：产生过候选的蓄力指令挂起立即作废（防重复触发） |
| `core/BattleCore/Commands/CommandDefinition.cs` | 新增 `ChargeReleaseToleranceFrames`（默认 3，构造期校验 ≥ 0）；蓄力指令序列至少 2 元素校验；`MaxSequenceFrames` 文档改为「仅普通指令」 |
| `core/BattleCore/Commands/CommandCatalog.cs` | 新增 `DefaultChargeReleaseToleranceFrames = 3`；三条蓄力指令显式传入释放窗口 |
| `scripts/CaptureHelper.cs` | 新增 `--maxfps=` 调试参数（锁定渲染帧率，使注入时序可复现；正常启动零副作用） |
| `tests/BattleCore.Tests/ChargeCommandTests.cs` | +28 项：超长蓄力 29/30/45/60/61/120/600/3600、释放窗口 0/1/2/3/4/20 边界（46A+28B）、SOCD 中立释放、无关方向失效、不足不补、重蓄重置、防重复、独立重蓄、P1/P2、换边、按键容差不延长窗口；修正 1 项测试缺陷（`AfterIndependentRecharge` 忽略 8 帧缓冲有效期） |
| `tests/BattleCore.Tests/DoubleMotionCommandTests.cs` | +2 项：真正 40/41 帧跨度超时边界（方向完整连续、仅首尾超限） |

**修复前失败复现（实测）**：256 项中 13 项失败——长蓄力 61/120/600/3600 共 5 项
（> 60 帧被 `MaxSequenceFrames` 与 `Prune()` 双重杀死）、释放窗口 7 项（中立 1 帧即失效）、
1 项测试缺陷断言。**修复后 257/257 通过。**

**变异验证**：移除普通指令跨度判断 → 1 项失败（41 帧边界）；
移除释放窗口判断 → 5 项失败（4/20 帧边界、长释放、按键容差不得延长窗口）。均已恢复。

**Godot HUD 实测**（`--maxfps=60` 锁帧注入）：
长蓄力 80 帧 + 松开 2 帧 → `46A`（`shots/charge_long.png`）；
蓄力 40 帧 + 松开 2 帧 → `46A`（`shots/charge_release_ok.png`）；
松开 6 帧 → `-`（`shots/charge_release_expired.png`）；
`236236A` HUD 无退化（`shots/command_236236a.png`）。

**蓄力规则（最终语义，D49/D51/D52/D53）**：蓄力 = 蓄力方向（序列首元素，纯方向）
连续保持 ≥ `ChargeHoldFrames`；保持任意久不失效、内存不随时长增长、不被 `Prune()` 清除；
离开蓄力方向时进入释放挂起（快照蓄力量），窗口内容忍中立（含 SOCD 中立）与尾段方向，
无关方向立即失效；末方向须在 `释放帧 + ChargeReleaseToleranceFrames(3)` 内进入；
蓄力不足不能靠窗口补足；窗口内按回蓄力方向 → 重新计数；一次蓄力只能触发一次，
重新蓄满才能再次识别。普通/双重指令超时规则不变（首尾跨度 ≤ `MaxSequenceFrames`）。

### 阶段 03B-2（2026-11-07）蓄力与扩展指令

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Commands/CommandDefinition.cs` | 新增 `ChargeHoldFrames`（序列第一个元素蓄力保持帧数，默认 0） |
| `core/BattleCore/Commands/CommandRecognizer.cs` | `DirectionEntry` 增加 `EndFrame`；蓄力保持检查；方向不变时实时更新持续结束帧 |
| `core/BattleCore/Commands/CommandCatalog.cs` | 新增默认指令：46A / 28B / 46C（蓄力）、236236A / 214214B / 623623A（双重） |
| `tests/BattleCore.Tests/ChargeCommandTests.cs` | 新增 16 项蓄力测试 |
| `tests/BattleCore.Tests/DoubleMotionCommandTests.cs` | 新增 9 项双重方向测试 |

**蓄力规则（D49）**：蓄力 = 方向序列第一个元素连续保持 ≥ `ChargeHoldFrames` 帧；
`DirectionEntry.EndFrame` 记录持续结束帧。**蓄力只认纯方向**，斜方向是独立条目会打断保持。
默认蓄力 30 帧（0.5 秒 @60Hz）。

**双重规则（D50）**：双重指令用更长方向序列表达（如 236236A = 6 元素），复用同一冲突裁决
（优先级/长度）与手势消费；`MaxSequenceFrames` 放宽到 40 帧。双重优先级（15/25）> 单段（10/20），
长指令完成不借同一历史重复触发短指令。

**验收**：227/227 测试通过；核心与表现层 0 警告 0 错误；Godot 无头导入 `[ DONE ]`；
图形运行 HUD 实测 `P1 Command: 46A`（蓄力）与 `P1 Command: 236236A`（双重）。
变异验证：移除蓄力检查 → `ChargeBackForward_HoldNMinusOneFrames` 失败。

### 阶段 03B-1 最终补修（2026-11-07）跨末方向帧幽灵指令 / 观察者失败封闭 —— 已提交 `33444f0` 并推送

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Commands/CommandRecognizer.cs` | P1 同帧冲突裁决消费「所有合法候选」的按键边沿（D47） |
| `core/BattleCore/Simulation/BattleSession.cs` | P2 观察者异常后 `IsFaulted` 故障封闭 + `Recover()` + 拒绝未恢复继续（D48） |
| `tests/BattleCore.Tests/CommandRecognitionTests.cs` | 新增跨末方向帧幽灵指令复现/定义顺序/独立手势/不同按键 4 项 |
| `tests/BattleCore.Tests/InputIntegrityTests.cs` | 更新 1 项（Recover 语义）；新增观察者失败封闭 7 项 |

**P1 根因**：`ConsumedEndFrames` 只按「末方向帧号」锁定手势，无法抑制「末方向帧不同却
参与同一次裁决」的落败候选。623A（末方向 ↘）胜出后，236B（末方向 →）仍能借残留 B 边沿
在下一帧幽灵触发。修复：同帧收集全部合法候选，胜者与落败候选的按键边沿一次性全部消费
（D47）；不消费落败候选的方向手势，保留给独立手势。

**P2 失败封闭**：观察者（`frameCommitted`）抛异常时，战斗帧已提交但派生识别状态可能漏帧。
现改为 `Advance`/`StepExact` 在观察者调用处单独捕获，置 `IsFaulted` 后照常 `throw`（不吞异常）；
两者开头拒绝未恢复继续。只有观察者异常触发 Faulted，Step/Commit 失败不误标。
调用方恢复一致性后 `Recover()` 清障（D48）。

**验收**：202/202 测试通过；核心与表现层 0 警告 0 错误；Godot 无头导入 `[ DONE ]`。
变异验证：只消费胜者边沿 → 4 项失败。

### 阶段 03B-1 补修（2026-11-07）指令竞争 / 校验 / 连续性 / 朝向时序 —— 本地提交（未推送）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Commands/CommandRecognizer.cs` | P1 手势消费（`ConsumedEndFrames` 抑制幽灵指令）；P2 帧号严格逐帧连续 |
| `core/BattleCore/Commands/CommandDefinition.cs` | P2 构造期校验：相邻方向不同、非法枚举值、源数组复制 |
| `core/BattleCore/Simulation/BattleSession.cs` | P4 `frameCommitted` 改传「帧开始状态」（`stateBefore`） |
| `tests/BattleCore.Tests/CommandRecognitionTests.cs` | 新增幽灵指令复现、独立手势、校验、连续性、朝向时序等 11 项（26 → 37） |
| `tests/BattleCore.Tests/InputIntegrityTests.cs` | 新增观察者异常安全 3 项（24 → 27） |

**P1 根因**：同一方向手势在 `236A` 胜出后，落败的 `236B` 仍能用残留按键边沿 +
末方向在下一帧幽灵触发。修复：胜出指令的「方向序列末方向帧号」标记已消费，
后续指令不得再借该手势匹配；独立手势末方向帧号不同，互不影响。

**P4 朝向时序**：输入按「当帧开始朝向」解析，`frameCommitted` 传入 `stateBefore`
而非 `nextState`（D46）。

**验收**：191/191 测试通过；核心与表现层 0 警告 0 错误；Godot 无头导入 `[ DONE ]`；
图形运行 HUD 显示 `P1 Command: 236A`（`shots/fix_236a.png`）。
变异验证：移除手势消费 → 幽灵指令 2 项失败。

### 阶段 03B-1（2026-11-07）拳皇式基础指令识别 —— 本地提交（未推送）

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Commands/CommandDirection.cs` | 新增：相对朝向九宫格方向 |
| `core/BattleCore/Commands/CommandDefinition.cs` | 新增：指令数据（序列 / 按键 / 跨度 / 容差 / 优先级 / 时效） |
| `core/BattleCore/Commands/CommandMatch.cs` | 新增：识别结果（完成帧 / 按键帧 / 优先级 / 诊断） |
| `core/BattleCore/Commands/CommandRecognizer.cs` | 新增：方向变化压缩、边沿匹配、冲突裁决、结果缓冲 |
| `core/BattleCore/Commands/CommandCatalog.cs` | 新增：默认 236A / 623A / 214B / 66 |
| `core/BattleCore/Input/DirectionResolver.cs` | `AttackMask` → public `AttackButtons`（唯一事实来源） |
| `core/BattleCore/Simulation/BattleSession.cs` | 新增可选 `frameCommitted(input, state)` 提交后观察者 |
| `scripts/BattleScene.cs` | 接入识别器；HUD 增加 `P1/P2 Command` 两行 |
| `scenes/Battle.tscn` | HUD 面板高度 96 → 130（容纳五行） |
| `tests/BattleCore.Tests/CommandRecognitionTests.cs` | 新增 26 项 |

**规则**：方向历史按变化压缩；每个条目用**当帧朝向**解析（换边不重算历史）；
序列必须连续；末方向可在按键容差内稍早完成；超时按首尾跨度；
按键只认边沿且一次边沿最多完成一条指令；冲突裁决 = 优先级降序 → 长度降序 → ID 序数升序；
结果按逻辑帧过期（默认 8 帧）。

**验收**：173/173 测试通过；核心与表现层 0 警告 0 错误；Godot 无头导入 `[ DONE ]`；
图形运行 HUD 显示 `P1 Command: 236A` / `P1 Command: 66`
（见 `shots/command_236a.png`、`shots/command_66.png`）。
变异验证：不消费边沿 / 长度优先 / 跨度边界 / 忽略朝向 四种变异分别触发 1、1、1、4 项失败。

**已知限制**：快速双击（松开与再按落在同一逻辑帧之间）会被 `InputBuffer` 合并，
66 需要至少一个逻辑帧的中立（K19）；跳过 ↘ 的快速 236 不匹配（严格连续，K20）。

### 阶段 03A 最终补修（2026-11-07）输入与战斗状态原子提交 —— 已提交 `0bd0c6d` 并推送

**修改文件**

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Simulation/BattleSession.cs` | `Advance` / `StepExact` 改为「候选状态 → 提交输入 → 落状态 → 记账」（D36）；类文档补充异常契约 |
| `tests/BattleCore.Tests/InputIntegrityTests.cs` | 新增 `CommitFailSource` + 6 项：Commit 失败不前进（Advance/StepExact）、批中失败、失败重试、`InputBuffer.Commit` 两类校验失败无副作用 |
| `docs/ARCHITECTURE.md` | 提交职责链加「候选状态」步；新增 D36；写明 `Commit()` 失败必须无副作用的契约与适用边界 |
| `docs/PROGRESS.md` | 最终补修与结项验收 |

**修复的缺陷（P1）**：旧顺序 `CurrentState = Step(...)` → `Commit()` → `CommitStep()`，
`Commit()` 抛异常时状态已前进而计数未动，破坏 `Frame - 初始帧号 == TotalSteps`。

**复现证据（修复前实测）**：4 项用例失败，帧号分别落后于期望 ——
`Advance` 得 1（期望 0）、`StepExact` 得 1（期望 0）、批中失败得 2（期望 1）、重试得 1（期望 0）。

**验收**：147/147 测试通过；阶段 02 调度器相关 79/79；Godot 图形运行
`shots/final_03a.png` → `Logic Frame: 45 [PAUSED · F1]` / `P1: R A` / `P2: L A`
（渲染帧 80→150 逻辑帧停在 45，暂停有效）。

---

### 阶段 03A 专项补修（2026-11-07）输入一致性与调试工具 —— 已提交 `f145275`

**修改文件**

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Input/IInputSource.cs` | **新增**：两阶段输入契约 `Prepare` / `Commit` |
| `core/BattleCore/Input/InputBuffer.cs` | `History` 改 `ReadOnlyCollection` 单实例包装；默认保留 600 帧（`Capacity` / `IsHistoryTruncated` / `IsAlignedWith`）；实现 `IInputSource`；`Take()` 收为 `internal` |
| `core/BattleCore/Simulation/BattleSession.cs` | `Advance` / `StepExact` 新增 `IInputSource? inputSource`（与 `inputProvider` 互斥）；顺序改为「准备 → 模拟 → 提交输入 → 记账」；普通委托幂等契约写入 XML |
| `scripts/BattleScene.cs` | 改用 `Advance(delta, inputSource: _inputBuffer)`；新增只读 `CurrentLogicFrame` 供调试工具读取 |
| `scripts/CaptureHelper.cs` | `--key=` 改名 `--renderkey=`（旧名兼容 + 告警）；渲染帧/逻辑帧变量与文案分离；注入日志打印当时逻辑帧 |
| `tests/BattleCore.Tests/InputIntegrityTests.cs` | **新增 18 项**：只读历史、两阶段提交、失败恢复、批中失败、暂停单步、容量 |
| `tests/BattleCore.Tests/InputPipelineTests.cs` | 全部改走 `inputSource: buffer`；对齐断言改为 `IsAlignedWith` + 最后一帧，不再用 `Count == Frame` |

**修复的三个缺陷**

1. `History` 伪只读 → 可强转 `List` 改写 / `IList.Add` 成功（实测）。
2. `Take()` 先提交输入、`Step()` 后失败 → 幻影帧 + 重试抛「帧号不连续」（实测）。
3. `--key=` 用渲染帧计数却像逻辑帧语义（实测渲染帧 20 = 逻辑帧 17）。

**验收证据**

- `dotnet test` → **141/141**；`dotnet build` 0 警告 0 错误。
- 变异测试：`History => _history` → 2 项失败；`Commit` 提前到 `Step` 前 → 3 项失败。
- Godot：`shots/fix_input.png`（`Logic Frame: 69` / `P1: R A` / `P2: L A`），
  日志 `渲染帧 20 注入 D 按下（当时逻辑帧 17）`、`截图已保存（渲染帧 150，逻辑帧 70）`。
- 复现命令（参数已改名）：
  ```bat
  Godot_v4.7.2-stable_mono_win64_console.exe --path . -- ^
    --shot=C:/Users/32360/Desktop/NewKOF/shots/x.png --shotframes=150 ^
    --renderkey=20:down:D --renderkey=20:down:J --renderkey=20:down:Left --renderkey=20:down:Kp1
  ```

---

### 阶段 03A（2026-11-07）基础输入链路 —— 已提交 `0be9919`

**新增文件**

| 文件 | 说明 |
|---|---|
| `core/BattleCore/Input/InputBuffer.cs` | 渲染采样 → 逻辑帧输入：电平保持、按下边沿闩锁、逐帧历史、帧号连续性校验 |
| `core/BattleCore/Input/DirectionResolver.cs` | 纯函数：SOCD（左右中立 / 上优先）+ 绝对方向 → 相对朝向 |
| `scripts/KeyboardInputMap.cs` | 键盘事件 → `InputBits`；P1/P2 独立键位；失焦 `ReleaseAll()` 防卡键 |
| `tests/BattleCore.Tests/InputBufferTests.cs` | 13 项：电平/边沿/双人独立/历史连续性 |
| `tests/BattleCore.Tests/DirectionResolverTests.cs` | 10 项：SOCD 与朝向 |
| `tests/BattleCore.Tests/InputPipelineTests.cs` | 7 项：输入与逻辑帧绑定、暂停、多帧批次、多帧率一致性 |

**修改文件**

| 文件 | 变更 |
|---|---|
| `scripts/BattleScene.cs` | `_Process` 传入 `_inputBuffer.Take`；`_Input` 处理 F1 暂停 + 转发按键；HUD 改三行（帧号 + 双人输入）；失焦清键 |
| `scripts/CaptureHelper.cs` | 新增 `--key=<frame>:<down\|up>:<KeyName>` 合成按键注入（`Input.ParseInputEvent`，与真实键盘同管线；仅调试参数启用） |
| `scenes/Battle.tscn` | `Hud` 尺寸 264×40 → 320×76，Label 初始三行文本 |
| `docs/ARCHITECTURE.md` | 新增 D26–D33、原则第 9/10 条、模块职责、目录结构；第 5 节问题 4 标记已决定 |
| `docs/PROGRESS.md` | 阶段 03A 成果、测试清单 123、验收记录 |

**验证（实测）**

- `dotnet test` → 123/123 通过（93 + 30）。
- 变异测试：`Take()` 丢弃 `pending` 后 5 项输入测试立即失败 → 断言有效，已还原。
- 真实引擎：`shots/input_p1p2.png`（`Logic Frame: 63` / `P1: R A` / `P2: L A`）、
  `shots/input_paused.png`（`Logic Frame: 21 [PAUSED · F1]` / `P1: D`）。
- 复现命令：
  ```bat
  Godot_v4.7.2-stable_mono_win64_console.exe --path . -- ^
    --shot=C:/Users/32360/Desktop/NewKOF/shots/x.png --shotframes=150 ^
    --key=20:down:D --key=20:down:J --key=20:down:Left --key=20:down:Kp1
  ```

---

### 阶段 02 补修（2026-11-07）战斗状态与调度器帧同步

**修改文件**

| 文件 | 变更 |
|---|---|
| `core/BattleCore/Simulation/FixedStepScheduler.cs` | **`Advance()` 不再增加 `TotalSteps`**，改为只返回预算；新增 `CommitStep()` / `RecordDroppedSteps()`；超大 delta 改整除计算（O(1)）；新增 `MaxSafeWholeSteps` 夹紧 + `SafeAddDropped` 饱和加法防 NaN/溢出 |
| `core/BattleCore/Simulation/BattleSession.cs` | `Advance()` 加 `try/catch`：提交后才记账，异常时记录丢弃预算并原样抛出；`StepExact()` 改为共用 `CommitStep()` 记账路径；新增 `IsFrameSyncIntact` 不变量属性 |

**新增测试文件**

| 文件 | 测试数 | 内容 |
|---|---|---|
| `tests/BattleCore.Tests/FrameSyncRegressionTests.cs` | 12 | 问题 1/2 回归（修复前 10 个失败） |
| `tests/BattleCore.Tests/SchedulerAccountingTests.cs` | 12 | `DroppedStepCount` 语义、超大 delta、不变量 |
| `tests/BattleCore.Tests/SchedulerNumericalRobustnessTests.cs` | 15 | NaN/溢出/精度健壮性 |

**修改测试文件**

| 文件 | 变更 |
|---|---|
| `tests/BattleCore.Tests/FixedStepSchedulerTests.cs` | 新增 `Tick()` 辅助方法（取得预算后显式 `CommitStep`），替换 12 处直接调用——因 `Advance()` 契约变更，非功能退化 |
| `tests/BattleCore.Tests/DeterminismTests.cs` | 修正过时注释（`StepExact` 现在会同步 `TotalSteps`） |

**文档**：`ARCHITECTURE.md`（新增 D17–D24、记账职责链、核心不变量、离线原型限定）、`PROGRESS.md`、`AGENT_HANDOFF.md`

**复核追加（2026-11-07 第二轮 Agent，独立重测后）**

| 项 | 变更 |
|---|---|
| `FixedStepScheduler.cs` | `CommitStep()` / `RecordDroppedSteps()` 由 **public 收为 internal**（D25）；新增 `InternalsVisibleTo("BattleCore.Tests")` |
| `SchedulerAccountingTests.cs` | 新增反射测试 `AccountingMutators_AreNotPartOfPublicApi`（+1 → 13） |
| `SchedulerNumericalRobustnessTests.cs` | N2 失效机理注释按实测更正；`Advance_DroppedCountNeverOverflowsToNegative` 改名并加强为正数 + 饱和断言 |
| `ARCHITECTURE.md` / `PROGRESS.md` | 更正 D23 与 N2 的实测机理（`(long)∞` 饱和到 `long.MinValue`，不是 `long.MaxValue`；全程无 NaN） |

**未修改**：`C:\Users\32360\Desktop\Ikemen-GO\` 下任何文件。

---

### 阶段 02（2026-11-07）固定逻辑帧与模拟调度验收

**新增文件**

| 文件 | 说明 |
|---|---|
| `core/BattleCore/Simulation/FixedStepScheduler.cs` | 纯 C# 固定步长调度器。double 秒累加、补帧上限、显式丢弃计数、Pause/Resume、拒绝 NaN/Inf |
| `core/BattleCore/Simulation/BattleSession.cs` | 调度器 + 模拟 + 状态绑定，强制「输入帧号 == 状态帧号」 |
| `tests/BattleCore.Tests/FixedStepSchedulerTests.cs` | 调度器测试（多帧率一致性、补帧、暂停、非法输入） |
| `tests/BattleCore.Tests/DeterminismTests.cs` | 确定性、长跑、快照隔离、旧状态重放 |
| `tests/BattleCore.Tests/GodotIntegrationContractTests.cs` | Godot 层依赖的内核契约（含边界声明） |

**修改文件**

| 文件 | 变更 |
|---|---|
| `scripts/BattleScene.cs` | **移除全部时间累积逻辑**，改为 `_session.Advance(delta, null)`；积压告警只输出一次 |
| `docs/ARCHITECTURE.md` | 新增决策 D9–D16、调度器职责、原则第 7/8 条、Ikemen GO 版本记录 |
| `docs/PROGRESS.md` | 阶段 02 成果、缺陷修复记录、54 项测试清单、验收记录 |
| `docs/AGENT_HANDOFF.md` | 本文件 |

**删除文件**：无（`shots/diag/` 临时诊断工程已在阶段 02 中清理）

**未修改**：`C:\Users\32360\Desktop\Ikemen-GO\` 下任何文件（只读参考）。

---

## 5. 当前已知问题

| # | 问题 | 影响 | 建议 |
|---|---|---|---|
| K1 | 本机桌面另有**标准版** Godot（`Godot_v4.7.2-stable_win64.exe\`），不支持 C# | 误用会报编译 C# 失败 | 始终使用 mono 版路径（见第 2 节） |
| K2 | **Git 不在系统 PATH** | 直接 `git` 命令失败 | 使用第 3.9 节的完整路径 |
| K2b | **GitHub 直连被重置**，需本地代理 `127.0.0.1:7897` | `git push/fetch` 报 `Connection was reset` | push 前 `set HTTPS_PROXY=http://127.0.0.1:7897`（见第 6 节） |
| K3 | `CaptureHelper.cs` 位于 `scripts/`，会打进游戏程序集 | 正常运行零副作用 | 见 `ARCHITECTURE.md` 第 5 节问题 9 |
| K4 | `--headless --import` 末尾打印 `ERROR: Parameter "singleton" is null` | Godot 4.7 headless 已知无害告警，导入成功（`[ DONE ]`） | 忽略，勿误判 |
| K5 | 启动首帧有 3 帧被丢弃（`DroppedStepCount = 3`） | 资源加载尖峰导致，900 帧稳态不再增加 | 属正常现象；若稳态持续增长才是性能问题 |
| K6 | ~~输入固定为 `InputBits.None`~~ **已解决（阶段 03A）** | 角色仍不移动（本阶段范围外），但输入已逐逻辑帧进入内核 | HUD 三行可实时核对；下一阶段用 `DirectionResolver` 接运动 |
| K7 | 无 `.sln` 文件 | `dotnet build` 需在具体工程目录执行 | 可选加 `NewKOF.sln`（不必须） |
| K8 | `BattleState.StateVersion` 恒为 `1` | 仅作快照格式标记，无升级机制 | 见 `ARCHITECTURE.md` 第 5 节问题 1 |
| K9 | ~~`CommitStep()` / `RecordDroppedSteps()` 为 public~~ **已解决（2026-11-07）** | 原 public 可让外部把 `TotalSteps` 推到状态前面 | 已改为 `internal` + `InternalsVisibleTo("BattleCore.Tests")`，并加反射测试 `AccountingMutators_AreNotPartOfPublicApi` 固定形状（D25）。生产代码只有 `BattleSession` 能记账 |
| K10 | 单次超大 delta（数百秒级）存在浮点边界行为 | 已用整除 + 饱和保护消除 NaN 与丢帧，但极端值下余量会被归零（记为丢弃） | 正常渲染（16ms 级 delta）完全不受影响；超大 delta 仅出现在挂起/调试场景 |
| K11 | **丢帧策略仅适用于离线原型** | 未来联机回滚不能沿用 `DroppedStepCount` 丢弃策略（会造成状态分叉） | 联机阶段必须重新设计时间预算策略并单独验收 |
| K12 | ~~`InputBuffer.History` **无上限增长**~~ **已解决（阶段 03A）** | 原约 16 B/帧 ≈ 3.4 MB/小时；现默认只保留最近 600 帧（`Capacity`），超出淘汰最旧帧并置 `IsHistoryTruncated` | 完整录像仍需独立模块（K16） |
| K13 | **键位硬编码**，无重绑定 | 只有 `KeyboardInputMap.TryMap` 一处映射，改键需改代码 | 键位重绑定 UI 属后续阶段；手柄映射未做 |
| K14 | 两次逻辑帧之间多次按下会**合并成一帧** | 快速双击在 `InputBits` 里只体现为一帧按下 | 按 D31 属已知限制，`CoalescedPressCount` 可观测；逐次事件流仍未实现（K19） |
| K15 | **普通 `Func<int,FrameInput>` 输入源无法回滚** | 模拟失败后会话会以同一帧号再次调用它；若委托有副作用（如 `buffer.Take`），会重复提交 | 契约要求「同一帧号返回同一输入（幂等）」；生产路径必须传 `IInputSource`（`InputBuffer`），`Take()` 已收为 internal 防误用 |
| K16 | **输入历史只保留最近 600 帧** | 更早的帧被淘汰，`IsHistoryTruncated == true`，不能再用于回放/长窗口识别 | 完整输入录像需独立模块（未实现）；若做重放，先设计录像格式，不要拉长这个缓冲 |
| K17 | `BattleSession.Advance` 允许 `inputSource` 与 `inputProvider` 二选一 | 同时传入会抛 `ArgumentException` | 保持显式；不要为了省参做成隐式优先级 |
| K18 | **`Commit()` 失败「无副作用」靠输入源自己实现** | 会话能保证自己的状态/计数不前进，但无法回滚第三方源内部已发生的写入 | `InputBuffer` 把校验放在写入前；自定义 `IInputSource` 必须遵守该契约，否则只有它自己脏，帧同步仍不被破坏 |
| K19 | **快速双击（松开 + 再按落在同一逻辑帧之间）被合并** | 逻辑输入日志中没有中立帧，`66` 不会触发（Godot 实测复现） | 属电平格式的已知合并语义（K14/D31）；真实手感需要逐次事件流，属后续输入格式扩展 |
| K20 | **指令方向序列要求严格连续** | 跳过 ↘ 的快速 236（↓ 直接到 →）不会被 `236A` 匹配 | 当前刻意严格，避免误判；若需宽松匹配，应在 `CommandDefinition` 增加显式配置，而不是放宽识别器默认行为 |
| K21 | ~~**`frameCommitted` 观察者不得抛异常**~~ **已解决（03B-1 最终补修）** | 观察者抛异常时该帧已记账、状态已推进、历史对齐；现在会话进入 `IsFaulted` 故障封闭，`Recover()` 前拒绝继续模拟（防止派生识别状态漏帧），异常照常传播、不吞 | 安全；调用方恢复派生状态一致性后 `Recover()` 再继续（已补 7 项回归测试） |
| K22 | 识别结果缓冲按逻辑帧过期，暂停时不流逝 | 暂停期间 `ExpiresAtFrame` 不会推进 | 设计如此：缓冲是逻辑帧语义，不是真实时间语义 |
| K23 | **手势消费用「末方向帧号」锁定** | 同一方向手势被某指令消费后，其他指令不能再借它匹配；帧号随方向条目淘汰时清理 | 属 D43 刻意行为，避免幽灵指令；最终补修（D47）补上「落败候选按键边沿」也消费，覆盖末方向帧不同的竞争 |
| K24 | **蓄力匹配不检查 `MaxSequenceFrames`**（D51） | 蓄力指令的超时语义 = 释放窗口（默认 3 帧）+ 按键容差；定义里的 60 帧跨度值对蓄力无效 | 设计如此：保持时长与序列跨度是两个概念；若要限制蓄力指令整体时长，应另加显式配置而不是复用跨度 |
| K25 | **释放窗口只容忍中立与尾段方向**（D52） | 蓄力释放后输入任何无关方向（含斜方向）立即失效，不能在窗口内「绕路」 | 设计如此（明确规则）；若要放宽需在 `CommandDefinition` 加显式配置 |
| K26 | **`CaptureHelper --maxfps=` 只影响调试验收运行** | 锁定渲染帧率使注入时序可复现；正常启动不传参则零改动 | 仅与 `--shot=` 同用时生效（`_Ready` 里解析，无 `--shot=` 时节点直接禁用） |
| K27 | **序列指令要求「末方向新进入」** | 按住某方向较久后按攻击键，不会触发以该方向结尾的序列指令（按键容差从末方向**进入帧**起算）——如长按 ↓ 再按 A 不触发「↓+A」型指令 | D39 的既有语义在长按场景的自然结果；「无方向要求」的基础动作用裸按键指令（D56）表达。若要「按住方向 + 按键」，应扩展容差锚点（显式设计，勿放宽默认） |
| K28 | **识别状态与动作状态随快照推进** | `FighterState` 每帧都产生新实例（识别历史合法前进）；跨实例比较依赖 `RecognitionState` 的结构化相等 | D55 设计如此；不要把识别状态移出权威快照（会破坏重放契约 B6.3/6.8） |
| K29 | **`StateVersion` 已升到 2 / CoreVersion 2** | 阶段 04 改变了 FighterState 格式（动作状态 + 识别快照） | 项目无序列化快照，无迁移负担；未来引入序列化时以版本号分支（K8 仍有效） |
| K30 | **识别快照的五个公开集合是 `ReadOnlyCollection` 包装** | 强转 `List<T>`/`T[]` 得 null；`IList` 写操作抛 `NotSupportedException` | D61 设计如此（D34 同一先例）；需要改动集合请走 `Advance`/`WithResultConsumed` 纯函数，不要试图绕过包装 |
| K31 | **非法 `FighterLogicState` 在两道门被拒** | `FighterState.Validate`（BattleState 构造期）与 `FighterStateMachine.Tick` 入口都用 `Enum.IsDefined` 拒绝未定义枚举 | D62 设计如此；新增状态枚举值时两处自动跟随枚举定义，无需维护状态清单 |
| K32 | **Godot 运行时直接加载 `.godot/mono/temp/bin/Debug` 旧程序集** | 改代码后直接跑 `--shot` 验收会看到旧行为（实测 05A 踩坑：截图显示旧 HUD 且角色不移动） | 截图验收前先 `dotnet build NewKOF.csproj`（默认 Debug 配置即写入该目录；`-c Release` 只更新 Release 目录） |
| K33 | **`FighterState.PositionX/PositionY` 已是 `FixedPoint`** | 直接当 int 用会编译失败；`Assert.Equal(-120, f.PositionX)` 因泛型推断失败也编译不过 | 读整数用 `PositionXUnits`（向零截断）或 `PositionX.ToIntTruncated()`；整数字面量赋值/传参可隐式转换（= 世界单位）；比较用 `FixedPoint.FromInt(...)` 或 `== -120`（运算符可隐式转换）；Godot 显示用 `ToDouble()`，**浮点绝不写回权威状态** |
| K34 | **跳跃/落地/推挤/朝向的帧语义全部有测试 pinned** | 改动积分顺序（D69）、落地消费时机、推挤分配、朝向更新时刻中的任何一项都会破坏逐值断言 | 修改前先读 `JumpTests`/`StageBoundaryTests`/`MovementDeterminismTests` 的注释（含解析推导）；「落地帧不消费」「墙优先于间距」「平局 P1 左 P2 右」是显式选择，不是偶然行为 |
| K35 | **双人推挤由统一求解器完成（D73）**：墙角残差再分配——贴墙方不动、剩余位移全部由另一侧承担（贴墙 640 时对方收敛到 **580**，间距恰 60）；帧开始双方都在地面时以帧开始顺序为约束（高速相向不穿越）；奇数原始单位余数归 P1 | 旧算法「平分后钳制」会残留 582/640 且放任高速地面穿越（修复前实测）；旧测试把 582 固定为预期已更正 | 不要改回「平分后即钳制」的单遍算法（变异验证会使 4 项墙角测试失败）；不要取消帧开始顺序约束（5 项穿越测试失败）；空中越身不受约束（落地帧以候选顺序建立新地面顺序） |
| K36 | **`StageDefinition` 只接受 GroundY=0（D74）** | 落地判定/状态校验/出生高度/Godot 显示全部以 Y=0 为基准，非零配置会产生双重权威地面高度 | 需要平台/斜坡时必须统一扩展全部关联模块与测试，不能只改一个判断 |
| K37 | **`JumpKind` 在 `Validate` 中完整枚举校验（D75）** | `(JumpKind)999` 此前能借 Airborne+Y>0 进入权威快照 | 与 D62 同一模式；`JumpLaunch.Kind` 只由状态机产生，无需额外入口校验 |

| K38 | **`AttackContact.AttackIndex` 是「原始攻击定义序号」，不是过滤后列表下标（D84）** | 曾导致多攻击定义错开生效窗口时用错伤害/高度/硬直（复现：970 期望变 990、蹲防 Low 破防）。几何消费者请用 `GetActiveHitboxes`（只有 Rect），结算请用 `GetActiveHitboxesWithIndex` | 不要用 `move.Attacks[i]` 之外的任何位置推导序号；**同帧多框**的取舍已定为「接触全部产生、结算取最小原始序号」（测试 `SameFrame_TwoActiveHitboxes_*` 固定），改规则要先改测试与文档 |
| K39 | **`Hit.Amount` / `CombatSettlement.Damage` = 实扣伤害（D85）** | 曾报配置伤害（体力 10 受 30 报 30、受 `int.MaxValue` 报 21 亿） | 事件值只能来自结算结果 `Health前 − Health后`；不要为了显示「原始伤害」另开计算路径——需要时新增字段并同步文档/测试。0 伤害仍是有效命中（进 Hitstun，Amount 0） |
| K40 | **`AttackActive` 取结算前视图，且每个攻击实例只发一次（D86）** | 事件收集若放在 `ApplyCombatSettlement` 之后，同帧互中被打断者的事件会全部丢失（复现 0 个）；`ApplyCombatSettlement` 会**原地改写**传入的 `FighterState[]` | 新增任何「结算前事实」类事件都要在结算前采样；`MaxFrameForEventIds = 134217727`（60Hz ≈ 25.9 天），超出显式抛异常不回绕 |

| K41 | **`AttackActive` 的 MoveId 来自结算前快照（D87）** | 上一轮只把「是否生效」提前，负载仍读结算后状态；同帧互中双方被打断 → 两个事件 `MoveId = null`（实测） | 任何「本帧发生过」的事件负载都要在结算前采样（`AttackActiveSnapshot`）；`CollectEvents.Add` 已加不变式：AttackActive 的 MoveId 为空直接抛异常。不要用「延迟 Hitstun」或「保留已中断 MoveId」绕过 |
| K42 | **`GetActiveHitboxesWithIndex` 返回真正的只读集合（D88）** | 此前非空分支直接返回 `List<ActiveHitbox>`，`result is List<ActiveHitbox> l → l.Clear()` 能清空「只读」视图 | 公开集合一律 `AsReadOnly()`/`Array.AsReadOnly`（D61 先例）；空结果共享 `Array.Empty`。新增集合型返回值时先写「强转 + `IList` 写操作」测试 |

| K43 | **终局后 `Step` 仍推进帧号但完全冻结（D89）** | 若误以为「终局可以继续打」，会看到角色永远不动；若改成禁止 Step，`Frame − 初始帧 == TotalSteps` 与 Godot `Advance` 都需要特判 | 冻结是显式选择：零事件、零接触、角色/回合逐位不变。重开必须新建 `BattleState.CreateDefault()` + 新 `BattleSession`（Godot F5 已实现），**不要**复用旧快照或手工清字段 |
| K44 | **`RoundState` 三字段互相约束** | InProgress ⇔ None ⇔ 无胜者；P1Win/P2Win ⇔ 胜者 0/1；DoubleKO ⇔ 无胜者。构造期 `Validate` 拒绝不自洽组合 | 不要为「加一个字段」绕过 `Validate`；胜负只能由 `FromFinalHealth`（最终体力）判定，不要在事件层二次推断 |

| K45 | **连段连续性用结算前状态、重置用帧末状态（D90）** | 硬直归零转待机的那一帧<b>不算</b>连段延续（该帧再被命中按 1 Hit）；误把帧开始状态当依据会让连段多算一帧 | 修改前先读 `ComboCancelTests.HitOnLastHitstunFrame_*` / `HitOnRecoveryFrame_*` 两条边界测试；连段只存在于被击方记录，攻击者自己不累加 |
| K46 | **取消确认必须来自更早帧，且只属于当前攻击实例（D91）** | 同帧命中→同帧取消会让新招式在同一帧继续判定（循环风险）；确认帧若跨实例残留会解锁不该有的取消 | `HitConfirmFrame`/`BlockConfirmFrame` 在换招、中断、回待机时一律清空（`Validate` 强制）；窗口是「自发动帧起算的经过帧数 + 阶段」，不要改成渲染时间或 Active 内相对帧 |
| K47 | **每帧至多取消一次** | 取消后 Tick 立即返回，不存在同帧连锁；这是刻意设计而非遗漏 | 需要「取消链」时应扩展为显式的一帧内多级规则并单独设计阶段顺序，不要放宽 `TryCancel` 的返回时机 |

| K48 | **击退位移发生在运动阶段（D92）** | 若在结算里直接改坐标，会绕过场地钳制（D70）与双人最小间距（D73），墙角/越身行为立即退化 | 位置只能由运动阶段写入；击退速度存 `VelocityX`、衰减用 `KnockbackFriction`，两者必须同时为零或同时非零（速度归零即清摩擦） |
| K49 | **击飞当帧 `AirHitstun` 的 Y 仍为 0（D93）** | `Validate` 允许这个唯一例外（要求垂直速度为正）；下一帧由空中积分抬升。写成「Y 必须 > 0」会让击飞首帧无法提交 | 碰撞/受击框查询直接用 `PositionY`，不要假设空中状态一定离地；落地转 `Knockdown` 由 `LandingKnockdownFrames` 决定 |
| K50 | **空中被击不再跳过（D93），倒地计划由配置保证** | 「击飞必倒地」靠 `AttackDefinition` 构造期强制 `KnockdownFrames ≥ 1`，而不是状态不变式；非击飞攻击打中空中目标落地直接站起 | 改这条规则会影响 `AirborneDefender_*` 与 `KnockdownAndWakeup_*` 两组测试，先读注释再动 |
| K51 | **「是不是空中状态」只有 `IsAirborneLike()` 一个答案（D94）** | 07C 新增 `AirHitstun` 时只改了结算，推挤的两处仍写死 `Airborne`，导致飞行中被地面求解器推动、越身被拉回、落地无法建新序 | 新增任何空中/地面状态时**只改这一个函数**；绝不能改回 `PositionY > 0`（击飞当帧 Y=0，D93）。`bothGroundAtFrameStart` 与 `ApplySeparation` 必须同时改，只改一处仍会错 |
| K52 | **击退摩擦是「地面击退通用」配置（D95）** | 只校验 `GroundKnockback` 会放过「仅防御击退 + 零摩擦」，构造期合法但真实防御结算时整帧失败 | 任何新增「会写 VelocityX 的配置」都要同步加进 `AttackDefinition` 的摩擦不变式；**不要**靠放宽 `FighterState.Validate` 来「修」这类问题 |
| K53 | **冻结角色必须整条流水线一起跳过（D96）** | 只冻动作不冻输入会让缓冲错乱；只冻动作不跳 `AttackActive` 快照会让首个生效帧重复发事件 | 冻结分支只做「推进识别 + 复制其余字段 + 计数 −1」，任何新的逐帧逻辑都要先判断该角色本帧是否冻结 |
| K54 | **取消窗口/UI 的「第几帧」一律用 `MoveElapsedFrames`** | 用 `Frame − MoveStartedFrame` 会在停顿期间继续走，窗口提前过期（有变异测试钉住） | 新增任何「按动作帧计算」的规则（如未来的取消链、连段递减）都从 `MoveElapsedFrames` 取时间 |
| K55 | **投技尝试必须在结算前采集（D97）** | 结算把人打进 Hitstun 之后，「目标可投」的答案就变了，投技会凭空消失 | 采集一次、仲裁一次：不要在 `ApplyThrows` 里重新读状态判断资格；新增投技来源（飞行道具/派生）也走同一张冲突表 |
| K56 | **投技位移是唯一「不在运动阶段」的位置写入（D97）** | 它是显式放置，因此**必须**在同一处做完 D70 边界与 D73 最小间距钳制，否则会贴墙越界或与投技者重叠 | 任何新的「一次性放置」都要照这个模板；不要用 `PositionX = …` 绕过钳制 |
| K57 | **相杀与互中互斥（D98）** | 如果「有重叠就相杀」，D80 的互中会全部消失（既有互中测试大面积失败），而且同一帧会出现「既取消攻击又结算伤害」 | 唯一分界是「有没有人真正打中受击框」：命中优先于相杀。改这条规则前先读 `StrikeClashTests.CloseRange_BothHit_IsTradeNotClash` |
| K58 | **投掷物是快照实体，不是附着在角色上的判定（D99）** | 跟着发射者走会导致「发射者收招/被击中就消失」，也无法表示双弹对撞 | 只用 `ProjectileState` 自己的位置/速度/寿命/来源身份判定；新增投掷物行为请改 `StepProjectiles` 的顺序表，不要在角色身上加特例 |
| K59 | **生成当帧只建立实体（D99）** | 生成帧立刻判定会依赖同一帧内的处理顺序，且「出生点贴着对手」时会凭空多打一下 | `ProjectileSpawnMask` 保证每次发动只生成一次（命中停顿冻结动作时间也不会重复生成） |
| K60 | **掩码按「攻击实例」核账，不按角色（D100）** | 命中/投技结算清了 `MoveId`/`MoveStartedFrame` 却留下 `ProjectileSpawnMask`，`Validate` 整帧失败 | 只在流水线末端 `NormalizeSpawnMask` 一处核账；新增任何会中断招式的路径都自动覆盖，**不要**在每个分支补一句清零，更不要每帧无条件清零 |
| K61 | **冻结资格要传给 D73 求解器（D101）** | 冻结分支跳过了运动，但旧 `ApplySeparation` 仍把缺口对称分摊，冻结角色会滑动 | 新增「本帧冻结」信息时同步传给求解器；不要用「事后恢复坐标」绕过（会留下非法的另一方位置） |
| K62 | **结算前快照必须早于所有状态改写（D102）** | `ApplyStrikeClash` 把 Active 改成 Recovery 后再采集，首个生效帧的两条 `AttackActive` 全丢 | 任何新增的「会改状态」阶段都排在 `CollectAttackActive` / `CollectThrowAttempts` 之后；事件负载只读快照 |
| K63 | **命中/防御停顿共用一个入口（D103）** | 防御分支提前 `return`，跳过了命中分支末尾才写的 Hitstop | 新增「防御派生」分支时统一调用 `ApplyRemoteHitstop`；远程停顿只给目标，不要冻结发射者 |
| K64 | **每回合一个 BattleSession，别去重置 Frame（D104）** | 方案二会让 `Frame − 初始帧 == TotalSteps` 与 D89 终局冻结同时失效；还会让不同回合的 EventId 重号 | 新回合必须重建会话 + 全新 InputBuffer；跨回合去重一律用 `MatchEventId`，不要假设裸 EventId 全比赛唯一 |
| K65 | **计分只有一个入口（D105）** | 终局冻结帧仍会调用提交观察者，若在观察者里无条件加分就会重复计分；DoubleKO 也不能凭空加分 | 只在 `State.IsRoundLive` 且 `Round.IsFinished` 时调用 `RecordRoundResult` 一次；平局只增 `RoundsPlayed` |
| K66 | **新回合要「重建」而不是「清理」（D106）** | 逐字段重置容易漏掉 ProjectileSpawnMask / 命中确认 / 输入边沿 / NextProjectileId | 直接用 `BattleState.CreateDefault()` 等价初态 + `new InputBuffer()`；保留规则/胜场/回合号/选人 |
| K67 | **计时器属于 BattleState，不属于比赛层（D107）** | 09A 的比赛层占位记账在 09B 已移除；两套计时会让「暂停/未提交帧」出现分叉 | 只由 `BattleSimulation.Step` 递减；`null` = 旧 API 兼容；比赛层只读投影，不要自己 −1 |
| K68 | **KO 优先于 Time Over（D108）** | 计时归零就取消同帧合法攻击会破坏 D80 同时性，让最后一帧胜负依赖处理顺序 | 先 `FromFinalHealth`，只有 `!IsFinished` 且计时归零才裁决；比例比较用 `checked long` 交叉相乘，绝不用浮点 |
| K69 | **结果与结束原因正交（D109）** | 把 Time Over 胜利伪装成 Knockout 事件会破坏 D89 语义；平局借用 DoubleKO 会丢失「时间到」这一事实 | 用 `RoundState.Reason` 区分；`RoundOutcome.Draw` 的 `WinnerFighterId` 为 null，事件代码不要对它取 `.Value` |
| K70 | **角色选择走目录，不要在模拟里写死名字（D110）** | 在 `BattleSimulation` 里按角色名分支会让新增角色必须改内核；镜像共用不可变配置是安全的 | 只改 `FighterCatalog` 条目；战斗状态永远在每回合独立的 `BattleState` 里 |
| K71 | **界面按键必须拦截（D111）** | J / `,` 同时是选人确认键与战斗轻拳键；不拦截会变成开局首帧攻击 | 选人/过渡/终局阶段 `_Input` 直接 return；每回合新建 `InputBuffer` 并重建 `KeyboardInputMap` |
| K72 | **过渡与终局不推进战斗帧（D111）** | 继续推进会重复投递 `RoundEnded`、重复扣分、让旧弹进入新回合 | `MatchSession.Advance/StepExact` 在 `!IsRoundLive` 时返回 0；HUD 只读 `MatchState` |
| K73 | **JSON 只是数据，不能变成第二套战斗算法（D113）** | 让模拟层读文件或按配置分支，会把「文件内容」变成隐式输入，破坏确定性 | 只有 `FighterDataLoader` 认识 JSON；`BattleSimulation` 永远只吃 `FightRoster`；开赛前一次性加载 |
| K74 | **定点数别用 double 承载（D114）** | `1.5` 经 double 解析在不同平台/文化下可能末位不同，且会把非法值静默变成 0 | JSON 一律 `{numerator, denominator}` + `checked` 转 Q16.16；分母必须为正；越界即失败 |
| K75 | **迁移必须证明「数值没变」（D115）** | 只验证「能加载」会漏掉悄悄改掉的伤害/帧数，直接污染旧基线 | 摊平全部战斗相关字段逐项比较 `DemoRoster`；保留 C# 演示配置作夹具与回退 |
| K76 | **导出包不会自动带 `.json`（D116）** | Godot 只打包被识别的资源，`.json` 不在默认过滤器中，导出后角色会消失 | `export_presets.cfg` 写 `include_filter="*.json"`；用 `FileAccess` 从 `res://` 读，不写绝对路径 |
| K77 | **批量 Advance 的终止点在「提交之后」，不在「预算之前」（D117）** | 只在批次入口检查一次比赛阶段，会让 KO 之后继续提交终局冻结帧：返回帧数虚高、`StepExact` 与 `Advance` 不一致、`LastEvents` 被空事件覆盖 | 用 `stopAfterCommit` 谓词在整帧落定后判定；剩余整帧预算记 `RecordDroppedSteps`，**不要**回滚累加器（会重复计费），也**不要**循环调 `StepExact` 绕开预算 |
| K78 | **先落定权威 `MatchState`，再发布比赛事件（D118）** | 先发事件后计分会让 `RoundEnded` 观察者读到 `RoundInProgress`/旧胜场；观察者抛异常还会把唯一一次计分吞掉 | `OnFrameCommitted` 顺序固定为「计时投影 → `RecordRoundResult` → `Validate` → 发布」；观察者异常不回滚、不重发、原样上抛；回调里禁止重入修改比赛会话（`_publishing` 显式拒绝） |
| K79 | **结果/原因组合只允许一份实现（D119）** | 比赛层自己写 switch 必然与 `RoundState` 分叉，`DoubleKO + Knockout`、`Draw + Knockout` 会被接受 | 一律调用 `RoundState.IsValidOutcomeReasonPair` / `ValidateOutcomeReasonPair`；新增结果或原因时**只改这一处**，并同步 `MatchState.Validate` |
| K80 | **3v3 不要塞进 BattleState（D120）** | 六人同场会让推挤/相杀/投技/飞行道具与 D89 终局语义全部失效，且所有旧测试要重写 | 队伍赛是比赛层组织多个 1v1 交锋；`BattleSimulation` 一行不改；新回合重建 BattleSession |
| K81 | **淘汰不是 `Health == 0`（D121）** | Time Over 败者可能仍有正体力，用 HP 判存活会让它重新登场、剩余人数算错 | 一律读 `TeamSideState.Eliminated[]`；体力只用于继承与显示；新上场队员用自身 `MaxHealth` |
| K82 | **跨交锋事件必须带交锋号（D122）** | 每场 Frame 从 0 开始，裸 EventId 必然重号，特效去重/回放会把旧事件当新事件 | 用 `TeamMatchEventId(BoutNumber, EventId)`；不要假设裸 EventId 全场唯一 |
| K83 | **选队规则放纯 C#，别写进 Godot 节点（D123）** | 槽位游标、换人回绕、改阵容取消确认这些确定性逻辑写成节点脚本后只能手点验证 | 用 `TeamSelectionModel`；BattleScene 只把按键转成方法调用、把结果画出来 |
| K84 | **双人同帧先看采样掩码，再怀疑输入链路（D124）** | 直接改 `KeyboardInputMap`/`InputBuffer` 会把健康链路改坏，还掩盖真正的配置缺口 | 开 `--inputdiag` 看 `sample: P1=… P2=…` 与 `state: fN …`；本轮真因是 **Rei 无裸 5A**，不是输入缺陷 |
| K85 | **动画只能读权威状态，绝不能反过来写（D125）** | 用 AnimationPlayer 回调扣血/结束硬直/开判定框，会让掉帧与缺素材改变胜负 | 单向流 `FighterState → AnimationResolver → Pose`；招式帧用 `MoveElapsedFrames`，不用动画时钟 |
| K86 | **表现配置独立于战斗 JSON（D125）** | fighter schema 已声明未知字段拒绝，往里加动画字段会直接破坏已发布格式 | 放 `data/presentation/*.json`；缺素材允许降级（`CreateFallback`），格式非法必须带路径报错 |
| K87 | **特效只能由权威事件触发并按身份去重（D126）** | 自己判断「靠得近就是命中」会在相杀/被防御/投技冲突时出现假特效；不去重会每渲染帧重放 | 只用 `FeedbackDirector.TryConsume(scope, event)`；重开/返回选人要 `Reset()`（回合号会重用） |
| K88 | **抖动用固定序列，别用随机数（D126）** | `Random` 会让同一段回放的截图不可复现，也难写回归测试 | 固定偏移表 + 线性衰减 + 取最大值不叠加；只叠加在角色节点，不写回权威坐标 |
| K89 | **一次 `Advance` 可能提交多帧，表现层必须逐帧消费快照（D127）** | 只读 `LastEvents` 会丢掉较早帧的命中：实测 5 帧批次里第 3 帧命中、末帧为空，`LastEvents` 为 0 条而 HP 已掉；用最终状态取坐标还会把火花画在击退之后（30 → 33.5） | 用 `MatchSession/TeamMatchSession.framePresented` + `PresentationFrameBuffer`，每渲染帧 `Drain()`；位置用 `FeedbackGeometry.Anchor(cue, frame.StateAfter)` |
| K90 | **Hitstop 冻结判据取「帧开始」值，且要逐帧观察（D128）** | 计数器 1→0 的那一帧仍是冻结帧（结束值已是 0）；只在批次末同步会把 4 个冻结帧 + 1 个恢复帧算成 +5（正确 +1） | `FighterVisualClock.Observe(..., frozenThisFrame: stateBefore.HitstopRemainingFrames > 0)`；`FighterVisual.Apply()` 不再推进时钟 |

**无阻塞性问题。** 编译 0 警告 0 错误，阶段 10 最终表现层补修后 **1031/1031** 测试通过，可正常启动运行。

阶段 10 新增验收测试 `Stage10AcceptanceTests`（8 项）：一人连挑三人、交替淘汰、跨交锋事件身份、
同输入逐位一致、3v3 10000 帧确定性、30/60/144fps 一致、StepExact/Advance 等价、
动画与反馈不改变比赛结果。

阶段 10 最终补修新增 `Stage10PresentationTests`（19 项）：逐帧事件顺序与帧号不变量、早期命中不被空帧覆盖、
同帧多事件、重复消费去重、跨交锋同号 EventId、事件帧坐标、队列不残留、时钟完整递减与恢复、
真实 1v1/3v3/DoubleKO 宿主、30/60/144 FPS 一致。

**注意**：`Rei` 的 JSON 只有 236A / 214B / 5D / 5C，**没有裸 5A**——写测试或做图形验收时
让 P2 按轻拳不会出招（这是配置事实，不是输入缺陷，见 K84）。3v3 图形验收请用 Kai 镜像。

---

## 6. 提交历史与工作区状态

- **Git**：https://github.com/zziyoo/KOFWingPH，分支 `main`（跟踪 `origin/main`）
  - `9937b3f` — 阶段 01–02 Godot 工程初始化与固定逻辑帧调度
  - `c003dc2` — 记录远程仓库与代理要求
  - `850c4db` — 阶段 02 补修（调度器记账与帧同步）
  - `0be9919` — 阶段 03A 基础输入链路
  - **`f145275` — 阶段 03A 专项补修（只读历史、两阶段提交、容量、调试帧语义），已推送**
  - `1538395` / `083abd5` — 仅文档
  - `bc048c8` — 仅文档（同步 `f145275` 状态）
  - **`0bd0c6d` — 阶段 03A 最终补修（输入与战斗状态原子提交顺序），已推送**
  - **上一轮 03B-1 补修：`fix(input): finalize phase 03B-1 command recognition`（`3bd1388`），已推送。**
  - **03B-1 最终补修：`fix(input): resolve command conflicts and observer faults`（`33444f0`），已推送。**
  - **03B-2：`feat(input): implement charge and advanced commands`（`c098f40`），已推送。**
  - **当前 HEAD 请用 `git rev-parse HEAD` 读取**：本节记录的是写文档时的状态，
    不要当作实时 HEAD。
  - **本轮 03B-2 最终补修：`fix(input): finalize charge timing and command timeout`（`0843dd6`），已推送。**
  - **03B 边界补修：`fix(input): prevent stale direction reuse after charge release`（`5434c5b`），已推送。**
  - **阶段 04：`feat(combat): implement phase 04 fighter state machine`（`b622d0f`），已推送。**
  - **阶段 04 最终补修：`fix(combat): enforce immutable snapshots and valid fighter states`（`cc8a510`），已推送。**
  - **阶段 05A：`feat(movement): implement deterministic fixed-point ground movement`（`9d2e089`），已推送。**
    提交内容：
    ```
    新增: core/BattleCore/Numerics/FixedPoint.cs
          core/BattleCore/Combat/{MovementDefinition,GroundMovement}.cs
          tests/BattleCore.Tests/{FixedPointTests,GroundMovementTests}.cs
    修改: core/BattleCore/State/{FighterState,BattleState}.cs
          core/BattleCore/Combat/{FighterDefinition,DemoRoster}.cs
          core/BattleCore/Simulation/BattleSimulation.cs
          core/BattleCore/BattleCoreInfo.cs
          scripts/BattleScene.cs  scenes/Battle.tscn
          tests/BattleCore.Tests/{BattleSimulationTests,Phase04IntegrationTests}.cs（2 处断言改整数视图）
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **阶段 05B：`feat(movement): implement jumps landing and stage boundaries`（`ba2c426`），已推送。**
    提交内容：
    ```
    新增: core/BattleCore/Combat/{JumpKind,AirborneMovement}.cs
          core/BattleCore/Simulation/StageDefinition.cs
          tests/BattleCore.Tests/{JumpTests,StageBoundaryTests,MovementDeterminismTests}.cs（含 .uid）
    修改: core/BattleCore/Combat/{FighterLogicState,FighterStateMachine,MovementDefinition,DemoRoster}.cs
          core/BattleCore/State/{FighterState,BattleState}.cs
          core/BattleCore/Simulation/BattleSimulation.cs
          core/BattleCore/BattleCoreInfo.cs
          scripts/BattleScene.cs  scenes/Battle.tscn
          tests/BattleCore.Tests/{GroundMovementTests,FighterStateValidationTests,FighterStateMachineTests}.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **阶段 05 专项补修：`fix(movement): resolve corner push and ground crossing edge cases`（`252758c`），已推送。**
  - **阶段 06A：`feat(combat): implement deterministic AABB hit detection`（`4ab34fc`），已推送。**
  - **阶段 06B：`feat(combat): implement hit damage guard and stun`（`90cf0c9`），已推送。**
  - **本轮阶段 06C：`feat(combat): add deterministic combat events and hit deduplication`**
    （创建后用 `git rev-parse HEAD` 读取 SHA）。提交内容：
    ```
    新增: core/BattleCore/Simulation/BattleEvent.cs
          tests/BattleCore.Tests/CombatEventTests.cs（含 .uid）
    修改: core/BattleCore/State/{FighterState,BattleState}.cs
          core/BattleCore/Combat/{FighterStateMachine,HitDetection}.cs
          core/BattleCore/Simulation/{BattleSimulation,BattleStepResult,BattleSession}.cs
          core/BattleCore/BattleCoreInfo.cs
          scripts/BattleScene.cs  scenes/Battle.tscn
          tests/BattleCore.Tests/{CombatSettlementTests,HitDetectionTests,FighterStateValidationTests}.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 08D：`feat(combat): implement deterministic projectiles`**
    （文档与代码同一提交，SHA 由 `git rev-parse HEAD` 读取，不自引用）。提交内容：
    ```
    新增: core/BattleCore/Combat/ProjectileDefinition.cs
          core/BattleCore/State/ProjectileState.cs
          tests/BattleCore.Tests/ProjectileTests.cs（含 .uid）
    修改: core/BattleCore/Combat/{MoveDefinition,DemoRoster}.cs
          core/BattleCore/State/{BattleState,FighterState}.cs
          core/BattleCore/Simulation/{BattleSimulation,BattleEvent}.cs
          core/BattleCore/BattleCoreInfo.cs
          scripts/{DebugBoxDrawer,BattleScene}.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 08C：`feat(combat): add deterministic strike clashes`**
    （文档与代码同一提交，SHA 由 `git rev-parse HEAD` 读取，不自引用）。提交内容：
    ```
    新增: tests/BattleCore.Tests/StrikeClashTests.cs（含 .uid）
    修改: core/BattleCore/Combat/HitDetection.cs
          core/BattleCore/Simulation/{BattleSimulation,BattleEvent}.cs
          core/BattleCore/BattleCoreInfo.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 08B：`feat(combat): implement deterministic ground throws`**
    （文档与代码同一提交，SHA 由 `git rev-parse HEAD` 读取，不自引用）。提交内容：
    ```
    新增: core/BattleCore/Combat/ThrowDefinition.cs
          tests/BattleCore.Tests/ThrowTests.cs（含 .uid）
    修改: core/BattleCore/Combat/{MoveDefinition,DemoRoster}.cs
          core/BattleCore/State/{FighterState,BattleState}.cs
          core/BattleCore/Simulation/{BattleSimulation,BattleEvent}.cs
          core/BattleCore/BattleCoreInfo.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 08A：`feat(combat): add deterministic hitstop`**
    （文档与代码同一提交，SHA 由 `git rev-parse HEAD` 读取，不自引用）。提交内容：
    ```
    新增: tests/BattleCore.Tests/HitstopTests.cs（含 .uid）
    修改: core/BattleCore/Combat/{AttackDefinition,FighterStateMachine,DemoRoster}.cs
          core/BattleCore/State/{FighterState,BattleState}.cs
          core/BattleCore/Simulation/BattleSimulation.cs
          core/BattleCore/BattleCoreInfo.cs
          scripts/BattleScene.cs
          tests/BattleCore.Tests/{HitDetectionTests,CombatEventTests}.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 07 最终补修：`fix(combat): correct air hitstun push and block knockback validation`**
    （文档与代码同一提交，SHA 由 `git rev-parse HEAD` 读取，不自引用）。提交内容：
    ```
    新增: tests/BattleCore.Tests/AirSeparationTests.cs（含 .uid）
          tests/BattleCore.Tests/BlockKnockbackTests.cs（含 .uid）
    修改: core/BattleCore/Combat/FighterLogicState.cs
          core/BattleCore/Combat/AttackDefinition.cs
          core/BattleCore/Simulation/BattleSimulation.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 07C：`feat(combat): add knockback launch and airborne hit reactions`**
    （文档与代码同一提交，SHA 由 `git rev-parse HEAD` 读取，不自引用）。提交内容：
    ```
    新增: tests/BattleCore.Tests/KnockbackLaunchTests.cs（含 .uid）
    修改: core/BattleCore/Combat/{AttackDefinition,FighterLogicState,FighterStateMachine,
            HitDetection,DemoRoster}.cs
          core/BattleCore/State/{FighterState,BattleState}.cs
          core/BattleCore/Simulation/BattleSimulation.cs
          core/BattleCore/BattleCoreInfo.cs
          scripts/BattleScene.cs
          tests/BattleCore.Tests/{CombatSettlementTests,FighterStateValidationTests}.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 07B：`feat(combat): implement combo tracking and move cancels`**
    （`d3e4ddc`，已推送）。提交内容：
    ```
    新增: core/BattleCore/State/ComboState.cs
          core/BattleCore/Combat/CancelDefinition.cs
          tests/BattleCore.Tests/ComboCancelTests.cs（含 .uid）
    修改: core/BattleCore/Combat/{MoveDefinition,FighterDefinition,FighterStateMachine,
            FighterLogicState,DemoRoster}.cs
          core/BattleCore/State/FighterState.cs
          core/BattleCore/Simulation/BattleSimulation.cs
          core/BattleCore/BattleCoreInfo.cs  core/BattleCore/State/BattleState.cs
          scripts/BattleScene.cs  scenes/Battle.tscn
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 07A：`feat(combat): add deterministic KO and round resolution`**
    （`9848744`，已推送）。提交内容：
    ```
    新增: core/BattleCore/State/RoundState.cs
          tests/BattleCore.Tests/RoundResolutionTests.cs（含 .uid）
    修改: core/BattleCore/State/BattleState.cs
          core/BattleCore/Simulation/{BattleSimulation,BattleEvent}.cs
          core/BattleCore/BattleCoreInfo.cs
          scripts/BattleScene.cs  scenes/Battle.tscn
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 06 最终收尾：`fix(combat): preserve active move identity and readonly hitboxes`**
    （`f3f12e2`，已推送）。提交内容：
    ```
    修改: core/BattleCore/Simulation/BattleSimulation.cs
          core/BattleCore/Combat/HitDetection.cs
          tests/BattleCore.Tests/{CombatEventTests,HitDetectionTests,MultiAttackContactTests}.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **本轮阶段 06 专项补修：`fix(combat): correct attack contact mapping and event damage`**
    （`2955918`，已推送）。提交内容：
    ```
    新增: tests/BattleCore.Tests/MultiAttackContactTests.cs（含 .uid）
    修改: core/BattleCore/Combat/HitDetection.cs
          core/BattleCore/Simulation/{BattleSimulation,BattleEvent}.cs
          tests/BattleCore.Tests/CombatEventTests.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **阶段 09 最终专项补修：`fix(match): enforce terminal batch boundary and committed match events`**
    （本轮提交，SHA 见 `git rev-parse HEAD`）。修改：`BattleSession.Advance` 增加提交后终止谓词、
    `MatchSession` 调整事件发布顺序与重入拒绝、`MatchState` / `RoundState` 共享结果原因校验；
    新增 `tests/BattleCore.Tests/Stage09EdgeCaseTests.cs`（52 项）。测试 856 → **908**。
  - **工作区：干净**（阶段 09 最终专项补修提交并推送后）。
    `git status --porcelain` 应无输出；有输出说明有人动过工作区。
  - `f145275` 提交内容（12 文件）：
    ```
    新增: core/BattleCore/Input/IInputSource.cs（+ .uid）
          tests/BattleCore.Tests/InputIntegrityTests.cs（+ .uid）
    修改: core/BattleCore/Input/InputBuffer.cs
          core/BattleCore/Simulation/BattleSession.cs
          scripts/BattleScene.cs  scripts/CaptureHelper.cs
          tests/BattleCore.Tests/InputPipelineTests.cs
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - `0be9919` 提交内容（19 文件）：
    ```
    新增: core/BattleCore/Input/InputBuffer.cs
          core/BattleCore/Input/DirectionResolver.cs
          scripts/KeyboardInputMap.cs
          tests/BattleCore.Tests/InputBufferTests.cs
          tests/BattleCore.Tests/DirectionResolverTests.cs
          tests/BattleCore.Tests/InputPipelineTests.cs
    修改: scripts/BattleScene.cs  scripts/CaptureHelper.cs
          scenes/Battle.tscn  .gitignore
          docs/ARCHITECTURE.md  docs/PROGRESS.md  docs/AGENT_HANDOFF.md
    ```
  - **网络注意**：本机直连 github.com:443 不通，需本地代理 `http://127.0.0.1:7897`。
    代理**偶发 502**，重试一次即可；最近一次成功命令：
    ```bat
    git -c http.proxy=http://127.0.0.1:7897 -c http.version=HTTP/1.1 push origin main
    ```
    （环境里另有沙箱代理 `127.0.0.1:51323`，对 github 返回 502，**不要**用它）
- **`.gitignore` 覆盖**：`.godot/`、`bin/`、`obj/`、`shots/`、`.vs/`、`*.user` 等。
- **构建产物**（被忽略，不影响源码）：
  - `bin/`、`obj/`（根目录、`core/BattleCore/`、`tests/BattleCore.Tests/`）
  - `.godot/`
  - `shots/`（验收截图：`input_p1p2.png` 双人输入、`input_paused.png` 暂停、
    `command_236a.png` 指令 236A、`command_66.png` 双击前；
    历史：`battle_01.png`、`battle_02.png`、`final.png`、`p02.png`）
- **安全备份**：`C:\Users\32360\Desktop\NewKOF_backups\NewKOF_pre_phase03a_20261107.tar.gz`
  （阶段 03A 开始前的完整工作区，含当时未提交的补修代码）
- **清理建议**：`bin/obj/.godot` 可安全删除，重新 `dotnet build` + `--import` 即可重建。
- **工作区状态判读**：以 `git status --porcelain` 的**实际输出**为准，不要凭文档猜。
  提交后应无输出；有新改动时它会如实列出，以它为准而不是以本节文字为准。
  若出现 `bin/`、`obj/`、`.godot/`、`shots/`、`.workbuddy/`，说明 `.gitignore` 被改坏。

---

## 7. 下一位 Agent 应优先阅读的文件

**按顺序阅读：**

1. `docs/AGENT_HANDOFF.md`（本文件）— 环境、命令、已知问题
2. `docs/ARCHITECTURE.md` — 第 4 节（D1–D88 决策）与第 5 节（未决定问题）
3. `docs/PROGRESS.md` — 已完成/未完成边界、722 项测试、阶段 09 安全入口
4. `core/BattleCore/Simulation/FixedStepScheduler.cs` — **阶段 02 核心**，理解时间调度
5. `core/BattleCore/Simulation/BattleSession.cs` — 输入帧号与状态帧号的绑定规则
6. `core/BattleCore/Combat/HitDetection.cs` — 三框几何 + **原始攻击序号**（K38）
7. `core/BattleCore/Simulation/BattleEvent.cs` — 事件契约与 EventId 边界（K40）
6. `core/BattleCore/Input/InputBuffer.cs` — **阶段 03A 核心**：边沿闩锁、两阶段提交、只读历史
7. `core/BattleCore/Input/IInputSource.cs` — 输入提交契约（Prepare/Commit）
8. `core/BattleCore/Input/DirectionResolver.cs` — SOCD 与相对朝向规则
9. `core/BattleCore/Commands/CommandRecognizer.cs` — **阶段 03B-1 核心**：方向压缩、匹配、冲突、缓冲
10. `core/BattleCore/Commands/CommandDefinition.cs` / `CommandCatalog.cs` — 指令数据与默认表
11. `core/BattleCore/Simulation/BattleSimulation.cs` — 内核入口 `Step()` 契约
12. `core/BattleCore/State/BattleState.cs` — 不可变状态与所有权
13. `tests/BattleCore.Tests/` — 十二个测试文件构成当前回归基线
14. `scripts/BattleScene.cs` — 表现层如何只读消费状态（**应保持极薄**）
15. `scripts/KeyboardInputMap.cs` — 键位映射，唯一接触 Godot 输入 API 的地方

**参考资料（只读，禁止修改）：**

- 仓库：`https://github.com/ikemen-engine/Ikemen-GO.git`，分支 `develop`
- 本地镜像：`C:\Users\32360\Desktop\Ikemen-GO\docs\combat-research\`
- **文档基线提交**：`4d007d6e1b72262115b120c4b25886b3ba4f9a57`
- **第二轮复核提交**：`5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`
- 重点文件：`22_NEW_KOF_ARCHITECTURE.md`（P0–P9 阶段）、`23_REUSE_DECISIONS.md`（决策表）

> 本地 `develop` HEAD 已前进到 `fb269c97…`，**与文档基线不同**。
> 阅读源码时以文档声明的提交为准。

---

## 8. 下一步可以安全执行的任务

### 可安全执行 ✅

1. ~~实现阶段 03 输入链路~~ **已完成（03A）**。后续若要改键位/加手柄，只动
   `KeyboardInputMap`（或新增 `GamepadInputMap`），**不要**把映射写进 `BattleScene` 或内核。
2. ~~提交阶段 03A 各轮补修~~ **已推送 `0be9919`、`f145275`、`bc048c8`、`0bd0c6d`**。
3. ~~阶段 03B-1 基础指令识别~~ **已完成并创建本地提交**：236A / 623A / 214B / 66、
   相对朝向与换边、冲突优先级、按键边沿消费、结果缓冲。
3b. ~~阶段 03B-1 补修~~ **已完成并创建本地提交**：手势消费抑制幽灵指令（D43）、
   帧连续性（D44）、构造期校验（D45）、朝向时序（D46）、观察者异常安全。
3c. ~~阶段 03B-1 最终补修~~ **已完成并推送 `33444f0`**：跨末方向帧幽灵指令（D47）、
   观察者失败封闭 `IsFaulted`/`Recover()`（D48）。
4. ~~阶段 03B-2：蓄力与扩展指令~~ **已完成并推送 `c098f40`**：蓄力指令（46A/28B/46C，D49）、
   双重/超必杀指令（236236A/214214B/623623A，D50）。**只处理输入与整数逻辑帧**。
4b. ~~阶段 03B-2 最终补修~~ **已完成并推送**（长蓄力解耦 D51、释放窗口 D52、
   一次性消费 D53、双重超时边界测试）。**03B-2 正式结项**。
4c. ~~阶段 04 入口：按角色指令表 / 消费接口~~ **已完成并推送**：识别进内核（D55）、
   裸按键指令（D56）、FighterState 扩展（D57）、状态机（D58）、角色配置（D59）、
   消费契约（D60）；**最终补修已推送**（快照只读包装 D61、非法状态两道门 D62）。
   **阶段 04 正式结项**。仍未做：序列指令的「按住方向 + 按键」容差锚点（K27）、
   招式判定/伤害/动画、运动系统。
4d. **阶段 05 入口**：先定定点数格式（ARCHITECTURE 第 5 节问题 2），再接移动/跳跃
   （`Airborne` 状态转换）与 `PositionX` 真实运动；判定框与事件流是阶段 06 入口。
   **不得**在 `BattleScene._Process` 重新引入时间累积；运动数值进 `FighterState` 时
   必须保持不可变快照契约（D57）。
4e. **阶段 08 已结项**（08A–08D + 最终补修 D100–D103）；**阶段 09A–09D 已全部交付并结项**
   （D104–D106 / D107–D109 / D110–D112 / D113–D116），阶段 09 最终补修（D117–D119，批量推进边界 /
   事件时序 / 结果原因一致性）已推送，**908 项测试**。
   阶段 10 安全入口（按依赖顺序）：① 正式比赛流程补全（3v3 队伍赛 / 选人立绘 / BGM 与演出）；
   ② 防御扩展（空中防御、拆投、防御反击）；③ AI（先做确定性脚本 AI，再做搜索式）；
   ④ 资源与动画管线（精灵/特效/音效，仍需保持 BattleCore 无 Godot 依赖）；
   ⑤ 联机回滚（必须先做 `BattleState` 序列化与版本迁移，当前**完全没有**）。
   **不要**在没有新决策的情况下改动 D96 的冻结语义、D97 的冲突表、D98 的相杀分界、D99 的实体顺序、
   D100–D103 的实例核账 / 冻结锚点 / 快照顺序 / 远程停顿入口。
   阶段 08 安全入口（按依赖顺序，详见 `PROGRESS.md` 阶段 07 总结）：① 比赛规则（多回合/计时/选人，
   建在 `RoundState` 之上）；② Hitstop；③ 投技；④ 飞行道具；⑤ 招式数据外置；⑥ 联机回滚。
   **不要**在没有新决策的情况下改动 D92/D93 的状态簇或 D89 的终局语义。
5. **为现有测试增加用例** — 只要不改动 `BattleCore` 公共契约。
6. **把 `CaptureHelper.cs` 移到 `tools/`** — 需同步改 `scenes/Battle.tscn` 的 `ext_resource`
   与 `NewKOF.csproj` 的 `Compile Include`。
7. **添加 `.sln`** — 纯工程整理。

### 需要先决策 ⚠️

8. **修改 `BattleState` 结构**（增加速度/状态字段）— 先读 `ARCHITECTURE.md` 第 5 节问题 1。
9. ~~**引入碰撞/判定框**~~ **已完成（D76/D84）**：AABB `FixedRect` + 三框职责 +
   原始攻击定义序号映射。改动前先读 K38。
10. ~~**引入事件流**~~ **已完成（D82/D83/D86）**：`(frame, eventId)` 契约、提交后投递、
   AttackActive 结算前视图。改动前先读 K39/K40。
10b. **SOCD 改「后输入优先」** — 必须先扩展 `FrameInput` 记录事件顺序，否则无法重放。

### 禁止 ❌

11. **不得**修改 `C:\Users\32360\Desktop\Ikemen-GO\` 仓库。
12. **不得**复制或逐函数翻译 Ikemen GO 源码。
13. **不得**使用 Godot 物理系统决定权威战斗结果。
14. **不得**在 `BattleScene._Process` 中重新引入时间累积/补帧/取整逻辑（见原则第 8 条）。
15. **不得**在 Godot 层保存输入历史或做 SOCD/指令识别（见原则第 9、10 条）。
16. **不得**擅自执行 `git commit` / `git push`（除非用户明确要求）。
17. **不得**用空类或未实际运行的测试冒充完成。

---

## 9. 交接自检清单

新 Agent 开工前请逐项核对，任何不一致都要先修正文档再写代码：

- [ ] `C:\Users\32360\Desktop\NewKOF` 存在，`project.godot` 可读
- [ ] `dotnet build` 在项目根目录返回 0 错误
- [ ] `dotnet test` 在 `tests\BattleCore.Tests` 返回「通过: 908」
      （若数量变化，说明有 Agent 改过测试，需查 `PROGRESS.md` 是否同步）
- [ ] `MatchSession.Advance` 仍传 `stopAfterCommit: () => !State.IsRoundLive`（D117）：
      终局帧之后不得再提交冻结帧；`TotalSteps` 只随 `CommitStep` 增加
- [ ] `MatchSession.OnFrameCommitted` 的计分与 `Validate` 仍在 `_eventsCommitted` 之前（D118）：
      调换顺序会让观察者读到旧 `MatchState`，并让观察者异常吞掉计分
- [ ] `MatchState.RecordRoundResult` / `Validate` 仍调用 `RoundState.ValidateOutcomeReasonPair`（D119）：
      不要在比赛层另写一份结果/原因 switch
- [ ] `core/BattleCore/BattleCore.csproj` 中**没有**任何 Godot 引用
- [ ] `scripts/BattleScene.cs` 中**没有**累加器/补帧/取整代码（只有 `_session.Advance`）
- [ ] `scripts/` 下**没有**任何权威判定逻辑、**没有**输入历史/SOCD 实现
- [ ] `FrameInput` 的帧号恒等于 `BattleState.Frame`（`BattleSession` 会抛异常，测试守护）
- [ ] `InputBuffer.History` 强转 `List<FrameInput>` 必须为 null（只读包装未被改回裸列表）
- [ ] `history[^1].Frame == CurrentState.Frame - 1`（`IsAlignedWith`），不用 `Count == Frame`
- [ ] `BattleSession` 中 `CurrentState` 只在 `Commit` 成功后才赋值（`nextState` 是局部变量）
- [ ] 输入只有两条合法路径：`IInputSource`（两阶段）或幂等委托；`Take()` 不得被表现层当委托用
- [ ] 指令识别只在 `core/BattleCore/Commands/`；`scripts/` 只读取 `LastMatch` 显示，不做判定
- [ ] 方向历史按「变化」压缩，每个条目用**当帧朝向**解析；换边不得重算历史条目
- [ ] 蓄力匹配读「释放挂起」槽位而不是历史首条目（D51）：长蓄力条目被裁剪仍能识别，
      `MaxSequenceFrames` 不约束蓄力；挂起槽位 = 每指令一个，内存恒定
- [ ] 释放窗口语义（D52/D54）：中立/尾段容忍、无关方向立即失效、不足不补、按回蓄力方向重新计数、
      尾段必须属于本次释放之后（下界）
- [ ] 产生过候选的蓄力指令挂起立即作废（D53）：同一蓄力不得二次触发
- [ ] 识别状态为不可变 `RecognitionState` 并随 `FighterState` 进快照（D55）：
      `Advance` 纯函数、结构化相等、Step 内零帧延迟完成识别→消费→推进
- [ ] 识别快照的五个公开集合是只读包装（D61）：强转 List/数组得 null、
      `IList` 写抛 `NotSupportedException`、旧快照不被污染、新旧状态不共享可写底层
- [ ] 非法 `FighterLogicState` 两道门拒绝（D62）：`Validate` 与 `Tick` 都用 `Enum.IsDefined`
- [ ] 权威位置/速度一律 `FixedPoint` Q16.16（D63）：加减 checked、乘除 Int128、取整向零截断、
      溢出抛异常；`PositionX: -120` 经隐式转换 = -120 世界单位（不是原始值）；
      浮点转换只出现在 Godot 显示层且不写回
- [ ] 地面运动（D65）：仅站立待机移动；蹲下/动作三阶段原地；朝左按前 X 减小；
      SOCD 复用 `DirectionResolver`，运动系统不实现第二套左右消解
- [ ] 运动配置（D64/D66）在 `MovementDefinition`（构造期校验），不在状态机散落速度常量、不在 Godot 计算
- [ ] 跳跃链路（D67/D68/D69）：起跳 = 「上」边沿（`UpHeldLastFrame` 随快照携带，防自动连跳）；
      PreJump 不可取消不消费；类型/水平方向在起跳帧按当帧输入锁定；积分顺序固定
      （vy−g → 坐标 → 触地）；落地帧不消费、次帧消费——帧语义由测试逐值 pinned
- [ ] 场地与双人（D70/D71/D73）：候选 X 统一钳制（含空中）；推挤仅双方非空中、
      对称分配、余数归 P1、**墙角残差再分配（贴墙 640 → 对方 580，不残留 582）**；
      **帧开始双方都在地面时禁止单帧交换左右（防高速穿越）**，越身/落地帧以候选顺序为准；
      朝向帧末更新、仅地面待机、等距保持；输入始终按帧开始朝向解析（D46 不变）
- [ ] `StageDefinition` 只接受 GroundY=0（D74）；`JumpKind` 在 Validate 完整枚举校验（D75）
- [ ] 攻击判定（D76）：`FixedRect` 正面积重叠（边接触不算）；Hitbox 仅 Active 配置帧范围生效；
      镜像只按权威 Facing；不检测自己；Godot 调试框只在顶层节点绘制（父节点 _Draw 会被背景遮挡）
- [ ] 结算（D77–D80）：高度表 GuardCovers 唯一事实来源；防御 = 站/蹲待机 + 按住后（帧开始朝向）；
      命中 max(0, HP−Damage) + Hitstun；双方结果并行解析统一应用（无先手）；空中被击跳过
- [ ] 去重与事件（D81–D83）：同实例（攻击者+发动帧）对同一目标只结算一次（被防御也算）；
      EventId = Frame×16+帧内序号；事件由 Step 产生、Session 提交后才投递（失败帧零事件）；
      eventsCommitted 异常进入 Faulted；Recover 不重发（消费者按 EventId 去重）
- [ ] 补修契约（D84–D86）：`AttackContact.AttackIndex` = **原始**攻击定义序号（结算必须走
      `GetActiveHitboxesWithIndex`，同帧多框取最小序号）；`Hit.Amount` = 实扣伤害
      （`Health前 − Health后`，不是配置伤害）；`AttackActive` 取**结算前**视图且每实例一次；
      `MaxFrameForEventIds` 越界显式失败
- [ ] 收尾契约（D87–D88）：`AttackActive` 的 MoveId 来自结算前快照（同帧互中被打断仍非空；
      `Add` 对空 MoveId 抛异常）；`GetActiveHitboxesWithIndex` 非空结果不可强转 List/数组，
      `IList<T>` 与非泛型 `IList` 写操作抛 `NotSupportedException`
- [ ] 回合契约（D89）：`BattleState.Round` 三字段自洽（`Validate`）；KO 只依据**结算后**最终体力，
      双方同帧归零 = DoubleKO；终局 `Step` 冻结（帧号+1、角色/回合/事件不变）；KO 事件每回合各一次
- [ ] 连段契约（D90）：连续性看**结算前**受击延续状态、重置看**帧末**状态；硬直归零帧不算延续；
      防御不计数并清空；同一实例不重复计数（D81）
- [ ] 取消契约（D91）：规则来自 `MoveDefinition.Cancels`（不在状态机硬编码招式名）；
      窗口 = 经过帧数 + 阶段；确认必须更早帧且同实例；每帧至多取消一次；新实例 `MoveStartedFrame` = 当帧
- [ ] 击退与击飞（D92/D93）：击退位移只在运动阶段逐帧施加（经过 D70/D73）；方向 = 远离攻击者；
      击飞当帧 Y=0 且 vy>0（唯一例外）；空中受击不携带 JumpKind、不可防御；
      落地 → Knockdown(knockdownFrames) → Wakeup(wakeupFrames) → Standing；倒地 Hurtbox 降为蹲下高度
- [ ] 推挤资格（D94）：空中判定只有 `IsAirborneLike()`（Airborne/AirHitstun）；空中不参与地面最小间距，
      但 D70 边界照旧；落地帧按候选顺序建立新地面顺序，此后地面帧防穿越
- [ ] 击退摩擦（D95）：`GroundKnockback` 或 `BlockKnockback` 任一 > 0 时摩擦必须 > 0（构造期拒绝）；
      不放宽 `FighterState.Validate`
- [ ] 命中停顿（D96）：命中/防御当帧结算，后续 N 帧冻结（动作/硬直/击退/空中积分/取消窗口），
      第 N+1 帧恢复；双方同值、同帧多来源取最大；冻结帧只推进输入识别；
      `AttackActive` 快照跳过冻结帧；取消窗口用 `MoveElapsedFrames`
- [ ] 投技（D97）：数据在 `MoveDefinition.Throws`；判定 = Active + 窗口 + 目标可投 + 面前 + 距离；
      不看防御；空中/倒地/起身/PreJump 一律不可投；同一实例只结算一次；
      互投冲突双方都不成立；打击优先于投技；位移经 D70/D73 钳制
- [ ] 相杀（D98）：攻击框正面积重叠 **且双方都没命中受击框** → 双方进 Recovery、无伤害、
      一条 `StrikeClash`；有人真正命中时按 D80 结算（互中/单方命中），不判相杀
- [ ] 飞行道具（D99）：实体在 `BattleState.Projectiles`（只读、ID 单调）；生成当帧不运动不判定；
      阶段顺序 近战 → 投技 → 投掷物 → KO；P×P 同级抵消；P×F 命中即消失、每目标每帧至多一枚；
      实体与发射者状态解耦
- [ ] 冲突裁决顺序为「优先级降序 → 序列长度降序 → ID 序数升序」，与定义顺序无关
- [ ] 胜出指令标记「末方向帧号」已消费（`ConsumedEndFrames`），落败指令不得幽灵触发
- [ ] `frameCommitted` 传入的是帧开始状态（`stateBefore`），其 `Facing` 是当帧输入朝向
- [ ] `Observe` 帧号严格逐帧连续（首次任意非负），非法帧先抛后不改内部状态
- [ ] 攻击实例掩码（D100）：离开招式或换实例就清零；同一实例 Active→Recovery 保留；`Validate` 不放宽
- [ ] 冻结与推挤（D101）：单方冻结由未冻结方承担缺口；双方冻结不动；冻结结束恢复对称分摊；D94 空中资格不变
- [ ] 相杀事件（D102）：两份结算前快照先于 `ApplyStrikeClash`；首帧相杀仍有 2 条 `AttackActive`，顺序在 `StrikeClash` 之前
- [ ] 远程停顿（D103）：`ProjectileBlocked` 与 `ProjectileHit` 共用 `ApplyRemoteHitstop`；只冻目标、取 max、N 帧精确
- [ ] 选人与比赛流程（D110–D112）：`FighterCatalog` 数据驱动、四种选人组合含镜像、界面按键不泄漏进
      战斗缓冲、每回合全新 InputBuffer、过渡/终局不推进战斗帧、HUD 只读权威状态
- [ ] 回合计时（D107–D109）：`BattleState.RoundTimerRemainingFrames` 权威时钟、5940 帧精确递减、
      Hitstop 帧扣时 / 暂停与未提交帧不扣时、KO 优先于 Time Over、比例用 checked long 交叉相乘、
      `TimeOver` 只在归零帧一条、`RoundEnded` 恰好一次、`RoundState.Reason` 区分 KO 与超时
- [ ] 多回合比赛（D104–D106）：每回合独立 BattleSession、跨回合事件身份 `(RoundNumber, EventId)`、
      计分只在 `RecordRoundResult` 一次发生、DoubleKO 不加分、终局禁止再开回合、新回合全新 InputBuffer
- [ ] JSON 加载（D113–D116）：Schema v1、整数分数、未知字段/缺失必填/重复 ID/非法窗口全部报错并带路径、
      `FighterDataLoader` 不引用 Godot、Kai/Rei 与 `DemoRoster` 逐字段等价、导出预设含 `*.json`
- [ ] 阶段 09 集成（场景 A–E）：完整比赛→重开、Time Over 比例裁决、连续 DoubleKO、镜像双弹对撞、
      改 JSON 伤害改变结果、10000 帧确定性、30/60/144fps 一致、`StepExact`/`Advance` 等价
- [ ] `docs/ARCHITECTURE.md` 第 4 节决策（D1–D116）与代码实现一致
- [ ] `docs/PROGRESS.md` 已完成项与实际代码一致

**工作结束时必须做的事：**

- [ ] 更新 `docs/PROGRESS.md`（已完成/测试状态/下一阶段）
- [ ] 更新 `docs/AGENT_HANDOFF.md` 第 4/5/6 节
- [ ] 若做了架构决策，写入 `docs/ARCHITECTURE.md` 第 4 节，并从第 5 节移除
- [ ] 实际运行测试并在文档中记录真实结果（**不得编造**）


## 阶段 11A：回调与对撞定位（D129/D130）
- D129：1v1/3v3 的 framePresented 与 eventsCommitted 共用发布守卫。比赛计分、校验与战斗帧提交先完成；回调不能重开、返回选择或开启下一回合/交锋。异常原样传播并保留 BattleSession 故障封闭。
- D130：飞行道具对撞在运动后、实体移除前采集两枚实体中心的定点中点，以 EventId 关联只读 EventAnchor，经 BattleStepResult、已提交会话和 PresentationFrame 传到 FeedbackGeometry。多次对撞各自定位，不改变事件内容、顺序、判定和 BattleState。
- 旧构造路径的可选锚点参数默认空；StateVersion=13 / CoreVersion=14 保持，因为权威状态与规则未变化。阶段 11B/11C/11D 尚待完成。


## 阶段 11B：空中防御（D131–D133）
- D131：正常 Airborne + 帧开始朝向解析的后输入可防 High/Mid，Low 不可防；AirHitstun、PreJump、动作、倒地、起身不授予防御。近战与飞行道具共用 CanGuard。
- D132：AirBlockstun=12，保留跳跃类型与空中速度、重力积分；计时归零恢复 Airborne。未归零落地转 Blockstun，剩余计时保留，落地速度清零。Hitstop 分支冻结运动与计时；不属于受击连段延续。
- D133：沿用 Blocked/BlockstunStarted/ProjectileBlocked；远程防御只冻结目标。Kai/Rei 增加 air_guard 与 air_guard_hurt 姿态，AirBlockstun 映射后者，缺配置显式回退 hurt。
- StateVersion=14（新增权威逻辑状态），CoreVersion=15（空防规则）；未实现跨进程快照迁移。专项与关联 Debug 回归 377 项通过；1v1/3v3 真实图形集成留在 11D。11C 尚未完成。


## 阶段 11C：三帧拆投窗口（D134–D138）
- D134：LP+LK 同时按住且组合产生新的按下边沿才拆投；上一帧按钮来自 FighterState.RecognitionState.HeldAttacks。长按不自动触发。
- D135：普通投技默认 Techable=true，旧 JSON 缺字段同样默认 true，可显式 techable=false 保留不可拆投规则。Schema v1 新增可选布尔字段，类型错误由 JSON 加载器拒绝。旧 D97 即时结算专项夹具明确使用不可拆投配置，断言保持；真实 JSON 投技测试增加窗口期不扣血断言后再验证完整伤害。
- D136：BattleState.PendingThrow 是不可变待决抓取，包含双方、攻击实例发动帧、MoveId、抓取帧和不可变 ThrowDefinition（含 ThrowId）。剩余窗口由抓取帧与当前帧计算。T、T+1、T+2 有效，T+2 末尾未拆则扣血、倒地、Hitstop；T+3 不可逆转。
- D137：待决期间双方动作/运动锁定，输入历史继续推进，窗口按已提交逻辑帧计数（Hitstop 不延长）。独立飞行道具继续运动/碰撞/命中；任一方被弹命中取消未完成抓取，同帧已结算的投技不回滚。Time Over 仍在攻击/投技/飞行道具之后，终局清除待决状态。新回合/交锋使用全新状态。
- D138：ThrowTech=17，与 ThrowClash 区分，源为拆投方、目标为原投技者，携带 MoveId、ThrowId、帧和唯一 EventId。成功双方回地面，向外各分离8单位且受墙角钳制，清空动作、生成掩码、连段与倒地计划；青色火花。失败沿用 D97 伤害/倒地/命中确认/停顿路径。
- StateVersion=15（PendingThrow），CoreVersion=16；没有跨进程快照序列化与迁移能力。Debug/Release 全量各1072项通过、无跳过；核心与宿主 Debug/Release 构建通过。
- 图形运行已实测 Kai vs Kai：shots/p11_airguard.png 中 P2 AirBlockstun、双方1000HP；shots/p11_throwtech.png 中 ThrowTech P2→P1、双方满血、分离至±38。完整11D对局与全部图形场景尚未验收，不宣称阶段11正式完成。

## 阶段 11D 集成验收记录（D139）
- Git：11A `29a46e8`，11B `6b0adaf`，11C `38d4baf`，均已独立推送。11D 追加了空中按后姿态解析、抓取提示、实际墙角及旧 JSON 配置验证。
- 最终测试：Debug **1078/1078**，Release **1078/1078**，均失败0/跳过0。原1031项测试全部保留，新增47项。随合法状态增加，将未定义状态用例从12改为13；D97即时投技夹具显式使用不可拆投配置；JSON投技用例增加待决不扣血断言，原伤害/倒地/事件断言保留。
- 四构建：BattleCore Debug/Release、NewKOF Debug/Release 全部成功，0警告0错误。测试构建仍有原有 CS8600 / xUnit2029 两条告警。
- Godot mono 4.7.2 无头导入成功；真实 Vulkan / RTX 3060 图形运行截图逐张检查：`shots/p11_airguard.png`、`p11_landed.png`、`p11_groundguard.png`、`p11_pending.png`、`p11_throwtech.png`、`p11_doubleko.png`、`p11_duel_win.png`、`p11_team_airguard.png`、`p11_team_tech.png`、`p11_team_win.png`、`p11_team_draw.png`。
- 图形实测：Kai vs Kai 空防满血、Hitstop、落地回Standing；地面防御；抓取待决提示；拆投青色火花和确定性分离；窗口结束投技KO；下一回合；MATCH WIN。队伍赛首名空防与拆投、逐交锋换人、投技KO后TEAM WIN、同帧互中最终TEAM DRAW。快速终局只用既有 `--hp=30` 调试参数，正式招式数值未改。
- 调度：30/60/144fps 的10000帧拆投测试与StepExact结果一致；空防调度/中间快照、待决抓取快照、D80/D89/D97/D117/D127/D128与其余旧专项均包含在全量回归中。图形一次启动出现过1帧积压丢弃告警（现有宿主5步预算），不将渲染帧当作权威帧验收。
- 阶段12前置：AI只能输出权威FrameInput；需理解AirBlockstun、三帧PendingThrow窗口、输入边沿与Hitstop，不可根据动画结束控制规则。阶段12未开始。

- 结算边界补修：T+1弹丸命中取消未完成抓取；T+2先结算投技再处理弹丸，保留既有优先级。新增失败复现发现倒地转地面受击后的旧起身计划残留，现于全部结算后统一归一化清理。PendingThrow构造还校验双方地面状态与抓取实例一致。

### 阶段 11 最终交付状态
11A/11B/11C 已实现并分别提交推送；11D完成本节所列最终回归与真实图形验收。以上1078项为最终基线，覆盖旧1031项，新增47项。独立代码复核未发现尚待处理的正确性问题；投技/弹丸同帧非法落地计划已由失败复现驱动修复并通过全量回归。未发现重大回归。此前“11D尚未验收”等段落为分阶段历史记录，以本节最终记录为准。阶段12未启动。


## 阶段12A：观察与输入事务（D140–D142）
- D140：AI只接收已提交BattleState和缓存FightRoster的只读AiObservation，未提交真人输入仅由组合器持有，不传给策略。状态与规则不变（StateVersion15/CoreVersion16）。
- D141：AiPolicyState独立格式v1携带帧、种子、动作计划/索引、冷却、威胁时刻与最多121帧观察历史；集合复制只读，ContentEquals可逐项比较。内存恢复必须同时还原BattleState、两席策略快照与相同角色/策略配置；不声称跨进程录像或回滚已实现。
- D142：AiInputSource拥有一份完整FrameInput事务；Prepare缓存双方候选且不提交策略/输入历史/随机数。Commit先检查完整输入和原始InputBuffer一致，再提交具体InputBuffer及预验证策略状态。仅组合具体InputBuffer，不接任意可能抛异常的子输入源，避免真人先提交、AI后失败。输出历史只保留600帧；完整录像由外部逐提交帧收集。


## 阶段12B：合法决策与指令（D143–D145）
- D143：AiCommandPlanner读取角色真实CommandDefinition，生成不可变相对方向脚本；每帧按当前Facing转InputBits。前后释放按钮、支持普通/单方向/序列/双重/多按钮/蓄力；最多4096脚本帧，无法满足时限或识别历史时返回空计划，择招跳过该候选。
- D144：AiController实现输入型策略，稳定优先处理终局、待决抓取、受限状态、防御、稳定脚本、攻击机会和空间控制。读取延迟观察与反应计时，不读取当前真人输入。硬直/Hitstop不新发招；空防和高低防御均输出真实方向；投技/拆投均经原有指令与战斗规则。
- D145：实际角色招式按固定序数遍历，距离/前摇/收招/伤害/远程/投技评分只用于输入选择；不改战斗状态。未支持的计划跳过，无合法招式时接近/观察；角色与指令数据只在载入时解析。专项：指令16项、实际战斗策略20项通过。StateVersion15/CoreVersion16不变。


## 阶段12C：难度与战术（D146–D148）
- D146：四档Profile集中管理观察/反应/决策间隔、防御/攻击/投技/拆投/失误/反击概率（千分数）、冷却与偏好距离。Easy/Normal/Hard/Expert普通反应18/12/7/4帧，观察4/3/2/1帧，决策8/6/4/2帧。拆投是公开待决事件的独立快速反应通路，延迟4/3/2/1帧、概率100/300/550/800；因此简单/普通通常赶不上3帧窗口，困难/专家也非必拆。
- D147：固定整数xorshift32；种子按玩家/回合或交锋/槽位稳定派生，独立席位不共享随机状态。Prepare仅计算候选种子，Commit才落定。无系统时间、线程调度、Guid或Random.Shared。
- D148：进攻型提高攻投与贴身倾向；防守型更重防御、远程与距离；均衡型在落后或时间紧时加压。所有调整仅选择输入，不改HP/伤害/硬直/判定。固定300帧实测三种战术输入日志两两不同，Easy与Expert不同，同配置同种子重复一致。当前配置/控制器/指令关联专项66项通过。
- Git网络状态：12A `bd74407`、12B `bcbb500` 已本地提交；GitHub HTTPS多次连接超时/重置，推送未成功，不把缓存origin/main当作已同步证据。后续仍需核实远程。


## 阶段12D：宿主接入与验收（D149–D152）
- D149：比赛规则仍为1v1/3v3，控制方式独立配置。模式/选人/选队页F6切P1、F7切P2 Human/AI，F8循环难度，F9循环战术，F10切固定种子队伍。角色与阵容可手选；任意手动修改队员会覆盖种子阵容。种子阵容从实际Catalog ID排序选择3槽，允许重复，界面显示预览。CLI `--p1=ai --p2=ai --ai-difficulty=Expert --ai-tactic=Offensive --ai-seed=12345 --ai-seeded-teams` 可指定演示配置；`--ai-auto-next`仅演示时自动进入下个回合/交锋。
- D150：BindDuelRound/BindTeamBout按当前角色、回合/交锋和槽位新建输入组合器与策略。重开清空脚本和观察历史，配置保持且种子稳定重建；返回选择清空旧源。暂停由原Scheduler控制，不调用Prepare/Commit。HUD读取组合后的LastInput、控制类型、难度、角色、战术、Action/TargetMove。原键盘InputBuffer的电平/边沿与历史语义未改。
- D151：观察历史最多121帧，配置延迟超过121构造即拒绝。快照带Player/Scope，恢复及候选都检查席位/回合与角色/帧；拒绝错位。外部非法修改真人采样导致Commit拒绝后可显式DiscardPrepared再重备，不消费策略或随机数。含上方向且当前地面规则会优先起跳的招式计划不被控制器选择，回退至其他招式或接近；不修改起跳/招式规则。远距离加入有限接近决策，避免双AI无限飞行道具相消。
- D152：10000帧高HP持续战斗中，每条执行路径重新运行AI决策，比较单帧/7帧StepExact及30/60/144fps Advance逐帧输入、策略内容、角色和事件；独立恢复策略快照、离线不运行AI重放输入。完整1v1/3v3另逐提交帧比较比赛状态、BattleState全部权威内容与事件/策略/最终结果。没有拿预录输入替代实时AI跨帧率验证。
- Godot真实Vulkan/RTX3060截图：`shots/p12_ai_duel.png` Expert/Offensive AI双方，真实攻击KO至P2 MATCH WIN；`p12_ai_team.png` Hard/Balanced双方种子阵容，5场交锋后P2 TEAM WIN（最后队员900HP）；`p12_human_ai.png` P1真人输入vsEasy P2，`p12_ai_human.png` Normal P1vs真人P2，均真实KO并MatchFinished。全部满血1000开始，未用改伤害或强制KO；验收时钟用既有`--match-time=15`。
- 真实图形首次暴露双远程AI满血相消至TimeOver，已修复主动接近并以原种子回归；正常TimeOver仍保留。独立复核发现并修复观察延迟超历史永久等待、事务失败恢复、候选身份与上方向地面招式循环问题。
- 权威StateVersion15/CoreVersion16保持，AI策略格式v1；不宣称正式跨进程序列化/录像/联机回滚。未来回滚必须同时恢复BattleState、两席AiPolicyState、相同Profile/Tactic和角色定义，以及外部输入记录游标。阶段13未开始。

### 阶段12最终验收记录
- Debug **1172/1172**、Release **1172/1172**，失败0/跳过0；原1078项测试文件与断言均保留，新增94项。核心Debug/Release、宿主Debug/Release四构建通过，0警告0错误；测试编译仍有原两条CS8600/xUnit2029告警。
- Godot无头导入成功；真实图形除上列完整对局外，还验证 `shots/p12_human_team_ai.png` 真人vs电脑三人队伍至TEAM WIN；`p12_restart_return.png` 暂停60个渲染帧逻辑帧保持91，恢复后继续；F5重置至帧1，ESC返回选人帧0，重新确认后AI继续新比赛。
- `shots/p12_team_reconfirm.png` 验证双方READY后F10改变种子阵容，双方确认被清除。F6/F7在种子阵容下切控制、手动编辑覆盖种子阵容也会清除受影响的确认，避免未经重新确认开赛。
- 最终完整实时AI确定性：每帧输入、两席策略内容、BattleState、事件、MatchState/TeamMatchState、终局结果均在单帧/7帧StepExact与30/60/144fps Advance之间比较；各路径重新决策。10000帧持续战斗、种子复现、策略中途恢复及不运行AI的输入重放分别验收。
- 单帧成本有界：最多121帧历史、最多4096帧脚本、仅对当前角色已缓存配置进行稳定顺序评分；没有未来战斗分支模拟、每帧JSON解析、线程或ML。未给出脱离环境噪声的微基准数字。
- 本阶段未修改FighterState/BattleState/BattleSimulation/伤害与比赛计分规则，StateVersion15/CoreVersion16不变；AI策略v1。后续恢复仍要求相同不可变角色定义和Profile/Tactic，比较策略内容使用ContentEquals。
- GitHub中途网络超时曾阻塞推送，随后网络恢复，12A `bd744078f4c193624fbfe1e3d86e32ca3b33367c`、12B `bcbb500f3bf7a64a379e00eec390d4fa3bc1649f`、12C `9eea512e132ea1b5e2438294d65927818870736f` 已成功推送。12D最终提交用git log核实，交付时再次检查本地/远程HEAD。
- 阶段12开发与本地验收完成；没有已知重大回归。阶段13未启动，已有统一输入接口与独立策略快照可供后续需求使用；不提前假设其范围。

### 阶段13A 交接
- 本地输入与导出位于 Git 忽略的 `local-mugen/` 和 `data/imported-characters/`；第三方资源禁止直接推送。导入与预览命令见 `docs/MUGEN_IMPORT.md`。
- SFF v1 视觉数据和 AIR 的分析、图集、预览与可选表现绑定已实现；SFF v2 未实现。重复 Action 和 Sprite 使用首条并记录诊断，缺图不进入判定。Terry 只有视觉数据，不是可操作角色。
- 基线 StateVersion 15 / CoreVersion 16 不变。13B 的角色战斗配置、规则映射及授权素材交付尚未开展。

### 阶段13B 交接
- 视觉覆盖 `--p1-visual=terry98` / `--p2-visual=terry98`；可使用对应 `--p1-visual-fighter=Kai` 限定队员。本地绑定仍在忽略目录，Terry 视觉只是 Kai 战斗配置的技术验证。
- v2 绑定、纹理缓存、闪白、镜像与回退见 `docs/MUGEN_IMPORT.md`；原创资源烟测 `res://tests/fixtures/mugen/SpriteSmoke.tscn`，附加 `-- --gpu-pixels` 验证实际渲染颜色与透明。
- 现有 1175 项全部保留，Debug/Release 各 1188 通过；实际 1v1 / 3v3、换人、空防、拆投、投中及人机运行记录见 PROGRESS。导出模板缺失，发布包加载尚未验证。
- 13C 可继续人工确认临时代用动作、角色专属动画与战斗配置及素材授权；本轮不实现 13C。

### 13C-A 续接（2026-11-10）
- 工具：`tools/MugenImporter/mugen_importer/action_audit.py` 与 `action_preview.html`，命令及限制见 `docs/MUGEN_IMPORT.md`。预览为独立本地 HTML，含内嵌图集，无需接管现有浏览器 URL。`browser_acceptance.py` 主动启动独立有窗口 Edge，先跑原创异常夹具再读真实 Terry；使用 Playwright 控件与像素断言，非静态页面烟测。
- 最终命令从 tools/MugenImporter 执行：`python -m unittest discover -s tests -v`（30通过）；`python browser_acceptance.py --manifest ../../data/imported-characters/terry98/manifest.json --evidence ../../shots/13c-a`（35通过）。本地图片/自动化结果/HTML在shots/13c-a，不提交第三方图片。
- Terry仍有126个缺图帧、4个透明图片引用、104个原点警告、重复动作5061/5910和重复Sprite30583,0；工具准确显示这些缺陷，不意味着原素材修复。对合法共享不报错；异常原点/超大图片仅警告需人工复查。所有原资源文件哈希在重复生成前后相同。
- 开始B前审查现有Terry binding：重攻击210、特殊1000/1100、下段430及投技-999仍是13B临时映射/回退。必须从原素材确认语义后绑定，不能增加Terry战斗规则；StateVersion15/CoreVersion16保持。保留project.godot既有工作区修改，阶段提交只纳入相应文件。
- A已提交并推送：`e4ea3e10a196e9c4561dca365eb8825f1b88caf8`。B开始后的未提交工作：profiles/terry98.binding.json和本地binding修正站防150/空防132/空防受击152/升龙1200（1100实际是Burn Knuckle）；原binding备份local-mugen/13c-b-binding-before.json。真实Godot623注入已显示1200，截图shots/13c_b_rising.png；仅属B局部验证，未通过B/C及完整13C，详见PROGRESS.md末节。
- 未提交的SpriteTimeline修复非循环末尾零时长帧错误显示；新增失败复现后相关17项专项测试通过。B仍须完成真实Godot动画连续性、边界及多场景验收，C尚未开始。
- 防御姿态表现层checkpoint `1a1d3b9` 已推送：在Blocked/ProjectileBlocked事件锁存姿态，配置guard_crouch=151；站/蹲防、松键保持及左右席蹲防有Godot证据。21项专项通过；连续/多段防御、剩余B验收及C尚未完成。详情见PROGRESS末节和STAGE13C_B_ACCEPTANCE.md。

### 13C-B 正式验收交接（2026-11-13）

- 九项结果和本地复现参数、GPU 图像、逐帧日志见 `docs/STAGE13C_B_ACCEPTANCE.md`。工作区 `project.godot` 既有差异继续保留。
- C 从投技结果驱动的双方演出、飞行道具实体外观及现有事件特效入手。现有投技绑定明确回退，飞行道具在 F2 开启时可显示权威碰撞盒。B 的角色动画与场景证据已通过，C 的演出独立验收。

### 13C-C 正式交接

- C1 `c23b2b4`，C2 `d6ef764`，C3 为 C 阶段最终验收提交。复现参数、图像与日志位置见 `docs/STAGE13C_C_ACCEPTANCE.md`。
- 应用新的 Terry 本地视觉配置时，从 `tools/MugenImporter/profiles/terry98.binding.json` 更新本地绑定。旧绑定没有可选投技/飞行道具条目时使用兼容回退。导入的第三方素材继续留在忽略目录。
- `--entity-audit` 与 `--visual-audit` 一起启用时记录权威抓取和投射实体信息。`--sprite-frame-audit` 记录实体绘制和反馈事件，均只供验收。

### 13C 冻结与阶段 14 交接

- 13C 封版复现与工程设置记录见 [STAGE13C_FREEZE.md](STAGE13C_FREEZE.md)，原基线由 `stage-13c` 指向。
- 先按 [阶段 14 计划](superpowers/plans/2026-11-13-stage14-state200.md) 执行 14B 的参考轨迹核对。State 200 的动画与攻击框有静态证据，原版非对称停顿、伤害表达式和同招重进不可直接套用现有 Kai/Rei 数据。

### 阶段 14 验收与交接

- `TerryS200` 为显式 1v1 实验规则。用 `--p1-fighter-file` / `--p2-fighter-file` 指定生成数据。各席位的 `--p1-visual` / `--p2-visual` 独立选择视觉。默认目录和 3v3 阵容保持封版行为。
- 原引擎证据在 `local-mugen/stage14-reference-replay/results/`，补充持续蹲防在 `local-mugen/stage14-reference-held/results/`。Godot 图像、权威日志和逐帧对照在 `local-mugen/stage14-validation/`。按 [验收矩阵](STAGE14_ACCEPTANCE.md) 和 [命令](../tools/Stage14Validation/README.md) 复现，使用新证据目录。
- 后续可先取 State 210/211 的真实参考行为，覆盖近身 State 215 优先、模式分支和更长的有效窗口。静态审查在 [原引擎基准](STAGE14_REFERENCE.md)。守势惯性、完整受击框、脚本控制器和取消的范围见验收矩阵。保留原有 `project.godot` 工作区差异。

### 阶段 15 交接

- 生成目录 `data/imported-characters/terry98-stage15-data/` 的 `default.fighter.json`、`mode2.fighter.json` 同时提供 `5A` 和 `5B`。对应视觉别名 `terry98-stage15-default`、`terry98-stage15-mode2`。保持阶段 14 的独立配置与冻结证据。
- 原引擎规范轨迹、分数距离补测及四个互动复验都在 `local-mugen` 的阶段 15 目录。Godot 输出在 `local-mugen/stage15-validation/`。按 [阶段 15 验收](STAGE15_ACCEPTANCE.md) 和 [取证命令](../tools/Stage15Validation/README.md) 用新目录复现。

### 阶段 16 交接

- 两套 `terry98-stage16-data/{default,mode2}.fighter.json` 通过显式席位覆盖载入，对应 `terry98-stage16-default` 与 `terry98-stage16-mode2` 视觉别名。实验范围为普通地面选招，包含中立跳避让验证。历史 TerryS200、阶段 15 配置与默认阵容保持。
- [阶段 16 正式验收](STAGE16_ACCEPTANCE.md) 记录 58 个 Vulkan 固定帧场景、实时 30/60 FPS、165 个 C# 专项及 1261 个全量测试。阶段 14/15 和 13C 冻结门禁通过。原引擎 46 个标准场景、6 个防御释放场景、4 个同席双键场景均有本地轨迹与校验哈希，复现见 [原引擎基准](STAGE16_REFERENCE.md)。
- 原版完整模式选择、脚本取消、同招重进、原脚本随机伤害与守势移动仍为后续范围。保留原工作区 `project.godot` 差异和第三方资源诊断。

### 阶段 17 交接

- 阶段 17 动态实验配置使用显式角色文件 `terry98-stage17-data/{default,mode2}.fighter.json` 和各席视觉别名 `terry98-stage17-default`／`terry98-stage17-mode2`。`--damage-seed` 设定 1v1 实验初态，`--damage-audit` 只读提交状态。旧角色与固定样本仍走原规则。
- 原版取证 81 份，运行、快照、图像和已知差异见 [阶段 17 验收](STAGE17_ACCEPTANCE.md) 和 [原引擎基准](STAGE17_REFERENCE.md)。完整 Terry MAX、共享全局 RNG 逐样本匹配和取消控制器不在本轮动态配置范围内。
- 近身 205/215、原版模式交互、动态反击变量及 RNG、取消、守势惯性和空中规则仍在后续范围。继续保留原 `project.godot` 差异及素材诊断。

### 阶段 18 交接

- 新配置 `terry98-stage18-data/{default,mode2}.fighter.json` 通过 1v1 的显式角色文件参数载入，分别用视觉别名 `terry98-stage18-default`／`terry98-stage18-mode2`。命令 `--reentry-audit` 只读记录已提交的招式实例、命中与格挡确认及最近受击实例。生成、绑定安装与 Vulkan 复跑见[阶段 18 验收](STAGE18_ACCEPTANCE.md)。
- 本阶段范围为两种人类站轻拳的显式重进。原版连续防御、动态受击框、方向跳跃及其他取消属于已记录的独立兼容范围。保持 13C 封版标签、阶段 14–17 的预设和既有 `project.godot` 差异。
- 交付提交和原始证据见[阶段 18 封存](STAGE18_FREEZE.md)。打断补测单独归档，三个差异的风险和后续边界见[兼容性审查](STAGE18_COMPATIBILITY.md)。

### 阶段 19 准备

- 首单元为默认模式 State 200→1000 弱 Power Wave。先核对生效段的状态入口和同边沿普通技回落，再接入原版 Helper 1020 的权威实体。见[源码审查](STAGE19_SOURCE_AUDIT.md)、[原引擎取证](STAGE19_REFERENCE.md)与[实施计划](superpowers/plans/2026-11-13-stage19-terry-special-cancel.md)。阶段 19 运行时待实施。

### 阶段 19 运行时与取证

- 阶段 19 PASS。`TerryPowerWave` 由原始归档、Manifest 和冻结的阶段 18 数据生成。使用 `tools/Stage19Validation` 生成配置、别名和复跑固定帧及实时样本。验证结果及范围见[阶段 19 验收](STAGE19_ACCEPTANCE.md)。
- 查验击飞边界时，优先用 `--scripted-pause-audit` 的实体、全局 Pause 与反应记录，按 `state=logic+1` 关联同次 `FramePostDraw` 图像。视觉覆盖开关对照仍比较权威行。已冻结的 13C–18 黄金数据与用户的 `project.godot` 修改分别保留。

### 阶段 20 近身轻拳取消

- 默认实验配置 `TerryPowerWaveRoutes` 保留 200→1000，并从原始 State 205 AIR 和 State −2 生成独立的 205→1000 窗口。阶段 19 配置哈希不变。模式 2 普通技对照仍走原有重进。取证与实际门禁见[阶段 20 验收](STAGE20_ACCEPTANCE.md)。
- 阶段 20 正式 PASS。固定帧用于源轨迹和图像的完整对照，实时样本用稀疏审计保留 30 FPS 及 60／58 FPS 的实际取证。证据、双覆盖复跑及历史门禁已归档。下一步可先取证默认模式 215→1000，重点核对跨两段攻击的许可和旧接触组清理。 [复现命令](../tools/Stage20Validation/README.md)

### 阶段 21 近重拳双段取消

- `TerryPowerWaveHeavyRoutes` 由阶段 20 冻结数据、原版 Action 215、State −2 和 38 场 IKEMEN GO 参考生成。取消使用现有窗口和 CMD 优先级，动作实例、双接触组、角色 RNG、暂停和 Helper 生命周期分别核对。 [原版取证](STAGE21_REFERENCE.md) · [验收与复现](STAGE21_ACCEPTANCE.md)
- 阶段 21 正式 PASS。默认预设修正晚段地面受击框、退出保护、续防与守势进入惯性。固定／实时证据、同种子重放和 13C–20 冻结门禁结果已归档。下一候选只静态审查了蹲轻拳 400→1000。 [验收矩阵](STAGE21_ACCEPTANCE.md) · [复现命令](../tools/Stage21Validation/README.md)

### 阶段 22 蹲轻拳与弱 Power Wave

- 使用冻结阶段 21 配置和实际 IKEMEN GO 轨迹生成 `TerryCrouchWave` 与模式 2 本体对照。默认 400→1000 与 200／205／215 共用取消执行器和 Helper；仅蹲姿目标读取提交时的下方向。两个新地面时钟随快照保存。 [导入](MUGEN_IMPORT.md) · [验收](STAGE22_ACCEPTANCE.md)
- 正式阶段 21 提交已在远端历史中。原 `project.godot` 差异已由用户提交 `0e9db8e` 保存，SHA-256 与开工一致。阶段 22 的原版和运行时 checkpoint 已推送。下一条路径限于 State 410 的静态研究。
- 阶段 22 正式 PASS。29 场原版与 Vulkan 对照、取消前后的在场实体、近远回落、双实时采样、同种子回放和阶段 13C–21 冻结回归均通过。阶段 22 图形 checkpoint 为 `ee0313a`，正式门禁与下一候选的静态范围见[验收](STAGE22_ACCEPTANCE.md)。

### 阶段 23 蹲重拳与弱 Power Wave

- 默认 `TerryCrouchHeavyWave` 与模式 2 本体对照从阶段 22 的六份冻结 JSON 生成。使用 `--p1-fighter-file`／`--p2-fighter-file` 和各席 `terry98-stage23-default`／`terry98-stage23-mode2` 视觉别名。State 410、受击和防御按权威时钟推进。前下＋重拳只保留 310 的地面 CMD 优先级，原版 310／1050 的运行时仍独立。 [导入命令](MUGEN_IMPORT.md#阶段-23-蹲重拳与弱-power-wave) · [范围与门禁](STAGE23_ACCEPTANCE.md)
- 阶段 23 正式 PASS。对照原版用固定 Vulkan，实时用 `FramePostDraw` 稀疏采样。早段 Wave 的击飞和晚段 Wave 的地面反应分别验证。定点舍入与原版画面边缘差保留了具体轨迹及断言。阶段 13C–22 冻结回归逐条对齐，用户提交中的 `project.godot` 保持原哈希。 [Vulkan 复现](../tools/Stage23Validation/README.md) · [证据索引](../tools/Stage23Validation/EVIDENCE.md)

### 阶段 24 蹲重脚与弱 Power Wave

- 最终配置位于 `data/imported-characters/terry98-stage24-final`，独立本体位于 `terry98-stage24-body-final-verified`。两套预设均从阶段 23 冻结哈希和本地原版生成，使用视觉别名 `terry98-stage24-default`／`terry98-stage24-mode2`。逐帧诊断可用 `--command-audit`、`--scripted-pause-audit` 和 `--sprite-frame-audit`。 [生成命令](MUGEN_IMPORT.md#阶段-24-蹲重脚与弱-power-wave) · [对局复现](../tools/Stage24Validation/README.md)
- 440 在默认模式的旧 tick 11–17 使用共享取消。查看命中后 Wave 落空时同时检查原版 `var(12)`、Helper 的 HitDef 和 `WaveRestrictionAudit`。接地受身要求 `x+a` 两键同帧新按。倒地反弹仍属于原版 L，旧动作攻击框和有效接触应分别核对。下一候选 430 仅完成静态准备。 [验收与证据](STAGE24_ACCEPTANCE.md)
- 阶段 24 正式 PASS。阶段 13C–23 黄金日志逐条核对。早期试跑配置的兼容副本、实时读回开销、已知坐标偏差以及三个独立项目的构建诊断均记在验收文档。 [复现说明](../tools/Stage24Validation/README.md)

### 阶段 25 蹲轻脚与普通技衔接

- 阶段 25 生成目录 `data/imported-characters/terry98-stage25-final`，别名 `terry98-stage25-default`／`terry98-stage25-mode2`。六份 JSON 可从阶段 24 冻结数据、固定 Terry 原包和七批原引擎参考独立重建。实际键位为 P1 `U`、P2 `KP4` 或 `/`，同物理方向下用 `I`、`KP5` 或 `;` 仍是重脚。 [生成命令](MUGEN_IMPORT.md#阶段-25-蹲轻脚与普通技衔接) · [逐帧复现](../tools/Stage25Validation/README.md)
- 比对 430 先看实际 `MoveStarted`、旧动作有效 tick 和 `CommandAudit`。430 的直接 Wave 候选在动作中拒绝，可回落普通技。经新普通技许可进入 Wave 与旧 tick 14 的自然 Wave 是独立路径。留意阶段 25 对弱 Wave 配置启用的 `matchCompletedMotion`，以及 430／400 在连续格挡时按新接触方向判定低段。 [时序与兼容边界](STAGE25_ACCEPTANCE.md)
- 固定回放位于 `D:/NewKOF-stage25-verified`。图像与轨迹索引同时标出实际提交帧和场景输入。阶段 13C–24 各用自己的冻结命令和资料回放，旧阶段配置与黄金日志保留原哈希。 [图形证据](../tools/Stage25Validation/EVIDENCE.md) · [冻结命令](../tools/Stage25Validation/README.md)
- 阶段 25 正式 PASS，7/7。下一候选可先核对站轻脚 230／235 的近远选招和已取证的 430 出边、235 入边。阶段 25 仅保留其输入优先级。 [验收矩阵](STAGE25_ACCEPTANCE.md)

### 阶段 26 站轻脚与近远选招

- 实验配置在 `data/imported-characters/terry98-stage26-final`。默认和模式 2 对应 `terry98-stage26-default` 与 `terry98-stage26-mode2`。以 `U` 或 P2 `KP4`／`/` 输入站轻脚，查看 `CommandAudit` 中实际消费的按键年龄和 `MoveStarted`，再按双方身体宽度复算距离。 [导入命令](MUGEN_IMPORT.md#阶段-26-站轻脚与近远选招)
- 235 的普通技衔接使用旧 tick 9–15，弱 Wave 显式许可使用 5–8。默认间接 Wave 使用后继 200／205／400 各自的许可。模式 2 的 1050、原版 300／310、720 保留输入。`FramePostDraw` 对照按 `S=L+1` 查实际图像，历史配置使用各自冻结命令。 [验收](STAGE26_ACCEPTANCE.md) · [取证命令](../tools/Stage26Validation/README.md)
- 阶段 26 正式 PASS，7/7。阶段 13C–25 的冻结门禁已用真实对局回放，最终 Vulkan、同种子和两种视觉覆盖证据保存在 `D:/NewKOF-stage26-verified`。 [证据索引](../tools/Stage26Validation/EVIDENCE.md)
- 后续静态候选为站重脚。当前 `Terry.cmd:1662–1684` 的默认地面入口用 `b`，身体距 48 及以内先试 245，再回落 240。两套模式的完整条件和运行轨迹仍待核对。通用空战与延期招式依赖见[阶段 26 原引擎参考](STAGE26_REFERENCE.md)。

### 阶段 27 站重脚与扫倒恢复

- 阶段 27 预设位于 `data/imported-characters/terry98-stage27-final`，视觉别名为 `terry98-stage27-default`／`terry98-stage27-mode2`。物理 `b` 对应 P1 `I`、P2 `KP5` 或 `;`。核对身体距边界时同时保留按键、消费、`MoveStarted` 和图像提交记录。 [生成与安装](MUGEN_IMPORT.md#阶段-27-站重脚与近远选招) · [图形复现](../tools/Stage27Validation/README.md)
- 追踪 440 的自然步行时看 F56／L70。当帧合法新招式优先于步行。命令审计把角色 HitPause 的根命令和全局 Pause 中运行的按钮 Helper 分开。250、805、300／310、720、1050 仍属于保留候选。 [原版与范围](STAGE27_REFERENCE.md)
- 阶段 27 正式 PASS，7/7。最终候选构建（`NewKOF.dll` 5a3970…、`NewKOF.BattleCore.dll` d59689…）以 `--headless-authority` 回放阶段 14–26 共 542 对、65,069 逻辑帧、538,586 条权威记录逐条一致，13C Vulkan 复验通过；Stage 18 初次失败为工具路径问题，已修复复验。逐阶段日志与执行记录见[阶段 27 收口交接](STAGE27_HANDOFF.md)与[阶段 27 验收](STAGE27_ACCEPTANCE.md)。

### 阶段 28 前轻拳（State 300）

- 阶段 28 预设位于 `data/imported-characters/terry98-stage28-final`，视觉别名为 `terry98-stage28-default`／`terry98-stage28-mode2`。物理前＋轻拳对应 P1 `D`＋`J`、P2 `Right`＋`KP1`。核对入口时同时保留按键、消费、`MoveStarted` 和图像提交记录。 [生成与安装](MUGEN_IMPORT.md#阶段-28-前轻拳state-300) · [运行时场景](../tools/Stage28Validation/README.md)
- 300 的方向锁存语义在消费期求值（根组合或 Helper 的 OR）；识别期只认当帧按键边沿且保留原方向门（按住 DF+x 不产生候选，冻结对照否决过移除方案）。已实现来源的取消窗口见[阶段 28 验收](STAGE28_ACCEPTANCE.md)，430/230/240 无窗口、250 延期。 [原版与范围](STAGE28_REFERENCE.md)
- 阶段 28 正式 PASS，28A–28G 全过。最终构建（`NewKOF.dll` 99607d79…、`NewKOF.BattleCore.dll` 4b1233ab…，同源重建指纹 6c99bc6c…，仅 72 字节来源差异、IL 一致）回放阶段 14–26 共 542 对、65,069 逻辑帧、538,586 条权威记录逐条一致，13C Vulkan 复验通过（首跑一次实时抖动已复跑排除）；运行时 6 场景在最终构建复跑通过；`NewKOF.csproj` 补 `EnableDefaultEmbeddedResourceItems=false` 修复 MSB3552。逐阶段数字见[阶段 28 验收](STAGE28_ACCEPTANCE.md)。

### 阶段 29 站立双键吹飞攻击

- 实验预设为 `data/imported-characters/terry98-stage29-final`，使用各席显式载入和独立视觉别名 `terry98-stage29-default`／`terry98-stage29-mode2`。同帧物理 `y+b` 对应 P1 `K+I`、P2 `KP2+KP5` 或 `.+;`。生成及图集导入步骤见本阶段验证说明。 [复现命令](../tools/Stage29Validation/README.md)
- State 250 旧 tick 24–25 的两模式共有 300／310 候选，默认模式弱 Wave 1000 与模式 2 占位 1050 分别求值。旧 tick 49 的自然开招单独计。查追击时同时看 250 接触的反击上下文、目标击飞阶段、Helper 1020 有效窗口和 `WaveRestrictionAudit`。 [原版与边界](STAGE29_REFERENCE.md)
- 阶段 29 正式 PASS（7/7）。原版 75 个签名场景和 23 个命令探针，最终 44 对固定 Vulkan、实时 30／60 FPS、同种子和像素夹具通过。最终构建的 13C Vulkan、14–26 共 542 对权威回放及 27／28 定向门禁均已通过。 [验收证据](STAGE29_ACCEPTANCE.md)
- 下一候选可从 310 的实际本体及 `var(1)`／接触窗口取证开始。阶段 29 只保留 310 的候选和实测许可。 [原版与范围](STAGE29_REFERENCE.md)

### 阶段 30 前下重拳与接触后许可

- 两种实验预设位于 `data/imported-characters/terry98-stage30-final`，视觉别名为 `terry98-stage30-default` 和 `terry98-stage30-mode2`。同一物理组合按各席当前朝向解析。P1 为 `S`＋前方向＋`K`，P2 为 `Down`＋前方向＋`KP2` 或 `.`。按候选审计区分根组合、Helper 41、实际 `MoveStarted` 和冻结期间的有效时钟。 [配置生成与 Vulkan 复现](../tools/Stage30Validation/README.md) · [源规则](STAGE30_REFERENCE.md)
- State／Action 310 有六个 AIR 元素，旧 tick 3–8 的两个攻击框共享一个接触组。九个普通技入边使用各自源窗口。310 的接触后许可使用接触后的首个有效 tick，旧 tick 33 则经自然恢复许可。默认弱 Wave 继续用 1000／1020，模式 2 的 1050 和默认弱 Rising Tackle 1200 只保留候选。 [窗口与优先级](STAGE30_REFERENCE.md#地面入口与权限)
- 如需核查 F104 的世界 Pause，使用签名长轨迹比较新物理 DF+y 与 F103 保留到 F104 的 Helper 输入。图像从 `FramePostDraw` 的提交版本读取。复合空战样本中，旧 205 对较低抛物线提前接触的差异已有阶段 29 配置对照，独立 310 对空与地面延后接触分别有证据。 [验收](STAGE30_ACCEPTANCE.md) · [图像和日志](../tools/Stage30Validation/EVIDENCE.md)
- 阶段 30 正式 PASS，30A–30G 共 7/7。交付 DLL 的哈希、固定 Vulkan 和实时证据在验收索引。13C 的 323 帧角色／实体和 69 帧取消记录，以及阶段 14–26 同构建的 542 对、65,069 逻辑帧、538,586 条权威记录均逐条匹配。复跑使用独立目录，四次 Mono 退出异常的首跑日志与复验并存。 [最终门禁](STAGE30_ACCEPTANCE.md#阶段-1426-冻结回放)
- 下一候选可静态审查弱 Rising Tackle 的 ReversalDef、状态文件与视觉依赖。阶段 30 到此停止，延期本体仍按独立阶段取证和验收。 [原版反制样本](STAGE30_REFERENCE.md#接触许可与自然恢复的对照)

### 阶段 31 当期候选

- `tools/Stage31Reference` 核对脚本身份、物理输入、1200／1205 演进、310 反制许可和 Helper 反制。默认与 Mode 2 的实验配置从阶段 30 封存父级生成，帧审计通过 `--command-audit --reversal-audit` 启用。 [原版签名](STAGE31_REFERENCE.md) · [对局复现](../tools/Stage31Validation/README.md)
- 当前正式基线仍为阶段 30。当前候选的测试、失败存档和剩余门禁记录在 [阶段 31 验收](STAGE31_ACCEPTANCE.md)。
- 2026-11-16/17 第二轮交接：构建哈希与上轮一致，全量 1602/1602、Python 141；14–26 冻结回放全部匹配（542 对／65,069 逻辑帧／538,586 条权威记录），13C、阶段 28／29 定向回归、同种子复跑、Vulkan 像素夹具均通过；69 个原版场景 67 个固定 Vulkan 对照通过，`205-window-23`（接触早 1 帧）与 `air-held-back`（早段空中防御）两个差异待修。实时 30／60 FPS 仍未通过，已定位为本机持续负载帧预算不足叠加逐帧精灵审计开销（阶段 30 封存配置同样复现，非阶段 31 内容回归），临时高性能电源方案无效。命令、证据和剩余步骤见 [阶段 31 交接](STAGE31_HANDOFF.md)。

- 2026-11-23 救援轮：原始 WIP 已存本地 `9bc743c`（`wip/stage31-recovery`）。两个规则失败已在新配置固定 Vulkan 通过；实际根因为站姿轻受击框缺失及原版小跳 ctrl=0，另恢复普通 Airborne 防御状态资格。审计计时确认 GD.Print 同步逐行开销，等价批处理后完整审计实时 30/60 两档通过，逐行内容和顺序保持。最终全矩阵/历史门禁仍在补齐，尚不宣告阶段 PASS；旧性能硬件归因以本轮实测为准。详见 STAGE31_ACCEPTANCE.md 救援轮记录。

### 阶段 32（进行中，未 PASS）

- 2026-12-03：P0 修复“1210 最后一个空中 tick 恰好 Y=0”。共享内核三处：MoveAirMotion 穿地判据收紧为严格小于；FighterState.IsAirborne/Validate() 增加招式内脚本空中资格（允许 Y=0 与负垂直速度、禁止负高度）；BattleSimulation 的推挤、投技与待决投技改用逻辑空中资格，帧末统一清理标记。原版 F57（State1210/time52/tick51）高度 0、StateType=A、下降速度 10.5 保留，F58 才进 1215。project.godot 与阶段 31 父配置未改。
- P1 生成 `data/imported-characters/terry98-stage32-tackle-r1`（继承 `terry98-stage31-recovery-r2`，父级未覆写）。默认模式新增 `TerryRisingTackle1210`：68 tick（5/25/38）、`airMotion(9,52,6,10.5,1/2,9/10)`、7 条攻击框覆盖原版 7 个 HitDef 窗口、接触组 1–6、`contactResetTicks` 7 项、每条窗口一个保留载荷 identity（末段 28–29 沿用 `strongAir5`）。生成器 `tools/Stage32Validation/build_strong_tackle.py`，命令 `~F,D,DF,y`（time 14、priority 9、Helper 12/1/4）。模式 2 不获得该命令/招式。
- 实测：C# **1654/1654**、导入器 Python 141（`OK (skipped=41)`，既有素材跳过）、阶段 32 审计 5/5、BattleCore/宿主 Debug 构建 0 警告 0 错误。强版本体专项证明原生指令可进入 1210、tick 51 边界与 tick 52 落地，以及末段晚接触使用 tick 25 的生成期载荷。
- 未运行：Vulkan（强版/阶段 31 定向）、实时 30/60 FPS、同种子、快照图形夹具、六 JSON 确定性、13C、14–26 冻结回放、完整输入/取消矩阵与 Helper 专用取证。阶段 32 仍未 PASS，32A–32G 计 0/7；不开启阶段 33。
- 2026-12-03 续轮：复核 `AirHitstun` 的 `Y=0` 许可，确认只放开“仍在下落”的一帧过渡并补齐 6 个反向拒绝样本与快照往返；`AuthoredAirMotion` 改为每帧按当前招式实例推导（不再沿用上一帧，注入陈旧标记的专项验证会清除）。新增 `Stage32StrongInputTests` 17 项：命令合同、同帧强弱双键竞争、14 帧完成窗口、Helper 12/1/4（松开/全局暂停/HitPause/解冻）、模式 2 隔离、九个普通技出边窗口、300 确认、310 被反制后的保留取消、205/300 窗口首末边界。C# 全量 **1675/1675**。
- 导入器 41 项跳过已恢复：判据只是 `NEWKOF_TERRY_AUDIT` 未设置，素材并未缺失；设置后 **141/141、0 跳过**。生成器两次输出与已提交候选六份 JSON 字节一致。强版候选下弱版真实 Vulkan 共 7 场通过：`1200-whiff`/`1200-hit`、受保护的 `1200-205-window-23`/`1200-air-held-back`、`1200-reversal-cancel`/`1200-reversal-miss`/`1200-projectile-140-20`（2215/2355/2219/2343/2359/2220/2434 行，sprite+plain），输出 `local-mugen/stage32-legacy-coexist-r1`、`-guarded-r1`、`-reversal-r1`。
- 下一轮仍必须先补强版 Vulkan 本体与原版逐帧对照，再做实时 30/60、同种子、像素夹具、13C 与 14–26 冻结回放；32A–32G 全部通过前不得合并或推送。
- 2026-12-05：强版 Vulkan 已接入并实际运行。`tools/Stage32Validation/strong_tackle_duel.py` 参数化阶段 31 驱动；`terry98-stage32-default/mode2` 图集别名已生成导入；新增原版蹲防探针。`1210-whiff`/`1210-guard` 严格通过（2215 行/场，sprite+plain）；`1210-latched-late-contact` 在 L48 实扣 77（保留 raw 96，接触重算 86/69）。
- 阻塞已定位到既有内核契约而非强版本体：原版用 Clsn3/Clsn2 对空中双方做推挤（air 11+11=22），NewKOF D94 不做空中推挤；原版在接触 tick 立即减停且不推进该 tick 运动，NewKOF 先积分再冻结后续帧。由此 `1210-hit`（F30，+2.13）、`1210-latched-late-contact`（F34，+0.726）、`1210-reversal-310`（F47，+0.64）、`1210-crouch-guard`（F68，−0.224）与 `1210-air-held-back`（6 vs 5 次接触）未严格通过。修这两条会改阶段 08 以来的 Hitstop 语义和 14–26 冻结黄金记录，需独立内核阶段；本轮未改内核。
- 证据：`tools/Stage32Validation/strong-vulkan-evidence.json`；输出 `local-mugen/stage32-vulkan-strong-r{1..5}`、`stage32-native-strong-guard-r1`。DLL 指纹 `NewKOF.dll` `5c8a9917…`、`NewKOF.BattleCore.dll` `49f6c20d…`。

### MVP-A 交接（2026-12-06）

- 正常入口改为 `res://scenes/Game.tscn`（`GameRoot`）；`Battle.tscn` 仍保留给阶段验证与非托管调试。GameRoot 用 `BattleScene.InjectedCatalog` 注入 `data/roster.json` 构建的目录，避免影响历史 `--p1-fighter-file` 冲突检查。
- 角色战斗 JSON 位于本地忽略目录 `data/characters/`（从 terry98-stage32-default / stage33-mode2 复制，导出时打包；仓库不追踪第三方位图）。地图 `data/stages` 与 `tools/MvpAImport` 已纳入仓库；修改地图后需重新 `--headless --editor --import`。
- 输入默认键位与阶段 33 自动化一致；`user://input_bindings.json` 与 `user://settings.json` 持久化。测试用 UI 驱动参数 `--ui-shot-dir/--ui-shot-frames/--ui-key/--ui-quit-frame/--ui-maxfps/--ui-fps-audit/--audio-audit`，不得用于正常玩家流程。
- 已知限制：Terry 素材授权未确认（内部测试）、3v3 允许重复角色、无 BG 动画验收地图、手柄无实机验收、能量槽仅占位、ROUND/FIGHT/KO 为合成音。导出模板已在 `%APPDATA%/Godot/export_templates/4.7.2.stable.mono` 安装。

### MVP-D0 收口（2026-12-07，进行中）

- 空中攻击动画：`FighterVisual` 不再在招式中套状态级 `jump` 覆盖；`SpriteBinding` 把
  `AirAttack` 解析到原版 Active 段。五个 Action 600/610/630/640/650 由
  `SpriteFrameAudit` 逐一核对。
- AB：`playerPushOffFromFrame=1` 数据驱动，双方/同时穿身、远距不穿、版边 X=±220、
  结束后推挤恢复。普通 AB 的 25 帧打击无敌是 MVP-C 近似值，D1 按原版
  `HitBy=SCA,NT,ST,HT` 移除；守卫取消无敌留 D6。
- 收招按住跳跃：控制权恢复帧电平起跳；落地清 UpHeld 连续起跳；提前松开负样本不跳。
- 快捷键：schema 4 只补齐缺失行，自定义保留；设置显示实际按键并可恢复默认；
  双键与模拟手柄 LB/RB 通过。真实物理手柄仍未连接。
- 地图：`tools/WingStageImporter` 导入全部 20 个竞技 SWF（19 competitive + 练习加大版），
  逐图地面、缩略图、BGM 映射与 `unsupported` 边界写入 JSON；菜单拼接图转 classic。
- 门禁：C# 1724、Python 141/141（0 跳过）、13C 323+69、Stage33 审计 exit 0、
  cancel205 1198 行、Stage14 起冻结回放逐关 Matched（详见 MVP_D_ACCEPTANCE.md）。

