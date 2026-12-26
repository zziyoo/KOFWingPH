# R19 Helper 显式同动作重启

基线为 [E20](R19E20_INHERITED_NEUTRAL_ANIMATION.md) `4e3d684e58e17c00830f6599ea54c7892ab9f1e8`。本次只增加 [E19](R19E19_SINGLE_NEUTRAL_TRANSITION.md) 单条本地 ChangeState 的一种目的 StateDef 写法。没有扩展全局 ChangeState、循环、自跳、伤害判定或整组 9900–9902 的导入范围。

## 原生证据与边界

- [1a6b201 状态转换审计](https://github.com/zziyoo/KOFWingPH/blob/1a6b201cb08028941e5ca3c0d4b04a31b3d26187/docs/R19_HELPER_STATE_TRANSITIONS_AUDIT.md)记录了原包 9901、9902 省略动作时沿用 9999，返回 9900 时重新加载 9999。该动作只有一个时长 1 的元素，单看精灵无法辨别时钟。
- 同次审计的[原创夹具事件](https://github.com/zziyoo/KOFWingPH/blob/1a6b201cb08028941e5ca3c0d4b04a31b3d26187/docs/r19-helper-state-transitions/events.ndjson)给出可区分的帧内值。帧 12 的 seq 10054–10057 中，19900 → 19901 换状态后 Time 已为 0，Action 1001 时钟仍为 3，目的头初始化后变为 0。帧 15 的 seq 10092–10095 中，省略 anim 后时钟仍为 3。帧 18 的 seq 10122–10125 由控制器参数直接改变动画，本次拒绝这种写法。原生依据见固定 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 的 char.go 4993–5030、6991–6994，bytecode.go 5438–5444、16958–16960。
- [C 的暂停、回合和恢复矩阵 a1b74c6](https://github.com/zziyoo/KOFWingPH/blob/a1b74c629db6e77c59f96ca50dccdaf44c4aebb6/docs/R19_HELPER_ROLLBACK_MATRIX_AUDIT.md)区分原包 SuperPause 324–351 帧、给常驻 Helper 注入自身 HitPause 的 321–326 帧、844 帧换回合清理，以及原创 21903 在 HitPause 中转入待初始化状态的路径。本次复用已有证据。无战斗体的中立 Helper 不会自行产生受击停顿，禁止 ignorehitpause 和伪造战斗体。未实现暂停中挂起的初始化，也未重跑原生引擎。

## 时钟规则

以下三行共用源动作 2201、源 Time=4 的跳转和同帧目的 Time=0。表内为本次原创双席 BattleCore 夹具的实际视觉时钟。

| 目的 StateDef | 在 E19 单边域上选择的标记 | 动作 | 入口 | 再推进 4 tick |
| --- | --- | ---: | ---: | ---: |
| 显式不同动作 | 无附加标记 | 2202 | 0 | 4 |
| 省略 anim | `repeatOwnedLocalInheritedAnimation` | 2201 | 4 | 8 |
| 显式同一动作 | `repeatOwnedLocalExplicitAnimationRestart` | 2201 | 0 | 4 |

新标记只能为布尔 true，依赖 `repeatOwnedLocalSingleTransition` 全链，与继承标记互斥。只接纳各自唯一、正编号、根角色不可达的两个自有静止 S/I/N 状态，入口单条定时字面跳转，目的无出边。其余控制器沿用 E19 的本地整数常量 VarSet 和 Null 限制。两头均须显式给出同一正整数动作，不带 sprpriority，AIR 使用有限正时长和默认循环。动作只绑定一次。

编译器在目的 `states[0].explicitAnimation` 保留头部字面值。加载器交叉核对该值、两份 program.animation、时长、元素起点和循环点。单换 E20 的标记无法把省略伪装成显式声明。新标记计入计划指纹，旧计划不序列化默认 false。显式写法均使用已有的 StateTicks − 1，仅继承使用 CompletedTicks − 1。没有新增检查点字段、第二条动画推进路径或格式版本。

## 回归记录

1. E20 导入器先因未知域失败，放行源端后，旧 C# 加载器拒绝四组混合席位。保留新准入、临时让新标记走继承时钟，四组均在入口得到 4 而期望 0。撤销该改动后通过。
2. 使用真实编译计划让新规则分别与 E19、E20 同场，互换席位。跨边保留实例与局部值 5，短路后置写 99，当帧写 17，目的 Time=4 再写 11。边前、目的中途和暂停内的序列化恢复逐帧比较检查点字节并检查视觉时钟。另拒绝串用继承计划、伪造年龄和累计时钟。
3. 普通 Pause 和 SuperPause 分别耗尽 2 和 1 tick 预算后，在边前冻结两帧，恢复首帧只重启一次。根角色 HitPause 余 3 → 2 时两席 Helper 独立取边。双席真实重拳 KO 后，保留实例在源 Time=8 取边，帧 15 结算。MatchSession 新回合先清空再从入口、初始局部值和动画 tick 0 重建。
4. 在改动生产代码前采集 E20 三组各 37 个检查点，111 行 SHA-256 聚合为 `93511bff5ea520fa94d9bb1075bab97c65b6c196baebaee1b9104ce0891887dd`，由 PriorE20CheckpointCorpusRemainsExact 固定。
5. 用五个已登记私包重新执行 batch_import_audit。与 E20 相比，仅本地清单和编译器指纹改变。[标准 5](r19-explicit-animation-restart/standard-receipt.json)、[有序 5](r19-explicit-animation-restart/ordered-receipt.json)、[中立 4](r19-explicit-animation-restart/neutral-receipt.json) 的逐案数据、汇总和公共缺口层完全一致。整角完成链接、运行时验证、发布验收均为 0。仓内测试对比脱敏收据，不依赖私包。

Windows 本地通过 C# 491 项，导入器 E 系列 74 项、新增 Python 4 项、R19E 工具 7 项。Godot.NET.Sdk 4.7.2 调试构建通过。测试检查核心视觉姿态，未进行 Godot 画面采样或整套云端验收。

```text
dotnet test tests/BattleCore.Tests --filter FullyQualifiedName~R19E
python -B -m unittest discover -s tools/MugenImporter/tests -p "test_r19e*.py"
python -B tools/MugenImporter/tests/test_r19_explicit_animation_restart.py
python -B -m unittest discover -s tools/R19E
dotnet build NewKOF.csproj -c Debug -p:NewKofPaletteAcceptance=true
```
