# R19-E5：统一转换入口与分层覆盖报告

分支 `codex/r19-c-real-action`；main `ee001ba` 与 PR #2 草稿保持不变。本阶段**不新增动作数量**，
而是把已完成的共通能力（普通攻击、非攻击、动态表达式、变量控制器、运动、接触实例）汇总到
一份可审计的分层覆盖报告上，并按真实根因重新审计旧整人物转换路径的 2000 项缺口。

## 报告工具

`tools/R19E/coverage_report.py` 直接调用整人物转换入口 `combat.compile_character`（**不复制、不改写
其判定逻辑**），再对**每一条显式缺项**做一次且仅一次分层归类。报告同时写出触发归类的规则 id，
使分类可对照源文件复核。

**报告不隐藏、不过滤、不缩小统计范围**：2000 项显式缺项全部计入，四层缺项合计恰为 2000。

```
python tools/R19E/coverage_report.py --archive local-mugen/terry.zip --def-file Terry-KOF98.def \
  --output build/r19e-coverage-20261218/coverage.json \
  --verified tests/fixtures/combat-import/generated/{real,owned-a,owned-b,owned-c,owned-d}
```

## 分层覆盖报告（本轮实跑）

| 层 | 数量 | 含义 |
|---|---|---|
| 已成功解析的状态 | **260** | 源状态成功进入 IR（负数为全局路由，不计入） |
| 已成功生成配置的状态 | **0** | 整人物入口当前**一个动作也生成不出来**——见下方根因 |
| 已通过运行验证的动作 | **5** | real / owned-a / owned-b / owned-c / owned-d 的已验收动作 |
| 尚未闭合的依赖 | **525** | 缺项本身指向另一个状态/外部常量/派生链 |
| 原生系统适配项 | **32** | 需要既有 NewKOF 系统（角色常量、击飞/击退、投射物等）适配 |
| 仍需支持的全局控制器 | **0** | 全局路由缺项已并入「尚未闭合的依赖」层（其路由目标未编译） |
| 独立对象依赖 | **14** | Helper / ParentVar / DestroySelf / SelfState / TargetState 等对象语义 |
| 明确不支持的语义 | **1429** | 其余未映射的源语义，按根因分类 |

### 2000 项缺口的真实根因（与 R19-D 记录逐位一致）

| 指标 | 数量 |
|---|---|
| 显式缺项总数 | **2000** |
| 独立诊断根因组 | **205** |
| 重复发生次数 | **1655** |
| 上游后果（因他处未编译而连带失败） | **140** |
| 触发器解析问题 | **15** |

最大根因（按发生次数）：`state needs finite positive air durations; no invented hold duration`（35）、
`non-neutral transition at air termination needs explicit boundary translation`（9）、
`controller outside air duration`（11），以及 CMD 侧的重复命令名与未映射按键修饰。

**关键结论（与旧记录的差异所在）**：旧整人物转换路径当前**生成配置的状态数为 0**，
260 个已解析状态中 258 个处于「未接入路由」。因此「2000 项缺口」并不等于 2000 个独立机制，
真实可交付的依赖链是 205 组根因，其中：

* 约四分之三（1429 项）落在**明确不支持的语义**层，集中在空中物理（`physics = A`）、
  循环/无限 AIR、边界转换与 CMD 别名；
* 525 项是**上游后果**——目标状态未编译导致路由/派生/取消链连带失败；
* 32 项已有对应的既有 NewKOF 系统，只缺适配；
* 14 项属于独立对象语义（E-F 范围）。

**这 205 组根因中，本轮已由 E1/E4 关闭的机制**（接触实例、源速度、循环动作、指令终止）目前只在
`action_profile` / `combat_profile` 两条**按动作选择**的路径上生效；整人物入口尚未调用它们——
这是 E5 剩余的主体工作（统一转换注册表 + 整人物入口复用），本阶段**未完成**。

## 本轮实跑结果

| 验证 | 结果 |
|---|---|
| 累计 BattleCore Release | **4331/4331**，0 失败/跳过 |
| 全部 Python 导入器 | **219/219**，0 失败/跳过 |
| 整人物覆盖报告 | 2000 项显式缺项全部计入，四层缺项合计 = 2000，无过滤 |
| 旧审计数字复核 | 205 根因 / 1655 重复 / 140 上游 / 15 触发器解析问题，与 R19-D 记录一致 |

## 未闭合与阻塞

* **统一转换注册表未落地**：目前仍是 `action_profile`（非攻击静态路径）、`combat_profile`（攻击运行期路径）、
  `source_motion`（移动运行期路径）三条并列入口，控制器语义已在 lowering 层共用
  （`lower_expression` / `runtime_document` / 同一个原生 `SourceControllerProgram`），
  但**入口层的重复实现尚未合并**。这是 E5 的主体缺口。
* **整人物入口仍未复用已完成能力**：整人物转换路径还不会调用 E1 的运动模型与 E4 的接触实例，
  因此「已成功生成配置的状态」仍为 0。整人物多动作隔离配置本轮**未产出**。
* **报告未区分「已支持但未验证」与「已支持且已验证」**：当前只有运行期验证集合进入
  `runtimeVerifiedActions`；已支持但未跑实机的动作（如 E1 的循环移动在真实源 State 100 上）
  仍记在缺项层内，属保守口径，不虚报覆盖。

## 复现

```powershell
$env:PYTHONPATH='tools/MugenImporter'
python tools/R19E/coverage_report.py --archive local-mugen/terry.zip --def-file Terry-KOF98.def \
  --output build/r19e-coverage-20261218/coverage.json \
  --verified tests/fixtures/combat-import/generated/real tests/fixtures/combat-import/generated/owned-a \
             tests/fixtures/combat-import/generated/owned-b tests/fixtures/combat-import/generated/owned-c \
             tests/fixtures/combat-import/generated/owned-d
```
