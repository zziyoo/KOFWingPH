# R19-E0.5 — AIR 与 HitDef 攻击窗口

仅实验分支。公开仓库内的 **原创状态** 用于证明机制，不能据此认定 Terry State 300 或其他真实角色已转换，也不是 Windows/Vulkan 验收。

* AIR：无声明的元素回到持久的 ClsnDefault；普通 Clsn 与显式零仅覆盖当前元素；同一元素内按源顺序取最后一次声明。参考 [Ikemen-GO 固定版本的逐元素读取](https://github.com/ikemen-engine/Ikemen-GO/blob/f39d863d725229e803cf52daa84a8250d4ac3700/src/anim.go#L379-L435)。
* HitDef：先执行本 tick 的源控制器，保留最近一次激活的非空载荷，再与该 tick 的 AIR 攻击框相交。触发当帧无框不等于失效；已知替换/清空立即生效。动态条件只生成可能的候选框，实际碰撞前仍由 sourceProgram 的 MoveType/ActiveHitDef 决定唯一载荷。不用伤害去重补救错误窗口，不改变接触组或 MoveHitReset 的使用规则。
* 最后一帧有有效攻击框时，受支持的地面源攻击允许零收招，结束后直接进入正常待机/输入路径。普通原生招式不会因此获准零收招。按既有 E4 边界，忽略命中停顿、要在冻结中执行的 HitDef 仍缺接触时钟合同，现在明确返回源文件和行号，不冒充已支持。
* 生成器 RED：原逻辑丢失无框帧激活后的两段接触、错误保留早于激活/晚于禁用的框、拒绝最后一帧接触；同元素先普通声明后 default 的独立 RED 也已修复。公开 owned-a/b/c/d 重新生成的 fighter 与 binding 均与已有夹具一致。
* 原创端到端：第 1/4 tick 激活，第 2/5/6 tick 有框。双方在第 6 tick 前都不接触；两席分别在末帧首次命中/防御/空挥，核对首次扣血、削血、无额外扣血、动作自然终止。旧核心因拒绝零收招导致这 6 个用例均失败。修后 6 个场景及“原生不得零收招”1 个对照通过。

复核：Python 测试 `tools/MugenImporter/tests/test_hitdef_lifetime.py`；BattleCore 测试 `R19E0HitDefLifetimeTests`。这里的接触 tick 按动作时间从 0 计。
