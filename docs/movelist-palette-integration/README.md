# I2 · 训练与配色联合验收

候选分支 `audit/movelist-palette-integration` 的代码提交为 `e7c48347b41be8ace14ad25a4d8a2c517c1dd97e`。从 I 的 `80397bea65c0032cf7d1b7b5d437b3c3360a8da8` 直接建立，按 J 报告顺序择取至 `610bcbc58d6fd9c1fa567840cb9806129accc2f7`。没有合并 main、H2、K2 或 L/M。沿用原历史测试和 I 的基准快照，未修改战斗内核和角色包。

| J 原提交 | 本分支 | 范围 |
| --- | --- | --- |
| b8328f2 | 4b22b7e | 源索引与色表描述 |
| ab90a67 | 55325ff | 配色校验与渲染 |
| 0ba5181 | 05c337a | 编辑页和双语文本 |
| 0a79f11 | 4137f02 | 选人、开战及队员交接 |
| f6df049 | 571c924 | 主菜单独立入口 |
| 069e4a6 | 3e2a2e7 | J 验收工具 |
| 610bcbc | cc5f578 | J 说明与测试报告 |

## 集成处理

- 主菜单保留双人、人机、组队、练习、设置的原顺序，配色编辑位于退出之前。自动导航按菜单 ID 查找目标。选中箭头与文字分列，选人卡片加宽以完整显示英文形态名。
- 编辑页独立消费输入，进入和离开时清理按住的方向。未改动草稿时按 Esc 会立即离开，现先消费事件再移除页面，修复离开后访问视口的异常。
- 练习中的手柄 A 一次只确认当前席位。P1 确认后可为假人换色。菜单中的 B 返回，实战中的攻击键不再触发同键菜单返回。换色只对选人和编队生效，两个换色方向同时按下互相抵消。
- 开战前按席位和队员绑定配色。重置和教学复用本局配色，返回选人保留选择，返回主菜单清空当局选择。八个配色存档栏和八个训练录制栏有各自的生命周期。

## 回归结果

使用 Windows、Godot 4.7.2 .NET、独立用户目录与真实 Godot 输入事件。键盘、鼠标和模拟手柄均有覆盖。候选 Windows x86_64 Release 导出到独立目录，未写入正式包。详见[总表和导出文件 SHA-256](results/summary.json)。

| 范围 | 结果 |
| --- | --- |
| 构建与单元测试 | 普通构建 0 警告、0 错误。BattleCore 4,502/4,502 对应 I，配色数据 28/28、源索引发现 9/9 对应 J，测试名称与结果一致。历史依赖使用同一组 10 份已有本地 JSON 并核对 SHA-256。 |
| I 历史逻辑帧 | 将原四组连续、逐帧运行与 [I 基准 CSV](../movelist-training/results/snapshot-pairs.csv) 每行比对。导出包再用 P1 配色 02 和假人配色 08 重放逐帧路径。740/740 组的有效输入、事件顺序及快照哈希一致，其中手动推进 520 次。 |
| J 历史战斗像素 | [逐帧 RGB 对照](results/pixels.csv)覆盖 7 组各 30 帧，含历史参考组 30 帧和候选 180 帧。全画面 210/210 与历史 J 对应帧相同。原配对原基线 30/30 不变，身体、能量波、组合分别仅替换 2、7、9 对颜色。只改 P2 特效且未发招的 30 帧均不变。 |
| 编辑器及渲染 | [编辑器](results/editor.json)验证命名、保存、复制、重启、删除、撤销重做、导入导出和拒绝非法色值。两套资源 912 个精灵、13,876,904 个像素。Vulkan Forward+ 及 OpenGL Compatibility 渲染探针均通过。 |
| 联合训练 | [源码及导出包](results/joint.json)各两次启动、四场训练。默认、模式 2、RB2 都实际作为 P1 和假人。每轮 12 组能量波验证各自七级特效色。教学和重置后原 80 帧录制保留，重新选人后新会话的录制清空，配色存档哈希不变。默认特瑞三课可用，其他形态安全显示暂无课程。 |
| 录制与逐帧 | [八栏](results/slots.json)分别录制 1 至 8 帧，轮换读回，累计 36 次单步录制和 9 次循环回放单步。恢复运行后逻辑帧继续增长。[原 36 个录制检查点及换边](results/recordings.json)、[帧数条与判定框](results/i-training_transport.json)均通过。 |
| 菜单及组队 | 中文和英文各测 1280×720、1920×1080、960×540。每轮测量主菜单、选人和组队共 248 个可见标签。核对编辑页、返回、方向长按、A/B 及 LB/RB 复用。3v3 六席按 02/08、08/02、原配/原配完成两次超时交接，7 张截图与历史 J 相同。 |
| 历史 UI | [21 项设置](results/settings.json)、[出招表](results/i-move_table.json)、[教学](results/i-lesson_smoke.json)、[R17 六场景](results/i-r17.json)和 [R18F](results/i-rb2.json)通过。导出包 R15 的 15 个场景通过，运行时仅追加最小化、关闭垂直同步和 Dummy 音频参数，保留断言。 |

## 差异和复验边界

- 额外对照源码 Debug 与导出 Release 的 122 张同场景训练截图。116 张全图相同，6 张各有 1 个像素的 RGB 通道值相差 1，出现在两处坐标。未确定该微差的具体成因。逐图坐标和通道差值见总表。上述 J 战斗对照没有使用容差。
- 与 J 的非战斗截图相比，主菜单与选人卡片布局发生预期变化。另有一张 HSV 编辑图仅悬停边框有变化。共享图集训练场保留了 I 的训练 HUD。原历史图及原测试未重写。
- 无窗口训练设置测试曾在选图时报告 Godot 虚拟渲染器纹理初始化错误。原命令未改动复测通过，导出包 R15 也通过。首次资源导入出现与 J 初次导入相同的文件读取诊断，最终导出日志无错误。配色非法输入测试会记录预期的 Invalid RGB 警告。
- 只验证当前公开的特瑞三形态及 I、J 已定义的范围。未实际接入物理手柄。历史文件和外部素材均留在各自工作目录。

## 实机截图

下方是原始 PNG 选图。完整本地影集含 32 个分组、691 张图，可按逻辑帧比较不同配色。见[全图清单与哈希](results/captures.csv)。

| 入口与选人 | 训练与配色 |
| --- | --- |
| ![主菜单](screenshots/main.png) | ![编辑页](screenshots/editor.png) |
| ![1080p 特效页](screenshots/effects-1080.png) | ![540p 英文选人](screenshots/english-540.png) |
| ![P1 确认后选假人](screenshots/select.png) | ![同角色镜像](screenshots/mirror.png) |
| ![P1 发波](screenshots/p1-wave.png) | ![假人录制中发波](screenshots/dummy-wave.png) |
| ![教学示范](screenshots/demo.png) | ![教学重试](screenshots/retry.png) |
| ![返回选人](screenshots/reselect.png) | ![重启回放](screenshots/restart.png) |
| ![共用图集](screenshots/shared.png) | ![暂无课程](screenshots/empty.png) |
| ![八个录制栏](screenshots/slots.png) | ![单步与判定框](screenshots/single-step.png) |
| ![P1 出招表](screenshots/moves.png) | ![假人出招表](screenshots/dummy-1080.png) |
| ![3v3 选人](screenshots/team.png) | ![首战](screenshots/round1.png) |
| ![第二战](screenshots/round2.png) | ![第三战](screenshots/round3.png) |

另见 [RB2 五段发射](screenshots/rb2.png)、[保存配色](screenshots/palette-saved.png)及[重启载入](screenshots/palette-reload.png)。

## 复测入口

先按 [I](../MOVELIST_TRAINING_UI.md) 和 [J](../CHARACTER_PALETTE_EDITOR.md) 文档准备资源、构建并执行原始用例。以下命令的 `$gd` 指向 Godot Mono 控制台程序，`$out` 应为全新独立目录。联合脚本只向隔离的用户目录写入测试存档。

```powershell
$out = "D:/KOF-I2/recheck"
New-Item -ItemType Directory -Path "$out/export" -Force
$exe = "$out/export/NewKOF.exe"
& $gd --headless --path . --export-release "Windows Desktop" $exe
$tests = "tools/GodotUiAcceptance"
python -X utf8 "$tests/frame_step.py" --godot $gd --vulkan --out "$out/frames"
python -X utf8 "$tests/palette_snapshots.py" --logs "$out/frames" --exe $exe --out "$out/compared"
foreach ($language in "zh_CN","en") {
    python -X utf8 "$tests/palette_menu.py" --godot $gd --language $language --out "$out/$language"
}
python -X utf8 "$tests/palette_menu.py" --exe $exe --out "$out/pack-menu" --sizes 1280x720
python -X utf8 "$tests/palette_training.py" --godot $gd --out "$out/source"
python -X utf8 "$tests/palette_training.py" --exe $exe --out "$out/package"
python -X utf8 "$tests/palette_slots.py" --exe $exe --out "$out/slots"
```
