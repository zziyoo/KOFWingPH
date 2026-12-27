# F4 原包双席根投技对照

[采证清单](receipt.json) 和 38 条 JSONL 来自 [F2 的固定 Ikemen 与原包](../../r19-root-throw-1500/README.md)。各场使用相同角色镜像对战。名称结尾 0、1 表示首次出招席，帧从 roundState 进入 2 的首拍 t0 起算。每组均从独立进程分别完成普通对局与逐拍原生 SaveState、LoadState 继续运行，各计 24,114 拍。程序只向两席输入按键。生命在局前指定，镜头和开场时间只在另标场景的私有舞台或比赛配置中调整。

清单的 `inputs.pads` 每项为 [席, 首拍, 末拍, 位掩码]，含两端。2、4、8、16 分别表示下、左、右、A。其余拍中立。所有坐标为原生世界坐标，localVx 按角色朝向，帧末 xmin、xmax 随镜头变化。观察列、帧末和扣血附加字段见清单。下文位置以首席出招举例。

## 接触边界与时钟

标准输入从 t4 起向前走，再于 t51–54 依次按下、下后、后、A，t94 观察真实结算。六组只改变前行拍数，间距按每拍 3.08203125 计算，JSON 浮点显示略有舍入。

| 场景 | 前行拍数 | t94 水平间距 | 双席结果 |
| --- | ---: | ---: | --- |
| beyond | 10 | 109.1796875 | 空挥 |
| outer | 11 | 106.09765625 | 空挥 |
| edge | 12 | 103.015625 | 取得 |
| far | 14 | 96.8515625 | 取得 |
| near | 15 | 93.76953125 | 取得 |
| close | 24 | 66.03125 | 取得 |

两组空挥都从 t54 进入 1500，t131 取得控制，t132 回 0。未记录 p2、目标、借库或扣血。表中两侧的相邻样本只给出边界区间。取得记录均为属性 1025（S,ST）、HitID 1500、hitResult 1。未测试区间、免疫规则和其他属性不能从表中外推。

- 默认开场 GameTime 为 125。t94 双方 1501、1502 待初始化，t95 记录 TargetBind (85,0)，帧末剩余为 0，t96 解除。t196 元素 17 扣血，t246 元素 29 转 1406。非致死时 t247 起每隔 4 拍发出 Pause 共 6 次，每次随后两拍冻结。
- clock 只将私有 fight.def 中 ctrl.time 从 3 改到 4，实测开场 GameTime 为 126。相同输入转入 1406 的当拍 GameTime 为 372。Pause 自 t246、Time 0 开始，末次 t266。两种首帧奇偶都于 t292 归还至受方自身库 5100。
- spare 与 lethal 分别从生命 116、115 开始。按 [F3 的扣血公式](../../r19-root-throw-live/native/README.md)，请求均为 −221，扣血前 finalDefense 为 1.9230769872665405，实扣 115。前者剩 1，t345 进 5120 并释放，t372 站起。后者归零，t246 转 1406，没有 Pause，t280 归还，t306 进 5150 释放。
- shiftko 初始生命为 1，出招推迟一拍，t95 取得，t197 实扣 1，t247 转入 1406 时 GameTime 为 372。也没有 Pause，t281 归还，t307 进 5150。致死与否需看真实结算，偶数时钟本身不足以触发 Pause。

## 移动和回收

away、follow、wide 用同一段接近输入。施方 t4–67 向后，受方 t4–103 向前。t4 双方局部 X 速度依次为 −2.6197267 和 2.6197267，实际世界坐标均向左移动约 3.08203。t111–114 出招，t154 双方 X 为 −267.72656、−237.72656。t306 转入 1406，t352 归还 5100，t356 进 5101，t375 进 5110。t405 双向索引清除并进入 5120，t432 站起可控。

| 受方 X | t352 | t356 | t357 | t404 |
| --- | ---: | ---: | ---: | ---: |
| away | 22.25 | 22.25 | 22.25 | 22.25 |
| follow | 22.25 | 22.25 | 26.25 | 122.26583 |
| wide | 184.4735 | 184.4735 | 192.5735 | 375.82343 |

away 中的 22.25 正是当时的 xmax。follow 让施方从 t352 到 t409 前进，镜头移动后受方仍有滑行。wide 只把私有 kfm 舞台的 startzoom、zoomout、zoomin 定为 0.4，t352 屏边为 ±385。三组受方 t352–374 的 localVx 均为 −8.1。t352–356 位置不动，wide 从 t357 起每拍前移约 8.1，至 t374 为 330.2736。t375 首次衰减至 −6.8850007，t404 为 −0.06180921，t405 归零。镜头与接触时的朝向、墙边约束应分别检查。

## 归还后的操作

- walk 从 t292 到 t313 前行，t292 施方进入 20 时仍持有受方。recast 在 t293–296 再次出招，t336 空挥，旧目标保留至 t345 释放。t373 恢复控制，t374 回 0。此例同时有距离和受击状态差异，不能判作单独证明某种免疫。
- chase 在 t292–381 继续接近，受方 t372 自然站起，t432 第二次结算，t534 剩 1058，t630 再次归还。swap 改由原受方在 t376–465 接近，t516 反投，双方各剩 1279。初投席为 0、1 时第二次归还 X 分别为 −227.75、227.5，两条原始镜像轨迹保留这一差值。
- triple 在 t94、516、938 同席取得。long 在此基础上延长至九次，每隔 422 拍按同一组接近和出招指令。两席都从 1500 依次降至 1279、1058、837、634、448、271、130、15、0。最后一次 t3470 取得，t3572 扣血，t3622 转 1406，t3656 自身库 5100，t3682 进 5150 释放，记录至 t3690。各次请求相同，实扣由扣血当拍的防御与剩余生命决定。

本层记录固定镜像对局。未出现 1502 的受方主动分支，未证明其他角色、Helper、Projectile 或任意中断组合。对宿主开放的路径另由候选代码、测试和宿主回放界定。

## 复验

仅校验发布的数值、输入、事件、帧数和恢复投影可在仓库根目录执行以下命令。脚本为 JSONL 统一 CRLF 与 LF。恢复流摘要来自真实逐拍读档的第二次运行。离线校验用公开 `end` 双席字段重建紧随其后的两个 `loaded` 行，检查与采证时的恢复流摘要一致。完整原始日志和二进制的独立验证仍需本机重采。

```powershell
python tools/R19RootThrowContracts/Native/verify_contracts.py --published
```

重采沿用 F2、F3 的 Windows 构建环境，指定全新的 D 盘私有 `$work`，TEMP、TMP 和 Go 缓存也指向 D 盘。以下命令中的 `$ik`、`$resources`、`$zip` 和 `$bash` 分别指向固定 Ikemen Git 仓库、Windows 资源目录、原包和 MSYS2 Bash。普通场景保留同一批次已完成的场次用于续跑，换构建或更改输入后使用新目录。

```powershell
$n = 'tools/R19RootThrowContracts/Native'
python tools/R19RootThrowLive/Native/build_live.py $ik $work $bash
python tools/R19RootThrow/native.py $work $resources $zip
python "$n/capture.py" $work 0
python "$n/capture.py" $work 1
New-Item -ItemType Directory -Path "$work/batch"
Copy-Item -LiteralPath "$work/engine" -Destination "$work/batch/engine" -Recurse
python "$n/build_batch.py" "$work/batch" $bash
python "$n/batch.py" $work solo long0
python "$n/batch.py" $work isolated long1
python "$n/batch.py" $work reload long0 --restore
python "$n/batch.py" $work reload1 long1 --restore
python "$n/batch.py" $work check swap0 triple0
python "$n/verify_contracts.py" $work
```

36 组短局直接用 F3 观察器。两组长局使用从其私有源码复制构建的扩展观察器，将观察器的超时保护从 1500 提到 5200，每局独立启动。附加交叉检查才启用同进程序列，先在 t0 中立帧完整存档，跑完 swap0 后恢复 t0，再按 triple0 的按键运行。重置的是日志帧号，游戏时钟由引擎存档恢复。两条轨迹逐项对照各自的独立进程，不另计入 38 组。普通流与读档流对照只将空的双向索引 null 和 [] 统一，所有数值、事件顺序、两席身份逐项相等。清单记录本机观察器、私有普通及恢复日志、公开轨迹的 SHA-256。原包、原始日志和构建产物都留在仓库外。
