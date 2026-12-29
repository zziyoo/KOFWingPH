# Q186-K　站防收招动画内的走动与选招

京防住古利查力度的蹲轻拳后，**恢复控制的 140 仍在播放时，每次普通动作检查都能接收方向和单拳，直至动画结束的那一拍**。原生在第 615 拍仍能以 20 交接到 105，或从 140 直接进入 200。两个结果来自同一段可控时间。

父提交为 [Q185-K](../integration-q185-k/README.md) 的 `4e4abfed3245839a67dd6e59d7ddfd3d4c882d76`。本候选只改变隐藏的源导入会话，保留正式名册、角色可见性和现代对战的移动、转向与预输入。五包完整链接仍为 **0/5**。

## 动作顺序与验证边界

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，授权京和古利查力度各自原包，双方槽 1，种子 1，起始气量分别为 1000 和 0。每场从真实开场开始，经过 Helper 命中、起身和低气量回退。双方换席，全部动作来自物理按键。

古利查力度 589 按下方向，590 下加 X 选择 400。京 592 首次按后，120 进入 150。593 单次支付，削血 0，京加 7 至 23 气，对手加 8 至 171 气。610 防御结束后，经 +1 重查 −1。若未选招，140 第一拍已完成。611 至 615 在执行当拍状态正文前仍有控制权。拍号从 0 起算，仅用于标识实测。

| 京的操作 | 原生观察 | Core |
|---|---|---|
| 593 松开，603 按后，605 松，612 或 613 再按 | 20 当拍转 105，分别在 630、631 落地，634、635 回 0 | 通过 |
| 604 或 605 开始新前缀，间隔 10 拍重按 | 614 或 615 完成 BB，636 或 637 回 0 | 通过 |
| 603 或 604 开始新前缀，间隔 11 拍重按 | 在相同的 614 或 615 只得到新首按，后走后制动 | 通过 |
| 首按后松开，612 或 615 首次重按 | 140 转 20，AIR 21，实测分别保持 1 和 8 拍 | 通过 |
| 走近 10 拍，612 或 615 按 X | 140 转 200，分别在 614、617 命中 | 通过 |
| 走近 9 拍，614 按 X | 选择 200，落空，没有反击支付 | 通过 |
| 610、611 各完成 BB | 旧的 +1 重入与首次普通选招 | 沿用 Q185 冻结门禁 |
| 等待 140 回 0，616 再按成 BB | 静止 0 经 20 转 105，638 回 0 | 拒绝 |
| 611 后走，612 松开，613 再按成 BB | 带制动速度的 0 经 20 转 105，635 回 0 | 拒绝 |

[原生采集器](../../tools/Q186/native_motion.py) 对两种从 0 选招的路径也跑满了 940 拍。后者在首拍保留约 −1.80625 的局部速度，前者为 0。下一项需在防御记录退役后保留真实方向历史，并验证普通地面移动对速度的交接。当前入口在这两条路径上都停在重新按后时。

## 运行与恢复

- [ParseGuardMotionSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.GuardMotion.cs) 显式加载 Q185 的同一组产品和固定系统源。新的 `SourceControlWindow` 从可控状态的实际进入时刻与 AIR 总时长确定最后一次可抢先执行的输入检查。它与 [SourceDoubleTapClock](../../core/BattleCore/Input/SourceDoubleTapClock.cs) 独立计时，前者限定状态有权接受输入的时段，后者判定是否完成 BB。宿主没有按对局拍号选择动作。
- 按后时，先准备 20，再由原始 −1 检查 BB。匹配则进入 105，不叠加走动位移。未匹配时，20 正常走动。两个旧前缀都过期时记录额外一对松开和重按边沿，恢复时据此还原最早应当走动的拍，并复算 BB、起跳、落地和摩擦。
- [反击交接](../../core/BattleCore/Combat/SourceActualNeutralProgram.Launch.cs) 从 400 的攻击时间、实际停顿及 12 时长计算对手进入 0 的时刻。612 和 615 出拳分别读到站立 AIR 第 1 和第 4 拍。当前拍的选择由普通技流程登记一次。早于对手回到 0 的选择才从防御流程带入。[接触复算](../../core/BattleCore/Combat/SourceActualNeutralProgram.Reselect.cs) 再检查该时钟。
- 命中后下一拍扣 23，京加 16 气，对手加 13 气。受方在 636 或 639 回到可控 0，当拍保留终止记录，下一拍将已付记录移入双方历史一次。所有场次 645 重新前走，普通路线 680、735 出拳，后撤步路线 712、767 出拳。后续两次命中分别扣 23 和 30。反击命中的终值为京 970 血、73 气，对手 881 血、218 气。其余路线为京 970 血、57 气，对手 904 血、205 气。
- 新检查点 `Q186/C/GuardMotion` 在双方根校验能力。旧协议省略新字段。恢复负例包括错配根、重复登记选招、伪造对手动画时间、提前后走、重签后的伪造方向间隔、空中坐标和落地时钟。仍限制 940 拍、六次接触、最长连续后走 8 拍。未接入自由重复 BB、换边、墙边、KO 或换局。每场原有缺图 `7000,11` 保留，不验收渲染与混音。

## 结果

[物理输入](../../tools/Q175/RouteCheck/ContactCase.cs) 与[逐拍对照](../../tools/Q175/RouteCheck/Program.cs) 分离。Core 只接收物理输入，原生观测只用来检查结果。

- Q185 冻结入口在 22 场均复现拒绝，612 拍 6 场，613 拍 2 场，614 拍 6 场，615 拍 8 场。
- 原生两轮分别构建和运行，每轮 15 种输入 × 两席 × 940 拍，共 30 场、28,200 拍。367,775 行观测逐行一致，SHA-256 为 `a90c18abce3fea18b97dc8669dcdbe824cbf977fcf442580abcf8c2b11bc59c9`。610、611、612 三条旧对照去除扩展探针后，72,627 行与 Q185 一致。
- 后撤步产品用 `PYTHONHASHSEED=0/123` 再次生成，均与 Q185 原产品逐字节相同，SHA-256 为 `163528ab51f41446e1be2fa6f4ab75860bdc6b9e350665edb38c839d01230eb1`。
- 两轮 Core 每轮 11 种输入 × 两席，共 22 场。其中后撤步 8 场、后走 8 场、单拳 6 场（4 命中、2 落空）。每轮 `BattleSession.StepExact` 真正执行 20,680 拍，独立 `BattleSimulation` 从每一拍之前的检查点重新步进 20,680 次，核对状态字节、事件和请求。两轮输出 SHA-256 均为 `29723592ebe177109743feace173f0972edb72c80305fdba24f5ed4787ee3c4e`。
- 每轮全场累计 92 次伤害支付、22 次防住、8 次推挤、543,556 次共享随机推进。5,564 次拒绝检查通过。对照原生的状态、前态、时间、控制、动画、位移、速度、气血、随机与接触顺序。原生从开场重新运行，未执行原生存档恢复。

原包、生成产品、轨迹、音频和二进制只留在云端私有目录。只验收上述两名角色的有限路线。

## 复跑

从仓库根运行。按 [Q185 私有环境说明](../integration-q185-k/README.md#复跑) 准备 Go、Python、.NET 8，以及干净引擎 E、授权原包目录 A、仓库外私有目录 P。P 中保留各阶段产品、原生基线和原输出。两份新原生目录和两个 Q186 用的 retreat 输出文件必须尚不存在。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q186/native_motion.py --archives "$A" --engine "$E" --out "$P/native186-0"
python3 tools/Q186/native_motion.py --archives "$A" --engine "$E" --out "$P/native186-123" \
  --repeat "$P/native186-0" --previous "$P/native185-0"
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q185/retreat_product.py --engine "$E" --archives "$A" \
    --subject "$P/subject.json" --out "$P/retreat186-$seed.json"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-motion "$P/retreat186-$seed.json" \
    "$E/data/system.zss" "$P/native186-$seed" > "$P/q186-$seed.txt"
  tail -1 "$P/q186-$seed.txt"
done
cmp "$P/retreat186-0.json" "$P/retreat186-123.json"
cmp "$P/q186-0.txt" "$P/q186-123.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat186-0.json" "$E/data/system.zss" "$P/native185-0" > "$P/q185-on186.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on186.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on186.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on186.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on186.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on186.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on186.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on186.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on186.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on186.txt"
for version in 185 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on186.txt" "$P/q$version-0.txt"
done
sha256sum "$P/q186-0.txt" "$P"/q1??-on186.txt
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 冻结门禁

以本次 Release Core 重跑旧入口。旧门禁和最终 Q186 检查使用隔离构建，期间仅调整新测试，已比对两份 Core 的全部 23,307 个方法体。历史原生轨迹沿用私有冻结版本，下列输出和对应基线逐字节相同。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q185 | 28 | 26,320 | `32c28f8b468c834cdbd40295fe4bdc870f8f53085e4a07b079653e163c8ac0ea` |
| Q184 | 26 | 24,440 | `c37aa37cdfb42ca5f91b8deb098486de02bbe275d37f0723f2f5631ed60f7ae8` |
| Q183 | 28 | 26,320 | `dafd6ff7a9b06e2bce95592d5170da3582bb91119beef0457922cbcc70ee3fc4` |
| Q181 | 26 | 24,440 | `d4f54971a7af7e70c5ac24e38682b5caeb8d82cdf08553196a2f6018faa5656b` |
| Q180 | 30 | 28,200 | `80570b4732110c1927bc8b7e88c5a7ef2ee514942c9f3f9b06a88c6cf39da87d` |
| Q179 | 18 | 16,920 | `a7ad981981edbb6e5a2e75e7757032658758b4b35390eceafcc6f661504e9b22` |
| Q178 | 30 | 28,200 | `3bbe4ff6604717f6d5c805db7ea4ade238d664a994fff3214c4d863d9a21bdc1` |
| Q177 | 16 | 15,040 | `2afac8029373ee18307b2b9a015617d3f70deb592fd0246077ede61a27fc6775` |
| Q176 | 14 | 13,160 | `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f` |
| Q175 | 18 | 16,920 | `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411` |

另有 23 份历史输出逐字节一致，覆盖 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（Terry 样本 0）、Q63、Q57 和八份兼容摘要。复跑命令见 [Q174](../integration-q174-k/README.md#私有环境复跑) 与 [Q173](../integration-q173-k/README.md#私有环境复跑)。Q174 的 3,040 拍输出 SHA-256 为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`，默认 1,280 拍摘要为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项。未运行全仓套件。构建保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
