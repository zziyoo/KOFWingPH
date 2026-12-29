# Q7 同机验证

使用独立工作树 `D:/KOF-Q/q4`。本机唯一完整留档在 `D:/KOF-Q/q7run/verified`。保留原包、引擎、输入、原始轨迹、存档、PNG、日志和构建物在 D 盘。仓库只保留实现、采证与验收工具，以及聚合计数、位置与摘要。没有修改正式角色，也没有发布私有输入。

## 复跑条件

1. 使用与 Q6 相同的 D 盘 SDK、PowerShell 7、Python 和 Pillow、Godot .NET 及已有导入资源。保留 `D:/KOF-Q/env.ps1` 和只读的历史证据配置 `D:/KOF-Q/q3run/inputs.ps1`，后者来自旧测试输入目录。无需进入其他工作树。Q6 依赖项见 [Q6 同机复现](../integration-q6/README.md) 和 [历史脚本](../../tools/Q6/run.ps1)。
2. `D:/KOF-D8/archives` 需恰有五份获授权 ZIP，摘要见 [matrix.json](matrix.json)。原始 Ikemen Git 目录为 `D:/KOF-D8/ikemen`，版本 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，同级需有 Go、离线模块缓存、MinGW、DLL。使用 Git 对象 `fd902324d49f0dffdced7578800fca804f4efe2c` 的审计工具和固定舞台。观察工作在新私有副本进行，不覆盖原始引擎或归档。每场核对原始成员、构建、配置、舞台、参数、席位和输入时序。
3. 保留历史 Git 写端、Q5 原始 TRX、D/F 的原生证据、`D:/KOF-O2/history`、`D:/KOF-E4/repo/build`、`D:/KOF-Q/q6run/native/state1000`、`D:/KOF-P/src` 的 Godot 缓存和 `D:/KOF-F6/private/site/input.zip`。E5 沿用 Q6 读取和核验旧原生证据的方法。Q7 的 47 场为另采的新证据。
4. 全套导入器测试需要环境脚本中 `$repo` 指向的本机授权原项目。仅从该目录读取 Terry 审计图集、24 至 30 阶段 JSON 和旧语音的真实导入文件，复制到 D 盘做校验。原始项目、当前角色和缓存都不回写。缺少输入时不跳过或替换素材。
5. 请在没有严格采样的时段单独执行。执行器检查 L6 目录近 90 秒的写入及相关进程。每批通过 `tools/Q5/reserve.py` 监控 D 盘。低于 3 GiB 停止大型产物，部分步骤有额外预留。不要中断其他人的任务。

## 命令

完整复跑需新目录。下列命令供另一次明确安排的复核使用。

```powershell
Set-Location D:/KOF-Q/q4
$work = "D:/KOF-Q/q7run/recheck-$([guid]::NewGuid())"
pwsh -NoProfile -File tools/Q7/run.ps1 -Work $work -Part all
if ($LASTEXITCODE) { throw 'Q7 gate failed' }
```

[执行入口](../../tools/Q7/run.ps1)在 D 盘设置临时目录、Go 缓存及离线环境，调用以下阶段。完整留档的最终汇总可用 `-Part verify` 检查，不重建原生轨迹和图集。输出目录内的多项产物要求全新路径，不应把第二次完整运行指向原始留档。

| 阶段 | 输出和核对事项 |
|---|---|
| `birth`、`verify-birth` | `birth-native` 保存 13 场原始对局。`proof` 保存默认 4、明确 1、2、12 的 CLI 产物、预期和计划 |
| `common`、`verify-common`、`compile-common` | `common-native` 的 16 场原始对局进入 `common-observed`，对照 `common-products` 内真实引擎生成程序 |
| `remaining`、`verify-remaining` | 读取 `remaining-native` 18 场，`remaining.json` 固定拒绝边界 |
| `focused`、`bodies` | 17 个 Python 验收和 7 个独立 Core 测试。仅通过 `Q7.targets` 显式加载，不计入原来的 7,107 项 |
| `atlas`、`screens`、`grid` | 各色真实解码、Godot 读回、恢复默认 Debug 构建。以 CLI 产物交叉核验 14 行和 13 站点 |
| `suite` | `suite/tests-0.json` 至 `tests-7.json` 逐模块划分当前用例，`tests-8.json` 单列 4 项历史资源测试。按完整测试 ID 校验并集、重数和清单摘要 |
| `native`、`controls`、`inputs` | `q6` 内的 E5 证据与真实产品、九项预期失败负对照、D13、R19E、原 ZIP 矩阵及 A2 旧快照 |
| `core`、`o2`、`history`、`render`、`godot` | 原 Q6 六批 TRX、O2 七文件、旧档与组合恢复、D13、F9、回滚、Godot 两轮和构建 |
| `verify` | [汇总校验](../../tools/Q7/accept.py)复核原 Q6 结果、DLL、输入和测试清单，检查 Q7 产品、原生启动及文件范围，写入私有工作目录的 `results.json` |

单项复核示例，需先具备上述本机留档。

```powershell
Set-Location D:/KOF-Q/q4
pwsh -NoProfile -File tools/Q7/run.ps1 -Work D:/KOF-Q/q7run/verified -Part verify
if ($LASTEXITCODE) { throw 'Q7 receipt mismatch' }
```

### 独立运行通用导入器

[选色调用](../../tools/Q7/Native/verify.py)和[公共状态调用](../../tools/Q7/common.py)从标准域与原角色策略生成输入，调用 `python -B -m mugen_importer.combat`。以下示例直接读取已有策略，输出到新建 D 盘目录。保留 `--load-resources` 用于检查拒绝发布。调用成功只表示写出了报告。

```powershell
Set-Location D:/KOF-Q/q4
. ../env.ps1
$env:PYTHONPATH = "$PWD/tools/MugenImporter"
$work = 'D:/KOF-Q/q7run/verified'
$out = "D:/KOF-Q/q7run/cli-$([guid]::NewGuid())"
$packages = (Get-Content docs/integration-q7/matrix.json -Raw | ConvertFrom-Json).packages
foreach ($id in 'Terry98','KyoOrochiType','Krizalid') {
    if ((Get-PSDrive D).Free -lt 3GB + 160MB) { throw 'D reserve' }
    $files = @(Get-ChildItem D:/KOF-D8/archives/*.zip | Where-Object {
        (Get-FileHash $_.FullName).Hash -eq $packages.$id.archiveSha256
    })
    if ($files.Count -ne 1) { throw "archive $id" }
    $dir = "$work/common-products"
    $policy = "$dir/$id.policy.json"
    $options = @('--ikemen-root','D:/KOF-D8/ikemen')
    if ($id -eq 'Terry98') {
        $dir = "$work/proof"
        $policy = "$dir/policy.json"
        $options = @('--act-selection','def-default')
    }
    $cli = @('--archive',$files[0].FullName,'--policy',$policy,'--source-domain',"$dir/domain.json",
             '--fighter-id',$id,'--visual-id',$id.ToLowerInvariant(),'--load-resources','--output',"$out/$id")
    python -B -m mugen_importer.combat @cli @options
    if ($LASTEXITCODE) { throw "import failed $id" }
}
```

## 验收边界与追溯

* 旧编译器校验先复原既有基线与 F9 改动，再允许固定生产提交内七个导入器文件的精确差异。R19E 对应的编译器摘要为 `8304c5fdb8232f6e8c8d54955e251e2de487f4bfe5593c9bc63be4ea0959b803`。Q6 同时检查旧、新矩阵脚本指纹，未删除旧断言或改写预期 CSV。负对照见 [test_pins.py](../../tools/Q7/test_pins.py)。
* 首次直接执行导入器 discover 报告运行 694 项，1 项失败、9 项错误，含类初始化失败。8 处与旧审计目录仅有 JSON、缺少图集有关。另 2 处是 R19C 资源测试的旧输入指纹与当前保留的主线配置不一致。原日志为 `D:/KOF-Q/q7run/logs/importer.log`。直接使用当前配置仍会拒绝不一致的旧输入。
* [分片执行器](../../tools/Q7/importer_suite.py)补齐真实审计输入。4 个历史资源用例使用[独立目录](../../tools/Q7/legacy_assets.py)，从 `110a0dbfcd48174235a20654c49722ee4759f45b` 读取 3 份原有适配器配置，逐项核对报告指纹和语音重映射。测试正文和导入器保持当前版本。请按输入分组解释结果。
* 原生构建、完整轨迹、调色板、像素、旧档和日志只在本机。复跑时 TRX 时间、日志摘要、二进制构建身份和当时的可用空间可能变化。已有的聚合产品、用例清单及固定输入比较仍必须匹配。
