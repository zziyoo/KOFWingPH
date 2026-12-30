# L3 异常与未通过项

本机附件保存在 `D:\KOF-L3`，下列路径相对该目录。记录含意外失败、性能超预算、预期拦截和证据边界。后续重跑不覆盖首次样本。

## 未通过与修正

| 目录或日志 | 实际现象 | 处理 |
| --- | --- | --- |
| `baseimport.out`、`baseimport.log` | 首次从空缓存导入非零退出，日志止于 NotoSansSC-VF.ttf。没有足够证据把故障归咎于字体。 | 把同一 L2 提交的本地已导入资源缓存复制到 D 盘指定工作树。重新导入成功，保留 `baseimport2.*` 和 `baseexport.*`。 |
| `proof/base-clean2/host.log` | 房主已经绑定回环，原配对工具等待 Release 日志落盘，来宾没有启动。60 秒后房主超时，脚本报 Host startup failed。 | 改用绑定后新建的证据文件或日志作为就绪信号，强制断线用 F65 标志。重跑 `proof/base-retry` 完成。 |
| `proof/idle-pre/load.csv` | 连续观测期间后台负载过高，未取得启动原版所需的连续低负载窗口。 | 没有中止其他项目、调整优先级、绑核或修改系统设置。两次完整原版试验均保留，均未通过空闲门槛。 |
| 控制台异常，`proof/main-Grid.log` 为空 | 首次批处理启动前，标签判断使用 PowerShell 自动变量 `$Matches`，与同名整数参数冲突。错误为 Hashtable 无法转换为 Int32，当次未启动游戏。 | 改用 `[regex]::IsMatch`。新标签 `r3-Grid` 九个独立目录均通过。 |
| `proof/gate-Baseline-clean-2-none/load.csv` | 最终另开严格空闲门槛复测，8 个预采点均值 99.52%，范围 98.60%–100%，仍有其他任务。 | `-RequireIdle` 在开游戏前以 Busy host before launch 拒收。没有把争用数据标为空闲。 |
| `proof/release.trx` | 全项目矩阵最慢批次 101.235 ms，含 101.058 ms GC 暂停增量。 | 保留所有超时批次。逻辑一致性通过，最坏耗时未达 60 Hz 预算。 |
| `proof/r3-Grid-clean-2-none/p2/ticks.csv` | 第 1 局 next=173，更新 215.285 ms，其中确认 214.239 ms、渲染另计 1.724 ms。该行没有重演，GC 增量为 0。 | 未断言为网络或纯 CPU 瓶颈。后续追踪加入 Windows 线程时间，无法追溯性区分这次调度和调用阻塞。 |
| `proof/r3-Grid-jitter-0-none/p1/batches.csv` | 第 1 局 F106 三步重演 15.506 ms，暂停增量 14.585 ms，整段纠错提交 16.147 ms。 | GC 尾部仍存在。没有降低哈希频率或删掉确认检查。 |

## 主动负例

以下记录来自第一次 Release 候选 `proof/fault-*`，每项均使用独立的新进程对。预期是停止会话且房主没有成功报告。没有把故障之前的共同前缀计作成功场。

| 名称 | 触发 | 观察 |
| --- | --- | --- |
| hash | 来宾仅将第 1 局 F48 的发送摘要翻转最低位 | 房主明确报告本地 `F25A48A23DA03703`、对端 `F25A48A23DA03702`，立即停止。额外用汇总工具检查此目录，在两席 CSV 比较时报错退出，见 `negative-proof.log`。 |
| bounds | F35 发送帧号 999999 | 收到越界错误，未接受远端状态。 |
| version | Hello 构建不符 | 握手拒绝。 |
| manifest | 房间摘要置零 | 准备前拒绝。 |
| leave | 来宾到 F65 主动退出 | 房主收到离开或断线，不续用旧会话。 |
| kill | 来宾实际到达 F65 才终止该测试进程 | 首次房主报告 Peer timeout，未跳过输入或猜测后续结果。 |

最终候选 `proof/final-Audit-clean-2-*` 又复跑以上六项，全部按预期拒绝或停止。哈希分歧位置和两端值相同，越界在本地已采 36 步时收到 999999。终止测试的来宾 `kill-ready` 记录为 65，房主报告 Peer disconnected。主动退出的来宾有 local leave，房主同样明确断线。完整场的 `final-Audit-jitter-2-none` 另行核对，不用负例取代完整局。

实体双机 LAN、物理手柄、真实音频、跨平台、公网没有实测。硬件操作与证据要求见[双机指南](ROLLBACK_L3_LAN.md)。
