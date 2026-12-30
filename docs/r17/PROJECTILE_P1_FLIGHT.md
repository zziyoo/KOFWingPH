# 固定画面内的 P1 单击波

唯一产品父提交为 `e94c8ed0c61b7f5d1c333a8c74b4c7f12e586b9d`。在[单击优先点](PROJECTILE_SOURCE_PRIORITY.md)上逐条选择出生参考点和水平移除边界。**默认关闭**。本轮使用[新写的空白测试角色](../../tests/fixtures/generic-import/p1/)，没有读取五个私有原包。此前五个优先级配对候选仍只是静态线索，本轮没有确认其中任何一个可以导入。

## 复核依据

[官方 Ikemen GO](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0) 固定在 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。参考范围仅限这个版本，不外推到 Wing 或闭源 MUGEN。采用[独立构建工具](https://github.com/zziyoo/KOFWingPH/tree/3b48549f6352baf0e5c296e24c96aa5cc42cbd2c/tools/PublicNative)的空白界面、初始化及原生时钟。测试只引入新包内探针，不合并工具分支，不执行历史采集器。

[脚本](../../tests/ProjectileInteractions/reference_p1.py)在临时目录把同一份公开指令、攻击状态及 AIR 交给引擎，另提供最小待机、受击和空白特效。实际执行加载、编译、回放输入、`sys.action()` 和 `sys.cueDraw()`。每局单独进程，采样点在 action 之后、cueDraw 之前。未调用 GPU 或音频后端。没有注入碰撞、接触标志或伤害。Core 用相同公开攻击状态及 AIR，经真实导入 CLI 和 v2 加载器执行，待机受击框由测试策略明确给出。

| 复核项 | SHA-256 |
|---|---|
| Q74 固定的 98 个原始 Git 文件 | `a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb` |
| Debian 开发依赖清单 | `a2b652975b2ac28dea3e3e41a926c31a704a27c7366f56a56b1dcd8f1c330709` |
| 拼入固定初始化函数后的 Go 测试 | `b6ca366ba18c1c848d1a3ccd91ec36390fa8092748169d3b93c8d30aff3ab8b1` |
| 基准 CNS 和 AIR 的审核摘要 | `a392689839b28d444381b127cc0b171821ea011081a17723b0d7417aebe14aa8` |

工作树清单仍为 `6c8a3a28a73f1b2fc3c936e6c830cb4540df8ba1716b71b4de92da38a8753ffa`，唯一差别仍为 `data/common.cmd` 的 151 处检出换行。只导出固定 Git 字节，编译前后重新校验。Go 1.27.0 的 17 个对照分别从左右席运行，34 次通过。

## 双席结果

把按键拍记为 F0，原生测试中它是第 5 拍，Godot 审计中为逻辑帧 19。演员起点左右各距中心 40，坐标系 320×240，屏幕含留边与相机极限分别实测为 ±160。主表以左向右为例，反向时 X 和世界速度同时变号。

| 条件 | 原生观测和 Core 对照 |
|---|---|
| P1，偏移 (16, −60)，水平速度 8 | F5 出生。原生速度为零的单独对照停在 X = −24。正常速度的首个碰撞位置为 X = −16。Core 首样本位置相同，向上的 Y 为 60。省略 postype 和 projhitanim 的原生对照仍按 P1 和 −1 执行。P2 对照首拍在 X = 32 命中，拒绝导入。 |
| 贴边与相隔一个单位 | 波前距中心 14，对手近边 X = 30。F9 波心到 16 时恰好命中，偏移改为 15 后推迟到 F10。只在新策略的飞行道具时间段设置 `contactOnEdge=true`。 |
| 命中与特效 | F9 原生状态为 ProjHit，次数和 NumProj 已为 0，F10 清理。伤害 40 在 F9 挂账、F10 将生命从 1000 扣至 960，Core 在 F9 结算并保留已接触实体到 F10 移除。默认火花编号为 2，防御火花字段为 40。装入空白公共动作 2 后命中可见 Explod 2，`sparkno=-1` 对照没有该效果，命中仍成立。未模拟实际火花图像或防御表现。 |
| 清理动画 | `projhitanim=-1` 且未写移除与抵消动作时三者都是 −1。改为三拍空白动作 301 后三者同为 301，已失活的命中实体延至 F13 才清理。新策略拒绝这类延迟。 |
| 出生抵消 | F5 同时发射，双方 Clsn2 前沿正好相触。等点双方当拍失活，原生 ProjCancel 槽位到 F6 才清，Core 当拍移除。2 对 1 时强侧剩 1 点，仍能在 F9 命中一次。抵消本身没有伤害。 |
| 有限寿命 | 寿命 4 时 F5 到 F8 可碰撞，F9 已移除。寿命 5 时 F9 最后一拍可命中。原生采样已扣当拍寿命，Core 的出生快照保留完整寿命。按可作用的帧比较。 |
| 缺省与显式边界 | 抬高至 Y = −120 避免命中。缺省和显式 40/40 均为 F32 到 200，F33 到 208，F34 消失。24/24 则为 F30 到 184，F31 到 192，F32 消失。原生只改一个边界为 24 的两个对照也在 F32 消失，另一个字段仍为 40，不能据此合并两个独立参数。 |
| 出生已越界 | 偏移 241 使移动前的 X 为 201，原生 F5 不留下实体。Core 从下一拍才查越界，因此限制绝对水平偏移不超过已审核的边界余量，保证任一墙边出生都在允许域内。 |

依据包括原生[参考点和初值](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L8740-L8766)、[动画回落](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L8991-L9001)、[出生](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7886-L7899)、[边界与移动](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L2715-L2918)、[接触与计时](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L3171-L3229)和[独立火花逻辑](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11257-L11358)。

## 如何启用

按[完整示例](../../tests/fixtures/generic-import/p1/policy.json)更新已审核的 `projectileInteractions.projectiles[]`。每项仍校验状态、正整数 projId、动画和源摘要。`prioritySource=ikemenSingleHit`、`clashBoxSource=airClsn2`、`flightSource=ikemenP1` 缺一不可。对撞开启，反射和普通打击销毁关闭。只能选择以下一种边界来源。

- `edgeBoundSource=ikemenDefault40` 要求源中三个水平边界字段都未写。
- `edgeBoundSource=matchedFixedBounds` 要求 `projedgebound` 和 `projstagebound` 均为 0 到 160 的相同整数字面量。两个模式都拒绝旧 `edgebound` 与原生字段混用。

[导入器](../../tools/MugenImporter/mugen_importer/projectile_interactions.py)在原始审核记录中区分明写与省略的 P1、−1，记录引擎版本、所选余量、贴边判定和坐标前提。未改变全局字段白名单、运行时数据版本、Core 或存档协议。旧策略仍走旧逻辑。静态库存沿用原分类，需另查策略审核结果。编译成功仍为 `releaseAccepted=false`。

- 只接受静止站立攻击状态、`physics=N`、明写零初速、单一波和有限 AIR。入口须从 −1 用命令、ctrl 和站立条件直接触发。拒绝错位状态头、跨节控制器、自动转入、移动、混合本体打击、变量条件、数量门和未经证明的目标转移。整个审核角色不能有 countSource，命中后两边的数量观察阶段不同。
- 水平速度为 1 到 64 的整数字面量，垂直速度为 0。偏移为整数，Y 限 −240 到 1。出生点只接受 P1 或省略，命中动画只接受 −1 或省略。拒绝多次命中、延迟移除动画、改写高度和深度、动态参数及显式火花控制。继续要求独立匹配的单个 Clsn2、有限寿命和攻击方零停顿。角色容量仍取作者的 `projectileMaxAlive`。
- 固定画面与场地重合是使用前提。含 DEF 时检查可用的坐标信息，裸源导入依赖作者审核。导入器无法约束后续运行时摄像机。没有证明滚屏、变焦、非单位缩放、同拍推挤或转身、任意停顿和并发连发的原生等价性。Core 的容量、反制、结算与快照仍按 NewKOF 规则。新模式只验证遇到显式 Reflect 窗口不会改主。旧可反射配置继续单独验证，不推断原作反射或其他反制都相同。

## 复跑

Linux amd64 云端环境依赖和 Go 引导版本见[固定工具说明](https://github.com/zziyoo/KOFWingPH/blob/3b48549f6352baf0e5c296e24c96aa5cc42cbd2c/tools/PublicNative/README.md)。准备能启动 Go 1.27 的 `go`，从本候选仓库根目录执行。工具导出目录和编译目录必须分开。

```bash
set -eu
umask 077
work=$(mktemp -d /tmp/p1-check.XXXXXXXX)
ref=3b48549f6352baf0e5c296e24c96aa5cc42cbd2c
rev=5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0
git fetch --no-tags origin "$ref"
mkdir "$work/ref"
git archive "$ref" tools/PublicNative | tar -x -C "$work/ref"
native="$work/ref/tools/PublicNative"
git init -q "$work/engine"
git -C "$work/engine" fetch --depth=1 --no-tags https://github.com/ikemen-engine/Ikemen-GO.git "$rev"
git -C "$work/engine" -c core.autocrlf=false checkout --detach "$rev"
python3 -B "$native/linux_deps.py" "$work/deps"
python3 -B tests/ProjectileInteractions/reference_p1.py \
  --engine "$work/engine" --public-native "$native" --go "$(command -v go)" \
  --cache "$work/cache" --sysroot "$work/deps" --work "$work/build"
git -C "$work/engine" status --short
```

新测试角色使用不带图像的 AIR 和空白动作。导入结果仅写到临时目录。运行 [Godot 入口测试](../../tests/ProjectileInteractions/import_duel.py) 时，`GODOT` 指向 Godot .NET 可执行文件，`GAME` 是已完成资源导入和 C# 构建的工程目录。

```bash
fixture=tests/fixtures/generic-import/p1
PYTHONPATH=tools/MugenImporter python3 -B -m mugen_importer.combat \
  --source "$fixture/shot.cns" --air "$fixture/shot.air" --policy "$fixture/policy.json" \
  --fighter-id Probe --visual-id probe --output "$work/out"
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_source_ir test_expressions test_air test_def_state_precedence test_air_equivalent_first_definition \
  test_batch_import_audit test_projectile_interactions test_projectile_audit test_projectile_timing \
  test_projectile_counts test_projectile_count_history test_projectile_priority test_priority_contact_integration \
  test_projectile_p1 test_combat test_command_shot_source
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~SourceProjectile|FullyQualifiedName~ProjectileImportContractTests|FullyQualifiedName~ProjectileCountTests|FullyQualifiedName~ContactProjectileIntegrationTests|FullyQualifiedName~ProjectileMatchReplayTests|FullyQualifiedName~ProjectileReflectClashTests|FullyQualifiedName~ProjectileTimelineTests|FullyQualifiedName~R17ProjectileInteractionTests|FullyQualifiedName~ProjectileDebugBoxTests|FullyQualifiedName~ProjectileTests'
dotnet run --project tests/MechanicsRollback -c Release
python3 -B tests/ProjectileInteractions/import_duel.py --binary "$GODOT" --project "$GAME"
```

## 云端门禁

- 最初 7 个导入正例在父版本上被未知策略键拒绝。随后又发现 15 个入口条件、执行节和常量表达式反例仍可误入。收紧仅适用于新策略。[Python 检查](../../tools/MugenImporter/tests/test_projectile_p1.py)包含合成 ZIP 的成功与拒绝，16 个模块共 131 通过，5 个依赖未配置的私有 D11 输入而跳过。旧普通及审核两种导入目录与父版本逐字节相同。
- [Core 双席测试](../../tests/BattleCore.Tests/SourceProjectileP1Tests.cs)9 组通过，含预测单发后补入对手发射、出生前后恢复、事件、接触框、锚点与快照字节比对。上述 Core 专项共 231 通过。`MechanicsRollback` 16 项通过，确认 768 帧、重演 232 帧。
- Godot 4.7.2 .NET 无头入口使用父提交未改动的游戏程序和本候选的导入结果。33 场实际键盘脚本、66 次 CLI，含 9 场新场景。原 24 场的 72 行结果与独立父版本基线逐字节相同，涵盖旧反射倍率、反射后到期、计数和对撞。没有验证画面、音频、网络对局或玩家设备。
- 历史 `CombatReplay` 和 `CombatReplayN2` 分别切换演出时钟，两组输出均与各自的关闭版本及之前的单击优先点阶段留存输出逐字节一致。前者 SHA-256 为 `90848509c9ad025e86f1398b612bf0a824d637009c6dac5239bf3ef3862625b5`，后者 7,202 帧、356 事件，SHA-256 为 `4af9fe3433b6e8bb8bae7dd8f0dbe6a5ea56820c4e1ed519a475e6cb2333c538`。本轮未重跑联机确认分支。
- 完整 Core 共 7,354 项，7,228 通过、26 跳过、100 失败。失败涉及 8 份缺失的历史 JSON。按用例名、结果、所缺文件和重复次数比对，较父版本新增 9 项通过，其他一致。没有把整套标为通过。
- 父版本对照使用独立 Git 导出。首次干净导出缺少忽略目录中的公开 R19F 测试图，导致 1,021 项失败。给父版本和候选提供相同的本地合成测试图后，父版本 7,204 通过、115 失败、26 跳过。其中 15 项只因导出目录没有 Git 对象库失败。对原父版本构建提供只读 Git 历史，重跑涉及的 4 个类，23 通过、1 跳过，确认这 15 项均通过。校正后的父版本为 7,219 通过、100 失败、26 跳过。没有提交测试图、二进制文件或逐帧记录。
