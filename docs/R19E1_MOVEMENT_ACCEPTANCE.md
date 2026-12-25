# R19-E1：地面运动与循环动画

分支 `codex/r19-c-real-action`；main `ee001ba` 与 PR #2 草稿保持不变。本阶段建立**通用运动语义**：
源速度（VelSet / VelAdd / VelMul）与位置（PosAdd）成为一等运行期数据，AIR 循环动作不再被改写成
固定持续帧数，指令松开可以终止动作并恢复控制。

## 语义模型

| 概念 | 落点 | 说明 |
|---|---|---|
| 源速度 | `FighterState.SourceVelocityX/Y` + `SourceVelocitySet` | 跨状态继承；新源状态未声明 `velset` 时继承，声明 `velset = 0,0` 即显式清零 |
| 显式零速度 vs 未设置 | `SourceVelocitySet` | 「未设置」= 继承；「显式零」= 速度被清零且标记为已设置 |
| 运动指令 | `SourceControllerProgram.MotionControllers` | `velset` / `veladd` / `velmul` / `posadd`，在**移动阶段**求值（早于战斗结算） |
| 源物理 | `SourceControllerProgram.InitialPhysics` | `N` 只保留速度不位移；`S`/`C` 水平位移；`A` 另含垂直位移（重力归 E2） |
| 源坐标 | 运动阶段 | 源 x 轴**相对朝向**，源 y 轴**向下为正**；运行期换算到世界坐标（y 向上为正） |
| 指令引用 | `command` 表达式节点 | `command = "holdfwd"` 等四个保持方向指令；斜方向同时满足其水平、垂直两项。换边后下一次采样用新朝向重新解释按住的物理方向，不需要松键重按 |
| 状态终止 | `terminal` 控制器 + `SourceActionState.TerminalRequested` | 源 ChangeState 到中立站立态 → 动作结束、恢复控制、源速度清理 |

**单位**：源速度以**精确定点原始值**承载（1 世界单位 = 65536 原始值）。源 `3` → `196608`；
源 `6.14453125`（真实源的 `velocity.run.fwd.x`）→ `402688`，两者都在定点网格上精确可表示。
落不到网格上的源速度**明确拒绝**，不做四舍五入。

## 转换侧

* 新增 `mugen_importer/source_motion.py`：编译**循环移动状态**（非攻击、AIR 带 `LoopStart`）。
  控制器语义与战斗路径共用同一套 lowering（`lower_expression` / `runtime_document`）与同一个原生运行期程序。
* AIR 没有 `LoopStart` 的状态**不会被转成循环**——缺项报错，不静默改写。
* 帧预算是**显式声明**的（profile `maximumFrames`），不是由固定持续帧数反推；
  片段 `loop: true`，动画在运行期真正循环。
* 源 `ChangeState` 到中立站立态编译为 `terminal` 控制器：运行期触发后动作结束并恢复控制。

## 本轮实跑结果

| 验证 | 结果 |
|---|---|
| 累计 BattleCore Release | **4331/4331**（4317 + E4 10 项 + E1 4 项），0 失败/跳过 |
| 全部 Python 导入器 | **219/219**（214 + E4 3 项 + E1 2 项），0 失败/跳过 |
| R19-D 三份既有生成配置重新生成 | **逐字节相同**（`git diff` 无变更），R19-D 验收基线未被破坏 |
| 新增原创源数据 | `tests/fixtures/combat-import/owned-d.cns` / `owned-d.air`（循环移动 + 指令终止） |

E1 验证项（核心用例 `R19E1MovementTests`）：

1. **动画正在循环**：片段 `loop: true`，动作在预算内持续运行（未被改写成固定帧数）。
2. **源速度生效时点**：VelSet 在动画第 2 元素起（经过帧 4）生效，此前不位移，此后每帧 3 世界单位。
3. **动作仍在运行 vs 已恢复控制**：松开前键后招式清空、回到站立、源速度清理，位置随后冻结。
4. **确定性**：同输入两次运行的逐帧位置与角色状态逐位一致。

## 未闭合与阻塞（明确登记，不冒充完成）

* **`PosSet` 尚未实现**：真实源里 47 处 `PosSet` 全部是 `y = 0`（落地归位），需要与 E2 的落地状态一起实现，
  否则无法区分「绝对落位」与「相对位移」。当前 `PosSet` 明确报缺项。
* **`AssertSpecial` 尚未实现**：真实源用到 `NoWalk` / `NoAutoTurn` / `NoShadow` / `Intro` 等 10 余种标志。
  当前**全部明确报缺项**；`NoWalk` / `NoAutoTurn` 需要接入既有步行与朝向更新路径（E5 统一注册时一并落地）。
* **保持指令的判定范围**：只按**当前相对方向**判定，因此同时按住前+上时只成立一个保持指令；
  原引擎可同时成立两个。这是登记在案的保真差距。
* **物理类型 `A`（空中）**：模型已就位（速度含垂直分量），但重力、落地检测与落地状态转换归 E2；
  当前空中源状态仍报缺项。
* **真实源 State 100（RUN_FWD）尚未运行验证**：它的入口来自原生奔跑/双击前冲，且 `ChangeState` 目标
  State 40 是跳跃状态、`VelSet` 使用 `const(velocity.run.fwd.x)` 角色常量——需要 E3（CMD 入口与角色常量）
  与 E2（跳跃）先落地。当前只完成了通用机制与原创数据的运行验证。
* **源物理 `S` 的摩擦未建模**：源速度直接驱动位移，不套用 NewKOF 的受击摩擦；真实源 State 101（RUN_STOP）
  依赖摩擦减速，需在 E5 的整人物接入时用既有移动系统补齐。

## 复现

```powershell
$env:PYTHONPATH='tools/MugenImporter'
python -m unittest discover -s tools/MugenImporter/tests -p 'test_*.py'
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
python tools/R19D/generate_acceptance.py --archive local-mugen/terry.zip --output <新目录>
```
