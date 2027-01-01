# Q376 通用真实指令矩阵与旧版控制器兼容
从五份私有原包的真实 CMD 读取方向指令，使用固定中央距离及较远距离，输入后持续推进至双方恢复控制。可交换左右席位；不注入选招或 HitDef，不把拒绝当成成功。正常执行、付款帧与拒绝边界均检查确定性，拒绝必须原子回退。
本次接通普通根角色 PlayerPush 的 value，保留每帧复位、暂停和命中停顿语义，其余参数及不受支持的 Helper 域继续拒绝。旧版 CNS 对明确错误拼写 fall.recver、guardpausetime 兼容模式只忽略有界数值，不覆盖正确字段。浮点正十进制底数依原版浮点幂路径计算，动态整数幂保持拒绝。修正仅含 p1stateno、之后执行 TargetState 的原生投技借用状态可达性验证；不表示已支持该投技实战。
使用方式（所有角色原包、动作库、图像私有，不提交）：
```
PYTHONPATH=tools/MugenImporter python tools/Q376/compile.py <archives> <pinned-engine> <baseline-private-data> <output-private-data>
dotnet run --project tools/Q376/Check -- <output-private-data> --quick --both
```
`--role 3` 可单独验证克隆零；`--strict` 检查每一帧回滚。矩阵保留明确的尚未支持的路径，包括持久 P2 特效绑定、命中后 TargetState 及部分特殊命中优先级；尚非完整角色导入或完整实机验收。
