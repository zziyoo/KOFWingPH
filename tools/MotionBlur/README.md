# 角色局部动态模糊候选

从 `984b3586bacb57727c0122e73d3c1e55d83a6f8d` 开始。游戏设置中的「奔跑动态模糊」与「影跳动态模糊」分别控制强度，两项默认关闭。左右每次调 10 个百分点，确认键在关闭和 60% 之间切换，恢复默认同时清零。下次进入战斗生效。直接启动战斗场景也读取同一份设置。

`user://settings.json` 的 `runBlurPercent` 和 `hyperJumpBlurPercent` 接受 0–100 的整数。旧设置缺项或类型无效时为 0，超出范围的整数截到边界。不要求修改角色、场景或 `--combat-visuals` 配置。F4 关闭战斗特效时同时清掉模糊。`--no-preload` 和 `--no-first-move-warmup` 继续控制提前绘制，不改变强度。

训练模式的反射、同帧抵消、重置和模糊读回见[训练与渲染联测](../ContactRender/README.md)。

## 原理

[局部着色器](../../scripts/CombatVisuals/CharacterMotionBlur.cs)仅在启用后使用。每席按需创建一个可复用的 `ColorRect`，挂在正在显示的角色图块或后备几何体下方，随本体变换并画在本体背后。原 `AfterimageVisualLayer` 仍每 4 步截取一次影跳姿势，每席最多 3 份，原透明度和寿命不变。关掉模糊不会关掉既有残影。

`ObserveConfirmedPose → ObserveBodies → FighterVisual.ObserveFrame` 只读已提交的当前姿势。跑动时 `VelocityX` 可能为 0，测试中实际单步仍前进 6.14453125 个世界单位。使用同一逻辑步的前后脚点差，Y 轴取反。镜头、抖动、高刷补间、渲染次数与多步补帧不计入位移。绘制时再核对实际显示姿势的帧号。

按当前图块逆变换处理方向、AIR 翻转和缩放。在运动反方向展开局部矩形，沿位移对**当前姿势**做 3–16 次中点采样，越远权重越低。强度同时缩短采样距离并降低不透明度。最大采样长度为 16 个源像素。单点先检查当前图块边界，再读取原透明度、应用该席调色表，按 alpha 加权累积。当前本体 alpha 非零的像素直接跳过，保留半透明边缘。模糊层的边界取整，实际位移保留小数。无需屏幕拷贝、上一帧纹理、额外战斗视口或修改原材质。

| 情况 | 模糊行为 |
| --- | --- |
| 实跑 | 仅 `Running` 有效，原地起跑、停步、步行、后撤均不产生模糊 |
| 前后大影跳、小影跳 | 沿实际二维位移，含上升、顶点与下降。沿用原本 `IsHyperJump` 的空中与空中攻击筛选，普通跳不参与 |
| 停步、落地、受击、投技、命中停顿、闪白、MAX、局部 PalFX 或受击着色 | 隐藏并断开图页和查色表。原粒子、闪光和调色路径继续独立工作 |
| 换边、朝向变化、瞬移 | 双方相对 X 符号或自身朝向改变时跳过当步。小于 0.25 或大于 16 世界单位的位移不绘制 |
| 暂停、单步停帧、脚本或超级暂停、KO | 清掉当前采样。恢复后等新的有效姿势，不靠墙钟延长 |
| 重复提交、跳帧、倒退、跨局 | 非相邻帧或不同作用域的首个姿势不产生模糊。没有跨帧贴图历史。确认时钟拒绝旧提交也会清理。单纯重绘不推进时钟 |
| 换角色、重启、回合切换、退出 | 解除图页、查色表及材质引用，释放材质，节点排队释放。共享着色器可在本进程复用 |

## 云端验证

Linux，Godot 4.7.2 .NET，SDK 8.0.428，Dummy 音频。Xvfb、Mesa llvmpipe 软件绘制。每个图形后端独立启动基线、缺项默认、30%、100% 四个进程。请求 640×360 窗口，实际读回的游戏视口为 1280×720。双龙塔背景、既有 ember 配置和专用合成图集。测试图块含空洞、翻转、半透明边、邻格绿色标记和由红改青的单席查色表。未使用私有角色素材。原图、读回帧和运行日志均不随分支提交。

| 结果 | OpenGL Compatibility | Vulkan Forward+ |
| --- | ---: | ---: |
| 默认关闭与基线的整帧哈希相同 | 29 / 29 | 29 / 29 |
| 100% 与 30% 各自发生变化的运动帧 | 15 / 29 | 15 / 29 |
| 开启后仍与基线完全一致的静止及清理样本 | 14 / 29 | 14 / 29 |
| 变化像素落在预计运动范围外、原本体内或上下 HUD 带内 | 0 | 0 |
| 30% 变化范围小于 100% | 15 / 15 | 15 / 15 |
| F21 起跑，100% / 30% 变化像素 | 2197 / 615 | 2207 / 619 |
| F109 前大影跳，100% / 30% 变化像素 | 3110 / 1038 | 3205 / 1061 |

- 红灯先在原版强度设为 100% 时出现，F21 无模糊。首版在 F26 的半透明边多染了一列，修正局部矩形取整后逐像素复测通过。测试图集 F26 在基线就有一列不透明绿色邻格标记，验证该列保持原色、没有扩散。
- 240 条输入，前 11 条属于开局，之后 229 步逐帧提交，0 丢步。各组的输入、战斗状态、事件及表现帧合并摘要一致，残影数、姿势、朝向、位移和调色表生效时刻一致。F25 暂停和恢复、F33 停步、F91/145/199 落地、F174 换边及 F225 命中至 962 HP 均有读回。每席最多一个活动模糊层，停止后解除贴图，重开后无残留节点。
- 独立逻辑检查覆盖缺项、显式 0、仅跑、仅跳、30%、100%。仅跑 11 个有效样本，仅跳 107 个，两项同时开启 118 个。另将已提交序列送入隔离层验证重复、倒退、跳跃、冻结、跨作用域与重置。未测试线上回滚。
- 普通 Debug、Release 均构建成功。Release 有原有的 `BattleSimulation.SourceObjects.cs:152` CS8602。普通 Boot 训练入口小影跳两组各 1,236 条移动和 1,236 条恢复记录一致。中英菜单实测保存 70% / 50% 后重置和返回。OpenGL 另测无图集、无 ember 的几何后备路径，变化时点一致。
- 离线 N、N2、K 按[上一轮规程](../../docs/first-move/README.md)复跑，合计 324,755 步，七份 Linux 输出与上轮字节一致。其构建依赖未改动，离线回放不执行 Godot 着色器。
- 早期无界面快速退出偶发资源告警。详细日志识别到 `battle-dawn.mp3` 及播放实例。探针在关闭音频之后留出 100 ms 墙钟时间，最终六组无界面检查均正常退出。未修改游戏音频。虚拟 GL 不支持修改垂直同步。
- 仅为默认关闭的候选。实机显卡、实屏、高分辨率私有图集和线上对局均未验收。查色表与多次采样有成本，软件读回和固定步长不能给出实屏 FPS 或性能保证。

## 复现

在 Linux 源码根目录执行。需要可用的 `GD` 环境变量指向 Godot .NET 可执行文件，.NET 8、Python 3、Pillow、NumPy 以及可运行两个后端的显示环境。使用两个独立的干净副本，合成图集只复制到临时副本。探针通过 MSBuild 参数单独编入。脚本为每个进程新建隔离的 `XDG_DATA_HOME`，保留各自的日志、帧、哈希及释放标记。

```bash
set -eu
base=984b3586bacb57727c0122e73d3c1e55d83a6f8d
work="$(mktemp -d)"
python -B tools/MotionBlur/fixture.py "$work/fixture"
for rev in "$base" HEAD
do
  mkdir "$work/$rev"
  git archive "$rev" | tar -x -C "$work/$rev"
  if [ "$rev" = "$base" ]; then
    cp -a tools/MotionBlur "$work/$rev/tools/"
  fi
  (
    cd "$work/$rev"
    cp -an "$work/fixture/data/." data/
    dotnet build NewKOF.csproj -p:CustomAfterMicrosoftCommonTargets="$PWD/tools/MotionBlur/Probe.targets" -p:NuGetAudit=false
    "$GD" --headless --path . --import --quit
    for api in gl_compatibility forward_plus
    do
      if [ "$rev" = "$base" ]; then
        python -B tools/MotionBlur/run.py "$GD" "$work/old" "$api" base
      else
        python -B tools/MotionBlur/run.py "$GD" "$work/new" "$api" off on low
      fi
    done
  )
done
cd "$work/HEAD"
python -B tools/MotionBlur/run.py "$GD" "$work/check" headless off on run jump low zero --no-palette --check-motion
python -B tools/MotionBlur/run.py "$GD" "$work/menu" gl_compatibility zh_CN en
python -B tools/MotionBlur/compare.py "$work/old" "$work/new" --logic "$work/check"
```

另测几何体时使用不复制合成数据的独立候选副本，在 `run.py` 的 `gl_compatibility off on` 后加 `--no-palette --no-sidecar`。合成图集的逐像素断言仅适用于指定测试图案。普通入口不编入探针，使用 `--ui-auto-start=training --ui-e5=lowhop --ui-quit-frame=940 --move-audit` 做开关对照。
