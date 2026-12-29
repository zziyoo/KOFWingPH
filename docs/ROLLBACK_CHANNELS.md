# 好友对战的两种 ENet 通道方案

> L8 的当前线协议为 **v3**。两端都需要升级。冗余模式在 ch1 增加按需请求和逐帧哈希副本，封局仍要求收到全部可靠原件。详见 [L8 验证与边界](ROLLBACK_L8.md)。以下保留 v2 的历史说明和测试数据。

两种模式共用版本 2、游戏兼容号 `0xBED21022` 与同一套模拟、确认、哈希及封局流程。两端必须选同一模式。模式不同会在 Hello 阶段停止，旧版线协议也会被拒绝。手动启动参数为 `--net-transport=reliable` 或 `--net-transport=redundant`。

| 模式 | 可靠有序通道 0 | 不可靠无序通道 1 |
| --- | --- | --- |
| `reliable` | 控制、每帧 Input、每帧 Hash | 不创建 |
| `redundant` | 控制、每帧 Hash、超时补发的 Input | 每帧一个 InputBundle |

[FriendLink](../scripts/Netplay/FriendLink.cs) 使用 Godot [ENetPacketPeer 的发送标志](https://docs.godotengine.org/en/stable/classes/class_enetpacketpeer.html)，分别选择 `FlagReliable` 和 `FlagUnsequenced`。[ENetConnection.Service](https://docs.godotengine.org/en/stable/classes/class_enetconnection.html#class-enetconnection-method-service) 返回的第 4 个元素给出接收通道。通道与类型不匹配会停止房间。两种模式均复用同一个 ENet 主机与对端，同一 UDP 数据报可能装入多个消息。

## v2 编码

[DuelPacket](../core/BattleCore/Netplay/DuelPacket.cs) 继续使用 5 字节头、固定长度、小端整数、最多 37 字节。下列变化取代 v1 文档中相应字段。

- 消息头第 3 字节为 2。第 5 字节是本连接内的回合序号，每次 Open 从 1 起递增，最多 250。连打多场也不复用旧号，画面显示的场内局数可以重新从 1 开始。无回合消息仍填 0。
- Hello 共 18 字节。原有 17 字节末尾增加一个字节，0 为全可靠，1 为冗余模式。延迟 D、窗口 W 仍分别占独立字节。
- 新增 InputBundle，类型 9，共 17 字节。头后为最新输入帧 f 的 i32，之后四个 u16 依次对应 f、f−1、f−2、f−3。每个掩码仅允许低 9 位。早于首个发送帧 D 的位置必须填零，不提交给会话。传入回滚层前按从旧到新拆分。单帧 Input 仍是类型 5、11 字节。
- 每秒 60 帧，单向常态应用载荷为全可靠 1680 字节或冗余 2040 字节，按一条输入和一条 Hash 计算。每个可靠补发另加 11 字节。这些数值不含握手、确认、ENet 封装、聚合、底层重传及 IP/UDP 头。实际带宽使用双进程报告。

## 缺口与回合切换

[DuelChannels](../core/BattleCore/Netplay/DuelChannels.cs) 在接收 Open 并由房间核对摘要后才发布本回合输入。已送出本地 Open、对方 Open 尚在重传时，通道 1 可能先到。此时按最新帧号暂存至多 65 个不同的包，同帧冲突立即停止。超过允许的未来范围也会停止。已封局的包和旧回合滞留的包直接忽略。提前到达的下一回合输入若连本地 Open 都没有发送，则不符合协议。

连续丢失 1 至 3 个输入包时，下一个包能带回全部缺失值。更长的连续丢失、窗口停等以及末帧后没有新样本的情形，由以下机制处理。

1. 发送端缓存已发送的不可变样本。对方只在双方真输入连续齐全后发 Hash，因此收到对端第 f 帧的 Hash 可停止补发至 f 帧。回滚会话仍独立核对每一个哈希，哈希不一致仍须停止。
2. 每次 Flush 都检查最老未确认样本的年龄，即使预测 KO 或窗口已满。阈值为 `clamp(2 × RTT + 40, 110, 500) + D × 1000 / 60` 毫秒。最后一项计入双方主动选择的输入延迟。每次最多交给可靠通道 8 帧，每个样本至多补发一次，后续由 ENet 负责。发送缓存为 136 帧，覆盖未核对哈希上限 128 帧和最大输入延迟 8 帧。不会覆盖仍需补发的样本。
3. 如果可靠通道积压、另一端机器较慢或双方步进偏差大，补发可能与已到的输入重叠。相同副本不会二次确认，冲突副本会停止。可靠 Hash 也仍可能遇到队头等待，阻塞过久时会触发会话暂停及房间进度超时。
4. 双方逐帧核对到本局终局，才能送出 Seal。此时停止当前回合补发。下一局重新创建回滚会话、清空暂存包、从 D 帧开始采样发送。没有远端状态覆盖，也不借助新一轮输入修补旧局。

## 本机可控对照

在 D 盘源码根目录及已配置 D 盘缓存的终端复跑。

```powershell
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj --artifacts-path D:\KOF-L\l2-link --filter 'FullyQualifiedName~DuelPacketTests|FullyQualifiedName~DuelChannelsTests' --logger 'console;verbosity=detailed' -p:NuGetAudit=false -p:UseSharedCompilation=false
```

本次共 17 项通过。[通道测试](../tests/BattleCore.Tests/DuelChannelsTests.cs) 使用两份独立的默认形态特瑞会话，双方各有自己的离线对照，逐帧比对 240 帧真实输入与状态哈希，检查第 196 帧投技锁定。D 为 0、W 为 8。每个虚拟时钟节拍为 1/60 秒。消息延迟 1 至 6 个节拍，在第 3 帧、38 至 46 帧、末帧及帧号除 29 余 16 的输入注入丢失。模型中可靠传输在丢失后额外等 18 个节拍，后续可靠消息排在其后。部分 Hash 再延迟 10 个节拍。无序传输直接丢弃相应消息，并为部分消息注入迟到副本。补发算法在此测试使用固定 70 毫秒 RTT 参数。

| 应用层模型 | 两端均核对完所用节拍 | 双席等待节拍之和 | 应用层补发帧 | 逆序到达的输入包，含迟到副本 |
| --- | ---: | ---: | ---: | ---: |
| 全可靠 | 421 | 310 | 0 | 0 |
| 冗余 | 267 | 18 | 64 | 9 |

这组数值仅描述固定的应用层故障模型。等待节拍按每个尚待采样而无法推进的席位分别累计，末尾等待哈希只计入总节拍。全可靠的重传已包含在模拟延迟内。冗余模式的 64 帧补发含确认迟到导致的重复值，不能用它推断丢包率。

## Godot 双进程复跑

在已完成构建和本地导入的工作树中，设置 `$gd` 为 Godot .NET 控制台程序路径，依次运行两种模式。

```powershell
foreach ($network in 'clean','loss','jitter') {
    foreach ($transport in 'reliable','redundant') {
        .\tools\run_rollback_pair.ps1 -Godot $gd -Headless -Delay 0 -Window 8 -Transport $transport -Network $network
    }
}
```

[本机 UDP 转发器](../tools/rollback_loopback.py) 在受扰条件下只绑定 127.0.0.1。它按方向和报文序号施加干扰，数据、ACK、重传与聚合包都会经过转发器。查看 `shaper.json` 的双向计数、两端 `frames.csv` 的逐帧一致性和 `report.json` 的等待时间、RTT、带宽及通道计数。不同模式的应用包与 UDP 报文没有一一对应关系，不能把虚拟测试的等待节拍当作 ENet 实测或实体机 LAN 结果。
