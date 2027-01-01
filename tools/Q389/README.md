# Q389 普通捕获 HitDef 的原生站防分支
Q388 的 S,SA / MISS / numhits=0 普通捕获在受击时仍按原配对状态执行。实际地面非致死格挡时，源 p1/p2 转移不发生；普通防御 150/152 路径仅对该已证明的 HitDef 解开优先级与零命中数限制。严格保持其他未知优先级、捕获碰撞、空中防御和 Guard KO 拒绝。固定原生引擎 char.go 的 Abs(hitResult)==1 才转移攻击方，MC_Guarded 的 guardCount 按 numhits 累加，因此本 HitDef 的 hitCount、uniqHitCount 和 guardCount 都为 0，仍正常产生防御接触和实际一次磨血。
验收（原包编译后的五角色银行）：古利查力度近身轻/重 QCF 对草薙京，双面换位，接触帧按后、短时保持后释放。四条路径均进入 150，不进入捕获状态，11/12 冻结、10 伤害、1000→990 一次支付，70/72/70/72 个逻辑帧完全恢复且逐帧回滚一致。Q388 四条实际受击捕获路径共 828 帧回归通过。未新增原生引擎实战或显示窗口验收；不代表其他捕获 HitDef 或全部招式已支持。
运行：dotnet run --project tools/Q389/Check -- <private-data> 。原包与私有银行均不公开发布。
