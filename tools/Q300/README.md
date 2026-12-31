# Q300：原生范围随机数、防御倍率及实时边界

- VarRandom 的 v、range 按固定 native compiler 顺序求值，省略或单值 range 的下限为 0；复用 SourceRandomFrame.NextRange，同一帧与普通 Random、正状态使用一个共享 RNG。保留原始范围顺序，由 native RandI 行为处理逆序及同值范围；未知/超出已支持根槽位拒绝。不引入第二个随机流。
- legacy DefenceMulSet 默认 mulType=0、onHit=true；显式本地 mode/onHit 支持。保持 FP32 倒数及最后有效控制器写入，成功后保存根游标，缺失前态不猜；拒绝零、负数、非有限结果。根据 native char.go 的最终防御更新顺序，只有 MoveType H 时使用延迟型自定义防御，其他乘数和基础防御由宿主提供；与已有 SourceContactNumbers.BoundedDamage 联合验证。已结算伤害不被反向改写。正式对局结算尚未接线。
- 原生旧式 AnimElem 在超出已知当前 AIR 元素数时，OC_jsf8 跳过比较并保留 undefined (布尔条件 false)。只有完整当前 AIR 事实才能认定缺失元素，不把未知 AIR 或普通 AnimelemTime 查询当成 0。未证明的 undefined 算术/比较/诊断继续拒绝。
- 根宿主明确提供当前 native 世界 Xmin/Xmax 才计算 BackEdgeDist/FrontEdgeDist。双方共享同一世界范围，根据原生面向和坐标比例得到重定向后的截断整数；不是用人物宽度或预设边界猜值。
- StopSnd 只接受可证明的本根非负频道并保留 native actor ID、源行和阶段的显式声音停止请求。-1 的全局停止及其他方案拒绝；请求随成功帧提交，后续失败撤销。没有实际播放或呈现，正式宿主应消费这些请求。
- 拒绝结果保留具体源行，便于后续识别真实源控制器。

复跑：`python tools/Q297/fixtures.py "$PRIVATE/damage" "$PINNED_ENGINE" --damage`，`dotnet run --project tools/Q296/UnifiedCheck -- "$PRIVATE/damage/products" damage`。正式角色、main 不改动。新增源请求不是完整可玩角色或原生逐帧一致性。

实际五原包复跑：CMD/正状态十份产品逐字节一致；新增4个 VarRandom、13个 DefenceMulSet、13个本地 StopSnd 源控制器，其余有序控制器行及触发器不变。Krizalid 七条原入口一致；京仍 Explod；卢卡尔由 VarRandom 推进至 Damage（-2 第642行），克隆零由 DefenceMulSet 推进至 TeamSide（-2 第309行），特瑞由边界重定向推进至 Alive（-3 第1984行）；各明确失败及其序列化恢复一致。自建随机范围/防御/已知无效 AIR/实际边界/本地音频请求门禁与 Q299/Q296 回归通过。
