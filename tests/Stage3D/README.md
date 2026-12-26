# 在 Godot 中复跑地图验收

在已经完成资源导入的 D 盘项目根目录运行。使用独立的 D 盘测试配置，保持默认双键盘绑定。用 Godot 4.7.2 Mono 控制台程序的绝对路径设置 PowerShell 变量 `$godot`，输出目录请选尚未使用的位置。对照脚本需要 Python、Pillow 与 NumPy。

```powershell
dotnet build NewKOF.csproj -p:NewKofStage3DAcceptance=true
if ($LASTEXITCODE) { throw 'Build failed' }
& $godot --path . --rendering-driver vulkan --rendering-method forward_plus --audio-driver Dummy --disable-vsync res://tests/Stage3D/StageContracts.tscn
if ($LASTEXITCODE) { throw 'Stage contract failed' }
$root = 'D:/KOF3D/checks/repeat'
New-Item -ItemType Directory $root -ErrorAction Stop | Out-Null
function Invoke-Stage3DProbe([string]$stage, [string]$mode, [string]$name, [string[]]$options) {
    $output = "$root/$name"
    & $godot --path . --audio-driver Dummy --rendering-method forward_plus --rendering-driver vulkan `
        --log-file "$output.log" --fixed-fps 60 --disable-vsync res://tests/Stage3D/Stage3DProbe.tscn -- `
        "--ui-auto-start=$mode" "--ui-auto-stage=$stage" "--ui-shot-dir=$output" `
        --ui-rounds=2 --ui-round-time=99 --power=1000 --trace-frames @options
    if ($LASTEXITCODE -or !(Test-Path "$output/report.json")) { throw "Failed $name" }
}
$hd = '--ui-initial-window=1280x720'
Invoke-Stage3DProbe wing-twin-dragon-tower pvp tower @($hd)
Invoke-Stage3DProbe interactive-training training practice @($hd)
foreach ($stage in 'stage3d-alley', 'stage3d-forest') {
    Invoke-Stage3DProbe $stage pvp $stage @($hd,'--expect-3d')
    Invoke-Stage3DProbe $stage training "$stage-training" @($hd,'--expect-3d')
    Invoke-Stage3DProbe $stage pvp "$stage-4x3" @('--ui-initial-window=960x720','--expect-3d','--stage3d-smoke')
    Invoke-Stage3DProbe $stage pvp "$stage-wide" @('--ui-initial-window=1280x540','--expect-3d','--stage3d-smoke')
    Invoke-Stage3DProbe $stage pvp "$stage-low" @($hd,'--expect-3d','--stage3d-low','--stage3d-smoke')
}
python tests/Stage3D/compare.py "$root/tower" "$root/stage3d-alley" "$root/stage3d-forest" --output "$root/comparison.json"
if ($LASTEXITCODE) { throw 'Comparison failed' }
```

- `--fixed-fps 60` 放在 Godot 参数分隔符 `--` 前，让每次渲染推进一个正常逻辑步。截屏、哈希和双重模拟会影响耗时，性能测量单独运行下方实时场景。
- `Stage3DProbe.tscn` 实例化正式 Game 场景。原有 UiCapture 发送菜单按键，随后探针经 Godot 输入事件驱动两席。双方均以 1000 点生命和一格气起步。第一回合先双向越头、小影跳、拉开、贴两侧墙、对跑，再用能量喷泉和重拳打到 KO。第二回合再打到 KO 并等待结算。训练模式使用原有站立木桩，测试场景短暂调用 SetDebugBoxes 来检查判定框。
- 角色、时钟、碰撞与回合结算始终来自正式会话。每回合取开场后第一帧快照，以逐帧实际输入在另一个 BattleSimulation 重放，检查公开状态 JSON 和双方 FighterState 的结构相等。SHA-256 连续输入每帧的 FrameInput、BattleState 公开属性 JSON（UTF-8，.NET 8 默认序列化，含每回合起点）。该摘要仅适合同版本、相同逻辑场地和相同输入的比较。训练图的出生位置与规则可以不同。
- `--expect-3d` 要求存在 3D 子视口和相机。在每个对局采样帧，把战斗线上 x 为 -2、0、2 米的三个点投影到逻辑画布，与 Camera2D 的预期脚底坐标比较。允许误差小于一个逻辑像素。正式双人镜头保持原有固定焦距和横向跟随。测试场景另在第 31、41 个相对逻辑帧把两台相机同时调至 0.72 和 1.18 倍，各持续一帧，保持地面像素高度。缩放截图只验证投影。
- `--stage3d-smoke` 在中心及缩放后结束。完整流程还保存跳跃顶点前后连续 8 帧 `jump-084.png` 至 `jump-091.png`、墙边、动作、超必杀停顿、KO 和结算等原始窗口 PNG。每张截图的逻辑帧、角色与镜头参数见 `report.json`，同一逻辑帧可有多个命名。先检查退出码和报告中的 failure。单独的 `center-background.png` 是用于制作缩略图的 3D 子视口读回。
- `compare.py` 要求 1280×720 的双龙之塔作为基准。它比较整体摘要、关键帧状态、镜头和暂停时长，还从基准中心图筛选双方高饱和度像素和两组血条、气条内的实色区域，对候选中心图逐点比较 RGB。此抽样不覆盖半透明效果和全部轮廓，仍需查看其余动作截图。

- `StageContracts` 使用一个带内嵌缓冲的文本 glTF，验证正交、附加布景、太阳、非默认比例和背景目标尺寸。故意提供缺失场景、空网格、StaticBody3D、非法 URL、零比例、缺缩略图，应看到对应告警和 PASS。
- `--trace-frames` 额外生成 `trace.ndjson.gz`，每两行依次为一个生效输入和对应的全量公开状态。比较工具在文件存在时会逐行重算摘要。双席测试还会对照逐帧期望按键，意外输入会使验收失败。

## 性能

使用同一测试构建，关掉其他 GPU 测试。每个进程都使用普通的实时调度，取消垂直同步与 FPS 上限。预加载统一关闭，以免选图经过的旧地图数量影响显存和同步加载对比。脚本在测试场景中按逻辑帧把同一套按键喂给 InputBuffer，避免操作系统按键时序导致跑动路径不同。脚本会检查预期输入、掉步、窗口、渲染器和子视口几何。命令需在项目根目录执行。

~~~powershell
python tests/Stage3D/benchmark.py $godot D:/KOF3D/checks/benchmark-repeat
python tests/Stage3D/benchmark.py $godot D:/KOF3D/checks/benchmark-repeat --summarize-only
dotnet build NewKOF.csproj
~~~

分支内也可直接对 `docs/stage3d/evidence/perf` 运行 `--summarize-only`，计数器和逐帧时间保存在 JSON 中，日志仅保留识别环境、载入耗时和取样范围所需的行。测试构建选项只在显式指定时编译这些 C# 文件。普通构建中没有测试输入源。

## H2 精修前后对照

从上面构建测试版并定义 Invoke-Stage3DProbe 的步骤开始。精修前使用 `ff8925aab37760b69b22474368702d0094764f22`，精修后使用本版。分别在 D 盘两个独立目录中导入对应版本，两次各运行下列抓帧段，第二次将 original 换成 candidate。保持显示分辨率、窗口、音频驱动、控制设备与角色配置一致。进入战斗后避免切换窗口。若发现输入差异，保留失败报告，在新目录重测。

~~~powershell
$root = 'D:/KOF3D/h2/original'
New-Item -ItemType Directory -ErrorAction Stop $root | Out-Null
Invoke-Stage3DProbe wing-twin-dragon-tower pvp tower-hd @($hd)
foreach ($name in 'alley', 'forest') {
    Invoke-Stage3DProbe "stage3d-$name" pvp "$name-hd" @($hd,'--expect-3d')
    Invoke-Stage3DProbe "stage3d-$name" pvp "$name-low" @($hd,'--expect-3d','--stage3d-low')
}
~~~

两个版本都抓完后，回到精修版根目录。在每张 2560×720 对照图里，左边是原图，右边是精修图。两个 1280×720 窗口都保留原尺寸。脚本验证并排图和各自的源 PNG 一一对应，检查两张地图在两档画质下的镜头、姿态、生效输入、完整回放记录和 2D 基准。

~~~powershell
$d = 'D:/KOF3D/h2'
& $godot --headless --path . --script res://tests/Stage3D/pairs.gd -- "$d/original" "$d/candidate" "$d/pairs"
python tests/Stage3D/verify_pairs.py "$d/candidate/tower-hd" "$d/original" "$d/candidate" "$d/pairs"
~~~

## 长局与同进程换图

保持测试构建，顺序执行。每次计时前先通过菜单进入正常对局，预热至第 120 个逻辑帧。每轮包含双龙之塔、两张 3D 图和两档画质，轮间变换顺序。每个项目单独启动进程并保留计时序列。使用 `--summarize-only` 可以只复算。

单段墙钟时长与指定值相差达到 0.1 秒、出现非零丢步或发生资源错误时，脚本会停下。保留该段 JSON、log 和 txt 到独立异常目录，记录原因后用相同参数加 `--resume` 继续。该选项会重新校验已完成的段，只补缺失的段。仅对同机同版本同参数的测试目录使用。H2 保留了[全部超时样本和日志](../../docs/stage3d/H2.md#超时重测记录)。

~~~powershell
python tests/Stage3D/benchmark.py $godot "$d/perf" --runs 3 --seconds 60
python tests/Stage3D/benchmark.py $godot "$d/perf" --runs 3 --seconds 60 --summarize-only
foreach ($mode in 'hd', 'low') {
    $extra = @()
    if ($mode -eq 'low') { $extra = @('--stage3d-low') }
    & $godot --path . --audio-driver Dummy --rendering-driver vulkan --rendering-method forward_plus `
        --disable-vsync --log-file "$d/cycle-$mode.log" res://tests/Stage3D/StageCycler.tscn -- `
        --ui-initial-window=1280x720 --ui-rounds=2 --ui-round-time=99 --power=1000 `
        "--cycle-log=$d/cycle-$mode.json" @extra
    if ($LASTEXITCODE) { throw "Cycle failed $mode" }
}
~~~

每档画质在一个进程里依次进入双龙之塔、雨夜暗巷、翠径石坪，连续四轮。自动操作只缩短菜单导航，保留正常 VS 倒计时、异步预取、开场、至少 120 个实时对战逻辑帧和退场路径。退场后等 32 个渲染帧采样，不主动调用 GC。最后另记两次终结器清理后的样本。旧 Battle 或视口仍存在、最后仍有舞台场景或网格引用、掉逻辑步、意外回退或画质错误均会判失败。

## 独立测试导出

PowerShell 7.4 以上使用 D 盘便携版 Godot 和同版本官方 .NET Windows x64 导出模板。测试机须具备本地两套特瑞资料和对应 .NET 构建依赖。

~~~powershell
./tests/Stage3D/export-smoke.ps1 -Godot $godot -OutputDirectory D:/KOF3D/export/recheck
~~~

隔离副本只打入测试两席、必要界面和两张 3D 图，使用 Dummy 音频。脚本检查 PCK 内容、运行库和文件摘要，从独立包的 EXE 启动，验证两席移动、命中扣血及窗口实战抓帧。它不发布版本，不替换正式包。还可以先传 `-Phase Build`，将 `package/`、`package-info.json` 以及验证脚本复制到另一独立目录，用 `-Phase Launch` 指向该目录启动，无需编辑器和项目源码。

## H3

完成 [IKEMEN 离线转换](../../tools/Stage3D/ikemen/README.md)，在已导入的非 Git 副本 `playtest` 根目录执行。先加载本页开头的 `Invoke-Stage3DProbe` 函数，输出变量改用下面的 `$root`。本段采用 PowerShell 7.4，`$godot` 指向 D 盘便携版控制台。例中的 `$gpu` 不含固定帧率。性能场景使用实际时间。

~~~powershell
$root = 'D:/KOF-H3/qa/run-h3'
New-Item -ItemType Directory $root -ErrorAction Stop | Out-Null
$id = 'stage3d-third-heights'
$hd = '--ui-initial-window=1280x720'
$gpu = @('--path','.','--audio-driver','Dummy','--rendering-method','forward_plus','--rendering-driver','vulkan','--disable-vsync')
& $godot @gpu res://tests/Stage3D/StageContracts.tscn
if ($LASTEXITCODE) { throw 'Mixed layers or fallback failed' }
& $godot @gpu res://tests/Stage3D/StageMotionProbe.tscn -- "--motion-stage=$id" "--motion-log=$root/motion.json"
if ($LASTEXITCODE) { throw 'Motion failed' }
Invoke-Stage3DProbe wing-twin-dragon-tower pvp tower @($hd)
Invoke-Stage3DProbe $id pvp hd @($hd,'--expect-3d')
Invoke-Stage3DProbe $id pvp low @($hd,'--expect-3d','--stage3d-low')
Invoke-Stage3DProbe $id training training @($hd,'--expect-3d')
Invoke-Stage3DProbe $id pvp wide @('--ui-initial-window=1280x540','--expect-3d','--stage3d-smoke')
Invoke-Stage3DProbe $id pvp narrow @('--ui-initial-window=960x720','--expect-3d','--stage3d-smoke')
foreach ($quality in 'hd','low') {
    $extra = @()
    if ($quality -eq 'low') { $extra = @('--stage3d-low') }
    & $godot @gpu res://tests/Stage3D/StageCycler.tscn -- $hd --ui-rounds=2 --ui-round-time=99 --power=1000 "--cycle-stage=$id" "--cycle-log=$root/cycle-$quality.json" @extra
    if ($LASTEXITCODE) { throw "Stage cycle failed $quality" }
}
python tests/Stage3D/verify_stage.py $id "$root/tower" "$root/hd" "$root/low" --cycles "$root/cycle-hd.json" "$root/cycle-low.json" --output "$root/events.json"
if ($LASTEXITCODE) { throw 'History or image comparison failed' }
python tests/Stage3D/benchmark.py $godot "$root/perf" --stage $id --seconds 20 --runs 3
if ($LASTEXITCODE) { throw 'Incomplete benchmark' }
~~~

`StageMotionProbe` 是 Third Heights 专用夹具，核对该公开样本的六个节点、249 帧周期和 H2 原点。游戏与转换器没有这些节点名依赖。`verify_stage.py` 使用历史塔图中心 PNG 和压缩轨迹的精确摘要，要求已有的角色依赖、语言、字体和测试环境一致。换机器后如有差异，先区分图像差异、压缩表示差异和回放差异。

默认走 Godot 按键事件。复核时使用另一个全新目录，用 `--probe-buffer` 在测试构建中把相同的按键时间表送入本回合的输入缓冲，逐帧检查真实输入和第二份模拟。两种模式的报告分别标注 `key-events`、`round-buffer`。保留失败记录，分别比较。

~~~powershell
Invoke-Stage3DProbe wing-twin-dragon-tower pvp reference-buffer @($hd,'--probe-buffer')
Invoke-Stage3DProbe $id pvp hd-buffer @($hd,'--expect-3d','--probe-buffer')
Invoke-Stage3DProbe $id pvp low-buffer @($hd,'--expect-3d','--stage3d-low','--probe-buffer')
python tests/Stage3D/verify_stage.py $id "$root/reference-buffer" "$root/hd-buffer" "$root/low-buffer" --output "$root/buffer.json"
if ($LASTEXITCODE) { throw 'Buffered input comparison failed' }
~~~

独立导出只使用已授权地图，要求便携编辑器有官方 Windows x64 Mono 模板和两套本机测试角色数据。默认地图列表仍是 H2 的两张。`-StageId` 可指定一个 ID 或逗号分隔的多个 ID。打包时拒绝本地预览、未知地图、链接和目录通配，启动时按清单校验每个文件。不要将此内测包分发给第三方。

~~~powershell
& ./tests/Stage3D/export-smoke.ps1 -Phase Build -StageId $id -Godot $godot -OutputDirectory "$root/export"
& ./tests/Stage3D/export-smoke.ps1 -Phase Launch -OutputDirectory "$root/export"
~~~
