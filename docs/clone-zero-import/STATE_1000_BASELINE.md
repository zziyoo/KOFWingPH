# E5 的共享 Core 兼容基线

E5 以 E4 为父历史，运行时验证使用本分支编译的 BattleCore。Q2 的默认回放通过后，冻结下表中的版本。F8 限于只读对照。下述检查重读 Git 对象与已验收回执，范围不含跨 Core 联编、跨版本读档或重新采集 Q2 和 F8 的原始对局。

| 用途 | 提交 | `core/BattleCore` 树 |
| --- | --- | --- |
| E4 开发起点 | `fcd3c28f5d8f5d2018f42b3ab91da32ece9c28b4` | `eda4e2a903547a8c39396b565fa6011f0750a559` |
| Q2 默认回放 | `e45d74d6ea9ecec22373f71546d50af9dbc39eda` | `58789f03271cfdb5f113f3ad560bbc74d3df92ea` |
| F8 投技 | `2c73f41c8a70a90a782658a65069aad4775c351e` | `bc240a22a26cf0ced99229c556e2c59524564f6b` |

## 从 E4 到实际入口的区别

* [E4 的 Candidate](../../tools/CloneZero/State1000Route/Candidate.cs) 分开加载指令和反射动作。[Duel](../../tools/CloneZero/State1000Route/Duel.cs) 在起手、反射、借库时切换模拟器，还在 `Step` 返回后支付六段血气。E4 原有的近战 `var9Rule` 检查会拒绝直接装入带弹体的动作。验证真实入口应固定对战配置，只向 `BattleSimulation.Step` 交付真实输入，逐拍取回世界状态与事件。
* E4 实验状态版本 32 用于反射，E4 的 `Image.Sequence` 另存六段接触、待支付和目标借库。[测试序列化器](../../tests/BattleCore.Tests/ReflectionSourceTests.cs) 仅用于同构建回滚。应从战斗状态本身恢复出尚未结算的伤害、借库归属和监听时钟，不能用审计程序的附加状态补齐。
* Q2 常规状态版本为 30，32 对应 `SourceObjectInputStateVersion`。数字相同不能证明两套结构兼容。Q2 的 `BattleCheckpoint.RootSchemas.cs` 用独立的 `Q1/D/`、`Q1/F/` 标记区分根状态所有者，冲突时拒绝。旧版 O2 的 v29 比对另走历史编码。后续接入共享 Core 时需保留默认编码与歧义拒绝，让特殊动作状态可独立辨识。Q2 的 `FightRoster.SettleAttackDamage` 对攻击席、受击席和原生伤害做一次结算，不能把倍率重复施加到已扣除的血量上。
* F8 的 `BattleState.NormalThrow`、`NormalThrowProgram` 与快照中的 `NormalThrowOffset` 属于投技宿主。1005 的受击借库不产生这套投技程序、扣款或恢复权限。F8 的读档证据不证明同一对角色可同时由投技与反射接管。

## 复核固定证据

在 E5 仓库根目录执行[只读检查](../../tools/CloneZero/check_e5_baseline.py)。参数指向本机拥有对应提交的两个 Git 仓库，不需要将工作树切到这些版本。缺少对象时检查失败，不自动取回分支。

```powershell
& D:\KOF-E3\python\python.exe -B tools/CloneZero/check_e5_baseline.py --q2 D:\KOF-Q\q2 --f8 D:\KOF-F8\live
```

* Q2 的回执提交与父提交 `2933ab84541df9d9cf28b76e64b5562323ae223e` 的 Core 树一致。对照 `docs/integration-q2/exact.json` 和 O2 原始 `replay.json` 的七个文件名、字节数、SHA-256、同机与历史比对结果及两份离线夹具指纹。N2 开关两路各用同名历史文件，比对 O2 记录的同一份长度和摘要。
* `docs/integration-q2/regression.json` 保留原有 6,747 项 Core 结果，新增 5 项。D10 与 F7 分别有 32、20 例旧快照，共 156 个文件摘要和 240 次组合恢复。另核对 E20 的 64 帧和 A2 的 111 帧回执。
* F8 的 `docs/r19-root-throw-real/gates8.json` 以 F7 为基线，记录 6,277 项 Core 通过、步行组检查点差异数为零。检查 E5 仍继承 E4，正式 `data/`、`scripts/`、`scenes/` 无提交或本地改动，名单中唯一的 `CloneZero2000` 保留 `hidden=true`。
