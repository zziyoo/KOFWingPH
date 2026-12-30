# 本地 NKMR 数据集索引 v1

[合成清单示例](example-dataset.json) · [四场实测](../../../docs/AI_DATASET_INDEX.md) · [单场读取限制](README.md)

**先把要比较的全部比赛列进同一份清单。** 工具只检查这份清单内部的重复和跨分区重合。请使用自己生成的公开合成录像或明确授权的文件，保护好清单和索引。内容摘要可以识别同一录制，不能证明作者身份或训练授权。

## 使用

在 .NET 8 下构建。将需要的合规样例放入独立工作目录，每个文件都由调用者点名。用单场命令得到 `rewards.source.sha256` 和 `rewards.source.setupSha256`，再按下例编写同目录的 `manifest.json`。工具不会列出目录、找同名替代文件或修改原件。

```bash
dotnet build tools/AiPolicies -c Release -p:NuGetAudit=false
p=tools/AiPolicies/bin/Release/net8.0/AiPolicies.dll
dotnet "$p" read-recording "$work/legacy.nkmr"
dotnet "$p" dataset-index "$work/manifest.json"
```

此例只选择一场已知的合成旧档。四场示例使用相同字段。

```json
{
  "version": 1,
  "files": [
    {
      "file": "legacy.nkmr",
      "sha256": "FC8A0BE9620F5A9DE997203361BB1E4E259C98A2C0F23090AA9F758C9E3123F2",
      "setupSha256": "427D35EA33D16CE40B4316E47AE23EB17CE733B96C647D7DF599460002FFD2D8",
      "split": "test"
    }
  ]
}
```

- 手动分配时，每项必填 `split`，取值为 `train`、`validation` 或 `test`。自动分配只在顶层提供无符号 32 位整数 `seed` 时启用，此时所有项都必须省略 `split`。分区种子不参与战斗，原伤害种子仍由录制提供。
- 可选的 `groupWith` 填写清单中另一场的文件 SHA-256，用于声明已知同源的其他变体。它只能合组。关联可传递，找不到关联对象、同名声明冲突、同一文件内容有不同声明，或相关场次跨分区均拒绝。不会自行改动显式分配。
- 仅接受 UTF-8 JSON、版本 1，字段和分区名区分大小写。拒绝重复键、未知字段和未配对的 Unicode 转义。摘要限 64 个大写十六进制字符。文件名限同目录内 1–80 个 ASCII 字母、数字、短横线或下划线加 `.nkmr`，沿用原文件的保留名检查。拒绝子目录、通配符、越界路径和符号链接。清单上限 64 KiB，1–64 项。按不同文件名累计最多 32 MiB，按不同内容累计最多 65,536 个战斗帧。限制用于控制本地复演和内存开销。
- 验证成功只向标准输出写入一个不含文件名、原始按键或逐帧记录的 JSON 索引。可在命令末尾加上一次运行的 `indexSha256`，整份索引必须相同。文件不可用退出 3，格式、版本、配置、分组或摘要不符退出 2，失败不返回部分结果。索引使用零权重，不接受模型、外部动作标签或权重覆盖。

## 从整场到分区

1. 对每个不同文件名执行同一次读取下的 NKMR 解码、校验尾及整文件和配置摘要核对。改名副本也必须读到预期内容。字节相同的档只复演一次。每个不同内容的档都走原有的配置白名单、开场、比赛计分、逐帧状态见证、独立模拟、终局及奖励审计。
2. 每份完整文件是不可分割的一个节点。分组时逐局、逐席分别取战斗步的提交位和生效位，各自按时间顺序写成小端 uint16。与整条序列左右同时翻转后的字节按字典序取小，再做 SHA-256。翻转只交换单独按下的左右位，左右同时按下及其他键保持原值。不会逐帧选择朝向。
3. 任一非全中立的完整单席序列相同，或整局两席序列相同，就合并所属比赛。比较不限于同侧、同一局号或同一种输入通道。独立保留每局边界，开场输入仅参与原始验证。两席全中立且等长的整局也会关联，单独一方全程中立不会因此关联所有对局。角色、配置、种子、开场长度和文件名都无法切断这种精确关联。
4. 对显式关联和上述重合求传递闭包。每组以 ASCII 前缀 `NKMR/group/v1` 加 LF，再加用 LF 连接的升序整文件 SHA-256 计算组 SHA-256，末尾无额外 LF。相似但字节不同的比赛仍各留一份。顺序、路径和重复副本不改变结果。
5. 自动模式把四字节大端种子与 32 字节组摘要拼接，取 SHA-256 的前四字节，按大端无符号数对 10 取余。0–7 为训练、8 为验证、9 为测试。比例只描述桶分配，允许空分区。新增关联场次可能改变组摘要，跨版本复验请固定全清单和旧索引摘要。

分组有意偏保守。独立对局也可能碰巧拥有相同的完整局或单席操作，导致同组。局部相似、时间拉伸、剪辑或重新输入未必能被精确识别。请用 `groupWith` 补充已知关联。算法无法从录像判定同一操作者。

## 只读样本接口

```csharp
using NewKOF.AiPolicies;

var snapshot = RecordingDataset.Open(manifestPath, expectedIndexSha256);
var index = snapshot.Index;
var rows = snapshot.Samples(DatasetSplit.Validation);
foreach (var row in rows)
{
    var key = (row.FileSha256, row.Before.Round, row.Before.Frame, row.Seat);
    var observation = row.Before;
    var submitted = row.Submitted;
    var effective = row.Effective;
    var next = row.After;
    var terms = row.Facts;
    var priority = row.Priority;
}
```

引用 `tools/AiPolicies`。首次读取可省略第二个参数。索引按训练、验证、测试固定顺序输出，每个分区按文件 SHA-256 升序。每个战斗提交连续放入 0 席和 1 席。分区内某席的样本下标为 `firstSample + 2 × (前面各局 frames 之和 + 当前帧号 − firstFrame) + seat`。局号从 1 开始，`firstFrame` 保留本局开场偏移。每局结束后截断时序，不把下一局首帧当作当前局最后一步的后继。KO 演出时提交位和生效位可能不同。返回对象只保留已验证的只读内存快照，不会在遍历时重新打开文件。

`indexSha256` 是将同名字段置空后，按原字段顺序、无多余空白序列化的 UTF-8 索引 SHA-256。包含版本、种子、分区、分组、内容与配置、奖励证据和零权重评价摘要。操作者未知，动作标签为 null，网络确认历史不可用。该入口不调用训练器，也不把物理按键或招式转换为意图标签。


[优先点联合样例](../../../docs/AI_L8_PRIORITY.md)复用相同清单和分区规则。只对 `public-priority/v1` 增加每场的 `prioritySha256`，与单场 `priority.sha256` 相同，也参与整份索引摘要。该值校验版本、账本来源以及按提交顺序排列的局号和优先点事实，旧档的摘要不变。样例中两份换席镜像会自动合组。已知同源但改了几帧输入的等点对照要用 `groupWith` 显式关联，不应拿来充当独立留出组。
