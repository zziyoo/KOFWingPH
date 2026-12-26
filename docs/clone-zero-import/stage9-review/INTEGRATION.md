# 第九阶段择取复验

`codex/clone-zero-import` 从 `d3278a7b50330dd6ce00161a349f333fc104451c` 普通 cherry-pick 复审提交 `5723b63bd6ceed0e224e89fe7ba44877062c1c06`，生成 `70cbf57d605642bd9201725291ca2a4ec69d4ab2`。择取提交与复审提交的树完全相同。[兼容性反例与规则](REVIEW.md)

| 验收 | 本轮结果 |
| --- | --- |
| 回避 | 44 例缓存通过场地、运行时、输入和轨迹门禁，投影与提交内容一致。Core 的回避测试 45 项全过，含 44 例逐拍回放。 |
| 历史门禁 | 116 例固定原生缓存通过结构、指纹与逐事件门禁，报告与提交内容一致，原生启动 0 次。 |
| 气量 | 重验 20 份原生缓存并用同一输入重放 Core，取消判定 20/20 一致、气量 16/20 一致。四例满气首拍原生 2020、本地 2000。 |
| 全量 Core | 4843 通过，0 失败，0 跳过。 |
| 全量 Python | 14 个目录共 276 项，0 跳过。R19Q 的一个测试在三个角色子例失败，其余通过。 |
| Godot 4.7.2 Mono | 构建 0 警告、0 错误。Dodge 33 帧全部对齐；AirCombo 三段逐拍一致、P2 最低生命 855；GroundSlam 反应序列与 875 生命结算一致。三份报告与提交内容相同。 |

`dodge_probe.py --repack` 的旧代码读取每个用例的 `gate`，而采集器把它写在 manifest 顶层，导致已有缓存抛出 `KeyError`。重打包现校验顶层 gate，以及每例场地、输入、轨迹指纹。缺 manifest 时退出，`--repack` 和 `--resume` 互斥。复跑 44 例得到相同投影。

## R19Q 历史夹具

在候选与 detached `d3278a7` 分别运行 `tools/R19Q` 的 11 项测试。逐角色比对原始文件、解析结果、渲染 PNG 和 JSON，SHA-256 相同。两次都在 `LocalAssetAuditTests.test_real_local_audit_has_zero_visual_and_binding_defects` 的 `requiredClips` 断言得到以下结果。

| 角色 | 同素材基线 | 候选 |
| --- | --- | --- |
| `rugal-2002` | 缺 `guard_crouch`、`air_guard`、`landing` | 相同 |
| `kyo-orochi` | 缺 `guard_crouch`、`air_guard`、`landing` | 相同 |
| `krizalid` | 缺 `guard_crouch`、`air_guard`、`landing` | 相同 |

## 满气首拍的后续回归要求

将首拍奖励作为独立的待入账事件保存。防御取消先用奖励前气量判定并扣费，在原生结算阶段将奖励入账，入账时继续使用全局 3000 上限。快照字段按版本门禁保存每席的奖励及其结算状态，覆盖挂起期间存档、重放、恰好一次入账和旧版无字段快照。现有 20 例作为接收门槛，四例满气首拍应从 2000 转为 2020，其余 16 例及 20 例的取消判定须保持一致。[原生矩阵](guard-cancel-meter-native.json)

[下一条攻击型必杀 State 1000 的证据与共享能力需求](../STATE_1000.md)
