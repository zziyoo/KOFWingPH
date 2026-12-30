# 单击波的有效计数和下一拍再发射

唯一父提交 `e4388ae1fc56e046f2f08600d8ac264fa09adbce`。仅处理站立静止、本人 P1 参考点、固定画面的一种根角色发射控制器。新的 `countSource` 默认关闭。[旧的帧初实体策略](PROJECTILE_SOURCE_COUNT.md)、[有限消散策略](PROJECTILE_REMOVAL_ANIMATIONS.md)及[录像与回滚](../ROLLBACK_L8_PROJECTILE_REMOVAL.md)各自保持原语义。

## 四个观测时点

在官方 [Ikemen GO 5dac5ca](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0) 上，以两个原创空白角色在固定画面 ±40 起步。F0 指输入命令的原生第 5 拍。对每个样本实际运行带 `VarSet` 读数的脚本和删去观察器的脚本，要求除专用寄存器之外的采样逐拍相同。

1. 在根角色 `-1` 命令控制器前读取 `NumProj`、`NumProjID(9)` 及 `NumProjID(10)`。本次无全局发射时，首拍全为零，后续等于本人前一拍碰撞处理后的计数。
2. 在正状态 200 的发射控制器前读同三个触发器。单控制器时这一步与 `-1` 一致。同拍有其他发射者或前序控制器时必须重新判断归属、ID 和执行顺序。
3. 紧跟发射控制器再读一次，新建后立刻可见，尚未发生本拍抵消和命中。正状态只在它实际执行的帧取值。退出拍之后不沿用寄存器旧值。
4. [控制器执行后](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2902-L2925)，到期和越界在 update 阶段处理，随后相撞和接触结算。探针读实际槽、判定状态、动作、计数、接触时钟、生命及能量。[数量查询](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7977-L8007)按所属根角色及可选 ID 筛选 `ProjActive`。槽数、剩余可命中次数和正在显示的动画各有独立含义。

下表为双席、两种数量判断的一致观察。计数三列依次为 `-1` 与正状态发射前、发射后、整拍处理后。

| 路径 | 相对命令帧 | 前 | 后 | 整拍后 | 下一步 |
|---|---:|---:|---:|---:|---|
| 同帧出生抵消 | 5 到 16 每拍 | 0 | 1 | 0 | 下一拍可再发，旧 300 后接 303，连续抵消时每人同时看到 3 个物理槽 |
| 普通命中、寿命 5 最后一拍命中、防御 | 9、14 | 1 | 1 | 0 | 接触后下一拍可用原编号重发，301 仍显示。第三次在 F19 接触，已退出正状态，只观察 `-1` 与整拍结果 |
| 寿命 4，尚未到期检查 | 8 | 1 | 1 | 1 | 原生计时器已为 0，实体仍处于 Active |
| 寿命 4，无判定的 302 | 9、14 | 1 | 1 | 0 | 本拍不能补发。下一拍的 302 和新 300 可共存 |
| 新发射 | 10、15 | 0 | 1 | 1 | 旧画面不占用有效计数。接触或正常寿终的三个实例均在 F5、10、15 出生 |
| 高波越界，长动作 | 34 | 1 | 1 | 0 | 边界外 X=±208，F35 发第二枚。短动作在 F17 退出，无 F35 发射 |

Core 接触当拍直接支付，并把 `HasContact=true` 的旧实体保留到下一拍开始移除。[发射判断](../../core/BattleCore/Simulation/BattleSimulation.cs)仍读取本拍开始的实体，加上本拍已执行控制器的产物。只有新策略会跳过本席已接触、未改主且定义相同的单击波。寿命只剩一拍或已经越界的在途波仍占用本拍控制器的计数。处理完移除后再检查普通容量，重发分配新运行时 ID。旧实体的图像按原提示键继续播放，不承担下一发的伤害或能量。原生挂账后下一拍实际扣血加能量，Core 接触当拍结算，两个系统的支付时点仍有一拍差异。

## 已拒绝的反例

* 去掉 `Time < 17` 并令双方连续抵消，原生 F17 进入 `ChangeState` 之前还能发第 13 枚。Core 在动作退出后不再运行这个控制器。上界必须与本体 AIR 总长完全一致。
* 前一个控制器先生成 ID 10 时，F5 的 `-1` 读 0，正状态发射前的 `NumProj` 读 1，`NumProjID(9)` 读 0。按总数会阻止发射，按 ID 9 会允许。原波 ID 9 错查 10 时会连续发射，F10 发射前后读到 4 和 5，整拍后物理槽为 6。新策略拒绝多个控制器和跨 ID 查询。
* 过期换至带攻击框的 304 后，有效数为零仍能在 F9 造成 40 点伤害。去掉 `guard.dist=0,0` 的慢波在 F25、26 的无框消散期仍能触发防御距离。计数只用于决定是否发射，无法独立证明消散安全。
* **受击状态会改变后续接触。** 原合成参数为命中/防御击退 −3/−2、硬直 12/8。参考探针的受击、守势状态保持原地。初版 Core 对照在命中场景 F14 已第 3 发，防御场景 F13 已第 3 发，参考均为 F15。仅清零击退时，Core 在仍处于受击状态的 F12 已接触，可能在 F16 发第 4 枚。因此新源策略和数据加载器都限定零击退、两种硬直各 1 拍。此负例不用于修改旧角色的受击判定。
* [原生创建波](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7868-L7882)还受物理槽上限约束。实际初始化值 256。短动画测试中未饱和，`projectileMaxAlive=1` 不能用来推断原生容量。新导入限定消散动作至多 3 拍并写明 `requiresFreeNativeSlot=true`。没有模拟槽饱和、任意自定义上限或 Helper 占槽。

## 作者显式启用

参考[合成输入生成器](../../tests/ProjectileInteractions/owner_count_fixture.py)。在现有 `ikemenP1`、`ikemenSingleHit`、`ikemenFinite` 和固定边界审核基础上，为单一 selector 增加 `"countSource": "ikemenP1Active"`，启用 `freezeDuringSuperPause`，`projectileMaxAlive` 为 1，按改后的源和 AIR 重算审核摘要。示例仅为仓库自产合成源。

```ini
trigger1 = AnimElem = 2, >= 0
trigger1 = Time < 17
trigger1 = NumProjID(9) = 0
```

* [解析器](../../tools/MugenImporter/mugen_importer/projectile_timing.py)逐条核对这三行的顺序及合取。第一行是最后一个有限本体 AIR 元素的起点，第二行是本体总长，最后一行为同一个正字面 ID 等零或 `NumProj = 0`。拒绝变量、受击条件、重定向、错误 ID、无上界、分支任选和额外触发器。无计数键或旧 `ownerAtFrameStart` 不会获得新权限。
* 一条站立中立入招路径、一个静止正状态、一个发射控制器，随后仅有 `AnimTime = 0` 回到 0 的出口。`-1` 只作参考观测，不导入数量入招条件。严格要求显式 `projhits=1`、`projremove=1`、`pausetime=0,0`、`guard.pausetime=0,0`、`guard.dist=0,0`、两种地面速度为 0 和硬直为 1。沿用无反射、无打击销毁、无动态载荷、无判定有限消散的检查。
* 导入回执标明 `spawnTick`、`lastSpawnTick` 和计数来源。角色 JSON v2 的 `spawnWhenEmpty` 增加字符串 `ActiveSameIdUntilExit`、`ActiveOwnerUntilExit`。旧加载器将拒绝新值，部署须同步 Core 和导入器。数据层验证[单击载荷](../../core/BattleCore/Combat/ProjectileDefinition.cs)及[独立招式](../../core/BattleCore/Combat/FighterDefinition.cs)，不从手写 JSON 恢复源审核证据。原有枚举值、网络消息、战斗快照和 NKMR 格式不变。

## 云端验证

[原生入口](../../tests/ProjectileInteractions/reference_owner_counts.py)和[只读观测节点](../../tests/ProjectileInteractions/owner_counts_test.go.in)使用 Go 1.27.0。每套 7 路径 × 2 数量条件 × 有无正消散 × 2 席位为 56 组，另有 18 组退出拍、前序发射、错查 ID、残留攻击框和防御距离对照。每组包括有观察器与无观察器两次执行，每次取 F0..37。两套合计 **296 次原生执行**。同一计数来源的无消散版本只用于原生对照。新导入策略需要 `ikemenFinite`，不会给所有动画都为 −1 的角色补画面。

| 已核验输入或输出 | SHA-256 |
|---|---|
| 98 文件 checkout 清单 | `6c8a3a28a73f1b2fc3c936e6c830cb4540df8ba1716b71b4de92da38a8753ffa` |
| 保持的 Q74 Git 内容清单 | `a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb` |
| 拼接后的 Go 观察器 | `a5f047ced126d69cfa742fc1b4152cb36514dcebf03a65d1d85a80913bc3bc5b` |
| 无击退、硬直 1 的原生矩阵 | `5466b1110bbba25bdd886d5485754007dc1051a70a527dd32fe3d5a6e0ef0788` |
| 原始击退和硬直的原生对照矩阵 | `10d7c80ce8478e9b0a99953c6f77b97e3b835671cd564f17882e7e6dbbe03731` |
| 最终参考命令标准输出，含 LF | `3d99186873e40916cdacfa4ffb3d341d4b141a8e7efc891d9a5da2fa369af3aa` |

重新从固定清单导出、构建和执行，汇总与已核验测试二进制的复测逐字节一致。两份 98 文件清单保留原值，只有 `data/common.cmd` 的 151 个换行不同。未修改或运行历史采集器。

* [Python](../../tools/MugenImporter/tests/test_projectile_owner_active.py)先观察到旧导入器拒绝 `countSource`，落入新枚举的 CLI 输出在旧加载器上也被拒。随后补测 600 拍消散和未证反应参数，均先复现意外放行再加限制。最终 141 项通过，5 项因无私有 D11 环境跳过。新策略的 3 拍限制属于源审核条件，Core 的手写表现数据仍遵循既有有限动作时长范围。
* [Core](../../tests/BattleCore.Tests/ProjectileOwnerCountTests.cs)对同一源对调用真实 CLI，两种条件及两席共 28 路，逐个新 ID 检查出生、旧图像、接触、归属及支付，F4、9、10 分别配对恢复表现和战斗快照后重演。命中及寿命末拍命中均为 880 血，攻守能量 110/36。三次防御为 991 血，50/24。原生参考以保持后方向触发合成守势，Core 使用下后防御。对齐项限于该测试的控制器数量与发射时钟、接触种类、移除和累计支付。
* [D2/W8 回滚及录像](../../tests/BattleCore.Tests/RollbackContactTests.OwnerCounts.cs)使用两份客户端与独立按帧模拟。双方 F2 的输入与副本暂扣到 F10。各自预测 F8 命中、F9 ID 1 消散且重发 ID 2。修正后 F7..18 两席每拍出生抵消，12 次相撞均未扣血。F34 单方再发，F40 ID 25 击倒，F41 旧提示与新 ID 26 并存。此处的 KO 收尾及能量 70/32 是 Core 回归断言。四份合成 NKMR 各 2 局、106 帧、36 个事件，双方文件逐字节相同，读回重演通过。排序后的 4 行 `active-count ` 收据含 LF 的 SHA-256 为 `aab5f61a94acdbef91253d2f7862d906453bb21a2372dce68eb9917c94ebe735`。
* [录像门禁](../../tools/rollback_removal_gate.py)对照直接父本，1,061 个旧用例保留，候选 1,073 个全部通过。16 个历史录像摘要一致。旧入口另与 `33662470` 的 1,026 项留存结果对照通过。22 个 L8 场景各局一致，共 104,824 次检查、5,184 个事件、3,762 批、11,968 步重演。仅提交旧报告、改动重演数或事件数的反测被拒。`MechanicsRollback` 16 例、768 个确认帧、232 步重演通过。历史 N、N2 的两路 JSONL、N2 姿态和检查点均与父本留存逐字节相同。
* [Godot 4.7.2 .NET Boot](../../tests/ProjectileInteractions/owner_count_duel.py)使用隔离 Debug 工程、合成 CLI 输出及键盘脚本。24 次导入、22 场对战，共检查 1,584 份逐拍实体记录、104 次消散首拍、24 次出生抵消、24 次命中、12 次防御、96 条能量支付。实际命令进入逻辑帧为 19，三次接触落于 28、33、38。该次标准输出 SHA-256 为 `ed40eb2275790276f47620990c9f0fd502d3f7fb5be360f7c22f3ce485a7ca11`。未验证跨进程联网、硬件呈现、用户设备或发行包，未运行渲染、AI 或 L9 联合任务。

完整 Core 共 7,566 项，7,440 通过、100 失败、26 跳过。按用例名、结果和重复次数与直接父本留存 TRX 比较，原有 7,554 条结果全部保持。100 项失败均因缺少同样的 8 份历史角色 JSON，逐项核对所缺路径也一致。新增 8 个 Core 和 4 个回滚用例均通过。完整套件仍未全绿。

## 复跑

在仓库根目录使用 Linux、Python 3.12、.NET SDK 8.0.428 和已导入资源的 Godot .NET Debug 工程。按 [P1 说明](PROJECTILE_P1_FLIGHT.md#复跑)准备精确引擎、Go 1.27.0、缓存、sysroot 和 [3b48549 公共构建工具](https://github.com/zziyoo/KOFWingPH/tree/3b48549f6352baf0e5c296e24c96aa5cc42cbd2c/tools/PublicNative)。`GO` 指向 go 可执行文件，`native` 指向该导出的 PublicNative。`BASE` 为直接父本工作树。两个工作树均按[父版本说明](../ROLLBACK_L8_PROJECTILE_REMOVAL.md#复跑)准备公开测试图和 Q2 历史对象。

```bash
out=$(mktemp -d)
python3 -B tests/ProjectileInteractions/reference_owner_counts.py \
  --engine "$work/engine" --public-native "$native" --go "$GO" \
  --cache "$work/cache" --sysroot "$work/deps" --work "$out/native" > "$out/native.json"
sha256sum "$out/native.json"

PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_source_ir test_expressions test_air test_def_state_precedence test_air_equivalent_first_definition test_batch_import_audit \
  test_projectile_interactions test_projectile_audit test_projectile_timing test_projectile_counts test_projectile_count_history \
  test_projectile_priority test_priority_contact_integration test_projectile_p1 test_projectile_removal \
  test_combat test_command_shot_source test_projectile_owner_active
python3 -B tests/ProjectileInteractions/owner_count_duel.py \
  --binary "$GODOT" --project "$GAME" > "$out/boot.log"

export NEWKOF_ROLLBACK_TRACE=1
cases='(FullyQualifiedName~.Duel|FullyQualifiedName~.Rollback|FullyQualifiedName~.FrozenReplayInput|FullyQualifiedName~Training|FullyQualifiedName~MoveList|FullyQualifiedName~R17CharacterIntegration|FullyQualifiedName~MainCancel|FullyQualifiedName~FrameData|FullyQualifiedName~LocalMatch|FullyQualifiedName~MatchTests|FullyQualifiedName~MatchDeterminism|FullyQualifiedName~BattleSession|FullyQualifiedName~Q2Replay|FullyQualifiedName~ContactGroup|FullyQualifiedName~ContactSegment|FullyQualifiedName~FighterDataTests|FullyQualifiedName~FighterAuthoringViewTests|FullyQualifiedName~BattleCheckpoint|FullyQualifiedName~Projectile|FullyQualifiedName~ReflectionHelper)&FullyQualifiedName!~.Stage33Mode2WaveTests.'
dotnet test "$BASE/tests/BattleCore.Tests" -c Release --filter "$cases" \
  --logger 'trx;LogFileName=base.trx' --results-directory "$out"
dotnet test tests/BattleCore.Tests -c Release --filter "$cases" \
  --logger 'trx;LogFileName=candidate.trx' --results-directory "$out"
python3 -B tools/rollback_removal_gate.py --owner-counts \
  "$out/base.trx" "$out/candidate.trx" > "$out/gate.log"
grep '^active-count ' "$out/gate.log" | LC_ALL=C sort | sha256sum
unset NEWKOF_ROLLBACK_TRACE
dotnet run --project tests/MechanicsRollback -c Release
dotnet test tests/BattleCore.Tests -c Release --no-build \
  --logger 'trx;LogFileName=full.trx' --results-directory "$out"
```

N、N2 复用[历史回放说明](PROJECTILE_REFLECT_CLASH.md#历史回放)。单独查看审核项可以使用下面的合成源。产物均应留在临时目录。

```bash
python3 -B tests/ProjectileInteractions/owner_count_fixture.py last id "$out/sample"
PYTHONPATH=tools/MugenImporter python3 -B -m mugen_importer.combat \
  --source "$out/sample/shot.cns" --air "$out/sample/shot.air" \
  --policy "$out/sample/policy.json" --fighter-id WaveProbe --visual-id wave-probe \
  --output "$out/compiled"
```

所有新材料均为公开合成测试、通用源码与汇总。未读取或复测五个私有角色包，未据此改变五包覆盖数字。未改正式角色、名单、网络设置或发布配置。
