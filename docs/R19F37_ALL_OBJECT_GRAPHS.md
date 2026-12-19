# R19-F37：截至 F36 的全对象图依赖复核

同一授权 ZIP、完整 DEF、默认 ACT4 与原策略重新转换：解析 258 状态，局部程序 1，完整依赖闭合 0/23，最终链接图 0。

**“具备受限实现”仅表示运行时有该控制器/表达式家族，不代表本源参数、前置来源或单条控制器已准入。除明确列出的局部程序外，没有把库存类型计作生成结果。** 以下只含依赖元数据；源码、完整诊断、局部产物与资产保留在私有输出。

## 图 1：状态 185、186、187

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | changestate、posset、veladd |
| 未支持控制器 | 无 |
| 具备受限实现的表达式家族 | 无 |
| 源符号（仍需各自上下文证明） | pos y、time、vel y |
| 仍需证明的函数/重定向 | 无；无 |
| 本图局部程序 / 完整图 / 最终链接 | 187 / False / False |
| 未闭合前驱 / 后继 | 181、183 / 无 |
| 创建入口 | 181→185 (ID 180, 已转换位点=False)、183→186 (ID 180, 已转换位点=False) |
| 全局/输入 | 源槽 无；父/根槽 无；外部 Helper 无；重定向 无；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 185、186；缺 AIR 无；精灵引用不完整 AIR 无；声音=False，调色=True |
| 战斗关键 | 无 |
| 表现关键 | 无 |
| 仅特定演出使用 | 胜利入口与真实后继准入 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、真实根状态准入、有序副作用与后继状态闭合 |
| 对其他战斗动作复用 | 中：通用实例、动画与呈现生命周期 |

## 图 2：状态 1020

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、hitdef、null、parentvaradd、parentvarset、velset |
| 未支持控制器 | nothitby、sprpriority、statetypeset、targetstate |
| 具备受限实现的表达式家族 | animelemtime、fvar、ifelse、var |
| 源符号（仍需各自上下文证明） | alive、animtime、back、enemy、hard、high、hit、low、ma、mafp、movecontact、moveguarded、movehit、movereversed、movetype、noshadow、numtarget、p2movetype、p2statetype、root、roundstate、s1、s2、s6002、s6012、sca、sp、stateno、statetype、target、time、unguardable、vel x |
| 仍需证明的函数/重定向 | floor、fvar、ishelper；-、0、4、S、enemy、floor、root、s1、s2、target |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | 1000、1010 / 5700、5710 |
| 创建入口 | 1000→1020 (ID 1000, 已转换位点=False)、1010→1020 (ID 1010, 已转换位点=False) |
| 全局/输入 | 源槽 fvar(0)、fvar(10)、fvar(11)、fvar(12)、fvar(13)、fvar(15)、fvar(16)、fvar(7)、fvar(8)、var(1)、var(12)、var(13)、var(21)、var(40)、var(6)；父/根槽 root.fvar(0)、root.fvar(10)、root.fvar(11)、root.fvar(12)、root.fvar(13)、root.fvar(15)、root.fvar(16)、root.fvar(7)、root.fvar(8)、root.var(12)、root.var(13)、root.var(21)、root.var(40)、root.var(6)；外部 Helper 无；重定向 -、0、4、S、enemy、floor、root、s1、s2、target；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 1020；缺 AIR 无；精灵引用不完整 AIR 无；声音=False，调色=True |
| 战斗关键 | hitdef、nothitby、targetstate、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、sprpriority |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、动态源浮点表达式与值域（超出已支持精确整数子域）、受击资格与时间窗（复用普通动作无敌/护甲）、对象状态轴切换与状态机/碰撞姿态一致性、真实根状态准入、有序副作用与后继状态闭合、精确 Target 归属、借用状态库与受控状态交接、逐旗标的战斗/场景作用域与复位、通用对象 HitDef 激活捕获与多状态攻防（复用根的动态载荷与接触纪元）、通用源精灵层次与排序 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 3：状态 1070、1075

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、changestate、destroyself、explod、null、velset |
| 未支持控制器 | nothitby、projectile |
| 具备受限实现的表达式家族 | fvar、ifelse、var |
| 源符号（仍需各自上下文证明） | back、frontedgedist、hard、high、hit、low、ma、maf、noshadow、p1、root、s1、s2、s6002、s6012、sca、sp、time、vel x、vel y |
| 仍需证明的函数/重定向 | floor、fvar、ishelper、numprojid；-、0、1、20、4、S、floor、root、s1、s2、vel x |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | 1050、1060 / 无 |
| 创建入口 | 1050→1070 (ID 1000, 已转换位点=False)、1060→1070 (ID 1010, 已转换位点=False) |
| 全局/输入 | 源槽 fvar(0)、fvar(7)、fvar(8)、var(1)、var(12)、var(13)、var(21)、var(40)、var(6)；父/根槽 root.fvar(0)、root.fvar(7)、root.fvar(8)、root.var(12)、root.var(13)、root.var(21)、root.var(40)、root.var(6)；外部 Helper 无；重定向 -、0、1、20、4、S、floor、root、s1、s2、vel x；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 1070、9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=False，调色=True |
| 战斗关键 | nothitby、projectile、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、explod |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、动态源浮点表达式与值域（超出已支持精确整数子域）、受击资格与时间窗（复用普通动作无敌/护甲）、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义、源 Projectile 到既有原生投射物的有界映射与所有权查询、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 4：状态 3020

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、hitdef、parentvaradd、parentvarset |
| 未支持控制器 | attackdist、envcolor、nothitby、statetypeset、targetstate |
| 具备受限实现的表达式家族 | animelemtime、fvar、ifelse、var |
| 源符号（仍需各自上下文证明） | alive、anim、animtime、enemy、high、hit、hp、m、mafp、movecontact、moveguarded、movehit、movereversed、movetype、noshadow、numtarget、p2bodydist y、p2movetype、p2statetype、root、roundstate、s1、s2、s6005、s6012、sca、stateno、statetype、target、unguardable、up、vel x |
| 仍需证明的函数/重定向 | floor、fvar；-、0、4、A、enemy、floor、root、s1、s2、target |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | 3000、3010 / 5700 |
| 创建入口 | 3000→3020 (ID 3000, 已转换位点=False)、3010→3020 (ID 3000, 已转换位点=False) |
| 全局/输入 | 源槽 fvar(0)、fvar(10)、fvar(11)、fvar(12)、fvar(13)、fvar(7)、fvar(8)、var(10)、var(12)、var(13)、var(21)、var(40)、var(6)；父/根槽 root.fvar(0)、root.fvar(10)、root.fvar(11)、root.fvar(12)、root.fvar(13)、root.fvar(7)、root.fvar(8)、root.var(10)、root.var(12)、root.var(13)、root.var(21)、root.var(40)、root.var(6)；外部 Helper 无；重定向 -、0、4、A、enemy、floor、root、s1、s2、target；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 无；缺 AIR 3020；精灵引用不完整 AIR 无；声音=False，调色=True |
| 战斗关键 | hitdef、nothitby、targetstate、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、envcolor |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、动态源浮点表达式与值域（超出已支持精确整数子域）、受击资格与时间窗（复用普通动作无敌/护甲）、对象状态轴切换与状态机/碰撞姿态一致性、真实根状态准入、有序副作用与后继状态闭合、精确 Target 归属、借用状态库与受控状态交接、逐旗标的战斗/场景作用域与复位、通用对象 HitDef 激活捕获与多状态攻防（复用根的动态载荷与接触纪元） |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 5：状态 3060

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、hitdef、parentvarset |
| 未支持控制器 | envcolor、nothitby、statetypeset |
| 具备受限实现的表达式家族 | animelemtime、fvar、ifelse、var |
| 源符号（仍需各自上下文证明） | anim、animtime、back、diagup、enemy、hard、high、hit、hp、m、mafp、movecontact、moveguarded、movehit、movereversed、noshadow、p2bodydist y、p2statetype、root、roundstate、s1、s2、s6005、s6012、sca、unguardable、up、vel x |
| 仍需证明的函数/重定向 | floor、fvar、ishelper；-、0、4、A、enemy、floor、root、s1、s2 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | 3050 / 无 |
| 创建入口 | 3050→3060 (ID 3000, 已转换位点=False)、3050→3060 (ID 3000, 已转换位点=False)、3050→3060 (ID 3002, 已转换位点=False)、3050→3060 (ID 3001, 已转换位点=False)、3050→3060 (ID 3001, 已转换位点=False) |
| 全局/输入 | 源槽 fvar(0)、fvar(11)、fvar(13)、fvar(7)、fvar(8)、var(10)、var(12)、var(13)、var(21)、var(40)、var(6)；父/根槽 root.fvar(0)、root.fvar(11)、root.fvar(13)、root.fvar(7)、root.fvar(8)、root.var(10)、root.var(12)、root.var(13)、root.var(21)、root.var(40)、root.var(6)；外部 Helper 无；重定向 -、0、4、A、enemy、floor、root、s1、s2；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 无；缺 AIR 3060；精灵引用不完整 AIR 无；声音=False，调色=True |
| 战斗关键 | hitdef、nothitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、envcolor |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、动态源浮点表达式与值域（超出已支持精确整数子域）、受击资格与时间窗（复用普通动作无敌/护甲）、对象状态轴切换与状态机/碰撞姿态一致性、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位、通用对象 HitDef 激活捕获与多状态攻防（复用根的动态载荷与接触纪元） |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 6：状态 3120

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、hitdef、parentvaradd、parentvarset |
| 未支持控制器 | attackdist、envcolor、nothitby、statetypeset |
| 具备受限实现的表达式家族 | animelemtime、fvar、ifelse、var |
| 源符号（仍需各自上下文证明） | anim、animtime、back、enemy、hard、high、hit、hp、m、mafp、movecontact、moveguarded、movehit、movereversed、noshadow、p2bodydist y、p2movetype、p2statetype、root、roundstate、s1、s2、s6005、s6012、sca、unguardable、vel x |
| 仍需证明的函数/重定向 | floor、fvar；-、0、4、A、enemy、floor、root、s1、s2 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | 3102、3306 / 无 |
| 创建入口 | 3102→3120 (ID 3000, 已转换位点=False)、3306→3120 (ID 3000, 已转换位点=False) |
| 全局/输入 | 源槽 fvar(0)、fvar(11)、fvar(12)、fvar(13)、fvar(7)、fvar(8)、var(10)、var(12)、var(13)、var(21)、var(40)、var(6)；父/根槽 root.fvar(0)、root.fvar(11)、root.fvar(12)、root.fvar(13)、root.fvar(7)、root.fvar(8)、root.var(10)、root.var(12)、root.var(13)、root.var(21)、root.var(40)、root.var(6)；外部 Helper 无；重定向 -、0、4、A、enemy、floor、root、s1、s2；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 无；缺 AIR 3120；精灵引用不完整 AIR 无；声音=False，调色=True |
| 战斗关键 | hitdef、nothitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、envcolor |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、动态源浮点表达式与值域（超出已支持精确整数子域）、受击资格与时间窗（复用普通动作无敌/护甲）、对象状态轴切换与状态机/碰撞姿态一致性、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位、通用对象 HitDef 激活捕获与多状态攻防（复用根的动态载荷与接触纪元） |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 7：状态 3160

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、hitdef、parentvaradd、parentvarset |
| 未支持控制器 | attackdist、envcolor、nothitby、statetypeset |
| 具备受限实现的表达式家族 | animelemtime、fvar、ifelse、var |
| 源符号（仍需各自上下文证明） | anim、animtime、back、enemy、hard、high、hit、hp、m、mafp、movecontact、moveguarded、movehit、movereversed、noshadow、p2bodydist y、p2movetype、p2statetype、root、roundstate、s1、s2、s6005、s6012、sca、unguardable、vel x |
| 仍需证明的函数/重定向 | floor、fvar；-、0、4、A、enemy、floor、root、s1、s2 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | 3152、3356 / 无 |
| 创建入口 | 3152→3160 (ID 3000, 已转换位点=False)、3152→3160 (ID 3000, 已转换位点=False)、3152→3160 (ID 3000, 已转换位点=False)、3152→3160 (ID 3000, 已转换位点=False)、3152→3160 (ID 3000, 已转换位点=False)、3356→3160 (ID 3000, 已转换位点=False)、3356→3160 (ID 3000, 已转换位点=False)、3356→3160 (ID 3000, 已转换位点=False)、3356→3160 (ID 3000, 已转换位点=False)、3356→3160 (ID 3000, 已转换位点=False) |
| 全局/输入 | 源槽 fvar(0)、fvar(11)、fvar(12)、fvar(13)、fvar(7)、fvar(8)、var(10)、var(12)、var(13)、var(21)、var(40)、var(6)；父/根槽 root.fvar(0)、root.fvar(11)、root.fvar(12)、root.fvar(13)、root.fvar(7)、root.fvar(8)、root.var(10)、root.var(12)、root.var(13)、root.var(21)、root.var(40)、root.var(6)；外部 Helper 无；重定向 -、0、4、A、enemy、floor、root、s1、s2；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 无；缺 AIR 3160；精灵引用不完整 AIR 无；声音=False，调色=True |
| 战斗关键 | hitdef、nothitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、envcolor |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、动态源浮点表达式与值域（超出已支持精确整数子域）、受击资格与时间窗（复用普通动作无敌/护甲）、对象状态轴切换与状态机/碰撞姿态一致性、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位、通用对象 HitDef 激活捕获与多状态攻防（复用根的动态载荷与接触纪元） |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 8：状态 6500

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | destroyself、explod |
| 未支持控制器 | envcolor |
| 具备受限实现的表达式家族 | numexplod |
| 源符号（仍需各自上下文证明） | left、right、teamside、time |
| 仍需证明的函数/重定向 | 无；-、40 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 无 |
| 创建入口 | -2→6500 (ID 6500, 已转换位点=False) |
| 全局/输入 | 源槽 无；父/根槽 无；外部 Helper 无；重定向 -、40；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=False，调色=True |
| 战斗关键 | 变量/输入/全局来源闭合 |
| 表现关键 | envcolor、explod |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 9：状态 6510、40000

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、explod、helper、parentvarset、playsnd、removeexplod、varadd、varset |
| 未支持控制器 | envcolor、nothitby |
| 具备受限实现的表达式家族 | animelemtime、fvar、ifelse、numexplod、numhelper、var |
| 源符号（仍需各自上下文证明） | alive、anim、authorname、back、enemy、hitover、invisible、left、life、lifemax、movetype、nobardisplay、normal、noshadow、p2、p2bodydist x、p2movetype、p2name、p2stateno、pos y、right、root、s6、s8、stateno、statetype、teamside、time、vel y |
| 仍需证明的函数/重定向 | enemynear、fvar；-、0、20、50、enemy、enemynear、ifelse、root、s6、s8 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 无 |
| 创建入口 | 40000→6510 (ID 6510, 已转换位点=False)、-2→40000 (ID 40000, 已转换位点=True) |
| 全局/输入 | 源槽 fvar(2)、var(11)、var(37)、var(57)、var(58)、var(59)、var(9)；父/根槽 root.var(11)、root.var(37)、root.var(57)、root.var(59)、root.var(9)；外部 Helper 无；重定向 -、0、20、50、enemy、enemynear、ifelse、root、s6、s8；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=True，调色=True |
| 战斗关键 | nothitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、envcolor、explod、playsnd、removeexplod |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、动态源浮点表达式与值域（超出已支持精确整数子域）、受击资格与时间窗（复用普通动作无敌/护甲）、多位点/父子作用域/创建资格与已闭合对象体链接、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 10：状态 7000

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、explod、playsnd |
| 未支持控制器 | 无 |
| 具备受限实现的表达式家族 | ifelse |
| 源符号（仍需各自上下文证明） | back、globalnoshadow、nobg、nofg、s9、time |
| 仍需证明的函数/重定向 | 无；0、s9 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | 3000、3010、3100、3110、3200、3300 / 无 |
| 创建入口 | 3000→7000 (ID 7000, 已转换位点=False)、3010→7000 (ID 7000, 已转换位点=False)、3100→7000 (ID 7000, 已转换位点=False)、3110→7000 (ID 7000, 已转换位点=False)、3200→7000 (ID 7000, 已转换位点=False)、3300→7000 (ID 7000, 已转换位点=False) |
| 全局/输入 | 源槽 无；父/根槽 无；外部 Helper 无；重定向 0、s9；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=True，调色=True |
| 战斗关键 | 变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、explod、playsnd |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 11：状态 7010

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、explod、playsnd |
| 未支持控制器 | 无 |
| 具备受限实现的表达式家族 | ifelse |
| 源符号（仍需各自上下文证明） | back、globalnoshadow、nobg、nofg、s9、time |
| 仍需证明的函数/重定向 | 无；0、s9 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | 3050、3150、3250、3350 / 无 |
| 创建入口 | 3050→7010 (ID 7010, 已转换位点=False)、3150→7010 (ID 7000, 已转换位点=False)、3250→7010 (ID 7000, 已转换位点=False)、3350→7010 (ID 7000, 已转换位点=False) |
| 全局/输入 | 源槽 无；父/根槽 无；外部 Helper 无；重定向 0、s9；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=True，调色=True |
| 战斗关键 | 变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、explod、playsnd |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 12：状态 7500

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | explod、removeexplod、varset |
| 未支持控制器 | modifyexplod |
| 具备受限实现的表达式家族 | numexplod、var |
| 源符号（仍需各自上下文证明） | left、power、right、root、teamside |
| 仍需证明的函数/重定向 | 无；-、/、0、106、15、25、90、98、root |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 无 |
| 创建入口 | -2→7500 (ID 7500, 已转换位点=False) |
| 全局/输入 | 源槽 var(1)、var(37)、var(40)；父/根槽 root.var(37)、root.var(40)；外部 Helper 无；重定向 -、/、0、106、15、25、90、98、root；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=False，调色=True |
| 战斗关键 | 变量/输入/全局来源闭合 |
| 表现关键 | explod、modifyexplod、removeexplod |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、效果参数更新、变换、层次及有界资源继承、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 13：状态 7510

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | destroyself、explod、removeexplod、varset |
| 未支持控制器 | modifyexplod |
| 具备受限实现的表达式家族 | fvar、numexplod、var |
| 源符号（仍需各自上下文证明） | left、right、root、teamside、time |
| 仍需证明的函数/重定向 | fvar；-、/、0、15、24、root |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 无 |
| 创建入口 | -2→7510 (ID 7510, 已转换位点=False) |
| 全局/输入 | 源槽 fvar(1)、fvar(9)、var(37)、var(40)；父/根槽 root.fvar(9)、root.var(37)、root.var(40)；外部 Helper 无；重定向 -、/、0、15、24、root；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=False，调色=True |
| 战斗关键 | 变量/输入/全局来源闭合 |
| 表现关键 | explod、modifyexplod、removeexplod |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、动态源浮点表达式与值域（超出已支持精确整数子域）、效果参数更新、变换、层次及有界资源继承、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 14：状态 7530

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | explod、removeexplod、varset |
| 未支持控制器 | modifyexplod |
| 具备受限实现的表达式家族 | numexplod、var |
| 源符号（仍需各自上下文证明） | left、right、root、teamside |
| 仍需证明的函数/重定向 | 无；-、/、0、10、17、41、69、root |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 无 |
| 创建入口 | -2→7530 (ID 7530, 已转换位点=False) |
| 全局/输入 | 源槽 var(1)、var(37)、var(40)；父/根槽 root.var(37)、root.var(40)；外部 Helper 无；重定向 -、/、0、10、17、41、69、root；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=False，调色=True |
| 战斗关键 | 变量/输入/全局来源闭合 |
| 表现关键 | explod、modifyexplod、removeexplod |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、效果参数更新、变换、层次及有界资源继承、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 15：状态 7540

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | destroyself、explod、playsnd、removeexplod、varset |
| 未支持控制器 | modifyexplod |
| 具备受限实现的表达式家族 | ifelse、numexplod、var |
| 源符号（仍需各自上下文证明） | left、root、s8、teamside、time |
| 仍需证明的函数/重定向 | 无；/、24、297、root、s8 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 无 |
| 创建入口 | -2→7540 (ID 7540, 已转换位点=False) |
| 全局/输入 | 源槽 var(1)、var(2)、var(37)、var(40)；父/根槽 root.var(37)、root.var(40)；外部 Helper 无；重定向 /、24、297、root、s8；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=True，调色=True |
| 战斗关键 | 变量/输入/全局来源闭合 |
| 表现关键 | explod、modifyexplod、playsnd、removeexplod |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、效果参数更新、变换、层次及有界资源继承、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 16：状态 7600

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、explod、parentvaradd、parentvarset、playsnd、posset、removeexplod、selfstate、turn、varadd、varset |
| 未支持控制器 | ctrlset、nothitby |
| 具备受限实现的表达式家族 | numexplod、var |
| 源符号（仍需各自上下文证明） | command、invisible、ishelper、left、noshadow、p2dist x、palno、pos x、root、roundstate、s14、sca、teamside、time |
| 仍需证明的函数/重定向 | helper；15、274、helper、root、s14 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 0 |
| 创建入口 | -2→7600 (ID 7600, 已转换位点=False) |
| 全局/输入 | 源槽 var(1)、var(10)、var(2)、var(3)、var(4)、var(9)；父/根槽 root.var(10)、root.var(9)；外部 Helper 40000；重定向 15、274、helper、root、s14；命令观察 7；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=True，调色=True |
| 战斗关键 | nothitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、explod、playsnd、removeexplod |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 受击资格与时间窗（复用普通动作无敌/护甲）、外部 Helper 提供者及其真实创建/全局来源闭合、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义、源命令缓存与独立输入采样、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 17：状态 8100、8101

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、bindtoroot、changestate、destroyself、explod、parentvarset、playsnd、varset |
| 未支持控制器 | envcolor |
| 具备受限实现的表达式家族 | numexplod、var |
| 源符号（仍需各自上下文证明） | globalnoshadow、invisible、left、life、lifemax、movecontact、nobardisplay、nobg、nofg、noshadow、parent、root、s15、s7、stateno、time、winko |
| 仍需证明的函数/重定向 | 无；0、8、parent、root、s15、s7 |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 无 |
| 创建入口 | -2→8100 (ID 8100, 已转换位点=False) |
| 全局/输入 | 源槽 var(1)、var(2)；父/根槽 无；外部 Helper 无；重定向 0、8、parent、root、s15、s7；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=True，调色=True |
| 战斗关键 | 变量/输入/全局来源闭合 |
| 表现关键 | assertspecial、envcolor、explod、playsnd |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 18：状态 9900、9901、9902

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | changestate、explod、parentvarset、posadd、posset、removeexplod、turn、varset |
| 未支持控制器 | varrandom |
| 具备受限实现的表达式家族 | fvar、ifelse、var |
| 源符号（仍需各自上下文证明） | alive、anim、drawgame、enemy、life、lose、numenemy、parent、roundstate、simul、stateno、teammode、teamside、time、win |
| 仍需证明的函数/重定向 | enemy、floor、fvar；0、enemy、ifelse、parent |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 无 |
| 创建入口 | -2→9900 (ID 9900, 已转换位点=False) |
| 全局/输入 | 源槽 fvar(30)、fvar(31)、fvar(32)、fvar(33)、fvar(34)、fvar(35)、fvar(36)、fvar(37)、fvar(38)、fvar(39)、var(1)、var(10)、var(11)、var(12)、var(13)、var(14)、var(15)、var(16)、var(2)、var(20)、var(21)、var(22)、var(3)、var(30)、var(31)、var(33)、var(4)、var(41)、var(42)、var(43)、var(44)、var(5)、var(6)、var(7)、var(8)、var(9)；父/根槽 parent.fvar(30)、parent.fvar(31)、parent.fvar(32)、parent.fvar(33)、parent.fvar(34)、parent.fvar(35)、parent.fvar(36)、parent.fvar(37)、parent.fvar(38)、parent.fvar(39)；外部 Helper 无；重定向 0、enemy、ifelse、parent；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 9901、9902；精灵引用不完整 AIR 9999；声音=False，调色=True |
| 战斗关键 | 变量/输入/全局来源闭合 |
| 表现关键 | explod、removeexplod |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、动态源浮点表达式与值域（超出已支持精确整数子域）、效果速度/缩放/透明/层次/屏幕坐标的逐字段语义 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 19：状态 30000

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、selfstate、varset |
| 未支持控制器 | attackdist、hitby |
| 具备受限实现的表达式家族 | var |
| 源符号（仍需各自上下文证明） | command、invisible、ishelper、root、roundstate |
| 仍需证明的函数/重定向 | 无；root |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -1 / 0 |
| 创建入口 | -1→30000 (ID 30000, 已转换位点=False) |
| 全局/输入 | 源槽 var(59)；父/根槽 root.var(59)；外部 Helper 无；重定向 root；命令观察 36；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 0；缺 AIR 无；精灵引用不完整 AIR 无；声音=False，调色=False |
| 战斗关键 | hitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 受击资格与时间窗（复用普通动作无敌/护甲）、源命令缓存与独立输入采样、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 20：状态 30100

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、null、posset、selfstate、turn、varset |
| 未支持控制器 | nothitby、playerpush |
| 具备受限实现的表达式家族 | abs、ifelse、var |
| 源符号（仍需各自上下文证明） | authorname、enemy、facing、invisible、ishelper、life、movetype、noshadow、numenemy、p2stateno、p2statetype、pos x、pos y、prevstateno、root、roundstate、sca、size.attack.dist、size.proj.attack.dist、stateno、statetype |
| 仍需证明的函数/重定向 | const、enemy、enemynear；enemy、enemynear、root |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -1 / 0 |
| 创建入口 | -1→30100 (ID 30100+id, 已转换位点=False) |
| 全局/输入 | 源槽 var(1)、var(10)、var(11)、var(12)、var(13)、var(14)、var(2)、var(20)、var(21)、var(22)、var(23)、var(24)、var(57)、var(59)；父/根槽 root.var(57)、root.var(59)；外部 Helper 无；重定向 enemy、enemynear、root；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 0；缺 AIR 无；精灵引用不完整 AIR 无；声音=False，调色=True |
| 战斗关键 | nothitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 创建者调色板观察、动态映射与出生资源归属、受击资格与时间窗（复用普通动作无敌/护甲）、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 21：状态 30200

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、destroyself、selfstate、varset |
| 未支持控制器 | nothitby |
| 具备受限实现的表达式家族 | var |
| 源符号（仍需各自上下文证明） | enemynear、gametime、hitshaketime、hittime、invisible、ishelper、movetype、noshadow、numenemy、numhelper、roundstate、sca、stateno |
| 仍需证明的函数/重定向 | gethitvar、ishelper；enemynear |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -1 / 0 |
| 创建入口 | -1→30200 (ID 30200, 已转换位点=False) |
| 全局/输入 | 源槽 var(1)；父/根槽 无；外部 Helper 无；重定向 enemynear；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 0；缺 AIR 无；精灵引用不完整 AIR 无；声音=False，调色=False |
| 战斗关键 | nothitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 受击资格与时间窗（复用普通动作无敌/护甲）、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 22：状态 30250

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、bindtoroot、destroyself、selfstate、turn、varset |
| 未支持控制器 | nothitby |
| 具备受限实现的表达式家族 | ifelse、var |
| 源符号（仍需各自上下文证明） | facing、inguarddist、invisible、ishelper、noshadow、root、roundstate、sca |
| 仍需证明的函数/重定向 | ishelper；*、root |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -1 / 0 |
| 创建入口 | -1→30250 (ID 30250, 已转换位点=False)、-1→30250 (ID 30251, 已转换位点=False) |
| 全局/输入 | 源槽 var(1)；父/根槽 无；外部 Helper 无；重定向 *、root；命令观察 0；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 0；缺 AIR 无；精灵引用不完整 AIR 无；声音=False，调色=False |
| 战斗关键 | nothitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 受击资格与时间窗（复用普通动作无敌/护甲）、真实根状态准入、有序副作用与后继状态闭合、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 图 23：状态 99999

| 项目 | 当前结果 |
|---|---|
| 具备受限实现的控制器 | assertspecial、posset、selfstate、turn、varadd、varset |
| 未支持控制器 | ctrlset、nothitby |
| 具备受限实现的表达式家族 | fvar、ifelse、var |
| 源符号（仍需各自上下文证明） | command、invisible、ishelper、noshadow、p2dist x、pos x、root、sca |
| 仍需证明的函数/重定向 | fvar；root |
| 本图局部程序 / 完整图 / 最终链接 | 无 / False / False |
| 未闭合前驱 / 后继 | -2 / 0 |
| 创建入口 | -2→99999 (ID 99999, 已转换位点=True) |
| 全局/输入 | 源槽 fvar(1)、fvar(2)、fvar(3)、fvar(4)、fvar(5)、fvar(6)、var(0)、var(1)、var(10)、var(11)、var(12)、var(13)、var(14)、var(15)、var(16)、var(17)、var(18)、var(19)、var(2)、var(20)、var(21)、var(22)、var(23)、var(3)、var(30)、var(31)、var(32)、var(33)、var(34)、var(35)、var(36)、var(37)、var(38)、var(4)、var(40)、var(41)、var(5)、var(6)、var(7)、var(8)、var(9)；父/根槽 无；外部 Helper 无；重定向 root；命令观察 69；全局控制器库存 441（全语料共享依赖，非本图已通过数） |
| 表现资源 | AIR 9999；缺 AIR 无；精灵引用不完整 AIR 9999；声音=False，调色=False |
| 战斗关键 | nothitby、变量/输入/全局来源闭合 |
| 表现关键 | assertspecial |
| 仅特定演出使用 | 无 |
| 预计公共能力 | 动态源浮点表达式与值域（超出已支持精确整数子域）、受击资格与时间窗（复用普通动作无敌/护甲）、源命令缓存与独立输入采样、逐旗标的战斗/场景作用域与复位 |
| 对其他战斗动作复用 | 高：攻击、受击或动态数据链 |

## 下一批最短路径

1. **对象攻击状态机与动态 HitDef**：先复用根攻击现有的六字段激活捕获、接触纪元和无效值拒绝，再让普通独立攻击对象使用同一载荷。先用原创普通攻击/特殊技/对象攻击验证，不以某个胜利分支为目标。
2. **真实输入与根全局准入**：按准确创建者、源顺序、命令缓存和槽值域闭合输入对象；它同时解除普通派生、近身招式和动态暂停读值的前置链。
3. **受击资格与 Target 所有权**：先做有限时间窗 HitBy/NotHitBy/HitOverride，再做精确 Target 绑定/状态交接。可复用普通动作无敌、护甲、投技与捕获式特殊技。
4. **按需求补表现字段**：Explod 速度/变换/透明/层次、ChangeAnim、实例色效。它们是战斗与演出的共享能力；当前静态内嵌/选中 ACT 不能替代动态映射。

现阶段真实完整对象图仍未闭合。F34–F36 的原创通过不填入上述真实链接/运行数；原包和资源不发布。F38 将以同一原创输入验证完整战斗配置，并保留 F23–F33 回归。
