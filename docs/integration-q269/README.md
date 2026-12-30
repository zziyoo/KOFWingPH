# Q269　把多段普通技、取消和异主受击接回同一场比赛

唯一父提交为 [Q249-K](../integration-q249-k/README.md) 的 `24549e09768dd686e2410c31d7ce49f1afbd55ce`。入口仍隐藏。**五个原包的整角色依赖闭合和最终链接仍为 0/5。** 本次向混合源对战宿主接入古利查力度的 210、231 和 240。古利查力度有实际接触处理的地面普通技入口从 8/12 到 11/12，假零维持 10/12。合计 21/24，按两个已接入原包的地面普通技 CMD 目标计数。240 早先只有独立的远距空挥权限。

## 为什么先选这一对

先核对 [Q268-T](https://github.com/zziyoo/KOFWingPH/tree/f8196b92382e2d1cc7be546225a1e7daf6662e73/docs/integration-q268-t) 和该树保存的[五包矩阵](https://github.com/zziyoo/KOFWingPH/blob/f8196b92382e2d1cc7be546225a1e7daf6662e73/docs/importer-q161/matrix.json)。下表是 Q161 的 18 行历史编译收据，矩阵 SHA-256 为 `53a76a68f6eabe34e167a2153aae6b31faeb8850fa82a78fa48df2ce1502710e`。本轮未重编五包全矩阵。各列是诊断项数量，可能有共同根因，不能按新增动作数直接扣减。

| 原包 | 解析根／对象 | 显式未支持 | 全局控制器 | 对象依赖 | 合计 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 特瑞 98 | 228/30 | 869 | 476 | 33 | 1,378 |
| 假零 2000 | 121/7 | 257 | 357 | 19 | 633 |
| 京 OrochiType | 107/9 | 323 | 209 | 3 | 535¹ |
| 卢卡尔 2002 | 196/16 | 440 | 676 | 56 | 1,172 |
| 古利查力度 | 142/8 | 354 | 174 | 9 | 537 |

¹ 京的 ZIP 单独没有唯一 0，使用 ordered。其他四包使用 ordered-neutral。京另有显式公共状态的 Q249 路线，两个口径不可直接排序。

特瑞最新的独立候选已验证同主交叉跳跃及物理命令检测。它依赖受控的指令 Helper 初值，尚缺整套负状态和对象调度接入实际 BattleSimulation 的证明。本工作区没有获准重读的特瑞原包，未重新访问附件，也未把另一线程的结果当作本轮原生实测。两条分支未合并。

古利查力度在可比较的四包中诊断项最少。更重要的是，它和假零已有 [Q86](../integration-q86/README.md) 的满血双向 KO、换局、[Q98](../integration-q98/README.md) 的原始取消与借态和 [Q105](../integration-q105/README.md) 的暂停、起身。这里可以用真实两包验证多次命中与跨动作持有目标这项共同缺口。京作为另一种外部状态和 Helper 付款宿主保留独立回归。没有把它列为本次多段控制器的第三个运行所有者。

## 从授权源码到战斗输入

1. [链接工具](../../tools/Q269/exchange.py) 对同一所有者的 CMD 目标，分别扣除原有近远轻拳和单段普通技。保留负一控制器顺序，核验归档、尺寸、SFF、声音引用、源常量、命令与受方库。对古利查力度剩余项目复用 [Q122 编译器](../../tools/MugenImporter/mugen_importer/ground_body_product.py)，保留有多个 HitDef 且能对应本次站姿接收契约的动作。五个原创测试覆盖完全不同的动作编号、同号异主、重复入口和缺入口。完整动作库仍标明 dependencyClosed 和 finalLinked 为 false。
2. [新增加载入口](../../core/BattleCore/Combat/SourceGroundNormals.Exchange.cs) 为 `ParseGroundExchangeSession`。传入 Q105 的 23 份产品，再传入本次编译的源产品。使用 `BattleSimulation.ForMixedOwnedBattle`、`CreateOwnedBattleStart` 和 `BattleSession.StepExact`。两席从各自 5900 开始，舞台为 -160 至 160，种子 1。输入计划仅含起始间距、物理按钮和方向，后续位置、角色控制、招式选择、受方状态、生命和能量均由 Core 推进。新快照标识为 `Q269/C/OrderedGroundExchange`。Q105 与新入口拒绝互读。
3. [有序地面正文](../../core/BattleCore/Combat/SourceGroundNormals.cs) 按真实触发树求值。Width 只在当前行动影响玩家宽度和边缘宽度。确认相对朝向、单位缩放、等重和单位推挤系数后，先解算身体重叠，再以双方显示 AIR 碰撞。HitBy 的 SCA 掩码和一个行动时长跟随角色行动槽，停顿内保留。双方同时攻击或未证明的过滤器组合继续拒绝。
4. 同一动作的每个有效命中由入场帧、控制器行和激活帧标识。上一段命中只消费当时的 HitDef。MoveContact 以最近一次接触计时，AIR 以累计实际停顿计时。进入受击或防御后由新命中的专属参数重建 5000、150 或 152，受方可以在恢复段 5001、151 或 153 再次触及。下一次各自根行动支付，首个取得的目标在连续受击中保留，离开受击后退役。后续取消重新取得自己的目标。读档按历史激活、实际停顿和收招重算，并复核双方账本。
5. 退入原 32 单位保留区的路径限于已付款的有序攻击退滑及恢复。真实监测最远为两席互换的 ±133.06264，身体仍完整在场内。只对符合该记录的受方按原始前后宽度中的较大值加一保留空间。初始站位、走入边界、边缘纠正、异重和交叉推挤不因此放宽。没有修改现代对战的板边规则。

## 失败与修复的依据

- 父入口在双席的 40 间距 A、52 间距 Y/B 分别拒绝负一行 1610、1599、1643 对 231、210、240 的选择。新入口接受源动作。旧入口仍按原原因拒绝。
- 只对齐状态和血量时，重拳第二段的事件顺序错误没有暴露。原生执行观察器在两席的 F232 均记录先 HitDef 后 HitBy。旧的分队列发布恰好相反。改为同一正文队列后，两席逐拍顺序通过。
- 连续两次 Y、一次 B 和对手 A 的路线此前于 F410 被 32 单位距离拒绝。原生此时仍在场内，退速为朝向局部值。两席镜像使用相同的源退速和各自朝向。
- 近轻脚收招后，成功抓取会释放并起身。取消技落空没有释放或起身记录。原检查在首次重新前行时按缺少释放拒绝。新增路径只允许已有有序接触、普通技有效取消、特殊技所有激活耗尽且无接触、双方已恢复、没有绑定或目标时向前走和出 X。额外反向、重击、新方向技及此后未验证的命中继续拒绝。

以下为原生观测点，运行时没有这些帧号或间距的选择表。

| 站姿输入 | 原生选招与接触 | 结算 |
| --- | --- | --- |
| A | 间距 34、40、51 选 231，52 选 230。231 在 F210、222 接触 | F211、223 分别扣 20、15，双方气量累计 21/24 |
| Y | 间距 51 选 211，52 选 210。52 时身体推至 63，F218、232 接触。123 一击，124 空挥 | 两击各扣 45，双方累计 54/62 |
| B | 间距 51 选 241，52 选 240。52 三击，118 后两击，137 仅末击，138 空挥 | 每次实中扣 35，三击累计 63/72 |

气量顺序为假零、古利查力度。间距 50 且假零同拍按后时，假零在第 0 席先动，Y/B 会选择 210/240。交换席位后选择 211/241。站防和下后防按实际 GuardFlag、距离和姿态判定，按后不保证一定防住。多段普通技的实测成功防御不削血。

### 同一场内从 231 到方向技和后继出拳

双席分别测试起始距离 34、40，首次输入到下一组动作分别隔 68、80 拍，两组等待长度均在两种距离实测。由原始后退和摩擦自然得到下表间距。每场都在原始受方恢复后继续按方向、走动、松开和 X，实际选中 200，落空收回 0。两处样本没有确定两点之间精确的抓取阈值。

| 恢复后间距约 | 后续输入 | 受方结局 | 假零剩余生命 | 双方气量 |
| ---: | --- | --- | ---: | ---: |
| 70.020855、76.020855 | 下、下前、前、A | 1010 抓取，1012/1013 借态，5100 至 5120 后归还控制 | 1370 | 21/174 |
| 70.020855 | A 进入 230，停顿中输入同一方向技取消 | 230 实中，抓取成功，释放时单独扣 95 | 1335 | 42/198 |
| 76.020855 | 同一取消 | 230 实中，1010 落空，无绑定、无释放付款 | 1430 | 42/148 |

## 实际运行范围

| 门禁 | 场数 | 每个原生构建的拍数 | Core 存档复算 |
| --- | ---: | ---: | ---: |
| 双席单输入，含相邻近远和两项假零对照 | 86 | 27,520 | 27,520 |
| 双席四次物理操作，含换手、守势和连续落空 | 12 | 6,348 | 6,348 |
| 双席原始方向技、取消及复原，等待长度交叉 | 16 | 8,560 | 8,560 |
| 合计 | **114** | **42,428** | **42,428** |

这些场次包含共享开场和前缀。每个输入方案用观察构建与无控制器或声音钩子的另一构建独立启动进程，合计 84,856 个原生拍。单输入复用已有的两份 Q92 Linux 测试构建，本轮重新运行。连续及交接各自重新构建两份。比较去除专属观察字段后的原生记录。Core 每步另用独立加载的模拟器读取上一步序列化存档、重算并核对存档字节与有序事件。没有宣称恢复原生引擎存档。

- [ExchangeCheck](../../tools/Q269/ExchangeCheck/Program.cs) 核对 2,262,845 个原有字段和 91,580 个补充项。109 次命中、75 次防住，69 个拒绝。连续组逐拍核对 88 次 HitDef、116 次 HitBy 及 4 次实际宽度推挤。单输入的声音请求 505/505 一致，连续组未装声音观察器。
- [BridgeCheck](../../tools/Q269/BridgeCheck/Program.cs) 核对 687,752 项，12 次抓取并释放，4 次取消后特殊技落空，168 个绑定拍，52 次独立伤害付款，60 个拒绝。声音请求 232/232 一致。声音只比较请求来源、组、采样号和通道。
- 拒绝覆盖动作库变异、未授权输入及自定义受方、重复或丢失的命中、错行、错帧、冻结期错误、重置目标、错气和跨入口快照。改动快照后重签双方校验，并用未改内容的重签快照作阳性对照。
- [Q123](../importer-q123/README.md) 独立旧入口的 32 场空挥、8,800 拍复算、98 项拒绝和 Q92 的 1,280 拍根及事件一致性通过。Q92 原连续双席 994 拍、Q98 原 20 场通过及 4 场保持原拒绝、Q105 的 26 场 11,892 拍与历史输出逐字节一致。Q249-K 首拳门禁的种子 1 和 123 各 214 项拒绝及两席结果与原输出一致。Q8 82 项与本轮 5 项原创选取测试通过。
- 未重跑全部历史比赛、全仓构建、公开 O2、完整五包矩阵或特瑞。构建使用 .NET 8.0.428，保留原有 `BattleSimulation.SourceObjects.cs:152` 的 CS8602 警告。

## 余下阻塞

下一优先项是古利查力度 440 和假零 430 共用的低段扫倒接收契约。需要从各自真实 Width、碰撞、Trip 反应、着地和起身证明共同规则。假零 230 还会切换至假零的 231/232，一方的 231 不能代替另一方的同号正文。古利查力度 1011 的附加受击和 7050 对象、未覆盖必杀与空中输入、任意连段和角色对象生命周期仍缺口。7000、7005 火花的原包末帧各缺一张精灵，只维持 AIR 寿命。没有替图或验证完整声画。新增动作致死、真实贴墙回推、任意输入对攻和换局未在新入口验收。本阶段未改原有比赛上限、现代游戏逻辑、正式名单或生产可见性。

## 私有复跑与摘要

使用 Linux amd64、Python 3.12、Go 1.27、.NET 8 和 [Q74](../integration-q74/README.md) 的原生构建依赖。仓库根目录下运行，所有路径变量指向仓库外的绝对路径。`ENGINE` 为干净的 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，`ARCHIVES` 为获授权的假零、古利查力度 ZIP 目录，`PRODUCTS` 为 [Q105](../integration-q105/README.md) 的 23 项私有产品目录，`P` 为本次全新的私有工作目录。需要先准备好原生依赖与模块缓存。所有生成的 JSON、角色目录、日志和构建均须保留在私有环境。

```sh
set -eu
umask 077
mkdir -m 700 "$P"
export PYTHONDONTWRITEBYTECODE=1 PYTHONPATH="$PWD/tools/MugenImporter"
python3 -m unittest discover -s tools/Q269
for seed in 0 123
do
  PYTHONHASHSEED=$seed python3 tools/Q269/exchange.py --engine "$ENGINE" \
    --archives "$ARCHIVES" --products "$PRODUCTS" --out "$P/exchange-$seed.json"
done
cmp "$P/exchange-0.json" "$P/exchange-123.json"
sha256sum "$P/exchange-0.json"

python3 - "$ENGINE" "$ARCHIVES" "$P" <<'PY'
from pathlib import Path
import runpy, sys
engine, packs, out = map(lambda name: Path(name).resolve(), sys.argv[1:])
build = runpy.run_path('tools/Q92/native/check.py')['build']
for tag in ('observer', 'plain'):
    build(out/tag, engine, packs, tag=='observer')
PY
python3 tools/Q269/native.py --builds "$P/observer" "$P/plain" --out "$P/singles"
python3 tools/Q269/chain.py --engine "$ENGINE" --builds "$P/chain-build" \
  --chars "$P/observer/chars" --out "$P/chain"
python3 tools/Q269/bridge.py --engine "$ENGINE" --builds "$P/bridge-build" \
  --chars "$P/observer/chars" --out "$P/bridge"
python3 tools/Q269/bridge.py --builds "$P/bridge-build" \
  --chars "$P/observer/chars" --out "$P/cross" --cross
```

若已有上面的私有记录，直接执行以下核对即可。四个调用均要求两份逐拍记录在去除单独观察字段后相等，并校验各自原始观察行的 SHA-256。两个 Core 检查器须不带额外筛选参数。使用独立构建目录，避免标准输出混入编译信息。

```sh
set -eu
umask 077
export PYTHONDONTWRITEBYTECODE=1 PYTHONPATH="$PWD/tools/MugenImporter"
python3 tools/Q269/native.py --out "$P/singles"
python3 tools/Q269/chain.py --out "$P/chain"
python3 tools/Q269/bridge.py --out "$P/bridge"
python3 tools/Q269/bridge.py --out "$P/cross" --cross
for project in ExchangeCheck BridgeCheck
do
  dotnet build "tools/Q269/$project" -c Release --artifacts-path "$P/build" -p:NuGetAudit=false
done
dotnet "$P/build/bin/ExchangeCheck/release/ExchangeCheck.dll" "$PRODUCTS" \
  "$P/exchange-0.json" "$P/singles" "$P/chain" > "$P/exchange.log"
dotnet "$P/build/bin/BridgeCheck/release/BridgeCheck.dll" "$PRODUCTS" \
  "$P/exchange-0.json" "$P/bridge" "$P/cross" > "$P/transfer.log"
sha256sum "$P/exchange.log" "$P/transfer.log"
Q8_IKEMEN="$ENGINE" python3 -m unittest discover -s tools/Q8
```

| 本轮核对对象 | SHA-256 |
| --- | --- |
| 两包安装的 36 项相对路径和内容摘要清单 | `09ec7997f9810af92fefdfb7f04eb0dce21167c1a520d885ca078b7963ed1f8c` |
| 两个 Python 哈希种子生成的同一源产品，14,213 字节 | `8ac83b99605ecbf355b9b68d636af421cc2f48903735fb51888f1b9b7b3b96a4` |
| ExchangeCheck 标准输出 | `d348e216dd526ca2bda36d0638ff191f912c437cd2315a15c96528d31d55e5af` |
| BridgeCheck 标准输出 | `b5dc8bbcd1cc7b5317b9deaf4270da1e723f0fe1b543da8a01cdcfebdc3cb6ff` |

旧入口采用 [Q92](../integration-q92/README.md) 连续操作、[Q98](../integration-q98/README.md) 主组、[Q105](../integration-q105/README.md) 主组、[Q123](../importer-q123/README.md) 及 [Q249-K](../integration-q249-k/README.md) 的 `--first-contact` 复跑说明，复用其已核对的原始私有记录。
