# 同帧特效与图层

在 `2899adfc` 上复核 [N2](../../combat-visuals/N2.md)、[PalFX 与混合](../../combat-visuals/README.md)、[H3](../../stage3d/H3.md) 与 [影跳控制器](../../../core/BattleCore/Presentation/HyperJumpAfterimage.cs)。[运行汇总](results.json)给出每路输入及公开状态、原始轨迹和按标签升序拼接的 PNG 字节 SHA-256。[像素表](pixels.csv)逐图记录与本机同渲染器、同舞台、同回合和同帧对照的 RGB 差异。每个模式的 8 条实测轨迹在不同舞台与后端间逐字段相同，合并为一份[逐帧时钟](clock.csv)。其中姿势与聚焦列取自 ember，三个模式的镜头位置和缩放每帧均相同。原图、图集和授权素材留在本机。

## 方法

采用 Godot 4.7.2 .NET、RTX 3060 Laptop GPU、Vulkan 1.4.341 Forward+ 与 OpenGL 3.3.0 Compatibility（NVIDIA 610.91）。窗口为 1280×720，使用正常画质和 `--fixed-fps 60`。这些运行只测画面和时序，不能用耗时估算实时吞吐。通过菜单进入 PVP，默认特瑞镜像，用 H3 的测试输入缓冲逐帧发键，核对实际输入。按 N2 的 02 和 08 槽在内存绑定背心两色，不写存档。雨巷水纹沿用 O2 方式，仅将该场景实例的水纹时间对齐逻辑帧。

每张地图、每个渲染器跑三遍。control 不载入战斗表现配置，测试层仅隐藏残影节点，内部采样和衰减照常。ember 载入已有 [暖橙演示](../../../tests/CombatVisuals/ember.json)，reduced 在此基础上加 `--reduce-combat-flashes`。两者均保留默认残影。没有给正式角色增添燃烧状态、后续伤害或全局滤镜。分开比较每种效果独占的帧，避免把所有像素差都算作 PalFX。

- 每路 R1 状态 12–497、R2 状态 12–88，共 563 个不同状态。开场 11 步不在统计内。帧号为提交后的状态号。按输入、状态顺序连续拼接 System.Text.Json 的 UTF-8 序列，摘要 `45276968128152e66f8fcb2f8a25023c754b192d4b61d50100c76cd2abba676a`。与原有历史回放属于不同输入集。
- 既有 `--hp=120` 仅作测试。第一发能量波在 R1 246 使 P2 从 120 到 28，击飞后步行追近，第二发在 456 清零。R2 回到 120，超必杀在 84 清零。第二局观察截至 88，完整退场由第一局核对。两次早期脚本未追近，只有第一次命中，均超时排除。改动仅限后续测试输入。

## 影跳、燃烧和超杀

普通跳 28–63 无残影。小影跳 92–120、大影跳 152–187，每四个逻辑帧各采一次，共 8 和 9 张。固定 60 下单张可见年龄为 0–11，最晚到 131 和 195。三张同屏时从旧到新透明度为 0.25、0.50、0.75，快照保持图集区域、纹理实例和世界变换，使用最近邻，命中和 MAX 闪白均关闭。[动态拖影](../../../scripts/AfterimageVisualLayer.cs)来自这些离散快照，未发现独立的运动模糊通道。

首次命中后 R1 247–276 显示 24 个不同年龄的本体换色和外焰，277 恢复，体力一直为 28。KO 时 R1 458–480 仍显示，481 恢复。外焰权重峰值从 0.95 降至 0.25，光晕由 39 个状态降到零。P2 白闪在 control、ember、reduced 分别有 15、5、0 帧。KO 姿势最多落后 6 帧，479 追平。474 对应姿势 471，两席都在慢放。

R2 超停 28 帧。control 和 ember 的蓝紫闪光于 43–70 使用 18 格图集，前 10 格各保持两拍，后 8 格各一拍，绝对 Z 为 −1。reduced 不生成该闪光。特效位于战斗世界，HUD 单独使用 CanvasLayer 10。R2 状态 12–42 仍可读到上次的 `FocusSeat=1`，但 `FocusTicks=0`。代码只按剩余时间施加局部光，未将席位值用于镜头。[脚本](../../../tools/Task4/fx/verify.py)比较所有帧的镜头坐标、缩放、残影轨迹及换局恢复图。

## 像素与复原

24 路各 19 张 PNG，共 456 张。ember、reduced 分别与同组 control 配对，共 304 次，画面顶部 136 行均无 RGB 差异。下表列出 ember 对 control 的整图变化像素数。左右两值分别为 Vulkan 和 OpenGL。R1 101、161 只有残影开关生效，253 包含本体、焰层、光照及波的合成变化。

| 地图 | 小影跳 R1 101 | 大影跳 R1 161 | 燃烧 R1 253 |
|---|---:|---:|---:|
| 2D 双龙之塔 | 40,111 / 40,246 | 42,408 / 42,683 | 183,882 / 202,020 |
| 雨夜暗巷 | 40,705 / 40,583 | 43,496 / 43,462 | 223,932 / 226,116 |
| 翠径石坪 | 40,709 / 40,703 | 43,496 / 43,496 | 226,951 / 230,231 |
| Third Heights | 40,709 / 40,709 | 43,496 / 43,496 | 229,097 / 230,662 |

- R1 253 取 control 中全部 1,098 个 `#802D96` 像素，同位置暖橙为 `#FF8251` / `#FF8250`，减闪为 `#AC4B7E` / `#AD4B7E`，291 均恢复原色。像素表中 `orchidSingleRGB` 仅在参考色可见且对应像素全为单一颜色时填写。R1 474 处于慢放，P1 的 `#35EBC9` 有 706 个像素不再重合。其余 288 次配对的 549,488 个青色采样点零差异。该色样不覆盖全部半透明边缘。
- R2 55 的减闪组与 control 相差 142,250 个像素，P1、P2 上述两色及 HUD 顶部均未变化。R1 37、213、291、481 与 R2 18 共 80 次普通跳、落地、效果结束及换局的整图比较，77 次完全一致。其余三次均在 OpenGL 雨巷，213 的 ember 有 2 像素、291 的 ember 与 reduced 分别有 5 和 7 像素相差 1/255。32 次两种影跳比较中，只有 OpenGL 雨巷 161 的两次在残影图集矩形并集之外各有 4 像素差异，最大 1/255。
- [相同配置复测](repeat.csv)只重跑 OpenGL 雨巷 control，输入与完整 trace 摘要相同。19 帧中 14 帧逐像素一致，R1 161、271、291 与 R2 18、47 共 54 个像素不同，R2 18 最大差 2/255，其余不超过 1/255，顶部 136 行均无差异。关掉演示和隐藏残影仍有微小差别，尚不能定位具体渲染环节，也不能把这些样本计作逐字节一致。
- 一次 OpenGL Third Heights ember 的逻辑轨迹完整但只留下 8 张截图，未纳入统计。补采 19 张后，前后两份 trace 的 SHA-256 同为 `3f9ac9496de69b32911bb23d9d12236bc4f777f79275e8d876a5da61f4b83779`。采集和分析脚本均检查张数。

## 复验

在已准备本地授权资源的隔离项目根目录执行。沿用任务 4 的可选测试构建，需同时纳入 Stage3D 测试和 Task4FxProbe，备齐两张自制地图、双龙之塔、本机已授权的 Third Heights、默认特瑞图集和原有蓝紫超杀图集。传入 Godot .NET 控制台路径 `$gd` 和仓库外新目录 `$out`。分析使用 Python 3.11 与 Pillow。本机[普通超必杀蓝紫图集](../../CHARACTER_AUTHORING.md) SHA-256 为 `dbb8fceaee30b8386a3abc189cff6a9f7103570e0ecbb6706a637d5b90895a61`。

```powershell
dotnet build NewKOF.csproj -p:NewKofStage3DAcceptance=true "-p:CustomAfterMicrosoftCommonTargets=$PWD/tools/Task4/Probe.targets"
& ./tools/Task4/fx/capture.ps1 -Godot $gd -Output $out
python -B tools/Task4/fx/verify.py $out "$out/summary"
& ./tools/Task4/fx/capture.ps1 -Godot $gd -Output "$out/repeat" -Stage stage3d-alley -Method gl_compatibility -Mode control
python -B tools/Task4/fx/repeat.py $out "$out/repeat" "$out/summary/repeat.csv"
```
