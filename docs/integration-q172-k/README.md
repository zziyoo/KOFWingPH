# Q172-K　恢复后的重新走位与近远拳选择

唯一父提交 [Q171-K](../integration-q171-k/README.md) `6ea3c46b20d804931d9b637c8c40adaeda371831`。五包完整最终链接仍为 **0/5**。新增隐藏入口 [ParseReselectSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.Reselect.cs) 沿用 Q171 的九个私有产品、首局开场、指令识别和子体账本。没有合并其他候选、改正式名册或角色可见性。

## 一局内的实际变化

旧入口在京完成第一次普通拳后仍要求保留选择时的坐标，且只允许有限的对方站防与反击。沿用同一组输入，旧入口可以打完近拳，在恢复后第 525 拍按前时仍拒绝。新入口允许下列有来源依据的后继。

1. 双方离开受击或防御，且没有未完成动作时，按前、按后和松开继续走原始 20、0 及地面摩擦。无攻击威胁时按后是后退。有攻击时仍由站防入口核对 InGuardDist、攻击者的动作阶段和防御键。双根行动后按实例序执行体积和 Clsn2 推挤，再检测命中。
2. 再按 X 必须满足原有方向窗口和按键隔离规则，两人站立、零速度。按此时的实际坐标和双方前宽重新求旧版本 `p2bodydist X`，用京源 -1 的 `< 18` 预选 205 或 200。实际入口由原始控制器转移确认。古利查力度只使用自己的 200。若开场后重新跨过 1000 气，单按 X 也不能重新消费最初的方向序列。
3. 新检查点 `Q172/C/Reselect` 记录[按键和选择顺序](../../core/BattleCore/State/SourceNormalSequence.cs)，包括双方原点、站立 AIR 游标和落空。旧的受击、防御记录保留各自的 HitDef 位置。验证时为每条历史记录找到同一所有者当时的状态正文和对应的受方响应。这样，京 205 的 −4 和 200 的 −4.5 不会随当前拳种改变。空挥也要重算已过的攻击元素和当时的站立受击框。只有实时源控制器、AIR 及碰撞产生动作和付款。
4. 新入口使用已实测的 700 拍。保持四次接触总上限，首次 Helper 计一次。至多四次地面普通技输入，落空占一次输入、零次接触。此前 600 拍的 Q171 入口和检查点保持原样。

## 实际原生与 Core

固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。使用原授权 KyoOrochiType 与 Krizalid，双席互换，槽 1、种子 1、起点 ±60。京的开局气量为 1000，charged 为 1999，对手为 0。比赛中只提供物理方向和按键。

每场从开场开始。第一次指令在第 198 拍按 X，实例 58 在 246 出生、248 命中、249 扣受方 250 并给受方 150 气，298 销毁，385 起身。第二组方向指令第 494 拍按 X，气量不足时选择近拳或远拳。此后的 X 都重新在当前距离选招。以下数值由两席原生运行确认，时间从零算，中心距取各自按键前的值，四舍五入到四位小数。

| 场景 | 普通技按键拍 | 中心距 | 真实结果，未标角色时为京 |
|---|---|---|---|
| nearfar | 494、560、635 | 51.8697、61.9140、48.0749 | 205 命中 → 200 命中 → 205 命中 |
| farnear | 494、560、635 | 52.0697、46.6307、66.6849 | 200 命中 → 205 命中 → 200 命中 |
| twoblocks | 494、560、635 | 51.8697、61.2600、39.2752 | 205 被防 → 200 被防 → 205 命中 |
| evade | 494、560、635、672 | 51.8697、89.0490、47.0489、67.1031 | 205 命中 → 后退后 200 落空 → 205 命中 → 200 命中 |
| press | 494、560、635 | 52.0697、34、53.4002 | 200 命中 → 双方走近推挤后 205 被防 → 200 命中 |
| answer | 494、554、635 | 51.8697、71.9240、59.0848 | 205 命中 → 对方 200 命中 → 双方恢复走近，京 200 命中 |
| reverse | 494、560、632 | 52.0697、46.6307、66.6849 | 200 命中 → 205 命中 → 京防住对方 200 |
| recover | 494、558、630 | 73.4698、34.2697、63.9239 | 200 落空 → 对方走近后 205 命中 → 对方后退后 200 命中 |
| charged | 494、560、635 | 34、53.4002、47.9612 | 205 被防 → 200 命中 → 205 命中，按键前气量 999、1007、1023 |

两次独立构建和[原生采集](../../tools/Q172/native_reselect.py)，每轮 18 场、12,600 拍。选定原生观察行摘要均为 `1f6e57e3840a6442dda6c74ed3d27e66602cddc1d315d129690f90d5de360a88`。每局唯一一次分配和退出。对照端用[独立的双席输入](../../tools/Q172/Reselect.cs)调用 BattleSession，逐拍序列化，恢复后以同拍输入调用 BattleSimulation.Step。在按键、推挤、付款、复原等边界另建宿主验证。原生日志只供测试比较，原生端没有执行存档恢复。

每轮 12,600 次 Core 恢复。对照状态、前态、时间、动画元素、控制、坐标速度、变量、生命气量、停顿、共享随机、声音、辅助请求、推挤、碰撞和付款顺序。共 320,195 次随机推进、38 次推挤、252 项有序接触和付款观察。60 笔伤害包含 18 笔 Helper、京两种拳各 20 笔和对方 2 笔。10 次站防包含京 205 被防 6 次、京 200 被防 2 次、京防对方 200 两次。京 200 有 4 次落空。全部在第 699 拍末双方回到 0。

京普通命中一次扣 23、双方分别得 16 和 13 气，防住时零削血、分别得 8 和 6 气。反击路线中对方命中一次扣 30、分别得 21 和 18 气，京防住时双方按攻守分别得 10 和 9 气。三拳全中时古利查力度从 1200 减至 881，京从第一次子体后的 0 气增至 48。evade 四次普通拳中有一次空挥，最终账面与三拳全中相同。

## 私有环境复跑

按 [Q171 的准备步骤](../integration-q171-k/README.md) 复用九个已核验产品。A 是授权原包目录，E 是干净的固定引擎，P 是工作树外私有工作目录，BASE 是上面精确父提交的工作树。使用 .NET 8、Python 和可构建该引擎的 Go 环境。两个采集目录均须是新目录。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false tools/Q138/SessionCheck
check=tools/Q138/SessionCheck/bin/Release/net8.0/SessionCheck.dll
for dest in native172 verify172
do
  python3 tools/Q172/native_reselect.py --archives "$A" --engine "$E" --out "$P/$dest"
  dotnet "$check" "$@" "$P/$dest" --reselect "$P/x0.json" "$P/recast0.json" "$P/close0.json" > "$P/$dest.txt"
  tail -2 "$P/$dest.txt"
done
cmp "$P/native172.txt" "$P/verify172.txt"

dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false "$BASE/core/BattleCore"
dotnet build -c Release -p:NuGetAudit=false -p:RunAnalyzers=false tools/Q170/PriorBytes
prior=tools/Q170/PriorBytes/bin/Release/net8.0
mkdir "$P/prior172"
cp "$prior"/PriorBytes.* "$P/prior172/"
cp "$BASE/core/BattleCore/bin/Release/net8.0/NewKOF.BattleCore.dll" "$P/prior172/"
dotnet "$P/prior172/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" --close "$P/close0.json" > "$P/ref172.txt"
dotnet "$prior/PriorBytes.dll" "$@" "$P/x0.json" "$P/recast0.json" --close "$P/close0.json" > "$P/new172.txt"
cmp "$P/ref172.txt" "$P/new172.txt"
dotnet "$check" "$@" "$P/native171" --close "$P/x0.json" "$P/recast0.json" "$P/close0.json"
dotnet "$check" "$@" "$P/native170" --retry "$P/x0.json" "$P/recast0.json"
dotnet "$check" "$@" "$P/native169" --recast "$P/x0.json" "$P/recast0.json"
dotnet "$check" "$@" "$P/native168" --continuous "$P/x0.json"
```

## 验证范围

旧入口用既有授权证据复测。Q171 使用同一份 PriorBytes 测试执行文件分别加载父版和候选版 Core，比较初态及逐拍的检查点、事件、呈现请求和付款顺序。其余摘要与前一阶段保存的结果比对。

| 入口 | 拍数 | 摘要 |
|---|---:|---|
| Q171 | 8,400 | `272C3B43F310F3D1B5FCF500455C149E5CFC8D4CCF455163AF4791CC810A1C65` |
| Q170 | 9,800 | `48313D41FDE1F566432BB3441AD3576E49209F4EC69ED97E7FBC769F06172B82` |
| Q169 | 9,200 | `DA6EEB2CEB3337CC031F79543E8A2612E83F7F3BF38B6B8826C4102DFBD4F31D` |
| Q168 | 15,600 | `FE18D4B5051CE119A48C4E5E7238A90F2D6475D7211415CDF087A3C36155F729` |
| Q138 | 9,352 | `C865DE09D9F04E5DF3AA6EED1AF3832D71758AB29DD69FF081B3F4154E7DFE81` |
| Q137 | 4,360 | `D52B9D90ECE579B63BEB9ED8D17FC9BBED563AFF9ADAAA804C84430BAFA4192C` |
| Q133 | 3,488 | `EA8880F45BF95E762DDAC73B64DED66999D9FACF33CCCF8B6857FF51D3490B63` |
| 默认入口 | 1,280 | `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406` |

新门禁每轮拒绝 2,795 个负例，包括新旧宿主混用、删改历史按键、调换招式与攻击方、错误来源、重复或缺失付款、篡改推挤、移动中出拳、双按竞争和用完四次接触后的再次出拳。篡改语义测试重签双根摘要。Release 构建保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。

Q171 原冻结门禁和本次检查工具的旧入口输出均与父提交相同。另跑 Q129 的 8,712 拍、Q127 的 1,248 拍、Q57 的 5,384 拍、Q63 的 5,880 拍及 Q124 的 668 拍（Terry 样本为 0）。Q8 的 82 项测试通过。

## 尚未证明

只支持上述双根、首局、水平走位及站立普通技范围。首次子体必须实际命中并完成存活恢复。第 494 拍后的动作时点属于测试输入，运行时按实际控制状态、按键历史与接触账本决定是否允许操作。尚未证明贴墙、转身、受击中抢招、两人同拍出拳、移动中出拳、205 落空、蹲跳动作、第三个角色、KO 或换局。下一步可先用原生双席证明松开方向与出拳同拍时的先后次序、移动中的体积与碰撞，再扩大当前要求双根零速站立的按键窗口。
