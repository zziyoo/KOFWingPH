# 特瑞第三套 RB2：整批可玩候选

本页保留原候选阶段说明；本机安装、源码恢复、426 与资源门禁的最新状态以 [R18-F 收尾记录](R18F_CLOSEOUT.md) 为准。

本增量以 4ce50fd8ea3a0a61c2b1af3d64550efe1fbf6f77 + R18-C 累计 + R18-D + R18-E 为基线。未纳入性能实验、未部署正式包、未推送。第 3 格对应原 var(10)=1 的 RB2/Fatal Fury。原第 1/2 格的键位与已有攻击动作不变；三个模式都增加独立的原 Start 挑衅。RB2 复用模式 2 的同源图集，不新打包第三份。CPU 对阵按 roster 中可选的 cpuRivalId 定位，避免加第三格后悄悄改变旧两套互为 CPU 的搭配。

| RB2 入口 | 状态 | 原依据及行为 |
|---|---:|---|
| 236A/C 能量波 | 1050/1060 | CMD 1170/1185，原 1/2 共用，NumProj 限制保留 |
| 214A/C 突进拳 | 1100/1110 | CMD 1201/1214，复用已移植本体 |
| 214B/D 跃进踢 | 1300/1310 | CMD 1228/1241，复用已移植本体 |
| 41236B/D 火焰踢 | 1600→1601 / 1610→1611 | CMD 990/1004；Terry-S.cns 4369–4786。首段低打，打中或防住才进入二段（共用 AIR 1601）；空挥正常收招 |
| 623A/C 双重重击 | 1700 | CMD 1110/1125；Terry-S 4795–4980，Arrange 原默认开启。两个输入是同一个动作，两击分别结算，第二击必须站防，额外 AIR 1701 |
| [2]8+A/C 倒跃踢 | 1200/1210 | CMD 196/201、1255/1271；Helper.cns 2182/2193/2394。下方向族连续至少 30 逻辑帧，符合者先于起跳；火焰踢第二段 E6+1 至 E7−1 可直接取消 |
| 普通/强/MAX 能量喷泉 | 3000/3010/3050 | CMD 595/609/623、833/847。保持现有项目的拳键；RB2 辅助体用 AIR 3021 和该 AIR 的有效框，旧两套仍用自身 AIR |
| 236236B/D 能量灌篮喷泉 | 3300 | CMD 893/909，1000 气且非 MAX；Terry-H 2921–3305。俯冲真命中才绑定，落地后释放 1 个 3120 实体；被挡与挥空走 AIR 1415 |
| 236236B+D / 爆气后 236236B/D | 3350 | CMD 733/749/765。未爆气双键 3000；爆气后单键 1000，同时结束 MAX；Terry-H 3361–3801，俯冲真命中才进入落地段，释放 5 个 3160 实体 |
| 挑衅（T/Y，手柄 Back） | 160 | CMD 326/1487、Terry.cns 7–37。53 帧无攻击；第 33 逻辑帧起可响应新操作。可重绑，旧键已占用则不抢键；手柄 Start 仍是暂停 |
| 普通拳脚/6A/3C/C&D 投/AB/CD/ABC | 共通段 | 直接沿用当前拳脚、特殊技、投技、回避、超重击和爆气。详细 ID 在 route-audit.json |

RB2 映射 16 个原始必杀/超杀入口状态本体，不重复计同状态的不同按键。原 Power Dunk 1400/1410 只在模式 0/2，未填进 RB2；High Angle 与 Buster Wolf 留在原有两套 NewKOF 模式。原 EX 的前跃 110、原地闪避 720 和主动蓄气 760 属另一套通用规则，不自动改全局控制，也未发现其中还有一个特瑞专属攻击 State。原作 AI 选招不在此次移植内。

新必杀显式 5 帧预输入，超必杀及挑衅 0。出招表从同一套实际定义读取。配置新增可选的下方向族蓄力、真命中分支、接触修正保留、空中打击绑定和非攻击动作提前还权。没有把招式绑人伪装成普通投或重复扣血；依已结算攻击实例与当前动作时钟来释放。素材只读固定 SHA 原包，在原授权素材上重生。原始 ZIP、图集、音效不在交付包。

还原已核对的攻击、音效、有效框和直接玩家入口，不是 MUGEN 任意控制器完全兼容；未逐像素重做原 AfterImage 残像、EnvColor 背景闪白及屏抖，冲突的共用系统沿用 NewKOF 规则。未运行原 MUGEN/Windows 逐帧 A/B，不把 Linux 调通当 Windows/Vulkan 或正式导出验收。

## 复跑

应用 C 累计、D、E 并生成 C/D 配置后，施加本补丁。工作树必须有同源 Terry 私有 ZIP 和既有已导入图集。

    python tools/R18F/build_rb2.py --report build/r18f/rb2-report.json --write
    python tools/R18F/audit_rb2.py --baseline <prior-C+D+E> --out build/r18f/route-audit.json
    dotnet test tests/BattleCore.Tests/BattleCore.Tests.csproj
    dotnet build NewKOF.csproj
    <Godot-Mono> --headless --editor --path . --import
    python tools/R18F/client_smoke.py --godot <Godot-Mono> --out build/r18f/client

运行结果和范围由候选包验证摘要记录；不改生产包，不附原资源。
