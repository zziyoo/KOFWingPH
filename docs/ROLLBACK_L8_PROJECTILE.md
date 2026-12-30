# 飞行道具优先点、命中组、完整录像与 L8 回滚联合验收

本页原始对照基于 `33662470f906e2d8c119e13955ca7cf54460f60c`。加入首招预热和角色模糊后的实测见[双席回滚与表现](ROLLBACK_L8_RENDER.md)。

本次只涉及云端独立候选。保留[完整比赛的手动录放](local-match-replay/README.md)、[训练帧表的出生抵消处理](r17/PROJECTILE_PRIORITY_CONTACT.md)和[既有 L8 门禁](ROLLBACK_L8_CONTACT.md)。没有为好友房增加自动录制、扩大可用角色、改动网络配置或生成新发行包。

## 两个父本

| 位置 | Git 对象 |
| --- | --- |
| 第一父，L8、完整回放、接触组 | `2fcb8e90d0fa2fa6685808f642d93c5a75790a91` |
| 第二父，优先点、反射、来源计数、训练 | `e94c8ed0c61b7f5d1c333a8c74b4c7f12e586b9d` |
| 共同祖先 | `d29627020ce9a64a9f970f87159e8864f3104a43` |
| 保留双方探针后的合并树 | `98f92777d71af52ac4d0601548ab51a1b9a74887` |
| 修复后实测的运行树 | `56e60168f43b10bafd88e6a2dc4ec77a1021fbd1` |

两父各有 172 和 57 条变更路径，合并结果为并集 226 条。169 和 54 条单边路径各自与来源父本完全一致。取父本相对共同祖先的完整补丁，在两个临时索引中分别向另一父应用。唯一文本冲突为测试场景的编译清单，按下表固定加入两条链接。两个方向都得到同一合并树。双进程和 UI 隔离副本核对了修复后运行树的 4,782 个文件。后续仅增加或调整验收代码及本文。

| 重叠文件 | 一父 / 二父独立差异块 | 复核与处理 |
| --- | ---: | --- |
| `core/BattleCore/Combat/FightRoster.cs` | 1 / 4 | 冻结版历史输入仍只允许离线使用。反射倍率计入原有单次舍入路径 |
| `core/BattleCore/Simulation/BattleSimulation.cs` | 8 / 42 | 保留识别时钟、受身规则、反射生命周期、按编号处理、优先点出生帧对撞、旧波延后发射和帧初归属计数。另修正空场快捷返回 |
| `tools/ContactGroup/Probe.targets` | 1 / 1 | 保留原来的 ContactGroupProbe 和 TrainingContactProbe，再依次加入 ContactMatchProbe 和 ProjectileContactProbe。仅显式导入时编译 |

## 两个可复现的问题

**旧波的文件相同，回滚摘要却改变了。** 新的可空反射倍率和原始伤害采样标志，在关闭时不写入检查点 JSON，但反射遍历会将空值和 false 写入内部校验流。用第一父的 Debug 以及独立源码重建的 Release 对照普通波、旧波耐久、归属转移和双向 R17 样本。合并树 11 个回滚摘要均失配，两种写法的 22 个检查点 SHA-256 仍与第一父一致。

| 代表样本 | 第一父与修复版 | 合并树 |
| --- | --- | --- |
| 普通波 | `11DA396A7B3D7C67` | `CD212523201696C7` |
| 余额 1 | `BED6176EDF33AA8C` | `9278FEF23E71637C` |
| 转手并剩 2 点 | `F54B0FDB7FDDE413` | `69AAEB193490A95A` |
| 转手并剩 1 点 | `B77B495DCC544885` | `E9FDC74931207F8A` |

[RollbackCheckpoint](../core/BattleCore/State/RollbackCheckpoint.cs) 将这两个新字段从递归字段遍历中单独取出并严格检查名称和类型。两者都为默认值时保持旧编码。有扩展时按快照实体顺序，在协议字之后、既有 SEG1 或根标记之前，为每个扩展实体写五个 64 位小端字，依次是 `PRJ1`（`0x314A5250`）、唯一实体编号、倍率存在位、倍率整数值、原始采样标志。倍率缺省值写 0，存在位单独保留。两种扩展与根标记 1 互异。现有归属、定义来源、反射次数、寿命和 `RemainingClashHits` 仍在原位置逐项核对。没有新增线上包字段。

仍采用 SHA-256 前八字节的小端读数、wire 3、回滚快照协议 2、60 Hz、D2/W8 和 128 帧校验上限。修复后 11 个旧摘要、22 个快照摘要及读回全部匹配。新测试还固定了九种扩展组合，包括把相同的倍率或采样标志换到另一枚波上、只改一个倍率单位、两枚同时扩展。普通检查点与历史写法都需读回一致，旧 O2 v29 两种投影遇到扩展必须拒绝。

**收招补发被空场判断提前跳过。** 两席各发一枚 1 点波，开启 `SameIdUntilExit`，收招 5 帧。双方 F1 出生立即抵消，下一编号为 3。直接合并时 F2 至 F6 都在收招，场上无波，原 L8 快捷路径跳过了五次双席补发，编号停在 3。[BattleSimulation](../core/BattleCore/Simulation/BattleSimulation.cs) 现在只在两席均不处于有效或收招阶段、没有反射传感器且场上无波时提前返回。发射权限仍由原有控制器决定。修复后 F1 至 F6 每拍一次抵消，下一编号依次为 3、5、7、9、11、13，F7 回到站立后停止。

优先点仍须显式审核、配置单击与静态载荷。不启用时沿用原等级和耐久。点数余额只接受严格小于初值的正数，空值表示满点。来源数量沿用帧初当前归属和当拍已执行槽，反射不重置寿命、定义来源或剩余点数。没有改导入器、训练帧表或 HitOnly 的结算规则。

## 双席迟到输入与权威录像

[新增测试](../tests/BattleCore.Tests/RollbackContactTests.Projectile.cs)复用[双席通道夹具](../tests/BattleCore.Tests/RollbackContactTests.cs)，以公开 JSON 在内存构造两名合成角色，起点 ±30、各 35 HP。每组交换攻方，各打两局。两席分别运行 MatchSession 和 RollbackSession，DuelChannels 对消息编解码。夹具按帧扣留覆盖目标输入的原件、修复消息、四帧包及其副本。按 FriendRoom 的一次 Poll 合并提交输入，另外延迟可靠哈希、重复投递副本。握手和封局传输另由实际 Godot 进程验证。

- 首两帧按 D2 中立。扣住双方 F2 发射输入后，双方都预测 F3 只有自己的波，均未见碰撞，记录只到 F1。等点组在 F10 前各重演 8 帧，F3 到 F8 每拍恰有一次抵消，F9 停发。其余两组在 F6 前各重演 4 帧。
- 反射组的 F6 输入到 F12 才交付。原 3 点波经历一次碰撞，F7 的反射使当前归属转移，原始定义不变，仍剩 2 点，反射倍率为 1,500,000。扣下原施放者的 F36 补发，另一端暂时仍看到旧波。F44 前重演 8 帧后，F37 对撞留下原施放者新发的 3 号波，余 2 点。接手方因帧初同来源 ID 已占用，未另发一枚。F21 同时带段历史和反射扩展的检查点用两种写法读回，摘要相同。
- 迟到防御组的 F12 预测先中本体再中波，35 HP 归零并进入演出。此时权威仍为 35 HP，显示与测试录像只到 F11。F20 前到达 W8 上限，补防后重演 8 帧，生命为 30，演出撤销。反射组同拍补防后为 33。两组 F12 的段掩码为 1、组锁为 0，F21 真命中使段掩码为 3、锁为 `80000000`，F30 不再结算第三段。
- 生命归零和事件发出是两件事。预测演出开始时没有 Knockout 事件，真正完成的每局只有一次 Knockout 和一次 RoundEnded。只篡改 F3 剩余点数 2→1，或 F7 反射倍率增加一个单位，均在目标帧对比失败，目标帧没有发布。
- 无预测对战提供独立逐帧参照。每次确认对照检查点字节、回滚摘要、提交及生效输入、比分、接触框、碰撞锚点、事件顺序和局内 ID。仅测试将 Confirmed 回调连接到 LocalMatchTimeline 并在临时目录保存。两端保存的 NKMR v1 文件必须逐字节相同，各自重新加载到新比赛，从头重放并核对帧摘要。没有把房间记入玩家的回放库。

| 用例 | 每场帧 / 事件 | 每局两席回滚批 / 步 | P1 施放末帧哈希 | P2 施放末帧哈希 |
| --- | ---: | ---: | --- | --- |
| 等点连续抵消 | 388 / 52 | 2 / 16 | `D98A4371B0E825E5` | `66363DE805AEC4AC` |
| 反射及再次发射 | 228 / 48 | 5 / 30 | `A1FD6B078C2F9272` | `9F5F4FEF4D43988E` |
| 同拍本体与波补防 | 228 / 40 | 3 / 16 | `9B2DC4BCD83682B4` | `ACA5B8E91BB59554` |

六场共 12 局，每席合计 1,688 个确认帧、280 个事件。两席共 40 批回滚、248 步重演，双方文件各加载一次共复播 3,376 帧。另保留第一父原有的两席分段预测 KO 和旧向量测试。

## 实际 Godot 菜单和训练

[菜单脚本](../tools/GodotUiAcceptance/projectile_match_ui.py)在临时项目放入公开合成角色，用普通 Debug 构建。双人对战选场地时 F7 开启，结果页 F7 保存，另起进程从主菜单 F11 选择。每局 11 个开场输入和 538 个战斗提交，每场共 1,076 次战斗提交。暂停后单步仅推进至首局 F44，4 倍播放，Home 从 1 倍重新开始。每场两遍均按输入、有序事件、帧摘要和结果逐项比对，每轮三场共录制 3,228 帧、复演 6,456 帧。两轮独立录制共提交 6,456 帧、复播 12,912 帧，三组文件各自逐字节相同，每份 43,406 字节。

| 优先点 P1 / P2 | 结果 | NKMR v1 文件 SHA-256 |
| --- | --- | --- |
| 3 / 1 | P1 两胜 | `b0ccab1e1462a69afc38a654c0fa8e2ef36c9825288d65f77eaebd1b4247c722` |
| 1 / 3 | P2 两胜 | `7037358dc52474a06c4c5d9ebdd9b680413b9e9498be28cff17fa9b006727340` |
| 1 / 1 | P1 两胜 | `4d0d9f1966819c187b275df1bbe81f2b146596c214b22b3735d307dc64d9e13d` |

两局均为 F24 双席同按，F25 出生对撞。强波组 F29 反射，F59 再对撞。三场均为 F34 防御只耗段、F43 命中锁组、F52 保持锁定、F548 各一次 KO 和结算。两份强波配置只改 3 为 2，均提示配置不符，零战斗提交，档案没有被改写。

第一父读取新档时，保留可识别的同 ID 角色和场地会在 F11 列表显示文件，选择后明确提示配置不符。只向旧角色定义加入 `sourcePriorityPoints` 会在启动阶段报 `FighterDataException`，无法进入菜单。没有旧版友好提示，也没有把新字段降级。历史 v1 另测分段三档各播两次共 7,932 帧，无段档与 `b988f8d` 双向 480 帧，合计 8,412 帧一致。无段档双向文件相同，修改同名场地边界后拒绝播放。

专用探针通过 4 组接触配置、88 个中英文训练观察点和 11 局各 36 帧的道具联测。出生抵消时双席均显示生效，场上无波，不虚报起手。真实训练入口三种布局覆盖 1,858 帧，含 9 次手动单步。默认、Mode 2 和 RB2 录放合计 2,445 帧，1,575 对快照 CSV 与历史逐字节一致，SHA-256 为 `5d3f9e7bc9d4421d672bf930808522bbc3bf21988408c913cdddc8b05508c0e4`。

## 真实双进程与回放

Linux 上运行两份 Godot 4.7.2 Mono Debug，`--netplay --net-auto`，来宾另启 `--net-witness`。流量限 127.0.0.1，暂扣、丢包和副本阻断由本机夹具执行。房间只用公开默认 Terry，缺省 manifest 回退到受身 28、缓存 11。新波和命中组用上面的进程内双席与 Godot 本地对战实测，未让未发布的合成角色进入联网名单。

每组每席 2,300 个确认帧，114 个事件，可靠哈希原件各发收 2,300 个。两局均在 F1149 各一次 Knockout 和 RoundEnded，比分 2 比 0，封局哈希依次为 `2480D3AF64D7B6C7`、`94CEDB0CF3978D16`。每份 frames.csv 与上轮公开无段对照逐字节相同，LF SHA-256 为 `568d9816fd3171aa55f3bebc9b0e69cd51d9968c1b74502a3a91050821806d26`。每组经旧 L8 审计、按批展开 replay.csv、同 Core DLL 离线重演，再进入联合门禁。

表内回滚批、步与超时为双端合计。事件帧按席位、局号、帧号去重，只计有确认事件且被重演过的帧。提前帧表示在可靠原件到达前已用正确副本完成核对，等待次数为触及 128 帧哈希保护时记录的更新次数。计时为客户端更新耗时。

| 样本 | 回滚批 | 步 | 事件帧 | 提前帧 P1 / P2 | 等待次数 | 超 1/60 秒 / 总更新 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| clean，直连 | 51 | 188 | 21 | 0 / 0 | 0 | 753 / 2858 |
| finalBurst，输入丢包 | 78 | 301 | 28 | 16 / 0 | 0 | 759 / 3607 |
| terminal，双向终局 | 66 | 205 | 25 | 16 / 16 | 0 | 656 / 3507 |
| first，第一父来宾 | 45 | 181 | 18 | 0 / 0 | 0 | 693 / 3108 |
| final2265，单向 F2 | 29 | 124 | 14 | 0 / 16 | 0 | 675 / 3298 |
| finalNegative，阻断副本 | 49 | 164 | 18 | 0 / 0 | 0 | 677 / 3414 |
| hold，双向 F2 | 88 | 323 | 32 | 128 / 128 | 0 | 374 / 4269 |
| finalNegativeIdle，单独阻断 | 32 | 87 | 9 | 0 / 0 | 13 | 88 / 4545 |
| final2265Quiet，单独放行 | 21 | 23 | 1 | 0 / 127 | 0 | 50 / 4552 |

九组共 41,400 次确认、2,052 个事件、459 批回滚、1,596 步重演，涉及 166 个有事件的帧。重复提交、重复事件 ID 均为零，最长回滚 8 帧。每组用相同的自动输入脚本，故障条件不同。

- 输入丢包组丢弃三包，P1 首次收到覆盖 F769 的 F771 InputBundle，距原发送 103.9594 ms。
- 终局组在首局 F1134 双向暂扣 950 ms。F1149 副本分别早于 Seal 652.305 和 661.849 ms，可靠原件分别早 1.932 和 2.058 ms。双向 F2 组暂扣 2,225 ms，另加每向 40 ms 延迟。两组均核对实际 Godot 播放节点，每席命中 28、防御 6、KO 2，顺序与确认帧一致。使用 Dummy 音频驱动，未听测。
- 单向均仅暂扣 P1 至 P2 的首局 F2 可靠哈希 2,265 ms。并发负载下，允许副本时 16 帧提前，阻断 192 份副本时 0 帧提前，但两者均没有触及保护，单凭这组不能证明消除了等待。
- 停止并发编译与回归后分别单跑两种情况。阻断 272 份副本时，P2 准备推进 F130，已确认 F129，只核验至 F1，触及保护 13 次，首尾 Poll 结束相差 204.1408 ms。允许副本时，请求、副本、可靠原件分别距原发送 167.7719、179.8510、2,275.6347 ms，127 帧提前核验，未触及保护。复用上轮同条件 L7 wire 2 原始记录，F130 等待 7 次、103.9509 ms。本轮两个独立样本与该旧对照进入原版 `rollback_l8_audit.py` 三方校验，`baselineBytesMatched` 和 `recoveryVerified` 均为 true。L7 仅离线对照。
- 另一次错误哈希组只让来宾的 ch1 HashCopy 先到。主机 F48 本地 `6D9614BAB5FBB2AA`，收到 `6D9614BAB5FBB2AB`，准确中止。双方自然退出码 2，未见目标 ACK、Seal 或完成报告。未计入九场成功样本。

**旧版边界。** 第一父和联合版的 Debug Core SHA-256 分别为 `07ac33a3bc0ab0430b79c354afe606cf4226bbe5b8aac8560f4ce95e0796d324` 和 `441e2a2630f2c3213f272d51bccf617360609f58c57301bd120dc13a6ec73bd1`。除实际混合双端外，用这两版 DLL 各自重演本轮 clean、first 与历史 clean、repeathold、terminal 五份无段输入，合计 23,000 帧、1,140 个事件相同。只证明同配置下这组旧角色和输入可互通。

对单枚转手、余 2 点的状态，分别用两种检查点写法存默认、仅倍率、仅原始采样、两者同时开启四种数据。联合版读回 8/8。用第一父程序集编译独立只读探针，默认两份均返回 `F54B0FDB7FDDE413`，另外六份均因明确的未知扩展字段抛出 JsonException。不能把引用新属性的写入器直接换绑旧 DLL，这会在读取前抛出 MissingMethodException。未改变旧存档格式，未尝试跨版本迁移。

**性能硬预算未通过。** 前七组有其他云端回归并行，4,587 / 24,061 次更新超过 16.67 ms，峰值 1,112.3627 ms。最后两组单跑仍有 138 / 9,097 次超时，峰值 117.8385 ms。合计 4,725 / 33,158 次超时，未剔除 JIT、切局或长尾。仍按 60 Hz 逻辑推进。未验证严格空闲环境、终局真实绘制、实屏、实体音频、异机或公网、Windows、手机、目标硬件或导出包。

## 回归范围

- Release 相关测试最终 1,026 / 1,026，无跳过，包含第一父 675 项全部同名测试和此次联合的 14 项专项。L8 矩阵 22 个场景，104,824 次检查、5,184 个事件、3,762 批回滚、11,968 步，逐局哈希、事件数与回滚统计同第一父。
- 单列缺失项。早期宽筛选 1,021 项中通过 1,017 项。另四项为 `Stage33Mode2WaveTests` 中名称含 Projectile 的测试，均缺生成配置 `data/imported-characters/terry98-stage33-wave-r1/mode2.fighter.json`，与[历史缺件](CONTACT_PROJECTILE_INTEGRATION.md)相同。最后构建单独复跑这四项仍全部失败。上行 1,026 项为扩充后排除此类的相关集，未宣称全 Core 通过。未补造角色配置。
- 导入器与关联脚本 200 项，通过 193、跳过 7。旧 Nullable 警告 CS8602、CS8600 保留。
- N、N2 用 `338caaad3128935817ea2b2597fe750ad1aa7d56` 的 L2 夹具、候选 Release Core 和 O2 协议工具。N 每轮 1,466 帧，N2 每轮 7,202 帧、356 个事件、6 次 KO，开启采样取 120 份姿势。开关两侧的四份轨迹、姿势、检查点六份文件分别与历史逐字节相同。N 轨迹 SHA-256 为 `90848509c9ad025e86f1398b612bf0a824d637009c6dac5239bf3ef3862625b5`，N2 为 `4af9fe3433b6e8bb8bae7dd8f0dbe6a5ea56820c4e1ed519a475e6cb2333c538`。N2 编译保留 CS0436，编译器明确选取链接进来的旧 TerryDemo。

## 复测方法

Linux x64，.NET SDK 8.0.428，Godot 4.7.2 Mono，Python 3.10+。使用仓库外的新绝对目录 `OUT`、第一父的独立检出 `BASE`、Godot 绝对路径 `GD` 和两个相邻的空闲临时回环端口，较小端口记作 `PORT`。使用隔离 HOME 和 XDG 目录、已导入的公开资源，从本候选根目录执行。

```bash
set -eu
mkdir -p "$OUT"
export NEWKOF_ROLLBACK_TRACE=1
T=tests/BattleCore.Tests/BattleCore.Tests.csproj
dotnet test "$BASE/$T" -c Release --filter 'FullyQualifiedName~.RollbackMatrixTests' \
    --logger 'trx;LogFileName=base.trx' --results-directory "$OUT"
dotnet test "$T" -c Release \
    --filter '(FullyQualifiedName~.Duel|FullyQualifiedName~.Rollback|FullyQualifiedName~.FrozenReplayInput|FullyQualifiedName~Training|FullyQualifiedName~MoveList|FullyQualifiedName~R17CharacterIntegration|FullyQualifiedName~MainCancel|FullyQualifiedName~FrameData|FullyQualifiedName~LocalMatch|FullyQualifiedName~MatchTests|FullyQualifiedName~MatchDeterminism|FullyQualifiedName~BattleSession|FullyQualifiedName~Q2Replay|FullyQualifiedName~ContactGroup|FullyQualifiedName~ContactSegment|FullyQualifiedName~FighterDataTests|FullyQualifiedName~FighterAuthoringViewTests|FullyQualifiedName~BattleCheckpoint|FullyQualifiedName~Projectile|FullyQualifiedName~ReflectionHelper)&FullyQualifiedName!~.Stage33Mode2WaveTests.' \
    --logger 'trx;LogFileName=joint.trx' --results-directory "$OUT"
dotnet build NewKOF.csproj -c Debug
python3 -B tools/GodotUiAcceptance/projectile_match_ui.py --godot "$GD" --out "$OUT/waves"
python3 -B tools/rollback_l8_pair.py "$GD" "$PWD" "$OUT/clean" --profile clean --port "$PORT"
python3 -B tools/rollback_l8_pair.py "$GD" "$PWD" "$OUT/burst" --profile burst --port "$PORT"
python3 -B tools/rollback_l8_pair.py "$GD" "$PWD" "$OUT/terminal" --port "$PORT" \
    --to both --frame 1134 --hold-ms 950 --sound-probe
python3 -B tools/rollback_l8_pair.py "$GD" "$PWD" "$OUT/hold" --port "$PORT" \
    --to both --hold-ms 2225 --delay-ms 40 --sound-probe
python3 -B tools/rollback_l8_pair.py "$GD" "$PWD" "$OUT/negative" --port "$PORT" --drop-copies
python3 -B tools/rollback_l8_pair.py "$GD" "$PWD" "$OUT/positive" --port "$PORT"
python3 -B tools/rollback_contact_gate.py --projectiles --baseline "$OUT/base.trx" \
    --candidate "$OUT/joint.trx" --terminal "$OUT/terminal" "$OUT/clean" "$OUT/burst" \
    "$OUT/hold" "$OUT/negative" "$OUT/positive"
# L7 是另备的 wire 2 同配置 F2 原始对照目录
if [ -n "${L7:-}" ]; then
    python3 -B tools/rollback_l8_audit.py "$OUT/positive" --baseline "$L7" --without-copies "$OUT/negative"
fi
PYTHONPATH=tools/MugenImporter:tools/MugenImporter/tests:tools/R19E python3 -B -m unittest \
  test_contact_group_contract test_action_combat test_action_profile test_hitdef_lifetime \
  test_hitdefattr test_whole_registry test_contact_projectile_integration test_priority_contact_integration \
  test_source_ir test_expressions test_air test_def_state_precedence test_air_equivalent_first_definition \
  test_batch_import_audit test_projectile_interactions test_projectile_audit test_projectile_timing \
  test_projectile_counts test_projectile_count_history test_projectile_priority test_combat test_command_shot_source
```

[联合门禁](../tools/rollback_contact_gate.py)的 `--projectiles` 在原四项接触组用例上额外要求十项飞行道具用例。已反测第一父的 675 项报告在旧模式通过、在新模式被拒绝。其它成功对局可作为更多位置参数。复测剩余样本见 [L8 夹具与同程序集重演](ROLLBACK_L8_RUN.md)、[上轮历史 v1 与训练](ROLLBACK_L8_CONTACT.md)、[导入及训练探针](r17/PROJECTILE_PRIORITY_CONTACT.md)和 [N / N2](r17/PROJECTILE_REFLECT_CLASH.md#历史回放)。只在缺少公开默认角色 manifest 的回退环境使用 `--no-manifest`。CLI 和测试使用合成输入，报告只保留汇总与校验值。
