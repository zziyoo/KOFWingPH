# R19-F45-C：受限主动释放

沿用 A 的固定原生 TargetDrop 证据：参数为 excludeid（保留该接收者 hitid）、keepone，缺省 -1/true。负 excludeid 清全部；非负 excludeid + keepone=0 保留全部匹配项并保持原序。非负 excludeid + keepone=1 会调用参考 RNG，唯一匹配也调用，本阶段明确拒绝，未伪造随机流。动态参数、redirectid、其他筛选和不明属性不回退清空。

源控制器在同一 SourceTargetFrame 内修改当前攻击实例的关系，立即重建两向并压紧选择序号，后续同列表 NumTarget/Target 看到释放后视图。其他取得者边及接收者 H 状态保留，不把主动释放当恢复/销毁，也不触碰 F44-A 历史归档。统一源入口已有受限 lowering，完整可运行源链由 D 验证。

首先 4 项真实战斗测试因缺 targetdrop 控制器 RED，正 ID 随机边界原已拒绝，现断言明确 random 原因。C 7/7：双席默认清理、先由两个不同源 HitDef ID 真实取得对象/根再保留对象、同列表前后数量和目标 StateNo、相同来源 ID 的两个独立攻击实例中仅一方释放且另一反向关联保留。两个 ID 筛选线路每席 13 帧，共 26 帧检查点恢复逐帧一致。原 F44 143/143、F45 A/B/C 28/28；Python 字面表达式/释放专项 4/4。重建/重新命中、更多切点、原创统一全链及全量门禁待 D。

本阶段不扩大 TargetState、TargetBind、反制或借库。参考随机分支、原版整局、Windows/Vulkan 均未执行，不能计入通过项。
