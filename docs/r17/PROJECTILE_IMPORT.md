# 通用导入器接入飞行道具交互

基线 [5d8613e](https://github.com/zziyoo/KOFWingPH/commit/5d8613e7709157108644f4542a1d8e57b6972949) 已有[独立框、反射窗口和伤害结算](PROJECTILE_REFLECT_CLASH.md)。这里扩展 [静态 CNS/CMD/AIR 编译器](../../tools/MugenImporter/mugen_importer/combat.py)，沿用原有的角色与绑定 schema v2。未修改 BattleCore、正式数据、可见性或运行时协议。

## 如何使用

处理授权原包前可先运行[脱敏源审计](PROJECTILE_AUDIT.md)。其中也说明了逐招可选的 `edgeBoundSource`、固定场地假设及验证边界。已审核的 Projectile 可以使用[单拍触发组合与有界寿命](PROJECTILE_SOURCE_TIMING.md)。含数量条件的版本还需[审核发射时的场上实体](PROJECTILE_SOURCE_COUNT.md)，并使用支持相应可选字段的 Core。

[完整样例](../../tests/fixtures/generic-import/interactions/)含手写的 [CNS](../../tests/fixtures/generic-import/interactions/sample.cns)、[AIR](../../tests/fixtures/generic-import/interactions/sample.air) 和 [policy.json](../../tests/fixtures/generic-import/interactions/policy.json)。在仓库根目录运行以下命令。输出保存在新建的临时目录，不会安装角色。

```bash
root="$PWD"
src="$root/tests/fixtures/generic-import/interactions"
out=$(mktemp -d)
(
  cd tools/MugenImporter
  python3 -B -m mugen_importer.combat --source "$src/sample.cns" --air "$src/sample.air" \
    --policy "$src/policy.json" --fighter-id Probe --visual-id probe --output "$out/probe"
)
cat "$out/probe/import-report.json"
```

可用 `--archive` 指向授权 ZIP，代替 `--source` 和 `--air`。依赖仍按 DEF 解析。审核模式会检查 CMD 与编译状态成员的角色、顺序是否可确认，以及坐标是否可按 320 × 240 使用。只列在 DEF 的 `cns` 常量成员中的状态不能据此当作可执行代码。直接文件模式由作者提供完整依赖和已确认的坐标单位。

省略 `projectileInteractions` 保持原编译路径和原有缺口报告行为。启用时将下列对象放在原 policy 的 `projectileInteractions` 键下。

```json
{
  "schemaVersion": 1,
  "reviewedSourceSha256": "7066e2d0cf0c7f152f397d0616e79a6691eb4c6ab2ef64ada36465b9658c588c",
  "projectiles": [{
    "state": 200,
    "projId": 9,
    "projAnim": 300,
    "clashBoxSource": "airClsn2",
    "interaction": {
      "reflectable": true,
      "destructibleByStrikes": true,
      "clashesWithProjectiles": true,
      "clashHits": 1,
      "priority": 1,
      "maxReflections": 2,
      "freezeDuringSuperPause": true
    }
  }],
  "responses": [{
    "state": 210,
    "action": 210,
    "projectileResponse": "Reflect",
    "reflectionDamageMultiplier": 1.5
  }]
}
```

1. 先核对状态、控制器、AIR、碰撞框的用途与招式版本。两个选择列表均需声明，可以留空其中一个。来波和反波招式可以由不同角色提供。未选中的普通 Projectile 保留旧行为。
2. 示例摘要只适用于这组文件。审核新来源时，可先将 `reviewedSourceSha256` 留为空字符串，运行后从拒绝报告的 `projectileInteractions.sourceSha256` 读取当前摘要。按实际输入顺序将解码后的各源文件和最后的 AIR 换行规范为 LF，组成无多余空白的 UTF-8 JSON 字符串数组后计算 SHA-256。文件名与绝对路径不参与。内容或顺序变化后重新核对再填写。摘要只检测变更，不证明授权或历史行为。CLI 另记原始输入和策略摘要。
3. 成功时检查 `gaps`、`unroutedStates` 为空，`projectileInteractions.linked` 记录来源文件、控制器行、状态、动作、年龄段或窗口。状态仍为 `converted-pending-runtime-validation`，`releaseAccepted` 保持 false。审核模式中无法完成的映射、未匹配选择、依赖缺口会使编译整体失败，CLI 返回 1，仅写 `import-report.json`。入口参数、损坏的 JSON 或无法打开的归档仍由原有入口报错。原始报告可能包含私有路径和脚本片段，留在授权环境。

## 源码能证明什么

- **来波**沿用原有 Projectile 的单次接触、移除、速度、偏移、寿命、HitDef 伤害、防御、停顿及双方支付。要求 `projhits=1`、`projremove=1` 或等价缺省值，显式 `projectileMaxAlive`，有限 AIR 与寿命一致，或经逐招审核后按源指定的更短时长移除。源 `projpriority` 默认拒绝，仅允许逐招审核的[单击优先点](PROJECTILE_SOURCE_PRIORITY.md)。作者指定的 `priority` 是 NewKOF 固定等级。源 `projhits` 不用作抵消耐久。
- **几何**复用 [AIR 解析](../../tools/MugenImporter/mugen_importer/air.py) 与 [碰撞声明解析](../../tools/MugenImporter/mugen_importer/state200.py)。`attack` 继续用 Clsn1 攻击几何。`airClsn2` 仅将选中飞行道具动画的 Clsn2 用作独立框。每个活动元素需要一对单框，空档两框均空。支持默认框、局部替换与恢复，Y 轴翻转，左右镜像交给 Core。拒绝无面积、多框并集、出生与年龄 1 框不同、未经核验的翻转、非零帧偏移、插值或循环。角色自身的 Clsn2 仍是受击框。
- **时钟**在 `interaction.clashHitbox` 写入首个独立框，各 HitSpan 写入准确分段框。仅在选中的来波上合并几何、停顿和伤害均一致的相邻年龄，不跨空档或换框。固定等级模式保留高速扫过路径，换段帧只看帧末，出生拍先移动、可对人接触，下一拍才参与反射和抵消。单击优先点模式从出生拍开始按当拍位置对撞，反射仍从下一拍开始。
- **反波方**仅接收作者逐招批准的独立地面攻击状态。单个 ReversalDef 需固定 `trigger1` 时刻、`reversal.attr=SCA, AP`、`numhits=0` 和两段固定停顿，不能混有攻击、额外条件、目标控制或其它改状态逻辑。由实际 Clsn1 计算招式绝对 tick 的闭区间，框改变时切窗。状态需有正长度启动、有效和恢复阶段，AIR 结束时单次返回中立。源控制器提供时机和框，**改主或消波由作者明确指定**，不声称源引擎中的 AP 会反射所有 Projectile。
- **策略**须明确给出是否允许反射、普通打击消波、波间抵消三个开关。`Reflect` 可配倍率 0.1 至 10，最多六位小数，默认 1。最后一次成功窗口替换旧值。`Destroy` 禁用倍率，并要求来波允许消波。耐久 1 至 64，优先级 0 至 64，反射上限 1 至 1200。检查见[审核模块](../../tools/MugenImporter/mugen_importer/projectile_interactions.py)。
- **保留专项路径**。普通 HitDef、混合属性 ReversalDef、Helper、HitOverride 和专用 ReflectionHelper 不推断为通用改主。[Terry 升龙](../../tools/MugenImporter/mugen_importer/state_rising_tackle.py)含混合属性和额外条件。[Clone Zero 专项](../../tools/CloneZero/hidden_source.py)通过状态跳转与独立返波定义实现替换，普通加载器要求其专用封套。`--source-domain` 的[整体注册表](../../tools/MugenImporter/mugen_importer/whole_registry.py)有独立的实体、目标与依赖规则，不能混用本审核模式。集成冲突面集中在 combat.py 的控制器白名单、有效期、递归 HitDef 编译与 CLI 输出。

## 云端验证及边界

Linux x64、.NET SDK 8.0.428、Godot 4.7.2 .NET。首次红测中，旧 CLI 在合成源第 68 行报告未映射 ReversalDef 并返回 0。五个 Core 用例和入口脚本均阻止继续。随后补测了源摘要失配、混合属性、Helper、非法时钟、Clsn2 空档、重复选择与重复键、倍率精度，以及不同动作覆盖同一 projid 绑定的问题。

```bash
(cd tools/MugenImporter && python3 -B -m unittest discover -s tests -p test_projectile_interactions.py -v)
dotnet test tests/BattleCore.Tests -c Release --filter FullyQualifiedName~ProjectileImportContractTests
dotnet test tests/BattleCore.Tests -c Release --logger 'trx;LogFileName=core.trx'
dotnet run -c Release --project tests/MechanicsRollback
dotnet build NewKOF.csproj
"$GODOT" --headless --import --path .
python3 -B tests/ProjectileInteractions/import_duel.py --binary "$GODOT" --project .
```

[入口脚本](../../tests/ProjectileInteractions/import_duel.py)每场为两席分别运行实际 CLI，直接使用输出文件，走 Boot 与研究对战 BattleScene 的采集按键。22 次导入均无缺口，11 场进程退出正常。逐项断言 HP、来源、实体 ID、原招式、位置、速度、TTL、接触、移除时点及支付。发招 +20，实际命中时当前所有者 +30，受击方 +12，反射或抵消不另支付。

| 对战条件 | 实测结果 |
|---|---|
| 只用攻击框，或来波禁止反射 | 两场均 F53 直击 40 |
| 独立框与默认倍率 | F41 反射，F59 返击 40 |
| 1.5 倍，互换两席 | 两场均 F41 反射，F59 返击 60 |
| Destroy，允许或禁止消波 | 允许时 F41 消失，禁止时 F53 直击 40 |
| 两次互反，后窗默认或 1.25 倍 | F41、F50 改主，第三次受次数限制，F71 分别扣 40、50 |
| 双方同时发波 | 独立框在年龄 10 变化并于 F34 抵消，攻击框对照为 F35 |

[Python 新增 16 项](../../tools/MugenImporter/tests/test_projectile_interactions.py)全通过，包含真实 ZIP/DEF 解析、缺依赖及报告输出。旧通用 CLI 和三组高级夹具与基线逐字节相同。另对照 17 个既有 Python 测试文件，156 项中 149 通过，6 项缺授权输入跳过，1 项 `test_action_audit.AuditTests.test_preview_contains_frames_and_uses_manifest_atlas` 在 Linux 期望 Windows 的 `file:///C:/assets/` 路径失败，基线相同。未跑完全部 Python 目录。

[新增 Core 测试](../../tests/BattleCore.Tests/ProjectileImportContractTests.cs)通过真实 CLI、FighterDataLoader、FighterAuthoring 和 SpriteBinding 验证双方。检查输入、伤害、命中停顿、归属、预测撤销、两种快照写法逐帧恢复及重启。高速交叉用例保留原导入定义，手动调整两枚已生成实体的位置和速度。相关 140 项通过。全量 Core 运行 7,105 项，6,979 通过、100 失败、26 跳过。逐项对照基线 TRX，原 7,100 项结果一致，新增 5 项全部通过。[历史 Terry 夹具缺失](PROJECTILE_REFLECT_CLASH.md#全量-core-的已知缺口)的失败名和相对路径相同。最后增加同 projid 异动画冲突检查后，重验了导入专项、140 项相关测试及导出字节。

沿用基线对应的未改动 Core 和回放程序。MechanicsRollback 的 16 场景覆盖 768 个确认帧和 232 个重演帧。[N、N2 和 K](PROJECTILE_REFLECT_CLASH.md#历史回放)分别重跑 1,466 帧、7,202 帧与 9 人 162 局 316,087 帧。开启视觉时钟的 N / N2 轨迹、N2 姿势和 K 二进制与基线逐字节相同，N2 使用基线检查点对照。

**证据范围**。仓库内[四份控制器记录](contracts/)包含 57 个 Projectile、11 个 ReversalDef 和 9 个 HitOverride。测试把其中 20 个反制控制器的已有字段分别放进合成宿主，确认拒绝通用改主。没有完整授权原包及配套 AIR，未验证原角色整包导入、原引擎等价性、贴图、GPU、实体设备、导出包或实际网络。所有正向导入和对战数据均为合成输入。无私有素材、原始包或运行日志随代码提交。
