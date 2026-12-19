# R19-F36：内容时钟、延期、跳过、淡出与唯一结算

旧方案仍保留 1–120 帧内容窗口和从裁决起 240 帧截止。只有显式 `[NewKOF.RoundExit.v1]` 的新源方案启用可复用阶段退出策略：nominalTicks 是最早正常淡出的内容年龄，maximumTicks 是作者声明的有限活动预算，fadeTicks 单独控制淡出，skipAfterTicks 单独控制何时允许 Taunt 新按下边沿跳过。两席有声明时必须一致；不把特定演出长度写入引擎。

内容年龄按可推进的阶段帧计算，源状态 Time 和 AIR 年龄仍各自独立。WinKO 与 WinTime 从真实胜因读取，WinTime 不是胜利计时。MatchOver 是按本回合入口的实际比分、胜场目标和最大回合数投影本次已裁决结果，计分仍只在最终 RoundEnded 由原 MatchState 处理。中途恢复必须给出相同比赛上下文；错误上下文或与实际体力/计时不符的退出快照拒绝。

已声明阶段的中立对象可按普通控制器 AssertSpecial 每拍申请 roundnotover 或 roundnotskip：前者阻止开始正常淡出，后者独立阻止跳过。旧拍标记不在新拍自动重申。有效跳过可越过 roundnotover；淡出已经开始后这些声明不能逆转淡出。跳过只用于当前显式宿主 Taunt 边沿合同，不冒充原版所有按钮/命令缓存。源控制器先执行，本拍标记参与本拍退出判断；对象退场的根准入仍观察先前提交集合。

保护机制与内容时长分开：声明活动预算最多 3600 tick，并有 **240 个不推进帧**的停滞保护。前者约束永久重申或错误生命周期，后者约束异常冻结；没有把旧硬截止无限调大。正常内容可以超过 240 个活动 tick。预算耗尽/停滞会强制按既定裁决清场，不声称源演出完成。正常退出先淡出，Godot 按只读阶段快照显示全屏黑色遮罩；最后权威清场、TimeOver/胜场/最终回合提交只各一次。

新的阶段时钟与 MatchOver 投影存于已有 v42/format13 的可选 SourceExit 字段，内容计划进入指纹。旧配置与旧快照没有该字段。真实超时、超时平局和双 KO 可走显式通用退出；训练不获取该可选时钟，重开与下一回合重新建域。

语义对照是固定 Ikemen GO `5dac5caf` 的 [roundnotover 与 roundnotskip 裁判分支](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L3390-L3468) 及 F33 已运行的固定源码淡出/跳过探针。宿主输入、预算和计分交接为明确的原创合同，没有声称完整移植原版 referee。

本地：新增核心 **14/14**；F31–F36 相关矩阵 **68/68**，涵盖正常 KO、超时、平局、双 KO、最终/非最终回合、跳过、训练、重开、恢复及结算一次。Python 新专项 **3/3**，包括真实 CLI 的 Time=300 内容及拒绝无界/未知策略。原创普通退出双席 **2/2 +64** 帧恢复，长内容双席 **2/2 +640** 帧恢复；同一统一入口、同一原创资源，生成后没有补写配置。精确 Godot SDK 编译 0 错误/警告。最终云端全量与 headless 呈现另记，不新增 Windows/Vulkan 验收。

```sh
python tools/R19F/runtime_acceptance.py --phase-exit --long-outro --out "$EVIDENCE/long"
dotnet run --project tools/R19F/RuntimeReplay -c Release -- "$EVIDENCE/long/generated"
```

F37 将据此重审全部 23 图，后续目标按普通攻击、特殊技及动态 HitDef 的复用收益选择。真实源对象图不因本机制通过而自动闭合；私有源和衍生资源不入库。
