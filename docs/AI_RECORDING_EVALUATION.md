# 从完整本地录制复算双席评价

[使用说明与数据合同](../tools/AiPolicies/Recordings/README.md) · [分段实测摘要](ai-recording-evaluation/contact.json) · [旧版实测摘要](ai-recording-evaluation/legacy.json) · [账本证据定义](AI_REWARD_LEDGER.md)

本轮为两条离线 AI 路线提供共同的已验证提交序列。给定一个明确选择的本地文件，先按实战路径重放至终局，再提供席位视角下的状态、输入和奖励分项。命令行只返回汇总。默认双方得分为 0。未训练模型、写入玩家记录或改变正式 AI、权重、角色、名单和发布包。

## 双父及差异

| 基准 | Git 对象 |
| --- | --- |
| 第一父，离线奖励账本 | `9d1bae3b0e8de46da5968b520618e31614693118` |
| 第二父，完整本地比赛和接触组 | `24939bdf397919f0ba10f288cea542a1b45ae9f1` |
| 共同基线 | `2899adfc1c8d65d650cfbfb76583beedf6853039` |
| 加入本轮适配前的自动合并树 | `7db4853455ffaf64ccbceec4e7532745aac2c273` |

相对共同基线，两父分别修改 113 和 175 个路径。自动合并树中的 105 和 167 个独有路径均与各自父提交逐字节相同。对 8 个共有文件分别执行 `git merge-file -p` 复算，全部与自动合并树一致。涵盖角色编辑视图、飞行道具定义、数据 DTO、加载器、战斗模拟、状态、测试项目和 O2 v29 投影。本轮未再改动 BattleCore 或 O2，不引入联网分支。

[游戏](../scripts/BattleScene.LocalMatch.cs)和[工具](../tools/AiPolicies/Recordings/RecordingProfile.cs)调用同一份 NKMR 配置摘要函数，解码时绑定同一次读取的整文件散列。工具直接链接游戏的文件编解码器和时间线。保留 NKMR v1、AiExchange v1、账本 v1 的既有格式。账本与信用审计新增开场预置，真实帧号不重排。按键消费证据可以用于核对反射归属，不能替代玩家意图。NKMR 没有动作标签、操作者身份或网络确认收据，接口相应返回 null、unknown 或 unavailable。记录一致性不能证明来源授权。

## 实跑结果

云端 Linux x64，.NET SDK 8.0.428、Godot 4.7.2 Mono 无头模式、Python 3.12.14。下表均为脚本按键操作临时公开示例名单生成的完整比赛。每局另有 11 个开场输入，计入首步见证，排除在战斗样本和奖励之外。

| 来源 | 战斗帧 | 终局 | P1 / P2 实扣对手 HP | 默认分数 | 指定旧实验参数后的分数 |
| --- | ---: | --- | --- | --- | --- |
| SegmentedStrike 对 ContactGroupExample | 1,322 | 两局 KO，2∶0 | 2,000 / 0 | 0 / 0 | 2,400 / −2,400 |
| 换席 | 1,322 | 两局 KO，0∶2 | 0 / 2,000 | 0 / 0 | −2,400 / 2,400 |
| SegmentedStrike 镜像 | 1,322 | 两局 KO，2∶0 | 2,000 / 58 | 0 / 0 | 2,342 / −2,342 |
| 旧版 b988f8d 的 ContactGroupExample 对 R17EditorExample | 120 | 两局超时，2∶0 | 116 / 0 | 0 / 0 | 未加权复测 |

- 4 份文件合计 4,086 个战斗提交，可分解为 8,172 个席位步，另有 88 个开场输入。前三场每场败方 8 次防御，含先防再中的分段接触。两次读取的默认汇总字节相同。显式切换[旧实验配置](../tools/AiPolicies/Rewards/legacy-example.json)只改变权重与评价，事实摘要保持不变。旧版 120 帧另由原版进程独立回放，再由新 CLI 校验。四份原始文件、逐帧状态和模型均未提交。
- 原始自动合并树和提取公共配置函数后的 Godot 构建各跑正席、换席、镜像。三对 NKMR 逐字节相同，3,966 组输入、事件、摘要和独立检查点相同。每版观察器首播加重播 7,932 帧，普通版另复播正席 2,644 帧。覆盖检查点格式 60001、60021、60041、60061。关闭录制、开启但不保存均零文件。修改同名角色数据、分段编号或不兼容版本时拒绝。
- [真实 CLI 检查](../tools/AiPolicies/Recordings/check_recording.py)对镜像档做 17 次破坏，包括改版本、规则、种子、开场、提交、非法位、重复帧号、末帧、缺局、追加、截断和坏校验尾。前 15 个重算文件尾。另 5 个错误请求均被拒绝，未修改文件或输出部分结果。
- [新增 9 项测试](../tests/AiPolicies.Tests/RecordingEvaluationTests.cs)直接走真实 MatchSession、InputBuffer、LocalMatchTimeline 和写盘重读。两组换席均在第 4 帧迟到反波，受控模拟各重演 8 帧，丢弃 8 次重复确认。用修正后确认序列重新录制，整文件与评价证据一致。每场仅反射方计 1 次改主与 60 点返伤，发射方实扣 60 点，普通伤害不再加分。另以 11 帧开场验证反射命令边沿。两组各三局采用 0、2、11 开场数，逐席对照 720 个提交的步前步后状态、段历史、计分及换局边界。两席各一次 KO 演出核对提交键与生效键分离。补测和局、拒绝过早结束、额外帧、改摘要和非法路径。
- 迟到和重复确认由[离线受控模拟](../tools/AiPolicies/Rewards/LateInputs.cs)单独制造，只有确认后的序列写进新文件。NKMR 本身没有网络预测标志。重复读取同一场得到同一组键，跨文件集合的去重由调用方按键执行。

## 回归和边界

- AiPolicies.Tests 105 / 105。AiExchange.Tests 5 / 5，旧交换 CLI 78 次调用。四份冻结公开合成交换文件 7,490 帧、17 组账本场景 924 帧及 5 组迟到对照的输出逐字节匹配[原摘要](ai-reward-ledger/summary.json)。旧信用审计四份报告、四个固定对照相同。另跑四场 2,700 帧、8 次审计、7 次拒绝。既有 v2 / v3 合成策略表仅在四场开发用例复演，匹配旧交换结果，7 个异常请求均拒绝。
- MechanicsRollback 16 / 16，768 个确认帧、232 个重演帧。反射、助手及本地录制联合专项 313 / 313，第二父的比赛、训练、接触组等筛选 562 / 562。两组有重叠。导入器接触组合约 7 / 7。
- 自动合并树的 Godot 原有菜单测试还覆盖 4 个脚本档共 3,700 个战斗提交、5,020 帧复播、14 种异常和取消预检。原版与合并版用临时 v2 名单和测试场地双向互播 480 帧一致。它们只验证游戏录制器，未放宽离线工具的角色和场地限制。
- 自动合并树的 O2 v29 共 324,755 帧。N 1,466、N2 7,202、K 316,087。七件输出与 eefc11b4、2899adfc、64892707、dafb3bf7 四组 Linux 参考逐字节一致，共 28 项。历史 CRLF 清单的 N2 检查点另差 7,202 个换行字节，其余六件与历史清单原始字节相同。

### 完整 Core

完整 Core 在自动合并树上跑完 7,314 项，7,188 通过、100 失败、26 跳过。第一父保留的完整 TRX 为 7,100 项，6,974 通过、100 失败、26 跳过。本轮比较两份 TRX 的用例名、结果、出现次数和去除检出根目录后的完整错误消息，第一父条目全部保留，新增 214 项全部通过。126 条未通过记录按名称、结果和消息排序后序列化成紧凑 UTF-8 JSON 数组，两边 SHA-256 均为 `51ae77bb80dbfa4c08a402d138b9fd0d06fa0ac63cb8d2044f0ee7a36b5363ab`。没有再次跑第一父全量。适配后的录制代码另跑上述专项、独立 CLI 和游戏对照，未将旧 TRX 当作本轮执行。

100 项失败对应既有的 8 个数据缺口。特瑞默认和模式 2 各缺 21 项图集清单，Stage32 缺 8、21、2 项，Stage33 缺 1、11 项，投技生成数据缺 15 项。缺少原始编译输入的 26 个跳过分布为 R19RealThrowTests 11、R19NormalPursuitTests 7、R19DashThrowTests 4、R19CommandBranchTests 2、R19RootBindScheduleTests 1、QCheckpointTests 1。没有放宽测试要求。

### 复跑

在独立工作目录运行 .NET 8 测试。完整 Core 需要仓库历史测试对象和两张已公开的 Q 测试图，准备步骤见[原说明](training-record-library/README.md#linux-云端复测)。开启 WithCreditAudit 时测试项目使用 AiPolicies 引用的同一份文件和时间线代码，避免重复编译类型。标准构建不引用 AiPolicies。

```bash
set -eu
dotnet test tests/AiPolicies.Tests -c Release -p:NuGetAudit=false
dotnet test tests/AiExchange.Tests -c Release -p:NuGetAudit=false
dotnet test tests/BattleCore.Tests -c Release -p:NuGetAudit=false
dotnet test tests/BattleCore.Tests -c Release -p:WithCreditAudit=true -p:NuGetAudit=false \
  --filter 'FullyQualifiedName~ProjectileReflectClashTests|FullyQualifiedName~ProjectileMatchReplayTests|FullyQualifiedName~R17ProjectileInteractionTests|FullyQualifiedName~FighterBalanceEntityTests|FullyQualifiedName~ReflectionHelperTests|FullyQualifiedName~LocalMatch|FullyQualifiedName~ContactGroup|FullyQualifiedName~MatchTests|FullyQualifiedName~MatchDeterminism|FullyQualifiedName~BattleSession|FullyQualifiedName~Q2Replay'
PYTHONPATH=tools/MugenImporter python3 -B -m unittest discover -s tools/MugenImporter/tests -p test_contact_group_contract.py
dotnet run -c Release --project tests/MechanicsRollback -p:NuGetAudit=false
```

先按[双人比赛联合复测](local-match-replay/contact-groups.md#合并与复测)准备旧项目和全新的临时合成目录，生成三份比赛。将 `GD` 指向 Linux Godot 4.7.2 Mono，将 `old` 指向已构建的 `b988f8d606ec9f049c5f0d5e04c85890f148fbd0` 临时项目。分别用 `first`、`swapped`、`mirror` 指定本次合成的三个文件。检查脚本只接受已固定的三份合成文件摘要，普通的 `read-recording` 验证文件本身、白名单和逐帧复算结果。旧版本脚本单独创建临时用户目录，结束时删除。

```bash
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
python3 -B tools/AiPolicies/Recordings/check_legacy.py "$GD" "$old" "$p" | diff -u docs/ai-recording-evaluation/legacy.json -
python3 -B tools/AiPolicies/Recordings/check_recording.py "$p" "$first" "$swapped" "$mirror" | diff -u docs/ai-recording-evaluation/contact.json -
```

旧交换及 O2 重建按[账本复验](../tools/AiPolicies/Rewards/README.md)和[历史回归](AI_REWARD_LEDGER.md)进行。复验旧策略只需本地冻结的公开合成模型表，不调用训练命令。

### 未测与限制

原始合并树和适配后游戏相关源文件共 48 份无头运行日志，无运行期 ERROR、Exception 或帧积压。三个工程首次导入各记录一次既有的 `file_access_memory.cpp:101` 定位越界，退出码均为 0。保留 Core 的 CS8602、测试代码 CS8600 和 xUnit 分析器警告。

本次只验证指明的公开合成数据及历史基准。正式角色或任意角色扩展、私有包、个人录制、真实设备、Windows 实屏、打包、跨机对战和网络确认来源均未验证。录制只包含映射后的世界方向和按键位，无法还原键盘扫描码、手柄轨迹或玩家行为标签。未做新模型训练、策略优劣评价或平衡决策。
