# R19-F25：Helper 命名、静态调色板与回合胜利依赖

**真实特瑞路径仍未闭合。** F25 保留了真实 Helper 的字面标签，验证了可接入的静态内嵌调色板子域，但不会把原包的外部 ACT 视作同一个默认图集。根动作 181／183 仍缺少实际胜利流程入口、阶段时钟和呈现语义。代码基线 [F24](R19F24_COVERAGE_AND_REGRESSION.md) 为 `29726c5`；本轮仅在云端。

## 固定参考与可承诺范围

参考为 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`：

- [Helper 控制器](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L6131-L6161)将 `name` 赋给新实例，不修改角色 DEF 的 `Name`；[HelperName](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L3724-L3731)是可观察字符串，根对象读取未定义。不能把名字当对象 ID、丢弃可读名称或用名称决定运行逻辑。仅在原语料没有该观察的子域保留经过验证的字面标签，并记录在逐位点的来源回执中，不写为战斗状态。
- [Helper 初始化](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L7228-L7254)：`ownpal=1` 新建 PalFX，复制出生时父调色板 remap，必要时再应用本位点的显式 remap；不会复制父当前效果。0（省略时也为 0）指向父 PalFX 并继承忽略变暗时间。后续父修改不影响独立 remap。扩展 `HelperVar(OwnPal)` 也能直接观察该值。
- [状态控制器执行](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/bytecode.go#L5199-L5214)按源顺序执行；先转状态会截断后续创建，命中停顿按控制器自身资格门禁。新对象随创建加入容器，参考 [CharList.action](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/char.go#L14003-L14027) 会同 tick 走到后来追加的对象；这不等于它排在仍在执行的根列表中间。F25 没有改变 NewKOF 调度顺序，也没有声称支持创建后一条控制器立即查询新对象的全部参考行为。

导入仅开放统一入口 v2 的有证据子域：`ownpal` 必须是字面 0／1，DEF 必须指向唯一可读 SFF v1，不得有外部／默认选色声明、待映射的角色调色板修改或 `HelperVar(OwnPal)` 读取。静态无修改时从真实内嵌调色板解出真彩页，本项目每个对象用独立的视觉节点，不根据源名称选图。外部选色、出生 remap、动态 PalFX、动态命名或名称读取仍拒绝。组合资源解码、完整依赖及原有核心门禁继续生效；只有审计通过不代表运行或渲染。已校验的创建位点按自身源位置进入规则；同 ID 的合法位点不能替另一个非法位点通过。

## 同一私有原包的收敛结果

ZIP、完整 `Terry-KOF98.def`、所有纳入对照的原成员和组合策略指纹均与 F24 相同。**228 根／30 对象**解析，局部语义通过与产物各 **0 根／1 对象**，对象程序仍仅 187。真实组件 **0／23**，最终链接 **0／0**，没有任何可运行隔离角色或真实图集解码／运行；**34／35** 个非空对象 AIR 帧引用匹配同包索引，目标组件仍为 9／9。速度诊断仍为 0，不能据此宣称真实轨迹已验收。

1. 两个真实位点的名字都保留在私有来源回执，不再是首项错误。第一道仍未通过的字段是 `ownpal`（`Terry.cns:170、443`）：同一 DEF 具有 `Pal.Defaults` 和 **12 个外部 ACT 声明**。必须建模实际选色、父 remap 与出生独立副本，不能以默认 ACT、默认 SFF 内嵌颜色或直接删除字段冒充。
2. **独立的胜利生命周期门禁**：原状态 180（`Terry.cns:141`）使用胜利资格／时钟与源变量选择后继，不是 CMD 直接切到 181／183。两个后继含动画元素触发的同帧声音、对象创建，以及胜利阶段变量写入、HUD 旗标与特效。Ikemen 参考的 [System 胜利时钟](https://github.com/ikemen-engine/Ikemen-GO/blob/5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0/src/system.go#L3420-L3468) 明确与回合阶段绑定。NewKOF 已有 `RoundOutro`，但当前 `BattleSimulation.cs` 会在检测到 KO、outro 待处理／进行中或回合终止时清理源对象，而不是派发真实胜利状态。不能把这个表现阶段假设为已支持的胜利执行钩子，也不以中立命令或测试手工注入假造真实入口。
3. 有源状态但创建点不成立的诊断仍是连带阻塞；不是丢失 185／186。更外层的真实全局依赖、独立对象控制器仍须逐项证明；不改变真实 State 0 或引入固定角色编号。下一步先建立受控胜利阶段与独立选色分别可测的最小契约，再做同源图闭合及实际场景验收。

## 云端证据

- 固定参考源码片段在 Go 1.19.8 Linux **10／10**（校验了两个固定源文件的 Git blob）。验证了继承／独立调色板、名称与标记观察、先后顺序和命中停顿资格；夹具没有运行完整参考引擎或实际渲染。
- 在四个新增用例的失败先行验收后，全部通过。覆盖字面标签／独立静态 palette、同 ID 无法让非法位点搭车、外部 ACT、动态 palette、`HelperName` 和 `HelperVar(OwnPal)` 观察门禁。
- Python 全量 **283／331**。同 F24 仅有 Linux Windows 文件 URI 测试失败、47 项缺历史私有夹具跳过。F 系导入 **67／67**，R19E **7／7**。
- 原创带标签和 `ownpal=1` 变体经正式统一 CLI 生成 **2 根／3 对象**，单组件 **1／1**；解码真实 SFF **1 页**，整包含 8 动作、15 个帧引用，与 F23 同素材图集逐字节相同。导入回执本身不构成引擎显示或 Windows 验收。
- 独立复跑：带元数据的静态变体与无元数据对照各 **4／4** 个实际 MatchSession 场景、各 **356／356** 帧中途恢复逐字节一致。双席正常路径各 5 次真实创建，打断场景 0 次创建；配置、图集与回放均和对照相同。Release 构建 0 错误、0 警告。C#、核心测试和 Godot 脚本未改；全量 **4445／4545** 是 [F24 同树历史证据](R19F24_COVERAGE_AND_REGRESSION.md)，不算本轮重复实测。无新的 Godot／Vulkan 加载结果。

```sh
python tools/R19F/reference_helper_presentation.py "$PINNED_IKEMEN_CHECKOUT"
python tools/R19F/component_acceptance.py --out "$EVIDENCE/lantern-static" --static-creator-presentation
dotnet run --project tools/R19F/ComponentReplay -- "$EVIDENCE/lantern-static/generated"
python -m unittest discover -s tools/MugenImporter/tests
python -m unittest discover -s tools/R19E
```

私有复跑沿用 F24 的原组合策略与审计命令。本轮没有 Windows 实测或正式角色发布，未改 main、正式包、隐藏名册、用户设置和性能专项。原包、私有图集、详细诊断及衍生产物不入库。
