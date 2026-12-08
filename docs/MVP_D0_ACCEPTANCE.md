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
- 命中/格挡/越身：已留 `docs/mvp-d/screenshots/air/` 38 张，覆盖 JA/JB/JD/JCD 命中、
  JA/JB/JD 格挡、JA 越身与五招空挥/落地；`d0_air_evidence.py` 最后一轮只重跑了
  `cross` 并覆盖 JSON，截图仍在但权威 JSON 目前只有 5 条 cross 记录。JC 命中/格挡、
  JCD 格挡及其余越身未复现。
- 根因：630 原版 Clsn1 为 14 tick（AIR 七个 2-tick 元素），当前导入为 8；短窗口叠加
  高判定导致训练木桩组合中 JC 易落空。列入 D1 数据修正，修正后重跑 5×4 矩阵。

## D0-2 AB 穿身

- 原版证据：Terry `Statedef 700/710` 在 `AnimElemTime(1) > 0` 起 `PlayerPush = 0`，
  到状态结束（动画时间归零回 State 0）恢复。
- 修复：`MoveDefinition.PlayerPushOffFromFrame`；AB 三招写入 `1`；
  `ApplyOriginalPush` 在任一方处于该窗口时整帧跳过玩家推挤。受击框、攻击框、
  25 帧打击无敌与投技路径均未关闭。原版普通 AB 仅 `PlayerPush=0`，受击/投技资格
  仍然存在；该 25 帧无敌需在 D1 按原版拆分（守卫取消 AB 才带 `NotHitBy SCA`），
  届时重跑 dodge-vs-attack。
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
- 修复（D0 收口版）：schema 4 只补齐文件中**从未出现**的 `Avoid`/`Blowback` 行；
  已存在的自定义键（Space/L/' 等）原样保留；迁移在所有段落读取完成后再落盘，
  不再覆盖 menu/pad 设置。设置界面逐行显示 ABCD 的拳脚名与实际物理键，R 恢复默认。
- 实机验证：迁移夹具（缺行补 O/P、Blowback=Space 保留、双自定义保留、menu/pad 保留）、
  设置内改绑 Y 后重启生效、双键 LP+LK 与 HP+HK、模拟手柄 LB/RB 均通过；
  证据由 `tools/MvpDValidation/d0_shortcut_evidence.py` 生成写入
  `docs/mvp-d/evidence.json`。
- 未完成：真实物理手柄仅模拟注入，未连接实体设备。

## D0-5 地面高度与训练面板

- 逻辑视野保持 290 世界单位；相机基准从 `WorldCenterY=90` 调到 `53.5`，地面落在
  约 85% 画面高（86% 实测），角色仍约 35–38%。
- 训练面板缩小到 336×232、透明度 0.48→0.34、字号 14→13；F6 可隐藏/显示。
- 截图：`10-ground-panel`、`11-ground-hidden`。

## D0-6 Wing 竞技地图

- 新增 `tools/WingStageImporter/`：自研 SWF 解析（CWS、RECT、DefineBits JPEG、
  DefineShape 位图填充、PlaceObject 1/2/3、DefineSprite 时间轴、矩阵/颜色变换）；
  只读原包，不修改 SWF。
- 已导入全部 20 张竞技 SWF（含训练专用的练习加大版）。每张使用完整原版位图
  （1920×1080 或原始尺寸）重采样到 900 世界宽，逐图校准地面线到世界 Y=155，
  缩略图 640×360；BGM 按 `sound/list.txt` 的 stageBG 角色映射关联并复制到
  `data/audio/bgm/wing-*.mp3`。兼容等级如实标注为“单原版位图静态合成”。
- 分类：19 张 competitive；练习加大版进入 training；MVP-C 的菜单拼接图
  wing-galaxy/wing-gears 与本地 MUGEN 测试图改为 classic，不再进入正式竞技轮播。
- 原版 AS2 取证：竞技 SWF 的 `DefineSprite bg1_mc` 只有 `bgArray/v_rate` 注册和
  `allowDomain`，滚动/缩放由未随包的 game shell 执行；因此不开发 Flash 时间轴渲染器。
- 未完成：逐张原版运行截图（Wing P2 确认键自动化仍阻塞；手册确认 P2 数字键 1 确认，
  但窗口注入未稳定），以及正式轮播中 19 张地图的逐张战斗截图。

## D0-7 回归

- C#：1724/1724 PASS（含新增空中相位、PlayerPush 窗口、按住跳跃正/负/连跳测试；
  3 个旧“按住不跳”契约测试已按新需求更新）。
- Python：141/141，零跳过。
- D0-A/B 数据契约（`tools/MvpDValidation/apply_d1_contract.py`，10+2 处）：
  630 Active 8→14、lastActive 13、受击框时段 12→18（原版 7 个 2-tick Clsn2 元素）；
  普通 AB 700/700N/710 移除 25 帧打击无敌（保留 PlayerPush=0）。该补丁属于
  D0-A“active ticks/判定框”与 D0-B“非完全无敌”的收口，不依赖 D1 新规则。
- 冻结：新增 `--frozen-default-bindings`，冻结回放不再依赖本机可变键位。
  13C 323+69 已在当前构建通过；Stage14–26 使用
  `local-mugen/mvp-a-frozen-archive` 无头重跑：14–24 在 `mvp-d0-final3`，
  25–26 以同构建 `--resume-headless-from` 补跑到 `mvp-d0-final3r`；
  最终 13 阶段 **542 对 / 65,069 帧 / 538,586 行** 全部 Matched。
- 阶段 33：模式 2 静态审计 exit 0；cancel205 在当前构建 2 instances / 1 wave /
  1198 authority rows PASS（`local-mugen/mvp-d0-stage33-cancel`）。
- Stage29 地面 CD：9 个 input 场景 + global-pause + lying/wakeup CD 全部逐条匹配
  （`local-mugen/mvp-d0-stage29-cd`，三组退出码 0）。
- Stage31：body 4 场与 reversal 3 场全部逐条匹配
  （`local-mugen/mvp-d0-stage31`，两组退出码 0）。
- UI smoke：MVP-A 与 MVP-B 在当前构建 PASS；验证脚本改为冻结默认键位运行导航用例，
  并在退出时恢复玩家自定义键位。MVP-C PASS。
- 待办：Stage14–26 完整 542、C# 全量、Release 导出与独立目录实测。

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
