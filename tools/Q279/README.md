# Q279：借态来源伤害、气量与停顿的动态表达式

Q278 的来源接触绑定保留了原版表达式，本轮使其中的伤害、双方气量和攻击方停顿可由经过认证的原版绑定及显式提供的寄存器独立计算，再核对原生碰撞后实际支付。支持该绑定所需的数字、var/fvar、helper var 重定向、加减乘、floor 和 ifelse；未知语法、缺失寄存器、篡改绑定和无效支付值拒绝。原始攻击值与伤害结算分开：后者使用原生攻击倍率、基础攻击、最终防御以及活体剩余生命边界，独立四舍五入。该接口不直接修改正式对战生命或气量。

实际源角色同一授权特瑞镜像的 1550/1551/1552 物理输入链，五个初始距离、双席。增加只读探针，读取角色控制器执行及 charUpdate 后、globalCollision 前的寄存器、辅助对象、Raw HitDef、倍率和生命；不写入任何原版状态。与 Q275 无新增探针的同版本原生程序使用同一十个物理输入带，全部 5,206 原生日志行除新字段之外完全相同。实际接触均见 var(12)=0、var(28)=1、var(40)=0、helper(40000) 的 var(0)=0、moveContact/moveReversed=0。源表达式给出 96/9 原始伤害、46/15 气量及 11/13 停顿；碰撞时原生倍率及防御产生 74 或 77 实际伤害，两类均在下一帧实际生命与气量变化中匹配。上述寄存器与倍率是宿主调用方仍需提供的真实观测值，不是自主执行全局状态的成果。守防支付只核对原生 HitDef 字段，不冒称已完成实战防御支付；未支持反波、MAX、KO、同时命中、多目标或后续原生气量清除逻辑。原版观测值未作为逐帧修正输入。

## 复跑

1. 按 Q275 README 获取同一原版授权 ZIP、固定版本 Ikemen 和未额外观测的 Q275Native.test；生成私有 binding，并保留原始十组物理输入及日志在 plain-<gap>-<seat>。
2. python tools/Q279/native.py --engine <pinned> --archive <private Terry ZIP> --out <private observer build>，按 Q275 原生编译方法构建为 Q275Native.test。用 Q275/native_check.py，逐一向探针传入原版冻结 tape，输出到 observe-<gap>-<seat>。
3. python tools/Q279/verify_observers.py --evidence <private evidence>。
4. dotnet run -c Release --project tools/Q279/PaymentCheck -- <private binding JSON> <private observer logs...>。Binding SHA256 为 5d9ea3e20d9666a416ee9d8d95613a0c9a4c605b490bf65529d83465679b7295。
5. Q278 WakeCheck 同样能读取附有新增字段的原生观察日志。全套正式游戏未纳入本轮狭窄候选门禁。

无需公开原版素材、私有 binding、原生日志或二进制。下一步应由真实根控制器和动作宿主提供接触前寄存器、运动、资格与倍率，消除这个可信外部输入边界。
