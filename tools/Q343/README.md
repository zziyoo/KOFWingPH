# Q343：暂停期间源负状态助手新生

固定原生引擎的 Helper 控制器先分配子角色、设置 pausemovetime，再执行 helperInit/actionPrepare；CharList.action 的索引循环会处理本帧追加的演员。已有且消耗正暂停移动预算的 KeyCtrl 助手，可以在自己的 -1 控制器中产生具有正暂停移动预算的新 KeyCtrl 助手。新成员本帧运行自属状态头和正体，并消耗一帧预算；新生负状态选择、零预算、无 KeyCtrl、递归新生、攻击碰撞及未证实的效果保持原子拒绝。分配账目须全数对应真实执行记录，存活成员核对预算，允许经过实际 DestroySelf 的同帧退役。

实际私有原包重编译后，特瑞轻重波用原始物理输入验证对古利查力度的独立助手命中和站防，分别 158、162、71、77 帧（共 468 帧）。命中伤害 84/107，防御磨血 9，根加气 78+109、对方 15，命中和防御各只有一次真实支付；命中路线各有 12 帧源 Pause、12 次同帧助手分配，双方最终恢复站立。每个世界帧进行快照恢复重放核对。本阶段没有新原生实机对照，不宣称完整角色或完整客户端。

```
dotnet run --project tools/Q343/Check -- <private-five-banks>
dotnet run --project tools/Q343/Check -- <private-five-banks> --strong
dotnet run --project tools/Q343/Check -- <private-five-banks> --guard
dotnet run --project tools/Q343/Check -- <private-five-banks> --strong --guard
PYTHONPATH=tools/MugenImporter python tools/Q343/make_fixture.py <fixture> <pinned-engine>
dotnet run --project tools/Q343/Nested -- <fixture>
# 生成 zero/no-key 变体，使用 --refuse 验证不允许的出生原子拒绝。
```

无私有银行或素材进入提交。通用碰撞、其他助手出生形态、非零根暂停预算和 SuperPause 仍需进一步验证，无空防。
