# Q278：来源接触入口与归还自身共通状态

Q277 的借态双角色执行接续至原角色自己的 5120 起身、0 站立和最后一帧投技保护到期。在原版特瑞镜像实例中，起身 AIR 时长及退出保护来自真实角色源，且与固定版本原生引擎的属性位、默认保护时长和顺序对应。接触后受击方每帧位置、状态时钟、AIR 所有权、动画帧、控制状态、两个保护槽及双方推挤位置独立重演，不使用原生输出逐帧修正。

## 范围与入口

- `SourceBorrowedContactGate` 从经过校验的原版 HitDef 和 AIR 生成首个有效攻击帧的窄入口：来源/接收角色标识、origin/动作/HitDef id 和攻击方上一时钟、显示帧、可接受的受击姿态与 Clsn1/Clsn2 接触。仅当前证明过的首活跃帧、非 MAX、无额外 helper 停顿及已满足源触发器分支；命中 X 速度和双方停顿由源字段构造，不在调用方手填数值。原版实际候选位置、调用方 eligibility/guard/contact/reversal/var/辅助变量仍是可信宿主输入，尚未独立执行此前的命令识别、动作移动、完整碰撞资格、全局控制器、helper 或伤害功率公式，不能把这个窄门禁等同于完整攻击主机。实际原生 HitDef id 30 来源及双方停顿已核对。
- `SourceOwnedWakeProgram` 在同一逻辑帧消费已通过双角色重演的 SelfState，进入接收方自身 AIR/状态；检查活体主角色、零地面位移速度的受限归还路径，然后按来源动画时长、保护计时顺序与中立姿态推进。原版 sysvar(2) 非 1～12 分支由实际 5120 路径证明，但具体 0 是本次受限调用值，未假称单独观察到寄存器。接收方 mode0 由实测确认。视觉 PalFX/AfterImage、HitFallSet 的目标关系和其他通用状态分支不执行。两个候选照常进行共通推挤，回执均从独立可信入口完整重算。完成点为站立可操作且退出保护自然失效。
- 仍是同一授权源角色双方镜像、固定场地 ±160、等权/局部坐标、无新输入、无换边范围，未纳入正式游戏主机或整角色。

## 复跑

先按 Q277 获取私有 pair/binding/body 和原版十组真实物理接触日志（50/75/100/125/150 双席），再生成：

- `python tools/Q278/product.py --archive <private ZIP> --engine <pinned engine> --pair <private pair.json> --out <private wake.json> --wake 5120 --idle 0 --mode 0 --sysvar 0 --prior 5110`；SHA256 `8d6179056b33dfc83c6d545c8e61a5d4fbfdea74f5666d09b0642b80ae6e0240`。
- `python tools/Q278/contact_gate.py --archive <private ZIP> --engine <pinned engine> --pair <private pair.json> --out <private gate.json> --origin 1552 --entry 5620 --receiver 0:0 --receiver 5050:5050`；SHA256 `962518a393e54270ff91174465bd912aa28bfdb99382192764e50356ff7d7d74`。
- 构建 `dotnet build tools/Q278/WakeCheck -c Release`，执行 WakeCheck 参数为 wake.json、pair.json、contact.json、terry-mirror.json、gate.json、十个原生日志。初次 Core 编译一条既有 CS8602 警告，无错误。
- 新鲜实测与同一编译原生程序的冻结物理复跑共两组，每组 5,206 个原生输入/状态采样完全一致，十次物理实际接触、1,016 帧双角色重演/恢复（其中 340 帧自身起身及站立保护计时），10 次推挤、10 次可操作归还、10 次原生观察到的一次性伤害支付、100 个篡改回执/分支及 130 个无效接触候选拒绝，错误来源产品拒绝。因此两组共 2,032 帧重演、20 次可操作归还、460 次无效候选/回执拒绝。另独立编译两种未支持的起身分支和 AIR 均拒绝。
- 原版私有素材、生成产品和观察日志均未入 Git；main 不变。下一阶段优先独立执行接触前来源动作以及可信调用方资格和动态伤害/气量结算，从而拆掉该窄入口的外部已知条件。
