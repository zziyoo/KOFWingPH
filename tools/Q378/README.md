# Q378 正状态命中后目标状态切换
旧版正状态 TargetState 可按字面 HitDef ID 匹配当前真实受击对象。编译的外部受击状态图只承认同一动作内有对应普通攻击 HitDef 的 ID；有地址的多目标、索引或未知对象仍不补猜。运行时使用根角色单一真实目标证明，已归属同一攻击者的空中受击可重新进入源状态，后续普通命中进入本体受击状态再允许新的原生 TargetState。原有无地址投技流程保持独立。
借用空中受击的原生 SelfState 落地分支只接纳可验证的有界位置门槛及接收者本体真实落地复位。保留源触发条件、动画范围和实际位置，不强制夹地。负状态 P2Life 取实际有权 P2 剩余生命。显式命名的普通 Helper 缺省 ID 按原版初始化为 0，未命名缺省仍拒绝（未验证原版自动命名）。
真实卢卡尔轻重 26K 对克隆零左右双方，逐帧存档恢复比对：A 三次命中、B 四次命中，重复原生 TargetState、借用 H、换回本体受击和完整起身。克隆零反射 Helper 的 HitOverride 尚未支持，不把能够导入定义当完整实战。
```
PYTHONPATH=tools/MugenImporter python tools/Q376/compile.py <original-archives> <pinned-engine> <baseline-private-data> <output-private-data>
dotnet run --project tools/Q378/Check -- <output-private-data>
```
角色私有素材、图集及生成动作库不随源码发布。
