# Q65 format 1 的两种特瑞字节次序

原 Q65 的 `8163d9a00cff010c3a34383b9a7f575b9e61783b5022f15fd67d84fbe0510509` 与规范输出 `0164eaf6b954228a020de766001514c5e0c3a2c1838079bd57325328bd814d83` 归属同一 Terry98。根端在授权原包上独立核验了三个 Python 种子及旧版还原。仅 0 的 VelSet 效果字段顺序从 y、x 变为 x、y。语义和快照所有者不变，保留 format 1。生成器只写规范次序。Core 在旧摘要基础上仅增加这个精确摘要。

本地策略测试先因缺规范指纹失败，修复后通过。此云端未重试受阻的特瑞下载。两份可用原包以 0、1、123 三种子复验，输出保持 Q65 旧字节。下列完整测试要求三份原包，输出目录必须在工作树外且尚不存在。

```sh
python3 tools/Q69/check_motion_wire.py
python3 tools/Q66/verify_motion.py --archives "$ARCHIVES" --engine "$IKEMEN" --out "$PRIVATE_OUT" &&
dotnet run -c Release --project tools/Q65/OwnedMotionCheck -- "$PRIVATE_OUT" &&
dotnet run -c Release --project tools/Q65/OwnedMotionCheck -- "$PRIVATE_OUT/legacy"
```

校验器只从规范产品还原兼容字节，核对 JSON 深度相等及旧摘要。任一种子、所有者、字节序或内容不匹配均拒绝。两次 Core 测试分别检查双朝向、模式分支、快照和篡改拒绝。
