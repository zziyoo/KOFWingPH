# R19-F：特瑞 State 300 的原版对象证据

本记录针对原版特瑞 State 300（前＋轻拳）的两项阻塞，不是 NewKOF 的实机移植或整人物验收。原 ZIP、配置和逐帧原日志继续留在授权的本地研究环境；不随提交上传。正式包、玩家配置、名册和帧率不变。

## 99999：输入锁存看对象自己的朝向

对照固定 Ikemen GO 源提交 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`、种子 1337。未改的 Stage28 研究程序 `d319e3ab97c9f05c680c31268064bd8786b8dc72f625c97f6d1e23b45a3b98cd` 做 8 项对照：P1/P2 分别做交叉，F25/F26 分别按旧前和新前＋x。只有新前进 300，旧前进 205；前/后命令阶段均无新锁存可读。在可自动转向场景，F25 的 before-command 仍可能显示旧朝向；不能拿这个采样点替代求指令时的朝向。

另用只扩充日志的 Go overlay（程序 SHA-256 `4dee550c9d7953efe307c6d3924fef1ad7fa903e845d6b5f406aa921c5fc82e5`）检验空闲/State 245 忙碌、双席、旧前/新前，共 8 项。空闲对照不变；忙碌场景显示对象和根的实际朝向分歧：

| 帧与阶段 | 忙碌时按新前＋x（两席镜像） | 忙碌时按旧前＋x（对照） |
|---|---|---|
| F24 end | 对象已转，根仍朝旧方向 | 相同 |
| F25 after-command | 根不认前；对象认前＋x；根读到旧槽 0 | 根认前＋x；对象不认前；槽 0 |
| F25 end | 根仍为 245，槽新值 3 | 根经直接分支进入 300，槽仍 0 |
| F26 after-command | 双方无新 x；根读旧槽 3 | 无用于再次进入的槽 |
| F26 end | 根经对象分支进入 300，槽减为 2 | 已在 300 |

把实测对象朝向、世界物理输入和实际读/写相位给 `object_latch.observe`，8 条独立记录各比较 F24–28，40/40 的 `before`、`after`、`readerInput` 相符；这不是把对象朝向推导为根朝向。先前 [Stage28](STAGE28_REFERENCE.md) 的 F103–106 Pause 用例也说明，根先看到旧槽，再由独立对象在同帧产出新槽。没有验证的出生、销毁、转向触发时序和独立钟资格，不能靠合并成一条根缓冲来闭合。

## 40000：对象值和停顿结果必须分别验

两段 `HitDef` 的攻击方停顿从 Config.cns 的引擎探针槽 `Helper(40000),var(0)` 获取加数；该对象 State 40000 的唯一槽写入（`Config.cns:90–93`）无条件比较 2 的 9 次方是否等于 4096。本次固定引擎上普通幂运算得 512，不相等，与直接观察到的 0 一致；不能把这当作所有兼容引擎的语义。接触样本必须直接看到发招席位的唯一对象槽 `[0]`，再分别比较声明停顿（命中 11/13、防御 11/11）和实际计数（攻击方接触后 12、当帧末 11；受击或防御方分别 13 / 11）。禁止从相同的停顿值倒推对象存在。

公共源码也能解释为何必须分查：固定版本 [Helper 重定向](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L2209-L2217) 未匹配时产生 Undefined；[加法](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L1731-L1740) 调用的 [整数转换](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L1306-L1310) 会把它转换为 0。因此同一个整数加法结果可能来自缺失重定向。此处仅为固定引擎源码推导，不是删除原对象之后的实机复现，也不能把整项表达式在 NewKOF 写成常量。

此前 Stage28 原样本已直接确认 P1 两种模式（实战 `var(10)=0/2`）各自命中/防御，两段接触。目标席位也查到槽 `[0]`，但不能据此把 P2 攻击当作已验证。

### 双席验收和复跑

严格双席套件使用同一缓存的双席原版研究程序 `e90a5f60e8e5e05722d94e4551b1572f0b0ed862665f0bdc8c20d545e9e2b4b3`（固定源提交；双席 Grant 取真实模式）、配置 `7732670d10806157c548420949df3e65b906e2cbe6e1a0f456e467b0d7be256c`、同一特瑞 ZIP 指纹及种子。按实际攻击席位镜像：命中组初距 60；防御组初距 63，仅取 [Stage28 `wave-exit-guard` 用例](../tools/Stage28Reference/Cases.json) 的防御输入，防守方 F14–70 持后。两组均由攻击方仅在 F5 输入前＋x。开启 `RESEARCH_MODE_ALL_SEATS=1`；默认组用 pal1/2，核对实战 `var(10)=0`；模式 2 组用 pal7，核对实战 `var(10)=2`。这批不混用先前的 Stage28 二进制。Windows 复验完整通过：8/8 路线、16/16 两段接触；默认与模式 2 的 P1/P2 实际均作为攻击者，未用目标席数据代替。

用 `tools/R19E/r19f_pause_evidence.py` 在本地校验原始日志。每格传一个 `--case SEAT MODE OUTCOME DIRECTORY CASE`，如 `--case 2 2 guard <目录> mode2-standing-heavy-kick-r19f-hitstop-p2-guard`；8 格为 P1/P2 × 0/2 × hit/guard。目录沿用 `run-metadata.json`、`<CASE>-metadata.json`、`<CASE>.jsonl`、`<CASE>-stderr.txt`。校验器要求固定指纹、Case 日志哈希与完整结束标记；每格检查两段实际接触，包括实际发招模式、对象读值和双方计时。仅输出证据 JSON，部分结果退出 1，坏证据退出 2，完整通过才退出 0。合成测试只验证校验器，不能代替 Windows 实测。

下一步若接入 NewKOF，应先验证对象创建/所有者/独立朝向及帧相位、变量写入到 HitDef 激活的顺序，并保留缺失/多对象/非固定引擎的明确拒绝。还需补齐 State -1 的真实入口权限、占位变量、竞争路线及 State 300 内的其他动态 HitDef 参数，再分别跑核心回归和 Windows 实机，不能按本记录把 State 300 标为依赖闭合。
