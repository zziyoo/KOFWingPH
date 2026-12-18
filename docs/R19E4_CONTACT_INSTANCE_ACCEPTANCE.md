# R19-E4：统一的攻击接触实例

分支 `codex/r19-c-real-action`；main `ee001ba` 与 PR #2 草稿保持不变。本阶段只建立**接触实例**语义：
同一判定持续存在、同一攻击已命中、新 HitDef 重新发动、MoveHitReset 重置接触记录、新攻击段再次伤害、
停顿中控制器重复执行——这六种情况必须彼此可区分。

## 语义模型

接触实例身份由三部分组成，全部是快照数据：

| 维度 | 存放位置 | 含义 |
|---|---|---|
| 攻击实例 | 防御者 `LastHitAttackStartFrame` | 攻击者的发动帧；换招/中断后自然不同 |
| 接触组 | 防御者 `LastHitContactGroups`（位掩码，1..32） | 同一招式内不同 HitDef 载荷的身份；**同一组在同一实例内只结算一次** |
| 接触纪元 | 防御者 `LastHitContactEpoch` / 攻击者 `SourceAction.ContactEpoch` | 源 `MoveHitReset` 每次生效 +1，代表一次明确的重新发动 |

判定规则（`BattleSimulation.ResolveSettlement`）：

* 接触组 = 0（原生单接触组）：同一攻击实例只结算一次，与既有行为逐位一致。
* 接触组 > 0：该组已命中过 → 抑制；否则若**同一纪元内本实例已命中过** → 抑制（等价原引擎
  「一次状态只命中一次」）；否则允许结算。
* 纪元只由源 `MoveHitReset` 推进。纪元推进同时清空攻击者本实例的命中/防御确认，
  使 `movehit` / `moveguarded` 归零——与原引擎「重置命中标志」一致。

**生命周期掩码与纪元的关系**：接触组掩码在纪元推进后**不清零**。这正是原引擎的行为
（`MoveHitReset` 清的是「本状态已命中」标志，不是单个 HitDef 的命中计数），
因此持续为真的 `MoveHitReset` 不会造成无限连击：同一载荷在实例内仍只命中一次。

## 转换侧

* `combat_profile` 现在接受**多个 HitDef 载荷**：每个非空载荷占用一个独立接触组（1..32，按源顺序）。
* 多载荷时，每个载荷的生效 tick = AIR 判定框 ∩ 该载荷自身的触发窗口（`possible_ticks` 保守上界）。
  两者交集为空时报缺项，**不静默吞掉**。单载荷沿用 R19-D 已验收的 AIR 判定框时间线，既有产物逐字节不变。
* 新增 `MoveHitReset` 控制器，编译为 `movehitreset` 程序指令。
* 「可重新发动的 HitDef」不再被整体拒绝：接触组负责去重，重新发动由接触纪元区分。
  对应的旧拒绝用例已改为断言新行为。

## 本轮实跑结果

| 验证 | 结果 |
|---|---|
| 累计 BattleCore Release | **4327/4327**（4317 + 新增 10 项 E4 用例），0 失败/跳过 |
| 全部 Python 导入器 | **217/217**（214 + 3 项 E4 用例），0 失败/跳过 |
| R19-D 三份既有生成配置重新生成 | **逐字节相同**（`git diff` 无变更），R19-D 验收基线未被破坏 |
| 新增原创源数据 | `tests/fixtures/combat-import/owned-c.cns` / `owned-c.air`（两段接触 + 一次 MoveHitReset） |

E4 七项验证对应关系（核心用例 `R19E4ContactInstanceTests` / `R19E4ContactLifecycleTests`）：

1. 同一判定持续存在不重复伤害 —— owned-a 单载荷三帧判定框 → 只造成 1 次伤害。
2. 明确的新攻击段能再次命中 —— owned-c 两段 → 11 + 13 = 24，共 2 次伤害结算。
3. 命中停顿不产生额外伤害 —— 停顿帧体力不变，接触组去重生效。
4. 防御后的连续攻击结算正确 —— 防御态下两次接触各削 1 点，共 2 次结算，硬直取 BlockstunFrames。
5. 动作取消/结束后接触实例清理 —— 动作结束清空 `ActiveHitDef`，保留的旧接触记录不抑制新攻击实例
   （保留旧记录、复位位置后重新发动，仍是两段 24 点）。
6. 两席攻击实例相互独立 —— 换席再打一次，两席各自的接触记录与伤害互不影响。
7. 快照/回放/确定性一致 —— 同输入两次运行逐位相同（体力序列、角色状态、接触纪元全部一致）。

## 未闭合与阻塞

* `MoveHitReset` 的 `ignorehitpause=1` 组合明确拒绝：停顿期间反复重置会与「一次状态只命中一次」
  的原引擎语义冲突，需要单独的停顿期接触策略。
* `HitDef` 的 `ignorehitpause=1` 仍沿用 R19-D 的显式拒绝（停顿中重新执行载荷的时机需要事件时钟）。
* 单载荷时 HitDef 的触发窗口与 AIR 判定框时间线**不取交集**（沿用 R19-D 已验收行为）。
  这在 owned-b 上表现为判定框比源触发窗口多一帧；由于接触组去重，不产生重复伤害，
  但属于**保留下来的保真差距**，已登记进 E5 的根因审计。
* 真实授权源的 State 300（两段 HitDef + MoveHitReset）已可解析并生成独立接触组；
  但它的第二段载荷依赖原引擎「Clsn 声明持续到下一次声明」的判定框语义，
  当前导入器按「声明只作用于紧邻元素」解释，两者不一致 → 该状态仍列为**未闭合依赖**，
  不计入本阶段的运行成功。

## 复现

```powershell
$env:PYTHONPATH='tools/MugenImporter'
python -m unittest discover -s tools/MugenImporter/tests -p 'test_*.py'
dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj -c Release
python tools/R19D/generate_acceptance.py --archive local-mugen/terry.zip --output <新目录>
```
