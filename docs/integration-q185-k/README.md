# Q185-K　站防结束后的走动、反击与后撤步

**京在第 610 拍恢复控制。** 同一拍的普通命令检查仍在硬直中。只有恢复控制后的第二次检查可以立刻选招。仅按住后方时，首次实际后走要等到 611。后撤步在两拍都能发动，但 105 的前态、落地和再次取得控制的时间不同。

从 [Q184-K](../integration-q184-k/README.md) 的 `dfa4efa59c2844352bc314e0085700b3fc77a1d8` 独立派生。[ParseGuardWalkSession](../../core/BattleCore/Combat/SourceActualNeutralProgram.GuardWalk.cs) 在 Q184 的 14 份产品与固定 `system.zss` 之外显式接收后撤步产品，两根必须具有同一能力。检查点为 `Q185/C/GuardWalk`，旧版本省略新增字段。现代对战的转向、移动预输入、正式名单和隐藏状态不变。完整角色链接仍为 **0/5**。

## 输入如何决定动作

[原生采集](../../tools/Q185/native_retreat.py) 固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，使用授权京与古利查力度原包。左右席互换，双方槽 1，种子 1，分别以 1000 和 0 气进入首局。真实开场、Helper 2020 命中、起身、低气量回退和后续走位均从物理按键执行。古利查力度 589 按下、590 下加 X 发动 400。下文拍号从 0 起算，供复查原生观测，宿主根据受击时钟、方向边沿和源条件作决定。

- 592 京首次按后，120 当拍交接 150。593 只结算一次，削血 0，京加 7 至 23 气，古利查力度加 8 至 171 气。原生在命中停顿期间没有读 −1 命令。防御滑行仍保留按键计时。
- [SourceDoubleTapClock](../../core/BattleCore/Input/SourceDoubleTapClock.cs) 复用原 CMD 的 10 拍窗口。差 10 拍的 602 仍可完成 BB，603 才能成为新首步。保持不产生新的按下边沿。
- 609 结束时仍在 151，控制关。610 先在 151 读命令，再经 130 到 140。系统 +1 恢复分支再次运行 −1。没有招式接管时，140 的第一拍可控但未走动。611 若仍按后，先选 20，再进入负状态调度。
- 原 CMD 第 104–107 行给出 BB，第 1080 行起的 105 选择在两条站轻拳之前。实际 BB 通过时该次 −1 不再检查 X。实测没有把同时按后加 X 扩展为合法输入。

| 592 后的京输入 | 原生结果 | 本入口 |
|---|---|---|
| 保持至 615 松开，或分别在 609、610 松开一拍再按住 | 611 进 20，AIR 21，松开回 0 | 通过 |
| 593 松开，之后不按，或 609、610 重按但 611 已松手 | 140 正常结束，615 回 0 | 通过 |
| 593 松开，609 或 611 重新按住并走动 | 611 开始后走，实测全部走动例合计覆盖 1、2、3、4、5、8 拍 | 通过 |
| 593 松开，609 点后，610 松后按 X | +1 重新选中 200，612 命中，613 结算 | 通过 |
| 593 松开，610 点后，611 松后按 X | 200 在接近 10 拍时 613 命中，接近 9 拍时落空 | 通过 |
| 593 松，603 按，605 松，610 再按，612 松 | 151 先读到 BB 但无控制，140 重读 BB 后进 105，628 落地，632 回 0 | 通过 |
| 同样前缀，611 再按，612 松 | 20 当拍让位给 105，没有叠加走动位移，629 落地，633 回 0 | 通过 |
| 593 松后在 602 再按，或新前缀 603 后在 609 再按 | BB 被读到时没有控制，下一拍已失效 | 保留拒绝 |
| 新前缀 603 后在 612 再按 | 原生 20 进 105，630 落地，634 回 0 | 超出恢复首拍，拒绝 |

## 从源状态到下一次交手

[生成器](../../tools/Q185/retreat_product.py) 从原包核对 CMD、所属根、常量、两条 AIR、图像及声音依赖。京自有 CNS 第 501、529 行起的 105 和 106 分别有 3、5 个控制器。产品在 `PYTHONHASHSEED=0/123` 下逐字节相同，SHA-256 为 `163528ab51f41446e1be2fa6f4ab75860bdc6b9e350665edb38c839d01230eb1`。Core 限定产品摘要、所有者和原指令窗口。生成器保留同名 trigger1 的有序合取，防止落地检测丢掉前两项。

- 走动使用原先的移动和摩擦。只后走一拍时，611 相对位移为 −2.5，612 回 0 仍有约 −2.125 的滑行，613 停住。两席比较原始二进制浮点位置和速度。
- 105 的 AIR 时长为 2、−1。第二元素首拍发出 S5,1 请求并读取后撤速度 (−5.8, −4)，重力为 0.56。每拍先检查第二元素时间、下落速度和当前高度，再积分。水平速度生效 16 拍，相对后退约 92.8。保留起步贴地和进入 106 前的过地面采样，几何例外限于已绑定且尚未落地的源 105。
- 106 当拍发出 S4,0，清速度、归零高度并请求扬尘，偏移 (−5, −2)，间隔 1。4 拍后按动画时间回 0 并取得控制。仅核对新源控制器的请求，未验收渲染、混音或引擎自动生成的摩擦尘。
- 上述 200 反击命中时仅扣 23，双方分别加 16、13 气。落空无该笔支付。所有场次在 636 均已回到可控 0，645 起重新向前走。普通路线走 15 拍，680 和 735 双方先后出拳。后撤路线走 46 拍，京 712 按 X 选择 205，714 命中、715 支付 23 伤害和双方 16、13 气。古利查力度 767 以 200 还击，769 命中、770 支付 30 伤害和双方 21、18 气。803 与 939 均已恢复，后撤路线最终京为 970 血、57 气，对手为 904 血、205 气。

## 实测范围

[Core 用例](../../tools/Q175/RouteCheck/ContactCase.cs) 与[逐拍检查](../../tools/Q175/RouteCheck/Program.cs) 使用物理方向和按键。原生记录只供对照，不向宿主注入状态、气量、坐标或控制结果。

- 冻结 Q184 入口对 28 场均拒绝，609 拍 6 场、610 拍 10 场、611 拍 12 场。新检查同时保留对旧入口的拒绝断言。
- 独立构建并采集两轮原生。每轮 17 种输入 × 两席 × 940 拍，共 34 场、31,960 拍，含 6 场范围外对照。每轮 411,518 行归一化观测完全相同，SHA-256 为 `624cb8b78ded25cc87e4bdfd5668561dc38fda89bfbee4ada5220b5cce0d6bef`。去除新增观测后，602 边界每席 11,829 行与 Q184 一致。
- 每轮 Core 以真实 `BattleSession.StepExact` 执行 28 场。每拍从执行前的检查点读回，在独立 `BattleSimulation` 上重新步进，对比检查点和请求。原生每场均从开场执行，没有测试原生存档恢复。双方校对状态、前态、时间、AIR、控制、坐标、速度、气血、共享随机、接触账本与相关请求。
- 每轮 18 场后走或原地解除、6 场反击（4 命中、2 落空）、4 场后撤步。合计 26,320 拍和等量恢复，整场累计 116 次伤害支付、28 次防住、24 次推挤、691,996 次共享随机推进，6,045 次拒绝检查。两轮 Core 输出的 SHA-256 均为 `32c28f8b468c834cdbd40295fe4bdc870f8f53085e4a07b079653e163c8ac0ea`。
- 检查点从每段方向松开与重按的边沿重建 BB，复算起跳、重力、位置和落地。拒绝产品篡改、混用旧根、能力漂移、重签后的错误时钟、伪造空中位置或速度和错误落地时间。动作范围外继续拒绝第九拍连续后走、后加 X、下后、轻脚及上表三组未接入的 BB。

**边界**　保留 940 拍和六次接触上限。每场仍报告一次原包缺图 `7000,11`，没有补图。没有验证后撤期间的新威胁、自由连续 BB、换边、墙边、KO 或换局。下一项可直接利用 612 原生对照，扩展从恢复首拍之后发起的后撤步，并核对已经发生实际位移时的制动与优先级。原包、产品、引擎、轨迹和二进制均保留在私有环境。

## 复跑

从仓库根运行。按 [Q184 私有环境说明](../integration-q184-k/README.md#复跑) 准备 Go、Python、.NET 8，以及干净引擎 E、授权原包目录 A、仓库外私有目录 P。P 中保留各阶段产品、原生基线和原输出。两份新原生目录和两个 retreat 文件必须尚不存在。

```sh
set -eu
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter" PYTHONDONTWRITEBYTECODE=1
set -- "$P/pair0.json" "$P/subject.json" "$P/peer.json" "$P/cast.json" "$P/fall0.json" "$P/session0.json"
set -- "$@" "$P/x0.json" "$P/recast0.json" "$P/close0.json" "$P/release0.json" "$P/launch0.json" "$P/route0.json"
dotnet build tools/Q175/RouteCheck -c Release -p:NuGetAudit=false -p:RunAnalyzers=false
check=tools/Q175/RouteCheck/bin/Release/net8.0/RouteCheck.dll
python3 tools/Q185/native_retreat.py --archives "$A" --engine "$E" --out "$P/native185-0"
python3 tools/Q185/native_retreat.py --archives "$A" --engine "$E" --out "$P/native185-123" \
  --repeat "$P/native185-0" --previous "$P/native184-0"
for seed in 0 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q185/retreat_product.py --engine "$E" --archives "$A" \
    --subject "$P/subject.json" --out "$P/retreat$seed.json"
  dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-walk "$P/retreat$seed.json" \
    "$E/data/system.zss" "$P/native185-$seed" > "$P/q185-$seed.txt"
  tail -1 "$P/q185-$seed.txt"
done
cmp "$P/retreat0.json" "$P/retreat123.json"
cmp "$P/q185-0.txt" "$P/q185-123.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-retake "$E/data/system.zss" "$P/native184-0" > "$P/q184-on185.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --guard-start "$E/data/system.zss" "$P/native183-0" > "$P/q183-on185.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --contact-release "$E/data/system.zss" "$P/native181-0" > "$P/q181-on185.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --standing "$E/data/system.zss" "$P/native180-0" > "$P/q180-on185.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --reversal "$E/data/system.zss" "$P/native179-0" > "$P/q179-on185.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" --edges "$P/native178-0" > "$P/q178-on185.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/low0.json" "$P/native177-0" > "$P/q177-on185.txt"
dotnet "$check" "$@" "$P/exit0.json" "$P/native176-0" > "$P/q176-on185.txt"
dotnet "$check" "$@" "$P/native175-0" > "$P/q175-on185.txt"
for version in 184 183 181 180 179 178 177 176 175
do
  cmp "$P/q$version-on185.txt" "$P/q$version-0.txt"
done
sha256sum "$P/q185-0.txt" "$P"/q1??-on185.txt
Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```

## 冻结门禁

以本次 Release Core 重跑旧入口。旧门禁和最终 Q185 检查使用隔离构建，期间仅修正新检查和换行，已比对两份 Core 的全部 23,278 个方法体。历史原生轨迹沿用私有冻结版本，下列输出和对应基线逐字节相同。

| 入口 | 场数 | 拍数 | 输出 SHA-256 |
|---|---:|---:|---|
| Q184 | 26 | 24,440 | `c37aa37cdfb42ca5f91b8deb098486de02bbe275d37f0723f2f5631ed60f7ae8` |
| Q183 | 28 | 26,320 | `dafd6ff7a9b06e2bce95592d5170da3582bb91119beef0457922cbcc70ee3fc4` |
| Q181 | 26 | 24,440 | `d4f54971a7af7e70c5ac24e38682b5caeb8d82cdf08553196a2f6018faa5656b` |
| Q180 | 30 | 28,200 | `80570b4732110c1927bc8b7e88c5a7ef2ee514942c9f3f9b06a88c6cf39da87d` |
| Q179 | 18 | 16,920 | `a7ad981981edbb6e5a2e75e7757032658758b4b35390eceafcc6f661504e9b22` |
| Q178 | 30 | 28,200 | `3bbe4ff6604717f6d5c805db7ea4ade238d664a994fff3214c4d863d9a21bdc1` |
| Q177 | 16 | 15,040 | `2afac8029373ee18307b2b9a015617d3f70deb592fd0246077ede61a27fc6775` |
| Q176 | 14 | 13,160 | `25cd3b9711ae466d95fc2419fef12220220231068d86a639adcac59b86c2c94f` |
| Q175 | 18 | 16,920 | `437808a72c2d3631504ab35844536e9fd15781980e90a3403eae1077d129d411` |

另有 23 份历史输出逐字节一致，覆盖 Q174、Q173、Q172、Q171、Q170、Q169、Q168、Q138、Q137、Q133、Q129、Q127、Q124（Terry 样本 0）、Q63、Q57 和八份兼容摘要。复跑命令见 [Q174](../integration-q174-k/README.md#私有环境复跑) 与 [Q173](../integration-q173-k/README.md#私有环境复跑)。Q174 的 3,040 拍输出 SHA-256 为 `1093e248768d07b623e0aa88fcc72cdf5d13fc85d5856d965c97812ec523a10f`，默认 1,280 拍摘要为 `6B70C53CBC6D6DFB7A58B8AE90119C11CD189B154DCFC1E7EAC4B42760323406`。Q8 通过 82 项。未运行全仓套件。构建保留原有 `BattleSimulation.SourceObjects.cs` 第 152 行 CS8602 警告。
