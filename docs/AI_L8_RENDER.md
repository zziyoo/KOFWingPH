# 局部模糊、确认录像与离线双席核对

同一份公开合成 NKMR 从两席确认流、本地菜单和离线读取三条路径得到相同的帧见证。启用或关闭本地模糊没有改变录像字节。**实际跑跳模糊样本的战斗配置不在白名单内，仍然拒绝**。没有新增游戏运行时改动、采集、训练或网络录像入口。

## 合并来源

| 位置 | 提交或树 |
| --- | --- |
| 第一父，渲染与回滚 | `9ae83f941365564d8118730e819f93f8dcbdedd7` |
| 第二父，离线合同与回滚 | `ffad4b90cbc6bfba4499e8e606ab5a0cb316a88a` |
| 唯一共同祖先 | `33662470f906e2d8c119e13955ca7cf54460f60c` |
| 合并后尚未加本轮测试与说明的树 | `49d09f3864114f20ce451bad11b88d21823ee03b` |

相对祖先，两侧分别改 131 和 120 条路径，交集为空。独立索引分别在每个父上应用另一侧的完整二进制补丁，两次得到上表同一棵树。逐路径核对 251 项的文件模式、对象和删除情况，均与所属父一致。

实际交点在录像头。第二父的 [BattleScene.LocalMatch](../scripts/BattleScene.LocalMatch.cs) 将原配置计算交给 [LocalMatchHeader.Bind](../scripts/Game/LocalMatchFile.cs)，保留空配置参与绑定、字段顺序及大小写，离线读取从同一次解码的内容计算含校验尾的文件摘要。第一父的预热、清理、模糊、火花和预测路径保留。两侧 Core 都与祖先一致。运行依赖清单与第一父相同，游戏未引用 AiPolicies 或 AiExchange。保留 NKMR v1、Core 23、状态 30、网络协议 3、快照协议 2、D2/W8 和 60 Hz。PRJ1 扩展与旧无扩展写法均未修改。

## 从菜单到双席样本

[菜单脚本](../tools/GodotUiAcceptance/projectile_match_ui.py)增加可选的双向配置，省略参数仍使用原测试方式。开组跑动和大影跳均 100%，关组省略两个键，保留缺省关闭。两组都用正常预热和独立临时目录。每种组合以 F7 录制保存，另一配置下 F11 进入、F3 暂停、F10 单步、F5 加速、Home 重播。两局均逐帧比较输入、见证和事件，复核比分、血量、回合结束和 KO。改动强波点数的四次反例均在开打前被菜单拒绝。

| 点数 | NKMR SHA-256 | 每端两局唯一事件 | 碰撞／改主 |
| --- | --- | ---: | ---: |
| 3/1 | `B0CCAB1E1462A69AFC38A654C0FA8E2EF36C9825288D65F77EAEBD1B4247C722` | 304 | 4／2 |
| 1/3 | `7037358DC52474A06C4C5D9EBDD9B680413B9E9498BE28CFF17FA9B006727340` | 304 | 4／2 |
| 1/1 | `4D0D9F1966819C187B275DF1BBE81F2B146596C214B22B3735D307DC64D9E13D` | 294 | 2／0 |

六次录制各 43,406 字节、1,076 个战斗提交，每份复播两遍，合计 6,456 次录制和 12,912 次播放提交。两个方向的汇总逐字节相同。除构建摘要外，三场汇总与第一父原有不预热门禁相同。

[确认链测试](../tests/ReflectionCredit/PriorityRollbackTests.cs)保留两个强波方向，补上等点同拍出生双消。真实 DuelChannels 编解码和两份 RollbackSession 在同进程内投递。每局丢 14 个覆盖 F24 的输入包，80 个哈希副本中丢第一个，另含重复与延迟包。修复前两端 F25 各看到一枚己方波，均没有碰撞。录像只到 F23。修复后两端各重演 8 步，三场六局共 96 步。只有 Confirmed 推进各自独立的比赛和录像。在本夹具中，开场 11 个中性输入只预置命令识别，测试相应补偿回滚起始计时，逐帧核对检查点、回滚哈希、事件与比分。每场直录、两端确认录制和菜单的两个版本都匹配表中完整摘要。此结论限于合成夹具，NKMR 本身不含确认来源证明。

- F25 等点波同时消失，下一个实体号为 3。两席记录同一个事件号，各自的波由 1 点变为空，无后续反射。强波方向 F25 从 3 变 2，F29 由另一席改主，保留 2 点和原定义。F59 新 3 点波击消反射波，余 2 点。返回波未造成伤害。独立实扣例另验证同拍反射命中 45 点，仅归反射方一次。
- 两局的 F34 防御扣 2，F43 命中扣 17 并锁组，F52 不再支付。每席每帧逐项核对输入、原始见证、事实所属帧和席位、前后血量与实扣守恒。开场不计样本，动作标签为空。每场 2,152 个唯一席位步，胜方实扣 2,000，两席均 0 分，未归因实扣为 0。
- [离线门禁](../tools/AiPolicies/Recordings/check_render.py)只读取显式指定的临时输出下八份固定文件和配套配置、汇总。先核对文件和配置摘要，再把副本交给真实 CLI。每次调用前后比对临时目录的内容、inode、时间和权限。正反方向的逐席评价输出逐字节相同，优先点、事实和评价摘要与[历史固定值](ai-l8-priority/summary.json)一致。身份仍为 unknown，动作和确认历史仍为 unavailable，权重全零。
- 强波两方向自动同源，等点的 F28、F58 有差异，显式用 `groupWith` 关联正席。统一放入 test。任一方向的三份文件与六份文件逆序混排得到相同索引。共一组、三场、6,456 个席位步，无独立泛化留出组。重复副本和换席来源各做一次跨分区反例，均拒绝。

## 实际模糊与拒绝边界

三个白名单配置只验证设置隔离，脚本没有触发跑跳模糊。[实际触发用例](../tools/GodotUiAcceptance/projectile_match_motion.py)为临时角色加入高级移动并改变终结技，沿用相同 ID 与 3/1 点数。两种设置录得同一份 13,566 字节的合成文件，SHA-256 为 `5F352C386B42D00CA17C837402A1F666C1A2A8F106AC571F04633B0AFD33A5DB`，实际配置摘要为 `A1C7CD3889FE6E2C98E4E5057A093E8EF44670DA8B757D1D589CD1EE1D87E82D`。它不属于[三种已固定的优先点配置](../tools/AiPolicies/Recordings/RecordingProfile.Priority.cs)。两次直接读取和两次混入合法清单，即使给出正确双摘要，均退出 2、标准输出为空，没有部分记录。

每份录制 330 步、回放 660 步。开启组录制时两席同时显示模糊每局 35 次，回放首遍 34／9 次，Home 后 35／9 次。单步、暂停和关闭组均为零。另在火花、影跳、跑动期间分别重启，四段前缀 18、105、145、44 步都与原录制一致，每段第一次绘制无残留，出生抵消只亮一次。两配置与第一父的计数和摘要相同。

## 确认画面与回环

- 两种设置分别运行[双场景探针](../tools/ContactRender/network.py)。每次训练连续重置 5 次，F1 出生抵消后暂停重画 3 次，仅保留一个火花、一次反馈。两席各测迟到跑动和防御。F12–19 未确认时隐藏模糊并断开图集，确认恢复。预测 KO 时 HUD 仍为 F11 的 35 HP，重演后两次防御剩 30，随后实际命中剩 13。双席 4 对、每对 32 帧的确认摘要和两档输出与第一父相同。
- 无头、GL Compatibility 和 Vulkan Forward+ 都测缺省、全开、缺省且禁用预热。9 组各有 203 条观察，结果 JSON 与第一父同设置逐字节相同，状态序列摘要均为 `979d3ec10ba3df6f580e110fa34c143b82e165155e7154441ba64fc94b34a29e`。Xvfb、Mesa llvmpipe 下 594 张 PNG 也逐字节对齐。对比各后端的缺省与全开，均仅 21 张在角色局部范围内变化，分别为 48,796 和 49,099 个像素。HUD、停步和预热对照均通过。复用已导入缓存，359 份跟踪数据与仓库一致。含合成图集和缓存的 667 份文件前后摘要相同。合成攻击动作缺映射时走几何后备，虚拟 GL 不支持调整垂直同步。
- 双进程仅用公开默认房间和 127.0.0.1。并发负载下两次按第一父参数从首局 F1134 双向暂扣 950 ms，**原终局副本断言均失败**，先缺 P2、后缺 P1。发送端收到请求后分别过 16.580 和 18.222 ms 才发送 F1149 可靠原件，请求时只有 F1134–1148 共 15 个副本可用。接收端收到原件后 0.782 和 0.837 ms 才封局。两次皆无提前封局或错误确认，不能把这两次算作双端末帧副本先到。
- 在测试中继上双向另加 40 ms，仍从 F1134 暂扣 950 ms，两端均达到末帧副本先到、随后收到可靠原件、最后封局的原严格要求。此组主机模糊全开，另跑来宾全开的 burst 丢包组。两场合计 9,200 次确认、456 个事件、142 批重演 496 步、55 个有事件的重演帧、5,309 次预测姿势绘制。并发时 390/8,506 次完整更新超过 16.67 ms，峰值 1,764.597 ms。**未通过硬耗时预算**，含调度和模拟耗时，无法单独归因于模糊。
- 结束其他并发任务后，按原参数再单跑一次，通过原严格门禁，无 cgroup 节流。两端 F1149 副本各早于封局 690.881 和 667.901 ms，可靠原件各早于封局 0.803 和 1.094 ms。共 4,600 次确认、228 个事件、1 批重演 1 步，未重演有事件的帧。14/4,678 次完整更新超出 16.67 ms，峰值 74.380 ms。原参数结果受时序影响，本轮未改变补发规则或放宽断言。
- 上述五场每席均 2,300 帧、114 个事件，命中、防御、KO 各创建 28、6、2 个声音节点。10 份确认 CSV 均与历史 LF 文件逐字节一致，SHA-256 为 `568d9816fd3171aa55f3bebc9b0e69cd51d9968c1b74502a3a91050821806d26`。新旧 Debug Core 离线交叉重演五场，另以新 Core 验证旧 Boot，共 25,300 帧、1,254 个事件相同。10 份独立用户目录未产生录像或 AI 数据。真实回环没有触发预测 KO 撤销，此项由同进程双席探针覆盖。回环 CSV 未用于 AI 评价。

## 回归与边界

| 范围 | 结果 |
| --- | --- |
| 默认 Release Core 筛选 | 1,026/1,026，与第一父同名同结果，14 项接触回滚输出也相同 |
| WithCreditAudit | 合并原树 377/377，最终 378/378，原 377 项名称、结果和标准输出一致。和默认组重合 353，共 1,051 项 |
| L8 与旧兼容 | 22 场 104,824 次检查，5,184 个事件，3,762 批回滚、11,968 步重演。17 个无扩展状态、34 份快照与 4 个握手包对齐历史。MechanicsRollback 16/16，768 确认、232 重演 |
| N、N2、K | 1,466、7,202、316,087 帧。七份 Linux 输出与既有基准逐字节一致。N2 检查点对照仓库 CRLF 摘要需转换行尾。K 验证公开固定输入 9 人 162 局、12,138 个事件，文件 SHA-256 为 `982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0` |
| 离线工具 | AiPolicies 相关筛选 111/111，AiExchange 5/5。原优先点检查含 9 次拒绝，与既有汇总逐字节一致。新增[跨设置索引](ai-l8-priority/render.json)固定 6 次拒绝 |
| 旧档 | 普通场景重录分段正席、反席、镜像，默认零权重的[证据和评价](ai-recording-evaluation/contact.json)相同。旧版 `b988f8d606ec9f049c5f0d5e04c85890f148fbd0` 独立重录重播两局 120 帧、实扣 116。[旧版汇总](ai-recording-evaluation/legacy.json)及[四场索引](ai-dataset-index/summary.json)逐字节一致，含 8,172 席位步、两组和 22 次拒绝 |

本轮只用公开受控输入和临时测试目录。未跑全量 Core、需要私有素材的 Stage33Mode2Wave 用例、模型训练与完整策略套件。构建仍见 CS8602、CS8600、CS0436 和 VSTest 临时目录提示。没有测量独显、真实显示器、165 Hz、实体音频、跨机网络、首招延迟或显存峰值。没有更改正式角色、名单、策略、发布包、网络配置或合并主线。未加入消散、L9 或灼烧滤镜。

## 最小复跑

在已准备导入缓存的隔离 Linux 项目内，使用 .NET 8.0.428、Godot 4.7.2 Mono 和 Python 3.12。将 `GD` 指向 Godot 可执行文件。全程使用新建的合成输出目录，禁止指向个人录像目录。离线门禁只接受上面的精确文件。输出仅为汇总。

```bash
set -euo pipefail
out=$(mktemp -d)
dotnet build NewKOF.csproj -c Debug -p:NuGetAudit=false
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
for direction in off-to-on on-to-off; do
  python3 -B tools/GodotUiAcceptance/projectile_match_ui.py --godot "$GD" \
    --cross-blur "$direction" --out "$out/$direction"
done
python3 -B tools/GodotUiAcceptance/projectile_match_motion.py --godot "$GD" --out "$out/motion"
python3 -B tools/AiPolicies/Recordings/check_render.py "$p" "$out" \
  | diff -u docs/ai-l8-priority/render.json -
file=play/XDG_DATA_HOME/godot/app_userdata/NewKOF/match_replays/test.nkmr
python3 -B tools/AiPolicies/Recordings/check_priority.py "$p" "$out"/off-to-on/{first,swapped,equal}/"$file" \
  | diff -u docs/ai-l8-priority/summary.json -
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false -p:WithCreditAudit=true \
  --filter 'FullyQualifiedName~PriorityRollbackTests'
dotnet test tests/AiPolicies.Tests -c Release -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~Recording|FullyQualifiedName~Credit|FullyQualifiedName~LateInputsTests|FullyQualifiedName~RewardLedgerTests|FullyQualifiedName~ActionMetricsTests'
dotnet test tests/AiExchange.Tests -c Release -p:NuGetAudit=false
```

默认测试按 [L8 原筛选](ROLLBACK_L8_PROJECTILE.md#复测方法)，审计测试按[第二父的 WithCreditAudit 筛选](AI_L8_PRIORITY.md#复验方法)。渲染使用[第一父的双项目和双席命令](ROLLBACK_L8_RENDER.md#复跑)，保持普通房间与合成图集分开。收集新的独立原参数样本后，再在同一脚本中执行以下两组。只给本机测试中继增加延迟，原 `check_terminal` 断言保持不变。

```bash
pair terminal-40 host --to both --frame 1134 --hold-ms 950 --delay-ms 40 --sound-probe
pair burst-control join --profile burst --sound-probe
python3 -B tools/rollback_contact_gate.py --projectiles --baseline "$base" --candidate "$joint" \
  --terminal "$out/terminal-40" "$out/burst-control"
```

其中 `base`、`joint` 是两份独立的首父和本候选 TRX 完整路径，两份都需在默认筛选前设置 `NEWKOF_ROLLBACK_TRACE=1`。详见[旧档门禁](AI_DATASET_INDEX.md)和[训练对照](../tools/ContactRender/README.md)。原始录像、逐帧状态、图像、通信记录及二进制均未提交。
