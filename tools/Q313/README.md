# Q313 — 五角色混合对局的真实来源入口与首次接触边界
新增 Core 仿真层 `SourceImportedRoundProgram`，接受两份独立摘要绑定的原角色来源程序、明确的对称场地和双方逻辑输入。由两方各自动作、原始体力/气槽上限、寄存器、AIR 姿势、宽度及本轮坐标生成根事实；调用者不再像旧受控演示一样逐帧填入另一方的状态。仍限定于开局已完成且未发生首次接触的同坐标比例域，不接入现有正式 BattleSession/表现层，不宣称完整角色可玩。
原生 `CharList.updateRunOrder`（固定 `src/char.go` SHA256 57f7da76316ab4afa926a1ead4236679b7425838e9c8716cda2c24fc13e77fed）攻击根优先于空闲根、同优先级按原生 ID。两边命令预更新后按根优先顺序共享 RNG、对象/Helper 事务；取消旧右根攻击左根空闲的保守拒绝。仍有未接入的跨根精确读值、优先标记等边界。
来源动作非冻结后以实际 AIR 显示元素和角色位置/朝向生成攻击框与受击框的几何候选，保留原始攻击回执、双方库标识、受击转移描述及防御方 HitBy 槽。初始/连续 HitBy 采用已验证的逐帧过期和控制器写入规则；如 Rugal 状态0的 NotHitBy(SCA, time=1)，不得忽略为可命中。重叠仅是接触候选，不等于有效命中、被防、伤害、目标归属已经结算。接触、未联接的墙/推挤/穿越/Helper 交互以及不支持的姿势停止帧，所有阶段、指令、共享随机、角色及对象库存整帧回到先前状态。检查点保存双方来源、场地和防御槽。
## 复跑
```
dotnet run --project tools/Q313/Check -- "$PRIVATE/products-final" 24 left
dotnet run --project tools/Q313/Check -- "$PRIVATE/products-final" 24 right
dotnet run --project tools/Q313/Check -- "$PRIVATE/products-final" 24 borrowed
python tools/Q313/native_boundary.py "$PRIVATE/NewKOF-Q271A-private-resume.zip" "$PRIVATE/borrowed-green.log"
python tools/Q313/fixtures.py "$PRIVATE/fixture-313" "$PINNED_ENGINE"
dotnet run --project tools/Q313/Check -- "$PRIVATE/products-final" 24 bounds "$PRIVATE/fixture-313/products"
```
五个真实原包的 Q312 摘要绑定产物共25份重新读取，不改原包。全部25种双角色组合、左右各7种输入、24帧或首个接触：350组、3,454个未接触连续提交帧、70组完整时限、280个真实来源几何接触候选（其中224个不同来源组合），零源控制器拒绝；每帧检查点独立序列化恢复，接触候选无状态提交。两方向 Zero B 对 Kriz 的68距离旧原生 observer/plain 共4个证据在攻击状态230、相对时间8、AIR元素4、目标231及借用状态归属上与候选一致，未实现实际转移后的命中结算或原生整帧差分。
旧的 Q301–Q312 12组专项回归、Core SourceActionBankTests 6项全部通过；Python 53通过、1项因本轮未重新取京原包跳过。自编源移动验证墙边拒绝/整帧回退，重叠开局/场地不同的检查点拒绝。未重跑缺少历史生成图集的全量测试。
下一步优先连接统一命中/防御结算与实际受击者时钟：现有银行中 150/151、5000–5120 在 Rugal/Zero/Terry 原生 CNS 多处因 movetype H、躺姿 L、HitShakeOver、GetHitVar、HitFall、SysVar 等拒绝；Kriz/Kyo 需补原生 common1 受击回退。把有序根阶段、接触候选、原始受击规则和回合结果接为一个通用宿主，不把窄范围受击轨迹视作完整角色支持。
