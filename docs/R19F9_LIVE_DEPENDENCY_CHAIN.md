# R19-F9: continuous sources, live object reads and actual battle settlement

**Scope.** One original isolated multi-action configuration completes the chain. The authorized Terry source does **not** yet link, including State 300. No proprietary source, artwork or extracted traces are in this change. No roster, settings, official package or main-branch change is part of this test.

## Two source audits, same unified entry

Counts below are distinct source states, not test cases. The two columns per group are in the order **root / object**. Counts of upstream-blocked are a proven category, not the complement of the preceding columns: a state may instead fail inside its body.

| Source | Parsed | Local semantics | Local product | Dependency closed | Final link | Core actual | Windows actual (this run) | Upstream blocked |
|:--|--:|--:|--:|--:|--:|--:|--:|--:|
| Original F9 chain | 2 / 2 | 2 / 2 | 2 / 2 | 2 / 2 | 2 / 2 | 2 / 2 | 2 / 2 | 0 / 0 |
| Terry, authorized archive and full DEF chain | 233 / 25 | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 | 136 / 23 |

Original states: roots 181 and 188; input provider 801 and independent combat provider 802. Global source -2 and CMD routes -1 are dependencies, not additional counted playable actions. The authored negative controls and two-payload variant are not counted as additional unique states. The static importer does not assert empirical core or Windows verification: the original core column is supplied by a real execution receipt.

**Real-data delta:** compared to the previous deliberately rejected once-only initializer (-2 treated as RoundStart), two independent global creator predicates now lower: the config helper 40000 and input helper 99999. Each `spawn:-2:<id>` has an authored own-seat existence/count edge to `object:<id>`. These are two creator proofs, **not two converted object bodies**. The diagnostic source lines 150 and 185 both next stop at the authored nondefault object `pausemovetime` budget; defaulting to zero or ignoring the separate super-pause clock is invalid. The archive also has untranslated global variable/controller expressions, other creator shapes and command/entry dependencies. A simple removal of the first veto would not be proof of a complete character. The upstream-blocked count changes from 136 / 25 in the old negative control to 136 / 23, not a reduction from the legacy 2000-item inventory. The true baseline's unified importer likewise generated zero states. State 300's old native traces remain reference evidence only.

Real audit input identities: archive SHA-256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`, same unmodified `Terry-KOF98.def` dependency set, and the historical composed policy (generic-import policy plus R19-D native combat policy without its note, plus the Terry binding). Canonical policy SHA-256 `5e87a5dfa07a92119ecf7cff6a8574dce6fe4806ebc9a72b0fa25ef89d091216` exactly matches the F6 audit. All DEF/member fingerprints match as well. The run used the explicit v2 source object domain, no isolated action override. All file reads for this audit were in place in the approved cloud environment. No original-port configuration was emitted.

## What was observed (cloud .NET)

`python tools/R19F/global_chain_acceptance.py --dotnet /path/to/dotnet` (or supply a new `--out` directory). Compile the authored CNS and AIR for each variant; enter MatchSession with both fighter documents and their typed sidecars. No preloaded slot values, fabricated hit events, injected attack selections or hard-coded helper IDs in the implementation.

- In authored order, root global activity sets/updates a persistent integer, observes the current seat's provider only after its prior committed write, and maintains the input helper. The route guard precedes direct/helper command selection. Captured damage and both hit-stop clocks come from the real HitDef activation.
- Six canonical paths × two seats: body hit 18; guard 2; whiff 0; break removes the 24-HP provider after incoming contacts of 15 and 9; direct root hit 15 (stops 3/3); helper route deals 18 + 16 (root stops 2/5). Without the observed provider the root's dynamic bonus is not set. The other seat's root bank remains unchanged.
- Five extra paths × two seats: genuine airborne crossing with the root and helper temporarily facing opposite ways; missing instance and multiple same-ID instances produce distinct activation faults and zero damage; a false source CMD guard blocks both input paths; a single source move with two ordered HitDefs and MoveHitReset lands exactly 15 then 9, with stops 3/3 then 1/2.
- **22 / 22** core matches. In the 12 canonical cases, checkpoints at tick 9 reproduce 35 subsequent frames each. In both multi-hit cases a checkpoint during the first real hit stop reproduces 27 subsequent frames each: **474 byte-identical post-restore frames** total.
- The Windows harness accepts `--global-chain`. `--cloud-headless` is a separate Linux/Godot result, not Windows/Vulkan evidence. The original cloud run did not access Windows; a separately authorized Windows run is recorded below.

Link gates are checked against the runtime schema: v2 requires a continuous global creator, compound CMD guards use binary short-circuit nodes, and a nested writer invalidates the old parent-slot range before any global reader is certified. A held AIR pose is not the expiry time of a persistent parent. Explicit late writes to the owning root are available to a typed F8 runtime plan; arbitrary source-authored ParentVar writes/reads, placement, and fractional root values are not certified by this positive fixture.

A genuine next porting step for the real archive is a source-proved finite/unlimited pause movement budget (including ordinary pause vs super pause, creation tick and repeated freezes), then the remaining body controllers / placement and their real dependency tests. Do not convert an actual stop budget to an arbitrary timeout or report a character as complete based on this original fixture.

## Windows/Vulkan 补验

一次性授权后，隔离工作区源码树与 F9 提交 `181e8417289c22440344623b918b68dbf932a6f3` 完全一致。Windows BattleCore **4496/4496**、Python 导入 **295/295**（两者均无跳过），R19E 工具 **7/7**；目录符号链接守卫附加测试 2 通过、1 因系统无创建权限跳过，不计入游戏或导入矩阵。双席 MatchSession **22/22**，中途恢复 **474/474 帧**逐字节一致。Godot 4.7.2 Mono / Vulkan Forward+ 实跑 **12/12**：两席各命中、打防、空挥、击破、直接输入及对象分支。两席各留 8 张对象活动实拍帧。正式运行包与玩家设置五项保护哈希均不变。

原创样本 Windows 实跑为 2 个根动作／2 个对象；特瑞原包 Windows 整人物实跑仍为 0。此次实测不解除对象暂停时钟及 State 300 的依赖缺口。
