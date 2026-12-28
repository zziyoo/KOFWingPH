# Q138-K　Helper 结算、起身和双方站立普通技

唯一父提交 `ea09baa096dec7c62837b548a7747d5bf838284d`。KyoOrochiType 对 Krizalid 的隐藏首局入口现在支持一次真实 Helper 命中后继续对战。**完整角色最终链接仍为 0/5**。正式名册、可见性、默认入口和 main 均未修改。

## 同一局的时间线

采用 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0` 和两个授权 ZIP，均为槽 1，随机种子 1，双方出生在 −60、60，京初始气量 1000，对手 0。下表和正文均从第 0 拍开始计数，数对一律按京、古利查力度排序。每种输入都交换座位重跑，两套执行器只共享物理输入方案和源材料。原生日志只供检查程序读取。

* 从 5900 开场进入控制。京在 184 前、185–196 后、197 前、198 X，198 进入 2000 并耗气 1000，232 进入 2010，246 创建 2020。对象在 248 取得目标，249 结算一次，受方生命 1200 → 950、气量 0 → 150。对象共写入 21 次父绑定，于 298 销毁。
* 受方在 269 进入 5030，287 经 5035 到 5050，314 落地，317 反弹，338 倒地，368 起身，385 由 5120 回到 0。京先于 316 回到 0。386 开始双方真实前走，松键后再按 X。没有重建战斗、修正坐标或重置生命、气量和随机状态。
* 近组双方分别走 44、59 拍，另一组走 51、52 拍。后者京出拳落空，古利查力度同一间距可以打中。由源 AIR 攻击框与受击框、浮点位置和执行时点决定碰撞。防守方从 475 按后 14 拍。

| 双席方案 | 起身后原生与 Core 结果 | 结束生命 | 结束气量 |
|---|---|---|---|
| lead | 京先拳，477 付款，498 受方恢复。古利查力度走近还击，568 付款，593 双方恢复 | 970 / 927 | 34 / 184 |
| reply | 古利查力度先拳，477 付款。京 502 恢复后再出拳，565 付款，586 双方恢复 | 970 / 927 | 34 / 184 |
| repeat | 古利查力度 474、562 两次出拳，477、565 各支付 30 伤害，590 恢复 | 940 / 950 | 36 / 192 |
| whiff | 京 474 空挥，482 收招，无扣血加气。古利查力度 525 出拳，528 付款，553 恢复 | 970 / 950 | 18 / 171 |
| counter | 古利查力度在 476 打断京 200 的第一动作，京随后还击。两笔结算同 reply | 970 / 927 | 34 / 184 |
| guard | 京出拳，古利查力度站防，476 格挡，477 加气，497 恢复 | 1000 / 950 | 8 / 156 |
| reverse | 古利查力度出拳，京站防，476 格挡，477 加气，503 恢复 | 1000 / 950 | 9 / 160 |
| trade | 原生 478 双方同时命中，479 两笔付款。Core 在 476 的第二方输入前止步，拒绝本拍，不提交半笔 | 原生 970 / 927 | 原生 34 / 184 |

## 来源与结算

[产品生成器](../../tools/Q138/session_product.py)复用已有编译器、Q74 防御生成器和 Q137 身份校验。验证 ZIP、角色产品和引擎文件摘要、站立体积、方向命令、HitDef 默认值、原始站防动作、动画、精灵、声音、火花和摩擦。两人都没有相关 Width 覆写，距离至少 69，原始尺寸盒分离。仅在该证据下允许受击框之间有交叠，保留最小间距和墙边拒绝。

* [ParseParentCastSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.CastSession.cs) 在 Q137 加载器之上单独启用，经 `BattleSimulation.ForActualMixedSession`、`CreatePublicOpeningStart`、`Step` 执行。新快照协议为 `Q138/C/HelperThenRoots`。起身交接要求有已付对象记录、销毁时点、返回时点及两个实际 0。双方保留同一历史收据。它占四次接触上限中的一席，生命投影仅从原始对象记录扣一次。普通拳从原气量余额继续，接触与下一拍付款分离，受击退出后按顺序归档，验证源激活、碰撞几何和动作时钟。
* [普通攻击会话](../../core/BattleCore/Combat/SourceActualNeutralProgram.Mixed.cs)保留单一有效反应，只接受已实证的单方破招。京第一动作无攻击框，其 200 被打断时保留真实前态与当拍 AIR。攻击方回到 0 时清掉 MoveHit、MoveGuarded 和 MoveCountered，目标关系延续至受方离开 H。古利查力度起身后保留的 fall_time 为 101，下一次受击或挡防重置为 0，历史收据仍有效。
* [站防执行](../../core/BattleCore/Combat/SourceActualNeutralProgram.CastGuard.cs)复用公共 120、130、140 和 150、151 的程序。按实际 HitDef 执行零削血与双方加气，保留原生 ghv.guarded。复算碰撞、冻结、滑行及收招。京的 −2 在 MoveType H 触发时发出 AfterImage 请求，普通受击和站防都发布实际 ForceFeedback 请求。请求不代表已渲染残影或驱动硬件。

## 验证和复跑

[原生探针](../../tools/Q138/native_session.py) 在独立的无图形引擎副本中从开场运行 16 局，各 600 拍。两次新采证的主摘要一致。第二次还直接记录 AfterImage 和 ForceFeedback 已求值的请求，避免再次执行触发器或参数表达式。

[Core 检查](../../tools/Q138/SessionCheck/Program.cs) 在每次 Step 前保存，并从该存档再执行一次，比较新存档字节、事件、请求和原输入状态。重要交接点还重新解析加载器。原生未做存档恢复。核对双根状态、前态、时间、控制、AIR 当前和显示元素、坐标速度、朝向、生命、气量、停顿、变量、共享随机种子、队列、声音和特效寿命。起身后逐拍比较接触标记、目标及反向关系、待付、震动及受击时钟、状态类型、MoveType 和 sysVar(1)。

原生共 9,600 拍。Core 比较 14 × 600 + 2 × 476 = **9,352 拍**。另 248 拍仅原生执行。比较范围内共 16 笔 Helper 伤害、18 笔普通伤害、4 次格挡、2 次单方破招、336 次父绑定、16 次销毁。按原生种子逐拍反推 240,481 次共享随机抽取。逐拍核对 27,192 个已求值的调试参数、410 个 ForceFeedback 和 356 个 AfterImage 请求。负例涵盖篡改产品、交换产品、错误种子与场距、跨协议、前序付款丢失或更改、重复入账、过期目标及计数、伪造接触框和时钟、未接入按键、竞争攻击和 600 拍上限。对双方存档同步改写并重算配对摘要，再检查下一步拒绝。

按 [Q137 私有准备命令](../integration-q137-k/README.md) 生成 pair0.json、subject.json、peer.json、cast.json 和 fall0.json。A 为授权 ZIP 目录，E 为干净引擎树，P 为工作树外的私有目录。需 Python、可编译 Go 引擎测试的环境和 .NET 8。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
for seed in 0 123
do
  PYTHONHASHSEED=$seed python3 tools/Q138/session_product.py --engine "$E" --archives "$A" \
    --subject "$P/subject.json" --peer "$P/peer.json" --out "$P/session$seed.json"
done
cmp "$P/session0.json" "$P/session123.json"
python3 tools/Q138/native_session.py --archives "$A" --engine "$E" --out "$P/native138"
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q138/SessionCheck -- \
  "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json" "$P/native138"
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q138/LegacyBytes -- \
  "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json"
```

[LegacyBytes](../../tools/Q138/LegacyBytes/Program.cs) 仅调用冻结 ABI。对父提交的 Release Core 和候选 Core 使用相同检查程序，按顺序散列各局初始存档和逐拍存档、事件及请求。下表三项旧路径摘要都与冻结值逐字节相同。Q133、Q137 和默认路径的命令见上方 Q137 链接。旧路径重跑 Core 时使用已保存的私有原生记录。

| 对象 | SHA-256 |
|---|---|
| 新防御和尺寸产品，种子 0、123 一致 | `65ef7bbd51d28bec78d9d0b71e7c46ebcafa3b60b71aa2fd18d0d34339d3efcd` |
| 16 局原生主观察字段，含 LEDGER | `799aff86ca9fad09cb9444cce1b33ac7a5ad246538058b7c7cb71272cb31fbf4` |
| 原生 REQUEST | `a6f55abf9721fd03cc0051d679a38b3c89ef33c33b6c293f7901c531d8bb1abb` |
| Q133 共 3,488 拍 | `EA8880F45BF95E762DDAC73B64DED66999D9FACF33CCCF8B6857FF51D3490B63` |
| Q137 共 4,360 拍 | `D52B9D90ECE579B63BEB9ED8D17FC9BBED563AFF9ADAAA804C84430BAFA4192C` |
| Q133 DefaultBytes 共 1,280 拍 | `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406` |

## 旧门禁和后续边界

本轮 SessionCheck 通过 9,352 次 Core 存档复算、374 次拒绝检查。以下旧检查的复跑命令见 [Q129-K](../integration-q129-k/README.md) 和 [Q137-K](../integration-q137-k/README.md)。

| 门禁 | 本轮复跑 |
|---|---|
| Q137-K | 4,360 拍，359 次拒绝，四次命中后恢复 |
| Q133-K | 3,488 拍，267 次拒绝，仍在原 5030 边界停止 |
| Q129-K | 8,712 拍，12 槽 24 局，38 次命中，445 次拒绝 |
| Q127-K | 1,248 拍，六局，77 次拒绝 |
| Q57 | 5,384 拍，64 次命中，16 次上限拒绝 |
| Q63 | 5,880 拍，双方各 32 次命中，16 次上限拒绝 |
| Q124 | 假零 668 拍，46 次拒绝，未运行 Terry |
| Q8 | 82 项通过 |

保留首局 600 拍、总接触四次和非致死限制。本次新路线最多实证一笔对象命中加两笔普通命中。站防分支只接入对象起身后第一记站拳的防守，恢复后仅允许中立，未接入连续防御或再次出招。两人同时有效攻击需要两套独立受击与付款时钟，仍拒绝。京的实测后续气量最高 36，不够再付 1000，未补气或再次激活 Helper。其他槽位的此招、蹲防、墙边推挤、主动受身、2025、KO 和换局均未证实。

未运行图形前端、混音、硬件反馈、原生存档恢复、完整 Core 与 Python 套件。Release 仍有已有的 `BattleSimulation.SourceObjects.cs:152` CS8602。全部在隔离云端工作树完成，原包、私有产品、原生日志、素材和二进制均未提交。
