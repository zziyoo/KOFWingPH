# 训练、回放与回滚确认画面的联合验收

**发现并修复了一个预测画面问题。** 奔跑时若对端输入迟到，人物的预测姿势会带着上一确认帧的模糊。两席互换均能复现。原预测轨道已经独立维护姿势时钟，但它与确认轨道共用两个绘制节点。局部模糊矩形挂在这些节点上，预测轨道没有自己的模糊采样器，也就不会主动把旧矩形隐藏。

[唯一额外的运行时修复](../scripts/Netplay/BattleScene.Network.cs)在预测分支覆盖两名角色的位置或姿势前调用 `ClearMotion()`。这会隐藏矩形、断开图集和查色表，保留可复用的节点。确认姿势再次提交时按真实位移恢复。未确认期间不显示局部模糊，即使最新输入恰好预测正确也一样。原影跳离散残影、火花、血量、音效和事件仍由确认轨道推进。缺项和显式 0 仍不启用模糊。预热开关和资源范围不变。

## 来源和冲突

| 对象 | SHA |
| --- | --- |
| 第一父，训练重置修复、预热与模糊 | `374691e7a9c2712ea158f83ef86288307101a1a4` |
| 第二父，完整录像、飞行道具和 L8 | `33662470f906e2d8c119e13955ca7cf54460f60c` |
| 共同祖先，接触组、数量、优先点 | `e94c8ed0c61b7f5d1c333a8c74b4c7f12e586b9d` |
| 只消解冲突的树 | `51d89e5b7440d532576797c0ad6f4e9e8bdf6629` |
| 加入预测修复的运行树 | `36e3691b21f7fb4f18d6a08bb2afca741e3e377b` |

第一父 122 条变更路径，第二父 176 条，共 292 条。116 和 170 条单侧路径分别与来源完全一致。两次分别通过独立索引将每一侧相对祖先的完整二进制补丁三方应用于另一侧。下表为全部六条重叠路径。两次仅 `FighterVisual.cs` 冲突，按同一规则处理后树相同。普通双进程测试的临时项目逐文件核对运行树的 4,891 个 Git 对象。此后仅添加或调整文档和测试工具。

| 路径 | 处理 |
| --- | --- |
| `scripts/FighterVisual.cs` | 保留第二父的独立预测时钟、受击与防御姿势分支。使用 `FighterVisualClock.IsFrozen`，其五个条件与第一父的内联判定相同。紧接原来的 `Motion?.Observe(frame, fighterIndex, frozen)`，预测实例不复制采样器 |
| `scripts/BattleScene.cs` | 保留训练重置清空反馈去重、模糊绑定及释放。逐帧观察仍走完整录像的 `ObserveDuelFrame`，预检不发布。录像单步、暂停和普通训练的步进路径分开 |
| `scripts/Game/GameRoot.cs` | 保留本地录放快捷键、菜单切换和绑定流程。首发选定后预热，绑定后预绘，进入回放按文件头规则独立建局 |
| `scripts/Game/GameRoot.Screens.cs` | 保留两个模糊强度、F7 录制和保存、F11 录像列表与复播进度 |
| `data/localization/en.json`、`zh_CN.json` | 每种语言原 660 键，第一父各增加 3 键，第二父各增加 41、21 键。无交集、无重复，最终 704、684 键。差额是第二父已有的英文场地名 |

## 两席同进程重演和训练重试

[Godot 探针](../tools/ContactRender/NetworkRenderProbe.cs)实例化两份实际 BattleScene。一席用本地提交，另一席独立无预测模拟复核，按真实 `StartNetworkRound → CommitNetworkFrame → DrawNetworkMovement` 驱动。使用 D2/W8，在 F12 暂扣一份输入，后续七份正常到达。每个预测画面再重绘一次，到达窗口上限后补回并重复投递原输入。两席交换，分别测跑动和防御。每对各提交 32 帧，两端逐帧比较输入、事件、回滚值并回送哈希，最后核验到 F31。

- **跑动**。先确认 F11 有真实可见的模糊。修复前两席 F12–19 共 16 个观察点出现旧模糊。修复后均无活动矩形或贴图引用，补回后和 F20 的确认姿势恢复。停步无残留。关闭时全程无模糊。
- **迟到补防**。在测试副本内使用公开本体与波的合成定义，双方 35 HP。预测先中本体再中波，生命归零，开始 KO 演出。此时 HUD 提交仍止于 F11，生命 35，仅此前对撞有一次反馈。重演 8 步后 F12 为两次防御，生命 30，演出撤销。其后命中 17，组锁阻止追击，最终生命 13。两端各有 4 次反馈，分别为对撞、本体防御、波防御和命中。
- **训练**。每次启动另做 5 次连续重置。每次零残留，从 F0 同时发射，F1 出生抵消后暂停重画 3 次，保持恰好一个火花和一次反馈。另由[第一父训练脚本](../tools/ContactRender/README.md)验证实际暂停菜单的重开路径。
- [开关对照](../tools/ContactRender/network.py)每次用独立设置目录。修复前缺省通过，开启失败。修复后两档均通过，四对场景各自 32 份确认检查点拼接的 SHA-256 在修复前后和两档设置间均相同。

## 本地录像与换局

[新增入口](../tools/GodotUiAcceptance/projectile_match_motion.py)使用普通 Debug 程序。临时项目加载公开合成定义和[只读观察脚本](../tools/GodotUiAcceptance/MatchMotionObserver.gd)，不修改正式角色。在选场地时用 F7 开启录制，结果页再按 F7 保存，另起进程从 F11 进入。预热开启，关闭模糊录制后开启模糊播放，反过来再测一组。

两组均录 330 步，跨两局各播放两遍共 660 步。档案逐字节相同，NKMR v1 共 13,566 字节，SHA-256 为 `5f352c386b42d00ca17c837402a1f666c1a2a8f106ac571f04633b0afd33a5db`。每拍输入、摘要、事件顺序和两局结果一致。隐藏预检经过状态帧 26 也不发布反馈。以下的事件帧 F 对应显示状态 F+1。

- 每局检查 F25 出生对撞、F29 反射、F34 防御、F43 命中、F59 再对撞、F170 终结命中、F175 KO 和结算。每次闪现区间的火花数量都与记录一致。
- 录制时开启模糊，双席同时产生局部模糊的抽样每局各 35 个。复播时开启模糊，首遍为 34、9 个。F3 在影跳状态 118 暂停，F10 只提交 F118，暂停和单步均清掉模糊。第二局 4 倍速只画每批最后姿势。Home 重播后为 35、9 个。关闭组全部为 0。
- 另在火花、影跳和跑动仍可见的状态 29、116、156 按 Home。四段播放前缀分别为 18、105、145、44 步，均与记录逐拍吻合。每次第一拍显示状态 12，无残留，状态 26 恰有一次火花。
- 原有[优先点菜单脚本](../tools/GodotUiAcceptance/projectile_match_ui.py)的 3/1、1/3、1/1 三种配置录制 3,228 步，复播 6,456 步。三档 SHA-256 与[第二父](ROLLBACK_L8_PROJECTILE.md#实际-godot-菜单和训练)相同。两个改动优先点的错配样本均拒绝播放。

## 图像、预热与资源

Godot 4.7.2 .NET，Linux，Xvfb，Mesa llvmpipe。GL Compatibility 和 Vulkan Forward+ 各跑三组。使用与第一父相同的公开合成图集、几何测试波、既有 ember 测试配置，申请 640×360 窗口，读取 1280×720 视口。图形组与无头组三种模式分别独立启动。九份 `result.json` 及 594 张 PNG 分别与第一父的同后端同设置结果逐字节相同。

| 同一后端内对比 | GL | Vulkan |
| --- | ---: | ---: |
| 保持模糊缺省，关闭首招预热后 PNG 相同 | 99/99 | 99/99 |
| 两项模糊设为 100% 后 PNG 相同 | 78/99 | 78/99 |
| 变化的跑动帧和影跳帧 | 10、11 | 10、11 |
| 累计变化像素 | 48,796 | 49,099 |
| 越出采样范围或覆盖血条、底部帧数条 | 0 | 0 |

- 每组含 200 次提交、3 次暂停重画。出生抵消瞬间有一个火花、无残波，两席帧表均生效。反射后波形朝向改变，编号和余额保留，补发资格按当前归属计算。原本体与影跳离散残影保持。停步、受击无模糊，重开后无残留节点。穿过半透明训练面板时底色可变化，检查亮字与波不被涂改。观察点摘要均复现第一父的 `979d3ec10ba3df6f580e110fa34c143b82e165155e7154441ba64fc94b34a29e`。
- [原模糊专项](../tools/MotionBlur/README.md)另测缺项、全开、仅跑、仅跳、30% 和显式 0。六组无头逐拍记录与第一父逐字节相同，每组 240 输入、229 提交、0 丢步。可见样本分别为 0、118、11、107、118、0。GL 中英文设置页的 PNG 也分别与第一父一致，独立保存 70% 和 50% 后恢复默认。保留原无头 4 组接触、88 个帧表观察点和 11 个道具场景。
- 预热和合成图集只用于相应场景，回环的普通构建没有合成图集。图像测试验证预热不改变输出和预绘节点清理。本轮没有重新估计首次出招延迟或独立显存。

## 两进程回环

普通 Debug 项目，公开默认角色，缺省 manifest 时使用 28 帧受身、11 帧输入缓存。两份 Godot 进程各用独立用户目录。只连 `127.0.0.1`，来宾另开 `--net-witness`。延迟与丢包由原本地测试中继产生。下表均为修复版，按两端合计。事件重演帧按席、局、帧去重，预算按两端 `report.json` 的 `profile.updateMs` 计算。并发三组与其他云端工作共享四核配额。

| 并发场景 | 模糊 100% 的一方 | 回滚批 | 重演步 | 事件重演帧 | 预测姿势绘制调用 | 超过 1/60 秒的更新 |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 首局 F1134 起双向暂扣 950 ms | 主机 | 61 | 145 | 21 | 1,824 | 295/4,185 |
| burst 丢 6 包 | 来宾 | 93 | 216 | 26 | 3,031 | 232/4,182 |
| 普通 Boot 直连 | 均缺省 | 44 | 137 | 13 | 1,401 | 141/4,150 |

- 三组共 13,800 次确认、684 个事件，198 批重演 498 步，无重复提交。终局组首局 F1149 的哈希副本先到，两端均等可靠原件后才封局。两组带音频探针的场次每席实际创建命中 28、防御 6、KO 2 个音效节点，时序与确认记录一致。普通 Boot 组不安装该探针。
- 每组每席均有 2,300 个确认帧和 114 个事件。两局封局哈希 `2480D3AF64D7B6C7`、`94CEDB0CF3978D16`。修复前两组与修复后三组共十份 `frames.csv` 逐字节相同，LF SHA-256 为 `568d9816fd3171aa55f3bebc9b0e69cd51d9968c1b74502a3a91050821806d26`。每组都用同一份房间 Core DLL 离线重演。公开房间脚本没有触发预测 KO 撤销，这一项由前述双席场景和 Core 专项验证。
- 并发三组有 668/12,517 个更新超预算，峰值 901.5954 ms。
- 另在编译和其他门禁结束后单跑普通 Boot 缺省直连，未见 cgroup 节流。两端再确认 4,600 帧、228 个事件，28 批重演 41 步，含 5 个事件帧。两份确认 CSV、同程序集离线重演和联合门禁均复现上表结果。主机和来宾的 P99 更新耗时分别为 8.5597、10.6575 ms，仍有 22/4,572 次更新超预算，峰值 163.615 ms。**两种负载下都未通过硬预算**。这些更新耗时包含模拟、调度和确认等工作，不能单独量出模糊成本。

## 核心与历史

- 联合树与第二父的核心、测试项目及所链接工具源码均相同，核对 932 个源文件。按[第二父原筛选器](ROLLBACK_L8_PROJECTILE.md#复测方法)跑 Release，联合版 1,026/1,026，第二父 22+1,004 全过。按测试名和结果逐项相同，14 项接触组与回滚专项输出也相同。首次临时归档没有 `fd902324d49f0dffdced7578800fca804f4efe2c` 历史对象，两个 Q2 用例失败。提供该公开 Git 对象后同构建整组通过。
- 保持 wire 3、快照协议 2、D2/W8、60 Hz。另将同一离线检查程序分别绑定 `2fcb8e90`、第二父和联合树的 Release Core。以空场为起点，分别从两席构造普通、余 1 点、反射后余 2 点和反射后余 1 点的单波与双波。17 个无扩展状态的回滚值一致，34 份当前及历史写法快照逐字节相同，读回一致。两席可靠与冗余模式的 4 个 Hello 包也相同。仓库内固定旧向量和扩展反例见[原专项](../tests/BattleCore.Tests/RollbackContactTests.Projectile.cs)。
- L8 矩阵 22 场景、104,824 次检查、5,184 个事件、3,762 批回滚和 11,968 步重演。收招补发、反射、迟到防御两席互换共六场十二局，每席 1,688 个确认帧、280 个事件，两席共 40 批、248 步重演。等点波 F1–6 每拍出生抵消，编号推进到 13，F7 停止。旧波空值编码和收招末段都沿用第二父。源优先点仍需显式审核，限静态单击，动态或多次命中不在范围内。
- N 1,466 帧、N2 7,202 帧，效果开关各测一遍，六份回放输出与第一父逐字节相同。MechanicsRollback 16/16，768 确认帧、232 重演帧。Python 200 项中 193 通过，缺私有输入的 7 项跳过，名称、结果和原因与第一父相同。
- **已知缺口**。筛选器外另测 `Stage33Mode2WaveTests` 中名称含 Projectile 的四项，联合版和第二父都因缺少 `data/imported-characters/terry98-stage33-wave-r1/mode2.fighter.json` 失败。未跑全量 Core 或 K。普通 Debug、Release 构建通过，已有 CS8602、CS8600、CS0436 警告仍见于构建或测试。首次 Godot 导入仍见 `file_access_memory.cpp:101` 的 seek 错误，已导入副本的运行门禁通过。合成动作缺 `attack` 映射时用几何后备。未验证实体 GPU、显存、165 Hz 实屏、真实控制器、真实音频、私有包或跨机联机。未修改真实网络设置或发布包，未加入消散、AI 或灼烧滤镜开发。

## 复跑

Linux、.NET SDK 8.0.428、Python 3.12.14、Pillow、NumPy、Godot 4.7.2 .NET。设置 `GD` 为绝对路径，使用干净临时目录和本地显示环境。以下在 Bash 执行，图形驱动设置见[第一父的图形说明](../tools/ContactRender/README.md#复跑方法)。`official` 只用公开检出内容，`visual` 另加合成图集，切勿把后者拿去跑房间。

```bash
set -eu
export GD
out=$(mktemp -d)
mkdir "$out"/{official,visual}
git archive HEAD | tar -x -C "$out/official"
git archive HEAD | tar -x -C "$out/visual"
python3 -B tools/MotionBlur/fixture.py "$out/fixture"
cp -an "$out/fixture/data/." "$out/visual/data/"
(
  cd "$out/visual"
  dotnet build NewKOF.csproj -p:CustomAfterMicrosoftCommonTargets="$PWD/tools/ContactRender/Probe.targets"
  "$GD" --headless --path . --import --quit
  python3 -B tools/ContactRender/network.py "$GD" "$out/peers"
  for api in headless gl_compatibility forward_plus; do
    python3 -B tools/ContactRender/run.py "$GD" "$out/images" "$api" off on cold compare
  done
)
cd "$out/official"
dotnet build NewKOF.csproj
"$GD" --headless --path . --import --quit
for gate in projectile_match_motion projectile_match_ui; do
  python3 -B "tools/GodotUiAcceptance/$gate.py" --godot "$GD" --out "$out/$gate"
done
```

负向对照在 `visual` 的另一份副本中，只将 `scripts/Netplay/BattleScene.Network.cs` 替换成第二父的原文件，重新编译探针并换新目录执行 `network.py`。缺省应通过，开启应报 16 次 `confirmed blur on speculative pose`。旧训练问题的负向命令见第一父的图形说明。

回环测试继续使用上面的 `official`。用两个相邻空闲端口，`PORT` 为较小者。以下小脚本只为本地两个进程分配临时设置目录。每个场景需使用新目录。

```bash
cat > "$out/seat" <<'SH'
#!/bin/sh
set -eu
case " $* " in
  *" --net-role=host "*) role=host ;;
  *" --net-role=join "*) role=join ;;
  *) exit 1 ;;
esac
export HOME="$PROFILE/$role" XDG_DATA_HOME="$PROFILE/$role"
export XDG_CACHE_HOME="$HOME/cache" XDG_CONFIG_HOME="$HOME/config"
folder="$HOME/godot/app_userdata/NewKOF"
mkdir -p "$folder"
if [ "$role" = "$BLUR" ]; then
  echo '{"schemaVersion":1,"runBlurPercent":100,"hyperJumpBlurPercent":100}' > "$folder/settings.json"
fi
exec "$GD" "$@"
SH
chmod +x "$out/seat"
pair() {
  name=$1
  export PROFILE="$out/profile-$name" BLUR=$2
  shift 2
  python3 -B tools/rollback_l8_pair.py "$out/seat" "$PWD" "$out/$name" --port "$PORT" "$@"
  python3 -B tools/rollback_l8_audit.py "$out/$name" > "$out/$name.json"
}
pair terminal host --to both --frame 1134 --hold-ms 950 --sound-probe
pair burst join --profile burst --sound-probe
pair boot none --profile clean
# 结束其他并发任务后再取单独样本
pair quiet none --profile clean
```

Core 在原 Git 检出和第二父独立检出中按[第二父命令](ROLLBACK_L8_PROJECTILE.md#复测方法)生成 `joint.trx` 和 `base.trx`。保留 `NEWKOF_ROLLBACK_TRACE=1`。在 `official` 下执行以下检查。`OUT` 指向这两份 TRX 所在目录。离线读取使用同一份 Debug Core，详见[绑定方法](ROLLBACK_L8_RUN.md)。

```bash
python3 -B tools/rollback_contact_gate.py --projectiles --baseline "$OUT/base.trx" \
  --candidate "$OUT/joint.trx" --terminal "$out/terminal" "$out/burst" "$out/boot" "$out/quiet"
dll="$PWD/.godot/mono/temp/bin/Debug/NewKOF.BattleCore.dll"
dotnet build tools/RollbackHistory/RollbackHistory.csproj -c Release \
  -p:RollbackCore="$dll" -p:ArtifactsPath="$out/offline"
runner="$out/offline/bin/RollbackHistory/release"
cmp "$dll" "$runner/NewKOF.BattleCore.dll"
dotnet "$runner/RollbackHistory.dll" --no-manifest "$out"/{terminal,burst,boot,quiet}
```
