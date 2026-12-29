# Q6 五包统一导入复跑

**Q5 以来新增完整状态程序 0，实际链接角色 0/5。** 五份原包都在安装前被拒绝。下表按包、角色类型、状态号去重，斜线两侧分别为根状态和对象状态。对每个包，脚本核对所有适用模式的四阶段状态号、局部程序、安装结果和全局跳转位点一致后只计一次。

| 原包 | 解析 | 局部生成 | 较 Q5 新增 | 依赖闭合 | 最终链接 | 对象图数 | 缺口数 standard / ordered / neutral |
|---|---:|---:|---:|---:|---:|---:|---:|
| Terry98 | 228/30 | 0/1 | 0/0 | 0/0 | 0/0 | 23 | 1084 / 1455 / 1082 |
| CloneZero2000 | 121/7 | 0/0 | 0/0 | 0/0 | 0/0 | 7 | 451 / 671 / 451 |
| KyoOrochiType | 107/9 | 0/0 | 0/0 | 0/0 | 0/0 | 9 | 379 / 535 / 不适用 |
| Rugal2002 | 196/16 | 0/0 | 0/0 | 0/0 | 0/0 | 14 | 861 / 1238 / 861 |
| Krizalid | 142/8 | 0/0 | 0/0 | 0/0 | 0/0 | 6 | 334 / 594 / 334 |
| 合计 | 794/70 | 0/1 | 0/0 | 0/0 | 0/0 | 59 | 3109 / 4493 / 2728 |

14 行分别覆盖 5、5、4 包。Kyo 缺状态 0，无法进入要求唯一状态 0 的 neutral 模式。按行累加的 3 次生成全部来自 Terry 的同一份 187 对象程序，程序含 1 个控制器。Terry 另有 4 个未激活的胜者控制器片段，Terry、CloneZero、Rugal 各有 2 个未验证入口及运行时的范围控制器片段。片段、预置动画绑定和解析清单均不计完整状态。

脚本逐行核对生成物与报告，检查 59 个对象图的闭合和最终链接均为 0，目标状态配对链接为 0。招式、指令、已安装状态、源中立状态、对象执行计划及招式音效绑定均为空，整包链接和发布标志均为假。14 行均为 `incomplete / unverified`，没有可供整包运行验证的安装产物。

## 每包可独立阻止链接的依赖

以下取 standard 实测的直接阻塞边。行号按各自源成员计，同一包仍有其他缺口，修复一条边不足以放行整包。

* **Terry98** 的 181→185、183→186（170、443 行）都缺 `ownpal` 出生时的外部或默认调色板选择及重映射证明。185、186、187 同属一个未闭合组件，187 的局部生成没有解决两个创建入口。
* **CloneZero2000** 的 800（2728 行）动态 `ChangeState` 目标未解。两处全局 −2→190 都遇到两个有效定义。1000→1005、1006、1007（3496、3505、3515 行）三处 `TargetState` 均未配对，三个目标的继承动画时钟未证明。1000→9000（3525 行）还缺出生调色板证明，9000 组件有不完整精灵引用，9001 无字面 CMD 入口。
* **KyoOrochiType** 缺 `stcommon`，52→0（712 行）找不到目标状态。两处 −2 的目标 6010 和 190 均未闭合。
* **Rugal2002** 的 191、192→20000（1297、1347 行）创建时动态 ID 未解，组件还有不完整的 9999 精灵引用。−2→5050 的目标未闭合。
* **Krizalid** 缺 `stcommon`，40→50（917 行）找不到状态 50。−2 的四个目标 120、130、121、131 也都缺定义。

五包共 13 个 −2 字面跳转位点，其中 7 个目标有定义但未闭合，2 个存在歧义，4 个缺定义，全部拒绝分派。详见[位点表](../r19-global-literal-changestate/sites.csv)、[逐模式矩阵](../r19-batch-blocker-matrix/matrix.csv)和[本次产品与依赖收据](matrix.json)。

## E5 限定路线

CloneZero 的 `build_hidden.py --archive` 单独读取源包，结合现有隐藏角色及限定路线数据生成输入，交给 `FighterDataLoader.LoadHiddenSequence`。该链的实际加载与 `BattleSimulation` 验证见 [Q6 主报告](README.md)。其作用域限于显式启用的隐藏路线。通用导入的三个目标仍为 `unresolved`，这一路线不计入五包状态链接，也不开放正式角色。离线重打包和手工夹具不参与上表。

## 复现

在包含 Q5 和历史审计对象的仓库中使用现有 SDK 与五份本地 ZIP。命令仅向 D 盘新目录写入脱敏收据。按 SHA-256 识别 ZIP，校验 DEF，另验 Terry 全包 CRC 或其余四包的 R17 成员清单。首轮复跑历史和当前两套绑定，第二轮直接编译当前绑定，复核实际安装边界。任何异常、签入收据偏差或磁盘余量不足都会使门禁失败。

```powershell
Set-Location D:/KOF-Q/q4
. ../env.ps1
$ErrorActionPreference = 'Stop'
if ((Get-PSDrive D).Free -lt 3GB) { throw 'D reserve' }
$work = "D:/KOF-Q/q6run/matrix/$([guid]::NewGuid())"
New-Item -ItemType Directory -Path $work | Out-Null
$env:TEMP = $env:TMP = $env:TMPDIR = $work
$zips = (Get-ChildItem D:/KOF-D8/archives/*.zip).FullName
python -B tools/Q5/reserve.py python -B tools/R19E/batch_blocker_matrix.py --archives @zips --output "$work/q5.csv"
if ($LASTEXITCODE) { throw 'historical matrix failed' }
python -B tools/Q5/reserve.py python -B tools/Q6/Matrix/replay.py --archives @zips --output "$work/verified"
if ($LASTEXITCODE) { throw 'Q6 matrix failed' }
if ((Get-FileHash "$work/q5.csv").Hash -ne (Get-FileHash "$work/verified/matrix.csv").Hash) { throw 'matrix drift' }
```

脚本以 Q5 `a876eab8638d16964e4a7f890c9c767c53eb2171` 的 Git 对象核对完整 CSV，兼容工作树 CRLF。LF 输出的 SHA-256 如下。

| 文件 | SHA-256 |
|---|---|
| matrix.csv | `8da38c3128185c9f8ade281eefb70007cbb92ec4268b7f87f409a93bf33df346` |
| sites.csv | `c35402871e3a1bf6ba44659b763c015869896b01dcef2541500b5c67f05a57c4` |
| matrix.json | `d47230b5263b4c846c0e6a5ad8aa44f1ecb3105d2bad84cc4d3243c877b9fe9e` |
