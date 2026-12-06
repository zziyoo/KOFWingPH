# 阶段 33 验收状态

## 2026-12-06 实施中：模式 2 Power Wave 本体已接入并取得首批真实 Vulkan 证据

本轮实现并验证了模式 2 State 1050 根动作与 1070 标准 Projectile。默认模式配置逐字节继承阶段 32 r2；旧导入器、旧黄金数据与 `project.godot` 未改。C# 全量 **1701/1701**、Python 导入器 **141/141**、阶段 33 审计通过、13C 通过。真实 Vulkan 7 场（命中/站防/蹲防/远距×2/空挥越身/根被打断）与 205→1050 取消场景、同种子与实时 30/60 已实际运行。阶段 32 强版 13/13、弱版 8/8、镜像 2/2 已在最终 DLL 上重跑通过；14–26 冻结回放重跑至 stage17 后未完成；GPU 像素夹具未通过。34 未开启。

### 结论表（本文件底部保留未完成项）

| 门禁 | 结果 | 证据 |
| --- | --- | --- |
| 33A 原版源码/实体类型/CMD/生命周期 | PASS | `tools/Stage33Validation/audit_mode2_wave.py`：固定 ZIP、Terry-S、CMD、State 1050/1070、Action 1050/1071、伤害基数、`!NumProj`、六个取消来源、reserved 四来源、两次构建确定性 |
| 33B 真实本体与实体生命周期 | PASS | `local-mugen/stage33-vulkan-final`：hit-100/guard-100/crouch-guard-100/hit-150/hit-160/jump-120/interrupt36k，sprite+plain，1072–1120 权威行/场；实体生成 tick、+68、速度 4、命中帧/伤害/格挡/削血/下一 tick 移除/越界销毁均与原版比对 |
| 33C 输入竞争/占用/重发/模式隔离 | PARTIAL | C#：`!NumProj` 期间保留缓冲、其他合法候选（300）回退、实体消失后重发、镜像方向、双 1070 相杀；原版重复输入探针 `refire2/3/5`。真实 Vulkan 重复输入受原版命令结算相位 1 tick 影响，未单独计入门禁 |
| 33D 取消/300/310/停顿/反制/实体交互 | PARTIAL | Vulkan `cancel205`（205→1050，2 instances，1072 权威行）；C# 205/215 窗口、窗口外拒绝、300/310 reserved 路由加载；C# 1070 相杀；300/310 的 Vulkan 取消与 1210 反制未单独运行 |
| 33E 默认 Wave/强 Rising Tackle/旧规则共存 | PASS | 默认三份 JSON 与 r2 字节一致；阶段 32 强版 13/13 已在最终 DLL 上重跑通过（2537/2754/2548/2548/2660/2748/2733/2436/2759/2747/2759/2748/2701 行）；弱版 8/8 通过（2215/2355/2215/2343/2219/2359/2220/2434 行）；强版镜像 2/2 通过（2537/2754 行） |
| 33F 真实 Vulkan/视觉/同种子/快照/像素/实时 | PARTIAL | 7 场真实 Vulkan、sprite+plain 相同权威行、同种子两次 `stage33-vulkan-final`/`-b` 逐行一致；实时 60 `[48,59,60]`、30 `[30,30,30]`；13C 323 角色/实体帧 + 69 取消；GPU 像素夹具两次运行均超时（非 GPU 冒烟仅 `MUGEN_SMOKE_PASS`），未取得 `MUGEN_GPU_PIXELS_PASS` |
| 33G 全量测试/构建/六 JSON/13C/冻结 | PARTIAL | C# 1701/1701、Python 141/141、审计、13C；构建 BattleCore/Godot 0 警告 0 错误；六 JSON 两次构建一致；14–26 冻结回放在最终构建上重跑至 stage17 后因耗时停止，未取得 542 对完整 Matched |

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

- 冻结回放（542 对／65,069 帧／538,586 行）在最终构建上重跑到 stage17 后停止；输出目录 `local-mugen/stage33-frozen-542-r1` 只有 stage14–17 的部分结果，不能计入 PASS。
- 阶段 32 强 13/13 与弱 8/8 需在最终 DLL 上重跑（此前 32 证据属于旧构建，不直接继承）。
- GPU 像素夹具 `MUGEN_GPU_PIXELS_PASS` 未取得：两次带 `--gpu-pixels` 的运行都在等待 15 个渲染帧时超时；只有非 GPU `MUGEN_SMOKE_PASS`。
- 双席模式 2 镜像与双方同时发射的**原版**探针需要双方 Grant；当前固定引擎只对 P1 注入 Grant。尝试用本地 test-runtime 重建双席注入副本，但 Go 模块代理不可达；C# 已覆盖镜像方向、双实体相杀与占用，原版 Vulkan 双席场景未计入门禁。
- 重复输入 Vulkan 场景存在原版命令结算晚 1 tick 的相位差（同一输入序列下原版 state-change 在按钮帧+1），未以放宽比较的方式计入通过。
- 300/310 的 Vulkan 取消场景与 1210 反制交互未单独运行；配置与 C# 路由已加载。

阶段 33 尚未正式 PASS；在 33A–33G 全部满足前不合并、不推送、不开启阶段 34。
