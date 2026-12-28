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
