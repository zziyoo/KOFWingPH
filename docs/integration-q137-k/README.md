# Q137-K　父绑定攻击后的空中受击、起身和再次出拳

唯一父提交 `e8cfd2371c3888181180a5d218afef018b1cd817`。**五包最终链接仍为 0/5**。本轮扩展隐藏首局入口，未修改正式名册、角色可见性或默认入口。

KyoOrochiType 的 Helper 2020 命中 Krizalid 后，双方现在能在同一次 `BattleSimulation` 中继续行动。原生及 Core 双席十局共比对 4,360 拍，相对 [Q133-K](../integration-q133-k/README.md) 的 Core 范围多 872 拍。四局命中都走完起身、前走、松键、站立普通拳落空和收招。每局只有一次 250 伤害和 150 受方气量结算，生命从 1200 到 950。非致死命中没有换局条件。

## 来源与执行

* [增量编译器](../../tools/Q137/public_fall.py)核验 Q133 攻击产品、实际受方 ZIP、公共库选择和 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。按 `data/common1.cns.zss` 第 563、586、627、740、772、790、840 行选入七个状态，共 51 个有序控制器位点。受方 AIR 为 5030、5050、5100、5160、5170、5110、5120，检查了帧长、精灵存在性和无攻击框。生成产品不含实测轨迹。
* [新入口](../../core/BattleCore/Combat/SourcePublicFall.cs)为 `ParseParentCastRecovery(pair, subject, peer, cast, recovery, startPower)`。双方产品一起传给 `ForActualMixedSession`，从 `CreatePublicOpeningStart` 开始逐拍 `Step`。新存档使用 `Q137/C/ParentHelperFall`。旧入口不载入恢复产品，保留到震动结束的拒绝边界。两种入口不可混用产品或存档。
* 公共 5000 完成十次有效震动动作后，最后一次反馈和动画重启仍执行。5030 的 HitVelSet 接收源攻击的本地速度 (-5, -5.5)，随后按引擎默认加速度 0.35 逐次积分。18 次对象暂停冻结双方和共享随机流，动作本身的初始 32 拍 SuperPause 仍允许父角色执行。全局控制器按实际动作次序读取地面和空中正面宽度 18 和 16，纵向距离遵循 MUGEN 的 Y 轴语义。
* 5030 的 AIR 结束时进入 5035。受方没有 AIR 5035，同拍转 5050，原生 PrevState 保留 5035。受方也没有 AIR 5060。源 HitDef 明确指定 `fall=1` 和 `fall.recover=0`，原生 CanRecover 始终为假，5200、5210 不开放。落地要同时满足下行和源 groundlevel 25。允许 Y 越过零后继续积分到阈值，采用舞台 ±600 的范围检查。
* [共用受击执行器](../../core/BattleCore/Combat/SourceLiveRecovery.cs)在对象销毁后仍独立维护受方。5100 从速度写入 sysVar(1)，5101 使用反弹初速 -4.5，5110 依实际倒地倒计时起身，5120 按 AIR 结束移交 0 和 Ctrl。保留着地的公共声库 F7,1 和 F7,0 请求，回到 0 时两槽排除时间分别为投技 12 拍、全类别 3 拍。付款记录保留供生命和气量投影，已销毁对象不再有动作槽。
* 受方重获控制后复用已有 0、20、200 源正文。允许一段最多 12 拍的连续前走和满足原有命令安静期的一次独立 X，拒绝再次接触、连续按键和起身前输入。实测输入见下表，未穷举所有合法延迟。

## 双席实测

双方均槽 1，种子 1，单人队。保留 Q133 在原生 SetupCharRoundStart 前设置的 1000 或 0 初始能量。实测命令从 t184 的前开始，持续后，再前，下一拍按 X。表中为每局的零基拍号，两种朝向结果相同。

| 距离 120，初始 1000 | t197 再前，X 一拍 | t199 再前，X 持续 38 拍 |
|---|---:|---:|
| 2010 / Helper 出生 | 232 / 246 | 238 / 252 |
| 取得目标 / 结算 | 248 / 249 | 254 / 255 |
| 5030 / 经 5035 转 5050 | 269 / 287 | 275 / 293 |
| 对象销毁 / 父角色回 0 | 298 / 316 | 304 / 322 |
| 5100 / 5101 / 5110 | 314 / 317 / 338 | 320 / 323 / 344 |
| 5120 / 受方回 0 并可控 | 368 / 385 | 374 / 391 |
| 受方前走 / 松键 / X 出 200 / 收招 | 400 / 412 / 464 / 474 | 400 / 412 / 464 / 474 |
| 每局长度 / Kyo 在 P1、P2 时抽取数 | 490 / 12467、12470 | 490 / 12469、12472 |

距离 300 的两种按法互换席位共四局，每局 400 拍，均落空、无付款，分别在 t280 或 t286 销毁对象。距离 120 的零气短按互换席位两局各 400 拍，仅出普通拳 200，未创建对象。没有在对局中加气、改血或搬动角色。

[原生探针](../../tools/Q137/native_fall.py)在实际引擎无图形环境运行。原有十局前 400 拍的两组摘要及 BIND、HIT 摘要均与 Q133 一致。新增纵向运动、受击与倒地时钟、姿态、排除槽、伤害、声音库和已求值的三个全局调试参数。观察参数不重复执行表达式。

[Core 门禁](../../tools/Q133/ChainCheck/Program.cs)除原有两根、对象、命令、变量、声音、特效寿命、队列及随机核对外，逐拍核对纵向 float32 位、状态与 AIR 当前和显示元素、受击时钟、受身资格、反弹、免疫及 12,864 项全局参数。共 111,616 次共享随机抽取，依原生逐拍种子反推。344 个对象存活拍，168 次父绑定写入，八次销毁。4,360 次从该拍之前的 Core 存档复算，比较完整存档字节、事件、有序请求及输入状态不变。359 次拒绝检查通过，其中 20 次同步改写双方存档内的受方 sysVar(1) 并重算配对摘要，结构合法的存档仍在下一次有效动作被源执行器拒绝。

## 私有复跑

按 [Q129-K 环境与前置产品](../integration-q129-k/README.md) 准备授权 ZIP 目录 A、干净引擎树 E、工作树之外的私有目录 P 及其中的 pair0.json、subject.json、peer.json。需要 Python、可链接 Go 原生测试的环境及 .NET 8。若已保留 Q133 的 cast.json、native133，可复用并跳过对应生成命令。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
python3 tools/Q133/parent_cast.py --archives "$A" --engine "$E" --pair "$P/pair0.json" --out "$P/cast.json"
python3 tools/Q133/native_chain.py --archives "$A" --engine "$E" --out "$P/native133"
for seed in 0 123
do
  PYTHONHASHSEED=$seed python3 tools/Q137/public_fall.py --archives "$A" --engine "$E" \
    --cast "$P/cast.json" --out "$P/fall$seed.json"
done
cmp "$P/fall0.json" "$P/fall123.json"
python3 tools/Q137/native_fall.py --archives "$A" --engine "$E" --out "$P/native137"
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q133/ChainCheck -- \
  "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/native137" "$P/fall0.json"
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q133/ChainCheck -- \
  "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/native133"
dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q133/DefaultBytes -- \
  "$P/pair0.json" "$P/subject.json" "$P/peer.json"
```

| 对象 | SHA-256 |
|---|---|
| 恢复产品，种子 0 和 123 逐字节相同 | `a1a85dfe92009d03ab642b8cd35bbe7fc328fd91172ba4ea6d648eda24c936b8` |
| 十局原生 STEP、AUX、FALL、BANK、BIND、HIT | `96e8628a2683e4cdae9cb847f992c9670922c7b21e2ff025fd4b482a5a71dd40` |
| 十局原生 OPERAND | `23ef86dd92bd8ded07b351413356dae05d4996a87476201f430df2ee44f7791e` |
| 旧默认路径 1,280 拍，和 Q133 父提交保存的摘要一致 | `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406` |

## 旧门禁及限制

本次重新生成 Q137 原生记录。旧版对照复用先前保留的私有记录并重跑 Core。Q129、Q127、Q57、Q63、Q124 和 Q8 的复跑命令见上方 Q129-K 链接。

| 门禁 | 本轮结果 |
|---|---|
| Q133-K 原入口 | 3,488 拍，四次在 5030 前止步，267 次拒绝 |
| Q129-K | 12 槽 24 局共 8,712 拍，38 次结算，445 次拒绝，另有 8 次第五次接触拒绝 |
| Q127-K | 六局 1,248 拍，77 次拒绝 |
| Q57 | 5,384 拍，64 次命中，16 次接触上限拒绝 |
| Q63 | 5,880 拍，双方各 32 次命中，16 次接触上限拒绝 |
| Q124 | 假零 668 拍，46 次拒绝，未跑 Terry |
| Q8 | 82 项通过 |
| Q105 共享恢复路径 | 双席 follow-70-none 各 590 拍、78,526 项原生读数核对，各六次暂停、十二拍冻结 |

Q105 使用[该轮私有产品和记录](../integration-q105/README.md)做定向比较。此处 `--single` 不运行 Q105 的存档复算、负例和独立投射物门禁。

```sh
for seat in 0 1
do
  dotnet run -c Release -p:NuGetAudit=false -p:RunAnalyzers=false --project tools/Q105/PauseCheck -- \
    "$PRIVATE_OUT" "$Q98_ZERO/full" "$Q105_NATIVE/full" --single "$Q105_NATIVE/full/zero-$seat-follow-70-none.log"
done
```

保留 600 拍宿主边界和旧会话四次接触上限。新入口只证明一次 Helper 接触及其后的一次受方空挥。下一缺口是将对象销毁后的已付记录与普通技会话共同结算，让再次命中、双方主动防御和反击有连续的目标与接触记录。未验证其他调色槽的此招、低血路线、入站 2025、主动受身、墙边、KO、换局和任意自由对局。未运行图形前端、声音混音、原生存档恢复或完整 Core 与 Python 套件。Release 构建仍有已有的 `BattleSimulation.SourceObjects.cs:152` CS8602。全程云端，私有原包、产品、完整轨迹、素材和二进制均未提交。
