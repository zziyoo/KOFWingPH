# NewKOF 角色编辑器接口

R17 增量接口及未定正式规则见 [r17/MECHANISM_DESIGN.md](r17/MECHANISM_DESIGN.md)。完整可加载示例为 [examples/R17EditorExample.fighter.json](examples/R17EditorExample.fighter.json)，合成数值仅验证接口。仍使用角色 schema v2、binding v2、roster v1。

R17 四角色接入过程见 [R17_ACCEPTANCE.md](R17_ACCEPTANCE.md)。显示名固定为卢卡尔、草薙京、古力查力度、克隆零；仅按 fighterId 或 visualId 关联战斗和美术数据，不从显示名或压缩包名反推 ID。每名角色有独立 fighterId、visualId、战斗文件、表现文件、binding、图集、SND 样本清单、头像/立绘及动态出招表来源。未经完整战斗验收的条目必须保持 `hidden=true`。当前四条均为动作/资源验证配置，不能把源 CNS 中存在的数据说成用户没有提供。

新增角色的流程为检查原 ZIP 与 DEF 引用、独立解包并计算哈希、导入 AIR/SFF/SND、审核角色身份和缺帧、建立正式格式 JSON 与 binding、用正式加载器校验，再通过真实输入及独立导出包验收后开放名册。R17 可复现工具依次为 `tools/R17/import_characters.py`、`build_profiles.py`、`audit_contracts.py`。外部编辑器直接保存原有 JSON，保留尚未理解的已支持字段，调用正式加载器校验，不导入只读派生报告。

动画映射须保留 AIR 元素时长、逻辑帧与生效段各自时钟。`frameSchedule` 只决定显示，不能替代攻击/受击框及位移。R17 的普通动作预览根据 AIR 建立显示时序，但没有把 AIR 碰撞框自动当作可执行完整 HitDef，尚未翻译的控制器、动态伤害、取消和派生均列入角色清单。无限 AIR 保持帧在当前预览中临时使用 1 tick，结束条件仍待源状态翻译。

R17 导入器增加可选 `--palette-policy=character`，按角色 0,0 调色板及共享链应用 DEF 指定 ACT，同时保留独立特效调色板；缺省 legacy 保留旧研究导入行为。资源清单保存原 ZIP、SFF、AIR、ACT 哈希及生成文件哈希。缺失/角色错误的外部 GIF 不参与自动绑定。角色音效由 binding 引用原 SND 样本，菜单后台只预热已引用采样，不加载整套未引用音库。

编辑器读写现有 JSON，用正式加载器校验，不需要维护第二套角色格式。战斗判定由 BattleCore 结算；贴图、声音、镜头和按键布局不写入角色判定。

## 1. 文件和校验入口

| 文件 | 格式及入口 | 用途 |
| --- | --- | --- |
| 角色 `*.fighter.json` | `schemaVersion: 2`，[`FighterDataLoader.LoadDocument(json, sourceName)`](../core/BattleCore/Data/FighterDataLoader.cs) | 读取身份和战斗定义；同批校验用 `LoadCatalog(IEnumerable<FighterDataDocument>)`。编辑器不抛异常校验用 `TryLoadDocument(...)`。精确字段以 [`FighterDataDtos.cs`](../core/BattleCore/Data/FighterDataDtos.cs) 为准。 |
| 只读视图（编辑器／AI） | [`FighterAuthoring.Load(json, sourceName)`](../core/BattleCore/Authoring/FighterAuthoringView.cs) | 复用上面的正式加载器，失败返回 `AuthoringDiagnostic(SourceName, FieldPath, Reason)`，成功返回 `FighterAuthoringView`（命令、招式帧数、资源/MAX、取消窗、无敌窗、攻击框、投技、道具和 AI 可读摘要）。`view.ToJson()` 是派生报告，**不是**可导入的新格式。 |
| [`data/roster.json`](../data/roster.json) | `schemaVersion: 1`，[`RosterDatabase.Load()`](../scripts/Game/RosterDatabase.cs)（Godot） | `characters[]` 的 `fighterId` 必须与 `fighterPath` 指向的 JSON 一致；`visualId` 选美术目录，`mode` 和中英文名称是选人信息，`hidden` 控制是否可选。两套模式用独立角色条目。 |
| 动画 `binding.json` | v1、v2，[`SpriteBinding.Parse(json, visualId)`](../core/BattleCore/Presentation/SpriteBinding.cs) | 指定 `clips`、状态／招式映射、`moveTimelines`、`effects`、`moveSounds`。`visualId` 要与所选资源目录一致。若用几何预览动画，`data/presentation/*.json` 另走 [`PresentationDataLoader.Load`](../core/BattleCore/Data/PresentationDataLoader.cs)（v1）。 |
| 玩家本机设置 | [`GameSettings`](../scripts/Game/GameSettings.cs) 与 [`InputBindings`](../scripts/Game/InputBindings.cs) | `user://settings.json`（当前写 v1）记录全局设置；`user://input_bindings.json`（当前写 v6）记录实体键位。重绑调用 `RebindKey`／`RebindPad`（菜单用对应 `RebindMenu…`），再 `Save()`，保留原有冲突处理；角色指令使用逻辑按钮，不存实体键名。 |

角色文件区分键与枚举大小写，拒绝未知字段；多值枚举写逗号分隔的名字。验证错误显示 [`FighterDataException`](../core/BattleCore/Data/FighterDataException.cs) 的 `SourceName`、`FieldPath`、`Reason`。保存前先在内存校验，保留编辑器尚未支持但加载器认可的字段；可选字段用省略或明确允许的 `null`，不要全量补 `null`。v1 已冻结角色和旧回放不要批量转成 v2。

## 2. 时间、坐标和各系统字段

- **时间：**60 逻辑帧/秒，与显示 FPS 无关。起手、生效、收招各至少 1 帧。`positionSteps.frame`、取消窗、招内免疫窗、`powerCostFrame` 用**整招从 0 开始的有效 tick**；`attacks` 和 `throws` 的 `firstActiveFrame`／`lastActiveFrame` 只在**生效段**从 0 开始，区间含两端。飞行道具的 `spawnAtActiveFrame` 在生效段，`timeline.hitSpans` 用道具自身时钟；投技编排用捕获后的 `tick`。不要拿动画元素编号或截图编号充当判定帧。
- **坐标：**战斗用了 Q16.16 定点数。DTO 需要数值比例时写 `{"numerator": 3, "denominator": 2}`，分母为正，例如 `1.5` 个世界单位；伤害和能量是整数；帧字段按 DTO 声明填写（如 `movement.preJumpFrames` 仍是分数对象）。局部 X 随角色朝向，Y 向上；图像坐标另算。推挤宽度不是攻击框，受击框也不能从 PNG 自动推导。

| 系统 | 编辑器可写的现有入口 |
| --- | --- |
| 指令识别 | `commands[]`：`directions[]`、`buttons[]`、`maxSequenceFrames`、`buttonToleranceFrames`、`priority`、`bufferLifetimeFrames`。方向相对每帧朝向，例如 `Down → DownForward → Forward`，无方向普招用 `[]`；按钮用 `LightPunch` 等逻辑名。蓄力用 `chargeHoldFrames`／`chargeReleaseToleranceFrames`，保持或放开匹配看 `matchHeldMotion`、`matchHeldDirection`、`matchInitialCardinalRelease` 等已有规则；同时／交错按键、空档和 246 重叠分别用已提供的 `matchHeldChord`、`chordWindowFrames`、`rollingChordFrames`、`neutralGap…`、`transitionGap…`、`keyboardOverlapDirections`／`keyboardWing246`。`aliasOf` 照原规则指向同角色命令。 |
| 行走、跑动、跳跃及招式位移 | `movement`（步速、起跳、重力）和 `movement.advancedMovement`（跑动、后撤、双击窗、小跳／影跳相关输入）；招内 `positionSteps`、`airMotion`（起跳、落地、初速、重力、水平保留），以及 `faceOpponentOnStart`、`returnsToCrouch` 等落地条件。`groundBodyWidths`／`airBodyWidths`、`originalPush` 和受击位移属于物理数据，不由图像缩放。 |
| 发招、取消与派生 | 招式用 `commandId` 引用已定义指令，`allowedFrom` 指定 `Standing`／`Crouching`／`Airborne`。`cancels` 写在来源招式，指向 `targetMoveId`；可设 `Active`／`Recovery`、命中／格挡／反制确认、空挥、输入／接触时限。需要确认的取消使用已经结算的上一帧或更早的有效确认。`reservedCancels` 是指令保留用途；`contactTransition`（含 `whiffTick`）是自动进后续段，目标可用 `isFollowUp` 隔离于直接指令。需要另配气量、距离和 MAX 条件时一起声明。 |
| 拳脚、受击、击飞 | `groundHurtboxes`／`neutralAirHurtboxes` 提供角色姿态受击框，招内可用 `hurtboxTimeline`；`attacks` 配局部击中区域、打点、伤害、停顿、硬直、击退、击飞和各方回气；`reversals` 是独立的反击判定。`invulnerabilityWindows` 的 `immunity` 支持 `Strike`、`Projectile`、`Throw`（可组合）或 `All`，不是用隐藏模型实现无敌。 |
| 飞行道具与投技 | `projectiles` 按 `projectileTypeId` 声明速度、寿命、同类同时上限、出生帧、命中与阶段判定，可设置命中后移除。`throws` 按 `throwId` 声明范围、目标状态、可拆性和投技伤害；`timeline` 可配捕获、绑定、伤害段、释放及对应受投动画。普通攻击不会因为画成抓取动作而得到投技判定。 |
| 气条、超杀与爆气 | `powerCost`、`powerCostFrame`、`powerCostInMaxMode`、`requiresMaxMode`／`requiresNoMaxMode`、`clearsMaxMode` 等管资源和资格；1 气 = 1000 点，角色上限 3000。`superPause.time`／`movetime` 是超杀停顿，`maxMode` 是进入 MAX 的耗气、持续时间和爆气演出期，彼此独立。 |

`maxMode.activationEffectFrames` 不写时，v2 用 **9 逻辑帧**，第 0–8 tick 是同一段停屏、保护和爆气表现，第 9 tick 退出该窗口；v1 省略仍用旧行为（0），显式 `0` 可保留无新切入。爆气扣气会在该窗口结束前或结束当帧完成。给爆气招式配置原有 `effects[moveId]` 的第 0 tick 动画，演出按实际窗口重采样，别再为它加一个超杀闪光。

招式的 `superTier` 只选共用闪光：`Normal` 蓝紫、`Max` 红、`Potential` 金，省略／`None` 不启用。它不改耗气、取消规则或停顿；爆气招和不应再次闪光的后续段不要标。正式角色目前没有潜在超必杀，金色可供后续数据使用。共用素材 `data/effects/kofxi-super-sparks/` 存在时替代原 `sdm_flash_a`／`sdm_flash_b`，其余效果和音轨保留；素材缺失时继续原绑定。手动调整超杀/闪光特效大小：显示尺寸由 [`SuperSparkCatalog.FlashScale`](../scripts/SuperSparkCatalog.cs) 统一控制（当前 `1f`，曾为 `0.85f` / `1.2f`），同时作用于 `KofXiSuperSparks.Start` 的三档闪光图集与经 `EffectVisualLayer` 生成的 `sdm_flash_a`/`sdm_flash_b` 闪光（含 MAX 爆气 burst 与无图集回退）；锚点在 [`EffectVisualLayer.Apply`](../scripts/EffectVisualLayer.cs) 的 `origin + (PositionX, -PositionY - 85)`。三张图集均为 `1728×432`，每帧 `288×144`（6 列×3 行，18 帧），若只改 PNG 渲染尺寸请保持该格子并在 `SuperSparkCatalog.cs` 同步 `CellWidth/CellHeight/Columns`，改完执行一次 `--headless --path . --import` 重新导入；若只改单档大小可把 `Scale` 改为按 `SuperTier` 取值。

玩家设置 `actionBufferFrames` 以 `GameSettings.Current.ActionBufferFrames` 读写：省略／`null` = **11**，`0` = 不留已识别的动作到以后帧（当帧合法仍能出招），`1`–`12` 是普通动作可保留的后续逻辑帧数。`0` 也关闭角色的动作预留队列；正值不拉长角色特有的 `bufferPolicy`／`reserveGroundInput`。不改方向、组合、蓄力或同时按键的识别，新回合／新局读入设置。v1 仍沿用各指令的原缓冲期限；设置不要写进角色文件。

V2 另有独立的**自然收招预输入**：在自己动作还未结束时，最后一个完成的按键、方向招式或移动指令保留到自然恢复控制，早先的不会排队补发；动作打断、切招或回合结束即作废。它不延长或跳过作者写好的取消条件。66 第二次的前方向须持续按到执行，同一朝向中途松开后单按前不能复活；44、268、248、AB、CD 可松开。命令挑选、气量、距离和场上道具等门槛仍按游戏规则；同一输入不会拆成一串动作。

招式可加 `"excludeFromActionBuffer": true`（`MoveDefinition.ExcludeFromActionBuffer`，缺省 `false`）。这条黑名单只禁止排入收招预输入和从普通动作缓冲中延迟发动该招，不影响当帧合法的直接输入与已配置取消。更晚按到列黑的招不会覆盖此前可排入的招。方向识别本身仍进行，设 `actionBufferFrames: 0` 可关掉两种跨帧动作缓冲。此字段对冻结的 v1 研究配置无效。

预览用 [`BattleSimulation.Step(state, input)`](../core/BattleCore/Simulation/BattleSimulation.cs) 读取返回的 `State`、`Contacts` 和 `Events`；碰撞可视化读取 [`FighterBoxes.GetHurtboxes`／`GetActiveHitboxes`](../core/BattleCore/Combat/HitDetection.cs)。不要根据贴图或本地按钮状态另算一套判定。

### 2.1 编辑器／AI 只读接口（`schemaVersion: 2` 复用）

```csharp
AuthoringLoadResult loaded = FighterAuthoring.Load(json, "fighters/EditorKite.json");
if (!loaded.Ok)
{
    AuthoringDiagnostic d = loaded.Diagnostic!; // SourceName / FieldPath / Reason，不抛异常
}
else
{
    FighterAuthoringView view = loaded.View!;
    AuthoringMove move = view.FindMove("SignalKite")!;
    double startup = move.StartupFrames;          // 逻辑帧（60 Hz），与显示 FPS 无关
    double cancelEnd = move.Cancels[0].WindowLastFrame;
    string report = view.ToJson();                // 只读派生报告，不用于回写加载
}
```

- `Commands[]`：`Directions`/`Buttons` 及掩码、`AliasOf`、优先级、缓冲期限、蓄力与重叠历史策略、`BufferPolicy`。
- `Moves[]`：`StartupFrames/ActiveFrames/RecoveryFrames/TotalFrames`、`AllowedFrom`、`IsSuper`/`SuperTier`/`IsMaxActivation`、`DisplayName`（可选招式显示名）；`Resource`（`PowerCost/PowerCostFrame/PowerCostInMaxMode/RequiresMaxMode/RequiresNoMaxMode/ClearsMaxMode`）、`SuperPause`、`MaxMode`；`InvulnerableFrames`＋`InvulnerabilityWindows[]`（`Immunity` 为逗号分隔的 `Strike/Projectile/Throw/All`）；`Motion`（`AirMotion`、`PositionSteps`、起手距离、推挤关闭帧）；`Attacks[]`（生效帧、局部框、伤害/防御/硬直/击飞/气量，不变式同 `AttackDefinition`）；`Cancels[]`、`ReservedCancels[]`、`ContactTransition`、`Throws[]`、`Projectiles[]`。
- `AiMoves[]`：面向 AI 规划器的精简只读表——每个 `MoveId` 的帧数、`AllowedFrom`、消耗/MAX 门槛、取消目标、是否有道具/投技/反击、无敌帧、起手距离和 `ContactTransition` 标志。AI **不得**从这些字段另算判定；模拟仍由 BattleCore 结算。
- `ToJson()` 输出确定性 JSON（camelCase，省略 null）；`ToJson(indented: true)` 仅供人工/工具查看。它是从已校验 `FighterDefinition` 派生的视图，**不要**把它当作第二套角色配置格式或回写输入；保存仍写原 `*.fighter.json`（`schemaVersion: 2`）。


### 2.2 可选 AI 提示（`schemaVersion: 2`，根级 `ai`）

AI 默认完全从招式/指令/取消/资源/道具/投技数据自动推导（`core/BattleCore/AI/AiMoveCatalog.cs`），不需要给新角色写专用 AI。需要微调时可在角色文件根级增加可选 `ai` 对象；缺省字段保持自动推导。`ai` 仅支持 `schemaVersion: 2`，v1 出现 `ai` 会被加载器拒绝；它只影响 AI 选招倾向，不修改任何战斗规则或数值。

```json
"ai": {
  "preferredDistance": {"numerator": 100, "denominator": 1},
  "moves": {
    "TerryStandLightPunch205": {
      "weight": {"numerator": 3, "denominator": 2},
      "risk": 20,
      "allowActive": true,
      "minDistance": {"numerator": 20, "denominator": 1},
      "maxDistance": {"numerator": 160, "denominator": 1},
      "comboPriority": 80,
      "contexts": "Neutral,Punish,Combo"
    }
  }
}
```

| 字段 | 范围/默认 | 含义 |
| --- | --- | --- |
| `preferredDistance` | 分数 `(0, 640]`，省略=四档难度默认 | 角色倾向交战距离；仍叠加战术倾向修正 |
| `moves.<moveId>.weight` | 分数 `0..4`，默认 `1` | 直接选招评分倍率（`0` 等同禁用主动使用） |
| `risk` | 整数 `0..100`，默认 `0` | 额外风险惩罚（对己方收招/被反击风险的保守程度） |
| `allowActive` | 布尔，默认 `true` | `false` 时不会被主动选招，但仍可作为已确认取消的连段目标 |
| `minDistance` / `maxDistance` | 分数 `≥0`，且 `minDistance ≤ maxDistance` | 直接主动使用时的推荐距离范围（按当前观测中心距） |
| `comboPriority` | 整数 `0..100`，默认 `0` | 在取消连段中的优先级加成 |
| `contexts` | 逗号分隔：`Neutral`,`Punish`,`Combo`,`AntiAir`,`Zoning`,`Defense`,`Okizeme`，省略=全部 | 允许使用的战斗情境；`Combo`/`Punish` 同时控制取消目标可用性 |

提示值通过 `FighterDataLoader` 严格校验（未知 `moveId`、未知情境、越界值、`minDistance > maxDistance`、v1 使用 `ai` 均带 `FieldPath` 报错），并在只读视图 `FighterAuthoringView.AiHints`／`ToJson()` 中可见。`AiController` 仍只输出普通 `InputBits`，复用现有预输入、资源、距离、取消与 MAX 规则。

### 2.3 动态出招表接口（`MoveListBuilder`，复用 `FighterDefinition`）

[`core/BattleCore/Authoring/MoveListBuilder.cs`](../core/BattleCore/Authoring/MoveListBuilder.cs) 直接从已校验的 `FighterDefinition` 生成分类条目，不建立第二套招式数据，也不需要为新角色修改全局 UI 代码：

```csharp
IReadOnlyList<MoveListEntry> entries = MoveListBuilder.Build(definition,
    key => localizationLookup(key)); // key 形如 "move.<moveId>"；可传 null
```

- **分类**：不列基础移动/通用操作（行走、跳跃、防御、拆投、奔跑、急退由游戏操作直接承担）；出招表只列角色招式：`Normal`（无方向单键普通技）、`Special`（方向/组合指令特殊技与回避）、`Super`（耗气/超杀停顿/超杀等级招式）、`Throw`（只有投技判定的招式）、`FollowUp`（`isFollowUp` 自动派生，不参与独立指令选招）、`Max`（`maxMode` 爆气发动及仅爆气可用的独立招式；界面显示为“爆气状态相关招式”）。
- **去重与变体**：同一 `commandId` + `allowedFrom` + 分类的近距离/远距离版本（如 Terry 的 200/205）合并为一条，`MoveIds[]` 保留全部来源；普通版与 `requiresMaxMode` 强化版同指令合并，`Conditions` 带 `HasMaxStateVariant`，`VariantNames[]` 给出强化版名称，`PowerCostInMaxMode`/`ClearsMaxMode` 给出 MAX 资源条件。站立与下蹲、空中版本因 `allowedFrom` 不同而分开显示；`FollowUp` 只出现在派生分类，带 `ParentMoveId`/`ParentNotation`。
- **名称回退顺序**：招式 JSON 的可选 `displayName`（仅 `schemaVersion: 2`，长度 1..80）→ 本地化 `move.<moveId>` → `MoveListBuilder.FallbackName(moveId, fighterId)`（去掉角色 ID 前缀和末尾数字，按驼峰拆词）。未配置名称的新角色也能显示可读条目。
- **字段**：`Category`、`Notation`（指令箭头 + A/B/C/D，支持 `aliasOf` 合并为 `A/C` 等）、`Name`、`Frames`（`起手/有效/收招`，界面逐项显示为“起手 X / 有效 Y / 收招 Z 帧”）、`PowerCost`、`PowerCostInMaxMode`、`IsFollowUp`、`ParentMoveId`、`ParentNotation`、`MoveIds[]`、`VariantNames[]`、`Conditions`（位标志：`RequiresMaxMode`、`HasMaxStateVariant`、`RequiresNoMaxMode`、`ClearsMaxMode`、`MaxTier`、`HasGuardCancel`、`RequiresNoActiveProjectiles`、`DistanceRestricted`、`AirOnly`、`CrouchOnly`、`Charge`、`AutoDerived`）。
- 出招表界面按 P1/P2 独立维护分类与滚动位置，滚动限制在真实条目范围内；外部编辑器也可直接调用 `MoveListBuilder.Build` 获得与游戏一致的指令/名称/条件表。

## 3. 最小角色示例

以下能由角色加载器读取；没有 `attacks` 判定，因此不扣血。这适合先验身份、输入和闪光，再添加命中数据。

```json
{
  "schemaVersion": 2, "fighterId": "EditorKite", "displayName": "风筝",
  "movement": {
    "walkForwardSpeed": {"numerator": 2, "denominator": 1},
    "walkBackwardSpeed": {"numerator": 3, "denominator": 2},
    "preJumpFrames": {"numerator": 3, "denominator": 1},
    "shortHopInitialVelocity": {"numerator": 4, "denominator": 1},
    "highJumpInitialVelocity": {"numerator": 13, "denominator": 2},
    "jumpGravity": {"numerator": 1, "denominator": 2},
    "horizontalJumpSpeed": {"numerator": 3, "denominator": 1}
  },
  "commands": [{
    "commandId": "KiteInput", "directions": ["Down", "DownForward", "Forward"],
    "buttons": ["LightPunch"], "maxSequenceFrames": 20, "buttonToleranceFrames": 3,
    "priority": 10, "bufferLifetimeFrames": 8, "chargeHoldFrames": 0,
    "chargeReleaseToleranceFrames": 3
  }],
  "moves": [{
    "moveId": "SignalKite", "commandId": "KiteInput", "allowedFrom": "Standing,Crouching",
    "startupFrames": 8, "activeFrames": 3, "recoveryFrames": 16,
    "powerCost": 1000, "powerCostFrame": 0, "superTier": "Normal",
    "attacks": [], "cancels": [], "throws": [], "projectiles": []
  }]
}
```

## 4. 资源接线和验收

### R16 名册与流程接口（2026-12-16）

- `roster.json` 仍为 `schemaVersion: 1`，角色战斗数据仍为 `schemaVersion: 2`；不另建角色格式。名册 `fighterId` 必须与角色文件一致且唯一，至少有一名非隐藏角色；全隐藏/空名册明确拒绝加载。仅一名角色时允许镜像及三槽重复，不要求凑足三种角色。
- 名册顺序就是选人循环顺序；每个席位独立分页（每页两项、索引/总数提示），奇数末页只有真实条目。新增角色无需更改选人代码。头像 `portrait`、立绘 `fullBody`、名称/中文名、`mode` 与 `subtitle` 都由名册读取。
- 3v3 槽位顺序就是出战顺序；上下选择槽位、左右更换该槽位角色，可重复角色。选图取消、暂停重新选人、结算重新选人均返回组队选择；重赛保留整队和地图。主菜单清理旧战斗实例和暂停/开场状态。
- `visualId` 用于预热 `data/characters/<visualId>/` 资源；战斗动画另需 `data/presentation/*.json` 中与 `fighterId` 匹配的表现配置，未配置时显示既有占位回退。只登记名册不会自动生成战斗动画。
- 组队保留原规则：胜方保留实际体力、新队员满血；每场重建战斗/输入/计时，能量沿用现有席位继承实现。本轮不改继承规则。
- 自动化夹具可传 `--ui-roster=<绝对路径>` 加载临时名册，配合 `--ui-flow-audit` 获取只读 JSON 状态；正常启动仍固定读取正式名册，无运行时热重载。验收脚本 `tools/Stage31Validation/r16_flow_check.py` 会合成 1/3/41 名角色，复用现有素材，不写入正式角色目录或用户设置。

1. 新角色给自己分配稳定的 `fighterId`、`commandId`、`moveId`。改名时同批更新引用：`fighterId` 对齐名册和动画定义；`commandId` 的引用包括别名、普通／MAX 入口、强反和保留取消；`moveId` 的引用包括取消、自动后续、动作映射、特效和音效。历史回放仍依赖原 ID，不要重用或偷偷改名。
2. 上屏时在 `data/roster.json` 登记角色文件、头像、立绘和 `visualId`；正式视觉根目录是 `data/characters/<visualId>/`，现有运行时按 `binding.json`、`manifest.json`、`atlas-###.png` 加载。产品不会打包 `data/imported-characters/` 研究目录；可选或缺失纹理不要写入硬判定。可使用 [MUGEN 资源导入](MUGEN_IMPORT.md)，但导入美术不能自动移植任意原版状态脚本；未经授权的原素材不随源码提交。不把特瑞的验证或迁移脚本当成其他角色的加载器。
3. 用 `LoadDocument` 验 JSON、`LoadCatalog` 验整个目录的身份冲突，再用 `SpriteBinding.Parse` 和 `RosterDatabase.Load` 验接线。最后实际进练习：双方向出招、检查攻击框/受击框/投技、测试命中/格挡/空挥、动作取消、资源扣减、特效是否只播一次。现有回归从 `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj` 进入。

本工程只维护数据读取、校验、战斗内核和 AI 接口，不包含独立角色编辑器 UI、任意脚本回调、自动把动画转成判定或对局内热重载接口；外部编辑器按上述接口读写 `schemaVersion: 2` JSON 即可。新机制超出现有字段时先扩展 BattleCore 和测试，再暴露给编辑器。
