# Q124-T　根角色出生选色与人控权限

冻结父提交为 `d01b802f9bf36c1bced68ac8a2c569b19935af62`。**Terry98 本轮未获原包，五包最终链接仍为 0/5。** 只增加可选入口，正式名册、安装和可见性均未改变。

## Terry98 的实际边界

- [Q6 原始矩阵](../integration-q6/matrix.md)在未给 ACT 时卡在 181→185、183→186 的独立调色板创建。[Q7](../integration-q7/README.md)已在指定 ACT 时生成这两个局部程序及 187。菜单默认槽 4 和 Quick VS 省略选色的槽 1 共用 ACT，却有不同的局部计划指纹。创作者 181、183 仍未链接。指定 ACT 后，整包首个已记录阻塞是 1000 第 34 行到 1020 的攻击及父变量写入。
- 此云端只缓存另四包。授权 `terry.zip` 为 4,977,789 字节，SHA-256 为 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`。Library 官方 materialize 返回 HTTP 401。缺包实测在写出前拒绝。未从其他来源补包。
- 本轮检查了 [Q7 原生记录](../integration-q7/native.json)的四个选色摘要与当前策略 SHA-256。公开记录只用于校验。生成命令要求真实 ZIP，经 `archive_inputs`、Q64、原导入器的 `compile_character` 从同一份来源生成。对 Terry 还须重新得到两个独立对象程序、逐站匹配的槽号、ACT、SFF、RGBA 表及 Q7 规范计划指纹。浅克隆使用已钉住的完整当前策略摘要，不需要获取历史 C2 文件。
- **未运行** Terry 生成、两个 Q65 ABI 的真实字节执行、原生开场及 Core 5900、全局状态、首个 Ctrl、行走、普通攻击、结算或恢复。新门禁要求选色与实际 0/20 产品同属一个 ZIP 和 DEF。即使该局部检查通过，也不能用假零的 5900 或通用站姿启动 Terry。后续须以真实源验证 Terry 的全局与开场状态依赖及角色身份谓词。

## 新入口

[编译](../../tools/Q124/birth.py)只接收已验证的明确色号或 DEF 默认值。无随机补选、菜单按键转换或动态换色。身份由 owner、ZIP 和 DEF 摘要绑定，未猜测姓名或作者。沿用 SFF v1、ACT 解码及角色自身的公共状态库。根的 0,0 和 9000,0 可以使用不同物理色库。未扩大 Q7 独立 Helper 的单色库证明。

[SourceOwnedRootBirth.Parse](../../core/BattleCore/Combat/SourceOwnedRootBirth.cs)验证选色产品、原有 Q65 动作字节及适用的局部计划。两席分别传给 `BattleSimulation.ForOwnedBattle(source, stage, one, two)`，再调用 `CreateOwnedBattleStart` 和 `Step`。绑定检查动作库、原包、DEF 及战斗 SFF。每席的 `SourceBirthPalette` 进入首局快照和双方摘要，恢复时与当前实例的选择核对。全局触发器通过实际槽号读取 PalNo。旧重载保留 PalNo 1，空字段不写入检查点。混合对局与后续轮次未开放该入口。

## 原生与 Core 对照

用授权 CloneZero2000 原包做独立实测。固定 Ikemen GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，沿用 [Q74](../../tools/Q74/native/README.md) 的 98 文件清单、角色读取编译、输入缓冲、动作队列和全局碰撞。Go 同包测试实际调用 `loadPalettes` 与首局 `remapPal`，检查逻辑色库、两个关键精灵及所选 RGBA 表。仅以无图形上传端接收调色板纹理。未启动选角 UI、渲染、声音或完整游戏循环。各局独立进程，种子 1，起点 −40、40，双方原始生命 1500。Core 生成物理按键，原生日志仅供断言。

|被测槽号|原生双席|实际 BattleSimulation|
|---|---|---|
|1、2|4 局各 166 拍|664 拍及逐拍检查点复算。t120 首次可控，t125 按 X 进 200，t128 触及，t129 各付一次 56，能量 62/20。双方恢复后 t157–159 按后，进入 20、AIR 21，t160 松开回 0|
|7、12|4 局各 360 拍，无任何输入|每局仅 t0 对齐并复算，t1 真实 −3 触发 var(59) 写入，原生为 1，Core 的人控域拒绝。原生继续至 t120 已主动进入 220，未把 AI 后续算作 Core 覆盖|

1 与默认 7 共用 ACT，2 与 12 也共用 ACT。保留旧固定 PalNo 的红测报 `Accepted human AI override`。改由原触发器读取槽号后，人控复算与 AI 拒绝均通过。逐拍比较状态、时间、动画号、Ctrl、朝向、横向位置和速度的 float32 位、生命、能量、输入、停顿、var(59)、PalNo 与共享随机种子及推导抽取次数。检查点重算比较全部序列化状态与事件。原生未执行存档读回。原生 2,104 拍，按文件名排序的 BIRTH 和 STEP 行统一 LF 后 SHA-256 为 `638d714f3097527350b96639c3b4367ad359f8b2e60b459c929d17d9cfcece51`。

## 云端复跑

沿用 Q74 的 Go 依赖、Python 3 和 .NET 8。下列 `P` 是仓库、原包和引擎以外的私有新目录，`A` 是授权 ZIP 目录，`E` 是固定引擎源码。实际生成物与原生日志只留私有目录。

```sh
set -eu
umask 077
mkdir "$P"
python3 tools/Q124/native.py --archives "$A" --engine "$E" --out "$P/native"
python3 tools/Q69/owned_battle.py --archives "$A" --engine "$E" --out "$P/b"
python3 tools/Q66/verify_motion.py --archives "$A" --engine "$E" --out "$P/motion" --owner CloneZero2000 --owner Rugal2002
for seed in 0 1 123
do
  PYTHONHASHSEED="$seed" python3 tools/Q124/birth.py --archives "$A" --engine "$E" --owner CloneZero2000 --out "$P/seed$seed"
done
diff -qr "$P/seed0" "$P/seed1"
diff -qr "$P/seed1" "$P/seed123"
python3 tools/Q124/check_birth.py --archives "$A" --products "$P/seed0" --owner CloneZero2000
dotnet run -c Release --project tools/Q124/BirthCheck -- "$P/seed0" "$P/b" "$P/native" "$P/motion/Rugal2002.json"
```

只有拿到同一授权 Terry ZIP 后才能追加以下测试。`--terry` 增加四种选色的双席原生静置观测，每局 360 拍。选色门禁检查出生颜色和两种 Q65 字节的独立 0/20 动作，拒绝跨槽局部计划及跨角色开场。该命令不会把 Terry 开场导入 Core。

```sh
python3 tools/Q124/birth.py --archives "$A" --engine "$E" --owner Terry98 --out "$P/terry"
python3 tools/Q124/check_birth.py --archives "$A" --products "$P/terry" --owner Terry98
python3 tools/Q124/native.py --terry --archives "$A" --engine "$E" --out "$P/full"
dotnet run -c Release --project tools/Q124/BirthCheck -- "$P/seed0" "$P/b" "$P/full" "$P/motion/Rugal2002.json" "$P/terry"
```

## 本次实际门禁

两次独立原生构建的有效行摘要一致。新 Core 检查为 668 次推进与 668 次逐拍恢复，4 次命中、4 条 AI 边界，46 次拒绝，Terry 原包执行为 0。三种子下对照包四项选色和动作产品逐字节相同。旧协议保留 Terry 两项精确摘要，Q66 三种子实际重建范围仅为假零和卢卡尔，6 次字节漂移拒绝。构建仍报告原有的 `BattleSimulation.SourceObjects.cs:152` 可空性警告。

旧门禁通过 Q69 32 局 5,248 拍及 12 项编译拒绝、Q66 20 局 4,192 拍、Q63 16 局 5,880 拍、Q8 Python 82 项。Q66 的两份行走产品及 Q63 两份会话产品沿用私有缓存。未重跑 Q6 全矩阵、Q7 原包全套、完整 Core 测试库或其他角色长局。

```sh
python3 tools/Q69/check_motion_wire.py
python3 tools/Q69/check_battle.py --archives "$A" --engine "$E"
dotnet run -c Release --project tools/Q69/BattleEntryCheck -- "$P/b"
dotnet run -c Release --project tools/Q66/OwnedRootCheck -- "$P/b" "$KYO_WALK" "$KRIZ_WALK"
dotnet run -c Release --project tools/Q63/ActualMixedSessionCheck -- "$KYO_SESSION" "$KRIZ_SESSION"
PYTHONPATH=tools/MugenImporter Q8_IKEMEN="$E" python3 -B -m unittest discover -s tools/Q8
```
