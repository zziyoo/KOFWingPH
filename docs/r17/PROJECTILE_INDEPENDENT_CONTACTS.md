# 多枚独立飞行道具的接触、限制与回滚

父提交 `74fd3a2d94a93cfa13886c7efe0e8ce65e36f027`。本次只增加公开合成测试、只读探针和本说明。

**多枚各一击可以沿用现有实体和时间线。** 同拍发射的两枚波能依次命中同一地面目标。连续打防还取决于防守配置。指定来源的追击限制取决于被击者的反应阶段、发起者和取样时刻，单凭离地不足以判定。未查私有原包，`Hurt4` 与现有 `LaunchReaction` 的对应关系未知。没有配置具体招式，没有新增同一实体多击能力。

## 共用发射脚本的原生和 Godot 实测

[合成器](../../tests/ProjectileInteractions/independent_fixture.py)从公开 `generic-import/interactions` 样例生成两份发射源。每个控制器单独设置 `projhits=1`、`projremove=1` 和 `projpriority=2`。三个源编号依次为 9、10、11，寿命 12、15、9，命中伤害 45、50、55，防御扣血 2、3、4。每个实体独立结算。两个运行环境共享发射方的 CMD/CNS 和 AIR 文本，仍各有自己的受方状态和输入。源审核摘要按两枚、三枚顺序为

```text
6c144bb36374de054083b01ef541a2e7f6850a28e8b012dfc3d2a1c455735953
5f47b4f00746d21b92cfbba60fc32a5dc0e375dfca265fcde3404b840c05fcd5
```

[F0 取发招拍的原生对照](../../tests/ProjectileInteractions/reference_independent.py)用空白角色、原生控制器和完整 action。双方位于 ±40，弹体水平偏移 39、每拍前进 6，出生拍中心位于朝向一侧的 5。原生只改受方动作 0 的 Clsn2 半宽做配对实验。半宽 10 时攻击框最右端依次为 19、25、31，受方面向攻击者的一边在 30，F7 才相交。半宽 30 时该边在 10，F5 即相交。换席镜像结果一致。

[Boot 对照](../../tests/ProjectileInteractions/independent_duel.py)每组通过 `mugen_importer.combat` 导入双方，用 `ikemenSingleHit` 审核和临时 `--p1-fighter-file`、`--p2-fighter-file` 直读产物。发招在逻辑帧 19，表中 F5 对应逻辑帧 24。Core [缺省受击框半宽](../../core/BattleCore/Combat/HitDetection.cs#L34-L50)为 30。每席覆盖不防、按住下后、同输入显式启用受方 `fighter.retainProjectileGuard`。未改导出的角色文件，未入名单。对照逐拍检查逻辑 19 至 89 的生命、实体编号、位置、速度和寿命，并核对完整事件及能量变动。防御事件的 Amount 为硬直 8，削血从生命变化取证。

| 每枚出生 | 原生半宽 10 接触 | 原生半宽 30 与 Boot 接触 | 站立被击后生命 | 原生全防及 Boot 显式保防后生命 | Boot 缺省按防后生命 |
|---|---|---|---|---|---|
| F5、5 | F7、8 | F5、6 | 905 | 995 | 948 |
| F5、7、10 | F7、9、12 | F5、7、10 | 850 | 991 | 893 |

- 缺省按防时首枚成功防御，后续在防御硬直内转为命中。开启现有保防配置后，后续实体仍各触发一次防御。原生合成受方按后并留在 150。两者没有验证所有防御姿势、自动防御或松键规则。
- 以三枚为例，包含入招 20，全中时双方能量最终为 110 和 36，全防为 50 和 24。两边接触顺序及这些终值相同。Core 在接触当拍扣血、加能。这里原生在下一拍实际支付，出生拍还比 Core 先扣一拍 TTL。不能直接对齐整份快照。
- [导入负例](../../tools/MugenImporter/tests/test_projectile_multicontact_boundary.py)每次改写后重新固定审核摘要。审核路径拒绝多击、动态或重复 `projhits`、不移除、未映射 `projmisstime`、`hitonce`、`numhits`、命中资格和未翻译的击飞等。`multiContact` 盘点位并不覆盖所有未知字段。老路径允许报告不完整，但测试要求不能凭空产生替代攻击。两个同时发射的控制器中只要一个越界，审核路径也不得残留已链接的一半。现有 `ContactGroup` 仍为 0。

## 原生同拍顺序与指定反应

静止组在 P1 自身参考点水平偏移 80、纵向 −30 放置两枚或三枚波，攻击框持续重叠。伤害 40、17、11，削血 3、1、2。比较全部同源编号 9 和不同编号 9、10、11，同拍出生和相隔三拍出生，以及临界寿命。固定 [Ikemen GO 5dac5ca](https://github.com/ikemen-engine/Ikemen-GO/tree/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0)，合成角色声明 MUGEN 1.1。以下结论只适用于这一构建与这些样本。

| 三枚情形 | F5 同拍出生的接触 | F5、8、11 出生的接触 | 可区分的行为 |
|---|---|---|---|
| 站地、普通硬直 | F5、6、7 | F5、8、11 | 后续能中 5000，余 932 |
| 防御 | F5、6、7 | F5、8、11 | 后续能打防 150，余 994 |
| 普通空中或允许追击的挑空 | F5、6、7 | F5、8、11 | 5020 普通硬直或 5031 带 fall 标记，MAF 允许 |
| 指定合成 5030 屏蔽 SP | 仅 F5 | 仅 F5 | 余 960，后两枚仍在范围内直至寿终 |
| F9 从 5030 切到 5031 | F5、9、10 | F5、9、11 | 仍在空中，限制解除当拍第二枚可中 |
| MA 缺 F 且有 fall 标记 | 仅 F5 | 仅 F5 | 广义资格限制，还会挡住带标记的站立样本 |

1. 三枚同生时，发射方 `-1` 和正状态发射前读 0，正状态发射后读 3，碰撞后有效数为 2。第一枚命中后实体行仍在，后续 301 动画不占有效数。`NumProjID` 按源编号聚合，同号仍有独立预算。`ProjHitTime` 等[最近接触查询](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L6304-L6343)不能充当逐枚事件账本。
2. [逐受方、逐 playerNo 的遍历](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14346-L14512)会在通过资格和框相交检查的 AP 投射物后挡住同组后续 AP。该标志的设置位于非零 hitResult 的分支之外。反转创建顺序，17 先于 40 支付。首枚 SP 被受方临时排除时，同拍第二枚 NP 能中，下一拍 SP 再中。不能据此推广成所有攻击全局每拍只中一次。
3. 5030 和 5031 使用相同受击框、空中类型、受击类型和初始速度。限制样本仅在 5030 逐拍执行 `NotHitBy` 排除 SP。这是属性过滤，没有限定所有者。F9 受方 `-1` 读 5030，正状态控制器读 5031，二者 GameTime 同为 14。Y 为 −4、hittmp 仍为 2。F5 生的第二枚寿命 4 时 F9 已进入 302，寿命 5 时 F9 能中。普通地面组边界相应为寿命 1 和 2。
4. [姿态、F 与减号的检查](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L11100-L11139)分别读取状态类型和 [hittmp](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12876-L12888)。`MAF-` 连普通受击和防御硬直也会排除。上述任一简写均不足以证明某个角色专用状态的映射。

## Core 反应与录像

[Core 测试](../../tests/BattleCore.Tests/ProjectileMultiContactBoundaryTests.cs)复用公开 ContactGroup 示例和 Orb。它们是直接编写的 Core 配置，独立于上面的 CLI 样例。

- [接触解析](../../core/BattleCore/Simulation/BattleSimulation.cs#L3996-L4059)在同一目标本拍已被命中或打防后留下其余实体。时间线 `HasContact` 锁定本实体。专门让实体不随接触删除，F1 接触后 F5 的新框不能再支付。把早期框移远，同一实体 F5 可付 45。两个源编号都为 9 的独立实体去掉空场门槛后可在 F1、F2 各付一次。地面余 940，保防余 994。这里用命中定义的 `retainsGroundGuardOnFollowup`，只在 F1 输入后方向。
- `respectsAirFollowupRestriction` 读取本拍开始时的 [LaunchReactionState](../../core/BattleCore/State/LaunchReactionState.cs#L30-L42)。同时要求 `suppressOwnerProjectilesDuringFall`、`LaunchOwner` 匹配和 Shake、Lift、Rise、Fall 之一。普通打飞 F6 穿地，F7 进入 Impact 时仍读旧阶段，F8 第二枚才中。此样本没有另行排除倒地受方。原生 5030 的属性过滤可在本拍解除，两者不能互换。
- 若配置 `allowOwnerProjectilesOnCounter`，反击首发留下 `LaunchOwner=-1`。F2 双方已有高度差，第二枚仍能中，新的非反击恢复实际来源。不能以单个“空中”位禁止所有后续。16 次直接执行共 224 步，在 F1、4、6 后恢复 48 个检查点，逐步比较 448 次事件、接触框、哈希及完整序列化状态。

### 迟到输入

双席各三场，D2/W8，每场 60 拍。两个同号实体 F3 出生，第三枚 F5 出生。发射方 F2 输入到时钟 10 才交给对端，受方 F3 输入到时钟 11 才交给另一端。两端分别先预测，窗口到限后注入真实输入并重复投递。每场保留一次直接执行和两份仅确认帧的 NKMR，逐场核对三份整档 SHA-256 相同。

| 纠正路径 | 最终接触 | 生命 / 攻守能量 |
|---|---|---|
| F3 按后，随后松开，显式保防 | F3、4、5 均防御 | 991 / 30、24 |
| F2 按后，F3 松开，撤销预测的三次防御 | F3、4、5 均命中 | 910 / 90、36 |
| F3 受方出招，首枚成为反击 | F3、4 命中，F5 第三枚受限，F12 才中 45 | 895 / 90、36 |

反击组最初按 F11 写断言，两席均失败。第二次击飞从地面以上 2 单位开始，F10 穿地，F11 进入 Impact，F12 才可接触。纠正后的测试固定阶段和实体编号，并检查纠正前的预测曾在 F10 让第二枚接触。没有调整战斗时钟。合计两端 720 帧确认，12 次满窗回滚、96 步重演。18 份临时录像重新读取并重播 1,080 步，逐帧比较输入、事件、接触框和检查点。没有重复支付。

## 单枚波的多次接触诊断

[原生矩阵](../../tests/ProjectileInteractions/reference_multicontact.py)用同一探针单独测量，默认三次预算、间隔 3、寿命 12。此组不能作为给多枚各一击的招式增加单体多击的依据。

| 条件 | 样本结果 |
|---|---|
| `projmisstime` 缺省、0、1、2、3、5 | 对前三种均为 F5、6、7。其余依次为 F5、7、9 和 F5、8、11 及 F5、10、15。全防同序。三次普通命中余 880，三次防御余 991 |
| `hitonce=1`、双 Clsn1、`numhits=3` | 前两组仍是三次各扣 40。只给一次 `projhits` 加 `numhits=3` 时仅 F5 扣一笔 40，连击显示 3 |
| 防御中断 | 松键仍留在 150 时后续继续防。F7 强制退至 0 时 F8 和 F11 转为命中，余 917 |
| 弹体停顿 2，间隔 0、1、3 | F5、7、9 或 F5、8、11 或 F5、10、15。仅受方震动 4 时默认序列不变 |
| Pause 或 SuperPause 冻结 F7 至 F9 | 间隔 3 的接触变成 F5、11、14。间隔 2 时 F7 已就绪仍接触，F7 至 F9 接触时钟连续为零，只挂一笔。F8 加能，F10 扣血，下一次 F12 |
| 寿命与再发 | 寿命 6 只中 F5、8，7 允许 F11。用 `NumProj` 或 `NumProjID(9)` 判空，F11 耗尽后 F12 同号新波与 301 残影共存。`projremove=0` 可耗尽后仍占有效数，寿命 8 的两击样本 F8 耗尽，F13 失活，F14 才能重发 |
| 对撞与消波 | 双方等优先、各三次，F5、6、7 连续消耗，F8 显示 303。二点对一点的一击波，胜者先减优先点，再命中玩家，三次剩二次。同优先时先减一次再命中，剩一次。F6 在接触等待期也可对撞。`hitflag=P` 的取消可令尚有次数的整枚失活 |
| Helper、反制和反射 | Helper 的一次 `HitDef` 即使 `hitonce=0` 也只中该目标一次，Time=3 重发后再中。Helper 和波同拍可挂 17+40。相同反制框的普通 `ReversalDef` 能反制该 Helper，未改变波的所有者。`projreflection=1` 对应[地面倒影](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L3361-L3373)，未证明任何多击改主规则 |

[先对撞后角色碰撞](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2706-L2714)，[对撞扣点或扣次数](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L2940-L2958)，之后[弹体 tick](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L3178-L3227)消费接触标记、设置间隔、扣次数。在未暂停且弹体无 hitpause 时当拍即递减间隔和 TTL。单一“距上一击拍数”无法表示这些状态。

**支付反例仍成立。** 同一发射源，仅使受方 5000 在 Time=0 或 1 退出。两组至 F5 采样相同，接触都在 F5、8、11，末值双方能量均 110、36，生命却分别为 1,000 和 880。另一个受方 F6 转消波状态的样本中，F5 挂账 40 未实际扣血，双方能量仍变为 50、12。详见[支付时钟](PROJECTILE_PAYMENT_CLOCK.md)。未开放统一延后一拍的支付方式。

### 兼容与拒绝边界

只有在另案能证明受方支付条件、同拍资格和所有权变更时才适合考虑多击导入。待验证的最小候选可以先限定固定 P1、自身单个静止实体、单一合格受方、显式整数次数与间隔、移除开启。仍需对碰撞取消、暂停、受击退出和清局给出可核查的行为。遇到未覆盖条件应拒绝。没有新增任何可用字段。

若以后引入该策略，应将源校验摘要、剩余次数、接触等待、弹体停顿、资格、所有者、失活原因和实际支付所需的受方状态纳入确定性契约。以运行时实体区分同号重发，分清优先点、对撞消耗和对人接触。回滚必须恢复支付前后的状态，确认流及录像仅提交一次。旧格式与默认无扩展哈希必须保留，不能复用接触组、改写 `HasContact` 或静默忽略新数据。本次未更改战斗状态版本、PRJ1、PRM1、wire 3、snapshot 2、NKMR v1 或网络配置。

## 验证与复跑

Linux amd64，Go 1.27.0，Python 3.12，.NET SDK 8.0.428，Godot 4.7.2 Mono。沿用[固定 98 文件清单与构建准备](PROJECTILE_P1_FLIGHT.md#复跑)，独立导出 `3b48549f6352baf0e5c296e24c96aa5cc42cbd2c` 的 PublicNative。没有替换旧 pin。新 [Go 探针](../../tests/ProjectileInteractions/multicontact_test.go.in)与固定初始化拼接后 SHA-256 为 `91a022b83d160638e4fe2fee913669f77268a3765ca6110ad56a486d1d374874`。每组包含原样运行和加入观察用 VarSet 的独立进程。原生 tick 0 至 42 均在 action 之后、cueDraw 之前采样，除专用观察寄存器外比较所有采样字段。输入在 tick 5，定义为 F0。没有直接写入实体或回填未来状态。

| 门禁 | 本轮通过 | 标准输出 SHA-256 |
|---|---|---|
| 独立波 | 静止 120 组、共享发射源 16 组，共 272 次运行 | `7c60a0360efb2ec28640ddf4226caa1490266ff256c55bc062f1e648c4193258` |
| 另项通用诊断 | 65 种 × 双席，130 组、260 次运行 | `d31e601dddb3dbf5473b2127508f710b5ca13899baee511265a665cd0b36cfdb` |
| 原有支付鉴证 | 69 组、138 次运行，与父本逐字节一致 | `ce8358dd884e1c7cc2b1230109bc330ac5414448b6c5e6508b22e56085a050b9` |
| Boot | 12 场，双席合计 852 个逐拍生命与实体状态对照 | `2ac7aef1b157f4e453179bf63c8eea4a284a2a5d79c3a9e7296fc61b963816f8` |

静止组每席合计 148 枚、122 次接触。独立观测复算的矩阵摘要与成对执行相同。另在临时数据上逐项改坏计数、实体行、接触、受方状态、来源、生命或能量，9 个独立波反例均被拒绝。未上传原始采样。复用父本已构建的隔离 Debug 工程，核对脚本、Core、工程文件共 333 份源码或配置与本次树相同。

导入相关 Python 69/69。Release 相关筛选 1,107/1,107，含新增 14/14。对照留存的精确父本 1,093 项，32 项旧输出相同，含 22 份录像摘要。另以 7339ca9 的 TRX 跑[原联合门禁](../../tools/rollback_projectile_l9_gate.py)，旧矩阵 104,824 次检查、5,184 个事件、3,762 批和 11,968 步重演相同。新增 6 场输出按字典序每行一个 LF 的 SHA-256 为 `00e0d109fe7c01dc1ec7c1b54c48d3f82fb4d807c639884c57c95cc6709883c0`。

按上面的构建准备设置 `work`、`native`、`GO`。`GO` 指向 Go 可执行文件。`GAME` 指向隔离导入并编译的 Debug 工程，`GODOT` 为 Godot .NET 可执行文件。`BASE` 指向直接父本目录。两个目录均按[联合测试说明](../ROLLBACK_L9_PROJECTILE.md#复跑)准备公开测试依赖，`PRE_L9_TRX` 为该说明中 7339ca9 的同筛选结果。新运行目录不得复用。

```bash
set -euo pipefail
out=$(mktemp -d)
for name in independent multicontact payment
do
  python3 -B "tests/ProjectileInteractions/reference_$name.py" \
    --engine "$work/engine" --public-native "$native" --go "$GO" \
    --cache "$work/cache" --sysroot "$work/deps" --work "$out/$name" > "$out/$name.json"
done
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_projectile_multicontact_boundary test_projectile_p1 test_projectile_owner_active \
  test_projectile_removal test_projectile_priority test_projectile_interactions \
  test_projectile_audit test_projectile_timing
python3 -B tests/ProjectileInteractions/independent_duel.py \
  --binary "$GODOT" --project "$GAME" > "$out/boot.log"
sha256sum "$out"/*.json "$out/boot.log"

export NEWKOF_ROLLBACK_TRACE=1
cases=$(sed -n "s/^cases='\\(.*\\)'/\\1/p" docs/r17/PROJECTILE_OWNER_ACTIVE.md)
test -n "$cases"
dotnet test "$BASE/tests/BattleCore.Tests" -c Release --filter "$cases" \
  --logger 'trx;LogFileName=base.trx' --results-directory "$out"
dotnet test tests/BattleCore.Tests -c Release --filter "$cases" \
  --logger 'trx;LogFileName=candidate.trx' --results-directory "$out"
python3 -B tools/rollback_projectile_l9_gate.py "$PRE_L9_TRX" "$out/candidate.trx"
PYTHONPATH=tools python3 -B - "$out/base.trx" "$out/candidate.trx" <<'PY'
from rollback_removal_gate import read
import sys
b, old = read(sys.argv[1])
a, new = read(sys.argv[2])
assert not b-a and (a-b).total() == 14
assert all('ProjectileMultiContactBoundaryTests.' in k for k in a-b)
assert new == old and sum('sha256=' in v for v in new.values()) == 22
PY
sed -n 's/.*<StdOut>\(P[12] .*frames=60 replayed=16 sha256=[0-9A-F]*\)<\/StdOut>.*/\1/p' \
  "$out/candidate.trx" | LC_ALL=C sort | sha256sum
```

仍未验证私有角色、原作专用反应、一般 Helper 程序、槽饱和、多人多目标、改主后剩余多击预算或未知动态字段。沿用既有筛选，缺生成配置的 Stage33Mode2WaveTests 未纳入，没有跑全 Core 或整套历史 N/N2 导出。回滚使用同进程双端。没有实际联网、硬件渲染、性能或正式包验证。
