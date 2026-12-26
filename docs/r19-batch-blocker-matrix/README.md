# R19 D　五角色自动导入闭合核查

通用分支 `codex/r19-c-real-action` 的 E20 `4e3d684e58e17c00830f6599ea54c7892ab9f1e8`。审计分支 `audit/r19-batch-blocker-matrix`。

**14 行均完成编译测量，14 行均为 incomplete。** standard 5/5、ordered 5/5、neutral 4/4 指获得有效回执的比例。整人链接、运行时已验证、发布验收均为 0。无手工角色、招式、特效、音效映射或预制角色文件计入覆盖。详见 [14 行实测 CSV](matrix.csv)。

## 自动状态数

按 `phaseCoverage` 的根状态 / 对象状态分别计数，同一身份内按源状态号去重。四列对应 parsed、locallyGenerated、dependencyClosed、finalLinked。各角色在所有适用模式的四列相同，故每人只列一次。最后一列按 standard / ordered / neutral 列出诊断条数。

|角色|解析|本地生成|依赖闭合|最终链接|诊断数|
|---|---:|---:|---:|---:|---:|
|特瑞 Terry98|228 / 30|0 / 1|0 / 0|0 / 0|1084 / 1455 / 1082|
|假零 CloneZero2000|121 / 7|0 / 0|0 / 0|0 / 0|451 / 671 / 451|
|草薙京 KyoOrochiType|107 / 9|0 / 0|0 / 0|0 / 0|379 / 535 / —|
|卢卡尔 Rugal2002|196 / 16|0 / 0|0 / 0|0 / 0|861 / 1238 / 861|
|古利查力度 Krizalid|142 / 8|0 / 0|0 / 0|0 / 0|334 / 594 / 334|

按 standard 跨五包合计解析 794 / 70，59 个对象组件中 0 个闭合。特瑞的 187 是唯一局部产物。它与 185、186 同组，两个创建位点尚未转换，三个程序均未安装。三次观察到的是同一份局部产物。工具还核对归档门禁后的 installedInFighter、实际 moves、commands、sourceNeutral 和对象计划，均无安装结果。

## 每个角色首先卡在哪里

以注册表返回的诊断顺序为准。`firstGap` 取第一条诊断，`firstRoot` 取第一条带 state 的诊断，`dependencyOwner` 取第一条 field 为 dependency 的诊断。三者范围不同，均为静态编译证据，不能推断真实对战中首次执行的顺序。另列 DEF 缺件，因为 [归档门禁](../../tools/MugenImporter/mugen_importer/combat.py) 在编译后追加诊断并撤销链接。

|角色|DEF 缺件|首条诊断|standard 和 ordered 首个失败依赖|neutral 首个失败依赖|
|---|---|---|---|---|
|特瑞|未报缺件|对象控制器字段重复|181 → 对象 185 已定义，创建位点未转换|12 → 原生适配会遮蔽源 0|
|假零|未报缺件|对象出生时调色板选择与重映射待证|800 → ChangeState 动态目标未解析|10 → 原生适配会遮蔽源 0|
|草薙京|stcommon|对象出生时调色板选择与重映射待证|52 → 源 0 缺失|不适用|
|卢卡尔|未报缺件|条件表达式有未消费的词元|191 → 对象 20000 已定义，创建位点未转换|1 → 原生适配会遮蔽源 0|
|古利查力度|stcommon|条件表达式有未消费的词元|40 → 源 50 缺失|40 → 源 50 缺失|

|角色|standard 首个带状态号的障碍|ordered 首个带状态号的障碍|neutral 的源 0 障碍|
|---|---|---|---|
|特瑞|0 继承动画时钟未证|3050 触发条件依赖对象|未证明同一席位 -2 对 var(10) 无条件初始化|
|假零|0 继承动画时钟未证|2100 触发组超限|版本与坐标前提未证|
|草薙京|10 无字面 CMD 路由|3000 变量条件未映射|原包无 0，排除|
|卢卡尔|0 继承动画时钟未证|3000 触发组超限|版本与坐标前提未证|
|古利查力度|0 继承动画时钟未证|800 变量条件未映射|版本与坐标前提未证|

## 最小共同能力与边界

**转换器。** 五包均有 State -2 中目标为单一整数字面量的 ChangeState 被标为未转换全局控制器。用文件与行号在内存中回连 IR 和对应诊断，只计同一位点。按上表顺序，命中位点为 4、2、2、1、4，其中目标已解析为根状态的位点为 4、2、2、1、0。一次 standard 共 13 个位点，9 个可找到根目标。可先实现这一窄类全局跳转的依赖登记和目标校验，明确区分目标存在、缺失与未闭合。它是五包共同命中的最小候选之一。动态目标、对象创建和输入竞争仍各有门禁，无法据此预报新增链接数。

**素材。** 两个 stcommon 缺件必须按授权来源核实。仅凭 DEF 引用不能断言补件必然含有 0 或 50。未借用引擎公共文件。CSV 的 unresolvedActions 是组件内不能唯一绑定到可用 Action 的状态数，incompleteRefs 是组件内引用未齐的动画数之和，跨组件可能重复。两者都不能直接算作缺文件。另对对象动画表逐帧检查，SFF 读取异常单列，仅在成功读取后统计缺失和歧义引用。
按表序，注册表对象动画中找不到精灵的帧次为 1、12、9、6、2，读取异常与歧义均为 0。此处仅统计已收录动画的帧次，未覆盖整个角色的资源清单，也不代表不同缺失精灵数。

**运行时。** 所有组合都停在链接前。Core 和 Windows 的已验证状态均为 0，本次未运行对战。后续验证需覆盖 -3/-2/-1 调度顺序、变量可见性、暂停及跳转后的同帧执行。未将缺少运行证据归作运行时故障。

## 复跑与校验

使用含上述 E20 提交的 Git 工作树及 Python 3.11+。在仓库根目录把五个占位路径替换为授权 ZIP 的本机路径，顺序任意。默认重新编译并比对已提交的 CSV。追加 `--output build/new-matrix.csv` 可写入已存在目录下的新文件，拒绝覆盖。

```sh
python -B tools/R19E/batch_blocker_matrix.py --archives 1.zip 2.zip 3.zip 4.zip 5.zip
```

- [工具](../../tools/R19E/batch_blocker_matrix.py) 从 E20 提交读取 [standard](../r19-e20-five-case/standard-receipt.json)、[ordered](../r19-e20-five-case/ordered-receipt.json)、[neutral](../r19-e20-five-case/neutral-receipt.json) 的输入指纹和对照值。检查整包 SHA-256、唯一 DEF、成员 CRC，另对四个 R17 包比对成员清单。仅在内存处理，不解压、不写私有清单。
- 使用 generic-import 策略、顶层 native-combat 参数及去掉手工映射的绑定。standard 允许 S/C/A，原生终点表为空，对象域版本 2。ordered 仅增加 E3。neutral 独立采用 S、Standing 终点与源 0，要求原包恰有一个 0，禁止补造。每行核对策略和域的 SHA-256。
- 运行与 [批量入口](../../tools/R19E/batch_import_audit.py) 相同的 archive_inputs、compile_character、apply_archive_gaps、measure。四阶段列取自本次实测，逐行比对 E20 全部 measure 字段。另用原批量入口交叉验证，三组 cases、totals 和 commonGapLayers 均一致。私有清单含路径，摘要不用于跨机比较。编译器按相对文件名排序、CRLF 转 LF 后匹配 E20 的 `9c55ae093221f85ec082b4bc0dcaab2900030176bcc75c432ddcc83b0c5dc588`。
- 任一包缺失、指纹不符、模式缺行、结果漂移或诊断不在白名单时退出失败，不发布部分结果。CSV 只含固定标识、诊断代码与数字。下列测试无需原包，只验证记录、策略与审计规则，不能替代五包复跑。

```sh
python -B tools/R19E/test_batch_blocker_matrix.py
python -B tools/MugenImporter/tests/test_batch_import_audit.py
```
