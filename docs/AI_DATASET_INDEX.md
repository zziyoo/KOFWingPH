# 完整录制数据集索引与分组验证

[使用说明与算法](../tools/AiPolicies/Recordings/DATASET.md) · [显式清单](../tools/AiPolicies/Recordings/example-dataset.json) · [合成实测摘要](ai-dataset-index/summary.json) · [单场校验](AI_RECORDING_EVALUATION.md)

唯一父提交为 `13c6f73a86986bef604af9e856fd7925cb708c2a`。本轮只在 AiPolicies 离线工具、对应测试和文档增加多场入口。原来单场读取已能核对 NKMR、复算状态和分项，却无法判断另一文件是否重复、换席或出现在其他分区。本次复用同一解码和终局验证，只新增显式清单、分组及只读样本范围。未改战斗、正式 AI、角色名单、录制格式或奖励公式。

## 结果

本轮在云端 Linux x64、.NET SDK 8.0.428、Python 3.12 和 Godot 4.7.2 Mono 无头环境验证。仅使用自行生成的公开合成比赛。三份来自前一轮临时名单上的正席、换席和镜像录制，另有一份来自旧版 b988f8d 的两局超时录制。四个完整文件的 SHA-256、配置、证据和评价摘要均与[正席等三份](ai-recording-evaluation/contact.json)及[旧版](ai-recording-evaluation/legacy.json)的固定值匹配。

| 输入 | 战斗提交 | 双席样本 | 显式分配 | 种子 2882400018 |
| --- | ---: | ---: | --- | --- |
| 正席、换席、镜像，合成组一 | 3,966 | 7,932 | train | train，桶 5 |
| 旧版，合成组二 | 120 | 240 | test | validation，桶 8 |
| 合计 4 场 8 局 | 4,086 | 8,172 | validation 为空 | test 为空 |

88 个开场输入未计入战斗步。正席与换席在同时换席、左右翻转后逐帧相同。镜像里的第 0 席与正席的整场输入相同，第 1 席每局只差 2 帧。三份真实文件均保留，整组只能归入同一分区。旧档与该组没有完整单席或整局操作重合。示例只有两个独立分组，不能用它推断模型泛化表现。

| 索引模式 | SHA-256 |
| --- | --- |
| [显式分配](../tools/AiPolicies/Recordings/example-dataset.json) | `9C7C9B3606461E9E246B6BF354371CF7BC3DAC2053031178018749C5BF96974E` |
| 固定种子，省略全部 split | `A1F2678F85F6B141F8BB3FF08E1A413BEBF1BA9AB15FBEAD33663270AF67B1CB` |

- [CLI 验证](../tools/AiPolicies/Recordings/check_dataset.py)在临时目录读取指定副本，独立核对每场单局范围、两个分组的摘要、种子分桶、原始证据与索引摘要。重复副本、文件改名及清单逆序均不改变索引。可显式把旧档关联到组一，合组后摘要改变。每次调用前后比对临时文件的内容、修改时间、权限和 inode。
- 22 个错误请求均拒绝且标准输出为空，包含分区冲突、重复键、未知字段、版本、坏摘要、错误配置、混用种子和分区、错误链接、非法路径、截断、缺件及重新封装的末帧篡改。发现 .NET 在延迟读取损坏 JSON 字符串时可能抛出未处理异常，已改为拒绝整份清单。非法 UTF-8、未配对代理字符键和值三个独立反例均从异常退出改为退出码 2，错误信息不含路径。
- [AiPolicies.Tests](../tests/AiPolicies.Tests/RecordingDatasetTests.cs) 118 / 118，逐名比较保留父提交的 105 项，新增 13 项。包含跨局传递合组、四组方向和席位变换、改伤害种子与开场长度、两席共同修改 KO 演出按键、重复声明、改名副本内容被替换、路径和资源限额、索引固定及样本不可修改。两局 KO 用例逐席核对既有单场接口的提交位、生效位、前后观察、状态摘要和分项。未把换局当成连续训练步。
- 旧单场命令的三场复验与 17 个异常文件、5 个错误请求通过。旧工程另在全新临时目录录制和回放 120 帧。两项旧脚本的汇总分别与父提交 JSON 逐字节一致。编译 Core 时保留既有的 `BattleSimulation.SourceObjects.cs:152` CS8602 警告，VSTest 使用临时目录回退。

## 复验

在仓库根目录执行。下列测试不会训练模型。先按[录制器复验流程](local-match-replay/contact-groups.md#合并与复测)在新临时目录生成三份公开录制，设置 `first`、`swapped`、`mirror` 为各自完整的文件路径，`old` 为已构建的旧版项目，`GD` 为引擎绝对路径。核对脚本只接受已固定的四个合成文件摘要。已有上述同一份旧档时，也可用其完整路径替换 `--from-old "$GD" "$old"`。

```bash
set -eu
dotnet test tests/AiPolicies.Tests -c Release -p:NuGetAudit=false
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
python3 -B tools/AiPolicies/Recordings/check_dataset.py "$p" "$first" "$swapped" "$mirror" \
    --from-old "$GD" "$old" | diff -u docs/ai-dataset-index/summary.json -
```

## 边界

本次仅验证同一清单内的确切重合及显式关联。独立玩家可能做出相同操作而被保守合组。删帧、改键、部分重合或分散到不同清单的关联仍需人工标明。选择不同组成员会改变组摘要和自动分配，应随实验冻结整份索引。文件哈希不能证明操作者、授权或网络确认。旧动作标签继续为空，操作者未知，奖励权重固定为零。

未搜索个人目录、账号、设备或日志，未上传原始文件、逐帧数据、私人清单或模型。没有接入训练、真人采集、联网或正式游戏。未验证私人文件、任意扩展角色、Windows 实屏、跨机同步或大规模训练。此次没有重新跑未改动的完整 Core 和 O2，相关历史数字见父提交报告。
