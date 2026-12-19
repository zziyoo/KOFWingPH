# R19-F28：父局部 PalFX、出生 remap 与实际胜利路径

**特瑞的两个独立 Helper 不复制父局部 PalFX；这不免除父角色自己的呈现义务。** 本轮增加逐创建位点的诊断与固定参考微测，不启用 NewKOF 动态 PalFX、RemapPal 或新胜利入口，不放宽导入门禁。

## 同源路径

基线 F27 2787735；同一授权原 ZIP、完整 Terry-KOF98.def 和原组合策略复核。ACT 第 4 色已按 DEF 默认实际解析，仍不能绕过动态调度和呈现依赖。

| 路径位置 | 源证据 | 当前结论 |
|---|---|---|
| 根状态 180 | Terry.cns:46、51–72、141；获胜入口以按住键和随机分支写变量后计算目标。 | 181／183 是真实候选，不是普通 CMD。另有 182／184 候选；本轮没有假造某个输入或随机结果。 |
| 181 → 185 | Terry.cns:165、170；AIR 181 的第 5 元素，前四段共 **32**。 | 同元素先发声音后请求 Helper，主状态这一列表没有局部 palette 写。32 是局部动画 offset，不是绝对逻辑帧。 |
| 183 → 186 | Terry.cns:438、443；AIR 183 的第 8 元素，前七段共 **50**。 | 同上。两个创建都声明 normal、keyctrl=0、ownpal=1 和源命中停顿资格；不能把父 Helper 控制器的 ignorehitpause 当成对象负状态的资格。 |
| 185／186 → 187 | Terry.cns:689–731；自己的速度、重力、着地条件及后继复位。 | 对象语料没有 palette 写；187 无 DestroySelf 或继续状态转移。AIR 的一帧不是对象生命期，不能自行补一个短时销毁。 |
| 根后继 189 | Terry.cns:284、557、746；按比赛与胜利时钟跳入。 | 中性的 PalFX 仍可能替换父已有局部效果。该写入在根后继，不是两个创建点之前的同列表写。 |

完整同源语料有 **8** 个显式 PalFX 写入，未找到显式 AllPalFX 或 RemapPal 控制器。不因此排除引擎的通用选色及对手或场景效果。189 之外的七处：

- **3 处根侧负状态 -2**（Terry-2-3.cns:372、1487、1547）。372 依赖根 var(40) 和帧奇偶；计时可以由较早的动作或全局路径设置，并非进入 181／183 就清零。初始回合段有单独归零，输入 Helper 中同编号槽不等于根槽。1487／1547 受外部对手身份、变量或赛制约束。它们都不能当作每次胜利必写，也不能在没有完整条件证明时一律排除。
- **4 处其他状态**（common_kof.cns:2221、2357、2408、3130）。包括可能发生在前置受击／恢复流程的短时效果。不能只看时长便断言进入胜利时已失效，也不能把父画面上的效果等同于子对象自己的效果。

颜色也有行为侧读值。四处 PalNo 表达式位于三个控制器位置：一处根 -2 的 Null（Terry-2-3.cns:203，不能将其中的字面参数冒领为实际写入）；另两处是 7600 对 Root PalNo 的读取（Helper.cns:1531、1544），会门控写父变量 9／10。它们观察的是选色槽，而非实时 PalFXVar。静态颜色一致不证明模式初始化已移植。

## 原版与 NewKOF 边界

参考为 Ikemen GO 5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0。固定 Go 原函数和受控外围桩实跑 **31／31**；只运行微测，不是私有角色实机、Godot 或 Windows 渲染。

- [Helper 初始化](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7228-L7248)：ownpal=1 新建局部 PalFX，复制出生时父 **remap**，并可按本位点再处理显式 remap；不会复制父的**活跃局部效果**。0 则别名共享存储。父 RemapPal 先写，独立对象会复制新映射；若父后写，独立对象保留旧映射，共享对象则可见后写。RemapPal 与 PalFX 不是同一操作。
- [负状态、当帧顺序](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12434-L12469)：普通 keyctrl=0 的 Helper 不运行自己的 -2；-4 在另一门禁前运行。根 -2 先于根当前状态；先后次序并不保证两个控制器都通过各自条件。不能以读取上一帧代替实际出生时镜像。
- [局部刷新](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L12689-L12699)与 [PalFX 数据](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/image.go#L67-L186)：局部效果先刷新有效值再扣时。一帧效果的原始剩余值等于 0 时，最后一个画面仍可能可见。剧场 AllPalFX 不被 ownpal 隔离；实体、场景 AllPalFX 与背景 PalFX 的触发器读值各有作用域；原始计时、显示中有效颜色、PalNo 选色槽与 DrawPal 实际映射也不是同一个观察。渲染先查选定的调色表，再处理颜色混合；已定位固定 shader，但没有运行该 shader。
- [换回合清理](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2367-L2383)与 [resetRound](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L2525-L2554)：参考不在 KO 时无条件销毁普通 Helper；非 preserve 实例在回合清理删除，preserve 是不同契约。父的局部效果在回合重置可清，基础 remap 另存。不能把当前 187 当作 F26 已验收的短寿命原创对象，也不能虚构一个 DestroySelf。

## 验收与下一步

- 统一导入报告对明确声明 ownpal 的创建位置追加 paletteAudit：区分同列表顺序、对象字面后继、根字面前驱／后继、负状态、其他来源和读值位置。结果是**诊断**，不声明动态可达，也不参与配置准入；超出明细预算时明确标记。
- 3 个新原创诊断红→绿，覆盖父局部效果仍可阻塞独立对象、顺序／后继区分、对象和场景作用域、共享与观察。Python **295／343** 对照 F27 **292／340**，同一项 Linux Windows URI 断言失败、同 47 项历史夹具跳过；F 系 **79／79**，R19E **7／7**。
- 私有同源 **228 根／30 对象**解析，局部生成 **0／1**（187），真实对象闭合 **0／23** 图，最终链接 **0／0**，索引匹配 **34／35**。真实隔离配置、图集、核心、Windows 均为 0。选 ACT4 的 F27／F28 所有源缺项列表和分层计数逐项一致。两处真实创建未越过原门禁；父效果仍不能静默删除。
- 战斗核心、核心测试、Godot 和快照格式不改；没有将 F26／F27 同树核心的 4453／4553 或旧 Windows 成绩冒充本轮实跑。下一步先验证给定真实分支上 PalFX 的触发条件与观察，再实现必要的受限动态呈现并测试两席、冻结、出生顺序与换回合。真实胜利根入口、HUD／效果和 187 的完整生命期仍在待办。未经许可不改 main、正式包、设置、隐藏名册或性能工作；私有原件、图集、衍生程序和输出报告均不入库。


## 独立复跑

    python tools/R19F/reference_palette_ownership.py "$PINNED_IKEMEN_CHECKOUT"
    PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests
    PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/R19E

授权原包的复跑入口和组合策略沿用 F24/F27；只应把聚合结果放进公开报告。
