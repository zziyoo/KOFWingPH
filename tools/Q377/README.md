# Q377 持续 P2 特效与原生重复视觉动作
支持正状态根角色实名、有限来源证明的 P2 持续绑定（bindtime=-1），每个推进帧在双方最终实体坐标之后更新投影，冻结保持位置，保持原有单帧绑定。存档校验验证被绑定对手原生身份；仍拒绝未经证明的 Helper 持续绑定。
原生 AIR 编译器先采用第一个有效动作，重复无碰撞纯视觉定义即使时间不同也不覆盖首个。只接纳两份均完整可解析、无碰撞声明的重复视觉动作；不放开不同碰撞定义或损坏源。旧等效定义规则保留。
私有原包五角色重编译，仅 Krizalid 动作 7060 新增该选择，首定义 12 帧声明，原有图集包含所有引用。四条双方互换轻重真实命中路径分别 258/260/258/260 推进帧至双方恢复站立，每条 6 个持续绑定实例、126 次投影、3 次命中结算，逐帧恢复重放一致，伪造目标身份拒绝。本次未专门触发冻结分支。
```
PYTHONPATH=tools/MugenImporter python tools/Q376/compile.py <original-archives> <pinned-engine> <baseline-private-data> <output-private-data>
dotnet run --project tools/Q377/Check -- <output-private-data>
```
角色原包、图集和私有生成库不随源码发布。
