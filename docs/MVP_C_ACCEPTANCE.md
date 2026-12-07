# MVP-C 验收状态

## 结论

MVP-C1–C11 已完成，并在最终 Debug 构建上通过 542 对冻结回放、C#/Python 全量、Stage33 审计、真实窗口 UI/30-60 FPS 与独立目录导出包验收。本轮不开启 MVP-D，不恢复阶段 34。

交付物仍为**内部测试版**：Terry、拳皇 Wing、MUGEN/Ikemen 素材授权未确认。

## 构建指纹

- Debug：`NewKOF.dll 4ea69209…`、`NewKOF.BattleCore.dll 7fbf966a…`
- Release：`NewKOF.dll b99848a9…`、`NewKOF.BattleCore.dll b77d5c55…`
- 包：`NewKOF.exe 3536f30b…`（109.4 MB）、`NewKOF.pck d1d659b6…`（29.3 MB）、总 219.8 MB；位置 `build/windows-mvp-c`，独立运行目录 `build/mvp-c-package-run`
- UI 证据：`docs/mvp-c/ui-evidence.json c270d09c…`；综合索引 `docs/mvp-c/evidence.json`
- 截图：`docs/mvp-c/screenshots/01-title … 16-package-results`
- 冻结输出：`local-mugen/mvp-c-frozen-542-final4{A,B,C}`（14–26）与 `final2/stage13c`

## C1 换边斜方向

- 根因：起跳水平速度把相对 `Forward/Back` 直接映射为世界 `±X`，未乘 Facing。
- 修复：`FighterStateMachine.Tick` 接收权威 `Facing`，起跳时 `forwardSign = facing == Left ? -1 : +1`。
- 验证：`JumpTests.DiagonalJump_UsesScreenDirection_WhenFacingLeft` 覆盖 P1/P2、朝左、左右方向的实际世界位移；既有 30 项跳跃测试通过。
- 历史回归：542 对冻结回放全部 Matched。

## C2 空中普通攻击

- 新增 `AirAttack` / `Landing` 逻辑状态；攻击窗由 `MoveElapsedFrames − StartupFrames` 决定。
- 两套 Terry 配置均导入 State 600/610/630/640/650：JA/JB/JC/JD/JCD。
- 原版 AIR 动作、Clsn1、Clsn2、Startup/Active 窗口已写入 JSON；每次跳跃一次；落地 5 帧。
- 验证：`AirAttackTests` 覆盖起步、生效一次、落地恢复、二次攻击拒绝；真实配置测试覆盖跳跃 + JA。
- 实际 Vulkan：训练模式截图 `08-air-attack` 显示 P1 空中轻拳、tick 5、S/A/R 4/7/1。

## C3 地面 CD 与空中 CD

- 地面 CD 根因：正式配置已包含 State 250；问题在输入层——旧键位把“轻脚”放在 U，玩家按 KOF 的 C+D 实际得到 B+D；且无 CD 快捷键，双键必须同帧。
- 修复：动作统一 A/B/C/D 命名；新增 `Blowback` 快捷键（默认 P），在输入层生成 `HeavyPunch|HeavyKick`，仍由 Command 识别。
- 地面 CD 实测：训练模式 `06-ground-cd`，P1 状态“地面吹飞攻击”，DUMMY HP 878 并被击倒。
- 空中 CD：State 650，Startup 16/Active 4，Mid/Air guard，吹飞、倒地、追击限制写入；默认/模式2 共用。
- 验证：真实配置测试同帧 C+D 触发 `TerryGroundBlowback250`，单 HeavyKick 不抢占。

## C4 AB 紧急回避

- 数据：State 700/710；Startup 8、移动 17×5、Recovery 8；打击无敌 25 帧；投技路径未修改。
- 命令：Neutral/Forward → 700，Back → 710；`MatchHeldDirection` 使长按前后仍可识别。
- 实测：训练模式 `07-ab-evade`，P1 显示“前方紧急回避”，位置从 -35 → +4 → +27，动作帧 8/17/8。
- 验证：真实配置测试覆盖无方向/前/后、长按 Neutral/Back、实际位移方向。
- 限制：无真实投技攻击者夹具，投技资格由既有 ThrowDefinition 路径保持，未新增第二套判定。

## C5 ABCD / AB / CD 键位

- `FightAction` 新增 Avoid、Blowback；键盘/手柄默认绑定；schema 3 持久化，旧配置缺省项回退默认。
- AB/CD 快捷键只生成组合位，不绕过 Command；按下/松开由键盘/手柄当前状态重算，无单独闩锁。
- 输入测试、训练输入历史、出招表同步显示。
- 既有 P1/P2 默认物理键位未改，历史冻结输入不受影响；AB/CD 为新增动作。

## C6 人物比例、摄像机与地图范围

- 逻辑视野高 290 世界单位；站立角色约 38% 画面高（调整前约 56%）。
- 玩家边界按 camera + localCoord + screenLeft/right 推导，游戏侧生效；历史 stage JSON 未改。
- 推导边界：stage1 ±270、kfm ±295、interactive ±160、training-hd ±270、galaxy ±365、gears ±325。
- 摄像机保持边界 clamp、跳跃垂直跟随；不同分辨率由 `canvas_items` 拉伸。
- 证据：`05-battle-galaxy`、`11-battle-stage1` 与包内 `15/16`；站立角色约 38% 画面高。

## C7 地图选择

- 改为居中轮播：选中卡片始终完整可见，支持首尾循环、动态数量、左右按住连续移动。
- 移除 local-mugen 路径、Camera Bound、Playable、Layers、Scale 等开发信息；仅保留中文名、作者、预览与控制提示。
- 实测：6 张地图，选中第 2/3 张时两侧卡片被裁切但选中项完整；进入地图与选择一致（galaxy）。

## C8 中文化

- 新增 `L10n` + `data/localization/zh_CN.json` / `en.json`；默认简体中文；设置内可切换并持久化。
- 覆盖主菜单、模式、选人、选图、VS、HUD、暂停、结算、设置、键位、手柄、输入测试、训练菜单/数据、出招表。
- Terry 显示“特瑞”，模式“默认模式/模式 2”，招式中文名；ROUND/FIGHT/KO 等术语按 Wing 习惯保留英文。
- 字体：Noto Sans SC 可变字体 + OFL 许可证；中英文截图均无缺字/方框。
- 语言：默认 zh_CN；设置内切换 en 后立即生效并写入设置文件，重启主菜单仍为英文（`14-main-menu-en`），再切回 zh_CN；截图 `13-settings-en`。

## C9 Wing 风格 UI

- 标题/主菜单/选人/选图/VS/新舞台使用 Wing SWF 位图背景；标题、菜单、HUD、结算重排。
- HUD 移除 POWER/MAX RESERVED；血条、头像、计时器、胜场标记保留并压缩高度。
- 旧开发界面仅作为设置/诊断入口保留。

## C10 地图与音频

- 新增 `wing-galaxy`（星河竞技场）与 `wing-gears`（紫电机关城），使用 Wing 位图背景与地面层、缩略图、BGM。
- 主菜单 `menu.mp3`、选人 `select.mp3`、新舞台 `wing-galaxy.mp3`/`wing-gears.mp3` 来自 Wing 真实音频。
- 命中/格挡/KO/语音沿用 MVP-B 真实采样；UI 点击仍为合成占位。
- 所有音频仍由已提交事件或 UI 事件触发，去重键不变。

## C11 练习模式同步

- 练习菜单/训练数据/出招表已中文化；ABCD、AB/CD、空中攻击、紧急回避均出现在输入与出招表。
- 位置重置使用新的舞台 `StageDefinition` 边界。
- 训练数据读取 BattleCore 权威状态与已提交输入，不写入战斗字段。

## 历史回归

- C# 全量：1719/1719 PASS（0 失败 / 0 跳过）。
- Python：141/141 PASS（`NEWKOF_TERRY_AUDIT` 下 0 跳过）。
- 冻结 13C：323 role/entity + 69 cancel frames PASS。
- 冻结 14–26：542 对 / 65,069 逻辑帧 / 538,586 权威行全部 Matched；14 对 8/640/2,560、15 对 28/2,710/10,840、16 对 58/5,676/22,704、17 对 45/4,247/25,482、18 对 53/4,972/39,776、19 对 10/1,207/11,812、20 对 41/4,623/43,202、21 对 47/6,062/56,315、22 对 29/5,249/48,260、23 对 47/7,898/73,151、24 对 63/8,192/79,058、25 对 58/6,116/56,271、26 对 55/7,477/69,155。
- 回放方法：14–26 使用 `--headless --fixed-fps 60 --quit-after` 固定输入；真实窗口截图在个别场景存在 1 个逻辑 tick 的捕获边界竞态（差异前缀逐行一致），已排除，未改黄金/输入/断言。
- Stage33 审计：exit 0；cancel205：2 实例 / 1 wave / 1,198 权威行 PASS。
- UI：MVP-C smoke（中文/Wing/轮播/训练 CD/AB/空中/键位/结算）+ MVP-B 回归 smoke（PvP/PvC/3v3/练习/设置/重绑/输入测试）均 PASS；60 FPS 稳态 60、30 FPS 稳态 30，backlog 均为 0；schema 3 重绑与恢复（P→W）通过。
- 语言：默认 zh_CN；切换 en 后设置文件持久化，重启主菜单为英文（截图 14），再切回 zh_CN。
- 导出包：在复制到独立目录的包内完成 PvC 结算、练习 CD/AB/空中、选图与战斗，均无 ERROR。
- 新增专项：跳跃方向、空中攻击、地面 CD、AB、真实配置加载均已通过。
- 说明：历史 stage JSON、黄金日志、输入日志未修改；仅修复 16 个 Stage14–18 args 缺失的 `--capture-input-only` 隔离标志（不改变 `--renderkey` 输入序列）。

## 限制

- 无真实手柄/Hitbox；只做 GUID 分配、重绑与模拟事件。
- Wing 素材为 SWF 位图提取，未重写 Flash 矢量/AS2。
- 新舞台为静态位图 + 地面层，不是原始多图层 BG。
- 地面 AB 25 帧无敌来自 State 700 `NotHitBy` 区间近似；投技资格沿用既有引擎路径。
- 第三方素材授权未确认，包仅内部测试。

## 推送状态

- 本轮全部必要门禁通过；功能/证据提交为 `6d7f1df`（其后仅追加本说明），本地 main 领先 `origin/main` 8 个提交（含此前 MVP-A/B 未推送提交）。
- 2026-12-07 `git push origin main` 因 `Recv failure: Connection was reset` 中止；未 force push、未改写历史、未改动凭据。候选保持本地，阻塞原因为网络/远端连接，不是门禁失败。
