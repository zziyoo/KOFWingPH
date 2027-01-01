# WingPH 联机诊断

主菜单选择「联机诊断」。这个版本能读取本地好友房报告、按回合对照两端结果，并生成独立联机版的启动参数。当前集成分支没有房间运行时，不能在此创建房间、加入对局、匹配或观战。此页不会启动外部程序、开端口或上传报告。

## 操作

1. 选择「选择报告目录」，打开好友房 `--net-proof` 输出的上层文件夹。程序只读取其中的 `p1/report.json` 和 `p2/report.json`。仅有一侧也可查看，另一侧显示横线。
2. 在「查看回合」上按左右切换，也可点击行内的左右箭头。回合号采用联机版跨再战连续递增的编号。只有一回合时自动跳过该项。
3. 在左下单独调整输入延迟、回滚上限和传输方式。这里是下一次启动外部 L8 好友房的参数，右侧历史报告不受调整影响。双方参数需要一致。
4. 选择「复制启动参数」将参数写入剪贴板。在独立 L8 版本中作为 Godot 的用户参数使用，放在 `--` 分隔符后。默认值对应 `--netplay --net-delay=2 --net-window=8 --net-transport=redundant`。地址、角色及房主身份仍在独立版选择。当前游戏保持离线。
5. 返回键离开诊断页。报告不写入存档。自动验收也可传入用户参数 `--ui-net-report=<绝对目录>`，打开本页时才读取。

## 数据口径与边界

| 显示项 | 来源和解释 |
| --- | --- |
| 协议、快照、传输方式 | `wireVersion`、`snapshotProtocol`、`transport`。旧报告缺少的版本显示横线，不推断客户端版本。 |
| 延迟、窗口 | 报告中的 `Delay` 和 `Window`。前者 0–8 帧，后者 1–24 帧。 |
| RTT | 整场 `rttMeanMs` 与 `rttP95Ms`，使用 `samples` 判断是否有采样。没有采样时留空。 |
| 确认与核对 | `confirmed` 是整场累计确认次数，`rounds[].verified` 是所选回合核对次数。协议 3 还检查 `reliable` 与 `verified` 相同。 |
| 回滚与重演 | 所选回合的 `RollbackCount`、`MaxRollbackLength`、`ReplayedFrames`。报告仅提供统计量，不能从最长值推断最近一次回滚。 |
| 回合终值 | 所选回合 `hash`。两端对照检查协议、快照、传输、延迟、窗口，以及每回合场次、核对数、事件数与终值。允许双方回滚和 RTT 不同。 |

读取时校验席位、参数范围、连续回合号、统计合计以及每回合终值格式。单文件上限 256 KiB，最多 250 回合。缺失、格式异常、单边、双边一致及双边不符分别提示。出现无效报告时清空旧读数。摘要一致只能说明对照字段相同，无法证明报告来源、每一帧输入、协议互通或当前网络质量。读取时没有重演或运行任何报告内容。

## 现有分支与后续接口

- 集成基线 `5750afef` 无 `scenes/FriendRoom.tscn`、`RollbackSession` 及启动分流。未将独立网络核心移植到这里，也未改变模拟和输入。
- `origin/codex/rollback-l8-verification-tail` 的 `a087f282` 与 `origin/codex/external-render-replay-rollback` 的 `9ae83f94` 有相同的好友房报告及参数接口。可用 `git show <提交>:scripts/Netplay/FriendRoom.Proof.cs` 检查 `BeginReport`、`RecordRound`、`FinishReport`。参数见 `FriendRoom.View.cs` 的 `LoadSettings`，协议与范围见 `DuelPacket.cs` 和 `RollbackSession.cs`。
- 如需在集成版内建房，联机分支需提供与当前核心匹配的快照及握手、接收房间参数的入口、释放连接后返回菜单的生命周期，以及只读状态。即时 HUD 需要会话阶段、席位、带有效标记的 RTT、输入延迟、最近回滚长度及发生时刻、确认帧与核对帧。握手和对战期间应由联机入口接管输入，停用本地训练暂停、逐帧和改写输入。当前工作未修改这些接口。

## 验证

- `NetworkProofTests` 共 15 项，覆盖双端摘要、参数与终值不符、无采样、错误席位、失序回合、协议 3 缺可靠核对数、目录和文件边界等。可用 `dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --filter FullyQualifiedName~NetworkProofTests` 重跑。
- 在本机只读遍历 L3 的 31 对历史报告（98 回合）和 L4 目录的 143 对历史报告（412 回合）。174 对均通过读取，摘要一致。没有把原始报告打包，没有启动联机进程或验证局域网互通。未找到带协议 3 字段的完整原始报告，L8 的对应字段按源码核对。
- 测试夹具仅保留好友房 `before-gap` 两份报告的必要字段。原始文件 SHA-256 分别为 `8DB9BE452959B4FA311C93C32A7B9F98FB54CA6D4A62F838CDD5D4B064417ACD`（P1）与 `4B595B5D4D4BE208C3E85BE26AD2F5974458F3808B51E668ED9E5749B164BE2B`（P2）。双方各确认 2300 帧，第一回合最长回滚各为 2 和 8 帧，可用于检查界面是否误把双方统计同步显示。
