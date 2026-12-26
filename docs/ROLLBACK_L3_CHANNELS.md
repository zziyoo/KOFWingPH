# L3 输入通道观测口径

[通道协议](ROLLBACK_CHANNELS.md)沿用 v2。房间默认使用冗余输入，控制与每帧 Hash 继续走可靠有序通道。观测器只读取帧号和已有时间戳，不过滤任何输入或哈希，不参与暂停、重演、封局和战斗判定。

## 三层计数

1. 本机故障注入器的 `shaper.json` 按方向记录经过的 **UDP 数据报**，其中可能包含多个消息、确认或重传。`toHost` 对应 P1 收包方向，`toGuest` 对应 P2。注入丢包率按 `dropped / received` 计算。乱序、重复按转发器实际调度的数据报计。直连未经过注入器，不填实测丢包率。
2. `report.json` 的 `Sent` 和 `Received` 来自本端 ENet 主机字节计数。RTT 为 ENet 的估计。UDP 丢失可能触发 ENet 内部可靠重传，不能由这些字节或应用层补发数倒推出底层重传次数。
3. `channels` 记录交给 ENet 的应用消息与收到的应用消息。`RepairsSent` 是本端交给可靠通道的补发帧数，`RepairsReceived` 是本端收到的对方补发。`channels.Delivery` 是连接内所有回合的累计值，回合重开清除帧戳，保留总数和峰值。全可靠模式下正常 Input 不计补发。

## 首次到达与晚到

| `channels.Delivery` 字段 | 定义 |
| --- | --- |
| `FreshInputs` | 活跃历史内首次交给房间的远端输入帧。包括延迟队列中超出真实终局的尾帧，不能替代已核对帧数。 |
| `CopyFirst` | 首次提供输入的是新包内较老的 1～3 号槽。原包可能稍后到达。 |
| `RepairFirst` | 首次提供输入的是可靠补发。不能单凭这一项推断停等已解除。 |
| `DuplicateInputs`、`DuplicateRepairs` | 同帧再次交付的样本和其中属于可靠补发的部分。重复的样本仍交会话校验冲突。 |
| `ExpiredInputs` | 已离开帧戳历史区间的交付样本。过期回合的整个 Bundle 由原有 `StaleBundles` 单独统计。 |
| `LateInputs`、`MaxLateFrames` | 首次交付时已模拟该帧的输入数和最大晚到帧数。用本端已采样步数减目标帧号，排除主动延迟 D。相同预测值也可能晚到。 |
| `MaxHashLagFrames` | 收到远端 Hash 时，本端最近采样步的帧号领先 Hash 的最大帧数，最低为 0。包含两边推进差异和传输排队。 |
| `OutOfOrderBundles`、`MaxReorderFrames` | 当前回合活跃历史中，第一次见到的 Bundle 顶帧号低于此前峰值的包数和最大差值。按收到顺序测量，含 Open 前暂存包。 |
| `DuplicateBundles` | 活跃历史内重复顶帧号的包数。ENet 在交付前已拦下的重复 UDP 数据报不可见。 |
| `MaxPendingRepairs` | 已发送、未被远端 Hash 覆盖且尚未转可靠通道的本地样本队列峰值，包含正常在途样本和延迟 D。 |
| `MaxRepairBurst` | 单次修复检查送出的补发帧数峰值，上限 8。 |
| `RepairAgeMeanMs`、`RepairAgeMaxMs` | 本端从首次送出样本到交给可靠通道时的平均和最大年龄，毫秒。无补发时为 0。未涵盖后续 ENet 队列、在途、对端停等或渲染。 |

每次首达按拆包交付先后计，早到的包通过 Open 校验后才交付。若比较两端，把 P1 发出的补发与 P2 收到的补发对应起来，反向亦然。可靠 Hash 滞后也会触发补发，因此需同时看 `RepairFirst`、`DuplicateRepairs` 和停等区间。L2 沿用的 `profile.repairMs` 测量的是本地收到输入后纠错和确认所耗的主线程时间，与这里的补发年龄分开分析。

[单测](../tests/BattleCore.Tests/DuelChannelsTests.cs)覆盖冗余副本抢先、可靠修复抢先与重复、帧戳环绕和跨局复用、修复时间阈值、队列峰值以及全可靠模式分类。
