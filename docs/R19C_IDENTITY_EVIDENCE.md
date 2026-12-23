# R19C I：开场身份谓词与生命周期取证

基线：`eaffc3cb8d4f7afca288c4324a3029ed99113d31`（含 `aa8792b`；未合并 D/E/F 修订）。
只新增 `tools/R19C_IdentityAudit/` 与本文件；未修改共享导入器、BattleCore、正式包或设置；原包只读，未上传/提取素材、未抄录角色名/作者名或源码表达式文本。探针与审计代码不硬编码任何真实角色姓名、作者名、状态号或变量槽。

## 1. 证据等级与实测

固定参考：Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`；校验 4 个公开源文件 blob SHA-1：`bytecode.go f8e6981c…b9f1`、`char.go 82c17cfd…e837`、`compiler.go d83faf93…0a58`、`system.go 3d1adce4…2029`。

| 等级 | 数量 | 内容 |
|---|---:|---|
| `native-function-measured` | 6 | 未改写的固定源 `StringPool`/`BytecodeValue`/`eq`/`ne` 在原创字符串、数字、未定义值上执行 |
| `static-source-anchor-plus-model` | 16 | 原创 Go 投影：p2name/authorname/name/displayname 来源、enemy vs p2 选择、多敌排序、重定向作用域、双席、缓存/回合/修改规则；比较调用原生 `eq/ne` |
| 完整引擎 / Godot / NewKOF 实机 | 0 | 未运行完整参考引擎或项目运行时 |

探针 `identity_probe.py`：**22/22 通过**（`failed=0`，`anchors=15/15`），证据 `identity_reference_evidence.json`。
测试 `test_identity_audit.py`：**9/9 通过**（含原包重算、通用槽流、身份契约门禁与脱敏）。

## 2. 身份谓词语义（固定源 + 原生比较实测）

### 2.1 名称/作者字段

- `name`：`gi().name`；`authorname`：`gi().author`；`displayname`：`gi().displayname`（独立字段）。
- 这些字段在角色加载 DEF `[Info]` 时读取一次（`char.go` 加载段）：`displayname` 缺失时回退为 `name`；`author` 缺失时为空字符串；同时保存小写副本 `nameLow/displaynameLow/authorLow`，但触发比较并不直接读这些副本，而是走字符串池小写。
- `p2name`：取 `c.p2()` 返回的敌方角色的 `gi().name`；若没有有效 P2 则压入 `Undefined`（不是空串）。`p2name` 不读 `displayname`，也不读 helper 的 `c.name`；player-type helper 与其根共享同一 `playerNo` 的 `gi()` 身份字段。
- `ModifyPlayer` 只提供 `displayname`、`lifebarname`、`helpername` 修改，没有 `name`/`author` 修改；`prepareNextRound` 清理 P2/目标缓存，不重写 `gi().name/author`。因此同一场对局中身份字段按席位/角色定义稳定，回合切换不重新读取 DEF。

### 2.2 字符串比较（原生函数实测）

固定源 `BytecodeExp.eq/ne`：

- 任一侧为字符串时，两侧必须都为字符串才可能相等；字符串比较使用小写化（`StringPool` 的 `ListLow`，由 `strings.ToLower` 生成），即 `=`/`!=` **大小写不敏感**（含非 ASCII 小写折叠，探针用合成 `Ä/ä` 验证）。
- 字符串与非字符串（数字/未定义）：`=` 为 false，`!=` 为 true。
- 缺失 P2 时 `p2name` 为 `Undefined`，因此 `p2name = "X"` 为 false、`p2name != "X"` 为 true。
- 缺失作者为 `""` 字符串，会与空字符串字面量比较为相等（探针已覆盖；这是 D4 必须显式处理的边界）。

### 2.3 选择规则：`p2name` 与 `enemy,authorname` 不是同一选择器

| 表达式/重定向 | 固定源规则 |
|---|---|
| `p2name` | `c.p2()` → `enemyNear(c, 0, p2list=true)`：收集所有 `isPlayerType()` 的敌方（含 player-type helper），排除 `disabled`、teamside<0 或同队、`standby`，且在 p2 列表中额外排除 `over_ko`；按 P2 距离排序：以 X 距离乘自身朝向，位于身后的敌人额外加 `30/localscl` 缓冲；若启用 Z 轴则用 Z 距离并乘权重；按绝对距离升序，距离相同按角色 `id` 升序；结果缓存于每名角色 `p2EnemyList`。 |
| `enemy` 重定向 | `c.enemy(n)`：按 `sys.chars` 的玩家槽位顺序遍历根角色（`e[0]`），只取 `isEnemyOf`（排除 disabled、teamside<0/同队、standby；**不**排除 `over_ko`）；不按距离排序、不包含 helper。`enemy,authorname` 默认 `n=0` 即槽位顺序第一个敌方根角色。 |
| `enemynear` 重定向 | 非 p2 列表的最近敌（`p2list=false`），只取根、不含 player-type helper、不套用身后 -30 缓冲。 |
| 重定向作用域 | `redirect,expr` 只把 `expr` 作为重定向目标求值；例如 `enemy,authorname` 取敌方作者，`enemy,p2name` 以 enemy 作为当前角色再求其 P2 名称，而 `enemy,life > 0 && var(n) = 1` 中 `var(n)` 仍是本地槽。 |

由此，多敌/换位/standby/over_ko/helper 情形下 `p2name` 与 `enemy,authorname` 可能指向不同对象；不能把二者当同一“对手身份”。`p2EnemyList` 在位置变化、`enemyNearChanged`（standby/over_ko/disabled 标志改变、PosSet、角色加入/移除等）及 `prepareNextRound` 时清空；`enemyNear` 的排序以角色 `id` 处理平局。

## 3. 真实原包审计（只读派生元数据）

工具 `identity_audit.py` 用共享表达式解析器（只读导入）对 DEF 选中的 10 个源文件做真实 AST 扫描，共 2824 个控制器，输出只有元数据（无名称/字符串字面量/表达式文本）：

| 指标 | 数值 |
|---|---:|
| 含身份谓词触发的控制器 | 85 |
| 身份谓词 AST 站点 | 192 |
| 符号计数 | `authorname` 78、`p2name` 67、`name` 43、`p4name` 4 |
| 作用域计数 | 本地 79、重定向 113 |
| 身份触发组内字符串字面量（仅计数） | 223 |
| 通用“身份触发 + 变量写”候选控制器 | 4（写槽 5、36、37、39） |
| 候选槽 39 的写点 | `common_kof.cns:4019`，状态 5900，VarSet |
| 槽 39 本地读 / 重定向读 / 全局消费者 | 2 / 16 / 1 |
| 槽 39 本地读状态 | -2、5900 |
| 槽 39 重定向作用域 | `enemy(0)` 8 次、`enemy(1)` 8 次（均在状态 -2） |
| 槽 39 唯一全局消费者 | `Terry-2-3.cns:42`，状态 -2，LifeSet，trigger1 本地读 |

### 3.1 开场控制器的身份条件结构

F 已定位的第 4019 行控制器由本审计按真实 AST 复核：其身份触发组为 `trigger2` 与 `trigger3`，每组各含 1 个本地 `p2name` 与 1 个 `enemy` 重定向下的 `authorname`，共 4 个字符串字面量；控制器写入本地 `var(39)=1`。结合固定源字段规则，这 4 个身份条件要求当前 P2 名称与 `Enemy(0)` 的作者分别匹配（大小写不敏感）；`p2name` 取最近 P2，`enemy,authorname` 取槽位顺序首个敌方根，两者在多敌或换边/helper 场景下需分别求值。审计代码没有把控制器行号、状态号、槽号或身份字符串写死。

### 3.2 `var(39)` 本地写/敌方读时序与全局 -2 依赖

- 槽 39 的写点仅在上述候选控制器（`common_kof.cns:4019`，状态 5900）内；写入条件包含身份触发组，因此身份解析失败/缺失会直接决定该槽是否置 1。
- 本地读共 2 处：控制器自身的 guard 触发，以及全局 `-2` 的 `LifeSet` 触发（`Terry-2-3.cns:42`）。全局 `-2` 的读取是**本地槽**读取；固定源 `actionRun` 顺序为 -4/-3/-2/-1/缓冲切换/当前状态，所以同一 tick 内 -2 先于当前状态 5900 运行：写成立当 tick 的 -2 仍读旧值，后续 tick 才看到 1（且需状态 5900 或全局逻辑不再清除）。
- 另外 16 处读取是 `Enemy(0),var(39)` 与 `Enemy(1),var(39)` 的重定向读取，位于全局 `-2` 的其他控制器，读取的是**对手槽**；它们依赖对手席位何时写入、席位执行顺序与对手自身条件，不与本地标志同槽，不能互相替代。
- 因此 D4 的依赖不仅是 `p2name/authorname` 解析，还包括：本地/敌方变量槽区分、全局 -2 控制器执行顺序与 LifeSet 条件执行、以及写入源状态控制器的触发时序。

## 4. 可复用身份数据接口建议（供 D4 实装，不在本任务改共享运行时）

### 4.1 类型建议

```text
IdentityRecord {
  seat: int                  # 0-based 玩家席位，唯一
  characterKey: str          # 稳定角色定义键（非显示名）
  name: str                  # DEF [Info] Name（必需、非空；保留原值）
  author: str | None         # DEF [Info] Author；None 表示源中缺失
  displayName: str           # 缺省回退为 name
  source: { member?: str, definitionSha256: str }  # 溯源；不得含绝对路径
}
IdentityTable { schemaVersion: 1, records: IdentityRecord[] }

# 求值接口（喂给表达式运行期）
resolveName(actorSeat, symbol in {name, p2name, p1name..p8name}) -> Result[str | Undefined]
resolveAuthor(actorSeat, redirectTarget) -> Result[str | Undefined]
resolveDisplayName(actorSeat) -> str
compareIdentity(op in {=, !=}, leftValue: str|number|Undefined, rightValue: str|number) -> bool
selectP2(actorSeat) / selectEnemy(actorSeat, index) -> Result[seat | Undefined]
```

- 名称比较统一走一个 `stringEqualFold`（与固定源一致：两侧都必须是字符串；大小写不敏感；缺失/未定义不参与字符串相等）。
- 选择器分离：`p2name` 走最近 P2 规则（含 p2 缓存/排序/player-type helper）；`enemy,authorname` 走槽位顺序的根敌方规则。接口必须暴露 `selectP2` 与 `selectEnemy(index)` 两种结果，不能只给一个 `opponent()`。
- 重定向求值必须按 AST 作用域传递目标角色：`redirect,target` 只改变第二参数；`enemy,p2name` 以 enemy 为当前角色再求其 P2。
- 生命周期钩子：角色加载时只构建一次 `IdentityRecord`；回合重置清 P2 缓存；位置/standby/over_ko 变化使 P2 缓存失效；`ModifyPlayer` 仅更新 `displayName/lifeBannerName/helperName`，不改 `name/author`。

### 4.2 缺失/歧义门禁（已提供 `validate_identity_table` 与测试）

| 情形 | 门禁结果 |
|---|---|
| 身份表缺失/为空 | `missing-identity-table` 拒绝 |
| 同一 seat 出现多条记录 | `duplicate-seat-ambiguous` 拒绝 |
| `characterKey` 或 `name` 缺失/空 | `missing-character-key` / `missing-name` 拒绝 |
| `name` 首尾空白异常 | `ambiguous-name-whitespace` 拒绝（保留原始匹配前需显式规范化策略） |
| 源中缺 `author` 且求值 `authorname` | `missing-author-for-predicate` 拒绝；若经策略显式允许复现源引擎空串语义，则需记录 `authorPresent=false` 并走专门的空串兼容路径，不能静默当作正常作者 |
| 缺定义溯源（`definitionSha256`） | `missing-definition-provenance` 拒绝 |
| 多敌/换边时无位置、teamside、standby/over_ko 状态导致 P2 不唯一 | 运行期返回歧义诊断并拒绝该帧条件求值，不静默退化为槽位 0 或任意对手 |

## 5. 尚需证据（D4 前必须补齐）

1. NewKOF BattleCore 中 seat/teamside/standby/over_ko、player-type helper 与角色定义加载的真实数据映射；不得假设与固定源同构。
2. 多敌/双打/换人模式的槽位顺序、P2 最近排序（含 Z 轴与身后缓冲）、平局规则与缓存失效时机；当前探针为原创模型投影，未在完整引擎实跑。
3. 源 DEF `[Info]` 本地化覆写/语言选择、`displayname` 默认回退、缺失作者的空串兼容策略；以及身份表如何脱敏保存、不把私有角色名/作者写入公开包。
4. `p1name/p3name..p8name` 的 partner/enemyNear 映射在当前游戏模式下的完整实现；当前审计仅证实原包出现 `p2name`、`p4name` 与 `authorname`/`name`。
5. 字符串大小写折叠与编码一致性（Go `strings.ToLower` 与 C# `ToLowerInvariant` 等差异）以及字符串池在重定向/状态 owner 下的取值归属。
6. 槽 39 类“身份写标志 + 全局 -2 读”的真实执行时序验证：状态控制器与全局 -2 同 tick/跨席顺序、变量槽归属与清零点、LifeSet 的触发条件与写值路径。
7. 完整引擎/实机验证：本任务未运行完整参考引擎、Godot 或 NewKOF，仅完成固定源原生比较实测 + 静态锚点/模型投影 + 真实源只读 AST 元数据。

## 6. 复现

```sh
python tools/R19C_IdentityAudit/identity_probe.py --source <pinned-root> --go <go> --out tools/R19C_IdentityAudit/identity_reference_evidence.json
python tools/R19C_IdentityAudit/identity_audit.py --archive <authorized-terry.zip> --out tools/R19C_IdentityAudit/identity_corpus_evidence.json
python -m unittest discover -s tools/R19C_IdentityAudit -p 'test_*.py'
```

以上产物均不含本机绝对路径、原包素材或字符名/作者名字面值。

## 独立整合复审口径

本轮未重新读取历史原包；变量写作用域的 redirectid 只保留整数 ID，动态表达式记作 dynamic，不再回显其中的身份文本。非整数 var 索引不转换成已证明的整数槽，也不会中断审计。未知运行时对象及跨席全局执行仍待独立闭环。
独立云端复跑：10/11 通过，1 项授权私有数据门禁跳过，0 失败/异常。22 固定源探针案例：6 原生函数 / 16 静态锚点模型；15 锚点。 仅使用固定公开参考源及仓库原创夹具；不等于完整参考引擎或 NewKOF 实机运行。
