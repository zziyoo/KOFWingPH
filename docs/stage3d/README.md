# NewKOF 3D 舞台

H3 在 `4b0834075403ebfa498e1176aab30c6c6cb831b5` 上增加外部 3D 舞台的离线转换与动画支持。两张 H2 地图保持原样。第三张测试图通过本地导入生成。参见 [Third Heights 实战验收](H3.md) 和 [DEF、GLB 与 SFF 导入规范](../../tools/Stage3D/ikemen/README.md)。

基于 `28363a10e8f2c4ada817bf06c8a4b8b26b5dbd2e`，候选分支 `codex/stage3d-pipeline`。进入双人对战或训练，选人后在地图轮播中选择「雨夜暗巷」或「翠径石坪」。原有双龙之塔与互动训练仍为各自模式的默认地图。主菜单的游戏设置增加了「3D 地图画质」。

H2 从 `ff8925aab37760b69b22474368702d0094764f22` 继续，沿用原有两张地图的 ID、比例、出生点、墙、主镜头和战斗线。

[精修前后实战图、长局性能和独立包](H2.md) · [本地交互看图页](review.html) · [首版管线验收](VALIDATION.md) · [复跑步骤](../../tests/Stage3D/README.md) · [暗巷制作](../../tools/Stage3D/alley/README.md) · [石坪制作](../../tools/Stage3D/forest/README.md)

## 项目准备

使用 Windows、Godot 4.7.2 stable Mono、Forward+ Vulkan、支持 net8.0 的 .NET SDK。以下 PowerShell 片段在 D 盘项目根目录运行，假定已配置本地 Godot .NET SDK 包源和独立测试环境。把 `$godot` 设为 Mono 控制台版的绝对路径。原项目的角色数据依赖见 [角色说明](../../data/characters/README.md)。本机仅在忽略目录放入用户提供的两套特瑞图集、manifest、音效及历史测试夹具。新地图的渲染资源都在分支中。

~~~powershell
$work = 'D:/KOF3D'
$env:TEMP = $env:TMP = "$work/tmp"
$env:APPDATA = "$work/profile/Roaming"
$env:LOCALAPPDATA = "$work/profile/Local"
$env:DOTNET_CLI_HOME = "$work/cli"
$env:NUGET_PACKAGES = "$work/nuget"
$env:NUGET_HTTP_CACHE_PATH = "$work/nugethttp"
New-Item -ItemType Directory -Force $env:TEMP,$env:APPDATA,$env:LOCALAPPDATA,"$work/checks" | Out-Null
$godot = "$work/godot/Godot_v4.7.2-stable_mono_win64_console.exe"
dotnet build NewKOF.csproj
if ($LASTEXITCODE) { throw 'Build failed' }
& $godot --headless --path . --import --log-file "$work/checks/import.log"
& $godot --path . --rendering-method forward_plus --rendering-driver vulkan --log-file "$work/checks/game.log"
~~~

本机还在 D 盘 Godot 目录放置了 `_sc_`，编辑器使用自包含模式。首次导入会生成 Basis Universal 纹理和 LOD，可能需要几分钟。只提交源文件与新资源的 `.import` 参数，保留 `.godot/` 在本地。沿用现有导出规则 `all_resources` 和 JSON 包含规则。未执行发布或替换 Windows 正式包。

## 从声明到对局

1. [StageCatalog](../../scripts/Game/StageCatalog.cs) 按文件名读取 `data/stages/*.json`。原 schema 1 的选图、出生点、边界计算和 2D 图层字段保持原意。新增可选对象 `stage3d`，以及让竞技图同时出现在训练列表的 `training: true`。
2. [GameRoot](../../scripts/Game/GameRoot.cs) 的选图页读取缩略图，确认后在 VS 画面预取主场景。在建立对局时消费该请求，避免把所有 3D 场景常驻菜单缓存。双人、人机、团队和训练共用原有入口。
3. [BattleScene](../../scripts/BattleScene.cs) 仍由 `SetupManagedPresentation` 初始化舞台。`UpdateManagedCamera` 每帧只取一次 [PlayerCameraMotion.ResolveFrame](../../scripts/PlayerCameraMotion.cs) 的结果。核心库的 [PlayerCameraProjection](../../core/BattleCore/Presentation/PlayerCameraProjection.cs) 是另一套取景辅助函数，当前玩家入口使用固定焦距的横移镜头。高刷新率下角色、地面接触阴影和镜头使用同一横向插值样本。
4. [StageVisualLayer](../../scripts/Game/StageVisualLayer.cs) 为旧图建立原来的 Node2D/Sprite2D 图层。带新声明的图由 [Stage3DView](../../scripts/Game/Stage3DView.cs) 把静态 Node3D、Camera3D 和光照放进独立 World3D 的 SubViewport。深度测试只在此生效。视口纹理作为 Z=-100 的 Sprite2D 居中铺满镜头，接触阴影在 -90。3D 近景也在整个 2D 战斗画布下方。角色保留原图集、最近邻采样、调色和动作，技能、判定框和 HUD 沿用原先的绘制顺序。
5. [StageDefinition](../../core/BattleCore/Simulation/StageDefinition.cs) 继续决定物理墙、双方可分离距离与 Y=0 平地。新图与双龙之塔使用相同的地图参数，边界 ±235、初始位置 ±70、最大分离约 366.26。地图不参与物理、输入、命中或回滚。未修改核心、60 Hz 调度器、角色数据或原有地图 JSON。

## 投影

画面逻辑尺寸来自视口，记镜头中心为 `(cx, cy)`，二维变焦为 `q`，可见世界高度为 `H = viewportHeight / q`。渲染坐标中的地面是 155，横向原点是 160。设每米世界单位为 `U`，距离为 `D`，俯角为 `p`。相机绕战斗线旋转，向右、向上、向后分别为 `X=(1,0,0)`、`Y=(0,cos p,-sin p)`、`Z=(0,sin p,cos p)`。

~~~text
camera = X * (cx - 160)/U + Y * (155 - cy)/U + Z * D
orthographic size = H / U
perspective vertical FOV = 2 * atan(H / (2 * U * D))
~~~

相机垂直视野固定为上述结果。战斗线上任意点 `(x,0,0)` 的相机深度恒为 D，投影相对中心的偏移等于 `q * (160 + x*U - cx, 155 - cy)`。正式机位约宽 442.26、高 248.77 个世界单位，脚底在 90% 高度。逻辑板边保留原有 38 单位角色站姿余量。两张图均在板边之外延展地坪，连同缩放压力测试覆盖到画面外。

正交模式保持各深度平行移动，适合格线场地。两张新图用受控透视，纵深较大的建筑和林木平移更慢。正式镜头不随跳高或双方距离变焦。窗口仍采用项目原有 canvas_items 拉伸与等比留边，背景分辨率取与逻辑画布同比例的整数尺寸，缩放只调整投影。低画质把背景目标改为每边约 62.5%，LOD 阈值从 1 提到 3，1280×720 下为 800×450。命令行 `-- --stage3d-low` 可临时启用。

H2 正常画质在独立 3D 视口上开启 4× MSAA。对原用线性 mipmap 的带纹理网格启用 8× 各向异性过滤，以保留斜视地面的石缝和侧墙纹理。叶片透明裁切使用 Alpha to Coverage。需要改动时仅复制对应实例的表面材质，不改共享资源或原有最近邻材质。低画质关闭 3D MSAA，保留导入材质的原始过滤方式，视口把各向异性限制在 2×。两档都沿用同一角色画布和 HUD。

## 新增一张地图

复制 [暗巷声明](../../data/stages/stage3d-alley.json) 或 [石坪声明](../../data/stages/stage3d-forest.json)，更换文件名、唯一的 `stageId`、名称、作者、来源和缩略图。可在 `data/localization/{zh_CN,en}.json` 增加 `stage.<id>`。保留原 schema 1 所需字段，包括 `camera`、`localCoord`、`player`、`worldScale`、`zOffset`、`playBounds` 和 `layers`。不要通过修改 `worldScale` 调美术比例，这个字段参与旧有逻辑边界计算。纯 3D 图使用空的 `layers` 数组，也可以提供备用 2D 图层。

| stage3d 字段 | 默认值与约束 |
| --- | --- |
| scene | 必填，本地 res:// 的 .glb、.gltf 或 .tscn。静态 Node3D 根节点 |
| background / foreground | 可选独立场景，复用主场景坐标和深度缓冲。暗巷用 foreground 加入湿路材质层，仍位于整个战斗画布之后 |
| unitsPerMeter | 默认 50，范围 1 到 1000 |
| projection | perspective 或 orthographic，默认前者 |
| distance / pitchDegrees / far | 默认 10 米、0°、150 米。距离 0.5 到 100，正值俯角向下，范围 -30 到 60。远平面从距离加 1 到 2000，近平面 0.05 米 |
| sky / ambient / ambientEnergy | #4f6783、#ffffff、1，颜色为 #RRGGBB，强度 0 到 8 |
| sun / sunEnergy / sunPitch / sunYaw | #fff3dc、0、-45°、25°。强度 0 到 8，俯仰 -90 到 0，偏航 ±360。无实时阴影 |
| vertexColors | 默认 false。带 COLOR_0 烘焙数据的两张图开启，仅修正缺少顶点色开关的材质实例 |
| contactOpacity | 默认 0.58，0 到 1。随角色离地高度衰减，0 关闭 |

遵循 [Godot 3D 导入说明](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html)。在 D 盘 Blender 或转换脚本中整理模型，按米建模，导出 glTF 2.0，选择 +Y Up。导出后核对 +X 向右、+Z 朝镜头、战斗线 Y=Z=0。把车辆、灌木等移到战斗线后面，合并同材质网格，避免用大量透明面。验证板边时也要看拉远的两侧。场景禁用动画导入、相机、物理和自带灯，本管线仅接受 Node3D、Marker3D、MeshInstance3D、MultiMeshInstance3D。需要动画或交互布景时应先扩展并验证该约束。

将 GLB 放进 `data/stage3d/<id>/`。若用文本 glTF，一并放入相对路径对应的 .bin 和纹理。推荐 GLB 的 `gltf/embedded_image_handling=2`，启用自动生成 LOD，关闭额外阴影网格。导入后用已导入的 PackedScene 运行，运行时无需下载、解析原始模型包或启动 Blender。角色图集与 UI 不经过该导入流程。可先用现有缩略图路径调试，然后用 [实机探针](../../tests/Stage3D/README.md) 的 center-background.png 制作预览。

~~~powershell
& $godot --headless --path . --script res://tools/Stage3D/thumbnail.gd -- D:/KOF3D/checks/native-alley/center-background.png res://data/stages/thumbs/stage3d-alley.png
& $godot --headless --path . --import
~~~

缺失缩略图会报警并显示项目图标。无效的 3D 参数、未导入的主场景、空网格或不允许的节点会打印带地图和原因的 `[Stage3D]` 诊断，使用原 JSON 的备用图层。若无可用图层，绘制无需资源的练习地面。缺失附加布景只跳过该项。基础 schema 的必填字段仍由旧加载器严格校验。节点检查用于拦截误导入，场景及其脚本来源仍须可信。

## 资产登记

两张图都按 [Poly Haven 许可](https://polyhaven.com/license) 只取可再分发的 CC0 模型和纹理，使用离线脚本拼装、简化、烘焙，未引入整包、原始下载、网页预览、商业游戏拆包或新音乐。模型与材质逐项作者、URL、输入文件及转换后批次 SHA-256 见 [暗巷清单](../../tools/Stage3D/alley/manifest.json) 和 [石坪清单](../../tools/Stage3D/forest/assets.json)。缩略图来自各自的实机背景读回。

街巷主照明、林间斑驳光影及大范围反光写入纹理和顶点色。[湿路附加场景](../../data/stage3d/alley/wet.tscn) 在地面上方 2 毫米处放置一块 20×10 米的可视平面，仅做深度测试和加色，不写深度。[着色器](../../data/stage3d/alley/wet.gdshader) 根据世界位置和观察方向叠加灯具高光，采样线性遮罩还原坡度及积水。背景宽度达到 960 像素时，水面局部还有随渲染时间变化的细小雨纹。独立启动拍同一逻辑帧时，少数路面像素可能不同。关闭或缺失这个附加场景时，GLB 本身仍保留湿路及基础光照。

| 产物 | 字节或规格 | SHA-256 |
| --- | --- | --- |
| [雨夜暗巷 GLB](../../data/stage3d/alley/scene.glb) | 12,055,888 | `c8c9713f0788e5207661e40997564b03186b7afd65d0b24ae68181a56342e7e0` |
| [雨地遮罩](../../data/stage3d/alley/road_mask.png) | 1024×512 | `1a5713d912252151859bb7c1cc566839a1655ccd5dc4fab2b4d13681cd7806e9` |
| [翠径石坪 GLB](../../data/stage3d/forest/scene.glb) | 14,041,688 | `619b8a73363309561d12e2c5f67513be2d730e51fe3f4324d5531934e800d7b0` |
| [暗巷预览](../../data/stages/thumbs/stage3d-alley.png) | 560×315 | `e72fb6f02f4edb514e5fdce0c769d55be5a41c523eb362ef3f03bd30444a5be3` |
| [石坪预览](../../data/stages/thumbs/stage3d-forest.png) | 560×315 | `354b2d419bc94937dd7f374f963130892c13d92a98d26795813f49cd4e3b6549` |
