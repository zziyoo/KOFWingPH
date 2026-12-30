# 复跑任务 4

## 隔离项目

从 `2899adfc` 加本分支测试文件创建隔离工程。使用已有 [O](../feature-integration-o/README.md#复跑) 的特瑞默认、模式 2 本机图集与音效，以及原项目的蓝紫超杀图集。按 [H3 说明](../../tools/Stage3D/ikemen/README.md) 从相同本机授权样本准备 Third Heights。核对 [H3 三个输出哈希](../stage3d/evidence/h3/conversion.json)。测试时保留完整地图顺序、主线名册、原有配色数据和默认双键盘配置。无需向 Git 添加生成资源。

本次 Windows x64 采用 PowerShell 7、Godot 4.7.2 .NET 控制台、.NET SDK 10.0.403、Python 3.11、NumPy、Pillow、psutil。主机负载采样使用 Windows GetSystemTimes 和 NVIDIA NVML。项目和以下输出目录应分开。用隔离的 APPDATA、LOCALAPPDATA 及可用的本机 NuGet 缓存。以下命令在项目根目录运行。路径仅为本机示例。新采集使用未占用目录。

~~~powershell
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$gd = 'D:/KOF-O2/bin/Godot/Godot_v4.7.2-stable_mono_win64_console.exe'
$out = "D:/KOF-T4/repeat-$([guid]::NewGuid())"
$tower = 'D:/KOF-O2/evidence/matrix/forward_plus/wing-twin-dragon-tower/trace.ndjson.gz'
$env:APPDATA = (New-Item -ItemType Directory "$out/roaming" -Force).FullName
$env:LOCALAPPDATA = (New-Item -ItemType Directory "$out/local" -Force).FullName
New-Item -ItemType Directory "$out/results" | Out-Null
dotnet build NewKOF.csproj -p:NewKofStage3DAcceptance=true "-p:CustomAfterMicrosoftCommonTargets=$PWD/tools/Task4/Probe.targets"
& $gd --headless --path . --import --quit
~~~

[Probe.targets](../../tools/Task4/Probe.targets) 仅在显式指定时编入测试。继承 H3 的输入缓冲以及原有战斗特效和混合探针。运行完可用 `dotnet build NewKOF.csproj` 恢复普通构建。主项目的编译清单未更改。

## 同帧读回

~~~powershell
python -B tools/Task4/fixed.py $gd $out matrix
python -B tools/Task4/fixed.py $gd $out gpu
python -B tools/Task4/fixed.py $gd $out life
& ./tests/Stage3D/capture_mattes.ps1 -Godot $gd -Output "$out/matte"
& ./tests/Stage3D/capture_o2.ps1 -Godot $gd -Output "$out/lighting"
& ./tools/Task4/fx/capture.ps1 -Godot $gd -Output "$out/fx/final"
& ./tools/Task4/fx/capture.ps1 -Godot $gd -Output "$out/fx/repeat" -Stage stage3d-alley -Method gl_compatibility -Mode control
python -B tools/Task4/verify.py $out $tower "$out/results/stages.json"
python -B tools/Task4/gpu.py "$out/gpu" "$out/results/gpu.json"
python -B tools/Task4/fx/verify.py "$out/fx/final" "$out/results/fx"
python -B tools/Task4/fx/repeat.py "$out/fx/final" "$out/fx/repeat" "$out/results/fx/repeat.csv"
Copy-Item "$out/life/summary.json" "$out/results/lifecycle.json"
Copy-Item tools/Task4/review.html "$out/review.html"
~~~

接着执行[镜头复跑说明](camera/README.md)中的双端固定 165 步命令及两个分析脚本。独立的[回放复跑](replays/README.md)使用私有输入和不同输出目录。避免在实时测量期间重新构建或运行其他 GPU 采集。固定步测试的启动和等待时间不计入性能。

## 实时时钟

使用独立 Windows 图形会话。先在 2560×1440、165 Hz 下跑两个短测套件，再在相同分辨率、60 Hz 下跑长测，结束后恢复原模式。工具不更改桌面模式。游戏采样参数 `--hz` 仅核对程序实际读取的屏幕刷新率，容差 0.55 Hz。每个套件单独决定 `--max-fps`。不设置 `--fixed-fps`。额外的 20 秒桌面空闲观测可在 60 Hz 启动 Godot 前采集。

~~~powershell
$perf = "$out/results/performance"
python -B tools/Task4/timing.py $gd "$out/raw" $perf sizes --hz 165
python -B tools/Task4/timing.py $gd "$out/raw" $perf panel --hz 165
# 切到实际 60 Hz 后执行
python -B tools/Task4/timing.py $gd "$out/raw" $perf desktop --hz 60
python -B tools/Task4/timing.py $gd "$out/raw" $perf soak --hz 60
# 恢复原有 165 Hz，记录第一轮桌面复查
python -B tools/Task4/timing.py $gd "$out/raw" "$out/after" desktop --hz 165
Copy-Item "$out/after/desktop.json" "$perf/desktop-after.json"
# 待其他图形任务退出后再取桌面数据并执行第二轮
python -B tools/Task4/timing.py $gd "$out/second" "$perf/second" desktop --hz 165
python -B tools/Task4/timing.py $gd "$out/second" "$perf/second" panel --hz 165
~~~

每项的 JSON 压缩包保存完整采样、引擎标识、窗口、子视口、画质、时钟、实际输入异常计数和主机负载。中断后可用 `--resume` 在相同环境续跑，仅复用同名且通过校验的压缩包。请把不完整的原始目录另存，保留异常证据。

不启动游戏也可以复算。将 [performance](performance/) 下的 `.json.gz` 复制到新目录，用相同的 sizes、panel、soak 三个命令追加 `--summarize-only`，将 `$perf` 指向该目录。第二轮用 `second` 子目录运行 panel 复算，或直接运行 `python -B tools/Task4/test_timing.py`。此时不使用引擎路径，不读取本机资源和显卡，不更改桌面。表格口径见[实时报告](performance/README.md)。
