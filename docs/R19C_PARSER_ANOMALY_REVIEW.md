# R19-C 任务 B：5 个条件解析异常专项核实与独立夹具（严格验证版）

> Baseline audit at 26396fc. For the corrected native-bit oracle, current test results and execution limits see [the follow-up](R19C_HITDEFATTR_LITERAL.md).

本轮只做只读核实与新增独立夹具/测试/审查报告；**未修改共享解析器（`tools/MugenImporter/mugen_importer/expressions.py`、`source_ir.py`）**，也未改动既有测试、门禁阈值或断言。本报告去除原包逐字源码片段，只保留源文件、物理行号、语法结构与参考行为。

- 复核对象：授权 Terry ZIP，SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`，DEF `Terry-KOF98.def`。
- 覆盖数据来源：`docs/r19f59c4c2/source-progress-varrandom.json` 中 `parseIssueSites = 5`，对应 `blockerCategories.parser = 5`、诊断组 `7709a57b8b21abb1`（`field=condition`, `occurrences=5`, `sourceOwners=[-1,30100]`）；`docs/R19F59C4C2_NATIVE_RUNTIME.md` 说明剩余缺口为原生属性列表/重定向语法。
- 复跑：在当前基线工作区以同一 ZIP 执行 `compare_whole_coverage.py` 后 `build_ir` 输出恰为以下 5 个 `parseIssues`，与覆盖报告一一对应。

## 1. 五个异常站点（物理 CR/LF 行号）

文件均位于原包目录 `B1.5泰利（98版）/` 下。行号按物理 CR/LF 行边界（不是 Python `str.splitlines()`，后者会把遗留高位字节拆成额外行）。

| # | 源文件 | 控制器起始行 | 首个失败触发行 | 控制器角色 | 语法结构（抽象描述，非原文摘录） | 当前解析器结果 |
|---|---|---:|---:|---|---|---|
| 1 | `Terry.cmd` | 2352 | 2369 `trigger1` | State -1 冲刺入口 | 重定向前缀 + `!` + 比较 + 状态掩码 `SCA` + 9 个逗号分隔攻击类型 token | `ExpressionError: unconsumed expression token: ,` |
| 2 | `Terry.cmd` | 2577 | 2590 `triggerall` | State -1 跳跃入口 | 重定向前缀（无否定）+ 状态掩码 `SC` + 3 个投技类 token | 同上 |
| 3 | `Terry.cmd` | 2607 | 2620 `trigger2`（另 2629 `trigger4` 同构） | State -1 防御入口 | 重定向前缀 + `!` + 小写关键字 + 状态掩码 `SCA` + 3 个投技类 token | 同上；同一控制器内有 2 条失败触发行 |
| 4 | `Terry.cns` | 2832 | 2835 `trigger2` | State 30100 VarSet | 重定向前缀 + `!` + 无空格逗号列表 + 状态掩码 `A` + 3 个近身 token | 同上 |
| 5 | `Terry.cns` | 2841 | 2844 `trigger1` | State 30100 VarSet | 重定向前缀（无否定）+ 无空格逗号列表 + 状态掩码 `A` + 3 个近身 token | 同上 |

补充事实：

- 5 个站点共 6 条失败触发行（站点 3 的 `trigger2`、`trigger4` 同构）；覆盖报告按控制器计 5 个站点，`source_ir.py:70` 将异常记在控制器起始行。
- 5 条语法本质相同：`[!] <敌方重定向>, hitdefattr (=|!=) <状态掩码> [, <攻击 token>...]`，其中掩码为逗号分隔字面量（2~10 个 token）。大小写、空格、token 数不同不改变类别。
- 站点 1 是 `SCA` + 9 个攻击类型；站点 2/3 是 `SC`/`SCA` + 3 个投技类 token；站点 4/5 是空中 `A` + 3 个近身攻击 token。

### 当前解析器为什么失败

`tools/MugenImporter/mugen_importer/expressions.py`：

- 第 110 行把敌方重定向后的逗号解析为重定向，重定向目标只按优先级 13 解析一个原子符号。
- 第 125–127 行把顶层逗号一律当作重定向运算符：`left, right` → `redirect` 节点。
- 比较运算符右侧按普通表达式解析，没有属性掩码列表语法；因此掩码首 token 之后的逗号被顶层重定向吞掉：
  - **2 token 列表不会报错，而是被静默误解析成 `redirect(binary(=, hitdefattr, <state>), <first-attack>)`**（语义错误，已用控制夹具固定）；
  - 3 个及以上 token 时顶层重定向只能再吞一个逗号，剩余逗号触发第 128 行 `unconsumed expression token: ,`，正是 5 个站点的异常消息。
- `trigger_expression`（第 217–232 行）按行顺序解析触发组，遇到首个失败即抛出；因此站点 3 的 `trigger4` 失败不会单独出现在 `parseIssues` 里，但独立逐行扫描可确认它同样失败。

## 2. 参考引擎行为（固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，公开源码）

- `src/compiler.go:3020` `case "hitdefattr":`：
  - 识别 `=` 或 `!=` 后调用 `parseAttrComparison`（`compiler.go:1506`）。
  - 若右值不是属性字面量，可退化为运行期字符串表达式（`isAttrLiteral`，`compiler.go:905`）；CNS 旧模式对畸形写法有容错（`compiler.go:3039-3046`，缺 `=`/`!=` 时告警并按 `false` 处理）。
- `src/compiler.go:734` `attrMask` 与 `compiler.go:829` `trgAttr`：
  - 逗号分隔；第一段由 `S`/`C`/`A`（大小写不敏感）字符组成并合成 state-type 掩码；后续每段是 `NA,NT,NP,SA,ST,SP,HA,HT,HP,AA,AT,AP`，以及简写 `N`（NA|NT|NP）、`S`（SA|ST|SP）、`H`/`A`（HA|HT|HP）；`trgAttr` 在无需继续求值时保留已解析后缀前缀。
- `src/char.go:5844` `Char.hitDefAttr(attr)`：仅当被求值角色的 `moveType == A` 且 `hitdef.testAttr(attr)` 为真时返回真。
- `src/char.go:1102` `HitDef.testAttr(attr)`：`attr &= hd.attr` 后，要求 state-type 位与非 state-type 位**分别至少有一位重合**。
- `!=` 与前置 `!` 对结果取反；敌方重定向前缀先在目标角色上求值（读取对手的 `moveType` 与 `HitDef` 属性），不是读取自身。
- 单 token 字面量与带引号字符串当前 Python 解析器已可解析为普通比较/字符串右值，说明缺口专门在未加引号的逗号属性列表。

## 3. 原创最小夹具与严格预期

目录：`tests/fixtures/r19c-parser-anomalies/`（全部为原创最小内容，不含原包文本或素材）：

| 夹具 | 对应站点/语法结构 | 触发行 | 参考语义预期 |
|---|---|---:|---|
| `case-01-dash-full-mask.cns` | 站点 1：`SCA` + 9 攻击 token，`!` + 重定向 | 5 | 仅当重定向目标的 `moveType=A` 且 HitDef 的 state 位属 `SCA`、攻击位命中 9 token 之一时为真，再取反；`AA/AP` 等未列入 token 不命中 |
| `case-02-jump-short-mask.cns` | 站点 2：`SC` + 3 投技 token，无否定 | 5 | 仅站立/下蹲的投技类命中；空中 `A` 或普通 `NA` 不命中 |
| `case-03-guard-two-trigger.cns` | 站点 3：`SCA` + 3 投技 token，`!`，同控制器两触发行 | 6、8 | 两条触发行都必须解析为同一严格 AST 并满足同一真值表 |
| `case-04-object-varset-negated.cns` | 站点 4：`A` + 3 近身 token，无空格，`!` | 4 | 仅空中状态且攻击命中近身 token 时命题为真，`!` 后取反 |
| `case-05-object-varset-positive.cns` | 站点 5：`A` + 3 近身 token，无空格，无否定 | 4 | 同站点 4 掩码，非否定；重定向作用于对手 |
| `control-02-two-token-misparse.cns`（控制组） | 2 token 静默误解析回归控制 | 4 | 必须解析为 `SC` + `NA` 的严格比较而非 `redirect` 节点 |

`expected.json` 为每个夹具给出：控制器/触发行号、`redirectIndex`、**完整 `expectedCanonicalAst`**（`kind=hitdefattr-compare`、`operator`、`negated`、`redirect.call/argument`、`stateFlags/stateBits`、`attackTokens/attackBits`）、以及带 `self` / `enemy` 双上下文的结构化真值表（含至少一条对重定向敏感的样例行）。

严格验证器 `tools/R19C_ParserAnomalies/test_parser_anomalies.py`：

- 通过 `canonicalize_shared()` 只接受完整参考 AST：顶层可有 `!` 一元节点，比较节点只能是 `=`/`!=`，左值必须是 `hitdefattr` 符号或仅允许 `enemynear(var(<整数字面量>))` 的重定向，右值必须严格解析为合法掩码文本（拒绝未知 token、拒绝任意 `binary`/`group`/`redirect` 形状）。
- 运行语义用同一规范 AST 在 `self`/`enemy` 双上下文上求值，并断言每个重定向夹具至少有一条真值表行在忽略重定向时结果相反。
- 共享解析器的 6 项严格检查（5 个主夹具 + 控制夹具）全部标记 `@unittest.expectedFailure`：**当前结果是 6 个 expected failure，不是“通过”**；当前因 `unconsumed expression token: ,`（主夹具）或 `expected HitDefAttr comparison, got 'redirect'`（控制夹具）失败。修复后 expected failure 会自动变成 unexpected success，迫使后续把验证器升级为普通门禁。
- **本研究夹具只能作为 Codex 修复的验收证据，不能视为共享解析器已经修复**。

独立验证入口（只读调用共享解析器，不修改它）：

```sh
python -X utf8 -m unittest discover -s tools/R19C_ParserAnomalies -p 'test_*.py' -v
```

本机 Windows 实跑：`Ran 12 tests in 0.039s`，`OK (expected failures=6)` —— 6 项夹具契约/参考语义测试通过，6 项共享解析器严格测试为预期失败（5 个 `unconsumed expression token: ,` + 1 个控制组 `redirect` 误解析）。

## 4. 修复建议（只给建议，本轮不改共享解析器）

1. 在 `expressions.py` 的比较运算解析处，对左值是 `hitdefattr`（包括经重定向包装后的左值）且运算符为 `=`/`!=` 的情形，优先尝试读取属性掩码字面量：首段 `[SCA]+`（忽略大小写），其后重复 `, <攻击属性 token>`，token 限于参考 `trgAttr` 集合；只有该比较右值位置消耗逗号，避免与顶层重定向逗号冲突。
2. 为掩码生成完整、结构化的 AST，确保 `redirect` 目标、整体 `!`/`!=` 取反、state 位与 attack token 完整保留；同时修正 2-token 被误解析为 `redirect` 的问题，使 `test_parser_anomalies.py` 中 6 项 expected failure 变成 unexpected success 后移除标记。
3. 保留单 token、引号字符串以及运行期字符串表达式路径；CNS 容错告警参照参考引擎，但不要静默接受错误掩码。
4. 回归门禁：5 个 primary 夹具 + 控制夹具 + 现有 `tools/MugenImporter/tests` 全套；再用授权原包复跑 `source_progress.py`，验证 `parseIssueSites` 从 5 下降且剩余解析组无异常变化（本轮未修改共享解析器，因此未声称已下降）。
