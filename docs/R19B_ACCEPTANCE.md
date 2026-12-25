# R19-B：表达式与依赖中间表示

本阶段在 `codex/r19-b-real-import` 将 R19-A 与 R18-F 合并；main 仍为 `80861b3`，不含 R18-P2。复用已有 worktree 和授权素材，原工作区、正式安装、键位及隐藏名册不变。

新增 `expressions.py`：有预算限制的惰性源码 AST，支持布尔/比较/区间、括号和运算优先级、变量读取、基础函数与旧式 AnimElem 子句。离线求值区分源整数除法与单精度浮点运算；源赋值和重定向保留在 AST，不能由这个纯求值器执行。条件组的短路与普通表达式不同，不能把 IfElse 当 Cond，也不能以缺失变量等于零。

语义依据为 [Elecbyte CNS 文档镜像](https://network.mugenguild.com/justnopoint/1.1docs/cns.html)：按该文档校正整数除法、运算符结合、触发器组和旧式 AnimElem 语法。未支持语法产生带位置的解析问题，不直接执行源脚本。

新增 `source_ir.py`：保留重复键、全部命令定义/修饰符、StateDef、控制器顺序与源位置、persistent/ignorehitpause 原值、全局状态、静态状态依赖和原 AIR 循环/无限时长。它是保真中间表示，`runtimeComplete` 始终 false，不把读懂文本冒充运行支持。CLI 的 `--emit-source-ir` 将原文相关 IR 留在私有输出。

真实授权 Terry ZIP 重新审计：263 个 StateDef、2821 个控制器、88 个命令定义；触发条件尚有 15 个解析问题。旧转换仍为 0 招、2000 条缺项。按诊断机制分组为 **205 组根因、1655 次重复、140 条上游后果**；这些是诊断分组，不等于证明引擎只缺 205 个独立机制。原始报告和 IR 位于 `build/r19bc-20261218/r19b-source-audit/`，公开仅含[摘要和指纹](r19b/source-audit-summary.json)。

同步基线累计核心实跑 **4256/4256**，0 失败/跳过；编译保留既有 CS8600、xUnit2029 警告。Python 原工具、R19-A 及新增解析专项完整实跑 **183/183**，0 跳过；其中新表达式/IR 15 项。必须用 `NEWKOF_TERRY_AUDIT` 指向原授权素材根目录；首次未设置时 41 项跳过的日志保留，不把跳过视作通过。

Astra 独立复核后补充三个数值/触发器回归：混合整数/浮点在运算前进行单精度提升，Abs 保持原数值类型，非连续编号的触发器组明确拒绝。新增用例先失败、修正后表达式 15 项和 IR 3 项通过。真实源重审仍为 15 个解析问题、2000 条旧转换缺项；未把这些修正写成真实攻击招式已导入。最新私有 IR 为 `r19b-reviewed-source-audit`，摘要指纹已更新。

本阶段只交付解析和报告能力，不声称完整自动导入任何攻击招式。R19-C 将以用户同意的非攻击动作先完成明确测试域内的真实链路，攻击、AI、Helper 和全局机制仍单独报告覆盖范围。

```powershell
$env:PYTHONPATH='tools/MugenImporter'
$env:NEWKOF_TERRY_AUDIT='<授权素材根目录>'
python -m unittest discover -s tools/MugenImporter/tests -p 'test_*.py'
python -m mugen_importer.combat --archive <授权.zip> --def-file <人物.def> --policy <公共规则.json> --fighter-id Audit --visual-id audit --output <新目录> --emit-source-ir
```
