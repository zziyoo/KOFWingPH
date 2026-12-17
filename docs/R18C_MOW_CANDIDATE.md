# R18-C 第二批候选：特瑞模式 2 MOW 能量冲撞

基线：`4ce50fd8ea3a0a61c2b1af3d64550efe1fbf6f77`。只在云端分支工作；未推送、未接触正式包或玩家设置。补丁累计包含第一批默认模式 1500/1510，不要叠加应用两份累计补丁。

## 可玩内容

- 模式 2 弱/强入口为 `41236B/D`，分别进入 1550/1560；入口 5 逻辑帧预输入，不改变局内方向序列期限。待机只可直接进入首段。弱支线 `1550→1551→1552` 每次单独 `66B`；强支线 `1560→1561→1552` 每次单独 `66D`。强第二段使用原版 AIR 1551，而非虚构 AIR 1561。
- 有效动作时钟从 0 开始。1550 捕获 2–14、执行 10–14；1560 捕获 3–21、执行 17–21；二段共同捕获 1–11、执行 10–11。HitStop 可捕获，但不能在冻结内推进动作。不能用一次按键触发两个派生。通用预输入、方向检测和其余取消链未改；派生状态专用、没有独立 5 帧预输入。
- 首段命中地面是站立硬直和击退；空中才按原版速度击飞。第二段击飞；第三段命中走 5620 素材 → 5621 飞行 → 5622 倒地滑行，不弹墙、不自动受身。空中阶段按原版保护，地面滑行没有额外免疫；第 20 tick 停止横移并切换 5110，第 32 tick 后生还进入起身，KO 保持倒地。特瑞两模式使用同源 5620、5621、5110 AIR；缺少专用素材的其他角色仍用自己的通用受击表现。
- 原版资料：Terry.cmd 弱强分支及 66 指令；Terry-S.cns 3702–4363（动作、HitDef、变量、命令锁存及切状态）；common_kof.cns 3159–3241（对手三个状态）；动作判定与音频来自固定 AIR/SND。原 ZIP SHA256 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`。
- 当前候选移植玩家输入路径，没有把源码中的 AI 专用自动触发移植进玩家分支，也没有以原版 AI 分支替换现有 NewKOF AI 策略。底层仍使用现有 NewKOF 伤害、地面气力和特效系统，不把原版数值分析当逐帧原版实测。人工先后按键范围、姿态改变与原生窗口仍需用同指纹 IKEMEN 做两席对照。Power Dunk 不在本批内。

## 应用和验证

在基线与已经生成的正式 R18-B 角色资源上，从项目根目录运行（不分发专有资源或生成的游戏资源）：

```
git apply --check newkof-r18c-cumulative.patch
git apply newkof-r18c-cumulative.patch
python tools/R18C/build_charges.py --write --report build/r18c-default-source.json
python tools/R18C/build_mow.py --write --report build/r18c-mow-source.json
python -m unittest discover -s tools/R18C -p "test_*.py"
dotnet test tests/BattleCore.Tests --filter "FullyQualifiedName~R18CMowTests|FullyQualifiedName~R18CChargeTests|FullyQualifiedName~MoveListPageTests|FullyQualifiedName~R15TrainingTests"
python tools/R18C/mow_client_smoke.py --godot <Godot executable> --out <new directory>
```

要求本地授权的原包位于 `local-mugen/terry.zip`，此前 R18-B 两模式素材保持完整。分别用 Godot 实际双席输入核查动作、SFX 事件、错输入和空挥；Windows/Vulkan、原版运行对照、历史夹具缺项和正式包仍需要独立验收，不声明通过。性能无已验证改进，本批未包含性能改动。
