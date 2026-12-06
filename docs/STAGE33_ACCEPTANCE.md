# 阶段 33 验收状态

## 2026-12-06 实施中：双席原版证据补齐，图形门禁通过，冻结回放续跑中

本轮完成双席模式 2 原版取证：固定引擎无需重建即可用 `-p1.pal 7 -p2.pal 7` 让双方通过真实 Grant 进入模式 2（var10 1→2）；独立审计副本仅增加 `RESEARCH_MODE_ALL_SEATS` 只读 trace。原版已证明双方同时/镜像发射、先后发射、1070 标准 Projectile 相杀、相杀后 numproj 释放与重发、300/310 接触取消及窗口外拒绝、1210 不反制 1070 标准 Projectile。GPU 像素夹具在正式参数下取得 `MUGEN_GPU_PIXELS_PASS`；60 FPS 在隔离 whiff 场景按阶段 31 合同取得 `[56,56,60]`、无积压、1 张捕获。14–26 冻结回放以 r1+r2 续跑中。仍然阻塞的是双席/300 取消的真实 Vulkan 对照与完整 542 对回放。34 未开启。

### 结论表（本文件底部保留未完成项）

| 门禁 | 结果 | 证据 |
| --- | --- | --- |
| 33A 原版源码/实体类型/CMD/生命周期 | PASS | `tools/Stage33Validation/audit_mode2_wave.py`：固定 ZIP、Terry-S、CMD、State 1050/1070、Action 1050/1071、伤害基数、`!NumProj`、六个取消来源、reserved 四来源、两次构建确定性 |
| 33B 真实本体与实体生命周期 | PASS | `local-mugen/stage33-vulkan-final`：hit-100/guard-100/crouch-guard-100/hit-150/hit-160/jump-120/interrupt36k，sprite+plain，1072–1120 权威行/场；实体生成 tick、+68、速度 4、命中帧/伤害/格挡/削血/下一 tick 移除/越界销毁均与原版比对 |
| 33C 输入竞争/占用/重发/模式隔离 | PARTIAL | 原版双席已证明：同时发射（`dual-1050-300`）、镜像（P1 +150/P2 -150，向内发射）、先后发射（frame 6/36）、1070 相杀（frame 35/51）、相杀后 numproj 释放并双方重发（frame 71/85/99）；双方 palNo=7、var10 1→2、真实 1050 入口。`stage33-native-dual-r1` 保存双席 trace。真实 Vulkan 双席场景因 P1 行走输入时序 5 单位偏差未通过（`stage33-vulkan-dual-r1`，见阻塞） |
| 33D 取消/300/310/停顿/反制/实体交互 | PARTIAL | 原版：300 接触后 var1=2，frame 46 取消入 1050；300 被格挡接触同样在 frame 46 取消，波动 frame 77 削血 9；310 接触后 frame 21 取消入 1050；两者窗口外（28/60 与 30）拒绝。Vulkan：`cancel205` PASS；`cancel310` PASS（2 instances、1 wave、1079 行）。`cancel300` 仍在 Vulkan 失败：命中链 expected 75 / got 74（原版连锁后 67，前后生命 941 vs 940）；格挡链 expected contact tick 89 / got 86（守卫击退差 3 tick）。1210：ReversalDef `SCA,AA,AP` 不匹配 1070 标准 Projectile 的 `S,SP`，原版 probe 中 1210 未反制且 P2 被命中（life 1000→916），P1 未受反制 |
| 33E 默认 Wave/强 Rising Tackle/旧规则共存 | PASS | 默认三份 JSON 与 r2 字节一致；阶段 32 强版 13/13 已在最终 DLL 上重跑通过（2537/2754/2548/2548/2660/2748/2733/2436/2759/2747/2759/2748/2701 行）；弱版 8/8 通过（2215/2355/2215/2343/2219/2359/2220/2434 行）；强版镜像 2/2 通过（2537/2754 行） |
| 33F 真实 Vulkan/视觉/同种子/快照/像素/实时 | PASS | 7 场真实 Vulkan、sprite+plain 相同权威行、同种子两次逐行一致；实时 60 隔离复验 `[56,56,60]`（采集前/采集后最后样本均 ≥55，无积压，1 张捕获，333 条实体审计，`stage33-realtime60-r13`）；30 `[30,30,30]`；13C 323+69；GPU 像素夹具正式参数下 exit 0、无 ERROR、`MUGEN_GPU_PIXELS_PASS`（`stage33-vulkan-pixels-r6.log`，SHA-256 `4ac18355…`） |
| 33G 全量测试/构建/六 JSON/13C/冻结 | PARTIAL | C# 1701/1701、Python 141/141、审计、13C；构建 BattleCore/Godot 0 警告 0 错误；六 JSON 两次构建一致；14–26 冻结回放以 r1（246 变体）+ r2（79 变体）为 resume 源、输出 `stage33-frozen-542-r2/r3` 续跑中，尚未取得 542 对完整 Matched |

### 最终候选（本轮）

- `NewKOF.BattleCore.dll 67c2de5f…`、`NewKOF.dll 268780fb…`、`project.godot 2f4d1c2c…`。
- 模式 2：`mode2.fighter.json`、`mode2.binding.json`、`mode2.source.json` 的 SHA-256 见 `tools/Stage33Validation/evidence.json`；默认三份与 `terry98-stage32-tackle-r2` 完全相同。
- 视觉别名 `data/imported-characters/terry98-stage33-mode2`（从阶段 32 模式 2 资源复制，binding 换为阶段 33 版本）。

### 已确认的原版合同

- 1050 是 52 tick 根动作，`AnimElem=7` 生成 Helper 1070（根 time 15 / 逻辑 elapsed 14），`AnimElem=8` 后 `MoveType=I`。
- 1070 是 Helper；真正占用 `numproj` 的是它在 time 0 生成的标准 Projectile（`projID=1000`、不可见 Action 1071、`projremove/projremovetime/projmisstime=1`、`projpriority=10`）。
- 生成位置根 +64，生成 tick 已前进 +4；速度 4（弱）/7（强）；越过角色后到原版边界 +40 销毁；命中后下一 tick 销毁。
- 站防与蹲防都成立（原版 Low + guardflag MA），削血 9；命中 76（原版方差 1）、Shake 13；格挡 Shake 11；命中触发脚本全局 Pause，格挡不触发。
- 实体存在期间 CMD `!NumProj` 阻止再次 1050，但输入保留，其他命令仍可竞争；实体消失后可重新发动。

### 兼容与内核

新增能力均为 opt-in，默认关闭：`requiresNoActiveProjectiles`、`edgeBound`、`contactOnSpawnFrame`、`removeAfterFirstContact`、`projectileClash`；`MatchSession`/`BattleScene` 可选 `--stage-bounds`。未新增快照字段，CoreVersion 18 不变；阶段 14–26 黄金记录、旧配置与历史比较口径未改。

### 未完成 / 阻塞

- 冻结回放（542 对／65,069 帧／538,586 行）：r1+r2 已完成的前置变体分别为 246 和 79 个；`stage33-frozen-542-r2/r3` 续跑尚未结束，未取得最终 13 个 Matched。
- 双席/镜像 Vulkan 场景：`stage33-vulkan-dual-r1` 在实体 1 处报原生 X -73.83 vs Vulkan -78.83（5 单位），根因是原版 P1 行走输入与 Godot renderkey 相位的对齐差异；未用放宽容差的方式计入通过。
- 300 取消 Vulkan：`stage33-vulkan-cancels-r2` 的 `cancel300` 在连锁 300 后实体伤害 expected 75 / got 74；原版同场景为 67（P2 生命 941 vs Vulkan 940 进入投射物命中）。这是 300 连锁到 1050 的动态伤害/取整差异。改用格挡接触后（`stage33-vulkan-cancels-r3`），原版削血 9 成立，但 Vulkan 的守卫击退使接触 tick 为 86，原版映射为 89。两处均为真实动态差异，未用放宽比较规避。
- 310 取消 Vulkan 已 PASS（1079 行）；1210 反制已由原版 probe 明确为不匹配 1070 标准 Projectile，未伪造反制轨迹。
- 重复输入 Vulkan 场景存在原版命令结算晚 1 tick 的相位差（同一输入序列下原版 state-change 在按钮帧+1），未以放宽比较的方式计入通过。

阶段 33 尚未正式 PASS；在 33A–33G 全部满足前不合并、不推送、不开启阶段 34。
