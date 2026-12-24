# R19C L：真实 State 0 的 Turn 条件与调用时序

基线：`747d4ebc90cdfe041d39761b10299df5ae6a6a62`（独立分支 `codex/r19e-l-state0-turn-audit`）。只新增 `tools/R19C_State0TurnAudit/` 与本文件；未修改共享导入器、BattleCore、CI、main 或 PR #2，未上传原包或素材。

- 固定公开参考引擎：Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`（5 个源文件 blob SHA-1 校验通过，26 个源码锚点全部通过）
- 探针：`tools/R19C_State0TurnAudit/turn_reference_probe.py`
- 语料审计：`tools/R19C_State0TurnAudit/state0_turn_audit.py`
- 测试：`tools/R19C_State0TurnAudit/test_state0_turn_audit.py`
- 证据：`turn_reference_evidence.json`、`state0_turn_corpus_evidence.json`
- 原创回归夹具：`fixtures/state0_turn_fixture.cns`、`fixtures/timing_cases.json`（23 个场景）

## 1. 证据等级（严格区分）

| 等级 | 范围 | 说明 |
|---|---|---|
| `native-function-measured` | 5 组原生化用例 | 直接从固定源抽取未改写 Go 函数体执行：`Char.ctrl`（16 行）、`Char.rdDistX/distX` + `BytecodeExp.lt`（9 行）、`Char.shouldFaceP2`（13 行）、`Char.autoTurn`（10 行）、`Char.setFacing` + `turn.Run`（4+1 行）；最小宿主仅提供 `System`/`Char` 字段和 `p2()` 指针。 |
| `static-source-anchor-plus-model` | 23 个时序场景 + TeamMode 比较分支 | 按固定源锚点建立 tick 调度模型（`commandUpdate`、`actionRun`、`changeStateEx`、`stepRoundState`）；不是完整引擎实测。 |
| 完整引擎 / BattleCore 实跑 | 未执行（`fullEngineRun.performed=false`） | 完整引擎需要 CGO + SDL2/Vulkan 与显示环境；本机无 C 编译器/SDL2-Vulkan 显示且无对应 pin 预编译二进制。未声称完整引擎实测。 |

原包只读：`state0_turn_audit.py` 在内存读取授权 ZIP，校验 SHA-256 `29920333…ff4698`，只输出脱敏派生元数据（符号条件、计数、槽号、状态/行号；所有命令/其他字符串统一为 `<str>`，不输出源码文本、角色名/作者名、命令名、素材或绝对路径）。

## 2. 固定源语义与原生实测结果

### 2.1 `ctrl` 触发与 raw `SCF_ctrl` 的两层含义

- `ctrl` 触发 = `Char.ctrl()`（`char.go`）：`SCF_ctrl && !SCF_standby && !SCF_dizzy && !SCF_guardbreak`。原生化 16 组真值表仅 1 组为 true；任一 `standby/dizzy/guardbreak` 均使其为 false。
- `commandUpdate`/`changeStateEx` 的自动转向门控使用 **raw `c.scf(SCF_ctrl)`**（不是 `ctrl()`）；因此 `SCF_ctrl=true` 但 `dizzy=true` 时自动转向仍可执行，而 State 0 Turn 的 `ctrl=0` 条件为 true。

### 2.2 `P2Dist X` 与 `< 0` 比较（原生）

固定源：`P2Dist X` → `rdDistX(c.p2(), oc)` → `facing * distX`，`p2()` 为空返回 `Undefined`。原生结果：

| 输入 | 结果 |
|---|---|
| P2 缺失 | `Undefined`（`ToF=0`, `ToI=0`），`P2Dist X < 0` = **false**（`BytecodeExp.lt`：`Undefined` 与整型 0 走 `ToI()` 分支，`0 < 0` false） |
| 面向 +，对手 x=+100 | `+100`，`<0` false |
| 面向 −，对手 x=+100 | `−100`（对手在身后），`<0` true |
| 同坐标 x 相等 | `0`，`<0` false |
| 差值 0.00005 | 吸附为 `0`（`Abs(dist)<0.0001`） |
| 自身 localscl=2、对手 x=100 | `50`（除以 `oc.localscl`） |
| 旧版本（ikemenver 0 & mugenver[0]≠1）100.9 / −100.9 | 截断为 `100` / `−100` |
| 新版本（mugenver[0]=1）100.9 | 保留 `100.9` |

### 2.3 `shouldFaceP2` / `autoTurn`（原生）

- `shouldFaceP2`：`p2()` 为空时回退 `p2EnemyBackup`（`sys.playerID`）；目标带 `ASF_noturntarget` 时返回 false；`distX = facing*(opp.x-self.x)`（`rdDistX`）；仅 `distX<0` 为 true；`zEnabled` 时同 X 追加 tie-break：`(rdDistZ<0) == (pos[0]*facing>0)`（实测同 X、selfX=10、p2Z=-5 为 true；p2Z=+5 false；selfX=0、p2Z=+5 也 true）。
- `autoTurn` 守卫：`helperIndex==0 && !ASF_noautoturn && sys.stage.autoturn && shouldFaceP2()`；成立时 `ST_S` 且 `animNo!=5` → `changeAnim(5)`、`ST_C` 且 `animNo!=6` → `changeAnim(6)`、`ST_A` 不改动画，随后翻转 `facing` 与 `vel[0]`。实测 helper、noautoturn、stage.autoturn=false、P2 noturntarget、P2 在正面均阻止；P2 缺失但有 backup 在身后时仍翻转。
- `Turn` 控制器（`turn.Run`）：`redirectid` 解析后无条件 `setFacing(-facing)`；`setFacing` 在符号相反时翻转 `facing` 与 `vel[0]`，`f=0` 或同号无操作。原生实测连续两次 Turn 翻转两次。

### 2.4 `TeamMode`（静态源锚点 + 模型）

`TeamMode` 编译为 `OC_teammode`：无参数值返回 `single/simul/turns/tag`；比较时 `teamside==-1` 一律等同 `TM_Single`，否则比较 `sys.tmode[playerNo&1]`。State 0 Turn 条件仅允许 `single` 或 `turns`（`simul`/`tag` 被阻止）。

## 3. 调用时序（`static-source-anchor-plus-model`）

同一 tick 的固定源顺序：

1. `System.action` → `stepRoundState`（intro 归零 / FIGHT 入口）→ `charList.action` → `commandUpdate`：对状态号 `0/11/20/52`（52 附加 animTime 条件）且 `(raw SCF_ctrl || roundState>2)` 的根执行 `autoTurn`。
2. `actionPrepare` → 按 runOrder `actionRun`：`-4/-3/-2/-1` → `stateChange2`（初始化缓冲状态）→ 当前状态控制器（State 0 的 Turn 在此求值，位于 `commandUpdate` 自动转向之后）。
3. 状态控制器内调用 `ChangeState/SelfState` → `changeStateEx`：在 `minus<=0 && raw SCF_ctrl && roundState<=2 && ikemenver[0..1]==0 && stateType∈{S,C} && !ASF_nofacep2` 时先 `autoTurn`，**然后**才 `changeAnim`、`setCtrl`、`stateChange1`（立即写 `ss.no/time`）。
4. `stepRoundState` 在 FIGHT 入口对存活参战根 `setCtrl(true)`，非状态 0 时 `selfState(0,-1,-1,1)`；此时上一 tick 结束时 `minus=1>0`，所以 `changeStateEx` 内的 `autoTurn` 不触发，同 tick 改由 `commandUpdate`（状态已变 0、raw ctrl=true）执行自动转向。State 0 Turn 在 `ctrl=1` 下不成立。
5. 回合后 `roundState>2`：`commandUpdate` 的自动转向允许无 raw ctrl；`changeStateEx` 的自动转向条件 `roundState<=2` 不满足。State 0 Turn 仍按 `ctrl()=0` 判定。

23 个原创场景的关键结果（证据 `timingCases`）：

| 场景组 | 结果 |
|---|---|
| FIGHT state 0、raw ctrl=true、对手身后 | tick1 `commandUpdate.autoTurn` 翻转（anim→5）；State 0 Turn 因 `ctrl=1` 不成立；tick2 稳定 |
| FIGHT state 0、raw ctrl=false、var59=1、single/turns、身后 | tick1 `State0Turn` 翻转一次（不改 anim），tick2 对手已在前方而稳定；simul/tag 不翻转 |
| `teamside=-1` 且 sys TeamMode=simul | TeamMode 按 single 处理，显式 Turn 翻转 |
| raw ctrl=true 但 dizzy（`ctrl()=false`） | 自动转向先翻转；显式 Turn 看到 `ctrl()=false` 但 `P2Dist X` 已为正，不重复翻转 |
| P2 noturntarget + dizzy | 自动转向被阻止；显式 Turn 不受 noturntarget 影响，仍翻转 |
| roundState=3（post-round） | 无 raw ctrl 时自动转向仍翻转；stage.autoturn=false 时自动转向失败但显式 Turn 仍翻转 |
| 同坐标（z 关闭/raw ctrl=false） | `P2Dist X=0` 与 shouldFaceP2 均为 false，不翻转 |
| 同坐标 + z tie-break 成立 + raw ctrl=true | tick1 自动转向翻转一次（anim 5）；显式 Turn 始终因 `P2Dist X=0` 不触发；tick2 tie-break 失效 |
| P2 缺失 | `P2Dist X=Undefined < 0` 永远 false；无 backup 不翻转；有 backup 在身后且 raw ctrl=true 时仅自动转向翻转；raw ctrl=false 时显式 Turn 不能使用 backup，不翻转 |
| FIGHT 入口 | `stepRoundState` 授予 ctrl=true；`changeStateEx.autoTurn` 因 minus=1 跳过；`commandUpdate.autoTurn` 翻转；State 0 Turn `ctrl=1` 不成立 |
| `changeStateEx` 到 0（raw ctrl=true、ikemenver=0、旧 S、ctrl 参数 0） | 自动转向先翻转；随后 ctrl=0；下一 tick State 0 Turn 见对手已在前方，不翻转 |
| `changeStateEx` 到 0 但 ikemenver 非零 / `ASF_nofacep2` | 自动转向被门控跳过；ctrl=0；下一 tick 显式 Turn 翻转（不触发自动动画） |
| `changeStateEx` ctrl 参数省略（-1） | 自动转向翻转；原 raw ctrl=true 保持；显式 Turn 不成立 |

## 4. 真实原包 State 0 与全部 Turn 条件（脱敏元数据）

原包 DEF 选中的 10 个源文件解析出 2824 个控制器；真实 State 0 定义于 `common_kof.cns:30`（`type=S, physics=S, sprpriority=0`，`anim`/`ctrl` 均省略），6 个控制器：

| 行 | 控制器 | 脱敏条件/字段 | 依赖 |
|---:|---|---|---|
| 35 | ChangeAnim | `(anim not-in [0..1] && anim!=5) || (anim=5 && animtime=0)`；`value=ifelse(var(10)=2,1,0)` | 继承 anim/animtime；模式变量 var(10) |
| 41 | VelSet | `time=0`；`x=0,y=0` | time |
| 47 | ChangeState | `!alive`；`value=5050` | alive |
| 52 | DestroySelf | `ishelper` | helper |
| 56 | AfterImage | `time=0`；`time=1` | time |
| **61** | **Turn** | **`trigger1` 三行 AND**：`(var(59)=1 && ctrl=0)`、`(teammode=single || teammode=turns)`、`(p2dist x<0)` | var(59)、ctrl()、TeamMode、P2Dist X |

同一 trigger 编号（这里是三个 `trigger1`）在固定源编译器中为 **AND**；不同编号为 OR；`triggerall` 与全部 AND。State 0 Turn 无 `time=0` 限制，但翻转后 `p2dist x` 变正使其自然单次触发；无 `ctrl=1` 自动授予，控制权由入边/FIGHT 入口决定。

全部 **29 个 Turn 控制器**归并为 **14 组**条件（`turnControllers.groups`）：

| 数量 | 状态 | 条件（脱敏） |
|---:|---|---|
| 10 | 30–39 | `time=0 && p2dist x<0` |
| 4 | 21, 22, 7600, 99999 | `p2dist x<0`（H 文件中两个 Helper 态带 `ignorehitpause=1`） |
| 3 | 120, 130, 131 | `var(59)=1 && ctrl=0`；`statetype=S || C`；`teammode∈{single,turns}`；`p2dist x<0` |
| 2 | 700, 710 | `var(16)=0 && time=0 && p2dist x<0` |
| 1 | 0 | `var(59)=1 && ctrl=0`；`teammode∈{single,turns}`；`p2dist x<0` |
| 1 | 40 | `time=0 && p2dist x<0`；副作用 `var(16):=1` |
| 1 | 53 | `sysvar(3)!=1 && time=0 && p2dist x<0` |
| 1 | 30100 | `facing * ifelse(enemynear(var(1)),pos x - pos x >= 0,1,-1) < 0`（带 super/pause movetime、ignorehitpause） |
| 1 | 30250 | `root,facing != facing` |
| 1 | 820 | `animelem = 10`（legacy animelem） |
| 1 | 9900 | `var(22)=0 && parent,teamside=1`（Member 状态） |
| 1 | 5201 | `time=0 && vel x>0` |
| 1 | 5210 | `time=0 && p2dist x < -20` |
| 1 | 5608 | `time=0` |

依赖统计：`ctrl` 出现在 4 个 Turn（0/120/130/131）；`p2dist x` 出现在 23 个 Turn；`teammode` 4 个；`statetype` 3 个；`animelem` 1 个；`facing/root,parent/pos/vel` 各 1；所有 Turn 控制器均无 `redirectid` 字段，触发器解析错误 0。

## 5. 跨模式变量与依赖

| 变量 | Turn 读取 | 全包读/写 | 写点与模式耦合 |
|---|---|---|---|
| `var(59)`（Turn 模式开关） | State 0、120、130、131 | 341 处读 / 340 站点 / 30 个状态；**3 处写** | `Terry.cns:2738` State 30000 VarSet `-1`（12 个命令匹配 trigger 组，含 roundstate 0/1 门控，23 个字符串字面量）；`Terry.cns:2754` State 30000 VarSet `1`（triggerall `!var(59) && !root,var(59)`，13 个命令字符串）；`Terry.cmd:1950` State -1 VarSet `helper(30000),var(59)`（`!IsHelper && numhelper(30000) && helper(30000),var(59)` 复制到根） |
| `var(16)`（Turn 锁/冷却） | 700、710、40（读取）；State 40 触发内赋值 `var(16):=1` | 44 读 / 21 写 | 写点分布 12 个状态（0:10、1:9、literal 12:1、动态 1）；`var(16)=0` 门控 700/710 的 Turn，State 40 命中时置 1 |
| `var(1)`（enemy 索引） | 30100 `enemynear(var(1))` | 225 读 / 18 写 | 18 写入分布于 Helper/Config/Member/Terry 状态；作为 `enemynear()` 的索引参数而非模式布尔 |
| `var(22)`（Member 门） | 9900（`parent,teamside=1`） | 11 读 / 3 写 | Helper 99999（12 / 动态）、Member 9900（1） |
| `sysvar(3)` | 53（`!=1`） | 5 读 / 2 写 | 全在 `common_kof.cns:384/389` State 52：`time=0→0`；`prevstateno` 在 155/290–299/5040 →1 |
| `var(10)`（相邻 State 0 模式变量，**不参与 Turn 条件**） | 0 | 175 读 / 7 写 | State 0 ChangeAnim 用 `ifelse(var(10)=2,1,0)`；写点 Config/Helper/Member/Terry 30200 |

**State 5900 的变量清除**：`common_kof.cns:4000/4005` 两个 `VarRangeSet`（int/float，未写 first/last → 固定源默认 0..59，value/fvalue=0），`trigger1 = roundsexisted = 0`：仅在首局（`roundsExisted()==0`）State 5900 运行期间反复清空槽 0..59（覆盖 var(59)、var(16)、var(1)、var(22)、var(10)），后续回合 `roundsexisted>0` 不再清除；`sysvar(3)` 不受 `VarRangeSet`（只清 `cnsvar`）影响。`roundsExisted` 在 `runNextRound` 中先自增再 `resetRound`（`system.go`）。

## 6. 仍缺的公共接口

审计输出 `missingPublicInterfaces` 共 9 项：

1. `trigger-expression-evaluator`：按同号 AND/异号 OR/triggerall AND 语义求值 ctrl、P2Dist X、TeamMode 等触发 AST。
2. `ctrl-query-two-levels`：同时暴露 raw `SCF_ctrl`（自动转向门控）与 `ctrl()`（排除 standby/dizzy/guardbreak，Turn 条件用）。
3. `p2dist-x-query`：p2 选择、facing 乘、localscl、旧版截断、epsilon 归零、缺失 P2→`Undefined` 及 `lt` 整型分支比较。
4. `team-mode-query`：按席位 TeamMode 枚举、`sys.tmode[playerNo&1]` 与 `teamside=-1→single` 分支及 trigger 字符串比较。
5. `auto-turn-policy-hooks`：`commandUpdate`/`changeStateEx` 两套自动转向门控、`autoTurn` 守卫、`shouldFaceP2`（含 backup、noturntarget、z tie-break）、anim 5/6 与 facing/velX 翻转。
6. `explicit-turn-controller`：`Turn` 的 `redirectid` 与无条件翻转，以及其相对自动转向/`stateChange2` 的执行位置。
7. `round-and-state-clock-context`：roundState（FIGHT=2、post-round>2）、FIGHT 入口 `setCtrl/selfState(0,-1,-1,1)`、`minus` 生命周期、State 5900 入口与 `roundsExisted` 门控。
8. `mode-variable-storage-and-command-sync`：每席位 var/sysvar 存储、State 30000 命令驱动的 var(59) 写 -1/1、cmd State -1 从 helper(30000) 同步、`var(16):=1` 触发赋值、`VarRangeSet` 0..59 清空。
9. `mode-variable-diagnostics-surface`：var(59)/16/1/22/10、sysvar(3) 与 helper/parent/root 重定向的读写溯源接口。

## 7. 复现命令与结果

```text
python -B tools/R19C_State0TurnAudit/turn_reference_probe.py \
  --source <pinned-ikemen-go/src> --go <go> \
  --out tools/R19C_State0TurnAudit/turn_reference_evidence.json
python -B tools/R19C_State0TurnAudit/state0_turn_audit.py \
  --archive <authorized-terry.zip> \
  --out tools/R19C_State0TurnAudit/state0_turn_corpus_evidence.json
R19C_TERRY_ZIP=<authorized-terry.zip> R19C_REF_SOURCE=<pinned-ikemen-go/src> R19C_GO=<go> \
  python -B -m unittest tools.R19C_State0TurnAudit.test_state0_turn_audit -v
```

结果：探针 5 组原生用例 + 23 个时序场景 + 26/26 锚点 + 5/5 blob；语料审计 State 0 Turn 存在、29 个 Turn/14 组、34 个 TeamMode 控制器、2 个 5900 VarRangeSet；测试 **18/18 OK**（约 1.9 s）。无环境变量时 2 项实时重放测试按预期跳过（16 OK + 2 skipped）。

## 8. 未证实项 / 限制

- 未运行完整 Ikemen GO、Godot 或 NewKOF BattleCore；时序为固定源锚点 + 模型投影，不是引擎运行日志。
- 原生宿主把 `p2()` 固定为给定指针、Turn 的 `getRedirectedChar` 固定返回自身（原包 Turn 均无 `redirectid`），未在原生探针中覆盖 p2 距离排序/缓存或 redirectid；p2 选择规则由 I 已取证结论提供。
- 时序模型只执行 State 0 Turn 控制器；暂停 `super/pause`、hitpause、`stateChange2` 完整初始化顺序、State 11/20/52 的全部控制器未建模；FIGHT 入口按 `minus=1` 推导 `changeStateEx` 自动转向被跳过，无完整引擎观测。
- 原包命令字面量已脱敏为计数，未解码命令文本或评估 State 30000 命令组合的实际可达性/优先级；未核对原包 DEF 的 `intpersistindex` 设置（本任务只按 5900 的 `VarRangeSet`/`roundsexisted` 与固定源默认值报告）。
- 未将任何原包文件、素材或源码行复制进仓库；只提交符号化元数据与原创夹具。
