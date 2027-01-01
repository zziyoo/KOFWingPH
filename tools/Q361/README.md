# Q361 — 受投独立命中暂停与源 TargetState
允许零命中计数普通投技的有界独立受投 HitPause；从真实 HitDef 与发起方版本计算初始剩余暂停（原生 Max(1, authored+legacyFix)-1），不把独立投技变成普通受击支付。状态头部在冻结结束后初始化，输入缓存与受投 HitBy 冻结和根扫描事实一致；投技方继续执行并可在冻结的目标扫描前应用一帧绑定。保留待初始化状态，动画和状态时间独立暂停。受投暂停凭证与原包 HitDef 及版本重新核对，旧零暂停路径兼容。
编译真实普通投技 P1StateNo 可到达的成对投技控制器中的 literal TargetState（默认唯一目标选择）；受投 H 图包括该实际目标，不能任意借用不相干状态。配对扫描中发起者真实请求先于受投者执行，核实源站点、已捕获唯一目标、未冻结和同一所有者；改变受投状态并延迟到其本帧扫描时运行头部，保留原借用动画至实际 ChangeAnim2/SelfState。暂不接纳同帧绑定、支付、目标状态转移的未验证排列。
实际古利查力度前+Y/B 对克隆零双方交换（-18/+18），捕获时 hitpausedefender=3，剩余冻结两帧；六处单次绑定、前+B 转身、发起者头部加气60、两处 P2 Explod 参数及震屏、TargetLifeAdd -95（1500→1405），810 中真实 TargetState 821 触发受投者实际 SelfState5101，再经 5110/5120 恢复自己站立。源 TargetState 保留当帧控制器凭证；依然无虚构普通 HitDef 支付。四条路径完整回滚、重新构造独立程序从完整检查点继续运行，篡改历史支付拒绝。
未实现冻结时的任意未链接状态转移、草薙京前+Y 后续普通 HitDef、计量投技、KO 或多控制器同帧复杂排序；没有声称新增 native binary 或 Godot 渲染测试。
```
PYTHONPATH=tools/MugenImporter python tools/Q361/compile.py <private-data-root>
dotnet run --project tools/Q361/Check -- <private-data-root> pause-throw-banks
dotnet run --project tools/Q360/Probe -- <private-data-root> multi-throw-banks
dotnet run --project tools/Q360/Check -- <private-data-root> pause-throw-banks
dotnet run --project tools/Q359/Check -- <private-data-root> pause-throw-banks
dotnet run --project tools/Q358/Check -- <private-data-root> bind-banks
dotnet run --project tools/Q357/Check -- <private-data-root> throw-banks
dotnet run --project tools/Q356/Check -- <private-data-root>/banks
SOURCE_ACTION_ENGINE=<pinned-root> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```
