# 飞行道具私有源审计

基线为 `d9ec23b`。[审计入口](../../tools/MugenImporter/mugen_importer/projectile_audit.py)只在内存中读包，输出不含角色、文件名、路径、控制器原文、编号、逐帧记录或素材。它可以逐包定位阻塞，不安装角色。当前没有新增通过完整原包实测的角色。

## 在授权目录复核

进入 `tools/MugenImporter`，使用 Python 3.11 或更新版本。将输出留在私有工作目录。

```bash
python3 -B -m mugen_importer.projectile_audit "$PRIVATE"/*.zip > "$PRIVATE/inventory.json"
python3 -B -m mugen_importer.projectile_audit "$ZIP" --def-file "$DEF" \
    --expected-sha256 "$SHA256" --policy "$POLICY" > "$PRIVATE/review.json"
```

批量结果与参数一一对应。单包可选用完整的 ZIP 成员路径作为唯一 DEF 后缀、预期的完整小写 SHA-256 和已有的[逐招审核配置](PROJECTILE_IMPORT.md)。不会替作者选择框、改主或倍率。普通编译器的 `import-report.json` 含源位置和原文，只可在私有目录查看。

- `unavailable`、`hashMismatch`、`archiveRejected`、`parseRejected` 和 `auditError` 不填候选数。未读到的包不能算零候选。多 DEF、无 AIR 或不安全的成员路径会被归档入口拒绝。
- `parsed` 表示完成静态盘点。`partial` 保留可读声明，同时标记缺依赖、编译顺序不明、重复状态、表达式或 AIR 诊断等问题。计数只反映已读入的成员。ZSS 和包外公共状态不在本入口的可证明范围。
- 每类 `sites` 统计声明处。各原因可重叠，未出现的可选计数省略。沿 DEF 的 `st/stN`、CMD 和 `stcommon` 取状态，剔除仅作常量的 CNS。按既有 IR 规则选择能证明顺序的跨文件非负首定义。其余同号非负状态计入歧义，重复 type 不选最后一项。IR 使用最近的 StateDef 归属，不依赖控制器标签。
- Helper 按创建点计数，同一入口复用遍历结果。只跟随同实体的字面 ChangeState / SelfState，排除明确的非 Helper 条件，遇环去重。动态入口、缺体、歧义和未解跳转分列。TargetState 不作本体边。`helperPath` 与 `overrideDestination` 分列，允许与根角色共享状态。`overrideToProjectile` 只说明精确飞行道具掩码的 HitOverride 直接指向含 Projectile 的状态。能否接住来波、是否另发新弹仍需验证。
- HitDef 的投射属性、Projectile 声明、混合反制和纯投射掩码分开统计。几何检查使用唯一的字面动画、有限时长、默认与局部碰撞框、出生与年龄 1 的框。成对的 Clsn2 仍需逐招确认。源优先级不自动转为 NewKOF 抵消优先级。多次接触或保留实体的声明归入 `multiContact`，不会被折成一次。
- 不提供策略时 `review` 为 null。单包显式提供审核配置后才调用实际静态编译器。结果区分已阻塞、策略无效、编译拒绝与 `compiled`。这是整份输入的门禁，不截取招式另造宿主。存在任何缺口时没有成功链接。缺包、部分盘点或指定的审核未通过均返回非零，批次内其他包照常审计。工具本身不运行 Core 或原生引擎，两个验证字段保持 null，`releaseAccepted` 始终为 false。

## 可选的固定水平边界

在 `projectileInteractions.projectiles[]` 的某一个选择项上，和 `clashBoxSource` 同级增加 `"edgeBoundSource": "matchedFixedBounds"`。只有作者确认将屏幕边和场地边视作同一个固定边界时才使用。两个源字段 `projedgebound` 和 `projstagebound` 必须同时出现，各为一至三位十进制数字，数值相等且在 0 到 160 内。拒绝缺项、重复、动态、负数、越界、与旧 `edgebound` 并存或越权用于其他控制器。原摘要、原控制器和源诊断保留，链接收据额外记录边界来源和数值。没有该选择时沿用旧字段规则。

转换结果使用现有 `edgeBound`。Core 在本拍移动前检查实体中心是否严格超过水平场地边加余量。位于界线上可以移动，越过后下一拍移除。没有新增滚动镜头、不同屏幕边和物理墙之间的联动、纵向边界、优先级转换或多段命中语义。应用到滚动舞台时仍按物理墙计算。导入器策略有一个新可选键，旧版导入器会拒绝该键。运行数据 schema、战斗代码、名单和正式数据均保持原样。

## 证据范围

**本轮未取得五份 ZIP 的字节。** 五份原包的成员、可执行状态、框配对和原生行为均未重新验证。下表按历史 ZIP 摘要前缀对齐仓库已有记录。[动作清单](../r19-binding-integration/gaps.json)和[历史导入矩阵](../integration-q7/matrix.json)有五份同摘要记录。[源索引](sources/)和[控制器记录](contracts/)仅覆盖其中四份。历史索引扫描源文件声明，与新入口的可执行成员范围不同。空白项用「未计」标出。

| 历史摘要前缀 | 动作块 | 缺依赖 | Command | StateDef | HitDef | Helper | Projectile | ReversalDef | HitOverride |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1b5ba6c1281b | 301 | 0 | 105 | 215 | 78 | 17 | 29 | 0 | 2 |
| 1fa306b8cf7d | 200 | 0 | 98 | 132 | 86 | 7 | 19 | 0 | 2 |
| 299203338248 | 856 | 0 | 未计 | 未计 | 未计 | 未计 | 未计 | 未计 | 未计 |
| f1f649cbe5c0 | 260 | 1 | 84 | 153 | 90 | 7 | 5 | 3 | 0 |
| f86f6b65b8d6 | 235 | 1 | 98 | 119 | 79 | 9 | 4 | 8 | 5 |

对四份历史节选逐项复核，所得拒绝原因有重叠。

- 57 个 Projectile 均有成对边界以外的未支持字段。其中 42 个不符合单一精确计时条件，36 个含源优先级，27 个不满足单次接触并移除，20 个无已证明的非负字面寿命，19 个含目标状态转移。应优先核验控制器时钟与接触后生命周期。单独删除字段会改变行为。
- 36 组成对边界均为等值。用新增转换函数直接读取记录，17 组通过字段检查，19 组超出上限而被拒绝。通过字段检查的两份记录分别有 16 和 1 组。没有据此批准任何整招。
- 11 个 ReversalDef 中 9 个没有投射属性，2 个为混合反制。9 个 HitOverride 中 3 个为精确纯投射掩码，1 个为其他纯投射掩码，5 个为混合。没有从这些记录推断通用反射。

## 云端复核

只读校验[历史收据](../integration-q6/native.json)的 9 份证据摘要。借助已有专项的离线封套，根据历史包摘要、所属状态和实体编号定位唯一对应的控制器，用新转换函数计算其边界字段，其余字段沿用冻结数据。重新编码得到 `3c6c44d1cc34edede33fe962924353fd21656554ef15ecf7aaca31c2a5fa9502`，与历史封套一致。经隐藏指令入口和单独反射入口运行各 12 项，两组均通过。同一批历史参考共 12 场、1,284 帧，其中 8 场返波，6 场扣血，另 4 场为无返波对照。验证包括双方席位、停顿、重复来波、逐帧恢复与 84 次指定帧恢复。专项消耗来弹并新建返波，有独立定义和 ID。该结果只覆盖一个重算字段与已有专项，未重跑原生引擎。

通用入口另用[合成 ZIP 测试](../../tools/MugenImporter/tests/test_projectile_audit.py)、[策略测试](../../tools/MugenImporter/tests/test_projectile_interactions.py)、[Core 对战](../../tests/BattleCore.Tests/ProjectileImportContractTests.cs)和[Godot 无头对战](../../tests/ProjectileInteractions/import_duel.py)复核。最初的红测还发现，常量文件中的 StateDef 使用制表符分隔时会通过审核。已按实际编译器的空白分隔规则检查成员身份。Godot 4.7.2 .NET 运行 13 场合成对战，26 次导入均无缺口。新增两席分别从 ZIP 导入，固定场地边界为 ±160、余量 40，中心在 ±200 和 ±206 都还存在，再下一拍消失。双方未扣血，仅发招方获得发招能量。未测原包实战、滚动镜头等价性、图形设备或联机。

```bash
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests python3 -B -m unittest \
  test_source_ir test_def_state_precedence test_air_equivalent_first_definition \
  test_batch_import_audit test_projectile_interactions test_projectile_audit test_combat
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~ProjectileImportContractTests
python3 -B tests/ProjectileInteractions/import_duel.py --binary "$GODOT" --project "$BUILT_GAME"
```

上述 Python 77 项与 Core 导入专项 6 项通过。另运行全量 Core 共 7,106 项，6,980 通过、100 失败、26 跳过。按测试名称和结果逐项对比基线的 7,105 项，新增边界测试通过，其他结果一致。失败仍对应相同的 8 个缺失夹具路径。离线专项组合另跑 140 项，139 通过，1 项因缺少独立的普通投技程序而跳过。
