# N2 授权参数与实战映射范围

本次核对了本地 Terry B1.5、Kyo-OrochiType 和 Krizalid 的 MUGEN 原包。下列状态号与时间仅指这些版本。用户 GIF、商业版本和本项目原创外焰的关系见[逐帧对照](references.md)。这里没有从 GIF 反推控制器数值。

## Terry 的正式表现

三个可选模式共用 Terry 原包。其归档 SHA-256 为 `299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698`。按 Terry-KOF98.def 第 11–21、23 行核对 CMD、CNS 与 AIR。11 份指令和状态文件中有 131 个 HitDef、2 个 Projectile 和 9 个独立 PalFX。去除注释后没有 `palfx.*` 赋值。**不能因招式名称包含火焰、画面出现火花或同号 AIR 动作存在，给正式 Terry 的命中追加烧灼。**

两个已闭合的独立控制器都在进入时执行，仅指定 `time=1`。按[原生审计](native.md)，未指定项取 `add=[0,0,0]`、`mul=[256,256,256]`、`sinadd=[0,0,0,0]`、`color=256`、`invertall=false`。它们会替换此前的 PalFX。在本帧丢弃旧变色并直接显示该席的 I2 配色，下一帧也不会带回先前的残余时间。受击后的原色指玩家所选配色。

| 状态与 common_kof.cns 行号 | 源行为与 AIR | 本项目已确认帧的条件 |
|---|---|---|
| 5120 起身，2222–2224 | 5110 经 2069–2071 请求起身。2188–2190 存在立即返回，需真正进入起身。Terry.air 第 5000 行 Action 5120 共 25 tick | Lying → Wakeup，进入第 1 tick |
| 5201 地受身，2358–2360 | 5100 经 1937–1942 根据落地恢复许可与输入计数转入。2343 行用 Action 5200，Terry.air 第 5070 行起共 28 tick | Rise 或 Fall 已过地面，随后进入有 GroundTech 的 Tech 第 1 tick |

[表现时钟](../../scripts/CombatVisuals/CombatVisualClock.cs)按同席已确认的前后快照判定。只针对 Terry 默认、模式 2、RB2 的存活角色，冻结帧、重复帧、单纯同名逻辑状态与无对应前态的动作都不能替代上述条件。没有在 Core 制造额外的 MoveStarted 事件。

可重现路径是 Terry.cmd 第 1736–1744 行的蹲重脚 440。Terry-N.cns 第 1248、1256、1273、1308 行依次指向状态、动画、有效攻击与落地恢复许可。Terry.air 第 1192 行的动作分为 10、8、22 tick。三个正式 fighter 中 `TerryCrouchHeavyKick440` 的三个时长和两种恢复时长均与上述证据一致。[阶段 24 参考](../STAGE24_REFERENCE.md)有普通倒地与按 AB 地受身的逐帧路径。实际映射依据状态转移，不固定使用参考场景的帧号。

5210 虽列有三帧加白，common_kof.cns 第 1803、1808 行对应的转入为 null。本项目的[自动空受身](../R17Q_ACCEPTANCE.md)取 AIR 43 的一段，不能套用 5210。189、5616 和全局 -2 的条件同样不从普通命中或开招事件推导。

## 两个仅供预览的目标受击样本

[预览文件](../../tests/CombatVisuals/source-previews.json)刻意使用 `previewOnly`，保留来源 fighter 和 state，无实战规则、招式 ID、外焰或事件绑定。R17 两个角色处于隐藏接入状态，当前普通技列表未覆盖下面的招式链。即便预览采用实战截图中的姿势，也只验证同一画面使用这些参数时的效果。

- [KyoOrochiType](../r17/sources/kyo-orochi.json) 从 Kyo-98.cmd 第 688 行到 1100，Kyo-98-S.cns 第 203–205 行转 1105，使用 Kyo-98.air 第 1667 行的动作。第 277 行 HitDef 在状态时间 0 配置，目标换色仍以真正命中为条件。第 301–306 行给出 50 tick、加色 80/-40/-140、乘色 256/256/256、波动 100/100/100 周期 15、反相 1、色度 0。
- [Krizalid](../r17/sources/krizalid.json) 从 krizalid_N.cmd 第 1191 行到 3500。krizalid_N3.cns 第 1432–1439、1574–1581 行还要求接触和分支条件，逐段进入 3505、3510。krizalid_N.air 第 4193 行的 3510 第 9 元素对应第 1835–1836 行 HitDef。第 1862–1866 行给出 100 tick、加色 160/40/20、乘色 240/210/130、波动 60/30/0 周期 20、反相 3 按非零真、色度缺省 256。第 1825 行在自身状态时间 18 触发的独立 PalFX 作用于攻击者，未混入此目标样本。

两组参数共用 [N 导入器](../../tools/CombatVisuals/import_palfx.py)与同一受击数学。原创暖橙、紫焰及程序化轮廓均没有作为这些原包的外焰数据或商业正作复刻。

## 本地复核

在仓库根目录运行。三个环境变量分别指向授权原包 ZIP。脚本先校验整包 SHA-256，再在内存读取指定类型的文本，核对 DEF 引用、CMD 和 CNS 条件、AIR 时间、正式 fighter 数据与预览参数。任何输入缺失或核验失败都会返回非零退出码。输出仅含数值、索引和摘要。无需解包或导出图像、声音及原调色板。

```powershell
python -B tools/CombatVisuals/verify_sources.py --terry $env:PALFX_TERRY --kyo $env:PALFX_KYO --krizalid $env:PALFX_KRIZALID
```
