# 单击飞行道具的有限消散动作

产品父提交为 `e49c8cbf43152bf7de1daeab613647c6265e08fd`。在[固定画面 P1 单击波](PROJECTILE_P1_FLIGHT.md)上增加逐条启用的消散动作。**默认关闭**。验证对象是[公开合成波](../../tests/fixtures/generic-import/p1/)的变体，未读取五个私有原包，未改变名单或发行数据。结论仅适用于这次固定的 Ikemen GO 版本与下述条件。

## 原生观测

[原生探针](../../tests/ProjectileInteractions/reference_removal.py)在[官方提交](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)上加载两名空白测试角色，实际执行编译、输入、碰撞、结算、清理和 `sys.cueDraw()`。逐拍检查 `NumProj`、`NumProjID(9)`、接触/命中/防御/抵消时钟、余下命中次数、存储槽、位置、速度、AIR 元素及绘制索引。38 组双席共 76 次通过。无图像的原生探针只验证绘制队列。下表 F0 是发射按键，原生第 5 拍、Core 第 0 拍、Godot 逻辑帧 19。角色起点 ±40，固定舞台和画面边界均为 ±160。X 取左席发射，右席反号。

| 条件 | 事件及计数 | 实际绘制与清理 |
|---|---|---|
| 命中，含寿命 5 的末拍命中 | F5 出生，F9 接触时两个计数和命中次数均归零，命中时钟为 0 | F9 仍绘制 300，X=16。F10–12 绘制 301，元素为 0、1、1，F13 槽已空 |
| 防御 | 防守方持续按后进入 120，再进 150。F9 接触和防御时钟为 0，命中时钟为 −1 | 同命中。命中与防御的 `-1` 对照均在 F10 清空 |
| 等优先波同时出生并抵消 | F5 双方计数为 0，抵消时钟为 0，无接触支付 | F5 在各自 X=∓16 处仍绘制 300。F6–7 显示 303，F8 清空。`-1` 在 F6 清空 |
| 寿命 4 | F9 移动前转入 `ProjRem`，两个计数为 0，余下命中次数仍为 1 | X=8，F9–10 显示 302 两个元素，F11 清空。`-1` 在 F9 清空 |
| 高度 120，缺省水平留边 40 | F33 最后一次移动后 X=208，F34 触发出界 | 原地 F34–35 显示 302，F36 清空。`-1` 在 F34 清空 |

命中扣 40、攻守能量增加 30/12，防御扣 3、增加 10/8。发射另加 20。原生在 F9 挂账、F10 扣血加能量，Core 延续 F9 直接结算的既有规则。Core 已接触实体留到下一拍清理，不能据此把存活行数解释成原生 `NumProj`。此次没有加入新的触发器或计数政策。

### 会改变战斗的反例

- [char.go](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7977-L8007)按所有者和 active 标志计数。[对角色的判定](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14360-L14405)检查剩余命中次数。寿终切换到带 Clsn1 的 304 时，零计数的实体仍能在 F9 命中。带 Clsn2 的 305 在本次对照中未拦住同拍新波。命中或抵消后的带框动作未再次支付。所有带碰撞声明的消散动作均拒绝。
- 无框、速度 1、寿命 20 的慢波在本体动作结束后仍能通过缺省防御距离设置 `InGuardDist`，包括 F25–27 的消散阶段。`-1` 对照已清除。源显式 `guard.dist=0,0` 使原生水平开区间为空，消散不再触发。测试另用空闲本体分离了本体的防御距离。Core 沿用自己的防御输入规则，未模拟原生所有防御状态。
- `remvelocity=2,0` 使消散第一拍就移动。复用 300 作为命中、移除或抵消动作会延续飞行进度，12 拍对照均在 F17 清空。两类均拒绝。原生槽上限 `ProjectileMax` 还可能把残留槽计入容量，未验证饱和情形。Core 的 `MaxAlive` 仅限制有效战斗实体，消散不占名额。

## 导入与运行

在已有 `flightSource=ikemenP1`、`prioritySource=ikemenSingleHit`、`clashBoxSource=airClsn2` 和固定边界审核的单条策略中增加 `"removalSource": "ikemenFinite"`。重新核准源文件与 AIR 的摘要。完整例子由[入口测试](../../tests/ProjectileInteractions/removal_duel.py)在临时目录写出。无策略时不放宽任何字段。

- 依照 [bytecode.go](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L8990-L9001)在导入时解析缺省链。`projhitanim` 缺省为 `-1`，`projremanim` 缺省取命中动作，`projcancelanim` 缺省取移除动作。显式 `-1` 截断继承。至少有一个正动作。最终移除动作若为正，源必须显式给出 `guard.dist=0,0`，包括继承所得。
- 新策略要求规范 ASCII 动作头，防止原生保留首个 `+302` 定义、导入器却选中后续 302。飞行动作及正消散动作编号限 1..999999999，精灵组号和图号限 −1..65535。消散动作须存在，区别于飞行动作，正时长总计 1..600 拍，零偏移、无循环、无碰撞、无变换。拒绝动态值、非零或未审定的移除速度、多击、反射、普通攻击破坏、计数条件及原 P1 不支持的状态逻辑。未知字段和冲突绑定使整次审核失败。
- 角色数据的可选 `removalAnimations` 存放 `flight` 及已解析的 `hit/remove/cancel` 的动作号与总拍数。缺省空动作省略。绑定键为 `projectileHit_`、`projectileRemove_`、`projectileCancel_` 加投射物类型。旧 `projectileEnd_` 路径只服务未选择新契约的旧实体。无相应动作、循环、总长不符或裁剪时不代用待机图。素材须由相同 AIR 导出，未认证同总时长却替换了元素分配或图片的外部清单。
- [模拟](../../core/BattleCore/Simulation/BattleSimulation.cs)仅在移除时发出 `ProjectileRemoval`，记录 ID、定义席、位置、朝向、原因、飞行年龄和不可变动作数据。取消当拍取最后飞行图，能覆盖同拍出生并移除、前后状态均无此 ID 的情况。下一拍切换。寿终与出界直接切换。末拍命中优先。消散没有 HitDef、碰撞框、反射、伤害、支付、计数或新 ID。
- [表现时钟](../../core/BattleCore/Presentation/ProjectileRemovalTimeline.cs)消费逐个已提交逻辑帧，重复绘制不递增。MAX 及脚本暂停冻结，超必杀暂停遵从已有策略。回合结束、切换、重置或帧不连续清除旧图。`Capture/Restore` 是配对的内存表现快照，检查回合、帧、下个 ID 和存活冲突。调用方应保留同一历史分支的快照或从消散前重演。单独的 `BattleCheckpoint` 不含画面，无法恢复已经开始的消散。未接入网络传输或修改战斗存档。
- 集成时需同步可选 `ProjectileDefinition`、DTO、作者视图、`BattleStepResult` 和 `PresentationFrame` 参数，以及复制步骤输出的包装函数。1v1 和组队传递同一提示。O2 v29 的 348 字段布局摘要不变，空扩展可重放，非空提示明确拒绝。组队仅编译检查了传递代码，未进行新素材的组队实战。

## 云端复跑

从仓库根目录执行。使用独立工具 [3b48549](https://github.com/zziyoo/KOFWingPH/tree/3b48549f6352baf0e5c296e24c96aa5cc42cbd2c/tools/PublicNative) 的临时导出和 Go 1.27.0，不合入该分支。沿用 [P1 复跑步骤](PROJECTILE_P1_FLIGHT.md#复跑)准备 `work`、`native`、`engine` 和依赖。`GAME` 指向本候选已经导入资源并构建的 Godot .NET 工程，`GODOT` 为其可执行文件。新入口在一次性副本中装入仓库的 4×4 测试图集。

```bash
python3 -B tests/ProjectileInteractions/reference_removal.py \
  --engine "$work/engine" --public-native "$native" --go "$(command -v go)" \
  --cache "$work/cache" --sysroot "$work/deps" --work "$work/removal" > "$work/removal.json"
sha256sum "$work/removal.json"
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_source_ir test_expressions test_air test_def_state_precedence test_air_equivalent_first_definition \
  test_batch_import_audit test_projectile_interactions test_projectile_audit test_projectile_timing \
  test_projectile_counts test_projectile_count_history test_projectile_priority test_priority_contact_integration \
  test_projectile_p1 test_projectile_removal test_combat test_command_shot_source
dotnet test tests/BattleCore.Tests -c Release --filter 'FullyQualifiedName~ProjectileRemovalTests|FullyQualifiedName~SourceProjectile|FullyQualifiedName~ProjectileImportContractTests|FullyQualifiedName~ProjectileCountTests|FullyQualifiedName~ContactProjectileIntegrationTests|FullyQualifiedName~ProjectileMatchReplayTests|FullyQualifiedName~ProjectileReflectClashTests|FullyQualifiedName~ProjectileTimelineTests|FullyQualifiedName~R17ProjectileInteractionTests|FullyQualifiedName~ProjectileDebugBoxTests|FullyQualifiedName~ProjectileTests'
dotnet run --project tests/MechanicsRollback -c Release
python3 -B tests/ProjectileInteractions/removal_duel.py --binary "$GODOT" --project "$GAME"
python3 -B tests/ProjectileInteractions/import_duel.py --binary "$GODOT" --project "$GAME"
dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=fade.trx'
```

| SHA-256 对象 | 值 |
|---|---|
| 官方 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0 的 Q74 固定 98 个 Git 文件 | `a4ed2ebff78a307f5a332e70e27aa45a73494499920ec4007f97838eedcc05bb` |
| 固定开发依赖清单 | `a2b652975b2ac28dea3e3e41a926c31a704a27c7366f56a56b1dcd8f1c330709` |
| 含固定初始化部分的 Go 探针 | `627a2c212c2af729e0a3d3da0a867985a6fd21ebf6b9e7d31ca5f79e66fdf1fc` |
| 基准飞行动作和扩展 301–305 的 AIR | `e0f0b8b6ebeafc4ba9847d2aa9f15d5f15c7a935afeb81029972f151181e0cfd` |
| 原生 76 次的汇总 JSON 含末尾换行 | `cac259c5a51f30cbcbdc506ee89ffef29bf944d19fa45a0aa2d7cd20a63519f3` |
| Godot 新入口 12 场标准输出 | `8b2fc26d96217be40795c83f5c6d2e296624f8c287b97c5ce8c3d7903cb60c00` |

检出工作树仍因 `data/common.cmd` 换行与固定清单不同。使用 Git 字节导出，编译前后校验清单，未改写 pin 或执行旧采集器。旧 P1 原生 34 次汇总与父版本相同。

## 验证结果

- [导入测试](../../tools/MugenImporter/tests/test_projectile_removal.py)先看到 7 个正例因未知键失败。后续再补 9 个动作头别名与精灵编号越界反例，收紧前均误通过。17 个 Python 模块最终 136 通过，5 项需私有输入而跳过。对父提交独立导出的旧 CLI 和新 CLI，用同一普通、审核交互、P1 三组公开输入分别生成结果，逐字节比对目录和标准输出，未见变化。
- [Core 专项](../../tests/BattleCore.Tests/ProjectileRemovalTests.cs)初次加载失败后接入 DTO 和作者视图。新增 16 项通过，连同旧专项共 247 项通过。双席逐拍比较开关动作前后的战斗快照、事件、接触框和锚点。覆盖同优先、异优先、末拍命中、冻结、重复呈现、预测纠正、接触前后及消散中的配对恢复。30 拍消散期间再次发波并与对方新波抵消，旧 ID 未参与判定或支付。`MechanicsRollback` 16 项通过，确认 768 帧，重演 232 帧。
- Godot 4.7.2 .NET 无头入口通过 3 组临时合成 ZIP、6 次实际 CLI、12 场键盘脚本。9 场正例检查 26 个显示样本，包括双方同时抵消、双席防御和无接触离场。不同元素使用独立纹理页，核对首次加载时点、世界可见矩形、逻辑坐标、消失帧、HP、能量和实体。3 场人为破坏绑定，缺失、循环及动作错配时消散图均不显示，仍只支付一次。旧入口 33 场含反射与计数，99 行标准输出与父版本逐字节一致。无头可见矩形不代表像素截图，越界动作可在屏幕外。
- `CombatReplay` 和 `CombatReplayN2` 分别切换演出时钟，开关结果与父版本留存 JSONL 逐字节一致。SHA-256 依次为 `90848509c9ad025e86f1398b612bf0a824d637009c6dac5239bf3ef3862625b5` 和 `4af9fe3433b6e8bb8bae7dd8f0dbe6a5ea56820c4e1ed519a475e6cb2333c538`。后者 7,202 帧、356 事件。
- 完整 Core 运行 7,370 项，7,244 通过、100 失败、26 跳过。将 TRX 与父提交留存的 7,354 项按用例名、结果、重复次数和所缺文件逐项比对，新增 16 项通过，旧项无变化。100 项失败全部对应相同 8 份缺失的历史 JSON。整套仍未全绿。
- 未测试私有角色、原版通用状态全集、相机滚动、混合反制、网络对局、音频、实际 GPU 画面或用户设备。未将素材、二进制或原生逐帧轨迹纳入提交。
