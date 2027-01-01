# Q342A：正状态源 Pause 控制器

固定原生 compiler_functions.go 的 Pause 求值顺序为 time、movetime、pausebg、endcmdbuftime；bytecode.go 执行后返回 false，char.go setPauseTime 将新请求放入缓冲，system.go 在下一世界帧字符动作前启动。此阶段只允许 CNS 自属根正状态、时间 1～600、零根移动预算、默认暂停背景及结尾输入缓冲；重定向、借用状态、命中停顿内或未授权宿主拒绝。明确的正状态来源回执保留实际状态、控制器位置、行号、状态时间、世界帧、根身份与已求值参数，并核对来源银行。旧 -3/-2 回执序列化保持兼容。

同一请求帧的其他控制器正常执行，下一帧才进入共享暂停域；已验证助手、特效、道具与计量器处理沿既有边界。多个正状态请求、与负状态请求冲突、双根同时请求原子拒绝而不虚构原生仲裁。尚不支持正状态非零 movetime、SuperPause、实际原包超杀，原包银行重编译仍需要合法来源。

合成角色由真实 X 指令选择状态 9000，在 Pause 前写入动态 duration，同帧 PauseTime=0 的后续变量和位移继续执行。普通/计量器各 10 帧，1 帧时长路线 9 帧，600 帧时长路线 608 帧，验证精确计时、源位置、双方冻结、恢复、逐帧回滚。另测未授权入口、负正重复、同根两正、双根竞争、0/601 时长、伪造世界帧与控制器位置拒绝。

```
PYTHONPATH=tools/MugenImporter python tools/Q342A/make_fixture.py <fixture> <pinned-engine>
dotnet run --project tools/Q342A/Check -- <fixture>
dotnet run --project tools/Q342A/Check -- <fixture> --meter
dotnet run --project tools/Q342A/Check -- <fixture> --legacy
dotnet run --project tools/Q342A/Check -- <fixture> --both
# 生成 ambiguous / twice / invalid / one / maximum / overflow 变体；
# 对应 --ambiguous / --ambiguous / --invalid / --one / --maximum / --invalid。
```
