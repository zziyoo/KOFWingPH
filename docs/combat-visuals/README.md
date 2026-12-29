# 战斗表现 N

> 本文记录 N 基线 ab36d7a。N2 已集成 I2 和 H2，调整了预览色阶、轮廓与暂停处理。当前参数和实机结果见 [N2 集成验收](N2.md)。

候选分支 `codex/combat-visual-effects`，基线 `28363a1`。所有新增效果默认关闭。无配置时仍用原碰撞闪白、原镜头和原素材混合。没有接回默认全局震屏，没有新增伤害、灼烧状态、输入路径或核心时钟。正式角色不绑定试验参数。

[参考与原创试色](references.md) · [原生时钟、参数与导入](native.md) · [I/J 接口](integration.md) · [七种混合及透明目标](blend.md) · [回放哈希](replay.md)

## 启用与边界

Godot 4.7.2 .NET，按[项目说明](../../data/characters/README.md)准备本地授权角色，先编译与导入。命令中 `$gd` 为控制台版 Godot 路径。配置文件只在显式传入时读取，可用本地绝对路径或 `res://`。无效版本、未知字段、重复键对应的规则或无效参数会拒绝整批并报告。运行时不读原始 CNS 或压缩包。

~~~powershell
dotnet build NewKOF.csproj
& $gd --headless --path . --import
& $gd --path . -- --combat-visuals=res://tests/CombatVisuals/ember.json
~~~

- [暖橙](../../tests/CombatVisuals/ember.json)与[紫焰](../../tests/CombatVisuals/violet.json)是给默认特瑞镜像试打的原创演示。下前轻拳的波和下后拳命中时分别检查飞行道具与近身路径。[本体对照](../../tests/CombatVisuals/body.json)去掉外焰、独立特效混合和聚焦。正式使用应按来源生成明确映射。
- 可选的 `direction` 有五个开关。`focus` 给命中点周围加渐隐暗环，`dim` 压低局部舞台亮度，`halo` 加局部光晕。三者都在本体下方，随可见轮廓中心移动，最长 15 个表现步，不改镜头。规则的 `flame` 可为 `ember` 或 `violet`，独立像素焰在本体上方，最多 18 步。它们只读传入的时钟，不使用 shader TIME。
- `koSlow` 仅在已提交的 `RoundOutro.IsActive` 窗口把两席角色姿态和本体效果短暂降至半速，随后 1.5 倍追上，最多滞后 6 个快照。提前结算立即放空。无终局窗口则不延时。独立飞行道具、命中火花、声音、舞台和 HUD 保持原时钟。未修改 `Engine.TimeScale`、60 Hz 推进、倒计时或战斗状态。
- `reduceFlashes` 或启动参数 `--reduce-combat-flashes` 可单独开启。关闭受击纯白、MAX 闪烁、强超杀闪光、光晕、反相和正弦波，保留低强度颜色和较淡的焰层。不会改写导入值。此选项不替代对已有动画、舞台和第三方素材本身的闪光检查。
- `CombatVisualClock.Confirm` 接收有序完整的已确认帧，不接预测帧。在一次比赛内按回合与逻辑帧拒绝重复和过期帧，事件沿核心固定顺序消费。`BattleScene.PreviewPalette(seat, sample)` 可定位一席的采样，传入 null 即撤回，预览不会触发音效、KO 或计时。没有新确认帧时不推进。I/J、3D 地图和网络分支均未并入 N，网络使用方需在确认边界供帧。本轮验证了重复投递和回放，不包含在线联机实测。

## 本机验收

Godot 4.7.2 stable mono，RTX 3060 Laptop。Vulkan 1.4.341 Forward+ 与 OpenGL 3.3.0 Compatibility。实战取 1280×720、60 FPS 固定渲染。逻辑 tick 为帧开始号，截图的 state 是其提交后的帧号。表中变色年龄从 0 起算。

| 对照 | 结果 |
|---|---|
| 默认素材 | 两个渲染器分别将 state 40–81 的 42 张实战 PNG 对照干净基线，84/84 文件逐字节相同。每路 199 条 VisualAudit 也相同 |
| 暖橙波命中 | tick 43 命中，目标体力从 1000 到 908，此后不因灼烧减少。44–56 受击停顿从 13 到 1，样本 0–12。58、61、64、67、70、73 系统暂停持样。tick 72/73 都为 23，74 复原，state 75 起整帧与普通对照一致 |
| 紫焰波命中 | 同帧首次采样，tick 63/64 为 17，65 复原。state 66 起整帧与普通对照一致 |
| 轮廓与 HUD | 四路实战比较 42 帧，三路效果共 126 次检查顶部 136 行无变化，纯本体左半屏不变。首版暗场曾透过半透明 HUD，已收窄渐隐边界后复测 |
| 防御与两席 | 第 43 帧 ProjectileBlocked 保留既有削血和防御火花，无灼烧。反向波只作用于 1P。近身 TerryBurnKnuckle1110 在 41 命中，42 首次换色 |
| 重复命中 | 实战两次波在 43、138 命中，44、139 从 0 计。探针额外覆盖旧采样 3 尚未过期就再次命中，下步从 0 计 |
| 独立控制器 | 原创批量导入夹具中 1P 开招 19–22 显示 0–3，23 关闭。另一路超杀测试，2P 于 19 开招，28–55 的 28 次 SuperPause 全保持样本 8，56 恢复为 9 |
| KO 与下一局 | KO 夹具只通过既有测试开关设置 1 HP。state 44/45 都显示姿态 44，55 显示 49，67 追上 67。71 结算，回合 2 首个提交 tick 11 双席无效果，新命中可重新触发 |
| 3D 与配色 | 在独立副本分别联调 `ff8925a` 的雨夜暗巷 glb 与 `cc5f578` 的 I/J 配色。两端均确认真实 Stage3D 加载，未走平面回退。自定义色实测见下表 |
| 混合与回放 | 两种渲染器各 316 个合成取样，最大通道误差 1/255。三路 Core 记录每路 1466 帧、40 事件，SHA-256 一致，见专项报告 |

角色探针使用透明子视口，双席镜像、2.5 倍缩放，取受击图像第 1 拍的像素 (685,74)。两个渲染器结果一致。单席 17,282 个可见像素，其中 J 改色 14,735 个。总计 285,444 个透明像素及另一席所有字节保持不变。恢复时整幅 RGBA 与起始帧完全相同。另测 50% alpha 灰阶反相，实际预乘 RGBA 为 `50505080`，全透明白源为 `00000000`，完全不透明为 `9F9F9FFF`。减闪后峰谷整帧一致。

| 输入 | 原图 | 配色后 | 0 | 3 | 9 | 23 | 恢复 |
|---|---|---|---|---|---|---|---|
| 默认 | F8B840 | F8B840 | FF7B2B | FF842C | ED732A | FB772A | F8B840 |
| J 自定义 | F8B840 | E91381 | DD5125 | F95A26 | C04923 | CF4D24 | E91381 |

## 复跑

在项目根目录以 PowerShell 串行运行。`$out` 是仓库外的新目录，`$gd` 是本机 Godot .NET 路径。先按前文构建并导入。实战采集依赖当前默认按键，避免同时运行其它游戏窗口导致系统失焦释放按键。仅比较 VisualAudit 相同的录制。生成 GIF 保持每个采样 120 ms 方便检查，所有原色验证使用 GPU 读回和无损 PNG。

~~~powershell
$out = 'D:/KOF-N/repro'
$probe = "$PWD/tests/CombatVisuals"
foreach ($name in 'ordinary','body-final','ember-final','violet-final') {
    $options = @{}
    if ($name -ne 'ordinary') { $options.Config = "$probe/$($name.Replace('-final','')).json" }
    & "$probe/Capture.ps1" -Godot $gd -Output "$out/$name" @options
}
python -B "$probe/compare.py" $out "$out/review"
foreach ($case in 'guard','reverse','repeat','burn','super','next') {
    $profile = if ($case -eq 'super') { 'super' } else { 'ember' }
    & "$probe/Capture.ps1" -Godot $gd -Output "$out/$case" -Scenario $case -Config "$probe/$profile.json"
}
dotnet build NewKOF.csproj "-p:CustomAfterMicrosoftCommonTargets=$probe/Probe.targets"
foreach ($mode in 'forward_plus','gl_compatibility') {
    $env:COMBAT_OUTPUT = "$out/$mode"
    New-Item -Type Directory -Force $env:COMBAT_OUTPUT | Out-Null
    & $gd --path . --rendering-method $mode --audio-driver Dummy res://tests/CombatVisuals/Probe.tscn
    if ($LASTEXITCODE) { throw "$mode failed" }
}
dotnet build NewKOF.csproj
~~~

`Capture.ps1` 还支持 `-Project` 指向基线或联调副本，`-Renderer gl_compatibility` 切换渲染器，`-Stage stage3d-alley` 指定已经导入该地图的 3D 副本，`-ReduceFlashes` 验证减闪。在 I/J 联调副本重建上述探针时会检测 J 接口并启用双自定义色。合成透明导出时，Forward+ 需显式传前一层子视口；缺失时五种模式会警告并降级为普通，详见[混合报告](blend.md)。私有原包、图集、实战图片、视频和回放记录全部留在仓库外。
