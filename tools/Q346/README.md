# Q346：通用借用受击状态来源图与候选编译

从实际 DEF 选中的正状态中，以可编译的字面 HitDef.p2stateno 和默认/显式 p2getp1state=1 为外国受击入口，沿 H 状态间可编译的字面 ChangeState 递归。SelfState 返回接收者自己的状态库，不作为外国可达边；动态目标、p2getp1state=0、非 H 中间状态、重复定义或编译失败均不能贡献可达性。先发现候选，再按完整编译体重算可达性并移除断开的新身体；C# 加载器以编译后的控制器独立复算，拒绝不连通的 H 状态。旧有明确定义的普通受击和已有借用路线保持原状。

原生 ChangeAnim2 使用 state owner 的 AIR 和受击者自身 sprite；保留 elem、elemtime、value 的原生求值顺序及 EnvShake 的 time、ampl、phase、freq。此阶段仅编译候选并验证源归属，未连通动画 owner 和环境震动宿主，运行时仍明确拒绝；不开放新的 H 状态进入普通宿主，不创建虚假伤害。

实际特瑞原包 197→208 个正状态，11 个新的源图状态（5610–5616、5620–5622、5692）均无控制器静态拒绝，既有 197 状态逐一不变。真实轻重灌篮的第二次命中仍在 tick 58/63 原子拒绝，实际第一段已支付 61/54，第二段 115 仅候选。合成断边、SelfState、接收者自身 owner 伪造均拒绝，5 个旧角色银行解析通过。Q343 468 帧和特瑞镜像弱 Burn Knuckle 127 帧回归通过，Python action-bank 37 项通过。无原生二进制新实测、不宣称完整角色或实际外国动画渲染。私有原包及银行不提交。

```
PYTHONPATH=tools/MugenImporter python tools/Q346/make_fixture.py <fixture> <pinned-engine>
dotnet run --project tools/Q346/Check -- <fixture>
dotnet run --project tools/Q346/Check -- <new-Terry-bank> --actual
dotnet run --project tools/Q344/Check -- <private-five-banks> dunk hit 35 --strict --expect-borrowed
dotnet run --project tools/Q344/Check -- <private-five-banks> dunks hit 35 --strict --expect-borrowed
```

下一步独立保留状态 owner、AIR owner 与精灵 owner；按原生 AnimExist 当前 AIR 表、SelfAnimExist 自身表读取，回滚时核对来源，ChangeAnim 回到自身 AIR，SelfState 只更换状态库而不擅改动画。再接通实际借用命中、支付、回合恢复，随后多类型判定、独立消波框及反射归属。无空防，main 不变。
