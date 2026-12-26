# 1500 根投技 · 原包实机对照

起点 `ecf3c6893063761512178699d518a9c1244adb7e`。固定 Ikemen-GO `5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0`，E20 同一 CloneZero2000 ZIP、DEF 指纹。24 个 1v1 场景各运行两次，7,512 个实战帧，16,113 行观测。原包只在私有临时目录展开，没有改动原包的代码或数据。无角色发布。

隐藏候选的范围、逐阶段失败与通过、完整对照方法见 [候选说明](CANDIDATE.md)。

## 实测顺序

[镜像 0](hit0.jsonl) 与 [镜像 1](hit1.jsonl) 交换座位、世界方向和输入。首个 RoundState 2 为 0 帧，两个座位从 0 起算。4–43 前行，51–54 依次下、后下、后、a。按键在引擎方向映射与命令识别前送入，未改角色状态、判定、目标和生命。第 54 帧发动。

|相对帧|逐帧事实|
|---|---|
|94|1500 元素 19 为 **S,ST**，attr 1025。受方先请求施方库 1502，p2getp1state 为真，接着登记目标 HitID 1500，施方请求 1501。帧末两者 Time=0、pending。|
|95–96|施方初始化后 TargetBind，偏移 (85,0)，默认 1 拍。受方初始化。95 末剩余 0 仍可见 binder，96 清除。|
|196|1501 Time 101、元素 17，TargetLifeAdd 请求 -221。满血镜像 1500→1279，低血 200→85。不能把请求值硬编码为真实伤害。|
|246|Time 151、元素 29，TargetState 1406。受方在自己的调度中同帧初始化，帧末 Time=1，仍借施方库。两席均未执行 1502 的对手离开 1501 时主动 ChangeState 分支。|
|247、251、255、259、263、267|1406 发出 Pause，下一拍起各冻结两拍。|
|292|落地条件成立，SelfState 5100 选受方自己的库。帧末 Time=1。镜像中双方目标索引仍保留到 344，345 进入 5120 时才释放。|

## 控制组

每组后缀 0/1 为施方席位。精确输入区间、原始两次日志摘要、引擎和档案摘要及 JSONL 列名见 [receipt.json](receipt.json)。每行 detail 按标签解释，end 依次为实战起始逻辑序号、当帧角色调度前和帧末 GameTime，request 为旧状态号，p2 为施方 ID、属性、借库位和裁定值，acquire 为受方 ID、属性、裁定值和 HitID，bound 为施方 ID 与偏移，paid 为施方 ID、请求值、实际扣血和 kill。按文件内行序观察帧内先后。

- shift 把指令延后一帧。接触改为 95，调度前 GameTime 从 219 变成 220。转移改为 247，受方在 Time 0、2、4、6、8、10 发出暂停，首拍与 TargetState 同帧。原输入是 Time 1、3、5、7、9、11。两者均冻结 12 拍，shift 在 293 归还。
- nt 用前+y 触发 **800 的 S,NT**，51 帧 attr 129 → 810/820。与 1500 分开计数。whiff 原地输入相同投技，不取得目标。
- immune 让受方晚 20 帧也输入 1500，94 帧出现属性槽排除，114 帧反向取得。immune 记录是属性检查的拒绝，不逐条当作接触。guard 受方后拉仍于 94 被投，前一帧为 20。block 以 x 普通拳校验后拉，54 帧裁定 2，进入 150，无 p2 借库。未证明已处 130–155 时 1500 的所有组合。
- repeat 同场再次接近，516 再取得，618 第二笔伤害，668 转移，714 归还。cross 对本机 KFM。poison 只在一次性 KFM 对照副本加入 1502、1406 同号立即归零体，仍走施方库至 292 归还。
- ko 是引擎命令行初始生命 200 的未致死边界。lethal 为初始 1 HP，196 归零，197 RoundState 3，246 仍转移，已无 Pause，280 归还，314 见 5150。未通过中途改血实现 KO。
- 受方主动分支在完整状态体中有条件，但此处只观察到未取。未人为打断施方。禁止用手工切状态伪造原包可达性。

## 复跑

Windows，Go 1.27.4、MSYS2 MinGW64、SDL2、libxmp 和系统 FFmpeg。Go、mingw64/bin、usr/bin 放入 PATH。资源来自兼容的 Ikemen 1.0.0 Windows 资源目录，复用本地 KFM 舞台与对照角色。使用新建私有工作目录，禁声，seed 1337，关闭 ButtonAssist，缩短局前展示。命令行参数均为本机路径。

```powershell
$env:PYTHONUTF8 = '1'
$t = 'tools/R19RootThrow'
python "$t/build.py" $engineGit "$work/engine" $bash
python "$t/native.py" $work $resources $zip
python "$t/cases.py" $work
python "$t/verify.py" $work
python "$t/route.py" $zip
```

第二次独立启动在每个实战逻辑帧结束后立即 GameState.SaveState/LoadState，随后继续同一输入。对全部 loaded 双方字段与当帧 end、两次全部 end 和帧内事件精确比较。只统一两种空目标切片 null/[]。无浮点容差。保存的是可审阅投影，不是所有内部字段或完整画面的一致性保证，也未测试跨进程载入原生快照。原始日志留在工作目录。重编的二进制含构建日期，独立构建不要求同一二进制哈希。
