# 好友房双机 LAN 验收步骤

**当前状态**　已验证同机两个独立 Godot 进程的 ENet 回环，未实测双机 LAN。以下是开发者复验步骤。两个方向都只使用已有的同网段私有 IPv4 连接。无需公网 IP、外部服务器、路由器映射或防火墙改动。

## 两台机器分别准备

1. 两端使用相同的 L2 分支提交。在 D 盘新工作树执行 `git rev-parse HEAD`，记录结果。确认同版 Windows、.NET 8、Godot 4.7.2 .NET 和本地授权特瑞数据。手工参数、缺失的素材及不同的角色 JSON 都可能影响核对，详见[协议](ROLLBACK_PROTOCOL.md)。
2. 两台电脑在可信的同一局域网内。用 `Get-NetIPConfiguration` 确认网卡地址和前缀。比如 A 为 192.168.1.24/24，B 为 192.168.1.31/24。使用真实地址替换示例。选用已允许的 UDP 端口，示例为 27863。若本机策略或无线隔离阻止连接，记录失败原因并停止。不要更改防火墙、端口转发或路由策略。
3. 在各自的 PowerShell 7 会话中，修改下面两条本机路径。已用双进程工具构建和导入过时，可沿用其工作树及缓存。首次还原需要现有的项目 SDK 与依赖源。

```powershell
Set-Location D:\KOF-L\src
$gd = 'D:\KOF-J\bin\Godot\Godot_v4.7.2-stable_mono_win64_console.exe'
$cache = 'D:\KOF-L\rollback-cache'
$env:TMP = $env:TEMP = $env:TMPDIR = "$cache\tmp"
$env:DOTNET_CLI_HOME = "$cache\dotnet"
$env:NUGET_PACKAGES = "$cache\packages"
$env:NUGET_HTTP_CACHE_PATH = "$cache\http"
$env:NUGET_PLUGINS_CACHE_PATH = "$cache\plugins"
$env:APPDATA = "$cache\roaming"
$env:LOCALAPPDATA = "$cache\local"
$env:XDG_CACHE_HOME = "$cache\xdg"
New-Item -Force -Type Directory -Path $env:TEMP,$env:APPDATA,$env:LOCALAPPDATA,$env:DOTNET_CLI_HOME | Out-Null
dotnet build NewKOF.csproj -p:UseSharedCompilation=false
if ($LASTEXITCODE) { throw 'Build failed' }
& $gd --headless --path . --import --log-file "$cache\import.log"
if ($LASTEXITCODE) { throw 'Import failed' }
```

## 先手动操作

两端分别执行 `& $gd --path . -- --netplay`。在 A 填 A 的网卡地址与端口，选择场地、特瑞形态、延迟 2 帧与窗口 8 帧，创建房间。B 填 **A 的地址** 和相同端口、延迟与窗口，选择自己的特瑞形态，加入。默认是冗余模式。要复验单通道，在两端命令末尾同加 `--net-transport=reliable`。

- 核对屏幕上的双方形态与场地，双方按 Enter。各自使用前台窗口和本机 P1 键位。默认 WASD、J/K、U/I。试轻拳、跳跃、受击和取消，观察动作与脚底位置是否同拍，注意命中和防御是否重复响。记录屏幕上 RTT、回滚长度、等待及异常。
- 至少完成一整场并核对两个回合的结算。另开一场请 B 按 Esc，确认 A 报对端退出或断开。双方从头重新建房，确认第一局零比分。不要恢复旧输入或远端存档。
- 再令 B 将延迟改为 1 验证拒绝开局。若出现哈希不一致，保留两端帧号与值，在同一版本、配置和数据下复查。

## 再用同一脚本验收

在两台电脑使用不同的本机证据目录，A 先启动，看到房间后 B 立即启动，自动建房超时为 60 秒。脚本只驱动自己的一席，使用实际 ENet 和两端本地无预测复算。以下命令在前面设置好的环境内运行。

```powershell
$role = 'host' # B 改为 'join'
$ip = '192.168.1.24' # 两端都改为 A 的实际本机私有地址
$proof = "D:\KOF-L\lan-$role-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item -ItemType Directory -Path $proof | Out-Null
& $gd --path . --log-file "$proof\peer.log" -- --netplay --net-auto --net-witness `
  "--net-role=$role" "--net-ip=$ip" --net-port=27863 --net-transport=redundant `
  --net-delay=2 --net-window=8 --net-matches=3 "--net-proof=$proof"
Get-FileHash "$proof\p*\frames.csv"
Get-Content "$proof\p*\report.json"
```

比较两端打印的 CSV 文件摘要。默认特瑞、星空擂台三场应各有 6 局、6,900 帧和 342 个确认事件。检查每局 verified、末帧哈希、比分、姿态时钟，以及 `profile` 下的重演整批、停等、画面修正与时间分布。全可靠模式重复一次。只需在本地对照摘要、计数和时序，不上传角色数据、图集或录像。
