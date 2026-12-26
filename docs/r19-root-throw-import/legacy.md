# F5 旧入口复验

基线为 `80c3fa843285ab4f9c6552115d23309b18775e8e`，被测候选核心为 `ce368ed69f7379e5be3e832eb068866e470cffcd`。两个检出均使用同一份只读输入的独立副本。F4 的 38 条对局历史、`sessions.json` 和 F3 的 14 条对局历史逐文件复制并用 SHA-256 核对。原包、运行时检查点、生成配置与控制台日志仅在本机保存。[数值收据](legacy.json)仅列集合摘要和计数。

## 对照口径

- **固定原生观测**。F4 原有 `verify_contracts.py --published` 对 38 条公开数值轨迹重算输入、事件时序和观测列检查，以及规范化存读档投影的摘要。普通流、恢复流各 24,114 拍。使用已发布的固定 Ikemen 记录，本次未重新启动 Go 引擎，未重算私有原生原始日志的哈希。
- **F4 存档**。原有 `Replay verify` 在每个检出中读取相同的保存流，逐拍比较连续运行、读档续跑与历史检查点字节、事件、输入，再按旧入口的数值口径对照原生状态。完整 38 局覆盖 24,068 拍，执行段 15,734 拍。58 次取得、58 次扣血、58 次释放。原生另有 46 拍在 KO 终局之后，保留为原生记录。逐局聚合摘要必须与原始 `sessions.json` 一致。
- **F3 保存流与旧投影**。先从 F3 的 `Replay verify` 重放 14 局共 5,584 拍，逐拍核对旧状态与事件。再将同一批按键交给 F4 的 `Replay legacy`，比较 F3 与 F4 的共享字段并逐拍恢复。两种格式的校验各自独立。F4 新增的惯性与追近字段按既有投影规则处理，此处未要求两种格式原始字节相同。

这些检查只覆盖已发布的 F3、F4 入口，不能作为 F5 新导入路径的运行覆盖率。两侧还按 F4 的本机补充流程校验了同一组 24 个已忽略的 Terry 配置，检查点程序不依赖这些配置。

## 复跑

分别从基线和候选检出根目录，在相同的 .NET Release 和 Python 环境中运行。两个检出目录名分别为 `base` 与 `live`。`$old` 为独立临时目录，包含本机保存的 `final38` 与 `final-checkpoints`。复用阶段的输入只读，输出分开写到各自的日志目录。先确认两侧 `data` 下的忽略项与 [F4 本机配置摘要](../r19-root-throw-contracts/local-profiles.json)一致。

```powershell
. D:/KOF-F5/live/tools/R19RootThrowImport/environment.ps1
$old = "$w/old"
$env:PYTHONPATH = "$pwd/tools/MugenImporter"
$gate = "$w/live/tools/R19RootThrowImport/Gates/legacy.py"
python $gate replay $old
```

两侧均成功后，在候选根目录汇总。若复用原有控制台输出，须保留每场的逐局摘要行和总结束行，并保证文件分别来自各自的检出。

```powershell
. D:/KOF-F5/live/tools/R19RootThrowImport/environment.ps1
python tools/R19RootThrowImport/Gates/legacy.py compare "$w/old" --base "$w/base"
```
