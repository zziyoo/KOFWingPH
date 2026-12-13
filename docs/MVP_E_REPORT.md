> 2026-12-13 r11继续实施：C#2916/2916、Python141/141；锁定Debug的Stage14–26完整542对/65069帧/538586行Matched（Stage26按同构建严格resume）。新补Buster被防御后爆炸保防御修复；原版动态运动、当前包原始键位及结算证据已补。r11仍未最终验收，60FPS冷启动积压及完整场景矩阵待完成；Stage29/31原始依赖缺失且用户确认无备份，明确未执行。详细状态以[Codex审查记录](mvp-e/e5/r11/CODEX_REVIEW.md)及本轮证据为准，不引用下方r10 PASS代替。

> MVP-E5-r11 Codex候选修复（尚未最终验收）：见 [接管审查与证据](mvp-e/e5/r11/CODEX_REVIEW.md)。模式2 Power Geyser模板污染、输入重叠历史、Buster运动及重复爆炸音已修正并做定向验证；相机等专项仍需完整验收。当前权威版本25。历史正确总数为538,586行，r9/r10报告的528,586为汇总错误。不得引用本段为最终PASS。

# MVP-E5 最终报告

1. **I/J 键位异常根因**：训练历史与出招表把 MUGEN 的 LP/HP/LK/HK 顺序当作 KOF A/B/C/D；
   空中状态又按 600/610/630/640 升序错配为 A/B/C/D。原版 CMD 是 x=600、y=610、a=630、b=640，
   所以轻脚误播 610（重拳动作）、重拳误播 630（轻脚动作）。
2. **地面/空中映射修复**：A=LP、B=LK、C=HP、D=HK 全链路统一；AirB→TerryAirLightKick630、
   AirC→TerryAirHeavyPunch610；近远身变体只按距离选择。真实 Vulkan 矩阵见
   `docs/mvp-e/e5/traces/matrix-far.txt`、`matrix-close.txt`。
3. **小影跳越身根因与新规则**：原推挤只在尺寸盒 Y 重叠时生效，低空高速影跳可在离散帧间穿过。
   新增 `originalPush.airCrossoverClearance=64`：脚底低于 64 时用帧开始/候选身体框扫掠阻止换边；
   高跳/大影跳仍可越身，AB 与特殊招式 PlayerPush 关闭逻辑不变。真实 Vulkan 小影跳被夹在
   x=-393216 raw，顶点≈61.2 < 64。
4. **超必杀识别失败原因**：识别器要求方向历史逐条相邻，方向间回中会插入 Neutral 条目，
   导致 236236/246 匹配失败；测试驱动同帧换向掩盖了真实手感。
5. **容错策略**：按命令配置 Neutral 间隔（正式超必杀 12 帧/2 段）与按键容差 4 帧；
   历史 Stage14–33 配置保持 0/严格。真实输入含两段 Neutral 仍能发动 3150。
6. **ABC 爆气快捷键**：新增 `FightAction.MaxActivate`，默认 P1 H / P2 Kp3，手柄左/右摇杆按下；
   schema 6 迁移不覆盖玩家已有键位；快捷键与物理 ABC 均实测发动 MAX。
7. **简化后的实际指令**：246+A/C → 3050；236236+B/D → 3150；原 AC/BD 入口保留。
8. **普通版与 MAX 版优先级**：MAX 内 236236+A/C 优先 MAX Power Geyser；非 MAX 仍是普通
   Power Geyser。MAX Buster Wolf 保留 236236+AC，不新增单键 A/C——否则会永久遮蔽
   Power Geyser（本报告明确的取舍）。
9. **MAX 视觉反馈**：HUD 显示 MAX 秒数与橙色剩余时间条；进入时 MAX! 闪光/音效；
   训练面板显示 POWER/MAX/COST/GAIN/DMG/DEF。截图 `docs/mvp-e/e5/screenshots/abc/`。
10. **Geyser 调色板**：效果精灵使用高调色板区，act01/act02 为黑色，act03 起为原版白/橙；
    `fix_effect_palette.py` 仅重解码黑色效果组，未统一染色。修复后截图
    `docs/mvp-e/e5/screenshots/simple-a/e5-simple-a-070.png`。
11. **Buster Wolf 爆炸规则**：原版只有 movecontact 才进入 3255；现用 `MoveContactTransition`
    + follow-up 3255。真实 Vulkan logic=184 进入 3255；挥空单元测试不进入，且 3250 recovery
    不再播放爆炸姿态。
12. **Explod/音效/震动/伤害**：数据驱动 Explod（SDM 闪光、冲撞爆发、3255 爆炸），
    纯表现不产生判定；新增 max-burst/super-flash/explosion 音效；震动沿用表现层 HitShake；
    伤害继续使用 DynamicAttackDamage 基数与攻防/接触倍率，没有硬编码动态结果。
13. **回归**：C# 1824/1824（0 跳过）；Python 导入器 141/141（0 跳过）；
    Stage31 6/8（2 个外部目录缺失）；Stage32 13 跳过。未执行 13C 323+69、
    Stage14–26 完整 542 对、Stage29/33、GPU 像素夹具、30/60FPS 对局、PvP/PvC/3v3 完整结算，
    原因均为磁盘清理后外部归档缺失，未以旧构建结果冒充当前构建。
14. **Windows 运行包**：`build/windows-mvp-e`；`NewKOF.exe` 109,386,752 B（SHA-256
    `3536F30B…`）、`NewKOF.pck` 151,937,140 B（`E0DF7FD3…`）；包内 `--ui-quit-frame` 冒烟
    exit=0，包内 ABC 实测 3000→2000、MAX 0→1200。
15. **Git**：提交 `177c226`；`fca21f9..177c226` 已推送 `origin/main`，
    `checkpoint/mvp-e-e0` 已推送；未 force push、未改写历史。
    完整 bundle `build/NewKOF-mvp-e-e5.bundle`（SHA-256 `BF335366…`，verify okay）。
16. **r2 实机反馈修正**：空中 630/610 的 `binding.moves` 图集交叉已校正（JB 播轻脚、
    JC 播重拳）；低空越身由单方面钳位改为等权推挤，跳跃会真实推动对手（P2 35.20→75.50）
    且不越身；246 新增过渡方向容错，246+C 实测 3050；ABC 输入改为精确按键/按住组合/
    组合窗口与独占过滤，快捷键、同帧三键、A+B 后 +C 均发动 750，气不足或已 MAX 时
    不再误出 AB 或普通技；菜单确认加入 KpEnter；设置界面按钮左右对称。
    回归 C# 1836/1836、Python 141/141、键位自检 14/14；证据 `docs/mvp-e/e5/r2/`。
17. **r3 实机反馈修正**：AB 快捷键/手动 AB 恢复（`PressRecord.Held` + 窗口命令复用边沿），
    真实 Vulkan 按 L 发动闪避；地面 A/B/C 与 AB 等待 2 帧，A→B→C 每帧一键、同帧三键、
    A+B→+C 均能爆气；246 简化只需后→前，246+C 实测 3050；推挤时被动位移播放
    walk/walk_back、贴墙被挤保持 walk_back；板边受击增加纯表现贴墙抖动 ±2px。
    回归 C# 1843/1843、Python 141/141、键位自检 14/14；证据 `docs/mvp-e/e5/r3/`。
18. **超必杀取消**：地面拳脚/特殊技/普通必杀在地面命中或防御确认后，可取消成
    普通 3000/3010 与 MAX 3050/3150/3250（含 MAX 内 3050Weak/Strong）。
    取消目标共用能量/MAX 门禁（`CanStartTarget`），不会免费发动；别名指令 246+C 等
    按招式表匹配；超必杀输入在 Hitstop 中保留，停顿结束后立即取消。
    反例：无命中、无能量拒绝。C# 1850/1850、Python 141/141。
19. **r4 实机反馈修正**：站 B 根因是旧命令表按 MUGEN 顺序把 `5B` 绑重拳、`5C/2C` 都绑
    轻脚；`2C` 先匹配并删除按键边沿，站立又拒绝蹲姿招式，因此“能识别但无动作”。
    正式配置现统一 `5A=LP、5B=LK、5C=HP、5D=HK`，蹲姿变体并入 5A–5D，删除 2C/2D；
    真实 Vulkan 按 I 发动 `TerryStandLightKick230`，站/蹲/空矩阵 12/12 正确。
    按住 ABC 时禁止 AB 从更早的 A+B 子集边沿成立，0 气不再回落到闪避；
    物理三键、A+B→+C、O 快捷键均实测 750。246 按要求恢复“必须输入下方向”，
    `simple-c` 实测 3050。推挤动画改为只看输入：推进方 walk、被推方 idle，
    双方同时前进则双方 walk；删除被动位移与贴墙推断。移除贴墙抖动，新增数据开关
    `originalPush.wallKnockbackTransfer`（历史配置缺省 false）：板边普通拳脚把被墙
    钳制掉的击退位移转给攻击方，实测 P2 钉在墙边 x=160 时 P1 从 x≈130 后退到 x≈66。
    回归 C# 1860/1860、Python 141/141；证据 `docs/mvp-e/e5/r4/traces/`。
    交付：提交 `8679a7d` 已推送 `9c3415c..8679a7d main -> main`；包
    `build/windows-mvp-e`（EXE `3536F30B…`、PCK `152,019,492 B / FC1EB904…`、
    `NewKOF.BattleCore.dll` `177F3804…`），上一版备份 `windows-mvp-e-e5-r3-supercancel`；
    bundle `build/NewKOF-mvp-e-e5-r4.bundle`（`8A446911…`，verify okay）。
20. **r5 手动 ABC**：真实键盘无法同时保持三键时，第三键边沿不满足 `Held` 三键快照。
    `CommandDefinition` 新增 `rollingChordFrames`：窗口内的按下边沿合并覆盖所需按键即可，
    不要求同时按住；`MaxActivate` 使用 4 帧滚动窗口，A/B/C 与 AB 等待 4 帧让路。
    `KeyboardInputMap` 在 `Keycode` 为空时回退 `PhysicalKeycode`。真实 Vulkan：
    A→B→松开 A→C 发动 750，同帧三键与 A+B→+C 仍发动，AB 仍出闪避；
    回归 C# 1864/1864、Python 141/141；证据 `docs/mvp-e/e5/r5/traces/`。
    交付：包 `build/windows-mvp-e`（EXE `3536F30B…`、PCK 152,019,556 B `EAD70A…`、
    `NewKOF.BattleCore.dll` `78D757…`），上一版备份 `windows-mvp-e-e5-r4`；
    提交 `d8a28ad` 已推送 `72cf99c..d8a28ad`；bundle `build/NewKOF-mvp-e-e5-r5.bundle`
    （`4082004E…`，verify okay）。
21. **r6 流程与表现修正**：输入测试面板加高，P1/P2 键位全部收进框内；新增可选
    `playRoundEndOutro`，KO 后先让当前招式/击飞/倒地/实体播完，再进入胜利播报与下一回合
    （播报时长不变）；体力归零的地面角色强制进入 Knockdown，死亡不再站立；
    普通 Power Geyser 3000/3010 增加 `sdm_flash_a/b` 起手闪光并把 SDM 闪光改为 additive。
    集气系统按原版 getpower/givepower 在命中/防御时生效（PvP 审计 +93/+15），
    当前没有随时间/空挥自动集气。回归 C# 1867/1867、Python 141/141；
    证据 `docs/mvp-e/e5/r6/`。交付：包 `build/windows-mvp-e`（EXE `3536F30B…`、
    PCK 152,021,588 B `466A46…`、`NewKOF.BattleCore.dll` `80471E…`），
    上一版备份 `windows-mvp-e-e5-r5`；提交 `53732aa` 已推送
    `99db26f..53732aa`；bundle `build/NewKOF-mvp-e-e5-r6.bundle`（`3951F1…`，verify okay）。
22. **r7 KO/能量槽/防御姿态修正**：KO 后死者不再起身——终局演出期间每帧重置倒地计时并把
    `Wakeup/Landing` 转回 `Knockdown`（真实 PvP hp=20 同一回合内始终倒地到结算）；
    移除结算帧延迟出现的红色 `Knockout` 火花（音效/播报保留）。HUD 能量槽补每帧
    `QueueRedraw`，修复 PvP 气条不变化与练习模式设置能量后需重进菜单才显示
    （PvP 命中后 `[PowerAudit] 0→93`，截图可见填充）。新增 `ResolveGuardStance`：
    拉后且走位被非普通拳脚招式/前向范围飞行道具冻结时播放 `guard`，普通拳脚与仍能
    实际后退时保持 walk/walk_back（真实 Vulkan logic 54 行走、logic 68 防御）。
    回归 C# 1870/1870、Python 141/141；证据 `docs/mvp-e/e5/r7/`。
    交付：包 `build/windows-mvp-e`（EXE `3536F30B…`、PCK 152,021,588 B `B66A4C04…`、
    `NewKOF.BattleCore.dll` `6D161A8F…`，总 342,788,317 B，包内冒烟 exit=0），
    上一版备份 `windows-mvp-e-e5-r6`；提交 `edb5235` 已推送 `9d8ec44..edb5235`；
    bundle `build/NewKOF-mvp-e-e5-r7.bundle`（`F5B481C2…`，verify okay）。
23. **r8 稳定性收口**：超必杀取消最终合同为「普通拳脚/特殊技允许，普通必杀与超必杀来源
    禁止」；默认与模式2 都清除了能量波、Rising Tackle 的旧超必杀取消关系，生成器幂等
    （连续执行两次四份配置 SHA-256 不变），别名首次生成即带完整容错/缓冲。真实 Vulkan：
    5A 命中后 logic 43 取消成 3000 并扣 1000 气；能量波 Recovery 中输入超必杀不取消。
    `BufferedResult.InputAge` 在 HitStop 中冻结，取消 `maximumInputAge` 使用该年龄；
    识别候选不再中途删除/标记按键，消费在仲裁后统一提交。新增权威 `BattleState.RoundOutro`
    （StateVersion 24），KO 中段快照跨模拟器实例重放同帧结束；KO 后残留飞行道具只表现、
    不结算伤害，不会把单方胜利改成 Double KO；投技 KO 保留 ThrowLock 到收尾完成。
    ABC 快捷键取消 4 帧组合等待（真实 Vulkan
    按键后下一帧发动），普通拳脚保留 2 帧让路窗口。回归 C# 1883/1883、Python 141/141、
    键位自检 14/14、P6 专项 70/70。Stage14 冻结回放 8 对/640 帧/2,560 行 Matched；
    Stage15 headless 在完整日志后遭遇已知 Godot Mono 关闭竞态（`0xC0000005`，重试两次），
    Stage16–26 未完成，未记为战斗不一致。包 `build/windows-mvp-e`（EXE `3536F30B…`、
    PCK 152,014,740 B `9BC0B6B9…`、`NewKOF.BattleCore.dll` `B0188E9B…`，总 342,787,405 B，
    冒烟 exit=0），上一版 `windows-mvp-e-e5-r7`；证据 `docs/mvp-e/e5/r8/`。

24. **MVP-E5-r9 战斗细节与超必杀补全**：
    - **普通攻击错误音效根因**：`HandleEvent` 的 `MoveStarted` 分支按 MoveId 子串
      （Heavy/Blowback/Rising/PowerWave）播放 `terry-attack.wav`；该文件是
      `Terry.snd (9,0)`，原版仅作为 Helper 7000/7010 的超必杀起手闪光。
      5C/5D/CD/2C/2D/JC/JD/JCD 因此全部错误共用该音效。
    - **MAX 爆气音效**：改用 `s10,13`（voice）+ `s8,1`（burst）；
      普通拳脚不再回落爆气音，CD/JCD 使用 `s10,11`。
    - **5C 非法追地根因**：正式配置攻击数据未声明 `rejectsLyingTargets`，
      公共过滤虽已存在但默认放行。现统一为所有攻击/投射物写入该标志，
      完全倒地/起身拒绝命中，空中/下落/合法追击保留。
    - **全部招式倒地资格检查**：5A–5D、2A–2D、JA–JD、CD、JCD、6A、3C、
      能量波、Rising Tackle、普通/MAX 超必杀均拒绝倒地目标；未删除倒地受击框。
    - **HUD**：PowerBar P2 镜像分段；1943 实测 P1 100/94.3/0%、P2 0/94.3/100%；
      MaxBar 未激活隐藏、激活显示剩余秒数与橙色条，P2 镜像。
    - **超必杀清单**：普通 3000/3010 Power Geyser、3100/3110 High Angle、
      3200/3205 Buster Wolf；MAX 3050（含 Weak/Strong 自动变体）、3150、3250。
    - **最终指令**：Power Geyser 246+A/C；High Angle 236236+B/D；
      Buster Wolf 236236+A/C；MAX 246+AC、236236+BD、236236+AC。
      单键=普通版（MAX 中自动 MAX 变体），AC/BD=MAX 版；所有入口精确匹配按键集合。
    - **能量消费**：普通 1000；MAX 非 MAX 3000、MAX 中 1000 并结束 MAX；
      不足不发动；同一招式只扣一次；非法取消不扣。
    - **原版依据/扩展**：3100/3110/3200/3205 均来自固定 Terry 原版 State；
      MAX 3150 五发 Geyser、普通 3100/3110 一发；Buster Wolf 普通/MAX 为原版
      单次冲撞+爆炸，MAX 伤害更高。简化指令为正式玩家入口，不复制招式数据。
    - **取消回归**：普通拳脚/特殊技可取消全部新普通/MAX 超必杀；普通必杀与
      超必杀来源仍禁止；命中/防御确认、窗口、能量、MAX 门禁不变。
    - **测试**：C# 1909/1909、Python 141/141、键位自检 14/14；生成器连续两次
      `0 changes`，四份配置哈希不变。
    - **真实 Vulkan**：simple-a/high-b/high-d/buster-a/max-geyser/max-high/
      max-buster/abc 全部 exit=0；AudioAudit 记录 tick/路径/原版编号；
      普通 5C 无 AudioAudit，CD 播放 snd(10,11)。
    - **历史回放**：Stage13C 323+69 帧 Matched；Stage14–26 共 542 对 / 65,069 逻辑帧 /
      528,586 权威行全部 Matched（14/15/16/17/18/19/20/21/22/23/24/25/26 对数依次为
      8/28/58/45/53/10/41/47/29/47/63/58/55）。Stage24–26 归档早于 E4a 的
      `[CommandAudit] dirs=` 诊断字段，使用显式 `--strip-command-audit-dirs` 仅剥离该字段后
      逐字节一致（direction/before/after/committed/candidates 全部比较），未修改归档。
      Godot Mono 退出竞态通过 headless `_ExitTree` finalizer drain 缓解，Stage15 仍保留
      2 次有界重试，重试后 Matched。
    - **限制**：未新增抓取型 3300/3350；练习模式假人无法通过 CLI 直接设置倒地
      姿态，5C 追地以权威单测（无 Hit/Block、无扣血/连击/hitstop）为证据。
    - **交付**：包 `build/windows-mvp-e`（EXE 109,386,752 B `3536F30B…`、
      PCK 152,183,532 B `AB945BE9…`、`NewKOF.BattleCore.dll` 662,016 B `743335AD…`，
      总计 342,967,369 B；包内 `high-b` 真实 Vulkan exit=0），上一版
      `build/windows-mvp-e-e5-r8`；bundle `build/NewKOF-mvp-e-e5-r9.bundle`
      （249,008,939 B `1D322908…`，complete history，verify okay，含提交 `3e587ab`）。
      推送因 GitHub 连接重置暂未完成。

25. **R10 实机反馈修订**：
    - **模式 2 板边 26A**：`TerryPowerWave1070` 生成点仍在手前 64，但 timeline 判定
      后缘延伸到 -76；贴墙/近身对手不再被越过，波不会在 edgeBound 外无判定消失。
    - **MAX 喷泉贴墙**：定点 timeline 投射物在角色与墙之间空间不足时，按整组最大
      前向偏移等比压缩（离墙比例恒 1）；3050 三发、3150 五发都留在画面内并命中角落。
    - **板边贴画面**：`StageCatalog` 用摄像机停住后的画面边缘计算可走边界，去掉
      MUGEN `[Bound]` screenLeft/Right 的额外内缩。
    - **246 残留 ←**：指令匹配视图在 ←+→ 同时存在时接受当帧 →；真实 Vulkan
      `--ui-e5=simple-a-held-back` 发动 3000。移动/防御仍保持 SOCD 中立。
    - **High Angle 喷泉击飞**：真实 Vulkan 命中后对手 AirHitstun 并被击飞；板边单测
      ProjectileHit 后 VelocityY=6.5。
    - **Buster Wolf**：3200 不再 tick 38 提前切 3205，也不在冲撞段播放命中/爆炸语音/
      burst；挥空只保留 snd(9,0)/10,49。命中 movecontact 进入 3205，tick0 s10,50、
      tick2 s12,10。
    - **固定伤害**：正式配置 `damageRules.varianceMaximum=0`，同一招式固定伤害。
    - **BGM**：对战统一循环 `data/audio/bgm/battle-dawn.mp3`；选人 `select.mp3`
      改为只播一次（`loop=False`），日志已确认。
    - **回归**：C# 1918/1918、Python 141/141、键位自检 14/14；生成器连续两次
      `0 changes`；13C 323+69 Matched；Stage14–26 共 542 对 / 65,069 逻辑帧 /
      528,586 权威行全部 Matched（零关闭重试，日志 `local-mugen/r10-final.log`）。
    - **交付**：`build/windows-mvp-e`（EXE 109,386,752 B `3536F30B…`、PCK
      154,147,132 B `7938EAE4…`、DLL 662,528 B `FA5A5117…`，总 344,933,117 B；
      headless exit=0），上一版 `build/windows-mvp-e-e5-r9`；
      bundle `build/NewKOF-mvp-e-e5-r10.bundle`（252,978,582 B `7FB58A55…`，
      complete history，verify okay，含提交 `2e2ef25`）。推送 `2f2d649..c77fdff`
      已成功到 origin/main（r10 bundle HEAD `2e2ef25`）。
