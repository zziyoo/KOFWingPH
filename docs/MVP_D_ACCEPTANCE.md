# MVP-D 验收记录（滚动更新）

本文件记录 D0 收口与 D1–D10 的实际门禁结果。未列 PASS 的项一律为未完成。

## D0 收口

| 项 | 状态 | 证据 |
| --- | --- | --- |
| D0-A 空中攻击 5 招 × 命中/格挡/空挥/HitStop/越身/落地 | JA/JB 已确认；JC/JD/JCD 进行中 | `tools/MvpDValidation/d0_air_evidence.py`、`docs/mvp-d/screenshots/air/`、`docs/mvp-d/evidence.json#air` |
| D0-B AB 穿身（双方/同时/距离/版边/推挤恢复） | PASS（攻击/投技交互待 D1/D5） | `d0_ab_evidence.py`、`evidence.json#ab` |
| D0-C 收招按住跳跃矩阵 | PASS（9/9，含提前松开负样本） | `d0_jump_evidence.py`、`evidence.json#jump` |
| D0-D 快捷键默认/迁移/自定义/设置/手柄 | 键盘/迁移/设置 PASS；手柄复跑中 | `d0_shortcut_evidence.py`、`evidence.json#shortcuts` |
| D0-E 20 张竞技地图 + 分类 + BGM | 导入 PASS；逐图加载截图运行中 | `data/stages/wing-*.json`、`d0_stage_evidence.py`、`evidence.json#stages` |
| D0-F 全量门禁 | 未完成 | 见下 |

### D0-A 已确认

- 五个 MoveId/Action：600/610/630/640/650；`SpriteFrameAudit` 同时记录 `clip` 与 `action`。
- JA/JB：命中、格挡、空挥、HitStop（11 帧）、越身、落地均有真实 Vulkan 截图与事件行。
- 格挡场景使用“双方走到版边、防守方持续按后”的方式，避免训练木桩后退导致空挥。

### D0-B 已确认

- 前方回避：95.9 → 180.9，对手 125.9，穿身；结束后间距 55。
- 后方回避（P2）：129.0 → 44.0，穿过 P1。
- 同时回避：双方交换位置（95.9/125.9 → 180.9/40.9）。
- 远距回避不穿身；版边最大 X=220.0（playBounds ±220）。
- 推挤在回避结束后恢复（间距 ≥20）。
- 未完成：普通回避中被攻击/投技的原版交互。原版普通 AB 无打击无敌，
  当前 25 帧为近似值，D1 修正后重测。

### D0-E 已确认

- 20 个 SWF 全部解析：单/双位图、AS2 仅 `bgArray` 注册；导入 900 世界宽静态合成。
- `category`：19 competitive、1 training（练习加大版）；MVP-C 菜单拼接图转 classic。
- BGM 按 `sound/list.txt` 的 stageBG 角色映射复制并写入阶段 JSON。
- 缩略图裁剪 HUD 带；`unsupported` 记录 AS2 不执行、双位图只取主位图等边界。

## 历史门禁（D0 锁定构建）

- C#：1724/1724 PASS（0 失败/0 跳过）。
- Python：141/141 PASS（`NEWKOF_TERRY_AUDIT` 指向仓库根，0 跳过）。
- 13C：323 角色/实体帧 + 69 取消帧 Matched。
- Stage14–26：`local-mugen/mvp-d0-final2` 运行中；14/15/16/17 已 Matched（8+28+58+45 对），18–26 继续。
- Stage33：原版审计 exit 0；cancel205 Vulkan PASS（2 实例 / 1 wave / 1,198 权威行）。
- Stage29/31、GPU 像素、30/60 FPS、MVP smoke、Release/独立包：待运行。

## 已知限制

- 原版 Wing P2 确认键（手册：数字键 1）窗口注入尚未稳定，逐图原版运行对照缺失。
- 真实物理手柄未连接，手柄为模拟注入。
- 普通 AB 打击无敌与空中 630 Active 窗口的原版修正属于 D1，尚未落地。

## D5 Terry 普通投技（PASS，2026-12-08）

| 项 | 状态 | 证据 |
| --- | --- | --- |
| D5-A 原版 800/805 动态取证 | PASS（23 场景；800 探针前缀缺陷已定位并修复） | `docs/mvp-d/d5_native_audit.json`、`tools/MvpDValidation/apply_d5_audit_trace.py` |
| D5-B 数据驱动 ThrowTimeline | PASS（捕获/绑定/定时伤害/释放/拆投/KO/快照） | `core/BattleCore/Combat/ThrowTimeline.cs`、`tests/BattleCore.Tests/ThrowTimelineTests.cs` |
| D5-C 投技交互 | PASS（前后、距离 11、空中/受击拒绝、同帧互投、拆投、KO、版边、快照、能量 0） | `ThrowTimelineTests` 19/19 |
| D5-D 800/805 命令与回落 | PASS（优先级 5、body<=11、失败回落 215） | `tools/MvpDValidation/build_d5_runtime.py` |
| D5-E 伤害/能量 | PASS（基值 20/18 + DamageScript/倍率；不加气） | `D5ThrowDamageExpression_*` |
| D5-F 快照/确定性 | PASS（ThrowLock.DamageMask 一次性伤害） | `D5TerryThrowSnapshot_*` |
| D5-G Vulkan + 真实输入 | PASS（默认/模式 2 800、805、拆投） | `docs/mvp-d/d5_throw_vulkan.json`、`docs/mvp-d/screenshots/throw/` |

- 实机输入：P1 走近后 `F+K` = 800，`F+I` = 805；P2 `Left+Period` = 模式 2 800。
- 默认/模式 2 实测伤害分别出现 148/142（800）与 134（805），由当前 DamageScript
  波动决定；原版对应场景（var21=1/2）为 142/119，已在表达式测试中固定。
- 拆投：抓取后 9 tick 内方向 + 重拳/重脚，成功不扣血并进入恢复；过长或错误按键不拆。
- 全量 C#：1751/1751 PASS。D9 再跑 542/Stage 回归与发布构建。

## D6 防御取消 AB/CD（PASS，2026-12-09）

| 项 | 状态 | 证据 |
| --- | --- | --- |
| 原版 CMD/Guard/PowerAdd 取证 | PASS | `docs/MVP_D_REFERENCE.md#9`、Terry.cmd/Terry.cns |
| 独立 GC 状态 700/710/255 | PASS | `build_d6_guard_cancel.py`、`GuardCancelTests` |
| 1000 气原子消费 / 不足拒绝 | PASS（1030→30；0 气无 GC） | `docs/mvp-d/d6_guard_cancel_vulkan.json` |
| 普通 AB/CD 不从 Blockstun 打开 | PASS（GC 需 GuardCancel 定义） | `GuardCancelTests`、normal-ab/cd 实机对照 |
| 默认/模式 2 | PASS（同一数据契约） | D6 Vulkan 场景 |
| 全量 C# | 1757/1757 PASS | `dotnet test` |

- 实机：P2 重拳压制（P1 持续按后防御），Blockstun 中 P1 按 AB 后/前、CD 分别进入
  710/700/255，每次恰好一条 `PowerAudit delta=-1000`；无气时保持 Blockstun。
- 顺带修复 `--power=` 启动参数：此前 `StartPower` 查找 `--power==`，D3 实机启动气量从未生效。

## D7 练习模式（PASS，2026-12-09）

| 项 | 状态 | 证据 |
| --- | --- | --- |
| 双方能量设置 | PASS（菜单设为 500/500 后实机均 500） | `d7_training_evidence.py#power` |
| 无限能量 | PASS（开启后双方持续 3000，可消耗后补满） | `#infinite` |
| 恢复/重置能量 | PASS（恢复 3000；先设 500 再重置为 0） | `#restore`、`#reset` |
| 投技训练 | PASS（P1 前+重拳命中 800，伤害 148） | `#throw` |
| 拆投训练 | PASS（假人出 800，P1 前+重拳在 tick2 拆投，无伤害） | `#tech` |
| 防御取消训练 | PASS（压制木桩，防御硬直中 AB 进入 710，恰好 -1000） | `#guard-cancel` |
| 中文操作说明 | PASS | `docs/PLAYER_CONTROLS_ZH.md#练习模式d7` |
| 全量 C# | 1760/1760 PASS | `dotnet test` |

- 证据汇总：`docs/mvp-d/d7_training_vulkan.json`，截图 `docs/mvp-d/screenshots/training/`。
- 训练菜单经暂停菜单第 2 项打开；菜单键为渲染帧注入，训练输入使用可随战斗复位
  重新触发的 `--ui-logic-key`（`UiCapture` logic epoch）。

## D9 全量回归（PASS，2026-12-09）

锁定 Debug 构建：`NewKOF.dll 7ab4cfa0…`、`NewKOF.BattleCore.dll e1c61dd9…`。
汇总：`docs/mvp-d/d9_regression.json`。

| 门禁 | 结果 | 证据 |
| --- | --- | --- |
| C# 全量 | 1760/1760 PASS，0 失败/0 跳过 | `dotnet test` |
| Python 导入器 | 141/141 PASS（0 跳过） | `unittest discover`，`NEWKOF_TERRY_AUDIT` |
| 13C 冻结 | 323 角色/实体帧 + 69 取消帧 Matched | `frozen_authority.py --archive-only` |
| 542 冻结回放 | 542 对 / 65,069 帧 / 538,586 行，14–26 全部 Matched | `local-mugen/d9-frozen-542d.log`（`b6d104b8…`） |
| D0 空中 | 20/20 PASS | `build/d9-air.log` |
| D0 AB / 跳跃 / 快捷键 | 7/7、9/9、7/7 PASS | `build/d9-ab.log`、`d9-jump.log`、`d9-shortcuts.log` |
| D0 地图 | 20/20 PASS | `build/d9-stages.log`、`docs/mvp-d/evidence.json#stages` |
| D3 能量 | PowerTests 7/7（C# 子集） | `PowerTests.cs` |
| D5/D6/D7 Vulkan | 4/6/7 场景 PASS | `d5/d6/d7_*_vulkan.json` |
| GPU 像素 | `MUGEN_GPU_PIXELS_PASS` | `build/d9-gpu-pixels.log` |
| 30/60 FPS | 稳态 30/60，backlog 0 | MVP-B `realtime-*` |
| 3v3/流程/结算 | PASS | MVP-B/MVP-C UI smoke |
| Stage29 CD | C# `GroundCd_AcceptSplitPressAndOutranksSingleKick` | C# 全量 |
| Stage31 保留参考 | 542/65,069/538,586 + 1,084 变体核验 | `verified_mirror_replay.py --verify-only` |
| Stage33 模式 2 波 | 数据审计 exit 0；cancel205 2 实例/1 wave/1,198 行 | `audit_mode2_wave.py` |

已知限制：

- Stage31 `mirror_regressions` 当前构建重跑固定依赖旧 Stage30 候选 DLL 指纹，归档候选
  不在本机；本轮只核验保留参考，未改写其记录。
- Stage31/32 的 Python 夹具引用已删除的 `D:/NewKOF-stage30-delivery-r3-stage29`：
  21 项中 13 跳过、2 报缺文件；不属于 141 导入器套件，也不改变游戏代码门禁。
- 未连接真实手柄，手柄路径为模拟事件。
- 重新生成的 D0/MVP-C 证据图片按当前 HUD（能量槽/训练菜单）更新，未修改断言或输入。

## D10 导出与备份（2026-12-09）

| 项 | 结果 |
| --- | --- |
| 重新导出 | `build/windows-mvp-d`（327 MB，含 D3–D7） |
| NewKOF.exe | 109,386,752 B，SHA-256 `3536f30b…` |
| NewKOF.pck | 151,052,492 B，SHA-256 `e61dd600…` |
| 独立运行 | `build/mvp-d-package-run`：对战到 Battle 无 ERROR；训练无限能量 3000 |
| Git bundle | `build/NewKOF-mvp-d.bundle`，complete history（至 `f749679`），`812ab8d8…`，verify okay |
| 推送 | `git push origin main` 被 `Recv failure: Connection was reset` 阻断；未 force/未改凭据 |

最终报告：`docs/MVP_D_REPORT.md`。
