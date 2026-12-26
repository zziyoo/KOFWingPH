# IKEMEN GO 3D 舞台的离线导入

先确认原作者、原始出处和每项资源的许可。保留原包及其 SHA-256、解压文件哈希和许可原文。若来自已安装的发行目录，只登记实际核过的文件和版本。禁止把目录哈希当作 ZIP 哈希。运行时不读 DEF、SFF、外部网址或本地原包。

## 公开样本

SuperFromND 在[原作发布帖](https://mugenguild.com/forum/topics/supers-3d-stage-releases-198804.0.html)和 [DEF 首行](https://github.com/ikemen-engine/Ikemen-GO-Screenpack/blob/31e287a00ea563278543ae1b85a36b511500486a/stages/stage3d.def)为 Third Heights 及其资产指定 MIT。保存 [MIT 声明](../../../THIRD_PARTY_NOTICES.txt)和[来源清单](third-heights.json)。该许可只适用于此原创样本，不扩展到作者的其他移植作品、角色、游戏或音乐。

可从已取得的 IKEMEN GO 1.0 Windows 发行目录取 `stages/stage3d.def`、`stage3d.glb`、`stage3d.sff`。也可从 [Screenpack 固定版本](https://github.com/ikemen-engine/Ikemen-GO-Screenpack/tree/31e287a00ea563278543ae1b85a36b511500486a/stages) 取同名三文件。下列可选命令仅取这一份 MIT 样本，已有文件时跳过。首次校验之后断网即可工作。

~~~powershell
$work = 'D:\KOF-H3'
$inputDir = "$work\sources\third-public"
New-Item -ItemType Directory $inputDir -ErrorAction Stop | Out-Null
$upstream = 'https://raw.githubusercontent.com/ikemen-engine/Ikemen-GO-Screenpack/31e287a00ea563278543ae1b85a36b511500486a/stages'
foreach ($ext in 'def','glb','sff') {
    Invoke-WebRequest "$upstream/stage3d.$ext" -OutFile "$inputDir\stage3d.$ext"
}
~~~

## 工作区与两次转换

用 PowerShell 7.4+、Python 3.11+ 与 Pillow。实战对照另需 NumPy、.NET 8、带 `_sc_` 的 Godot 4.7.2 Mono 和已有的本机测试角色依赖，详见[项目准备](../../../docs/stage3d/README.md)。在 D 盘预置工具和缓存。本机已有 `D:\KOF-H3\env.ps1`，可先点调用。新环境请在执行任何下载、构建或导入之前设置以下路径，并把 D 盘 Python、.NET 和 Godot 放在 PATH 前端。

~~~powershell
$work = 'D:\KOF-H3'
$env:TEMP = $env:TMP = $env:TMPDIR = "$work\tmp"
$env:DOTNET_CLI_HOME = "$work\cli"
$env:DOTNET_ROOT = $env:DOTNET_ROOT_X64 = "$work\dotnet"
$env:DOTNET_MULTILEVEL_LOOKUP = '0'
$env:PATH = "$work\dotnet;$work\pyenv;$work\pyenv\Scripts;" + $env:PATH
$env:NUGET_PACKAGES = "$work\nuget"
$env:NUGET_HTTP_CACHE_PATH = "$work\nugethttp"
$env:NUGET_PLUGINS_CACHE_PATH = "$work\nugetplugins"
$env:NUGET_SCRATCH = $env:TEMP
$env:PYTHONPYCACHEPREFIX = "$work\pycache"
$env:PYTHONUSERBASE = "$work\pyuser"
$env:PIP_CACHE_DIR = "$work\pip"
$env:APPDATA = "$work\profile\Roaming"
$env:LOCALAPPDATA = "$work\profile\Local"
$env:GODOT_USER_HOME = "$work\user"
$env:__GL_SHADER_DISK_CACHE_PATH = "$work\shadercache"
$godot = "$work\godot\Godot_v4.7.2-stable_mono_win64_console.exe"
New-Item -ItemType Directory -Force $env:TEMP,$env:APPDATA,$env:LOCALAPPDATA,"$work\qa" | Out-Null
~~~

从含测试依赖的工作树建立两个全新、不含 `.git` 的项目副本。`preview` 用于取缩略图，`playtest` 用于最后验收。转换工具拒绝覆盖已有条目，不会清理旧目录。图像无需重采样两次，已有符合要求的 560×315 游戏内背景读回时可直接运行第二次转换。

~~~powershell
Set-Location "$work\repo"
$tool = "$work\repo\tools\Stage3D\ikemen"
$inputDir = "$work\sources\third-public"
$audit = "$work\qa\repeat"
New-Item -ItemType Directory $audit -ErrorAction Stop | Out-Null
foreach ($name in 'preview','playtest') {
    if (Test-Path "$work\$name") { throw "Expected a fresh project path for $name" }
    robocopy . "$work\$name" /E /R:1 /W:1 /XD .git .godot bin obj __pycache__ /XF .git
    if ($LASTEXITCODE -gt 7) { throw "Project copy failed" }
}
python -m unittest discover -s $tool -p 'test_*.py' -v
if ($LASTEXITCODE) { throw 'Converter tests failed' }
$convert = @("$tool\convert.py",$inputDir,'--slug','third-heights','--reviewed',"$tool\third-heights.json")
python @convert --project "$work\preview" --report "$audit\preview.json"
if ($LASTEXITCODE) { throw 'Check the DEF, license and input hashes' }
Set-Location "$work\preview"
dotnet build NewKOF.csproj -p:NewKofStage3DAcceptance=true
if ($LASTEXITCODE) { throw 'Build failed' }
& $godot --path . --import --audio-driver Dummy --rendering-driver vulkan --rendering-method forward_plus
if ($LASTEXITCODE) { throw 'Import failed' }
$gpu = @('--path','.','--audio-driver','Dummy','--rendering-driver','vulkan','--rendering-method','forward_plus','--disable-vsync')
$probe = @('res://tests/Stage3D/Stage3DProbe.tscn','--','--ui-auto-start=pvp','--ui-auto-stage=stage3d-third-heights','--ui-rounds=2','--ui-round-time=99','--power=1000','--ui-initial-window=1280x720','--stage3d-smoke','--expect-3d')
& $godot @gpu --fixed-fps 60 @probe "--ui-shot-dir=$audit\preview"
if ($LASTEXITCODE) { throw 'Capture failed' }
& $godot --headless --path . --script res://tools/Stage3D/thumbnail.gd -- "$audit\preview\center-background.png" "$audit\thumbnail.png"
if ($LASTEXITCODE) { throw 'Thumbnail failed' }
python @convert --project "$work\playtest" --report "$audit\final.json" --thumbnail "$audit\thumbnail.png"
if ($LASTEXITCODE) { throw 'Final conversion failed' }
Set-Location "$work\playtest"
dotnet build NewKOF.csproj -p:NewKofStage3DAcceptance=true
if ($LASTEXITCODE) { throw 'Build failed' }
& $godot --path . --import --audio-driver Dummy --rendering-driver vulkan --rendering-method forward_plus
if ($LASTEXITCODE) { throw 'Import failed' }
~~~

到 [H3 验收步骤](../../../tests/Stage3D/README.md#h3) 继续。选图页显示 Third Heights。实战只使用 `scene.glb` 与必要图层，缩略图从不进入背景渲染。对于带外置 SFF 天空的舞台，子视口读回只包含 GLB，须另核缩略图的背景合成。

## 新样本的输入与复核

- 入口为 `convert.py <DEF 或已解压目录> --project <隔离项目> --slug <小写短名> --report <项目外全新 JSON>`。显式文件优先。目录只选带 `[BGDef] model` 的 DEF，先看文件名或相对子目录中的 16-9、16_9、16x9、wide，再看 `localcoord` 的宽高比。同分时报错。UTF-8 或 CP932，引用必须在 DEF 同目录或其子目录内。不会访问网络、自动找游戏目录或加载音乐。
- 未指定 `--reviewed` 时，输出一律带 `localPreviewOnly=true`，独立测试导出器拒绝打包。本地预览项目应与任何发布工程分开存放。该标识仅供这里的工具检查，Godot 的通用导出器不理解此字段。未获授权时不要在该目录做全项目导出，也不要提交原文件、转换物、原始日志、截图和校验报告。
- `--reviewed` 是人工审过的 MIT 记录，要求来源、作者、许可依据、首行声明和三项 SHA-256 对齐。DEF 校验仅统一 CRLF 为 LF，同时报告原始哈希。GLB 与 SFF 按原字节核对。哈希只能确认内容一致。新增作者或许可时先查原作与上游权利、补全署名和原文，再扩展可审核清单。不要将网上可下载当作再分发许可。
- 结果位于 `data/stages/stage3d-<slug>.json` 和 `data/stage3d/<slug>/`。记录输入、输出、投影参数、材质、曲线、SFF 图层与不支持项。报告不包含源文件路径和 DEF 署名文本，但哈希、扩展和诊断仍可能识别来源。只对公开样本发布复核过的脱敏证据。
- 先读 `diagnostics` 和 `unsupported`，然后在选图、双墙、最大间距、跳跃、超停、换回合和两档画质中逐项检查。真实遮挡、透明面、网格穿插与地面是否确实过模型原点都需要现场查看。自动投影检查只证明数学上的战斗线正确。

## 投影与数据约定

依据 [IKEMEN GO 1.0 摄像机和模型变换](https://github.com/ikemen-engine/Ikemen-GO/blob/v1.0.0/src/model.go#L2334-L2376)及[战斗面计算](https://github.com/ikemen-engine/Ikemen-GO/blob/v1.0.0/src/stage.go#L1343-L1368)，取 `W,H=localcoord`，`O=offset`，`S=scale`，垂直视场角为 `fov`。要求模型正对相机、局部原点在战斗线上，Y 向上，Z 朝镜头。

~~~text
D = -Oz > 0
m = 2 D tan(fov / 2) / H
sourceGround = trunc(H (1 - yshift) / 2 - Oy / m)
r = 442.26 / W
k = r / (50 m)
distance = k D
modelScale = k S
modelOffset = (k Ox, 0, 0)
~~~

`442.26 = max(430, (470 + 2 × 38) × 0.81)` 是 H2 双人镜头的常规可视宽度。`m` 为源战斗面每像素模型空间长度，`r` 为对应 NewKOF 世界单位。Y 偏移已用于确定脚线，Z 已用于距离。避免二次叠加，沿用 H2 的 50 单位/米与 720 逻辑画布的 648 行。保留源横向构图，其他宽高比按 H2 的横向宽度取景。`yshift` 只参与源战斗线计算，未复刻离轴透视、剪切、源近远裁剪和跟随策略。相机移动与缩放仍由 `Stage3DView.Sync` 投影。

| 位置 | 含义与约束 |
|---|---|
| 根节点 | `schemaVersion=1`。从旧石坪复制通用的坐标、人物起点、边界、场地分类与训练标记。忽略源 `[Bound]`、`[PlayerInfo]` 和相机移动边界。2D JSON 无需新增任何字段。 |
| `stage3d.modelScale / modelOffset` | 可选三元数组，默认单位缩放和零位移。左乘导入场景的原始根变换。 |
| `stage3d.loopClips` | 0 到 256 的整数。0 走原有静态通路。正值要求 Godot 实际导入的非 RESET 动画数吻合。 |
| `stage3d.layerCanvas / layerWorldScale` | 混合层专用的 `[W,H,sourceGround]` 与 `r`。SFF 帧坐标相对源画布。`sourceScale` 记录精灵比例，`delta` 控制视差。 |
| 3D 模型 | 支持单场景 GLB 2.0、内嵌 PNG/JPEG、三角形网格。原始 GLB 保持字节一致。Godot 负责材质、贴图、透明度和 unlit，H2 继续按表面处理顶点色与纹理过滤。常规 H2 手工声明仍可加载 glTF。此转换器拒绝外链、相机、灯、蒙皮、多场景、非零模型分层和特殊深度混合设置。 |
| 动画 | 只提取局部平移、旋转和缩放轨道。移除原生播放器后，按表现时钟和各自长度并行循环。跳过 Godot 注入的单键静止轨道。拒绝重叠通道、有限循环、关闭的动画、形变和材质动画。未执行 BGCtrl3D。 |
| SFFv2 | 仅导出实际被 normal 或基础 AIR anim 引用的 PNG 10/11/12。按精灵轴、帧偏移、scalestart 和 mask 处理。组 9000 与 Action 9000 仅作肖像。链接精灵、其他压缩、平铺、翻转、特殊混色、动态控制和复杂视差报告后跳过。 |
| 合成 | [同层先模型后 BG](https://github.com/ikemen-engine/Ikemen-GO/blob/v1.0.0/src/stage.go#L1944)。层 -1 在透明子视口后，层 0 和 1 在模型上方。对应 Z 顺序为 -105、GLB -100、-97、-95，接触影 -90，双方与 HUD 更高。模型失效时保留可用的 2D 层，无可用背景时画内建回退。 |

此转换流程只处理所列子集。图层、光照、特殊材质或动画规则需要人工复核时，不应把一次无报错加载视为完整兼容。
