# MVP-E5-r11 Codex 实施与验收记录

2026-12-14。**最终验收进行中，不能据本报告宣布全项PASS。** 接管基线07430dc1fc65f17caafeecbd07f96b733cf5da59；最终运行源码7435c64019b30be24760434ef10a0593047d459a，BattleState Version27。正式包`build/windows-mvp-e`，r10回退包`build/windows-mvp-e-e5-r10`。未开启MVP-F，未恢复阶段34。

## 交付指纹与证据版本

[完整包指纹](package-fingerprint.json)同时记录EXE、PCK和两个外置C# DLL。Godot的PCK不含外置DLL，不能仅凭PCK认定程序版本。最终PCK为`d07829c94ff4b246e2b420f27e25d0f27a41226be184b8f874626aaf193e4559`；Release Main为`9484a565…66b132`、Core为`c52b8bc6…1eb1d`。Debug Main为`daee28cd…194b8f`、Core为`e6e7f4d2…4aa78`，完整值见[candidate-build.json](candidate-build.json)。源码未变时，.NET构建内嵌的Git revision也会改变DLL散列；本轮不将不同散列的旧结果改标为当前构建。

[最终包门禁清单](delivery-final-package-gates.json)保存每项命令及四文件联合指纹，并在每项前后复核。此前完整Vulkan矩阵属于ceea9a8/93c77c包，保留原标识；最终包另外执行关键场景。生成器的[逐字节重建审计](final-data-change-audit.json)证明从93c77c配置到最终配置，仅四个HighAngle/MAX Buster MoveId发生变化，其他角色数据完全一致，不能把这份数据证明当成DLL运行证明。

## 前任修复的缺陷及真实整改

| 项目 | 代码根因 | 本轮实现 |
|---|---|---|
| 模式2喷泉造成伤害却不击飞 | Power Wave模板的launchOnAirborneOnly复制到fallback和所有timeline HitSpan；ApplyProjectileHit实际读取span.Hit，地面LaunchesAgainst为false。此前3100 High Angle验证对象错误 | 正式Power Geyser每个有效span独立声明击飞资格、速度、重力和受击profile；研究配置不变 |
| 模式2MAX分支错误 | 两模式均套用默认Anim3050，遗漏var10=2的Anim3055 | 模式2启动39、总长150，在39/51/94生成3000A/3002/3001，偏移16/16/80；默认仍为43/64/89、16/80/144 |
| 受击/倒地简化 | 通用Lift时序及5050动画掩盖Up/Diagup的原始反应；未配置完整反弹/起身 | LaunchReactionProfile可选animationType/liftFrames，span可选airLaunchReaction；按原版Up13、Diagup12、Back9起始时长及各自落地、反弹、倒地、起身运行；缺5060则继续5050和已有时钟 |
| 喷泉伤害、防御漏项 | Counter基数同时写入普通伤害，guard数据为0，独立Helper未延续已成立的地面防御 | 普通3020基数37/48，MAX3060基数21/32；每Helper原版9削血、10.5水平防御击退，逐招许可延续防御 |
| 246重叠/延迟失败 | SOCD中立时把临时Forward传给全部命令且不存历史；候选提前认领按钮 | 分离物理边沿、SOCD移动方向、正式指令历史及最终消费。仅显式keyboardOverlapDirections命令使用新按下方向，初次同帧相反键仍中立 |
| Buster挥空停在原地 | 普通/MAX均只有一个15单位positionStep，旧103tick还混入已拆出的爆炸阶段 | 本体恢复AIR78tick；t35..46按15×.892^k逐tick权威位移，接触才进入3205/3255；挥空不爆炸、不播命中/收尾语音 |
| Buster防御后被打飞 | 后续爆炸为新实例，原Blockstun防御未保留；削血、击退缺失 | 逐HitDef许可延续地面防御，普通及既有正式MAX两阶段各7削血，初始防御VX10.5；不全局开放防御 |
| 空中Counter漏识别 | IsAttacking未计入空中普通技起手/有效期 | 正式damageRules.counterAirAttacks许可；收招不成立。下降空中C对Buster实际交换命中目标215、冲刺者107，不冒充无伤单方面打断 |
| 爆炸过响 | effect和moveSounds重复同一采样，源RMS较高 | 只留moveSounds一次，单采样volumeDb=-6；MAX爆气/闪光、语音、拳脚和用户总线保持原设置 |
| 双墙画面空隙 | Core坐标重复乘WorldScale；localCoord宽度与实际投影不一致；304×224透明画布被当作可见人物 | 渲染X=160+CoreX，固定16:9逻辑投影；平滑后约束身体和实际不透明包络，生成opaqueBounds不修改PNG、推挤框或历史舞台 |
| 板边阵型压缩 | 仅缩越界单点，其他点保持原位，且无逐招许可 | 正式喷泉统一比例及首发锁存锚点；多tick生成同组不颠倒，普通飞行道具不套用 |
| 模式2能量波过宽 | 全生命周期后缘-76 | 仅生成接触age0/age1补偿，随后恢复原-12；独立clashHitbox及requiresTargetAheadOfOwner防止身后/相杀异常，喷泉清除这些模板字段 |
| 首次超杀渲染卡顿 | 进入闪光、喷泉、击飞时同步加载图集，诊断31–38ms/次 | 托管对局绑定当前角色时加载binding实际引用的图集并持有资源；后续特效读取约0.1ms。未预跑模拟、未扩大补帧上限 |

## Power Geyser真实对象、阶段与轨迹

实际MoveId为`TerryPowerGeyserWeak3000`、`TerryPowerGeyserStrong3010`及互斥`TerryMaxPowerGeyser3050Weak/Strong`。实际实体为`TerryPowerGeyser3020`、`TerryMaxGeyser3000A`、`TerryMaxGeyser3002`、`TerryMaxGeyser3001`。每种实体的有效HitSpan为2–2、3–3、4–10，全部12种实体/span组合均在真实Vulkan命中记录中出现。

93c77c包的完整取证共168场：128场主矩阵、32场真正远距离命中、4场前两MAX实体第3span、4场仅末实体第3span。主矩阵包括32场实际超范围挥空，不能当成远距离命中通过。主矩阵的72命中/24防御之外，追加场景确证每种实体/span。见[主矩阵](geyser-ceea9a8-matrix-final-results.json)、[远距离](geyser-ceea9a8-far-hit-results.json)、[前两实体迟命中](geyser-ceea9a8-max-span3-results.json)、[末实体迟命中](geyser-ceea9a8-last-span3-results.json)。

这些场景使用实际模式2、保存键位和真实菜单，逐次记录MoveId、ProjectileId/Type、span、LaunchesAgainst、命中前后姿态、速度、伤害；每场target-ticks.csv保留世界位置和AIR Action直到反弹/倒地/起身。内核另有864个隔离span/姿态组合。自然场景的一个实体首次接触即消费，不能声称每个迟span都覆盖了全部距离×姿态笛卡尔积。最终包的16场近身站立/防御复核已全部通过，见[最终包喷泉](delivery-final-geyser-results.json)。

失败夹具保留：旧“中距离”实距152.67而超出有效范围；330..337起跳恰在SuperPause中，实际没有离地，不能算空中测试；ac552a试跑还暴露MAX第二Helper误击飞防御目标，已修正后重验。这些旧失败不计入168场通过。

![实际原版与最终包轨迹](delivery-measured-trajectories.png)

[逐点CSV](delivery-measured-trajectories.csv)及[来源SHA/测量口径](delivery-measured-trajectories.json)来自真实Ikemen JSONL和最终Vulkan包日志。普通喷泉第一、第二、第十四运动tick高度12.5、24.4500、124.4011，顶点143.0029；与原版完整正高度轨迹最大差0.012612，处于16.16重力量化及原版浮点舍入界内。此前“误差<0.01”只适用于局部采样/顶点，不能扩展为整条曲线。Ikemen最后一次积分会短暂记录高度-12.400142，随后状态控制器钳回地面；Core触地tick即钳为0。原始差异保留于CSV，图中仅为显示地板将原版该点画为0，不宣称逐tick落地状态完全相同。

## Wing、输入合同及取消规则

只读来源、SWF SHA、当前项目变化及详细差异见[Wing对照表](WING_COMPARISON.md)、[静态审计](wing-source-audit.json)、[当前字节码复核](wing-current-bytecode-audit.json)。Wing原目录没有源码或资源写入。当前wing.exe已被其他工作区更新，KeyControl/Stage_control2/Terry_Player/Type2字节码与固定快照一致，Role整体不同；不能据此声称每个Role方法未变，也不能称为Wing窗口动态实测。

Wing保存held状态和最多6个KeyDown方向事件；相邻间隔须>10ms且<200ms，攻击聚合20ms，距末方向<200ms，mapping首项成功后清链。移动先判前、防御排除相反键，并非统一SOCD；暂停丢弃输入。NewKOF保留确定性tick和HitStop缓冲，不能照搬墙钟及暂停丢键。

正式246必须保留下→后→前。旧后键未松时按新前键可入指令历史，松后键/回中后在窗口内再按拳仍有效；首次同帧按下相反方向保持中立。移动、防御、蓄力不采用该方向策略。超杀保留既有48tick总窗、8tick按钮窗、中立12帧/2段和过渡8帧/2段；普通必杀过渡4帧/4段，held-motion按钮提前聚合2tick。没有把Wing毫秒直接换算后任意扩大总窗。缺2的46、错误基准顺序、超时、单纯左右同按、重复消费旧按钮均拒绝。

内核矩阵覆盖236/214/623/426/246/双236、66/44、快速268/248、镜像、重叠、中立、斜方向、早晚按钮及快照恢复。正式角色没有214/426，模式2没有623，不新增无关招式；这些项只称通用识别器验证。包内早按键10场、P2喷泉7场及取消8场均按真实角色/MoveId复核，见[早按键](early-ceea9a8-final-key-results.json)、[P2](mirror-ceea9a8-final-key-results.json)、[取消](cancel-final-results.json)。普通/特殊技可合法取消超杀；普通必杀及超杀不得取消超杀，MAX不放宽；普通/MAX入口与扣气保持既有玩家合同。

包内自动矩阵通过Godot ParseInputEvent和保存键位进入正常输入链，不能冒充OS物理键盘完整时序矩阵。最终包P1/P2 AB/CD/ABC、练习模式三次菜单往返、暂停重置、键位自检14/14均通过，[联合指纹结果](delivery-practice-results.json)。本机保存键位SHA为7666e91f819d3bd252ea2a7af5309c01994bac0b3a4bbf2673357d0a23b0bc85，未重绑玩家按键。

## Buster、其他伤害与追地复核

固定原版3200/3250的AnimElem11设置15、后续乘.892，AnimElem17归零；对应t35..46十二步及AIR总长78。最终包普通挥空位移103.647995，原版103.648084。Core使用权威positionSteps，日志VelocityX字段仍为0，不能把逐tick位移误写为储存速度。命中/防御才按movecontact条件进入3205/3255，后续不重复扣气。普通单次-1000，先ABC进入MAX再单键MAX超杀为-1000/-1000。旧包40场完整普通/MAX、双席A/C、距离、墙边、防御、交换打断结果见[buster-ceea9a8-final-results.json](buster-ceea9a8-final-results.json)，最终包正在重验同40场。

Wing对应片段使用Vx40/58/12和组件移除，不是原版15×.892轨迹。保留该差异，不将静态组件参数冒充Wing实机距离。

后续审查又发现：HighAngle辅助3120应13/23、3160应8/16（普通/Counter），反弹速度3.5；既有正式MAX Buster冲撞基数34/42。HighAngle初始近身防御无速度，后续10.5；guard削血7，group2原版防御暂停11/11而非32/32。生成器及6个专项测试已修正，最终包12场HighAngle另行验证，不能代替模式2喷泉。MAX Buster实际命中261/253，第二击受既有97/100 hitstun防御修正。最初验收脚本误写98/100导致期待256，四场原始失败保留；[独立数值复核](buster-final-max-reviewed-results.json)确认12场实际数据正确，未重复游戏刷通过。正式MAX继续既有两阶段分支，明确不同于原版模式2MAX的多次20/28、24/div接触，未擅自重设计招式。

非法追地审计没有全局禁空中追击。94个原版显式hitflag为MAFP10/MAF76/MA6/M-2，没有D；M代表站/蹲H/L，L不是倒地。原版common_kof5101反弹仍为StateType L，Ikemen要求HF_D才能命中。24个C#场景验证双模式/双席近远5C不能打完全倒地或L反弹，能实际打合法空中下落；只有源430保持rejectsFallingTargets。[来源审计](native-hitflag-audit.json)与内核测试不能冒充24场Vulkan录像。固定伤害无随机浮动，连段与Counter修正保留；普通拳脚音效、P2镜像槽、MAX槽、对战BGM循环/选人单次播放按原有模块检查，无缺陷不重写。

## 摄像机、地图、阵型与能量波

权威Core坐标不随窗口改变；地图WorldScale只用于地图localCoord到舞台范围，角色渲染不再重复缩放。固定16:9逻辑视野按实际viewport缩放，平滑后以双方身体和实际不透明精灵约束可见范围。以1280×720交互训练双墙为例：Min/Max=-190/190，P1/P2=-190/190，Camera=(160,66.012505)，Zoom=2.8318584；渲染可见X=-66..386，对应Core=-226..226。身体边缘投影约56.64/1223.36，精灵不透明边缘约5.66/1274.34；PNG颜色掩码实测6/1273。报告区分身体、精灵及颜色像素，不能把6px误称为推挤框边缘。

93c77c包四真实窗口960×540、1280×720、1600×900、1920×1080和局中resize共五场，各2744条权威行SHA均为6b0a8aa43162c1034d9e3a75a5c6baf3aa7518cb7870e490fe7106ed8f78cdc9；颜色边缘4/955、6/1273、7/1592、9/1910，[结果及PNG SHA](viewport-ceea9a8-final-results.json)。1600场的两条logic0窗口(0,0)只属首个真实tick之前初始化，已单列，未当成分辨率通过。最终包同五场正在复核。

实际目录是19竞技+3训练，共22图，另有隐藏classic图；没有虚构第20张竞技地图。93c77c包22张实际双墙Vulkan取证全部通过，见[地图矩阵](stages-ceea9a8-final-results.json)。更早318包12墙边行为包括同侧、推挤、奔跑/急退/AB/跳跃、普通攻击击退转移、投技、波、喷泉及快速248，见[墙边矩阵](wall-lock-318559f-results.json)；它们保留原包标识。训练HD轴心生成工具只读取校验过的原SFF，未修改原版资源。

阵型压缩只在正式许可喷泉启用，首发锚点锁存后整组统一比例，普通投射物不受影响。模式2波补偿仅age0/1，后续原框不变；独立相杀框不扩大相杀范围。AB穿身固定序列修前双席各错误逆向伤害84，修后相同实际输入均0，仍实际发动1050与AB，见[穿身反例](wave-cross-results.json)。

## 音量、实时性能与未执行项

爆炸源PCM RMS=-4.843dBFS、峰值=-0.346dBFS；单次播放-6dB，预测RMS=-10.843dBFS。hit/finish源RMS=-5.634/-8.891且增益0。WAV SHA未变，[原始测量](static-audit.json)的音频部分仍有效；其中旧candidate状态和早期profile不能充当最终战斗验收。实际命中样本要求每次后续仅一条爆炸AudioAudit、gainDb=-6，无HitStop/SuperPause/重复渲染重播。未修改用户Master80/BGM65/SFX80及系统音量。**没有声卡回录，人工听感仍待确认。**

预加载前54FPS失败及研究冷启动logic6丢2tick、42FPS失败均保留。预加载版本四场首次固定样本通过：30FPS两场全30；60FPS Buster最低59，喷泉最低57，零逻辑积压，见[preload-final-results.json](preload-final-results.json)。最终程序集锁定后的[严格实时测试](delivery-realtime-results.json)为3/4通过：两场30全30、60喷泉最低59；60 Buster收招末段一次51，零逻辑积压但严格FPS项仍**失败**。这次采样没有同步纹理加载记录，原因尚未证明；不降低阈值、不反复执行直到通过，也不使用固定fps截图矩阵作为实时性能证据。

旧Stage29/31镜像依赖的归档及固定candidate指纹无法恢复，用户已明确没有备份，**未执行**；不使用不匹配的历史DLL冒充。Wing当前窗口完整动态搓招、Buster运动实测、OS物理键盘完整矩阵、人工爆炸听感仍未完成。19张竞技地图的事实单列，不擅自添加地图凑20。

## 历史回归、生成器与交付收口

- C#最终3021/3021、0 skipped，日志local-mugen/r11-delivery-final-core.log及r11-delivery-final.trx；Python最终141/141、0 skipped，日志r11-delivery-final-python.log。
- 原版研究配置缺省不启用keyboardOverlapDirections、counterAirAttacks或玩家阵型/补偿许可；新字段进入权威快照，Version27，包含输入消费、物理历史、阵型锚点及受击profile。跨模拟器保存恢复与确定性由专项和全量测试验证；此处快照是不可变内存状态，跨模拟器恢复；没有新增磁盘二进制存档格式迁移，不能与历史输入重演混同。
- 全部玩家改动写入可复现生成器；不是只改Git忽略的角色JSON。重复执行须0 changes，最终逐字节重建审计只允许前述四招的数据差异。
- ceea9a8旧锁定构建的13C323+69及Stage14–26共542对/65069tick/538586权威行已全Matched且零关闭重试，见[frozen-results-ceea9a8.json](frozen-results-ceea9a8.json)。当前daee/e6e锁定构建正在完整重跑，不重标旧结果。Stage24–26只剥离原已确认无权威影响的CommandAudit dirs诊断项，没有新增忽略字段。
- 正确历史总数538586；r9/r10的528586来自报告求和错误，不是少覆盖10000行。[逐阶段统计](frozen-results-ceea9a8.json)给出依据，542对数量本身不足以证明行数正确。
- 当前锁定构建Stage32强/弱、Stage33八场及GPU像素夹具正在重跑；Stage32来源审计13/13和Stage33来源审计已本轮执行，镜像来源缺失不影响其各自独立的来源审计结论。
- 最终包Buster40、HighAngle12、五窗口、22图、PvP/PvC/3v3完整对局与取消/P2关键输入仍在流水线中；此前完整结果按原指纹保留。最终三场结算图必须另行目视复核。
- Git提交/正常推送、最新有效bundle验证、磁盘收口将在上述结果收集后记录；不得提前标记交付完成。保留r10运行包及不可替代原版/冻结证据，不创建每专项永久完整包副本，不删除用户原有patch1-jcd的12张未跟踪图片。
