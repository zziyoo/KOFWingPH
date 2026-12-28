# Q66 · 角色自带公共状态与全局调度

基线为 Q65 `5c883fefeadaf2c054ff000c54a216c21ca12421`。本候选限云端隔离验证。正式角色可见性与五包整包闭合数 0/5 保持原状。

## 私有输入与源产品

`ARCHIVES` 指授权 ZIP 目录，`IKEMEN` 指固定 Ikemen 源码树 `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`。`PRIVATE_OUT` 指工作树外的全新私有目录。不要提交输出。

```sh
python3 tools/Q66/owned_root.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT"
python3 tools/Q66/check_source.py --archives "$ARCHIVES" --engine "$IKEMEN"
```

CloneZero2000 的 DEF 显式指定本包公共文件。原公共走路入口拒绝该输入。新入口对已加载库的 −3、−2、−1、0、20、8000 逐个要求唯一，不推断重复文件次序。三个全局各 117、88、42 个控制器，98 行命令。8000 为无键控的显示助手，有 69 个控制器及 37 个无碰撞 AIR。所有触发字段均编译，未链接的效果保留显式空值，运行时若触发必须拒绝。

| 私有产品 | SHA-256 |
|---|---|
| 0/20 | `923b50bad8ee0109aa17b8f3c6d9e54019a94a8f96319bbedd9713a2fb426ca4` |
| 全局与显示助手 | `2f5610133a1d2c04889b7d1be5a9225ac9f9b3fc21c7ff8cfb20cb373d1b0f9a` |

Q64 原生成器遍历集合时会改变 JSON 字节。本次对效果字段按键排序，假零、卢卡尔在三个哈希种子下均重现 Q65 既有指纹。Q66 新源产品两种哈希种子一致，七个负例拒绝。本阶段没有新增原生二进制实测。

## BattleSimulation 实际入口

`SourceActualNeutralProgram.ParseOwned(rootBytes, motionBytes)` 校验两个独立原包编译产物，随后使用已有 `BattleSimulation.ForActualNeutral` 或 `ForActualMixedNeutral`、`CreateActualNeutralStart` 和物理输入 `Step`。镜像从双方已获控制的空助手表开始，最小中心距 80，最多 600 帧。与 Q58 的两个不同所有者互换席位时最小中心距 240，最多 112 帧。超界、近身、接触、攻击、AI、无证明的模式或辅助对象、双击窗口内再次按下均拒绝。

```sh
python3 tools/Q50/product.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/kyo.json" --walk
python3 tools/Q40/product.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT/kriz.json"
dotnet run -c Release --project tools/Q66/OwnedRootCheck -- "$PRIVATE_OUT" "$PRIVATE_OUT/kyo.json" "$PRIVATE_OUT/kriz.json"
```

四个种子，镜像四局，混合十六局。共 4,192 步，在新建宿主上通过 4,192 次快照逐字节与事件比对。假零实际座席帧 6,592，其中行走 1,496、待机 5,096，120 次松开归零、8 次直接反向。首拍两根先执行，24 次 8000 出生对应 48 条首拍 Explod 请求，每个助手在首拍和其后每拍都发出一次有效 ModifyExplod。请求层保留停止声音、显示标志和效果，未绘制或播放。运行时拒绝例涵盖输入、速度、全局变量、显示归属、随机游标、年龄、边界、旧快照和错配产品。
