# Wing 与 NewKOF r11 输入及运动合同对照

来源为用户指定 Wing 项目中嵌入 SWF 的只读快照；原目录没有改动。
SWF SHA256：`ab0065a591d90d5a47fb5c2dd02865cda3fde8e8a078a6f2dc7cecb8d307827d`。
反编译目录位于 `local-mugen/r11-wing/scripts/`。本表区分静态源码结论与实际运行证据。
`audit_wing_r11.py`还校验实际SWF标签及运动组件参数，结果见`wing-source-audit.json`。
SWF头声明35fps；NewKOF权威模拟为60tick/s。头部数值不能替代Wing窗口的实测帧率。

2026-12-14只读复核：当前wing.exe内嵌SWF为`1b6ed41e…`，已不同于固定快照。
`audit_wing_r11_current.py`直接比较DoInitAction字节码（排除链接sprite ID）：KeyControl、
Stage_control2、Terry_Player、Type2_Terry_Player与固定参照一致；Role整体不同，不能据此
认定某个具体运动方法改变，也不能将旧快照Role的分析称为当前程序动态实测。
完整来源SHA和比较结果见`wing-current-bytecode-audit.json`，原目录未写入任何文件。

| 项目 | Wing 源码实际行为 | NewKOF 正式玩家合同 |
|---|---|---|
| 按下/松开 | KeyControl.onKeyDown/onKeyUp维护物理held表，重复KeyDown去重 | 每tick读取原始电平并求边沿，保留独立物理方向历史 |
| 方向序列 | KeyDown写入最多6个事件，按面向映射f/b；KeyUp不清链 | 九宫格压缩历史，物理重叠记录与SOCD移动历史分离 |
| 左右重叠 | 已按住旧键时，新KeyDown仍进入指令链 | 显式键盘策略采用新按下方向；首次同帧按下相反键保持中立 |
| 移动/防御 | Role.move_walkRun先判断前方向；防御要求相反方向键未按下，并非统一SOCD中立 | 移动、防御、蓄力继续SOCD中立，指令策略不改变它们 |
| 方向时间 | 相邻方向事件间隔严格大于10ms且小于200ms，否则清链重新开始 | 使用确定性tick窗口；不引入墙钟，保留每命令原有总窗 |
| 过渡方向 | 根据事件排列匹配，不要求松开旧方向后才按新方向 | 合理斜方向和短中立消耗明确预算；错误基准方向顺序拒绝 |
| 攻击聚合 | keyChain_act延迟20ms执行sendKey，sendKey还要求距末方向小于200ms | held-motion显式允许攻击早2tick；普通技已有2tick让路。超杀保留8tick按钮窗口 |
| 246 | Terry_Player明确列出d,b,d,f,p及d,b,f,p两条入口 | 2→4→6及重叠后的延迟按钮合法；缺少2的46、错误顺序和超时拒绝 |
| 指令竞争 | skill_mapping按数组顺序首个匹配，失败再回普通技 | 先识别候选，再按优先级、姿态、能量、MAX及取消资格选择 |
| 消费 | 成功toSkill后清指令链 | 方向完成帧、攻击边沿与结果分别消费；UsedByMove防止已出招按钮重复使用 |
| HitStop/暂停 | control/control2关闭或暂停时，按下事件直接返回；Role运动回调遇inFreeze暂停 | 保留既有HitStop指令缓冲及取消合同；不照搬Wing丢弃事件规则 |
| 取消 | Role.toSkill根据status、delayCheck、技能类别及能量选择分支 | 普通/特殊技可合法取消超杀；普通必杀及超杀不得取消超杀，MAX不放宽 |
| 快捷键 | Wing自己的p/k/s等入口和角色mapping | 保留玩家自定义A/B/C/D、AB/CD/ABC及现有连按/组合聚合规则 |
| 舞台 | Role.egdecheck将角色局部x加char_mc全局偏移后按屏幕egde_min/max钳制；背景另受bgCheck约束 | BattleCore固定舞台坐标；窗口改变投影，不能改变对局边界或每tick结果 |
| 相机 | Stage_control2中点跟随及背景左右滚动限制 | 固定16:9逻辑取景、平滑跟随后可见包络约束；包络排除图块透明留白 |
| 原版研究配置 | 不适用 | 不开启keyboardOverlapDirections，保留严格输入、旧招式/舞台配置及黄金回放 |

## Buster Wolf 参考对象辨认

不能仅凭`dfdf_k`名称认定是Wing的Buster Wolf。当前SWF的`roleTerry`导出为
DefineSprite **62523**：`dfdf_k`在根时间轴frame241放置子片段62025，其frame13有Vy35上升；
Type2_Terry_role把第二超杀映射为`dfdf_k_EX`，根时间轴frame256放置子片段 **62077**。

62077的frame7放置移动组件17396，构造参数Vx40，frame15移除该组件；MAX片段62078
在frame7配置Vx58，frame15改为Vx12，frame18移除。组件调用Role.start_move_X1，
该回调在未暂停/冻结时按常量速度do_move，组件消失后删除回调。
因此这份Wing不是原版`15 × .892^k`的速度合同。Flash EnterFrame、组件移除事件次序、
坐标缩放和冻结会影响实际距离，以上静态片段不能冒充Wing实跑逐tick曲线。

固定Ikemen原版3200/3250已实跑取得103.648084位移；NewKOF以权威positionSteps实现
t35..46十二步，固定点位移103.647995，误差小于0.01。接触转3205/3255，挥空不转爆炸。
本轮采用该原版可核验运动曲线，Wing用于核对键盘体验和运动结构，没有照搬不同单位的Vx40。

## 证据范围

- 通用识别器矩阵覆盖236/214/623/426/246/双236、镜像、重叠、中立、过渡及按钮延迟。
- 正式角色包内键位录像已覆盖实际存在的236、默认623、246及双236；正式模式2未配置623，正式角色没有214/426招式，不能以通用识别器测试冒充角色发动结果。
- 早按键10场、P2喷泉7场、AB穿身能量波修前/修后4场已有语义结果文件；每场检查真实MoveId、实际角色和目标状态。
- 这些使用Godot按键事件经过玩家保存键位，不等同OS物理键盘全矩阵。Wing实际窗口下的完整动态操作对照、取消场景及Buster逐tick实跑曲线仍待补齐。
