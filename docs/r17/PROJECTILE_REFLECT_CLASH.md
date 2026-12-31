# NewKOF 飞行道具反射和抵消

本次从 `origin/main` 的 `2899adfc1c8d65d650cfbfb76583beedf6853039` 开始。所有角色的战斗 JSON、选人表、绑定和资源保持原样。现有角色无需填写新字段。下文的数值只用于复现测试。

## 已有依据

- [R17 复核](R17P_MECHANISM_REVIEW.md)和[机制设计](MECHANISM_DESIGN.md)规定了反射许可、原定义与当前归属分离、横向反转、主动打击消波、优先级、耐久与冻结。旧 `LegacyReversal` 命中 Helper 后标记 `Reversed` 并施加停顿，原主不变。
- [R18A 验收](../R18A_ACCEPTANCE.md)固定了抵消早于对人接触、双席镜像及反射后保留 ID 与已消耗耐久。普通 Projectile 默认可相杀，旧时间线遵循 `projectileClash`。特瑞 1020 和 1070 的出生判定和伤害锁存时点不同。
- 复用并复测同一基线上的[仓库历史实现 5d8613e](https://github.com/zziyoo/KOFWingPH/commit/5d8613e7709157108644f4542a1d8e57b6972949)，包括策略级 `clashHitbox`、高速交叉、反射次数、倍率和动态取整。本分支补齐独立的反射几何、两套分段框、出生交互、固定伤害、方向、同招多次发射、高密度事件与恢复校验。
- [现有源导入器](../../tools/MugenImporter/mugen_importer/combat.py)的通用 Projectile 路径只接受单次接触和移除，无法据此推断所有原作的优先级、反射后伤害、返波动作或多段接触。没有从 Wing、KOF 或 IKEMEN 的某一版本假定正式角色参数，也没有新增素材导入。

## 如何配置

可复制 [R17 合成角色](../examples/R17EditorExample.fighter.json)练习。下面的 JSON 都是**局部字段**。保留原招式和实体的必填字段。改变发送方时，编辑 `Fireball` 的 `projectiles[0]`。改变反波方时，编辑 `Reflect` 的 `reversals[0]`。角色文件仍使用分数坐标，X 沿当前飞行朝向，Y 向上。

### 来波

下面的字段合入 `Fireball.projectiles[0]`。这一版只发一枚。波与波使用前伸 36 的抵消框，反射使用前伸 20 的接收框，两者都不会扩大打人的范围。

```json
{
  "interaction": {
    "reflectable": true,
    "destructibleByStrikes": true,
    "clashesWithProjectiles": true,
    "clashHits": 2,
    "priority": 1,
    "maxReflections": 2,
    "freezeDuringSuperPause": true,
    "clashHitbox": {
      "minX": {"numerator": -8, "denominator": 1},
      "maxX": {"numerator": 36, "denominator": 1},
      "minY": {"numerator": -8, "denominator": 1},
      "maxY": {"numerator": 8, "denominator": 1}
    },
    "reflectionHitbox": {
      "minX": {"numerator": -5, "denominator": 1},
      "maxX": {"numerator": 20, "denominator": 1},
      "minY": {"numerator": -6, "denominator": 1},
      "maxY": {"numerator": 6, "denominator": 1}
    }
  }
}
```

### 反波招式

对方的 `reversals[]` 窗口需要时间、相对角色脚底的框和双方停顿。下面是一整个窗口。它允许反射过程中与本招普通攻击并存。一个动作内的各响应窗口必须互不重叠。

```json
{
  "firstFrame": 1, "lastFrame": 8,
  "sourceHitstop": 0, "targetHitstop": 0,
  "projectileResponse": "Reflect",
  "reflectionDamageMultiplier": 1.5,
  "reflectionDirection": "ReverseHorizontal",
  "boxes": [{
    "minX": {"numerator": -20, "denominator": 1},
    "maxX": {"numerator": 60, "denominator": 1},
    "minY": {"numerator": 0, "denominator": 1},
    "maxY": {"numerator": 100, "denominator": 1}
  }]
}
```

| 希望达到的效果 | 窗口字段 |
|---|---|
| 保留原攻击的命中伤害规则 | 省略两种伤害字段，倍率缺省 1 |
| 反射后按比例加强或减弱 | `reflectionDamageMultiplier` 接受 JSON 数值 0.1 到 10，最多六位小数 |
| 自行指定反波的命中伤害 | 删除倍率字段，写 `"reflectionFixedDamage": 73`。允许 0 到 2147483647 的整数 |
| 翻转水平飞行方向 | `ReverseHorizontal` 为缺省值 |
| 水平速度沿反波者当时的朝向 | `"reflectionDirection": "ResponderFacing"`。两种方向都保留水平速率和垂直速度，定点实体仍静止 |
| 仅消波 | 用 `"projectileResponse": "Destroy"`。来波须允许 `destructibleByStrikes`，移除反射专属伤害和方向字段 |

倍率和固定伤害只允许用于 `Reflect`，二选一，包括显式倍率 1。每次成功反射都用**最后一个窗口**替换前次设置。举例，原值 40 先乘 1.5，再被 1.25 的窗口反回，最终按 50 结算。第二次若省略伤害配置则恢复 40。

### 三连发与独立时间线

把 `Fireball.activeFrames` 改为 5，下面的字段合入同一枚定义，**整体替换**上一个例子的 `interaction`。同招第 0、2、4 个 Active 经过帧各发一次。每枚波在自身出生帧到第 7 帧可抵消，仅第 17 帧可被反射。区间闭合。动作帧、实体年龄、角色攻防帧分别计时。

```json
{
  "maxAlive": 3,
  "spawnAtActiveFrame": 0,
  "additionalSpawnFrames": [2, 4],
  "interaction": {
    "reflectable": true,
    "clashHits": 1,
    "clashSpans": [{
      "firstFrame": 0, "lastFrame": 7,
      "boxes": [{
        "minX": {"numerator": -8, "denominator": 1},
        "maxX": {"numerator": 36, "denominator": 1},
        "minY": {"numerator": -8, "denominator": 1},
        "maxY": {"numerator": 8, "denominator": 1}
      }]
    }],
    "reflectionSpans": [{
      "firstFrame": 17, "lastFrame": 17,
      "boxes": [{
        "minX": {"numerator": -8, "denominator": 1},
        "maxX": {"numerator": 36, "denominator": 1},
        "minY": {"numerator": -8, "denominator": 1},
        "maxY": {"numerator": 8, "denominator": 1}
      }]
    }]
  }
}
```

## 哪个框参与判定

| 用途 | 选择规则 |
|---|---|
| 对人命中和防御 | 普通波的 `hit` 或当前 `timeline.hitSpans[].localHitbox`。反射、消波、抵消都不修改它 |
| 波与波、普通攻击消波、Destroy | 有 `clashSpans` 时只看当前段。省略时，时间线依次查本段 `clashHitbox`、策略 `clashHitbox`、本段攻击框。普通波先看策略框再用原攻击框 |
| Reflect 的来波一侧 | 有 `reflectionSpans` 时只看当前段。否则先查 `reflectionHitbox`，缺省时兼容旧单框顺序，即本段抵消框、策略抵消框、攻击框。独立 `clashSpans` 不会扩展反射窗口 |
| Reflect 或 Destroy 的角色一侧 | 当前动作 `reversals[].boxes`。只看实际活动的窗口，沿角色当前朝向镜像 |
| 调试绘制 | [DebugBoxDrawer](../../scripts/DebugBoxDrawer.cs)对配置了 `interaction` 的波使用相同的世界坐标投影。道具橙色框表示对人攻击，紫色框表示抵消或消波，粉色框表示反射。重叠时轮廓叠加，框本身不代表结算已通过防御和无敌检查 |

分段框在 `0..lifetimeFrames-1` 内，按起点升序且不得重叠。一段至少一个正面积矩形，多框逐个测试，矩形之间的空隙不算接触。分段框可在没有攻击 HitDef 的帧生效。分段时间线有空档时该渠道关闭。单框沿用普通波有效期或现有 HitDef 的时段，时间线空档不会生成原来的 1×1 占位框。

同一渠道的单框和分段框互斥。旧 HitSpan 已带 `clashHitbox` 时，不再同时接受 `clashSpans`。反射框需要 `reflectable=true`，抵消时间线至少启用相杀或打击消波之一。`FighterDataLoader` 和 `FighterAuthoring.Load` 在加载时拒绝非法配置。`FighterAuthoringView` 可查看配置，策略对象中的坐标为定点原值，写回角色仍使用上述分数格式。

## 帧顺序和同帧冲突

1. 角色近战、反击和投技先结算。被打断后已经没有该动作的角色不能借旧框消波。角色单独的反射窗口不会反击对方拳脚。近战已命中时，同帧的一枚波仍可对同一目标独立结算。
2. 既有道具按 ID 升序推进。攻击被打断、角色收招或转向都不会重置已生成道具。寿命归零移除，普通波中心越界或低于地面移除，时间线保留原有运动截止、边界与接触后退场时钟。HitStop 的最后一个冻结 tick 仍不能反射、抵消或命中。`freezeDuringSuperPause` 控制波本身的时钟和交互，含可动角色在停顿中发出的新波。MAX 整段冻结沿用旧规则。
3. 有第 0 帧交互时间段，或显式配置了 `interaction` 且使用 `contactOnSpawnFrame` 的实体，提前生成并共同参与当帧判定。出生帧只开启写明的渠道。普通波不会因为有抵消框就在出生帧打人。旧配置仍在第 6 步后生成。图像与对人接触分开处理，特瑞 3050 的后续喷泉在 KO 演出中可继续生成，不再扣血。
4. 专用 `ReflectionHelper` 保留独立的监听、消耗一枚、新 ID 返波和延迟结算流程。普通对局按席位、动作窗口、实体 ID 先处理显式 Reflect 或 Destroy，再处理此席有效的普通攻击消波。助手专用状态不会接收通用窗口的伤害和归属记录。每枚波每帧至多响应一次，一个窗口可以处理多枚敌波。反射双方都开窗时不会同帧无限往返。角色被冻结、已被投技锁定或处于终局演出时不执行新的通用反射。
5. 按**新归属**处理异主道具对。双方都允许相杀才判定。同优先级各耗一点耐久，高优先级保留本次耐久，低优先级耗一点，归零立即退出。每个实体对每个有效 tick 至多支付一次，持续重叠可在下一有效 tick 再支付。多个对按较小 ID、较大 ID 的顺序遍历，已退场者不再与后续实体对撞。反射本身不补耐久，配置了 `targetHitstop` 的反射波要等实体停顿结束才能再接触。
6. 旧 `LegacyReversal` 只处理可用的 Helper HitDef。对人判定按 ID 从小到大取每个目标第一个实际命中或防住的实体。其余实体继续存在。普通波接触后移除，时间线记录 `HasContact`，按其退场配置播放剩余帧。抵消耐久不会让同一枚波重复打人。反射、抵消、消波本身不产生连段、回气或命中确认。

对撞和打击消波要求正面积重叠。角色响应窗口保留原 `MoveReversal` 的相接边界规则。至少一侧启用策略级 `clashHitbox` 或 `clashSpans` 时，[高速交叉检测](../../core/BattleCore/Simulation/BattleSimulation.ProjectileClash.cs)还会比较两轴在帧内重叠的共同时间区间，使用定点坐标和 Int128 交叉相乘。分时穿过、擦边、已结算后单纯飞离都不会重复扣耐久。出生、换段或刚反射时不反推不存在的路径。历史单框、对人、反射和打击消波保留帧末判定，不按分数时间全局排序。

## 数值、上限和恢复

- **参数缺省值** 不写 `interaction` 时沿用旧道具的相杀开关。写入对象后，`reflectable=false`、`destructibleByStrikes=false`、`clashesWithProjectiles=true`、`clashHits=1`、`priority=0`、`freezeDuringSuperPause=false`。耐久 1 到 64，优先级 0 到 64。仅可反射的波可设置 `maxReflections` 为 1 到 1200，省略则受寿命和每帧一次的限制。到达上限后原波继续飞行，仍可命中、抵消或被消除。
- **发射次数** `additionalSpawnFrames` 只列首次之后的 Active 经过帧，严格递增、非空且小于动作 Active 长度。一个动作最多 31 个发射位，负数、重复、越界和专用反射助手的额外发射都会被拒绝。同帧不同形状可沿用不同 `projectileTypeId`。`maxAlive` 为 1 到 8，按当前所有者与类型在发射时检查。早生成先查当时仍在场的波，旧生成在旧实体结算后检查。被拒绝的发射也记录在掩码内，角色停顿期间不会补发。反射本身不重新申请槽位。
- **归属和动态伤害** 反射保留 `ProjectileId`、`SourceMoveId`、`TypeId`、位置、剩余寿命、耐久和定义来源 `DefinitionOwner`。命中、回气、连段和 KO 采用当前 `OwnerFighterId`。出生锁存的载荷贯穿整个寿命。未锁存时只采样反射当时的有效动态段，跨段清除。空档反射不会偷取下一段的数值。分数倍率保存缩放前样本，沿用 HitDef 原有取整顺序。
- **命中伤害** 倍率模式保留原 HitDef 和反击伤害，再将反射倍率与当前所有者的输出倍率、对手承伤倍率合乘，最终统一四舍五入，按剩余体力截断。固定模式直接替换进入角色平衡倍率前的命中值，跳过原伤害表达式、原 HitDef 防御修正和额外反击伤害。反击判定、硬直、击飞、停顿、资源与防御削血仍走原流程。例如固定 41、输出 1.5、承伤 0.8 实扣 49。同条件的原削血 7 实扣 8。固定值 0 仍属一次实际接触。
- **快照** 当前普通 `BattleState` 维持 v30。新版可选字段 `ReflectionDamageUnits`、`ReflectionFixedDamage`、`IsUnscaledEntitySample`、`ReflectedBy` 在无值时省略。恢复校验 ID、归属奇偶、方向、载荷形态与版本。推进时用原招式核对寿命和预算，用最后响应的动作、窗口起点及当时朝向核对伤害与方向，并校验多次发射掩码。旧载荷仍按已有缩放语义解释。O2 v29 历史投影拒绝丢弃生效中的扩展字段。两端须使用相同程序和角色配置，旧版无法识别新字段。这些检查能验证快照中的已记录事实，不能替代完整的角色配置比对。
- **事件容量** `EventId = frame × BattleSimulation.EventIdStride + 帧内序号`。现有正式对局保留 D82 的 16。普通对局开场时按各席位的所有道具定义统计容量，有 `interaction` 或可相杀的定义各计入自身的 `maxAlive`。若使用了额外发射位、单席容量达到 16，或有交互策略且任一席容量超过 1，整场预留 4096，容纳八对八耐久波的一帧 64 对抵消。这个间距可使用到第 524287 帧，超过帧号或事件数会显式失败。每对抵消的两个 ID 在 `EventAnchor`，实际命中或防御框在 `ContactBoxes`。没有按帧内实际数量改变编号间距。
- **范围** 这里的耐久只计道具抵消。未改变近战 ContactGroup、Hurt4、强制倒地、受身、训练、原始资源导入或角色可见性。未新增追踪、斜向瞄准、任意改速、专属返波素材、多人团战或同一实体对人多段命中。所有正式角色的是否反射、倍率、固定值及等级仍按各角色证据单独决定。

## 验收记录

云端 Linux 使用 .NET SDK 8.0.428、Godot 4.7.2 .NET headless 和项目内已有战斗数据。逻辑帧从 0 开始。基线和本分支用同一环境独立构建。原作参数没有从这次合成试验回填。

### 正式角色兼容

[三版特瑞测试](../../tests/BattleCore.Tests/ProjectileWindowTerryTests.cs)从实际选人表解析角色，使用 ↓、↘、→+A/C 及左右镜像输入。单发对默认特瑞，近距 36、远距 156。双发是同一版本同帧互发。下表取自基线并在本分支逐项断言。

| 版本与输入 | 波 | 出生帧 | 近距接触帧 | 远距接触帧 | 单发实扣 | 双发 |
|---|---|---:|---:|---:|---:|---|
| default 236A | 1020 | 17 | 18 | 26 | 92 | F22 互中，各扣 92 |
| default 236C | 1020 | 21 | 22 | 26 | 107 | F22 互中，各扣 123 |
| mode1、mode2 236A | 1070 | 16 | 16 | 31 | 84 | F17 抵消，无伤害 |
| mode1、mode2 236C | 1070 | 19 | 19 | 27 | 99 | F20 抵消，无伤害 |

- **同帧近战和道具** 从两段实际输入分别取得 mode2 的 236A 与 5A 对 5C 的场上状态，只合成 F31 的时间对齐。交换席位和朝向共四种组合，每次近战扣 46、波扣 81，只有近战算反击。连段 2，对方体力 873，双方能量 155 和 2030。后续 20 帧无重复伤害。这项测试不主张玩家能在原动作收招前自然衔接这两招。
- **异角色反波** 只在内存副本为 mode2 的 1070 增加年龄 6 的反射框，为 default 的 5A 增加固定 73 的窗口。四种席位和朝向，F22 改归属，仍能从原席位查到 1050 招式。发波者最终体力 927，反波者 1000。正式 5A 没有新增反射效果。
- **终局演出** 一次完整角色回放发现第 110 局 Rugal2002 对 mode2 的 3050 第三段喷泉在 KO 演出时漏发。用独立用例复现并保留原生成时点，禁止新伤害。修正后 F1140 到 F1170 的动作时钟、发射掩码、ID 和在场记录与基线一致。

### 合成判定和回滚

- [几何测试](../../tests/BattleCore.Tests/ProjectileWindowGeometryTests.cs)用 8192 组固定种子、边界可精确落在 1/64 网格的整坐标样本，以独立的 1/128 步长逐点比较，帧末相交 275 组，仅帧内相交 4149 组，未相交 3768 组。另测分段空档、多矩形间隙、边界擦过、出生判定连续到首个移动帧、首段刚打开及反射后路径。
- [多发与迟到输入](../../tests/BattleCore.Tests/ProjectileWindowLifecycleTests.cs)分别交换两席，从四个不同帧恢复。迟到的对手出波输入把原来预测的三次命中改为三对抵消，ID 分别为 1/2、3/4、5/6。比较事件、锚点、接触框和最终快照。另测容量拒绝、停顿、零启动派生、出生帧冲突与换归属后的停顿。
- [配置和快照检查](../../tests/BattleCore.Tests/ProjectileWindowValidationTests.cs)覆盖重复键、越界和重叠时间线、错误的响应类型、互斥伤害、损坏的归属和方向、失配的角色配置、历史投影拒绝丢失字段。[多次反射与固定值](../../tests/BattleCore.Tests/ProjectileWindowResolutionTests.cs)和[动态伤害](../../tests/BattleCore.Tests/ProjectileReflectClashTests.cs)覆盖固定 0、最大值的 KO 截断、削血、资源和动态锁存。
- [Godot 场景脚本](../../tests/ProjectileInteractions/godot_duel.py)经 Boot 和 BattleScene 的按键捕获跑临时 R17 数据，包含原值、1.5 倍、固定 73、空窗、双席镜像、反射上限、再次反射覆盖奖励和三连抵消。11 组均通过，普通反射 F41 转向、F59 扣 40，1.5 倍与固定值分别扣 60、73。二次反射在 F50 更新窗口，F68 分别扣 40 或 50，三连互消发生在 F31、F33、F35。脚本检查双方血量、响应帧、结算归属和实体记录，不写入选人表。
- 对称八对八耐久波连续两帧各给出 64 个独立事件。另一组用同一招同时发 17 个旧式类型，分别对 17 个旧式类型、左侧单枚高耐久波和右侧单枚高耐久波。最初左右两种混合场景都在 F6 的第 17 个事件超出 D82 上限。修正后每组都完整返回 17 对。
- 上文三段 JSON 实际合入 R17 副本，经运行时与编辑器加载。默认初态 F0 轻脚发波、F21 对手重拳反波，F25 反射、F46 命中扣 60。换成固定值和 `ResponderFacing` 后扣 73。改成文中的三连发，双方 F0 一起轻脚，在 F12、F14、F16 抵消。该示例的抵消时间段和 Godot 脚本的单帧试验不同。

带 `--terry` 时另从选人表读取三版特瑞。渲染帧 28 开始输入，对应此 Boot 场景的 F19，故上表帧号加 19。六场直接使用原版战斗文件，另两场仅为临时副本开启固定 73 的反射。副本中的 1070 在 F41 前后保持 ID 1，反射后速度水平分量从 ±4 改为 ∓4，剩余寿命从 296 减到 295。两场均在 F49 返波命中，P1 发波后体力为 927 / 1000，P2 发波后为 1000 / 927。共 19 场通过。

### 固定种子连续对战

[连续对战测试](../../tests/BattleCore.Tests/ProjectileWindowStressTests.cs)使用 `492311 + 场次序号` 生成输入，轮换速度、优先级、耐久、停顿、几何、反射方式和四个发射时点。每帧将持续运行的结果和另一台刚恢复快照的模拟器比较，交替使用当前与历史写入器，同时检查输入、事件 ID 单调性、锚点、接触、接触框、原状态未变和输出快照字节。该测试使用合成对局，数值只为确认场景确实覆盖相应路径。

| 运行方式 | 场次 × 帧 | 发射 | 同屏峰值 | 抵消 | 反射 | 打击消波 | 命中 | 防御 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 缺省 | 8 × 120 | 117 | 8 | 85 | 19 | 3 | 60 | 0 |
| 完整 | 40 × 480 | 2485 | 10 | 1237 | 359 | 41 | 1667 | 2 |

### 复跑方法

从仓库根目录运行。先安装 .NET 8 并恢复项目依赖。Godot 命令使用 .NET 版可执行文件的绝对路径。测试目录、角色文件和外部测试依赖遵循[项目集成说明](../integration-q/README.md)。其中两个本地程序测试图取自项目历史对象 `5bc102c386b900cfa2777f630bafb5b89cc414d2:tools/R19F/art/` 的 `LanternPilot.svg`、`atlas-000.png`，只在测试副本的忽略目录使用。涉及 Q7 历史证据的测试还需要本地 Git 对象 `fd902324d49f0dffdced7578800fca804f4efe2c`。本分支只提交源码、测试和文档。

```bash
dotnet build tests/BattleCore.Tests -c Release
filter='FullyQualifiedName~ProjectileWindowTests|FullyQualifiedName~ProjectileReflectClashTests|FullyQualifiedName~ProjectileMatchReplayTests|FullyQualifiedName~R17ProjectileInteractionTests|FullyQualifiedName~ReflectionHelperTests|FullyQualifiedName~FighterBalanceEntityTests|FullyQualifiedName~ProjectileDebugBoxTests'
dotnet test tests/BattleCore.Tests -c Release --no-build --filter "$filter"
NEWKOF_PROJECTILE_STRESS=1 dotnet test tests/BattleCore.Tests -c Release --no-build --filter FullyQualifiedName~SeededVolleys
dotnet run -c Release --project tests/MechanicsRollback
dotnet build NewKOF.csproj
"$GODOT" --headless --import --path "$PWD"
python3 tests/ProjectileInteractions/godot_duel.py --binary "$GODOT" --project "$PWD" --terry
```

以下是离线 N、N2 与角色矩阵命令。在基线与候选源码树各跑一次，分别保留 `out`，对比两树的同名输出。N2 只链接历史 L2 输入带和校验依赖，未连接网络。若要在每一步中断言基线输入及结果，可将基线的 `roster.bin` 路径作为最后一条命令的第三个程序参数。

```bash
out=$(mktemp -d)
echo "$out"
l2="$out/l2"
for src in core/BattleCore/Netplay/TerryDemo.cs core/BattleCore/State/BattleCheckpoint.cs
do
    mkdir -p "$l2/$(dirname "$src")"
    git show "338caaad3128935817ea2b2597fe750ad1aa7d56:$src" > "$l2/$src"
done
dotnet build tests/CombatReplay -c Release
dotnet build tests/CombatReplayN2 -c Release -p:L2Root="$l2"
for lane in off on
do
    dotnet tests/CombatReplay/bin/Release/net8.0/CombatReplay.dll \
        "$PWD" "$out/n-$lane.jsonl" "$lane"
    dotnet tests/CombatReplayN2/bin/Release/net8.0/CombatReplayN2.dll \
        "$PWD" "$PWD" "$out/n2-$lane.jsonl" "n2-$lane" "$out/n2-off.checkpoints"
done
cmp "$out/n-off.jsonl" "$out/n-on.jsonl"
cmp "$out/n2-off.jsonl" "$out/n2-on.jsonl"
dotnet run -c Release --project tools/RosterReplay -- "$PWD" "$out/roster.bin"
```

### 回放结果

下列 7 份输出分别与同机新生成的 `2899adfc` 基线逐字节相同。N 与 N2 各自的表现开关两条轨迹也相同。N / N2 / RosterReplay 记录旧角色的兼容性，运行时带反射扩展的对局另由上面的逐帧快照和迟到输入用例验证。

| 输出 | 实测覆盖 | SHA-256 |
|---|---|---|
| `n-off.jsonl`、`n-on.jsonl` | 9 个脚本，1466 逻辑帧 | `90848509c9ad025e86f1398b612bf0a824d637009c6dac5239bf3ef3862625b5` |
| `n2-off.jsonl`、`n2-on.jsonl` | 每条 7202 帧，356 个事件，6 次 KO | `4af9fe3433b6e8bb8bae7dd8f0dbe6a5ea56820c4e1ed519a475e6cb2333c538` |
| `n2-off.checkpoints` | 离线逐帧校验，Linux 换行 | `17e4c04b52091bd3233826325c014b36a6973e0f9d6af329003d327e74d9ae6e` |
| `n2-on.jsonl.poses` | 120 个表现采样 | `7706fabd811b8ec5c5bedda54deb7ae019efb4dc5b81b9544a3934ffa5a22e06` |
| `roster.bin` | 9 个角色定义 × 9 个对手 × 2 套规则，162 局，316087 帧 | `982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0` |

[角色回放工具](../../tools/RosterReplay/Program.cs)读取角色表全部定义及 `data/fighters` 下的测试角色，包含未对玩家开放的定义。逐帧比较双方 AI 输入和步骤结果摘要，道具相关事件为 468 次命中、245 次防御、8 次抵消。另跑 [MechanicsRollback](../../tests/MechanicsRollback/Program.cs) 16 个用例，768 个确认帧和 232 个回滚重算帧，两种快照写入器均能恢复推进。

### 测试总表和未验收范围

| 范围 | 总数 | 通过 | 失败 | 跳过 |
|---|---:|---:|---:|---:|
| `2899adfc` 全量 | 7058 | 6932 | 100 | 26 |
| 本分支全量 | 7197 | 7071 | 100 | 26 |
| 本分支专项 | 236 | 236 | 0 | 0 |

专项已包含在全量里。全量命令为 `dotnet test tests/BattleCore.Tests -c Release --no-build --logger trx`。逐项比较两份 TRX，保留重复项，错误消息只归一化两棵源码树的路径前缀。原有测试名、结果和失败消息完全匹配。新增 139 项全部通过，其中 42 项来自同仓历史候选，97 项在本分支补充。完整连续对战为同一用例的额外运行，不重复计数。

**全量仍未通过。** 两边都缺少 42 项所需的 default / mode2 `manifest.json`，并缺少旧 Stage32、Stage33、投技导入产物，分别影响 31、12、15 项。26 个跳过项沿用原测试条件。未替换缺失数据，未修改或屏蔽这些测试。历史套件中还存在缺数据时提前返回的测试，通过数不能替代对原始资源的验收。

**未覆盖** 授权原始资源的重新导入与逐帧原版对照、精灵和特效的目视验收、Windows 实机、跨版本或真实在线联机。测试没有改变任何正式角色的平衡值，也没有把合成窗口及反射倍率认定为某个 KOF 版本的原始规则。
