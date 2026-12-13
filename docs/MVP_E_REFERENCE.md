> 2026-12-13 r11继续实施：C#2916/2916、Python141/141；锁定Debug的Stage14–26完整542对/65069帧/538586行Matched（Stage26按同构建严格resume）。新补Buster被防御后爆炸保防御修复；原版动态运动、当前包原始键位及结算证据已补。r11仍未最终验收，60FPS冷启动积压及完整场景矩阵待完成；Stage29/31原始依赖缺失且用户确认无备份，明确未执行。详细状态以[Codex审查记录](mvp-e/e5/r11/CODEX_REVIEW.md)及本轮证据为准，不引用下方r10 PASS代替。

> MVP-E5-r11 Codex候选修复（尚未最终验收）：见 [接管审查与证据](mvp-e/e5/r11/CODEX_REVIEW.md)。模式2 Power Geyser模板污染、输入重叠历史、Buster运动及重复爆炸音已修正并做定向验证；相机等专项仍需完整验收。当前权威版本25。历史正确总数为538,586行，r9/r10报告的528,586为汇总错误。不得引用本段为最终PASS。

# MVP-E 技术参考（E5 更新）

## 输入层

- KOF 逻辑按钮：A=轻拳（MUGEN x）、B=轻脚（a）、C=重拳（y）、D=重脚（b）。
  枚举声明顺序与 MUGEN 按钮顺序都不等于逻辑顺序，显示/指令/选招一律使用上述合同。
- `InputBits` 仍是 LP/HP/LK/HK 位；`InputBindings.ToBits` 负责把 FightAction 映射到逻辑位。
- 快捷组合：AB=LP|LK，CD=HP|HK，ABC=LP|LK|HP。`FightAction.MaxActivate` 是 ABC 的独立绑定。
- `user://input_bindings.json` schema 6；空数组 = 显式未绑定；迁移只在默认键空闲时补齐。

## 指令识别

- `CommandDefinition` 新增：`aliasOf`、`neutralGapFrames`、`neutralGapEntries`、
  `transitionGapFrames`、`transitionGapEntries`、`exactButtons`、`matchHeldChord`、
  `chordWindowFrames`。
- 别名只复用目标指令的招式表，不复制 MoveDefinition；禁止链式别名。
- Neutral 间隔只在序列元素之间生效，受帧预算和条目上限双重限制；0 预算等价于历史严格相邻。
- 过渡方向容错只跳过「不属于该序列」的方向（如 246 中的 DownBack），序列内方向乱序仍拒绝；
  正式超必杀 8 帧/2 条，历史配置 0。
- `exactButtons`：裸按键按下集合必须与声明完全一致，ABC 不再匹配 AB 或单键。
- `matchHeldChord`：按住集合满足即可；`PressRecord.Held` 记录边沿发生时的按住集合，
  因此窗口结束后即使已松开也能完成，且窗口命令可复用被保留占位消费的边沿（同命令去重）。
- `chordWindowFrames` 让地面 A/B/C 与 AB 等待 2 帧，给物理 ABC 的三键逐帧按下让路；
  空中单键保持 0 帧，避免与空中保留指令争用同一次按键边沿。组合候选存在时，其子集候选
  （AB/单键/投技）在同一帧被丢弃，条件不足也不会误出招。
- 按住组合额外检查<b>当前</b>按住集合：仍按住更长组合（ABC）时，子集组合（AB）不能再从
  更早的子集边沿成立；松开后的点按仍由边沿快照容忍。
- `rollingChordFrames`：窗口内出现全部所需按键的<b>按下边沿</b>即可完成组合（合并边沿，
  不要求同时按住），用于真实键盘无法保持三键；`MaxActivate` 为 4 帧，边沿由缓冲去重。
  激活/AB 等待窗口为 4 帧，给第三键让路；`Prune` 同时按 `rollingChordFrames` 保留边沿。
- `KeyboardInputMap` 在 `InputEventKey.Keycode` 为空时回退 `PhysicalKeycode`，
  避免多键同按时第三键被静默丢弃。
- 246 简化指令的正式配置必须输入下方向：`Down → Back → Forward`，保留 Neutral 间隔
  与过渡方向容错（8 帧/2 条、序列窗口 48 帧、按键容差 8 帧）；历史配置仍为原严格序列。
- 超必杀取消：`CancelDefinition` 目标为 3000/3010/3050/3150/3250/3050Weak/3050Strong；
  来源为地面拳脚/特殊技/普通必杀。窗口 1..总帧-1、Active/Recovery、
  `requiresHitConfirm/requiresBlockConfirm`，`maximumInputAge=24`。取消目标与普通选招
  共用 `CanStartTarget`（能量/MAX 门禁）；别名命令按目标招式表匹配。
  超必杀命令配置 `bufferPolicy.preserveDuringHitPause`，Hitstop 中的输入保留到停顿结束。
- 按键容差 `buttonToleranceFrames` 是末方向前后窗口。

## 玩家配置（terry98-mvp-d-default / mode2）

| 指令 | 招式 |
| --- | --- |
| 5A/5B/5C/5D | 轻拳/轻脚/重拳/重脚；蹲姿变体 400/430/410/440 并入同一组，`2C/2D` 已删除 |
| AirA/AirB/AirC/AirD | 600/630/610/640（B=630，C=610） |
| 246+A/C | MaxPowerGeyser3050（别名） |
| 236236+B/D | MaxHighAngleGeyser3150（别名） |
| 246+AC | MaxPowerGeyser3050（原入口） |
| 236236+BD | MaxHighAngleGeyser3150（原入口） |
| 236236+AC | MaxBusterWolf3250（原入口；不新增单键） |

- `originalPush.airCrossoverClearance=64`：脚底低于该值时禁止越身；未配置的历史档案不启用。
  触发时按原版等权推挤分离：空中角色退回原侧、地面对手被推向另一侧，墙角剩余由空中
  角色承担，因此低空跳跃会推动对手而不会穿过。
- `originalPush.wallKnockbackTransfer=true`（正式配置；历史缺省 false）：地面普通拳脚
  命中/防御时，受击者被场地边界钳制掉的击退位移转给攻击方，攻击方真实后退；只作用于
  5A–5D 普通拳脚，必杀/超必杀保持原行为。
- 超必杀取消（r8 最终合同）：只有普通拳脚（5A–5D/蹲姿变体）、特殊技
  （6A State300 / 3C State310）与保持既有合同的地面 CD 可以在命中/防御确认后取消成
  普通或 MAX 超必杀；普通必杀（能量波 1000/1050、Rising Tackle 1200/1210）与超必杀
  来源一律禁止。生成器 `patch_super_cancels` 会删除旧配置中的非法关系并重建允许来源的
  唯一规范化规则（`maximumInputAge=24`、命中/防御确认、禁空挥），重复执行内容不变。
- 取消输入年龄（r8）：启用 `bufferPolicy.preserveDuringHitPause` 的命令，其
  `BufferedResult.InputAge` 在 HitStop 期间冻结、解冻后按非冻结帧增长；
  `CancelDefinition.maximumInputAge` 使用该年龄，而不是全局 `frame - ButtonFrame`。
  无缓冲策略的历史命令继续使用全局帧差，历史 Stage 合同不变。
- 指令识别（r8）：候选识别期间不删除/不提前标记按键记录；滚动组合与窗口裸键的
  消费索引先收集，仲裁后统一提交，消除索引偏移与候选顺序依赖。组合独占仍生效。
- 终局演出权威状态（r8）：`BattleState.RoundOutro`（版本 24）记录 KO 成立帧、结果、
  原因与最大帧数；年龄由权威帧号推导，同快照 + 同输入在任何 `BattleSimulation` 实例
  上同时结束。KO 已成立后的终局阶段停止新的近战/投技/反制/飞行道具伤害结算，
  残留实体只继续表现与寿命，不会把单方胜利改写成 Double KO。
- 回合终局演出 `BattleSimulation(playRoundEndOutro)` / `MatchSession(roundEndOutro)` /
  `TeamMatchSession(roundEndOutro)`：玩家对局启用，历史配置默认 false。KO 后回合保持
  InProgress、锁输入并禁用新命中/投技/相杀，当前招式/击飞/倒地/实体继续；双方
  Hitstop=0、无招式/击飞、落地且速度为零后结算 KO。体力归零的地面角色强制
  `Knockdown`（240 帧），终局期间每帧重置倒地计时并把 `Wakeup` 转回 `Knockdown`，
  死者不会在回合结算前起身；空中击飞落地后自然倒地。KO 帧的红色 `Knockout` 打击火花
  已移除（胜利播报与 KO 音效保留），避免在倒地/结算时出现误导性的红色火花。
- Power Geyser 3000/3010 的 `effects`：`sdm_flash_a` tick 0、`sdm_flash_b` tick 12；
  所有 SDM 闪光使用 `additive`，黑色底不显示，只保留白/橙能量闪光。
- 地面步行表现只由 `MovementInputState.ForwardHeld/BackHeld` 驱动：推进方播放 walk，
  被推方无输入保持 idle；不再根据被动位移或贴墙推断步态。
- 地面防御姿态 `AnimationResolver.ResolveGuardStance`：拉后且在防御威胁下走位被冻结
  （本帧 `PositionX` 未变化）时，若威胁来自非普通拳脚的招式（特殊技/必杀/超必杀/
  投技/回避/MAX）或前向范围内的飞行道具，则播放 `guard`；普通拳脚与仍能实际后退的
  情况继续播放 walk/walk_back。只读权威状态，不写回判定。
- HUD 能量槽 `PowerBar` 每帧 `QueueRedraw`（此前只更新 `Value` 不重绘，导致 PvP 与
  练习模式设置能量后气条不刷新）；血条/MAX 条原本已每帧重绘。
- 裸键命令（5A/5B/5C/5D、空中四键、AB/CD、ABC）在正式配置中启用
  `exactButtons`；A/B/C 与 `DodgeNeutral` 等待 4 帧，D 与空中技 0 帧，
  `MaxActivate` 滚动窗口 4 帧。
- `effects`：binding 中的纯表现 Explod（tick/clip/offset/scale/alpha/layer/duration/additive/sound）。
- `contactTransition` + `isFollowUp`：原版 movecontact 后续状态；后续招式不参与普通选招。

## 生成/验证脚本

| 脚本 | 作用 |
| --- | --- |
| `tools/MvpEValidation/apply_e5_player_controls.py` | 地面/空中映射、简化指令、容错、低空参数、板边击退转嫁、效果数据 |
| `tools/MvpEValidation/fix_effect_palette.py` | 用 act03 重解码黑色效果剪影 |
| `tools/MvpEValidation/generate_e5_sfx.py` | max-burst/super-flash/explosion 占位音效 |
| `tools/MvpAImport/import_air_moves.py` | 已修正为 600/630/610/640 的原版映射 |
| `tools/MvpEValidation/extract_terry_voice_r9.py` | R9：从 `Terry.snd` 提取原版语音/音效采样（s9,0、s10,11、s8,1、s10,13、s10,30-32、s10,49-50、s12,9-10 等） |

## R9：战斗细节与超必杀补全

### 音效

- 根因：`GameRoot.Screens.HandleEvent` 的 `MoveStarted` 分支对 MoveId 含
  `Heavy`/`Blowback`/`Rising`/`PowerWave` 的招式统一播放 `terry-attack.wav`；
  该文件的真实身份是 `Terry.snd (9,0)`，原版只在 Helper 7000/7010 的
  `time=4` 作为**超必杀起手闪光**播放（`Helper.cns`），不是普通拳脚挥击音。
- 修复：删除 MoveId 子串回落；`SpriteBinding` 新增 `moveSounds`（tick、sound、
  original），`EffectVisualLayer` 按招式 tick 播放并通过 `--audio-audit` 打印
  `[AudioAudit] source=move tick=... move=... sound=... original=snd(g,i)`。
  CD/JCD 使用 `s10,11`；MAX 爆气使用 `s10,13` + `s8,1`；超必杀使用
  `s9,0`、`s10,30-32`、`s3,1`、`s4,0`、`s6,1`、`s12,8`、`s10,49-50`、`s12,9-10`。
- 普通拳脚不再拥有通用爆气音；命中/防御仍由 `hit.wav`/`guard.wav` 结算。

### 倒地目标资格

- 原版 Terry 所有 HitDef 的 `hitflag` 均为 `MAF`（不含 L），正式配置统一写入
  `rejectsLyingTargets: true`（攻击与投射物 timeline span 均覆盖）。
- 过滤仍在公共 `HitDetection.CanHitTarget` 执行：完全倒地/起身拒绝，
  空中受击、下落、击飞途中仍可命中；没有为 5C 写单独硬编码。

### HUD

- `PowerBar` 的 P2 改为镜像分段（第 0 格在最右并从右缘填充），与血条方向一致。
- `MaxBar` 由 `frames > 0` 控制 `Visible`；未激活/结束时不再保留黑色空槽，
  激活时显示实际剩余秒数与橙色比例条，P2 同样镜像。

### 超必杀与指令

- 新增普通 High Angle Geyser 3100/3110（1 发收尾 Geyser）与普通 Buster Wolf
  3200/3205（冲撞 + movecontact 后爆炸），保留 MAX 3150（5 发 Geyser）与 3250。
- 指令：Power Geyser 246+A/C；High Angle 236236+B/D；Buster Wolf 236236+A/C；
  MAX 入口 246+AC / 236236+BD / 236236+AC。所有超必杀入口精确匹配按键集合，
  单键=普通版、AC/BD=MAX 版；MAX 期间单键通过 `maxModeCommandIds` 复用同一指令
  自动选 MAX 变体，非 MAX 时完全不参与，因此满气也能主动选普通版。
- 能量：普通 1000；MAX 非 MAX 状态 3000、MAX 中 1000 并结束 MAX；
  同一招式只扣一次，能量不足/非法取消不扣。
- 取消合同保持 r8：普通拳脚/特殊技可取消全部新普通超必杀与 MAX 版；
  普通必杀/超必杀来源禁止；命中或防御确认、窗口、能量、MAX 门禁不变。
- 历史研究回放兼容：BattleScene 在检测到 --p1-fighter-file/--p2-fighter-file/--stage-bounds/
  --headless-authority/--fixed-fps/--shot=/--duel= 时关闭 r6 的 KO 终局演出，保持 D89 即时结算；
  正式玩家对局仍启用 KO 演出。

## R10 实机反馈修订（2026-12-12）

- 模式 2 Power Wave（1050/1070）：生成点仍在手前 64，timeline 判定 localHitbox.minX=-76，
  贴墙/近身也能命中；飞行速度、寿命与 edgeBound 不变。
- 定点喷泉（3050 三发、3150 五发、3000/3100 单发）：角色与墙空间不足时按整组最大
  前向偏移等比压缩，离墙时比例恒 1；保证全部喷泉留在画面内并命中角落对手。
- 可走边界：StageCatalog 使用摄像机画面边缘（camera bound ± 半宽），去掉 MUGEN
  [Bound] screenLeft/Right 的额外内缩。
- 指令容错：识别器在 ←+→ 同时按住（SOCD 中立）时为指令匹配追加当帧 Forward 视图；
  移动/防御/历史方向仍保持 SOCD 中立。
- Buster Wolf 3200：视觉 timeline 仅 state3200；命中/爆炸语音与 burst 只在 3205/3255；
  3200 挥空仅 snd(9,0)/10,49。
- 伤害：正式配置 damageRules.varianceMaximum=0。
- BGM：对战统一 battle-dawn.mp3（循环）；选人 select.mp3 loop=False。
- 13C 仍 323+69 Matched；Stage14–26 的 r10 重跑记录在 local-mugen/r10-final.log。
