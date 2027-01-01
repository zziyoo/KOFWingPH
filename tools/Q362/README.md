# Q362 — 普通投技捕获后的源打击与受击恢复

在已核实的普通投技捕获时间线内，允许发起者真实局部 S,NA HitDef 激活。激活时不支付；仅在实际 AIR 攻击框与当前借用受投动画受击框相交，且原生 hitflag、HitBy、目标身份及 juggle 合格时，交给共通 HitDef 结算器。受投目标已处于 fall 状态且已获得发起者的 juggle 账；零命中计数捕获不构造虚假的先前普通支付。真正命中时结束捕获并切换至受投者自己的 5020 状态；保留原借用 AIR 直到自身受击头部更新动画。

保留完整捕获输入时间线和普通支付凭证；重新构造程序从入口重放并核对实际付款记录。普通支付只经过共通下一帧支付，不由投技直接再扣一次。只开放这一有界普通攻击移交；任意投技组合、同时碰撞/相杀、GP、计量或其他未链接接触仍拒绝，不代表客户端已经完整可玩。

原包草薙京前+Y 对古利查力度，双方换位：捕获 tick1，tick2 激活真实 S,NA，tick31 实际 AIR 第5元素相交；100点伤害，1200→1100，独立攻击者剩余暂停4及受击暂停10、±4.5/-5.5速度，juggle 15→15（实际代价0）。进入5020，倒地、起身直到 tick150，双方恢复站立，共302帧逐帧回滚；重建程序验证未支付的转移检查点和完成检查点，篡改命中凭证拒绝。固定引擎来源核查 char.go 的 getJuggle/addId 及落体前后扣减规则；未新增原生二进制逐帧、Godot视觉或实机测试。

```
dotnet run --project tools/Q362/Check -- <private-data-root>
dotnet run --project tools/Q361/Check -- <private-data-root> pause-throw-banks
dotnet run --project tools/Q360/Check -- <private-data-root> pause-throw-banks
dotnet run --project tools/Q360/Probe -- <private-data-root> multi-throw-banks
```
