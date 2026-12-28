# Q69 · 从角色自有开场到普通攻击、取消与受击

独立云端候选。基线 `4ea22b23509f4f4aa561e0139454c7d560209021`。真实原包编译，在 BattleCore 的 BattleSimulation 中通过物理输入执行，未接正式名册。完整角色依赖闭合和最终链接仍为 **0/5**。同分支的独立提交 `5bb0459` 保留 [Q65 两种特瑞字节次序](../../tools/Q69/motion-wire.md)。

## 复验

使用 Python 3.12 和 .NET 8。ARCHIVES 仅含私有授权 ZIP，IKEMEN 指向固定源码 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，PRIVATE_OUT 应为仓库外尚不存在的私有目录。不要提交生成的状态产品或原始素材。

```sh
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter"
PYTHONHASHSEED=0 python3 tools/Q69/owned_battle.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT"
PYTHONHASHSEED=123 python3 tools/Q69/owned_battle.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/repeat"
for f in root motion battle; do cmp "$PRIVATE_OUT/$f.json" "$PRIVATE_OUT/repeat/$f.json"; done
python3 tools/Q69/check_battle.py --archives "$ARCHIVES" --engine "$IKEMEN"
dotnet run -c Release --project tools/Q69/BattleEntryCheck -- "$PRIVATE_OUT"
```

假零的 root 和 motion 保持 [Q66 指纹](../integration-q66/README.md)。battle 产品 SHA-256 为 `45c9ac2eb06ad2647af2073204f4e8ac48d53df980cb3180c8bda4fd90aec5a5`。绑定 DEF、已加载状态库、AIR、SFF 和 SND 身份。校验所需声效的索引和数据范围，只产生请求，不播放或渲染。没有录入逐帧轨迹或外部模拟结果。

## 入口及依据

* `SourceActualNeutralProgram.ParseOwnedBattle(battle, root, motion)` 绑定三个私有产品。通过 `BattleSimulation.ForOwnedBattle`、`CreateOwnedBattleStart`、`Step` 执行。专用快照标识为 `Q69/C/ActualOwnedBattle`。复用 Q66 的有序全局执行器、Q65 的 0/20 正文、既有受击与防御时钟类型、共享随机流和 BattleCheckpoint。正常加载不授予该权限。双根摘要用于检查快照损坏，无签名保证。
* 按 compiler.go 7499、8556、8737–8759，正状态先编译角色 st/stN，再 cmd 和 stcommon。190 选中主状态文件的六控制器版本，遮蔽公共文件两控制器版本。无法判定同级先后时拒绝。5900 来自本包公共库。改动库存排序仍选择同一来源，另有 12 个编译拒绝。
* 根据 system.go 2507、2557–2575、2841、2902、3312–3353，采用明确的测试宿主首轮条件。单人队、PalNo 1、无跳过，start.waittime 和 ctrl.time 各 2 拍，时钟每拍推进，Intro 断言延长等待。按原始 5900 先建立键控助手并重置两组变量，再进 190。190 的 116 拍 AIR 自然结束时在同拍执行 0，宿主稍后才授予人控。测试以第 0 拍为第一次 Step，镜像首个可控拍为 120。未声称测得某个原生界面包的倒计时。
* 当拍队列中的新生 8000 与 20000 分别使用自身权限。20000 的 KeyCtrl 仅授予 −1，在首个同步人控边沿写本地槽后自毁。8000 开场无表盘对象，进入实战后按席位产生显示请求，在付款拍读取更新后的能量。每拍运行真实 −3/−2/−1 触发器，未编译的可达效果拒绝。负状态的防投断言只在相应状态号生效。
* 站立轻拳取原 CMD 的 x 边沿，读取敌我前宽及原始距离条件。200 攻击根据 HitDef 与当前 AIR 的 Clsn1/Clsn2 决定接触。执行新 HitDef 时重置本次命中资格，沿用 char.go 865–868、14151–14164 的单次目标边界。第一次扣除 56，攻击/受击方能量分别增加 62/20。第 5 个 MoveContact 计时点重新按下可取消回 200，按原表达式将第二次击退乘 0.8。受击执行 5000、5001 和 0，包含 5000/5005 实际受击框、反馈和恢复。
* 防守方在起拳拍按住后退，先进入 20。下一拍依据已提交的防御资格和真实威胁距离进入 120，再经 130 接触、150/151 受防、130/140 和 0 恢复。按 char.go 935–946 和 11654 的老版本默认值处理防御滑行和速度。防御无削血，保留双方能量、受防反馈和火花请求。

## 镜像验收

两席互换、两个随机种子、八组场景，共 32 局，每局 164 步。5,248 步逐步在新宿主从快照恢复，状态字节与事件一致。44 次起拳、12 次取消、32 次普通命中、4 次成功防御、36 次火花和反馈请求。两次完整命中时对方生命 1500 → 1388，能量 124/40。32 局均回到可控状态并接受后续走动。30 个拒绝涵盖输入、预置控制、重复 HitDef、篡改时钟或库身份等。

| 首次中心距或输入 | 实际结果 |
|---|---|
| 122 / 123 | 第四拍首次接触 / 落空 |
| 86 / 87 | 第五个接触计时点取消后，重击中 / 超出受击框 |
| MoveContact 4 / 5 | 窗口前不取消 / 重新进入 200 |
| 持续按住 x | 只起拳一次 |

[Q66 的复验命令](../integration-q66/README.md) 可直接使用这里的 root、motion。已复跑 Q66 4,192 步与 72 个拒绝，Q63 5,880 步、64 次跨所有者命中和 80 个拒绝，Q8 Python 82/82。Release 构建保留既有 CS8602。未运行原生 Ikemen 二进制、Windows、Godot、全量 Core 或 O2 历史七文件。

## 异主开场与普通命中

使用同一工作树、同一私有输出目录，另需授权 Krizalid ZIP。Q63 会话产品按原命令重建。固定源码树还需包含 src/sound.go。两个原包的 DEF、AIR、SFF、SND 和实际调用的语音编号均经过身份检查。Krizalid 的 Q63 AIR 指纹来自解码后重新编码的 UTF-8 文本，混合产品的开场与碰撞则共同核对原始 ZIP 成员字节。两处取自同一授权原包。

~~~sh
python3 tools/Q40/product.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/peer.json" --session200
for seed in 0 1 123; do
  PYTHONHASHSEED=$seed python3 tools/Q69/mixed_battle.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/mixed-$seed.json"
done
cmp "$PRIVATE_OUT/mixed-0.json" "$PRIVATE_OUT/mixed-1.json"
cmp "$PRIVATE_OUT/mixed-0.json" "$PRIVATE_OUT/mixed-123.json"
python3 tools/Q69/check_mixed.py --archives "$ARCHIVES" --engine "$IKEMEN"
dotnet run -c Release --project tools/Q69/MixedEntryCheck -- "$PRIVATE_OUT" "$PRIVATE_OUT/mixed-0.json" "$PRIVATE_OUT/peer.json"
~~~

* 混合产品 SHA-256 为 `18cf4181b5e9098ea29c025670c80087e03ce69b3056b281ed5da3c5dadb85b7`，三次编译字节一致。Q63 原产品保留 `ad68574e2fe44ebdb309736bcb68c336e1533f07412dc1bc71026704ec85023a`。9 个编译拒绝覆盖 5900 遮蔽、同级重名、控制权、音量、循环、资源、免疫、坐标和缩放。
* 调用 SourceActualNeutralProgram.ParseMixedOwnedBattle(battle, root, motion, mixed, peer)，然后 BattleSimulation.ForMixedOwnedBattle(program, ownedSeat, stage)。ownedSeat 为假零的席位 0 或 1。后续使用相同的 CreateOwnedBattleStart 和 Step。复用镜像的队列、动作选择、结算和共享随机流。新增快照标识 Q69/C/ActualMixedOwnedBattle。快照同时绑定两个实际根、不同的状态库、混合开场与接触产品和原席位排列。Krizalid 使用 [Q63](../integration-q63/README.md) 的原有负状态、0、受击正文、动画、摩擦及语音。结算由本场队列负责，没有写入虚构的 Q63 历史接触。
* 第 0 拍两个根从 5900 开始。假零的 −2 第 25 行依据真实敌方名字先转 190，再由 190 选 193。首拍不执行假零 5900 正文、后段全局随机抽取或 20000 的创建。第 1 拍才由 −2 创建 8000，双方根之后的动作槽立即执行它。Krizalid 使用公共 common1.cns.zss 的 5900 做两组变量清空、调色请求和转移。190 按对手名字选 192，P4 缺席。第 10 和 36 拍各有一次有来源的开场语音请求，后者保留源音量 60、混音前参数 111。
* 两边在第 88 和 200 拍分别同拍执行原状态 0。宿主等待到第 204 拍才给控制权，同时发出两条首次显示请求。第 209 拍按轻拳，第 212 拍由当前攻击框与当前受击框判定，第 213 拍扣血与增加能量。Krizalid 从 1200 到 1144，双方能量为 62、20。受击进入 5000、5001，第一次后退 5.75，经过 5005 动画并于第 224 拍执行 0。中心距 112 刚好命中，112.25 落空。每个时间点都来自输入测试的断言，运行时按源触发器、时钟与碰撞框推进。

异主验收共 18 局，两席互换、三种种子、三种距离。4,428 步均在新宿主恢复并比对状态字节、事件、输入快照和随机游标。12 次命中、6 次落空、24 次反馈请求，双方均恢复控制。种子 1、1234567 和 500 分别覆盖两个受击语音编号和不发声。27 个拒绝包含错席、错宿主、预置助手、受击时钟、额外输入和五种私有产品字节篡改。连同镜像共 50 局、9,676 步和等量复算。

## 五包剩余矩阵

| 原包 | 本候选的依据 | 仍未闭合 |
|---|---|---|
| CloneZero2000 | 自有开场、全局、助手、走动、轻拳及取消、镜像防御和受击、对 Krizalid 普通命中 | 更多命令和取消、异主受击、其他对象及整包链接 |
| Krizalid | Q63 原会话和本次 5900、专属开场、受击与恢复 | 本场反向攻击、防御及整包链接 |
| Kyo | Q66 异主走动和 Q63 双向普通接触旧回归 | 与假零的开场和普通接触、整包链接 |
| Terry98 | 根端提供三种子重建与旧序还原证据，本分支双摘要准入及篡改拒绝策略 | 此工作树未复跑特瑞原包，仍缺全局、对象与整包链接 |
| Rugal2002 | 保留 Q65 的 0/20 和三种子输出核验 | 本分支未合入并行动态助手工作，仍缺整包链接 |

混合入口只准入一侧一次按键，另一侧无输入，单人队、首轮、无跳过、无墙角、无同时出招。镜像取消与防御的验证不外推至异主。所有新产品仍声明 dependencyClosed=false 和 finalLinked=false。角色可见性、普通 ZIP 入口与 main 保持原状。E5 专用 1000 招式及目标链的安装条件独立，本次没有将其历史轨迹、特制伤害或目标权限移入 200。没有额外接入 S2 专用入口。

[Q66 的历史门禁说明](../integration-q66/README.md) 继续适用。[Q6](../integration-q6/README.md) 隐藏路线、O2 的 324,755 帧七文件与 [Q7](../integration-q7/README.md) 默认缺 ACT 或外部文件的 14 行原结果未重跑。[旧全量 Core/Python 失败及缺件报告](../integration-q8/multiple-root-entries.md) 仍保留，历史 TRX 缺口未补齐。本报告的实测限于原包离线编译与实际 Core 的 BattleSimulation，不包含外部独立模拟器或 Ikemen 原生采样。
