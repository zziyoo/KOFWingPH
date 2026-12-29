# 分段接触、双席录放与 L8 回滚联合验收

本候选验证本地回放和既有 L8 测试入口能否共用同一份战斗状态。保留 [本地录放使用说明](local-match-replay/README.md)、[分段接触验收](local-match-replay/contact-groups.md) 和 [L8 约定](ROLLBACK_L8.md)。本地完整比赛继续由玩家选择录制并手动保存。没有开启默认联机、给房间接入自动录制、增加联网角色或收集玩家档案。

## 合并核对

第一父为 `24939bdf397919f0ba10f288cea542a1b45ae9f1`，第二父为 `a087f2828712a55f4645e0fc7c44c93d7164d246`。相对共同基线 `2899adfc1c8d65d650cfbfb76583beedf6853039`，双方分别修改 175 和 144 条路径。合并树 `2a89223594f0f50993b86e81584b504ce4862941` 正好是 316 条路径的并集。单边的 172 和 141 条路径全部与对应父提交逐字节相同。三个共同文件分别用 `git merge-file -p` 重算，与最终文件逐字节相同。

| 两父差异块数 | 文件 | 审查结论 |
| --- | --- | --- |
| 18 / 8 | `core/BattleCore/Simulation/BattleSimulation.cs` | 保留接触组命中、防御、碰撞与段历史。L8 的输入时钟、受身与无反射时的空飞行道具路径保持原条件。未引入另一优先级候选 |
| 15 / 3 | `scripts/BattleScene.cs` | 保留本地录制选择、观战控制、种子、帧表与命中审计。L8 冻结期输入优化仍受非联网和旧受身路径限制。复核显式输入与参数缓存分支 |
| 2 / 1 | `tests/BattleCore.Tests/BattleCore.Tests.csproj` | 保留本地比赛和训练测试链接，以及 L8 的 `InputFeedbackTrace.cs` |

合并后唯一另改的运行时代码是 [RollbackCheckpoint.cs](../core/BattleCore/State/RollbackCheckpoint.cs)。双端实测取自修复后的树 `8d5d312c97fc61cff354c41512bddf2439751812`，隔离副本核对 4,740 个源文件。之后增加测试、验收工具和本文。未修改房间协议、端口、正式名单、资源或发行包。

## 先复现旧摘要失配

直接合并后，原有 `RollbackSnapshotTests.ProtocolTwoHasStableReferenceHash` 失败。空状态原期望为 `591389C2EA126CB7`，实得 `549348EB33A68FDD`。按字段反射写入的两席状态各多了一个空的 `SettledContactSegments` 存在标记。仅更新基准值会使旧档失配，忽略整个字段又会漏报不同的已结算段。

- 保留 wire 3、快照协议 2、构建 `BED21022`、Core 23、状态 30、60 Hz、D2/W8、128 帧校验上限、逐帧可靠 Hash 和终局原件约束。
- 旧字段顺序保持不变。只把 `FighterState` 上该属性对应的 `uint?` 后备字段从自动遍历中单独取出，名称或类型漂移会失败。两席均无段历史时，检查流逐字不变。
- 有段历史时，在协议字与非空根标记 1 之间写入三个 64 位小端字 `0x31474553`（SEG1）、P1 段掩码、P2 段掩码。缺席用 0 表示，状态校验禁止将 0 作为有效掩码。沿用 SHA-256 前八字节的小端读数。该标记只进入本机校验流，不增加包字段、不从对端读取状态。没有改变 `BattleCheckpoint` 或 NKMR v1 的编码。
- 开局旧向量恢复。另固定九组向量，包括换席、双席、最高有效位与全段，逐一做检查点往返。只把首个防御的段掩码从 1 改成 2 时，预先到达的对端摘要在 F8 触发 `Desync at frame 8`，只发布 F0 至 F7。原 L8 仅在无段历史房间验证互通，不能由此推断它支持 v3 角色。

## 可撤销的预测 KO

[RollbackContactTests](../tests/BattleCore.Tests/RollbackContactTests.cs) 使用公开的 [SegmentedStrike](examples/SegmentedStrike.fighter.json) 镜像。两端各自实例化 MatchSession、BattleSession、RollbackSession 和 DuelChannels。以 60 Hz 受控时钟调度经编码、解码的输入、冗余副本和校验，独立的无预测比赛给出逐帧参照。两局沿用同一对通道。此层在进程内直接开局，握手和实际 Seal 顺序由下一层 Godot 实测覆盖。

| 每局逻辑帧，从 0 起 | 权威结果和预测差异 |
| --- | --- |
| 8、17、26 | 分段防御，已结算段最终为 7 |
| 48、57、66 | 再次发动先防后中，真正命中锁为 `80000000`，第三段不再命中 |
| 88 至 95 | 扣留 F88 防御及覆盖它的副本。预测生命降至 0，已进入 KO 演出，W8 阻止继续预测。比赛仍在进行，权威生命为 10，显示和测试记录只到 F87 |
| 96 前 | 防御到达，重演 8 帧，KO 演出撤销，权威生命为 8。F97 和 F106 继续防御 |
| 128、149 | 再发动后真正 KO，演出结束才确定回合结果。每局各一次 Knockout 和 RoundEnded。演出期间仍提交按键，检查原始输入和实际屏蔽后的输入 |

正反两席各打两局，合计回滚 4 次、重演 32 步。每局发出 4 个校验请求和 64 个副本，额外注入重复投递。阻塞可靠后缀时，分别观察到已核对帧 72、149，而可靠前缀仍只到 56、133。最终每局均收齐到 149。两种攻方的两局末帧摘要分别为 `C200B2E489AB06B0` / `CCC75B66493C5B78` 和 `A43CE9554B80AA07` / `A178900115671A15`。

每次确认均比对完整检查点字节、原始与生效输入、比分、回滚摘要、显示事件序列和局内事件 ID。仅测试中将已确认回调送入 LocalMatchTimeline，写入临时目录，再从磁盘加载并独立复演。每个方向的两席 NKMR v1 文件逐字节相同，四次复演各 300 帧、56 个事件，共 1,200 帧。测试结束删除临时文件。该接线仅存在于测试中。

## 既有记录与回归

- Release 共通过 675 项，无失败或跳过。覆盖原 L8 的 109 项、训练、帧表、接触组、本地比赛、检查点等 562 项，以及新增 4 项。独立构建第二父的 22 项回滚矩阵，逐案比较两局帧数、末帧摘要、事件数、回滚批数和步数。双方均为 104,824 次确认、5,184 个事件、3,762 批、11,968 步。未将不同负载下的耗时差解释为性能变化。
- 在普通 Godot 构建中加载第一父此前由测试生成的三份 v1 文件，正席、换席、镜像各 1,322 帧，含暂停、单步、2 倍、4 倍和 Home 重播，逐帧比较两遍共 7,932 帧。另将 `b988f8d606ec9f049c5f0d5e04c85890f148fbd0` 的无段 v1 与本版互播，双向共 480 帧，文件字节相同。合计 8,412 帧，输入、有序事件、帧摘要与结果匹配。只使用测试工具先前产生的合成记录。
- 同名场地边界改变时拒绝播放。另跑原有 14 项损坏、版本、长度及内容异常样本，拒绝后仍可打开有效文件并取消。沿用旧版限制，不投影带有非空段历史的 v29 状态。没有迁移旧文件。

## 真实双进程结果

Linux x64、Godot 4.7.2 Mono Debug、.NET SDK 8.0.428。使用既有 FriendRoom 默认公开特瑞测试配置和 127.0.0.1 回环，每组一场两局。默认房间不提供分段合成角色，故没有把进程内的撤销 KO 说成实际网络房间内发生的撤销。无完整角色 manifest，在房间和离线工具中都走受身 28、缓冲 11 的公开回退路径。

下表为 11 组协议 3 的实测。批数与步数按两席求和。事件帧按席、局、帧去重，统计既被重演又包含权威事件的帧数。提前核对指原件到达前已根据匹配副本完成验证。保护列仅计哈希保护入口。末列是处理耗时超过 1/60 秒的更新数和总数。

| 运行条件 | 回滚批数 | 重演步数 | 最长回滚 | 涉及事件帧 | 提前核对 P1 / P2 | 保护 | 超时 / 更新 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 直接回环 | 12 | 33 | 4 | 3 | 0 / 0 | 0 | 120 / 4383 |
| F2 单向 2265 ms | 39 | 48 | 6 | 6 | 0 / 128 | 0 | 53 / 4528 |
| 同上，拦截副本 | 41 | 66 | 7 | 9 | 0 / 0 | 11 | 108 / 4427 |
| 仅丢弃第一份 | 7 | 8 | 2 | 0 | 0 / 80 | 0 | 37 / 4557 |
| F2 单向 4500 ms | 29 | 63 | 7 | 6 | 0 / 127 | 19 | 87 / 4547 |
| F2 双向 2225 ms，各加 40 ms | 85 | 312 | 8 | 29 | 96 / 96 | 0 | 192 / 4461 |
| F769 丢失一批输入 | 94 | 255 | 8 | 29 | 0 / 0 | 0 | 107 / 4534 |
| F1134 双向 950 ms，音效探针 | 34 | 93 | 7 | 9 | 16 / 16 | 0 | 374 / 4076 |
| 同上，加 Xvfb | 35 | 104 | 8 | 10 | 16 / 16 | 0 | 342 / 1491 |
| F2 单向 2265 ms，Xvfb | 37 | 68 | 7 | 8 | 0 / 128 | 0 | 69 / 2205 |
| 联合主机与原版 L8 来宾 | 31 | 61 | 3 | 5 | 0 / 0 | 0 | 43 / 4567 |

共 444 批回滚、1,111 步重演，涉及 114 个有事件的帧。每组每席 2,300 次确认、114 个事件，可靠 Hash 各收发 2,300 个。两席和各组的 frames.csv 均逐字节相同。每局仅在 F1149 产生一次 Knockout 和 RoundEnded，局末比分为 1 比 0、2 比 0。两局末帧摘要为 `2480D3AF64D7B6C7`、`94CEDB0CF3978D16`。

- Linux 文件 SHA-256 为 `568d9816fd3171aa55f3bebc9b0e69cd51d9968c1b74502a3a91050821806d26`。按历史 CRLF 归一后为 `2ede47953e9ba8cb7c5a2d2e159e5b37523cc0dc8722086f40981d1d805f1321`，通过既有 L7 基准。
- F769 组丢弃 6 个数据报，两次挡下相关哈希、一次挡下输入补发。P1 经 211.4076 ms 首次从末帧为 F772 的 InputBundle 补到 F769。实测触及输入保护，最终逐帧记录与直接回环相同。
- F2 单向 2,265 ms 组，P2 首次请求、收到副本、收到原件分别距发送 228.6872、253.6416、2,281.5610 ms，哈希保护 0 次。三方对照的 L7 在 next=130 保护 7 次，首末 Poll 结束差 103.9509 ms。联合版拦截 272 个副本后，在同一位置保护 11 次，跨度 175.5254 ms。原有 `--without-copies` 因果审计通过。L7 对照仅在临时树按原说明允许 Linux 绝对证据路径，Core 和协议逻辑未改。
- F2 单向 4,500 ms 组仍在 next=257、verified=128 保护 19 次，跨度 302.5729 ms，随后恢复。没有扩大 128 帧上限或削减校验频次。
- F1134 组首局终止帧 F1149 的副本先于发出 Seal 到达，两席分别早 703.723 和 719.866 ms。对应原件分别早 3.113 和 1.650 ms。虚拟显示组副本早 726.709、774.637 ms，原件早 0.543、0.681 ms。两席均先收齐可靠原件才封局。
- [音效探针](../tools/ContactGroup/RollbackSoundProbe.gd)观察原 FriendRoom 创建的 SFX 播放节点。仅测试场景在明确指定自动回环时订阅，未改声音资源、总线或正式场景。F1134 无窗口和 Xvfb 两组各席的节点序列与确认事件顺序相同，每席 28 次命中、6 次防御、2 次 KO。Dummy 音频只验证创建顺序与次数，未听音。
- Xvfb、Mesa 软件渲染、480×270 游戏窗口。两组联合版共 8 个终止更新均有 FramePostDraw，F1134 组为 39.7496 至 99.8455 ms，F2 组为 52.9447 至 75.2821 ms。11 组共 43,776 次更新中有 1,532 次超过 16.67 ms，最大 687.1502 ms。未作空闲负载控制，不能保证实时帧预算。

## 旧控制组与离线重演

另跑三组 L7 双进程控制。两次无窗口 F2 单向延迟对照都在 next=130 触发哈希保护，第二次共 19 次，跨度 302.6546 ms。相同联合版和拦截副本组与两个独立 L7 对照分别通过三方审计。Xvfb 的 L7 对照中保护跨度为 88.2075 ms，与联合版的 F2 虚拟显示组逐字节同档，双方各四次终止绘制回调完整。三个对照没有计入上表 11 组的性能统计。

将 14 份不同故障条件下的无段对局输入交给 RollbackHistory，分别绑定 L7 对照、未经修改的原版 L8 和联合版的实测 Debug Core。每次先按字节比较房间与离线工具所用 DLL。每版通过 14 场、32,200 帧、1,596 个事件。共 42 次离线重演，96,600 帧、4,788 个事件，全部符合逐帧参照。14 组使用同一套自动输入，不能解释为 14 套不同招式。

| 实测 Core | DLL SHA-256 |
| --- | --- |
| L7 Linux 证据路径对照 | `AA5990EC5D075C1281C6FF1F56548F4CC73C414C9186A70D0AE07817BE7DB8C9` |
| L8 第二父 | `78DF659FEC583063247A2196A6C80E5C4759D33A50B5822FD50F1D0525524A64` |
| 联合候选 | `07AC33A3BC0AB0430B79C354AFE606CF4226BBE5B8AAC8560F4CE95E0796D324` |

## 失败分支

| 试验 | 观察 |
| --- | --- |
| 联合主机与未经修改的 L7 `1440a3e4d230e152fd40759dde2d8819952efe34` 来宾 | wire 3 对 2。两端均报 `Incompatible wire version.`，退出码均为 2。主机只见 Hello，零提交。该旧来宾仅允许 Windows D 盘证据路径，核对来宾控制台与主机记录 |
| 来宾故障开关 version、manifest 以及 D3 对 D2 | 分别拒绝构建号、清单、延迟配置。version 只修改游戏构建号，旧线协议由上一行单独验证。均未 Open 或提交 |
| 隔离来宾的 `00-wing-galaxy.json` 只增加一个空格 | 核对 4,939 个文件，仅该文件不同，解析值不变。房间清单前缀从 `CC604780` 变为 `DFA00DCC`。双方拒绝，零提交。初次构建号和场地拒绝时夹具提前结束来宾，放行自然退出后两次均为两端退出码 2 |
| 来宾注入错误哈希，暂扣 R1 F48 可靠原件 | 主机只收到 ch1 的 HashCopy，本地 `6D9614BAB5FBB2AA`、来宾 `6D9614BAB5FBB2AB`，准确在 F48 中止。双方退出码 2，未收到目标 ACK，无 Seal、无完成报告。夹具按预期返回非零，不计为完整对局 |

[联合门禁](../tools/rollback_contact_gate.py)另对隔离证据副本做了七次反例检查。错误 wire 2、快照 1、延迟 3、窗口 9、多一条重演步、多一次 KO 声音、Seal 提前到可靠终止帧之前，均在相应检查处被拒。此处检验审计工具本身，对端真实拒绝的情形见上表。

## 适用边界

Debug 运行和 ExportRelease 编译通过。编译保留既有的 `BattleSimulation.SourceObjects.cs:152` CS8602，测试项目有 `ThrowTests.cs:284` CS8600。没有生成或修改发行包。未做 Windows、实体显示和扬声器、公网或异机验证。没有使用私有回放、完整角色素材或历史玩家数据。675 项为相关筛选集，未运行整个 Core 测试库。双端结论限于此次默认无段测试阵容，带段历史的证据来自进程内双端和本地 Godot 录放。旧配置或摘要不符时拒绝，不提供跨版本猜测迁移。

## 复测

用仓库外的新目录分别准备原版 L8 工作树 `L8`、本候选、测试生成的第一父录制目录 `PREVIOUS`、构建好的 `b988f8d` 工作树 `OLD` 和输出目录 `OUT`。录制目录包含 first、swapped、mirror 的 record 日志与测试档，可按[前一轮步骤](local-match-replay/contact-groups.md)在第一父重建。设置 `GD` 为 Linux Mono 引擎绝对路径，使用隔离的 HOME 和 XDG 目录并导入公开资源。在候选根目录运行以下命令。

```bash
set -eu
export NEWKOF_ROLLBACK_TRACE=1
mkdir -p "$OUT"
T=tests/BattleCore.Tests/BattleCore.Tests.csproj
dotnet test "$L8/$T" -c Release --filter 'FullyQualifiedName~.RollbackMatrixTests' \
    --logger 'trx;LogFileName=l8.trx' --results-directory "$OUT"
dotnet test "$T" -c Release \
    --filter 'FullyQualifiedName~.Duel|FullyQualifiedName~.Rollback|FullyQualifiedName~.FrozenReplayInput|FullyQualifiedName~Training|FullyQualifiedName~MoveList|FullyQualifiedName~R17CharacterIntegration|FullyQualifiedName~MainCancel|FullyQualifiedName~FrameData|FullyQualifiedName~LocalMatch|FullyQualifiedName~MatchTests|FullyQualifiedName~MatchDeterminism|FullyQualifiedName~BattleSession|FullyQualifiedName~Q2Replay|FullyQualifiedName~ContactGroup|FullyQualifiedName~ContactSegment|FullyQualifiedName~FighterDataTests|FullyQualifiedName~FighterAuthoringViewTests|FullyQualifiedName~BattleCheckpoint' \
    --logger 'trx;LogFileName=joint.trx' --results-directory "$OUT"
dotnet build NewKOF.csproj -c Debug
python3 -B tools/GodotUiAcceptance/contact_match_replay.py --godot "$GD" \
    --regular-project "$PWD" --replay-fixture "$PREVIOUS" --out "$OUT/segments"
python3 -B tools/GodotUiAcceptance/local_match_compatibility.py --godot "$GD" \
    --new-project "$PWD" --old-project "$OLD" --out "$OUT/legacy"
```

最小双端复测需 `PORT` 和相邻的下一本机临时端口空闲。保留每次运行的独立目录，串行执行。只在测试夹具加 `--sound-probe` 时，额外的测试场景才观察音效节点。下方脚本直接复用原始矩阵和双端审计，另逐批展开回滚区间对照 replay.csv，核对提交次数、终局副本与原件的先后顺序、音效顺序和跨组逐字节一致性。

```bash
python3 -B tools/rollback_l8_pair.py "$GD" "$PWD" "$OUT/clean" --port "$PORT" --profile clean
python3 -B tools/rollback_l8_pair.py "$GD" "$PWD" "$OUT/terminal" --port "$PORT" \
    --to both --frame 1134 --hold-ms 950 --sound-probe
python3 -B tools/rollback_contact_gate.py --baseline "$OUT/l8.trx" --candidate "$OUT/joint.trx" \
    --terminal "$OUT/terminal" "$OUT/clean"
```

完整故障组、L7 仅调整 Linux 证据目录的差异块、`--without-copies` 三方审计、Xvfb 和绑定实测程序集的 RollbackHistory 见 [L8 复验步骤](ROLLBACK_L8_RUN.md)。本次将联合候选作为其中的 L8 运行端，F1134 组额外开启音效观察，另在 Xvfb 重跑该组。将其他成功的协议 3 目录依次追加到上面独立门禁的末尾。离线工具只有在确实缺少默认角色 manifest 时才可传 `--no-manifest`，并先用 `cmp` 核对使用的 Core 程序集。全部原始日志、测试文件和回放留在隔离目录，不提交到仓库。
