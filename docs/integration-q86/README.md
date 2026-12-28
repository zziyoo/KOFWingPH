# Q86 · 空中轻拳命中、落地续战和两局结算

基线 [Q80](../integration-q80/README.md) 的准确提交为 `e9fe3045cc8b1d27b93cd8afb4fed6968a995faa`。只新增显式装载的隐藏入口。五包完整依赖闭合和整包最终链接仍为 **0/5**，默认导入和角色名册保持原样。

## 实测边界

假零和古利查力度从双方 5900 开始。双方满血，每局获控后等 4 拍，向上 6 拍，松开 15 拍，按 X 一拍，松开 59 拍。落地后按实时位置让古利查力度走近并停步，假零继续按地面轻拳直到 KO。每局都有原生胜利动作及淡出，第二局走正常 5900，保留能量和随机进度。

| 起始间距 | 每场逻辑拍 | 每局空中 / 地面命中 | 每局末拳扣血 | 每场随机推进 | 胜利动作 | 每席比较项 |
|---:|---:|---:|---:|---:|---|---:|
| 70 | 2,748 | 1 / 21 | 11 | 6,646 | 181、181 | 189,629 |
| 75 | 2,752 | 1 / 21 | 11 | 6,651 | 182、182 | 189,897 |
| 76 | 2,806 | 0 / 22 | 24 | 6,793 | 181、181 | 193,275 |

每行交换两席，合计 **16,612** 次 BattleSimulation.Step。每拍在独立装载的第二个宿主从上拍检查点复算，核对原状态不变、提交存档字节及事件序列一致。177 个拒绝测试包括错误产品、旧会话、间距 69、命中授权重用、受击时钟、结算记录和第三局。每场共计扣血 2,400，假零两胜，终场能量 2728 / 880。固定版 Ikemen GO 的 full、noextra 各独立执行 16,612 拍，两种配置的观测行摘要一致。Core 只在提交之后与 full 比较。逐拍字段沿用 Q80，涵盖双方状态、生命、能量、运动、停顿、受击时钟、跳跃、600 的源 HitDef 和碰撞框、资源、胜负、随机种子与当拍调用数。

首局从 0 编号，70 和 75 在第 242 拍触碰，第 243 拍扣 69 并加能量 62 / 20。攻击方从第 243 至 252 拍冻结，受方从 shake=11、hit=10 推进，253 拍震动归零，254 拍转 5001。假零 256 拍落地、261 拍回 0，古利查力度 264 拍回 0。76 未触碰，246 拍落地。首个地面接触分别在 302、304、294 拍。时刻均为观测结果。

## 源执行和权限

* `SourceActualNeutralProgram.ParseAirContactSession` 依次接收 Q80 的 battle、root、motion、mixed、peer、session、roll、match、knockout、victory、jump、air 字节。调用 `BattleSimulation.ForMixedOwnedBattle` 和 `CreateOwnedBattleStart` 后用正常 FrameInput 推进。检查点使用独立的 `Q86/C/MixedAirContact`。旧 ParseMatchSession 仍拒绝 76 以下的空中出拳。
* 当前授权限于间距至少 70 的垂直跳、对向静止站立 0、实际 600 命中且非致死，每局最多一笔空中结算。命中由当前绘制元素的真实 Clsn1 与对手 Clsn2 逐框相交决定，接边也算命中。存档复算重走跳跃轨迹，校验首个接触和冻结。原生 atktmp 在接触后仍为 1，源攻击属性继续可读，独立的单次接触权限已经消耗。
* 按实际变量求值 HitDef，受击使用受方原有状态库，停顿期间只执行允许的全局控制器。账本区分空中与地面付款，落地清掉跳跃游标后仍保留本局空中记录。未开放空防、空中被击、空中取消、移动受方、多人推挤及空中致死。

## 私有复跑

按 Q80 文档在仓库外生成 12 个私有产品。原生环境和日志格式见 [原生门禁](../../tools/Q86/native/README.md)。使用 Linux、.NET 8、Python 3.12 和固定版 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。

```sh
umask 077
export PYTHONPATH="$PWD/tools/MugenImporter"
python3 tools/Q86/native/check.py --engine "$CLEAN_IKEMEN" --archives "$ARCHIVES" --out "$PRIVATE_NATIVE/contacts"
dotnet run -c Release --project tools/Q86/ContactCheck -- "$PRIVATE_OUT" "$PRIVATE_NATIVE/contacts"
```

ZIP、展开内容、编译产品、日志和二进制仅保留在私有目录。未做图像和混音比较，未改正式角色可见性。Q80 四路线原生日志复用，Core 重新运行 22,656 拍，旧拒绝数依次为 42、54、56、71。Q8 通过 82/82。
