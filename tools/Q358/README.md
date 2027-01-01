# Q358 — 双方投技入口与有序 TargetBind
在 Q357 实际源捕获凭证之后，首次正状态扫描执行双方延迟入口，受投者使用投技发起者编译的 H 状态和 ChangeAnim2 借用 AIR。仅配对主机能授予这条捕获时间线的角色、状态及帧权限；普通攻击、助手、无权直接调用等不能借用投技入口。
按固定引擎 TargetBind 默认 id/index=-1、time=1、二维 pos 的原生参数顺序编译；只承认这一帧持续、已知唯一受投目标的绑定。原生 A 根先于 H 根 actionRun，在发起者执行控制器并更新位置后，将实际绑定效果按发起者朝向投影到受投者位置，复制对应速度，在后者动作扫描之前更新原生事实；受投者本帧不重复积分位置。未续约时下一帧不再施加绑定，但保留最后位置。只允许不受支持的释放运动之前的有界路径。ScreenBound 只支持实际原包的 movecamera=1,0 展示请求，留存控制器效果，不冒充已经接入渲染或相机。
快照保留原始独立捕获凭证、初始配对检查点及实际输入时间线，恢复后重放已验证帧并核对整个检查点。现为候选验证主机，逐帧重放校验非最终实时性能方案。无普通或空中受击账、无提前伤害或加气。源代码保留后续 TargetLifeAdd 和未支持控制器边界。
验证命令：
```
PYTHONPATH=tools/MugenImporter python tools/Q358/compile.py <private-data-root>
dotnet run --project tools/Q358/Check -- <private-data-root>
dotnet run --project tools/Q357/Check -- <private-data-root>
dotnet run --project tools/Q356/Check -- <private-data-root>/banks
SOURCE_ACTION_ENGINE=<pinned-root> PYTHONPATH=tools/MugenImporter python -m unittest discover -s tools/MugenImporter/tests -p test_action_bank.py
```
原包克隆零前+Y 两席，实际 810/820 入口、借用动画及全部七处绑定控制器，核对实际源帧、世界坐标、绑定空窗、无支付和回滚；篡改受投者位置无法继续。第49个推进后的下一帧遇到原包发起者第13个动作元素 EnvShake 未链接；没有冒充投技释放、实际伤害或起身恢复。草薙京、古利查力度的其他绑定时间或目标效果需继续实现。无新原生二进制逐帧或 Godot 实机对照。

最终 Q358 双席98帧，Q357 16帧，Q356 414帧以及 Python 42项通过。完整历史测试未运行；每个捕获路径的旧银行缺少 TargetBind 时仍原子拒绝。
