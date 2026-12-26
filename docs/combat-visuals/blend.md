# 独立命中特效混合

## 入口

表现配置的 `blends` 按 `(visual, clip)` 唯一匹配独立特效。下例的标识仅作格式示例。

```json
{
  "version": 1,
  "rules": [],
  "blends": [
    { "visual": "example", "clip": "impact", "mode": "screen", "premultiplied": false }
  ]
}
```

未配置或显式 `legacy` 时不安装新材质、不增加屏幕复制，仍由旧版的 `additive` 和原材质决定像素。显式模式覆盖旧混合。无效模式拒绝载入。

| 模式 | 不透明底色 b，直通源色 s，已计入纹理和顶点透明度的 a |
| --- | --- |
| `normal` 普通 | `mix(b, s, a)` |
| `add` 加色 | `clamp(b + s*a)` |
| `subtract` 减色 | `clamp(b - s*a)` |
| `multiply` 正片叠底 | `mix(b, b*s, a)` |
| `screen` 滤色 | `mix(b, 1-(1-b)*(1-s), a)` |
| `lighten` 变亮 | `mix(b, max(b,s), a)` |
| `color` 颜色 | 把 s 明度调至 b 的明度，沿色相线裁剪到色域，再按 a 插值。明度权重为 0.30、0.59、0.11。 |

计算在本项目默认 LDR 画布色域进行。每个特效单独持有材质，复用着色器代码。纹理若已经预乘，将 `premultiplied` 设为 true。先按纹理自身 alpha 还原直通色，按 J 的两行 RGB8 表查色，再乘顶点色和执行混合。alpha 为零时丢弃片元。预乘的八位纹理可能已经丢失低位，查表只匹配反算后四舍五入的精确 RGB8，不做邻色替换。

## 背景和顺序

实战在世界画布上绘制，HUD 保持在其上方。显式普通模式使用预乘 source-over。其他每个可见效果的 Sprite2D 各带一个同 Z 的 `BackBufferCopy` 子节点，`ShowBehindParent` 让它先于该精灵复制，随后着色器按 `SCREEN_UV` 读取最新背景。每个精灵只写自己覆盖的非透明片元。逐层复制有额外带宽成本，未启用的旧素材没有这笔开销。禁止把这些精灵包进会共用背缓冲的 CanvasGroup。

透明合成使用预乘目标 `B = d*b` 和目标透明度 d，结果透明度为 `a + d*(1-a)`，结果预乘 RGB 为 `(1-a)*B + a*((1-d)*s + d*blend(b,s))`，限制在零到结果透明度之间。

- 当前实战 2D 与 3D 舞台都是不透明目标，两个渲染器均直接支持全部七种模式。
- 对需要透明背景的预览或导出，可用 `BlendEffect.Install(sprite, mode, premultiplied, previousLayer)`。先把同尺寸的上一层 SubViewport 作为预乘全幅背景绘制，传入该子视口。每组互相重叠的特效按绘制顺序逐层传递。测试 `CheckLayers` 给出动态三层例子，无 CPU 截图回写。安装时精灵应已挂到最终视口。
- Godot 4.7.2 本机实测，Forward+ 的屏幕副本把目标 alpha 置为 1。仅在透明目标且未传前层时，普通、滤色仍能通过硬件 source-over 保留 alpha，另外五种各按模式警告一次并退回普通。Compatibility 在同一条件下可直接读取透明度。透明 CanvasGroup 只含组内绘制结果，不能补回已有组外底图的 alpha。可对照上游 [背缓冲复制](https://github.com/godotengine/godot/blob/master/servers/rendering/renderer_rd/storage_rd/texture_storage.cpp#L4941-L4968)、[复制参数](https://github.com/godotengine/godot/blob/master/servers/rendering/renderer_rd/effects/copy_effects.h#L347) 和 [画布分组逻辑](https://github.com/godotengine/godot/blob/master/servers/rendering/renderer_rd/renderer_canvas_render_rd.cpp#L701-L789)。

## 像素回归

在独立测试工作区从项目根目录运行。使用项目同版 Godot .NET 控制台，`$gd` 设为其路径，`$output` 设为 D 盘证据目录。测试场景和探针只在指定测试构建中使用。

```powershell
dotnet build NewKOF.csproj "-p:CustomAfterMicrosoftCommonTargets=$PWD/tests/CombatBlend/Probe.targets"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
foreach ($method in @("forward_plus", "gl_compatibility")) {
    $driver = if ($method -eq "forward_plus") { "vulkan" } else { "opengl3" }
    $folder = Join-Path $output $method
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    & $gd --path . --rendering-method $method --rendering-driver $driver --log-file "$folder/full.log" res://tests/CombatBlend/BlendProbe.tscn -- "--blend-report=$folder"
    if ($LASTEXITCODE -ne 0) { throw "$method failed" }
}
```

Godot 4.7.2 .NET，RTX 3060 Laptop，Vulkan 1.4.341 Forward+ 和 OpenGL 3.3.0 Compatibility 各 316 点，失败均为 0。CPU 独立公式与 GPU 实际 RGBA 最大通道差均为 1/255。透明空白、HUD、外部像素、旧加色旁路与原材质对照要求逐通道完全一致。测试刻意触发 Forward+ 未传前层的五条警告，CSV 以 `sourceOverFallback` 标记相应模式。透明前层链另有 84 点，覆盖两个连续背景、全透明和部分透明区域、三层七模式轮换及预乘源。

画布第 0 帧底色 `#2d60b5`，源色 `#dc235f99`，顶点透明度 0.65。以下为实际直通源读数，结果均不透明。

| 样本 | Vulkan RGB | Compatibility RGB |
| --- | --- | --- |
| 普通 | 724994 | 714894 |
| 加色 | 836eda | 836eda |
| 减色 | 005290 | 005290 |
| 正片叠底 | 2b4089 | 2a3f89 |
| 滤色 | 7468c0 | 7468c0 |
| 变亮 | 7160b5 | 7160b5 |
| 颜色 | 6e4591 | 6f4591 |
| 滤色覆盖另一底色条 | abb85b | abb85b |
| 滤色再变亮 | 7492cf | 7492cf |
| 滤色、变亮再颜色 | 9b9071 | 9b9071 |
| J 表末列命中后滤色 | 7a8bb8 | 7a8bb8 |
| HUD | ffffff | ffffff |

探针写出 `samples.csv`、动态 2D 画布、真实相机与无光照 3D 网格、透明画布和透明分层 PNG。它是可重复的渲染单元验收，实战地图和旧角色的整帧验收另行记录。
