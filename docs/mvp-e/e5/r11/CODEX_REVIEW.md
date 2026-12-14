# MVP-E5-r11 Codex 接管审查与候选修复

状态：**候选修复，尚未完成 r11 验收，不得据此宣布全项 PASS**。
接管基线：07430dc1fc65f17caafeecbd07f96b733cf5da59。没有开启 MVP-F/阶段34。

## 已查明的缺陷

1. 模式2 Power Geyser 使用能量波模板；模板中的 `launchOnAirborneOnly=true`
   被复制到 3000/3010/3050 及互斥变体的 fallback hit 和每个 timeline HitSpan。
   `ApplyProjectileHit` 实际读取 span.Hit，地面 `LaunchesAgainst(false)` 因而为 false。
   默认模式没有相同的标志污染。此前 High Angle/default 的通过记录不能证明模式2 Power Geyser。
2. r10 的重叠方向补丁在 SOCD 中立时为所有命令生成当帧 Forward，未保存物理方向历史。
   重叠后双方向松开、再按拳的固定样本在旧版稳定失败。
3. 普通/MAX Buster Wolf 均只有一个 15 单位 positionStep；原版持续减速部分缺失。
   旧总长103 tick 还保留了合并爆炸阶段时期的时间。分离接触后续招式后，冲刺本体应回到 AIR 78 tick。
4. 3205/3255 的 `effects.sound` 和 `moveSounds` 在 tick2 重复播放相同爆炸采样。
   单改 moveSounds 增益不能消除未衰减的另一份声音。
5. 舞台 localCoord 半宽与 290 单位高、16:9 的实际视野不是同一宽度；摄像机跟随还把
   已是权威世界单位的位置再次乘 WorldScale。±190 中心边界不能自动对应515.56单位视野的边缘。
6. r10 喷泉压缩只处理超过 room 的点，界内点保留原位置；共享内核还无配置许可。
7. r10 模式2能量波整个有效期后缘 -76，近身补偿没有限定在生成阶段。
8. 当前正式选图目录实际为19竞技+3训练，另有4张classic隐藏图；用户交接所称20竞技与当前数据不一致。尚未据此擅自把隐藏图改成竞技地图。

## 原版只读取证

固定目录：`local-mugen/stage26-native-engine/engine/chars/terry/B1.5泰利（98版）/`。
没有修改 CNS/AIR/SND。

- Terry-H.cns 3020:332/336：地面/空中速度 (-2,-12.5)，339重力 .55，340 fall=1。
- 3060:722/726：首组 (-4.5,-6.5)，重力 .45；761/765：第二组 (-6,-9)，重力 .5；
  805/809：第三组 (-2,-10)，重力 .5。原版负Y向上；BattleCore正Y向上。
- 3200/3250：AnimElem11 VelSet15；AnimElemTime(11)>0 VelMul .892；AnimElem17 VelSet0；
  movecontact进入3205/3255。当前固定 AIR 两者 elem11=t35、elem17=t47、总长78。
  旧 E4 文档的“elem17=t56”与当前固定 AIR 不符。
- 动态 Ikemen 逐tick对照尚未补齐，不能用 CNS 静态核对冒充动态合同已验收。

## 当前 Wing 源码与差异

只读来源：用户指定目录的 `wing.exe`，读取 Flash projector 尾部长度后将嵌入 SWF
复制到 NewKOF 的 local-mugen，再用本机 JPEXS 解码。Wing目录未写入文件。
当前 KeyControl 解码文件 SHA256：
`650aaf859741e98529b8b84e2d8eefde38a1b653741a38c94dcd6c98916829aa`。
工具输出称 selectclass，但实际导出了全部脚本，临时目录不能当成必须永久保存的证据。

| 项目 | Wing 当前实际实现 | NewKOF 正式玩家候选 |
|---|---|---|
| 方向来源 | KeyDown物理事件，wingHeldKeys去重 | 每tick物理电平差分，按下边沿决定重叠方向 |
| 松开 | KeyUp删除held，不清input_array | SOCD移动历史与独立指令历史分别更新 |
| 相反方向重叠 | 新KeyDown进入方向链，不要求先松旧键 | 两键重叠时新边沿优先；首次同时按下中立；继续按住保留已选方向 |
| 序列 | 最多6个方向事件；按面对方向映射f/b | 原有九宫格序列、明确窗口和过渡预算 |
| 时间 | 相邻方向事件 >10ms且<200ms；否则清链重起 | 保留既有每命令tick窗口，没有照抄墙钟时间 |
| 攻击 | 等待20ms聚合，之后skillCheck | 现有攻击边沿、2帧普通技让路、4帧ABC组合 |
| 优先级 | skill_mapping数组首个匹配；失败回普通技 | 全候选仲裁及招式资格、能量、取消门禁 |
| 消费 | 成功toSkill后keyClear | 方向完成帧/攻击边沿/识别结果消费 |
| 暂停 | onKeyDown在control/control2关闭时直接返回 | 原有HitStop保留缓冲合同 |
| 摄像机 | Stage_control2中点跟随，背景bgCheck限制滚动；Role.egdecheck限制屏幕角色位置 | 权威坐标不随窗口改变，表现投影单独计算 |

来源函数：KeyControl.onKeyDown/onKeyUp/keyChain_dir/keyChain_act/sendKey/skillCheck；
Stage_control2.camera_center/bgCheck；Role.egdecheck。
尚未完成全部 Wing 移动、碰撞、取消与实际运动曲线的逐场景对照。

## 已实施的候选合同

- `keyboardOverlapDirections` 默认关闭，仅由正式玩家生成器给非蓄力、多方向命令开启。
  不再向历史配置追加全局 Forward。移动、防御和蓄力继续读SOCD方向。
  `PhysicalDirections`、`ResolvedPhysicalDirections` 与 `KeyboardDirections` 随不可变 RecognitionState 保存并参与相等判断。
  BattleState版本提升至25；跨模拟器恢复重叠历史的定向测试已加入。
- 喷泉修复仅针对 Power Geyser 家族所有 fallback/timeline 载荷，保留各组速度、重力、
  伤害、防御、倒地/起身值，不对所有攻击统一添加击飞。
- Buster Wolf冲刺本体35+12+31=78 tick。t35..46使用15×.892^k的权威positionSteps；
  位移受HitStop、墙和接触状态切换控制。VelocityX字段仍是既有positionSteps合同下的0，
  不能把该字段单独当作“人物未移动”的判断；应比较每tick PositionX增量。
- 删除视觉效果内的重复爆炸音，由moveSounds单次播放；仅爆炸采样-6dB。
  finish语音、MAX、闪光、普通音效和用户总线音量不变。原WAV未重编码。
- 玩家相机根据确定的舞台边界和双方权威位置计算投影；窗口只改变渲染比例。
  站立身体外缘16单位，外轮廓留28单位包络；平滑跟随后再约束身体可见。
  当前1280教堂双墙实测身体边缘29.20/1250.80px，主要轮廓可见。
- 喷泉整组使用同一比例，新增 `compressProjectileFormation` 默认关闭，由正式喷泉招式许可。
  新增权威 ProjectileFormationOriginX，在第一生成tick锁存锚点；后续点不再随人物位移重算。
  生成首点后移动角色50单位的失败样本已修复，实机阵型完整矩阵仍待验证。
- 模式2能量波只在实体age1保留-76近身补偿，age2起恢复原AIR后缘-12。
  近墙既有定向测试通过；AB穿身、背后目标及相杀专项矩阵尚待完成。
- 生成器连续执行返回0 changes；所有修改均有受Git管理的生成路径。

## 当前实测证据（不等同最终验收）

- C#2916/2916；Python141/141，设置NEWKOF_TERRY_AUDIT后零跳过。
- 264个喷泉专项：两模式、所有Power Geyser实体/HitSpan、站/蹲、双席镜像，断言真实伤害、
  AirHitstun、X/Y速度、上升、落地、倒地、起身。修前模式2的132项全部失败，默认132项通过；修后264通过。
  随后扩展到全部High Angle喷泉，共432项；另有模式2的84项复现同一污染，修复后432项全部通过。
- 重叠后双向松开再延迟按拳：旧版3/3失败，修后通过；新增缺少下方向镜像反例及快照恢复。
- 真实Vulkan开发树246+A模式2：3000，地面命中时X=2/Y=12.5，后续起身；
  `screenshots/mode2-a/`。包内246+C模式2：3010；`screenshots/package-mode2-c/`。
  两者均经UiCapture注入真实Godot按键事件，并通过玩家键位映射，未用直接StartMove代替输入。
  未完成OS物理键盘全矩阵，不能称所有固定输入已验收。
- 包内Buster命中进入3205，AudioAudit中tick2爆炸只出现一次、gainDb=-6；
  `screenshots/package-buster/`。声音仍需人工听感确认。
- `static-audit.json`含22张玩家地图（实际目录19竞技+3训练）的投影算术及PCM幅度测量。
  爆炸PCM RMS约-4.84dBFS，单次-6dB后预测-10.84dBFS；这是源PCM/增益测量，**不是声卡回录**。
- r10各Stage权威行数之和为538586；528586是报告汇总错误，并非减少了10000行。
  原始数字保存在 `local-mugen/r10-final.log`。本轮归档静态检查恢复542对/65069帧/538586行。
- 历史截图清理造成原工具漏选。新增显式`--pruned-archive-images`只允许archive-only/headless，
  仍要求原日志、原输入、sprite/plain一致、完整行数。没有新增任何被剥离的权威字段。
  `--strip-command-audit-dirs`仍仅剥离既有dirs诊断字段。

## 未完成门禁，禁止用旧版结果代替

锁定构建 Stage14–26 共542对/65069帧/538586行已全部 Matched。Stage26 在会话中断后通过同构建严格 resume 接续，见 frozen-results.json 与 r11-locked-d-resume.log；未修改来源或扩大诊断剥离范围。
尚需：原版动态轨迹、完整距离/姿态/防御/镜像喷泉矩阵；236/214/623/426/双236/奔跑/急退/影跳
真实键盘及取消矩阵；Buster A/C/MAX挥空/命中/防御/中断逐tick轨迹；音频回录或人工试听；
训练地图与20竞技地图真实Vulkan边界、多分辨率/resize/平滑过程；阵型锚点和能量波反例；
Stage29/31/32/33、GPU像素、30/60零积压、PvP/PvC/3v3完整结算、快捷键及完整练习流程。

当前 `build/windows-mvp-e` 为候选包；`build/windows-mvp-e-e5-r10` 保存接管时运行包。
最终提交/推送/bundle和构建指纹应在门禁收口后填写，不能把本候选包装成最终r11。

## 后续核验补记

- 108项通用方向矩阵覆盖236/214/623/426/246/双236、双向镜像、1/2/3 tick速度、0/2/4 tick按钮延迟和物理重叠过渡。成功后重复按拳不能再次消费旧序列。
- 过渡斜方向只能在相邻所需基准方向之间作为短暂桥接，并消耗预算；错误基准方向顺序仍拒绝。正式普通必杀采用4帧/4条过渡预算，超必杀保持已有8帧/2条；历史配置不启用新策略。
- training-hd原SFF背景轴点(1600,460)/(1600,0)曾被忽略，导致角色超出背景。repair_stage_axes.py校验DEF/SFF原始SHA后重算start为(-960,-460)/(-960,612)，不改WorldScale、背景资源或舞台权威边界。脚本重复执行0 changes。
- 22张实际玩家地图均已有包内真实Vulkan双墙截图及CameraAudit。runtime-stage-audit.json逐项验证双方分别到MinX/MaxX；这只完成双墙场景，不冒充14种边界行为矩阵。
- 用户已明确回答：没有旧Stage29/31依赖归档的备份。严格来源恢复查找未命中固定candidate SHA，对应门禁未执行。Stage32来源审计13项通过；Stage33来源审计通过，均不代替当前构建动态战斗门禁。
- 旧工作阶段的r11-history*为中断的中间候选回放，不得复用为最终通过。当前仅r11-locked-*对应锁定DLL。

## 2026-12-13 继续实施补记

- 喷泉矩阵已扩至864项（两模式所有Power/HighAngle实体/HitSpan、双席、站/蹲/空中/防御）；另2项能量波越过后拒绝反向命中，共866项通过。
- 包内原始键位事件新增10项语义核验通过，见raw-key-results.json。两份旧站防夹具因假人后退脱离范围无效；旧蹲防Buster样本真实复现后续爆炸破防，不能算通过。
- 新缺陷：3200/3250被防御后切换新攻击实例，3205/3255未启用已有retainsGroundGuardOnFollowup，Blockstun不满足普通待机防御资格。仅玩家生成器为后续爆炸启用该合同；修前4/4失败，修后普通/MAX两模式4/4通过，包内蹲防不再错误击飞。生成器重复0 changes，内核DLL指纹未变。
- 当前导出PCK已更新，指纹见package-fingerprint.json；不能将前一PCK指纹套用到本包。
- Stage32当前构建强13场/弱8场、Stage33当前构建8场Vulkan已完成，来源审计通过。GPU像素夹具输出MUGEN_GPU_PIXELS_PASS；包内键位14/14。
- PvP/PvC/3v3均实跑至Results，选取真实结算图results/pvp.png、cpu.png、team.png。
- 30FPS独立实测[30,30,30]通过；60FPS实测[60,60,47,57,50]与[58,60,60]未通过，早期logic6附近丢弃2帧；见r11-perf-isolated-60。不能称零积压。
- 新原版探针首轮误用了EXTRA调色盘1/7（var9=1，超杀受低血限制），即使满能量仍未实际进入目标招式；已保留失败探针，正在以ADV调色盘4/10重新建立真实轨迹。不得将无3000/3200的轨迹算原版超杀验收。

- 原版ADV动态轨迹已取得：3000/3010均hitVel=(2,-12.5)、fall=true；3050多段分别出现(4.5,-6.5)/(2,-10)/(6,-9)，详见native-motion-results.json和native-*-ticks.csv。原版3200/3250挥空位移均103.648084，候选权威positionSteps固定点位移与之误差<0.01；原版3205防御保持State152。
- 原版Buster实际入口在mode2以236236+踢发动，正式玩家默认模式236236+拳是既定简化入口。此前默认原版以拳输入的探针进入1200，已明确弃作Buster证据。
- 新导出包30/60实跑Buster挥空均进入3200、无3205、无帧积压警告；启动/截图时FPS曾降至7/3，不能据此冒称全程稳定30/60。开发树冷启动60FPS丢帧仍待定位。

- OS窗口截图screenshots/native-window-both-walls.png由Computer Use真实Windows窗口取得，不是Viewport.GetImage。返回窗口逻辑截图856x511（含标题栏），不擅自将其标为1280物理像素；双方同时处于左右板边，脚尖可能贴到截图最外缘，主体可见。窗口参数记录在local-mugen/r11-native-window-walls.args.json。
- 60FPS诊断另装本地dotnet-trace工具，6秒有效EventPipe报告已取得；最初15秒采集遇Godot退出时截断，不能用损坏trace下结论。6秒报告显示Godot Variant/类型句柄转换、运行时初始化、打印与托管原生桥开销，尚不能单凭采样断言积压根因；不会以放大CatchUpSteps或忽略警告通过门禁。

- 最新PCK(71738c34...)已重跑PvP/PvC/3v3完整对局，全部Results且零积压警告；match-results.json绑定包指纹。末张自动截图可能已进入再战，故另按日志确定的结果tick3614/3808/3614捕获并逐张目视核验，results/已更新为当前包结算图，旧图保存在pre-guard-fix。
- 新增P2实际自定义F/H/G/T、Kp4/Kp5镜像固定输入7项全部语义核验通过（mirror-key-results.json）：模式2 A/C、重叠后延迟C、缺少2拒绝、蹲防、MAX内单键A/C；MAX实际MoveId分别3050Weak/3050Strong，横向击飞速度为负，纵向为正。不是P1朝向镜像单测冒充P2包内输入。
- 现有正式Terry未配置214/426招式，不新增无关招式；这两类仅通用识别器矩阵覆盖，不能宣称已发动正式角色对应招式。
- 新包键位自检再次14项、failures=0；相对路径日志参数首次错误，改绝对路径后保留了完整日志r11-bindings-postguard-absolute.log，未以缺失日志算通过。
- Git直连push失败后使用本机现有mihomo的127.0.0.1:7897临时git代理成功推送至e036820，无修改系统/应用代理设置、无force。后续新增证据仍须提交推送。

## 后续实机整改（尚待最终构建重新锁定）

- 扩展板边场景复现：站立双墙正常，但投技倒地、部分受击动作的精灵横向大于固定28包络，头部被裁切。新增VisibleWorldRect读取精灵真实区域/变换，取景包络同时包含身体和当前精灵，平滑后也约束包络。4个几何反例修前全失败、修后通过；包内throw-right新截图已完整显示倒地角色头部。Core权威坐标/Stage边界不改。
- 发现旧多分辨率夹具只传--resolution，GameRoot仍按settings.json重设1280×720，故旧四尺寸不能算多分辨率通过。新增诊断--ui-initial-window=WxH与--ui-window-size=frame:W:H，不改已保存设置；CameraAudit增加实际window字段。四尺寸现已分别出现960×540/1280×720/1600×900/1920×1080实际窗口和同尺寸PNG；同一对局中切换四尺寸也已实跑。五场各2744条MoveAudit/MovementAudit的SHA相同：6b0a8aa43162c1034d9e3a75a5c6baf3aa7518cb7870e490fe7106ed8f78cdc9。
- 进一步正式角色输入矩阵：mode2未实现Rising Tackle，最初28个错用mode2测试被剔出正式验收（保留失败夹具记录），不增加招式。有效52项中44通过，8个“攻击早1tick”的236/623样本失败。根因为不具备当前姿态资格的裸空中攻击候选提前认领了边沿，held-motion分支又只看当帧。
- 修复采用玩家显式键盘策略：held-motion允许2tick攻击聚合，窗口来自Wing20ms聚合及已有普通技2tick让路；记录真实ButtonFrame。PressRecord新增UsedByMove，区分候选认领与实际招式消费；实际消费后不得借旧边沿完成另一个方向序列，字段随快照/相等判断保存。研究配置仍走原有0容差及消费路径。权威版本升至26。有效52项+跨模拟器恢复后的禁止重复消费1项共53项已通过，全量回归在执行。
- 冷启动性能两个实验（独立仿真预热、共用Shader）均未通过原门禁，已经撤回；没有保留实验flag或以提高补帧上限遮掩问题。部分临时统计曾以系统默认GBK读UTF8，现按UTF8字节复核：最新导出包30/60与三种完整对局确实无积压警告；预热实验仍有警告，不算通过。
- r11-envelope-locked-*是新增窗口整改之前中断的中间候选，不得计为最终542对；初轮完整匹配仅绑定frozen-results.json内的初轮指纹。最新构建需重新锁定后跑完整历史门禁。


## 2026-12-14 继续整改

### 新发现的实际合同缺口（尚待包内矩阵与最终门禁）

- CNS3020 的伤害是 `ifelse(root,var(6),48,37)`，CNS3060 是 `ifelse(root,var(6),32,21)`；var6 是 Counter 状态。旧 E3/E4 生成器把 Counter 基数同时写成普通基数。正式生成器恢复37/48、21/32，仍保持 varianceMaximum=0，保留连段/Counter修正。
- 模式2 CNS3050 明确在var10=2切到Anim3055：生成时点39/51/94，位置16/16/80，Helper3000/3002/3001，速度(4.5,6.5)/(2,10)/(6,9)。旧正式配置两模式均套默认Anim3050的43/64/89、16/80/144。现在只对正式模式2恢复该分支，默认模式保留自己的合同。
- 旧喷泉只有速度和通用倒地计时，没有LaunchReaction，因此没有原版落地反弹，且Up/Diagup被统一画成5050。正式生成器补全反应曲线和AIR5051/5052、5061/5062及对应落地/起身变体；Hard地面与Back空中由独立airLaunchReaction声明。没有强制改变非喷泉招式或研究配置。
- 原版喷泉防御动态探针为每次9削血、10.5水平击退；旧正式数据为0/0，现已恢复，防御仍不击飞。native guard原始记录位于local-mugen/r11-native-guard-audit。
- 真实下降空中C与Buster冲刺交换命中暴露出AirAttack未被Counter检测覆盖。正式配置显式counterAirAttacks开启，只在空中普通技的起手/有效期成立，收招反例恢复普通伤害。四组交换命中样本修后215，不能称单方面无伤打断；历史研究配置默认不开启。
- 权威版本27；最新C#2986/2986、0跳过（r11-reaction-final-core.log/TRX）。新增喷泉专项873项先有651失败/222通过的红灯记录，修后873通过；后加2个空中Counter正反例及同快照重放均通过。生成器复跑0 changes。
- 原版模式2 MAX Buster的3255探针有多次爆炸接触；正式玩家已有两阶段高伤害版本不是该原版分支的逐帧移植。本轮没有擅自改成多次接触，不得以正式两次削血声称完全复现原版MAX分支。
- 新包ac552a...的四场真实模式2键位试跑中，普通A近身、C空中、MAX C板边通过；MAX A连续防御失败：第二Helper3002把Blockstun目标打飞。保留geyser-reaction-pilot原始失败记录。新增四个A/C镜像固定样本修前4/4失败，使用已有逐HitDef retainsGroundGuardOnFollowup许可接入投射物连续防御后通过，未全局放宽防御。
- 同一包轨迹与原版逐运动tick比较发现：旧通用反应在第二运动tick提前执行双重重力，喷泉高度23.900而原版24.450。LaunchReaction新增liftFrames，默认1保持研究合同；正式Up/Diagup/Back按原AIR正持续帧设置13/12/9。普通喷泉第1/2/14运动tick高度12.5/24.45/124.4、顶点143，与原版动态探针在0.01单位内一致。common_kof5050下降动作使用重力前VelY>=1，表现层按同条件选择506x。
- 上述连续防御与轨迹修复后全量C#2991/2991、零跳过，r11-chain-trajectory-final-core.log/TRX；Python141/141已在前一相同导入器源码版本执行通过。最新源码仍须重新导出并按新指纹验收，不能把失败试跑或旧包图归入最终通过。

- 当前完整 C# 2977/2977、0 skipped，记录 r11-core-final-compensation.log / r11-final-compensation.trx；尚非最终锁定构建全门禁。
- 模式2能量波的初始补偿实际覆盖生成接触 age0 和 age1，并非仅age1。新增明确的 requiresTargetAheadOfOwner 与独立 clashHitbox，仅正式模式2能量波初始 span 开启；后续恢复原AIR框，喷泉模板清理这些能量波专用字段。
- 修前固定 AB 穿身键位录像 P1/P2 均启动1050并在700的易伤Recovery末期对身后目标错误造成84伤害；修后同一序列仍完成AB和1050，身后伤害0。见 wave-cross-results.json。第一次修后使用旧mvp-d0键位备份，未启动目标动作，明确剔除，不计通过。
- 新增10组正式角色早按键包内语义核验（early-key-results.json）：236/623早1tick成功，早3tick拒绝；P2默认模式在PvP实际选回默认角色，最初3份模式2假人误选录像不计通过。
- 相机原先直接把Sprite2D整块纹理当可见包络，模式2待机图304×224含大量透明留白，实际不透明部分约70×103，导致同侧贴墙仍有大空隙。生成器现在按原RGBA图块导出opaqueBounds（不改PNG），仅以实际非透明区域参与取景，重复生成0 changes。camera-alpha/both-right已目视确认右脚贴近边缘，throw-right倒地头部完整。
- 新的预热后F5重开性能诊断仍有冷启动积压，且中途截图GPU回读在第二场造成独立积压；未将其计为通过，也未保留仿真预热补丁或扩大补帧上限。正式包无积压的原有完整对局记录和研究冷启动失败必须分别报告。


- Buster防御精度补查：原版3200/3205的guard.velocity=10.5、guard chip=floor(1*fvar(7))，动态轨迹为7+7削血；旧正式生成器将二者写为0。新增4个普通/MAX三格能量入口检查修前全部失败，恢复数据驱动dynamicGuardDamage（无随机项）与10.5防御击退后4/4通过，全量仍2977/2977（r11-guard-data-final-core.log）。复用角色已有.85站防/.82蹲防速度保留，未加新物理特判。MAX超杀发动已按现有合同清除MAX计时，故命中时不再有var40的额外0.5。该数据调整仍待新导出包真实键位防御复测，旧PCK的无削血记录不算新合同通过。
