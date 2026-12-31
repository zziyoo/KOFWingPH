# Q315 — 通用普通地面命中进入双根实时受击恢复
本阶段不再只生成 HitDef 支付回执：新增候选 `SourceImportedRoundProgram.StepGroundCombat`，在首次已鉴定的普通地面命中时提交两个真实来源动作根的该帧，再将受击者以原生待初始化 H 状态进入其自有来源 5000/5010 动作。下一帧执行双方真实 CMD、-3/-2/-1 与正状态控制器、共享 RNG、独立 Helper/Explod 时钟，原动作银行的 5001/5011 提供退滑、动画切换、硬直结束与站立/蹲姿恢复。伤害和双方气槽在下次已验证 update 支付一次；攻击方命中停顿和命中计数独立于受击者震动/硬直，受击者照常执行。旧 `StepCombat` 仍只有已审计的命中/防御回执边界，不默认改为新候选。

- 编译器仅在原 CNS 150–153、5000/5001、5010/5011 八个标准来源状态允许 H、受击时钟谓词、GetHitVar、HitVelSet、原生 ForceFeedback 请求和 DefenceMulSet(1) 恢复复位。其他作用域保持原有拒绝，禁止把 H/L 无条件放进普通 BattleState。
- GetHitVar 读实际接触的类型、动画、伤害和速度/时钟，HitVelSet X 使用原生世界 X 乘朝向的局部速度；攻击方 hitpause 输入缓冲绑定固定 common.const 与角色明确覆盖。仅在验证未发生 hitpause 状态切换时运行遵从 ignorehitpause 的负状态；有切换或未绑定流程保守拒绝。
- 两个根、接收者已有独立 Helper、原动作与命中账本一起逐帧保存/恢复。拒绝冻结攻击方已有 Helper、受击期间新 Helper 创建、变换盒、外来源借身、KO、浮空、墙/推挤、并发攻击等未链接路径；同一激活已命中目标不重复收费，新的交叠必须显式停在完整帧之前。
- 三份实际原包（卢卡尔、克隆零、特瑞）新增 24 个编译状态，五原包已有 579 个正状态内容均未变，合计 603 个正状态。特瑞受击中的未编号 Explod 仍是显式阻塞，不静默删除该控制器。古利查力度与京缺失自有常用受击状态，原生 common1.cns.zss 受击/防御函数的通用导入仍待接入。
- 验收以古利查力度 X/A 对克隆零与卢卡尔双方换位为真实来源双根命中至双方回归可控站立；Y 的后续实际攻击判定停在第二次接触，完整回滚，不把连击算成通过。实际新的原生 Ikemen 执行器重编因云端缺少 GL、GTK、SDL、FFmpeg 开发依赖未完成，**没有宣称新路线逐帧原生对齐**。原生时钟规则来自固定源代码中的 actionRun/actionFinish/tick、HitVelSet、GetHitVar、命令缓冲及 StateBlock.Run。

## 复跑
五份授权原包在私有目录用前阶段统一命令重新生成 `source-*-bank.json` 等五份来源产物；不在公开仓库存放任何原包或音视频。
```
python tools/Q315/check_source.py "$PRIVATE/products"
dotnet run --project tools/Q315/Check -- "$PRIVATE/products"
dotnet run --project tools/Q314/Check -- "$PRIVATE/products" matrix left
dotnet run --project tools/Q314/Check -- "$PRIVATE/products" matrix right
```
边界：只允许一个经认证的非倒地、无垂直速度、无水平加速度、非 KO 的自有标准地面普通攻击命中。此候选的受击者恢复后停止，不能用于完整比赛；下一阶段应扩展真实原生守势入口（前帧攻击距离、actionPrepare、actionRun 两处硬编码时序、120/130/131 实际状态）、常用 ZSS 来源状态和重复命中/新接触历史，而不是继续单角色硬编码。

长期共通战斗待办：通用导入稳定后补齐独立晕值与崩防值，包括累计、恢复、阈值、气绝/崩防、回合重置、训练显示和回滚一致性；数值不提前锁死。
