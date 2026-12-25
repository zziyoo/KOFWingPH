# 五包批量审计的复跑和计数方法

[返回结论与优先级](README.md) · [原工具说明](../R19_BATCH_SOURCE_AUDIT.md) · [独立诊断工具](../../tools/R19E/five_case/)

## 从本地授权原包复跑

使用本审计分支及其中固定的导入器文件，工作目录为仓库根目录。实测 Windows、Python 3.14.10，脚本使用 Python 3.11 以上的 ZIP 元数据编码选项。按原授权保管五个 ZIP。将第一行的 `.` 换成五个文件所在的同一个目录即可，脚本按内容选择，不依赖外层文件名。每次用全新的工作目录。

```sh
python -B tools/R19E/five_case/prepare.py --archives . --work build/r19-five-primary
python -B tools/R19E/batch_import_audit.py --manifest build/r19-five-primary/standard.json --output build/r19-five-primary/standard-receipt.json
python -B tools/R19E/batch_import_audit.py --manifest build/r19-five-primary/ordered.json --output build/r19-five-primary/ordered-receipt.json
python -B tools/R19E/batch_import_audit.py --manifest build/r19-five-primary/neutral.json --output build/r19-five-primary/neutral-receipt.json
python -B tools/R19E/five_case/reproduce.py --work build/r19-five-primary
python -B tools/R19E/five_case/default_act.py --work build/r19-five-primary
python -B tools/R19E/five_case/analyze.py --work build/r19-five-primary --output build/r19-five-primary/tables
```

1. [prepare.py](../../tools/R19E/five_case/prepare.py#L31-L128) 只扫描指定目录这一层，跳过符号链接。先按整包 SHA-256 匹配，再核唯一 DEF 摘要。特瑞 41 个文件逐成员校验 CRC。其余 190 个文件逐一核对 R17 规范化成员名、长度和 SHA-256。ZIP 始终就地读取。原始归档和内部成员名不写入公共结果。
2. `standard.json`、`ordered.json`、`neutral.json` 是本机私有的 schemaVersion 1 manifest。每行显式提供 `caseId`、`archive`、`defFile`、`archiveSha256`、`policy`、`sourceDomain`。前两组各 5 行，最后一组只收包内唯一声明状态 0 的 4 人。配置、私有路径、`tables/local-candidates.json` 和详细源诊断留在本机。不要整体提交工作目录。
3. 先由原工具独立产出三个 JSON，再做异常和默认 ACT 对照。[replay.py](../../tools/R19E/five_case/replay.py#L38-L72) 重读同一 manifest，核对源码、ZIP、DEF、策略与域的摘要，对成功回执逐字段比较 `batch.measure`。[analyze.py](../../tools/R19E/five_case/analyze.py#L264-L377) 校验根和对象集合、图划分、位点与诊断总数，再写入 14 张 ASCII CSV。E3 失败行只进入[异常复现](REPRO.md)，不参与成功样本统计。
4. 共享导入器的 [6 条原有回归](../../tools/MugenImporter/tests/test_batch_import_audit.py) 可用 `python -B tools/MugenImporter/tests/test_batch_import_audit.py -v` 执行。稀疏检出要包含自有夹具、`tools/R19F/component_acceptance.py` 及其引用的仓库自有图集。此审计初跑 5 条成功、1 条因工作树缺该图集而中断，补检出基线文件后单独重跑该条成功。

## 版本和来源

[主回执](results/standard-receipt.json) 含五个 ZIP、DEF、policy、sourceDomain 的**完整 SHA-256**。下列前缀便于人工查找。每个 DEF 均由包内唯一文件匹配，按其真实文件表加载，没有依照目录中相似文件名替换。

| caseId | ZIP 前 16 位 | DEF 前 16 位 | 包内文件 | 绑定中可定位 AIR 编号的剪辑 | 源范围说明 |
|---|---|---|---:|---:|---|
| Terry98 | `2992033382489527` | `eb6507b8e5fed6e4` | 41 | 33/33 | 有状态编译顺序证明，跨文件选择 190、191 的首定义 |
| CloneZero2000 | `1fa306b8cf7d7472` | `aa3710a2f336f6dd` | 45 | 28/28 | st 与 st0 同序，190、191 重号保留 |
| KyoOrochiType | `f86f6b65b8d63a41` | `f0c91f5ef7a72122` | 43 | 29/29 | stcommon 未随包提供，未声明 0 |
| Rugal2002 | `1b5ba6c1281bb735` | `622dee4e4c5165aa` | 61 | 28/28 | st 与 st0 同序，1501 重号保留 |
| Krizalid | `f1f649cbe5c065cc` | `a2da0b4195f728ed` | 41 | 29/29 | st 与 st1 指向同一成员，stcommon 未随包提供 |

- [批量指纹算法](../../tools/R19E/batch_import_audit.py#L29-L43) 对工作树字节计哈希，实测 96 个 Python 文件、Windows CRLF，`compilerSha256=baedf9da33d9c9015d46b4c88bf68012551d444e22d5877497b7976ddeaea91e`。逐文件换行规范为 LF 后，96 个文件都与基线 Git blob 一致。按区分大小写的 POSIX 相对路径排序、LF 内容、同一“路径 + NUL + 二进制摘要”算法得 `2f7786382c9b1882b6992d0b27a348cbd72c81713da2cbe2a608792006ec9893`。此值仅供跨平台比对。私有目录会改变 `manifestSha256`。
- [DEF 读取](../../tools/MugenImporter/mugen_importer/combat.py#L126-L204) 与 [IR 构建、重号处理](../../tools/MugenImporter/mugen_importer/source_ir.py#L52-L105) 按来源保留库存。[跨文件选择](../../tools/MugenImporter/mugen_importer/source_ir.py#L136-L180) 后只有特瑞减少 2 个标题、3 个控制器。共 884 个标题，含 15 个负状态标题，非负部分有 5 个重复标题。选取后 8,673 个控制器位点。重复和指向相同文件的情形均按固定导入器处理，未假定外部原引擎执行顺序。
- [R17 原盘点](../../tools/R17/import_characters.py#L123-L137) 只收取三种脚本后缀。假零和卢卡尔的 DEF 还各指向一个含负状态的 TXT，分别贡献 117 和 166 个控制器。四人按 DEF 读取共 5,852 个控制器，扣除这两部分后，逐类型计数和标题数与 R17 一致。五人共有 473 条 CMD 定义，包含别名及可能的 AI 条件，不能换算成可用招数。
- [缺成员处理](../../tools/MugenImporter/mugen_importer/combat.py#L686-L736) 保留可观察的局部结果、撤销整包依赖与链接。只对源脚本和相关索引做审计，未证明渲染、音频、外部 common 或实机行为。完整 ZIP 指纹与 DEF 依赖齐备分别判断。

## 策略和域选择

这些配置均为**原创覆盖调查配置**。基线提供了特瑞及 R17 四人的各自视觉绑定，未发现可直接用于这五包的完整注册表整人战斗策略与域。147 个剪辑的 action 编号能在相应 AIR 找到，只证实编号存在。

- 特瑞使用 [Terry 自身绑定](../../tools/MugenImporter/profiles/terry98.binding.json)，其他四人各用 [R17 对应绑定](../../tools/R17/profiles/)。剔除 `moves`、`moveSounds`、`effects`。未提供选招清单、已生成的角色 JSON、音效映射、手写攻击数据或运行时变量。注册表还会[清空命令和招式表](../../tools/MugenImporter/mugen_importer/whole_registry.py#L463-L466)。
- 测试按键和移动底座取自 [generic-import](../../tests/fixtures/generic-import/policy.json)，共享攻击策略取自 [R19D](../../tools/R19D/native-combat-policy.json)，按 [action_profile L265–268](../../tools/MugenImporter/mugen_importer/action_profile.py#L265-L268) 放在顶层。[combat_profile L598](../../tools/MugenImporter/mugen_importer/combat_profile.py#L598) 与 [L646](../../tools/MugenImporter/mugen_importer/combat_profile.py#L646) 直接读顶层。另保留原单包脚本的嵌套策略做[复现对照](REPRO.md)。共享参数无角色平衡或输入等价含义。
- 主审计由 [whole-import](../../tests/fixtures/whole-import/domain.json) 派生。五人均观察到 S/C/A 状态头，统一检查这三种入口，保留 60 帧循环预算，使用 [v2 对象域](../../tools/MugenImporter/mugen_importer/global_objects.py#L7-L20)。不启用未经证明的出生、变量槽、常量防御、对手配对或目标接管。未启用的能力不能据此判为引擎完全缺失。
- **主审计的原生终点表为空。** 四人自带状态 0，另一个缺外部依赖。不能把作者状态悄悄替换成站立适配器。现有[攻击](../../tools/MugenImporter/mugen_importer/combat_profile.py#L488-L519)、[有限非攻击](../../tools/MugenImporter/mugen_importer/action_profile.py#L206-L213)、[循环移动](../../tools/MugenImporter/mugen_importer/source_motion.py#L210-L226)都需要证明终点。因此即使先清除入口错误，沿用这个域也不能生成完整根动作。794 条根失败均早于成功的终点证明。覆盖数据用于定位先遇到的限制，不代表最优配置下的可达上限。
- [源站立对照](results/neutral-receipt.json) 按 [域限制](../../tools/MugenImporter/mugen_importer/whole_registry.py#L130-L133) 一起改为 S、`0 → Standing` 和 `rootNeutralState=0`，要求[编译真实源状态](../../tools/MugenImporter/mugen_importer/whole_registry.py#L469-L499)。这是联动变化，不能归因于其中任一字段。若源证明失败，[禁止通过原生适配绕开](../../tools/MugenImporter/mugen_importer/whole_registry.py#L545-L552)。
- [E3 对照](results/ordered-receipt.json) 和主审计只有路由模型不同。E3 自身要求接地等额外约束。[DEF 默认 ACT 对照](../../tools/R19E/five_case/default_act.py) 使用同一策略、主域与编译器，仅直接向 `archive_inputs` 传 `act_request='def-default'`。批量 manifest 没有这个字段。[调色板检查](../../tools/MugenImporter/mugen_importer/helper_presentation.py#L54-L77) 通过选择后还会检查动态读写。对照均与主统计分开。

## 归因和估计规则

1. **计数单元。** [原始阶段](../../tools/MugenImporter/mugen_importer/phase_coverage.py#L9-L34) 分根、对象角色统计。检查每个角色两集合不相交、并集等于源非负 ID，对象状态还与对象图分区逐一相符。相同编号跨角色分别计数。控制器以解析成员和控制器行去重，图以角色和原回执组件序号去重。成员名、行文本、命令值与表达式不进入表格。
2. **实际诊断。** [diagnostics.csv](results/diagnostics.csv) 将每条诊断归入一个类别，合计等于主回执。根状态在这个样本里恰有一条带 `state` 的失败。[入口检查](../../tools/MugenImporter/mugen_importer/whole_registry.py#L188-L225)、[动画继承限制](../../tools/MugenImporter/mugen_importer/whole_registry.py#L244-L257)和[转换顺序](../../tools/MugenImporter/mugen_importer/whole_registry.py#L493-L604)决定哪个问题先出现。无字面入口时，只搜其他状态的字面 ChangeState / SelfState 关系。没有证明触发条件、所有权、跳转可达性或 AI 行为。
3. **关联原因。** [归因程序](../../tools/R19E/five_case/analyze.py#L106-L192) 将 root-route 诊断仅连到其实际字面根目标。跨状态的根变量和值域证据来自 [source_global_bank](../../tools/MugenImporter/mugen_importer/source_global_bank.py#L46-L138)。入口预占 326 条与竞争无法证明 253 条保留为全局风险。未把全局否决或整包缺文件复制到每个状态。E3 本身在 [L655–660](../../tools/MugenImporter/mugen_importer/whole_registry.py#L655-L660) 会对多个状态转报同一个全局原因，另表核算。
4. **对象依赖。** [创建点与图](../../tools/MugenImporter/mugen_importer/object_states.py#L219-L298) 采用编译器组件。按来源位点将 36 个 `creator-cascade` 回溯到各自创建参数。对象诊断只归入对应入口或对象体，按图合并，已列明的阻塞创建者只传播一跳，同一原因已在图内时不再算间接命中。[priority.csv](results/priority.csv) 的 `rootFirst` 合计 758，加上 `rootCascade` 36 恰为 794。另有 `rootAdditional`，只在同一原因内去重。图的直接与仅创建者关联列互斥。空原因保留未知，不能视为成功。
5. **静态分支。** [controllers.csv](results/controllers.csv) 中 `globalUnconverted` 来自[明确负状态拒绝](../../tools/MugenImporter/mugen_importer/whole_registry.py#L368-L386)，`diagnosticSites` 是任一诊断定位到的不同控制器位点。`rootOutside` 与 `objectOutside` 依据[固定分支表](../../tools/R19E/five_case/analyze.py#L13-L30)静态比对。根状态使用已选 [攻击](../../tools/MugenImporter/mugen_importer/combat_profile.py#L379-L509)、[有限非攻击](../../tools/MugenImporter/mugen_importer/action_profile.py#L163-L170) 或 [循环移动](../../tools/MugenImporter/mugen_importer/source_motion.py#L180-L224) 分支，尚未选到适配器的 281 个根状态单列。对象保守取 [中立](../../tools/MugenImporter/mugen_importer/source_objects.py#L1015-L1227) 与 [战斗](../../tools/MugenImporter/mugen_importer/source_objects.py#L1373-L1423) 分支并集。只抛错的分支不算支持。这个并集可能低估具体对象姿态下的限制。控制器在其他入口、其他角色或运行时是否可用未作外推。
6. **条件估计。** [forecast.py](../../tools/R19E/five_case/forecast.py#L19-L119) 对每个假设开发项建立原因集合。在 [paths.csv](results/paths.csv) 和 [graphs.csv](results/graphs.csv) 中，已观测原因与集合相交的去重单元计入 `Reach`，非空且完全包含在本组的计入 `observedOnly`。再排除未选根适配器、无字面直达且未发现其他状态字面引用、已局部生成和静态缺处理分支的状态，得到 `rootByKind` 与 `objectByKind`。图只要求已观察原因被本组覆盖且对象体没有已知分支缺口，得到 `graphByKind`。创建者本体、未完成程序、全局和外部依赖仍要单独验收。不同开发项的计数不能相加。
7. **进一步筛选。** 根候选再排除姿态/物理组合风险、ctrl/juggle/poweradd 非字面默认值，以及 HitDef 出现[允许表](../../tools/MugenImporter/mugen_importer/combat_profile.py#L462-L468)之外的字段，形成 `rootAfterReview`。未求值表达式，没有把非字面默认值当成确定非零。字段表从固定源码的字面集合读取，[字段表结果](results/hit-fields.csv) 按角色、字段和攻击态去重，`other` 为含其他字段的状态数。没有模拟参数范围、按键、终点、完整时钟或战斗。候选仅用于决定下次先测哪些来源。

[各原因汇总](results/priority-all.csv) 依次按涉及状态数和图数降序。[组合汇总](results/estimates-all.csv) 先看进一步筛选的根候选，再看图候选和原始涉及范围。两张表保留不同分母，未把一张图折算成若干动作。
