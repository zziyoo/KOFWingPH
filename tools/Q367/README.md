# Q367 保留动作型 GP
独立的 AIR GP 区域可在原有 forceGuard（进入 150/152）之外配置 retainGuard，要求明确指定 chip（none/guardDamage）及 receiverPause（none/guardPause）；攻击方照原招式格挡暂停及加气，防守方保留当前动作、自己的有效 HitDef、原有运动及控制器，不进入格挡状态，不应用本次格挡击退。仅在合格地面受击、真实 GP 几何、HitBy 与 guardflag 同时允许且无反向实际接触时生效。当前为作者显式配置的 WingPH 行为，不声称等同所有原生 HitOverride keepState 行为。保留动作型在接触边界直接入账，不借用受击状态；回放证明约束入账及独立暂停，另一方仍按自身时钟运行。冻结期间若出现不同的实际碰撞则原子拒绝，后续需补多接触仲裁。当前只支持首个非计量根近战接触、不含 KO 或投技，不支持空防。普通 forceGuard 不变。
## 验证
真实 Krizalid/Kyo AIR 与源 HitDef、左右互换，四种 chip/receiverPause 组合、保留有效攻击及冻结、加气、独立恢复、逐帧 checkpoint 回滚、新实例重放与伪造付款拒绝；Kyo 1605 特殊技测试无磨血与实际磨血 8。
