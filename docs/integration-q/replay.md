# Q 与 O2 默认回放的首个差异

同机使用 Windows x64、.NET SDK 10.0.403 和 .NET 8.0.18，构建 Release。输入、旧轨迹、检查点和二进制只留在本机。O2 的 [replay.json](../feature-o-stage-lighting/results/replay.json) 记载了历史摘要以及两份离线输入夹具的 SHA-256。本次先核对夹具及历史记录再比较新输出。

## 原始检查

从各自独立的源码根目录执行。将 `$fixtures` 指向含 `core/BattleCore/Netplay/TerryDemo.cs` 和 `core/BattleCore/State/BattleCheckpoint.cs` 的原始离线夹具根目录，`$history` 指向 O2 使用的历史记录目录。每版的 `$out` 必须是独立的新目录。各组单独运行，某一组失败仍记录其余组的结果。

~~~powershell
$src = $PWD.Path
& ./tests/BalanceO/CompareOffline.ps1 -Source $src -Fixture $fixtures -History $history -Output $out
~~~

~~~powershell
dotnet run -c Release --project tools/RosterReplay/RosterReplay.csproj -- $src "$out/roster.bin" "$history/record.bin"
dotnet run -c Release --project tests/BalanceO/BalanceO.csproj -- $src
~~~

`eefc11b` 的 N 与 N2 开关四路、N2 检查点和姿态、K 录制均逐项匹配 O2 历史 SHA-256。N 1,466 帧，N2 7,202 帧、6 次 KO，K 9 名角色、162 局、316,087 帧，共计 324,755 帧。倍率探针 14 组命中和 12 组拒载与历史结果一致。

## N2 首次失败

`254a063d` 在暗巷、双方默认特瑞、第 1 局写入初态，第一次调用 `tests/CombatReplayN2/Program.cs` 的 `BattleCheckpoint.ComputeHash(step.State)` 时中断。外置夹具与 Core 存在同名类型，编译器发出 CS0436 并选择原始离线夹具。该夹具第 75 行抛出 `NotSupportedException`，报告 `System.Func<string, bool>`。检查点为空，不能据此认定 N2 接下来的轨迹已通过。只需这一局的初态与第一步就能复现。

夹具在静态初始化时按字段类型遍历全部实例字段，包括私有字段。`BattleState.Fighters[].Recognition._stepCommandGate` 是仅用于当前步骤的委托。即便执行后清空，字段类型仍存在。静态检查另发现 `IReadOnlyDictionary<string,int>`、`UInt16` 和 `UInt64` 也超出旧写入器支持范围，例如 `SourceAction.Variables`、原生输入年龄和对象碰撞组。更改委托本身不足以恢复旧录制。初态中已有的字段仅 `StateVersion` 从 29 变为 30，另出现 14 个新字段路径。回放数据结构已发生变化。原始夹具、历史摘要及对照断言保持不变，检查点协议和字节兼容仍待解决。

## 单独复查其余通路

原始 CompareOffline 使用首错即停。其余开关仍可用同一套未修改的项目独立执行，并逐项核对历史摘要。

~~~powershell
foreach ($project in 'CombatReplay','CombatReplayN2') {
    dotnet build "tests/$project/$project.csproj" -c Release "-p:CoreRoot=$src" "-p:L2Root=$fixtures" -p:Confirmations=false "-p:ArtifactsPath=$out/build"
    if ($LASTEXITCODE) { throw "Build failed for $project" }
}
foreach ($side in 'off','on') {
    dotnet "$out/build/bin/CombatReplay/release/CombatReplay.dll" $src "$out/legacy-$side.jsonl" $side
    if ($LASTEXITCODE) { throw "Replay failed for $side" }
    if ((Get-FileHash "$out/legacy-$side.jsonl").Hash -ne (Get-FileHash "$history/base-off.jsonl").Hash) {
        Write-Error "Legacy $side mismatch"
    }
}
dotnet "$out/build/bin/CombatReplayN2/release/CombatReplayN2.dll" $src $src "$out/n2-on.jsonl" n2-on "$out/n2-off.checkpoints"
if ($LASTEXITCODE) { throw 'n2-on replay failed' }
foreach ($file in 'n2-on.jsonl','n2-on.jsonl.poses') {
    if ((Get-FileHash "$out/$file").Hash -ne (Get-FileHash "$history/$file").Hash) {
        Write-Error "$file mismatch"
    }
}
~~~

## 集成候选 dcf732b9

- 原 N2 开、关两路仍在第一次 `ComputeHash` 时中断。这一版先访问 D10 加入的 `BattleState.Fighters[].HitContext.Contacts`，类型为 `System.UInt64`，在旧写入器中早于 Q1 的委托报错。两路各仅写初态 5,535 字节，检查点 0 字节，姿态仅写 37 字节。后续 7,202 帧和六次 KO 未验证。
- 原 K 对照在 `tools/RosterReplay/Program.cs` 第 73 行报 `Step mismatch TerryStrongRisingTackle/TerryStrongRisingTackle/playerRules=False frame 0`。首帧的双方输入已通过检查。该记录器将私有字段也纳入结果摘要。
- 倍率探针 14 组命中与 12 组拒载同 O2 完全相同，包括两席的默认能量波在第 18 帧扣 92 及 1.1 × 0.9 倍率扣 91。

原 K 检查保留首错。为确定剩余差异范围，另用相同程序的录制模式生成一份独立记录，再与基线逐帧比。将每局日志所列帧数与二进制交叉核对，先读 .NET BinaryWriter 长度前缀的 UTF-8 局名，随后每帧前 4 字节是两席输入，各为小端 UInt16，接下来 32 字节是步骤 SHA-256。按局名和局内帧索引对齐，同时检查局长、结束原因、总事件分类、额外帧和文件末尾。录制模式可在第一次历史差异后继续统计全部局，但不能取代原始对照。

~~~powershell
dotnet run -c Release --project tools/RosterReplay/RosterReplay.csproj -- $src "$out/recapture.bin" > "$out/recapture.log"
if ($LASTEXITCODE) { throw 'Full capture failed' }
Get-FileHash "$history/record.bin","$out/recapture.bin"
~~~

## 全量差异

- N 两路均跑完 9 个场景、1,466 帧、40 个事件。各有 25,747,353 字节，SHA-256 均为 `6c7ba713d31c8e1f491d8c22744038b88c93b549475a814bc3dcc3257885b0ea`，与 O2 的 `90848509c9ad025e86f1398b612bf0a824d637009c6dac5239bf3ef3862625b5` 不符。逐字段对照 9 个初态和每帧记录，输入和事件均无差异。在原有字段中仅 `StateVersion` 由 29 变为 30，共 1,475 处。另外 16 个新增字段路径，包括 `RootThrow` 和 `ImportedThrow`，均为空值、零或 false。
- K 完整重录为 162 局、316,087 帧、12,138 个事件。每局长度及结束原因、每帧双方输入、各类事件总数全部相同。316,087 个步骤摘要全部不同。第 1 局第 0 帧的摘要从 `d4bee8c59ee4668437b9231f08f8c90d584e991bc6a890d8e1e10d099f1fd578` 变为 `68aafb6b14800087cfe37e439699ab3bfcf544a4771f3236760b59f1589c6ea4`。完整文件的 SHA-256 从 `982f706d9bf3b9d25af237c2d30e73ae016d6ee6b2dd1c41e4dcf0b99a6eced0` 变为 `767c3eb71b7f703fa57746cbfa22c70bbf9a8ab4c7132025efce5341d84e7770`。历史文件只存步骤摘要，无法仅凭此证明其余私有状态或每帧事件都相同。

默认回放门禁仍失败。需要为连续运行的旧录制明确版本化的字段编码，并验证新状态中全部新增字段，保留旧基准作对照。

## 旧检查点修复后的候选 25e5ec39

同一台机器为此版单独重新构建 Release。原始 CompareOffline 仍在 N2 第一帧计算检查点时遇到 `System.UInt64`，单独开启表现时结果相同。离线夹具遍历运行时类型，与 Core 恢复 C 旧检查点的代码是两条不同的路径。与 `dcf732b9` 比较，N2 两路中断前的初态、空检查点和 37 字节姿态前缀完全一致。N 的两路完整文件也与 `dcf732b9` 相同，逐字段比较 O2 的差异仍限于版本号和 16 个新增路径。倍率探针 14 组命中及 12 组拒载全部匹配 O2。K 原始对照仍在同一首局第 0 帧报步骤摘要不一致。

K 独立重录完成 162 局、316,087 帧、12,138 个事件，文件 SHA-256 为 `60ab353d0195ff76b28da5e3cf18855cbededb642bd79dfe5c9f2edb9918eca9`。对照 `eefc11b`，316,087 个步骤摘要全部不同，首差仍在第 1 局第 0 帧。另对照 `dcf732b9`，89,005 个步骤摘要不同，首差在同一局第 34 帧，从 `640043b2ccf43ec3cb5856b10725a4985398c7ae2a94ace78b7dc6465a4c329a` 变为 `396b4ea87a480730b0bf0d2e32782e562ad81b27f2968c7f2eecf5d5b10a6a31`。两组对照的逐帧输入、各局长度和结束原因、各类事件总数均一致。原始断言保留，O2 默认回放仍未通过。

另用独立探针按原 `RosterReplay` 的字段顺序与编码运行首局前 35 步，逐步核对各自录制的双席输入与摘要，并对比第 34 帧的完整序列化结果。该帧从 `dcf732b9` 到 `25e5ec39` 仅有四处不同，即双席 `Recognition.Buffer[0].Match.AirInputUnlocked` 和 `Recognition.Last.AirInputUnlocked` 都由 false 变为 null。`eefc11b` 在这一帧的这四个字段同样为 false。此定位仅限首次差异，不能推断其余 89,004 帧的差异均相同。
