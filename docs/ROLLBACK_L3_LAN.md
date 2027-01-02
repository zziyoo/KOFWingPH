# L3 双机 LAN、实体手柄与音频验收

**状态为未实测。** 以下步骤供两台已获授权的 Windows 实体机执行。两进程回环、自动按键、静音录像、软件绘制信号和确认事件记录都无法替代这三项实测。如缺设备、缺授权或被现有网络策略阻断，单列缺项与原因。

## 准备两台机器

1. A、B 在各自的 `D:\KOF-L3\src` 使用同一候选提交、相同正式特瑞数据和 Windows x64 Release 导出流程。只用 `D:\KOF-L3\out\candidate` 内的本地测试副本，保留导出时配套的 PCK 和 .NET 数据目录。不要替换正式包或上传程序、录音录像、角色数据。下面均在 **PowerShell 7** 操作。
2. 在已有许可的可信局域网内检查两台机器自己的网卡配置，选择同一 IPv4 子网的私有地址和已经允许的 UDP 端口。例子中 A 为 `192.168.1.24/24`，B 为 `192.168.1.31/24`。房主绑定自己的具体网卡地址，来宾也填**房主地址**，本地端口自动分配。允许的网段为 `10.0.0.0/8`、`172.16.0.0/12`、`192.168.0.0/16`，本机接口前缀长度支持 8–30。避免 VPN 和多网卡重叠的网段。遇到防火墙提示、客户端隔离或端口不可用时停止并记录。不要更改防火墙、路由或端口映射，不使用公网地址、通配监听、外部转发或回环转发器。
3. 两端分别记录系统和显卡驱动、显示器刷新率、窗口、帧率上限、垂直同步、网卡类型、有线或无线、供电、后台负载、音频输出和输入设备。空闲对照前停止本次测试自己的构建、录制与其他性能测试。记录闲置时 CPU 负载，不关闭他人进程。每次新开进程并生成新目录，失败后也保留原目录。

```powershell
Set-Location D:\KOF-L3\src
. .\tools\rollback_l3_env.ps1
$exe = 'D:\KOF-L3\out\candidate\NewKOF.exe'
$exeDir = Split-Path -Parent $exe
git rev-parse HEAD
Get-FileHash -Algorithm SHA256 -LiteralPath $exe, "$exeDir\NewKOF.pck"
Get-NetIPConfiguration | Select-Object InterfaceAlias, IPv4Address
Get-CimInstance Win32_Processor | Select-Object Name, LoadPercentage
```

### 人工测试先配置实体输入与音频

两端用同一环境启动普通入口，进入“游戏设置”。本机输入只取**本机 P1**，包括加入方。把“P1 设备”切至实际手柄，记录手柄型号、固件、有线或蓝牙、摇杆死区与“手柄键位”。进入“输入测试”，核对设备名、GUID、按键与左摇杆，然后返回并退出。再次启动检查绑定已保存。默认十字键或左摇杆移动，Godot 按钮 A/B 分别为轻拳/重拳，X/Y 分别为轻脚/重脚。若另测键盘，在设置里把 P1 切回键盘，默认 WASD、J/K、U/I。不要使用模拟手柄。

```powershell
Start-Process -FilePath $exe -WorkingDirectory $exeDir -Wait
```

检查既有输出设备能否正常播放菜单音效，记录游戏主音量和音效音量、输出设备、后端及已知缓冲参数。保持系统音量和静音状态。如果音频不可用或退回 Dummy，记录为未测。双机用不同的耳机或隔离声道，避免两台设备同时播放被误记为单台重复。游戏设置只用于准备本机设备和音量，保持好友房默认对战规则。

## 启动一组测试

各自在上面的环境中运行下列代码。将两端的 `$roomIp` 改为**实际房主**私有地址，`$role` 各填一项。房主先启动，等待创建成功后，来宾尽快启动。自动房主的等待上限为 60 秒。两端统一调整实验参数。计时组禁用游戏内截图以免读回干扰。需要截图时另开一组，去掉 `--net-no-shots`。

```powershell
$role = 'host'                  # 来宾填 'join'
$roomIp = '192.168.1.24'       # 修改为本次房主真实地址
$port = 27863
$delay = 2                     # 分别测 0、2、4
$mode = 'manual'               # manual / auto / witness
$matchCount = 3                # 仅自动模式生效
$proof = "D:\KOF-L3\proof\lan-$role-$mode-d$delay-$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
New-Item -ItemType Directory -Path $proof -ErrorAction Stop | Out-Null
. .\tools\rollback_l3_load.ps1
Start-RollbackSampling $proof   # 只记录启动前 8 秒
$engine = @('--log-file', "$proof\peer.log", '--resolution', '1280x720',
            '--rendering-method', 'gl_compatibility', '--max-fps', '60', '--disable-vsync')
$game = @('--', '--netplay', '--net-trace', '--net-no-shots', "--net-proof=$proof", "--net-role=$role",
          "--net-ip=$roomIp", "--net-port=$port", '--net-transport=redundant',
          "--net-delay=$delay", '--net-window=8', '--net-form=0', '--net-arena=0')
if ($mode -in 'auto','witness') { $game += @('--net-auto', "--net-matches=$matchCount") }
if ($mode -eq 'witness') { $game += '--net-witness' }
$engine + $game | Set-Content "$proof\args.txt"
git rev-parse HEAD | Set-Content "$proof\commit.txt"
$proc = Start-Process -FilePath $exe -WorkingDirectory $exeDir -ArgumentList ($engine + $game) -PassThru -Wait
$proc.ExitCode | Set-Content "$proof\exit.txt"
Write-Host $proof
```

- **auto** 用两端各自的自动输入验证连接、回合切换和长局。D=0、2、4 分别新开会话，窗口保持 8。再用选定 D 连打至少 10 场，记录真实用时。互换房主和来宾后复测，单独核对两个方向，区分角色脚本不对称与主机差异。两端端口须均已有许可。可在已有授权的有线和无线链路分别复测，注明实际条件。
- **witness** 在两端各额外执行无预测复算，逐帧检查状态与完整事件。先跑 1 场核对，再测异常条件。复算成本独立报告。
- **manual** 等待版本、数据和双方形态核对成功，两端按主键盘 Enter 或单击准备。保持游戏窗口前台，开局横幅消失后再按键。各完成整场并等到“全帧校验通过”再按 Esc 退出。不要用 R 原地重开覆盖证据。人工模式一场一目录。自动模式不读取玩家的实际对战按键。

## 分开测软件、显示与发声

| 观测项 | 可复跑步骤 | 记录与判定 |
| --- | --- | --- |
| 本机响应 | 各 D、每席各做至少 30 次静止轻拳、起跳、单向走、蹲下。两人轮流出手，等待动作结束和摇杆回中再做下一次。另测连续技。 | 按输入设备、D、席位和动作分组，单列失败、空值、被更正和停等样本。区分起跳预备动作与脚离地。 |
| 近身与预测 | 一方出拳，另一方交替站立受击、后防、迟防，再测换边、前轻拳取消接下、斜下前、前轻拳（6A → 236A）、投技、飞行道具、HitPause、SuperPause、低血量防住最后一击和换局。 | 同一动作检查位置、朝向、姿态与纠正。预测落空后不得遗留 KO 提示、音效或比分。未实际出现预测 KO 撤销要标记未覆盖，禁止改血量或战斗规则来补样本。 |
| 设备与焦点 | 另开人工局，按住方向后切走焦点、松开并返回。再单独拔掉本机手柄，接回同一设备，重新点按。 | 检查无永久粘键、无其他设备抢占。按局号、帧号记录输入回零与恢复。房间按每 30 个逻辑帧刷新设备，停等可能延长间隔。 |
| 声音与不可撤销反馈 | 分开听每台的单段命中、格挡、投技伤害及 KO。再用多段击打和迟防复查。 | 以 `frames.csv` 的回合号和事件 ID 对照，Hit、ProjectileHit、ThrowDamage 触发命中音，Blocked、ProjectileBlocked 触发格挡音，Knockout、DoubleKnockout 触发 KO 音。区分角色语音、招式音、多段合法命中和同一事件重播。记录漏播、重播、提前发声。 |

**软件计时。** 在 `p1` 或 `p2` 下查看 `feedback.csv`。用 `round` 和 `target` 对应 `frames.csv` 的 `round` 和 `frame`，`sample` 表示采样帧，逻辑帧从 0 起，D 为采样到目标帧的间隔。`eventToSampleMs` 从本地映射输入事件至采样，可包含停等。`eventToPostDrawMs` 到首个匹配画面的绘制完成信号，`sampleToPostDrawMs` 从采样起算。`sampleToConfirmMs` 到目标输入本地确认，对方逐帧哈希核对另看 `verified`。`corrected` 标识首次匹配帧的姿态或位置随后是否被修正。`predictedKo` 和 `revokedKo` 分别记录观测到的预测 KO 和撤销，需结合实录判断有无多余效果。自动输入没有物理按键事件。匹配窗口为目标帧起的 8 个逻辑帧，非攻击动作遇下一次输入变化会提前截止。空值不要填零或直接当成丢键。用 `frames.csv` 的 `p1`（房主）或 `p2`（来宾）[输入位](../core/BattleCore/Input/FrameInput.cs)和实录复查，区分动作受限、未采样、超出窗口与连发误配。软件信号不含手柄电气动作、显示扫描和耳机或扬声器输出。

**物理计时。** 有授权的外部测量设备时，让同一高速相机同框看到按钮接点指示灯和本机角色，最好同时拍到两块屏。用真实视频时间戳计算从接点闭合到首次响应像素的间隔。若只能看手指，注明以按键可见行程为起点，同时记录摄像机与显示器扫描方向。恒定 240 fps 下每帧约 4.17 ms，保留帧号和误差。用经校准、与画面共用时基的授权音频采集，分轨记录各台发声，标出接触画面、首个命中或格挡声及相对偏移。记录麦克风距离、采集同步误差和声道隔离情况。设备只有慢动作无同步声音时，只报告可见延迟与听感，不给发声毫秒数。全部采集产物存本机 `D:\KOF-L3\proof`，不上传。

## 核对与失败留档

```powershell
$seatDir = if ($role -eq 'host') { "$proof\p1" } else { "$proof\p2" }
Select-String -Path "$proof\peer.log" -SimpleMatch '[LAN]'
if (!(Test-Path "$seatDir\report.json")) { throw "未完整结算，保存两端日志 $proof" }
$r = Get-Content -Raw "$seatDir\report.json" | ConvertFrom-Json
$checked = ($r.rounds | Measure-Object -Property verified -Sum).Sum
$rowCount = (Import-Csv "$seatDir\frames.csv" | Measure-Object).Count
if ($r.confirmed -ne $checked -or $rowCount -ne $checked -or $r.profile.hashMs.count -ne $checked) {
    throw '确认、核对、逐帧记录或哈希次数不完整'
}
if ($mode -in 'auto','witness' -and ($r.matches -ne $matchCount -or $r.rounds.Count -ne 2 * $matchCount -or
    $checked -ne 2300 * $matchCount -or $r.events -ne 114 * $matchCount)) {
    throw '默认特瑞脚本结果与基线不一致'
}
if ($mode -eq 'witness' -and $r.profile.witnessMs.count -ne $checked) {
    throw '独立复算次数不足'
}
$r.rounds | Format-Table match, round, verified, events, hash, P1Wins, P2Wins, MaxRollbackLength
Get-FileHash -Algorithm SHA256 "$seatDir\frames.csv"
$r.profile
$r.channels
$r.channels.Delivery
$r.feedback
```

1. 两端同场 `frames.csv` 的 SHA-256、各回合核对帧数、事件、末帧哈希和比分均须相同。默认特瑞、场地 0 的自动脚本每场期望各 2 局、2,300 个核对帧、114 个确认事件。人工局按实际输入独立核对。任意哈希分歧、跳帧、重复不可撤销反馈、错误结算、异常退出或未封局均保留为异常，不能用后续成功场覆盖。
2. 分席记录 RTT、可靠补发、停等次数及最长停等、回滚批次、位置与动作更正、输入响应分布和负载。把 A 的 `RepairsSent` 对照 B 的 `RepairsReceived`，反向也检查。`profile.waitMs.count` 统计等待区间，`stalls` 按等待中的更新次数计。`profile.repairMs` 为本地纠错时间，补发另见[通道计数](ROLLBACK_L3_CHANNELS.md)。同机单调时钟只在本机相减。RTT 除二无法证明单向延迟，应用补发次数无法证明底层丢包率。仅一端通过也要检查另一端是否卡在最后核对或封局。不要把失联前已确认的前缀算成完整成功。若只在一个方向出现超长停等，用两端同局帧号、补发记录和对端主线程时序排查，不把本机卡顿直接归因为网络丢包。
3. 另开负例。仅来宾把 D 改成不同值，应拒绝开局。再同参开局，中途由一方按 Esc，另一方应明确报告退出、断连或超时。两端互换再测。双方关闭后新建会话，从零比分开始，不续用旧状态。预期中断单列，保存日志和最后一致帧，不要求成功报告。
4. 每组分开列样本数、有效数、未响应、修正、P50、P95、P99、最大值及异常帧号。分位取排序后第 `ceil(q × N)` 项，小样本同时给出原始值，禁止剔除冷启动或长停等后宣称最坏帧达标。额外比较正常显示设置下的实测手感时，去掉 `--disable-vsync` 并记录生效设置，另列结果。

| 实验编号 / 提交 | 机器 / 席位 / 设备 | 模式 / D / 网络 | 局数 / 哈希与事件 | RTT / 停等 / 补发 | 软件 / 像素 / 发声 ms | 失败帧与证据目录 |
| --- | --- | --- | --- | --- | --- | --- |
| 待测 | — | — | — | — | — | — |
