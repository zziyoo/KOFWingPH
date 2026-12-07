# MVP-D0 验收状态（进行中，未锁定）

本轮按“先复现、再修复、再实机留证”的顺序处理 MVP-C 实机反馈。**当前不是最终 PASS**：
D0-6 的原版逐图运行对照、D0-1 的命中/格挡/HitStop 组合、D0-2 的边缘/投技交互、全量 542
冻结与导出包回归仍需在最终构建上完成。阶段 34 仍未恢复。

## 构建指纹（本轮候选，会继续变化）

- Debug 候选：`NewKOF.dll bc648263…`、`NewKOF.BattleCore.dll ffffc6e0…`（D0 修复中途构建，非最终锁）
- 冻结探针：`local-mugen/mvp-d0-frozen-14-16c`（仅 14–16）

## D0-1 空中攻击动画

- 根因：空中招式实际通过 sprite binding 的 `moves`/`moveTimelines` 播放，但
  `AnimationResolver` 没有 presentation `moves` 条目，回落成 `Startup`；随后
  `FighterVisual.SpriteClip` 又按绑定状态表把 `AirAttack` 强制映射为 `jump`，
  最终 `clip=jump action=41`。
- 修复：移动中不再应用状态级动画覆盖；`SpriteBinding.ResolveClip` 将 `AirAttack`
  解析为原版 `Active` 段；攻击窗仍由 `MoveElapsed − Startup` 决定。
- 实机证据（最终候选 Debug，真实窗口）：
  `01-air-ja`…`05-air-jcd`；审计确认 `clip=air_light_punch action=600`、
  `air_light_kick 610`、`air_heavy_punch 630`、`air_heavy_kick 640`、`air_blowback 650`，
  `MoveId` 与 `AnimElem/tick` 一致；落地帧 `clip=landing action=47`、5 帧硬直。
- 未完成：命中/格挡/HitStop/越身的逐项截图组合（当前仅验证空挥与落地；训练场近身
  空中重拳测试未命中，需要重新设计时序）。

## D0-2 AB 穿身

- 原版证据：Terry `Statedef 700/710` 在 `AnimElemTime(1) > 0` 起 `PlayerPush = 0`，
  到状态结束（动画时间归零回 State 0）恢复。
- 修复：`MoveDefinition.PlayerPushOffFromFrame`；AB 三招写入 `1`；
  `ApplyOriginalPush` 在任一方处于该窗口时整帧跳过玩家推挤。受击框、攻击框、
  25 帧打击无敌与投技路径均未关闭。
- 实机证据：P1 走到贴身→前方 AB 从 126 穿到 211（对手 156），双方朝向互换；
  P2 反向穿身；双方同时 AB 完全换边；结束后推挤恢复（保持约 30 单位合法间距）。
  截图 `06-ab-pass-mid`、`07-ab-pass-after`。
- 未完成：舞台边缘 AB、回避中普通攻击/投技实际交互（结构未改，缺实机组合证据）。

## D0-3 收招期间按住跳跃

- 原版参考：本机拳皇 Wing 实测持续按住上会连续起跳；MUGEN 端口的 `D,$U` 边沿规则
  不作为目标。
- 修复：控制权恢复帧（Recovery/Hitstun/Blockstun/Landing/Knockdown/Wakeup）按当前
  电平起跳；站立/蹲下的持续按住仍为一次；落地帧把 `UpHeld` 清为未按住，使仍按住的
  上方向在下一帧重新起跳。未把其它指令改为电平触发。
- 验证：地面 CD（总 49 帧）起手后按住上，收招结束同帧 PreJump；提前松开则不跳；
  持续按住形成 42 帧周期的连续跳。截图 `08-jump-held-after-cd`、`09-jump-early-release`。
- 未完成：HitStop 中按住、左右换边后的跳跃方向、各类命中/格挡收招的逐项实机截图。

## D0-4 AB/CD 快捷键

- 实机根因：本机持久化配置是旧布局（轻拳 U、重拳 J、Blowback = Space），
  P（文档默认）无绑定；快捷键链路本身正常（O 触发 700，Space 触发 250）。
- 修复：schema 4；旧配置加载时把 `Avoid`/`Blowback` 归位到默认 O/P（默认键已被其它
  动作占用则保留），并立即落盘。AB/CD 仍由组合位经 InputBuffer/Command 识别。
- 实机验证：默认 P1 O/P；双键 LP+LK（U+I）与 HP+HK（J+K）同帧均正确；设置界面把 CD
  改绑为 Y 后重启仍生效，P 不再触发；再改回 P 并确认。`docs/mvp-c/screenshots/10-key-config.png`
  为键位界面；D0 专项截图待补。
- 未完成：模拟手柄 AB/CD 实机、长按连续发动/多设备释放组合。

## D0-5 地面高度与训练面板

- 逻辑视野保持 290 世界单位；相机基准从 `WorldCenterY=90` 调到 `53.5`，地面落在
  约 85% 画面高（86% 实测），角色仍约 35–38%。
- 训练面板缩小到 336×232、透明度 0.48→0.34、字号 14→13；F6 可隐藏/显示。
- 截图：`10-ground-panel`、`11-ground-hidden`。

## D0-6 Wing 竞技地图

- 新增 `tools/WingStageImporter/`：自研 SWF 解析（CWS、RECT、DefineBits JPEG、
  DefineShape 位图填充、PlaceObject 1/2/3、DefineSprite 时间轴、矩阵/颜色变换）；
  只读原包，不修改 SWF。
- 已导入并实机可玩 6 张真实竞技场（单 bitmap + AS2 滚动，兼容等级=静态合成）：
  双龙之塔、寂静花园、终焉之间、冰墓、城门外、东方实验室。
  每张 900×506/726 世界纹理，地面按各自 floorFraction 对齐到 155，缩略图 640×360。
- 截图：`12-stage-twin-dragon`…`16-stage-silent-garden`；原版运行对照
  `17-original-silent-garden-runtime`（另有原版舞台选择预览 `.screenshots/wing-original/17-stage-select.png`）。
- 未完成：逐张原版运行截图（原版 P2 确认键阻塞自动化）、背景动画/多层视差
  （这些 SWF 实际只有单一位图 + AS2 滚动，已如实标注）、剩余 14 张 SWF 批量导入与筛选。

## D0-7 回归

- C#：1724/1724 PASS（含新增空中相位、PlayerPush 窗口、按住跳跃正/负/连跳测试；
  3 个旧“按住不跳”契约测试已按新需求更新）。
- 冻结：新增 `--frozen-default-bindings`，冻结回放不再依赖本机可变键位；
  Stage 14（8 对/640 帧/2,560 行）在 D0 构建上 PASS。15–26、13C、导出包待最终构建重跑。
- 待办：完整 542、Stage33 审计/cancel205、MVP-C/MVP-B UI smoke、Release 导出与独立目录。

## 为什么 MVP-C 自动化没有发现

1. 空中攻击 smoke 只核对“造成伤害/截图非空”，没有核对 `SpriteFrameAudit` 的
   `clip/action`；绑定的 `AirAttack→jump` 恰好让画面看似正常。
2. AB 用例只验证单次位移/价格，没有“走到贴身再穿身”的场景，也没有双方同时 AB。
3. 跳跃测试明确写死了“按住不跳、落地不连跳”的旧契约，与实机需求相反。
4. 键位测试只读 JSON/断言默认值；没有覆盖“旧布局升级后 P 键无绑定”的真实配置。
5. 地面构图只验证角色比例，没有与 Wing 的实际地面基准线对照。
6. 地图导入用菜单位图拼地面层，未解析竞技地图 SWF 的真实位图/形状填充。

## 约束

- 未修改原始 Wing 包/竞技 SWF；未引入 Flash 播放器或 AS2 虚拟机。
- 未改黄金日志/输入/断言；未用位置容差或伤害调整掩盖差异。
- AB 只在原版 PlayerPush 窗口关闭推挤，未全局关闭碰撞、未取消受击/投技资格。
