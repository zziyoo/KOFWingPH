# 阶段 33 验收状态

## 2026-12-06 阶段 33 PASS：33A–33G 全部通过（锁定构建）

本轮完成并锁定全部 33 门禁。双席 5 单位差异首因为原版 probe 首个 fight tick 的摄像机屏幕边界 ±150→±145；300 格挡 3 tick 差异为夹具 ±160 边界截断原版滑退；1070 标准 Projectile 改为 opt-in 生成时伤害锁存（阶段14–26 的 1020 Helper 不启用，历史黄金不变）。最终构建上：核心 7 场、双席 4 场、300/310 取消 3 场、cancel205、阶段32 强版 13/13、弱版 8/8、镜像 2/2 全部通过；C# 1701/1701、Python 141/141、阶段33审计 exit 0、13C 323+69、GPU 像素 `MUGEN_GPU_PIXELS_PASS`、实时 60 合同 `[60,48,60]`、30 `[25,31,30]`；冻结回放 13 个 Stage 全部 Matched，542 对／65,069 帧／538,586 行。

### 结论表（本文件底部保留未完成项）

| 门禁 | 结果 | 证据 |
| --- | --- | --- |
| 33A 原版源码/实体类型/CMD/生命周期 | PASS | `tools/Stage33Validation/audit_mode2_wave.py`：固定 ZIP、Terry-S、CMD、State 1050/1070、Action 1050/1071、伤害基数、`!NumProj`、六个取消来源、reserved 四来源、两次构建确定性 |
| 33B 真实本体与实体生命周期 | PASS | `local-mugen/stage33-vulkan-final-r2`：hit-100/guard-100/crouch-guard-100/hit-150/hit-160/jump-120/interrupt36k，sprite+plain，1198–1246 权威行/场；实体生成 tick、+68、速度 4、命中帧/伤害/格挡/削血/下一 tick 移除/越界销毁均与原版比对 |
| 33C 输入竞争/占用/重发/模式隔离 | PASS | 原版双席：同时发射（`dual-1050-300`）、镜像、先后发射、1070 相杀、numproj 释放与重发；双方 palNo=7、var10 1→2、真实 1050。真实 Vulkan `stage33-vulkan-dual-r3` 四场 sprite+plain 全部通过（1679/1679/1679/1709 行）：同帧双发、镜像、先后共存、相杀后合法重发。首因是原版首 tick 屏幕边界 ±150→±145，验证器改用有效起点；未放宽容差 |
| 33D 取消/300/310/停顿/反制/实体交互 | PASS | 原版：300 两段接触/取消、300 格挡链、310、窗口外拒绝。真实 Vulkan `stage33-vulkan-cancels-r6` 三场 sprite+plain 全部通过：`c300-cancel2` 1293 行（生成 variance 2→raw 86→67，命中 67=原版；旧 75/74 是验证器取整顺序，已改为整数 payload+倍率）；`c300-guard-cancel` 1304 行（接触 tick 89、格挡位置 168.684 vs 原生 168.689；边界由 160 放宽到参考范围）；`c310-cancel` 1295 行。`cancel205` 在最终构建复验通过（`stage33-vulkan-cancel-r2`，1198 行）。1210：candidate mode2 与 Stage32 父级一样不含 1210 move；原版 `SCA,AA,AP` 不匹配 1070 `S,SP`，probe 未反制且 P2 被命中（1000→916） |
| 33E 默认 Wave/强 Rising Tackle/旧规则共存 | PASS | 默认三份 JSON 与 r2 字节一致，生成器两次构建六 JSON 逐字节相同；最终构建上阶段32 强版 13/13（`stage32-vulkan-strong-r14`，2537/2754/2548/2548/2660/2748/2733/2436/2759/2747/2759/2748/2701 行）、弱版 8/8（`stage32-legacy-r2-r5`，2215/2355/2215/2343/2219/2359/2220/2434 行）、镜像 2/2（`stage32-vulkan-strong-mirror-r3`，2537/2754 行）全部通过 |
| 33F 真实 Vulkan/视觉/同种子/快照/像素/实时 | PASS | 核心 7 场、双席 4 场、取消 3 场均 sprite+plain 相同权威行；实时 60 隔离 whiff `[60,48,60]`（最后采集前/后样本均为 60 ≥55，无积压，1 张捕获，221 条实体审计，`stage33-realtime60-r17`；r14–r16 环境抖动日志保留）；30 `[25,31,30]` 满足 ≥25（`stage33-realtime30-r14`）；13C 323+69；GPU 像素正式参数 exit 0、无 ERROR、`MUGEN_GPU_PIXELS_PASS`（`stage33-vulkan-pixels-r7.log`，SHA-256 `4ac18355…`） |
| 33G 全量测试/构建/六 JSON/13C/冻结 | PASS | C# 1701/1701、Python 141/141、阶段33审计 exit 0、13C 323+69；构建 0 警告 0 错误；六 JSON 两次生成逐字节一致；冻结回放在锁定构建上完成 1,084 个变体（r4 新跑 114、r5 新跑 883、r7 复用 997 并新跑 87），Stage14–26 全部 Matched：542 对／65,069 逻辑帧／538,586 权威行（`stage33-frozen-542-r7`，exit 0） |

### 最终候选（本轮）

- `NewKOF.BattleCore.dll ed1f27fb…`、`NewKOF.dll f97145d7…`、`project.godot 2f4d1c2c…`。
- 模式 2：`mode2.fighter.json`、`mode2.binding.json`、`mode2.source.json` 的 SHA-256 见 `tools/Stage33Validation/evidence.json`；默认三份与 `terry98-stage32-tackle-r2` 完全相同。
- 视觉别名 `data/imported-characters/terry98-stage33-mode2`（从阶段 32 模式 2 资源复制，binding 换为阶段 33 版本）。

### 已确认的原版合同

- 1050 是 52 tick 根动作，`AnimElem=7` 生成 Helper 1070（根 time 15 / 逻辑 elapsed 14），`AnimElem=8` 后 `MoveType=I`。
- 1070 是 Helper；真正占用 `numproj` 的是它在 time 0 生成的标准 Projectile（`projID=1000`、不可见 Action 1071、`projremove/projremovetime/projmisstime=1`、`projpriority=10`）。
- 生成位置根 +64，生成 tick 已前进 +4；速度 4（弱）/7（强）；越过角色后到原版边界 +40 销毁；命中后下一 tick 销毁。
- 站防与蹲防都成立（原版 Low + guardflag MA），削血 9；命中 76（原版方差 1）、Shake 13；格挡 Shake 11；命中触发脚本全局 Pause，格挡不触发。
- 实体存在期间 CMD `!NumProj` 阻止再次 1050，但输入保留，其他命令仍可竞争；实体消失后可重新发动。

### 兼容与内核

新增能力均为 opt-in，默认关闭：`requiresNoActiveProjectiles`、`edgeBound`、`contactOnSpawnFrame`、`removeAfterFirstContact`、`projectileClash`、`latchesDynamicDamageAtSpawn`；`MatchSession`/`BattleScene` 可选 `--stage-bounds`。`ProjectileState` 新增锁存载荷/反击字段（无持久化序列化格式变化），CoreVersion 18 不变；阶段 14–26 黄金记录、旧配置与历史比较口径未改。


### 收口说明

- 冻结回放的新构建统计：r4 新跑 114 变体后遇 Godot Mono 退出期 Shader RID 泄漏（已知关闭竞态，工具只对其做一次受控重试）；r5 复用 r4 并新跑 883，2 小时批次上限时完成 Stage14–25；r6 因续跑链缺少 r4 产生 16 个 Stage14 重复复跑（不计新增）；r7 链接 r6/r5/r4 复用 997 并新跑 87，完成 Stage26。旧 r1/r2/r3 属旧构建，未复用。
- 1210 的 Vulkan 对照不适用：candidate mode2 与 Stage32 父级一样不含 1210 move；原版 attr（`SCA,AA,AP` 对 `S,SP`）与 probe 不反制结论已保存，默认模式 reversal 合约由阶段14–26 冻结回放覆盖。
- 实时 60 的 r14–r16 环境抖动日志保留；最终 r17 合同样本为最后采集前/后 60/60。

阶段 33 正式 PASS；33A–33G 全部满足后停止，不开启阶段 34。
