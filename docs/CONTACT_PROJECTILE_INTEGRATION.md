# 本体命中锁、飞行道具与训练帧表联合验收

本次用公开示例和合成动作复现跨系统结算。角色和名单保持原样。运行时改动全部来自两个已验证的父版本，后续增量只有测试、可选探针和本文。

本文的合并核对和统计对应 `68bb1f4`。继续接入源优先点后的帧表修复、录放与迟到输入测试见[单击优先点联合验收](r17/PROJECTILE_PRIORITY_CONTACT.md)。

## 合并范围

| 对象 | 提交 |
| --- | --- |
| 共同祖先 | `2899adfc1c8d65d650cfbfb76583beedf6853039` |
| 第一父，接触组和训练帧表 | `d29627020ce9a64a9f970f87159e8864f3104a43` |
| 第二父，反射、碰撞框、发射时钟和数量条件 | `7e2c0649645a929988cf1d965d4162ea1e84befc` |

从共同祖先到两父分别变更 159、40 个文件。自动合并无冲突。逐项审阅以下 8 个重叠文件，然后分别把一条链相对祖先的补丁应用到另一父的临时索引。两个方向与 `git merge-tree --write-tree` 生成的纯合并树均为 `23a7c1be9261e5e34bb48298451d4ce44b097c15`。联合提交在这棵树上增加验收文件。回放工具只合入父版本已有的旧编码保护。

| 文件 | 核对内容 |
| --- | --- |
| `FighterDataDtos.cs`、`FighterDataLoader.cs`、`FighterAuthoringView.cs` | schema、锁组与段号，独立碰撞框、反射倍率、来源 ID 与发射条件可同时读取和检查 |
| `ProjectileDefinition.cs` | 保留道具自己的触发规则，拒绝把本体段号放到道具上 |
| `BattleSimulation.cs` | 分开对人接触历史、道具归属、对波几何、场上数量和实际发射。收招重试只在发射循环生效 |
| `BattleState.cs`、`ReplayV29.cs` | 快照保留每席分段历史及反射状态，旧编码拒绝无法表达的扩展 |
| `combat.py` | 已审核道具的时钟和数量条件保留，超限 HitDef 仍在源行报错 |

在本候选提交运行以下命令，可核对两父及纯合并树之上的 9 个验收文件。最后一项检查要求正式代码和游戏数据与纯合并树完全一致。

```sh
candidate=68bb1f4501afeac3fe59abea9a4a6279f105f9c5
git show -s --format='%P' "$candidate"
merged=$(git merge-tree --write-tree "$candidate^1" "$candidate^2")
git diff --name-only "$merged" "$candidate"
git diff --exit-code "$merged" "$candidate" -- core scripts data scenes
```

## 可复现的场景

[战斗测试](../tests/BattleCore.Tests/ContactProjectileIntegrationTests.cs) 将[合成发射和反射动作](../tests/fixtures/contact-projectile/actions.json) 加入 [v2](examples/ContactGroupExample.fighter.json) 或 [v3](examples/SegmentedStrike.fighter.json) 内存副本。按双席方向镜像，从 ±30、各 1000 HP 开始。F0 重拳发波，F4、F5 下，F6 前，F7 前加轻拳发动本体。逻辑帧从 0 起算，输入经 `RoundInputBuffer` 和 `MatchSession.Advance` 提交。以下数值仅适用于测试配置。

| 输入或配置 | 预期结算及观察 |
| --- | --- |
| 对齐本体与波，F10 未防 | 先本体 11 再波 30，剩 959。第 1 段已用且整招命中锁生效。同组后续几何交叠不再扣血 |
| 开启该波的跟随防御，F10 只防一拍 | 本体和波分别削 2、3，剩 995。F13 显示第 1 段已用，F19 第 2 段命中 17，剩 978。F28 第 3 段有交叠但已锁 |
| 持续防御 | F10、19、28 各用一段，波削血一次，剩 991。段掩码为 7，命中组掩码为 0 |
| 首段空挥，波单独命中 | 首段仍可用，波不写本体段历史。F17 第 2 段命中 |
| 两个道具同帧生成 | 同一目标同帧只结算一个波，本体另算。另一个波 F11 仍可接触。改成同一来源 ID 后，`SameId` 阻止第二个生成 |
| 双方同时发波，`SameIdUntilExit` | F1、3、5 实际发射时两席均显示生效，F2、4、6 仅扩展碰撞框重叠即抵消。离开发射招式后停止重试 |
| v2 反射 v3 | F7 反射并按 1.5 倍打断原施放者，实扣 45。仅上移伤害框后，波持续飞行，反射新归属与本体接触历史共存。F35 双方再发，只有原施放者能生成新波 |
| 对人已锁，防守方 F15 发波 | F19 本体攻击框仍可破坏明确配置为可破坏的波。帧表显示对人已锁，无新接触。关闭可破坏后，波继续飞行并扣 30 |
| F10 预测本体和波均命中，后补防御 | 以 F9 帧后检查点分两次替换 F10 单帧和 F10 至 F28 的预测。两次都在原帧表中撤销旧锁，恢复 F19 命中资格 |

当前帧表按已提交状态显示对当前对手的资格。飞行道具标记跟随当前归属，判定参数从原定义读取。接触格和已锁文字可在同一拍出现。[训练说明](CONTACT_GROUPS.md#在训练帧表检查接触资格) 描述暂停与单步。反射或对波抵消不会替本体消耗接触段。

[作者配置](CONTACT_GROUPS.md) 可以在一个角色中用不同招式分别定义 HitOnly 本体和道具。单个招式同时带本体攻击和飞行道具时，v3 需要显式 `HitOrBlock`，并去掉非零段号。道具基础攻击和时间轴均不能设置本体段号。数量条件见[来源计数](r17/PROJECTILE_SOURCE_COUNT.md)，触发与寿命见[发射时钟](r17/PROJECTILE_SOURCE_TIMING.md)。

[导入门禁](../tools/MugenImporter/tests/test_contact_projectile_integration.py) 通过真实 CLI 同时导入带 `SameId` 的第 9 号来源和 31 个 HitDef。第 32 个 HitDef 在第二父单独运行时被错误接受，联合版本保留第一父的检查，拒绝整次导入并指向第 32 个 HitDef 的源行。只留下报告，未产生角色、绑定或悬空的道具链接。

## 快照与回放

从实际提交帧写入并读回两种检查点编码，继续模拟并逐帧比较事件、锚点、接触框、检查点字节和双席帧表的阶段、标记与段资格。截断历史后，连续段长从新起点计算。带反射倍率和有效段历史的状态会被 v29 投影拒绝。

F10 只防一拍的 P1 样例固定比较 40 个连续帧后检查点拼接的 SHA-256。旧配置删去 `sourceProjectileId`、`spawnWhenEmpty`、`clashHitbox`、`maxReflections` 和 `reflectionDamageMultiplier`。本场无反射、无对波、无二次发射，单加这些可选字段不改变帧结果。

| 作者配置 | 记录来源 | F39 对方 HP | SHA-256 |
| --- | --- | --- | --- |
| v2 缺省锁 | 共同祖先、两个父版本，含第二父可选字段对照 | 995 | `4B4D5C964D4C8DDD030B7089CFC246A1444BF096EF18367997F4541336A8F61E` |
| v3 缺省锁 | 第一父 | 978 | `CF8DED74468E8A258054ABBC8403712F73B87BEEC4B5365C0F86D0D95D5E0101` |

## 复跑

在独立源码检出目录运行，使用 .NET 8、Python 3.11 以上和 Godot 4.7.2 .NET。设 `GD` 为 Godot 可执行文件的绝对路径。探针只在显式导入 `Probe.targets` 时编译。正常游戏项目保持原来的编译范围。

```sh
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~ContactProjectileIntegrationTests
PYTHONPATH=tools/MugenImporter python3 -B -m unittest discover \
  -s tools/MugenImporter/tests -p test_contact_projectile_integration.py -v
dotnet build NewKOF.csproj -c Debug -p:CustomAfterMicrosoftCommonTargets="$PWD/tools/ContactGroup/Probe.targets"
"$GD" --headless --path . --import
for scene in ContactGroupProbe TrainingContactProbe ProjectileContactProbe
do
  "$GD" --headless --path . --audio-driver Dummy --quit-after 120 "res://tools/ContactGroup/$scene.tscn"
done
python3 tests/ProjectileInteractions/godot_duel.py --binary "$GD" --project .
python3 tests/ProjectileInteractions/import_duel.py --binary "$GD" --project .
out=$(mktemp -d)
python3 tools/GodotUiAcceptance/training_strips.py --godot "$GD" --out "$out/strips"
python3 tools/GodotUiAcceptance/training_replay.py --godot "$GD" --out "$out/replay"
cmp "$out/replay/snapshot-pairs.csv" docs/task5-training/results/replay.csv
dotnet run -c Release --project tests/MechanicsRollback
dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=core.trx'
```

联合场景成功标记为 `PROJECTILE_CONTACT_PASS`。在第一父单独运行 `training_strips.py` 后，可在联合版追加 `--reference` 加前次 `engine.log` 的路径，逐帧核对实战输入、事件和状态摘要。`training_replay.py` 可用 `--compare` 指向第一父的对应输出目录。[训练帧表测试](CONTACT_GROUPS.md#重现实验) 包含软渲染窗口复跑方式。

历史回放按 [N、N2 和 K 说明](r17/PROJECTILE_REFLECT_CLASH.md#历史回放) 运行。离线 N2 使用的 [Protocol 工程](../tools/O2Replay/Protocol/Protocol.csproj) 还要从同一个 L2 提交引用 `BattleCheckpoint.cs`。先准备两个文件，确保本地 Git 已有该提交。

```sh
L2ROOT=$(mktemp -d)
git archive 338caaad3128935817ea2b2597fe750ad1aa7d56 \
  core/BattleCore/Netplay/TerryDemo.cs core/BattleCore/State/BattleCheckpoint.cs | tar -x -C "$L2ROOT"
```

## 云端结果

- 联合 Core 30/30，导入 CLI 2/2。两父专项加联合 Core 共 653 项，649 通过，4 项缺少 `terry98-stage33-wave-r1/mode2.fighter.json`。原有 Python 专项 188 项中 181 通过，7 项缺少私人输入而跳过。
- 对照两父和共同祖先，复核 19 份 v2 再导入输出，结果均与联合版一致。当前适配输入与存档直接相符 11 份，另 8 份已有推挤或波结束动画差异。用原记录对应的 `fd902324` 两份适配输入复跑后 19/19 与存档相符。
- N 两路 1,466 帧、N2 两路 7,202 帧分别逐字节相同。N2 的 356 个事件、6 次 KO、120 个姿势采样和 K 的 9 人 162 局 316,087 帧均匹配历史摘要。N2 检查点按 Linux LF 匹配，转为 CRLF 后与 Windows 记录相同。MechanicsRollback 16/16，768 个确认帧、232 个重演帧。
- Godot 无头联合场景 6 局，各 36 帧，两席均无丢步。检查中英文资格标签、HUD 排除削血后的 17 点命中和最后一次实测帧差。已有接触组 4 种配置、训练帧表 88 个观察点、Boot 道具 8 局和 CLI 导入后 Boot 21 局通过。Xvfb 与 llvmpipe 下，原训练控件场景的 54 张裁图和第一父逐字节一致。
- Boot 训练入口三种布局 1,858 个逻辑提交、104 行菜单与帧表记录均与第一父一致，含 9 次手动单步。另跑默认、Mode 2、RB2 三组训练录放，共 2,445 个逻辑提交与第一父一致，1,575 对快照生成的 CSV 和存档相同。

完整 Core 使用与[历史基线](r17/PROJECTILE_REFLECT_CLASH.md#全量-core-的已知缺口)相同的公开测试依赖。比较 TRX 中的测试名、结论与缺失文件相对路径，保留重复项。下表前两行沿用同一云端的既有记录，后两行均已完整执行。

| 版本 | 总数 | 通过 | 失败 | 跳过 |
| --- | ---: | ---: | ---: | ---: |
| 共同祖先 | 7,058 | 6,932 | 100 | 26 |
| 第一父 | 7,220 | 7,094 | 100 | 26 |
| 纯合并树 | 7,282 | 7,156 | 100 | 26 |
| 含联合门禁 | 7,312 | 7,186 | 100 | 26 |

三次对照都没有缺失的原记录，新增项全部通过。100 项失败依赖缺少的 8 个 Terry 文件，涉及 MVP-D、Stage32 和 Stage33。26 项跳过依赖私有编译数据。未运行原作、私有完整人物、实体显卡或在线联机测试。未接入完整比赛回放开发分支及新增的道具优先级任务，未改正式包。
