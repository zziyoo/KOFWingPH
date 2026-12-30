# L8 优先点录像的离线评价与分组验证

[跨模糊录放与等点确认](AI_L8_RENDER.md) · [合成摘要](ai-l8-priority/summary.json) · [单场约束](../tools/AiPolicies/Recordings/README.md) · [显式清单](../tools/AiPolicies/Recordings/DATASET.md) · [L8 原门禁](ROLLBACK_L8_PROJECTILE.md)

本次把可复验的对撞、改主和实扣交给同一份只读席位样本。未来模仿接口可以读取观察和输入，奖励评价可以读取已证分项。开场输入和预测帧不计样本，未记录的动作意图仍为空。所有默认权重保持为零，样本只留在调用进程。未训练或更换正式 AI。

## 合并审查

第一父为离线数据集索引 `6dd49309640a6ee8f4c69baa9b7660f38557c19b`，第二父为 L8 联合候选 `33662470f906e2d8c119e13955ca7cf54460f60c`。共同祖先为 `24939bdf397919f0ba10f288cea542a1b45ae9f1` 和 `5d8613e7709157108644f4542a1d8e57b6972949`。合并预演和实际未提交合并均得到树 `06cfe8ae8fe9a549e2e45645a939f821633fbbb5`，没有文本冲突。核对了测试项目的条件引用，保留 L8 通道与独立信用审计。相对第二父，游戏层沿用第一父的共享配置绑定和单次读取摘要，Core 及 O2 实现不变。新改动只涉及 AiPolicies、测试与说明。

两个父提交可以自动合并，但合并后原读取器仍拒绝 `compat-arena`。只接入配置后，3／1 发生 2 次未证改主、4 次缺对撞配对、2 次不可见出生和 186 次不可信实体。旧路径要求前帧两枚飞行物均存在，并移除对撞双方。优先点模式允许实体在出生当拍消失，也允许胜方扣一点存续。这是本轮修复的语义缺口。

- [配置](../tools/AiPolicies/Recordings/RecordingProfile.Priority.cs)只识别原脚本的三种配置摘要。重建内置 ASCII 定义和 JSON 字节后再次调用游戏的 `Bind`。同一角色名可以有不同配置，未接受任意路径或角色。该校验不授予文件使用权。
- [审计](../tools/AiPolicies/Credit/PriorityEvidence.cs)在双步复算之后，按局重新核对实体。以帧初主人、真实发动、出生门和连续分配号确定出生。消失的一方还需唯一对撞锚点、配对、位置、接触框和预算与帧末一致。两席对撞事实共用事件号，按局和事件号只计一次。反射要求既有的命令边沿和窗口证明，保持原定义归属，记录实际新主人。点数和伤害互不代替。
- 优先点仅支持公开单段恒速夹具。多对撞、同实体改主当拍对撞、缺失锚点、无法绑定的出生和缺少归属见证的改主拒绝整场。终局可以清除仍在途的实体，该清场不计为自然到期。终帧若失去必须的接触或改主快照，仍拒绝。只读取显式选择的原始记录，核对独立复算结果。
- [逐席样本](../tools/AiPolicies/Recordings/RecordingEvaluation.cs)新增只读 `Priority`。报告的可选 `priority` 和索引的可选 `prioritySha256` 绑定新事实，旧档不写这两项。NKMR、AiExchange、账本和清单均保持 v1。操作者未知、动作标签为空，确认史不可用。提交位和实际生效位仍分开。

## Godot 菜单与双席复算

云端 Linux x64，.NET SDK 8.0.428，Godot 4.7.2 Mono 无头。用原菜单脚本在隔离目录新生成三场公开合成 NKMR，每场两局，开场每局 11 拍，战斗 F11 到 F548 共 538 拍。合计实战 3,228 帧，两遍回放 6,456 帧，均逐帧相同。三个文件 SHA-256 均匹配第二父的公开结果，强波从 3 改成 2 的两次回放均被游戏拒绝。

| 优先点 | 比分 | 事件数 | 对撞 | 接手席与次数 | 双席实际扣血输出 | 返弹扣血 |
| --- | --- | ---: | ---: | --- | --- | ---: |
| 3／1 | 2∶0 | 304 | 4 | P2 两次 | 2000／0 | 0 |
| 1／3 | 0∶2 | 304 | 4 | P1 两次 | 0／2000 | 0 |
| 1／1 | 2∶0 | 294 | 2 | 无 | 2000／0 | 0 |

F24 同拍重拳。F25 两弹出生，等点双消，强波由 3 变 2。F29 反射保留 2 点和原定义，倍率为 1.5 倍，存储值为 1,500,000。F59 由原主人发出的新 3 点弹与已改主的 2 点弹相撞，新弹以 2 点存续。每局 F34 防御扣 2，F43 命中扣 17 并锁组，F52 不再支付。后续 33 次扣 29 和最后一次扣 24，F543 归零，F548 才产生 KO 和回合结束。两席默认得分均为 0，三场均无未归因实扣或未证改主。

另用[同一公开配置下的独立输入](../tests/AiPolicies.Tests/PriorityRecordingTests.cs)验证真实返弹扣血。双席各打一场，首局同拍等点双消，次局仅一方发弹。F6 发生改主并立即命中，实体以 `HasContact=true` 保留到该拍结束。最初按旧弹逻辑要求立即消失会误拒。现在要求先反射后命中、唯一接触框、锁存及扣血守恒。仅反射者记 45 点 `ReturnDamage`，原发射者记 45 点 `Taken`，下一拍不能重复支付。改动命中归属、事件顺序、锁存、框、锚点、剩余点数或倍率均拒绝。

## 分区与确认

[命令行检查](../tools/AiPolicies/Recordings/check_priority.py)只接收上述三份点名的合成文件。共 6,456 个席位步，排除每局开场。正反强波互换两席并翻转方向后逐帧相同，不能跨区。等点对照的按键有少量变化，精确算法得到两个组。种子 2882400018 的算法对照下，训练、验证、测试分别为 2,152、4,304、0 步。由于三份都来自同一脚本，实际同源选择用 `groupWith` 关联，得到一组 6,456 步，另两区留空。没有可用于泛化评价的独立留出组。清单逆序、预期索引、同源跨区、镜像跨区、配置和内容固定值、重封末帧与配置篡改均已核对。九次非法请求均拒绝，未写入输入目录。

[确认链测试](../tests/ReflectionCredit/PriorityRollbackTests.cs)以双席 D2/W8、冗余通道和要求对方哈希的 RollbackSession 在进程内编码和投递数据包。每局丢弃 14 个覆盖 F24 的冗余输入包（含刷新），发送 80 个哈希副本并丢弃首个，重复部分包并延迟可靠哈希。预测中的 F25 只有一枚弹，没有抵消。确认记录在 F23 停住，修复后回滚八帧。仅用 Confirmed 输入驱动各端独立 MatchSession，逐拍核对回滚哈希、事件、锚点、接触框、完整检查点和比分。每场每端 304 个唯一事件，每局 F548 终止、确认及哈希均同步。两份确认录像与直接路径及 Godot 文件的 SHA-256 相同，两端改名副本合并后索引与单份相同，每场仍为 2,152 个唯一席位步。

该桥接只验证固定的 11 拍中立开场。L8 从 F0 步进会写出中立移动历史并计时，NKMR 开场只预置命令历史。测试对 L8 初始时钟补 11 拍，两个录制端按正常流程独立预置开场，比较双方每一战斗拍的结果。未宣称两种开场的内部预状态一致。没有新增网络录制入口，不能从 NKMR 反推网络确认或预测历史。

## 复验方法

在仓库根目录用 .NET 8 Release。R19F 的公开测试图按[旧门禁准备说明](training-record-library/README.md#linux-云端复测)取自仓库历史，只放在忽略目录。默认回归使用 [L8 文档](ROLLBACK_L8_PROJECTILE.md) 的完整相关筛选。下面另外启用测试项目对离线工具的条件引用。

```bash
set -eu
T=tests/BattleCore.Tests/BattleCore.Tests.csproj
dotnet test tests/AiPolicies.Tests -c Release -p:NuGetAudit=false
dotnet test tests/AiExchange.Tests -c Release -p:NuGetAudit=false
dotnet test "$T" -c Release -p:WithCreditAudit=true -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~ProjectileReflectClashTests|FullyQualifiedName~ProjectileMatchReplayTests|FullyQualifiedName~R17ProjectileInteractionTests|FullyQualifiedName~FighterBalanceEntityTests|FullyQualifiedName~ReflectionHelperTests|FullyQualifiedName~LocalMatch|FullyQualifiedName~ContactGroup|FullyQualifiedName~MatchTests|FullyQualifiedName~MatchDeterminism|FullyQualifiedName~BattleSession|FullyQualifiedName~Q2Replay|FullyQualifiedName~PriorityRollbackTests|FullyQualifiedName~RollbackContactTests|FullyQualifiedName~ContactProjectileIntegrationTests'
```

在已准备好 Debug 导入的隔离 Linux 测试项目中，将 `GD` 指向 Godot Mono，`OUT` 指向全新的临时输出目录。原脚本只在自己新建的临时项目中操作。把生成的三份合成录像完整路径按顺序赋给 `first`、`swapped`、`equal`，不要指向个人录像库。

```bash
dotnet build NewKOF.csproj -c Debug
python3 -B tools/GodotUiAcceptance/projectile_match_ui.py --godot "$GD" --out "$OUT/waves"
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
python3 -B tools/AiPolicies/Recordings/check_priority.py "$p" "$first" "$swapped" "$equal" \
  | diff -u docs/ai-l8-priority/summary.json -
```

单场可直接运行 `dotnet "$p" read-recording "$first"`。多场按[清单规格](../tools/AiPolicies/Recordings/DATASET.md)指定同目录文件名和每份完整文件与配置的 SHA-256。将等点项的 `groupWith` 设为正席文件 SHA-256，三项都显式设为 `train`，可用下列命令核对同源分组摘要。分区名只是索引键，不会训练。

```bash
dotnet "$p" dataset-index "$manifest" 1650B23DB12CB40B3EB7C1E43A985DEA983FCA1F98D872580967EFEF29F6EA95
```

旧数据按[数据集索引](AI_DATASET_INDEX.md)、[单场录制](AI_RECORDING_EVALUATION.md)和[奖励账本](../tools/AiPolicies/Rewards/README.md)的公开合成步骤复算。本报告仅含汇总，未提交录像、逐帧状态、角色素材、程序二进制或模型。

## 回归证据

- 恢复历史提交 `5bc102c386b900cfa2777f630bafb5b89cc414d2` 中忽略的两张公开测试图后，第二父的 Release 相关筛选 1,026／1,026，无跳过。首次 1,025 项通过，唯一失败为 R19F59 缺 `atlas-000.png`。保留 PRJ1 老默认哈希和余额、新倍率和原始采样标记按实体绑定、同拍出生抵消、反射换主、晚到防御撤销预期致死的原测试。主筛选中的 RollbackContactTests 共 14 项。
- 另行运行 `FullyQualifiedName~.Stage33Mode2WaveTests.&FullyQualifiedName~Projectile`。TwoMode2ProjectilesCancelEachOther、LiveProjectileBlocksTheNextWaveUntilItIsGone、StandingBackGuardsTheNativeProjectileForNineChip、WaveSpawnsTheNativeProjectileAtTickFourteen 四项均因缺少 `data/imported-characters/terry98-stage33-wave-r1/mode2.fighter.json` 失败，与第二父的独立缺件记录相符。没有补造资料，也没有计入上面的通过数。
- 合并原树的 L8 22 个场景，与独立构建的 `2fcb8e90d0fa2fa6685808f642d93c5a75790a91` 进程内调用原 Theory 的所有数据行比对。104,824 次确认、5,184 个事件、3,762 批回滚、11,968 步重演。剔除计时和内存分配量后的两局哈希、两席计数和重演轨迹逐字节一致，SHA-256 为 `1fb01480d91f11662caba1744c5d92a17c612b33bcb942f7de1c1b8412fcb440`。本轮没有修改 D2/W8、协议、验证保护线或呈现时机。
- O2 v29 在同一原树离线重跑 N 1,466、N2 7,202、K 316,087 帧，共 324,755。K 为 9 人、162 局、12,138 事件。七件结果与五套已留存 Linux 参考逐字节比对 35／35，另以旧 L2 夹具复跑 N2 四件相同。历史 CRLF 检查点与 Linux LF 仅差 7,202 个换行字节。上述原树与最终树的 Core、O2、Godot 入口、合成素材和矩阵代码一致。
- 原三场合成档复算连同 17 个异常文件及 5 个非法请求通过。旧工程另在隔离临时目录重录并回放 120 帧，两局超时，实扣 116。两份汇总与原[三场](ai-recording-evaluation/contact.json)、[旧档](ai-recording-evaluation/legacy.json)逐字节一致。[四场索引](ai-dataset-index/summary.json)仍为 8,172 席位步、两组，22 项拒绝，两种索引摘要与历史一致。
- [旧奖励汇总](ai-reward-ledger/summary.json)逐字节一致，含 17 项账本对照、5 项迟到输入和四份已固定完整 SHA-256 的公开 Kai／Rei v1 交换文件。另比较四份信用审计和四个固定策略对照，重跑 4 场 2,700 帧、8 次审计，拒绝 5 份重封异常和 2 个非法路径。未提交旧数据或模型。
- AiPolicies.Tests 135／135，按名称比对完整保留第一父的 118 项，新增 17 项。包括超时清场、同拍反射实扣和破坏证据的用例。另测普通命中扣 30，防御事件报告硬直 2、实际削血 3，削血保留为未归因，均无次拍重复扣款。最初防御夹具以为后退和站立会在同一帧接触，实际走动改变了距离，改用下后防御并检查实际唯一接触及其后续消失。
- 条件引用 WithCreditAudit 下的联合筛选 377／377，包含 61 项 ReflectionHelperTests、48 项 ContactProjectileIntegrationTests 和两项真实回滚确认至索引的对照，与默认筛选部分重复。按单文件 test 分区核对时，正席索引 SHA-256 为 `F7221FCACB3D38E6EE311103FF3C38E08C15A5C25695BF87B5CA11092546FBB9`，换席为 `863A4D3BBA756968E1EC36B6C2E6F633DDF3246018D1AA20426CEA3FE8850E1A`。两个独立分区测试仅核对同一场的直接路径和确认路径，不构成两个可拆分的数据集。
- AiExchange.Tests 5／5。旧交换 CLI 共 78 次调用，8 次接受，6 次拒绝覆盖，31 个异常文件。使用已有合成实验策略复演四场开发集对照，v1 再导入逐字节一致，7 个异常参数或版本拒绝。未重训、调参或重新评价留出集。
- 新旧五份复算汇总均与相应固定结果逐字节一致。新三场摘要文件 SHA-256 为 `47c606bbb3351c9ee14bbb81198b311882d12ba132de666d0b3d09096feec290`。该值覆盖摘要文件字节，区别于样本索引摘要。

## 实测边界

本轮没有使用私人角色包、真人输入、个人录像目录或外部模型，未开启隐藏角色，未上传数据或修改网络设置。只跑了上述公开合成、旧档、O2 和选定的相关测试。未跑完整 Core 全集、依赖私有素材的 542 档、实际 LAN、Windows 实机显示与声音、严格空闲或性能上限。进程内过包只核对确定性与确认路径，不能据此推断掉帧概率或尾延迟。既有 CS8602、CS8600、旧 TerryDemo 夹具的 CS0436、xUnit 分析器和 VSTest 临时目录提示仍在，Godot 初次导入有既有 `p_position > length` 提示，三场实测进程无错误。
