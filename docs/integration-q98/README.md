# Q98　方向指令、取消与异主受击

冻结父提交为 [Q92](../integration-q92/README.md) `327db7ea0c838377319fdf20f70c8a549cd5552e`。本候选仅为隐藏的双库会话增加显式入口 `SourceActualNeutralProgram.ParseSpecialSession`，保留原 17 个参数，尾部依次追加 special、grapple、recovery。使用 `BattleSimulation.ForMixedOwnedBattle` 创建对局。快照标签为 `Q98/C/MixedSpecial`，与 Q92 双向拒绝混读。默认入口、角色名册、素材分发和正式可见性均不变。

## 从物理输入到起身

1. 每场双方从原始 5900 满血开场。控制恢复后，古利查力度以朝向为基准输入下、下前、前、轻脚。编译器核对原包版本、CMD 的时间窗与按键顺序、负状态入口和 1010 正文。当前匹配器接受连续四拍的实证子集。启动 230 后也能在攻击停顿内收集方向。固定版引擎在停顿中冻结指令计时，并为该 WinMUGEN 角色保留两个额外缓冲拍。实际 `-1` 条件决定是否转态，只有方向时不会触发取消。
2. 1010 从状态头取得动画、速度和 100 能量。运行有序触发器、免疫、音效和地面 HitDef，用双方各自 AIR 的攻击框和受击框判断碰撞。同一控制器可在另一个动画元素再次激活。每次激活最多结算一次。站防采用实际防御速度、停顿和削血，允许后一击打断仍在滑退的防御反应。处于未接通的受击或空中分支时拒绝。
3. 真命中按 P1StateNo、P2StateNo 进入 1012 和 1013。受方先经过 5000，碰撞当拍仍显示原 AIR。下一拍由 ChangeAnim2 切到施投方的 AIR，精灵仍取自受方。借态期间只调度被允许的全局状态。会话沿用根实体及回合身份的 `SourceTargetRelation`，用双方根的动作队列执行 TargetBind、TargetLifeAdd、TargetState 与 SelfState。不会创建替身对象。原始绑定参数中固定版编译器未采纳的 `bindtime` 不延长绑定，14 次写入都只在写入拍显示为绑定。换边期间用原始 Width、朝向、位置、速度和边界规则，仍持有目标时不要求每拍重新绑定。
4. 施投者首拍增加 50 能量并执行 HitAdd。释放时核对目标、存活范围、当前防御倍率和未消费的付款，扣 95 后同拍执行 1014 并归还到受方 5100。存活倒地复用既有受击执行器，包含反弹、落地效果、倒地免疫、5110、5120 及同拍进入 0。进入 5120 时受方离开 H，目标关系解除。攻防双方的付款、火花和施投特效分别计时。
5. 原生观测只供测试读取。Core 的每次 Step 消费上一拍状态与物理输入。快照保存未完成方向输入、缓冲余量、激活和接触、状态与 AIR 权限、目标关系、绑定、付款、落地及免疫游标。恢复时重新核对源时钟和账目，拒绝修改配对摘要后仍不合法的状态。

## 私有输入与复跑

按 Q92 文档准备私有目录 `PRIVATE_OUT` 中原 17 项产品及旧门禁日志。使用固定版 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`、授权原 ZIP、Linux、Python 3.12、.NET 8。生成目录和原生运行目录均须位于仓库外，首次运行使用新路径。[原生探针](../../tools/Q98/native/README.md) 说明了构建、启动和逐拍证据的独立校验。

```sh
export PYTHONPATH="$PWD/tools/MugenImporter"
for item in special grapple recovery
do
  for seed in 1 123
  do
    PYTHONHASHSEED=$seed python3 tools/Q98/"$item".py --archives "$ARCHIVES" \
      --engine "$CLEAN_IKEMEN" --out "$PRIVATE_OUT/$item-$seed.json"
  done
  cmp "$PRIVATE_OUT/$item-1.json" "$PRIVATE_OUT/$item-123.json"
  cp "$PRIVATE_OUT/$item-1.json" "$PRIVATE_OUT/$item.json"
done
python3 tools/Q98/native/probe.py --engine "$CLEAN_IKEMEN" --archives "$ARCHIVES" --out "$Q98_MAIN"
python3 tools/Q98/native/probe.py --engine "$CLEAN_IKEMEN" --archives "$ARCHIVES" --out "$Q98_PLAIN" --plain
dotnet run -c Release --project tools/Q98/SpecialCheck -- "$PRIVATE_OUT" "$Q98_MAIN/full"
```

| 私有产品 | SHA-256，两种哈希种子逐字节一致 |
| --- | --- |
| special | `8e5e8f1b9fb9d63cccc16ea264fef6bcae7a3b091e4c903f0c78fa8b2d5f6345` |
| grapple | `ba1e945c0af2bd0eade32855fce98c81473d2f29cbb3d39e5dd44b073e82bcf0` |
| recovery | `2d0fea1ff5ab33da5be12a5aeb901940b39beefb450d1d37410157ee04b1dce2` |

## 证据与边界

固定原生引擎在带声音观察器、无观察器两种构建下各跑 full 和 noextra。每组 24 场、10,080 拍、20,144 次随机推进。四组共 40,320 拍，移除声音观察字段后逐拍相同。详见[输入、摘要和结果表](../../tools/Q98/native/README.md)。真实代码路径执行双方控制器与资源时钟，无头测试未绘制角色或播放音频。

| 双席案例 | 原生与 Core 对照 |
| --- | --- |
| 直出，间距 70 | t212 进入 1010，t213 进入 1012、1013，t214 切换受方 AIR。t303 扣 95 并回到 5100，t318 施投方回到 0，t356 解除目标关系，t383 受方回到 0。假零生命 1405。 |
| 230 取消，间距 70 | t213 命中，先付 35。最后一键在 t219、222、223 三种时机分别可见 6、3、1 拍，均在 t223 转入 1010。t224 捕获，t314 只再扣一次 95，t394 双方恢复。假零生命 1370，双方能量 21、174。 |
| 仅有方向 | t209 按轻脚后只输入方向，不产生指令。仅结算 230，假零生命 1465。 |
| 站防及取消防守 | 直出间距 50 时削血 10、8，间距 70 时削血 8、8。间距 70 的站防、蹲防都能挡住 230，随后取消的 1010 落空。 |
| 直接落空，间距 125 | 双方无伤，施投方获得状态头的 100 能量。 |
| 额外受方分支 | 间距 100 直出命中和间距 70 直出破蹲防分别在 t242 进入 5000、5010，t255 进入 1011，t272 出现 7050。Core 实时与恢复入口在 t242 同因拒绝，输入快照不变。 |

以上时间只用于说明实测样本。程序根据方向边沿、来源状态、AIR、碰撞、接触和控制器运行。活动火花与 7040、7045 的寿命和 7300 的落地请求均单独检查。7045 缺少第一张精灵，原普通技火花 7000、7005 的缺件沿用 Q92。没有补画或替代任何素材。

### BattleSimulation 主门禁

双席共 20 场完整正例，8,400 拍、674,390 项比对，声音请求的发出席、组、采样和通道顺序 140/140 一致。另 4 场拒绝前的 968 拍有 77,560 项比对。合计 9,368 拍全部由另一个独立构造的宿主从逐拍快照复算，逐字节核对输出快照并比对事件序列。244 项负例覆盖跨会话读档、篡改产品、指令时钟、权限串席、目标关系、重复付款、绑定漂移、提前或丢失释放、特效寿命、起身和越界输入。变更根状态的负例会重算配对摘要，测试实际状态约束。发布构建 0 错误，已有的 `BattleSimulation.SourceObjects.cs:152` 可空引用警告 CS8602 保留。

### 换边后再操作

```sh
python3 tools/Q98/native/follow.py --engine "$CLEAN_IKEMEN" --archives "$ARCHIVES" --out "$Q98_FOLLOW"
python3 tools/Q98/native/follow.py --verify --out "$Q98_FOLLOW"
dotnet run -c Release --project tools/Q98/SpecialCheck -- "$PRIVATE_OUT" "$Q98_FOLLOW/full" --follow
```

直出与 230 取消各跑双席。t396 至 399 按换边后的前方向，t400 至 401 空按，t402 轻拳。原生与 Core 均从恢复的 0 进入 20，前行后打出 200 远轻拳，落空并于 t412 收招。4 场共 1,844 拍，148,444 项比对，逐拍复算 1,844 次，声音请求 42/42。原生 SHA-256 为 `d7cd2ee37c28b3b650acbbd8f75be84768afdd2693e4f2ab4bc376273ad40af6`。每场前 396 拍与主场景重复。该试验验证的是恢复后的输入和选择能力，未证明墙边再次命中。

## 旧门禁复跑

保留 [Q92 原入口](../integration-q92/README.md) 以及双向 KO 和空中接触的 [Q86 证据](../integration-q86/README.md)。以下命令复用已冻结私有日志。Q92 的旧入口仍在取消方向下前的 t220 明确拒绝。

```sh
for mode in --seat0 --seat1
do
  dotnet run -c Release --project tools/Q92/NormalCheck -- \
    "$PRIVATE_OUT" "$PRIVATE_NATIVE/q92-check/full" "$mode"
done
for probe in series cancel
do
  dotnet run -c Release --project tools/Q92/NormalCheck -- \
    "$PRIVATE_OUT" "$PRIVATE_NATIVE/q92-$probe/full" --"$probe"
done
dotnet run -c Release --project tools/Q86/ContactCheck -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/contacts" --ground-normals
dotnet run -c Release --project tools/Q86/ReverseCheck -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/reverse" --ground-normals
Q8_IKEMEN="$CLEAN_IKEMEN" python3 -m unittest discover -s tools/Q8
```

| 入口 | 实际回归 |
| --- | --- |
| Q92 NormalCheck | 170 场 54,400 拍，3,614,503 项比对，29,738 次独立快照复算。24 场未接通动作与 132 个负例如期拒绝。声音 855/855。 |
| Q92 series 与 cancel | 双席各 497 拍连续对局和各 220 拍旧取消前缀，复算及拒绝与冻结结果相同。 |
| Q86 ContactCheck | 16,612 拍及复算，182 个拒绝。空中 70、75 命中及 76 落空后均完成比赛。 |
| Q86 ReverseCheck | 11,588 拍及复算，76 个拒绝。两席反向取胜、胜利动作、第二局重开均保留。 |
| Q8 | 82 项 Python 测试通过。 |

既有原生记录本轮未重采。旧测试程序仍使用早先的 ParseGroundNormalSession，以上长局不构成在新必杀技入口完成满血 KO 的证明。

## 假零 1500 的下一道门禁

已另跑固定原生引擎的双席 70 和 125 间距。输入依次为下、下后、后、轻脚。首个旧探针在 t405 观察到待处理的全局暂停并按原设计报错。新的独立探针直接使用固定引擎 System.action 的暂停和动作队列代码，保留旧守卫作为反例。full 与 noextra 各 1,690 拍的 SHA-256 同为 `86eb43f353a59d4a9dddcb8328d576cc443e6888a02db290d41e1d990587010b`。

```sh
python3 tools/Q98/native/zero.py --engine "$CLEAN_IKEMEN" --archives "$ARCHIVES" --out "$Q98_ZERO"
python3 tools/Q98/native/zero.py --verify --out "$Q98_ZERO"
```

- 间距 125 时 t212 进入 1500 并获得 208 能量，t289 恢复控制，t290 回到 0。
- 间距 70 时 t252 进入 1501、1502，t253 绑定，t354 扣 221，古利查力度生命 979。t404 进入 1406。t404、408、412、416、420、424 分别请求两拍 Pause。12 个暂停拍根状态不推进，随机抽取为零，助手 8000 仍运行。t450 回到古利查力度自己的 5100，t521 恢复。
- **该路线只有原生证明。** Core 仍在 t210 拒绝假零的下后输入。需要单独接入另一套 CMD 计时、投技 HitDef、借态和动态伤害，分别调度暂停中的根与助手，以及古利查力度自己的存活倒地。直接复用本轮假零的落地程序会混淆所有者。

## 范围

本门禁只证明两套精确来源在上述路径可配对执行。暂限每局一次该必杀技、首次存活倒地、两次以内防御接触及已验证的方向序列。任意间隔的搓招、其他取消起点、额外借态、空中目标、快速起身、致死投技、重复投技和墙边续击均未开放。目标引用与根队列共享实体身份，不授权通用对象库替换角色根。没有重跑全部 Core、全量导入、公开 O2 或其他角色的原生整包。京、特瑞、卢卡尔沿用父提交边界，未合入并行分支。五包最终闭合仍为 **0/5**。没有改变 main、正式角色或可见性。
