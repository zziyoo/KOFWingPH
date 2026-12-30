# Q233-K　京落空后的方向指令消费与再次出拳

唯一父版本为 [Q231-K](../integration-q231-k/README.md) 的 `8430170e25153c42c417af3ec8295a55cd98e7d6`。新入口 [ParseBufferRestartSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.BufferRestart.cs) 在原有京与古利查力度混合首局中接通较早的再次前进、松前并按 X。既有入口继续使用原有的保守窗口。

**F517 前进、F518 松前按 X 成立。** 两席均在 F520 接触，F521 付款一次，F534 京回 0，F542 受方回 0。没有普通技前置命中。开场原有的 Helper 支付仍在历史中。本次仍为隐藏入口，整包闭合 **0/5**。

## 方向命令为何结束

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。源检查从授权 ZIP 重新编译水平命令窗口并核对 Q173 已绑定产品，检查京的 CMD 与 −1 控制器顺序。该入口的水平 X 组合命令仅有 `~F,B,F,x`，时间 25。双前为 10。−1 第 511 行的 2000 在 1090 行的 205 和 1101 行的 200 前。当前姿态检查出招前缘整数距离是否小于 18，实际接触另由显示帧碰撞框决定。

[SourceReleaseClock](../../core/BattleCore/Input/SourceReleaseClock.cs) 复现该指令在单方向或 X、无暂停、朝向固定时的步骤。依据引擎 `src/input.go` 的 IsDirToButton、2389 行附近循环顺序和 2528 行起的 Clear 与 Step，以及 `src/compiler.go` 8700 行附近的默认单步时限。

1. 输入每拍采样一次，先更新完成步骤的年龄，单步超过 25 才过期。按住同一方向不会反复产生按下边沿。
2. 先检查末段的前与 X，再检查起始的松前与后。松前和新按后可以同拍匹配。新的松前会重启总时钟。总时钟到限时，先尝试匹配，再清除未完成的步骤。
3. 最终 X 匹配时，已完成的步骤一并清除。同一拍产生的松前也不能留给下一条指令。动作能否发动由后续的原版 −1 判定。气量不足仍消耗这次命令。
4. 原有 [SourceDoubleTapClock](../../core/BattleCore/Input/SourceDoubleTapClock.cs) 单独核对双前。前次按钮边沿已清除旧双前前缀，本轮 F503 和 F504 的新按前都能进入 20。没有全局缩短双前窗口。

旧入口把 F492 最后一次按住后方向保留到 F518，用 25 加一拍余量拒绝可能混入的指令。新入口只在首个普通技确已落空、旧输入已经消费、没有新的反方向边沿、当前步行经过验证的范围内重新计算。依据既有的 Forward、Turn、Press 和步行起点重建短输入序列，实时选择和读档后的选择历史共用同一个判定。新存档版本为 `Q233/C/BufferRestart`，关闭时不序列化新能力。没有存入未来判定、接触结果或原生坐标。

## 双席实测

拍号从零开始。主体从已验证的开场与 Helper 恢复后 F386 起前进 50 拍，对手从 F432 起前进 61 拍。F480 京按前，F481 至 F492 按后，F493 再按前，F494 松前按 X。原生缓冲包含 x 和 Orochinagi，剩余 0 气，选择 200，F496 至 F498 全部落空。F502 拍末收招。

| 帧 | 输入、状态与接触 | 结果 |
| ---: | --- | --- |
| 517 | 重新按前，20 的第 1 拍 | 京位置从 96.66987 到 99.26987，对手 170.13963，按京朝向归一 |
| 518 | 松前按 X，20 先制动回 0，−1 只读 x | 读取前缘距离 36，选 200，Time 1，速度清零 |
| 520 | 第一个活动拍，原受方从待机进 5000 | 只写 touch，京定格余 8，受方生命 950、气量 150 |
| 521 | 按序结算 | 京加 16 气，受方扣 23 生命再加 13 气，结果 927 和 163 |
| 531 | 受方进入 5001 | 位置 174.63963，局部速度位型 c074cccd |
| 534 | 京回 0 | 受方仍在滑行，位置 184.47945 |
| 539、542 | 受方先停速，随后回 0 | 位置 192.70064，未重复支付 |

同一物理计划在两个席位上分别使用右、左作为前方向。以下完整路线均从开场运行到空地上限 700 拍。

| 首次再前进 | X | 状态 | 接触 | 京与对手恢复 |
| ---: | ---: | --- | --- | --- |
| 503、504、505 | 504、505、506 | 200 | 506、507、508 | 520/528、521/529、522/530 |
| 510 | 511 | 200 | 513 | 527/535 |
| 516、517、518 | 517、518、519 | 200 | 519、520、521 | 533/541、534/542、535/543 |
| 515，双方先各少走一拍 | 518 | 200 | 间距 37.069771，落空 | 526，对手始终待机 |
| 514，双方先各少走一拍 | 518 | 200 | 间距 34.469772，520 命中 | 534/542 |
| 510、509 | 518 | 200、205 | 间距 18.669777、16.069778，均 520 命中 | 534/542 |

Q231 对首两种较早的前方向边沿在 F503、F504 拒绝，其余提前路线在 X 拍拒绝未决的反向输入。F519 的旧成功对照保持。实际近拳判断先成功时只读一次 x，远拳会读两次，原生检查分别核对。

## 保留拒绝与命令对照

- F502 已按前时，槽开始仍在上次攻击中，原生 F503 的 X 落空。新入口在 F502 拒绝。F517 单按后、F517 前再 F518 后、F515 前再 F516 后，分别在 F517、F518、F516 停止发布。最后一例接着 F517 前、F518 X，原生再次识别完整超杀指令，0 气回退 200，F520 命中。它和本轮接通的单次前进路线结果相似，命令读取不同。重按反方向后的完整会话是下一个缺口。
- 独立的原生气量对照中，开局分别为 1999、2000，第一次超杀后余 999、1000。相同 F494 指令分别选择 200 和 2000。后者扣气并由新 Helper 在 F544 接触、F545 扣 250 生命并给受方加 150 气。仅证明当前生命和变量下的分支。特殊低生命条件未扩展。
- 计时对照固定 F480 前、F481 转后。第 24 拍转前再按 X 仍完成，第 25、26 拍才转前则不完成。固定 F493 转前但不在 F494 按 X 时，该拍只有松前，原生总时钟重新开始。末段前方向的单步年龄 24、25 时按 X 均完成，26 时失效。按最初松前计算的第 26 拍仍可识别，单一总年龄不足以描述此行为。
- 上述反方向、计时与气量对照都比较原生与独立命令时钟。新会话没有放行这些额外动作。Q170 既有气量路线单独复跑。不外推到任意键组合、受击中追加指令、跨身、KO 或换局。板边 940 拍、六次接触、两次 BB 上限、现代对战和正式角色可见性不变。

## 运行证据

[原生采集和断言](../../tools/Q219/native_buffer_restart.py) 使用 Q193 已有的两个独立构建。观察器 SHA-256 分别为 `8890c8385b0c91c38aa86094ae825661031f2792eb4e7d46f339109dc08ac0db` 和 `8bc78c438aa043c43710b561287339fe3c55323613f1aaabdaa76fa5f8d94994`。每组物理脚本在两个构建上分别执行，另将转前与末段超时的相邻样本补齐。录制完成后按统一顺序验收。

- 26 组双席，每轮原生 52 场、48,880 拍。两轮 715,570 行归一化记录逐行相同，SHA-256 为 `032bf39fd6e0bdc066818c39dd8ae5930561f3584d05e12e416c604be2227bce`。记录只用于比较，不参与 BattleSimulation 状态推进。
- [组件对照](../../tools/Q175/RouteCheck/ReleaseCases.cs) 对 52 场分别从 F480 到 F539 输入独立生成的物理键。每轮检查 3,120 拍、48 次组合命令完成和 4 次非法输入。该计数包括不同命令资格和反方向的原生对照，不能当作新增可玩场次。
- [实战逐拍对照](../../tools/Q175/RouteCheck/WallCases.cs) 使用 BattleSession.StepExact。22 场完整运行 15,400 拍，其中 20 场早于 Q231 可用边界，2 场为 F519 旧成功对照。8 个拒绝前缀共 4,106 拍。每轮将拍前 BattleCheckpoint 在另一实例复算 19,506 次，比较状态字节、请求、事件和接触写入。未做原生存档恢复。
- 每轮 20 次新命中、24 次落空，50 次总支付含 30 次此前的 Helper 支付。完整场合计 398,968 次共享随机推进。每轮 834 次会话预期拒绝，含错误能力和版本、旧指令 Turn 被改、伪造步行帧、额外反方向、漏按、改坐标与越界。检查原生控制、朝向、动作、时间、显示与下一 AIR 元素、位置速度位型、定格、生命与气量、受击时钟及转移。
- 两套 Core 输出逐字节一致，SHA-256 为 `435129b29a9981bb787768e0889df0a246ee7d6dc2ea2c13eff3fbac8ee7d08c`。产品生成种子分别为 0 和 123，比赛种子均为 1。初次检查曾少计四个拒绝前缀的 Helper 付款，且对 205 沿用了 200 的两次 x 读取预期。按实际请求顺序修正了检查器，未改结算金额或删减对照。

[独立编译变异](../../tools/Q219/buffer_restart_mutants.py) 共 8 项，均在指定的首次偏差处检出。

| 变异 | 检出场景及帧 |
| --- | --- |
| 完成后残留末段前方向 | restart F518 |
| 提前丢弃末段 | tail25 F518 |
| 末段超期仍保留 | tail26 F519 |
| 转前窗口提前到期 | turn24 F506 |
| 仍只用最后一次按后时间判断 | restart F518 |
| 双前未看到中间的 X | earliest F503 |
| 恢复时多走一步 | miss F518 |
| 强制改选远拳 | near F518 |

## 历史回归

Q231 原生双轮记录复核相同。Q231 的冻结检查器和新检查器加载本轮 Release Core，均重得 `195d2325dd22e71e98509161a049a25850ec1d3310bc090cdec9631ce2ecc3eb`。其中 F518 的旧拒绝未变。Q170 旧气量门槛检查 9,800 拍和 876 项拒绝均保留。Q8 通过 82 项，树 `a7595340493dc4fcea52ae92be17837ee5c3fead`。未运行全仓测试，原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告仍在。

Q175 至 Q231 的 32 组冻结检查共 778 场、727,960 拍，加载本轮 Release Core 后与父版逐字节一致。Q231 原有 8 项变异仍在相同拍检出。另 23 份历史输出与父版逐份相同，含默认 1,280 拍摘要 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。对照时 Q57 使用其近远拳会话产品，Q129 的槽 1、10 使用长采集并合并原有两个输出流，Q138 使用带震动请求的完整观察记录。先前取到的不同版本或较短记录不能通过相同门禁，未更改原始记录或预期摘要。

按每个版本的完整场次各计一次，共 800 场、743,360 拍。其中包含 F519 双席旧成功对照，新增获准的实际输入为 20 场、14,000 拍。未计入第二轮、命令组件单测或拒绝前缀。

## 私有环境复跑

按 [Q231 的准备说明](../integration-q231-k/README.md#私有环境复跑) 设置 A、E、P，沿用其源产品和 Q193 的两套原生构建。原生目录需为新路径。使用既有私有证据复核时去掉 `--source` 及其两个参数。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
export CreateHardLinksForCopyLocalIfPossible=true CreateHardLinksForCopyFilesToOutputDirectoryIfPossible=true
dotnet build tools/Q175/RouteCheck --artifacts-path "$P/build233" -c Release \
  -p:RunAnalyzers=false -p:NuGetAudit=false -p:DebugType=None -p:UseAppHost=false -p:ProduceReferenceAssembly=false
check="$P/build233/bin/RouteCheck/release/RouteCheck.dll"
python3 -B tools/Q219/native_buffer_restart.py --engine "$E" --archives "$A" \
  --close "$P/close0.json" --session "$P/session0.json" --peer "$P/peer.json" \
  --source "$P/native193-0" "$P/native193-123" \
  --out "$P/native233-0" --repeat "$P/native233-123"
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json" "$P/exit0.json"
for seed in 0 123
do
  dotnet "$check" "$@" "$P/low$seed.json" --buffer-restart "$P/retreat190-$seed.json" \
    "$P/air190-$seed.json" "$P/variant192-$seed.json" "$P/reply193-$seed.json" \
    "$P/intercept195-$seed.json" "$E/data/system.zss" "$P/native233-$seed" > "$P/q233-$seed.txt"
  tail -1 "$P/q233-$seed.txt"
done
cmp "$P/q233-0.txt" "$P/q233-123.txt"
sha256sum "$P/q233-0.txt"
python3 -B tools/Q219/buffer_restart_mutants.py "$@" "$P/low0.json" --buffer-restart \
  "$P/retreat190-0.json" "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$P/intercept195-0.json" "$E/data/system.zss" "$P/native233-0"
dotnet "$check" "$@" "$P/low0.json" --after-whiff "$P/retreat190-0.json" \
  "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" "$P/intercept195-0.json" \
  "$E/data/system.zss" "$P/native231-0" > "$P/q231-on233.txt"
cmp "$P/q231-on233.txt" "$P/q231-0.txt"
python3 -B tools/Q219/after_whiff_mutants.py "$@" "$P/low0.json" --after-whiff \
  "$P/retreat190-0.json" "$P/air190-0.json" "$P/variant192-0.json" "$P/reply193-0.json" \
  "$P/intercept195-0.json" "$E/data/system.zss" "$P/native231-0"
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

其余历史命令沿用 Q231 及其引用的私有输入。在独立目录中为冻结检查器加载本版 Release Core，保持原参数和输出流，再逐份使用 cmp 核对父版留存结果。
