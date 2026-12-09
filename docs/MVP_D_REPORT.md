# NewKOF MVP-D 最终报告

日期：2026-12-09
范围：D0 收口、D5 投技、D6 防御取消、D7 练习模式、D8 MAX/超必杀研究、D9 全量回归、D10 导出。
未开启 MVP-E，未恢复阶段 34。

## 1. 结论

| 阶段 | 结果 |
| --- | --- |
| D0 收口 | PASS（空中 20/20、AB 7/7、跳跃 9/9、快捷键 7/7、地图 20/20） |
| D5 Terry 普通投技 | PASS（800/805 动态契约、时间线、拆投、KO/快照、Vulkan 实机） |
| D6 防御取消 AB/CD | PASS（700/710/255、1000 气原子消费、不足拒绝） |
| D7 练习模式 | PASS（双方能量/无限/恢复/重置、投技/拆投/防御取消训练） |
| D8 MAX/超必杀研究 | 完成（只写入 `docs/MVP_E_DEPENDENCIES.md`，未实现） |
| D9 全量回归 | PASS（锁 Debug 构建，见 §3） |
| D10 导出/备份 | 包与独立运行 PASS；Git bundle 完整；网络推送被重置阻断 |

## 2. 关键实现

- D5：数据驱动 `ThrowTimeline`（捕获 tick、逐段 Bind、定时伤害、`time < 9` 拆投、
  击飞/倒地/起身、`ThrowLock` 一次性伤害与快照）。800/805 独立命令、距离 `<=11`、
  失败回落 5B/5D；原版动态伤害表达式固定在单元测试。
- D6：独立 700/710/255 防御取消状态；仅 Blockstun + HitShakeOver 可进入；
  1000 气在状态转换原子扣除，不足拒绝。
- D7：暂停菜单第 2 项进入 15 行训练设置；`TrainingRules` 负责能量/无限/恢复/重置；
  训练项目（投技/拆投/防御取消）通过位置、假人动作与能量预设组合。
- 兼容：WC 原版、黄金日志、输入序列均未修改；旧投技/普通招式路径保留。

## 3. D9 锁定构建与门禁

- Debug 构建指纹：
  `NewKOF.dll 7ab4cfa0128d7c629d233fde8f316f654a155a7b089a0a96fa245bcde4977b6d`
  `NewKOF.BattleCore.dll e1c61dd90a79d9663ee524da052b5ee7d8b11aa9181bc62d2c40b12b7f3ac0b5`
- C#：1760/1760 PASS（0 失败/0 跳过）。
- Python 导入器：141/141 PASS。
- 13C：323 角色/实体帧 + 69 取消帧 Matched。
- 冻结回放：14–26 共 542 对 / 65,069 逻辑帧 / 538,586 权威行全部 Matched
  （`local-mugen/d9-frozen-542d.log`，SHA-256 `b6d104b8…`）。
- Vulkan：GPU 像素 PASS；D5 4 场景、D6 6 场景、D7 7 场景 PASS；
  MVP-B（含 3v3、30/60 FPS/backlog 0）与 MVP-C 流程 PASS。
- Stage29 CD（C#）、Stage31 保留参考（542/65,069/538,586 + 1,084 变体）、
  Stage33 模式 2 波数据审计 PASS。
- 汇总：`docs/mvp-d/d9_regression.json`。

## 4. D10 包

- 位置：`build/windows-mvp-d`（327 MB）。
- `NewKOF.exe` 109,386,752 B，
  SHA-256 `3536f30bd2c88886202bbc2d5b487d808d97b9f3d2c05434f357709c18ec234b`。
- `NewKOF.pck` 151,052,492 B，
  SHA-256 `e61dd60029456217ad634e33666d3e9b112bdd93bf90cae83012af06fa106c50`。
- 独立目录 `build/mvp-d-package-run` 实测：正常选人/对战到 Battle 无 ERROR；
  训练菜单无限能量开启后双方持续 3000。
- Git bundle：`build/NewKOF-mvp-d.bundle`（complete history），
  SHA-256 `5407295590ee18b161a6f1aff37e782b44e136503ab6a59a3748d9a03c0d0aa2`。

## 5. 推送状态

- `git push origin main` 返回
  `fatal: unable to access 'https://github.com/zziyoo/KOFWingPH.git/': Recv failure: Connection was reset`。
- 未 force push、未改写历史、未改动/输出凭据；失败原因为网络/远端连接。
- 本地提交与 bundle 已就绪，可在网络恢复后正常推送。

## 6. 已知限制

- 未连接真实手柄，手柄为模拟事件；Wing 素材仍为 SWF 位图提取。
- Stage31 `mirror_regressions` 当前构建重跑固定依赖旧 Stage30 候选 DLL 指纹，
  本机仅有保留参考；已核验参考未改写。
- Stage31/32 的 Python 夹具依赖已删除的 `D:/NewKOF-stage30-delivery-r3-stage29`
  （21 项中 13 跳过、2 缺文件），不属于 141 导入器套件。
- MAX/超必杀只完成取证与拆分建议，未实现。
