# 首次能量波的初始化开销

基线为 `audit/t4-stage-camera-fx-soak` 的 `0e436e52a10ce2d37e94601abda56523bc1b4dc8`。[原实屏记录](../task4/performance/README.md)在 Windows 60 Hz 的 43,200 个战斗步里发现 4 次间隔超过 33.33 ms，最长 74.353 ms，都靠近 Vulkan 首波。原探针带 `--no-preload` 和 `ember.json`。

本次 Linux 云端实测确认两项可提前的工作。主线程在选招、生成飞行道具、命中时集中执行 .NET 首次编译。Forward+ 在这几步还创建了 5 条画布管线。将两者前移后，在有合成图集和 ember 的双龙塔样本中，首波主线程编译方法数从 673 降到 216，软件 Vulkan 该段新增管线从 5 降到 0。云端没有独立显卡、实屏和完整私有资源。74.353 ms 是历史观测，无法用这里的结果推算实屏帧率或证明尖峰已全部消失。

## 默认行为与回退

- 正常入口默认开启。把 `--no-first-move-warmup` 放在 Godot 的 `--` 后可关闭本次三处改动，保留此前的菜单预取和空输入预热。原 `--no-preload` 也会关闭本次改动，继续保留既有的角色模板预取和回合绑定图页加载。下文按顺序称这三组为 on、off、task4。
- `GameRoot.StartVersus` 选定双方后，将首发两人的只读定义、实际舞台边界及初始间距交给 `ResourceWarmup.WarmFirstMove`。只在独立 `MatchSession` 中执行至多 48 步 236A，使用独立输入缓冲、伤害脚本状态、`ProjectileVisuals` 和 `FeedbackDirector`。不调用 Godot，不转发输入、战斗事件或声音。队战只取首发。其他指令集可能打出普通技或打空，不强制命中。
- 主线程只通过 `Poll` 接收已完成的结果。一次成功后进程内不再模拟，不保存对局或建立全角色缓存。异常后下次 VS 可以重试。VS 过短时仍可与真实对局重叠。没有增加等待、延长 VS 或重置计时器。
- `MugenSpriteVisual` 的飞行道具和结束片段先查本角色绑定成功的页。图页缺失仍走原路径，伴生对象的失败记录、材质、调色板选择和释放规则不变。未增加任何图集和全局贴图引用。
- `StartBattle` 绑定完角色后，`WarmCombatShaders` 才能按实际配置选择尚未初始化的着色器。只为启用的效果、当前角色的规则及存在的混合片段提交一次 8×8 子视口绘制，Forward+ 同时画抗锯齿圆与线。视口独立于主画面，禁用输入和 3D，首次 `FramePostDraw` 后排队释放，headless 跳过。已有着色器和驱动缓存可继续复用。F304 检查时所有样本中的临时视口均已移除。

代码只改动表现层。保留场景与旧数据、人物和原图、镜头、HUD、命中判定、粒子、闪光、音频与战斗核心。现有 `AfterimageVisualLayer` 的大影跳快照仍按原路径绘制。没有加入额外残影或运动模糊，缺少硬件帧率和显存代价证据。

## 对照到具体触发帧

以已到达的 F120 为输入起点。探针和游戏走同一个 PVP 菜单、VS、对局绑定、输入缓冲和表现提交路径。

| 时点 | 既有调用及证据 | 本次处理 |
| --- | --- | --- |
| 菜单与 VS | `WarmCommon` 请求通用音频和超杀图集，原有 Kai/Rei 预热只有 12 个中立步。选人选图后请求对应资源，3D 场景由 `Stage3DView` 取走 | 补充选定首发的攻击、生成、命中分支 |
| 首进场 | `StartBattle` 同步加载并实例化 `Battle.tscn`。`BattleScene._Ready` 装入表现和效果配置，回合绑定动画、调色板与 `PreloadBoundTextures`。超杀火花已有预载 | 不重复预载原图。仅把绘制相关的一次性工作移至此处 |
| +8 / F128 | `BattleScene._Process` 推进回合并下发表现。首次解析为 `TerryPowerWave1000`，主线程编译 226 → 21 个方法 | 后台已走过进招路径 |
| +23 / F143 | `TerryPowerWave1020` 出现，`ProjectileVisualLayer.Create` 创建伴生对象。ember 混合路径安装 `BlendEffect` 及屏幕拷贝，编译 116 → 63 个方法 | 复用图页，预绘制混合着色器，保留实际节点构造和拷贝 |
| +32 / F152 | P2 1000 → 908 HP。`FeedbackDirector`、`CombatFeedbackLayer`、`CombatVisualClock.Project` 与 `CombatAccent` 首次处理命中、聚焦和火焰，编译 126 → 51 个方法 | 分开预热纯托管反馈和绘制管线 |
| +33 / F153 | 首个火焰年龄 0，`CombatSurface.BodyShader` 开始受击着色。`GameRoot.TickBattle` 消费此前提交的事件，`GameAudio.Hit` 读通用 `hit.wav` | 预绘制着色器。音频调用顺序不变，此步仍有 61 个方法编译 |

`SpriteLoadAudit` 记录两席各成功绑定 1 页。两次弹体出生均为 `fallback=False`，对应片段的再次加载调用由 2 次降至 0 次。原先的 `Exists/Load` 也可能命中 Godot 缓存，不能据此推断原来解码了两遍。弱波 1000 没有强波 1010 的招式音效。独立日志显示 `hit.wav` 进场前已有 `cached=True`，一次无界面首取流用时 0.033 ms。音频驱动为 Dummy，未测实体音频设备、私有角色声库或全部招式，不据此排除其他声音的开销。

## 主线程测量

[原始各轮摘要、分段中位数和内存](cpu.json)。Linux x64，AMD EPYC 9V74，4 核配额，Godot 4.7.2 mono，.NET SDK 8.0.428 / runtime 8.0.34，Debug。每次独立启动新进程，组间交替顺序，操作系统缓存未清空。`--fixed-fps 60` 只提供固定模拟步长。计时从 `SceneTree.ProcessFrame` 到优先级 100 的探针回调，覆盖主线程场景更新及其等待。`JitInfo` 仅读当前线程。未包含整个渲染帧、显示刷新或 GPU 用时。所有毫秒值均为各进程对应读数的中位数。

红灯在 `8a10ba8` 上用无私有图集的 ember 路径复现，两个独立进程分别读到 628、628，未达到首波编译方法数减少 30% 的门槛。优化后同一路径 628 → 171。门槛只用于该探针和运行时，不对墙钟毫秒设硬性断言。

双龙塔 1280×720，4×4 合成图集、ember，每组 5 个新进程。首波 F121–180，P2 在击退后走回范围，第二波 F225–284，F247 再次出生，F253 命中至 816 HP，F254 再次出现火焰年龄 0。

| 读数 | off | on | task4 |
| --- | ---: | ---: | ---: |
| 探针进树至 Battle，ms | 1902.34 | 1905.64 | 2133.25 |
| 首次观察 VS 至 Battle，ms | 362.28 | 281.75 | 415.54 |
| 进入 Battle 的回调，ms | 334.44 | 269.01 | 402.88 |
| 首个解暂停步 F12，ms | 42.49 | 25.52 | 163.03 |
| F128 / F143，ms | 27.80 / 15.84 | 6.23 / 12.63 | 26.37 / 17.42 |
| F152 / F153，ms | 20.40 / 7.98 | 13.62 / 8.64 | 24.23 / 12.30 |
| 首波编译方法数 / 编译 ms | 673 / 68.93 | 216 / 30.24 | 673 / 76.64 |
| 首波 60 步总计 / 峰值，ms | 184.64 / 40.52 | 90.50 / 14.55 | 163.89 / 26.37 |
| 热波编译方法数 / 编译 ms | 60 / 9.51 | 60 / 9.73 | 63 / 14.32 |
| 热波 60 步总计 / 峰值，ms | 74.96 / 8.02 | 58.84 / 6.63 | 89.58 / 9.89 |
| F304 工作集 / 托管堆，MiB | 312.00 / 29.41 | 313.19 / 29.22 | 312.04 / 29.05 |

主测首波每轮峰值范围 26.83–56.81 → 10.71–18.36 ms。F153 中位数上升 0.66 ms，开启组热波也有一次达到 20.55 ms。单看 JIT 数量无法保证每步低于 16.67 ms。

以下补测每组 3 个新进程，均按 off → on 排列。额外列出退化项，进场与热波并非所有场景都加速。

| 组合 | 入场回调 ms | 首波编译数 | 首波编译 ms | 首波峰值 ms | 热波峰值 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| 双龙塔，合成图集，无 ember | 370.75 → 319.52 | 553 → 96 | 76.28 → 11.93 | 40.62 → 5.13 | 8.68 → 11.35 |
| 双龙塔，无私有图集，ember | 226.00 → 295.34 | 628 → 171 | 71.87 → 21.89 | 49.48 → 36.89 | 8.14 → 5.42 |
| 雨巷，合成图集，ember | 518.97 → 742.15 | 671 → 214 | 80.36 → 34.50 | 32.96 → 19.70 | 10.25 → 7.66 |
| 石坪，合成图集，ember | 514.14 → 537.03 | 671 → 214 | 71.96 → 36.01 | 32.74 → 24.98 | 8.15 → 14.47 |

无 ember 的双龙塔从进树到进入 Battle 为 2250.63 → 2750.06 ms。雨巷为 4608.23 → 4484.61 ms。单次回调与整段入口时间会受线程并行和资源完成时刻影响。VS 内没有等后台任务结束的屏障。

## 绘制验证与成本

[两种后端的十帧哈希、计数和弹体记录](draws.json)。在 Xvfb 以 640×360 运行 Mesa 25.0.7 llvmpipe，LLVM 19.1.7，Vulkan Forward+ 及 OpenGL Compatibility。每种后端 3 个独立进程，每组各 1 次。双龙塔静态背景、合成角色图页和 ember。开启读回会同步渲染线程，此组不用于统计耗时。

| Forward+ 累计 `PipelineCompilationsCanvas` | F120 | F128 | F143 | F152 | F153 | F159 | F254 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| off / task4 | 5 | 5 | 6 | 8 | 10 | 10 | 10 |
| on | 10 | 10 | 10 | 10 | 10 | 10 | 10 |

仅预绘制着色器时仍从 9 增至 10，补上与命中层相同的抗锯齿图元后才保持 10。计数反映管线创建时点，不能拆分驱动编译与 GPU 执行耗时。GL 的该计数器始终为 0，不足以判断编译情况。每个后端内三组分别对 F120、128、143、151、152、153、159、186、253、254 的整帧像素做 SHA-256，全部相同。未跨后端比较像素。

提前绘制也有成本。额外开启 `--perf-probe --perf-render` 和读回的并行软件诊断中，提交 4 个着色器的单次 `combat-shader-submit` 回调分别为 Vulkan 75.267 ms、GL 16.321 ms。该值含首次托管构造，不包含随后的全部绘制，不能代替进场 A/B 中位数或实际显卡时间。

## 一致性、切换及内存

- 51 个无界面进程和 6 个软件渲染进程，每次 304 条输入，前 11 条为开局输入，F12–304 连续收到 293 次提交，0 丢步、0 输入差异。输入历史与 `PresentationFrame` 历史合并序列化后 SHA-256 均为 `B2008A08539DE9816D812A96146289183C11308CDDC5F05CC1FB0C3433A5EC7B`。单独比对火焰年龄序列。固定步长仅验证逻辑和表现一致性，不检验实屏补步。
- [普通构建的实际启动入口](shell.json)使用默认 Boot 场景与菜单自动操作，未编入探针。训练场 6 次返回选人轮换、共 7 次进场，另测队战双龙塔、RB2 P1 双人石坪、CPU 雨巷。开关两组排除节点数与内存后 180 对流程抽样一致。每个开启进程仅执行 1 次后台预热。训练战斗中采到节点范围 off 240–244、on 240–243，Godot 静态内存首末两组均为 109.16 → 106.28 MiB。
- 普通构建后台 48 步约分配 1,039,136 字节，RB2 为 1,013,912 字节。记录的是工作线程累计分配，释放由 GC 管理。主测开启组工作集中位数增加 1.19 MiB，F304 采样仍持有探针历史。`allocated` 是首次观察到 VS 后的全进程分配增量，可能漏掉早期后台分配。这些样本无法证明长期无泄漏或量出独立显存开销。
- [历史回放核对](replays.json)使用 Release 下的 `tests/CombatReplay`、`tests/CombatReplayN2` 和 `tools/RosterReplay`。N 共 9 场景 1,466 步 40 事件，N2 共 6 局 7,202 步 356 事件，最大姿势滞后 6 步且各局末归零。K 的 9×9×2 共 162 局 316,087 步 12,138 事件。合计 324,755 步，未重复计算效果开关。N/N2 的效果开关输出逐字节相同。与 [Task4 历史摘要](../task4/replays/results.json) 比较，7 个文件中 6 个长度和 SHA-256 直接吻合，N2 检查点 7,202 行仅 LF 与 CRLF 不同，转为 CRLF 后也吻合。离线回放不经过 Godot 的新预热，实际开关一致性由上面的进程测试覆盖。离线构建的 `L2Root` 只取 `338caaad3128935817ea2b2597fe750ad1aa7d56` 的 `TerryDemo.cs`、`BattleCheckpoint.cs`，文件指纹附于摘要。
- 已知环境异常包括首次导入一次 `p_position > length`，增量导入未复现。探针构建的早期训练关闭组出现一次 Dummy `texture_2d_initialize` 空参数，普通构建最终 8 次入口测试均无错误或警告。原 Task4 探针一次短试退出报告 2 个 ObjectDB 实例和 1 个在用资源。新探针最终样本无引擎错误。GL 虚拟显示报告不能设置 VSync。Release 构建成功，原 `BattleSimulation.SourceObjects.cs:152` 有 1 个 CS8602 警告。`tools/Task4/test_timing.py` 的 4 项既有测试均通过。

## 复现

在全新的无私有素材副本内运行，`GD` 指向 Godot 4.7.2 .NET 可执行文件。请勿把合成数据写入真实素材目录或正式包。合成器只使用仓库的 4×4 测试图页和两席现有绑定，用人工 AIR 帧覆盖图页查找、弹体、混合与受击路径，维持无图资源下的 28 步恢复时长。它不能代表原图页数、像素、解码和上传成本。私有角色素材、第三高地与完整超杀资源未验证。

```bash
set -eu
out="$(mktemp -d)"
git archive HEAD | tar -x -C "$out"
cd "$out"
python -B tools/FirstMove/make_fixture.py "$out-overlay"
cp -an "$out-overlay/data/." data/
dotnet build NewKOF.csproj -p:CustomAfterMicrosoftCommonTargets="$PWD/tools/FirstMove/Probe.targets" -p:NuGetAudit=false
"$GD" --headless --path . --import --quit
bench=tools/FirstMove/compare.py
python -B "$bench" "$GD" "$out-synth" --repeat 5 --ember
python -B "$bench" "$GD" "$out-default" --repeat 3
for stage in stage3d-alley stage3d-forest
do
  python -B "$bench" "$GD" "$out-$stage" --stage "$stage" --repeat 3 --ember
done
```

无图的红绿对照在独立副本跳过合成器和复制两行，再执行 `--repeat 3 --ember`。读回诊断需要能绘制的显示环境和对应图形后端，在含合成图集的副本执行。

```bash
for api in forward_plus gl_compatibility
do
  python -B "$bench" "$GD" "$out-$api" --repeat 1 --ember --renderer "$api" \
    --window 640x360 --inspect-draws --check-atlas
done
```

普通构建不传 `CustomAfterMicrosoftCommonTargets`。在干净的无合成素材副本导入后用以下选项检查默认入口，分别添加或省略 `--no-first-move-warmup`。比较 `[FlowAudit]`、`[MvpCycle]`、`phase=battle-entry-total` 和 `phase=first-move-warm`。`--perf-probe` 仅用于独立追踪。

```bash
"$GD" --headless --path . --fixed-fps 60 --audio-driver Dummy -- \
  --frozen-default-bindings --ui-flow-audit --perf-probe \
  --ui-auto-start=training --ui-training-cycles=6 --ui-cycle-exit=charselect \
  --ui-cycle-roster --ui-quit-frame=2450
```

另外三组将最后两行训练参数替换为 `--ui-quit-frame=990` 和对应的以下参数。

- `--ui-auto-start=pvp --ui-rb2-p1 --ui-auto-stage=stage3d-forest`
- `--ui-auto-start=cpu --ui-auto-stage=stage3d-alley`
- `--ui-auto-start=team --ui-auto-stage=wing-twin-dragon-tower`

后续实屏复测应沿用 [Task4 测量脚本](../../tools/Task4/timing.py) 的实际时钟、相同资源、窗口、画质与输入，将固定的 `--no-preload` 分成三种启动参数。保留首进场和首次出招两个独立窗口，关闭诊断读回，检查 60/165 Hz 的峰值和补步。当前分支没有改写历史脚本、正式包或实屏基准。
